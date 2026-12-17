using CertVerify.Application.Certificates;
using CertVerify.Domain.Certificates;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Certificates;

internal sealed class CertificateRepository(CertVerifyDbContext db) : ICertificateRepository
{
    public Task<bool> RollExistsAsync(Guid examId, string rollNo, CancellationToken cancellationToken = default) =>
        db.Certificates.AnyAsync(c => c.ExamId == examId && c.RollNo == rollNo, cancellationToken);

    public void Add(Certificate certificate) => db.Certificates.Add(certificate);
}
