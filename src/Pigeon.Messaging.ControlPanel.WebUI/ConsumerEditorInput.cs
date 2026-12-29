namespace Pigeon.Messaging.ControlPanel.WebUI;

/// <summary>
/// Contains a validated test payload with its message headers and metadata.
/// </summary>
public sealed record ConsumerEditorInput(
    string PayloadJson,
    IReadOnlyDictionary<string, string> Headers,
    IReadOnlyDictionary<string, string> Metadata);
