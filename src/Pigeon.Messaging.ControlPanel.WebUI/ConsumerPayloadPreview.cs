using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;

namespace Pigeon.Messaging.ControlPanel.WebUI;

/// <summary>
/// Derives cached payload schema and sample JSON from serializer metadata.
/// </summary>
internal sealed class ConsumerPayloadPreview : IConsumerPayloadPreview
{
    private readonly JsonSerializerOptions _serializerOptions;
    private readonly ConcurrentDictionary<Type, PayloadPreview> _cache = new();

    public ConsumerPayloadPreview(JsonSerializerOptions serializerOptions)
    {
        _serializerOptions = serializerOptions ?? throw new ArgumentNullException(nameof(serializerOptions));
    }

    public PayloadPreview Create(Type messageType)
    {
        ArgumentNullException.ThrowIfNull(messageType);
        return _cache.GetOrAdd(messageType, CreateCore);
    }

    private PayloadPreview CreateCore(Type messageType)
    {
        try
        {
            var schemaOptions = new JsonSerializerOptions(_serializerOptions);
            schemaOptions.TypeInfoResolver ??= new DefaultJsonTypeInfoResolver();
            var schema = JsonSchemaExporter.GetJsonSchemaAsNode(
                schemaOptions, messageType, new JsonSchemaExporterOptions());
            var sample = CreateSample(schema, schema, 0);
            if (sample is null)
                throw new NotSupportedException("A usable sample could not be generated.");
            var formatting = new JsonSerializerOptions { WriteIndented = true };
            var sampleJson = sample.ToJsonString(formatting);
            JsonSerializer.Deserialize(sampleJson, messageType, _serializerOptions);
            return new PayloadPreview(schema.ToJsonString(formatting), sampleJson, null);
        }
        catch (Exception exception) when (exception is NotSupportedException or InvalidOperationException or JsonException)
        {
            return new PayloadPreview(null, null, "A JSON preview is unavailable for this message type.");
        }
    }

    private static JsonNode CreateSample(JsonNode schema, JsonNode root, int depth)
    {
        if (depth > 8 || schema is not JsonObject definition)
            return null;

        if (definition["default"] is { } defaultValue)
            return defaultValue.DeepClone();

        if (definition["enum"] is JsonArray values && values.Count > 0)
            return values[0]?.DeepClone();

        if (definition["$ref"] is JsonValue reference)
        {
            var resolved = ResolveReference(root, reference.GetValue<string>());
            return resolved is null ? null : CreateSample(resolved, root, depth + 1);
        }

        foreach (var unionName in new[] { "anyOf", "oneOf" })
        {
            if (definition[unionName] is not JsonArray alternatives)
                continue;

            var selected = alternatives.FirstOrDefault(option => GetTypeName(option as JsonObject) != "null");
            return selected is null ? null : CreateSample(selected, root, depth + 1);
        }

        return GetTypeName(definition) switch
        {
            "object" => CreateObjectSample(definition, root, depth),
            "array" => new JsonArray(),
            "string" => CreateStringSample(definition),
            "integer" or "number" => JsonValue.Create(0),
            "boolean" => JsonValue.Create(false),
            _ => null
        };
    }

    private static JsonNode CreateStringSample(JsonObject definition)
    {
        var format = definition["format"]?.GetValue<string>();
        return JsonValue.Create(format switch
        {
            "uuid" => "00000000-0000-0000-0000-000000000001",
            "date-time" => "2024-01-01T00:00:00Z",
            "date" => "2024-01-01",
            "time" => "12:00:00",
            "duration" => "PT1S",
            "uri" => "https://example.test/resource",
            _ => "string"
        });
    }

    private static JsonObject CreateObjectSample(JsonObject definition, JsonNode root, int depth)
    {
        var sample = new JsonObject();
        if (definition["properties"] is JsonObject properties)
        {
            foreach (var property in properties)
                sample[property.Key] = property.Value is null ? null : CreateSample(property.Value, root, depth + 1);
        }

        return sample;
    }

    private static string GetTypeName(JsonObject definition)
    {
        if (definition?["type"] is JsonValue single)
            return single.GetValue<string>();

        if (definition?["type"] is JsonArray choices)
        {
            var types = choices.OfType<JsonValue>().Select(choice => choice.GetValue<string>()).ToArray();
            return types.Contains("integer") ? "integer"
                : types.Contains("number") ? "number"
                : types.FirstOrDefault(name => name != "null");
        }

        return null;
    }

    private static JsonNode ResolveReference(JsonNode root, string reference)
    {
        if (!reference.StartsWith("#/", StringComparison.Ordinal))
            return null;

        var current = root;
        foreach (var segment in reference[2..].Split('/'))
        {
            if (current is not JsonObject obj)
                return null;

            current = obj[segment.Replace("~1", "/").Replace("~0", "~")];
            if (current is null)
                return null;
        }

        return current;
    }
}
