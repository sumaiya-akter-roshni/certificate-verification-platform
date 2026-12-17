using System.Net;

namespace CertVerify.Domain.Auditing;

/// <summary>One staff action: who did what, to which record, from where.</summary>
public class AuditLog
{
    public long Id { get; init; }

    /// <summary>Null when nobody is logged in, for example a failed login.</summary>
    public Guid? UserId { get; init; }
    public required string Action { get; init; }
    public required string EntityType { get; init; }
    public string? EntityId { get; init; }

    /// <summary>Extra data as a JSON document.</summary>
    public string? Details { get; init; }
    public IPAddress? IpAddress { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
}
