using System.Security.Claims;

using Bunit;

using Hexalith.EventStore.Admin.UI.Components.Shared;
using Hexalith.EventStore.Admin.UI.Routing;
using Hexalith.FrontComposer.Shell.Components.Layout;
using Hexalith.FrontComposer.Shell.Services;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using NSubstitute;

namespace Hexalith.EventStore.Admin.UI.Tests.Layout;

/// <summary>
/// Verifies single-module selection, router-driven 10-tab synchronization, browser-history parity,
/// sub-view navigation, and fail-closed shell fallback across all Event Store Admin routes.
/// </summary>
public class FrontComposerShellNavigationTests : AdminUITestContext {
    [Theory]
    [InlineData("/", AdminRouteManifest.OverviewTabId)]
    [InlineData("/commands", AdminRouteManifest.CommandsTabId)]
    [InlineData("/streams", AdminRouteManifest.StreamsTabId)]
    [InlineData("/streams/acme/orders/order-1", AdminRouteManifest.StreamsTabId)]
    [InlineData("/events", AdminRouteManifest.StreamsTabId)]
    [InlineData("/types", AdminRouteManifest.StreamsTabId)]
    [InlineData("/types?tab=aggregates", AdminRouteManifest.StreamsTabId)]
    [InlineData("/projections", AdminRouteManifest.ProjectionsTabId)]
    [InlineData("/tenants", AdminRouteManifest.TenantsTabId)]
    [InlineData("/dapr", AdminRouteManifest.TopologyTabId)]
    [InlineData("/dapr/actors", AdminRouteManifest.TopologyTabId)]
    [InlineData("/dapr/pubsub", AdminRouteManifest.TopologyTabId)]
    [InlineData("/dapr/resiliency", AdminRouteManifest.TopologyTabId)]
    [InlineData("/dapr/health-history", AdminRouteManifest.TopologyTabId)]
    [InlineData("/services", AdminRouteManifest.TopologyTabId)]
    [InlineData("/storage", AdminRouteManifest.StorageTabId)]
    [InlineData("/snapshots", AdminRouteManifest.StorageTabId)]
    [InlineData("/recovery", AdminRouteManifest.RecoveryTabId)]
    [InlineData("/health/dead-letters", AdminRouteManifest.RecoveryTabId)]
    [InlineData("/consistency", AdminRouteManifest.RecoveryTabId)]
    [InlineData("/deferred", AdminRouteManifest.DeferredTabId)]
    [InlineData("/backups", AdminRouteManifest.DeferredTabId)]
    [InlineData("/compaction", AdminRouteManifest.DeferredTabId)]
    [InlineData("/backups/restore", AdminRouteManifest.DeferredTabId)]
    [InlineData("/settings", AdminRouteManifest.SettingsTabId)]
    public void Shell_KeepsSingleEventStoreAdminModuleSelected_AndSyncsActiveTabToRouter(
        string route,
        string expectedTabId) {
        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(route);

        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Route Body")));

        AngleSharp.Dom.IElement tile = cut.Find("[data-testid='fc-nav-context-event-store-admin']");
        tile.GetAttribute("data-active").ShouldBe("true");
        tile.GetAttribute("aria-current").ShouldBe("page");

        IRenderedComponent<FcPageTabs> pageTabs = cut.FindComponent<FcPageTabs>();
        pageTabs.Instance.ActiveTabId.ShouldBe(expectedTabId);
        cut.Markup.ShouldContain("Route Body");
    }

