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
/// Issues one pending certificate inside the caller's transaction: number, private digest, hash, signature, verification
/// token, ledger entry and audit entry. One approval (US-06) and each certificate of "approve all" (US-14) use it, so a
/// certificate of a batch is signed exactly like one approved by hand. The caller checks the creator rule first.
/// </summary>
public sealed class CertificateIssuer(
    IMasterDataReader masterData,
    ICertificateNumbers numbers,
    ISigningService signing,
    ILedgerWriter ledger,
    IAuditLog audit,
    TimeProvider clock)
{
    private const int TokenBytes = 9; // 12 base64url characters, 72 random bits

    public async Task<IssuedCertificate> IssueAsync(Certificate certificate, Guid approverId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        if (certificate.CreatedById == approverId)
        {
            throw new InvalidOperationException($"Certificate {certificate.Id} cannot be approved by the person who created it.");
        }

        var exam = await masterData.FindExamAsync(certificate.ExamId, cancellationToken)
            ?? throw new InvalidOperationException($"Exam {certificate.ExamId} of certificate {certificate.Id} is missing.");
        var institution = await masterData.FindInstitutionAsync(certificate.InstitutionId, cancellationToken)
            ?? throw new InvalidOperationException($"Institution {certificate.InstitutionId} of certificate {certificate.Id} is missing.");

        var key = await signing.GetActiveKeyAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var issueDate = BoardCalendar.Today(now);
        var certificateNo = await numbers.NextAsync(issueDate.Year, cancellationToken);

        var salt = PrivateDigest.NewSalt();
        var payload = SignedPayload.Build(certificate, certificateNo, exam.Type, exam.Year, institution.Eiin, issueDate, salt);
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
        certificate.ApprovedById = approverId;
        certificate.IssuedAt = now;
        certificate.UpdatedAt = now;

        var entry = await ledger.AppendAsync(LedgerEventType.Issued, certificate.Id, certificateNo, canonicalHash, cancellationToken);
        object details = certificate.BulkUploadId is { } bulkUploadId
            ? new { certificateNo, kid = key.Kid, ledgerSequence = entry.Sequence, bulkUploadId }
            : new { certificateNo, kid = key.Kid, ledgerSequence = entry.Sequence };
        await audit.WriteAsync(
            new AuditEntry(AuditActions.Approve, AuditEntities.Certificate, certificate.Id.ToString(), details, ActorId: approverId),
            cancellationToken);

        return new IssuedCertificate(certificate.Id, certificateNo, now, key.Kid, entry.Sequence);
    }
}
