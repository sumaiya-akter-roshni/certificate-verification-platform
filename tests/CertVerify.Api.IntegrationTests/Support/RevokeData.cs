using CertVerify.Application.Ledger;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Ledger;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CertVerify.Api.IntegrationTests.Support;

/// <summary>Revokes a certificate as FR-REV-03 asks: reason, status and ledger entry together. The endpoint is not built yet (US-22).</summary>
public static class RevokeData
{
    public static async Task RevokeAsync(this ApiFactory api, Guid certificateId, Guid revokedById, string reason = "Reason", DateTimeOffset? at = null)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CertVerifyDbContext>();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerWriter>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var certificate = await db.Certificates.SingleAsync(c => c.Id == certificateId);
        certificate.Status = CertificateStatus.Revoked;
        db.Revocations.Add(new Revocation
        {
            Id = Guid.NewGuid(),
            CertificateId = certificateId,
            Reason = reason,
            RevokedById = revokedById,
            RevokedAt = at ?? DateTimeOffset.UtcNow,
        });
        await ledger.AppendAsync(LedgerEventType.Revoked, certificateId, certificate.CertificateNo!, certificate.CanonicalHash!);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}
