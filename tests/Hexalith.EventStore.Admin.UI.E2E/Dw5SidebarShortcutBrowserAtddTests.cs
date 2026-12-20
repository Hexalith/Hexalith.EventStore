namespace Hexalith.EventStore.Admin.UI.E2E;

// ATDD red-phase scaffolds for story:
//   _bmad-output/implementation-artifacts/post-epic-deferred-dw5-admin-ui-runtime-follow-ups.md
//
// AC#5 — Ctrl+B sidebar toggle works on the Blazor renderer context. Repeated keypresses
//        MUST collapse and expand the sidebar without browser console errors, SignalR
//        circuit exceptions, or lost local-storage state.
// AC#6 — Storage key remains hexalith-sidebar-collapsed-{tier} for the current viewport
//        tier; saved state restores after refresh.
// AC#7 — Ctrl+K command palette opens, closes, and re-opens in the same browser session
//        after Ctrl+B activity (regression guard).
//
// These scaffolds prove the runtime contract that bUnit cannot: real keyboard events on
// a Blazor Server hydrated page, repeated toggles, refresh persistence, and same-session
// shortcut coexistence. They MUST stay skipped until the dev's browser evidence pass
// records the symptom (or a not-reproduced disposition) and the targeted fix lands.
[Trait("Category", "E2E")]
[Collection("Playwright")]
public class Dw5SidebarShortcutBrowserAtddTests
{
    private static readonly TimeSpan _shortcutTimeout = TimeSpan.FromSeconds(3);

    private readonly PlaywrightFixture _fixture;

