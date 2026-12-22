using System.Text.Json;
using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.Auditing;
using CertVerify.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Auditing;

internal sealed class AuditLogWriter(
    CertVerifyDbContext db,
    ICurrentUser currentUser,
    TimeProvider clock) : IAuditLog
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.Action);
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.EntityType);

        db.AuditLogs.Add(new AuditLog
        {
            UserId = entry.ActorId ?? currentUser.UserId,
            Action = entry.Action,
            EntityType = entry.EntityType,
            EntityId = entry.EntityId,
            Details = entry.Details is null ? null : JsonSerializer.Serialize(entry.Details, JsonOptions),
            IpAddress = currentUser.IpAddress,
            OccurredAt = clock.GetUtcNow(),
        });

        await db.SaveChangesOrThrowUniqueAsync(cancellationToken);
    }

    /// <summary>
    /// One INSERT … SELECT from a JSON list. The audit log is an append-only ledger table, which takes a plain INSERT
    /// of many rows; the MERGE that EF Core would use for them is refused (see <see cref="CertVerifyDbContext"/>).
    /// </summary>
    public async Task WriteManyAsync(IReadOnlyList<AuditEntry> entries, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count == 0)
        {
            return;
        }

        var now = clock.GetUtcNow();
        var rows = entries.Select(entry =>
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.Action);
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.EntityType);
            return new
            {
                UserId = entry.ActorId ?? currentUser.UserId,
                entry.Action,
                entry.EntityType,
                entry.EntityId,
                Details = entry.Details is null ? null : JsonSerializer.Serialize(entry.Details, JsonOptions),
                IpAddress = currentUser.IpAddress?.ToString(),
                OccurredAt = now,
            };
        }).ToList();

        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO AuditLogs (UserId, Action, EntityType, EntityId, Details, IpAddress, OccurredAt)
            SELECT UserId, Action, EntityType, EntityId, Details, IpAddress, OccurredAt
            FROM OPENJSON({JsonSerializer.Serialize(rows)}) WITH (
                UserId uniqueidentifier, Action nvarchar(50), EntityType nvarchar(100), EntityId nvarchar(100),
                Details nvarchar(max), IpAddress nvarchar(45), OccurredAt datetimeoffset)
            """,
            cancellationToken);
    }
}
