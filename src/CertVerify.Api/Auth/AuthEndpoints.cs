using System.Security.Claims;
using AutoMapper;
using CertVerify.Application.Auth;
using CertVerify.Api.Setup;
using Microsoft.IdentityModel.JsonWebTokens;

namespace CertVerify.Api.Auth;

/// <summary>Staff login endpoints (docs/05_API_Design.md section 2.1).</summary>
internal static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/v1/auth").WithTags("Auth").AllowAnonymous();

        auth.MapPost("/invite/accept", AcceptInviteAsync).RequireRateLimiting(RateLimits.LoginPolicy).WithSummary("Invited staff: set the first password. Then log in").Produces(StatusCodes.Status204NoContent).MayAnswer(401, 422);
        auth.MapPost("/login", LoginAsync).RequireRateLimiting(RateLimits.LoginPolicy).WithSummary("Step 1: email and password").Produces<LoginResponse>().MayAnswer(401, 423);
        auth.MapPost("/2fa", VerifyTwoFactorAsync).RequireRateLimiting(RateLimits.LoginPolicy).WithSummary("Step 2: the 6-digit code; returns the access token").Produces<AccessTokenResponse>().MayAnswer(401, 423);
        auth.MapPost("/2fa/setup", GetTwoFactorSetupAsync).RequireRateLimiting(RateLimits.LoginPolicy).WithSummary("First login: get the key for the authenticator app").Produces<TwoFactorSetupResponse>().MayAnswer(401);
        auth.MapPost("/2fa/enable", EnableTwoFactorAsync).RequireRateLimiting(RateLimits.LoginPolicy).WithSummary("First login: confirm the first code; returns the access token").Produces<AccessTokenResponse>().MayAnswer(401, 423);
        auth.MapPost("/refresh", RefreshAsync).RequireRateLimiting(RateLimits.SessionPolicy).AddEndpointFilter<SameOriginFilter>().WithSummary("New access token from the refresh cookie").Produces<AccessTokenResponse>().MayAnswer(401, 403);
        auth.MapPost("/logout", LogoutAsync).RequireRateLimiting(RateLimits.SessionPolicy).AddEndpointFilter<SameOriginFilter>().WithSummary("End the session").Produces(StatusCodes.Status204NoContent).MayAnswer(403);

        app.MapGet("/api/v1/me", MeAsync).WithTags("Auth").RequireAuthorization().WithSummary("Who is logged in").Produces<MeResponse>();
        return app;
    }

    private static async Task<IResult> AcceptInviteAsync(AcceptInviteRequest request, IAuthService auth, CancellationToken ct)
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

    private static async Task<IResult> LoginAsync(LoginRequest request, IAuthService auth, CancellationToken ct)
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

    private static async Task<IResult> VerifyTwoFactorAsync(TwoFactorRequest request, IAuthService auth, HttpResponse response, CancellationToken ct) =>
        TokensOrProblem(await auth.VerifyTwoFactorAsync(request.ChallengeToken ?? "", request.Code ?? "", ct), response);

    private static async Task<IResult> GetTwoFactorSetupAsync(SetupTokenRequest request, IAuthService auth, IMapper mapper, CancellationToken ct)
    {
        var setup = await auth.GetTwoFactorSetupAsync(request.SetupToken ?? "", ct);
        return setup is null
            ? ApiProblems.SessionExpired()
            : TypedResults.Ok(mapper.Map<TwoFactorSetupResponse>(setup));
    }

    private static async Task<IResult> EnableTwoFactorAsync(EnableTwoFactorRequest request, IAuthService auth, HttpResponse response, CancellationToken ct) =>
        TokensOrProblem(await auth.EnableTwoFactorAsync(request.SetupToken ?? "", request.Code ?? "", ct), response);

    private static async Task<IResult> RefreshAsync(HttpRequest request, IAuthService auth, CancellationToken ct)
    {
        var result = await auth.RefreshAsync(RefreshCookie.Read(request), ct);
        if (result.Status != AuthStatus.Success)
        {
            RefreshCookie.Clear(request.HttpContext.Response);
        }
        return TokensOrProblem(result, request.HttpContext.Response);
    }

    private static async Task<IResult> LogoutAsync(HttpRequest request, IAuthService auth, CancellationToken ct)
    {
        await auth.LogoutAsync(RefreshCookie.Read(request), ct);
        RefreshCookie.Clear(request.HttpContext.Response);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> MeAsync(ClaimsPrincipal user, IAuthService auth, IMapper mapper, CancellationToken ct)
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
