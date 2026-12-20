using System.Security.Claims;

using Bunit;

using Hexalith.EventStore.Admin.UI.Services;

using Microsoft.AspNetCore.Components.Authorization;

using NSubstitute;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.UI.Pages;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Hexalith.EventStore.Admin.UI.Tests.Pages;

/// <summary>
/// bUnit tests for the read-only Deferred &amp; Backlog page and real Blazor Router dispatch
/// across <c>/deferred</c> and all seven legacy deep-link routes.
/// </summary>
public class DeferredPageTests : AdminUITestContext {
    [Fact]
    public void DeferredPage_RendersCanonicalCopySingleAccordionAndPlanningArtifactsWithDependenciesAndRisks() {
        NavigationManager nav = Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("/deferred");

        IRenderedComponent<Router> cut = RenderThroughRouter();

        cut.FindComponents<Deferred>().Count.ShouldBe(1);
        cut.Markup.ShouldContain("Deferred &amp; Backlog");
        cut.Markup.ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
        cut.Markup.ShouldContain("Deferred Operations");
        cut.Markup.ShouldContain("Planning-Only Backlog Artifacts");
        cut.Markup.ShouldContain("Dependencies &amp; Risks");

        IReadOnlyList<IRenderedComponent<FluentAccordion>> accordions = cut.FindComponents<FluentAccordion>();
        accordions.Count.ShouldBe(1);

        IReadOnlyList<IRenderedComponent<FluentAccordionItem>> items = cut.FindComponents<FluentAccordionItem>();
        items.Count.ShouldBe(2);
        items.ShouldAllBe(item => item.Instance.Expanded);

        // Planning-only 7.15-7.18 artifacts and grounded dependencies/risks
        cut.Markup.ShouldContain("GDPR-1");
        cut.Markup.ShouldContain("7.15");
        cut.Markup.ShouldContain("cross-tenant erasure incidents");
        cut.Markup.ShouldContain("IAM-1");
        cut.Markup.ShouldContain("7.16");
        cut.Markup.ShouldContain("Story 5.3 production auth guards");
        cut.Markup.ShouldContain("KIT-1");
        cut.Markup.ShouldContain("7.17");
        cut.Markup.ShouldContain("domain-service SDK contracts");
        cut.Markup.ShouldContain("REST-GEN-HARDENING");
        cut.Markup.ShouldContain("7.18");
        cut.Markup.ShouldContain("Epic 2 action item 3");

        // Strictly read-only: no forms, inputs, file pickers, or action buttons
        cut.FindAll("input").ShouldBeEmpty();
        cut.FindAll("form").ShouldBeEmpty();
        cut.FindComponents<FluentButton>().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/backups/restore")]
    [InlineData("/backups/import")]
    [InlineData("/restore")]
    [InlineData("/import")]
    [InlineData("/backups/create")]
    [InlineData("/backups/validate")]
    [InlineData("/compaction/trigger")]
    public void DeferredPage_LegacyDeepLink_DispatchesThroughRealRouterToReadOnlyUnsupportedNotice(string legacyRoute) {
        NavigationManager nav = Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo(legacyRoute);

        IRenderedComponent<Router> cut = RenderThroughRouter();

        cut.FindComponents<Deferred>().Count.ShouldBe(1);
        cut.Markup.ShouldNotContain("ROUTE_NOT_FOUND_SENTINEL");
        cut.Markup.ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
        cut.Markup.ShouldContain("This legacy route is unsupported in this release.");
        cut.Markup.ShouldContain("legacy-deferred-route");
        cut.FindAll("input").ShouldBeEmpty();
        cut.FindAll("form").ShouldBeEmpty();
        cut.FindComponents<FluentButton>().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("ReadOnly", "/deferred", true, false)]
    [InlineData("Operator", "/deferred", true, true)]
    [InlineData("Operator", "/compaction/trigger", true, true)]
    [InlineData("ReadOnly", "/compaction/trigger", false, false)]
    [InlineData("Operator", "/restore", false, false)]
    [InlineData(null, "/deferred", false, false)]
    public void CatalogAndAliases_RequireAuthorizedRole(string? role, string route, bool allowed, bool compaction) {
        AuthenticationStateProvider provider = Substitute.For<AuthenticationStateProvider>();
        ClaimsIdentity identity = role is null ? new() : new([new Claim(AdminClaimTypes.Role, role)], "TestAuth");
        _ = provider.GetAuthenticationStateAsync().Returns(new AuthenticationState(new ClaimsPrincipal(identity)));
        _ = Services.AddSingleton(provider);
        Services.GetRequiredService<NavigationManager>().NavigateTo(route);

        IRenderedComponent<Router> cut = RenderThroughRouter();

        cut.Markup.ShouldNotContain("/settings");
        cut.Markup.ShouldNotContain("Restore from Backup");
        cut.Markup.Contains("Storage Compaction", StringComparison.Ordinal).ShouldBe(compaction);
        cut.Markup.Contains("GDPR-1", StringComparison.Ordinal).ShouldBe(allowed);
        cut.Markup.Contains("Access denied.", StringComparison.Ordinal).ShouldBe(!allowed);
    }

    private IRenderedComponent<Router> RenderThroughRouter()
        => Render<Router>(parameters => parameters
            .Add(r => r.AppAssembly, typeof(Deferred).Assembly)
            .Add(r => r.Found, routeData => builder => {
                builder.OpenComponent<RouteView>(0);
                builder.AddAttribute(1, nameof(RouteView.RouteData), routeData);
                builder.CloseComponent();
            })
            .Add(r => r.NotFound, builder => {
                builder.AddContent(0, "ROUTE_NOT_FOUND_SENTINEL");
            }));
}
