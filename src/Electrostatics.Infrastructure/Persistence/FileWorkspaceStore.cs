using System.Text;
using Electrostatics.Application.Persistence;

namespace Electrostatics.Infrastructure.Persistence;

public sealed class FileWorkspaceStore : IWorkspaceStore
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    private readonly string path;

    public FileWorkspaceStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        this.path = Path.GetFullPath(path);
    }

    public async Task<string?> ReadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var file = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 16_384, useAsync: true);
            if (file.Length > SceneLibrary.MaxWorkspaceBytes)
                throw new WorkspaceStorageException(WorkspaceStorageError.Corrupt, "El archivo local supera 32 MiB.");
            var bytes = new byte[checked((int)file.Length)];
            await file.ReadExactlyAsync(bytes, cancellationToken);
            return Utf8.GetString(bytes);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (DecoderFallbackException ex)
        {
            throw new WorkspaceStorageException(WorkspaceStorageError.Corrupt, "El archivo local contiene UTF-8 inválido.", ex);
        }
        catch (Exception ex) when (IsStorageFailure(ex))
        {
            throw StorageFailure(ex);
        }
    }

    public async Task<bool> TryWriteAsync(string? expected, string value, CancellationToken cancellationToken = default)
    {
        string? temporaryPath = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await using var lease = await AcquireLockAsync(cancellationToken);
            if (!string.Equals(await ReadAsync(cancellationToken), expected, StringComparison.Ordinal))
                return false;

            var candidate = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await using (var file = new FileStream(candidate, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                16_384, useAsync: true))
            {
                temporaryPath = candidate;
                await file.WriteAsync(Utf8.GetBytes(value), cancellationToken);
                await file.FlushAsync(cancellationToken);
                file.Flush(flushToDisk: true);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, path, overwrite: true);
            temporaryPath = null;
            return true;
        }
        catch (Exception ex) when (IsStorageFailure(ex))
        {
            throw StorageFailure(ex);
        }
        finally
        {
            if (temporaryPath is not null)
            {
                try { File.Delete(temporaryPath); }
                catch (Exception ex) when (IsStorageFailure(ex)) { }
            }
        }
    }

    private async Task<FileStream> AcquireLockAsync(CancellationToken token)
    {
        for (var attempt = 0; ; attempt++)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                return new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException ex) when ((ex.HResult & 0xffff) is 11 or 32 or 33)
            {
                if (attempt >= 100)
                    throw new WorkspaceStorageException(WorkspaceStorageError.Conflict,
                        "Otro proceso mantiene ocupada la biblioteca local.", ex);
                await Task.Delay(20, token);
            }
        }
    }

    private static bool IsStorageFailure(Exception error) =>
        error is UnauthorizedAccessException || error is IOException and not WorkspaceStorageException;

    private static WorkspaceStorageException StorageFailure(Exception error) => error switch
    {
        UnauthorizedAccessException => new(WorkspaceStorageError.Unavailable, "No se puede acceder al almacenamiento local.", error),
        IOException when (error.HResult & 0xffff) is 28 or 39 or 112 =>
            new(WorkspaceStorageError.QuotaExceeded, "El almacenamiento local está lleno.", error),
        _ => new(WorkspaceStorageError.IoError, "No se pudo leer o escribir el archivo local.", error)
    };
}
