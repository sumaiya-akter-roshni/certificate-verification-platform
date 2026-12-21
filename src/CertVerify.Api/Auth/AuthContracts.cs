namespace CertVerify.Api.Auth;

public sealed record LoginRequest(string? Email, string? Password);

/// <param name="Token">From the invitation link.</param>
public sealed record AcceptInviteRequest(string? Token, string? Password);

/// <summary>Step 1 answer. Exactly one of the two tokens is set.</summary>
public sealed record LoginResponse(
    bool RequiresTwoFactor,
    string? ChallengeToken,
    bool RequiresTwoFactorSetup,
    string? SetupToken,
    int ExpiresIn);

public sealed record TwoFactorRequest(string? ChallengeToken, string? Code);

public sealed record SetupTokenRequest(string? SetupToken);

public sealed record EnableTwoFactorRequest(string? SetupToken, string? Code);

public sealed record TwoFactorSetupResponse(string SharedKey, string AuthenticatorUri);

public sealed record AccessTokenResponse(string AccessToken, int ExpiresIn);

public sealed record MeResponse(Guid Id, string FullName, string Email, IReadOnlyList<string> Roles);
