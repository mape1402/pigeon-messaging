using Zoorce.Web.UI.Abstractions.Navigation;

namespace Pigeon.Messaging.ControlPanel.WebUI;

/// <summary>
/// Provides a default sidebar entry when the host has no navigation provider.
/// </summary>
public sealed class PigeonNavigationProvider : INavigationProvider
{
    /// <inheritdoc />
    public IReadOnlyList<NavigationItem> GetItems() =>
    [
        new("Pigeon consumers", "/pigeon/consumers", "◈", MatchMode: NavigationMatchMode.Exact)
    ];
}
