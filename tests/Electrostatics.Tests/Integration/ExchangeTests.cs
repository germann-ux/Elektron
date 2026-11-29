using System.Globalization;
using System.IO.Compression;
using System.IO.Pipes;
using System.Text;
using System.Text.Json.Nodes;
using Electrostatics.Application.Exchange;
using Electrostatics.Application.Experiments;
using Electrostatics.Application.Scenes;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Units;
using static Electrostatics.Tests.TestScenes;

namespace Electrostatics.Tests.Integration;

public sealed class ExchangeTests
{
    [Fact]
    public async Task Vf06_JsonRoundTripPreservesAllSceneDataAndImportMakesAnUndoableCopy()
    {
        var original = ExperimentCatalog.OpenCopy("dipolo");
        var scene = original.With(camera: new(new(0.0003, 4), 72),
            display: original.Display with
            {
                ChargeUnit = ChargeUnit.Nanocoulomb, VectorColumns = 12, PotentialRows = 60,
                SnapToGrid = true, ContourLevels = [-3, 0, 5], FieldScale = 17, ForceScale = 9,
                PotentialMin = -102, PotentialMax = 92, GridTargetPixels = 56, SeedsPerCharge = 5
            });
        var bytes = SceneJson.Encode(scene);
        var restored = SceneJson.Decode(bytes);
        Assert.Equal(bytes, SceneJson.Encode(restored));
        Assert.Equal(scene.Id, restored.Id);
        Assert.Equal("dipolo", restored.ExperimentKey);
        var old = Scene.Create("Trabajo actual");
        var editor = new SceneEditor(old);
        await using var stream = new MemoryStream(bytes);
        Assert.True(await SceneJson.ImportCopyAsync(editor, stream));
        var copy = editor.Snapshot.Scene;
        Assert.Equal(scene.Charges.AsEnumerable(), copy.Charges.AsEnumerable());
        Assert.Equal(scene.Camera, copy.Camera);
        Assert.NotEqual(scene.Id, copy.Id);
        Assert.True(editor.Undo());
        Assert.Same(old, editor.Snapshot.Scene);
    }

