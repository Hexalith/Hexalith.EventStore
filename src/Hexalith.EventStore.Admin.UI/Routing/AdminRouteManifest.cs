using System.Reflection;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.UI.Components.Shared;
using Hexalith.EventStore.Admin.UI.Pages;

using Microsoft.AspNetCore.Components;

namespace Hexalith.EventStore.Admin.UI.Routing;

/// <summary>
/// Machine-validated single source of truth for all Event Store Admin dashboard tabs,
/// canonical routes, Story 7.4 legacy deferred aliases, compatibility redirects,
/// breadcrumb labels, and <c>/types</c> inner-tab policy.
/// </summary>
public static class AdminRouteManifest {
    /// <summary>Overview tab identifier.</summary>
    public const string OverviewTabId = "overview";

    /// <summary>Commands tab identifier.</summary>
    public const string CommandsTabId = "commands";

    /// <summary>Streams &amp; Events tab identifier.</summary>
    public const string StreamsTabId = "streams";

    /// <summary>Projections tab identifier.</summary>
    public const string ProjectionsTabId = "projections";

    /// <summary>Tenants &amp; Access tab identifier.</summary>
    public const string TenantsTabId = "tenants";

    /// <summary>Topology tab identifier.</summary>
    public const string TopologyTabId = "topology";

    /// <summary>Storage &amp; Snapshots tab identifier.</summary>
    public const string StorageTabId = "storage";

    /// <summary>Recovery tab identifier.</summary>
    public const string RecoveryTabId = "recovery";

    /// <summary>Deferred &amp; Backlog tab identifier.</summary>
    public const string DeferredTabId = "deferred";

    /// <summary>Settings tab identifier.</summary>
    public const string SettingsTabId = "settings";

    /// <summary>The default inner tab on <c>/types</c> when omitted or unrecognized.</summary>
    public const string DefaultTypeCatalogTab = "events";

    /// <summary>The ordered set of permitted inner <c>tab</c> query values on <c>/types</c>.</summary>
    public static IReadOnlyList<string> PermittedTypeCatalogTabs { get; } =
    [
        "events",
        "commands",
        "aggregates",
    ];

    /// <summary>The ten canonical Event Store Admin dashboard tabs in exact approved display order.</summary>
    public static IReadOnlyList<AdminDashboardTab> Tabs { get; } =
    [
        new(OverviewTabId, "Overview", "/", 0),
        new(CommandsTabId, "Commands", "/commands", 1),
        new(StreamsTabId, "Streams & Events", "/streams", 2),
        new(ProjectionsTabId, "Projections", "/projections", 3),
        new(TenantsTabId, "Tenants & Access", "/tenants", 4),
        new(TopologyTabId, "Topology", "/dapr", 5),
        new(StorageTabId, "Storage & Snapshots", "/storage", 6),
        new(RecoveryTabId, "Recovery", "/recovery", 7),
        new(DeferredTabId, "Deferred & Backlog", "/deferred", 8),
        new(SettingsTabId, "Settings", "/settings", 9),
    ];

