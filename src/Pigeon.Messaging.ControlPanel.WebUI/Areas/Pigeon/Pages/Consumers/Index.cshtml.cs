using Microsoft.AspNetCore.Mvc.RazorPages;
using Pigeon.Messaging.Consuming.Discovery;
using Pigeon.Messaging.Contracts;

namespace Pigeon.Messaging.ControlPanel.WebUI.Areas.Pigeon.Pages.Consumers;

/// <summary>
/// Lists consumer handlers registered by the current Pigeon host.
/// </summary>
public sealed class IndexModel : PageModel
{
    private readonly IConsumerCatalog _catalog;

    /// <summary>
    /// Initializes the consumer list page with the host's discovered consumers.
    /// </summary>
    public IndexModel(IConsumerCatalog catalog)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    }

    /// <summary>
    /// Gets the registered consumers for the current request.
    /// </summary>
    public IReadOnlyList<ConsumerDescriptor> Consumers { get; private set; } = Array.Empty<ConsumerDescriptor>();

    /// <summary>
    /// Loads the registered consumers in a stable topic and version order.
    /// </summary>
    public void OnGet()
    {
        Consumers = _catalog.GetConsumers()
            .OrderBy(consumer => consumer.Topic, StringComparer.OrdinalIgnoreCase)
            .ThenBy(consumer => SemanticVersion.Parse(consumer.Version))
            .ThenBy(consumer => consumer.ConsumerType, StringComparer.Ordinal)
            .ToArray();
    }
}
