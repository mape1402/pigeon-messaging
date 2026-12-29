namespace Pigeon.Messaging.ControlPanel.WebUI;

/// <summary>
/// Builds payload documentation from the host's JSON serializer contract.
/// </summary>
public interface IConsumerPayloadPreview
{
    /// <summary>
    /// Returns a schema and sample for a registered message type.
    /// </summary>
    PayloadPreview Create(Type messageType);
}
