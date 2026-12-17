namespace CertVerify.Application.Auditing;

/// <summary>
/// What happened, written to the audit log.
/// <paramref name="Details"/> is stored as JSON, so never put passwords, tokens or keys in it.
/// </summary>
public sealed record AuditEntry(
    string Action,
    string EntityType,
    string? EntityId = null,
    object? Details = null);
