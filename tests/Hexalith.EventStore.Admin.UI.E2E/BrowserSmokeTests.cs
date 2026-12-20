using System.Text.RegularExpressions;

namespace Hexalith.EventStore.Admin.UI.E2E;

/// <summary>
/// Browser-based E2E smoke tests for Admin.UI.
/// Validates that the Blazor Server app renders correctly in a real browser
/// and that critical navigation paths work.
/// </summary>
[Trait("Category", "E2E")]
[Collection("Playwright")]
public class BrowserSmokeTests
{
    private readonly PlaywrightFixture _fixture;

    public BrowserSmokeTests(PlaywrightFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Dashboard_RendersShellAndTitle()
    {
        (IBrowserContext context, IPage page) = await _fixture.CreatePageAsync();
        await using (context)
        {
            await page.GotoAsync("/");

            // Wait for Blazor Server to hydrate the shell
            await page.WaitForSelectorAsync("#fc-main-content[role='main']");

            // The shell can appear before Blazor applies its asynchronous PageTitle.
            // Wait for the same title condition rather than sampling an empty head.
            await Assertions.Expect(page).ToHaveTitleAsync(
                new Regex("^Event Store Admin$", RegexOptions.IgnoreCase),
                new PageAssertionsToHaveTitleOptions { Timeout = 5000 });
        }
    }

    [Fact]
    public async Task Dashboard_HasAccessibleNavigation()
    {
        (IBrowserContext context, IPage page) = await _fixture.CreatePageAsync();
        await using (context)
        {
            await page.GotoAsync("/");
            await page.WaitForSelectorAsync("[data-testid='fc-navigation-rail']");

            // Skip-to-main link is present for keyboard users
            ILocator skipLink = page.Locator("a.fc-skip-link");
            (await skipLink.CountAsync()).ShouldBeGreaterThan(0);

            // Dashboard 10-tab strip contains expected canonical sections
            ILocator tabs = page.Locator("[data-testid='admin-dashboard-tabs']");
            string tabsText = await tabs.InnerTextAsync();
            tabsText.ShouldContain("Overview");
            tabsText.ShouldContain("Commands");
            tabsText.ShouldContain("Streams & Events");
            tabsText.ShouldContain("Topology");
            tabsText.ShouldContain("Recovery");
        }
    }

    [Fact]
    public async Task Navigation_CommandsPageLoads()
    {
        (IBrowserContext context, IPage page) = await _fixture.CreatePageAsync();
        await using (context)
        {
            await page.GotoAsync("/");
            await page.WaitForSelectorAsync("[data-testid='admin-dashboard-tabs']");
            // FluentTabs navigation is handled by Blazor InteractiveServer; wait for circuit hydration
            // (MainLayout.OnAfterRenderAsync registers shortcuts once interactive) before clicking.
            await page.WaitForFunctionAsync(
                "() => window.hexalithAdmin?._shortcutHandlers?.size > 0",
                options: new PageWaitForFunctionOptions { Timeout = 5000 });

            // Click the Commands tab
            await page.Locator("[data-testid='admin-dashboard-tabs'] fluent-tab#commands").ClickAsync();

            // Wait for the (event-driven, Blazor Server) URL commit before asserting —
            // a synchronous Url check here races the navigation.
            await page.WaitForURLAsync("**/commands", new PageWaitForURLOptions { Timeout = 5000 });
            page.Url.ShouldContain("/commands");
        }
    }

    [Fact]
    public async Task Dashboard_HydratesMainLandmark()
    {
        (IBrowserContext context, IPage page) = await _fixture.CreatePageAsync();
        await using (context)
        {
            await page.GotoAsync("/");

            // Functional: the shell hydrates and the main landmark appears (WaitForSelector
            // throws on timeout). Blazor Server hydration time varies under CI load, so the
            // "within 3s" perf budget is owned by perf-lab.yml, not asserted here.
            IElementHandle? main = await page.WaitForSelectorAsync("#fc-main-content[role='main']");
            main.ShouldNotBeNull();
        }
    }

    [Fact]
    public async Task Dashboard_StatCardsRender()
    {
        (IBrowserContext context, IPage page) = await _fixture.CreatePageAsync();
        await using (context)
        {
            await page.GotoAsync("/");
            await page.WaitForSelectorAsync("#fc-main-content[role='main']");

            // Stat cards should render (either with data or loading placeholders)
            ILocator statCards = page.Locator(".stat-card-grid");
            (await statCards.CountAsync()).ShouldBeGreaterThan(0);
        }
    }
}
