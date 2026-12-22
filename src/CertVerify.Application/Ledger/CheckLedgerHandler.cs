using CertVerify.Application.Auditing;
using CertVerify.Domain.Ledger;
using Microsoft.Extensions.Logging;

namespace CertVerify.Application.Ledger;

/// <summary>US-23: one check of the whole ledger, for both the daily job and "Check now".</summary>
public sealed class CheckLedgerHandler(
    ILedgerChecks checks, ILedgerAlert alert, IAuditLog audit, PublishDailyRootsHandler dailyRoots, ILogger<CheckLedgerHandler> logger)
{
    /// <param name="checkedById">The Super Admin who asked; null for the daily job.</param>
    public async Task<LedgerCheck> HandleAsync(Guid? checkedById, CancellationToken cancellationToken = default)
    {
        var check = await checks.RunAsync(checkedById, cancellationToken);
        if (checkedById is not null)
        {
            await audit.WriteAsync(
                new AuditEntry(AuditActions.LedgerCheck, AuditEntities.Ledger, Details: new { check.IsHealthy, check.EntriesChecked, check.BrokenSequence }),
                cancellationToken);
        }

        if (check.IsHealthy)
        {
            logger.LogInformation("Ledger healthy: {Entries} entries checked.", check.EntriesChecked);
            await PublishRootsAsync(check, cancellationToken);
            return check;
        }

        logger.LogCritical("LEDGER BROKEN at entry {Sequence}: {Problem}.", check.BrokenSequence, check.Problem);
        await AlertAsync(check, cancellationToken);
        return check;
    }

    // The check is saved and its answer is right, so a problem with the roots must not hide it. The next check tries again.
    private async Task PublishRootsAsync(LedgerCheck check, CancellationToken cancellationToken)
    {
        try
        {
            await dailyRoots.HandleAsync(check, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "The daily ledger roots could not be published.");
        }
    }

    // The result is already saved and shown on the dashboard, so a mail server problem must not hide it.
    private async Task AlertAsync(LedgerCheck check, CancellationToken cancellationToken)
    {
        try
        {
            await alert.SendAsync(check, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "The ledger alert email could not be sent.");
        }
    }
}
