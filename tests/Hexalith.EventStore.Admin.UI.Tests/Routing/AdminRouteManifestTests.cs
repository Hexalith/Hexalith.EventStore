using Bunit;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.UI.Components;
using Hexalith.EventStore.Admin.UI.Pages;
using Hexalith.EventStore.Admin.UI.Routing;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Hexalith.EventStore.Admin.UI.Tests.Routing;

/// <summary>
/// Machine-validates <see cref="AdminRouteManifest"/> against compiled Blazor routes,
/// Story 7.4 deferred invariants, compatibility redirects, and command palette alignment.
/// </summary>
public class AdminRouteManifestTests : AdminUITestContext {
    [Fact]
    public void AdminRouteManifest_ValidatesCleanlyAgainstCompiledAdminUiAssembly() {
        IReadOnlyList<string> violations = AdminRouteManifest.ValidateAgainstAssembly(typeof(Hexalith.EventStore.Admin.UI.Pages.Index).Assembly);
        violations.ShouldBeEmpty($"Route manifest violations: {string.Join("; ", violations)}");
    }

    [Fact]
    public void AdminRouteManifest_DeclaresTenCanonicalTabsInExactOrder() {
        AdminRouteManifest.Tabs.Select(static t => (t.Id, t.Label, t.RootRoute, t.Order)).ShouldBe([
            ("overview", "Overview", "/", 0),
            ("commands", "Commands", "/commands", 1),
            ("streams", "Streams & Events", "/streams", 2),
            ("projections", "Projections", "/projections", 3),
            ("tenants", "Tenants & Access", "/tenants", 4),
            ("topology", "Topology", "/dapr", 5),
            ("storage", "Storage & Snapshots", "/storage", 6),
            ("recovery", "Recovery", "/recovery", 7),
            ("deferred", "Deferred & Backlog", "/deferred", 8),
            ("settings", "Settings", "/settings", 9),
        ]);
    }

    [Theory]
    [InlineData("/", "overview", typeof(Hexalith.EventStore.Admin.UI.Pages.Index))]
    [InlineData("/commands", "commands", typeof(Commands))]
    [InlineData("/streams", "streams", typeof(Streams))]
    [InlineData("/streams/acme/orders/order-1", "streams", typeof(StreamDetail))]
    [InlineData("/events", "streams", typeof(Events))]
    [InlineData("/types", "streams", typeof(TypeCatalog))]
    [InlineData("/projections", "projections", typeof(Projections))]
    [InlineData("/tenants", "tenants", typeof(Tenants))]
    [InlineData("/dapr", "topology", typeof(DaprComponents))]
    [InlineData("/dapr/actors", "topology", typeof(DaprActors))]
    [InlineData("/dapr/pubsub", "topology", typeof(DaprPubSub))]
    [InlineData("/dapr/resiliency", "topology", typeof(DaprResiliency))]
    [InlineData("/dapr/health-history", "topology", typeof(DaprHealthHistory))]
    [InlineData("/services", "topology", typeof(Hexalith.EventStore.Admin.UI.Pages.Services))]
    [InlineData("/storage", "storage", typeof(Storage))]
    [InlineData("/snapshots", "storage", typeof(Snapshots))]
    [InlineData("/recovery", "recovery", typeof(Health))]
    [InlineData("/health/dead-letters", "recovery", typeof(DeadLetters))]
    [InlineData("/consistency", "recovery", typeof(Consistency))]
    [InlineData("/deferred", "deferred", typeof(Deferred))]
    [InlineData("/backups", "deferred", typeof(Backups))]
    [InlineData("/compaction", "deferred", typeof(Compaction))]
    [InlineData("/settings", "settings", typeof(Settings))]
    public void AdminRouteManifest_MapsEveryCanonicalRouteToExactTabAndSingleOwnerPage(
        string path,
        string expectedTabId,
        Type expectedPageType) {
        AdminRouteManifest.TryResolveRoute(path, out AdminRouteEntry? entry).ShouldBeTrue();
        entry.ShouldNotBeNull();
        entry.TabId.ShouldBe(expectedTabId);
        entry.PageType.ShouldBe(expectedPageType);

        AdminRouteManifest.TryResolveTabForPath(path, out AdminDashboardTab? tab).ShouldBeTrue();
        tab.ShouldNotBeNull();
        tab.Id.ShouldBe(expectedTabId);
    }

