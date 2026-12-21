using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.Certificates;

/// <summary>US-07: an Approver (not the creator) sends a pending certificate back to Draft with a reason the Issuer sees.</summary>
public sealed class RejectCertificateHandler(ICertificateRepository certificates, IAuditLog audit, ICurrentUser currentUser, TimeProvider clock)
{
    public async Task<ReviewResult> HandleAsync(Guid id, string? reason, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new InvalidOperationException("Rejecting needs a logged-in user.");

        var (text, error) = ReviewReason.Read(reason, "so the Issuer knows what to fix");
        if (error is not null)
        {
            return ReviewResult.InvalidField("reason", error);
        }

        var certificate = await certificates.FindForUpdateAsync(id, cancellationToken);
        if (ReviewResult.CannotReview(certificate, userId) is { } refused)
        {
            return refused;
        }

        certificate!.Status = CertificateStatus.Draft;
        certificate.RejectionReason = text;
        certificate.UpdatedAt = clock.GetUtcNow();
        try
        {
            await audit.WriteAsync(new AuditEntry(AuditActions.Reject, AuditEntities.Certificate, id.ToString(), new { reason = text }), cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return ReviewResult.ChangedMeanwhile;
        }

        return new ReviewResult(ReviewStatus.Done);
    }
}
