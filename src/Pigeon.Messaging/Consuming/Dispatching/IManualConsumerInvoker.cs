using Pigeon.Messaging.Contracts;

namespace Pigeon.Messaging.Consuming.Dispatching;

/// <summary>
/// Invokes a registered consumer with a JSON payload without publishing to a broker.
/// </summary>
public interface IManualConsumerInvoker
{
    /// <summary>
    /// Invokes the consumer registered for the specified topic, version and subscription.
    /// </summary>
    Task InvokeAsync(string topic, SemanticVersion version, string subscription, string payloadJson,
        CancellationToken cancellationToken = default);
}
