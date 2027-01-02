using Hexalith.EventStore.DomainService.DurableTasks;

namespace Hexalith.EventStore.DomainService.Tests.DurableTasks;

/// <summary>Minimal v8.0.0 <see cref="IDurableTaskStepCommitStore"/> stub that does not override worker-bound <c>RecordRejectionAsync</c>.</summary>
internal sealed class LegacyStepCommitStoreStub : IDurableTaskStepCommitStore
{
    /// <inheritdoc/>
    public Task<DurableTaskStepCommitResult> LookupStepAsync(DurableTaskAggregateTarget target, DurableTaskEffectStep step, long expectedVersion, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    /// <inheritdoc/>
    public Task<DurableTaskStepCommitResult> SubmitStepAsync(DurableTaskStepCommitRequest request, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    /// <inheritdoc/>
    public Task<DurableTaskStepCommitResult> RecordRejectionAsync(DurableTaskAggregateTarget target, DurableTaskEffectStep step, string leaseOwner, long expectedVersion, string failureReason, CancellationToken cancellationToken = default)
        => Task.FromResult(new DurableTaskStepCommitResult(DurableTaskEffectLookup.Rejected, FailureReason: failureReason));

    /// <inheritdoc/>
    public Task<DurableTaskStreamHead> ReadHeadAsync(DurableTaskAggregateTarget target, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    /// <inheritdoc/>
    public Task<DurableTaskStoredEvent?> ReadEventAsync(DurableTaskAggregateTarget target, long sequenceNumber, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    /// <inheritdoc/>
    public Task<IReadOnlyList<DurableTaskStoredEvent>> ReadEventsAsync(DurableTaskAggregateTarget target, long fromSequenceInclusive = 1, long? toSequenceInclusive = null, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    /// <inheritdoc/>
    public Task<long> AppendNonTaskEventsAsync(DurableTaskAggregateTarget target, long expectedVersion, IReadOnlyList<DurableTaskStepEvent> events, string actorId, string correlationId, string messageId, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    /// <inheritdoc/>
    public Task<bool> RecoverExpiredBatchAsync(string taskId, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    /// <inheritdoc/>
    public Task<DurableTaskLease?> TakeOverWithBatchRecoveryAsync(DurableTaskExecution execution, string taskId, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();
}
