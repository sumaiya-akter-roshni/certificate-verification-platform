using CertVerify.Application.Ledger;

namespace CertVerify.Application.Dashboard;

public sealed class GetDashboardHandler(IDashboardReader reader, ILedgerChecks ledger, TimeProvider clock)
{
    public const int Days = 7;
    private const int RecentCount = 5;

    public async Task<DashboardSummary> HandleAsync(CancellationToken cancellationToken = default) => new(
        await reader.CountCertificatesAsync(cancellationToken),
        await reader.CountVerificationsAsync(clock.GetUtcNow().AddDays(-Days), cancellationToken),
        await reader.RecentVerificationsAsync(RecentCount, cancellationToken),
        await ledger.LatestAsync(cancellationToken));
}