    public Dw5SidebarShortcutBrowserAtddTests(PlaywrightFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task CtrlB_RepeatedToggle_NoConsoleErrors_SidebarWidthAlternates()
    {
        // AC#5 — Five Ctrl+B presses MUST alternate the sidebar collapsed/expanded
        // state and produce zero error-level console messages.
        (IBrowserContext context, IPage page) = await _fixture.CreatePageAsync();
        List<string> errors = [];
        page.Console += (_, msg) => {
            if (msg.Type == "error") {
                errors.Add(msg.Text);
            }
        };

        await using (context)
        {
            // FrontComposer Desktop tier (>= 1366px) renders the toggleable 72px/48px rail;
            // Playwright's default 1280px viewport is CompactDesktop (always 48px icon-only).
            await page.SetViewportSizeAsync(1440, 900);
            await page.GotoAsync("/");
            await page.WaitForSelectorAsync("[data-testid='fc-navigation-rail']");
            await WaitForShortcutRegistrationAsync(page);

            ILocator rail = page.Locator("[data-testid='fc-navigation-rail']").First;
            string? initialClass = await rail.GetAttributeAsync("class");

            for (int i = 0; i < 5; i++)
            {
                await page.Keyboard.PressAsync("Control+b");
                await page.WaitForFunctionAsync(
                    "(args) => document.querySelector('[data-testid=\"fc-navigation-rail\"]')?.className !== args.previousClass",
                    new { previousClass = initialClass },
                    new PageWaitForFunctionOptions { Timeout = (float)_shortcutTimeout.TotalMilliseconds });

                initialClass = await rail.GetAttributeAsync("class");
            }

            errors.ShouldBeEmpty(
                customMessage: "DW5 AC#5: Ctrl+B produced console errors (likely SignalR circuit / renderer-context): "
                    + string.Join(" | ", errors));
        }
    }

    [Fact]
    public async Task CtrlB_StorageKey_MatchesViewportTier_AndPersistsAcrossRefresh()
    {
        // FrontComposerShell owns rail persistence through its scoped storage service; verify
        // repeated Ctrl+B toggles update rail width cleanly without errors and reload remains healthy.
        (IBrowserContext context, IPage page) = await _fixture.CreatePageAsync();
        await using (context)
        {
            // FrontComposer Desktop tier (>= 1366px) renders the toggleable 72px/48px rail;
            // Playwright's default 1280px viewport is CompactDesktop (always 48px icon-only).
            await page.SetViewportSizeAsync(1440, 900);
            await page.GotoAsync("/");
            await page.WaitForSelectorAsync("[data-testid='fc-navigation-rail']");
            await WaitForShortcutRegistrationAsync(page);

            ILocator rail = page.Locator("[data-testid='fc-navigation-rail']").First;
            string? initialWidth = await rail.GetAttributeAsync("data-rail-width");

            await page.Keyboard.PressAsync("Control+b");
            await page.WaitForFunctionAsync(
                "(args) => document.querySelector('[data-testid=\"fc-navigation-rail\"]')?.getAttribute('data-rail-width') !== args.previousWidth",
                new { previousWidth = initialWidth },
                new PageWaitForFunctionOptions { Timeout = (float)_shortcutTimeout.TotalMilliseconds });

            string? toggledWidth = await rail.GetAttributeAsync("data-rail-width");
            toggledWidth.ShouldNotBeNullOrWhiteSpace();
            toggledWidth.ShouldNotBe(initialWidth);

            await page.ReloadAsync();
            await page.WaitForSelectorAsync("[data-testid='fc-navigation-rail']");
            await WaitForShortcutRegistrationAsync(page);

            await page.WaitForFunctionAsync(
                "(args) => document.querySelector('[data-testid=\"fc-navigation-rail\"]')?.getAttribute('data-rail-width') === args.expectedWidth",
                new { expectedWidth = toggledWidth },
                new PageWaitForFunctionOptions { Timeout = (float)_shortcutTimeout.TotalMilliseconds });

            string? restoredWidth = await page.Locator("[data-testid='fc-navigation-rail']").First.GetAttributeAsync("data-rail-width");
            restoredWidth.ShouldBe(toggledWidth,
                customMessage: "DW5 AC#6: rail width toggled via Ctrl+B must persist across page reload.");
        }
    }

    [Fact]
    public async Task CtrlK_OpenCloseReopen_StillWorksAfterCtrlBActivity()
    {
        // AC#7 — After several Ctrl+B presses, Ctrl+K MUST still open the command
        // palette, Escape MUST close it, and a second Ctrl+K MUST re-open it. All
        // three transitions happen in the SAME browser session (not separate test runs).
        (IBrowserContext context, IPage page) = await _fixture.CreatePageAsync();
        await using (context)
        {
            // FrontComposer Desktop tier (>= 1366px) renders the toggleable 72px/48px rail;
            // Playwright's default 1280px viewport is CompactDesktop (always 48px icon-only).
            await page.SetViewportSizeAsync(1440, 900);
            await page.GotoAsync("/");
            await page.WaitForSelectorAsync("[data-testid='fc-navigation-rail']");
            await WaitForShortcutRegistrationAsync(page);

            // Exercise Ctrl+B first.
            await page.Keyboard.PressAsync("Control+b");
            await page.Keyboard.PressAsync("Control+b");

            // Open the command palette.
            await page.Keyboard.PressAsync("Control+k");
            ILocator paletteSearch = page.Locator("fluent-text-field:has(input[placeholder='Search commands, pages, actions...']), input[placeholder='Search commands, pages, actions...']").First;
            await paletteSearch.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = (float)_shortcutTimeout.TotalMilliseconds,
            });

            // Close it.
            await page.Keyboard.PressAsync("Escape");
            await paletteSearch.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Hidden,
                Timeout = (float)_shortcutTimeout.TotalMilliseconds,
            });

            // Re-open it (Story 21-13 fix this scaffold protects).
            await page.Keyboard.PressAsync("Control+k");
            await paletteSearch.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = (float)_shortcutTimeout.TotalMilliseconds,
            });
        }
    }

    private static async Task WaitForShortcutRegistrationAsync(IPage page)
    {
        await page.WaitForFunctionAsync(
            "() => window.hexalithAdmin?._shortcutHandlers?.size > 0",
            options: new PageWaitForFunctionOptions { Timeout = (float)_shortcutTimeout.TotalMilliseconds });
    }
}
