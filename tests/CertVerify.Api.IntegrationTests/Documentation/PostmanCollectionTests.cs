using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using CertVerify.Api.IntegrationTests.Support;

namespace CertVerify.Api.IntegrationTests.Documentation;

/// <summary>Fails when an endpoint is added or changed and postman/ is not updated.</summary>
public partial class PostmanCollectionTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Collection_has_every_endpoint_and_nothing_that_does_not_exist()
    {
        var document = await api.CreateHttpsClient().GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var endpoints = document.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(o => $"{o.Name.ToUpperInvariant()} {OpenApiParameter().Replace(path.Name, "*")}"));

        var requests = (await ReadAsync("CertVerify.postman_collection.json")).GetProperty("item").EnumerateArray()
            .SelectMany(folder => folder.GetProperty("item").EnumerateArray())
            .Select(item => item.GetProperty("request"))
            .Select(r => $"{r.GetProperty("method").GetString()} /{string.Join('/', r.GetProperty("url").GetProperty("path").EnumerateArray().Select(p => PostmanVariable().Replace(p.GetString()!, "*")))}");

        Assert.Equal(endpoints.Order(StringComparer.Ordinal), requests.Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Environment_file_has_no_secret_values()
    {
        var secrets = (await ReadAsync("CertVerify.postman_environment.json")).GetProperty("values").EnumerateArray()
            .Where(v => v.GetProperty("type").GetString() == "secret")
            .ToList();

        Assert.NotEmpty(secrets);
        Assert.All(secrets, v => Assert.Equal("", v.GetProperty("value").GetString()));
    }

    private static async Task<JsonElement> ReadAsync(string file, [CallerFilePath] string thisFile = "")
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", ".."));
        await using var stream = File.OpenRead(Path.Combine(root, "postman", file));
        return (await JsonDocument.ParseAsync(stream)).RootElement;
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex OpenApiParameter();

    [GeneratedRegex(@"\{\{\w+\}\}")]
    private static partial Regex PostmanVariable();
}
