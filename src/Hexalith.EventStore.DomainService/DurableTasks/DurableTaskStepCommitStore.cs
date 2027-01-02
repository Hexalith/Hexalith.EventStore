using System.Globalization;
using System.Text;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Client.Projections;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Implements bounded O(1) step-keyed expected-version commit, authoritative four-state lookup and stream storage for Durable Tasks.</summary>
public sealed class DurableTaskStepCommitStore : IDurableTaskStepCommitStore
{
    private const string EventKeyPrefix = "durable-task-stream-event-v1-";
    private const string OutcomeKeyPrefix = "durable-task-step-outcome-v1-";
    private const string GlobalPositionKey = "durable-task-global-position-v1";
    private const string RecoveryDomain = "durable-task-step-commit";
    private const string CommitBatchProjectionType = "durable-task-step-commit-v1";
    private const string RejectBatchProjectionType = "durable-task-step-reject-v1";
    private const string NonTaskAppendProjectionType = "durable-task-nontask-append-v1";
    private const string AdmissionKeyPrefix = "durable-task-admission-v1-";
    private const int MaxGlobalPositionRetries = 16;
    private const int MaxRecoveryRetireRetries = 16;
    private const int MaxNonTaskHeadContentionRetries = 8;

    private readonly IReadModelStore _store;
    private readonly string _storeName;
    private readonly DurableTaskAdmission _admission;
    private readonly TimeProvider _time;
    private readonly DurableTaskStepCommitOptions _options;

    /// <summary>Initializes a new <see cref="DurableTaskStepCommitStore"/> with default v8.0.0 compatibility options.</summary>
    /// <param name="store">The conditional state store backing both admission rows and O(1) stream/step keys.</param>
    /// <param name="storeName">The isolated state-store component name providing strong reads and conditional writes.</param>
    /// <param name="admission">The admission coordinator owning the shared Durable Task admission row.</param>
    /// <param name="timeProvider">The shared UTC clock enforcing exclusive lease expiry.</param>
    public DurableTaskStepCommitStore(
        IReadModelStore store,
        string storeName,
        DurableTaskAdmission admission,
        TimeProvider timeProvider)
        : this(store, storeName, admission, timeProvider, new DurableTaskStepCommitOptions())
    {
    }