    /// <summary>
    /// All declared routes in <c>Hexalith.EventStore.Admin.UI</c>: the 22 Story 7.14 canonical routes,
    /// <c>/deferred</c> as Tab 9 root, all 7 Story 7.4 legacy deferred aliases, and non-looping
    /// <c>/event-store-admin</c> compatibility redirects.
    /// </summary>
    public static IReadOnlyList<AdminRouteEntry> Routes { get; } =
    [
        // Tab 1: Overview
        new("/", OverviewTabId, "Overview", typeof(Pages.Index), AdminRouteKind.CanonicalRoot, OwnsPageHeading: false),

        // Tab 2: Commands
        new("/commands", CommandsTabId, "Commands", typeof(Commands), AdminRouteKind.CanonicalRoot),

        // Tab 3: Streams & Events
        new("/streams", StreamsTabId, "Streams", typeof(Streams), AdminRouteKind.CanonicalRoot),
        new("/streams/{TenantId}/{Domain}/{AggregateId}", StreamsTabId, "Stream Detail", typeof(StreamDetail), AdminRouteKind.CanonicalChild, IsParameterized: true),
        new("/events", StreamsTabId, "Events", typeof(Events), AdminRouteKind.CanonicalChild),
        new("/types", StreamsTabId, "Type Catalog", typeof(TypeCatalog), AdminRouteKind.CanonicalChild),

        // Tab 4: Projections
        new("/projections", ProjectionsTabId, "Projections", typeof(Projections), AdminRouteKind.CanonicalRoot),

        // Tab 5: Tenants & Access
        new("/tenants", TenantsTabId, "Tenants", typeof(Tenants), AdminRouteKind.CanonicalRoot),

        // Tab 6: Topology
        new("/dapr", TopologyTabId, "DAPR", typeof(DaprComponents), AdminRouteKind.CanonicalRoot),
        new("/dapr/actors", TopologyTabId, "Actors", typeof(DaprActors), AdminRouteKind.CanonicalChild),
        new("/dapr/pubsub", TopologyTabId, "Pub/Sub", typeof(DaprPubSub), AdminRouteKind.CanonicalChild),
        new("/dapr/resiliency", TopologyTabId, "Resiliency", typeof(DaprResiliency), AdminRouteKind.CanonicalChild),
        new("/dapr/health-history", TopologyTabId, "Health History", typeof(DaprHealthHistory), AdminRouteKind.CanonicalChild),
        new("/services", TopologyTabId, "Services", typeof(Pages.Services), AdminRouteKind.CanonicalChild),

        // Tab 7: Storage & Snapshots
        new("/storage", StorageTabId, "Storage", typeof(Storage), AdminRouteKind.CanonicalRoot),
        new("/snapshots", StorageTabId, "Snapshots", typeof(Snapshots), AdminRouteKind.CanonicalChild),

        // Tab 8: Recovery
        new("/recovery", RecoveryTabId, "Health", typeof(Health), AdminRouteKind.CanonicalRoot),
        new("/health/dead-letters", RecoveryTabId, "Dead Letters", typeof(DeadLetters), AdminRouteKind.CanonicalChild),
        new("/consistency", RecoveryTabId, "Consistency", typeof(Consistency), AdminRouteKind.CanonicalChild),

        // Tab 9: Deferred & Backlog (Story 7.4 root + sub-views + 7 legacy deferred aliases)
        new("/deferred", DeferredTabId, "Deferred & Backlog", typeof(Deferred), AdminRouteKind.CanonicalRoot),
        new("/backups", DeferredTabId, "Backups", typeof(Backups), AdminRouteKind.CanonicalChild),
        new("/compaction", DeferredTabId, "Compaction", typeof(Compaction), AdminRouteKind.CanonicalChild),
        new("/backups/restore", DeferredTabId, "Deferred & Backlog", typeof(Deferred), AdminRouteKind.LegacyDeferredAlias, MinimumRole: AdminRole.Admin),
        new("/backups/import", DeferredTabId, "Deferred & Backlog", typeof(Deferred), AdminRouteKind.LegacyDeferredAlias, MinimumRole: AdminRole.Admin),
        new("/restore", DeferredTabId, "Deferred & Backlog", typeof(Deferred), AdminRouteKind.LegacyDeferredAlias, MinimumRole: AdminRole.Admin),
        new("/import", DeferredTabId, "Deferred & Backlog", typeof(Deferred), AdminRouteKind.LegacyDeferredAlias, MinimumRole: AdminRole.Admin),
        new("/backups/create", DeferredTabId, "Deferred & Backlog", typeof(Deferred), AdminRouteKind.LegacyDeferredAlias, MinimumRole: AdminRole.Admin),
        new("/backups/validate", DeferredTabId, "Deferred & Backlog", typeof(Deferred), AdminRouteKind.LegacyDeferredAlias, MinimumRole: AdminRole.Admin),
        new("/compaction/trigger", DeferredTabId, "Deferred & Backlog", typeof(Deferred), AdminRouteKind.LegacyDeferredAlias, MinimumRole: AdminRole.Operator),

        // Tab 10: Settings
        new("/settings", SettingsTabId, "Settings", typeof(Settings), AdminRouteKind.CanonicalRoot, MinimumRole: AdminRole.Admin),

        // Non-looping module-prefixed compatibility redirects
        new("/event-store-admin", OverviewTabId, "Event Store Admin", typeof(ModuleRouteRedirect), AdminRouteKind.CompatibilityRedirect, RedirectTarget: "/"),
        new("/event-store-admin/overview", OverviewTabId, "Overview", typeof(ModuleRouteRedirect), AdminRouteKind.CompatibilityRedirect, RedirectTarget: "/"),
        new("/event-store-admin/{Tab}", OverviewTabId, "Event Store Admin", typeof(ModuleRouteRedirect), AdminRouteKind.CompatibilityRedirect, RedirectTarget: "/", IsParameterized: true),

        // Explicit fail-closed 404 recovery route (outside the 10 dashboard tabs)
        new("/not-found", string.Empty, "Page not found", typeof(RouteNotFoundState), AdminRouteKind.NotFoundFallback),
    ];

