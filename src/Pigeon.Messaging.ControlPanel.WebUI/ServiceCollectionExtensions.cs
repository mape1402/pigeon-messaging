using Microsoft.Extensions.DependencyInjection;
using Zoorce.Web.UI;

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

        services.AddRazorPages()
            .AddApplicationPart(typeof(ServiceCollectionExtensions).Assembly)
            .AddZoorceWebUI();

        return services;
    }
}
