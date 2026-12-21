using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.Certificates;

/// <summary>US-05: the creator sends a draft to the Approver queue. After this it cannot be edited.</summary>
public sealed class SubmitDraftHandler(ICertificateRepository certificates, IAuditLog audit, ICurrentUser currentUser, TimeProvider clock)
{
    public async Task<DraftResult> HandleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new InvalidOperationException("Submitting a draft needs a logged-in user.");

        var certificate = await certificates.FindForUpdateAsync(id, cancellationToken);
        if (DraftChecks.CannotChange(certificate, userId) is { } refused)
        {
            return refused;
        }

        var now = clock.GetUtcNow();
        var earlierRejection = certificate!.RejectionReason;
        certificate.Status = CertificateStatus.PendingApproval;
        certificate.SubmittedAt = now;
        certificate.UpdatedAt = now;
        certificate.RejectionReason = null;
        try
        {
            await audit.WriteAsync(
                new AuditEntry(AuditActions.Submit, AuditEntities.Certificate, id.ToString(), new { rollNo = certificate.RollNo, resubmitted = earlierRejection is not null }),
                cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return DraftResult.VersionMismatch;
        }

        return new DraftResult(DraftStatus.Done, id, certificate.RowVersion);
    }
}
