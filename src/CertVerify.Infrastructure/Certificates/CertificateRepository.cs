using CertVerify.Application.Certificates;
using CertVerify.Domain.Certificates;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Certificates;

internal sealed class CertificateRepository(CertVerifyDbContext db) : ICertificateRepository
{
    public Task<bool> RollExistsAsync(Guid examId, string rollNo, Guid? exceptId = null, CancellationToken cancellationToken = default) =>
        db.Certificates.AnyAsync(c => c.ExamId == examId && c.RollNo == rollNo && c.Id != exceptId, cancellationToken);

    public async Task<IReadOnlySet<(Guid ExamId, string RollNo)>> FindSavedRollsAsync(
        IReadOnlyCollection<(Guid ExamId, string RollNo)> rolls, CancellationToken cancellationToken = default)
    {
        var saved = new HashSet<(Guid ExamId, string RollNo)>();
        foreach (var exam in rolls.GroupBy(roll => roll.ExamId))
        {
            foreach (var part in exam.Select(roll => roll.RollNo).Distinct(StringComparer.Ordinal).Chunk(QueryLists.PartSize))
            {
                var found = await db.Certificates
                    .Where(c => c.ExamId == exam.Key && part.Contains(c.RollNo))
                    .Select(c => c.RollNo)
                    .ToListAsync(cancellationToken);
                saved.UnionWith(found.Select(rollNo => (exam.Key, rollNo)));
            }
        }

        return saved;
    }

    // RowVersion is a concurrency token, so the UPDATE or DELETE only matches the row we read.
    public Task<Certificate?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Certificates.SingleOrDefaultAsync(c => c.Id == id, cancellationToken);

    public void Add(Certificate certificate) => db.Certificates.Add(certificate);

    public void Add(Revocation revocation) => db.Revocations.Add(revocation);

    public void Remove(Certificate certificate) => db.Certificates.Remove(certificate);
}
