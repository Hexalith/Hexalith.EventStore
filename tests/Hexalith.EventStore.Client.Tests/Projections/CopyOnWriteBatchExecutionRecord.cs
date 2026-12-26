using Hexalith.EventStore.Client.Projections;

namespace Hexalith.EventStore.Client.Tests.Projections;

/// <summary>Captures one real batch execution issued by a coordinator during copy-on-write race verification.</summary>
/// <param name="Batch">The exact immutable batch constructed by the coordinator.</param>
/// <param name="Fingerprint">The versioned canonical fingerprint of <paramref name="Batch"/>.</param>
/// <param name="Result">The protocol execution outcome returned by the store.</param>
internal sealed record CopyOnWriteBatchExecutionRecord(
    ReadModelBatch Batch,
    string Fingerprint,
    ReadModelBatchResult Result);
