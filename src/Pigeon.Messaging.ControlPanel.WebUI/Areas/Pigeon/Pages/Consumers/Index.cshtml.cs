using System.Text.Json;
using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Pigeon.Messaging.Consuming.Discovery;
using Pigeon.Messaging.Consuming.Dispatching;
using Pigeon.Messaging.Contracts;

namespace Pigeon.Messaging.ControlPanel.WebUI.Areas.Pigeon.Pages.Consumers;

/// <summary>
/// Lists consumer handlers registered by the current Pigeon host.
/// </summary>
public sealed class IndexModel : PageModel
{
    private readonly IConsumerCatalog _catalog;
    private readonly IConsumerPayloadPreview _payloadPreview;
    private readonly IConsumerBrokerPublisher _brokerPublisher;
    private readonly IManualConsumerInvoker _manualInvoker;

    /// <summary>
    /// Initializes the consumer list page with the host's discovered consumers.
    /// </summary>
    public IndexModel(IConsumerCatalog catalog, IConsumerPayloadPreview payloadPreview,
        IConsumerBrokerPublisher brokerPublisher, IManualConsumerInvoker manualInvoker)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _payloadPreview = payloadPreview ?? throw new ArgumentNullException(nameof(payloadPreview));
        _brokerPublisher = brokerPublisher ?? throw new ArgumentNullException(nameof(brokerPublisher));
        _manualInvoker = manualInvoker ?? throw new ArgumentNullException(nameof(manualInvoker));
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
    /// Gets or sets the JSON payload submitted for a broker-mode test send.
    /// </summary>
    [BindProperty]
    public string PayloadJson { get; set; }

    /// <summary>
    /// Gets the result of the most recent broker-mode test send.
    /// </summary>
    public string PublishStatus { get; private set; }

    /// <summary>
    /// Gets an error to display when a broker-mode test send cannot complete.
    /// </summary>
    public string PublishError { get; private set; }

    /// <summary>
    /// Gets the result of the most recent direct consumer simulation.
    /// </summary>
    public string SimulationStatus { get; private set; }

    /// <summary>
    /// Gets an error to display when a direct consumer simulation cannot complete.
    /// </summary>
    public string SimulationError { get; private set; }

    /// <summary>
    /// Gets the outcome, acknowledgement visibility, error and elapsed time of a test action.
    /// </summary>
    public ConsumerExecutionResult ExecutionResult { get; private set; }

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
        PayloadJson ??= SelectedPreview?.SampleJson;
    }

    /// <summary>
    /// Sends a test payload only for a handler registered in this host.
    /// </summary>
    public async Task<IActionResult> OnPostPublishAsync(
        string topic, string version, string subscription, string consumerType, string method)
    {
        OnGet(topic, version, subscription, consumerType, method);
        if (!MatchesSelectedConsumer(topic, version, subscription, consumerType, method))
        {
            PublishError = "Select a registered consumer before publishing.";
            ExecutionResult = new ConsumerExecutionResult("Broker", "Rejected", "No broker delivery", 0, PublishError);
            return Page();
        }

        var stopwatch = Stopwatch.StartNew();
        var invalidInput = false;
        try
        {
            await _brokerPublisher.PublishAsync(SelectedConsumer, PayloadJson, HttpContext.RequestAborted);
            PublishStatus = "Test message published through the configured Pigeon producer.";
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or FormatException)
        {
            invalidInput = true;
            PublishError = "The payload or selected consumer contract is invalid.";
        }
        catch (Exception) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            PublishError = "The broker publish failed. Check the host broker configuration and logs.";
        }
        finally
        {
            stopwatch.Stop();
            ExecutionResult = new ConsumerExecutionResult("Broker",
                PublishStatus is not null ? "Published" : invalidInput ? "Rejected" : "Failed",
                "Not observed: publishing does not report consumer acknowledgement.",
                stopwatch.Elapsed.TotalMilliseconds, PublishError);
        }

        return Page();
    }

    /// <summary>
    /// Invokes the selected handler in the current host without using its broker adapter.
    /// </summary>
    public async Task<IActionResult> OnPostSimulateAsync(
        string topic, string version, string subscription, string consumerType, string method)
    {
        OnGet(topic, version, subscription, consumerType, method);
        if (!MatchesSelectedConsumer(topic, version, subscription, consumerType, method))
        {
            SimulationError = "Select a registered consumer before simulating.";
            ExecutionResult = new ConsumerExecutionResult("Simulator", "Rejected", "No broker delivery", 0, SimulationError);
            return Page();
        }

        var stopwatch = Stopwatch.StartNew();
        var acknowledgementDecision = "No broker delivery";
        var invalidInput = false;
        try
        {
            var result = await _manualInvoker.InvokeAsync(SelectedConsumer.Topic,
                SemanticVersion.Parse(SelectedConsumer.Version), SelectedConsumer.Subscription,
                PayloadJson, HttpContext.RequestAborted);
            acknowledgementDecision = result.AcknowledgementDecision;
            SimulationStatus = "The registered consumer handled the test payload without a broker send.";
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or FormatException)
        {
            invalidInput = true;
            SimulationError = "The payload or selected consumer contract is invalid.";
        }
        catch (Exception) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            SimulationError = "The consumer simulation failed. Check the host logs.";
        }
        finally
        {
            stopwatch.Stop();
            ExecutionResult = new ConsumerExecutionResult("Simulator",
                SimulationStatus is not null ? "Handled" : invalidInput ? "Rejected" : "Failed",
                acknowledgementDecision,
                stopwatch.Elapsed.TotalMilliseconds, SimulationError);
        }

        return Page();
    }

    private bool MatchesSelectedConsumer(string topic, string version, string subscription,
        string consumerType, string method)
        => SelectedConsumer is not null &&
            string.Equals(SelectedConsumer.Topic, topic, StringComparison.Ordinal) &&
            string.Equals(SelectedConsumer.Version, version, StringComparison.Ordinal) &&
            string.Equals(SelectedConsumer.Subscription, subscription, StringComparison.Ordinal) &&
            string.Equals(SelectedConsumer.ConsumerType, consumerType, StringComparison.Ordinal) &&
            string.Equals(SelectedConsumer.Method, method, StringComparison.Ordinal);
}
