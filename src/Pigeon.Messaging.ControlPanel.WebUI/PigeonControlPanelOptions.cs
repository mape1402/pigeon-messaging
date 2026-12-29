namespace Pigeon.Messaging.ControlPanel.WebUI;

/// <summary>
/// Configures execution safeguards for the Pigeon consumer control panel.
/// </summary>
public sealed class PigeonControlPanelOptions
{
    /// <summary>
    /// Gets or sets whether test publishing and simulation are enabled in Production.
    /// </summary>
    public bool AllowProductionExecution { get; set; }
}
