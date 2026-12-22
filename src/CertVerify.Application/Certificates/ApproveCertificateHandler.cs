using Microsoft.Extensions.Logging;
using CertVerify.Application.Common;
using CertVerify.Application.Ledger;
using CertVerify.Application.Signing;

namespace CertVerify.Application.Certificates;

/// <summary>
/// US-06: an Approver (not the creator) issues a pending certificate. Number, private digest, hash,
/// signature, verification token, ledger entry and audit entry are saved in one transaction:
/// if any step fails, nothing is saved and the certificate stays PendingApproval.
/// </summary>
public sealed class ApproveCertificateHandler(
    ICertificateRepository certificates,
    CertificateIssuer issuer,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    ILogger<ApproveCertificateHandler> logger)
{
    public async Task<ReviewResult> HandleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new InvalidOperationException("Approving needs a logged-in user.");

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var certificate = await certificates.FindForUpdateAsync(id, cancellationToken);
        if (ReviewResult.CannotReview(certificate, userId) is { } refused)
        {
            return refused;
        }

        try
        {
            var issued = await issuer.IssueAsync(certificate!, userId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new ReviewResult(ReviewStatus.Done, issued);
        }
        catch (SigningUnavailableException e)
        {
            logger.LogError(e, "Signing failed while approving certificate {CertificateId}", id);
            return new ReviewResult(ReviewStatus.SigningUnavailable, Message: "The certificate could not be signed now, so nothing was saved. Try again later.");
        }
        catch (ConcurrencyConflictException)
        {
            return ReviewResult.ChangedMeanwhile;
        }
        catch (LedgerBusyException)
        {
            return ReviewResult.LedgerBusy;
        }
    }
}
