namespace Hexalith.EventStore.DomainService.Tests;

public abstract partial class DomainPartitionedSharedProjectionRebuildTestBase
{
    /// <summary>Matches the existing Folders buffered-owner, streamed-output SDK contract.</summary>
    private sealed class OutputOnlyPartitionedHandler : PartitionedHandler, IAsyncDomainSharedProjectionStreamingRebuildHandler;
}
