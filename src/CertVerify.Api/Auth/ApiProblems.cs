using System.Text.Json;
using FluentValidation.Results;

namespace CertVerify.Api.Auth;

/// <summary>Problem Details answers (docs/05_API_Design.md section 6). <c>type</c> is stable; the staff pages switch on it.</summary>
internal static class ApiProblems
{
    private const string TypeBase = "https://verify.example/errors/";

    public static IResult InvalidCredentials() =>
        Problem("invalid-credentials", "Email or password is wrong.", StatusCodes.Status401Unauthorized);

    public static IResult InviteInvalid() =>
        Problem("invite-invalid", "This invitation was used already or is too old. Ask a Super Admin for a new one.", StatusCodes.Status401Unauthorized);

    public static IResult AccountLocked() =>
        Problem("account-locked", "Account locked. Try again in 15 minutes.", StatusCodes.Status423Locked);

    public static IResult InvalidCode() =>
        Problem("invalid-code", "The code is wrong. Check the time on your phone and try again.", StatusCodes.Status401Unauthorized);

    public static IResult UsedCode() =>
        Problem("used-code", "This code was used already. Wait for the next one in your app.", StatusCodes.Status401Unauthorized);

    public static IResult SessionExpired() =>
        Problem("session-expired", "Your session has ended. Please sign in again.", StatusCodes.Status401Unauthorized);

    public static IResult CrossSite() =>
        Problem("cross-site", "This request came from another site.", StatusCodes.Status403Forbidden);

    public static IResult DuplicateRoll(string title) =>
        Problem("duplicate-roll", title, StatusCodes.Status409Conflict);

    /// <summary>422 with one entry per field, shown next to the field.</summary>
    public static IResult Validation(IReadOnlyDictionary<string, string[]> errors) =>
        Results.ValidationProblem(
            errors.ToDictionary(e => e.Key, e => e.Value),
            title: "Some fields are not valid.",
            type: TypeBase + "validation",
            statusCode: StatusCodes.Status422UnprocessableEntity);

    /// <summary>The same, for a validator that says no.</summary>
    public static IResult Validation(ValidationResult result) => Validation(result.Errors
        .GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
        .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));

    public static IResult FileTooLarge(string title) =>
        Problem("file-too-large", title, StatusCodes.Status413PayloadTooLarge);

    public static IResult NotFound(string title) =>
        Problem("not-found", title, StatusCodes.Status404NotFound);

    public static IResult NotCreator(string title) =>
        Problem("not-creator", title, StatusCodes.Status403Forbidden);

    public static IResult InvalidStatus(string title) =>
        Problem("invalid-status", title, StatusCodes.Status409Conflict);

    public static IResult VersionMismatch(string title) =>
        Problem("version-mismatch", title, StatusCodes.Status412PreconditionFailed);

    public static IResult IfMatchRequired() =>
        Problem("if-match-required", "Send the ETag you received in an If-Match header.", StatusCodes.Status428PreconditionRequired);

    public static IResult RecordMismatch(string title) =>
        Problem("record-mismatch", title, StatusCodes.Status409Conflict);

    public static IResult MakerChecker(string title) =>
        Problem("maker-checker", title, StatusCodes.Status403Forbidden);

    public static IResult SigningUnavailable(string title) =>
        Problem("signing-unavailable", title, StatusCodes.Status503ServiceUnavailable);

    public static IResult LedgerBusy(string title) =>
        Problem("ledger-busy", title, StatusCodes.Status503ServiceUnavailable);

    public static IResult Problem(string type, string title, int status) =>
        TypedResults.Problem(type: TypeBase + type, title: title, statusCode: status);
}
