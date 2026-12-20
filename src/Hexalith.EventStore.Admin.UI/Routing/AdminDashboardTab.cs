namespace Hexalith.EventStore.Admin.UI.Routing;

/// <summary>
/// Describes one of the ten canonical Event Store Admin dashboard tabs rendered by <c>FcPageTabs</c>.
/// </summary>
/// <param name="Id">The stable lowercase tab identifier.</param>
/// <param name="Label">The visible localized tab label.</param>
/// <param name="RootRoute">The canonical root route activated when selecting the tab.</param>
/// <param name="Order">The zero-based display order of the tab.</param>
public sealed record AdminDashboardTab(
    string Id,
    string Label,
    string RootRoute,
    int Order);
