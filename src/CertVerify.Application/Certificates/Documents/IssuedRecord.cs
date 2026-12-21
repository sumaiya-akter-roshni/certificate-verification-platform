using CertVerify.Application.MasterData;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Exams;
using CertVerify.Domain.Ledger;

namespace CertVerify.Application.Certificates.Documents;

/// <summary>
/// A certificate with what is needed to rebuild its signed payload. <see cref="Kid"/> is null until it is signed;
/// <see cref="Revocation"/> is set once it is revoked. All parts were read at the same moment.
/// </summary>
public sealed record IssuedRecord(
    Certificate Certificate, ExamItem Exam, InstitutionItem Institution, string? Kid, Revocation? Revocation, IReadOnlyList<LedgerEntry> LedgerEntries)
{
    /// <summary>False when the certificate, its revocation or its ledger entries were changed behind the program's back.</summary>
    public bool AgreesWithLedger() => LedgerCertificate.From(Certificate, Revocation).AgreesWith(LedgerEntries);
}

public interface IIssuedRecordReader
{
    /// <summary>Read-only; null when there is no certificate with this id.</summary>
    Task<IssuedRecord?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>By the random token in the QR link. Read-only; null when no certificate has it.</summary>
    Task<IssuedRecord?> FindByTokenAsync(string token, CancellationToken cancellationToken = default);

    /// <summary>By certificate number (DEB-YYYY-NNNNNNN). Read-only; null when none has it.</summary>
    Task<IssuedRecord?> FindByNumberAsync(string certificateNo, CancellationToken cancellationToken = default);

    /// <summary>By exam and roll, which are unique together. Read-only; null when none matches.</summary>
    Task<IssuedRecord?> FindByRollAsync(ExamType examType, short year, string rollNo, CancellationToken cancellationToken = default);
}
