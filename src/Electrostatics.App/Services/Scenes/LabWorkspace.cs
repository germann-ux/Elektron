using Electrostatics.Application.Exchange;
using Electrostatics.Application.Experiments;
using Electrostatics.Application.Persistence;
using Electrostatics.Application.Scenes;
using Electrostatics.Core.Domain.Entities;
using Electrostatics.Core.Domain.Scenes;
using Electrostatics.Core.Units;
using Electrostatics.Core.Validation;

namespace Electrostatics.App.Services.Scenes;

public sealed class LabWorkspace : IAsyncDisposable
{
    private readonly SceneLibrary library;
    private SceneAutosave? autosave;
    private EntityDraft? drag;
    private long? dragRevision;
    public LabWorkspace(SceneLibrary library)
    {
        this.library = library;
        Editor.Select(Scene.Probes[0].Id);
        Editor.Changed += SceneChanged;
    }

    public event Action? Changed;
    public SceneEditor Editor { get; } = new(ExperimentCatalog.OpenCopy("dipolo"));
    public Scene Scene => Editor.Snapshot.Scene;
    public Scene? Recovery { get; private set; }
    public AutosaveStatus SaveStatus => autosave?.Status ?? new(AutosaveState.Idle);
    public string? Notice { get; private set; }
    public string? Error { get; private set; }
    public int ChargeSign { get; private set; } = 1;
    public Viewport Viewport { get; set; } = new(800, 500);

    public async Task InitializeAsync()
    {
        if (autosave is not null)
            return;
        Recovery = await TryAsync(library.ReadRecoveryAsync);
        autosave = new(Editor, library);
        Notify();
    }

    public void Recover(bool accept)
    {
        var recovery = Recovery;
        Recovery = null;
        if (accept && recovery is not null)
            Editor.Open(recovery);
        else if (recovery is not null)
            Editor.Open(Scene.Create());
        Notify();
    }

    public void SetTool(SceneTool tool, int chargeSign = 1)
    {
        CancelDrag();
        ChargeSign = chargeSign;
        Editor.SetTool(tool);
        Notify();
    }

    public void Select(Guid? id) => Edit(() => Editor.Select(id));

    public void Create(Vector2D pixel) => Edit(() =>
    {
        var point = Editor.ResolvePointer(pixel, Viewport);
        var id = Editor.Tool switch
        {
            SceneTool.CreateCharge => Editor.AddCharge(NextLabel("q", Scene.Charges.Select(x => x.Label)),
                ChargeSign, ChargeUnit.Microcoulomb, point),
            SceneTool.CreateProbe => Editor.AddProbe(NextLabel("S", Scene.Probes.Select(x => x.Label)), point),
            _ => (Guid?)null
        };
        if (id is not null)
            Editor.Select(id);
    });

    public void Duplicate(Guid id) => Edit(() =>
    {
        var entity = Editor.ListEntities().FirstOrDefault(x => x.Id == id)
            ?? throw new InvalidOperationException("La entidad ya no está en la escena.");
        var position = entity.Position;
        var spacing = Scene.Camera.GridSpacing(Scene.Display.GridTargetPixels);
        var occupied = Scene.Charges.Where(x => x.Coulombs != 0).Select(x => x.Position).ToHashSet();
        var step = Math.Max(spacing, Math.Abs(Math.BitIncrement(position.X) - position.X));
        for (var index = 1; index <= occupied.Count + 2; index++)
        {
            var candidate = position with { X = position.X + (position.X > 0 ? -1 : 1) * step * index };
            if (candidate.IsFinite && candidate != position && !occupied.Contains(candidate))
            {
                Editor.Select(Editor.Duplicate(id, candidate));
                return;
            }
        }
        throw new InvalidOperationException("No se encontró una coordenada válida para duplicar la entidad.");
    });

    public Scene? PreviewDrag(Guid id, double x, double y)
    {
        if (dragRevision != Editor.Snapshot.Revision)
            CancelDrag();
        try
        {
            drag ??= Editor.BeginEdit(id);
            dragRevision = Editor.Snapshot.Revision;
            return drag.Move(Editor.ResolvePointer(new(x, y), Viewport));
        }
        catch (Exception error) when (error is SceneValidationException or KeyNotFoundException)
        {
            return null;
        }
    }

    public void CommitDrag(Guid id, double x, double y) => Edit(() =>
    {
        var draft = drag;
        var original = dragRevision;
        drag = null;
        dragRevision = null;
        if (original is not null && original != Editor.Snapshot.Revision)
        {
            draft?.Cancel();
            throw new InvalidOperationException("La escena cambió durante el arrastre.");
        }
        draft ??= Editor.BeginEdit(id);
        draft.Move(Editor.ResolvePointer(new(x, y), Viewport));
        if (!draft.Commit())
            throw new InvalidOperationException("La escena cambió durante el arrastre.");
    });

