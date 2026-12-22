using AutoMapper;
using AutoMapper.QueryableExtensions;
using CertVerify.Application.Certificates;
using CertVerify.Application.Common;
using CertVerify.Domain.Certificates;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Certificates;

internal sealed class CertificateReader(CertVerifyDbContext db, IMapper mapper) : ICertificateReader
{
    public Task<CertificateDetails?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        Rows(db.Certificates.AsNoTracking().Where(c => c.Id == id))
            .ProjectTo<CertificateDetails>(mapper.ConfigurationProvider)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<PagedResult<CertificateSummary>> ListAsync(CertificateFilter filter, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var certificates = Matching(filter);
        var isQueue = filter.Status == CertificateStatus.PendingApproval;

        var total = await certificates.CountAsync(cancellationToken);
        var ordered = isQueue
            ? certificates.OrderBy(c => c.SubmittedAt).ThenBy(c => c.Id)
            : certificates.OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id);

        var items = await Rows(ordered.Skip((page - 1) * pageSize).Take(pageSize))
            .ProjectTo<CertificateSummary>(mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        // The joins keep the page's rows but not always their order, so sort again in memory.
        var sorted = isQueue
            ? items.OrderBy(c => c.SubmittedAt).ThenBy(c => c.Id)
            : items.OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id);
        return new PagedResult<CertificateSummary>(sorted.ToList(), page, pageSize, total);
    }

    private IQueryable<Certificate> Matching(CertificateFilter filter)
    {
        var certificates = db.Certificates.AsNoTracking();
        if (filter.Status is { } status)
        {
            certificates = certificates.Where(c => c.Status == status);
        }
        if (filter.ExamId is { } examId)
        {
            certificates = certificates.Where(c => c.ExamId == examId);
        }
        if (filter.Year is { } year)
        {
            certificates = certificates.Where(c => db.Exams.Any(e => e.Id == c.ExamId && e.Year == year));
        }
        if (filter.InstitutionId is { } institutionId)
        {
            certificates = certificates.Where(c => c.InstitutionId == institutionId);
        }
        if (filter.BulkUploadId is { } bulkUploadId)
        {
            certificates = certificates.Where(c => c.BulkUploadId == bulkUploadId);
        }
        if (filter.Search?.Trim() is { Length: > 0 } text)
        {
            certificates = certificates.Where(c =>
                c.StudentName.Contains(text) || c.CertificateNo!.Contains(text) || c.RollNo.StartsWith(text) || c.RegistrationNo.StartsWith(text));
        }
        return certificates;
    }

    // ProjectTo turns this into SQL that reads only the columns the DTO needs.
    private IQueryable<CertificateRow> Rows(IQueryable<Certificate> certificates) =>
        from c in certificates
        join e in db.Exams on c.ExamId equals e.Id
        join i in db.Institutions on c.InstitutionId equals i.Id
        join u in db.Users on c.CreatedById equals u.Id
        select new CertificateRow
        {
            Certificate = c,
            Exam = e,
            Institution = i,
            CreatedByName = u.FullName,
            ApprovedByName = db.Users.Where(a => a.Id == c.ApprovedById).Select(a => a.FullName).FirstOrDefault(),
            KeyId = db.SigningKeys.Where(k => k.Id == c.SigningKeyId).Select(k => k.Kid).FirstOrDefault(),
        };
}
