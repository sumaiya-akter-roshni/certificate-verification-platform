using CertVerify.Domain.Certificates;
using CertVerify.Domain.Ledger;
using CertVerify.Domain.VerificationLogs;

namespace CertVerify.Application.Dashboard;

/// <summary>One public check. Who checked is never stored, so it cannot be shown.</summary>
public sealed record RecentVerification
{
    public required DateTimeOffset VerifiedAt { get; init; }
    public required VerificationResult Result { get; init; }
    public required VerificationMethod Method { get; init; }

    /// <summary>Null when no certificate matched.</summary>
    public string? CertificateNo { get; init; }
}

/// <summary>US-27: the state of the system at a glance.</summary>
/// <param name="Verifications">Public checks of the last <see cref="GetDashboardHandler.Days"/> days.</param>
/// <param name="LastCheck">Null when the ledger was never checked.</param>
public sealed record DashboardSummary(
    IReadOnlyDictionary<CertificateStatus, int> Certificates,
    IReadOnlyDictionary<VerificationResult, int> Verifications,
    IReadOnlyList<RecentVerification> RecentVerifications,
    LedgerCheck? LastCheck);

public interface IDashboardReader
{
    /// <summary>A status without certificates is left out.</summary>
    Task<IReadOnlyDictionary<CertificateStatus, int>> CountCertificatesAsync(CancellationToken cancellationToken = default);

    /// <summary>A result that did not happen is left out.</summary>
    Task<IReadOnlyDictionary<VerificationResult, int>> CountVerificationsAsync(DateTimeOffset since, CancellationToken cancellationToken = default);

    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<RecentVerification>> RecentVerificationsAsync(int count, CancellationToken cancellationToken = default);
}
