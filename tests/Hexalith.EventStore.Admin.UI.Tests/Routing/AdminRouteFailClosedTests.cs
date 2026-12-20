using System.Security.Claims;

using Bunit;

using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Abstractions.Models.TypeCatalog;
using Hexalith.EventStore.Admin.UI.Components;
using Hexalith.EventStore.Admin.UI.Pages;
using Hexalith.EventStore.Admin.UI.Routing;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

namespace Hexalith.EventStore.Admin.UI.Tests.Routing;

/// <summary>
/// Proves fail-closed handling for malformed, reserved <c>system</c>, cross-tenant, unauthorized,
/// unknown routes, and the bounded <c>/types</c> inner-tab fallback policy without raw value echoing
/// or existence disclosure.
/// </summary>
public class AdminRouteFailClosedTests : AdminUITestContext {
    [Theory]
    [InlineData(null, "events", false, false)]
    [InlineData("", "events", false, false)]
    [InlineData("events", "events", true, false)]
    [InlineData("commands", "commands", true, false)]
    [InlineData("aggregates", "aggregates", true, false)]
    [InlineData("bogus-tab", "events", false, true)]
    [InlineData("EVENTS", "events", false, true)]
    public void ResolveTypeCatalogTab_EnforcesPermittedDefaultAndUnknownFallbackPolicy(
        string? rawTab,
        string expectedTab,
        bool expectedExplicitValid,
        bool expectedUnknownFallback) {
        TypeCatalogTabResolution resolution = AdminRouteManifest.ResolveTypeCatalogTab(rawTab);

        resolution.ActiveTab.ShouldBe(expectedTab);
        resolution.IsExplicitValid.ShouldBe(expectedExplicitValid);
        resolution.WasUnknownFallback.ShouldBe(expectedUnknownFallback);
    }

