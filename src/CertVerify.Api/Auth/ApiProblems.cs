namespace CertVerify.Api.Auth;

/// <summary>Problem Details answers (docs/05_API_Design.md section 6). <c>type</c> is stable; the portal switches on it.</summary>
internal static class ApiProblems
{
    private const string TypeBase = "https://verify.example/errors/";

    public static IResult InvalidCredentials() =>
        Problem("invalid-credentials", "Email or password is wrong.", StatusCodes.Status401Unauthorized);

    public static IResult AccountLocked() =>
        Problem("account-locked", "Account locked. Try again in 15 minutes.", StatusCodes.Status423Locked);

    public static IResult InvalidCode() =>
        Problem("invalid-code", "The code is wrong. Check the time on your phone and try again.", StatusCodes.Status401Unauthorized);

    public static IResult SessionExpired() =>
        Problem("session-expired", "Your session has ended. Please sign in again.", StatusCodes.Status401Unauthorized);

    private static IResult Problem(string type, string title, int status) =>
        TypedResults.Problem(type: TypeBase + type, title: title, statusCode: status);
}
