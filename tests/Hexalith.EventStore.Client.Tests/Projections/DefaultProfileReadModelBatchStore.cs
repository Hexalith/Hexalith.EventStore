using Hexalith.EventStore.Client.Projections;

namespace Hexalith.EventStore.Client.Tests.Projections;

/// <summary>Minimal <see cref="IReadModelBatchStore"/> implementation used to verify default interface members.</summary>
internal sealed class DefaultProfileReadModelBatchStore : IReadModelBatchStore
{
    /// <inheritdoc/>
    public Task<ReadModelBatchResult> ExecuteAsync(
        ReadModelBatch batch,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
}
