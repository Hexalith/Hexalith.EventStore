using Dapr.Actors.Runtime;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Events;

namespace Hexalith.EventStore.Server.Actors;

public partial class AggregateActor : IWorkloadRetryActor
{
    /// <inheritdoc/>
    public Task<CommandProcessingResult> RetryWorkloadCommandAsync(CommandEnvelope command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return command.Extensions?.GetValueOrDefault(WorkloadRetry.ExtensionKey) == WorkloadRetry.Retry
            ? ProcessCommandCoreAsync(command, null, CancellationToken.None)
            : Task.FromResult(new CommandProcessingResult(false, "command_identity_conflict", command.CorrelationId));
    }

    // Called inside the same serialized actor turn as ordinary admission. Never turn a
    // missing predecessor into a new submission or consult the legacy causation key.
    private async Task<CommandProcessingResult> RetryWorkloadAsync(
        CommandEnvelope request, IdempotencyChecker checker, CancellationToken cancellationToken)
    {
        CommandProcessingResult conflict = new(false, "command_identity_conflict", request.CorrelationId);
        if (!TryMatchActorIdentity(request, out _) || request.Extensions is null
            || commandStatusStore is not IDefinitiveCommandStatusStore statuses)
        {
            return conflict;
        }

        var extensions = new Dictionary<string, string>(request.Extensions, StringComparer.Ordinal);
        if (!extensions.Remove(WorkloadRetry.ExtensionKey, out string? operation) || operation != WorkloadRetry.Retry)
        {
            return conflict;
        }

        CommandEnvelope original = request with { Extensions = extensions };
        IdempotencyCheckResult prior = await checker.InspectAsync(CreateCommandProcessingIdentity(original)).ConfigureAwait(false);
        if (prior is not { Outcome: IdempotencyCheckOutcome.ExactTerminalDuplicate, Result: { RetryEvidence: { } proof } result }
            || !proof.Matches(original, result))
        {
            return conflict;
        }

        CommandStatusObservation observation = await statuses.ObserveStatusAsync(
            original.TenantId, original.MessageId, cancellationToken).ConfigureAwait(false);
        if (!observation.IsDefinitive || observation.Outcome != CommandStatusObservationOutcome.NotFound
            && (observation.Record is not { Status: CommandStatus.Completed, EventCount: 0, CommittedEventSequence: null,
                    FailureReason: null, RejectionEventType: null, Retryable: null, TimeoutDuration: null,
                    RecoveryReasonCode: null, DrainAttemptCount: null } status
                || status.Domain != original.Domain || status.AggregateId != original.AggregateId
                || status.MessageId != original.MessageId || status.CorrelationId != original.MessageId))
        {
            return conflict;
        }

        CommandEnvelope successor = original with { MessageId = proof.SuccessorId };
        CommandProcessingResult resolved = await ProcessCommandCoreAsync(
            successor, null, cancellationToken, predecessor: proof).ConfigureAwait(false);
        return resolved with { WorkloadSuccessorId = proof.SuccessorId };
    }

    private async Task<bool> IsUnchangedWorkloadStreamAsync(
        CommandEnvelope command, WorkloadRetryEvidence proof, CancellationToken cancellationToken)
    {
        ConditionalValue<string> reservation = await StateManager.TryGetStateAsync<string>(
            proof.ReservationKey, cancellationToken).ConfigureAwait(false);
        if (!reservation.HasValue || reservation.Value != proof.Digest) return false;

        ConditionalValue<AggregateMetadata> head = await StateManager.TryGetStateAsync<AggregateMetadata>(
            command.AggregateIdentity.MetadataKey, cancellationToken).ConfigureAwait(false);
        return (head.HasValue ? head.Value.CurrentSequence : 0) == proof.Sequence;
    }
}