    [Fact]
    public void TypeCatalog_UnknownTabQuery_FallsBackToEventsWithBoundedNoticeWithoutEchoingRawValue() {
        AdminTypeCatalogApiClient apiClient = Substitute.For<AdminTypeCatalogApiClient>(
            Substitute.For<IHttpClientFactory>(),
            NullLogger<AdminTypeCatalogApiClient>.Instance);
        _ = apiClient.ListEventTypesAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<EventTypeInfo>>([new("OrderCreated", "ordering", false, 1)]));
        _ = apiClient.ListCommandTypesAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CommandTypeInfo>>([]));
        _ = apiClient.ListAggregateTypesAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AggregateTypeInfo>>([]));
        _ = Services.AddScoped(_ => apiClient);

        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/types?tab=sensitive-bogus-input");

        IRenderedComponent<TypeCatalog> cut = Render<TypeCatalog>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("OrderCreated"), TimeSpan.FromSeconds(5));

        AngleSharp.Dom.IElement notice = cut.Find("[data-testid='type-catalog-unknown-tab-notice']");
        notice.TextContent.ShouldContain("Showing the default Events tab");
        cut.Markup.ShouldNotContain("sensitive-bogus-input");
    }

    [Theory]
    [InlineData("system", "orders", "agg-1")]
    [InlineData("SYSTEM", "orders", "agg-1")]
    [InlineData("-bad-tenant", "orders", "agg-1")]
    [InlineData("bad*tenant", "orders", "agg-1")]
    [InlineData("tenant a", "orders", "agg-1")]
    [InlineData("tenant-a", "bad*domain", "agg-1")]
    [InlineData("tenant-a", "orders", "../secret-agg")]
    public void StreamDetail_MalformedOrReservedRouteParams_FailClosedWithoutApiCallOrRawEcho(
        string tenantId,
        string domain,
        string aggregateId) {
        AdminStreamApiClient apiClient = Substitute.For<AdminStreamApiClient>(
            Substitute.For<IHttpClientFactory>(),
            NullLogger<AdminStreamApiClient>.Instance);
        _ = Services.AddScoped(_ => apiClient);

        IRenderedComponent<StreamDetail> cut = Render<StreamDetail>(parameters => parameters
            .Add(p => p.TenantId, tenantId)
            .Add(p => p.Domain, domain)
            .Add(p => p.AggregateId, aggregateId));

        _ = cut.Find("[data-testid='admin-route-not-found']").ShouldNotBeNull();
        cut.Find("[data-testid='admin-route-not-found-recovery']").GetAttribute("href").ShouldBe("/streams");

        // Must never echo rejected values or disclose stream existence.
        cut.Markup.ShouldNotContain(tenantId);
        cut.Markup.ShouldNotContain(aggregateId);

        _ = apiClient.DidNotReceiveWithAnyArgs().GetStreamTimelineAsync(
            default!, default!, default!, default, default, default, default);
    }

    [Fact]
    public void StreamDetail_CrossTenantRequest_FailsClosedWithoutExistenceDisclosureOrApiCall() {
        AdminStreamApiClient apiClient = Substitute.For<AdminStreamApiClient>(
            Substitute.For<IHttpClientFactory>(),
            NullLogger<AdminStreamApiClient>.Instance);
        _ = Services.AddScoped(_ => apiClient);

        AuthenticationStateProvider auth = Services.GetRequiredService<AuthenticationStateProvider>();
        ClaimsPrincipal tenantAUser = new(new ClaimsIdentity(
        [
            new Claim("sub", "operator-a"),
            new Claim(AdminClaimTypes.Role, nameof(AdminRole.Operator)),
            new Claim("eventstore:tenant", "tenant-a"),
        ], "TestAuth"));
        _ = auth.GetAuthenticationStateAsync().Returns(Task.FromResult(new AuthenticationState(tenantAUser)));

        IRenderedComponent<StreamDetail> cut = Render<StreamDetail>(parameters => parameters
            .Add(p => p.TenantId, "tenant-b")
            .Add(p => p.Domain, "orders")
            .Add(p => p.AggregateId, "secret-order-42"));

        AngleSharp.Dom.IElement blocked = cut.Find("[data-testid='admin-route-not-found']");
        blocked.TextContent.ShouldContain("Access cannot be confirmed for this scope.");
        cut.Markup.ShouldNotContain("tenant-b");
        cut.Markup.ShouldNotContain("secret-order-42");

        _ = apiClient.DidNotReceiveWithAnyArgs().GetStreamTimelineAsync(
            default!, default!, default!, default, default, default, default);
    }

    [Theory]
    [InlineData("ReadOnly")]
    [InlineData("Operator")]
    public void Settings_NonAdminRole_FailsClosedWithSupportSafeDeniedStateAndRecovery(string role) {
        AuthenticationStateProvider auth = Services.GetRequiredService<AuthenticationStateProvider>();
        ClaimsPrincipal user = new(new ClaimsIdentity(
        [
            new Claim("sub", "operator-1"),
            new Claim(AdminClaimTypes.Role, role),
        ], "TestAuth"));
        _ = auth.GetAuthenticationStateAsync().Returns(Task.FromResult(new AuthenticationState(user)));

        IRenderedComponent<Settings> cut = Render<Settings>();

        AngleSharp.Dom.IElement denied = cut.Find("[data-testid='settings-access-denied']");
        denied.TextContent.ShouldContain("Access cannot be confirmed for this scope.");
        cut.Find("[data-testid='settings-access-denied-recovery']").GetAttribute("href").ShouldBe("/");
        cut.Markup.ShouldNotContain("UX-DR22");
        cut.Markup.ShouldNotContain("operator-1");
    }

    [Fact]
    public void Routes_UnknownPath_RendersNotFoundRecoveryWithoutEchoingRawPathOrFalseTabSelection() {
        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/does-not-exist-secret-probe");

        IRenderedComponent<Routes> cut = Render<Routes>();

        cut.WaitForAssertion(() => {
            _ = cut.Find("[data-testid='admin-route-not-found']").ShouldNotBeNull();
            cut.Find("[data-testid='admin-route-not-found-recovery']").GetAttribute("href").ShouldBe("/");
        }, TimeSpan.FromSeconds(5));

        cut.FindAll("[data-testid='admin-dashboard-tabs']").ShouldBeEmpty();
        AngleSharp.Dom.IElement notFoundRegion = cut.Find("[data-testid='admin-route-not-found']");
        notFoundRegion.TextContent.ShouldNotContain("does-not-exist-secret-probe");
        notFoundRegion.InnerHtml.ShouldNotContain("does-not-exist-secret-probe");
    }

    [Fact]
    public async Task StreamDetail_ParameterTransitions_ValidToBlockedAndBackToValid_RevalidatesAndReloads() {
        AdminStreamApiClient apiClient = Substitute.For<AdminStreamApiClient>(
            Substitute.For<IHttpClientFactory>(),
            NullLogger<AdminStreamApiClient>.Instance);

        TimelineEntry order1Entry = new(
            SequenceNumber: 1,
            Timestamp: DateTimeOffset.UtcNow,
            EntryType: TimelineEntryType.Event,
            TypeName: "OrderOneCreated",
            CorrelationId: "corr-1",
            UserId: "op-1");
        TimelineEntry order2Entry = new(
            SequenceNumber: 2,
            Timestamp: DateTimeOffset.UtcNow,
            EntryType: TimelineEntryType.Event,
            TypeName: "OrderTwoCreated",
            CorrelationId: "corr-2",
            UserId: "op-1");

        _ = apiClient.GetStreamTimelineAsync("tenant-a", "orders", "order-1", Arg.Any<long?>(), Arg.Any<long?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PagedResult<TimelineEntry>([order1Entry], 1, null)));
        _ = apiClient.GetStreamTimelineAsync("tenant-a", "orders", "order-2", Arg.Any<long?>(), Arg.Any<long?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new PagedResult<TimelineEntry>([order2Entry], 1, null)));
        _ = Services.AddScoped(_ => apiClient);

        AuthenticationStateProvider auth = Services.GetRequiredService<AuthenticationStateProvider>();
        ClaimsPrincipal tenantAUser = new(new ClaimsIdentity(
        [
            new Claim("sub", "operator-a"),
            new Claim(AdminClaimTypes.Role, nameof(AdminRole.Operator)),
            new Claim("eventstore:tenant", "tenant-a"),
        ], "TestAuth"));
        _ = auth.GetAuthenticationStateAsync().Returns(Task.FromResult(new AuthenticationState(tenantAUser)));

        // 1. Mount on valid stream
        IRenderedComponent<StreamDetail> cut = Render<StreamDetail>(parameters => parameters
            .Add(p => p.TenantId, "tenant-a")
            .Add(p => p.Domain, "orders")
            .Add(p => p.AggregateId, "order-1"));

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("OrderOneCreated"), TimeSpan.FromSeconds(5));
        _ = await apiClient.Received(1).GetStreamTimelineAsync(
            "tenant-a", "orders", "order-1", Arg.Any<long?>(), Arg.Any<long?>(), Arg.Any<int>(), Arg.Any<CancellationToken>());

        // 2. Navigate same component to cross-tenant stream -> clears stale data, fails closed, zero API call
        cut.Render(parameters => parameters
            .Add(p => p.TenantId, "tenant-b")
            .Add(p => p.Domain, "orders")
            .Add(p => p.AggregateId, "secret-order"));

        cut.WaitForAssertion(() => _ = cut.Find("[data-testid='admin-route-not-found']").ShouldNotBeNull(), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldNotContain("OrderOneCreated");
        cut.Markup.ShouldNotContain("tenant-b");
        cut.Markup.ShouldNotContain("secret-order");
        _ = await apiClient.DidNotReceive().GetStreamTimelineAsync(
            "tenant-b", Arg.Any<string>(), Arg.Any<string>(), Arg.Any<long?>(), Arg.Any<long?>(), Arg.Any<int>(), Arg.Any<CancellationToken>());

        // 3. Navigate same component to reserved system stream -> remains blocked without echo
        cut.Render(parameters => parameters
            .Add(p => p.TenantId, "system")
            .Add(p => p.Domain, "orders")
            .Add(p => p.AggregateId, "sys-agg"));

        cut.WaitForAssertion(() => _ = cut.Find("[data-testid='admin-route-not-found']").ShouldNotBeNull(), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldNotContain("sys-agg");

        // 4. Navigate same component back to a valid stream -> unblocks and reloads timeline
        cut.Render(parameters => parameters
            .Add(p => p.TenantId, "tenant-a")
            .Add(p => p.Domain, "orders")
            .Add(p => p.AggregateId, "order-2"));

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("OrderTwoCreated"), TimeSpan.FromSeconds(5));
        cut.FindAll("[data-testid='admin-route-not-found']").ShouldBeEmpty();
        _ = await apiClient.Received(1).GetStreamTimelineAsync(
            "tenant-a", "orders", "order-2", Arg.Any<long?>(), Arg.Any<long?>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("eventstore:tenant", "system")]
    [InlineData("eventstore:tenant", "-invalid-tenant")]
    [InlineData("eventstore:tenant", "")]
    [InlineData("tenants", "[\"system\", \"-bad\"]")]
    [InlineData("tenants", "not-valid-json[")]
    public void IsTenantAuthorized_MalformedOrReservedTenantClaimsWithRoleClaim_FailsClosed(
        string tenantClaimType,
        string tenantClaimValue) {
        ClaimsPrincipal principal = new(new ClaimsIdentity(
        [
            new Claim("sub", "operator-1"),
            new Claim(AdminClaimTypes.Role, nameof(AdminRole.Operator)),
            new Claim(tenantClaimType, tenantClaimValue),
        ], "TestAuth"));

        bool allowed = AdminRouteParameterGuard.IsTenantAuthorized(principal, "tenant-a", out string? message);

        allowed.ShouldBeFalse();
        message.ShouldBe("Access cannot be confirmed for this scope.");
    }

    [Theory]
    [InlineData("SuperUser")]
    [InlineData("")]
    [InlineData("admin")]
    public void IsTenantAuthorized_UnrecognizedAdminRoleClaimValue_FailsClosed(string bogusRoleValue) {
        ClaimsPrincipal principal = new(new ClaimsIdentity(
        [
            new Claim("sub", "operator-1"),
            new Claim(AdminClaimTypes.Role, bogusRoleValue),
        ], "TestAuth"));

        bool allowed = AdminRouteParameterGuard.IsTenantAuthorized(principal, "tenant-a", out string? message);

        allowed.ShouldBeFalse();
        message.ShouldBe("Access cannot be confirmed for this scope.");
    }

    [Theory]
    [InlineData("[\"Reader\", \"GlobalAdministrator\"]")]
    [InlineData("operator global-admin")]
    [InlineData("reader,global-administrator")]
    public void IsTenantAuthorized_MultiValueRolesGlobalAdminClaim_IsAuthorized(string rolesClaimValue) {
        ClaimsPrincipal principal = new(new ClaimsIdentity(
        [
            new Claim("sub", "global-admin-1"),
            new Claim("roles", rolesClaimValue),
        ], "TestAuth"));

        bool allowed = AdminRouteParameterGuard.IsTenantAuthorized(principal, "tenant-a", out string? message);

        allowed.ShouldBeTrue();
        message.ShouldBeNull();
    }

    [Fact]
    public async Task TypeCatalog_SameComponentQueryTransitions_UpdatesActiveTabAndUnknownNotice() {
        AdminTypeCatalogApiClient apiClient = Substitute.For<AdminTypeCatalogApiClient>(
            Substitute.For<IHttpClientFactory>(),
            NullLogger<AdminTypeCatalogApiClient>.Instance);
        _ = apiClient.ListEventTypesAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<EventTypeInfo>>([new("OrderCreated", "ordering", false, 1)]));
        _ = apiClient.ListCommandTypesAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CommandTypeInfo>>([new("CreateOrder", "ordering", "Order")]));
        _ = apiClient.ListAggregateTypesAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AggregateTypeInfo>>([new("Order", "ordering", 1, 1, false)]));
        _ = Services.AddScoped(_ => apiClient);

        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/types?tab=bogus-input");

        IRenderedComponent<TypeCatalog> cut = Render<TypeCatalog>();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("OrderCreated"), TimeSpan.FromSeconds(5));
        _ = cut.Find("[data-testid='type-catalog-unknown-tab-notice']").ShouldNotBeNull();
        cut.Markup.ShouldNotContain("bogus-input");

        // Bogus -> valid commands tab on same mounted component
        await cut.InvokeAsync(() => navigation.NavigateTo("/types?tab=commands"));
        cut.WaitForAssertion(() => {
            cut.FindAll("[data-testid='type-catalog-unknown-tab-notice']").ShouldBeEmpty();
            cut.Markup.ShouldContain("CreateOrder");
        }, TimeSpan.FromSeconds(5));

        // Valid commands -> omitted tab (defaults to events without unknown notice)
        await cut.InvokeAsync(() => navigation.NavigateTo("/types"));
        cut.WaitForAssertion(() => {
            cut.FindAll("[data-testid='type-catalog-unknown-tab-notice']").ShouldBeEmpty();
            cut.Markup.ShouldContain("OrderCreated");
        }, TimeSpan.FromSeconds(5));

        // Omitted -> bogus again on same mounted component
        await cut.InvokeAsync(() => navigation.NavigateTo("/types?tab=another-bogus"));
        cut.WaitForAssertion(() => {
            _ = cut.Find("[data-testid='type-catalog-unknown-tab-notice']").ShouldNotBeNull();
            cut.Markup.ShouldNotContain("another-bogus");
        }, TimeSpan.FromSeconds(5));
    }
}
