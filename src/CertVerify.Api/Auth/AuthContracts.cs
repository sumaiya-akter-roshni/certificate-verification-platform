namespace CertVerify.Api.Auth;

/// <summary>Step 1 of the login.</summary>
/// <param name="Email">The email address of a staff account.</param>
/// <param name="Password">The password of that account.</param>
public sealed record LoginRequest(string? Email, string? Password);

/// <summary>The first password of an invited person.</summary>
/// <param name="Token">The token from the invitation link: everything after the #.</param>
/// <param name="Password">At least 10 characters, with a small letter, a capital letter, a digit and another sign, for example an exclamation mark.</param>
public sealed record AcceptInviteRequest(string? Token, string? Password);

/// <summary>What comes after the password. Exactly one of the two tokens is set, and neither one is an access token.</summary>
/// <param name="RequiresTwoFactor">True when the authenticator app is set up: ask for the 6-digit code next.</param>
/// <param name="ChallengeToken">For `POST /api/v1/auth/2fa`. Null at the first login.</param>
/// <param name="RequiresTwoFactorSetup">True at the first login: set up the authenticator app next.</param>
/// <param name="SetupToken">For `POST /api/v1/auth/2fa/setup` and `POST /api/v1/auth/2fa/enable`. Null when the app is set up already.</param>
/// <param name="ExpiresIn">For how many seconds the token works: 300 is 5 minutes.</param>
public sealed record LoginResponse(
    bool RequiresTwoFactor,
    string? ChallengeToken,
    bool RequiresTwoFactorSetup,
    string? SetupToken,
    int ExpiresIn);

/// <summary>Step 2 of the login.</summary>
/// <param name="ChallengeToken">The `challengeToken` from step 1.</param>
/// <param name="Code">The 6 digits that the authenticator app shows now. Spaces and hyphens do not matter.</param>
public sealed record TwoFactorRequest(string? ChallengeToken, string? Code);

/// <summary>Who sets up the authenticator app.</summary>
/// <param name="SetupToken">The `setupToken` from step 1.</param>
public sealed record SetupTokenRequest(string? SetupToken);

/// <summary>The first code of a new authenticator app.</summary>
/// <param name="SetupToken">The `setupToken` from step 1.</param>
/// <param name="Code">The 6 digits that the authenticator app shows now. Spaces and hyphens do not matter.</param>
public sealed record EnableTwoFactorRequest(string? SetupToken, string? Code);

/// <summary>The key for the authenticator app, in two forms.</summary>
/// <param name="SharedKey">To type into the app, in groups of 4 letters.</param>
/// <param name="AuthenticatorUri">The same key as an `otpauth` address. Show it as a QR code, and the app can scan it.</param>
public sealed record TwoFactorSetupResponse(string SharedKey, string AuthenticatorUri);

/// <summary>The key to every staff endpoint.</summary>
/// <param name="AccessToken">Send it with each request in the header `Authorization: Bearer`, followed by the token.</param>
/// <param name="ExpiresIn">For how many seconds it works: 900 is 15 minutes.</param>
public sealed record AccessTokenResponse(string AccessToken, int ExpiresIn);

/// <summary>The person who is signed in.</summary>
/// <param name="Id">The id of the account.</param>
/// <param name="FullName">The name of the person.</param>
/// <param name="Email">The email address they sign in with.</param>
/// <param name="Roles">Their roles now: `SuperAdmin`, `Issuer`, `Approver` or `Auditor`.</param>
public sealed record MeResponse(Guid Id, string FullName, string Email, IReadOnlyList<string> Roles);
