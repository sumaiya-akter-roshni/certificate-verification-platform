using CertVerify.Application.Dashboard;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.VerificationLogs;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Dashboard;

internal sealed class DashboardReader(CertVerifyDbContext db) : IDashboardReader
{
    public async Task<IReadOnlyDictionary<CertificateStatus, int>> CountCertificatesAsync(CancellationToken cancellationToken = default) =>
        await db.Certificates
            .GroupBy(c => c.Status)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);

    public async Task<IReadOnlyDictionary<VerificationResult, int>> CountVerificationsAsync(DateTimeOffset since, CancellationToken cancellationToken = default) =>
        await db.VerificationLogs
            .Where(v => v.VerifiedAt >= since)
            .GroupBy(v => v.Result)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);

    public async Task<IReadOnlyList<RecentVerification>> RecentVerificationsAsync(int count, CancellationToken cancellationToken = default) =>
        await db.VerificationLogs
            .OrderByDescending(v => v.VerifiedAt).ThenByDescending(v => v.Id)
            .Take(count)
            .Select(v => new RecentVerification
            {
                VerifiedAt = v.VerifiedAt,
                Result = v.Result,
                Method = v.Method,
                CertificateNo = db.Certificates.Where(c => c.Id == v.CertificateId).Select(c => c.CertificateNo).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);
}
