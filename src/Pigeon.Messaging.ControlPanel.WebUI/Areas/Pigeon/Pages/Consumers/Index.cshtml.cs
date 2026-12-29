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
    private readonly IConsumerPayloadPreview _payloadPreview;

    /// <summary>
    /// Initializes the consumer list page with the host's discovered consumers.
    /// </summary>
    public IndexModel(IConsumerCatalog catalog, IConsumerPayloadPreview payloadPreview)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _payloadPreview = payloadPreview ?? throw new ArgumentNullException(nameof(payloadPreview));
    }

    /// <summary>
    /// Gets the registered consumers for the current request.
    /// </summary>
    public IReadOnlyList<ConsumerDescriptor> Consumers { get; private set; } = Array.Empty<ConsumerDescriptor>();

    /// <summary>
    /// Gets the consumer selected for inspection, or null when the host has none.
    /// </summary>
    public ConsumerDescriptor SelectedConsumer { get; private set; }

    /// <summary>
    /// Gets the selected consumer's payload schema and sample, when available.
    /// </summary>
    public PayloadPreview SelectedPreview { get; private set; }

    /// <summary>
    /// Loads registered consumers and selects the requested handler when present.
    /// </summary>
    public void OnGet(string topic = null, string version = null, string subscription = null, string consumerType = null, string method = null)
    {
        Consumers = _catalog.GetConsumers()
            .OrderBy(consumer => consumer.Topic, StringComparer.OrdinalIgnoreCase)
            .ThenBy(consumer => SemanticVersion.Parse(consumer.Version))
            .ThenBy(consumer => consumer.ConsumerType, StringComparer.Ordinal)
            .ToArray();

        SelectedConsumer = Consumers.FirstOrDefault(consumer =>
            string.Equals(consumer.Topic, topic, StringComparison.Ordinal) &&
            string.Equals(consumer.Version, version, StringComparison.Ordinal) &&
            string.Equals(consumer.Subscription, subscription, StringComparison.Ordinal) &&
            string.Equals(consumer.ConsumerType, consumerType, StringComparison.Ordinal) &&
            string.Equals(consumer.Method, method, StringComparison.Ordinal))
            ?? Consumers.FirstOrDefault();

        SelectedPreview = SelectedConsumer?.PayloadType is { } payloadType
            ? _payloadPreview.Create(payloadType)
            : null;
    }
}
