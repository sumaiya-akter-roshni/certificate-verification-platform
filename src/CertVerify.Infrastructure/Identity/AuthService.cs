using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using CertVerify.Application.Auditing;
using CertVerify.Application.Auth;
using CertVerify.Application.Common;
using CertVerify.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CertVerify.Infrastructure.Identity;

internal sealed partial class AuthService(
    UserManager<ApplicationUser> users,
    CertVerifyDbContext db,
    TokenService tokens,
    IAuditLog audit,
    ICurrentUser currentUser,
    IOptions<JwtOptions> options,
    TimeProvider clock) : IAuthService
{
    private const string AuthenticatorIssuer = "DEB Certificates";
    private const int MaxEmailLength = 256;

    /// <summary>Checked when there is no account, so both answers take the same time and do not tell which emails exist.</summary>
    /// <summary>
    /// A replaced refresh token that comes back this soon is the same browser asking twice: a reload while the first
    /// answer was on its way (the free host wakes up slowly), or an answer that got lost. Later, every session ends.
    /// </summary>
    internal static readonly TimeSpan ReuseGrace = TimeSpan.FromSeconds(30);

    /// <summary>How often a renewal tries again after another call of the same session was faster.</summary>
    private const int MaxAttempts = 3;

    private static readonly Lazy<string> NoAccountHash =
        new(() => new PasswordHasher<ApplicationUser>().HashPassword(new ApplicationUser { FullName = "" }, Guid.NewGuid().ToString()));

    public async Task<InviteAnswer> AcceptInviteAsync(string inviteToken, string password, CancellationToken cancellationToken = default)
    {
        var user = await UserFromStepTokenAsync(inviteToken, TokenService.InvitePurpose, checkStamp: true);
        if (user is null || user.PasswordHash is not null)
        {
            return new InviteAnswer(IsAccepted: false);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var result = await users.AddPasswordAsync(user, password); // also a new security stamp, so the invitation is used up
        if (!result.Succeeded)
        {
            // Two requests with the same invitation: the second one finds the account changed.
            var isUsed = result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure));
            return new InviteAnswer(IsAccepted: false, isUsed ? null : result.Errors.Select(e => e.Description).ToList());
        }

        await audit.WriteAsync(
            new AuditEntry(AuditActions.Update, AuditEntities.User, user.Id.ToString(), new { email = user.Email, passwordSet = true }, ActorId: user.Id),
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new InviteAnswer(IsAccepted: true);
    }

    public async Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > MaxEmailLength || string.IsNullOrEmpty(password))
        {
            return LoginResult.Invalid;
        }

        var user = await users.FindByEmailAsync(email.Trim());
        if (user is null || !user.IsActive || user.PasswordHash is null)
        {
            users.PasswordHasher.VerifyHashedPassword(user ?? new ApplicationUser { FullName = "" }, NoAccountHash.Value, password);
            await AuditFailureAsync(user, email, user is null ? "unknown email" : user.IsActive ? "no password yet" : "inactive account", cancellationToken);
            return LoginResult.Invalid;
        }

        if (await users.IsLockedOutAsync(user))
        {
            await AuditFailureAsync(user, email, "locked", cancellationToken);
            return LoginResult.Locked;
        }

        if (!await users.CheckPasswordAsync(user, password))
        {
            return await CountFailureAsync(user, "wrong password", cancellationToken) == AuthStatus.LockedOut
                ? LoginResult.Locked
                : LoginResult.Invalid;
        }

        return user.TwoFactorEnabled
            ? new LoginResult(LoginStatus.TwoFactorRequired, tokens.CreateStepToken(user, TokenService.ChallengePurpose), tokens.StepTokenLifetime)
            : new LoginResult(LoginStatus.TwoFactorSetupRequired, tokens.CreateStepToken(user, TokenService.SetupPurpose), tokens.StepTokenLifetime);
    }

    public async Task<AuthResult> VerifyTwoFactorAsync(string challengeToken, string code, CancellationToken cancellationToken = default)
    {
        var user = await UserFromStepTokenAsync(challengeToken, TokenService.ChallengePurpose, checkStamp: true);
        if (user is null || !user.TwoFactorEnabled)
        {
            return AuthResult.Fail(AuthStatus.InvalidToken);
        }

        var codeCheck = await CheckCodeAsync(user, code, cancellationToken);
        return codeCheck == AuthStatus.Success
            ? new AuthResult(AuthStatus.Success, await CompleteLoginAsync(user, cancellationToken))
            : AuthResult.Fail(codeCheck);
    }

    public async Task<TwoFactorSetup?> GetTwoFactorSetupAsync(string setupToken, CancellationToken cancellationToken = default)
    {
        var user = await UserFromStepTokenAsync(setupToken, TokenService.SetupPurpose, checkStamp: false);
        if (user is null || user.TwoFactorEnabled)
        {
            return null;
        }

        var key = await users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await users.ResetAuthenticatorKeyAsync(user);
            key = await users.GetAuthenticatorKeyAsync(user);
        }

        var label = UrlEncoder.Default.Encode($"{AuthenticatorIssuer}:{user.Email}");
        var issuer = UrlEncoder.Default.Encode(AuthenticatorIssuer);
        return new TwoFactorSetup(
            FormatKey(key!),
            $"otpauth://totp/{label}?secret={key}&issuer={issuer}&digits=6");
    }

    public async Task<AuthResult> EnableTwoFactorAsync(string setupToken, string code, CancellationToken cancellationToken = default)
    {
        var user = await UserFromStepTokenAsync(setupToken, TokenService.SetupPurpose, checkStamp: false);
        if (user is null || user.TwoFactorEnabled || string.IsNullOrEmpty(await users.GetAuthenticatorKeyAsync(user)))
        {
            return AuthResult.Fail(AuthStatus.InvalidToken);
        }

        var codeCheck = await CheckCodeAsync(user, code, cancellationToken);
        if (codeCheck != AuthStatus.Success)
        {
            return AuthResult.Fail(codeCheck);
        }

        await users.SetTwoFactorEnabledAsync(user, true);
        await audit.WriteAsync(new AuditEntry(AuditActions.TwoFactorEnabled, AuditEntities.User, user.Id.ToString(), ActorId: user.Id), cancellationToken);
        return new AuthResult(AuthStatus.Success, await CompleteLoginAsync(user, cancellationToken));
    }

    public async Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        // A call that loses the race against another call of the same session looks again.
        for (var attempt = 1; ; attempt++)
        {
            var stored = await FindRefreshTokenAsync(refreshToken, cancellationToken, track: false);
            if (stored is null)
            {
                return AuthResult.Fail(AuthStatus.InvalidToken);
            }

            var now = clock.GetUtcNow();
            var (current, isCopy) = stored.RevokedAt is null ? (stored, false) : await NewestInSessionAsync(stored, now, cancellationToken);
            if (current is null)
            {
                if (isCopy)
                {
                    await EndAllSessionsAfterReuseAsync(stored.UserId, now, cancellationToken);
                }
                return AuthResult.Fail(AuthStatus.InvalidToken);
            }

            var result = await ReplaceTokenAsync(current, now, cancellationToken);
            if (result is not null || attempt == MaxAttempts)
            {
                return result ?? AuthResult.Fail(AuthStatus.InvalidToken);
            }
        }
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var stored = await FindRefreshTokenAsync(refreshToken, cancellationToken);
        if (stored is null || stored.RevokedAt is not null)
        {
            return;
        }

        stored.RevokedAt = clock.GetUtcNow();
        await audit.WriteAsync(new AuditEntry(AuditActions.Logout, AuditEntities.User, stored.UserId.ToString(), ActorId: stored.UserId), cancellationToken);
    }

    public async Task<IReadOnlyList<string>?> GetCurrentRolesAsync(Guid userId, string securityStamp, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId && u.IsActive && u.SecurityStamp == securityStamp)
            .Select(u => new
            {
                Roles = db.UserRoles.Where(ur => ur.UserId == u.Id).Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name!).ToList(),
            })
            .SingleOrDefaultAsync(cancellationToken);
        return user?.Roles;
    }

    public async Task<UserProfile?> GetProfileAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || !user.IsActive)
        {
            return null;
        }

        var roles = await users.GetRolesAsync(user);
        return new UserProfile(user.Id, user.FullName, user.Email ?? "", roles.Order().ToList());
    }

    private async Task<ApplicationUser?> UserFromStepTokenAsync(string token, string purpose, bool checkStamp)
    {
        var step = await tokens.ReadStepTokenAsync(token, purpose);
        if (step is null)
        {
            return null;
        }

        var user = await users.FindByIdAsync(step.Value.UserId.ToString());
        if (user is null || !user.IsActive || TokenService.PasswordMark(user) != step.Value.PasswordMark || (checkStamp && user.SecurityStamp != step.Value.Stamp))
        {
            return null;
        }

        return user;
    }

    private async Task<AuthStatus> CheckCodeAsync(ApplicationUser user, string code, CancellationToken cancellationToken)
    {
        if (await users.IsLockedOutAsync(user))
        {
            return AuthStatus.LockedOut;
        }

        var cleaned = (code ?? "").Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
        var key = await users.GetAuthenticatorKeyAsync(user);
        if (key is not null && AuthenticatorCode.MatchingStep(key, cleaned, clock.GetUtcNow()) is { } step)
        {
            if (await UseStepAsync(user.Id, step, cancellationToken))
            {
                return AuthStatus.Success;
            }

            // Not a guess, so it does not count toward the lockout.
            await AuditFailureAsync(user, user.Email, "used code", cancellationToken);
            return AuthStatus.UsedCode;
        }

        return await CountFailureAsync(user, "wrong code", cancellationToken) == AuthStatus.LockedOut
            ? AuthStatus.LockedOut
            : AuthStatus.InvalidCode;
    }

    /// <summary>One UPDATE decides, so the same code sent twice at the same moment still works only once.</summary>
    private async Task<bool> UseStepAsync(Guid userId, long step, CancellationToken cancellationToken) =>
        await db.Users
            .Where(u => u.Id == userId && (u.LastTwoFactorStep == null || u.LastTwoFactorStep < step))
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.LastTwoFactorStep, step), cancellationToken) == 1;

    /// <summary>
    /// Counts a failed password or code. The fifth failure locks the account (Identity lockout options). One UPDATE
    /// counts, because UserManager.AccessFailedAsync loses all but one of the failures that arrive at the same moment.
    /// </summary>
    private async Task<AuthStatus> CountFailureAsync(ApplicationUser user, string reason, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var lockout = users.Options.Lockout;
        DateTimeOffset? lockedUntil = now + lockout.DefaultLockoutTimeSpan;
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(
            set => set
                .SetProperty(u => u.LockoutEnd, u => u.AccessFailedCount + 1 >= lockout.MaxFailedAccessAttempts ? lockedUntil : u.LockoutEnd)
                .SetProperty(u => u.AccessFailedCount, u => u.AccessFailedCount + 1 >= lockout.MaxFailedAccessAttempts ? 0 : u.AccessFailedCount + 1),
            cancellationToken);
        var locked = await db.Users.AnyAsync(u => u.Id == user.Id && u.LockoutEnd > now, cancellationToken);
        await AuditFailureAsync(user, user.Email, locked ? $"{reason}, now locked" : reason, cancellationToken);
        return locked ? AuthStatus.LockedOut : AuthStatus.InvalidCode;
    }

    private async Task<IssuedTokens> CompleteLoginAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await users.ResetAccessFailedCountAsync(user);
        user.LastLoginAt = now;
        await users.UpdateAsync(user);

        var (accessToken, accessExpires) = tokens.CreateAccessToken(user, await users.GetRolesAsync(user));
        var (refreshToken, row) = AddRefreshToken(user.Id, now);
        await audit.WriteAsync(new AuditEntry(AuditActions.Login, AuditEntities.User, user.Id.ToString(), ActorId: user.Id), cancellationToken);

        return new IssuedTokens(accessToken, accessExpires, refreshToken, row.ExpiresAt);
    }

    private (string Token, RefreshToken Row) AddRefreshToken(Guid userId, DateTimeOffset now)
    {
        var (token, hash) = TokenService.NewRefreshToken();
        var row = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenHash = hash,
            CreatedAt = now,
            ExpiresAt = now.AddDays(options.Value.RefreshTokenDays),
            CreatedByIp = currentUser.IpAddress,
        };
        db.RefreshTokens.Add(row);
        return (token, row);
    }

    private async Task<RefreshToken?> FindRefreshTokenAsync(string token, CancellationToken cancellationToken, bool track = true)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var hash = TokenService.HashRefreshToken(token);
        var rows = track ? db.RefreshTokens : db.RefreshTokens.AsNoTracking();
        return await rows.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
    }

    /// <summary>
    /// What a replaced token that comes back means. Within <see cref="ReuseGrace"/> of its own replacement it is the
    /// same browser asking again: it gets the newest token of its session, or nothing when the session was signed out.
    /// Later it can only be a copy. The time counts from the token itself, so renewing again does not make it longer.
    /// </summary>
    private async Task<(RefreshToken? Newest, bool IsCopy)> NewestInSessionAsync(RefreshToken replaced, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (now - replaced.RevokedAt > ReuseGrace)
        {
            return (null, replaced.ReplacedByTokenId is not null);
        }

        var token = replaced;
        for (var step = 0; step < MaxAttempts * 2 && token.ReplacedByTokenId is { } nextId; step++)
        {
            token = await db.RefreshTokens.AsNoTracking().SingleAsync(t => t.Id == nextId, cancellationToken);
            if (token.RevokedAt is null)
            {
                return (token.ExpiresAt > now ? token : null, false);
            }
        }
        return (null, false); // signed out: there is nothing to give, and nothing to end
    }

    /// <summary>Gives new tokens for this one, which then stops working. Null when another call replaced it first.</summary>
    private async Task<AuthResult?> ReplaceTokenAsync(RefreshToken current, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(current.UserId.ToString());
        if (current.ExpiresAt <= now || user is null || !user.IsActive || await users.IsLockedOutAsync(user))
        {
            return AuthResult.Fail(AuthStatus.InvalidToken);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (newToken, newRow) = AddRefreshToken(user.Id, now);
        await db.SaveChangesAsync(cancellationToken);

        // Only one caller can swap a token. The other one waits for the first to finish, and then finds nothing to swap.
        var swapped = await db.RefreshTokens
            .Where(t => t.Id == current.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(set => set
                .SetProperty(t => t.RevokedAt, now)
                .SetProperty(t => t.ReplacedByTokenId, newRow.Id), cancellationToken);
        if (swapped == 0)
        {
            db.Entry(newRow).State = EntityState.Detached; // its row goes with the transaction
            return null;
        }

        await transaction.CommitAsync(cancellationToken);
        var (accessToken, accessExpires) = tokens.CreateAccessToken(user, await users.GetRolesAsync(user));
        return new AuthResult(AuthStatus.Success, new IssuedTokens(accessToken, accessExpires, newToken, newRow.ExpiresAt));
    }

    /// <summary>An old refresh token came back: someone may have copied it, so every session of the user ends.</summary>
    private async Task EndAllSessionsAfterReuseAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAt, now), cancellationToken);
        await audit.WriteAsync(new AuditEntry(AuditActions.RefreshTokenReused, AuditEntities.User, userId.ToString(), ActorId: userId), cancellationToken);
    }

    /// <summary>
    /// The audit log is kept for good. A password typed into the email box must not get into it, so only text that
    /// looks like an email address is written down.
    /// </summary>
    private Task AuditFailureAsync(ApplicationUser? user, string? typed, string reason, CancellationToken cancellationToken)
    {
        var email = user?.Email ?? (typed is not null && EmailFormat().IsMatch(typed.Trim()) ? typed.Trim() : "(not an email address)");
        return audit.WriteAsync(
            new AuditEntry(AuditActions.LoginFailed, AuditEntities.User, user?.Id.ToString(), new { email, reason }, ActorId: user?.Id),
            cancellationToken);
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailFormat();

    private static string FormatKey(string key) =>
        string.Join(' ', key.ToLowerInvariant().Chunk(4).Select(chunk => new string(chunk)));
}
