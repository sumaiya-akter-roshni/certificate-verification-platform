using CertVerify.Application.MasterData;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.Certificates.Documents;

/// <summary>
/// A certificate with what is needed to rebuild its signed payload. <see cref="Kid"/> is null until it is signed;
/// <see cref="RevokedAt"/> is set once it is revoked.
/// </summary>
public sealed record IssuedRecord(Certificate Certificate, ExamItem Exam, InstitutionItem Institution, string? Kid, DateTimeOffset? RevokedAt = null);

public interface IIssuedRecordReader
{
    /// <summary>Read-only; null when there is no certificate with this id.</summary>
    Task<IssuedRecord?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>By the random token in the QR link. Read-only; null when no certificate has it.</summary>
    Task<IssuedRecord?> FindByTokenAsync(string token, CancellationToken cancellationToken = default);
}
