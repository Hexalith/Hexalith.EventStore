using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

using Hexalith.EventStore.Client.Projections;

using Microsoft.Extensions.Logging.Abstractions;

namespace Hexalith.EventStore.Testing.Fakes;

/// <summary>
/// In-memory test double for <see cref="IReadModelStore"/> and the additive
/// <see cref="IReadModelBatchStore"/> / <see cref="IReadModelBatchStagingStore"/> protocols with
/// realistic ETag / first-write-wins semantics, so both the
/// optimistic-concurrency retry loop in <see cref="ReadModelWritePolicy"/> and the coordinated batch
/// protocol can be exercised without a DAPR sidecar.
/// </summary>
/// <remarks>
/// <para>
/// Values are round-tripped through JSON on read and write to mimic DAPR serialization (no reference
/// aliasing between the stored value and what callers mutate). Batches run the exact same protocol engine
/// as the DAPR adapter over an in-memory byte accessor, so the fake models durable marker/envelope
/// transitions rather than faking atomicity — its observable outcomes match production for the same
/// scenario.
/// </para>
/// <para>
/// Use <see cref="ConcurrentWriteBeforeTrySave"/> / <see cref="ConcurrentWriteBeforeTryErase"/> to inject a
/// competing single-key write, <see cref="BatchOptions"/> to select per-store profiles and limits, and
/// <see cref="BatchFaultHook"/> to force a crash, cancellation, or partial progress at an exact batch
/// protocol phase.
/// </para>
/// </remarks>
public sealed class InMemoryReadModelStore : IReadModelStore, IReadModelExpiringStore, IReadModelBulkStore, IReadModelBatchStore, IReadModelBatchStagingStore, IReadModelConditionalEraser, IReadModelPendingBatchRecoveryStore, IReadModelRecoveryScopeStore, IReadModelOwnerProofStore {
    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web);

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private long _etagSequence;

    /// <summary>
    /// Gets or sets a callback invoked at the start of every <see cref="TrySaveAsync{TValue}"/> call,
    /// before the ETag is compared. Use it to simulate a concurrent writer (e.g. by calling
    /// <see cref="SeedRaw"/>) and then clear it so the subsequent retry succeeds.
    /// </summary>
    public Action? ConcurrentWriteBeforeTrySave { get; set; }

    /// <summary>
    /// Gets or sets a callback invoked at the start of every <see cref="TryEraseAsync"/> call,
    /// before the ETag is compared. Use it to simulate a concurrent writer or a deterministic
    /// partial failure, then clear it so a subsequent retry can succeed.
    /// </summary>
    public Action? ConcurrentWriteBeforeTryErase { get; set; }

    /// <summary>Gets the coordinated-batch options and per-store profiles used by <see cref="ExecuteAsync"/>.</summary>
    public ReadModelBatchOptions BatchOptions { get; } = new();

    /// <summary>
    /// Gets or sets a deterministic batch fault hook invoked at each protocol phase. Throw from it to
    /// simulate a crash/transport failure, or cancel to simulate post-dispatch cancellation.
    /// </summary>
    public Func<ReadModelBatchPhase, int, CancellationToken, Task>? BatchFaultHook { get; set; }

    /// <summary>Gets the retention period supplied to the most recent expiring write.</summary>
    public TimeSpan? LastTimeToLive { get; private set; }

    /// <summary>Gets the number of stored keys across all stores (including batch markers/envelopes).</summary>
    public int Count => _entries.Count;

    /// <inheritdoc/>
    public async Task<ReadModelEntry<TValue>> GetAsync<TValue>(
        string storeName,
        string key,
        CancellationToken cancellationToken = default)
        where TValue : class {
        ArgumentException.ThrowIfNullOrWhiteSpace(storeName);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        cancellationToken.ThrowIfCancellationRequested();

        var accessor = new InMemoryBatchAccessor(this, storeName);
        RawStateEntry visible = await ReadModelBatchProtocol
            .ResolveVisibleAsync(accessor, key, cancellationToken, BatchOptions.TimeProvider)
            .ConfigureAwait(false);
        return visible.Exists
            ? new ReadModelEntry<TValue>(Deserialize<TValue>(visible.Value), visible.ETag) { ExpiresAtUtc = visible.ExpiresAtUtc }
            : new ReadModelEntry<TValue>(null, null) { ExpiresAtUtc = visible.ExpiresAtUtc };
    }

    /// <inheritdoc/>
    public async Task<ReadModelEntry<TValue>> GetCompactedAsync<TValue>(string storeName, string key,
        CancellationToken cancellationToken = default) where TValue : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storeName);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var accessor = new InMemoryBatchAccessor(this, storeName);
        RawStateEntry entry = await ReadModelBatchProtocol.ReadCompactedAsync(accessor, key,
            cancellationToken, BatchOptions.TimeProvider).ConfigureAwait(false);
        return entry.Exists ? new(Deserialize<TValue>(entry.Value), entry.ETag) { ExpiresAtUtc = entry.ExpiresAtUtc }
            : new(null, null) { ExpiresAtUtc = entry.ExpiresAtUtc };
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ReadModelBulkEntry<TValue>>> GetManyAsync<TValue>(
        string storeName,
        IReadOnlyList<string> keys,
        int parallelism,
        CancellationToken cancellationToken = default)
        where TValue : class {
        ArgumentException.ThrowIfNullOrWhiteSpace(storeName);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(parallelism);
        if (keys.Any(string.IsNullOrWhiteSpace)
            || keys.Distinct(StringComparer.Ordinal).Count() != keys.Count) {
            throw new ArgumentException("Bulk read-model keys must be distinct and non-empty.", nameof(keys));
        }

        var entries = new List<ReadModelBulkEntry<TValue>>(keys.Count);
        foreach (string key in keys) {
            ReadModelEntry<TValue> entry = await GetAsync<TValue>(storeName, key, cancellationToken).ConfigureAwait(false);
            entries.Add(new ReadModelBulkEntry<TValue>(key, entry.Value, entry.ETag));
        }

        return entries;
    }

    /// <inheritdoc/>
    public Task SaveAsync<TValue>(
        string storeName,
        string key,
        TValue value,
        CancellationToken cancellationToken = default)
        where TValue : class {
        ArgumentException.ThrowIfNullOrWhiteSpace(storeName);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);
        cancellationToken.ThrowIfCancellationRequested();

        WriteUnconditionally(storeName, key, value);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<bool> TrySaveAsync<TValue>(
        string storeName,
        string key,
        TValue value,
        string etag,
        CancellationToken cancellationToken = default)
        where TValue : class {
        ArgumentException.ThrowIfNullOrWhiteSpace(storeName);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(etag);
        cancellationToken.ThrowIfCancellationRequested();

        string composite = Compose(storeName, key);
        if (etag.Length == 0 && _entries.TryGetValue(composite, out Entry? observed)
            && ReadModelBatchExpiringValue.IsExpiring(observed.Bytes.AsSpan())
            && !ReadModelBatchExpiringValue.Resolve(new RawStateEntry(true, observed.Bytes, observed.ETag), BatchOptions.TimeProvider).Exists)
            etag = observed.ETag;
        ConcurrentWriteBeforeTrySave?.Invoke();

        if (!MatchesETag(composite, etag)) {
            return Task.FromResult(false);
        }

        // Serialization can invoke application code. Only the ETag check and
        // publication belong in the same critical section as the batch accessor.
        byte[] bytes = Serialize(value);
        lock (_gate) {
            if (!MatchesETag(composite, etag)) {
                return Task.FromResult(false);
            }

            _entries[composite] = new Entry(bytes, NextETag());
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc/>
    public Task<bool> TrySaveWithTimeToLiveAsync<TValue>(
        string storeName,
        string key,
        TValue value,
        string etag,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default)
        where TValue : class {
        if (timeToLive <= TimeSpan.Zero) {
            throw new ArgumentOutOfRangeException(nameof(timeToLive), "Time-to-live must be greater than zero.");
        }

        LastTimeToLive = timeToLive;
        return TrySaveAsync(storeName, key, value, etag, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<bool> TryEraseAsync(
        string storeName,
        string key,
        string etag,
        CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(storeName);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(etag);
        cancellationToken.ThrowIfCancellationRequested();

        ConcurrentWriteBeforeTryErase?.Invoke();

        string composite = Compose(storeName, key);
        lock (_gate) {
            if (!_entries.TryGetValue(composite, out Entry? current)) {
                return Task.FromResult(true);
            }

            if (!string.Equals(current.ETag, etag, StringComparison.Ordinal)) {
                return Task.FromResult(false);
            }

            return Task.FromResult(_entries.TryRemove(composite, out _));
        }
    }

    /// <inheritdoc/>
    public async Task<(bool Present, string Etag)> TryReadEtagAsync(
        string storeName,
        string key,
        CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(storeName);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        cancellationToken.ThrowIfCancellationRequested();

        RawStateEntry visible = await ReadModelBatchProtocol.ResolveVisibleAsync(
            new InMemoryBatchAccessor(this, storeName), key, cancellationToken, BatchOptions.TimeProvider).ConfigureAwait(false);
        return visible.Exists ? (true, visible.ETag) : (false, string.Empty);
    }

    /// <inheritdoc/>
    public ReadModelBatchStoreProfile GetStoreProfile(string storeName) => BatchOptions.GetProfile(storeName);

    /// <inheritdoc/>
    public void ValidateBatch(ReadModelBatch batch) => ReadModelBatchValidation.Validate(batch, BatchOptions);

    /// <inheritdoc/>
    public async Task<ReadModelBatchResult> ExecuteAsync(
        ReadModelBatch batch,
        CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(batch);

        var accessor = new InMemoryBatchAccessor(this, batch.Scope.StoreName);
        IReadModelBatchFaultInjector? injector = BatchFaultHook is null
            ? null
            : new DelegateFaultInjector(BatchFaultHook);
        var protocol = new ReadModelBatchProtocol(accessor, BatchOptions, NullLogger.Instance);
        return await protocol.ExecuteAsync(batch, injector, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<ReadModelPendingBatchRecoveryResult> RecoverPendingAsync(ReadModelBatchScope scope, string key,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return ReadModelPendingBatchRecovery.RecoverAsync(new InMemoryBatchAccessor(this, scope.StoreName), BatchOptions,
            NullLogger.Instance, scope, key, BatchFaultHook is null ? null : new DelegateFaultInjector(BatchFaultHook), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ReadModelPendingBatchRecoveryResult> RecoverNonExpiringPendingAsync(ReadModelBatchScope scope, string key,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return ReadModelPendingBatchRecovery.RecoverAsync(new InMemoryBatchAccessor(this, scope.StoreName), BatchOptions,
            NullLogger.Instance, scope, key, BatchFaultHook is null ? null : new DelegateFaultInjector(BatchFaultHook), cancellationToken, nonExpiringLegacy: true);
    }

    /// <inheritdoc/>
    public Task<ReadModelBatchStagingResult> PrepareRecoveryManifestAsync(ReadModelBatch batch, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(batch);
        return new ReadModelBatchProtocol(new InMemoryBatchAccessor(this, batch.Scope.StoreName), BatchOptions, NullLogger.Instance)
            .PrepareRecoveryManifestAsync(batch, BatchFaultHook is null ? null : new DelegateFaultInjector(BatchFaultHook), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ReadModelBatch?> ReadPreparedRecoveryBatchAsync(ReadModelBatchScope scope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return ReadModelBatchProtocol.ReadPreparedRecoveryBatchAsync(new InMemoryBatchAccessor(this, scope.StoreName), scope, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ReadModelBatchStagingResult> ReadRecoveryDecisionAsync(ReadModelBatchScope scope, string fingerprint, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return ReadModelBatchProtocol.ReadRecoveryDecisionAsync(new InMemoryBatchAccessor(this, scope.StoreName), scope, fingerprint, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ReadModelPendingBatchRecoveryResult> SettleRecoveryScopeAsync(ReadModelBatchScope scope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return ReadModelRecoveryDiscovery.SettleAsync(new InMemoryBatchAccessor(this, scope.StoreName), BatchOptions,
            NullLogger.Instance, scope, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ReadModelPendingBatchRecoveryResult> RetireRecoveryScopeAsync(ReadModelBatchScope scope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return ReadModelRecoveryDiscovery.RetireAsync(new InMemoryBatchAccessor(this, scope.StoreName), BatchOptions,
            NullLogger.Instance, scope, cancellationToken);
    }

    /// <inheritdoc/>
    public Task ReleaseRecoveryScopeAsync(ReadModelBatchScope scope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return ReadModelRecoveryDiscovery.ReleaseAsync(new InMemoryBatchAccessor(this, scope.StoreName), scope, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<Hexalith.EventStore.Contracts.Projections.ProjectionOwnerProofResult> ReadOwnerProofAsync(
        Hexalith.EventStore.Contracts.Projections.ProjectionOwnerProofRequest request, ReadModelOwnerProofBinding binding,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(binding);
        return ReadModelOwnerProofReader.ReadAsync(new InMemoryBatchAccessor(this, binding.StoreName), BatchOptions, request, binding, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ReadModelBatchStagingResult> StageAsync(
        ReadModelBatch batch,
        CancellationToken cancellationToken = default)
        => ExecuteStagingAsync(batch, ReadModelBatchStagingAction.Stage, cancellationToken);

    /// <inheritdoc/>
    public Task<ReadModelBatchStagingResult> CommitAsync(
        ReadModelBatch batch,
        CancellationToken cancellationToken = default)
        => ExecuteStagingAsync(batch, ReadModelBatchStagingAction.Commit, cancellationToken);

    /// <inheritdoc/>
    public Task<ReadModelBatchStagingResult> AbortAsync(
        ReadModelBatch batch,
        CancellationToken cancellationToken = default)
        => ExecuteStagingAsync(batch, ReadModelBatchStagingAction.Abort, cancellationToken);

    /// <inheritdoc/>
    public Task<ReadModelBatchStagingResult> VerifyAsync(
        ReadModelBatch batch,
        CancellationToken cancellationToken = default)
        => ExecuteStagingAsync(batch, ReadModelBatchStagingAction.Verify, cancellationToken);

    private async Task<ReadModelBatchStagingResult> ExecuteStagingAsync(
        ReadModelBatch batch,
        ReadModelBatchStagingAction action,
        CancellationToken cancellationToken) {
        ArgumentNullException.ThrowIfNull(batch);
        var accessor = new InMemoryBatchAccessor(this, batch.Scope.StoreName);
        IReadModelBatchFaultInjector? injector = BatchFaultHook is null
            ? null
            : new DelegateFaultInjector(BatchFaultHook);
        var protocol = new ReadModelBatchProtocol(accessor, BatchOptions, NullLogger.Instance);
        return action switch {
            ReadModelBatchStagingAction.Stage => await protocol.StageAsync(batch, injector, cancellationToken).ConfigureAwait(false),
            ReadModelBatchStagingAction.Commit => await protocol.CommitStagedAsync(batch, injector, cancellationToken).ConfigureAwait(false),
            ReadModelBatchStagingAction.Abort => await protocol.AbortStagedAsync(batch, injector, cancellationToken).ConfigureAwait(false),
            _ => await protocol.VerifyStagedAsync(batch, injector, cancellationToken).ConfigureAwait(false),
        };
    }

    /// <summary>
    /// Seeds a raw value directly (assigning a fresh ETag), bypassing concurrency checks. Useful as a
    /// concurrent-writer simulation from <see cref="ConcurrentWriteBeforeTrySave"/>.
    /// </summary>
    /// <typeparam name="TValue">The read-model type.</typeparam>
    /// <param name="storeName">The store name.</param>
    /// <param name="key">The state key.</param>
    /// <param name="value">The value to seed.</param>
    public void SeedRaw<TValue>(string storeName, string key, TValue value)
        where TValue : class {
        ArgumentNullException.ThrowIfNull(value);
        WriteUnconditionally(storeName, key, value);
    }

    /// <summary>
    /// Returns the final logical value for assertions, or <see langword="null"/> when absent or expired.
    /// Deadline wrappers use the configured batch clock. Pending batch envelopes remain hidden here;
    /// use <see cref="GetAsync{TValue}"/> for marker-gated reads or <see cref="SnapshotRaw"/> for physical bytes.
    /// </summary>
    /// <typeparam name="TValue">The read-model type.</typeparam>
    /// <param name="storeName">The store name.</param>
    /// <param name="key">The state key.</param>
    /// <returns>The stored value, or <see langword="null"/>.</returns>
    public TValue? Snapshot<TValue>(string storeName, string key)
        where TValue : class =>
        _entries.TryGetValue(Compose(storeName, key), out Entry? entry) && !ReadModelBatchEnvelope.IsEnvelope(entry.Bytes)
            && ReadModelBatchExpiringValue.Resolve(new RawStateEntry(true, entry.Bytes, entry.ETag), BatchOptions.TimeProvider) is { Exists: true } visible
            ? Deserialize<TValue>(visible.Value)
            : null;

    /// <summary>Copies physical persisted bytes for protocol assertions, including deadline wrappers and pending envelopes.</summary>
    public byte[]? SnapshotRaw(string storeName, string key)
        => _entries.TryGetValue(Compose(storeName, key), out Entry? entry) ? entry.Bytes.ToArray() : null;

    /// <summary>Copies every physical value in one store for persisted-content qualification.</summary>
    /// <param name="storeName">The exact store component.</param>
    /// <returns>A defensive logical-key-to-byte snapshot, including SDK private preparation state.</returns>
    public IReadOnlyDictionary<string, byte[]> SnapshotRawEntries(string storeName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storeName);
        string prefix = storeName + "\0";
        return _entries.Where(pair => pair.Key.StartsWith(prefix, StringComparison.Ordinal))
            .ToDictionary(pair => pair.Key[prefix.Length..], pair => pair.Value.Bytes.ToArray(), StringComparer.Ordinal);
    }

    /// <summary>Recreates a fresh store from exact serialized physical bytes, issuing fresh backend ETags.</summary>
    /// <param name="storeName">The empty target store component.</param>
    /// <param name="values">The complete defensive snapshot previously serialized by the test fixture.</param>
    public void ImportRawSnapshot(string storeName, IReadOnlyDictionary<string, byte[]> values)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storeName);
        ArgumentNullException.ThrowIfNull(values);
        foreach (var pair in values)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(pair.Key);
            ArgumentNullException.ThrowIfNull(pair.Value);
        }
        lock (_gate)
        {
            string prefix = storeName + "\0";
            if (_entries.Keys.Any(key => key.StartsWith(prefix, StringComparison.Ordinal)))
                throw new InvalidOperationException("Snapshot import requires an empty target store.");
            foreach (var pair in values) _entries[Compose(storeName, pair.Key)] = new(pair.Value.ToArray(), NextETag());
        }
    }

    /// <summary>Returns whether the raw stored bytes at a key are a pending batch envelope.</summary>
    /// <param name="storeName">The store name.</param>
    /// <param name="key">The state key.</param>
    /// <returns><see langword="true"/> when the key holds a batch envelope.</returns>
    public bool HasPendingEnvelope(string storeName, string key) =>
        _entries.TryGetValue(Compose(storeName, key), out Entry? entry) && ReadModelBatchEnvelope.IsEnvelope(entry.Bytes);

    private void WriteUnconditionally<TValue>(string storeName, string key, TValue value)
    {
        byte[] bytes = Serialize(value);
        lock (_gate) {
            _entries[Compose(storeName, key)] = new Entry(bytes, NextETag());
        }
    }

    private bool MatchesETag(string composite, string etag)
        => _entries.TryGetValue(composite, out Entry? current)
            ? string.Equals(current.ETag, etag, StringComparison.Ordinal)
            : etag.Length == 0;

    private static string Compose(string storeName, string key) => storeName + "\0" + key;

    private static byte[] Serialize<TValue>(TValue value) => JsonSerializer.SerializeToUtf8Bytes(value, s_json);

    private static TValue? Deserialize<TValue>(ReadOnlyMemory<byte> bytes)
        where TValue : class => JsonSerializer.Deserialize<TValue>(bytes.Span, s_json);

    private string NextETag() => Interlocked.Increment(ref _etagSequence).ToString(CultureInfo.InvariantCulture);

    private sealed record Entry(byte[] Bytes, string ETag);

    /// <summary>Raw byte-state accessor over the fake's dictionary for one store component.</summary>
    private sealed class InMemoryBatchAccessor(InMemoryReadModelStore store, string storeName)
        : IReadModelBatchStateAccessor {
        public bool SupportsTransaction => true;

        public Task<RawStateEntry> ReadAsync(string key, CancellationToken cancellationToken) {
            cancellationToken.ThrowIfCancellationRequested();
            string composite = Compose(storeName, key);
            return Task.FromResult(store._entries.TryGetValue(composite, out Entry? entry)
                ? new RawStateEntry(true, entry.Bytes, entry.ETag)
                : new RawStateEntry(false, ReadOnlyMemory<byte>.Empty, string.Empty));
        }

        public Task<bool> TryWriteAsync(string key, ReadOnlyMemory<byte> value, string expectedETag, CancellationToken cancellationToken) {
            cancellationToken.ThrowIfCancellationRequested();
            string composite = Compose(storeName, key);
            lock (store._gate) {
                bool exists = store._entries.TryGetValue(composite, out Entry? current);
                bool matches = exists
                    ? string.Equals(current!.ETag, expectedETag, StringComparison.Ordinal)
                    : expectedETag.Length == 0;
                if (!matches) {
                    return Task.FromResult(false);
                }

                store._entries[composite] = new Entry(value.ToArray(), store.NextETag());
                return Task.FromResult(true);
            }
        }

        public Task<bool> TryDeleteAsync(string key, string expectedETag, CancellationToken cancellationToken) {
            cancellationToken.ThrowIfCancellationRequested();
            string composite = Compose(storeName, key);
            lock (store._gate) {
                if (!store._entries.TryGetValue(composite, out Entry? current)
                    || !string.Equals(current.ETag, expectedETag, StringComparison.Ordinal)) {
                    return Task.FromResult(false);
                }

                bool removed = ((ICollection<KeyValuePair<string, Entry>>)store._entries)
                    .Remove(new KeyValuePair<string, Entry>(composite, current));
                return Task.FromResult(removed);
            }
        }

        public Task ExecuteTransactionAsync(IReadOnlyList<RawTransactionOperation> operations, CancellationToken cancellationToken) {
            cancellationToken.ThrowIfCancellationRequested();
            lock (store._gate) {
                // All-or-nothing: validate every first-write precondition before mutating.
                foreach (RawTransactionOperation operation in operations) {
                    if (!operation.FirstWrite) {
                        continue;
                    }

                    string composite = Compose(storeName, operation.Key);
                    bool exists = store._entries.TryGetValue(composite, out Entry? current);
                    bool matches = exists
                        ? string.Equals(current!.ETag, operation.ETag, StringComparison.Ordinal)
                        : operation.ETag.Length == 0;
                    if (!matches) {
                        throw new ReadModelBatchStoreException(
                            "In-memory state transaction rejected: first-write ETag precondition failed.");
                    }
                }

                foreach (RawTransactionOperation operation in operations) {
                    string composite = Compose(storeName, operation.Key);
                    if (operation.IsDelete) {
                        _ = store._entries.TryRemove(composite, out _);
                    }
                    else {
                        store._entries[composite] = new Entry(operation.Value.ToArray(), store.NextETag());
                    }
                }
            }

            return Task.CompletedTask;
        }
    }

    /// <summary>Adapts the public batch fault hook delegate to the internal injector interface.</summary>
    private sealed class DelegateFaultInjector(Func<ReadModelBatchPhase, int, CancellationToken, Task> hook)
        : IReadModelBatchFaultInjector {
        public Task InjectAsync(ReadModelBatchPhase phase, int ordinal, CancellationToken cancellationToken) =>
            hook(phase, ordinal, cancellationToken);
    }
}
