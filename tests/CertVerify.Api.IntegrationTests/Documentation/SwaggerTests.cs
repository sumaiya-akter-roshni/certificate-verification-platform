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
