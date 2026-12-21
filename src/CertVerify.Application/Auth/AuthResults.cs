namespace CertVerify.Application.Auth;

public enum LoginStatus
{
    TwoFactorRequired,
    TwoFactorSetupRequired,
    InvalidCredentials,
    LockedOut,
}

/// <summary>
/// Result of step 1. <see cref="StepToken"/> is the challenge token (2FA on)
/// or the setup token (first login). Neither one is an access token.
/// </summary>
public sealed record LoginResult(LoginStatus Status, string? StepToken = null, TimeSpan? StepTokenLifetime = null)
{
    public static LoginResult Invalid { get; } = new(LoginStatus.InvalidCredentials);
    public static LoginResult Locked { get; } = new(LoginStatus.LockedOut);
}

public enum AuthStatus
{
    Success,
    InvalidToken,
    InvalidCode,
    UsedCode,
    LockedOut,
}

public sealed record AuthResult(AuthStatus Status, IssuedTokens? Tokens = null)
{
    public static AuthResult Fail(AuthStatus status) => new(status);
}

/// <param name="PasswordErrors">Null when the invitation itself does not work: used, too old or not ours.</param>
public sealed record InviteAnswer(bool IsAccepted, IReadOnlyList<string>? PasswordErrors = null);

public sealed record IssuedTokens(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);

/// <summary>The key to type into an authenticator app, and the same key as an otpauth URI for a QR code.</summary>
public sealed record TwoFactorSetup(string SharedKey, string AuthenticatorUri);

public sealed record UserProfile(Guid Id, string FullName, string Email, IReadOnlyList<string> Roles);
