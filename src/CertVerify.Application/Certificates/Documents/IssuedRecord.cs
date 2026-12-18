using CertVerify.Application.MasterData;
using CertVerify.Domain.Certificates;

namespace CertVerify.Application.Certificates.Documents;

/// <summary>A certificate with what is needed to rebuild its signed payload. <see cref="Kid"/> is null until it is signed.</summary>
public sealed record IssuedRecord(Certificate Certificate, ExamItem Exam, InstitutionItem Institution, string? Kid);

public interface IIssuedRecordReader
{
    /// <summary>Read-only; null when there is no certificate with this id.</summary>
    Task<IssuedRecord?> FindAsync(Guid id, CancellationToken cancellationToken = default);
}
