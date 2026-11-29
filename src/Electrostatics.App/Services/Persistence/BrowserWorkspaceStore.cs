using System.Text.Json;
using Electrostatics.Application.Persistence;
using Microsoft.JSInterop;

namespace Electrostatics.App.Services.Persistence;

public sealed class BrowserWorkspaceStore(IJSRuntime js) : IWorkspaceStore, IAsyncDisposable
{
    private readonly SemaphoreSlim initialization = new(1, 1);
    private IJSObjectReference? module;

    public async Task<string?> ReadAsync(CancellationToken cancellationToken = default)
    {
        var response = await InvokeAsync("read", cancellationToken);
        EnsureStatus(response, "ok");
        return response.GetProperty("value").GetString();
    }

    public async Task<bool> TryWriteAsync(string? expected, string value, CancellationToken cancellationToken = default)
    {
        var response = await InvokeAsync("tryWrite", cancellationToken, expected, value);
        if (Status(response) == "conflict")
            return false;
        EnsureStatus(response, "ok");
        return true;
    }

    public async ValueTask DisposeAsync()
    {
        if (module is not null)
            await module.DisposeAsync();
        initialization.Dispose();
    }

    private async Task<JsonElement> InvokeAsync(string operation, CancellationToken token, params object?[] arguments)
    {
        try
        {
            await initialization.WaitAsync(token);
            try
            {
                module ??= await js.InvokeAsync<IJSObjectReference>("import", token, "./js/workspace-storage.js");
            }
            finally
            {
                initialization.Release();
            }

            // Once a write is handed off, wait for its acknowledgement to keep its outcome unambiguous.
            token.ThrowIfCancellationRequested();
            return await module.InvokeAsync<JsonElement>(operation, operation == "tryWrite" ? CancellationToken.None : token,
                arguments);
        }
        catch (JSException error)
        {
            throw new WorkspaceStorageException(WorkspaceStorageError.Unavailable,
                "No se pudo acceder al almacenamiento local del navegador.", error);
        }
    }

    private static string? Status(JsonElement response) => response.GetProperty("status").GetString();

    private static void EnsureStatus(JsonElement response, string success)
    {
        var status = Status(response);
        if (status == success)
            return;
        throw status switch
        {
            "quota" => new(WorkspaceStorageError.QuotaExceeded, "El almacenamiento local del navegador está lleno."),
            "unavailable" => new(WorkspaceStorageError.Unavailable, "El almacenamiento local o el bloqueo del navegador está deshabilitado."),
            _ => new WorkspaceStorageException(WorkspaceStorageError.IoError,
                "El navegador encontró un error al acceder al almacenamiento local.")
        };
    }
}
