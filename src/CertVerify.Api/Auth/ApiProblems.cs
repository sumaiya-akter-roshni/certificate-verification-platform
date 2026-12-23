using System.Text.Json;
using FluentValidation.Results;

namespace CertVerify.Api.Auth;

/// <summary>Problem Details answers (docs/05_API_Design.md section 6), each made from a <see cref="ProblemType"/>.</summary>
internal static class ApiProblems
{
    public static IResult InvalidCredentials() => Problem(ProblemType.InvalidCredentials);

    public static IResult InviteInvalid() => Problem(ProblemType.InviteInvalid);

    public static IResult AccountLocked() => Problem(ProblemType.AccountLocked);

    public static IResult InvalidCode() => Problem(ProblemType.InvalidCode);

    public static IResult UsedCode() => Problem(ProblemType.UsedCode);

    public static IResult SessionExpired() => Problem(ProblemType.SessionExpired);

    public static IResult CrossSite() => Problem(ProblemType.CrossSite);

    public static IResult DuplicateRoll(string title) => Problem(ProblemType.DuplicateRoll, title);

    /// <summary>422 with one entry per field, shown next to the field.</summary>
    public static IResult Validation(IReadOnlyDictionary<string, string[]> errors) =>
        Results.ValidationProblem(
            errors.ToDictionary(e => e.Key, e => e.Value),
            title: ProblemType.Validation.Title,
            type: ProblemType.Validation.Uri,
            statusCode: ProblemType.Validation.Status);

    /// <summary>The same, for a validator that says no.</summary>
    public static IResult Validation(ValidationResult result) => Validation(result.Errors
        .GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
        .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));

    public static IResult FileTooLarge(string title) => Problem(ProblemType.FileTooLarge, title);

    public static IResult NotFound(string title) => Problem(ProblemType.NotFound, title);

    public static IResult NotCreator(string title) => Problem(ProblemType.NotCreator, title);

    public static IResult InvalidStatus(string title) => Problem(ProblemType.InvalidStatus, title);

    public static IResult VersionMismatch(string title) => Problem(ProblemType.VersionMismatch, title);

    public static IResult IfMatchRequired() => Problem(ProblemType.IfMatchRequired);

    public static IResult RecordMismatch(string title) => Problem(ProblemType.RecordMismatch, title);

    public static IResult MakerChecker(string title) => Problem(ProblemType.MakerChecker, title);

    public static IResult SigningUnavailable(string title) => Problem(ProblemType.SigningUnavailable, title);

    public static IResult LedgerBusy(string title) => Problem(ProblemType.LedgerBusy, title);

    /// <param name="title">What the answer says; null for the usual words of this error.</param>
    public static IResult Problem(ProblemType type, string? title = null) =>
        TypedResults.Problem(type: type.Uri, title: title ?? type.Title, statusCode: type.Status);
}
