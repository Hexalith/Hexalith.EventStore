
using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.EventStore.Server.Commands;
/// <summary>
/// Abstraction for command status read/write operations against a state store.
/// </summary>
public interface ICommandStatusStore {
    /// <summary>
    /// Writes a command status record to the state store.
    /// </summary>
    Task WriteStatusAsync(
        string tenantId,
        string messageId,
        CommandStatusRecord status,
        CancellationToken cancellationToken = default);

    /// <summary>Observes the exact enrolled execution. Unversioned providers cannot establish ownership.</summary>
    Task<CommandStatusObservation> ObserveOwnedStatusAsync(CommandStatusOwnership owner, CancellationToken cancellationToken = default)
        => Task.FromResult(CommandStatusObservation.ReadFailed());

    /// <summary>
    /// Reads a command status record from the state store.
    /// Returns null if the key does not exist or has expired.
    /// </summary>
    Task<CommandStatusRecord?> ReadStatusAsync(
        string tenantId,
        string messageId,
        CancellationToken cancellationToken = default);
}
