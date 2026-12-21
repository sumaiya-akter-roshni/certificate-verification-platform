namespace CertVerify.Application.Auth;

/// <summary>
/// Staff login: password first, then a 6-digit authenticator code.
/// Every failure gives the same answer whether the email exists or not.
/// </summary>
public interface IAuthService
{
    /// <summary>An invited person sets the first password. The invitation works once.</summary>
    Task<InviteAnswer> AcceptInviteAsync(string inviteToken, string password, CancellationToken cancellationToken = default);

    /// <summary>Step 1. Checks the password and counts failures toward the lockout.</summary>
    Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default);

    /// <summary>Step 2. Checks the code and gives the tokens.</summary>
    Task<AuthResult> VerifyTwoFactorAsync(string challengeToken, string code, CancellationToken cancellationToken = default);

    /// <summary>First login only: the key to add to the authenticator app. Null if the setup token is not valid.</summary>
    Task<TwoFactorSetup?> GetTwoFactorSetupAsync(string setupToken, CancellationToken cancellationToken = default);

    /// <summary>First login only: confirms the first code, turns 2FA on and gives the tokens.</summary>
    Task<AuthResult> EnableTwoFactorAsync(string setupToken, string code, CancellationToken cancellationToken = default);

    /// <summary>Swaps a refresh token for new tokens. The old one stops working; reusing it ends every session of that user.</summary>
    Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    /// <summary>Ends the session that owns this refresh token.</summary>
    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken = default);

    /// <summary>
    /// The roles this person has now. Null when an access token with this security stamp must not work any more:
    /// the account was switched off or deleted, or its password or 2FA key changed.
    /// </summary>
    Task<IReadOnlyList<string>?> GetCurrentRolesAsync(Guid userId, string securityStamp, CancellationToken cancellationToken = default);

    Task<UserProfile?> GetProfileAsync(Guid userId, CancellationToken cancellationToken = default);
}
