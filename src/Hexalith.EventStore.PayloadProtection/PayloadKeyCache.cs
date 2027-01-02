// Effective authority: eb45653553efe53ba83e6dd6c9796b47dfb6fb0bba0628ff95f6bc1b96b054c9; base sections 10.5-10.7 and 15; amendment section 3; approved review correction section 8.
using System.Security.Cryptography;
using Hexalith.EventStore.Contracts.Security;

namespace Hexalith.EventStore.PayloadProtection;

/// <summary>Bounds plaintext keys, coalesces unwraps, and owns all cached arrays. Admission requires a current external lease.</summary>
internal sealed class PayloadKeyCache : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly Dictionary<PayloadKeyCacheKey, LinkedListNode<(PayloadKeyCacheKey Key, PayloadKeyCacheEntry Entry)>> _entries = [];
    private readonly LinkedList<(PayloadKeyCacheKey Key, PayloadKeyCacheEntry Entry)> _order = new();
    private readonly Dictionary<PayloadKeyCacheKey, TaskCompletionSource<UnreadableProtectedDataReason?>> _flights = [];
    private readonly Dictionary<string, int> _scopeEntryCounts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _scopeFlightCounts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _active = new(StringComparer.Ordinal);
    private readonly HashSet<string> _blocked = new(StringComparer.Ordinal);
    private readonly HashSet<string> _blockedRoots = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _scopeRoots = new(StringComparer.Ordinal);
    private readonly List<TaskCompletionSource> _drainWaiters = [];
    private readonly CancellationTokenSource _shutdown = new();
    private readonly int _capacity;
    private readonly int _scopeMetadataLimit;
    private readonly TimeSpan _ttl;
    private readonly TimeProvider _clock;
    private readonly ISensitiveBufferObserver? _observer;
    private readonly ITimer _expiryTimer;
    private ulong _ordinal;
    private bool _disposed;

    /// <summary>Validates the absolute TTL and hard entry cap before any key can be stored.</summary>
    internal PayloadKeyCache(int capacity = 1024, TimeSpan? ttl = null, TimeProvider? timeProvider = null,
        ISensitiveBufferObserver? observer = null, int scopeMetadataLimit = PayloadProtectionOperationalLimits.ScopeMetadata)
    {
        _capacity = capacity;
        _scopeMetadataLimit = scopeMetadataLimit;
        _ttl = ttl ?? TimeSpan.FromSeconds(60);
        _clock = timeProvider ?? TimeProvider.System;
        _observer = observer;
        if (capacity is < 1 or > 4096 || scopeMetadataLimit < 1 || _ttl <= TimeSpan.Zero || _ttl > TimeSpan.FromMinutes(5)) { throw new PayloadProtectionFormatException(); }
        if (ExecutionContext.IsFlowSuppressed())
        {
            _expiryTimer = _clock.CreateTimer(static state => ((PayloadKeyCache)state!).ExpireOnTimer(), this,
                Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
        else
        {
            using (ExecutionContext.SuppressFlow())
            {
                _expiryTimer = _clock.CreateTimer(static state => ((PayloadKeyCache)state!).ExpireOnTimer(), this,
                    Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            }
        }
    }

    /// <summary>Returns an operation-owned copy after the caller's strong erasure/lifecycle check and lease admission.</summary>
    internal async ValueTask<PayloadKeyResolution> GetAsync(PayloadKeyCacheKey key,
        Func<CancellationToken, ValueTask<PayloadKeyResolution>> unwrap, CancellationToken cancellationToken = default, string? rootDigest = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = PayloadProtectionStateKeys.Key(key.ScopeDigest, key.KeyReference, key.DekVersion);
        _ = CanonicalText.GetByteCount(key.ProviderKeyVersionId, 1, PayloadProtectionStateCodec.MaximumBytes);
        TaskCompletionSource<UnreadableProtectedDataReason?> flight;
        bool start = false;
        lock (_gate)
        {
            if (_disposed) { throw new ObjectDisposedException(nameof(PayloadKeyCache)); }
            if (rootDigest is not null)
            {
                _ = PayloadProtectionStateKeys.Sha(rootDigest);
                if (_blockedRoots.Contains(rootDigest)) { return PayloadKeyResolution.Failure(UnreadableProtectedDataReason.KeyInvalidatedOrDeleted); }
                if (_scopeRoots.TryGetValue(key.ScopeDigest, out string? registeredRoot) && registeredRoot != rootDigest) { throw new PayloadProtectionFormatException(); }
            }
            if (_blocked.Contains(key.ScopeDigest)) { return PayloadKeyResolution.Failure(UnreadableProtectedDataReason.KeyInvalidatedOrDeleted); }
            Expire();
            if (_entries.TryGetValue(key, out LinkedListNode<(PayloadKeyCacheKey Key, PayloadKeyCacheEntry Entry)>? node)) { PayloadProtectionDiagnostics.CacheAccess(true); return Copy(key.ScopeDigest, node.Value.Entry); }
            PayloadProtectionDiagnostics.CacheAccess(false);
            if (!_flights.TryGetValue(key, out flight!))
            {
                if (_flights.Count >= _capacity) { return PayloadKeyResolution.Failure(UnreadableProtectedDataReason.ProviderUnavailable); }
                flight = new(TaskCreationOptions.RunContinuationsAsynchronously);
                _flights.Add(key, flight);
                _scopeFlightCounts[key.ScopeDigest] = _scopeFlightCounts.GetValueOrDefault(key.ScopeDigest) + 1;
                start = true;
            }
            if (rootDigest is not null) { _scopeRoots[key.ScopeDigest] = rootDigest; }
        }
        if (start) { _ = PopulateAsync(key, unwrap, flight); }
        UnreadableProtectedDataReason? reason = await flight.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (reason.HasValue) { return PayloadKeyResolution.Failure(reason.Value); }
        lock (_gate)
        {
            if (_disposed || _blocked.Contains(key.ScopeDigest)) { return PayloadKeyResolution.Failure(UnreadableProtectedDataReason.KeyInvalidatedOrDeleted); }
            Expire();
            return _entries.TryGetValue(key, out LinkedListNode<(PayloadKeyCacheKey Key, PayloadKeyCacheEntry Entry)>? node) ? Copy(key.ScopeDigest, node.Value.Entry)
                : PayloadKeyResolution.Failure(UnreadableProtectedDataReason.ProviderUnavailable);
        }
    }

    /// <summary>Blocks the retired root, clears its cached arrays and waits for every root-owned copy and flight.</summary>
    internal async ValueTask ClearRootAsync(string root, CancellationToken cancellationToken = default)
    {
        string[] scopes;
        lock (_gate)
        {
            _ = PayloadProtectionStateKeys.Sha(root);
            if (_blockedRoots.Count >= _scopeMetadataLimit && !_blockedRoots.Contains(root)) { throw Capacity(); }
            _blockedRoots.Add(root);
            scopes = _scopeRoots.Where(p => p.Value == root).Select(p => p.Key).ToArray();
        }
        foreach (string scope in scopes) { await ClearScopeAsync(scope, cancellationToken).ConfigureAwait(false); }
    }

    /// <summary>Blocks this scope, zeroes cached arrays and waits for every local key copy and unwrap to finish.</summary>
    internal async ValueTask ClearScopeAsync(string scope, CancellationToken cancellationToken = default)
    {
        Task wait;
        lock (_gate)
        {
            _ = PayloadProtectionStateKeys.Sha(scope);
            if (_blocked.Count >= _scopeMetadataLimit && !_blocked.Contains(scope)) { throw Capacity(); }
            _blocked.Add(scope);
            if (_scopeEntryCounts.ContainsKey(scope))
            {
                LinkedListNode<(PayloadKeyCacheKey Key, PayloadKeyCacheEntry Entry)>? current = _order.First;
                while (current is not null)
                {
                    LinkedListNode<(PayloadKeyCacheKey Key, PayloadKeyCacheEntry Entry)>? next = current.Next;
                    if (current.Value.Key.ScopeDigest == scope) { Remove(current.Value.Key); }
                    current = next;
                }
            }
            ScheduleExpiry();
            wait = Drained(scope) ? Task.CompletedTask : NewDrainWaiter();
        }
        while (true)
        {
            await wait.WaitAsync(cancellationToken).ConfigureAwait(false);
            lock (_gate)
            {
                if (Drained(scope)) { break; }
                wait = NewDrainWaiter();
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Cancels shared backend work and clears every owned cache buffer, waiting for outstanding local copies.</summary>
    public ValueTask DisposeAsync()
    {
        lock (_gate) { return new(_disposeTask ??= DisposeCoreAsync()); }
    }

    private Task? _disposeTask;

    private async Task DisposeCoreAsync()
    {
        Task wait;
        lock (_gate)
        {
            _disposed = true;
            while (_order.First is { } first) { Remove(first.Value.Key); }
            wait = _flights.Count == 0 && _active.Count == 0 ? Task.CompletedTask : NewDrainWaiter();
        }
        await _expiryTimer.DisposeAsync().ConfigureAwait(false);
        await _shutdown.CancelAsync().ConfigureAwait(false);
        while (true)
        {
            await wait.ConfigureAwait(false);
            lock (_gate)
            {
                if (_flights.Count == 0 && _active.Count == 0) { break; }
                wait = NewDrainWaiter();
            }
        }
        _shutdown.Dispose();
    }

    private async Task PopulateAsync(PayloadKeyCacheKey key, Func<CancellationToken, ValueTask<PayloadKeyResolution>> unwrap,
        TaskCompletionSource<UnreadableProtectedDataReason?> flight)
    {
        byte[]? bytes = null;
        UnreadableProtectedDataReason? failure = null;
        bool cancelled = false;
        Task<PayloadKeyResolution>? pending = null;
        try
        {
            pending = unwrap(_shutdown.Token).AsTask();
            using PayloadKeyResolution resolution = await pending.WaitAsync(_shutdown.Token).ConfigureAwait(false);
            _shutdown.Token.ThrowIfCancellationRequested();
            failure = resolution.Reason;
            if (failure is null) { bytes = resolution.TakeBytes(); }
            lock (_gate)
            {
                if (bytes is not null && !_disposed && !_blocked.Contains(key.ScopeDigest))
                {
                    Expire();
                    if (_entries.Count >= _capacity && _order.First is { } oldest) { Remove(oldest.Value.Key); }
                    var entry = new PayloadKeyCacheEntry(bytes, _clock.GetTimestamp(), checked(++_ordinal));
                    LinkedListNode<(PayloadKeyCacheKey Key, PayloadKeyCacheEntry Entry)> node = _order.AddLast((key, entry));
                    _entries.Add(key, node);
                    _scopeEntryCounts[key.ScopeDigest] = _scopeEntryCounts.GetValueOrDefault(key.ScopeDigest) + 1;
                    ScheduleExpiry();
                    PayloadProtectionDiagnostics.CacheEntry(true);
                    bytes = null;
                }
                else if (bytes is not null) { failure = UnreadableProtectedDataReason.KeyInvalidatedOrDeleted; }
            }
        }
        catch (OperationCanceledException) when (_shutdown.IsCancellationRequested)
        {
            cancelled = true;
            if (pending is not null) { _ = DrainAbandonedAsync(pending); }
        }
        catch (PayloadProtectionStateException exception) { failure = exception.Reason; }
        catch { failure = UnreadableProtectedDataReason.ProviderUnavailable; }
        finally
        {
            if (bytes is not null) { Clear(bytes); }
            lock (_gate)
            {
                if (_flights.Remove(key)) { Decrement(_scopeFlightCounts, key.ScopeDigest); }
                PruneRoot(key.ScopeDigest);
                if (cancelled) { flight.TrySetCanceled(); }
                else { flight.TrySetResult(failure); }
                WakeDrains();
            }
        }
    }

    private PayloadKeyResolution Copy(string scope, PayloadKeyCacheEntry entry)
    {
        byte[] copy = entry.Bytes.ToArray();
        _active[scope] = _active.GetValueOrDefault(scope) + 1;
        return PayloadKeyResolution.Success(copy, () =>
        {
            lock (_gate)
            {
                if (--_active[scope] == 0) { _active.Remove(scope); }
                PruneRoot(scope);
                WakeDrains();
            }
        });
    }

    private void Expire()
    {
        while (_order.First is { } oldest && _clock.GetElapsedTime(oldest.Value.Entry.CreatedAt) >= _ttl)
        {
            Remove(oldest.Value.Key);
        }
        ScheduleExpiry();
    }
    private void ExpireOnTimer()
    {
        lock (_gate)
        {
            if (!_disposed) { Expire(); }
        }
    }
    private void ScheduleExpiry()
    {
        if (_disposed) { return; }
        if (_order.First is not { } oldest) { _expiryTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan); return; }
        TimeSpan due = _ttl - _clock.GetElapsedTime(oldest.Value.Entry.CreatedAt);
        TimeSpan rounded = due <= TimeSpan.Zero ? TimeSpan.Zero
            : TimeSpan.FromMilliseconds((due.Ticks + TimeSpan.TicksPerMillisecond - 1) / TimeSpan.TicksPerMillisecond);
        _expiryTimer.Change(rounded, Timeout.InfiniteTimeSpan);
    }
    private static PayloadProtectionStateException Capacity() => new(UnreadableProtectedDataReason.ProviderUnavailable, isAdmissionLimit: true);
    private void Remove(PayloadKeyCacheKey key)
    {
        if (_entries.Remove(key, out LinkedListNode<(PayloadKeyCacheKey Key, PayloadKeyCacheEntry Entry)>? node))
        {
            _order.Remove(node);
            Decrement(_scopeEntryCounts, key.ScopeDigest);
            Clear(node.Value.Entry.Bytes);
            PayloadProtectionDiagnostics.CacheEntry(false);
            PruneRoot(key.ScopeDigest);
        }
    }
    private void Clear(byte[] bytes)
    {
        CryptographicOperations.ZeroMemory(bytes);
        try { _observer?.BufferCleared(SensitiveBufferKind.DataEncryptionKey, bytes); }
        catch { /* An observer cannot suppress clearing or alter a lifecycle result. */ }
    }
    private bool Drained(string scope) => !_active.ContainsKey(scope) && !_scopeFlightCounts.ContainsKey(scope);
    private void PruneRoot(string scope)
    {
        if (Drained(scope) && !_scopeEntryCounts.ContainsKey(scope)) { _scopeRoots.Remove(scope); }
    }
    private static void Decrement(Dictionary<string, int> counts, string scope)
    {
        if (counts.TryGetValue(scope, out int count))
        {
            if (count <= 1) { counts.Remove(scope); }
            else { counts[scope] = count - 1; }
        }
    }
    private Task NewDrainWaiter()
    {
        var waiter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _drainWaiters.Add(waiter);
        return waiter.Task;
    }
    private void WakeDrains()
    {
        foreach (TaskCompletionSource waiter in _drainWaiters) { waiter.TrySetResult(); }
        _drainWaiters.Clear();
    }

    private static async Task DrainAbandonedAsync(Task<PayloadKeyResolution> pending)
    {
        try { using PayloadKeyResolution abandoned = await pending.ConfigureAwait(false); }
        catch { /* A late provider fault is observed without formatting any private detail. */ }
    }
}