    [Fact]
    public async Task FcPageTabs_ActivatingTabNavigatesToCanonicalRootUrl_AndPreservesHistorySync() {
        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/");

        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Route Body")));

        IRenderedComponent<FcPageTabs> pageTabs = cut.FindComponent<FcPageTabs>();
        pageTabs.Instance.ActiveTabId.ShouldBe(AdminRouteManifest.OverviewTabId);

        await cut.InvokeAsync(() => pageTabs.Instance.ActiveTabIdChanged.InvokeAsync(AdminRouteManifest.TopologyTabId));
        navigation.Uri.ShouldEndWith("/dapr");
        await cut.WaitForAssertionAsync(() => cut.FindComponent<FcPageTabs>().Instance.ActiveTabId.ShouldBe(AdminRouteManifest.TopologyTabId));

        await cut.InvokeAsync(() => pageTabs.Instance.ActiveTabIdChanged.InvokeAsync(AdminRouteManifest.DeferredTabId));
        navigation.Uri.ShouldEndWith("/deferred");
        await cut.WaitForAssertionAsync(() => cut.FindComponent<FcPageTabs>().Instance.ActiveTabId.ShouldBe(AdminRouteManifest.DeferredTabId));

        // Simulate browser back navigation to /dapr/actors
        await cut.InvokeAsync(() => navigation.NavigateTo("/dapr/actors"));
        await cut.WaitForAssertionAsync(() => cut.FindComponent<FcPageTabs>().Instance.ActiveTabId.ShouldBe(AdminRouteManifest.TopologyTabId));
    }

