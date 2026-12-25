namespace Hexalith.EventStore.Server.Projections;

/// <summary>Provider-owned source inventory and independent, locally verifiable operating authority.</summary>
public interface ISharedProjectionCoverageSource
{
    /// <summary>
    /// Returns only independently authenticated, current evidence for a complete store scan
    /// and enforced registration on every writer, including restore and erasure. Return null
    /// for stale, revoked, incomplete or unverifiable evidence. No external I/O inside an actor turn.
    /// </summary>
    SharedProjectionCoverageGrant? GetCurrent(SharedProjectionSourceScope scope);

    /// <summary>
    /// Streams every aggregate metadata key at the grant's frozen authoritative store cut.
    /// Strip provider prefixes only. Reject lost fences, incomplete pages and ambiguous stores.
    /// This is called by the installation operator outside an actor turn.
    /// </summary>
    IAsyncEnumerable<string> ScanMetadataKeysAsync(SharedProjectionCoverageGrant grant, CancellationToken cancellationToken);
}
