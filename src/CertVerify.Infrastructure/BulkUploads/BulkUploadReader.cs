using System.Linq.Expressions;
using AutoMapper;
using AutoMapper.QueryableExtensions;
using CertVerify.Application.BulkUploads;
using CertVerify.Application.Common;
using CertVerify.Domain.BulkUploads;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.BulkUploads;

internal sealed class BulkUploadReader(CertVerifyDbContext db, IMapper mapper) : IBulkUploadReader
{
    public async Task<PagedResult<BulkUploadSummary>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var total = await db.BulkUploads.CountAsync(cancellationToken);
        var items = await Summaries(db.BulkUploads
                .OrderByDescending(u => u.UploadedAt).ThenByDescending(u => u.Id)
                .Skip((page - 1) * pageSize).Take(pageSize))
            .ToListAsync(cancellationToken);
        return new PagedResult<BulkUploadSummary>(items, page, pageSize, total);
    }

    public Task<BulkUploadSummary?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        Summaries(db.BulkUploads.Where(u => u.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public async Task<PagedResult<RowError>?> ListErrorsAsync(Guid id, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (!await db.BulkUploads.AnyAsync(u => u.Id == id, cancellationToken))
        {
            return null;
        }

        var errors = db.BulkUploadRowErrors.AsNoTracking().Where(e => e.BulkUploadId == id);
        var total = await errors.CountAsync(cancellationToken);
        var items = await errors
            .OrderBy(e => e.RowNumber).ThenBy(ColumnOrder).ThenBy(e => e.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ProjectTo<RowError>(mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);
        return new PagedResult<RowError>(items, page, pageSize, total);
    }

    public IAsyncEnumerable<RowError> AllErrorsAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.BulkUploadRowErrors.AsNoTracking()
            .Where(e => e.BulkUploadId == id)
            .OrderBy(e => e.RowNumber).ThenBy(ColumnOrder).ThenBy(e => e.Id)
            .ProjectTo<RowError>(mapper.ConfigurationProvider)
            .AsAsyncEnumerable();

    public async Task<PagedResult<PreviewRow>?> ListRowsAsync(Guid id, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (!await db.BulkUploads.AnyAsync(u => u.Id == id, cancellationToken))
        {
            return null;
        }

        var rows = db.BulkUploadRows.AsNoTracking().Where(r => r.BulkUploadId == id);
        var total = await rows.CountAsync(cancellationToken);
        var items = await (
                from r in rows.OrderBy(r => r.RowNumber).Skip((page - 1) * pageSize).Take(pageSize)
                join e in db.Exams on r.ExamId equals e.Id
                join i in db.Institutions on r.InstitutionId equals i.Id
                orderby r.RowNumber
                select new PreviewRow(
                    r.RowNumber, e.DisplayName, i.Eiin, i.Name, r.RollNo, r.RegistrationNo, r.StudentGroup, r.Gpa,
                    r.StudentName, r.FatherName, r.MotherName, r.DateOfBirth))
            .ToListAsync(cancellationToken);
        return new PagedResult<PreviewRow>(items, page, pageSize, total);
    }

    /// <summary>
    /// The place of the column in the template, as a CASE in SQL, so the reasons of one row come in the order of its
    /// columns. The order in which SQL Server numbered them in the bulk copy is not promised.
    /// </summary>
    private static readonly Expression<Func<BulkUploadRowError, int>> ColumnOrder = OrderOfColumns();

    private static Expression<Func<BulkUploadRowError, int>> OrderOfColumns()
    {
        var error = Expression.Parameter(typeof(BulkUploadRowError), "e");
        var column = Expression.Property(error, nameof(BulkUploadRowError.ColumnName));
        Expression order = Expression.Constant(UploadColumns.All.Count);
        for (var i = UploadColumns.All.Count - 1; i >= 0; i--)
        {
            order = Expression.Condition(Expression.Equal(column, Expression.Constant(UploadColumns.All[i].Name)), Expression.Constant(i), order);
        }

        return Expression.Lambda<Func<BulkUploadRowError, int>>(order, error);
    }

    private IQueryable<BulkUploadSummary> Summaries(IQueryable<BulkUpload> uploads) =>
        from u in uploads.AsNoTracking()
        select new BulkUploadSummary(
            u.Id, u.FileName, u.Status, u.TotalRows, u.ValidRows, u.InvalidRows, u.ImportedRows, u.SkippedRows, u.UploadedAt,
            u.CompletedAt, u.UploadedById, db.Users.Where(user => user.Id == u.UploadedById).Select(user => user.FullName).FirstOrDefault());
}
