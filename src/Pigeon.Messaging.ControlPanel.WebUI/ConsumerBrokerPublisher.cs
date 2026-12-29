using System.Reflection;
using System.Text.Json;
using Pigeon.Messaging.Consuming.Discovery;
using Pigeon.Messaging.Contracts;
using Pigeon.Messaging.Producing;

namespace Pigeon.Messaging.ControlPanel.WebUI;

/// <summary>
/// Uses the host's serializer contract and producer pipeline for broker-mode test sends.
/// </summary>
internal sealed class ConsumerBrokerPublisher : IConsumerBrokerPublisher
{
    private static readonly MethodInfo PublishTypedMethod = typeof(ConsumerBrokerPublisher)
        .GetMethod(nameof(PublishTypedAsync), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private readonly IProducer _producer;
    private readonly JsonSerializerOptions _serializerOptions;

    public ConsumerBrokerPublisher(IProducer producer, JsonSerializerOptions serializerOptions)
    {
        _producer = producer ?? throw new ArgumentNullException(nameof(producer));
        _serializerOptions = serializerOptions ?? throw new ArgumentNullException(nameof(serializerOptions));
    }

    public Task PublishAsync(ConsumerDescriptor consumer, string payloadJson, CancellationToken cancellationToken = default,
        IReadOnlyDictionary<string, string> headers = null,
        IReadOnlyDictionary<string, string> metadata = null)
    {
        ArgumentNullException.ThrowIfNull(consumer);
        if (consumer.PayloadType is not { IsClass: true })
            throw new ArgumentException("The selected consumer has no supported payload type.", nameof(consumer));
        if (string.IsNullOrWhiteSpace(payloadJson))
            throw new ArgumentException("A JSON payload is required.", nameof(payloadJson));

        var version = SemanticVersion.Parse(consumer.Version);
        var payload = JsonSerializer.Deserialize(payloadJson, consumer.PayloadType, _serializerOptions)
            ?? throw new JsonException("A non-null JSON payload is required.");

        return (Task)PublishTypedMethod.MakeGenericMethod(consumer.PayloadType)
            .Invoke(this, new object[] { payload, consumer.Topic, version,
                headers ?? new Dictionary<string, string>(), metadata ?? new Dictionary<string, string>(), cancellationToken })!;
    }

    private async Task PublishTypedAsync<T>(object payload, string topic, SemanticVersion version,
        IReadOnlyDictionary<string, string> headers, IReadOnlyDictionary<string, string> metadata,
        CancellationToken cancellationToken)
        where T : class
        => await _producer.PublishAsync((T)payload, topic, version, headers, metadata, cancellationToken);
}
