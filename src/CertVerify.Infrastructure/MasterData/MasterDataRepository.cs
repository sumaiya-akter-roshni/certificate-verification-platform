using CertVerify.Application.MasterData;
using CertVerify.Domain.Exams;
using CertVerify.Domain.Institutions;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.MasterData;

internal sealed class MasterDataRepository(CertVerifyDbContext db) : IMasterDataRepository
{
    public void Add(Exam exam) => db.Exams.Add(exam);

    public void Add(Institution institution) => db.Institutions.Add(institution);

    public Task<Institution?> FindInstitutionAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Institutions.SingleOrDefaultAsync(i => i.Id == id, cancellationToken);
}
