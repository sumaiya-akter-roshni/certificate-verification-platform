using CertVerify.Application.Common;

namespace CertVerify.Application.Users;

/// <summary>Staff accounts in the database. The rules are in <see cref="ManageStaffHandler"/>.</summary>
public interface IStaffAccounts
{
    /// <summary>By name.</summary>
    Task<PagedResult<StaffMember>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default);

    Task<StaffMember?> FindAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>True when this person is a Super Admin now. Until the transaction ends, nobody else can change who is one.</summary>
    Task<bool> LockSuperAdminAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>An account without a password. Null when the email address already has an account.</summary>
    Task<StaffInvite?> CreateAsync(string fullName, string email, IReadOnlyList<string> roles, CancellationToken cancellationToken = default);

    Task SetRolesAsync(Guid id, IReadOnlyList<string> roles, CancellationToken cancellationToken = default);

    /// <summary>Switching off ends every session of the account.</summary>
    Task SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken = default);

    /// <summary>Removes the password, the 2FA key and every session, for a person who lost one of them.</summary>
    Task<StaffInvite> InviteAgainAsync(Guid id, CancellationToken cancellationToken = default);
}
