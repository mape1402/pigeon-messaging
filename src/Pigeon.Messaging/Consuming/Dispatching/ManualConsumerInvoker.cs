using Microsoft.Extensions.DependencyInjection;
using Pigeon.Messaging.Consuming.Configuration;
using Pigeon.Messaging.Contracts;

namespace Pigeon.Messaging.Consuming.Dispatching;

/// <summary>
/// Runs a registered handler in its own dependency injection scope for manual testing.
/// </summary>
internal sealed class ManualConsumerInvoker : IManualConsumerInvoker
{
    private readonly IServiceScopeFactory _scopeFactory;

    public ManualConsumerInvoker(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
    }

    public async Task<ManualConsumerResult> InvokeAsync(string topic, SemanticVersion version, string subscription, string payloadJson,
        CancellationToken cancellationToken = default,
        IReadOnlyDictionary<string, string> headers = null,
        IReadOnlyDictionary<string, string> metadata = null)
    {
        if (string.IsNullOrWhiteSpace(topic))
            throw new ArgumentException("A topic is required.", nameof(topic));
        if (string.IsNullOrWhiteSpace(subscription))
            throw new ArgumentException("A subscription is required.", nameof(subscription));
        if (string.IsNullOrWhiteSpace(payloadJson))
            throw new ArgumentException("A JSON payload is required.", nameof(payloadJson));

        cancellationToken.ThrowIfCancellationRequested();
        await using var scope = _scopeFactory.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var configuration = services.GetRequiredService<IConsumingConfigurator>()
            .GetConfiguration(topic, version, subscription);
        var message = services.GetRequiredService<ISerializer>()
            .Deserialize(payloadJson, configuration.MessageType)
            ?? throw new System.Text.Json.JsonException("A non-null JSON payload is required.");
        var context = new ConsumeContext
        {
            CancellationToken = cancellationToken,
            CreatedOnUtc = DateTimeOffset.UtcNow,
            ExecutionSource = ConsumeExecutionSource.Manual,
            Headers = headers ?? new Dictionary<string, string>(),
            Message = message,
            MessageType = configuration.MessageType,
            MessageVersion = configuration.Version,
            RawMetadata = metadata?.ToDictionary(item => item.Key,
                item => System.Text.Json.JsonSerializer.Serialize(item.Value), StringComparer.OrdinalIgnoreCase)
                ?? new Dictionary<string, string>(),
            Services = services,
            Subscription = configuration.Subscription,
            Topic = topic
        };

        var acknowledgementDecision = "No acknowledgement requested (simulation)";
        context.SetAcknowledgementCallbacks(
            _ => Record("Complete requested (simulation)"),
            (_, _) => Record("Fail requested (simulation)"),
            (_, _) => Record("Retry requested (simulation)"),
            (_, _) => Record("Reject requested (simulation)"));

        using (services.GetRequiredService<ConsumeContextAccessor>().Push(context))
            await configuration.Handler(context);

        return new ManualConsumerResult(acknowledgementDecision);

        Task Record(string decision)
        {
            acknowledgementDecision = decision;
            return Task.CompletedTask;
        }
    }
}
