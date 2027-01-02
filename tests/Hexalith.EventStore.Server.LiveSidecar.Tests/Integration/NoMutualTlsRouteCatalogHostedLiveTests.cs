namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Actual gateway controller, SDK domain host and source-generated API host share one Development activation without mutual TLS.</summary>
[Trait("Category", "LiveSidecar")]
public sealed class NoMutualTlsRouteCatalogHostedLiveTests
{
    /// <summary>Verifies hosted targets and protected Dapr readback across prepare, commit, and rollback without mutual TLS.</summary>
    [Fact]
    public Task HostedTargetsAndProtectedDaprReadbackAgreeAcrossPrepareCommitAndRollbackWithoutMutualTls()
        => RouteCatalogHostedLiveTests.RunHostedTargetsAndProtectedDaprReadbackAsync(mutualTls: false);
}
