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
}
#endif
