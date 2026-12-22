namespace CertVerify.Api.Setup;

/// <summary>Which errors an endpoint can answer, for the API description.</summary>
internal static class ErrorAnswers
{
    public sealed record Statuses(IReadOnlyList<int> Values);

    /// <summary>400, 401 and 403 of the login, and 429 are added to the description without this.</summary>
    public static RouteHandlerBuilder MayAnswer(this RouteHandlerBuilder endpoint, params int[] statuses) =>
        endpoint.WithMetadata(new Statuses(statuses));

    public static string Describe(int status) => status switch
    {
        StatusCodes.Status401Unauthorized => "The password, code, token or session is wrong or too old.",
        StatusCodes.Status403Forbidden => "This request is not allowed.",
        StatusCodes.Status404NotFound => "It does not exist.",
        StatusCodes.Status408RequestTimeout => "The body did not arrive in time.",
        StatusCodes.Status409Conflict => "It does not fit the state of the data, for example a wrong status or a double entry.",
        StatusCodes.Status412PreconditionFailed => "Somebody changed it in the meantime. Load it again.",
        StatusCodes.Status413PayloadTooLarge => "The file is larger than the limit.",
        StatusCodes.Status422UnprocessableEntity => "Some fields are not valid. errors names each one.",
        StatusCodes.Status423Locked => "The account is locked for 15 minutes.",
        StatusCodes.Status428PreconditionRequired => "The If-Match header is missing.",
        StatusCodes.Status503ServiceUnavailable => "Signing or the ledger is not available now. Nothing was changed.",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Describe this status here."),
    };
}