    /// <summary>
    /// Semantic segment labels used by <c>Breadcrumb.razor</c>, aligned to all canonical routes including <c>/dapr/*</c>.
    /// </summary>
    public static IReadOnlyDictionary<string, string> SegmentLabels { get; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            ["streams"] = "Streams",
            ["recovery"] = "Health",
            ["health"] = "Health",
            ["projections"] = "Projections",
            ["types"] = "Type Catalog",
            ["commands"] = "Commands",
            ["events"] = "Events",
            ["dapr"] = "DAPR",
            ["actors"] = "Actors",
            ["pubsub"] = "Pub/Sub",
            ["resiliency"] = "Resiliency",
            ["health-history"] = "Health History",
            ["services"] = "Services",
            ["tenants"] = "Tenants",
            ["storage"] = "Storage",
            ["snapshots"] = "Snapshots",
            ["compaction"] = "Compaction",
            ["backups"] = "Backups",
            ["deferred"] = "Deferred & Backlog",
            ["settings"] = "Settings",
            ["dead-letters"] = "Dead Letters",
            ["consistency"] = "Consistency",
        };

    private static readonly Dictionary<string, AdminDashboardTab> TabsById =
        Tabs.ToDictionary(static tab => tab.Id, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, AdminRouteEntry> ExactRoutesByPath =
        Routes.Where(static route => !route.IsParameterized)
            .ToDictionary(static route => NormalizePath(route.Template), StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> ModuleCompatibilityTargets =
        new(StringComparer.OrdinalIgnoreCase) {
            [OverviewTabId] = "/",
            [CommandsTabId] = "/commands",
            [StreamsTabId] = "/streams",
            ["events"] = "/events",
            ["types"] = "/types",
            [ProjectionsTabId] = "/projections",
            [TenantsTabId] = "/tenants",
            [TopologyTabId] = "/dapr",
            ["dapr"] = "/dapr",
            ["services"] = "/services",
            [StorageTabId] = "/storage",
            ["snapshots"] = "/snapshots",
            [RecoveryTabId] = "/recovery",
            ["health"] = "/recovery",
            ["consistency"] = "/consistency",
            [DeferredTabId] = "/deferred",
            ["backups"] = "/backups",
            ["compaction"] = "/compaction",
            [SettingsTabId] = "/settings",
        };

    /// <summary>
    /// Normalizes an absolute or relative URI to its lowercase path without query, fragment, or trailing slash.
    /// </summary>
    /// <param name="uriOrPath">The raw URI or path.</param>
    /// <returns>The normalized path beginning with <c>/</c>.</returns>
    public static string NormalizePath(string? uriOrPath) {
        if (string.IsNullOrWhiteSpace(uriOrPath)) {
            return "/";
        }

        string candidate = uriOrPath.Trim();
        if (candidate.Contains("://", StringComparison.Ordinal)
            && Uri.TryCreate(candidate, UriKind.Absolute, out Uri? absolute)) {
            candidate = absolute.AbsolutePath;
        }
        else {
            int cut = candidate.IndexOfAny(['?', '#']);
            if (cut >= 0) {
                candidate = candidate[..cut];
            }
        }

        if (candidate.Length == 0 || candidate[0] != '/') {
            candidate = "/" + candidate;
        }

        while (candidate.Length > 1 && candidate[^1] == '/') {
            candidate = candidate[..^1];
        }

        return candidate;
    }

    /// <summary>
    /// Resolves the canonical route entry matching a URL or path.
    /// Returns <see langword="false"/> for unknown routes so the shell fails closed without false selection.
    /// </summary>
    /// <param name="uriOrPath">The current router URI or relative path.</param>
    /// <param name="entry">Receives the matching route entry when found.</param>
    /// <returns><see langword="true"/> when a declared route matched; otherwise <see langword="false"/>.</returns>
    public static bool TryResolveRoute(string? uriOrPath, out AdminRouteEntry? entry) {
        string path = NormalizePath(uriOrPath);
        if (ExactRoutesByPath.TryGetValue(path, out entry)) {
            return true;
        }

        string[] segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 4
            && string.Equals(segments[0], "streams", StringComparison.OrdinalIgnoreCase)) {
            if (TryValidateStreamSegments(segments, out _)) {
                entry = Routes.First(static r => r.PageType == typeof(StreamDetail));
                return true;
            }

            entry = null;
            return false;
        }

        if (segments.Length == 2
            && string.Equals(segments[0], EventStoreAdminDomainRegistration.ModuleId, StringComparison.OrdinalIgnoreCase)
            && TryResolveModuleCompatibilityRedirect(segments[1], out string target)
            && ExactRoutesByPath.TryGetValue(target, out entry)) {
            return true;
        }

        entry = null;
        return false;
    }

    /// <summary>
    /// Extracts the canonical tenant identifier when <paramref name="uriOrPath"/> is a valid
    /// <c>/streams/{tenant}/{domain}/{aggregate}</c> route.
    /// </summary>
    /// <param name="uriOrPath">The current router URI or relative path.</param>
    /// <param name="canonicalTenantId">Receives the canonical tenant identifier when valid.</param>
    /// <returns><see langword="true"/> when the path is a valid stream detail route; otherwise <see langword="false"/>.</returns>
    public static bool TryExtractStreamTenant(string? uriOrPath, out string canonicalTenantId) {
        string path = NormalizePath(uriOrPath);
        string[] segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 4
            && string.Equals(segments[0], "streams", StringComparison.OrdinalIgnoreCase)
            && TryValidateStreamSegments(segments, out AdminRouteParameterValidationResult validation)) {
            canonicalTenantId = validation.CanonicalTenantId;
            return true;
        }

        canonicalTenantId = string.Empty;
        return false;
    }