    public void CancelDrag()
    {
        drag?.Cancel();
        drag = null;
        dragRevision = null;
    }

    public void Navigate(double dx, double dy, double zoom, Vector2D anchor)
    {
        try
        {
            var camera = Scene.Camera.Pan(new(dx, dy), Viewport).ZoomAt(zoom, anchor, Viewport);
            camera.VisibleBounds(Viewport);
            Editor.Navigate(camera);
        }
        catch (SceneValidationException error) { Report(error.Message, error: true); }
    }

    public void Frame() => Edit(() => Editor.Frame(Viewport, Math.Min(48, Math.Min(Viewport.Width, Viewport.Height) / 4)));

    public Task SaveAsync(bool copy = false) => RunAsync(async () =>
    {
        var original = Editor.Snapshot;
        var saved = copy ? original.Scene.Copy() : original.Scene;
        await library.SaveAsync(saved);
        if (copy)
            Editor.TryReplace(original, saved);
        Notice = copy ? "Copia guardada." : "Escena guardada.";
    });

    public Task<IReadOnlyList<SavedScene>?> ListAsync() =>
        TryAsync<IReadOnlyList<SavedScene>>(async token => await library.ListAsync(token));

    public Task OpenAsync(Guid id) => RunAsync(async () => Editor.Open(await library.OpenAsync(id)));
    public Task RenameAsync(Guid id, string name) => RunAsync(async () =>
    {
        await library.RenameAsync(id, name);
        if (Scene.Id == id)
            Editor.Rename(name);
    });

    public Task DeleteAsync(Guid id) => RunAsync(async () =>
    {
        if (autosave is not null)
            await autosave.WaitForIdleAsync();
        await library.DeleteAsync(id, true);
        if (Scene.Id == id)
        {
            Editor.TryReplace(Editor.Snapshot, Scene.Copy());
            if (autosave is not null)
                await autosave.WaitForIdleAsync();
        }
        Notice = "Escena guardada eliminada.";
    });

    public async Task<bool> FlushAsync()
    {
        if (autosave is null)
            return false;
        var status = await autosave.SaveNowAsync();
        Notify();
        return status.State == AutosaveState.Saved;
    }

    public ExperimentDefinition? Activity => ExperimentCatalog.All.FirstOrDefault(x => x.Key == Scene.ExperimentKey);

    public void Edit(Action change)
    {
        Error = null;
        Notice = null;
        try { change(); }
        catch (Exception error) when (IsUserError(error)) { Error = Describe(error); }
        Notify();
    }

    public void Report(string message, bool error = false)
    {
        Notice = error ? null : message;
        Error = error ? message : null;
        Notify();
    }

    public async ValueTask DisposeAsync()
    {
        Editor.Changed -= SceneChanged;
        if (autosave is not null)
            await autosave.DisposeAsync();
    }

    private void SceneChanged(SceneSnapshot snapshot) => _ = ObserveSaveAsync(snapshot);

    private async Task ObserveSaveAsync(SceneSnapshot snapshot)
    {
        // The autosave subscriber queues the revision synchronously after this subscriber.
        await Task.Yield();
        if (autosave is not null)
            await autosave.WaitForIdleAsync();
        if (Editor.Snapshot.Revision == snapshot.Revision)
            Notify();
    }

    private async Task RunAsync(Func<Task> operation)
    {
        (Notice, Error) = (null, null);
        try { await operation(); }
        catch (Exception error) when (IsUserError(error)) { Error = Describe(error); }
        Notify();
    }

    private async Task<T?> TryAsync<T>(Func<CancellationToken, Task<T?>> operation) where T : class
    {
        T? result = null;
        await RunAsync(async () => result = await operation(CancellationToken.None));
        return result;
    }

    private static bool IsUserError(Exception error) =>
        error is SceneValidationException or SceneFormatException or IOException or InvalidOperationException or KeyNotFoundException;

    private static string Describe(Exception error) => error switch
    {
        SceneValidationException validation => validation.Message,
        SceneFormatException { Parameter: not null } format => $"{format.Parameter} · {format.Message}",
        _ => error.Message
    };

    private static string NextLabel(string prefix, IEnumerable<string> labels)
    {
        var existing = labels.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var index = 1;
        while (existing.Contains($"{prefix}{index}"))
            index++;
        return $"{prefix}{index}";
    }

    private void Notify() => Changed?.Invoke();
}
