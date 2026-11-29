using System.Collections.Immutable;
using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Physics;
using Electrostatics.Core.Validation;

namespace Electrostatics.Core.Numerics;

public sealed class GridGeometry
{
    public GridGeometry(WorldBounds bounds, int columns, int rows)
    {
        bounds.Validate();
        DisplaySettings.ValidateDimension(columns, nameof(columns));
        DisplaySettings.ValidateDimension(rows, nameof(rows));
        Bounds = bounds;
        X = Axis(bounds.MinX, bounds.MaxX, columns);
        Y = Axis(bounds.MinY, bounds.MaxY, rows);
    }

    public WorldBounds Bounds { get; }
    public ImmutableArray<double> X { get; }
    public ImmutableArray<double> Y { get; }
    public int Columns => X.Length;
    public int Rows => Y.Length;
    public Vector2D Position(int column, int row) => new(X[column], Y[row]);

    private static ImmutableArray<double> Axis(double min, double max, int count)
    {
        var values = ImmutableArray.CreateBuilder<double>(count);
        values.Add(min);
        var intervals = count - 1;
        var width = max - min;
        var step = width / intervals;
        for (var i = 1; i < intervals; i++)
        {
            var fromEnd = intervals - i;
            var value = i == fromEnd ? min + width / 2 :
                i < fromEnd ? Math.FusedMultiplyAdd(i, step, min) : Math.FusedMultiplyAdd(-fromEnd, step, max);
            values.Add(value);
        }
        values.Add(max);
        for (var i = 1; i < count; i++)
            Rules.Require(values[i] > values[i - 1], nameof(count),
                "La precisión de las coordenadas no permite separar las muestras de la retícula.");
        return values.MoveToImmutable();
    }
}

public sealed class SampleGrid<T> where T : struct
{
    internal SampleGrid(GridGeometry geometry, ImmutableArray<T> values) => (Geometry, Values) = (geometry, values);
    public GridGeometry Geometry { get; }
    public ImmutableArray<T> Values { get; }

    public T this[int column, int row]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)column, (uint)Geometry.Columns, nameof(column));
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)row, (uint)Geometry.Rows, nameof(row));
            return Values[row * Geometry.Columns + column];
        }
    }
}

public sealed record PotentialScale
{
    public PotentialScale(double minVolts, double maxVolts)
    {
        Rules.Require(double.IsFinite(minVolts) && minVolts < 0, nameof(minVolts), "El mínimo debe ser finito y negativo.");
        Rules.Require(double.IsFinite(maxVolts) && maxVolts > 0, nameof(maxVolts), "El máximo debe ser finito y positivo.");
        (MinVolts, MaxVolts) = (minVolts, maxVolts);
    }

    public double MinVolts { get; }
    public double MaxVolts { get; }

    public double? Normalize(Reading<double> potential) =>
        potential.Value is double value ? Math.Clamp(value < 0 ? value / -MinVolts : value / MaxVolts, -1, 1) : null;
}

public sealed class PotentialGrid
{
    internal PotentialGrid(SampleGrid<Reading<double>> samples, ImmutableArray<bool> excludedCells) =>
        (Samples, ExcludedCells) = (samples, excludedCells);

    public SampleGrid<Reading<double>> Samples { get; }
    public ImmutableArray<bool> ExcludedCells { get; }

    public bool IsCellExcluded(int column, int row)
    {
        var geometry = Samples.Geometry;
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)column, (uint)(geometry.Columns - 1), nameof(column));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)row, (uint)(geometry.Rows - 1), nameof(row));
        return ExcludedCells[row * (geometry.Columns - 1) + column];
    }
}

public sealed record PotentialMap(PotentialGrid Grid, PotentialScale Scale);

public static class FieldGrids
{
    public static SampleGrid<VectorReading> SampleVectors(ElectrostaticSystem system, GridGeometry geometry,
        CancellationToken cancellationToken = default) =>
        Sample(geometry, point => system.SampleAt(point).Field, cancellationToken);

    public static PotentialGrid SamplePotential(ElectrostaticSystem system, GridGeometry geometry,
        CancellationToken cancellationToken = default)
    {
        var samples = Sample(geometry, point => system.SampleAt(point).Potential, cancellationToken);
        var mask = ImmutableArray.CreateBuilder<bool>((geometry.Columns - 1) * (geometry.Rows - 1));
        for (var row = 0; row < geometry.Rows - 1; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var column = 0; column < geometry.Columns - 1; column++)
            {
                var min = geometry.Position(column, row);
                var max = geometry.Position(column + 1, row + 1);
                var cell = new WorldBounds(min.X, min.Y, max.X, max.Y);
                var excluded = samples[column, row].Value is null || samples[column + 1, row].Value is null ||
                    samples[column + 1, row + 1].Value is null || samples[column, row + 1].Value is null;
                mask.Add(excluded || system.ActiveCharges.Any(charge => cell.Contains(charge.Position)));
            }
        }

        return new(samples, mask.MoveToImmutable());
    }

    private static SampleGrid<T> Sample<T>(GridGeometry geometry, Func<Vector2D, T> evaluate, CancellationToken token)
        where T : struct
    {
        var values = ImmutableArray.CreateBuilder<T>(geometry.Columns * geometry.Rows);
        for (var row = 0; row < geometry.Rows; row++)
        {
            token.ThrowIfCancellationRequested();
            for (var column = 0; column < geometry.Columns; column++)
                values.Add(evaluate(geometry.Position(column, row)));
        }

        return new(geometry, values.MoveToImmutable());
    }
}
