
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;

namespace Hexalith.EventStore.Server.DomainServices;
/// <summary>
/// Minimal contract for invoking a domain service to process a command.
/// The server calls domain services via DAPR; in tests, this is faked.
/// </summary>
public interface IDomainServiceInvoker {
    /// <summary>Conveys platform-created complete-source evidence over exact authenticated workload transport; unsupported transports deny.</summary>
    Task<DomainResult> InvokeCompleteSourceAsync(CommandEnvelope command, object currentState, CompleteCommandSource source,
        string? humanAuthorityReceipt, Hexalith.EventStore.Contracts.Effects.TrustedEffectOrigin? origin,
        CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("CompleteCommandSourceUnavailable: invoker lacks bound native-source transport.");

    /// <summary>Invokes with ephemeral target-admitted effect origin; unsupported invokers fail closed.</summary>
    Task<DomainResult> InvokeTrustedEffectAsync(CommandEnvelope command, object? currentState, bool includePostCommandState,
        string? snapshotCaptureProfileId, Hexalith.EventStore.Contracts.Effects.TrustedEffectOrigin origin,
        CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("The domain-service invoker cannot convey authenticated effect origin.");

    /// <summary>Invokes a domain service with an optional request for post-command folded state.</summary>
    /// <param name="command">The command envelope.</param>
    /// <param name="currentState">The current aggregate state.</param>
    /// <param name="includePostCommandState">Whether folded-state evidence is requested.</param>
    /// <param name="cancellationToken">The originating cancellation token.</param>
    /// <returns>The domain result; older implementations omit optional state evidence.</returns>
    Task<DomainResult> InvokeAsync(CommandEnvelope command, object? currentState, bool includePostCommandState, CancellationToken cancellationToken = default)
        => InvokeAsync(command, currentState, cancellationToken);

    /// <summary>Invokes with the exact deployment-owned capture qualification identifier.</summary>
    Task<DomainResult> InvokeAsync(CommandEnvelope command, object? currentState, bool includePostCommandState,
        string? snapshotCaptureProfileId, CancellationToken cancellationToken = default)
        => InvokeAsync(command, currentState, includePostCommandState, cancellationToken);

    /// <summary>
    /// Invokes a domain service with ephemeral, separately signed human authority; unsupported invokers fail closed when a receipt is supplied.
    /// </summary>
    /// <param name="command">The command envelope to process.</param>
    /// <param name="currentState">The current aggregate state, or <see langword="null"/> for new aggregates.</param>
    /// <param name="includePostCommandState">Whether folded-state evidence is requested.</param>
    /// <param name="snapshotCaptureProfileId">The deployment-owned capture qualification identifier, or <see langword="null"/>.</param>
    /// <param name="humanAuthorityReceipt">
    /// The ephemeral signed human-authority receipt, or <see langword="null"/> when no receipt is present.
    /// When non-<see langword="null"/>, the default implementation throws <see cref="InvalidOperationException"/> rather than dropping the receipt.
    /// </param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>A <see cref="DomainResult"/> containing the resulting domain events.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown by the default implementation when <paramref name="humanAuthorityReceipt"/> is not <see langword="null"/>,
    /// because an invoker that does not override this overload cannot convey signed human authority.
    /// </exception>
    Task<DomainResult> InvokeAsync(CommandEnvelope command, object? currentState, bool includePostCommandState,
        string? snapshotCaptureProfileId, string? humanAuthorityReceipt, CancellationToken cancellationToken = default)
        => humanAuthorityReceipt is not null
            ? throw new InvalidOperationException("The domain-service invoker cannot convey signed human authority.")
            : InvokeAsync(command, currentState, includePostCommandState, snapshotCaptureProfileId, cancellationToken);

    /// <summary>
    /// Invokes a domain service to process the specified command against the current aggregate state.
    /// </summary>
    /// <param name="command">The command envelope to process.</param>
    /// <param name="currentState">The current aggregate state, or null for new aggregates.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>A <see cref="DomainResult"/> containing the resulting domain events.</returns>
    Task<DomainResult> InvokeAsync(CommandEnvelope command, object? currentState, CancellationToken cancellationToken = default);
}
