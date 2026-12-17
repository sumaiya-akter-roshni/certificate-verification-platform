using System.Security.Cryptography;
using CertVerify.Application.Common;
using CertVerify.Domain.Certificates;
using CertVerify.Verification;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CertVerify.Application.Certificates.Documents;

public enum DocumentStatus
{
    Done,
    NotFound,
    NotIssued,
    RecordMismatch,
}

public sealed record DocumentResult(DocumentStatus Status, CertificateDocument? Document = null, string? Message = null);

/// <summary>
/// US-10: the QR and PDF of an issued certificate. The signed payload is rebuilt from the stored record and
/// must hash to the stored CanonicalHash; if it does not, the record was changed after signing and no
/// QR is handed out (it would not verify).
/// </summary>
public sealed class GetCertificateDocumentHandler(
    IIssuedRecordReader records,
    IOptions<VerificationLinkOptions> links,
    ILogger<GetCertificateDocumentHandler> logger)
{
    public async Task<DocumentResult> HandleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var record = await records.FindAsync(id, cancellationToken);
        if (record is null)
        {
            return new DocumentResult(DocumentStatus.NotFound, Message: "Certificate not found.");
        }

        var c = record.Certificate;
        if (c.Status != CertificateStatus.Issued)
        {
            return new DocumentResult(DocumentStatus.NotIssued, Message: $"Certificate is {c.Status}. Only issued certificates have a QR and PDF.");
        }

        var issueDate = BoardCalendar.Today(c.IssuedAt!.Value);
        var payload = SignedPayload.Build(c, c.CertificateNo!, record.Exam.Type, record.Exam.Year, record.Institution.Eiin, issueDate, c.PrivateSalt);
        var canonical = payload.ToCanonicalJson();
        if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(canonical), c.CanonicalHash))
        {
            logger.LogCritical("Certificate {CertificateId} ({CertificateNo}) no longer matches its signed hash.", c.Id, c.CertificateNo);
            return new DocumentResult(
                DocumentStatus.RecordMismatch,
                Message: "The stored record no longer matches what was signed, so no QR is made. Report this to the Super Admin.");
        }

        var jws = CertificateJws.Compact(CertificateJws.SigningInput(record.Kid!, canonical), c.Signature!);
        var verifyUrl = $"{links.Value.PublicBaseUrl.TrimEnd('/')}/v/{c.VerificationToken}";

        return new DocumentResult(DocumentStatus.Done, new CertificateDocument(
            c.CertificateNo!,
            c.StudentName,
            c.FatherName,
            c.MotherName,
            c.DateOfBirth,
            record.Exam.DisplayName,
            c.StudentGroup.ToString(),
            c.RollNo,
            c.RegistrationNo,
            record.Institution.Name,
            record.Institution.Eiin,
            CertificatePayload.FormatGpa(c.Gpa),
            issueDate,
            record.Kid!,
            verifyUrl,
            $"{verifyUrl}#{jws}"));
    }
}
