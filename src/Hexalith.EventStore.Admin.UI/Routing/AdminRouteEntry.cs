using Hexalith.EventStore.Admin.Abstractions.Models.Common;

namespace Hexalith.EventStore.Admin.UI.Routing;

/// <summary>
/// Declares a single route owned by <c>Hexalith.EventStore.Admin.UI</c>.
/// </summary>
/// <param name="Template">The compiled Blazor <c>@page</c> route template.</param>
/// <param name="TabId">The owning <see cref="AdminDashboardTab.Id"/>.</param>
/// <param name="Label">The human-readable navigation and breadcrumb label for the route.</param>
/// <param name="PageType">The single owning Razor page component type.</param>
/// <param name="Kind">The classification of the route entry.</param>
/// <param name="MinimumRole">The minimum <see cref="AdminRole"/> required to view the route.</param>
/// <param name="RedirectTarget">The canonical target route for compatibility redirects, or <see langword="null"/>.</param>
/// <param name="IsParameterized">Whether <paramref name="Template"/> contains route parameters.</param>
/// <param name="OwnsPageHeading">Whether the owning Razor page renders its own route-level <c>&lt;h1&gt;</c>.</param>
public sealed record AdminRouteEntry(
    string Template,
    string TabId,
    string Label,
    Type PageType,
    AdminRouteKind Kind,
    AdminRole MinimumRole = AdminRole.ReadOnly,
    string? RedirectTarget = null,
    bool IsParameterized = false,
    bool OwnsPageHeading = true);
