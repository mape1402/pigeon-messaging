#if NET10_0
using NSubstitute;
using Microsoft.Extensions.DependencyInjection;
using Pigeon.Messaging.Consuming.Discovery;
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
        => Assert.Throws<ArgumentNullException>(() => new IndexModel(null!));

    [Fact]
    public void PageModel_HandlesNoRegisteredConsumers()
    {
        var catalog = Substitute.For<IConsumerCatalog>();
        catalog.GetConsumers().Returns(Array.Empty<ConsumerDescriptor>());
        var page = new IndexModel(catalog);

        page.OnGet();

        Assert.Empty(page.Consumers);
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
        var page = new IndexModel(catalog);

        page.OnGet();

        Assert.Equal(new[] { "alpha/1.0.0", "alpha/2.0.0", "alpha/10.0.0", "zeta/1.0.0" },
            page.Consumers.Select(consumer => $"{consumer.Topic}/{consumer.Version}"));
    }
}
#endif
