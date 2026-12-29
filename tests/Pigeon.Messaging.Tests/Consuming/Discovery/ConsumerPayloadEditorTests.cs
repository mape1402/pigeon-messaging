#if NET10_0
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Pigeon.Messaging.ControlPanel.WebUI;

namespace Pigeon.Messaging.Tests.Consuming.Discovery;

public sealed class ConsumerPayloadEditorTests
{
    [Fact]
    public void Validate_AcceptsPayloadAndStringFields()
    {
        var editor = CreateEditor();

        var input = editor.Validate(typeof(PreviewMessage), "{\"orderId\":\"A-1\",\"quantity\":2}",
            "{\"x-request-id\":\"123\"}", "{\"source\":\"panel\"}");

        Assert.Equal("123", input.Headers["x-request-id"]);
        Assert.Equal("panel", input.Metadata["source"]);
    }

    [Fact]
    public void Validate_RejectsMalformedPayload()
        => Assert.Throws<JsonException>(() => CreateEditor().Validate(typeof(PreviewMessage), "{invalid}", "{}", "{}"));

    [Fact]
    public void Validate_RejectsNonStringHeader()
        => Assert.Throws<JsonException>(() => CreateEditor().Validate(typeof(PreviewMessage), "{}", "{\"attempt\":1}", "{}"));

    [Fact]
    public void Validate_RejectsDuplicateMetadataKey()
        => Assert.Throws<JsonException>(() => CreateEditor().Validate(typeof(PreviewMessage), "{}", "{}", "{\"source\":\"a\",\"SOURCE\":\"b\"}"));

    private static IConsumerPayloadEditor CreateEditor()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        services.AddPigeonControlPanel();
        return services.BuildServiceProvider().GetRequiredService<IConsumerPayloadEditor>();
    }
}
#endif
