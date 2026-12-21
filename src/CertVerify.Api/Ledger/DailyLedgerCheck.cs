using CertVerify.Application.Ledger;

namespace CertVerify.Api.Ledger;

/// <summary>Runs the ledger check every night (US-23), and at start-up when the last night was missed.
/// Inside the API, because the host runs only one program and stops it when nobody visits (ADR-0011).</summary>
internal sealed class DailyLedgerCheck(IServiceScopeFactory scopes, TimeProvider clock, ILogger<DailyLedgerCheck> logger) : BackgroundService
{
    private static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes(5);

    // A long wait does not count the time that a sleeping computer slept, so look at the clock in between.
    private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(await RunIfDueAsync(stoppingToken), clock, stoppingToken);
        }
    }

    /// <summary>Returns how long to wait before looking again.</summary>
    private async Task<TimeSpan> RunIfDueAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var latest = await scope.ServiceProvider.GetRequiredService<ILedgerChecks>().LatestAsync(cancellationToken);
            var wait = LedgerCheckSchedule.WaitTime(clock.GetUtcNow(), latest?.CheckedAt);
            if (wait > TimeSpan.Zero)
            {
                logger.LogDebug("Next ledger check in {Wait}.", wait);
                return wait < LongestWait ? wait : LongestWait;
            }

            await scope.ServiceProvider.GetRequiredService<CheckLedgerHandler>().HandleAsync(checkedById: null, cancellationToken);
            return TimeSpan.Zero;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "The daily ledger check failed to run; trying again in {RetryAfter}.", RetryAfter);
            return RetryAfter;
        }
    }
}
