using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace CertVerify.Api.Documentation;

/// <summary>Describes a model as people send and receive it. The words about its fields are the comments on its type.</summary>
internal sealed class SchemaTransformer : IOpenApiSchemaTransformer
{
    private const JsonSchemaType Numbers = JsonSchemaType.Integer | JsonSchemaType.Number;

    public async Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        // .NET also reads a number that is written as text ("5"), and says so with a second type and a pattern. A number is enough to know.
        if (schema.Type is { } type && (type & Numbers) != 0 && type.HasFlag(JsonSchemaType.String))
        {
            schema.Type = type & ~JsonSchemaType.String;
            schema.Pattern = null;
        }

        // .NET leaves the type out for these two: a choice is one of its words, and the details of an audit entry are an
        // object with other fields for each action.
        var value = Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) ?? context.JsonTypeInfo.Type;
        var canBeNull = value != context.JsonTypeInfo.Type;
        if (value.IsEnum)
        {
            // A choice is a model of its own, so it is never null: a field that can be null says "null or this model".
            schema.Type = JsonSchemaType.String;
            schema.Enum = [.. Enum.GetNames(value).Select(word => (JsonNode)word)];
            if (canBeNull)
            {
                // .NET looks for a comment on the nullable type and finds none. The choice itself has one.
                schema.Description ??= (await context.GetOrCreateSchemaAsync(value, cancellationToken: cancellationToken)).Description;
            }
        }
        else if (value == typeof(JsonElement))
        {
            schema.Type = JsonSchemaType.Object | (canBeNull ? JsonSchemaType.Null : 0);
        }

        // An answer always holds all its fields, except the ones it leaves out when they are empty. .NET says so only for records.
        if (context.ParameterDescription is null && context.JsonTypeInfo.Kind == JsonTypeInfoKind.Object)
        {
            schema.Required = context.JsonTypeInfo.Properties.Where(field => !IsLeftOutWhenEmpty(field)).Select(field => field.Name).ToHashSet();
        }
    }

    /// <summary>The same schema for a value that is never null. .NET writes "null or this" for everything that a handler takes or gives as null.</summary>
    public static IOpenApiSchema WithoutNull(IOpenApiSchema schema)
    {
        if (schema.OneOf?.SingleOrDefault(choice => choice.Type != JsonSchemaType.Null) is { } value)
        {
            return value;
        }
        if (schema is OpenApiSchema own)
        {
            own.Type &= ~JsonSchemaType.Null;
        }
        return schema;
    }

    private static bool IsLeftOutWhenEmpty(JsonPropertyInfo field) =>
        field.AttributeProvider?.GetCustomAttributes(typeof(JsonIgnoreAttribute), inherit: false)
            .OfType<JsonIgnoreAttribute>().Any(ignore => ignore.Condition == JsonIgnoreCondition.WhenWritingNull) == true;
}
