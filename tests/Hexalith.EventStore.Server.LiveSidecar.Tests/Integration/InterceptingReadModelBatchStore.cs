using Hexalith.EventStore.Client.Projections;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Forwards all calls to a real <see cref="DaprReadModelStore"/> while optionally injecting a competing sidecar write immediately before <see cref="ExecuteAsync"/> hits PostgreSQL.</summary>
internal sealed class InterceptingReadModelBatchStore(DaprReadModelStore inner) : IReadModelStore, IReadModelBatchStore
{
    /// <summary>Gets or sets a one-shot or repeatable callback executed right before forwarding <see cref="ExecuteAsync"/> to the real Dapr sidecar.</summary>
    public Func<ReadModelBatch, CancellationToken, Task>? BeforeExecuteBatchAsync { get; set; }

    /// <inheritdoc/>
    public Task<ReadModelEntry<TValue>> GetAsync<TValue>(
        string storeName,
        string key,
        CancellationToken cancellationToken = default)
        where TValue : class
        => inner.GetAsync<TValue>(storeName, key, cancellationToken);

    /// <inheritdoc/>
    public Task SaveAsync<TValue>(
        string storeName,
        string key,
        TValue value,
        CancellationToken cancellationToken = default)
        where TValue : class
        => inner.SaveAsync(storeName, key, value, cancellationToken);

    /// <inheritdoc/>
    public Task<bool> TrySaveAsync<TValue>(
        string storeName,
        string key,
        TValue value,
        string etag,
        CancellationToken cancellationToken = default)
        where TValue : class
        => inner.TrySaveAsync(storeName, key, value, etag, cancellationToken);

    /// <inheritdoc/>
    public ReadModelBatchStoreProfile GetStoreProfile(string storeName)
        => inner.GetStoreProfile(storeName);

    /// <inheritdoc/>
    public void ValidateBatch(ReadModelBatch batch)
        => inner.ValidateBatch(batch);

    /// <inheritdoc/>
    public async Task<ReadModelBatchResult> ExecuteAsync(
        ReadModelBatch batch,
        CancellationToken cancellationToken = default)
    {
        if (BeforeExecuteBatchAsync is { } hook)
        {
            await hook(batch, cancellationToken).ConfigureAwait(false);
        }

        return await inner.ExecuteAsync(batch, cancellationToken).ConfigureAwait(false);
    }
}
