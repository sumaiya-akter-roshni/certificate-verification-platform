using CertVerify.Domain.Certificates;

namespace CertVerify.Application.Certificates;

/// <summary>
/// Changes to certificates. Nothing is saved here: the change is saved together with its audit entry
/// (<see cref="Auditing.IAuditLog.WriteAsync"/>), in one transaction.
/// </summary>
public interface ICertificateRepository
{
    /// <summary>True if another certificate (any status) already uses this exam and roll.</summary>
    Task<bool> RollExistsAsync(Guid examId, string rollNo, Guid? exceptId = null, CancellationToken cancellationToken = default);

    /// <summary>Which of these exams and rolls a certificate (any status) already uses.</summary>
    Task<IReadOnlySet<(Guid ExamId, string RollNo)>> FindSavedRollsAsync(IReadOnlyCollection<(Guid ExamId, string RollNo)> rolls, CancellationToken cancellationToken = default);

    /// <summary>Loads a certificate to change it. Saving fails with a concurrency error if someone else changed it meanwhile.</summary>
    Task<Certificate?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken = default);

    void Add(Certificate certificate);

    void Add(Revocation revocation);

    void Remove(Certificate certificate);
}
