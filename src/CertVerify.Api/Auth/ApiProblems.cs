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

    public static IResult DuplicateRoll(string title) =>
        Problem("duplicate-roll", title, StatusCodes.Status409Conflict);

    /// <summary>422 with one entry per field, shown next to the field.</summary>
    public static IResult Validation(IReadOnlyDictionary<string, string[]> errors) =>
        Results.ValidationProblem(
            errors.ToDictionary(e => e.Key, e => e.Value),
            title: "Some fields are not valid.",
            type: TypeBase + "validation",
            statusCode: StatusCodes.Status422UnprocessableEntity);

    private static IResult Problem(string type, string title, int status) =>
        TypedResults.Problem(type: TypeBase + type, title: title, statusCode: status);
}
