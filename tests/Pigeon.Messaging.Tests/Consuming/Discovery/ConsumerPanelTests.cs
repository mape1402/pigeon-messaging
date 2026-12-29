#if NET10_0
using NSubstitute;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Pigeon.Messaging.Consuming.Discovery;
using Pigeon.Messaging.Consuming.Dispatching;
using Pigeon.Messaging.Contracts;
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
        => Assert.Throws<ArgumentNullException>(() => new IndexModel(null!, Substitute.For<IConsumerPayloadPreview>(), Substitute.For<IConsumerBrokerPublisher>(), Substitute.For<IManualConsumerInvoker>(), ValidEditor(), Development(), Options.Create(new PigeonControlPanelOptions())));

    [Fact]
    public void PageModel_RequiresPayloadPreview()
        => Assert.Throws<ArgumentNullException>(() => new IndexModel(Substitute.For<IConsumerCatalog>(), null!, Substitute.For<IConsumerBrokerPublisher>(), Substitute.For<IManualConsumerInvoker>(), ValidEditor(), Development(), Options.Create(new PigeonControlPanelOptions())));

    [Fact]
    public void PageModel_RequiresBrokerPublisher()
        => Assert.Throws<ArgumentNullException>(() => new IndexModel(Substitute.For<IConsumerCatalog>(), Substitute.For<IConsumerPayloadPreview>(), null!, Substitute.For<IManualConsumerInvoker>(), ValidEditor(), Development(), Options.Create(new PigeonControlPanelOptions())));

    [Fact]
    public void PageModel_RequiresManualInvoker()
        => Assert.Throws<ArgumentNullException>(() => new IndexModel(Substitute.For<IConsumerCatalog>(), Substitute.For<IConsumerPayloadPreview>(), Substitute.For<IConsumerBrokerPublisher>(), null!, ValidEditor(), Development(), Options.Create(new PigeonControlPanelOptions())));

    [Fact]
    public void PageModel_RequiresPayloadEditor()
        => Assert.Throws<ArgumentNullException>(() => new IndexModel(Substitute.For<IConsumerCatalog>(), Substitute.For<IConsumerPayloadPreview>(), Substitute.For<IConsumerBrokerPublisher>(), Substitute.For<IManualConsumerInvoker>(), null!, Development(), Options.Create(new PigeonControlPanelOptions())));

    [Fact]
    public void PageModel_HandlesNoRegisteredConsumers()
    {
        var catalog = Substitute.For<IConsumerCatalog>();
        catalog.GetConsumers().Returns(Array.Empty<ConsumerDescriptor>());
        var page = new IndexModel(catalog, Substitute.For<IConsumerPayloadPreview>(), Substitute.For<IConsumerBrokerPublisher>(), Substitute.For<IManualConsumerInvoker>(), ValidEditor(), Development(), Options.Create(new PigeonControlPanelOptions()));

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
        var page = new IndexModel(catalog, Substitute.For<IConsumerPayloadPreview>(), Substitute.For<IConsumerBrokerPublisher>(), Substitute.For<IManualConsumerInvoker>(), ValidEditor(), Development(), Options.Create(new PigeonControlPanelOptions()));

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
        var page = new IndexModel(catalog, Substitute.For<IConsumerPayloadPreview>(), Substitute.For<IConsumerBrokerPublisher>(), Substitute.For<IManualConsumerInvoker>(), ValidEditor(), Development(), Options.Create(new PigeonControlPanelOptions()));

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
        var page = new IndexModel(catalog, generator, Substitute.For<IConsumerBrokerPublisher>(), Substitute.For<IManualConsumerInvoker>(), ValidEditor(), Development(), Options.Create(new PigeonControlPanelOptions()));

        page.OnGet();

        Assert.Same(expected, page.SelectedPreview);
    }

    [Fact]
    public async Task PageModel_ReportsManualAcknowledgementAndDuration()
    {
        var catalog = Substitute.For<IConsumerCatalog>();
        catalog.GetConsumers().Returns(new[]
        {
            new ConsumerDescriptor("orders", "1.0.0", "billing", "Handler", "Handle", "Message", typeof(PreviewMessage))
        });
        var invoker = Substitute.For<IManualConsumerInvoker>();
        invoker.InvokeAsync("orders", new SemanticVersion(1, 0, 0), "billing", "{}", Arg.Any<CancellationToken>(),
                Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<IReadOnlyDictionary<string, string>>())
            .Returns(Task.FromResult(new ManualConsumerResult("Complete requested (simulation)")));
        var page = new IndexModel(catalog, Substitute.For<IConsumerPayloadPreview>(),
            Substitute.For<IConsumerBrokerPublisher>(), invoker, ValidEditor(), Development(), Options.Create(new PigeonControlPanelOptions()))
        {
            PageContext = new PageContext { HttpContext = new DefaultHttpContext() },
            PayloadJson = "{}"
        };

        await page.OnPostSimulateAsync("orders", "1.0.0", "billing", "Handler", "Handle");

        Assert.Equal("Handled", page.ExecutionResult.Outcome);
        Assert.Equal("Complete requested (simulation)", page.ExecutionResult.AcknowledgementDecision);
        Assert.True(page.ExecutionResult.DurationMilliseconds >= 0);
    }

    [Fact]
    public async Task PageModel_ReportsUnknownBrokerAcknowledgement()
    {
        var catalog = Substitute.For<IConsumerCatalog>();
        catalog.GetConsumers().Returns(new[]
        {
            new ConsumerDescriptor("orders", "1.0.0", "billing", "Handler", "Handle", "Message", typeof(PreviewMessage))
        });
        var page = new IndexModel(catalog, Substitute.For<IConsumerPayloadPreview>(),
            Substitute.For<IConsumerBrokerPublisher>(), Substitute.For<IManualConsumerInvoker>(), ValidEditor(), Development(), Options.Create(new PigeonControlPanelOptions()))
        {
            PageContext = new PageContext { HttpContext = new DefaultHttpContext() },
            PayloadJson = "{}",
            ConfirmBrokerSend = true
        };

        await page.OnPostPublishAsync("orders", "1.0.0", "billing", "Handler", "Handle");

        Assert.Equal("Published", page.ExecutionResult.Outcome);
        Assert.StartsWith("Not observed", page.ExecutionResult.AcknowledgementDecision);
        Assert.False(page.ConfirmBrokerSend);
    }

    [Fact]
    public async Task PageModel_RejectsBrokerSendWithoutConfirmation()
    {
        var catalog = Substitute.For<IConsumerCatalog>();
        catalog.GetConsumers().Returns(new[]
        {
            new ConsumerDescriptor("orders", "1.0.0", "billing", "Handler", "Handle", "Message", typeof(PreviewMessage))
        });
        var publisher = Substitute.For<IConsumerBrokerPublisher>();
        var page = new IndexModel(catalog, Substitute.For<IConsumerPayloadPreview>(),
            publisher, Substitute.For<IManualConsumerInvoker>(), ValidEditor(), Development(),
            Options.Create(new PigeonControlPanelOptions()))
        {
            PageContext = new PageContext { HttpContext = new DefaultHttpContext() },
            PayloadJson = "{}"
        };

        await page.OnPostPublishAsync("orders", "1.0.0", "billing", "Handler", "Handle");

        Assert.Equal("Rejected", page.ExecutionResult.Outcome);
        await publisher.DidNotReceiveWithAnyArgs().PublishAsync(default!, default!, default, default, default);
    }

    [Fact]
    public async Task PageModel_DisablesTestExecutionInProductionByDefault()
    {
        var catalog = Substitute.For<IConsumerCatalog>();
        catalog.GetConsumers().Returns(new[]
        {
            new ConsumerDescriptor("orders", "1.0.0", "billing", "Handler", "Handle", "Message", typeof(PreviewMessage))
        });
        var publisher = Substitute.For<IConsumerBrokerPublisher>();
        var invoker = Substitute.For<IManualConsumerInvoker>();
        var page = new IndexModel(catalog, Substitute.For<IConsumerPayloadPreview>(),
            publisher, invoker, ValidEditor(), Production(), Options.Create(new PigeonControlPanelOptions()))
        {
            PageContext = new PageContext { HttpContext = new DefaultHttpContext() },
            PayloadJson = "{}",
            ConfirmBrokerSend = true
        };

        await page.OnPostPublishAsync("orders", "1.0.0", "billing", "Handler", "Handle");
        Assert.Equal("Rejected", page.ExecutionResult.Outcome);
        await publisher.DidNotReceiveWithAnyArgs().PublishAsync(default!, default!, default, default, default);

        await page.OnPostSimulateAsync("orders", "1.0.0", "billing", "Handler", "Handle");
        Assert.Equal("Rejected", page.ExecutionResult.Outcome);
        await invoker.DidNotReceiveWithAnyArgs().InvokeAsync(default!, default, default!, default!, default);
    }

    [Fact]
    public void PageModel_AllowsExplicitProductionOptIn()
    {
        var page = new IndexModel(Substitute.For<IConsumerCatalog>(),
            Substitute.For<IConsumerPayloadPreview>(), Substitute.For<IConsumerBrokerPublisher>(),
            Substitute.For<IManualConsumerInvoker>(), ValidEditor(), Production(),
            Options.Create(new PigeonControlPanelOptions { AllowProductionExecution = true }));

        Assert.Equal("Production", page.EnvironmentName);
        Assert.True(page.ExecutionEnabled);
    }

    [Fact]
    public async Task PageModel_RejectsUnknownConsumerWithoutInvokingSimulator()
    {
        var catalog = Substitute.For<IConsumerCatalog>();
        catalog.GetConsumers().Returns(new[]
        {
            new ConsumerDescriptor("orders", "1.0.0", "billing", "Handler", "Handle", "Message", typeof(PreviewMessage))
        });
        var invoker = Substitute.For<IManualConsumerInvoker>();
        var page = new IndexModel(catalog, Substitute.For<IConsumerPayloadPreview>(),
            Substitute.For<IConsumerBrokerPublisher>(), invoker, ValidEditor(), Development(), Options.Create(new PigeonControlPanelOptions()))
        {
            PageContext = new PageContext { HttpContext = new DefaultHttpContext() },
            PayloadJson = "{}"
        };

        await page.OnPostSimulateAsync("unknown", "1.0.0", "billing", "Handler", "Handle");

        Assert.Equal("Rejected", page.ExecutionResult.Outcome);
        await invoker.DidNotReceiveWithAnyArgs().InvokeAsync(default!, default, default!, default!, default);
    }

    [Fact]
    public void PageModel_LoadsTemplateInsteadOfRedisplayingSubmittedPayload()
    {
        var catalog = Substitute.For<IConsumerCatalog>();
        catalog.GetConsumers().Returns(new[]
        {
            new ConsumerDescriptor("orders", "1.0.0", "billing", "Handler", "Handle", "Message", typeof(PreviewMessage))
        });
        var page = new IndexModel(catalog, Substitute.For<IConsumerPayloadPreview>(),
            Substitute.For<IConsumerBrokerPublisher>(), Substitute.For<IManualConsumerInvoker>(), ValidEditor(), Development(), Options.Create(new PigeonControlPanelOptions()))
        {
            PageContext = new PageContext { HttpContext = new DefaultHttpContext() },
            PayloadJson = "{\"OrderId\":\"edited\"}"
        };
        page.ModelState.SetModelValue(nameof(page.PayloadJson), new ValueProviderResult(page.PayloadJson));

        page.OnPostTemplate("orders", "1.0.0", "billing", "Handler", "Handle", "empty");

        Assert.Equal("{}", page.PayloadJson);
        Assert.False(page.ModelState.ContainsKey(nameof(page.PayloadJson)));
    }

    private static IConsumerPayloadEditor ValidEditor()
    {
        var editor = Substitute.For<IConsumerPayloadEditor>();
        editor.Validate(Arg.Any<Type>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(call => new ConsumerEditorInput(call.ArgAt<string>(1),
                new Dictionary<string, string>(), new Dictionary<string, string>()));
        return editor;
    }

    private static IHostEnvironment Development()
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Development);
        return environment;
    }

    private static IHostEnvironment Production()
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Production);
        return environment;
    }
}
#endif
