using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CertVerify.Api.Auth;
using CertVerify.Api.Documentation;
using CertVerify.Api.IntegrationTests.Support;
using CertVerify.Api.Setup;
using CertVerify.Domain.Users;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using static CertVerify.Api.MasterData.MasterDataEndpoints;

namespace CertVerify.Api.IntegrationTests.Documentation;

/// <summary>
/// The Swagger page and the API description that it shows. That both are off in production is checked in ApiSecurityTests,
/// and that every answer is as described in <see cref="DescribedAnswers"/>.
/// </summary>
public partial class SwaggerTests(ApiFactory api) : IClassFixture<ApiFactory>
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
    [InlineData("/openapi/v1.json")]
    public async Task Other_answers_keep_the_strict_policy(string path)
    {
        var response = await api.CreateHttpsClient().GetAsync(path);

        Assert.Equal("default-src 'none'; frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Theory]
    [InlineData("Production", "true", HttpStatusCode.OK)]
    [InlineData("Development", "false", HttpStatusCode.NotFound)]
    public async Task A_setting_switches_the_page_on_and_off(string environment, string enabled, HttpStatusCode expected)
    {
        await using var app = api.WithWebHostBuilder(web => web.UseEnvironment(environment).UseSetting("Swagger:Enabled", enabled));
        using var client = api.CreateHttpsClient(app);

        Assert.Equal(expected, (await client.GetAsync("/swagger/index.html")).StatusCode);
        Assert.Equal(expected, (await client.GetAsync("/openapi/v1.json")).StatusCode);
    }

    /// <summary>People type their password on this page.</summary>
    [Fact]
    public async Task The_page_is_redirected_to_HTTPS()
    {
        await using var app = api.WithWebHostBuilder(web => web.UseEnvironment("Production").UseSetting("Swagger:Enabled", "true").UseSetting("https_port", "443"));
        using var client = app.CreateClient(new() { BaseAddress = new Uri("http://api.test"), AllowAutoRedirect = false });

        Assert.Equal(HttpStatusCode.TemporaryRedirect, (await client.GetAsync("/swagger/index.html")).StatusCode);
    }

    [Fact]
    public async Task The_words_name_the_limits_of_the_settings()
    {
        await using var app = api.WithWebHostBuilder(web => web.UseSetting("RateLimits:LoginPerMinute", "7").UseSetting("RateLimits:UploadsPerHour", "8"));

        var description = await DescribedAnswers.ReadAsync(app.Services);

        Assert.Contains("7 requests to sign in", description);
        Assert.Contains("More than 7 requests in a minute", description);
        Assert.Contains("Each person can upload 8 files an hour.", description);
        Assert.Contains("You uploaded 8 files in the last hour.", description);
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("Production", false)]
    public async Task Only_while_developing_the_browser_keeps_the_access_token(string environment, bool kept)
    {
        await using var app = api.WithWebHostBuilder(web => web.UseEnvironment(environment).UseSetting("Swagger:Enabled", "true"));
        using var client = api.CreateHttpsClient(app);

        var settings = await client.GetStringAsync("/swagger/index.js");

        Assert.Equal(kept, settings.Contains("\"persistAuthorization\":true", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_large_description_has_the_public_request_limit()
    {
        await using var app = api.WithWebHostBuilder(web => web.UseSetting("RateLimits:PublicPerMinute", "1"));
        using var client = api.CreateHttpsClient(app);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/openapi/v1.json")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/openapi/v1.json")).StatusCode);
    }

    /// <summary>The pages switch on these answers, so the description must name them (R-14).</summary>
    [Theory]
    [InlineData("post", "/api/v1/auth/login", "400,401,423,429")]
    [InlineData("post", "/api/v1/auth/refresh", "401,403,429")]
    [InlineData("post", "/api/v1/auth/invite/accept", "400,401,422,429")]
    [InlineData("get", "/api/v1/me", "401,429")]
    [InlineData("get", "/api/v1/certificates", "400,401,422,429")]
    [InlineData("put", "/api/v1/certificates/{id}", "400,401,403,404,409,412,422,428,429")]
    [InlineData("post", "/api/v1/certificates/{id}/submit", "401,403,404,409,412,429")]
    [InlineData("post", "/api/v1/certificates/{id}/approve", "401,403,404,409,429,503")]
    [InlineData("post", "/api/v1/certificates/{id}/revoke", "400,401,403,404,409,422,429,503")]
    [InlineData("patch", "/api/v1/users/{id}", "400,401,403,404,409,422,429")]
    [InlineData("post", "/api/v1/exams", "400,401,403,409,422,429")]
    [InlineData("get", "/api/v1/audit-logs.csv", "400,401,403,422,429")]
    [InlineData("post", "/api/v1/bulk-uploads", "401,403,408,413,415,422,429")]
    [InlineData("get", "/api/v1/public/verify/{token}", "429")]
    public async Task The_error_answers_are_described(string method, string path, string expected)
    {
        var responses = (await DescriptionAsync()).GetProperty("paths").GetProperty(path).GetProperty(method).GetProperty("responses").EnumerateObject();

        var errors = responses.Where(r => r.Name[0] is '4' or '5').OrderBy(r => r.Name, StringComparer.Ordinal).ToList();
        Assert.Equal(expected, string.Join(',', errors.Select(r => r.Name)));
        Assert.All(errors, r => Assert.True(r.Value.GetProperty("content").TryGetProperty("application/problem+json", out _), r.Name));
    }

    [Fact]
    public async Task Every_endpoint_has_a_name_and_shows_whether_it_needs_a_login()
    {
        var document = await DescriptionAsync();

        Assert.Equal("bearer", document.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer").GetProperty("scheme").GetString());
        var operations = Operations(document).ToList();
        Assert.NotEmpty(operations);
        Assert.Equal(operations.Count, operations.Select(o => o.Value.GetProperty("operationId").GetString()).Distinct().Count());
        Assert.All(operations, o =>
        {
            string[] open = ["/api/v1/auth/", "/api/v1/public/", "/.well-known/"];
            var isOpen = open.Any(start => o.Name.Contains($" {start}", StringComparison.Ordinal));
            Assert.Equal(!isOpen, o.Value.TryGetProperty("security", out var security) && security[0].TryGetProperty("Bearer", out _));
        });
    }

    /// <summary>
    /// The words are the comments in the code, so a new endpoint or field without one is found here. Its place is in the
    /// list: write a summary on the handler or on the field, and give the endpoint an example where it is mapped.
    /// </summary>
    [Fact]
    public async Task Everything_is_explained_and_has_an_example()
    {
        var document = await DescriptionAsync();
        var missing = new List<string>();
        void Need(string where, JsonElement part, params string[] names) =>
            missing.AddRange(names.Where(name => !part.TryGetProperty(name, out var text) || string.IsNullOrWhiteSpace(text.GetString())).Select(name => $"{where}: {name}"));
        void NeedExample(string where, JsonElement part)
        {
            foreach (var content in Fields(part, "content").Where(c => !IsBinary(c.Value)))
            {
                missing.AddRange(content.Value.TryGetProperty("example", out _) || Fields(content.Value, "examples").Any() ? [] : [$"{where}: example"]);
            }
        }

        foreach (var (name, operation) in Operations(document))
        {
            Need(name, operation, "summary", "description");
            foreach (var parameter in operation.TryGetProperty("parameters", out var parameters) ? parameters.EnumerateArray() : [])
            {
                Need($"{name} {parameter.GetProperty("name")}", parameter, "description");
            }
            if (operation.TryGetProperty("requestBody", out var body))
            {
                Need($"{name} body", body, "description");
                NeedExample($"{name} body", body);
            }
            foreach (var answer in Fields(operation, "responses"))
            {
                Need($"{name} {answer.Name}", answer.Value, "description");
                NeedExample($"{name} {answer.Name}", answer.Value);
            }
        }
        foreach (var model in Fields(document.GetProperty("components"), "schemas"))
        {
            Need(model.Name, model.Value, "description");
            foreach (var field in Fields(model.Value, "properties"))
            {
                Need($"{model.Name}.{field.Name}", field.Value.TryGetProperty("oneOf", out var choices) ? choices.EnumerateArray().Last() : field.Value, "description");
            }
        }

        Assert.Empty(missing);
    }

    [Fact]
    public async Task Every_example_fits_its_description()
    {
        var document = await DescriptionAsync();

        foreach (var (name, operation) in Operations(document))
        {
            var parts = Fields(operation, "responses").Append(operation.EnumerateObject().SingleOrDefault(part => part.Name == "requestBody")).Where(part => part.Value.ValueKind == JsonValueKind.Object);
            foreach (var content in parts.SelectMany(part => Fields(part.Value, "content")).Where(content => content.Name.EndsWith("json", StringComparison.Ordinal)))
            {
                Assert.All(DescribedAnswers.ExamplesOf(content.Value), example => DescribedAnswers.Compare(document, content.Value.GetProperty("schema"), example, name));
            }
        }
    }

    [Fact]
    public async Task An_example_of_wrong_fields_names_fields_that_the_endpoint_has()
    {
        var document = await DescriptionAsync();
        var examples = Operations(document).Where(o => Fields(o.Value, "responses").Any(r => r.Name == "422")).ToList();

        Assert.NotEmpty(examples);
        Assert.All(examples, o =>
        {
            var problem = o.Value.GetProperty("responses").GetProperty("422").GetProperty("content").GetProperty("application/problem+json").GetProperty("example");
            var sent = o.Value.TryGetProperty("parameters", out var parameters) ? parameters.EnumerateArray().Select(p => p.GetProperty("name").GetString()).ToList() : [];
            if (o.Value.TryGetProperty("requestBody", out var body))
            {
                sent.AddRange(body.GetProperty("content").TryGetProperty("application/json", out var json)
                    ? Fields(document.GetProperty("components").GetProperty("schemas").GetProperty(json.GetProperty("schema").GetProperty("$ref").GetString()!.Split('/')[^1]), "properties").Select(f => f.Name)
                    : ["file"]);
            }
            Assert.All(problem.GetProperty("errors").EnumerateObject(), field => Assert.Contains(field.Name, sent));
        });
    }

    /// <summary>"Try it out" sends the example as it is, so it must work in every new database.</summary>
    [Fact]
    public async Task The_example_draft_and_the_example_file_work_as_they_are()
    {
        var (issuer, _) = await api.SignedInAsync(StaffRoles.Issuer);

        var draft = await issuer.PostAsJsonAsync("/api/v1/certificates", Examples.Draft);
        var upload = await issuer.UploadedAsync(Encoding.UTF8.GetBytes(Examples.UploadedCsv));
        var exams = await issuer.GetFromJsonAsync<List<ExamResponse>>("/api/v1/exams");

        Assert.Equal(HttpStatusCode.Created, draft.StatusCode);
        Assert.Equal((1, 0), (upload.ValidRows, upload.InvalidRows));
        Assert.Equal(Examples.Exams, exams!.Take(2));
    }

    /// <summary>It sends the example bodies, so they also pass the checks that come before the search.</summary>
    [Fact]
    public async Task Every_endpoint_with_an_id_answers_404_when_nothing_has_it()
    {
        var (superAdmin, _) = await api.SignedInAsync(StaffRoles.SuperAdmin);
        var endpoints = Operations(await DescriptionAsync()).Where(o => o.Name.Contains("{id}", StringComparison.Ordinal)).ToList();

        Assert.NotEmpty(endpoints);
        foreach (var (name, operation) in endpoints)
        {
            var parts = name.Split(' ');
            using var request = new HttpRequestMessage(new HttpMethod(parts[0]), parts[1].Replace("{id}", $"{Guid.NewGuid()}", StringComparison.Ordinal));
            request.Headers.Add("If-Match", "\"1\"");
            if (operation.TryGetProperty("requestBody", out var body))
            {
                request.Content = new StringContent(body.GetProperty("content").GetProperty("application/json").GetProperty("example").GetRawText(), Encoding.UTF8, "application/json");
            }

            var answer = await superAdmin.SendAsync(request);

            Assert.True(answer.StatusCode == HttpStatusCode.NotFound, $"{name}: {(int)answer.StatusCode}");
        }
    }

    /// <summary>Document 05 has one table of all error codes.</summary>
    [Fact]
    public async Task Document_05_names_every_error_code()
    {
        var document = await File.ReadAllTextAsync(Path.Combine(DocsFolder(), "05_API_Design.md"));

        var codes = typeof(ProblemType).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => f.GetValue(null)).OfType<ProblemType>().ToList();

        Assert.NotEmpty(codes);
        Assert.Empty(codes.Where(p => !document.Contains($"| `{p.Code}` | {p.Status} |", StringComparison.Ordinal)).Select(p => p.Code));
    }

    /// <summary>
    /// The file is for people who do not run the API, and it shows in a pull request what changes for its callers. When
    /// this test fails, it has written the file again: look at the change and commit it.
    /// </summary>
    [Fact]
    public async Task The_file_in_docs_is_up_to_date()
    {
        await using var app = api.WithWebHostBuilder(web => web // with the usual limits, not those of the tests
            .UseSetting("RateLimits:LoginPerMinute", UsualLimit(RateLimits.LoginPolicy))
            .UseSetting("RateLimits:PublicPerMinute", UsualLimit(RateLimits.PublicPolicy))
            .UseSetting("RateLimits:SessionPerMinute", UsualLimit(RateLimits.SessionPolicy))
            .UseSetting("RateLimits:TotalPerMinute", UsualLimit(null)));
        var file = Path.Combine(DocsFolder(), "openapi.json");
        var saved = File.Exists(file) ? await File.ReadAllTextAsync(file) : "";

        var current = await DescribedAnswers.ReadAsync(app.Services);

        if (LineEnds().Replace(current, "") != LineEnds().Replace(saved, ""))
        {
            await File.WriteAllTextAsync(file, current);
            Assert.Fail("docs/openapi.json was not up to date. This test has written it again: look at the change and commit it.");
        }
    }

    /// <summary>A reader outside knows no user story, no decision record and no XML tag.</summary>
    [Fact]
    public async Task The_words_are_for_people_outside_the_project()
    {
        Assert.Empty(InternalWords().Matches((await DescriptionAsync()).GetRawText()).Select(m => m.Value));
    }

    private async Task<JsonElement> DescriptionAsync() => JsonDocument.Parse(await DescribedAnswers.ReadAsync(api.Services)).RootElement;

    private static string UsualLimit(string? policy) => $"{RateLimits.PerMinute(new ConfigurationBuilder().Build(), policy)}";

    private static string DocsFolder([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "..", "docs"));

    private static IEnumerable<(string Name, JsonElement Value)> Operations(JsonElement document) => Fields(document, "paths")
        .SelectMany(path => path.Value.EnumerateObject().Select(o => ($"{o.Name.ToUpperInvariant()} {path.Name}", o.Value)));

    private static IEnumerable<JsonProperty> Fields(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.EnumerateObject() : [];

    private static bool IsBinary(JsonElement content) =>
        content.GetProperty("schema").TryGetProperty("format", out var format) && format.GetString() == "binary";

    [GeneratedRegex(@"\b(US|N?FR|ADR|R)-\d+|\(S\d+\)|docs/|</?(see|c|para|code|paramref|remarks|summary)\b")]
    private static partial Regex InternalWords();

    /// <summary>Windows ends a line in another way, in the file and in the comments that become its words.</summary>
    [GeneratedRegex(@"\r|\\r")]
    private static partial Regex LineEnds();
}
