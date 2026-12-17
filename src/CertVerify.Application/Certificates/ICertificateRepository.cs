using CertVerify.Domain.Certificates;

namespace CertVerify.Application.Certificates;

public interface ICertificateRepository
{
    /// <summary>True if a certificate (any status) already uses this exam and roll.</summary>
    Task<bool> RollExistsAsync(Guid examId, string rollNo, CancellationToken cancellationToken = default);

    /// <summary>Adds the certificate; it is saved with the next audit entry, in the same transaction.</summary>
    void Add(Certificate certificate);
}
