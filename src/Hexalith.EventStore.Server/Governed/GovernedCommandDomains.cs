namespace Hexalith.EventStore.Server.Governed;

/// <summary>Startup-only domain isolation. A bound owner failure never makes a configured domain ordinary.</summary>
internal sealed class GovernedCommandDomains(IEnumerable<string> domains)
{
    internal const string Section = "EventStore:GovernedCommandDomains";
    private readonly HashSet<string> _domains = new(domains, StringComparer.OrdinalIgnoreCase);
    internal bool HasDomains => _domains.Count > 0;
    internal bool Contains(string domain) => _domains.Contains(domain);
}
