using System.Collections.Immutable;
using Electrostatics.Application.Layers;
using Electrostatics.Application.Scenes;
using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Numerics;
using Electrostatics.Core.Physics;

namespace Electrostatics.App.Interop;

public sealed record CanvasFrame(long Revision, Guid? SelectedId, CanvasCamera Camera, CanvasMarker[] Markers)
{
    public static CanvasFrame From(SceneSnapshot snapshot, Guid? selected)
    {
        var scene = snapshot.Scene;
        var activePositions = scene.Charges.Where(q => q.Coulombs != 0).Select(q => q.Position).ToHashSet();
        return new(snapshot.Revision, selected, new(CanvasPoint.From(scene.Camera.Center), scene.Camera.PixelsPerMeter),
            scene.Charges.Select(q => new CanvasMarker(q.Id, q.Label, CanvasPoint.From(q.Position), Math.Sign(q.Coulombs)))
                .Concat(scene.Probes.Select(p => new CanvasMarker(p.Id, p.Label, CanvasPoint.From(p.Position), null,
                    activePositions.Contains(p.Position)))).ToArray());
    }
}

public sealed record CanvasPoint(double X, double Y)
{
    public static CanvasPoint From(Vector2D point) => new(point.X, point.Y);
}

public sealed record CanvasCamera(CanvasPoint Center, double Scale);
public sealed record CanvasMarker(Guid Id, string Label, CanvasPoint Position, int? Sign, bool Singular = false);
public sealed record CanvasArrow(CanvasPoint Origin, double? Direction, double? Magnitude, string? Label = null);
public sealed record CanvasLine(CanvasPoint[] Points, bool Reverse);
public sealed record CanvasContour(double Volts, CanvasPoint[] Endpoints);
public sealed record CanvasPotential(WorldBounds Bounds, int Columns, int Rows, double?[] Values, ImmutableArray<bool> Excluded);
public sealed record CanvasGrid(double Spacing, ImmutableArray<double> Vertical, ImmutableArray<double> Horizontal,
    bool XAxis, bool YAxis, bool Origin);
public sealed record CanvasLayers(long Revision, int Mask, CanvasGrid? Grid, CanvasArrow[] Vectors, CanvasLine[] Lines,
    CanvasContour[] Contours, CanvasPotential? Potential, CanvasArrow? Force, CanvasArrow[] Contributions,
    double FieldScale, double ForceScale)
{
    public static CanvasLayers From(LayerBatch batch)
    {
        var scene = batch.Snapshot.Scene;
        var grid = batch.Grid;
        var vectors = batch.Vectors;
        var potential = batch.Potential;
        var force = batch.Force;
        var target = force is null ? null : scene.Charges.First(q => q.Id == force.TargetId);
        return new(batch.Snapshot.Revision, (int)batch.IncludedLayers,
            grid is null ? null : new(grid.SpacingMeters, grid.VerticalLines, grid.HorizontalLines,
                grid.ShowXAxis, grid.ShowYAxis, grid.ShowOrigin),
            vectors is null ? [] : vectors.Values.Select((reading, i) => Arrow(
                vectors.Geometry.Position(i % vectors.Geometry.Columns, i / vectors.Geometry.Columns), reading)).ToArray(),
            batch.Lines.Select(line => new CanvasLine(line.Points.Select(CanvasPoint.From).ToArray(),
                line.Sense == FieldLineSense.AgainstField)).ToArray(),
            batch.Contours.Select(contour => new CanvasContour(contour.Volts, contour.Segments
                .SelectMany(segment => new[] { CanvasPoint.From(segment.Start), CanvasPoint.From(segment.End) }).ToArray())).ToArray(),
            potential is null ? null : new(potential.Grid.Samples.Geometry.Bounds, potential.Grid.Samples.Geometry.Columns,
                potential.Grid.Samples.Geometry.Rows, potential.Grid.Samples.Values.Select(potential.Scale.Normalize).ToArray(),
                potential.Grid.ExcludedCells),
            target is null || force is null ? null : Arrow(target.Position, force.Total),
            target is null || force is null ? [] : force.Contributions.Select(item => Arrow(target.Position, item.Force,
                scene.Charges.First(q => q.Id == item.SourceId).Label)).ToArray(),
            batch.ReferenceFieldNewtonsPerCoulomb, batch.ReferenceForceNewtons);
    }

    private static CanvasArrow Arrow(Vector2D origin, VectorReading reading, string? label = null) =>
        new(CanvasPoint.From(origin), reading.DirectionRadians.Value, reading.Magnitude.Value, label);
}
