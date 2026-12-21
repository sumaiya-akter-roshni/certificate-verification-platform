using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Application.Ledger;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Ledger;

namespace CertVerify.Application.Certificates;

/// <summary>
/// US-22: an Approver revokes an issued certificate. The revocation, the new status, the ledger entry and the
/// audit entry are saved in one transaction. It can never be undone.
/// </summary>
public sealed class RevokeCertificateHandler(
    ICertificateRepository certificates,
    ILedgerWriter ledger,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider clock)
{
    /// <param name="confirmCertificateNo">The number typed by the Approver, so the wrong certificate is not revoked by accident.</param>
    public async Task<ReviewResult> HandleAsync(Guid id, string? reason, string? confirmCertificateNo, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new InvalidOperationException("Revoking needs a logged-in user.");

        var (reasonText, reasonError) = ReviewReason.Read(reason, "because it is kept for good");
        if (reasonError is not null)
        {
            return ReviewResult.InvalidField("reason", reasonError);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var certificate = await certificates.FindForUpdateAsync(id, cancellationToken);
        if (certificate is null)
        {
            return ReviewResult.NotFound;
        }
        if (certificate.Status != CertificateStatus.Issued)
        {
            return ReviewResult.WrongStatus(certificate.Status, CertificateStatus.Issued);
        }

        var certificateNo = certificate.CertificateNo!;
        if (!string.Equals(confirmCertificateNo?.Trim(), certificateNo, StringComparison.OrdinalIgnoreCase))
        {
            return ReviewResult.InvalidField("confirmCertificateNo", "Type the number of this certificate to confirm.");
        }

        var now = clock.GetUtcNow();
        var revocation = new Revocation { Id = Guid.NewGuid(), CertificateId = id, Reason = reasonText, RevokedById = userId, RevokedAt = now };
        certificate.Status = CertificateStatus.Revoked;
        certificate.UpdatedAt = now;
        certificates.Add(revocation);
        try
        {
            var entry = await ledger.AppendAsync(LedgerEventType.Revoked, id, certificateNo, LedgerChain.RevocationHash(revocation), cancellationToken);
            await audit.WriteAsync(
                new AuditEntry(AuditActions.Revoke, AuditEntities.Certificate, id.ToString(), new { certificateNo, reason = reasonText, ledgerSequence = entry.Sequence }),
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new ReviewResult(ReviewStatus.Done, Revoked: new RevokedCertificate(id, certificateNo, now, entry.Sequence));
        }
        catch (Exception e) when (e is ConcurrencyConflictException or UniqueConstraintException)
        {
            return ReviewResult.ChangedMeanwhile;
        }
        catch (LedgerBusyException)
        {
            return ReviewResult.LedgerBusy;
        }
    }
}
