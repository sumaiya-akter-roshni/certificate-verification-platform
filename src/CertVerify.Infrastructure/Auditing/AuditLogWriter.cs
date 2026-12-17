using System.Text.Json;
using CertVerify.Application.Auditing;
using CertVerify.Application.Common;
using CertVerify.Domain.Auditing;
using CertVerify.Infrastructure.Persistence;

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
}
