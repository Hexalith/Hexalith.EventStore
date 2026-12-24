
using System.Collections.Concurrent;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Commands;

namespace Hexalith.EventStore.Testing.Fakes;
/// <summary>
/// In-memory implementation of <see cref="ICommandArchiveStore"/> for testing.
/// Simulates TTL expiry using stored expiration timestamps.
/// </summary>
public sealed class InMemoryCommandArchiveStore : ICommandArchiveStore {
    private readonly ConcurrentDictionary<string, (ArchivedCommand Command, DateTimeOffset Expiry, Guid Version)> _store = new();

    /// <summary>Gets or sets the TTL in seconds for new entries.</summary>
    public int TtlSeconds { get; set; } = CommandStatusConstants.DefaultTtlSeconds;

    /// <inheritdoc/>
    public Task WriteCommandAsync(
        string tenantId,
        string messageId,
        ArchivedCommand command,
        CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        ArgumentNullException.ThrowIfNull(command);

        string key = CommandArchiveConstants.BuildKey(tenantId, messageId);
        DateTimeOffset expiry = DateTimeOffset.UtcNow.AddSeconds(TtlSeconds);
        _store[key] = (command, expiry, Guid.NewGuid());
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<CommandStatusOwnership?> WriteOwnedCommandAsync(ArchivedCommand command, Guid archiveId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        cancellationToken.ThrowIfCancellationRequested();
        DateTimeOffset expiry = DateTimeOffset.UtcNow.AddSeconds(TtlSeconds);
        var owner = CommandStatusOwnership.Create(command, command.Tenant, command.MessageId!, expiry, archiveId);
        if (owner is not null)
            _store[CommandArchiveConstants.BuildKey(owner.Tenant, owner.MessageId)] = (command, expiry, archiveId);
        return Task.FromResult(owner);
    }

    /// <inheritdoc/>
    public Task<CommandStatusOwnership?> ReadStatusOwnershipAsync(
        string tenantId, string messageId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.TryGetValue(CommandArchiveConstants.BuildKey(tenantId, messageId), out var entry)
            && entry.Expiry > DateTimeOffset.UtcNow
            ? CommandStatusOwnership.Create(entry.Command, tenantId, messageId, entry.Expiry, entry.Version)
            : null);
    }

    /// <inheritdoc/>
    public Task<ArchivedCommand?> ReadOwnedCommandAsync(CommandStatusOwnership owner, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(owner);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.TryGetValue(CommandArchiveConstants.BuildKey(owner.Tenant, owner.MessageId), out var entry)
            && entry.Version == owner.ArchiveId && entry.Expiry > DateTimeOffset.UtcNow
            ? entry.Command : null);
    }

    /// <inheritdoc/>
    public Task<ArchivedCommand?> ReadCommandAsync(
        string tenantId,
        string messageId,
        CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);

        string key = CommandArchiveConstants.BuildKey(tenantId, messageId);

        if (_store.TryGetValue(key, out var entry)) {
            if (entry.Expiry <= DateTimeOffset.UtcNow) {
                _ = _store.TryRemove(key, out _);
                return Task.FromResult<ArchivedCommand?>(null);
            }

            return Task.FromResult<ArchivedCommand?>(entry.Command);
        }

        return Task.FromResult<ArchivedCommand?>(null);
    }

    /// <summary>Gets all stored archives (including expired) for test assertions.</summary>
    public IReadOnlyDictionary<string, (ArchivedCommand Command, DateTimeOffset Expiry)> GetAllArchived()
        => _store.ToDictionary(pair => pair.Key, pair => (pair.Value.Command, pair.Value.Expiry));

    /// <summary>Gets the count of stored archive entries.</summary>
    public int GetArchiveCount() => _store.Count;

    /// <summary>Clears all stored entries.</summary>
    public void Clear() => _store.Clear();
}
