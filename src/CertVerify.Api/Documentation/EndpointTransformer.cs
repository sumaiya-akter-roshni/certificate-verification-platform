using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using CertVerify.Api.Auth;
using CertVerify.Api.Setup;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using static CertVerify.Api.Documentation.EndpointDescription;

namespace CertVerify.Api.Documentation;

/// <summary>
/// Describes one endpoint. The words come from the comments on its handler, which .NET has written into the operation
/// already. This adds what the program itself knows: who may call it, the request limit, the examples, the headers and
/// every error. So these cannot differ from what the API does.
/// </summary>
internal sealed class EndpointTransformer(IOptions<AuthorizationOptions> authorization, IOptions<JsonOptions> json, IConfiguration configuration)
    : IOpenApiOperationTransformer
{
    private const string JsonBody = "application/json";
    private const string ProblemBody = "application/problem+json";
    private const string TraceId = "00-4b06e2219098ba2b9405b9594b5d83c2-6f726340218858bc-00";

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        var needsLogin = metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any();
        if (needsLogin)
        {
            // The lock in Swagger: it sends the access token to this endpoint.
            operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(ApiDocumentation.BearerScheme, context.Document)] = [] }];
        }

        var limit = metadata.OfType<EnableRateLimitingAttribute>().LastOrDefault()?.PolicyName;
        operation.Description = string.Join("\n\n",
        [
            $"**Who may call it:** {(needsLogin ? Roles(metadata) : "everyone. No access token is needed.")}",
            operation.Description,
            .. metadata.OfType<Note>().Select(note => note.Markdown),
            .. limit is null ? Array.Empty<string>() : [$"**Limit:** {RateLimits.PerMinute(configuration, limit)} requests a minute from one address."],
        ]);

        DescribeParameters(operation);
        DescribeBody(operation, metadata);
        DescribeAnswer(operation, metadata);
        DescribeErrors(operation, metadata, context.Document!, needsLogin, RateLimits.PerMinute(configuration, limit));
        return Task.CompletedTask;
    }

    /// <summary>The roles that every policy of the endpoint lets in, read from the policies themselves.</summary>
    private string Roles(IList<object> metadata)
    {
        var allowed = metadata.OfType<IAuthorizeData>()
            .Where(data => data.Policy is not null)
            .Select(data => authorization.Value.GetPolicy(data.Policy!)!.Requirements.OfType<RolesAuthorizationRequirement>().SelectMany(r => r.AllowedRoles))
            .ToList();
        return allowed.Count == 0
            ? "every member of staff who is signed in."
            : $"{string.Join(" or ", allowed.Aggregate((all, next) => all.Intersect(next)).Select(role => $"`{role}`"))}.";
    }

    /// <summary>The names as this API writes them everywhere else. It reads them in any case.</summary>
    private static void DescribeParameters(OpenApiOperation operation)
    {
        foreach (var parameter in (operation.Parameters ?? []).OfType<OpenApiParameter>().Where(p => p.In == ParameterLocation.Query))
        {
            parameter.Name = JsonNamingPolicy.CamelCase.ConvertName(parameter.Name!);
        }
    }

    private void DescribeBody(OpenApiOperation operation, IList<object> metadata)
    {
        if (operation.RequestBody is not OpenApiRequestBody body || metadata.OfType<RequestExample>().LastOrDefault() is not { } example)
        {
            return;
        }

        body.Required = true;
        foreach (var (contentType, content) in body.Content ?? new Dictionary<string, OpenApiMediaType>())
        {
            var isText = contentType.StartsWith("text/", StringComparison.Ordinal);
            content.Schema = contentType == JsonBody ? SchemaTransformer.WithoutNull(content.Schema!) : FileSchema(isText);
            content.Example = contentType == JsonBody || isText ? ToJson(example.Value) : null;
        }
    }

    private void DescribeAnswer(OpenApiOperation operation, IList<object> metadata)
    {
        var answer = (OpenApiResponse)operation.Responses!.Single(r => r.Key[0] == '2').Value;
        var examples = metadata.OfType<AnswerExample>().ToList();
        if (examples.Count > 0)
        {
            Show(answer.Content![JsonBody], [.. examples.Select(e => (e.Name, ToJson(e.Value)))]);
        }

        if (metadata.OfType<FileAnswer>().LastOrDefault() is { } file)
        {
            answer.Content = new Dictionary<string, OpenApiMediaType> { [file.ContentType] = new() { Schema = FileSchema(isText: file.Example is not null), Example = file.Example } };
        }

        foreach (var header in metadata.OfType<AnswerHeader>())
        {
            AddHeader(answer, header.Name, header.Description, JsonSchemaType.String, header.Example);
        }
    }

    /// <summary>First the errors that follow from the endpoint itself, then the ones it names (<see cref="Errors"/>).</summary>
    private static void DescribeErrors(OpenApiOperation operation, IList<object> metadata, OpenApiDocument document, bool needsLogin, int requestsPerMinute)
    {
        var errors = new List<Error>();
        if (operation.RequestBody?.Content?.ContainsKey(JsonBody) == true)
        {
            // An endpoint that takes no body too says in its own words what is missing.
            var missing = metadata.OfType<IAcceptsMetadata>().Any(body => body.IsOptional) ? "" : "is missing or ";
            errors.Add(Standard(400, "bad-request", $"The body {missing}is not valid JSON, or a value in it has the wrong type."));
        }
        else if (operation.Parameters?.Any(p => p.In == ParameterLocation.Query && !IsText(p.Schema!)) == true)
        {
            errors.Add(Standard(400, "bad-request", "A value in the address has the wrong type, for example a word where a number belongs."));
        }

        if (needsLogin)
        {
            errors.Add(Standard(401, "no-access-token", "The access token is missing, older than 15 minutes, or does not work any more. Sign in again."));
        }
        if (metadata.OfType<IAuthorizeData>().Any(data => data.Policy is not null))
        {
            errors.Add(Standard(403, "wrong-role", "You are signed in, but your role may not do this."));
        }
        if (operation.RequestBody?.Content?.ContainsKey(JsonBody) == false)
        {
            errors.Add(Standard(415, "wrong-content-type", $"The `Content-Type` is not {string.Join(" or ", operation.RequestBody.Content.Keys.Select(type => $"`{type}`"))}."));
        }
        errors.Add(Standard(429, "too-many-requests", $"More than {requestsPerMinute} requests in a minute from your address."));
        errors.AddRange(metadata.OfType<Errors>().SelectMany(e => e.Problems).Select(Named));

        foreach (var status in errors.GroupBy(e => e.Status).OrderBy(g => g.Key))
        {
            var content = new OpenApiMediaType { Schema = new OpenApiSchemaReference(DocumentTransformer.ProblemSchema, document) };
            Show(content, [.. status.Select(e => (e.Name, (JsonNode)e.Example))]);
            var answer = new OpenApiResponse
            {
                Description = status.Count() == 1 ? status.Single().Text : string.Join('\n', status.Select(e => $"- {e.Text}")),
                Content = new Dictionary<string, OpenApiMediaType> { [ProblemBody] = content },
            };
            if (status.Key == StatusCodes.Status429TooManyRequests)
            {
                AddHeader(answer, "Retry-After", "How many seconds to wait.", JsonSchemaType.Integer, 42);
            }
            operation.Responses![status.Key.ToString(CultureInfo.InvariantCulture)] = answer;
        }
    }

    private sealed record Error(int Status, string Name, string Text, JsonObject Example);

    /// <summary>An error that .NET answers, without a code of this API.</summary>
    private static Error Standard(int status, string name, string text)
    {
        var (type, title) = status switch
        {
            400 => ("https://tools.ietf.org/html/rfc9110#section-15.5.1", "Bad Request"),
            401 => ("https://tools.ietf.org/html/rfc9110#section-15.5.2", "Unauthorized"),
            403 => ("https://tools.ietf.org/html/rfc9110#section-15.5.4", "Forbidden"),
            415 => ("https://tools.ietf.org/html/rfc9110#section-15.5.16", "Unsupported Media Type"),
            _ => (null, "Too Many Requests"),
        };
        return new Error(status, name, text, Problem(type, title, status, errors: null));
    }

    private static Error Named(ProblemType problem) =>
        new(problem.Status, problem.Code, $"`{problem.Code}`: {problem.Meaning}", Problem(problem.Uri, problem.Title, problem.Status, problem.Errors));

    private static JsonObject Problem(string? type, string title, int status, IReadOnlyDictionary<string, string[]>? errors)
    {
        var problem = new JsonObject();
        if (type is not null)
        {
            problem["type"] = type;
        }
        problem["title"] = title;
        problem["status"] = status;
        if (errors is not null)
        {
            problem["errors"] = JsonSerializer.SerializeToNode(errors);
        }
        problem["traceId"] = TraceId;
        return problem;
    }

    private static void Show(OpenApiMediaType content, IReadOnlyList<(string Name, JsonNode Value)> examples)
    {
        if (examples.Count == 1)
        {
            content.Example = examples[0].Value;
            return;
        }
        content.Examples = examples.ToDictionary(e => e.Name, IOpenApiExample (e) => new OpenApiExample { Value = e.Value });
    }

    private static void AddHeader(OpenApiResponse answer, string name, string description, JsonSchemaType type, JsonNode example)
    {
        answer.Headers ??= new Dictionary<string, IOpenApiHeader>();
        answer.Headers[name] = new OpenApiHeader { Description = description, Schema = new OpenApiSchema { Type = type }, Example = example };
    }

    private JsonNode ToJson(object value) => JsonSerializer.SerializeToNode(value, value.GetType(), json.Value.SerializerOptions)!;

    /// <summary>The file itself, not JSON. Swagger shows an example only of a file that is text.</summary>
    private static OpenApiSchema FileSchema(bool isText) => new() { Type = JsonSchemaType.String, Format = isText ? null : "binary" };

    private static bool IsText(IOpenApiSchema schema) => schema.Format is null && schema.Type?.HasFlag(JsonSchemaType.String) == true;
}
