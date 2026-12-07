namespace Hexalith.EventStore.Aspire;

/// <summary>
/// Classifies a local DAPR placement or scheduler endpoint by runtime mode.
/// </summary>
internal enum LocalDaprRuntimeMode
{
    /// <summary>
    /// A custom or non-loopback endpoint that does not map to a default local runtime port.
    /// </summary>
    Custom = 0,

    /// <summary>
    /// The containerized <c>dapr init</c> runtime ports (<c>6050</c>/<c>6060</c>).
    /// </summary>
    Containerized = 1,

    /// <summary>
    /// The native self-hosted <c>dapr init --slim</c> runtime ports (<c>50005</c>/<c>50006</c>).
    /// </summary>
    Native = 2,
}
