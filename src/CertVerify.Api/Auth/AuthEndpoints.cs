using System.Security.Claims;
using AutoMapper;
using CertVerify.Api.Documentation;
using CertVerify.Api.Setup;
using CertVerify.Application.Auth;
using Microsoft.IdentityModel.JsonWebTokens;
using static CertVerify.Api.Documentation.EndpointDescription;

namespace CertVerify.Api.Auth;

/// <summary>Staff login endpoints (docs/05_API_Design.md section 2.1).</summary>
internal static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var steps = app.MapGroup("/api/v1/auth").WithTags("Auth").AllowAnonymous().RequireRateLimiting(RateLimits.LoginPolicy);

        steps.MapPost("/login", LoginAsync).WithName("Login")
            .Takes(Examples.Login).AnswersOneOf(Examples.NextIsTheCode, Examples.NextIsTheSetup)
            .MayAnswer(ProblemType.InvalidCredentials, ProblemType.AccountLocked);
        steps.MapPost("/2fa", VerifyTwoFactorAsync).WithName("VerifyTwoFactor")
            .Takes(Examples.TwoFactorCode).Answers(Examples.AccessToken).Sends(RefreshCookieSet)
            .MayAnswer(ProblemType.InvalidCode, ProblemType.UsedCode, ProblemType.SessionExpired, ProblemType.AccountLocked);
        steps.MapPost("/2fa/setup", GetTwoFactorSetupAsync).WithName("SetUpTwoFactor")
            .Takes(Examples.SetupToken).Answers(Examples.AuthenticatorKey)
            .MayAnswer(ProblemType.SessionExpired);
        steps.MapPost("/2fa/enable", EnableTwoFactorAsync).WithName("EnableTwoFactor")
            .Takes(Examples.FirstCode).Answers(Examples.AccessToken).Sends(RefreshCookieSet)
            .MayAnswer(ProblemType.InvalidCode, ProblemType.UsedCode, ProblemType.SessionExpired, ProblemType.AccountLocked);

        var session = app.MapGroup("/api/v1/auth").WithTags("Auth").AllowAnonymous()
            .RequireRateLimiting(RateLimits.SessionPolicy).AddEndpointFilter<SameOriginFilter>();

        session.MapPost("/refresh", RefreshAsync).WithName("RefreshAccessToken")
            .Answers(Examples.AccessToken).Sends(RefreshCookieSet)
            .MayAnswer(SessionEnded, ProblemType.CrossSite);
        session.MapPost("/logout", LogoutAsync).WithName("Logout")
            .AnswersNothing().Sends(RefreshCookieCleared)
            .MayAnswer(ProblemType.CrossSite);

        app.MapGroup("/api/v1/me").WithTags("Auth").RequireAuthorization()
            .MapGet("", MeAsync).WithName("GetMe").Answers(Examples.Me);

        steps.MapPost("/invite/accept", AcceptInviteAsync).WithName("AcceptInvite")
            .Takes(Examples.FirstPassword).AnswersNothing()
            .MayAnswer(
                ProblemType.InviteInvalid,
                ProblemType.InvalidField("password", "Passwords must be at least 10 characters.", "The password is too short or too simple. `errors.password` says what is missing."));
        return app;
    }

    private static readonly ProblemType SessionEnded = ProblemType.SessionExpired.When(
        "The refresh cookie is missing, older than 7 days or signed out, or the account is switched off or locked. Sign in again.");

    /// <summary>Invited person: set the first password</summary>
    /// <remarks>
    /// A Super Admin invites a person and gives them a link. The link holds the invite token, which works once and for 3 days.
    ///
    /// Sign in afterwards with the new password: `POST /api/v1/auth/login`.
    /// </remarks>
    /// <param name="request">The invite token and the new password.</param>
    /// <returns>The password is set and the invitation is used up.</returns>
    internal static async Task<IResult> AcceptInviteAsync(AcceptInviteRequest request, IAuthService auth, CancellationToken ct)
    {
        var answer = await auth.AcceptInviteAsync(request.Token ?? "", request.Password ?? "", ct);
        if (answer.IsAccepted)
        {
            return TypedResults.NoContent();
        }
        return answer.PasswordErrors is { } errors
            ? ApiProblems.Validation(new Dictionary<string, string[]> { ["password"] = [.. errors] })
            : ApiProblems.InviteInvalid();
    }

    /// <summary>Step 1: email and password</summary>
    /// <remarks>
    /// The answer holds a token for step 2, which works for 5 minutes. Which step comes next depends on the account:
    ///
    /// - `requiresTwoFactor` is true: ask for the 6-digit code and send it with `challengeToken` to `POST /api/v1/auth/2fa`.
    /// - `requiresTwoFactorSetup` is true: this is the first login. Send `setupToken` to `POST /api/v1/auth/2fa/setup`.
    ///
    /// 5 wrong passwords or codes lock the account for 15 minutes; a complete sign-in starts the count again. Every failed try is written to the audit log.
    /// </remarks>
    /// <param name="request">The email address and the password.</param>
    /// <returns>The password is right. The answer says which step comes next; nobody is signed in yet.</returns>
    internal static async Task<IResult> LoginAsync(LoginRequest request, IAuthService auth, CancellationToken ct)
    {
        var result = await auth.LoginAsync(request.Email ?? "", request.Password ?? "", ct);
        var expiresIn = (int)(result.StepTokenLifetime ?? TimeSpan.Zero).TotalSeconds;

        return result.Status switch
        {
            LoginStatus.TwoFactorRequired => TypedResults.Ok(new LoginResponse(true, result.StepToken, false, null, expiresIn)),
            LoginStatus.TwoFactorSetupRequired => TypedResults.Ok(new LoginResponse(false, null, true, result.StepToken, expiresIn)),
            LoginStatus.LockedOut => ApiProblems.AccountLocked(),
            _ => ApiProblems.InvalidCredentials(),
        };
    }

    /// <summary>Step 2: the 6-digit code; gives the access token</summary>
    /// <remarks>
    /// A code works once. The answer holds the access token, and a cookie with the refresh token comes with it.
    ///
    /// On this page: copy `accessToken`, press **Authorize** at the top and paste it.
    /// </remarks>
    /// <param name="request">The token from step 1 and the code.</param>
    /// <returns>Signed in. Send the access token with every staff request.</returns>
    internal static async Task<IResult> VerifyTwoFactorAsync(TwoFactorRequest request, IAuthService auth, HttpResponse response, CancellationToken ct) =>
        TokensOrProblem(await auth.VerifyTwoFactorAsync(request.ChallengeToken ?? "", request.Code ?? "", ct), response);

    /// <summary>First login: get the key for the authenticator app</summary>
    /// <remarks>
    /// Add the key to an authenticator app, such as Google Authenticator or Microsoft Authenticator: type `sharedKey`, or scan a QR code made from `authenticatorUri`.
    /// Then send the first code to `POST /api/v1/auth/2fa/enable`. Asking again before that gives the same key.
    /// </remarks>
    /// <param name="request">The token from step 1.</param>
    /// <returns>The key. It is shown only until the app is confirmed, so keep it secret.</returns>
    internal static async Task<IResult> GetTwoFactorSetupAsync(SetupTokenRequest request, IAuthService auth, IMapper mapper, CancellationToken ct)
    {
        var setup = await auth.GetTwoFactorSetupAsync(request.SetupToken ?? "", ct);
        return setup is null
            ? ApiProblems.SessionExpired()
            : TypedResults.Ok(mapper.Map<TwoFactorSetupResponse>(setup));
    }

    /// <summary>First login: confirm the first code; gives the access token</summary>
    /// <remarks>
    /// The right code proves that the app has the key. From now on every login asks for a code.
    /// </remarks>
    /// <param name="request">The token from step 1 and the first code.</param>
    /// <returns>The app is set up and the person is signed in.</returns>
    internal static async Task<IResult> EnableTwoFactorAsync(EnableTwoFactorRequest request, IAuthService auth, HttpResponse response, CancellationToken ct) =>
        TokensOrProblem(await auth.EnableTwoFactorAsync(request.SetupToken ?? "", request.Code ?? "", ct), response);

    /// <summary>A new access token, from the refresh cookie</summary>
    /// <remarks>
    /// Call it when the access token has ended, and when a page is opened again. It takes no body: the browser sends the cookie `__Host-refreshToken` by itself.
    ///
    /// Each call also replaces the cookie, and the new one works for 7 days. So whoever comes back within 7 days stays signed in.
    ///
    /// An old cookie that comes back more than 30 seconds after it was replaced was probably copied. Then every session of that person ends: no refresh cookie works any more, and an access token only until its 15 minutes are over.
    /// </remarks>
    /// <returns>A new access token, and a new refresh cookie.</returns>
    internal static async Task<IResult> RefreshAsync(HttpRequest request, IAuthService auth, CancellationToken ct)
    {
        var result = await auth.RefreshAsync(RefreshCookie.Read(request), ct);
        if (result.Status != AuthStatus.Success)
        {
            RefreshCookie.Clear(request.HttpContext.Response);
        }
        return TokensOrProblem(result, request.HttpContext.Response);
    }

    /// <summary>Sign out</summary>
    /// <remarks>
    /// Ends the session of the refresh cookie. An access token that was given out before still works until its 15 minutes are over, so the program should forget it.
    /// </remarks>
    /// <returns>Signed out. The answer is the same when nobody was signed in.</returns>
    internal static async Task<IResult> LogoutAsync(HttpRequest request, IAuthService auth, CancellationToken ct)
    {
        await auth.LogoutAsync(RefreshCookie.Read(request), ct);
        RefreshCookie.Clear(request.HttpContext.Response);
        return TypedResults.NoContent();
    }

    /// <summary>Who is signed in</summary>
    /// <remarks>
    /// Use it after the login to greet the person and to show only what their roles allow.
    /// </remarks>
    /// <returns>The person that the access token belongs to.</returns>
    internal static async Task<IResult> MeAsync(ClaimsPrincipal user, IAuthService auth, IMapper mapper, CancellationToken ct)
    {
        if (!Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId))
        {
            return TypedResults.Unauthorized();
        }

        var profile = await auth.GetProfileAsync(userId, ct);
        return profile is null
            ? TypedResults.Unauthorized()
            : TypedResults.Ok(mapper.Map<MeResponse>(profile));
    }

    private static IResult TokensOrProblem(AuthResult result, HttpResponse response)
    {
        if (result is { Status: AuthStatus.Success, Tokens: { } tokens })
        {
            RefreshCookie.Write(response, tokens.RefreshToken, tokens.RefreshTokenExpiresAt);
            var expiresIn = (int)Math.Round((tokens.AccessTokenExpiresAt - DateTimeOffset.UtcNow).TotalSeconds);
            return TypedResults.Ok(new AccessTokenResponse(tokens.AccessToken, expiresIn));
        }

        return result.Status switch
        {
            AuthStatus.LockedOut => ApiProblems.AccountLocked(),
            AuthStatus.InvalidCode => ApiProblems.InvalidCode(),
            AuthStatus.UsedCode => ApiProblems.UsedCode(),
            _ => ApiProblems.SessionExpired(),
        };
    }
}
