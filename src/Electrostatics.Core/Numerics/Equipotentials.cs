using System.Collections.Immutable;
using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Physics;
using Electrostatics.Core.Validation;

namespace Electrostatics.Core.Numerics;

public readonly record struct ContourSegment(Vector2D Start, Vector2D End);
public sealed record PotentialContour(double Volts, ImmutableArray<ContourSegment> Segments);

public static class Equipotentials
{
    // Edges are numbered from the bottom, counterclockwise.
    public static ImmutableArray<PotentialContour> Extract(PotentialGrid grid, ImmutableArray<double> levels,
        CancellationToken cancellationToken = default)
    {
        Rules.Require(!levels.IsDefault && levels.Length <= DisplaySettings.MaxContourLevels &&
            levels.All(double.IsFinite) && levels.Distinct().Count() == levels.Length,
            nameof(levels), "Los niveles deben ser finitos, únicos y estar dentro del límite admitido.");
        cancellationToken.ThrowIfCancellationRequested();
        var contours = ImmutableArray.CreateBuilder<PotentialContour>(levels.Length);
        foreach (var level in levels)
        {
            var segments = ImmutableArray.CreateBuilder<ContourSegment>();
            var unique = new HashSet<ContourSegment>();
            var samples = grid.Samples;
            var geometry = samples.Geometry;
            for (var j = 0; j < geometry.Rows - 1; j++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                for (var i = 0; i < geometry.Columns - 1; i++)
                {
                    if (grid.IsCellExcluded(i, j))
                        continue;
                    var a = samples[i, j].Value!.Value;
                    var b = samples[i + 1, j].Value!.Value;
                    var c = samples[i + 1, j + 1].Value!.Value;
                    var d = samples[i, j + 1].Value!.Value;
                    var corners = (a >= level ? 1 : 0) | (b >= level ? 2 : 0) |
                        (c >= level ? 4 : 0) | (d >= level ? 8 : 0);
                    if (corners is 0 or 15)
                        continue;

                    var x0 = geometry.X[i];
                    var x1 = geometry.X[i + 1];
                    var y0 = geometry.Y[j];
                    var y1 = geometry.Y[j + 1];
                    var va = Offset(a, level);
                    var vb = Offset(b, level);
                    var vc = Offset(c, level);
                    var vd = Offset(d, level);
                    switch (corners)
                    {
                        case 1 or 14: Add(0, 3); break;
                        case 2 or 13: Add(0, 1); break;
                        case 3 or 12: Add(1, 3); break;
                        case 4 or 11: Add(1, 2); break;
                        case 6 or 9: Add(0, 2); break;
                        case 7 or 8: Add(2, 3); break;
                        case 5 or 10:
                            var determinant = va * vc - vb * vd;
                            if (determinant.IsZero)
                            {
                                // At the saddle the two isolating branches cross through the cell.
                                Add(0, 2);
                                Add(1, 3);
                            }
                            else if (determinant.AtExponent(determinant.Exponent) > 0)
                            {
                                Add(0, 1);
                                Add(2, 3);
                            }
                            else
                            {
                                Add(0, 3);
                                Add(1, 2);
                            }
                            break;
                    }

                    void Add(int first, int second)
                    {
                        var start = Crossing(first);
                        var end = Crossing(second);
                        if (start == end)
                            return;
                        if (start.X > end.X || (start.X == end.X && start.Y > end.Y))
                            (start, end) = (end, start);
                        var segment = new ContourSegment(start, end);
                        if (unique.Add(segment))
                            segments.Add(segment);
                    }

                    Vector2D Crossing(int edge) => edge switch
                    {
                        0 => new(Interpolate(x0, x1, va, vb), y0),
                        1 => new(x1, Interpolate(y0, y1, vb, vc)),
                        2 => new(Interpolate(x0, x1, vd, vc), y1),
                        _ => new(x0, Interpolate(y0, y1, va, vd))
                    };
                }
            }
            contours.Add(new(level, segments.ToImmutable()));
        }
        return contours.MoveToImmutable();
    }

    private static ScaledNumber Offset(double value, double level) =>
        ScaledNumber.FromDouble(value) - ScaledNumber.FromDouble(level);

    private static double Interpolate(double start, double end, ScaledNumber a, ScaledNumber b)
    {
        if (a.IsZero)
            return start;
        if (b.IsZero)
            return end;
        var ratio = (a / (a - b)).AtExponent(0);
        return Math.Clamp(Math.FusedMultiplyAdd(end - start, ratio, start), start, end);
    }
}
