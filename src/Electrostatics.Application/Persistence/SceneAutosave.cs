using Electrostatics.Application.Scenes;

namespace Electrostatics.Application.Persistence;

public enum AutosaveState { Idle, Pending, Saved, Failed }
public sealed record AutosaveStatus(AutosaveState State, long? Revision = null, WorkspaceStorageException? Error = null);

public sealed class SceneAutosave : IAsyncDisposable
{
    private static readonly TimeSpan WriteInterval = TimeSpan.FromMilliseconds(150);
    private readonly object gate = new();
    private readonly SceneEditor editor;
    private readonly SceneLibrary library;
    private AutosaveStatus status = new(AutosaveState.Idle);
    private SceneSnapshot? pending;
    private Task? worker;
    private bool disposed;

    public SceneAutosave(SceneEditor editor, SceneLibrary library)
    {
        this.editor = editor;
        this.library = library;
        editor.Changed += Queue;
    }

    public AutosaveStatus Status { get { lock (gate) return status; } }

    public Task<AutosaveStatus> WaitForIdleAsync(CancellationToken cancellationToken = default) =>
        WaitAsync(cancellationToken);

    public Task<AutosaveStatus> SaveNowAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Queue(editor.Snapshot);
        return WaitAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        lock (gate)
        {
            disposed = true;
            editor.Changed -= Queue;
        }
        await WaitAsync(default);
    }

    private void Queue(SceneSnapshot snapshot)
    {
        lock (gate)
        {
            if (disposed || status.Revision > snapshot.Revision)
                return;
            pending = snapshot;
            status = new(AutosaveState.Pending, snapshot.Revision);
            worker ??= RunAsync();
        }
    }

    private async Task<AutosaveStatus> WaitAsync(CancellationToken token)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            Task current;
            lock (gate)
            {
                if (worker is null)
                    return status;
                current = worker;
            }
            await current.WaitAsync(token);
        }
    }

    private async Task RunAsync()
    {
        while (true)
        {
            await Task.Delay(WriteInterval);
            SceneSnapshot next;
            lock (gate)
            {
                if (pending is null)
                {
                    worker = null;
                    return;
                }
                next = pending;
                pending = null;
            }

            AutosaveStatus result;
            try
            {
                await library.SaveRecoveryAsync(next.Scene);
                result = new(AutosaveState.Saved, next.Revision);
            }
            catch (WorkspaceStorageException error)
            {
                result = new(AutosaveState.Failed, next.Revision, error);
            }

            lock (gate)
            {
                if (pending is null)
                {
                    status = result;
                    worker = null;
                    return;
                }
            }
        }
    }
}