    private static bool TryValidateStreamSegments(
        string[] segments,
        out AdminRouteParameterValidationResult validation) {
        string tenant = Uri.UnescapeDataString(segments[1]);
        string domain = Uri.UnescapeDataString(segments[2]);
        string aggregateId = Uri.UnescapeDataString(segments[3]);
        validation = AdminRouteParameterGuard.ValidateStreamRoute(tenant, domain, aggregateId);
        return validation.IsValid;
    }

    /// <summary>
    /// Resolves the active <see cref="AdminDashboardTab"/> for a URL or path.
    /// Returns <see langword="false"/> for unknown, invalid, or fallback routes so no tab is falsely selected.
    /// </summary>
    /// <param name="uriOrPath">The current router URI or relative path.</param>
    /// <param name="tab">Receives the owning dashboard tab when matched.</param>
    /// <returns><see langword="true"/> when the path belongs to a canonical tab; otherwise <see langword="false"/>.</returns>
    public static bool TryResolveTabForPath(string? uriOrPath, out AdminDashboardTab? tab) {
        if (TryResolveRoute(uriOrPath, out AdminRouteEntry? entry)
            && entry is not null
            && entry.Kind != AdminRouteKind.NotFoundFallback
            && !string.IsNullOrEmpty(entry.TabId)
            && TabsById.TryGetValue(entry.TabId, out tab)) {
            return true;
        }

        tab = null;
        return false;
    }

    /// <summary>
    /// Resolves the canonical root URL for a dashboard tab identifier.
    /// </summary>
    /// <param name="tabId">The selected tab identifier.</param>
    /// <param name="rootRoute">Receives the canonical root URL when recognized.</param>
    /// <returns><see langword="true"/> when the tab identifier is known; otherwise <see langword="false"/>.</returns>
    public static bool TryResolveTabRootRoute(string? tabId, out string rootRoute) {
        if (!string.IsNullOrWhiteSpace(tabId) && TabsById.TryGetValue(tabId, out AdminDashboardTab? tab)) {
            rootRoute = tab.RootRoute;
            return true;
        }

        rootRoute = string.Empty;
        return false;
    }

