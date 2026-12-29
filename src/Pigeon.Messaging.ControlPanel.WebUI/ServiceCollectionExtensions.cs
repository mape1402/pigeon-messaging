using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Zoorce.Web.UI;
using Zoorce.Web.UI.Abstractions.Navigation;

namespace Pigeon.Messaging.ControlPanel.WebUI;

/// <summary>
/// Registers the Pigeon consumer control panel in an ASP.NET Core host.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Pigeon Razor Pages module and its Zoorce UI foundation.
    /// </summary>
    public static IServiceCollection AddPigeonControlPanel(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddScoped<INavigationProvider, PigeonNavigationProvider>();
        services.TryAddSingleton<IConsumerPayloadPreview, ConsumerPayloadPreview>();
        services.TryAddSingleton<IConsumerPayloadEditor, ConsumerPayloadEditor>();
        services.TryAddScoped<IConsumerBrokerPublisher, ConsumerBrokerPublisher>();
        services.AddOptions<PigeonControlPanelOptions>();
        services.AddRazorPages()
            .AddApplicationPart(typeof(ServiceCollectionExtensions).Assembly)
            .AddZoorceWebUI();

        return services;
    }
}
