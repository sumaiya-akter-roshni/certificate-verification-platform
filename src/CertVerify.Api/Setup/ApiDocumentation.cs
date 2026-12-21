using System.Globalization;
using CertVerify.WebDefaults;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace CertVerify.Api.Setup;

/// <summary>The API description (OpenAPI) and the Swagger page that shows it. Development only.</summary>
internal static class ApiDocumentation
{
    private const string BearerScheme = "Bearer";

    public static IServiceCollection AddApiDocumentation(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer(DescribeApi);
            options.AddOperationTransformer(MarkLogin);
            options.AddOperationTransformer(DescribeErrors);
        });

    /// <summary>Swagger at /swagger. Must run before the rate limiter, so its files do not use up the limit.</summary>
    public static void UseApiDocumentation(this WebApplication app)
    {
        app.MapOpenApi();
        app.UseSwaggerUI(swagger =>
        {
            swagger.SwaggerEndpoint("/openapi/v1.json", "CertVerify API v1");
            swagger.DocumentTitle = "CertVerify API";
            swagger.EnablePersistAuthorization();
            swagger.DisplayRequestDuration();
        });
    }

    /// <summary>The Swagger page needs its own scripts and styles; every API answer keeps the strict policy.</summary>
    public static string ContentPolicy(HttpContext http) =>
        http.Request.Path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase)
            ? "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; object-src 'none'; base-uri 'none'; frame-ancestors 'none'"
            : ContentPolicies.Api(http);

    private static Task DescribeApi(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info = new OpenApiInfo
        {
            Title = "CertVerify API",
            Version = "v1",
            Description = """
                Secure Digital Certificate Verification Platform.

                **How to log in here**
                1. `POST /api/v1/auth/login` with your email and password.
                2. First login: send `setupToken` to `/auth/2fa/setup`, add the key to an authenticator app, then call `/auth/2fa/enable`. Later logins: send `challengeToken` and the 6-digit code to `/auth/2fa`.
                3. Copy `accessToken`, press **Authorize** and paste it. It works for 15 minutes.

                The Public verify endpoints need no login.
                """,
        };
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[BearerScheme] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Paste the accessToken only, without the word Bearer.",
        };
        return Task.CompletedTask;
    }

    /// <summary>Puts the lock on every endpoint that needs a login, so Swagger sends the token there.</summary>
    private static Task MarkLogin(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any())
        {
            operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = [] }];
        }
        return Task.CompletedTask;
    }

    /// <summary>
    /// The errors that follow from the endpoint itself: login, body, request limit. An endpoint names the others with
    /// <see cref="ErrorAnswers.MayAnswer"/>. Every error is a Problem Details answer.
    /// </summary>
    private static async Task DescribeErrors(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var problem = await context.GetOrCreateSchemaAsync(typeof(ProblemDetails), null, cancellationToken);
        var responses = operation.Responses ??= [];
        void Add(int status, string description) => responses[status.ToString(CultureInfo.InvariantCulture)] = new OpenApiResponse
        {
            Description = description,
            Content = new Dictionary<string, OpenApiMediaType> { ["application/problem+json"] = new() { Schema = problem } },
        };

        if (operation.RequestBody is not null)
        {
            Add(400, "The body is not valid JSON.");
        }
        if (operation.Security is { Count: > 0 })
        {
            Add(401, "No valid access token.");
            Add(403, "Your role or account may not do this.");
        }
        foreach (var status in context.Description.ActionDescriptor.EndpointMetadata.OfType<ErrorAnswers.Statuses>().SelectMany(s => s.Values))
        {
            Add(status, ErrorAnswers.Describe(status));
        }
        Add(429, "Too many requests from this address. Wait as long as Retry-After says.");
    }
}
