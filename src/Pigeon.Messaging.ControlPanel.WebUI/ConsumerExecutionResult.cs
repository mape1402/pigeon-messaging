namespace Pigeon.Messaging.ControlPanel.WebUI;

/// <summary>
/// Summarizes a panel test action without claiming an unobserved broker acknowledgement.
/// </summary>
public sealed record ConsumerExecutionResult(
    string Mode,
    string Outcome,
    string AcknowledgementDecision,
    double DurationMilliseconds,
    string Error);
