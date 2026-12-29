using Pigeon.Messaging.Consuming.Discovery;

namespace Pigeon.Messaging.ControlPanel.WebUI;

/// <summary>
/// Publishes a selected consumer's test payload through the configured Pigeon producer.
/// </summary>
public interface IConsumerBrokerPublisher
{
    /// <summary>
    /// Publishes JSON using the selected consumer's message type, topic and version.
    /// </summary>
    Task PublishAsync(ConsumerDescriptor consumer, string payloadJson, CancellationToken cancellationToken = default,
        IReadOnlyDictionary<string, string> headers = null,
        IReadOnlyDictionary<string, string> metadata = null);
}
