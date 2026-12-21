using CertVerify.Application.Common;
using CertVerify.Application.Users;
using CertVerify.Domain.Users;
using CertVerify.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CertVerify.Infrastructure.Identity;

internal sealed class StaffAccounts(UserManager<ApplicationUser> users, CertVerifyDbContext db, TokenService tokens, TimeProvider clock) : IStaffAccounts
{
    private static readonly TimeSpan InviteLifetime = TimeSpan.FromDays(3);

    public async Task<PagedResult<StaffMember>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var total = await db.Users.CountAsync(cancellationToken);
        var members = await Members(db.Users.OrderBy(u => u.FullName).ThenBy(u => u.Email).Skip((page - 1) * pageSize).Take(pageSize)).ToListAsync(cancellationToken);
        return new PagedResult<StaffMember>(members, page, pageSize, total);
    }

    public Task<StaffMember?> FindAsync(Guid id, CancellationToken cancellationToken = default) =>
        Members(db.Users.Where(u => u.Id == id)).SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> LockSuperAdminAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // Every change of an account takes this lock first, so the changes run one after the other.
        var role = StaffRoles.SuperAdmin;
        await db.Database.ExecuteSqlAsync($"SELECT Id FROM AspNetRoles WITH (UPDLOCK, HOLDLOCK) WHERE Name = {role}", cancellationToken);
        return await Members(db.Users.Where(u => u.Id == id)).SingleOrDefaultAsync(cancellationToken) is { State: StaffState.Active } member
            && member.Roles.Contains(role);
    }

    public async Task<StaffInvite?> CreateAsync(string fullName, string email, IReadOnlyList<string> roles, CancellationToken cancellationToken = default)
    {
        if (await users.FindByEmailAsync(email) is not null)
        {
            return null;
        }

        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = email, Email = email, FullName = fullName, CreatedAt = clock.GetUtcNow() };
        try
        {
            Check(await users.CreateAsync(user));
        }
        catch (DbUpdateException e) when (e.IsDuplicate())
        {
            return null; // someone invited the same person at the same moment
        }
        Check(await users.AddToRolesAsync(user, roles));
        return Invite(user);
    }

    public async Task SetRolesAsync(Guid id, IReadOnlyList<string> roles, CancellationToken cancellationToken = default)
    {
        var user = await GetAsync(id);
        var current = await users.GetRolesAsync(user);
        Check(await users.RemoveFromRolesAsync(user, current.Except(roles)));
        Check(await users.AddToRolesAsync(user, roles.Except(current)));
    }

    public async Task SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken = default)
    {
        var user = await GetAsync(id);
        user.IsActive = isActive;
        Check(await users.UpdateSecurityStampAsync(user)); // access tokens carry the stamp, so the older ones stop working
        await EndSessionsAsync(id, cancellationToken);
    }

    public async Task<StaffInvite> InviteAgainAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await GetAsync(id);
        user.PasswordHash = null;
        user.TwoFactorEnabled = false;
        user.AccessFailedCount = 0;
        user.LockoutEnd = null;
        Check(await users.ResetAuthenticatorKeyAsync(user)); // also a new security stamp
        await db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(set => set.SetProperty(u => u.LastTwoFactorStep, (long?)null), cancellationToken); // it belongs to the old key
        await EndSessionsAsync(id, cancellationToken);
        return Invite(user);
    }

    private StaffInvite Invite(ApplicationUser user) =>
        new(user.Id, tokens.CreateStepToken(user, TokenService.InvitePurpose, InviteLifetime), clock.GetUtcNow() + InviteLifetime);

    private async Task<ApplicationUser> GetAsync(Guid id) =>
        await users.FindByIdAsync(id.ToString()) ?? throw new InvalidOperationException($"Account {id} is missing.");

    private async Task EndSessionsAsync(Guid id, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await db.RefreshTokens
            .Where(t => t.UserId == id && t.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAt, now), cancellationToken);
    }

    private IQueryable<StaffMember> Members(IQueryable<ApplicationUser> accounts) =>
        accounts.AsNoTracking().Select(u => new StaffMember
        {
            Id = u.Id,
            FullName = u.FullName,
            Email = u.Email!,
            Roles = db.UserRoles.Where(ur => ur.UserId == u.Id).Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name!).OrderBy(name => name).ToList(),
            State = !u.IsActive ? StaffState.Off : u.PasswordHash == null ? StaffState.Invited : StaffState.Active,
            CreatedAt = u.CreatedAt,
            LastLoginAt = u.LastLoginAt,
        });

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException("The account was not saved: " + string.Join(" ", result.Errors.Select(e => e.Description)));
        }
    }
}