    /// <summary>
    /// Returns the non-parameterized canonical views owned by the specified tab for in-tab navigation.
    /// </summary>
    /// <param name="tabId">The tab identifier.</param>
    /// <returns>The ordered canonical root and child routes for that tab.</returns>
    public static IReadOnlyList<AdminRouteEntry> GetSubViewsForTab(string tabId)
        => Routes
            .Where(route =>
                string.Equals(route.TabId, tabId, StringComparison.OrdinalIgnoreCase)
                && route.Kind is AdminRouteKind.CanonicalRoot or AdminRouteKind.CanonicalChild
                && !route.IsParameterized)
            .ToArray();

    /// <summary>
    /// Resolves a compatibility redirect for <c>/event-store-admin</c> or <c>/event-store-admin/{tab}</c>.
    /// Unknown or malformed tab segments fail closed (<see langword="false"/>).
    /// </summary>
    /// <param name="tabSegment">The optional tab segment after <c>/event-store-admin/</c>.</param>
    /// <param name="canonicalRoute">Receives the canonical flat destination when valid.</param>
    /// <returns><see langword="true"/> when a canonical target exists; otherwise <see langword="false"/>.</returns>
    public static bool TryResolveModuleCompatibilityRedirect(string? tabSegment, out string canonicalRoute) {
        if (string.IsNullOrWhiteSpace(tabSegment)) {
            canonicalRoute = "/";
            return true;
        }

        if (ModuleCompatibilityTargets.TryGetValue(tabSegment, out string? target)) {
            canonicalRoute = target;
            return true;
        }

        canonicalRoute = string.Empty;
        return false;
    }

    /// <summary>
    /// Evaluates the <c>/types</c> inner <c>tab</c> query parameter policy.
    /// Permitted values (<c>events</c>, <c>commands</c>, <c>aggregates</c>) select the matching tab;
    /// omission selects the catalog default (<c>events</c>); any unrecognized value falls back to
    /// <c>events</c> with <see cref="TypeCatalogTabResolution.WasUnknownFallback"/> set so the page
    /// displays a bounded support-safe notice without echoing raw input.
    /// </summary>
    /// <param name="rawTab">The raw <c>tab</c> query value, if present.</param>
    /// <returns>The normalized tab resolution.</returns>
    public static TypeCatalogTabResolution ResolveTypeCatalogTab(string? rawTab) {
        if (string.IsNullOrEmpty(rawTab)) {
            return new TypeCatalogTabResolution(DefaultTypeCatalogTab, IsExplicitValid: false, WasUnknownFallback: false);
        }

        foreach (string permitted in PermittedTypeCatalogTabs) {
            if (string.Equals(rawTab, permitted, StringComparison.Ordinal)) {
                return new TypeCatalogTabResolution(permitted, IsExplicitValid: true, WasUnknownFallback: false);
            }
        }

        return new TypeCatalogTabResolution(DefaultTypeCatalogTab, IsExplicitValid: false, WasUnknownFallback: true);
    }

    /// <summary>
    /// Validates the compiled Blazor <c>@page</c> routes in <paramref name="uiAssembly"/> against
    /// <see cref="AdminRouteManifest"/>, checking for duplicates, missing declarations, orphaned tabs,
    /// redirect loops, and Story 7.4 legacy deferred route alignment.
    /// </summary>
    /// <param name="uiAssembly">The <c>Hexalith.EventStore.Admin.UI</c> assembly.</param>
    /// <returns>A list of violation descriptions; empty when the manifest is completely valid.</returns>
    public static IReadOnlyList<string> ValidateAgainstAssembly(Assembly uiAssembly) {
        ArgumentNullException.ThrowIfNull(uiAssembly);
        List<string> errors = [];

        if (Tabs.Count != 10) {
            errors.Add($"Expected 10 canonical tabs, found {Tabs.Count}.");
        }

        HashSet<string> tabIds = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < Tabs.Count; i++) {
            AdminDashboardTab tab = Tabs[i];
            if (tab.Order != i) {
                errors.Add($"Tab '{tab.Id}' expected order {i}, found {tab.Order}.");
            }

            if (!tabIds.Add(tab.Id)) {
                errors.Add($"Duplicate tab id '{tab.Id}'.");
            }

            bool hasRoot = Routes.Any(r =>
                r.Kind == AdminRouteKind.CanonicalRoot
                && string.Equals(r.TabId, tab.Id, StringComparison.OrdinalIgnoreCase)
                && string.Equals(NormalizePath(r.Template), NormalizePath(tab.RootRoute), StringComparison.OrdinalIgnoreCase));
            if (!hasRoot) {
                errors.Add($"Tab '{tab.Id}' root route '{tab.RootRoute}' has no matching CanonicalRoot entry.");
            }
        }

