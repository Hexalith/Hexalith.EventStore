using Bunit;

using Hexalith.EventStore.Admin.UI.Routing;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Hexalith.EventStore.Admin.UI.Tests.Layout;

/// <summary>
/// Verifies that <see cref="Hexalith.EventStore.Admin.UI.Layout.MainLayout"/> composes
/// <c>FrontComposerShell</c>, <c>FcPageLayout</c>, <c>FcPageHeader</c>, and the 10-tab <c>FcPageTabs</c>
/// strip with one <c>event-store-admin</c> module entry and no competing legacy sidebar or duplicate providers.
/// </summary>
public class MainLayoutTests : AdminUITestContext {
    [Fact]
    public void MainLayout_RendersFrontComposerShellAndCanonicalTitle() {
        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Test Content")));

        string markup = cut.Markup;
        markup.ShouldContain("fc-shell-root");
        markup.ShouldContain(EventStoreAdminDomainRegistration.ModuleName);
        markup.ShouldContain("Test Content");
    }

    [Fact]
    public void MainLayout_RendersSkipToMainContentLink() {
        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Content")));

        string markup = cut.Markup;
        markup.ShouldContain("Skip to content");
        markup.ShouldContain("fc-skip-link");
    }

    [Fact]
    public void MainLayout_RendersSingleEventStoreAdminModuleAndTenCanonicalTabsInExactOrder() {
        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Content")));

        IReadOnlyList<AngleSharp.Dom.IElement> moduleTiles = cut.FindAll("[data-testid^='fc-nav-context-']");
        moduleTiles.Count.ShouldBe(1);
        moduleTiles[0].GetAttribute("data-testid").ShouldBe("fc-nav-context-event-store-admin");
        moduleTiles[0].GetAttribute("data-active").ShouldBe("true");
        moduleTiles[0].GetAttribute("aria-current").ShouldBe("page");
        moduleTiles[0].TextContent.ShouldContain("Event Store Admin");

        IReadOnlyList<AngleSharp.Dom.IElement> tabs = cut.FindAll("[data-testid='admin-dashboard-tabs'] fluent-tab");
        tabs.Count.ShouldBe(10);

        string[] expectedLabels =
        [
            "Overview",
            "Commands",
            "Streams & Events",
            "Projections",
            "Tenants & Access",
            "Topology",
            "Storage & Snapshots",
            "Recovery",
            "Deferred & Backlog",
            "Settings",
        ];

        tabs.Select(static tab => tab.TextContent.Trim()).ToArray().ShouldBe(expectedLabels);
    }

    [Fact]
    public void MainLayout_RendersSingleMainLandmarkAndNoDuplicateCommandPaletteTrigger() {
        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Content")));

        cut.FindAll("[role='main']").Count.ShouldBe(1);
        _ = cut.Find("#fc-main-content").ShouldNotBeNull();
        _ = cut.Find("#main-content").ShouldNotBeNull();
        _ = cut.Find("[data-testid='admin-command-palette-trigger']").ShouldNotBeNull();
        cut.FindAll("[data-testid='fc-palette-trigger']").ShouldBeEmpty();
        cut.FindAll("nav[aria-label='Main navigation']").ShouldBeEmpty();
    }

    [Fact]
    public void MainLayout_DoesNotRenderBreadcrumbOnHomePage() {
        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Content")));

        cut.Markup.ShouldNotContain("admin-breadcrumb");
    }

    [Fact]
    public void MainLayout_RendersDevelopmentRoleSelector_WhenDevelopmentWithoutAuthority() {
        ConfigureRoleSwitcher("Development", authority: null);

        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Content")));

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Development role"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldContain("ReadOnly");
        cut.Markup.ShouldContain("Operator");
        cut.Markup.ShouldContain("Admin");
    }

    [Fact]
    public async Task MainLayout_DevelopmentRoleSelector_DoesNotRenderRedundantVisibleRoleCopy() {
        ConfigureRoleSwitcher("Development", authority: null);

        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Content")));
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Development role"), TimeSpan.FromSeconds(5));

        DevelopmentAdminRoleState roleState = Services.GetRequiredService<DevelopmentAdminRoleState>();
        await cut.InvokeAsync(() => roleState.SetRole(AdminRole.Operator));

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Operator"), TimeSpan.FromSeconds(5));
        cut.Markup.ShouldNotContain("Role: Operator");
        cut.Markup.ShouldNotContain("Development role Operator selected.");
        cut.Markup.ShouldContain("aria-label=\"Development role\"");
    }

    [Theory]
    [InlineData("Production", null)]
    [InlineData("Development", "https://security/realms/test")]
    public void MainLayout_HidesDevelopmentRoleSelector_WhenGateFails(string environmentName, string? authority) {
        ConfigureRoleSwitcher(environmentName, authority);

        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Content")));

        cut.Markup.ShouldNotContain("Development role");
    }

    private void ConfigureRoleSwitcher(string environmentName, string? authority) {
        _ = Services.RemoveAll<IConfiguration>();
        _ = Services.RemoveAll<IHostEnvironment>();
        _ = Services.RemoveAll<DevelopmentAdminRoleState>();
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> {
                ["EventStore:Authentication:Authority"] = authority,
                ["EventStore:Authentication:SigningKey"] = Convert.ToBase64String(
                    System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
            })
            .Build();
        _ = Services.AddSingleton(config);
        _ = Services.AddSingleton<IHostEnvironment>(new TestHostEnvironment(environmentName));
        _ = Services.AddScoped<DevelopmentAdminRoleState>();
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "Hexalith.EventStore.Admin.UI.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
