using Hexalith.EventStore.Server.Pipeline.Commands;

namespace Hexalith.EventStore.Server.Commands;

/// <summary>
/// Evaluates current domain-service authorization for a command before durable idempotency
/// admission, key consumption, or disposition disclosure.
/// </summary>
public interface ICommandPreAdmissionAuthorizer
{
    /// <summary>
    /// Authorizes the command against its owning domain service before durable idempotency admission.
    /// </summary>
    /// <param name="command">The submitted command.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>A task that completes when authorization succeeds.</returns>
    /// <remarks>
    /// When authorization is denied or cannot be established, implementations must fail closed by throwing
    /// a safe denial exception (such as <see cref="Hexalith.EventStore.Server.DomainServices.DomainServiceSafeDenialException"/>)
    /// without disclosing idempotency state or consuming any idempotency key.
    /// </remarks>
    Task AuthorizeAsync(SubmitCommand command, CancellationToken cancellationToken = default);
}
