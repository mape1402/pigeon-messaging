#if NET10_0
using NSubstitute;
using Microsoft.Extensions.DependencyInjection;
using Pigeon.Messaging.Consuming.Discovery;
using Pigeon.Messaging.Consuming.Dispatching;
using Pigeon.Messaging.ControlPanel.WebUI.Areas.Pigeon.Pages.Consumers;
using Pigeon.Messaging.ControlPanel.WebUI;
using Zoorce.Web.UI.Abstractions.Navigation;

namespace Pigeon.Messaging.Tests.Consuming.Discovery;

public sealed class ConsumerPanelTests
{
    [Fact]
    public void Registration_AddsDefaultNavigation()
    {
        var services = new ServiceCollection();
        services.AddPigeonControlPanel();

        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(INavigationProvider) &&
            descriptor.ImplementationType == typeof(PigeonNavigationProvider));
    }

    [Fact]
    public void PageModel_RequiresCatalog()
        => Assert.Throws<ArgumentNullException>(() => new IndexModel(null!, Substitute.For<IConsumerPayloadPreview>(), Substitute.For<IConsumerBrokerPublisher>(), Substitute.For<IManualConsumerInvoker>()));

    [Fact]
    public void PageModel_RequiresPayloadPreview()
        => Assert.Throws<ArgumentNullException>(() => new IndexModel(Substitute.For<IConsumerCatalog>(), null!, Substitute.For<IConsumerBrokerPublisher>(), Substitute.For<IManualConsumerInvoker>()));

    [Fact]
    public void PageModel_RequiresBrokerPublisher()
        => Assert.Throws<ArgumentNullException>(() => new IndexModel(Substitute.For<IConsumerCatalog>(), Substitute.For<IConsumerPayloadPreview>(), null!, Substitute.For<IManualConsumerInvoker>()));

    [Fact]
    public void PageModel_RequiresManualInvoker()
        => Assert.Throws<ArgumentNullException>(() => new IndexModel(Substitute.For<IConsumerCatalog>(), Substitute.For<IConsumerPayloadPreview>(), Substitute.For<IConsumerBrokerPublisher>(), null!));

    [Fact]
    public void PageModel_HandlesNoRegisteredConsumers()
    {
        var catalog = Substitute.For<IConsumerCatalog>();
        catalog.GetConsumers().Returns(Array.Empty<ConsumerDescriptor>());
        var page = new IndexModel(catalog, Substitute.For<IConsumerPayloadPreview>(), Substitute.For<IConsumerBrokerPublisher>(), Substitute.For<IManualConsumerInvoker>());

        page.OnGet();

        Assert.Empty(page.Consumers);
        Assert.Null(page.SelectedConsumer);
    }

    [Fact]
    public void PageModel_OrdersTopicsAndVersions()
    {
        var catalog = Substitute.For<IConsumerCatalog>();
        catalog.GetConsumers().Returns(new[]
        {
            new ConsumerDescriptor("zeta", "1.0.0", "Default", "Z", "Handle", "Message"),
            new ConsumerDescriptor("alpha", "10.0.0", "Default", "A", "Handle", "Message"),
            new ConsumerDescriptor("alpha", "2.0.0", "Default", "A", "Handle", "Message"),
            new ConsumerDescriptor("alpha", "1.0.0", "Default", "A", "Handle", "Message")
        });
        var page = new IndexModel(catalog, Substitute.For<IConsumerPayloadPreview>(), Substitute.For<IConsumerBrokerPublisher>(), Substitute.For<IManualConsumerInvoker>());

        page.OnGet();

        Assert.Equal(new[] { "alpha/1.0.0", "alpha/2.0.0", "alpha/10.0.0", "zeta/1.0.0" },
            page.Consumers.Select(consumer => $"{consumer.Topic}/{consumer.Version}"));
        Assert.Equal("alpha/1.0.0", $"{page.SelectedConsumer.Topic}/{page.SelectedConsumer.Version}");
    }

    [Fact]
    public void PageModel_SelectsMatchingHandlerAndFallsBackForUnknownSelection()
    {
        var catalog = Substitute.For<IConsumerCatalog>();
        catalog.GetConsumers().Returns(new[]
        {
            new ConsumerDescriptor("alpha", "1.0.0", "Default", "First", "Handle", "Message"),
            new ConsumerDescriptor("beta", "2.0.0", "billing", "Second", "Handle", "Message")
        });
        var page = new IndexModel(catalog, Substitute.For<IConsumerPayloadPreview>(), Substitute.For<IConsumerBrokerPublisher>(), Substitute.For<IManualConsumerInvoker>());

        page.OnGet("beta", "2.0.0", "billing", "Second", "Handle");
        Assert.Equal("Second", page.SelectedConsumer.ConsumerType);

        page.OnGet("unknown", "1.0.0", "Default", "First", "Handle");
        Assert.Equal("First", page.SelectedConsumer.ConsumerType);
    }

    [Fact]
    public void PageModel_BuildsPreviewForSelectedMessageType()
    {
        var catalog = Substitute.For<IConsumerCatalog>();
        catalog.GetConsumers().Returns(new[]
        {
            new ConsumerDescriptor("alpha", "1.0.0", "Default", "First", "Handle", "Message", typeof(PreviewMessage))
        });
        var generator = Substitute.For<IConsumerPayloadPreview>();
        var expected = new PayloadPreview("{}", "{}", null);
        generator.Create(typeof(PreviewMessage)).Returns(expected);
        var page = new IndexModel(catalog, generator, Substitute.For<IConsumerBrokerPublisher>(), Substitute.For<IManualConsumerInvoker>());

        page.OnGet();

        Assert.Same(expected, page.SelectedPreview);
    }
}
#endif
