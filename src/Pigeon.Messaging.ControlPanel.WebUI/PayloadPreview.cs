namespace Pigeon.Messaging.ControlPanel.WebUI;

/// <summary>
/// Contains the JSON schema and sample for a consumer payload type.
/// </summary>
public sealed record PayloadPreview(string SchemaJson, string SampleJson, string Error);
