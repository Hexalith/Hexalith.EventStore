using Hexalith.EventStore.Client.Projections;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Client.Tests.Projections;

/// <summary>
/// Delegates reads and coordinated batches to the real <see cref="DaprReadModelStore"/> and
/// <see cref="ReadModelBatchProtocol"/> while capturing constructed batches, pointer read counts,
/// and deterministic interleaving hooks.
/// </summary>
/// <param name="client">The backing recording DAPR client.</param>
/// <param name="options">The batch options and deterministic clock shared with the coordinator.</param>
internal sealed class CopyOnWriteRaceReadModelStore(
    RecordingDaprClient client,
    ReadModelBatchOptions options) : IReadModelStore, IReadModelBatchStore
{
    private readonly DaprReadModelStore _inner = new(client, Options.Create(options), NullLogger<DaprReadModelStore>.Instance);
    private readonly List<CopyOnWriteBatchExecutionRecord> _executions = [];
    private readonly Dictionary<string, int> _pointerReadCounts = new(StringComparer.Ordinal);

    /// <summary>Gets the ordered batch executions issued through this store wrapper.</summary>
    public IReadOnlyList<CopyOnWriteBatchExecutionRecord> Executions => _executions;

    /// <summary>Gets the number of <see cref="SharedProjectionCopyOnWritePointer"/> reads recorded per key.</summary>
    public IReadOnlyDictionary<string, int> PointerReadCounts => _pointerReadCounts;

    /// <summary>Gets or sets a hook invoked right after a pointer lookup returns absent.</summary>
    public Func<string, CancellationToken, Task>? OnMissingPointerReadAsync { get; set; }

    /// <summary>Gets or sets a hook invoked before executing a constructed batch through the protocol.</summary>
    public Func<ReadModelBatch, CancellationToken, Task>? BeforeExecuteAsync { get; set; }

    /// <summary>Gets or sets an optional protocol fault injector for deterministic phase pauses.</summary>
    public IReadModelBatchFaultInjector? FaultInjector { get; set; }

    /// <inheritdoc />
    public async Task<ReadModelEntry<TValue>> GetAsync<TValue>(
        string storeName,
        string key,
        CancellationToken cancellationToken = default)
        where TValue : class
    {
        if (typeof(TValue) == typeof(SharedProjectionCopyOnWritePointer))
        {
            _pointerReadCounts[key] = _pointerReadCounts.GetValueOrDefault(key) + 1;
        }

        ReadModelEntry<TValue> entry = await _inner.GetAsync<TValue>(storeName, key, cancellationToken).ConfigureAwait(false);
        if (typeof(TValue) == typeof(SharedProjectionCopyOnWritePointer)
            && entry.Value is null
            && OnMissingPointerReadAsync is { } onMissing)
        {
            await onMissing(key, cancellationToken).ConfigureAwait(false);
        }

        return entry;
    }

    /// <inheritdoc />
    public Task<ReadModelEntry<TValue>> GetCompactedAsync<TValue>(
        string storeName,
        string key,
        CancellationToken cancellationToken = default)
        where TValue : class =>
        _inner.GetCompactedAsync<TValue>(storeName, key, cancellationToken);

    /// <inheritdoc />
    public Task SaveAsync<TValue>(
        string storeName,
        string key,
        TValue value,
        CancellationToken cancellationToken = default)
        where TValue : class =>
        _inner.SaveAsync(storeName, key, value, cancellationToken);

    /// <inheritdoc />
    public Task<bool> TrySaveAsync<TValue>(
        string storeName,
        string key,
        TValue value,
        string etag,
        CancellationToken cancellationToken = default)
        where TValue : class =>
        _inner.TrySaveAsync(storeName, key, value, etag, cancellationToken);

    /// <inheritdoc />
    public void ValidateBatch(ReadModelBatch batch) => _inner.ValidateBatch(batch);

    /// <inheritdoc />
    public async Task<ReadModelBatchResult> ExecuteAsync(
        ReadModelBatch batch,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (BeforeExecuteAsync is { } beforeExecute)
        {
            await beforeExecute(batch, cancellationToken).ConfigureAwait(false);
        }

        string fingerprint = ReadModelBatchFingerprint.Compute(batch);
        var accessor = new DaprReadModelBatchStateAccessor(client, batch.Scope.StoreName);
        var protocol = new ReadModelBatchProtocol(accessor, options, NullLogger.Instance);
        ReadModelBatchResult result = await protocol.ExecuteAsync(batch, FaultInjector, cancellationToken).ConfigureAwait(false);
        _executions.Add(new CopyOnWriteBatchExecutionRecord(batch, fingerprint, result));
        return result;
    }
}