    [Fact]
    public void AdminRouteManifest_MapsAllStory74LegacyDeferredAliasesToDeferredTab() {
        DeferredCapabilityCatalog.LegacyDeferredRoutes.Count.ShouldBe(7);

        foreach (string legacyRoute in DeferredCapabilityCatalog.LegacyDeferredRoutes) {
            AdminRouteManifest.TryResolveRoute(legacyRoute, out AdminRouteEntry? entry).ShouldBeTrue();
            entry.ShouldNotBeNull();
            entry.TabId.ShouldBe(AdminRouteManifest.DeferredTabId);
            entry.PageType.ShouldBe(typeof(Deferred));
            entry.Kind.ShouldBe(AdminRouteKind.LegacyDeferredAlias);
        }
    }

    [Theory]
    [InlineData(null, "/")]
    [InlineData("overview", "/")]
    [InlineData("commands", "/commands")]
    [InlineData("streams", "/streams")]
    [InlineData("projections", "/projections")]
    [InlineData("tenants", "/tenants")]
    [InlineData("topology", "/dapr")]
    [InlineData("dapr", "/dapr")]
    [InlineData("storage", "/storage")]
    [InlineData("recovery", "/recovery")]
    [InlineData("health", "/recovery")]
    [InlineData("deferred", "/deferred")]
    [InlineData("settings", "/settings")]
    public void ModuleRouteRedirect_RedirectsValidModuleRoutesToCanonicalFlatUrlWithoutLoop(
        string? tabSegment,
        string expectedCanonicalTarget) {
        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();
        string initial = string.IsNullOrEmpty(tabSegment)
            ? "/event-store-admin"
            : $"/event-store-admin/{tabSegment}";
        navigation.NavigateTo(initial);

        _ = Render<ModuleRouteRedirect>(parameters => parameters.Add(p => p.Tab, tabSegment));

        AdminRouteManifest.NormalizePath(navigation.Uri).ShouldBe(expectedCanonicalTarget);
    }

    [Fact]
    public void ModuleRouteRedirect_UnknownTabFailsClosedWithoutEchoingRawValue() {
        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/event-store-admin/secret-bogus-tab");

        IRenderedComponent<ModuleRouteRedirect> cut = Render<ModuleRouteRedirect>(
            parameters => parameters.Add(p => p.Tab, "secret-bogus-tab"));

        _ = cut.Find("[data-testid='admin-route-not-found']").ShouldNotBeNull();
        cut.Markup.ShouldNotContain("secret-bogus-tab");
        AdminRouteManifest.NormalizePath(navigation.Uri).ShouldBe("/event-store-admin/secret-bogus-tab");
    }

    [Fact]
    public void CommandPaletteCatalog_EveryEntryResolvesInAdminRouteManifest_AndExcludesDeferredHiddenCommands() {
        CommandPaletteCatalog.AllItems.ShouldNotBeEmpty();

        foreach (CommandPaletteItem item in CommandPaletteCatalog.AllItems) {
            AdminRouteManifest.TryResolveRoute(item.Href, out AdminRouteEntry? entry)
                .ShouldBeTrue($"Command palette item '{item.Label}' href '{item.Href}' is not in AdminRouteManifest.");
            entry.ShouldNotBeNull();
            DeferredCapabilityCatalog.IsLegacyDeferredRoute(AdminRouteManifest.NormalizePath(item.Href))
                .ShouldBeFalse($"Command palette item '{item.Label}' must not expose legacy deferred route '{item.Href}'.");
        }

        CommandPaletteCatalog.AllItems.Select(static i => i.Href).ShouldContain("/dapr");
        CommandPaletteCatalog.AllItems.Select(static i => i.Href).ShouldContain("/dapr/actors");
        CommandPaletteCatalog.AllItems.Select(static i => i.Href).ShouldContain("/dapr/pubsub");
        CommandPaletteCatalog.AllItems.Select(static i => i.Href).ShouldContain("/dapr/resiliency");
        CommandPaletteCatalog.AllItems.Select(static i => i.Href).ShouldContain("/dapr/health-history");
    }
}