    [Fact]
    public async Task InvalidFilesLeaveCurrentSceneAndHistoryIntact()
    {
        var scene = WithCharges(Source(1e-6, 0), Source(-1e-6, 1)).With(probes: [Sensor(2)]);
        var editor = new SceneEditor(scene);
        var before = editor.Snapshot;

        foreach (var (change, error) in new (Action<JsonObject> Change, SceneFormatError Error)[]
        {
            (node => node["schemaVersion"] = 2, SceneFormatError.UnsupportedVersion),
            (node => node["units"]!["position"] = "cm", SceneFormatError.InvalidData),
            (node => node["display"]!["chargeUnit"] = "mA", SceneFormatError.InvalidData),
            (node => node["camera"]!["pixelsPerMeter"] = 0, SceneFormatError.InvalidData),
            (node => node["charges"]![1]!["position"]!["x"] = 0, SceneFormatError.InvalidData),
            (node => node["probes"]![0]!["id"] = scene.Charges[0].Id.ToString(), SceneFormatError.InvalidData),
            (node => node["charges"]![0]!["coulombs"] = "NaN", SceneFormatError.InvalidJson),
            (node => node["charges"]![0]!["position"] = null, SceneFormatError.InvalidJson),
            (node => node["probes"]![0] = null, SceneFormatError.InvalidData),
            (node => node["unknown"] = 0, SceneFormatError.InvalidJson),
            (node => node.Remove("camera"), SceneFormatError.InvalidJson),
            (node => node.Remove("experimentKey"), SceneFormatError.InvalidJson)
        })
        {
            var node = JsonNode.Parse(SceneJson.Encode(scene))!.AsObject();
            change(node);
            await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(node.ToJsonString()));
            var exception = await Assert.ThrowsAsync<SceneFormatException>(() => SceneJson.ImportCopyAsync(editor, stream));
            Assert.Equal(error, exception.Error);
            Assert.Same(before, editor.Snapshot);
            Assert.False(editor.CanUndo);
        }
    }

    [Fact]
    public async Task JsonRejectsDuplicateKeysOutOfRangeNumbersEntityLimitsAndOversizedStreams()
    {
        var scene = WithCharges(Source(1, 0));
        var json = Encoding.UTF8.GetString(SceneJson.Encode(scene));
        var duplicate = json.Replace("\"schemaVersion\": 1,", "\"schemaVersion\": 1, \"schemaVersion\": 1,");
        Assert.Equal(SceneFormatError.InvalidJson,
            Assert.Throws<SceneFormatException>(() => SceneJson.Decode(Encoding.UTF8.GetBytes(duplicate))).Error);
        foreach (var value in new[] { "1e10000", "-1e-10000" })
        {
            var outOfRange = json.Replace("\"coulombs\": 1,", $"\"coulombs\": {value},");
            var error = Assert.Throws<SceneFormatException>(() => SceneJson.Decode(Encoding.UTF8.GetBytes(outOfRange)));
            Assert.Equal(SceneFormatError.InvalidData, error.Error);
            Assert.Equal("$.charges[0].coulombs", error.Parameter);
        }
        Assert.Equal(SceneFormatError.InvalidJson,
            Assert.Throws<SceneFormatException>(() => SceneJson.Decode("{"u8.ToArray())).Error);
        var invalidUtf8 = Encoding.UTF8.GetBytes(json.Replace("\"Verificaci", "\"XYZVerificaci"));
        var offset = invalidUtf8.AsSpan().IndexOf("XYZ"u8);
        Assert.True(offset >= 0);
        invalidUtf8[offset] = 0xff;
        Assert.Equal(SceneFormatError.InvalidJson,
            Assert.Throws<SceneFormatException>(() => SceneJson.Decode(invalidUtf8)).Error);
        var bom = new byte[] { 0xef, 0xbb, 0xbf }.Concat(SceneJson.Encode(scene)).ToArray();
        Assert.Equal(scene.Id, SceneJson.Decode(bom).Id);
        var node = JsonNode.Parse(SceneJson.Encode(scene))!.AsObject();
        node["charges"] = new JsonArray(Enumerable.Range(0, Scene.MaxCharges + 1)
            .Select(_ => node["charges"]![0]!.DeepClone()).ToArray());
        var tooMany = Assert.Throws<SceneFormatException>(() => SceneJson.Decode(Encoding.UTF8.GetBytes(node.ToJsonString())));
        Assert.Equal("charges", tooMany.Parameter);

        var limit = new byte[SceneJson.MaxBytes];
        var encoded = SceneJson.Encode(scene);
        encoded.CopyTo(limit, 0);
        limit.AsSpan(encoded.Length).Fill((byte)' ');
        using var exact = new MemoryStream(limit);
        Assert.Equal(scene.Id, (await SceneJson.ReadAsync(exact)).Id);
        byte[] tooLarge = new byte[SceneJson.MaxBytes + 1];
        Assert.Equal(SceneFormatError.TooLarge, Assert.Throws<SceneFormatException>(() => SceneJson.Decode(tooLarge)).Error);
        using var compressed = new MemoryStream();
        await using (var writer = new GZipStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
            await writer.WriteAsync(tooLarge);
        compressed.Position = 0;
        await using var reader = new GZipStream(compressed, CompressionMode.Decompress);
        Assert.False(reader.CanSeek);
        Assert.Equal(SceneFormatError.TooLarge,
            (await Assert.ThrowsAsync<SceneFormatException>(() => SceneJson.ReadAsync(reader))).Error);
    }

    [Fact]
    public async Task CancelledImportDoesNotReplaceScene()
    {
        var editor = new SceneEditor(Scene.Create());
        var snapshot = editor.Snapshot;
        await using var stream = new MemoryStream(SceneJson.Encode(Scene.Create()));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => SceneJson.ImportCopyAsync(editor, stream, new(canceled: true)));
        Assert.Same(snapshot, editor.Snapshot);
    }

    [Fact]
    public async Task ConcurrentEditWinsOverAnImportStillReadingItsStream()
    {
        var editor = new SceneEditor(Scene.Create());
        var name = $"electrostatics-{Guid.NewGuid():N}";
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var sink = new NamedPipeServerStream(name, PipeDirection.Out, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous);
        await using var source = new NamedPipeClientStream(".", name, PipeDirection.In, PipeOptions.Asynchronous);
        await Task.WhenAll(sink.WaitForConnectionAsync(timeout.Token), source.ConnectAsync(timeout.Token));

        var import = SceneJson.ImportCopyAsync(editor, source, timeout.Token);
        editor.Rename("Edición durante la importación");
        var snapshot = editor.Snapshot;
        await sink.WriteAsync(SceneJson.Encode(Scene.Create("Archivo importado")), timeout.Token);
        await sink.DisposeAsync();
        Assert.False(await import);
        Assert.Same(snapshot, editor.Snapshot);
    }

    [Fact]
    public void CsvExportsDirectReadingsWithUnitsStatesAndInvariantEscaping()
    {
        var source = Source(1e-6, 0);
        var scene = WithCharges(source).With(probes: [Sensor(1.5, 0, " \"A\", medida"), Sensor(0, 0, "=2+2")]);
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-MX");
            var raw = Encoding.UTF8.GetString(ProbeCsv.Encode(scene));
            var rows = raw.Split("\r\n");
            Assert.Contains("ex_N_per_C", rows[0]);
            Assert.Contains("potential_V", rows[0]);
            Assert.Contains("direction_rad", rows[0]);
            Assert.Contains(",\" \"\"A\"\", medida\",1.5,0,", rows[1]);
            Assert.Contains($",\"'=2+2\",0,0,,Undefined,,Undefined,,Undefined,,Undefined,,Undefined", rows[2]);
            Assert.DoesNotContain("NaN", raw);
            Assert.DoesNotContain("Infinity", raw);
            Assert.Equal("", rows[3]);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }

        var extreme = WithCharges(Source(double.Epsilon, 0)).With(probes: [Sensor(double.Epsilon)]);
        Assert.Contains(",,OutOfRange,0,Zero,,OutOfRange,0,Valid,", Encoding.UTF8.GetString(ProbeCsv.Encode(extreme)));
        var empty = Scene.Create().With(probes: [Sensor(1)]);
        Assert.Contains(",0,Zero,0,Zero,0,Zero,,Undefined,0,Zero", Encoding.UTF8.GetString(ProbeCsv.Encode(empty)));
    }
}
