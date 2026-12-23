namespace CertVerify.Application.Users;

/// <summary>`Invited`: has an invitation, but no password yet. `Active`: can sign in. `Off`: switched off.</summary>
public enum StaffState
{
    Invited,
    Active,
    Off,
}

/// <summary>A staff account as the Super Admin sees it.</summary>
public sealed record StaffMember
{
    public required Guid Id { get; init; }
    public required string FullName { get; init; }
    public required string Email { get; init; }
    public required IReadOnlyList<string> Roles { get; init; }
    public required StaffState State { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? LastLoginAt { get; init; }
}

/// <summary>A new person.</summary>
/// <param name="FullName">Their name, up to 150 characters.</param>
/// <param name="Email">The email address they will sign in with. Each account has its own.</param>
/// <param name="Roles">What they may do: `SuperAdmin`, `Issuer`, `Approver` or `Auditor`, at least one.</param>
public sealed record StaffFields(string? FullName, string? Email, IReadOnlyList<string>? Roles);

/// <summary>What to change. A field that is left out stays as it is.</summary>
/// <param name="Roles">All roles they have from now on, at least one. The old ones are replaced.</param>
/// <param name="IsActive">False switches the account off, true switches it on again.</param>
public sealed record StaffChange(IReadOnlyList<string>? Roles = null, bool? IsActive = null);

/// <summary>The invited person sets a password with this token, once. Whoever holds it can take the account, so it is never logged.</summary>
public sealed record StaffInvite(Guid Id, string Token, DateTimeOffset ExpiresAt);
