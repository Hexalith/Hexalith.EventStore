namespace Hexalith.EventStore.Server.Configuration;

/// <summary>
/// Transport options for projection change notifications.
/// </summary>
public enum ProjectionChangeTransport
{
    /// <summary>
    /// Retired transport. Retained for compatibility. Configure <see cref="Direct"/> instead.
    /// </summary>
    PubSub,

    /// <summary>
    /// Invoke the ETag actor directly via actor proxy in the local process.
    /// </summary>
    Direct,
}