    /// <summary>Initializes a new <see cref="DurableTaskStepCommitStore"/> with explicit atomicity, clock-skew, and running-status policy options.</summary>
    /// <param name="store">The conditional state store backing both admission rows and O(1) stream/step keys.</param>
    /// <param name="storeName">The isolated state-store component name providing strong reads and conditional writes.</param>
    /// <param name="admission">The admission coordinator owning the shared Durable Task admission row.</param>
    /// <param name="timeProvider">The shared UTC clock enforcing exclusive lease expiry.</param>
    /// <param name="options">The atomicity, clock-skew safety margin, and status enforcement options.</param>
    public DurableTaskStepCommitStore(
        IReadModelStore store,
        string storeName,
        DurableTaskAdmission admission,
        TimeProvider timeProvider,
        DurableTaskStepCommitOptions options)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _storeName = !string.IsNullOrWhiteSpace(storeName)
            ? storeName
            : throw new ArgumentException("A state component is required.", nameof(storeName));
        _admission = admission ?? throw new ArgumentNullException(nameof(admission));
        _time = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        _options = options;
        if (_options.RequireTransactionQualified)
        {
            _ = DurableTaskStreamHeadKeys.RequireTransactionQualified(_store, _storeName);
        }
    }

    /// <inheritdoc/>
    public async Task<DurableTaskStepCommitResult> LookupStepAsync(
        DurableTaskAggregateTarget target,
        DurableTaskEffectStep step,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        ValidateTargetAndStep(target, step, expectedVersion);
        cancellationToken.ThrowIfCancellationRequested();

        ReadModelEntry<DurableTaskStepOutcomeState> outcomeEntry = await _store
            .GetAsync<DurableTaskStepOutcomeState>(_storeName, OutcomeKey(target, step.Key), cancellationToken)
            .ConfigureAwait(false);
        if (outcomeEntry.Value is { } outcome)
        {
            return EvaluateOutcome(outcome, target, step, expectedVersion);
        }

        long firstSequence = checked(expectedVersion + 1);
        ReadModelEntry<DurableTaskStoredEvent> slotEntry = await _store
            .GetAsync<DurableTaskStoredEvent>(_storeName, EventKey(target, firstSequence), cancellationToken)
            .ConfigureAwait(false);
        if (slotEntry.Value is { } existingEvent
            && string.Equals(existingEvent.TaskId, step.Task.TaskId, StringComparison.Ordinal)
            && string.Equals(existingEvent.StepKey, step.Key, StringComparison.Ordinal))
        {
            return new DurableTaskStepCommitResult(
                DurableTaskEffectLookup.Unresolved,
                FailureReason: "partial_step_event_without_outcome");
        }

        return new DurableTaskStepCommitResult(DurableTaskEffectLookup.Absent);
    }

    /// <inheritdoc/>
    public async Task<DurableTaskStepCommitResult> SubmitStepAsync(
        DurableTaskStepCommitRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateTargetAndStep(request.Target, request.Step, request.ExpectedVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.LeaseOwner);
        ArgumentNullException.ThrowIfNull(request.Events);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Receipt);
        if (request.Events.Count == 0)
        {
            throw new ArgumentException("At least one event is required for a Durable Task step commit.", nameof(request));
        }

        ValidateEvents(request.Events);
        cancellationToken.ThrowIfCancellationRequested();

        DurableTaskStepCommitResult existing = await LookupStepAsync(
            request.Target, request.Step, request.ExpectedVersion, cancellationToken).ConfigureAwait(false);
        if (existing.Outcome != DurableTaskEffectLookup.Absent)
        {
            return existing;
        }

        ReadModelEntry<DurableTaskAdmissionState> admissionEntry = await ReadActiveAdmissionAsync(
            request.Step, request.LeaseOwner, request.WorkerId, cancellationToken).ConfigureAwait(false);

        string headKey = HeadKey(request.Target);
        ReadModelEntry<DurableTaskStreamHeadState> headEntry = await ReadStreamHeadStateAsync(
            request.Target, headKey, cancellationToken).ConfigureAwait(false);
        long currentVersion = headEntry.Value?.Version ?? 0;
        if (currentVersion != request.ExpectedVersion)
        {
            if (!request.RejectOnVersionMismatch)
            {
                return new DurableTaskStepCommitResult(
                    DurableTaskEffectLookup.Absent,
                    FailureReason: "concurrent_version_mismatch");
            }

            return await RecordRejectionCoreAsync(
                request.Target,
                request.Step,
                request.LeaseOwner,
                request.WorkerId,
                request.ExpectedVersion,
                "expected_version_mismatch",
                cancellationToken).ConfigureAwait(false);
        }

        long firstGlobalPosition = await AllocateGlobalPositionsAsync(request.Events.Count, cancellationToken).ConfigureAwait(false);
        long newVersion = checked(request.ExpectedVersion + request.Events.Count);
        long lastGlobalPosition = checked(firstGlobalPosition + request.Events.Count - 1);

        var storedEvents = new DurableTaskStoredEvent[request.Events.Count];
        for (int i = 0; i < request.Events.Count; i++)
        {
            DurableTaskStepEvent source = request.Events[i];
            storedEvents[i] = new DurableTaskStoredEvent(
                request.Target.TenantId,
                request.Target.Domain,
                request.Target.AggregateId,
                checked(request.ExpectedVersion + 1 + i),
                checked(firstGlobalPosition + i),
                source.EventTypeName,
                source.Payload.ToArray(),
                source.OccurredAt,
                request.Step.Task.Scope.ActorId,
                request.Step.Task.TaskId,
                request.Step.Key,
                request.Step.Task.RequestSha256);
        }

        var nextHead = new DurableTaskStreamHeadState(
            request.Target.TenantId,
            request.Target.Domain,
            request.Target.AggregateId,
            newVersion,
            lastGlobalPosition,
            request.Step.Key);

        DateTimeOffset recordedAt = _time.GetUtcNow();
        var committedOutcome = new DurableTaskStepOutcomeState(
            request.Target.TenantId,
            request.Target.Domain,
            request.Target.AggregateId,
            request.Step.Task.TaskId,
            request.Step.Number,
            request.Step.Key,
            request.Step.Task.RequestSha256,
            request.ExpectedVersion,
            DurableTaskEffectLookup.Committed,
            newVersion,
            storedEvents.Length,
            request.Receipt,
            null,
            recordedAt);

        ReadModelEntry<DurableTaskAdmissionState> refreshedAdmission = await ReadActiveAdmissionAsync(
            request.Step, request.LeaseOwner, request.WorkerId, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(refreshedAdmission.ETag, admissionEntry.ETag, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The Durable Task lease is no longer active.");
        }

        string admissionKey = DurableTaskAdmission.ValidateAndGetKey(request.Step.Task.Scope, request.Step.Task.RequestSha256);
        string outcomeKey = OutcomeKey(request.Target, request.Step.Key);

        bool committed;
        if (_store is IReadModelBatchStore batchStore)
        {
            bool isTransactionQualified = batchStore.GetStoreProfile(_storeName) == ReadModelBatchStoreProfile.TransactionQualified;
            if (_options.RequireTransactionQualified && !isTransactionQualified)
            {
                _ = DurableTaskStreamHeadKeys.RequireTransactionQualified(_store, _storeName);
            }

            var operations = new List<ReadModelBatchOperation>(storedEvents.Length + 3)
            {
                ReadModelBatchOperation.Write(
                    admissionKey,
                    refreshedAdmission.Value!,
                    ReadModelBatchConcurrency.Match(refreshedAdmission.ETag!)),
                ReadModelBatchOperation.Write(
                    outcomeKey,
                    committedOutcome,
                    ReadModelBatchConcurrency.CreateOnly),
            };

            foreach (DurableTaskStoredEvent storedEvent in storedEvents)
            {
                operations.Add(ReadModelBatchOperation.Write(
                    EventKey(request.Target, storedEvent.SequenceNumber),
                    storedEvent,
                    ReadModelBatchConcurrency.CreateOnly));
            }

            operations.Add(ReadModelBatchOperation.Write(
                headKey,
                nextHead,
                headEntry.Value is null
                    ? ReadModelBatchConcurrency.CreateOnly
                    : ReadModelBatchConcurrency.Match(headEntry.ETag!)));

            bool recoverable = !isTransactionQualified && _store is IReadModelRecoveryScopeStore;
            var batchScope = new ReadModelBatchScope(
                _storeName,
                request.Step.Task.Scope.TenantId,
                RecoveryDomain,
                RecoveryAggregateId(request.Step.Task.TaskId, request.Step.Fence),
                CommitBatchProjectionType,
                string.Create(CultureInfo.InvariantCulture, $"{request.Step.Number}-{request.Step.Fence}-{UniqueIdHelper.GenerateSortableUniqueStringId()}"));
            var batch = new ReadModelBatch(batchScope, operations)
            {
                DiscoverableRecovery = recoverable,
                RetainManifestForRecovery = recoverable,
                RecoveryRequestDigest = recoverable ? request.Step.Task.RequestSha256 : null,
            };

            ReadModelBatchResult batchResult = await ExecuteGuardedBatchAsync(
                batchStore,
                batch,
                refreshedAdmission.Value!,
                cancellationToken).ConfigureAwait(false);
            if (batchResult.IsSuccess)
            {
                return new DurableTaskStepCommitResult(
                    DurableTaskEffectLookup.Committed,
                    newVersion,
                    storedEvents.Length,
                    request.Receipt);
            }

            if (batchResult.Status is ReadModelBatchStatus.Incomplete or ReadModelBatchStatus.Indeterminate)
            {
                ReadModelEntry<DurableTaskAdmissionState> postAdmission = await _store
                    .GetAsync<DurableTaskAdmissionState>(_storeName, admissionKey, cancellationToken)
                    .ConfigureAwait(false);
                ReadModelEntry<DurableTaskStreamHeadState> postHead = await _store
                    .GetAsync<DurableTaskStreamHeadState>(_storeName, headKey, cancellationToken)
                    .ConfigureAwait(false);
                ReadModelEntry<DurableTaskStepOutcomeState> postOutcome = await _store
                    .GetAsync<DurableTaskStepOutcomeState>(_storeName, outcomeKey, cancellationToken)
                    .ConfigureAwait(false);
                if (!string.IsNullOrEmpty(postAdmission.ETag)
                    && !string.IsNullOrEmpty(postHead.ETag)
                    && !string.IsNullOrEmpty(postOutcome.ETag)
                    && postOutcome.Value is not null)
                {
                    DurableTaskStepCommitResult observedAfterIncomplete = EvaluateOutcome(
                        postOutcome.Value,
                        request.Target,
                        request.Step,
                        request.ExpectedVersion);
                    if (observedAfterIncomplete.Outcome != DurableTaskEffectLookup.Absent)
                    {
                        return observedAfterIncomplete;
                    }
                }

                throw new IOException("The Durable Task step commit batch did not complete cleanly and requires recovery.");
            }

            committed = false;
        }
        else
        {
            if (_options.RequireTransactionQualified)
            {
                _ = DurableTaskStreamHeadKeys.RequireTransactionQualified(_store, _storeName);
            }

            committed = await TryCommitWithoutBatchStoreAsync(
                request.Target,
                request.Step,
                request.LeaseOwner,
                request.WorkerId,
                headKey,
                headEntry,
                nextHead,
                outcomeKey,
                committedOutcome,
                storedEvents,
                cancellationToken).ConfigureAwait(false);
        }

        if (committed)
        {
            return new DurableTaskStepCommitResult(
                DurableTaskEffectLookup.Committed,
                newVersion,
                storedEvents.Length,
                request.Receipt);
        }

        return await ReconcileCommitFailureAsync(
            request.Target,
            request.Step,
            request.LeaseOwner,
            request.WorkerId,
            request.ExpectedVersion,
            request.RejectOnVersionMismatch,
            headKey,
            cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<DurableTaskStepCommitResult> RecordRejectionAsync(
        DurableTaskAggregateTarget target,
        DurableTaskEffectStep step,
        string leaseOwner,
        long expectedVersion,
        string failureReason,
        CancellationToken cancellationToken = default)
    {
        ValidateTargetAndStep(target, step, expectedVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        ArgumentException.ThrowIfNullOrWhiteSpace(failureReason);
        cancellationToken.ThrowIfCancellationRequested();

        return RecordRejectionCoreAsync(target, step, leaseOwner, workerId: null, expectedVersion, failureReason, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<DurableTaskStepCommitResult> RecordRejectionAsync(
        DurableTaskAggregateTarget target,
        DurableTaskEffectStep step,
        string leaseOwner,
        string workerId,
        long expectedVersion,
        string failureReason,
        CancellationToken cancellationToken = default)
    {
        ValidateTargetAndStep(target, step, expectedVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        DurableTaskWorkerIdentity.ValidateWorkerId(workerId, nameof(workerId));
        ArgumentException.ThrowIfNullOrWhiteSpace(failureReason);
        cancellationToken.ThrowIfCancellationRequested();

        return RecordRejectionCoreAsync(target, step, leaseOwner, workerId, expectedVersion, failureReason, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<DurableTaskStreamHead> ReadHeadAsync(
        DurableTaskAggregateTarget target,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.Validate();
        cancellationToken.ThrowIfCancellationRequested();

        ReadModelEntry<DurableTaskStreamHeadState> entry = await ReadStreamHeadStateAsync(
            target, HeadKey(target), cancellationToken).ConfigureAwait(false);
        return entry.Value is { } state
            ? new DurableTaskStreamHead(
                state.TenantId,
                state.Domain,
                state.AggregateId,
                state.Version,
                state.LastGlobalPosition,
                state.LastStepKey)
            : new DurableTaskStreamHead(target.TenantId, target.Domain, target.AggregateId, 0, 0, null);
    }

    /// <inheritdoc/>
    public async Task<DurableTaskStoredEvent?> ReadEventAsync(
        DurableTaskAggregateTarget target,
        long sequenceNumber,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.Validate();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sequenceNumber);
        cancellationToken.ThrowIfCancellationRequested();

        ReadModelEntry<DurableTaskStoredEvent> entry = await _store
            .GetAsync<DurableTaskStoredEvent>(_storeName, EventKey(target, sequenceNumber), cancellationToken)
            .ConfigureAwait(false);
        if (entry.Value is not { } stored)
        {
            return null;
        }

        ValidateStoredEvent(stored, target, sequenceNumber);
        return stored;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<DurableTaskStoredEvent>> ReadEventsAsync(
        DurableTaskAggregateTarget target,
        long fromSequenceInclusive = 1,
        long? toSequenceInclusive = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.Validate();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fromSequenceInclusive);
        cancellationToken.ThrowIfCancellationRequested();

        DurableTaskStreamHead head = await ReadHeadAsync(target, cancellationToken).ConfigureAwait(false);
        if (head.Version == 0 || fromSequenceInclusive > head.Version)
        {
            return [];
        }

        long endSequence = toSequenceInclusive.HasValue
            ? Math.Min(toSequenceInclusive.Value, head.Version)
            : head.Version;
        if (endSequence < fromSequenceInclusive)
        {
            return [];
        }

        var events = new List<DurableTaskStoredEvent>(checked((int)(endSequence - fromSequenceInclusive + 1)));
        for (long sequence = fromSequenceInclusive; sequence <= endSequence; sequence++)
        {
            DurableTaskStoredEvent? stored = await ReadEventAsync(target, sequence, cancellationToken).ConfigureAwait(false);
            if (stored is null)
            {
                throw new InvalidOperationException(
                    string.Create(CultureInfo.InvariantCulture, $"The persisted Durable Task stream event at sequence {sequence} is missing."));
            }

            events.Add(stored);
        }

        return events;
    }

    /// <inheritdoc/>
    public async Task<long> AppendNonTaskEventsAsync(
        DurableTaskAggregateTarget target,
        long expectedVersion,
        IReadOnlyList<DurableTaskStepEvent> events,
        string actorId,
        string correlationId,
        string messageId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.Validate();
        ArgumentOutOfRangeException.ThrowIfNegative(expectedVersion);
        ArgumentNullException.ThrowIfNull(events);
        if (events.Count == 0)
        {
            throw new ArgumentException("At least one event is required.", nameof(events));
        }

        ValidateEvents(events);
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);
        ArgumentException.ThrowIfNullOrWhiteSpace(correlationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        cancellationToken.ThrowIfCancellationRequested();

        string headKey = HeadKey(target);
        ReadModelEntry<DurableTaskStreamHeadState> headEntry = await ReadStreamHeadStateAsync(
            target, headKey, cancellationToken).ConfigureAwait(false);
        long currentVersion = headEntry.Value?.Version ?? 0;
        if (currentVersion != expectedVersion)
        {
            throw new InvalidOperationException(
                string.Create(CultureInfo.InvariantCulture, $"Expected aggregate stream version {expectedVersion} but observed {currentVersion}."));
        }

        long firstGlobalPosition = await AllocateGlobalPositionsAsync(events.Count, cancellationToken).ConfigureAwait(false);
        long newVersion = checked(expectedVersion + events.Count);
        long lastGlobalPosition = checked(firstGlobalPosition + events.Count - 1);

        var storedEvents = new DurableTaskStoredEvent[events.Count];
        for (int i = 0; i < events.Count; i++)
        {
            DurableTaskStepEvent source = events[i];
            storedEvents[i] = new DurableTaskStoredEvent(
                target.TenantId,
                target.Domain,
                target.AggregateId,
                checked(expectedVersion + 1 + i),
                checked(firstGlobalPosition + i),
                source.EventTypeName,
                source.Payload.ToArray(),
                source.OccurredAt,
                actorId,
                string.Empty,
                string.Empty,
                string.Empty)
            {
                CorrelationId = correlationId,
                MessageId = messageId,
            };
        }

        var nextHead = new DurableTaskStreamHeadState(
            target.TenantId,
            target.Domain,
            target.AggregateId,
            newVersion,
            lastGlobalPosition,
            null);

        if (_store is IReadModelBatchStore batchStore)
        {
            bool isTransactionQualified = batchStore.GetStoreProfile(_storeName) == ReadModelBatchStoreProfile.TransactionQualified;
            if (_options.RequireTransactionQualified && !isTransactionQualified)
            {
                _ = DurableTaskStreamHeadKeys.RequireTransactionQualified(_store, _storeName);
            }

            bool recoverable = !isTransactionQualified && _store is IReadModelRecoveryScopeStore;
            string batchId = DurableTaskAdmission.Hash(Encoding.UTF8.GetBytes(messageId));

            for (int attempt = 0; attempt < MaxNonTaskHeadContentionRetries; attempt++)
            {
                var operations = new List<ReadModelBatchOperation>(storedEvents.Length + 1);
                foreach (DurableTaskStoredEvent storedEvent in storedEvents)
                {
                    operations.Add(ReadModelBatchOperation.Write(
                        EventKey(target, storedEvent.SequenceNumber),
                        storedEvent,
                        ReadModelBatchConcurrency.CreateOnly));
                }

                operations.Add(ReadModelBatchOperation.Write(
                    headKey,
                    nextHead,
                    headEntry.Value is null
                        ? ReadModelBatchConcurrency.CreateOnly
                        : ReadModelBatchConcurrency.Match(headEntry.ETag!)));

                var scope = new ReadModelBatchScope(
                    _storeName,
                    target.TenantId,
                    target.Domain,
                    target.AggregateId,
                    NonTaskAppendProjectionType,
                    attempt == 0 ? batchId : string.Create(CultureInfo.InvariantCulture, $"{batchId}-{attempt}"));
                var batch = new ReadModelBatch(scope, operations)
                {
                    DiscoverableRecovery = recoverable,
                    RetainManifestForRecovery = recoverable,
                };
                ReadModelBatchResult result = await batchStore
                    .ExecuteAsync(batch, cancellationToken)
                    .ConfigureAwait(false);
                if (result.IsSuccess)
                {
                    return newVersion;
                }

                if (result.Status == ReadModelBatchStatus.Conflict)
                {
                    headEntry = await ReadStreamHeadStateAsync(target, headKey, cancellationToken).ConfigureAwait(false);
                    if ((headEntry.Value?.Version ?? 0) == expectedVersion)
                    {
                        continue;
                    }
                }

                throw new InvalidOperationException("Concurrent modification prevented the aggregate stream append.");
            }

            throw new InvalidOperationException("Concurrent modification prevented the aggregate stream append.");
        }

        if (_options.RequireTransactionQualified)
        {
            _ = DurableTaskStreamHeadKeys.RequireTransactionQualified(_store, _storeName);
        }

        foreach (DurableTaskStoredEvent storedEvent in storedEvents)
        {
            bool saved = await _store.TrySaveAsync(
                _storeName,
                EventKey(target, storedEvent.SequenceNumber),
                storedEvent,
                string.Empty,
                cancellationToken).ConfigureAwait(false);
            if (!saved)
            {
                throw new InvalidOperationException("Concurrent modification prevented the aggregate stream append.");
            }
        }

        bool headSaved = await _store.TrySaveAsync(
            _storeName,
            headKey,
            nextHead,
            headEntry.ETag ?? string.Empty,
            cancellationToken).ConfigureAwait(false);
        if (!headSaved)
        {
            throw new InvalidOperationException("Concurrent modification prevented the aggregate stream append.");
        }

        return newVersion;
    }

    /// <inheritdoc/>
    public async Task<bool> RecoverExpiredBatchAsync(
        string taskId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(taskId);
        cancellationToken.ThrowIfCancellationRequested();

        if (_store is not IReadModelRecoveryScopeStore recovery)
        {
            return false;
        }

        IReadOnlyList<ReadModelBatchScope> scopes = await TryReadExpiredBatchScopesAsync(taskId, cancellationToken).ConfigureAwait(false);
        if (scopes.Count == 0)
        {
            return false;
        }

        bool anyRecovered = false;
        foreach (ReadModelBatchScope scope in scopes)
        {
            ReadModelPendingBatchRecoveryResult retired = await RetireScopeAsync(recovery, scope, cancellationToken)
                .ConfigureAwait(false);
            if (!retired.IsResolved)
            {
                throw new IOException("The expired Durable Task step commit batch could not be retired.");
            }

            anyRecovered |= retired.WasRecovered;
        }

        return anyRecovered;
    }

    /// <inheritdoc/>
    public async Task<DurableTaskLease?> TakeOverWithBatchRecoveryAsync(
        DurableTaskExecution execution,
        string taskId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(execution);
        ArgumentException.ThrowIfNullOrWhiteSpace(taskId);
        cancellationToken.ThrowIfCancellationRequested();

        _ = await RecoverExpiredBatchAsync(taskId, cancellationToken).ConfigureAwait(false);
        return await execution.TryAcquireAsync(taskId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<DurableTaskLease?> TakeOverWithBatchRecoveryAsync(
        DurableTaskExecution execution,
        string taskId,
        DurableTaskWorkerIdentity worker,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(execution);
        ArgumentException.ThrowIfNullOrWhiteSpace(taskId);
        ArgumentNullException.ThrowIfNull(worker);
        cancellationToken.ThrowIfCancellationRequested();

        _ = await RecoverExpiredBatchAsync(taskId, cancellationToken).ConfigureAwait(false);
        return await execution.TryAcquireAsync(taskId, worker, cancellationToken).ConfigureAwait(false);
    }

    private async Task<DurableTaskStepCommitResult> RecordRejectionCoreAsync(
        DurableTaskAggregateTarget target,
        DurableTaskEffectStep step,
        string leaseOwner,
        string? workerId,
        long expectedVersion,
        string failureReason,
        CancellationToken cancellationToken)
    {
        DurableTaskStepCommitResult existing = await LookupStepAsync(target, step, expectedVersion, cancellationToken).ConfigureAwait(false);
        if (existing.Outcome != DurableTaskEffectLookup.Absent)
        {
            return existing;
        }

        ReadModelEntry<DurableTaskAdmissionState> admissionEntry = await ReadActiveAdmissionAsync(
            step, leaseOwner, workerId, cancellationToken).ConfigureAwait(false);

        var rejectedOutcome = new DurableTaskStepOutcomeState(
            target.TenantId,
            target.Domain,
            target.AggregateId,
            step.Task.TaskId,
            step.Number,
            step.Key,
            step.Task.RequestSha256,
            expectedVersion,
            DurableTaskEffectLookup.Rejected,
            null,
            0,
            null,
            failureReason,
            _time.GetUtcNow());

        string admissionKey = DurableTaskAdmission.ValidateAndGetKey(step.Task.Scope, step.Task.RequestSha256);
        string outcomeKey = OutcomeKey(target, step.Key);

        bool recorded;
        if (_store is IReadModelBatchStore batchStore)
        {
            bool isTransactionQualified = batchStore.GetStoreProfile(_storeName) == ReadModelBatchStoreProfile.TransactionQualified;
            if (_options.RequireTransactionQualified && !isTransactionQualified)
            {
                _ = DurableTaskStreamHeadKeys.RequireTransactionQualified(_store, _storeName);
            }

            ReadModelBatchOperation[] operations =
            [
                ReadModelBatchOperation.Write(
                    admissionKey,
                    admissionEntry.Value!,
                    ReadModelBatchConcurrency.Match(admissionEntry.ETag!)),
                ReadModelBatchOperation.Write(
                    outcomeKey,
                    rejectedOutcome,
                    ReadModelBatchConcurrency.CreateOnly),
            ];
            bool recoverable = !isTransactionQualified && _store is IReadModelRecoveryScopeStore;
            var batchScope = new ReadModelBatchScope(
                _storeName,
                step.Task.Scope.TenantId,
                RecoveryDomain,
                RecoveryAggregateId(step.Task.TaskId, step.Fence),
                RejectBatchProjectionType,
                string.Create(CultureInfo.InvariantCulture, $"{step.Number}-{step.Fence}-{UniqueIdHelper.GenerateSortableUniqueStringId()}"));
            var batch = new ReadModelBatch(batchScope, operations)
            {
                DiscoverableRecovery = recoverable,
                RetainManifestForRecovery = recoverable,
                RecoveryRequestDigest = recoverable ? step.Task.RequestSha256 : null,
            };

            ReadModelBatchResult result = await ExecuteGuardedBatchAsync(
                batchStore,
                batch,
                admissionEntry.Value!,
                cancellationToken).ConfigureAwait(false);
            if (result.IsSuccess)
            {
                return new DurableTaskStepCommitResult(
                    DurableTaskEffectLookup.Rejected,
                    FailureReason: failureReason);
            }

            if (result.Status is ReadModelBatchStatus.Incomplete or ReadModelBatchStatus.Indeterminate)
            {
                ReadModelEntry<DurableTaskAdmissionState> postAdmission = await _store
                    .GetAsync<DurableTaskAdmissionState>(_storeName, admissionKey, cancellationToken)
                    .ConfigureAwait(false);
                ReadModelEntry<DurableTaskStepOutcomeState> postOutcome = await _store
                    .GetAsync<DurableTaskStepOutcomeState>(_storeName, outcomeKey, cancellationToken)
                    .ConfigureAwait(false);
                if (!string.IsNullOrEmpty(postAdmission.ETag)
                    && !string.IsNullOrEmpty(postOutcome.ETag)
                    && postOutcome.Value is not null)
                {
                    DurableTaskStepCommitResult observedAfterIncomplete = EvaluateOutcome(
                        postOutcome.Value,
                        target,
                        step,
                        expectedVersion);
                    if (observedAfterIncomplete.Outcome != DurableTaskEffectLookup.Absent)
                    {
                        return observedAfterIncomplete;
                    }
                }

                throw new IOException("The Durable Task step rejection batch did not complete cleanly and requires recovery.");
            }

            recorded = false;
        }
        else
        {
            if (_options.RequireTransactionQualified)
            {
                _ = DurableTaskStreamHeadKeys.RequireTransactionQualified(_store, _storeName);
            }

            _ = await ReadActiveAdmissionAsync(step, leaseOwner, workerId, cancellationToken).ConfigureAwait(false);
            recorded = await _store.TrySaveAsync(
                _storeName,
                outcomeKey,
                rejectedOutcome,
                string.Empty,
                cancellationToken).ConfigureAwait(false);
        }

        if (recorded)
        {
            return new DurableTaskStepCommitResult(
                DurableTaskEffectLookup.Rejected,
                FailureReason: failureReason);
        }

        DurableTaskStepCommitResult observed = await LookupStepAsync(target, step, expectedVersion, cancellationToken).ConfigureAwait(false);
        if (observed.Outcome != DurableTaskEffectLookup.Absent)
        {
            return observed;
        }

        _ = await ReadActiveAdmissionAsync(step, leaseOwner, workerId, cancellationToken).ConfigureAwait(false);
        throw new IOException("The Durable Task step rejection encountered transient contention and may be retried.");
    }

    private async Task<bool> TryCommitWithoutBatchStoreAsync(
        DurableTaskAggregateTarget target,
        DurableTaskEffectStep step,
        string leaseOwner,
        string? workerId,
        string headKey,
        ReadModelEntry<DurableTaskStreamHeadState> headEntry,
        DurableTaskStreamHeadState nextHead,
        string outcomeKey,
        DurableTaskStepOutcomeState committedOutcome,
        DurableTaskStoredEvent[] storedEvents,
        CancellationToken cancellationToken)
    {
        _ = await ReadActiveAdmissionAsync(step, leaseOwner, workerId, cancellationToken).ConfigureAwait(false);
        foreach (DurableTaskStoredEvent storedEvent in storedEvents)
        {
            if (!await _store.TrySaveAsync(
                    _storeName,
                    EventKey(target, storedEvent.SequenceNumber),
                    storedEvent,
                    string.Empty,
                    cancellationToken).ConfigureAwait(false))
            {
                return false;
            }
        }

        if (!await _store.TrySaveAsync(
                _storeName,
                headKey,
                nextHead,
                headEntry.ETag ?? string.Empty,
                cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        return await _store.TrySaveAsync(
            _storeName,
            outcomeKey,
            committedOutcome,
            string.Empty,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<DurableTaskStepCommitResult> ReconcileCommitFailureAsync(
        DurableTaskAggregateTarget target,
        DurableTaskEffectStep step,
        string leaseOwner,
        string? workerId,
        long expectedVersion,
        bool rejectOnVersionMismatch,
        string headKey,
        CancellationToken cancellationToken)
    {
        DurableTaskStepCommitResult observed = await LookupStepAsync(target, step, expectedVersion, cancellationToken).ConfigureAwait(false);
        if (observed.Outcome != DurableTaskEffectLookup.Absent)
        {
            return observed;
        }

        _ = await ReadActiveAdmissionAsync(step, leaseOwner, workerId, cancellationToken).ConfigureAwait(false);

        ReadModelEntry<DurableTaskStreamHeadState> currentHead = await ReadStreamHeadStateAsync(
            target, headKey, cancellationToken).ConfigureAwait(false);
        if ((currentHead.Value?.Version ?? 0) != expectedVersion)
        {
            if (!rejectOnVersionMismatch)
            {
                return new DurableTaskStepCommitResult(
                    DurableTaskEffectLookup.Absent,
                    FailureReason: "concurrent_version_mismatch");
            }

            return await RecordRejectionCoreAsync(
                target,
                step,
                leaseOwner,
                workerId,
                expectedVersion,
                "expected_version_mismatch",
                cancellationToken).ConfigureAwait(false);
        }

        throw new IOException("The Durable Task step commit encountered transient contention and may be retried.");
    }

    private static async Task<ReadModelPendingBatchRecoveryResult> RetireScopeAsync(
        IReadModelRecoveryScopeStore recovery,
        ReadModelBatchScope scope,
        CancellationToken cancellationToken)
    {
        ReadModelPendingBatchRecoveryResult last = new(false, "recovery-unavailable");
        int unavailableRetries = 0;
        for (int attempt = 0; attempt < MaxRecoveryRetireRetries; attempt++)
        {
            last = await recovery.RetireRecoveryScopeAsync(scope, cancellationToken).ConfigureAwait(false);
            if (last.IsResolved)
            {
                return last;
            }

            if (last.Reason is "recovery-scope-conflict" or "recovery-incomplete")
            {
                await Task.Yield();
                continue;
            }

            if (last.Reason == "recovery-unavailable" && unavailableRetries < 3)
            {
                unavailableRetries++;
                await Task.Yield();
                continue;
            }

            break;
        }

        return last;
    }

    private static string RecoveryAggregateId(string taskId, long fence)
        => string.Create(CultureInfo.InvariantCulture, $"{taskId}:f{fence}");

    private async Task<ReadModelEntry<DurableTaskAdmissionState>> ReadActiveAdmissionAsync(
        DurableTaskEffectStep step,
        string leaseOwner,
        string? workerId,
        CancellationToken cancellationToken)
    {
        ReadModelEntry<DurableTaskAdmissionState> entry = await _admission
            .ReadStateForStepAsync(step.Task, cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset now = _time.GetUtcNow();
        if (string.IsNullOrEmpty(entry.ETag)
            || !DurableTaskAdmission.IsStepExecutionActive(
                entry.Value,
                step,
                leaseOwner,
                workerId,
                _options.RequireRunningStatus,
                now)
            || entry.Value?.Execution?.ExpiresAt is not { } expiresAt
            || !DurableTaskAdmission.IsWithinExclusiveDeadline(expiresAt, _options.ClockSkewSafetyMargin, now))
        {
            throw new InvalidOperationException("The Durable Task lease is no longer active.");
        }

        return entry;
    }

    private async Task<ReadModelBatchResult> ExecuteGuardedBatchAsync(
        IReadModelBatchStore batchStore,
        ReadModelBatch batch,
        DurableTaskAdmissionState state,
        CancellationToken cancellationToken)
    {
        DateTimeOffset now = _time.GetUtcNow();
        if (state.Execution?.ExpiresAt is not { } expiresAt
            || !DurableTaskAdmission.IsWithinExclusiveDeadline(expiresAt, _options.ClockSkewSafetyMargin, now))
        {
            throw new InvalidOperationException("The Durable Task lease is no longer active.");
        }

        if (!_options.RequireTransactionQualified && _options.ClockSkewSafetyMargin == TimeSpan.Zero)
        {
            return await batchStore.ExecuteAsync(batch, cancellationToken).ConfigureAwait(false);
        }

        TimeSpan remaining = (expiresAt - now) - _options.ClockSkewSafetyMargin;
        TimeSpan maxTimerDelay = TimeSpan.FromMilliseconds(int.MaxValue);
        if (remaining > maxTimerDelay)
        {
            remaining = maxTimerDelay;
        }

        using var leaseDeadlineCts = new CancellationTokenSource(remaining, _time);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, leaseDeadlineCts.Token);
        try
        {
            return await batchStore.ExecuteAsync(batch, linkedCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (leaseDeadlineCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new InvalidOperationException("The Durable Task lease is no longer active.");
        }
    }

    private async Task<IReadOnlyList<ReadModelBatchScope>> TryReadExpiredBatchScopesAsync(string taskId, CancellationToken cancellationToken)
    {
        ReadModelEntry<DurableTaskIndexState> index = await _store
            .GetAsync<DurableTaskIndexState>(_storeName, DurableTaskAdmission.IndexKey(taskId), cancellationToken)
            .ConfigureAwait(false);
        if (index.Value is not { } reservation
            || !string.Equals(reservation.TaskId, taskId, StringComparison.Ordinal)
            || reservation.AdmissionKey?.StartsWith(AdmissionKeyPrefix, StringComparison.Ordinal) != true)
        {
            return [];
        }

        ReadModelEntry<DurableTaskAdmissionState> entry = await _store
            .GetAsync<DurableTaskAdmissionState>(_storeName, reservation.AdmissionKey, cancellationToken)
            .ConfigureAwait(false);
        if (entry.Value is not { Task: { } task, Execution: { PreparedStep: null } execution } state
            || !string.Equals(task.TaskId, taskId, StringComparison.Ordinal)
            || !string.Equals(DurableTaskAdmission.ValidateAndGetKey(state.Scope, task.RequestSha256), reservation.AdmissionKey, StringComparison.Ordinal)
            || execution.Fence <= 0
            || execution.ExpiresAt is not { } expiresAt
            || expiresAt > _time.GetUtcNow()
            || !DurableTaskExecutionState.IsLeased(execution.Progress.Status)
            || !execution.Progress.EffectPending)
        {
            return [];
        }

        string recoveryAggregateId = RecoveryAggregateId(task.TaskId, execution.Fence);
        return
        [
            new ReadModelBatchScope(
                _storeName,
                task.Scope.TenantId,
                RecoveryDomain,
                recoveryAggregateId,
                CommitBatchProjectionType,
                "recover"),
            new ReadModelBatchScope(
                _storeName,
                task.Scope.TenantId,
                RecoveryDomain,
                recoveryAggregateId,
                RejectBatchProjectionType,
                "recover"),
        ];
    }

    private Task<ReadModelEntry<DurableTaskStreamHeadState>> ReadStreamHeadStateAsync(
        DurableTaskAggregateTarget target,
        string headKey,
        CancellationToken cancellationToken)
    {
        _ = headKey;
        return DurableTaskStreamHeadKeys.ReadStreamHeadStateAsync(_store, _storeName, target, cancellationToken);
    }

    private async Task<long> AllocateGlobalPositionsAsync(int count, CancellationToken cancellationToken)
    {
        for (int attempt = 0; attempt < MaxGlobalPositionRetries; attempt++)
        {
            ReadModelEntry<DurableTaskGlobalPositionState> entry = await _store
                .GetAsync<DurableTaskGlobalPositionState>(_storeName, GlobalPositionKey, cancellationToken)
                .ConfigureAwait(false);
            long current = entry.Value?.LastPosition ?? 0;
            if (current < 0)
            {
                throw new InvalidOperationException("The persisted Durable Task global position counter is inconsistent.");
            }

            long next = checked(current + count);
            if (await _store.TrySaveAsync(
                    _storeName,
                    GlobalPositionKey,
                    new DurableTaskGlobalPositionState(next),
                    entry.ETag ?? string.Empty,
                    cancellationToken).ConfigureAwait(false))
            {
                return checked(current + 1);
            }
        }

        throw new IOException("Durable Task global position allocation exceeded the retry budget.");
    }

    private static DurableTaskStepCommitResult EvaluateOutcome(
        DurableTaskStepOutcomeState outcome,
        DurableTaskAggregateTarget target,
        DurableTaskEffectStep step,
        long expectedVersion)
    {
        bool matches =
            string.Equals(outcome.TenantId, target.TenantId, StringComparison.Ordinal)
            && string.Equals(outcome.Domain, target.Domain, StringComparison.Ordinal)
            && string.Equals(outcome.AggregateId, target.AggregateId, StringComparison.Ordinal)
            && string.Equals(outcome.TaskId, step.Task.TaskId, StringComparison.Ordinal)
            && outcome.StepNumber == step.Number
            && string.Equals(outcome.StepKey, step.Key, StringComparison.Ordinal)
            && string.Equals(outcome.RequestSha256, step.Task.RequestSha256, StringComparison.Ordinal)
            && outcome.ExpectedVersion == expectedVersion;

        if (!matches)
        {
            return new DurableTaskStepCommitResult(
                DurableTaskEffectLookup.Unresolved,
                FailureReason: "step_outcome_binding_mismatch");
        }

        return outcome.Outcome switch
        {
            DurableTaskEffectLookup.Committed when outcome.CommittedVersion is { } committedVersion
                && outcome.EventCount > 0
                && committedVersion == checked(expectedVersion + outcome.EventCount)
                && !string.IsNullOrWhiteSpace(outcome.Receipt)
                => new DurableTaskStepCommitResult(
                    DurableTaskEffectLookup.Committed,
                    committedVersion,
                    outcome.EventCount,
                    outcome.Receipt),

            DurableTaskEffectLookup.Rejected when outcome.CommittedVersion is null
                && outcome.EventCount == 0
                && outcome.Receipt is null
                => new DurableTaskStepCommitResult(
                    DurableTaskEffectLookup.Rejected,
                    FailureReason: outcome.FailureReason),

            _ => new DurableTaskStepCommitResult(
                DurableTaskEffectLookup.Unresolved,
                FailureReason: outcome.FailureReason ?? "step_outcome_unresolved"),
        };
    }

    private static void ValidateTargetAndStep(
        DurableTaskAggregateTarget target,
        DurableTaskEffectStep step,
        long expectedVersion)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.Validate();
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(step.Task);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(step.Number);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(step.Fence);
        ArgumentOutOfRangeException.ThrowIfNegative(expectedVersion);

        if (!DurableTaskEffectStep.TryParseKey(step.Task.TaskId, step.Key, out int parsedNumber)
            || parsedNumber != step.Number)
        {
            throw new ArgumentException("The Durable Task step key must match the canonical {taskId}/step/{number} format.", nameof(step));
        }

        if (!DurableTaskAdmission.IsSha256(step.Task.RequestSha256))
        {
            throw new ArgumentException("The Durable Task request digest must be a lowercase SHA-256 hex string.", nameof(step));
        }

        if (!string.Equals(target.TenantId, step.Task.Scope.TenantId, StringComparison.Ordinal))
        {
            throw new ArgumentException("The aggregate target tenant must match the admitted Durable Task tenant.", nameof(target));
        }
    }

    private static void ValidateEvents(IReadOnlyList<DurableTaskStepEvent> events)
    {
        for (int i = 0; i < events.Count; i++)
        {
            DurableTaskStepEvent ev = events[i]
                ?? throw new ArgumentException("Step commit events must not contain null elements.", nameof(events));
            if (string.IsNullOrWhiteSpace(ev.EventTypeName))
            {
                throw new ArgumentException("Each step commit event requires a non-empty event type name.", nameof(events));
            }

            if (ev.Payload is null)
            {
                throw new ArgumentException("Each step commit event requires a non-null payload.", nameof(events));
            }
        }
    }

    private static void ValidateStoredEvent(
        DurableTaskStoredEvent stored,
        DurableTaskAggregateTarget target,
        long expectedSequence)
    {
        if (!string.Equals(stored.TenantId, target.TenantId, StringComparison.Ordinal)
            || !string.Equals(stored.Domain, target.Domain, StringComparison.Ordinal)
            || !string.Equals(stored.AggregateId, target.AggregateId, StringComparison.Ordinal)
            || stored.SequenceNumber != expectedSequence
            || stored.Payload is null)
        {
            throw new InvalidOperationException("The persisted Durable Task stream event is inconsistent.");
        }
    }

    private static string TargetHash(DurableTaskAggregateTarget target)
        => DurableTaskStreamHeadKeys.TargetHash(target);

    private static string StepHash(DurableTaskAggregateTarget target, string stepKey)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new[] { target.TenantId, target.Domain, target.AggregateId, stepKey });
        return DurableTaskAdmission.Hash(bytes);
    }

    private static string HeadKey(DurableTaskAggregateTarget target)
        => DurableTaskStreamHeadKeys.HeadKey(target);

    private static string EventKey(DurableTaskAggregateTarget target, long sequenceNumber)
        => string.Create(CultureInfo.InvariantCulture, $"{EventKeyPrefix}{TargetHash(target)}-{sequenceNumber}");

    private static string OutcomeKey(DurableTaskAggregateTarget target, string stepKey)
        => OutcomeKeyPrefix + StepHash(target, stepKey);
}
