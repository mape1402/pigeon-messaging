#if NET10_0
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Pigeon.Messaging.Consuming.Discovery;
using Pigeon.Messaging.Contracts;
using Pigeon.Messaging.ControlPanel.WebUI;
using Pigeon.Messaging.Producing;

namespace Pigeon.Messaging.Tests.Consuming.Discovery;

public sealed class ConsumerBrokerPublisherTests
{
    private static readonly ConsumerDescriptor Consumer = new(
        "orders.created", "2.1.0", "billing", "OrderConsumer", "Handle", nameof(PreviewMessage), typeof(PreviewMessage));

    [Fact]
    public async Task PublishAsync_UsesConfiguredProducerWithSelectedTopicAndVersion()
    {
        var producer = Substitute.For<IProducer>();
        var publisher = CreatePublisher(producer, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        await publisher.PublishAsync(Consumer, "{\"orderId\":\"A-1\",\"quantity\":2}",
            headers: new Dictionary<string, string> { ["x-request-id"] = "123" },
            metadata: new Dictionary<string, string> { ["source"] = "panel" });

        await producer.Received(1).PublishAsync(
            Arg.Is<PreviewMessage>(message => message.OrderId == "A-1" && message.Quantity == 2),
            "orders.created", new SemanticVersion(2, 1, 0),
            Arg.Is<IReadOnlyDictionary<string, string>>(headers => headers["x-request-id"] == "123"),
            Arg.Is<IReadOnlyDictionary<string, string>>(metadata => metadata["source"] == "panel"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PublishAsync_RejectsInvalidJsonBeforeProducerCall()
    {
        var producer = Substitute.For<IProducer>();
        var publisher = CreatePublisher(producer, new JsonSerializerOptions());

        await Assert.ThrowsAsync<JsonException>(() => publisher.PublishAsync(Consumer, "{invalid}"));

        await producer.DidNotReceiveWithAnyArgs().PublishAsync<PreviewMessage>(default!, default!, default,
            default!, default!, default);
    }

    [Fact]
    public async Task PublishAsync_RejectsConsumerWithoutPayloadType()
    {
        var producer = Substitute.For<IProducer>();
        var publisher = CreatePublisher(producer, new JsonSerializerOptions());
        var missingType = Consumer with { PayloadType = null };

        await Assert.ThrowsAsync<ArgumentException>(() => publisher.PublishAsync(missingType, "{}"));

        await producer.DidNotReceiveWithAnyArgs().PublishAsync<PreviewMessage>(default!, default!, default,
            default!, default!, default);
    }

    private static IConsumerBrokerPublisher CreatePublisher(IProducer producer, JsonSerializerOptions options)
    {
        var services = new ServiceCollection();
        services.AddSingleton(producer);
        services.AddSingleton(options);
        services.AddPigeonControlPanel();
        return services.BuildServiceProvider().GetRequiredService<IConsumerBrokerPublisher>();
    }
}
#endif
