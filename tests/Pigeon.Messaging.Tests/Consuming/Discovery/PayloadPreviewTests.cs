#if NET10_0
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Pigeon.Messaging.ControlPanel.WebUI;

namespace Pigeon.Messaging.Tests.Consuming.Discovery;

public sealed class PayloadPreviewTests
{
    [Fact]
    public void Create_UsesSerializerContractForSchemaAndSample()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        services.AddPigeonControlPanel();
        using var provider = services.BuildServiceProvider();
        var generator = provider.GetRequiredService<IConsumerPayloadPreview>();

        var preview = generator.Create(typeof(PreviewMessage));

        Assert.Null(preview.Error);
        using var schema = JsonDocument.Parse(preview.SchemaJson);
        using var sample = JsonDocument.Parse(preview.SampleJson);
        Assert.True(schema.RootElement.GetProperty("properties").TryGetProperty("orderId", out _));
        Assert.Equal("string", sample.RootElement.GetProperty("orderId").GetString());
        Assert.Equal(0, sample.RootElement.GetProperty("quantity").GetInt32());
    }

    [Fact]
    public void Create_RejectsMissingMessageType()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        services.AddPigeonControlPanel();
        using var provider = services.BuildServiceProvider();

        Assert.Throws<ArgumentNullException>(() => provider.GetRequiredService<IConsumerPayloadPreview>().Create(null!));
    }

    [Fact]
    public void Create_GeneratesSerializerValidGuidAndDateSamples()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var services = new ServiceCollection();
        services.AddSingleton(options);
        services.AddPigeonControlPanel();
        using var provider = services.BuildServiceProvider();

        var preview = provider.GetRequiredService<IConsumerPayloadPreview>().Create(typeof(FormattedMessage));

        Assert.Null(preview.Error);
        var message = JsonSerializer.Deserialize<FormattedMessage>(preview.SampleJson!, options);
        Assert.NotNull(message);
        Assert.NotEqual(Guid.Empty, message.OrderId);
        Assert.NotEqual(default, message.CreatedAt);
        Assert.NotEqual(default, message.UpdatedAt);
        Assert.NotEqual(default, message.DueDate);
        Assert.NotEqual(default, message.StartAt);
    }

    private sealed class FormattedMessage
    {
        public Guid OrderId { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTimeOffset UpdatedAt { get; init; }
        public DateOnly DueDate { get; init; }
        public TimeOnly StartAt { get; init; }
    }
}
#endif
