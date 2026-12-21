using CertVerify.Application.Auditing;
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

/// <summary>The file a staff member downloads.</summary>
public enum DocumentFile
{
    Qr,
    Pdf,
}

public sealed record DocumentResult(DocumentStatus Status, CertificateDocument? Document = null, string? Message = null);

/// <summary>
/// US-10: the QR and PDF of an issued certificate. The signed payload is rebuilt from the stored record and
/// must hash to the stored CanonicalHash and agree with the ledger; if not, the record was changed after signing and no
/// QR is handed out (it would not verify). Every download is written to the audit log.
/// </summary>
public sealed class GetCertificateDocumentHandler(
    IIssuedRecordReader records,
    IAuditLog audit,
    IOptions<VerificationLinkOptions> links,
    ILogger<GetCertificateDocumentHandler> logger)
{
    public async Task<DocumentResult> HandleAsync(Guid id, DocumentFile file, CancellationToken cancellationToken = default)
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
        var canonical = SignedRecord.Canonical(record);
        if (!SignedRecord.MatchesStoredHash(record, canonical) || !record.AgreesWithLedger())
        {
            logger.LogCritical("Certificate {CertificateId} ({CertificateNo}) no longer matches its signed hash or the ledger.", c.Id, c.CertificateNo);
            return new DocumentResult(
                DocumentStatus.RecordMismatch,
                Message: "The stored record no longer matches what was signed, so no QR is made. Report this to the Super Admin.");
        }

        await audit.WriteAsync(
            new AuditEntry(AuditActions.Download, AuditEntities.Certificate, id.ToString(), new { certificateNo = c.CertificateNo, file = file.ToString() }), cancellationToken);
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
