using Hexalith.FrontComposer.Contracts.Registration;

namespace Hexalith.EventStore.Admin.UI.Routing;

/// <summary>
/// Registers the sole Event Store Admin module (<c>event-store-admin</c>) with FrontComposer.
/// </summary>
public static class EventStoreAdminDomainRegistration {
    /// <summary>The canonical FrontComposer bounded-context / module identifier.</summary>
    public const string ModuleId = "event-store-admin";

    /// <summary>The canonical visible module label.</summary>
    public const string ModuleName = "Event Store Admin";

    /// <summary>The FrontComposer icon key used on the navigation rail tile.</summary>
    public const string ModuleIcon = "Regular.Size20.Apps";

    /// <summary>
    /// Gets the single <see cref="DomainManifest"/> registered by <c>Hexalith.EventStore.Admin.UI</c>.
    /// </summary>
    public static DomainManifest Manifest { get; } = new(
        ModuleName,
        ModuleId,
        [],
        [],
        Icon: ModuleIcon) {
        FullPageCommands = [],
    };

    /// <summary>
    /// Registers the <c>event-store-admin</c> manifest and its single root navigation binding
    /// so the module rail tile stays selected across every canonical flat tab and child route.
    /// </summary>
    /// <param name="registry">The FrontComposer domain registry.</param>
    public static void RegisterDomain(IFrontComposerRegistry registry) {
        ArgumentNullException.ThrowIfNull(registry);

        registry.RegisterDomain(Manifest);
        registry.AddNavEntry(new FrontComposerNavEntry(
            ModuleId,
            ModuleName,
            "/",
            Order: 0,
            Icon: ModuleIcon));
    }
}
