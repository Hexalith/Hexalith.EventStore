
using System.Globalization;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Commands;

namespace Hexalith.EventStore.Testing.Fakes;

/// <summary>
/// In-memory implementation of <see cref="ICommandStatusStore"/> for testing.
/// Simulates TTL expiry and optimistic-concurrency entity tags using stored expiration timestamps
/// and monotonically increasing versions.
/// </summary>
public sealed class InMemoryCommandStatusStore : IConditionalCommandStatusStore
{
    private readonly Dictionary<string, (CommandStatusRecord Record, DateTimeOffset Expiry, string ETag)> _store = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<CommandStatusRecord>> _history = new(StringComparer.Ordinal);
    private readonly object _sync = new();
    private long _version;

    /// <summary>Gets or sets the TTL in seconds for new entries.</summary>
    public int TtlSeconds { get; set; } = CommandStatusConstants.DefaultTtlSeconds;

    /// <inheritdoc/>
    public Task WriteStatusAsync(
        string tenantId,
        string messageId,
        CommandStatusRecord status,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        ArgumentNullException.ThrowIfNull(status);

        string key = CommandStatusConstants.BuildKey(tenantId, messageId);
        lock (_sync)
        {
            SaveEntryLocked(key, status);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<bool> TryWriteStatusAsync(
        string tenantId,
        string messageId,
        CommandStatusRecord status,
        string? expectedETag,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        ArgumentNullException.ThrowIfNull(status);
        if (expectedETag is not null && string.IsNullOrWhiteSpace(expectedETag))
        {
            throw new ArgumentException(
                "Expected ETag must be null for create-if-absent or a non-whitespace entity tag.",
                nameof(expectedETag));
        }

        cancellationToken.ThrowIfCancellationRequested();

        string key = CommandStatusConstants.BuildKey(tenantId, messageId);
        lock (_sync)
        {
            (CommandStatusRecord Record, DateTimeOffset Expiry, string ETag)? current = TryGetActiveEntryLocked(key);
            if (expectedETag is null)
            {
                if (current is not null)
                {
                    return Task.FromResult(false);
                }
            }
            else if (current is null || !string.Equals(current.Value.ETag, expectedETag, StringComparison.Ordinal))
            {
                return Task.FromResult(false);
            }

            SaveEntryLocked(key, status);
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc/>
    public Task<CommandStatusRecord?> ReadStatusAsync(
        string tenantId,
        string messageId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        cancellationToken.ThrowIfCancellationRequested();

        string key = CommandStatusConstants.BuildKey(tenantId, messageId);
        lock (_sync)
        {
            return Task.FromResult(TryGetActiveEntryLocked(key)?.Record);
        }
    }

    /// <inheritdoc/>
    public Task<CommandStatusObservation> ObserveOwnedStatusAsync(CommandStatusOwnership owner, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(owner);
        return owner.Authorizes(owner.Enrollment, owner.Tenant, owner.MessageId)
            ? ObserveStatusAsync(owner.Tenant, CommandStatusOwnership.StatusAddress(owner.MessageId, owner.Version), cancellationToken)
            : Task.FromResult(CommandStatusObservation.ReadFailed());
    }

    /// <inheritdoc/>
    public Task<CommandStatusObservation> ObserveStatusAsync(
        string tenantId,
        string messageId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        cancellationToken.ThrowIfCancellationRequested();

        string key = CommandStatusConstants.BuildKey(tenantId, messageId);
        lock (_sync)
        {
            (CommandStatusRecord Record, DateTimeOffset Expiry, string ETag)? entry = TryGetActiveEntryLocked(key);
            return Task.FromResult(entry is null
                ? CommandStatusObservation.NotFound()
                : CommandStatusObservation.Found(entry.Value.Record, entry.Value.ETag));
        }
    }

    /// <summary>Gets a snapshot of all stored statuses (including expired) for test assertions.</summary>
    public IReadOnlyDictionary<string, (CommandStatusRecord Record, DateTimeOffset Expiry)> GetAllStatuses()
    {
        lock (_sync)
        {
            return _store.ToDictionary(
                pair => pair.Key,
                pair => (pair.Value.Record, pair.Value.Expiry),
                StringComparer.Ordinal);
        }
    }

    /// <summary>Gets the count of stored status entries.</summary>
    public int GetStatusCount()
    {
        lock (_sync)
        {
            return _store.Count;
        }
    }

    /// <summary>
    /// Gets the write history for a status key in append order.
    /// </summary>
    /// <param name="tenantId">Tenant identifier.</param>
    /// <param name="messageId">Message identifier.</param>
    /// <returns>Status history in write order, or empty if none.</returns>
    public IReadOnlyList<CommandStatusRecord> GetStatusHistory(string tenantId, string messageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);

        string key = CommandStatusConstants.BuildKey(tenantId, messageId);
        lock (_sync)
        {
            return _history.TryGetValue(key, out List<CommandStatusRecord>? list)
                ? [.. list]
                : [];
        }
    }

    /// <summary>Clears all stored entries.</summary>
    public void Clear()
    {
        lock (_sync)
        {
            _store.Clear();
            _history.Clear();
        }
    }

    private (CommandStatusRecord Record, DateTimeOffset Expiry, string ETag)? TryGetActiveEntryLocked(string key)
    {
        if (_store.TryGetValue(key, out (CommandStatusRecord Record, DateTimeOffset Expiry, string ETag) entry))
        {
            if (entry.Expiry <= DateTimeOffset.UtcNow)
            {
                _ = _store.Remove(key);
                return null;
            }

            return entry;
        }

        return null;
    }

    private void SaveEntryLocked(string key, CommandStatusRecord status)
    {
        string etag = (++_version).ToString(CultureInfo.InvariantCulture);
        DateTimeOffset expiry = DateTimeOffset.UtcNow.AddSeconds(TtlSeconds);
        _store[key] = (status, expiry, etag);
        if (!_history.TryGetValue(key, out List<CommandStatusRecord>? list))
        {
            list = [];
            _history[key] = list;
        }

        list.Add(status);
    }
}
