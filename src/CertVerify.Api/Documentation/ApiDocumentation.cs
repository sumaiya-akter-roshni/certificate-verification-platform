using System.Text.Json;
using CertVerify.Api.Setup;
using CertVerify.WebDefaults;
using Microsoft.AspNetCore.OpenApi;

namespace CertVerify.Api.Documentation;

/// <summary>
/// The API description (OpenAPI) and the Swagger page that shows it, at /swagger. The words live next to the code they
/// describe: in the comments on the handlers and on the types they send and receive (ADR-0021).
/// </summary>
internal static class ApiDocumentation
{
    public const string BearerScheme = "Bearer";

    /// <summary>On while developing. On a server it is off until someone sets this to true.</summary>
    public const string Setting = "Swagger:Enabled";

    public static bool IsDocumented(this WebApplication app) => app.Configuration.GetValue(Setting, app.Environment.IsDevelopment());

    public static IServiceCollection AddApiDocumentation(this IServiceCollection services) =>
        services.AddOpenApi(options =>
        {
            // The details of an audit entry are described where they are used. As a model of their own they say nothing.
            options.CreateSchemaReferenceId = json => json.Type == typeof(JsonElement) || json.Type == typeof(JsonElement?)
                ? null
                : OpenApiOptions.CreateDefaultSchemaReferenceId(json);
            options.AddSchemaTransformer<SchemaTransformer>();
            options.AddOperationTransformer<EndpointTransformer>();
            options.AddDocumentTransformer<DocumentTransformer>();
        });

    /// <summary>
    /// Must run after the redirect to HTTPS, because people type their password on this page, and before the rate limiter,
    /// so the files of the page do not use up the limit.
    /// </summary>
    public static void UseApiDocumentation(this WebApplication app)
    {
        app.MapOpenApi().RequireRateLimiting(RateLimits.PublicPolicy); // it is large
        app.UseSwaggerUI(swagger =>
        {
            swagger.SwaggerEndpoint("/openapi/v1.json", "CertVerify API v1");
            swagger.DocumentTitle = "CertVerify API";
            swagger.DisplayRequestDuration();
            swagger.EnableDeepLinking(); // the address names the open endpoint, so a person can send it to another
            swagger.DefaultModelsExpandDepth(0); // the long list of models stays folded
            if (app.Environment.IsDevelopment())
            {
                swagger.EnablePersistAuthorization(); // keeps the access token in the browser: not for a real server
            }
        });
    }

    /// <summary>The Swagger page needs its own scripts and styles; every API answer keeps the strict policy.</summary>
    public static string ContentPolicy(HttpContext http) =>
        http.Request.Path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase)
            ? "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; object-src 'none'; base-uri 'none'; frame-ancestors 'none'"
            : ContentPolicies.Api(http);
}
