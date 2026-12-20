using Hexalith.FrontComposer.Contracts.Registration;

namespace Hexalith.EventStore.Admin.UI.Tests.Governance;

/// <summary>
/// Test double capturing domain manifests and navigation entries registered with FrontComposer.
/// </summary>
internal sealed class CapturingFrontComposerRegistry : IFrontComposerRegistry, IFrontComposerNavEntryRegistry {
    public List<DomainManifest> Manifests { get; } = [];

    public List<FrontComposerNavEntry> NavEntries { get; } = [];

    public void RegisterDomain(DomainManifest manifest) => Manifests.Add(manifest);

    public IReadOnlyList<DomainManifest> GetManifests() => Manifests;

    public DomainManifest? GetManifest(string boundedContext)
        => Manifests.FirstOrDefault(m => string.Equals(m.BoundedContext, boundedContext, StringComparison.OrdinalIgnoreCase));

    public void AddNavGroup(string boundedContext, string title) { }

    public void AddNavEntry(FrontComposerNavEntry entry) => NavEntries.Add(entry);

    public IReadOnlyList<FrontComposerNavEntry> GetNavEntries() => NavEntries;
}
