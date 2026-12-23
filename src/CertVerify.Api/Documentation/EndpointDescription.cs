using CertVerify.Api.Auth;

namespace CertVerify.Api.Documentation;

/// <summary>
/// What an endpoint takes and answers, said where it is mapped: an example of the body and of the answer, the headers it
/// sends, and every error it names. The words about it are the comments on its handler. <see cref="EndpointTransformer"/>
/// writes both into the API description.
/// </summary>
internal static class EndpointDescription
{
    /// <summary>One of several examples; Swagger offers them in a list by their names.</summary>
    public sealed record Named<T>(string Name, T Value);

    public sealed record RequestExample(object Value);

    public sealed record AnswerExample(string Name, object Value);

    /// <summary>Words that the code knows better than a comment, such as the columns of a file. They come after the comment.</summary>
    public sealed record Note(string Markdown);

    /// <param name="Example">The start of the file when it is text; null for an image, a PDF or a workbook.</param>
    public sealed record FileAnswer(string ContentType, string? Example);

    public sealed record AnswerHeader(string Name, string Description, string Example);

    public sealed record Errors(IReadOnlyList<ProblemType> Problems);

    /// <summary>A JSON body like this one.</summary>
    public static RouteHandlerBuilder Takes<T>(this RouteHandlerBuilder endpoint, T example) where T : notnull =>
        endpoint.WithMetadata(new RequestExample(example));

    /// <summary>A file as the whole body, in one of these content types. The note says what must be in it, and a text file looks like the example.</summary>
    public static RouteHandlerBuilder TakesFile(this RouteHandlerBuilder endpoint, string note, string example, string contentType, params string[] otherContentTypes) =>
        endpoint.Accepts<string>(contentType, otherContentTypes) // not Stream: that would add a model to the description that nothing uses
            .WithMetadata(new Note(note), new RequestExample(example));

    /// <summary>JSON like this example, when all goes well.</summary>
    public static RouteHandlerBuilder Answers<T>(this RouteHandlerBuilder endpoint, T example, int status = StatusCodes.Status200OK) where T : notnull =>
        endpoint.Produces<T>(status).WithMetadata(new AnswerExample("", example));

    /// <summary>JSON like one of these examples, when all goes well.</summary>
    public static RouteHandlerBuilder AnswersOneOf<T>(this RouteHandlerBuilder endpoint, params Named<T>[] examples) where T : notnull =>
        endpoint.Produces<T>().WithMetadata([.. examples.Select(e => new AnswerExample(e.Name, e.Value))]);

    public static RouteHandlerBuilder AnswersFile(this RouteHandlerBuilder endpoint, string contentType, string? example = null) =>
        endpoint.Produces(StatusCodes.Status200OK, contentType: contentType).WithMetadata(new FileAnswer(contentType, example));

    /// <summary>204: it is done, and there is nothing to say.</summary>
    public static RouteHandlerBuilder AnswersNothing(this RouteHandlerBuilder endpoint) =>
        endpoint.Produces(StatusCodes.Status204NoContent);

    /// <summary>The headers of the good answer that a caller needs.</summary>
    public static RouteHandlerBuilder Sends(this RouteHandlerBuilder endpoint, params AnswerHeader[] headers) =>
        endpoint.WithMetadata([.. headers]);

    /// <summary>
    /// Every error the endpoint names itself. A wrong body or value, a missing login or role, and the request limit are
    /// added without this. The tests fail when an endpoint answers an error that is not here.
    /// </summary>
    public static RouteHandlerBuilder MayAnswer(this RouteHandlerBuilder endpoint, params ProblemType[] problems) =>
        endpoint.WithMetadata(new Errors(problems));

    public static AnswerHeader ETagHeader { get; } = new("ETag", "The version of the draft. Send it back in `If-Match` when you change the draft.", "\"2031\"");

    public static AnswerHeader RefreshCookieSet { get; } = new(
        "Set-Cookie", "The refresh token for `POST /api/v1/auth/refresh`, 7 days. Scripts cannot read it; the browser sends it back by itself.",
        $"{RefreshCookie.Name}=…; path=/; secure; samesite=strict; httponly");

    public static AnswerHeader RefreshCookieCleared { get; } = new(
        "Set-Cookie", "Removes the refresh token from the browser.", $"{RefreshCookie.Name}=; expires=Thu, 01 Jan 1970 00:00:00 GMT; path=/; secure; samesite=strict; httponly");

    public static AnswerHeader Location(string example, string description = "Where to read it.") => new("Location", description, example);

    public static AnswerHeader FileName(string example) => new("Content-Disposition", "The name for the saved file.", $"attachment; filename={example}");
}
