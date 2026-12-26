using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Events;

namespace Hexalith.EventStore.Server.Tests.Actors;

/// <summary>Minimal <see cref="IAggregateActor"/> implementation without overrides for default interface methods.</summary>
public abstract class LegacyMinimalAggregateActor : IAggregateActor
{
    /// <inheritdoc/>
    public abstract Task<TrustedEffectResult> ProcessTrustedEffectAsync(TrustedEffectSubmission submission, TrustedEffectContext context, string gatewayProof);

    /// <inheritdoc/>
    public abstract Task FenceTrustedEffectsAsync(TrustedEffectAggregateErasure request);

    /// <inheritdoc/>
    public abstract Task<CommandProcessingResult> ProcessFencedCommandAsync(FencedCommandEnvelope request);

    /// <inheritdoc/>
    public abstract Task<IdempotencyCheckResult> ReconcileFencedCommandAsync(FencedCommandEnvelope request);

    /// <inheritdoc/>
    public abstract Task<CommandProcessingResult> ProcessCommandAsync(CommandEnvelope command);

    /// <inheritdoc/>
    public abstract Task<CommandProcessingResult> ProcessAuthorizedCommandAsync(AuthorizedCommandEnvelope request);

    /// <inheritdoc/>
    public abstract Task<EventEnvelope[]> GetEventsAsync(long fromSequence);

    /// <inheritdoc/>
    public abstract Task<EventEnvelope[]> ReadEventsRangeAsync(long fromSequence, long? toSequence, int maxCount);

    /// <inheritdoc/>
    public abstract Task<long> GetCurrentSequenceAsync();

    /// <inheritdoc/>
    public abstract Task<AggregateStreamMetadata> GetStreamMetadataAsync();

    /// <inheritdoc/>
    public abstract Task<SourceProofInspection> InspectSourceProofAsync();

    /// <inheritdoc/>
    public abstract Task<SourceNativeReadBatch> ReadNativeSourceBatchAsync(long fromSequence, long? toSequence, int maxCount, int maxBytes, bool metadataOnly);

    /// <inheritdoc/>
    public abstract Task<SourceProofInspection> BootstrapSourceProofAsync(SourceProofBootstrapRequest request);

    /// <inheritdoc/>
    public abstract Task<EventEnvelope[]> ReadEventsBoundedRangeAsync(long fromSequence, long toSequence, int maxCount, int maxBytes);

    /// <inheritdoc/>
    public abstract Task<SourceEventRange> ReadMeasuredEventsBoundedRangeAsync(long fromSequence, long toSequence, int maxCount, int maxBytes);

    /// <inheritdoc/>
    public abstract Task<SourceEventRange> ReadNativeEventsBoundedRangeAsync(long fromSequence, long toSequence, int maxCount, int maxBytes);

    /// <inheritdoc/>
    public abstract Task<long?> GetRetainedFloorAsync();

    /// <inheritdoc/>
    public abstract Task EraseTrustedEffectEvidenceAsync(TrustedEffectAggregateErasure request);

    /// <inheritdoc/>
    public abstract Task<ManualSnapshotResult> CreateManualSnapshotAsync(string? correlationId);
}
