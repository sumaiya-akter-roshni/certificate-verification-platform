using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace CertVerify.Api.Documentation;

/// <summary>Describes the API as a whole: the introduction, the groups, the login, and the form of every error.</summary>
internal sealed class DocumentTransformer(IConfiguration configuration) : IOpenApiDocumentTransformer
{
    /// <summary>The name of the model that every error answer points to.</summary>
    public const string ProblemSchema = "Problem";

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info = new OpenApiInfo { Title = "CertVerify API", Version = "v1", Description = ApiIntroduction.Text(configuration) };

        // Relative, so it is right behind a proxy too: there the API itself sees only http.
        document.Servers = [new OpenApiServer { Url = "/", Description = "The server this page comes from" }];
        document.Tags = new HashSet<OpenApiTag>(ApiIntroduction.Groups.Select(g => new OpenApiTag { Name = g.Name, Description = g.Description }));

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[ApiDocumentation.BearerScheme] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Paste the accessToken only, without the word Bearer.",
        };
        document.AddComponent(ProblemSchema, Problem());
        SayNullOnlyWhereItCanBe(document);
        return Task.CompletedTask;
    }

    private static OpenApiSchema Problem() => new()
    {
        Type = JsonSchemaType.Object,
        Description = "The form of every error (Problem Details, RFC 9457).",
        Required = new HashSet<string> { "title", "status" },
        Properties = new Dictionary<string, IOpenApiSchema>
        {
            ["type"] = Field(JsonSchemaType.String, "Which error it is. The last part is a code that never changes, for example `not-found`, so a program can decide by it."),
            ["title"] = Field(JsonSchemaType.String, "One sentence for the person who reads it."),
            ["status"] = Field(JsonSchemaType.Integer, "The HTTP status again."),
            ["errors"] = new OpenApiSchema
            {
                Type = JsonSchemaType.Object,
                Description = "Only with status 422: for each wrong field, by its name, what is wrong with it.",
                AdditionalProperties = new OpenApiSchema { Type = JsonSchemaType.Array, Items = new OpenApiSchema { Type = JsonSchemaType.String } },
            },
            ["traceId"] = Field(JsonSchemaType.String, "Finds this request in the log of the server. Send it along when you report a mistake."),
        },
    };

    private static OpenApiSchema Field(JsonSchemaType type, string description) => new() { Type = type, Description = description };

    /// <summary>
    /// A field can be null only in an answer, and only when it is always there. One that can be left out needs no null. Nor
    /// does a field that a handler takes as null just to say "Enter the roll number." in its own words.
    /// </summary>
    private static void SayNullOnlyWhereItCanBe(OpenApiDocument document)
    {
        var bodies = document.Paths.Values
            .SelectMany(path => path.Operations?.Values ?? Enumerable.Empty<OpenApiOperation>())
            .SelectMany(operation => operation.RequestBody?.Content?.Values ?? Enumerable.Empty<OpenApiMediaType>())
            .Select(content => (content.Schema as OpenApiSchemaReference)?.Reference.Id)
            .ToHashSet();
        foreach (var (name, model) in document.Components!.Schemas!)
        {
            var fields = model.Properties ?? new Dictionary<string, IOpenApiSchema>();
            foreach (var field in fields.Keys.Where(field => bodies.Contains(name) || model.Required?.Contains(field) != true).ToList())
            {
                fields[field] = SchemaTransformer.WithoutNull(fields[field]);
            }
        }
    }
}