    [Fact]
    public void MultiViewTab_RendersManifestDrivenSubViewStrip_WithAriaCurrentPage() {
        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/dapr/pubsub");

        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "PubSub Body")));

        AngleSharp.Dom.IElement subNav = cut.Find("[data-testid='admin-subview-nav']");
        subNav.GetAttribute("aria-label").ShouldBe("Topology views");

        AngleSharp.Dom.IElement current = cut.Find("[data-testid='admin-subview-dapr-pubsub']");
        current.GetAttribute("aria-current").ShouldBe("page");
        cut.Find("[data-testid='admin-subview-services']").GetAttribute("aria-current").ShouldBeNull();
    }

    [Fact]
    public void UnknownRoute_ClearsFalseTabSelection_WithoutSuppressingShellRecovery() {
        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/does-not-exist");

        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Not Found Recovery")));

        cut.FindAll("[data-testid='admin-dashboard-tabs']").ShouldBeEmpty();
        _ = cut.Find("[data-testid='admin-unmatched-route-container']").ShouldNotBeNull();
        cut.Markup.ShouldContain("Not Found Recovery");
    }

    [Fact]
    public void UnauthenticatedPrincipal_FailsClosedInFrontComposerShell_AndHidesProtectedContent() {
        AuthenticationStateProvider auth = Services.GetRequiredService<AuthenticationStateProvider>();
        _ = auth.GetAuthenticationStateAsync()
            .Returns(Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()))));

        DashboardRefreshService refreshService = Services.GetRequiredService<DashboardRefreshService>();

        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Secret Operational Data")));

        cut.Markup.ShouldNotContain("Secret Operational Data");
        cut.FindAll("[data-testid='admin-dashboard-tabs']").ShouldBeEmpty();
        cut.FindAll("[data-testid='admin-command-palette-trigger']").ShouldBeEmpty();
        cut.FindAll("[aria-label='Command palette']").ShouldBeEmpty();
        cut.FindComponents<HeaderStatusIndicator>().ShouldBeEmpty();
        cut.FindComponents<Hexalith.EventStore.Admin.UI.Components.CommandPalette>().ShouldBeEmpty();
        refreshService.IsRunning.ShouldBeFalse();
    }

    [Theory]
    [InlineData("/streams/-bad-tenant/orders/secret-agg-1", "-bad-tenant", "secret-agg-1")]
    [InlineData("/streams/system/orders/secret-sys-agg", "system", "secret-sys-agg")]
    public void MainLayout_MalformedOrReservedStreamRoute_ClearsTabSelectionAndOmitsBreadcrumbWithoutRawEcho(
        string route,
        string forbiddenTenant,
        string forbiddenAggregate) {
        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(route);

        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => {
                builder.OpenComponent<RouteNotFoundState>(0);
                builder.CloseComponent();
            }));

        cut.FindAll("[data-testid='admin-dashboard-tabs']").ShouldBeEmpty();
        cut.FindAll("nav.admin-breadcrumb").ShouldBeEmpty();
        cut.FindComponents<FcPageLayout>().Count.ShouldBe(1);
        _ = cut.Find("[data-testid='admin-route-not-found']").ShouldNotBeNull();
        AngleSharp.Dom.IElement mainRegion = cut.Find("#fc-main-content");
        mainRegion.TextContent.ShouldNotContain(forbiddenTenant);
        mainRegion.InnerHtml.ShouldNotContain(forbiddenTenant);
        mainRegion.TextContent.ShouldNotContain(forbiddenAggregate);
        mainRegion.InnerHtml.ShouldNotContain(forbiddenAggregate);
    }

    [Fact]
    public void MainLayout_CrossTenantStreamRoute_ClearsTabSelectionAndOmitsBreadcrumbWithoutRawEcho() {
        AuthenticationStateProvider auth = Services.GetRequiredService<AuthenticationStateProvider>();
        ClaimsPrincipal tenantAUser = new(new ClaimsIdentity(
        [
            new Claim("sub", "operator-a"),
            new Claim(AdminClaimTypes.Role, nameof(AdminRole.Operator)),
            new Claim("eventstore:tenant", "tenant-a"),
        ], "TestAuth"));
        _ = auth.GetAuthenticationStateAsync().Returns(Task.FromResult(new AuthenticationState(tenantAUser)));

        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/streams/tenant-b/orders/secret-cross-tenant-order");

        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => {
                builder.OpenComponent<RouteNotFoundState>(0);
                builder.CloseComponent();
            }));

        cut.FindAll("[data-testid='admin-dashboard-tabs']").ShouldBeEmpty();
        cut.FindAll("nav.admin-breadcrumb").ShouldBeEmpty();
        cut.FindComponents<FcPageLayout>().Count.ShouldBe(1);
        AngleSharp.Dom.IElement mainRegion = cut.Find("#fc-main-content");
        mainRegion.TextContent.ShouldNotContain("tenant-b");
        mainRegion.InnerHtml.ShouldNotContain("tenant-b");
        mainRegion.TextContent.ShouldNotContain("secret-cross-tenant-order");
        mainRegion.InnerHtml.ShouldNotContain("secret-cross-tenant-order");
    }

    [Fact]
    public async Task AsyncAuthTransition_ViaTaskCompletionSource_ResolvesAuthenticatedScopeWithoutStickingBlocked() {
        TaskCompletionSource<AuthenticationState> transitionTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TestTransitionAuthStateProvider authProvider = new(
            new ClaimsPrincipal(new ClaimsIdentity()));

        _ = Services.RemoveAll<AuthenticationStateProvider>();
        _ = Services.AddScoped<AuthenticationStateProvider>(_ => authProvider);

        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Authenticated Shell Body")));

        ScopeBoundaryService scopeBoundary = Services.GetRequiredService<ScopeBoundaryService>();
        AdminShellUserContextAccessor accessor = Services.GetRequiredService<AdminShellUserContextAccessor>();

        scopeBoundary.IsCurrent.ShouldBeFalse();
        cut.Markup.ShouldNotContain("Authenticated Shell Body");

        // Trigger an async authentication transition that both AdminShellUserContextAccessor and
        // ScopeBoundaryService observe concurrently via AuthenticationStateChanged.
        await cut.InvokeAsync(() => authProvider.PublishTransition(transitionTcs.Task));

        ClaimsPrincipal authenticatedUser = new(new ClaimsIdentity(
        [
            new Claim("sub", "async-operator-42"),
            new Claim(AdminClaimTypes.Role, nameof(AdminRole.Operator)),
            new Claim("eventstore:tenant", "tenant-async"),
        ], "TestAuth"));

        transitionTcs.SetResult(new AuthenticationState(authenticatedUser));

        await cut.WaitForAssertionAsync(() => {
            scopeBoundary.IsCurrent.ShouldBeTrue();
            accessor.TenantId.ShouldBe("tenant-async");
            accessor.UserId.ShouldBe("async-operator-42");
            cut.Markup.ShouldContain("Authenticated Shell Body");
            cut.FindAll("[data-testid='admin-dashboard-tabs']").Count.ShouldBe(1);
        }, TimeSpan.FromSeconds(5));
    }
}
