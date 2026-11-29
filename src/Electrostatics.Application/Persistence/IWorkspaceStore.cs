namespace Electrostatics.Application.Persistence;

public interface IWorkspaceStore
{
    Task<string?> ReadAsync(CancellationToken cancellationToken = default);

    // Adapters compare and replace atomically for all writers using the same storage location.
    Task<bool> TryWriteAsync(string? expected, string value, CancellationToken cancellationToken = default);
}

public enum WorkspaceStorageError { Unavailable, QuotaExceeded, Corrupt, Conflict, IoError }

public sealed class WorkspaceStorageException(WorkspaceStorageError error, string message, Exception? inner = null)
    : IOException(message, inner)
{
    public WorkspaceStorageError Error { get; } = error;
}
