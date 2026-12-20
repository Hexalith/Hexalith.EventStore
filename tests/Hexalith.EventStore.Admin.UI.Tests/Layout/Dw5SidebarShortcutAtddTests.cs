using Bunit;

using Fluxor;

using Hexalith.FrontComposer.Contracts.Shortcuts;
using Hexalith.FrontComposer.Shell.State.Navigation;

using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Hexalith.EventStore.Admin.UI.Tests.Layout;

/// <summary>
/// Regression tests verifying keyboard shortcut dispatch (<c>Ctrl+B</c> rail toggle and single-owner
/// <c>Ctrl+K</c> / <c>Meta+K</c> command palette) on the Blazor renderer synchronization context under
/// <c>FrontComposerShell</c>.
/// </summary>
public class Dw5SidebarShortcutAtddTests : AdminUITestContext {
    [Fact]
    public async Task OnToggleSidebarShortcut_FlipsFrontComposerRailCollapseStateOnRendererContext() {
        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Body")));

        IState<FrontComposerNavigationState> navState = Services.GetRequiredService<IState<FrontComposerNavigationState>>();
        bool initialCollapsed = navState.Value.SidebarCollapsed;

        await cut.InvokeAsync(cut.Instance.OnToggleSidebarShortcut);
        navState.Value.SidebarCollapsed.ShouldBe(!initialCollapsed);

        await cut.InvokeAsync(cut.Instance.OnToggleSidebarShortcut);
        navState.Value.SidebarCollapsed.ShouldBe(initialCollapsed);
    }

    [Fact]
    public async Task OnCommandPaletteShortcut_OpensEventStorePaletteWithForceFlag() {
        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Body")));

        IRenderedComponent<Hexalith.EventStore.Admin.UI.Components.CommandPalette> palette =
            cut.FindComponent<Hexalith.EventStore.Admin.UI.Components.CommandPalette>();

        await Should.NotThrowAsync(async () =>
            await cut.InvokeAsync(() => cut.Instance.OnCommandPaletteShortcut()));

        System.Reflection.FieldInfo? isOpenField = typeof(Hexalith.EventStore.Admin.UI.Components.CommandPalette)
            .GetField("_isOpen", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        _ = isOpenField.ShouldNotBeNull();

        ((bool)isOpenField!.GetValue(palette.Instance)!).ShouldBeTrue();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ShortcutService_CtrlKAndMetaK_RouteExclusivelyToEventStoreCommandPalette(bool ctrlKey, bool metaKey) {
        IRenderedComponent<Hexalith.EventStore.Admin.UI.Layout.MainLayout> cut = Render<Hexalith.EventStore.Admin.UI.Layout.MainLayout>(
            parameters => parameters.Add(p => p.Body, builder => builder.AddContent(0, "Body")));

        IShortcutService shortcuts = Services.GetRequiredService<IShortcutService>();
        IRenderedComponent<Hexalith.EventStore.Admin.UI.Components.CommandPalette> palette =
            cut.FindComponent<Hexalith.EventStore.Admin.UI.Components.CommandPalette>();

        bool handled = await cut.InvokeAsync(() => shortcuts.TryInvokeAsync(new KeyboardEventArgs {
            Key = "k",
            CtrlKey = ctrlKey,
            MetaKey = metaKey,
        }));

        handled.ShouldBeTrue();

        System.Reflection.FieldInfo? isOpenField = typeof(Hexalith.EventStore.Admin.UI.Components.CommandPalette)
            .GetField("_isOpen", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        ((bool)isOpenField!.GetValue(palette.Instance)!).ShouldBeTrue();

        // FrontComposer's built-in FcCommandPalette must never open on Ctrl+K/Meta+K.
        IState<Hexalith.FrontComposer.Shell.State.CommandPalette.FrontComposerCommandPaletteState> fcPaletteState =
            Services.GetRequiredService<IState<Hexalith.FrontComposer.Shell.State.CommandPalette.FrontComposerCommandPaletteState>>();
        fcPaletteState.Value.IsOpen.ShouldBeFalse();
    }
}
