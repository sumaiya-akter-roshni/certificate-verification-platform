namespace CertVerify.Application.Auditing;

/// <summary>
/// What happened, written to the audit log.
/// <paramref name="Details"/> is stored as JSON, so never put passwords, tokens or keys in it.
/// <paramref name="ActorId"/> is set only when the person is known but not logged in, for example during login
/// or in the import that runs in the background for the Issuer; otherwise the current user is used.
/// </summary>
public sealed record AuditEntry(
    string Action,
    string EntityType,
    string? EntityId = null,
    object? Details = null,
    Guid? ActorId = null);
