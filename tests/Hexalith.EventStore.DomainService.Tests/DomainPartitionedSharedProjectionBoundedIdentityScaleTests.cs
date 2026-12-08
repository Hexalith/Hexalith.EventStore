namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>
/// Isolated parallel class for the 32,769-event streamed bounded-identity rebuild case.
/// </summary>
public sealed class DomainPartitionedSharedProjectionBoundedIdentityScaleTests : DomainPartitionedSharedProjectionRebuildTestBase
{
    [Fact]
    public Task ProductionDispatcherRebuildsGrowsAndRebuildsCompleteOriginalOwner_Streamed32769()
        => AssertProductionDispatcherRebuildsGrowsAndRebuildsCompleteOriginalOwnerAsync(32_769, bufferedOwner: false);
}
