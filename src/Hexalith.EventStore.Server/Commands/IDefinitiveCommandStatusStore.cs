namespace Hexalith.EventStore.Server.Commands;

/// <summary>
/// Optional additive capability for <see cref="ICommandStatusStore"/> implementations that can
/// distinguish a definitively absent status key from a transient state-store read failure.
/// </summary>
public interface IDefinitiveCommandStatusStore : ICommandStatusStore
{
    /// <summary>
    /// Observes a command status record from the state store, distinguishing an existing record,
    /// a definitively missing key, and a transient read failure.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="messageId">The command message identifier.</param>
    /// <param name="cancellationToken">A cancellation token for the operation.</param>
    /// <returns>A <see cref="CommandStatusObservation"/> describing the read outcome.</returns>
    Task<CommandStatusObservation> ObserveStatusAsync(
        string tenantId,
        string messageId,
        CancellationToken cancellationToken = default);
}
