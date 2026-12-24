
using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.EventStore.Server.Commands;
/// <summary>
/// Abstraction for command archive read/write operations against a state store.
/// </summary>
public interface ICommandArchiveStore {
    /// <summary>
    /// Writes an archived command to the state store.
    /// </summary>
    Task WriteCommandAsync(
        string tenantId,
        string messageId,
        ArchivedCommand command,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads an archived command from the state store.
    /// Returns null if the key does not exist or has expired.
    /// </summary>
    Task<ArchivedCommand?> ReadCommandAsync(
        string tenantId,
        string messageId,
        CancellationToken cancellationToken = default);

    /// <summary>Commits the payload and receipt for the server-generated execution version in one transaction.</summary>
    Task<CommandStatusOwnership?> WriteOwnedCommandAsync(ArchivedCommand command, Guid archiveId, CancellationToken cancellationToken = default)
        => Task.FromResult<CommandStatusOwnership?>(null);

    /// <summary>Reads only the immutable version authorized by a protected receipt. Never use a mutable fallback.</summary>
    Task<ArchivedCommand?> ReadOwnedCommandAsync(CommandStatusOwnership owner, CancellationToken cancellationToken = default)
        => Task.FromResult<ArchivedCommand?>(null);

    /// <summary>Reads protected metadata without loading the command. Legacy stores deny restricted polls.</summary>
    Task<CommandStatusOwnership?> ReadStatusOwnershipAsync(
        string tenantId,
        string messageId,
        CancellationToken cancellationToken = default)
        => Task.FromResult<CommandStatusOwnership?>(null);
}
