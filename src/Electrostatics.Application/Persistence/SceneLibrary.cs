using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Electrostatics.Application.Exchange;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Validation;

namespace Electrostatics.Application.Persistence;

public sealed record SavedScene(Guid Id, string Name);

public sealed class SceneLibrary(IWorkspaceStore store)
{
    public const int WorkspaceSchemaVersion = 1;
    public const int MaxWorkspaceBytes = 32 * 1024 * 1024;
    private const int MaxWriteAttempts = 8;
    private static readonly Workspace Empty = new([], null);

    public async Task<ImmutableArray<SavedScene>> ListAsync(CancellationToken cancellationToken = default)
    {
        var workspace = await ReadAsync(cancellationToken);
        return workspace.Saved.OrderBy(scene => scene.Name, StringComparer.OrdinalIgnoreCase).ThenBy(scene => scene.Id)
            .Select(scene => new SavedScene(scene.Id, scene.Name)).ToImmutableArray();
    }

    public async Task<Scene> OpenAsync(Guid id, CancellationToken cancellationToken = default) =>
        Find((await ReadAsync(cancellationToken)).Saved, id);

    public Task SaveAsync(Scene scene, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scene);
        return UpdateAsync(workspace =>
        {
            var index = IndexOf(workspace.Saved, scene.Id);
            var saved = index == -1 ? workspace.Saved.Add(scene) : workspace.Saved.SetItem(index, scene);
            return workspace with { Saved = saved };
        }, cancellationToken);
    }

    public Task RenameAsync(Guid id, string name, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(name);
        return UpdateAsync(workspace =>
        {
            var scene = Find(workspace.Saved, id);
            var recovery = workspace.Recovery?.Id == id ? workspace.Recovery.With(name: name) : workspace.Recovery;
            return new(workspace.Saved.Replace(scene, scene.With(name: name)), recovery);
        }, cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, bool confirmed, CancellationToken cancellationToken = default)
    {
        if (!confirmed)
            return false;
        await UpdateAsync(workspace =>
        {
            var scene = Find(workspace.Saved, id);
            var recovery = workspace.Recovery?.Id == id ? null : workspace.Recovery;
            return new(workspace.Saved.Remove(scene), recovery);
        }, cancellationToken);
        return true;
    }

    public async Task<Scene?> ReadRecoveryAsync(CancellationToken cancellationToken = default) =>
        (await ReadAsync(cancellationToken)).Recovery;

    public Task SaveRecoveryAsync(Scene scene, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scene);
        return UpdateAsync(workspace => workspace with { Recovery = scene }, cancellationToken);
    }

    public Task DiscardRecoveryAsync(CancellationToken cancellationToken = default) =>
        UpdateAsync(workspace => workspace with { Recovery = null }, cancellationToken);

    private async Task<Workspace> ReadAsync(CancellationToken token) => Parse(await store.ReadAsync(token));

    private async Task UpdateAsync(Func<Workspace, Workspace> change, CancellationToken token)
    {
        for (var i = 0; i < MaxWriteAttempts; i++)
        {
            token.ThrowIfCancellationRequested();
            var original = await store.ReadAsync(token);
            var next = change(Parse(original));
            var document = new WorkspaceData(WorkspaceSchemaVersion, next.Saved.Select(SceneData.From).ToArray(),
                next.Recovery is null ? null : SceneData.From(next.Recovery));
            var value = JsonSerializer.Serialize(document, ExchangeJsonContext.Default.WorkspaceData);
            if (Encoding.UTF8.GetByteCount(value) > MaxWorkspaceBytes)
                throw new WorkspaceStorageException(WorkspaceStorageError.QuotaExceeded,
                    "La biblioteca local supera el límite de 32 MiB.");
            if (await store.TryWriteAsync(original, value, token))
                return;
        }
        throw new WorkspaceStorageException(WorkspaceStorageError.Conflict,
            "Otro proceso está modificando la biblioteca. Vuelve a intentar el guardado.");
    }

    private static Workspace Parse(string? payload)
    {
        if (payload is null)
            return Empty;
        try
        {
            if (Encoding.UTF8.GetByteCount(payload) > MaxWorkspaceBytes)
                throw new InvalidDataException("El tamaño del almacenamiento excede el límite admitido.");
            using var document = JsonDocument.Parse(payload, SceneJson.DocumentOptions);
            var root = document.RootElement;
            SceneJson.ValidateTokens(root);
            SceneJson.CheckVersion(root, WorkspaceSchemaVersion, "biblioteca");
            var data = root.Deserialize(ExchangeJsonContext.Default.WorkspaceData)!;
            var scenes = data.Saved.Select(entry => entry is null
                ? throw new InvalidDataException("Se esperaba una escena guardada.") : entry.ToScene()).ToImmutableArray();
            if (scenes.Select(scene => scene.Id).Distinct().Count() != scenes.Length)
                throw new InvalidDataException("Hay identificadores de escena duplicados en la biblioteca.");
            return new(scenes, data.Recovery?.ToScene());
        }
        catch (Exception error) when (error is JsonException or SceneFormatException or SceneValidationException or InvalidDataException)
        {
            throw new WorkspaceStorageException(WorkspaceStorageError.Corrupt,
                "La biblioteca local tiene un formato incompatible o corrupto. Se conservó el contenido almacenado.", error);
        }
    }

    private static int IndexOf(ImmutableArray<Scene> scenes, Guid id)
    {
        for (var i = 0; i < scenes.Length; i++)
            if (scenes[i].Id == id)
                return i;
        return -1;
    }

    private static Scene Find(ImmutableArray<Scene> scenes, Guid id)
    {
        var index = IndexOf(scenes, id);
        return index < 0 ? throw new KeyNotFoundException($"No se encontró la escena {id}.") : scenes[index];
    }

    private sealed record Workspace(ImmutableArray<Scene> Saved, Scene? Recovery);
}
