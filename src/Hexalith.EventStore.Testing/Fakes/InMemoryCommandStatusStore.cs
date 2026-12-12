
using System.Collections.Concurrent;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Commands;

namespace Hexalith.EventStore.Testing.Fakes;
/// <summary>
/// In-memory implementation of <see cref="ICommandStatusStore"/> for testing.
/// Simulates TTL expiry using stored expiration timestamps.
/// </summary>
public sealed class InMemoryCommandStatusStore : IDefinitiveCommandStatusStore {
    private readonly ConcurrentDictionary<string, (CommandStatusRecord Record, DateTimeOffset Expiry)> _store = new();
    private readonly ConcurrentDictionary<string, ConcurrentQueue<CommandStatusRecord>> _history = new();

    /// <summary>Gets or sets the TTL in seconds for new entries.</summary>
    public int TtlSeconds { get; set; } = CommandStatusConstants.DefaultTtlSeconds;

    /// <inheritdoc/>
    public Task WriteStatusAsync(
        string tenantId,
        string messageId,
        CommandStatusRecord status,
        CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        ArgumentNullException.ThrowIfNull(status);

        string key = CommandStatusConstants.BuildKey(tenantId, messageId);
        DateTimeOffset expiry = DateTimeOffset.UtcNow.AddSeconds(TtlSeconds);
        _store[key] = (status, expiry);
        ConcurrentQueue<CommandStatusRecord> queue = _history.GetOrAdd(key, _ => new ConcurrentQueue<CommandStatusRecord>());
        queue.Enqueue(status);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<CommandStatusRecord?> ReadStatusAsync(
        string tenantId,
        string messageId,
        CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(TryReadActiveRecord(tenantId, messageId));
    }

    /// <inheritdoc/>
    public Task<CommandStatusObservation> ObserveStatusAsync(
        string tenantId,
        string messageId,
        CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        cancellationToken.ThrowIfCancellationRequested();

        CommandStatusRecord? record = TryReadActiveRecord(tenantId, messageId);
        return Task.FromResult(record is null
            ? CommandStatusObservation.NotFound()
            : CommandStatusObservation.Found(record));
    }

    private CommandStatusRecord? TryReadActiveRecord(string tenantId, string messageId) {
        string key = CommandStatusConstants.BuildKey(tenantId, messageId);

        if (_store.TryGetValue(key, out (CommandStatusRecord Record, DateTimeOffset Expiry) entry)) {
            if (entry.Expiry <= DateTimeOffset.UtcNow) {
                _ = _store.TryRemove(key, out _);
                return null;
            }

            return entry.Record;
        }

        return null;
    }

    /// <summary>Gets a snapshot of all stored statuses (including expired) for test assertions.</summary>
    public IReadOnlyDictionary<string, (CommandStatusRecord Record, DateTimeOffset Expiry)> GetAllStatuses()
        => new Dictionary<string, (CommandStatusRecord Record, DateTimeOffset Expiry)>(_store);

    /// <summary>Gets the count of stored status entries.</summary>
    public int GetStatusCount() => _store.Count;

    /// <summary>
    /// Gets the write history for a status key in append order.
    /// </summary>
    /// <param name="tenantId">Tenant identifier.</param>
    /// <param name="messageId">Message identifier.</param>
    /// <returns>Status history in write order, or empty if none.</returns>
    public IReadOnlyList<CommandStatusRecord> GetStatusHistory(string tenantId, string messageId) {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);

        string key = CommandStatusConstants.BuildKey(tenantId, messageId);
        return _history.TryGetValue(key, out ConcurrentQueue<CommandStatusRecord>? queue)
            ? [.. queue]
            : [];
    }

    /// <summary>Clears all stored entries.</summary>
    public void Clear() {
        _store.Clear();
        _history.Clear();
    }
}
