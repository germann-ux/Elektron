using System.Text;
using Electrostatics.Application.Exchange;
using Electrostatics.Application.Experiments;
using Electrostatics.Application.Persistence;
using Electrostatics.Application.Scenes;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Units;
using Electrostatics.Infrastructure.Persistence;

namespace Electrostatics.Tests.Integration;

public sealed class WorkspaceTests : IDisposable
{
    private readonly DirectoryInfo home = Directory.CreateTempSubdirectory("elektrostatica-tests-");
    private string WorkspacePath => Path.Combine(home.FullName, "laboratorio.json");
    private SceneLibrary Library() => new(new FileWorkspaceStore(WorkspacePath));

    [Fact]
    public async Task Vf06_SaveOpenRenameDeleteAndRecoveryPersistAcrossLibraryInstances()
    {
        var library = Library();
        Assert.Empty(await library.ListAsync());
        Assert.Null(await library.ReadRecoveryAsync());
        var saved = ExperimentCatalog.OpenCopy("carga-aislada");
        var other = Scene.Create("Trabajo independiente");
        await library.SaveAsync(saved);
        await library.SaveAsync(other);
        await library.SaveRecoveryAsync(saved.With(name: "Borrador activo"));
        Assert.Equal(2, (await Library().ListAsync()).Length);
        Assert.Equal(SceneJson.Encode(saved), SceneJson.Encode(await Library().OpenAsync(saved.Id)));
        Assert.Equal("Borrador activo", (await Library().ReadRecoveryAsync())!.Name);
        await Library().RenameAsync(saved.Id, "Experiencia editada");
        Assert.Equal("Experiencia editada", (await library.OpenAsync(saved.Id)).Name);
        Assert.Equal("Experiencia editada", (await library.ReadRecoveryAsync())!.Name);
        Assert.False(await library.DeleteAsync(saved.Id, confirmed: false));
        Assert.True(await library.DeleteAsync(saved.Id, confirmed: true));
        Assert.Null(await Library().ReadRecoveryAsync());
        Assert.Equal(other.Id, Assert.Single(await Library().ListAsync()).Id);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => library.OpenAsync(saved.Id));
    }

    [Fact]
    public async Task AutoSaveReportsLatestRevisionAndRecoversAfterReopenWithoutOverwritingSavedCopy()
    {
        var saved = ExperimentCatalog.OpenCopy("dipolo");
        var library = Library();
        await library.SaveAsync(saved);
        await library.SaveRecoveryAsync(saved.With(name: "Recuperación anterior"));
        var editor = new SceneEditor(Scene.Create());
        await using var auto = new SceneAutosave(editor, library);
        Assert.Equal(AutosaveState.Idle, auto.Status.State);
        Assert.Equal("Recuperación anterior", (await library.ReadRecoveryAsync())!.Name);
        editor.Open(saved);
        editor.Rename("Edición uno");
        editor.AddProbe("Medición adicional", new(1.5, 1));
        editor.Rename("Edición final");
        Assert.Equal(AutosaveState.Pending, auto.Status.State);
        var status = await auto.WaitForIdleAsync();

        Assert.Equal(AutosaveState.Saved, status.State);
        Assert.Equal(editor.Snapshot.Revision, status.Revision);
        Assert.Equal(SceneJson.Encode(editor.Snapshot.Scene), SceneJson.Encode((await Library().ReadRecoveryAsync())!));
        Assert.Equal(SceneJson.Encode(saved), SceneJson.Encode(await Library().OpenAsync(saved.Id)));
        await library.DiscardRecoveryAsync();
        Assert.Null(await Library().ReadRecoveryAsync());
    }

    [Fact]
    public async Task ResetAfterStorageRoundTripRestoresTemplateAndOnlyChangesActiveScene()
    {
        var editor = new SceneEditor(ExperimentCatalog.OpenCopy("dipolo"));
        var id = editor.Snapshot.Scene.Id;
        editor.Move(editor.Snapshot.Scene.Charges[0].Id, new(-3, 2));
        editor.AddCharge("Otra fuente", 2, ChargeUnit.Nanocoulomb, new(3, 5));
        editor.Rename("Mi versión");
        editor.Pan(new(10, 20), new(800, 600));

        var saved = editor.Snapshot.Scene;
        var other = Scene.Create("Otro trabajo");
        var library = Library();
        await library.SaveAsync(saved);
        await library.SaveAsync(other);
        editor.Open(await Library().OpenAsync(id));
        Assert.True(ExperimentCatalog.Reset(editor));
        var restored = editor.Snapshot.Scene;
        var original = ExperimentCatalog.Get("dipolo").Original;
        Assert.Equal(id, restored.Id);
        Assert.Equal(original.Name, restored.Name);
        Assert.Equal(original.Camera, restored.Camera);
        Assert.Equal(original.Charges.AsEnumerable(), restored.Charges.AsEnumerable());
        Assert.Equal(SceneJson.Encode(saved), SceneJson.Encode(await Library().OpenAsync(id)));
        Assert.Equal(SceneJson.Encode(other), SceneJson.Encode(await Library().OpenAsync(other.Id)));
        Assert.True(editor.Undo());
        Assert.Equal(saved.Name, editor.Snapshot.Scene.Name);
        Assert.Equal(saved.Camera, editor.Snapshot.Scene.Camera);
    }

    [Fact]
    public async Task CorruptWorkspaceRemainsUnmodifiedAndAutosaveCanRetryAfterRepair()
    {
        var library = Library();
        var scene = Scene.Create("Conservar");
        await library.SaveAsync(scene);
        var original = await File.ReadAllBytesAsync(WorkspacePath);
        var corrupted = Encoding.UTF8.GetBytes("{\"schemaVersion\":35}");
        await File.WriteAllBytesAsync(WorkspacePath, corrupted);
        var editor = new SceneEditor(scene);
        await using var auto = new SceneAutosave(editor, library);
        editor.Rename("Pendiente");
        var failed = await auto.WaitForIdleAsync();
        Assert.Equal(AutosaveState.Failed, failed.State);
        Assert.Equal(WorkspaceStorageError.Corrupt, failed.Error!.Error);
        Assert.Equal(corrupted, await File.ReadAllBytesAsync(WorkspacePath));
        await File.WriteAllBytesAsync(WorkspacePath, original);
        Assert.Equal(AutosaveState.Saved, (await auto.SaveNowAsync()).State);
        Assert.Equal("Pendiente", (await Library().ReadRecoveryAsync())!.Name);
        Assert.Equal(scene.Name, (await Library().OpenAsync(scene.Id)).Name);
    }

    [Fact]
    public async Task InvalidImportDoesNotTouchPublishedLibraryOrRecovery()
    {
        var editor = new SceneEditor(ExperimentCatalog.OpenCopy("carga-aislada"));
        var active = editor.Snapshot;
        var library = Library();
        await library.SaveAsync(active.Scene);
        await library.SaveRecoveryAsync(active.Scene);
        var bytes = await File.ReadAllBytesAsync(WorkspacePath);
        await using var auto = new SceneAutosave(editor, library);
        await using var stream = new MemoryStream("invalid"u8.ToArray());
        await Assert.ThrowsAsync<SceneFormatException>(() => SceneJson.ImportCopyAsync(editor, stream));
        Assert.Same(active, editor.Snapshot);
        Assert.Equal(AutosaveState.Idle, (await auto.WaitForIdleAsync()).State);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(WorkspacePath));
    }

    [Fact]
    public async Task ConcurrentLibraryWritersRetainAllDistinctChanges()
    {
        var scenes = Enumerable.Range(0, 6).Select(i => Scene.Create($"Trabajo {i}")).ToArray();
        await Task.WhenAll(scenes.Select(scene => Library().SaveAsync(scene)));
        var items = await Library().ListAsync();
        Assert.Equal(scenes.Select(scene => scene.Id), items.Select(item => item.Id));
        Assert.Empty(home.GetFiles("*.tmp"));
    }

    [Fact]
    public async Task CompareAndWriteDoesNotCommitStaleExpectedValue()
    {
        var store = new FileWorkspaceStore(WorkspacePath);
        Assert.True(await store.TryWriteAsync(null, "primero"));
        Assert.False(await store.TryWriteAsync(null, "obsoleto"));
        Assert.Equal("primero", await store.ReadAsync());
        Assert.True(await store.TryWriteAsync("primero", "segundo"));
        Assert.Equal("segundo", await store.ReadAsync());
    }

    public void Dispose() => home.Delete(recursive: true);
}
