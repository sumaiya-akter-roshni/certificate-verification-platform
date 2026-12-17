using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Application.Ledger;
using CertVerify.Application.MasterData;
using CertVerify.Application.Signing;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Ledger;
using CertVerify.Verification;

namespace CertVerify.Application.Certificates;

/// <summary>
/// US-06: an Approver (not the creator) issues a pending certificate. Number, private digest, hash,
/// signature, verification token, ledger entry and audit entry are saved in one transaction:
/// if any step fails, nothing is saved and the certificate stays PendingApproval.
/// </summary>
public sealed class ApproveCertificateHandler(
    ICertificateRepository certificates,
    IMasterDataReader masterData,
    ICertificateNumbers numbers,
    ISigningService signing,
    ILedgerWriter ledger,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider clock,
    ILogger<ApproveCertificateHandler> logger)
{
    private const int TokenBytes = 9; // 12 base64url characters, 72 random bits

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
            var issued = await IssueAsync(certificate!, userId, cancellationToken);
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
    }

    private async Task<IssuedCertificate> IssueAsync(Certificate certificate, Guid userId, CancellationToken cancellationToken)
    {
        var exam = await masterData.FindExamAsync(certificate.ExamId, cancellationToken)
            ?? throw new InvalidOperationException($"Exam {certificate.ExamId} of certificate {certificate.Id} is missing.");
        var institution = await masterData.FindInstitutionAsync(certificate.InstitutionId, cancellationToken)
            ?? throw new InvalidOperationException($"Institution {certificate.InstitutionId} of certificate {certificate.Id} is missing.");

        var key = await signing.GetActiveKeyAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var issueDate = BoardCalendar.Today(now);
        var certificateNo = await numbers.NextAsync(issueDate.Year, cancellationToken);

        var salt = PrivateDigest.NewSalt();
        var payload = new CertificatePayload(
            certificateNo,
            certificate.StudentName,
            exam.Type.ToString().ToUpperInvariant(),
            exam.Year,
            certificate.StudentGroup.ToString(),
            institution.Eiin,
            CertificatePayload.FormatGpa(certificate.Gpa),
            CertificatePayload.FormatDate(issueDate),
            PrivateDigest.Compute(certificate.FatherName, certificate.MotherName, certificate.DateOfBirth, certificate.RegistrationNo, salt));
        var canonical = payload.ToCanonicalJson();
        var canonicalHash = SHA256.HashData(canonical);
        var signature = await signing.SignDigestAsync(key, CertificateJws.Digest(CertificateJws.SigningInput(key.Kid, canonical)), cancellationToken);

        certificate.CertificateNo = certificateNo;
        certificate.VerificationToken = System.Buffers.Text.Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));
        certificate.PrivateSalt = salt;
        certificate.CanonicalHash = canonicalHash;
        certificate.Signature = signature;
        certificate.SigningKeyId = key.Id;
        certificate.Status = CertificateStatus.Issued;
        certificate.ApprovedById = userId;
        certificate.IssuedAt = now;
        certificate.UpdatedAt = now;

        var entry = await ledger.AppendAsync(LedgerEventType.Issued, certificate.Id, certificateNo, canonicalHash, cancellationToken);
        await audit.WriteAsync(
            new AuditEntry(AuditActions.Approve, "Certificate", certificate.Id.ToString(), new { certificateNo, kid = key.Kid, ledgerSequence = entry.Sequence }),
            cancellationToken);

        return new IssuedCertificate(certificate.Id, certificateNo, now, key.Kid, entry.Sequence);
    }
}
