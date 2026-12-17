using CertVerify.Application.Common;
using CertVerify.Application.MasterData;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.MasterData;

internal sealed class MasterDataReader(CertVerifyDbContext db) : IMasterDataReader
{
    public async Task<IReadOnlyList<ExamItem>> ListExamsAsync(CancellationToken cancellationToken = default) =>
        await db.Exams.AsNoTracking()
            .OrderByDescending(e => e.Year).ThenBy(e => e.Type)
            .Select(e => new ExamItem(e.Id, e.Type, e.Year, e.DisplayName))
            .ToListAsync(cancellationToken);

    public Task<ExamItem?> FindExamAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Exams.AsNoTracking()
            .Where(e => e.Id == id)
            .Select(e => new ExamItem(e.Id, e.Type, e.Year, e.DisplayName))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<PagedResult<InstitutionItem>> SearchInstitutionsAsync(string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = db.Institutions.AsNoTracking().Where(i => i.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = "%" + EscapeLike(search.Trim()) + "%";
            query = query.Where(i => EF.Functions.ILike(i.Name, pattern, "\\") || EF.Functions.ILike(i.Eiin, pattern, "\\"));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(i => i.Name).ThenBy(i => i.Eiin)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(i => new InstitutionItem(i.Id, i.Eiin, i.Name, i.District))
            .ToListAsync(cancellationToken);
        return new PagedResult<InstitutionItem>(items, page, pageSize, total);
    }

    public Task<InstitutionItem?> FindInstitutionAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Institutions.AsNoTracking()
            .Where(i => i.Id == id)
            .Select(i => new InstitutionItem(i.Id, i.Eiin, i.Name, i.District))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<bool> IsActiveInstitutionAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Institutions.AnyAsync(i => i.Id == id && i.IsActive, cancellationToken);

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
             .Replace("%", "\\%", StringComparison.Ordinal)
             .Replace("_", "\\_", StringComparison.Ordinal);
}
