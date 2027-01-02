namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Provides bounded O(1) step-keyed expected-version commit, authoritative four-state lookup and stream access for Durable Tasks.</summary>
public interface IDurableTaskStepCommitStore
{
    /// <summary>Looks up the authoritative four-state outcome for a canonical Durable Task step.</summary>
    /// <param name="target">The target aggregate stream.</param>
    /// <param name="step">The canonical Durable Task step identity.</param>
    /// <param name="expectedVersion">The expected pre-commit stream version bound to the step.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The authoritative four-state step outcome (<c>Committed</c>, <c>Absent</c>, <c>Rejected</c>, or <c>Unresolved</c>).</returns>
    Task<DurableTaskStepCommitResult> LookupStepAsync(
        DurableTaskAggregateTarget target,
        DurableTaskEffectStep step,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    /// <summary>Atomically submits a fenced, expected-version Durable Task step commit using O(1) per-event storage.</summary>
    /// <param name="request">The step commit request.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The authoritative step outcome (<c>Committed</c>, <c>Rejected</c>, <c>Unresolved</c>, or <c>Absent</c> when <see cref="DurableTaskStepCommitRequest.RejectOnVersionMismatch"/> is <see langword="false"/> and the stream head advanced concurrently).</returns>
    /// <exception cref="InvalidOperationException">The worker lease is expired, superseded, or not active for the step.</exception>
    Task<DurableTaskStepCommitResult> SubmitStepAsync(
        DurableTaskStepCommitRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Atomically records an immutable authoritative <see cref="DurableTaskEffectLookup.Rejected"/> step outcome under an active lease.</summary>
    /// <param name="target">The target aggregate stream.</param>
    /// <param name="step">The canonical Durable Task step identity and lease fence.</param>
    /// <param name="leaseOwner">The active worker lease owner identity.</param>
    /// <param name="expectedVersion">The expected pre-commit stream version bound to the step.</param>
    /// <param name="failureReason">A non-sensitive reason describing why the step was refused.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The authoritative step outcome (<c>Rejected</c>, or an existing committed/unresolved outcome).</returns>
    /// <exception cref="InvalidOperationException">The worker lease is expired, superseded, or not active for the step.</exception>
    Task<DurableTaskStepCommitResult> RecordRejectionAsync(
        DurableTaskAggregateTarget target,
        DurableTaskEffectStep step,
        string leaseOwner,
        long expectedVersion,
        string failureReason,
        CancellationToken cancellationToken = default);

    /// <summary>Atomically records an immutable authoritative <see cref="DurableTaskEffectLookup.Rejected"/> step outcome under an active worker-bound lease.</summary>
    /// <param name="target">The target aggregate stream.</param>
    /// <param name="step">The canonical Durable Task step identity and lease fence.</param>
    /// <param name="leaseOwner">The EventStore-generated lease owner identity.</param>
    /// <param name="workerId">The authenticated worker identifier bound to the lease.</param>
    /// <param name="expectedVersion">The expected pre-commit stream version bound to the step.</param>
    /// <param name="failureReason">A non-sensitive reason describing why the step was refused.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The authoritative step outcome (<c>Rejected</c>, or an existing committed/unresolved outcome).</returns>
    /// <exception cref="InvalidOperationException">The worker lease is expired, superseded, mismatched, or not active for the step.</exception>
    Task<DurableTaskStepCommitResult> RecordRejectionAsync(
        DurableTaskAggregateTarget target,
        DurableTaskEffectStep step,
        string leaseOwner,
        string workerId,
        long expectedVersion,
        string failureReason,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException("Worker-bound Durable Task step rejection requires explicit store support.");

    /// <summary>Reads the current committed head of an aggregate stream.</summary>
    /// <param name="target">The target aggregate stream.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The current stream head (version 0 when the stream does not yet exist).</returns>
    Task<DurableTaskStreamHead> ReadHeadAsync(
        DurableTaskAggregateTarget target,
        CancellationToken cancellationToken = default);

    /// <summary>Reads a single persisted event at the specified one-based sequence number.</summary>
    /// <param name="target">The target aggregate stream.</param>
    /// <param name="sequenceNumber">The one-based sequence number.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The persisted event, or <see langword="null"/> when absent.</returns>
    Task<DurableTaskStoredEvent?> ReadEventAsync(
        DurableTaskAggregateTarget target,
        long sequenceNumber,
        CancellationToken cancellationToken = default);

    /// <summary>Reads an ordered inclusive range of persisted events from an aggregate stream.</summary>
    /// <param name="target">The target aggregate stream.</param>
    /// <param name="fromSequenceInclusive">The one-based inclusive starting sequence number.</param>
    /// <param name="toSequenceInclusive">The optional inclusive ending sequence number (defaults to current stream head).</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The ordered persisted events in the requested range.</returns>
    Task<IReadOnlyList<DurableTaskStoredEvent>> ReadEventsAsync(
        DurableTaskAggregateTarget target,
        long fromSequenceInclusive = 1,
        long? toSequenceInclusive = null,
        CancellationToken cancellationToken = default);

    /// <summary>Appends non-task events to the same aggregate stream at an exact expected version using O(1) per-event storage.</summary>
    /// <param name="target">The target aggregate stream.</param>
    /// <param name="expectedVersion">The expected current stream version.</param>
    /// <param name="events">The non-empty ordered events to append.</param>
    /// <param name="actorId">The actor identifier performing the write.</param>
    /// <param name="correlationId">The correlation identifier for the write.</param>
    /// <param name="messageId">The message identifier for the write.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The new stream version after appending the events.</returns>
    Task<long> AppendNonTaskEventsAsync(
        DurableTaskAggregateTarget target,
        long expectedVersion,
        IReadOnlyList<DurableTaskStepEvent> events,
        string actorId,
        string correlationId,
        string messageId,
        CancellationToken cancellationToken = default);

    /// <summary>Permanently retires any stalled recoverable commit batch left behind by an expired worker lease fence.</summary>
    /// <param name="taskId">The committed Durable Task identifier.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns><see langword="true"/> when a stalled batch was retired; otherwise <see langword="false"/>.</returns>
    Task<bool> RecoverExpiredBatchAsync(
        string taskId,
        CancellationToken cancellationToken = default);

    /// <summary>Permanently retires any expired fence's recoverable commit batch and acquires a replacement lease on a fresh fence.</summary>
    /// <param name="execution">The Durable Task execution coordinator.</param>
    /// <param name="taskId">The committed Durable Task identifier.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The acquired replacement lease, or <see langword="null"/> when the task cannot be acquired.</returns>
    Task<DurableTaskLease?> TakeOverWithBatchRecoveryAsync(
        DurableTaskExecution execution,
        string taskId,
        CancellationToken cancellationToken = default);

    /// <summary>Permanently retires any expired fence's recoverable commit or rejection batch and acquires a worker-bound replacement lease on a fresh fence.</summary>
    /// <param name="execution">The Durable Task execution coordinator.</param>
    /// <param name="taskId">The committed Durable Task identifier.</param>
    /// <param name="worker">The authenticated worker identity bound to the replacement lease.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The acquired worker-bound replacement lease, or <see langword="null"/> when the task cannot be acquired.</returns>
    async Task<DurableTaskLease?> TakeOverWithBatchRecoveryAsync(
        DurableTaskExecution execution,
        string taskId,
        DurableTaskWorkerIdentity worker,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(execution);
        ArgumentNullException.ThrowIfNull(worker);
        _ = await RecoverExpiredBatchAsync(taskId, cancellationToken).ConfigureAwait(false);
        return await execution.TryAcquireAsync(taskId, worker, cancellationToken).ConfigureAwait(false);
    }
}
