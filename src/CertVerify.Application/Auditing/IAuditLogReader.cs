using CertVerify.Application.Common;
using CertVerify.Domain.Auditing;

namespace CertVerify.Application.Auditing;

/// <summary>An audit entry with the names a person needs to understand it.</summary>
public sealed record AuditLogItem
{
    public required long Id { get; init; }
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>Null when nobody was logged in.</summary>
    public Guid? UserId { get; init; }
    public string? UserName { get; init; }
    public string? UserEmail { get; init; }
    public required string Action { get; init; }
    public required string EntityType { get; init; }
    public string? EntityId { get; init; }

    /// <summary>Only for entries about an issued certificate.</summary>
    public string? CertificateNo { get; init; }

    /// <summary>A JSON document.</summary>
    public string? Details { get; init; }
    public System.Net.IPAddress? IpAddress { get; init; }
}

/// <summary>An audit entry joined with the person who acted: what <see cref="AuditLogItem"/> is mapped from.</summary>
public sealed class AuditLogRow
{
    public required AuditLog Log { get; init; }
    public string? UserName { get; init; }
    public string? UserEmail { get; init; }
}

/// <summary>Reads the audit log. Nothing here can change it.</summary>
public interface IAuditLogReader
{
    /// <summary>Newest first.</summary>
    Task<PagedResult<AuditLogItem>> ListAsync(AuditLogFilter filter, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Every matching entry, newest first, read in small parts so that a long log does not fill the memory.</summary>
    IAsyncEnumerable<AuditLogItem> ReadAllAsync(AuditLogFilter filter, CancellationToken cancellationToken = default);

    /// <summary>US-09: everything done to one certificate, oldest first. Null when there is no such certificate.</summary>
    Task<IReadOnlyList<AuditLogItem>?> CertificateHistoryAsync(Guid certificateId, CancellationToken cancellationToken = default);
}
