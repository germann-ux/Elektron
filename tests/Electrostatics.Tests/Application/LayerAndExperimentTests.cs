using System.Diagnostics;
using System.Text;
using Electrostatics.Application.Exchange;
using Electrostatics.Application.Experiments;
using Electrostatics.Application.Layers;
using Electrostatics.Application.Scenes;
using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Physics;
using Xunit.Abstractions;

namespace Electrostatics.Tests.Application;

public sealed class LayerAndExperimentTests(ITestOutputHelper output)
{
    [Fact]
    public void Vf05_LayerBatchHonorsFlagsSettingsCancellationAndRevision()
    {
        var scene = ExperimentCatalog.OpenCopy("dipolo");
        var editor = new SceneEditor(scene.With(display: scene.Display with
        {
            EnabledLayers = Layer.All,
            VectorColumns = 7,
            VectorRows = 5,
            PotentialColumns = 33,
            PotentialRows = 25,
            FieldScale = 18_000,
            ForceScale = 0.008,
            SeedsPerCharge = 3
        }));
        var request = new LayerRequest(Guid.NewGuid(), editor.Snapshot, new(540, 420), scene.Charges[0].Id);
        var result = LayerSampler.Generate(request);

        Assert.True(result.Matches(editor.Snapshot, request.RequestId));
        Assert.False(result.Matches(editor.Snapshot, Guid.NewGuid()));
        Assert.Equal(Layer.All, result.IncludedLayers);
        Assert.True(result.Grid!.ShowOrigin);
        Assert.Equal(35, result.Vectors!.Values.Length);
        Assert.Equal(825, result.Potential!.Grid.Samples.Values.Length);
        Assert.Equal(editor.Snapshot.Scene.Display.ContourLevels.Length, result.Contours.Length);
        Assert.NotEmpty(result.Lines);
        Assert.Equal(18_000, result.ReferenceFieldNewtonsPerCoulomb);
        Assert.Equal(0.008, result.ReferenceForceNewtons);
        Assert.True(result.Force!.Total.Components.Value!.Value.X > 0);

        var onlyAxes = LayerSampler.Generate(request with { RequestedLayers = Layer.Axes });
        Assert.Null(onlyAxes.Vectors);
        Assert.Null(onlyAxes.Potential);
        Assert.Null(onlyAxes.Force);
        Assert.Empty(onlyAxes.Lines);
        Assert.Empty(onlyAxes.Grid!.VerticalLines);
        Assert.True(onlyAxes.Grid.ShowXAxis);
        editor.Move(scene.Charges[0].Id, new(-2, 0));
        Assert.False(result.Matches(editor.Snapshot, request.RequestId));
        Assert.Throws<OperationCanceledException>(() => LayerSampler.Generate(request, new(canceled: true)));
    }

    [Fact]
    public void VectorSampleOf400NodesReportsDesktopTiming()
    {
        var editor = new SceneEditor(Scene.Create());
        for (var i = 0; i < 10; i++)
            editor.AddCharge($"Fuente {i}", i % 2 == 0 ? 1e-6 : -1e-6, Core.Units.ChargeUnit.Coulomb, new(i / 2.0 - 2.5, 0));
        var request = new LayerRequest(Guid.NewGuid(), editor.Snapshot, new(800, 600),
            RequestedLayers: Layer.VectorField);
        LayerSampler.Generate(request);
        var timer = Stopwatch.StartNew();
        var result = LayerSampler.Generate(request);
        timer.Stop();
        output.WriteLine(FormattableString.Invariant($"Lote de 400 vectores con 10 cargas | {timer.Elapsed.TotalMilliseconds:F3} ms"));
        Assert.Equal(400, result.Vectors!.Values.Length);
    }

    [Fact]
    public void Vf06_FiveExperimentsHaveGuidesCopiesAndDeliverableFiles()
    {
        Assert.Equal(5, ExperimentCatalog.All.Length);
        foreach (var entry in ExperimentCatalog.All)
        {
            Assert.NotEmpty(entry.Guide.Objective);
            Assert.NotEmpty(entry.Guide.Prediction);
            Assert.NotEmpty(entry.Guide.Instructions);
            Assert.NotEmpty(entry.Guide.Questions);
            var first = ExperimentCatalog.OpenCopy(entry.Key);
            var second = ExperimentCatalog.OpenCopy(entry.Key);
            Assert.NotEqual(first.Id, second.Id);
            Assert.NotEqual(first.Id, entry.Original.Id);
            Assert.Equal(entry.Original.Charges.AsEnumerable(), first.Charges.AsEnumerable());
            var package = ExperimentCatalog.CreatePackage(entry.Key, first);
            Assert.Equal("application/json", package.Scene.ContentType);
            Assert.Equal(first.Id, SceneJson.Decode(package.Scene.Content).Id);
            Assert.Contains(entry.Guide.Prediction, Encoding.UTF8.GetString(package.Guide.Content));
            Assert.Contains("Preguntas de análisis", Encoding.UTF8.GetString(package.Guide.Content));
        }
        Assert.Contains("μC", ExperimentCatalog.ToolGuide);
        Assert.Contains("radianes", ExperimentCatalog.ToolGuide);
        Assert.Contains("indefinida", ExperimentCatalog.ToolGuide);
    }

    [Fact]
    public void ExperimentScenariosExhibitDocumentedRelationships()
    {
        var isolated = SystemFor("carga-aislada").MeasureProbes();
        Assert.Equal(4, isolated[0].Measurement.Total.Field.Magnitude.Value!.Value /
            isolated[1].Measurement.Total.Field.Magnitude.Value!.Value, 13);

        var equal = SystemFor("mismo-signo");
        Assert.Equal(ReadingState.Zero, equal.MeasureProbes()[0].Measurement.Total.Field.Magnitude.State);
        Assert.True(equal.AnalyzeForce(equal.ActiveCharges[0].Id).Total.Components.Value!.Value.X < 0);

        var dipole = SystemFor("dipolo");
        Assert.Equal(ReadingState.Zero, dipole.MeasureProbes()[1].Measurement.Total.Potential.State);
        Assert.True(dipole.AnalyzeForce(dipole.ActiveCharges[0].Id).Total.Components.Value!.Value.X > 0);

        var point = SystemFor("superposicion-tres").MeasureProbes()[0].Measurement;
        Assert.Equal(3, point.Contributions.Length);
        var manuallySummed = point.Contributions.Aggregate(Vector2D.Zero, (sum, next) =>
            sum + next.Sample.Field.Components.Value!.Value);
        Assert.InRange((manuallySummed - point.Total.Field.Components.Value!.Value).Length, 0, 1e-8);

        var contour = SystemFor("equipotenciales").MeasureProbes();
        Assert.Equal(contour[0].Measurement.Total.Potential, contour[1].Measurement.Total.Potential);
        Assert.True(contour[0].Measurement.Total.Potential.Value > contour[2].Measurement.Total.Potential.Value);
    }

    private static ElectrostaticSystem SystemFor(string key) => new(ExperimentCatalog.OpenCopy(key));
}
