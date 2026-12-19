namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Classifies whether an inventoried secret is consumed only at sidecar/component startup
/// or retrieved at runtime through the DAPR Secrets API.
/// </summary>
public enum SecretLifecycle
{
    /// <summary>
    /// Loaded at sidecar or component initialization; rotation requires a controlled sidecar rollout.
    /// </summary>
    StartupOnly = 0,

    /// <summary>
    /// Retrieved at runtime through the DAPR Secrets API with bounded in-memory caching and generation acknowledgement.
    /// </summary>
    RuntimeRequired = 1,
}