        HashSet<string> seenTemplates = new(StringComparer.OrdinalIgnoreCase);
        foreach (AdminRouteEntry route in Routes) {
            string normalized = NormalizePath(route.Template);
            if (!seenTemplates.Add(normalized)) {
                errors.Add($"Duplicate manifest route template '{route.Template}'.");
            }

            if (route.Kind != AdminRouteKind.NotFoundFallback && !tabIds.Contains(route.TabId)) {
                errors.Add($"Route '{route.Template}' references unknown tab '{route.TabId}'.");
            }

            if (route.Kind == AdminRouteKind.CompatibilityRedirect) {
                if (string.IsNullOrWhiteSpace(route.RedirectTarget)) {
                    errors.Add($"Compatibility redirect '{route.Template}' is missing RedirectTarget.");
                }
                else {
                    string target = NormalizePath(route.RedirectTarget);
                    if (string.Equals(target, normalized, StringComparison.OrdinalIgnoreCase)) {
                        errors.Add($"Compatibility redirect '{route.Template}' loops to itself.");
                    }

                    bool targetIsRedirect = Routes.Any(r =>
                        r.Kind == AdminRouteKind.CompatibilityRedirect
                        && string.Equals(NormalizePath(r.Template), target, StringComparison.OrdinalIgnoreCase));
                    if (targetIsRedirect) {
                        errors.Add($"Compatibility redirect '{route.Template}' targets another redirect '{target}'.");
                    }

                    bool targetIsCanonical = Routes.Any(r =>
                        r.Kind is AdminRouteKind.CanonicalRoot or AdminRouteKind.CanonicalChild
                        && string.Equals(NormalizePath(r.Template), target, StringComparison.OrdinalIgnoreCase));
                    if (!targetIsCanonical) {
                        errors.Add($"Compatibility redirect '{route.Template}' targets non-canonical route '{target}'.");
                    }
                }
            }
        }

        foreach (string legacyDeferred in DeferredCapabilityCatalog.LegacyDeferredRoutes) {
            bool declared = Routes.Any(r =>
                r.Kind == AdminRouteKind.LegacyDeferredAlias
                && string.Equals(NormalizePath(r.Template), NormalizePath(legacyDeferred), StringComparison.OrdinalIgnoreCase)
                && r.PageType == typeof(Deferred));
            if (!declared) {
                errors.Add($"Story 7.4 legacy deferred route '{legacyDeferred}' is missing from AdminRouteManifest.");
            }
        }

        Dictionary<string, List<Type>> compiledRoutes = new(StringComparer.OrdinalIgnoreCase);
        foreach (Type type in uiAssembly.GetTypes().Where(static t => typeof(IComponent).IsAssignableFrom(t))) {
            foreach (RouteAttribute attr in type.GetCustomAttributes<RouteAttribute>(inherit: false)) {
                string normalized = NormalizePath(attr.Template);
                if (!compiledRoutes.TryGetValue(normalized, out List<Type>? owners)) {
                    owners = [];
                    compiledRoutes[normalized] = owners;
                }

                owners.Add(type);
            }
        }

        foreach ((string template, List<Type> owners) in compiledRoutes) {
            if (owners.Count > 1) {
                errors.Add($"Compiled route '{template}' has multiple page owners: {string.Join(", ", owners.Select(o => o.Name))}.");
            }

            AdminRouteEntry? manifestEntry = Routes.FirstOrDefault(r =>
                string.Equals(NormalizePath(r.Template), template, StringComparison.OrdinalIgnoreCase));
            if (manifestEntry is null) {
                errors.Add($"Compiled route '{template}' ({owners[0].Name}) is not declared in AdminRouteManifest.");
            }
            else if (manifestEntry.PageType != owners[0]) {
                errors.Add($"Compiled route '{template}' is owned by '{owners[0].Name}', expected '{manifestEntry.PageType.Name}'.");
            }
        }

        foreach (AdminRouteEntry route in Routes) {
            string normalized = NormalizePath(route.Template);
            if (!compiledRoutes.ContainsKey(normalized)) {
                errors.Add($"Manifest route '{route.Template}' ({route.PageType.Name}) has no compiled @page attribute.");
            }
        }

        return errors;
    }
}
