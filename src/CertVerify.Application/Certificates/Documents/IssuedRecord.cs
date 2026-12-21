using CertVerify.Application.MasterData;
using CertVerify.Domain.Certificates;
using CertVerify.Domain.Exams;
using CertVerify.Domain.Ledger;

namespace CertVerify.Application.Certificates.Documents;

/// <summary>
/// A certificate with what is needed to rebuild its signed payload. <see cref="Kid"/> is null until it is signed;
/// <see cref="RevokedAt"/> is set once it is revoked. <see cref="LedgerEntries"/> are read in the same moment as the certificate.
/// </summary>
public sealed record IssuedRecord(
    Certificate Certificate,
    ExamItem Exam,
    InstitutionItem Institution,
    string? Kid,
    DateTimeOffset? RevokedAt,
    IReadOnlyList<LedgerEntry> LedgerEntries);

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
