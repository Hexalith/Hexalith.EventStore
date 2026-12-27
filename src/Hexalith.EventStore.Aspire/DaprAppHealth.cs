using CommunityToolkit.Aspire.Hosting.Dapr;

namespace Hexalith.EventStore.Aspire;

/// <summary>Applies the HTTP polling contract to inbound Dapr receivers only.</summary>
internal static class DaprAppHealth
{
    /// <summary>Probes process liveness independently of sidecar-dependent readiness.</summary>
    internal static DaprSidecarOptions Receiver(DaprSidecarOptions options, string path = "/alive")
        => options with
        {
            AppProtocol = "http",
            EnableAppHealthCheck = true,
            AppHealthCheckPath = path,
            AppHealthProbeInterval = 5,
            AppHealthProbeTimeout = 500,
            AppHealthThreshold = 3,
        };
}
