using System.Buffers;
using System.Text;
using System.Text.Json;
using Electrostatics.Application.Scenes;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Validation;

namespace Electrostatics.Application.Exchange;

public enum SceneFormatError { TooLarge, InvalidJson, UnsupportedVersion, InvalidData }

public sealed class SceneFormatException(SceneFormatError error, string? parameter, string message, Exception? inner = null)
    : FormatException(message, inner)
{
    public SceneFormatError Error { get; } = error;
    public string? Parameter { get; } = parameter;
}

public static class SceneJson
{
    public const int MaxBytes = 2 * 1024 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    internal static readonly JsonDocumentOptions DocumentOptions = new() { MaxDepth = 24 };

    public static byte[] Encode(Scene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        return JsonSerializer.SerializeToUtf8Bytes(SceneData.From(scene), ExchangeJsonContext.Default.SceneData);
    }

    public static Scene Decode(ReadOnlyMemory<byte> utf8)
    {
        if (utf8.Length > MaxBytes)
            throw SizeError();

        try
        {
            if (utf8.Span.StartsWith("\uFEFF"u8))
                utf8 = utf8[3..];
            StrictUtf8.GetCharCount(utf8.Span);
            using var document = JsonDocument.Parse(utf8, DocumentOptions);
            var root = document.RootElement;
            ValidateTokens(root);
            CheckVersion(root, Scene.SchemaVersion, "escena");
            return root.Deserialize(ExchangeJsonContext.Default.SceneData)!.ToScene();
        }
        catch (JsonException error)
        {
            throw new SceneFormatException(SceneFormatError.InvalidJson, error.Path,
                "El JSON de la escena es inválido o no cumple el esquema.", error);
        }
        catch (DecoderFallbackException error)
        {
            throw new SceneFormatException(SceneFormatError.InvalidJson, null, "El archivo contiene UTF-8 inválido.", error);
        }
        catch (SceneValidationException error)
        {
            throw new SceneFormatException(SceneFormatError.InvalidData, error.ParamName, error.Message, error);
        }
    }

    public static async Task<Scene> ReadAsync(Stream source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        if (source.CanSeek && source.Length - source.Position > MaxBytes)
            throw SizeError();

        using var data = new MemoryStream();
        var buffer = ArrayPool<byte>.Shared.Rent(16 * 1024);
        try
        {
            while (true)
            {
                var count = (int)Math.Min(buffer.Length, MaxBytes + 1L - data.Length);
                var read = await source.ReadAsync(buffer.AsMemory(0, count), cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (read == 0)
                    return Decode(data.GetBuffer().AsMemory(0, (int)data.Length));
                if (data.Length + read > MaxBytes)
                    throw SizeError();
                data.Write(buffer, 0, read);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public static async Task<bool> ImportCopyAsync(SceneEditor editor, Stream source,
        CancellationToken cancellationToken = default)
    {
        var original = editor.Snapshot;
        var scene = (await ReadAsync(source, cancellationToken)).Copy();
        cancellationToken.ThrowIfCancellationRequested();
        return editor.TryReplace(original, scene);
    }

    internal static void CheckVersion(JsonElement root, int supported, string kind)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("schemaVersion", out var version) ||
            version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number))
            throw new SceneFormatException(SceneFormatError.InvalidJson, "schemaVersion",
                $"El documento de {kind} necesita una versión de esquema entera.");
        if (number != supported)
            throw new SceneFormatException(SceneFormatError.UnsupportedVersion, "schemaVersion",
                $"La versión {number} de {kind} no es compatible.");
    }

    internal static void ValidateTokens(JsonElement node, string path = "$")
    {
        if (node.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in node.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new SceneFormatException(SceneFormatError.InvalidJson, property.Name,
                        $"La propiedad {property.Name} está duplicada.");
                ValidateTokens(property.Value, $"{path}.{property.Name}");
            }
        }
        else if (node.ValueKind == JsonValueKind.Array)
        {
            var index = 0;
            foreach (var element in node.EnumerateArray())
                ValidateTokens(element, $"{path}[{index++}]");
        }
        else if (node.ValueKind == JsonValueKind.Number &&
            (!node.TryGetDouble(out var number) || !double.IsFinite(number) ||
            (number == 0 && HasNonzeroSignificand(node.GetRawText()))))
        {
            throw new SceneFormatException(SceneFormatError.InvalidData, path,
                "Hay un número fuera del rango representable con doble precisión.");
        }
    }

    private static bool HasNonzeroSignificand(string token)
    {
        foreach (var character in token)
        {
            if (character is 'e' or 'E')
                return false;
            if (character is >= '1' and <= '9')
                return true;
        }
        return false;
    }

    private static SceneFormatException SizeError() =>
        new(SceneFormatError.TooLarge, null, "El archivo de escena supera 2 MiB.");
}
