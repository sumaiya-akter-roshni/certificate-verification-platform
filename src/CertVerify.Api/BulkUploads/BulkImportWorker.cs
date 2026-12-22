using CertVerify.Application.BulkUploads;

namespace CertVerify.Api.BulkUploads;

/// <summary>Wakes the <see cref="BulkImportWorker"/>. A wake while it works is kept, so it looks once more when it is done.</summary>
internal sealed class ImportQueue : IImportQueue
{
    private readonly SemaphoreSlim _wake = new(0, 1);

    public void Wake()
    {
        lock (_wake)
        {
            if (_wake.CurrentCount == 0)
            {
                _wake.Release();
            }
        }
    }

    public Task WaitAsync(CancellationToken cancellationToken) => _wake.WaitAsync(cancellationToken);
}

/// <summary>
/// Makes the drafts of the uploads being imported (US-13), one batch at a time, each in a scope of its own so that
/// memory stays small. Inside the API, like the nightly ledger check, because the host runs one program (ADR-0011).
/// It looks for work when it starts, so an import that a restart stopped goes on, and when <see cref="ImportQueue"/>
/// wakes it.
/// </summary>
internal sealed class BulkImportWorker(
    IServiceScopeFactory scopes, ImportQueue queue, ImportSettings settings, TimeProvider clock, ILogger<BulkImportWorker> logger)
    : BackgroundService
{
    /// <summary>A batch that fails this many times in a row stops the import, which the Issuer can start again.</summary>
    internal const int TriesBeforeFailed = 3;

    private TimeSpan RetryAfter => settings.RetryAfter;

    private readonly Dictionary<Guid, int> _failures = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (await RunAsync(stoppingToken))
            {
                await queue.WaitAsync(stoppingToken);
            }
            else
            {
                await Task.Delay(RetryAfter, clock, stoppingToken);
            }
        }
    }

    /// <returns>False when something failed and is tried again soon.</returns>
    private async Task<bool> RunAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> importing;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            importing = await scope.ServiceProvider.GetRequiredService<IBulkUploadRepository>().ImportingAsync(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Could not look for uploads to import; trying again in {RetryAfter}.", RetryAfter);
            return false;
        }

        var allDone = true;
        foreach (var id in importing)
        {
            allDone &= await ImportAsync(id, cancellationToken);
        }

        return allDone;
    }

    private async Task<bool> ImportAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            bool more;
            do
            {
                await using var scope = scopes.CreateAsyncScope();
                more = await scope.ServiceProvider.GetRequiredService<ImportBatchHandler>().HandleAsync(id, cancellationToken);
                _failures.Remove(id);
            }
            while (more);

            // Also when there was nothing to do: another server finished the upload, or it is no longer being imported.
            logger.LogInformation("Upload {UploadId} has no rows left to import.", id);
            return true;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            var tries = _failures[id] = _failures.GetValueOrDefault(id) + 1;
            if (tries < TriesBeforeFailed)
            {
                logger.LogWarning(ex, "A batch of upload {UploadId} failed ({Tries} of {Most} tries); trying again in {RetryAfter}.", id, tries, TriesBeforeFailed, RetryAfter);
                return false;
            }

            logger.LogError(ex, "A batch of upload {UploadId} failed {Tries} times; the import stops until the Issuer starts it again.", id, tries);
            return await MarkFailedAsync(id, cancellationToken);
        }
    }

    private async Task<bool> MarkFailedAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IBulkUploadRepository>().MarkFailedAsync(id, cancellationToken);
            _failures.Remove(id);
            return true;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Could not mark upload {UploadId} as failed; trying again in {RetryAfter}.", id, RetryAfter);
            return false;
        }
    }
}
