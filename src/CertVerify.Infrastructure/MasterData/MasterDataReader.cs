using AutoMapper;
using AutoMapper.QueryableExtensions;
using CertVerify.Application.Common;
using CertVerify.Application.MasterData;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.MasterData;

internal sealed class MasterDataReader(CertVerifyDbContext db, IMapper mapper) : IMasterDataReader
{
    public async Task<IReadOnlyList<ExamItem>> ListExamsAsync(CancellationToken cancellationToken = default) =>
        await db.Exams.AsNoTracking()
            .OrderByDescending(e => e.Year).ThenBy(e => e.Type)
            .ProjectTo<ExamItem>(mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

    public Task<ExamItem?> FindExamAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Exams.AsNoTracking()
            .Where(e => e.Id == id)
            .ProjectTo<ExamItem>(mapper.ConfigurationProvider)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<PagedResult<InstitutionItem>> SearchInstitutionsAsync(string? search, bool includeInactive, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = db.Institutions.AsNoTracking().Where(i => i.IsActive || includeInactive);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = "%" + EscapeLike(search.Trim()) + "%";
            query = query.Where(i => EF.Functions.Like(i.Name, pattern, "\\") || EF.Functions.Like(i.Eiin, pattern, "\\"));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(i => i.Name).ThenBy(i => i.Eiin)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ProjectTo<InstitutionItem>(mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);
        return new PagedResult<InstitutionItem>(items, page, pageSize, total);
    }

    public Task<InstitutionItem?> FindInstitutionAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Institutions.AsNoTracking()
            .Where(i => i.Id == id)
            .ProjectTo<InstitutionItem>(mapper.ConfigurationProvider)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<bool> IsActiveInstitutionAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Institutions.AnyAsync(i => i.Id == id && i.IsActive, cancellationToken);

    public async Task<IReadOnlyList<InstitutionItem>> FindInstitutionsAsync(IReadOnlyCollection<string> eiins, CancellationToken cancellationToken = default)
    {
        var found = new List<InstitutionItem>();
        foreach (var part in eiins.Chunk(QueryLists.PartSize))
        {
            found.AddRange(await db.Institutions.AsNoTracking()
                .Where(i => part.Contains(i.Eiin))
                .ProjectTo<InstitutionItem>(mapper.ConfigurationProvider)
                .ToListAsync(cancellationToken));
        }

        return found;
    }

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
             .Replace("%", "\\%", StringComparison.Ordinal)
             .Replace("_", "\\_", StringComparison.Ordinal)
             .Replace("[", "\\[", StringComparison.Ordinal);
}
