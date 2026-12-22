using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CertVerify.Api.IntegrationTests.Support;

namespace CertVerify.Api.IntegrationTests.Documentation;

/// <summary>Swagger in development. That it is off in production is checked in ApiSecurityTests.</summary>
public class SwaggerTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("/swagger/index.html")]
    [InlineData("/swagger/index.js")]
    [InlineData("/swagger/swagger-ui-bundle.js")]
    [InlineData("/swagger/swagger-ui.css")]
    public async Task Swagger_page_may_load_its_own_files_only(string path)
    {
        var response = await api.CreateHttpsClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var policy = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.StartsWith("default-src 'self';", policy);
        Assert.DoesNotContain("script-src", policy);
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/swaggerish")]
    public async Task Other_answers_keep_the_strict_policy(string path)
    {
        var response = await api.CreateHttpsClient().GetAsync(path);

        Assert.Equal("default-src 'none'; frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    /// <summary>The pages switch on these answers, so the description must name them (R-14).</summary>
    [Theory]
    [InlineData("post", "/api/v1/auth/login", "400,401,423,429")]
    [InlineData("post", "/api/v1/auth/refresh", "401,403,429")]
    [InlineData("post", "/api/v1/auth/invite/accept", "400,401,422,429")]
    [InlineData("put", "/api/v1/certificates/{id}", "400,401,403,404,409,412,422,428,429")]
    [InlineData("post", "/api/v1/certificates/{id}/approve", "401,403,404,409,429,503")]
    [InlineData("post", "/api/v1/certificates/{id}/revoke", "400,401,403,404,409,422,429,503")]
    [InlineData("patch", "/api/v1/users/{id}", "400,401,403,404,409,422,429")]
    [InlineData("post", "/api/v1/exams", "400,401,403,409,422,429")]
    [InlineData("get", "/api/v1/audit-logs.csv", "401,403,422,429")]
    [InlineData("post", "/api/v1/bulk-uploads", "400,401,403,408,413,422,429")]
    [InlineData("get", "/api/v1/public/verify/{token}", "429")]
    public async Task The_error_answers_are_described(string method, string path, string expected)
    {
        var document = await api.CreateHttpsClient().GetFromJsonAsync<JsonElement>("/openapi/v1.json");

        var responses = document.GetProperty("paths").GetProperty(path).GetProperty(method).GetProperty("responses").EnumerateObject().ToList();

        var errors = responses.Where(r => r.Name[0] is '4' or '5').OrderBy(r => r.Name, StringComparer.Ordinal).ToList();
        Assert.Equal(expected, string.Join(',', errors.Select(r => r.Name)));
        Assert.All(errors, r => Assert.True(r.Value.GetProperty("content").TryGetProperty("application/problem+json", out _), r.Name));
    }

    [Fact]
    public async Task Every_endpoint_has_a_summary_and_shows_whether_it_needs_a_login()
    {
        var document = await api.CreateHttpsClient().GetFromJsonAsync<JsonElement>("/openapi/v1.json");

        Assert.Equal("bearer", document.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer").GetProperty("scheme").GetString());
        var operations = document.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(o => (path.Name, Operation: o.Value)))
            .ToList();
        Assert.NotEmpty(operations);
        Assert.All(operations, o =>
        {
            string[] open = ["/api/v1/auth/", "/api/v1/public/", "/.well-known/"];
            var isOpen = open.Any(start => o.Name.StartsWith(start, StringComparison.Ordinal));
            Assert.Equal(!isOpen, o.Operation.TryGetProperty("security", out var security) && security[0].TryGetProperty("Bearer", out _));
            Assert.False(string.IsNullOrEmpty(o.Operation.GetProperty("summary").GetString()));
        });
    }
}
