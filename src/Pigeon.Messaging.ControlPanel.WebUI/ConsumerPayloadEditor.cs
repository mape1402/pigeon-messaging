using System.Text.Json;

namespace Pigeon.Messaging.ControlPanel.WebUI;

/// <summary>
/// Parses panel inputs without publishing or invoking a consumer.
/// </summary>
internal sealed class ConsumerPayloadEditor : IConsumerPayloadEditor
{
    private readonly JsonSerializerOptions _serializerOptions;

    public ConsumerPayloadEditor(JsonSerializerOptions serializerOptions)
    {
        _serializerOptions = serializerOptions ?? throw new ArgumentNullException(nameof(serializerOptions));
    }

    public ConsumerEditorInput Validate(Type messageType, string payloadJson, string headersJson, string metadataJson)
    {
        ArgumentNullException.ThrowIfNull(messageType);
        if (string.IsNullOrWhiteSpace(payloadJson))
            throw new JsonException("A JSON payload is required.");

        var payload = JsonSerializer.Deserialize(payloadJson, messageType, _serializerOptions);
        if (payload is null)
            throw new JsonException("A non-null JSON payload is required.");

        return new ConsumerEditorInput(payloadJson,
            ParseFields(headersJson, "headers"), ParseFields(metadataJson, "metadata"));
    }

    private static IReadOnlyDictionary<string, string> ParseFields(string json, string fieldName)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new JsonException($"The {fieldName} value must be a JSON object.");

        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (string.IsNullOrWhiteSpace(property.Name) || property.Value.ValueKind != JsonValueKind.String ||
                !fields.TryAdd(property.Name, property.Value.GetString()!))
                throw new JsonException($"The {fieldName} value requires unique string keys and values.");
        }

        return fields;
    }
}
