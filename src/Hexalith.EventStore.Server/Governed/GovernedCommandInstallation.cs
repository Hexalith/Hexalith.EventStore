namespace Hexalith.EventStore.Server.Governed;

/// <summary>Independent live attestation of the exact fresh tenant installation and exclusive writer cohort.</summary>
/// <param name="Tenant">The exact tenant.</param>
/// <param name="InstallationId">Stable namespace identity across owner restarts.</param>
/// <param name="Component">The dedicated non-actor state component.</param>
/// <param name="SidecarAppId">The sole authorized sidecar app.</param>
/// <param name="Fence">The current, storage-anchored writer cohort fence.</param>
/// <param name="DaprRuntimeVersion">Exact qualified sidecar runtime metadata.</param>
/// <param name="ValidUntil">The authorization's exclusive UTC expiry.</param>
public sealed record GovernedCommandInstallation(string Tenant, string InstallationId, string Component,
    string SidecarAppId, string Fence, string DaprRuntimeVersion, DateTimeOffset ValidUntil);
