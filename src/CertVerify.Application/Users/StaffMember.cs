namespace CertVerify.Application.Users;

public enum StaffState
{
    /// <summary>Has an invitation, but no password yet.</summary>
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

/// <summary>What the Super Admin fills in for a new person.</summary>
public sealed record StaffFields(string? FullName, string? Email, IReadOnlyList<string>? Roles);

/// <summary>Null means: leave it as it is.</summary>
public sealed record StaffChange(IReadOnlyList<string>? Roles, bool? IsActive);

/// <summary>The invited person sets a password with this token, once. Whoever holds it can take the account, so it is never logged.</summary>
public sealed record StaffInvite(Guid Id, string Token, DateTimeOffset ExpiresAt);
