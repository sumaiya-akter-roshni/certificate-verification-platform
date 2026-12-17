using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.Certificates;

/// <summary>US-07: an Approver (not the creator) sends a pending certificate back to Draft with a reason the Issuer sees.</summary>
public sealed class RejectCertificateHandler(ICertificateRepository certificates, IAuditLog audit, ICurrentUser currentUser, TimeProvider clock)
{
    public const int MinReasonLength = 5;
    public const int MaxReasonLength = 500;

    public async Task<ReviewResult> HandleAsync(Guid id, string? reason, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new InvalidOperationException("Rejecting needs a logged-in user.");

        var trimmed = reason?.Trim() ?? "";
        if (trimmed.Length is < MinReasonLength or > MaxReasonLength)
        {
            return new ReviewResult(ReviewStatus.Invalid, Errors: new Dictionary<string, string[]>
            {
                ["reason"] = [$"Write a reason of {MinReasonLength} to {MaxReasonLength} characters, so the Issuer knows what to fix."],
            });
        }

        var certificate = await certificates.FindForUpdateAsync(id, cancellationToken);
        if (ReviewResult.CannotReview(certificate, userId) is { } refused)
        {
            return refused;
        }

        certificate!.Status = CertificateStatus.Draft;
        certificate.RejectionReason = trimmed;
        certificate.UpdatedAt = clock.GetUtcNow();
        try
        {
            await audit.WriteAsync(new AuditEntry(AuditActions.Reject, "Certificate", id.ToString(), new { reason = trimmed }), cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return ReviewResult.ChangedMeanwhile;
        }

        return new ReviewResult(ReviewStatus.Done);
    }
}
