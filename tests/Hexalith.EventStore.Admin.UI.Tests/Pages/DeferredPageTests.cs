using Bunit;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.UI.Pages;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Hexalith.EventStore.Admin.UI.Tests.Pages;

/// <summary>
/// bUnit tests for the read-only Deferred &amp; Backlog page and legacy deep-link routes.
/// </summary>
public class DeferredPageTests : AdminUITestContext {
    [Fact]
    public void DeferredPage_RendersCanonicalCopySingleAccordionAndPlanningArtifacts() {
        NavigationManager nav = Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("/deferred");

        IRenderedComponent<Deferred> cut = Render<Deferred>();

        cut.Markup.ShouldContain("Deferred &amp; Backlog");
        cut.Markup.ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
        cut.Markup.ShouldContain("Deferred Operations");
        cut.Markup.ShouldContain("Planning-Only Backlog Artifacts");

        IReadOnlyList<IRenderedComponent<FluentAccordion>> accordions = cut.FindComponents<FluentAccordion>();
        accordions.Count.ShouldBe(1);

        IReadOnlyList<IRenderedComponent<FluentAccordionItem>> items = cut.FindComponents<FluentAccordionItem>();
        items.Count.ShouldBe(2);
        items.ShouldAllBe(item => item.Instance.Expanded);

        // Planning-only 7.15-7.18 artifacts
        cut.Markup.ShouldContain("GDPR-1");
        cut.Markup.ShouldContain("7.15");
        cut.Markup.ShouldContain("IAM-1");
        cut.Markup.ShouldContain("7.16");
        cut.Markup.ShouldContain("KIT-1");
        cut.Markup.ShouldContain("7.17");
        cut.Markup.ShouldContain("REST-GEN-HARDENING");
        cut.Markup.ShouldContain("7.18");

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
    public void DeferredPage_LegacyDeepLink_RendersUnsupportedNoticeAndReadOnlyCatalog(string legacyRoute) {
        NavigationManager nav = Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo(legacyRoute);

        IRenderedComponent<Deferred> cut = Render<Deferred>();

        cut.Markup.ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
        cut.Markup.ShouldContain("This legacy route is unsupported in this release.");
        cut.Markup.ShouldContain("legacy-deferred-route");
        cut.FindAll("input").ShouldBeEmpty();
        cut.FindComponents<FluentButton>().ShouldBeEmpty();
    }
}
