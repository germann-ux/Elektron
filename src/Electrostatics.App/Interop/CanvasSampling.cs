using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Electrostatics.Application.Exchange;
using Electrostatics.Application.Layers;
using Electrostatics.Application.Scenes;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Validation;

namespace Electrostatics.App.Interop;

public static partial class CanvasSampling
{
    public static readonly Layer[] Groups = [Layer.Grid | Layer.Axes | Layer.VectorField | Layer.Forces,
        Layer.Equipotentials | Layer.PotentialMap, Layer.FieldLines];

    // Each worker job borrows a serialized snapshot. It never writes to the editor or the library.
    public static string Encode(Scene scene) => Encoding.UTF8.GetString(SceneJson.Encode(scene));

    [JSExport]
    [SupportedOSPlatform("browser")]
    public static string Sample(string sceneJson, int group, double revision, double width, double height, string? target)
    {
        var snapshot = new SceneSnapshot(SceneJson.Decode(Encoding.UTF8.GetBytes(sceneJson)), (long)revision);
        var result = Sample(snapshot, (Layer)group, new(width, height), Guid.TryParse(target, out var id) ? id : null, default);
        return JsonSerializer.Serialize(result, SamplingJsonContext.Default.CanvasSample);
    }

    public static CanvasSample Sample(SceneSnapshot snapshot, Layer group, Viewport viewport, Guid? target, CancellationToken token)
    {
        if ((group & snapshot.Scene.Display.EnabledLayers) == Layer.None)
            return new(null);
        try
        {
            var request = new LayerRequest(Guid.NewGuid(), snapshot, viewport, target, group);
            return new(CanvasLayers.From(LayerSampler.Generate(request, token)));
        }
        catch (SceneValidationException error)
        {
            return new(null, error.Message);
        }
    }
}

public sealed record CanvasSample(CanvasLayers? Layers, string? Error = null);

[JsonSerializable(typeof(CanvasSample))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
internal partial class SamplingJsonContext : JsonSerializerContext;
