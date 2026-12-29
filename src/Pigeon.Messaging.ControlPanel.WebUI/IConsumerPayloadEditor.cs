namespace Pigeon.Messaging.ControlPanel.WebUI;

/// <summary>
/// Validates the panel's payload and string key-value fields against the host serializer.
/// </summary>
public interface IConsumerPayloadEditor
{
    /// <summary>
    /// Validates a JSON payload, headers and metadata for a registered message type.
    /// </summary>
    ConsumerEditorInput Validate(Type messageType, string payloadJson, string headersJson, string metadataJson);
}
