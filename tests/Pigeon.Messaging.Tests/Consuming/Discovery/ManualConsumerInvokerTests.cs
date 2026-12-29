#if NET10_0
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using Pigeon.Messaging.Consuming.Configuration;
using Pigeon.Messaging.Consuming.Dispatching;
using Pigeon.Messaging.Contracts;

namespace Pigeon.Messaging.Tests.Consuming.Discovery;

public sealed class ManualConsumerInvokerTests
{
    [Fact]
    public async Task InvokeAsync_RunsRegisteredHandlerInManualContext()
    {
        var services = CreateServices();
        ConsumeContext received = null;
        var registry = (IConsumingConfigurator)services.Single(descriptor =>
            descriptor.ServiceType == typeof(IConsumingConfigurator)).ImplementationInstance!;
        registry.AddConsumer<PreviewMessage>("orders.created", new SemanticVersion(2, 1, 0), "billing",
            (context, message) =>
            {
                received = context;
                Assert.Equal("A-1", message.OrderId);
                return Task.CompletedTask;
            });
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<IManualConsumerInvoker>().InvokeAsync(
            "orders.created", new SemanticVersion(2, 1, 0), "billing", "{\"OrderId\":\"A-1\"}");

        Assert.NotNull(received);
        Assert.Equal(ConsumeExecutionSource.Manual, received.ExecutionSource);
        Assert.Equal("billing", received.Subscription);
        Assert.Equal("No acknowledgement requested (simulation)", result.AcknowledgementDecision);
    }

    [Fact]
    public async Task InvokeAsync_ReportsRequestedAcknowledgementWithoutBrokerSettlement()
    {
        var services = CreateServices();
        var registry = (IConsumingConfigurator)services.Single(descriptor =>
            descriptor.ServiceType == typeof(IConsumingConfigurator)).ImplementationInstance!;
        registry.AddConsumer<PreviewMessage>("orders.created", new SemanticVersion(2, 1, 0), "billing",
            (context, _) => context.CompleteAsync());
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<IManualConsumerInvoker>().InvokeAsync(
            "orders.created", new SemanticVersion(2, 1, 0), "billing", "{}");

        Assert.Equal("Complete requested (simulation)", result.AcknowledgementDecision);
    }

    [Fact]
    public async Task InvokeAsync_PassesEditorHeadersAndMetadataToManualContext()
    {
        var services = CreateServices();
        var registry = (IConsumingConfigurator)services.Single(descriptor =>
            descriptor.ServiceType == typeof(IConsumingConfigurator)).ImplementationInstance!;
        registry.AddConsumer<PreviewMessage>("orders.created", new SemanticVersion(2, 1, 0), "billing",
            (context, _) =>
            {
                Assert.Equal("123", context.Headers["x-request-id"]);
                Assert.Equal("panel", context.GetMetadata<string>("source"));
                return Task.CompletedTask;
            });
        using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<IManualConsumerInvoker>().InvokeAsync(
            "orders.created", new SemanticVersion(2, 1, 0), "billing", "{}",
            headers: new Dictionary<string, string> { ["x-request-id"] = "123" },
            metadata: new Dictionary<string, string> { ["source"] = "panel" });
    }

    [Fact]
    public async Task InvokeAsync_RejectsUnknownRouteWithoutHandlerInvocation()
    {
        var services = CreateServices();
        using var provider = services.BuildServiceProvider();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            provider.GetRequiredService<IManualConsumerInvoker>().InvokeAsync(
                "unknown", new SemanticVersion(2, 1, 0), "billing", "{}"));
    }

    [Fact]
    public async Task InvokeAsync_RejectsInvalidJsonBeforeHandlerInvocation()
    {
        var services = CreateServices();
        var invoked = false;
        var registry = (IConsumingConfigurator)services.Single(descriptor =>
            descriptor.ServiceType == typeof(IConsumingConfigurator)).ImplementationInstance!;
        registry.AddConsumer<PreviewMessage>("orders.created", new SemanticVersion(2, 1, 0), "billing",
            (_, _) =>
            {
                invoked = true;
                return Task.CompletedTask;
            });
        using var provider = services.BuildServiceProvider();

        await Assert.ThrowsAsync<JsonException>(() =>
            provider.GetRequiredService<IManualConsumerInvoker>().InvokeAsync(
                "orders.created", new SemanticVersion(2, 1, 0), "billing", "{invalid}"));

        Assert.False(invoked);
    }

    [Fact]
    public async Task InvokeAsync_AsynchronouslyDisposesScopedDependencyAfterSuccess()
    {
        var services = CreateServices();
        var disposals = 0;
        services.AddScoped(_ => new AsyncOnlyDependency(() => disposals++));
        var registry = (IConsumingConfigurator)services.Single(descriptor =>
            descriptor.ServiceType == typeof(IConsumingConfigurator)).ImplementationInstance!;
        registry.AddConsumer<PreviewMessage>("orders.created", new SemanticVersion(2, 1, 0), "billing",
            (context, _) =>
            {
                context.Services.GetRequiredService<AsyncOnlyDependency>();
                return Task.CompletedTask;
            });
        await using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<IManualConsumerInvoker>().InvokeAsync(
            "orders.created", new SemanticVersion(2, 1, 0), "billing", "{}");

        Assert.Equal(1, disposals);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvokeAsync_AsynchronouslyDisposesScopedDependencyAfterFailure(bool cancel)
    {
        var services = CreateServices();
        var disposals = 0;
        services.AddScoped(_ => new AsyncOnlyDependency(() => disposals++));
        var registry = (IConsumingConfigurator)services.Single(descriptor =>
            descriptor.ServiceType == typeof(IConsumingConfigurator)).ImplementationInstance!;
        registry.AddConsumer<PreviewMessage>("orders.created", new SemanticVersion(2, 1, 0), "billing",
            (context, _) =>
            {
                context.Services.GetRequiredService<AsyncOnlyDependency>();
                return cancel
                    ? Task.FromException(new OperationCanceledException())
                    : Task.FromException(new InvalidOperationException("handler failed"));
            });
        await using var provider = services.BuildServiceProvider();

        var exception = await Record.ExceptionAsync(() =>
            provider.GetRequiredService<IManualConsumerInvoker>().InvokeAsync(
                "orders.created", new SemanticVersion(2, 1, 0), "billing", "{}"));

        Assert.IsType(cancel ? typeof(OperationCanceledException) : typeof(InvalidOperationException), exception);
        Assert.Equal(1, disposals);
    }

    private sealed class AsyncOnlyDependency : IAsyncDisposable
    {
        private readonly Action _onDispose;

        public AsyncOnlyDependency(Action onDispose) => _onDispose = onDispose;

        public ValueTask DisposeAsync()
        {
            _onDispose();
            return ValueTask.CompletedTask;
        }
    }

    private static ServiceCollection CreateServices()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string> { ["Pigeon:Domain"] = "Pigeon.Tests" })
            .Build();
        services.AddPigeon(configuration, _ => { });
        return services;
    }
}
#endif
