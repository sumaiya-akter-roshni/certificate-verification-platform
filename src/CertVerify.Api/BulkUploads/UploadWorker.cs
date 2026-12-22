using CertVerify.Application.BulkUploads;

namespace CertVerify.Api.BulkUploads;

/// <summary>Wakes an <see cref="UploadWorker"/>. A wake while it works is kept, so it looks once more when it is done.</summary>
internal abstract class WakeSignal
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

internal sealed class ImportQueue : WakeSignal, IImportQueue;

internal sealed class ApprovalQueue : WakeSignal, IApprovalQueue;

/// <summary>
/// Long work on uploads, done in steps, each in a scope of its own so that memory stays small: the import (US-13) and
/// "approve all" (US-14). Inside the API, like the nightly ledger check, because the host runs one program (ADR-0011).
/// It looks for work when it starts, so work that a restart stopped goes on, and when its <see cref="WakeSignal"/>
/// wakes it. A step that fails <see cref="TriesBeforeFailed"/> times in a row stops that work, which a person can start
/// again; what the steps before it saved stays saved.
/// </summary>
internal abstract class UploadWorker(IServiceScopeFactory scopes, WakeSignal wake, TimeSpan retryAfter, TimeProvider clock, ILogger logger)
    : BackgroundService
{
    internal const int TriesBeforeFailed = 3;

    private readonly Dictionary<Guid, int> _failures = [];

    /// <summary>The name of the work in the log, such as "import".</summary>
    protected abstract string Job { get; }

    /// <summary>The uploads with work to do, oldest first.</summary>
    protected abstract Task<IReadOnlyList<Guid>> WaitingAsync(IServiceProvider services, CancellationToken cancellationToken);

    /// <returns>True when the upload may have more to do.</returns>
    protected abstract Task<bool> StepAsync(IServiceProvider services, Guid uploadId, CancellationToken cancellationToken);

    protected abstract Task MarkFailedAsync(IServiceProvider services, Guid uploadId, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (await RunAsync(stoppingToken))
            {
                await wake.WaitAsync(stoppingToken);
            }
            else
            {
                await Task.Delay(retryAfter, clock, stoppingToken);
            }
        }
    }

    /// <returns>False when something failed and is tried again soon.</returns>
    private async Task<bool> RunAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> waiting;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            waiting = await WaitingAsync(scope.ServiceProvider, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Could not look for work for the {Job}; trying again in {RetryAfter}.", Job, retryAfter);
            return false;
        }

        var allDone = true;
        foreach (var id in waiting)
        {
            allDone &= await FinishAsync(id, cancellationToken);
        }

        return allDone;
    }

    private async Task<bool> FinishAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            bool more;
            do
            {
                await using var scope = scopes.CreateAsyncScope();
                more = await StepAsync(scope.ServiceProvider, id, cancellationToken);
                _failures.Remove(id);
            }
            while (more);

            // Also when there was nothing to do: another server finished it, or it is no longer running.
            logger.LogInformation("The {Job} of upload {UploadId} has nothing left to do.", Job, id);
            return true;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            var tries = _failures[id] = _failures.GetValueOrDefault(id) + 1;
            if (tries < TriesBeforeFailed)
            {
                logger.LogWarning(ex, "A step of the {Job} of upload {UploadId} failed ({Tries} of {Most} tries); trying again in {RetryAfter}.", Job, id, tries, TriesBeforeFailed, retryAfter);
                return false;
            }

            logger.LogError(ex, "A step of the {Job} of upload {UploadId} failed {Tries} times; it stops until it is started again.", Job, id, tries);
            return await StopAsync(id, cancellationToken);
        }
    }

    private async Task<bool> StopAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await MarkFailedAsync(scope.ServiceProvider, id, cancellationToken);
            _failures.Remove(id);
            return true;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Could not stop the {Job} of upload {UploadId}; trying again in {RetryAfter}.", Job, id, retryAfter);
            return false;
        }
    }
}

/// <summary>Makes the drafts of the uploads being imported (US-13), one batch of rows a step.</summary>
internal sealed class BulkImportWorker(
    IServiceScopeFactory scopes, ImportQueue queue, ImportSettings settings, TimeProvider clock, ILogger<BulkImportWorker> logger)
    : UploadWorker(scopes, queue, settings.RetryAfter, clock, logger)
{
    protected override string Job => "import";

    protected override Task<IReadOnlyList<Guid>> WaitingAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IBulkUploadRepository>().ImportingAsync(cancellationToken);

    protected override Task<bool> StepAsync(IServiceProvider services, Guid uploadId, CancellationToken cancellationToken) =>
        services.GetRequiredService<ImportBatchHandler>().HandleAsync(uploadId, cancellationToken);

    protected override Task MarkFailedAsync(IServiceProvider services, Guid uploadId, CancellationToken cancellationToken) =>
        services.GetRequiredService<IBulkUploadRepository>().MarkFailedAsync(uploadId, cancellationToken);
}

/// <summary>Approves the waiting certificates of the batches being approved (US-14), one certificate a step.</summary>
internal sealed class BatchApprovalWorker(
    IServiceScopeFactory scopes, ApprovalQueue queue, BatchApprovalSettings settings, TimeProvider clock, ILogger<BatchApprovalWorker> logger)
    : UploadWorker(scopes, queue, settings.RetryAfter, clock, logger)
{
    private readonly TimeProvider _clock = clock;

    protected override string Job => "batch approval";

    protected override Task<IReadOnlyList<Guid>> WaitingAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IBatchApprovalRepository>().ApprovingAsync(cancellationToken);

    protected override Task<bool> StepAsync(IServiceProvider services, Guid uploadId, CancellationToken cancellationToken) =>
        services.GetRequiredService<BatchApprovalStepHandler>().HandleAsync(uploadId, cancellationToken);

    protected override Task MarkFailedAsync(IServiceProvider services, Guid uploadId, CancellationToken cancellationToken) =>
        services.GetRequiredService<IBatchApprovalRepository>().MarkFailedAsync(uploadId, _clock.GetUtcNow(), cancellationToken);
}
