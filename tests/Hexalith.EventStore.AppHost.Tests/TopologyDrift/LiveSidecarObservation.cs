namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Captures verified runtime observations collected from a live local <c>daprd</c> sidecar process.
/// </summary>
/// <param name="AppId">The observed Dapr <c>id</c> reported by <c>/v1.0/metadata</c>.</param>
/// <param name="RuntimeVersion">The observed Dapr runtime version reported by <c>/v1.0/metadata</c>.</param>
/// <param name="EffectiveArgs">The sanitized effective CLI arguments passed to <c>daprd</c>.</param>
/// <param name="LoadedComponents">The exact component names mapped to <c>type/version</c> from <c>/v1.0/metadata</c>.</param>
/// <param name="LoadedSubscriptions">The normalized subscriptions reported by <c>/v1.0/metadata</c>.</param>
/// <param name="AppHealthEndpointVerified">Whether <c>daprd</c> actively probed the app's <c>/alive</c> endpoint and reported healthy.</param>
/// <param name="ResiliencyLoaded">Whether <c>daprd</c> logged successful resiliency configuration loading.</param>
/// <param name="SanitizedLogs">Bounded, sanitized excerpt of sidecar logs.</param>
public sealed record LiveSidecarObservation(
    string AppId,
    string RuntimeVersion,
    IReadOnlyList<string> EffectiveArgs,
    IReadOnlyDictionary<string, string> LoadedComponents,
    IReadOnlyList<SubscriptionTopologyEntry> LoadedSubscriptions,
    bool AppHealthEndpointVerified,
    bool ResiliencyLoaded,
    string SanitizedLogs)
{
    /// <summary>Gets launch-time SHA-256 digests of selected YAML files by basename.</summary>
    public IReadOnlyDictionary<string, string> InputDigests { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
}
