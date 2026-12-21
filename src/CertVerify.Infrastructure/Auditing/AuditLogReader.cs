using System.Runtime.CompilerServices;
using AutoMapper;
using AutoMapper.QueryableExtensions;
using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.Auditing;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Auditing;

internal sealed class AuditLogReader(CertVerifyDbContext db, IMapper mapper) : IAuditLogReader
{
    private const int PartSize = 500;

    public async Task<PagedResult<AuditLogItem>> ListAsync(AuditLogFilter filter, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var logs = await FilterAsync(filter, cancellationToken);
        var total = await logs.CountAsync(cancellationToken);
        var items = await ReadAsync(logs.OrderByDescending(a => a.Id).Skip((page - 1) * pageSize).Take(pageSize), cancellationToken);
        return new PagedResult<AuditLogItem>(items, page, pageSize, total);
    }

    public async IAsyncEnumerable<AuditLogItem> ReadAllAsync(AuditLogFilter filter, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var logs = await FilterAsync(filter, cancellationToken);
        var last = long.MaxValue;
        List<AuditLogItem> part;
        do
        {
            var before = last;
            part = await ReadAsync(logs.Where(a => a.Id < before).OrderByDescending(a => a.Id).Take(PartSize), cancellationToken);
            foreach (var item in part)
            {
                last = item.Id;
                yield return item;
            }
        }
        while (part.Count == PartSize);
    }

    public async Task<IReadOnlyList<AuditLogItem>?> CertificateHistoryAsync(Guid certificateId, CancellationToken cancellationToken = default)
    {
        if (!await db.Certificates.AnyAsync(c => c.Id == certificateId, cancellationToken))
        {
            return null;
        }

        var items = await ReadAsync(AboutCertificate(db.AuditLogs, certificateId), cancellationToken);
        items.Reverse();
        return items;
    }

    private static IQueryable<AuditLog> AboutCertificate(IQueryable<AuditLog> logs, Guid certificateId)
    {
        var entityId = certificateId.ToString();
        return logs.Where(a => a.EntityType == AuditEntities.Certificate && a.EntityId == entityId);
    }

    private async Task<IQueryable<AuditLog>> FilterAsync(AuditLogFilter filter, CancellationToken cancellationToken)
    {
        var logs = db.AuditLogs.AsQueryable();
        if (filter.CertificateNo?.Trim() is { Length: > 0 } number)
        {
            var id = await db.Certificates.Where(c => c.CertificateNo == number).Select(c => c.Id).SingleOrDefaultAsync(cancellationToken);
            logs = AboutCertificate(logs, id); // an unknown number gives the empty id, which no entry has
        }
        if (filter.User?.Trim() is { Length: > 0 } user)
        {
            logs = logs.Where(a => db.Users.Any(u => u.Id == a.UserId && (u.FullName.Contains(user) || u.Email!.Contains(user))));
        }
        if (filter.Action?.Trim() is { Length: > 0 } action)
        {
            logs = logs.Where(a => a.Action == action);
        }
        if (filter.From is { } from)
        {
            var start = BoardCalendar.StartOf(from);
            logs = logs.Where(a => a.OccurredAt >= start);
        }
        if (filter.To is { } to && to < DateOnly.MaxValue)
        {
            var end = BoardCalendar.StartOf(to.AddDays(1));
            logs = logs.Where(a => a.OccurredAt < end);
        }
        return logs;
    }

    /// <summary>The entries with their names, newest first.</summary>
    private async Task<List<AuditLogItem>> ReadAsync(IQueryable<AuditLog> logs, CancellationToken cancellationToken)
    {
        var rows =
            from log in logs
            join u in db.Users on log.UserId equals u.Id into users
            from u in users.DefaultIfEmpty()
            select new AuditLogRow { Log = log, UserName = u.FullName, UserEmail = u.Email };
        var items = await rows.AsNoTracking().ProjectTo<AuditLogItem>(mapper.ConfigurationProvider).ToListAsync(cancellationToken);

        var ids = items.Select(CertificateId).OfType<Guid>().Distinct().ToList();
        var numbers = await db.Certificates.Where(c => ids.Contains(c.Id) && c.CertificateNo != null).ToDictionaryAsync(c => c.Id, c => c.CertificateNo, cancellationToken);
        return items
            .OrderByDescending(i => i.Id)
            .Select(i => CertificateId(i) is { } id ? i with { CertificateNo = numbers.GetValueOrDefault(id) } : i)
            .ToList();
    }

    private static Guid? CertificateId(AuditLogItem item) =>
        item.EntityType == AuditEntities.Certificate && Guid.TryParse(item.EntityId, out var id) ? id : null;
}
