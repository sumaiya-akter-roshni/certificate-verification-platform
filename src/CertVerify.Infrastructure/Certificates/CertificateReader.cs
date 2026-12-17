using CertVerify.Application.Certificates;
using CertVerify.Application.Common;
using CertVerify.Domain.Certificates;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Certificates;

internal sealed class CertificateReader(CertVerifyDbContext db) : ICertificateReader
{
    public Task<CertificateDetails?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        (from c in db.Certificates.AsNoTracking()
         where c.Id == id
         join e in db.Exams on c.ExamId equals e.Id
         join i in db.Institutions on c.InstitutionId equals i.Id
         join u in db.Users on c.CreatedById equals u.Id
         select new CertificateDetails(
             c.Id, c.CertificateNo, c.Status, c.ExamId, e.DisplayName, c.InstitutionId, i.Name, i.Eiin,
             c.RollNo, c.RegistrationNo, c.StudentGroup, c.Gpa, c.StudentName, c.FatherName, c.MotherName, c.DateOfBirth,
             c.RejectionReason, c.CreatedById, u.FullName, c.CreatedAt, c.UpdatedAt, c.SubmittedAt, c.IssuedAt,
             db.Users.Where(a => a.Id == c.ApprovedById).Select(a => a.FullName).FirstOrDefault(),
             db.SigningKeys.Where(k => k.Id == c.SigningKeyId).Select(k => k.Kid).FirstOrDefault(),
             c.RowVersion))
        .SingleOrDefaultAsync(cancellationToken);

    public async Task<PagedResult<CertificateSummary>> ListAsync(CertificateStatus? status, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var certificates = db.Certificates.AsNoTracking();
        if (status is not null)
        {
            certificates = certificates.Where(c => c.Status == status);
        }

        var total = await certificates.CountAsync(cancellationToken);
        var ordered = status == CertificateStatus.PendingApproval
            ? certificates.OrderBy(c => c.SubmittedAt).ThenBy(c => c.Id)
            : certificates.OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id);

        var items = await (
            from c in ordered.Skip((page - 1) * pageSize).Take(pageSize)
            join e in db.Exams on c.ExamId equals e.Id
            join i in db.Institutions on c.InstitutionId equals i.Id
            join u in db.Users on c.CreatedById equals u.Id
            select new CertificateSummary(
                c.Id, c.CertificateNo, c.Status, e.DisplayName, c.RollNo, c.StudentName, i.Name, c.Gpa,
                c.CreatedById, u.FullName, c.CreatedAt, c.SubmittedAt))
            .ToListAsync(cancellationToken);

        // The joins keep the page's rows but not always their order, so sort again in memory.
        var sorted = status == CertificateStatus.PendingApproval
            ? items.OrderBy(c => c.SubmittedAt).ThenBy(c => c.Id)
            : items.OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id);
        return new PagedResult<CertificateSummary>(sorted.ToList(), page, pageSize, total);
    }
}
