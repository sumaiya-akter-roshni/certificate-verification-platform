using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace CertVerify.Api.IntegrationTests.Support;

/// <summary>
/// Compares every answer that a client of <see cref="ApiFactory.CreateHttpsClient"/> gets with the API description: its
/// status, headers, error code and fields. So in everything that these tests try, Swagger cannot say something else than
/// the API does.
/// </summary>
internal sealed class DescribedAnswers(IServiceProvider api) : DelegatingHandler
{
    private const string OwnErrors = "https://verify.example/errors/";

    private static JsonElement? _description; // the same for every API that the tests start

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        var description = _description ??= JsonDocument.Parse(await ReadAsync(api)).RootElement;
        var path = request.RequestUri!.AbsolutePath;
        var where = $"{request.Method} {path}: {(int)response.StatusCode}";
        if (Find(description, request) is { } operation)
        {
            await CheckAsync(description, operation, response, where);
        }
        else if (path.StartsWith("/api/", StringComparison.Ordinal))
        {
            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, $"{where} is from an endpoint that is not in the description.");
        }
        return response;
    }

    /// <summary>The API description as JSON, also of an API that does not show it.</summary>
    public static async Task<string> ReadAsync(IServiceProvider api)
    {
        var document = await api.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1").GetOpenApiDocumentAsync();
        return await document.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_1);
    }

    private static JsonElement? Find(JsonElement description, HttpRequestMessage request)
    {
        var parts = request.RequestUri!.AbsolutePath.Split('/');
        var paths = description.GetProperty("paths").EnumerateObject()
            .Select(path => (Parts: path.Name.Split('/'), path.Value))
            .Where(path => path.Parts.Length == parts.Length && path.Parts.Zip(parts).All(p => p.First.StartsWith('{') || p.First == p.Second))
            .OrderBy(path => path.Parts.Count(part => part.StartsWith('{'))) // "template" is not an {id}
            .ToList();
        return paths.Count > 0 && paths[0].Value.TryGetProperty(request.Method.Method.ToLowerInvariant(), out var operation) ? operation : null;
    }

    private static async Task CheckAsync(JsonElement description, JsonElement operation, HttpResponseMessage response, string where)
    {
        Assert.True(operation.GetProperty("responses").TryGetProperty($"{(int)response.StatusCode}", out var answer), $"{where} is not in the description.");
        var headers = response.Headers.Concat(response.Content.Headers).Select(header => header.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.All(FieldsOf(answer, "headers"), header => Assert.True(headers.Contains(header.Name), $"{where} came without the header {header.Name}."));

        var type = response.Content.Headers.ContentType?.MediaType;
        Assert.True(FieldsOf(answer, "content").Select(c => c.Name).Contains(type) || (type is null && !answer.TryGetProperty("content", out _)), $"{where} came as {type}.");
        if (type?.EndsWith("json", StringComparison.Ordinal) != true)
        {
            return;
        }

        await response.Content.LoadIntoBufferAsync(); // so the test can read it again
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var content = answer.GetProperty("content").GetProperty(type);
        Compare(description, content.GetProperty("schema"), body, where);
        if (type == "application/problem+json" && body.TryGetProperty("type", out var error) && error.GetString()!.StartsWith(OwnErrors, StringComparison.Ordinal))
        {
            Assert.Contains(error.GetString(), ExamplesOf(content).Select(e => e.TryGetProperty("type", out var known) ? known.GetString() : null));
        }
    }

    public static IEnumerable<JsonElement> ExamplesOf(JsonElement content) =>
        content.TryGetProperty("example", out var only) ? [only] : FieldsOf(content, "examples").Select(e => e.Value.GetProperty("value"));

    /// <summary>Fails when the value is not what the schema says. It knows the parts of JSON Schema that the description uses.</summary>
    public static void Compare(JsonElement description, JsonElement schema, JsonElement value, string where)
    {
        if (schema.TryGetProperty("oneOf", out var choices)) // null or a model: exactly one of them must fit
        {
            var fitting = choices.EnumerateArray().Select(c => ModelOf(description, c)).Where(c => TypesOf(c).Contains("null") == (value.ValueKind == JsonValueKind.Null)).ToList();
            Assert.True(fitting.Count == 1, $"{where} fits {fitting.Count} of its choices.");
            schema = fitting[0];
        }
        schema = ModelOf(description, schema);

        var actual = value.ValueKind switch
        {
            JsonValueKind.True or JsonValueKind.False => "boolean",
            JsonValueKind.Number => value.TryGetInt64(out _) && TypesOf(schema).Contains("integer") ? "integer" : "number",
            _ => value.ValueKind.ToString().ToLowerInvariant(),
        };
        Assert.True(TypesOf(schema).Contains(actual), $"{where} is {actual}, but is described as {string.Join(" or ", TypesOf(schema))}.");
        if (schema.TryGetProperty("enum", out var words) && actual == "string")
        {
            Assert.Contains(value.GetString(), words.EnumerateArray().Select(word => word.GetString()));
        }

        if (actual == "array")
        {
            foreach (var item in value.EnumerateArray())
            {
                Compare(description, schema.GetProperty("items"), item, $"{where}[]");
            }
        }
        else if (actual == "object" && schema.TryGetProperty("properties", out var fields))
        {
            var missing = schema.TryGetProperty("required", out var required)
                ? required.EnumerateArray().Select(name => name.GetString()!).Where(name => !value.TryGetProperty(name, out _))
                : [];
            Assert.True(!missing.Any(), $"{where} came without {string.Join(", ", missing)}.");
            foreach (var field in value.EnumerateObject())
            {
                Assert.True(fields.TryGetProperty(field.Name, out var described), $"{where}.{field.Name} is not in the description.");
                Compare(description, described, field.Value, $"{where}.{field.Name}");
            }
        }
    }

    private static JsonElement ModelOf(JsonElement description, JsonElement schema) => schema.TryGetProperty("$ref", out var model)
        ? description.GetProperty("components").GetProperty("schemas").GetProperty(model.GetString()!.Split('/')[^1])
        : schema;

    private static IEnumerable<string?> TypesOf(JsonElement schema) => !schema.TryGetProperty("type", out var type) ? []
        : type.ValueKind == JsonValueKind.Array ? type.EnumerateArray().Select(t => t.GetString())
        : [type.GetString()];

    private static IEnumerable<JsonProperty> FieldsOf(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.EnumerateObject() : [];
}
