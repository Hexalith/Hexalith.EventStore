namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Actual gateway controller, SDK domain host and source-generated API host share one Development activation with mutual TLS.</summary>
[Trait("Category", "LiveSidecar")]
public sealed class MutualTlsRouteCatalogHostedLiveTests
{
    /// <summary>Verifies hosted targets and protected Dapr readback across prepare, commit, and rollback with mutual TLS.</summary>
    [Fact]
    public Task HostedTargetsAndProtectedDaprReadbackAgreeAcrossPrepareCommitAndRollbackWithMutualTls()
        => RouteCatalogHostedLiveTests.RunHostedTargetsAndProtectedDaprReadbackAsync(mutualTls: true);
}
