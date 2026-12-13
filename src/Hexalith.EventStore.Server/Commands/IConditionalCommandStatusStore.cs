using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.EventStore.Server.Commands;

/// <summary>
/// Optional additive capability for <see cref="IDefinitiveCommandStatusStore"/> implementations
/// that support optimistic-concurrency conditional status writes bound to a prior
/// <see cref="CommandStatusObservation"/>.
/// </summary>
public interface IConditionalCommandStatusStore : IDefinitiveCommandStatusStore
{
    /// <summary>
    /// Attempts to write a command status record only if the state store still satisfies the
    /// expected precondition: no active record exists when <paramref name="expectedETag"/> is
    /// <see langword="null"/>, or the stored record still has the matching entity tag when
    /// <paramref name="expectedETag"/> is non-empty.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="messageId">The command message identifier.</param>
    /// <param name="status">The command status record to write.</param>
    /// <param name="expectedETag">
    /// The opaque entity tag observed for an existing record, or <see langword="null"/> to require
    /// that no record currently exists for the key (create-if-absent).
    /// </param>
    /// <param name="cancellationToken">A cancellation token for the operation.</param>
    /// <returns>
    /// <see langword="true"/> if the conditional write succeeded; <see langword="false"/> if the
    /// precondition was not met (for example, due to a concurrent status update).
    /// </returns>
    Task<bool> TryWriteStatusAsync(
        string tenantId,
        string messageId,
        CommandStatusRecord status,
        string? expectedETag,
        CancellationToken cancellationToken = default);
}
