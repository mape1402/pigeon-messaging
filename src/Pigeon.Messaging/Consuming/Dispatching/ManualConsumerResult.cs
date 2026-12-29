namespace Pigeon.Messaging.Consuming.Dispatching;

/// <summary>
/// Describes the acknowledgement action requested during a manual consumer invocation.
/// </summary>
public sealed record ManualConsumerResult(string AcknowledgementDecision);
