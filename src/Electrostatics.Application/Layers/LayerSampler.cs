using System.Collections.Immutable;
using Electrostatics.Application.Scenes;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Numerics;
using Electrostatics.Core.Physics;

namespace Electrostatics.Application.Layers;

public sealed record LayerRequest(Guid RequestId, SceneSnapshot Snapshot, Viewport Viewport,
    Guid? ForceTargetId = null, Layer RequestedLayers = Layer.All, FieldLineOptions? LineOptions = null);

public sealed record LayerBatch(Guid RequestId, SceneSnapshot Snapshot, WorldBounds Bounds, Layer IncludedLayers,
    GridLayout? Grid, SampleGrid<VectorReading>? Vectors, ImmutableArray<FieldLine> Lines,
    ImmutableArray<PotentialContour> Contours, PotentialMap? Potential, ForceAnalysis? Force,
    double ReferenceFieldNewtonsPerCoulomb, double ReferenceForceNewtons)
{
    public bool Matches(SceneSnapshot current, Guid latestRequest) =>
        RequestId == latestRequest && ReferenceEquals(Snapshot, current);
}

public static class LayerSampler
{
    public static LayerBatch Generate(LayerRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.RequestId == Guid.Empty)
            throw new ArgumentException("La solicitud necesita un identificador único.", nameof(request));
        if ((request.RequestedLayers & ~Layer.All) != 0)
            throw new ArgumentOutOfRangeException(nameof(request), "Hay una capa desconocida.");

        var scene = request.Snapshot.Scene;
        var display = scene.Display;
        var layers = display.EnabledLayers & request.RequestedLayers;
        var bounds = scene.Camera.VisibleBounds(request.Viewport);
        var system = new ElectrostaticSystem(scene);
        SampleGrid<VectorReading>? vectors = null;
        ImmutableArray<FieldLine> lines = [];
        ImmutableArray<PotentialContour> contours = [];
        PotentialMap? potential = null;
        ForceAnalysis? force = null;

        if (layers.HasFlag(Layer.VectorField))
            vectors = FieldGrids.SampleVectors(system, new(bounds, display.VectorColumns, display.VectorRows), cancellationToken);

        if ((layers & (Layer.PotentialMap | Layer.Equipotentials)) != 0)
        {
            var grid = FieldGrids.SamplePotential(system, new(bounds, display.PotentialColumns, display.PotentialRows),
                cancellationToken);
            if (layers.HasFlag(Layer.Equipotentials))
                contours = Equipotentials.Extract(grid, display.ContourLevels, cancellationToken);
            if (layers.HasFlag(Layer.PotentialMap))
                potential = new(grid, new(display.PotentialMin, display.PotentialMax));
        }

        if (layers.HasFlag(Layer.FieldLines))
            lines = FieldLines.Generate(system, bounds,
                request.LineOptions ?? FieldLineOptions.ForBounds(bounds, display.SeedsPerCharge), cancellationToken);
        if (layers.HasFlag(Layer.Forces) && request.ForceTargetId is Guid target)
            force = system.AnalyzeForce(target);

        cancellationToken.ThrowIfCancellationRequested();
        return new(request.RequestId, request.Snapshot, bounds, layers,
            (layers & (Layer.Grid | Layer.Axes)) == 0 ? null : GridLayout.Calculate(scene.Camera, request.Viewport,
                display.GridTargetPixels, layers.HasFlag(Layer.Grid), layers.HasFlag(Layer.Axes)),
            vectors, lines, contours, potential, force, display.FieldScale, display.ForceScale);
    }
}
