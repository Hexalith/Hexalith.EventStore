using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Client.Projections;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Admits one task per authorized scope and atomically consumes its optional confirmation artifact.</summary>
/// <param name="store">The EventStore conditional state-store interface.</param>
/// <param name="storeName">An isolated store component providing strong reads and first-write CAS.</param>
/// <param name="authorization">The host-owned current authority and operation policy.</param>
/// <param name="timeProvider">The UTC clock used for confirmation expiry.</param>
/// <remarks>The host constructs this service for its authenticated admission, confirmation, status, cancellation and owner step lookup components. This type does not expose an HTTP route or register a runtime on its own.</remarks>
public sealed class DurableTaskAdmission(
    IReadModelStore store,
    string storeName,
    IDurableTaskAdmissionAuthorizer authorization,
    TimeProvider timeProvider)
{
    private const int MaxWrites = 8;
    private const string AdmissionKeyPrefix = "durable-task-admission-v1-";
    private const string IndexKeyPrefix = "durable-task-id-v1-";
    private const string GuardedAdmissionDomain = "durable-task-admission";
    private const string GuardedAdmissionProjectionType = "durable-task-guarded-admission-v1";
    private const string GuardedReceiptDomain = "durable-task-step-receipt";
    private const string GuardedReceiptProjectionType = "durable-task-guarded-receipt-v1";
    private static readonly TimeSpan ConfirmationLifetime = TimeSpan.FromMinutes(15);

    private readonly IReadModelStore _store = store ?? throw new ArgumentNullException(nameof(store));
    private readonly string _storeName = !string.IsNullOrWhiteSpace(storeName) ? storeName : throw new ArgumentException("A state component is required.", nameof(storeName));
    private readonly IDurableTaskAdmissionAuthorizer _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
    private readonly TimeProvider _time = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    /// <summary>Gets the UTC clock used for confirmation expiry and lease-expiry evaluation.</summary>
    internal TimeProvider Time => _time;

    /// <summary>Gets the underlying conditional state store.</summary>
    internal IReadModelStore Store => _store;

    /// <summary>Gets the configured state-store component name.</summary>
    internal string StoreName => _storeName;

    /// <summary>Issues an opaque token to a currently authorized interactive caller.</summary>
    public async Task<string?> IssueConfirmationAsync(
        DurableTaskScope scope,
        string requestSha256,
        CancellationToken cancellationToken = default)
    {
        string key = ValidateAndGetKey(scope, requestSha256);
        for (int attempt = 0; attempt < MaxWrites; attempt++)
        {
            DurableTaskAdmissionAuthority decision = await AuthorizeAsync(scope, requestSha256, cancellationToken).ConfigureAwait(false);
            if (!decision.Allowed || !decision.RequiresConfirmation || !IsSha256(decision.ConfirmationBindingSha256))
            {
                return null;
            }

            ReadModelEntry<DurableTaskAdmissionState> entry = await ReadAsync(scope, key, cancellationToken).ConfigureAwait(false);
            if (entry.Value?.Task is not null)
            {
                return null;
            }

            if (await AuthorizeAsync(scope, requestSha256, cancellationToken).ConfigureAwait(false) != decision)
            {
                return null;
            }

            byte[] token = RandomNumberGenerator.GetBytes(32);
            var confirmation = new DurableTaskConfirmationState(
                Hash(token), requestSha256, decision.ConfirmationBindingSha256!, _time.GetUtcNow() + ConfirmationLifetime);
            var next = new DurableTaskAdmissionState(scope, confirmation, null);
            if (await TrySaveAsync(key, entry, next, cancellationToken).ConfigureAwait(false))
            {
                return Convert.ToHexStringLower(token);
            }
        }

        throw new InvalidOperationException("Durable Task confirmation contention exceeded the retry budget.");
    }

    /// <summary>Admits the current intent or reauthorizes and returns its original committed task.</summary>
    public Task<DurableTaskAdmissionResult> AdmitAsync(
        DurableTaskScope scope,
        string requestSha256,
        string? confirmationToken = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        return AdmitCoreAsync(scope, requestSha256, privateIntentPayload: null, delegationProvenancePayload: null, expectedStreamVersion: null, confirmationToken, cancellationToken);
    }

    /// <summary>Admits the current intent together with a bounded private workflow intent or reauthorizes and returns its original committed task.</summary>
    /// <param name="scope">The original tenant, actor, operation and idempotency scope.</param>
    /// <param name="requestSha256">The canonical lowercase SHA-256 digest of the normalized request.</param>
    /// <param name="privateIntent">The bounded private workflow intent persisted atomically with the admission.</param>
    /// <param name="confirmationToken">The optional opaque confirmation token when the authority requires confirmation.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The admission outcome and committed task admission when admitted. Private intent is never returned in this result.</returns>
    public Task<DurableTaskAdmissionResult> AdmitAsync(
        DurableTaskScope scope,
        string requestSha256,
        DurableTaskPrivateIntent privateIntent,
        string? confirmationToken = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(privateIntent);
        privateIntent.Validate();
        return AdmitCoreAsync(scope, requestSha256, privateIntent.Payload, delegationProvenancePayload: null, expectedStreamVersion: null, confirmationToken, cancellationToken);
    }

    /// <summary>Admits the current intent with optional bounded private intent, non-bearer delegation provenance, and an atomic expected aggregate stream version guard, or reauthorizes and returns its original committed task.</summary>
    /// <param name="scope">The original tenant, actor, operation and idempotency scope.</param>
    /// <param name="requestSha256">The canonical lowercase SHA-256 digest of the normalized request.</param>
    /// <param name="options">The validated private intent, delegation provenance, stream-version guard, and confirmation options.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The admission outcome and committed task admission when admitted. Private intent and delegation provenance are never returned in this result.</returns>
    /// <remarks>When <see cref="DurableTaskGuardedAdmissionOptions.ExpectedStreamVersion"/> is set, new admissions require a <see cref="ReadModelBatchStoreProfile.TransactionQualified"/> store and fail closed without non-atomic fallback. Authorized retries of an already-committed key return the original task even after the stream head advances, without replacing the original provenance.</remarks>
    public Task<DurableTaskAdmissionResult> AdmitAsync(
        DurableTaskScope scope,
        string requestSha256,
        DurableTaskGuardedAdmissionOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(options);
        _ = ValidateAndGetKey(scope, requestSha256);
        options.Validate();
        if (options.ExpectedStreamVersion is { } streamGuard)
        {
            if (!string.Equals(streamGuard.Target.TenantId, scope.TenantId, StringComparison.Ordinal))
            {
                throw new ArgumentException("The expected stream target tenant must match the Durable Task scope tenant.", nameof(options));
            }

            _ = DurableTaskStreamHeadKeys.RequireTransactionQualified(_store, _storeName);
        }

        return AdmitCoreAsync(
            scope,
            requestSha256,
            options.PrivateIntent?.Payload,
            options.DelegationProvenance?.Payload,
            options.ExpectedStreamVersion,
            options.ConfirmationToken,
            cancellationToken);
    }

    private async Task<DurableTaskAdmissionResult> AdmitCoreAsync(
        DurableTaskScope scope,
        string requestSha256,
        string? privateIntentPayload,
        string? delegationProvenancePayload,
        DurableTaskExpectedStreamVersion? expectedStreamVersion,
        string? confirmationToken,
        CancellationToken cancellationToken)
    {
        string key = ValidateAndGetKey(scope, requestSha256);
        string? taskId = null;
        for (int attempt = 0; attempt < MaxWrites; attempt++)
        {
            DurableTaskAdmissionAuthority decision = await AuthorizeAsync(scope, requestSha256, cancellationToken).ConfigureAwait(false);
            if (!decision.Allowed)
            {
                return new(DurableTaskAdmissionOutcome.Denied);
            }

            ReadModelEntry<DurableTaskAdmissionState> entry = await ReadAsync(scope, key, cancellationToken).ConfigureAwait(false);
            decision = await AuthorizeAsync(scope, requestSha256, cancellationToken).ConfigureAwait(false);
            if (!decision.Allowed)
            {
                return new(DurableTaskAdmissionOutcome.Denied);
            }

            if (entry.Value?.Task is { } original)
            {
                return original.RequestSha256 == requestSha256
                    ? new(DurableTaskAdmissionOutcome.Admitted, original)
                    : new(DurableTaskAdmissionOutcome.Conflict);
            }

            DurableTaskConfirmationState? confirmation = entry.Value?.Confirmation;
            DateTimeOffset now = _time.GetUtcNow();
            if (decision.RequiresConfirmation && !Matches(confirmation, confirmationToken, requestSha256, decision.ConfirmationBindingSha256, now))
            {
                return new(DurableTaskAdmissionOutcome.RenewConfirmation);
            }

            if (expectedStreamVersion is { } streamGuard)
            {
                IReadModelBatchStore batchStore = DurableTaskStreamHeadKeys.RequireTransactionQualified(_store, _storeName);
                ReadModelEntry<DurableTaskStreamHeadState> headEntry = await DurableTaskStreamHeadKeys
                    .ReadStreamHeadStateAsync(_store, _storeName, streamGuard.Target, cancellationToken)
                    .ConfigureAwait(false);
                if ((headEntry.Value?.Version ?? 0) != streamGuard.ExpectedVersion)
                {
                    return new(DurableTaskAdmissionOutcome.StaleStreamVersion);
                }

                string candidateTaskId = UniqueIdHelper.GenerateSortableUniqueStringId();
                var guardedTask = new CommittedDurableTaskAdmission(candidateTaskId, scope, requestSha256, now);
                var guardedNext = new DurableTaskAdmissionState(
                    scope,
                    decision.RequiresConfirmation ? confirmation! with { ConsumedBy = guardedTask.TaskId } : null,
                    guardedTask,
                    PrivateIntent: privateIntentPayload,
                    DelegationProvenance: delegationProvenancePayload);

                string headKey = DurableTaskStreamHeadKeys.HeadKey(streamGuard.Target);
                DurableTaskStreamHeadState guardedHead = headEntry.Value ?? DurableTaskStreamHeadKeys.EmptyHead(streamGuard.Target);
                var batchScope = new ReadModelBatchScope(
                    _storeName,
                    scope.TenantId,
                    GuardedAdmissionDomain,
                    candidateTaskId,
                    GuardedAdmissionProjectionType,
                    string.Create(CultureInfo.InvariantCulture, $"admit-{attempt}-{candidateTaskId}"));
                ReadModelBatchOperation[] operations =
                [
                    ReadModelBatchOperation.Write(
                        key,
                        guardedNext,
                        entry.Value is null
                            ? ReadModelBatchConcurrency.CreateOnly
                            : ReadModelBatchConcurrency.Match(entry.ETag!)),
                    ReadModelBatchOperation.Write(
                        IndexKey(candidateTaskId),
                        new DurableTaskIndexState(candidateTaskId, key),
                        ReadModelBatchConcurrency.CreateOnly),
                    ReadModelBatchOperation.Write(
                        headKey,
                        guardedHead,
                        headEntry.Value is null
                            ? ReadModelBatchConcurrency.CreateOnly
                            : ReadModelBatchConcurrency.Match(headEntry.ETag!)),
                ];
                var batch = new ReadModelBatch(batchScope, operations)
                {
                    DiscoverableRecovery = false,
                    RetainManifestForRecovery = false,
                };
                ReadModelBatchResult batchResult = await batchStore.ExecuteAsync(batch, cancellationToken).ConfigureAwait(false);
                if (batchResult.IsSuccess)
                {
                    return new(DurableTaskAdmissionOutcome.Admitted, guardedTask);
                }

                if (batchResult.Status is ReadModelBatchStatus.Incomplete or ReadModelBatchStatus.Indeterminate)
                {
                    ReadModelEntry<DurableTaskAdmissionState> postAdmission = await ReadAsync(scope, key, cancellationToken).ConfigureAwait(false);
                    if (postAdmission.Value?.Task is { } persisted && string.Equals(persisted.TaskId, candidateTaskId, StringComparison.Ordinal))
                    {
                        return new(DurableTaskAdmissionOutcome.Admitted, persisted);
                    }

                    throw new IOException("The Durable Task guarded admission transaction did not complete cleanly.");
                }

                ReadModelEntry<DurableTaskAdmissionState> afterConflict = await ReadAsync(scope, key, cancellationToken).ConfigureAwait(false);
                if (afterConflict.Value?.Task is not null)
                {
                    continue;
                }

                ReadModelEntry<DurableTaskStreamHeadState> postHead = await DurableTaskStreamHeadKeys
                    .ReadStreamHeadStateAsync(_store, _storeName, streamGuard.Target, cancellationToken)
                    .ConfigureAwait(false);
                if ((postHead.Value?.Version ?? 0) != streamGuard.ExpectedVersion)
                {
                    return new(DurableTaskAdmissionOutcome.StaleStreamVersion);
                }

                continue;
            }

            taskId ??= await ReserveTaskIdAsync(key, cancellationToken).ConfigureAwait(false);
            var task = new CommittedDurableTaskAdmission(taskId, scope, requestSha256, now);
            var next = new DurableTaskAdmissionState(
                scope,
                decision.RequiresConfirmation ? confirmation! with { ConsumedBy = task.TaskId } : null,
                task,
                PrivateIntent: privateIntentPayload,
                DelegationProvenance: delegationProvenancePayload);
            if (await TrySaveAsync(key, entry, next, cancellationToken).ConfigureAwait(false))
            {
                return new(DurableTaskAdmissionOutcome.Admitted, task);
            }
        }

        throw new InvalidOperationException("Durable Task admission contention exceeded the retry budget.");
    }

    /// <summary>Reads committed admission by exact authorized scope and normalized intent.</summary>
    public async Task<CommittedDurableTaskAdmission?> GetCommittedAsync(
        DurableTaskScope scope,
        string requestSha256,
        CancellationToken cancellationToken = default)
        => (await ReadAuthorizedAdmissionAsync(scope, requestSha256, cancellationToken).ConfigureAwait(false))?.Task;

    /// <summary>Reads a committed task's progress under current authority for the exact scope and intent.</summary>
    public async Task<DurableTaskProgress?> GetProgressAsync(
        DurableTaskScope scope,
        string requestSha256,
        CancellationToken cancellationToken = default)
    {
        DurableTaskAdmissionState? state = await ReadAuthorizedAdmissionAsync(scope, requestSha256, cancellationToken).ConfigureAwait(false);
        return state is null ? null : state.Execution?.Progress ?? DurableTaskExecutionState.InitialProgress;
    }

    /// <summary>Reads a committed task by identifier under current authority for its original scope and intent.</summary>
    /// <param name="taskId">The platform-generated task identifier.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The committed task and progress, or null when the task is absent or the caller lacks current authority.</returns>
    public async Task<DurableTaskSnapshot?> GetStatusAsync(string taskId, CancellationToken cancellationToken = default)
    {
        if (await ResolveCommittedAsync(taskId, cancellationToken).ConfigureAwait(false) is not { } task)
        {
            return null;
        }

        DurableTaskAdmissionState? state = await ReadAuthorizedAdmissionAsync(task.Scope, task.RequestSha256, cancellationToken).ConfigureAwait(false);
        return state?.Task == task ? new(task, state.Execution?.Progress ?? DurableTaskExecutionState.InitialProgress) : null;
    }

    /// <summary>Cancels a task before its irreversible checkpoint under current authority for its original scope and intent.</summary>
    /// <param name="taskId">The platform-generated task identifier.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The cancellation outcome. A conflict carries the committed status and changes nothing.</returns>
    /// <remarks>Cancellation clears the worker lease, so the fenced worker cannot advance. Committed receipts are retained.</remarks>
    public async Task<DurableTaskCancellationResult> CancelAsync(string taskId, CancellationToken cancellationToken = default)
    {
        if (await GetStatusAsync(taskId, cancellationToken).ConfigureAwait(false) is not { } current)
        {
            return new(DurableTaskCancellationOutcome.NotFound);
        }

        DurableTaskExecutionState next = await UpdateExecutionAsync(current.Task, static state =>
            DurableTaskExecutionState.CanCancel(state.Progress)
                ? state with
                {
                    Owner = null,
                    WorkerId = null,
                    ExpiresAt = null,
                    Progress = state.Progress with { Status = DurableTaskStatus.Cancelled },
                }
                : state, cancellationToken).ConfigureAwait(false);
        return new(
            next.Progress.Status == DurableTaskStatus.Cancelled ? DurableTaskCancellationOutcome.Cancelled : DurableTaskCancellationOutcome.Conflict,
            new DurableTaskSnapshot(current.Task, next.Progress));
    }

    /// <summary>Resolves a delegated owner step to the committed admission that binds its original actor.</summary>
    /// <param name="taskId">The task identifier presented with the owner call.</param>
    /// <param name="stepKey">The stable step key presented with the owner call.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The binding of a step with a committed receipt or a pending owner call, or null for an unknown task, a
    /// noncanonical key, a named recovery step, a step the task has not started or a refused step.</returns>
    /// <remarks>The host exposes this lookup only to an authenticated owner workload. It does not authorize the original
    /// actor: the owner checks the target it derives from the step and re-evaluates the actor's current authority.</remarks>
    public async Task<DurableTaskStepBinding?> ResolveStepAsync(string taskId, string stepKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stepKey);
        if (await ResolveCommittedAsync(taskId, cancellationToken).ConfigureAwait(false) is not { } task
            || !DurableTaskEffectStep.TryParseKey(task.TaskId, stepKey, out int number))
        {
            return null;
        }

        ReadModelEntry<DurableTaskAdmissionState> entry = await ReadAsync(
            task.Scope, ValidateAndGetKey(task.Scope, task.RequestSha256), cancellationToken).ConfigureAwait(false);
        if (entry.Value is not { Task: { } persisted } state || persisted != task)
        {
            return null;
        }

        DurableTaskExecutionState execution = state.Execution ?? DurableTaskExecutionState.Initial;
        if (execution.PreparedStep is not null)
        {
            return null;
        }

        DurableTaskProgress progress = execution.Progress;
        if (number <= progress.Checkpoint)
        {
            return new DurableTaskStepBinding(task, number, stepKey, execution.Fence, progress.Status, progress.Receipts[number - 1])
            {
                LeaseExpiresAt = execution.ExpiresAt,
                PrivateIntent = state.PrivateIntent,
                Clock = _time,
            };
        }

        return number == progress.Checkpoint + 1 && progress.EffectPending
            ? new DurableTaskStepBinding(task, number, stepKey, execution.Fence, progress.Status, null)
            {
                LeaseExpiresAt = execution.ExpiresAt,
                PrivateIntent = state.PrivateIntent,
                Clock = _time,
            }
            : null;
    }

    /// <summary>Resolves the committed admission, progress and private workflow intent by task identifier for a trusted worker.</summary>
    /// <param name="taskId">The committed task identifier.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The worker snapshot including private intent when the task exists; otherwise <see langword="null"/>.</returns>
    /// <remarks>This lookup is for trusted workers only and must never be exposed on public status or progress endpoints.</remarks>
    public async Task<DurableTaskWorkerSnapshot?> ResolveWorkerSnapshotAsync(
        string taskId,
        CancellationToken cancellationToken = default)
    {
        if (await ResolveCommittedStateAsync(taskId, cancellationToken).ConfigureAwait(false) is not { Task: { } task } state)
        {
            return null;
        }

        return new DurableTaskWorkerSnapshot(
            task,
            state.Execution?.Progress ?? DurableTaskExecutionState.InitialProgress,
            state.PrivateIntent)
        {
            DelegationProvenance = state.DelegationProvenance,
        };
    }

    /// <summary>Resolves the committed admission, progress and private workflow intent by scope for a trusted worker.</summary>
    /// <param name="scope">The exact original tenant, actor, operation and idempotency scope.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The worker snapshot including private intent when a task has been committed for the scope; otherwise <see langword="null"/>.</returns>
    /// <remarks>This lookup is for trusted workers only and must never be exposed on public status or progress endpoints.</remarks>
    public async Task<DurableTaskWorkerSnapshot?> ResolveWorkerSnapshotByScopeAsync(
        DurableTaskScope scope,
        CancellationToken cancellationToken = default)
    {
        string key = ValidateScopeAndGetKey(scope);
        cancellationToken.ThrowIfCancellationRequested();
        ReadModelEntry<DurableTaskAdmissionState> entry = await ReadAsync(scope, key, cancellationToken).ConfigureAwait(false);
        return entry.Value is { Task: { } task } state
            ? new DurableTaskWorkerSnapshot(
                task,
                state.Execution?.Progress ?? DurableTaskExecutionState.InitialProgress,
                state.PrivateIntent)
            {
                DelegationProvenance = state.DelegationProvenance,
            }
            : null;
    }

    /// <summary>Determines whether the supplied step currently holds an active, unexpired worker lease eligible for step execution.</summary>
    /// <param name="step">The step identity and lease generation.</param>
    /// <param name="leaseOwner">The worker lease owner identity.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns><see langword="true"/> when the task, lease owner, fence, unexpired lease, checkpoint and pending step flag are all active; otherwise <see langword="false"/>.</returns>
    public Task<bool> IsStepExecutionActiveAsync(
        DurableTaskEffectStep step,
        string leaseOwner,
        CancellationToken cancellationToken = default)
        => IsStepExecutionActiveCoreAsync(step, leaseOwner, workerId: null, requireRunning: false, cancellationToken);

    /// <summary>Determines whether the supplied step currently holds an active, unexpired, worker-bound lease eligible for step execution.</summary>
    /// <param name="step">The step identity and lease generation.</param>
    /// <param name="leaseOwner">The EventStore-generated lease owner identity.</param>
    /// <param name="workerId">The authenticated worker identifier bound to the lease.</param>
    /// <param name="requireRunning">When <see langword="true"/>, requires <see cref="DurableTaskStatus.Running"/> and rejects <see cref="DurableTaskStatus.WaitingForDependency"/>.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns><see langword="true"/> when the task, lease owner, authenticated worker, fence, unexpired lease, checkpoint and pending step flag are all active; otherwise <see langword="false"/>.</returns>
    public Task<bool> IsStepExecutionActiveAsync(
        DurableTaskEffectStep step,
        string leaseOwner,
        string workerId,
        bool requireRunning = true,
        CancellationToken cancellationToken = default)
    {
        DurableTaskWorkerIdentity.ValidateWorkerId(workerId, nameof(workerId));
        return IsStepExecutionActiveCoreAsync(step, leaseOwner, workerId, requireRunning, cancellationToken);
    }

    private async Task<bool> IsStepExecutionActiveCoreAsync(
        DurableTaskEffectStep step,
        string leaseOwner,
        string? workerId,
        bool requireRunning,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(step.Task);
        ArgumentException.ThrowIfNullOrWhiteSpace(leaseOwner);
        if (step.Number <= 0
            || step.Fence <= 0
            || !DurableTaskEffectStep.TryParseKey(step.Task.TaskId, step.Key, out int parsed)
            || parsed != step.Number)
        {
            return false;
        }

        ReadModelEntry<DurableTaskAdmissionState> entry = await ReadStateForStepAsync(step.Task, cancellationToken).ConfigureAwait(false);
        return IsStepExecutionActive(entry.Value, step, leaseOwner, workerId, requireRunning, _time.GetUtcNow());
    }

    /// <summary>Reads and validates the persisted admission state row for an admitted task.</summary>
    /// <param name="task">The committed task admission.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The validated admission state entry and its storage ETag.</returns>
    internal Task<ReadModelEntry<DurableTaskAdmissionState>> ReadStateForStepAsync(
        CommittedDurableTaskAdmission task,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);
        string key = ValidateAndGetKey(task.Scope, task.RequestSha256);
        return ReadAsync(task.Scope, key, cancellationToken);
    }

    /// <summary>Checks whether a persisted admission state row holds an active, unexpired lease for the exact step and owner.</summary>
    internal static bool IsStepExecutionActive(
        DurableTaskAdmissionState? state,
        DurableTaskEffectStep step,
        string leaseOwner,
        DateTimeOffset now)
        => IsStepExecutionActive(state, step, leaseOwner, workerId: null, requireRunning: false, now);

    /// <summary>Checks whether a persisted admission state row holds an active, unexpired lease for the exact step, lease owner, and optional authenticated worker.</summary>
    internal static bool IsStepExecutionActive(
        DurableTaskAdmissionState? state,
        DurableTaskEffectStep step,
        string leaseOwner,
        string? workerId,
        bool requireRunning,
        DateTimeOffset now)
    {
        if (state is not { Task: { } task, Execution: { PreparedStep: null } execution }
            || task != step.Task
            || !string.Equals(execution.Owner, leaseOwner, StringComparison.Ordinal)
            || execution.Fence != step.Fence
            || execution.ExpiresAt is not { } expiresAt
            || expiresAt <= now
            || execution.Progress.Checkpoint != step.Number - 1
            || !execution.Progress.EffectPending)
        {
            return false;
        }

        bool statusActive = requireRunning
            ? execution.Progress.Status == DurableTaskStatus.Running
            : DurableTaskExecutionState.IsLeased(execution.Progress.Status);
        if (!statusActive)
        {
            return false;
        }

        return execution.WorkerId is null
            ? workerId is null
            : workerId is not null && string.Equals(execution.WorkerId, workerId, StringComparison.Ordinal);
    }

    /// <summary>Atomically persists a new step receipt conditioned on an exact aggregate stream head version and live worker lease.</summary>
    internal async Task<(bool StreamHeadChanged, DurableTaskExecutionState? Execution)> CommitStepReceiptGuardedAsync(
        DurableTaskLease lease,
        int number,
        string receipt,
        DurableTaskExpectedStreamVersion expectedStreamHead,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lease);
        ArgumentNullException.ThrowIfNull(expectedStreamHead);
        ArgumentNullException.ThrowIfNull(clock);
        expectedStreamHead.Validate();
        if (!string.Equals(expectedStreamHead.Target.TenantId, lease.Task.Scope.TenantId, StringComparison.Ordinal))
        {
            throw new ArgumentException("The expected stream target tenant must match the Durable Task tenant.", nameof(expectedStreamHead));
        }

        IReadModelBatchStore batchStore = DurableTaskStreamHeadKeys.RequireTransactionQualified(_store, _storeName);
        string admissionKey = ValidateAndGetKey(lease.Task.Scope, lease.Task.RequestSha256);
        string headKey = DurableTaskStreamHeadKeys.HeadKey(expectedStreamHead.Target);

        for (int attempt = 0; attempt < MaxWrites; attempt++)
        {
            DateTimeOffset now = clock.GetUtcNow();
            if (lease.ExpiresAt is { } leaseExpiresAt && leaseExpiresAt <= now)
            {
                throw new InvalidOperationException("The Durable Task lease was lost.");
            }

            ReadModelEntry<DurableTaskAdmissionState> entry = await ReadAsync(lease.Task.Scope, admissionKey, cancellationToken).ConfigureAwait(false);
            if (entry.Value is not { Task: { } persisted, Execution: { PreparedStep: null } current } state
                || persisted != lease.Task
                || !string.Equals(current.Owner, lease.Owner, StringComparison.Ordinal)
                || current.Fence != lease.Fence
                || !WorkerMatches(current.WorkerId, lease.WorkerId)
                || current.ExpiresAt is not { } expiresAt
                || expiresAt <= now)
            {
                throw new InvalidOperationException("The Durable Task lease was lost.");
            }

            if (current.Progress.Checkpoint >= number)
            {
                return (false, current);
            }

            if (current.Progress.Status != DurableTaskStatus.Running
                || !current.Progress.EffectPending
                || current.Progress.Checkpoint != number - 1)
            {
                throw new InvalidOperationException("The Durable Task lease was lost.");
            }

            ReadModelEntry<DurableTaskStreamHeadState> headEntry = await DurableTaskStreamHeadKeys
                .ReadStreamHeadStateAsync(_store, _storeName, expectedStreamHead.Target, cancellationToken)
                .ConfigureAwait(false);
            if ((headEntry.Value?.Version ?? 0) != expectedStreamHead.ExpectedVersion)
            {
                return (true, null);
            }

            DurableTaskExecutionState nextExecution = current with
            {
                Progress = current.Progress with
                {
                    Receipts = current.Progress.Receipts.Add(receipt),
                    EffectPending = false,
                    Status = DurableTaskStatus.Running,
                    Attempts = 0,
                },
            };
            DurableTaskStreamHeadState guardedHead = headEntry.Value ?? DurableTaskStreamHeadKeys.EmptyHead(expectedStreamHead.Target);
            var batchScope = new ReadModelBatchScope(
                _storeName,
                lease.Task.Scope.TenantId,
                GuardedReceiptDomain,
                string.Create(CultureInfo.InvariantCulture, $"{lease.Task.TaskId}:f{lease.Fence}"),
                GuardedReceiptProjectionType,
                string.Create(CultureInfo.InvariantCulture, $"step-{number}-{lease.Fence}-{attempt}-{UniqueIdHelper.GenerateSortableUniqueStringId()}"));
            ReadModelBatchOperation[] operations =
            [
                ReadModelBatchOperation.Write(
                    admissionKey,
                    state with { Execution = nextExecution },
                    ReadModelBatchConcurrency.Match(entry.ETag!)),
                ReadModelBatchOperation.Write(
                    headKey,
                    guardedHead,
                    headEntry.Value is null
                        ? ReadModelBatchConcurrency.CreateOnly
                        : ReadModelBatchConcurrency.Match(headEntry.ETag!)),
            ];
            var batch = new ReadModelBatch(batchScope, operations)
            {
                DiscoverableRecovery = false,
                RetainManifestForRecovery = false,
            };

            if (expiresAt <= clock.GetUtcNow())
            {
                throw new InvalidOperationException("The Durable Task lease was lost.");
            }

            ReadModelBatchResult batchResult = await batchStore.ExecuteAsync(batch, cancellationToken).ConfigureAwait(false);
            if (batchResult.IsSuccess)
            {
                return (false, nextExecution);
            }

            if (batchResult.Status is ReadModelBatchStatus.Incomplete or ReadModelBatchStatus.Indeterminate)
            {
                ReadModelEntry<DurableTaskAdmissionState> postEntry = await ReadAsync(lease.Task.Scope, admissionKey, cancellationToken).ConfigureAwait(false);
                if (postEntry.Value?.Execution is { } postExecution && postExecution.Progress.Checkpoint >= number)
                {
                    return (false, postExecution);
                }

                throw new IOException("The Durable Task guarded step receipt transaction did not complete cleanly.");
            }
        }

        throw new InvalidOperationException("Durable Task guarded receipt contention exceeded the retry budget.");
    }

    /// <summary>Checks whether persisted and presented worker identities match under fail-closed binding semantics.</summary>
    internal static bool WorkerMatches(string? persistedWorkerId, string? presentedWorkerId)
        => persistedWorkerId is null
            ? presentedWorkerId is null
            : presentedWorkerId is not null && string.Equals(persistedWorkerId, presentedWorkerId, StringComparison.Ordinal);

    /// <summary>Verifies one candidate target against a committed Durable Task's active pending step using a trusted local host callback without disclosing private intent.</summary>
    /// <param name="request">The candidate verification request binding task, canonical pending step, digest, scope, worker-bound lease, fence, and single target.</param>
    /// <param name="isMemberAsync">The trusted local host callback validating that the single candidate target belongs to the committed private intent and phase.</param>
    /// <param name="clockSkewSafetyMargin">Optional non-negative clock-skew safety margin subtracted from the exclusive lease expiry.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>A narrow match result omitting private intent, delegation provenance, lease owner secrets, and receipts, or <see cref="DurableTaskTargetVerificationResult.NotMatched"/> on any refusal.</returns>
    public async Task<DurableTaskTargetVerificationResult> VerifyPendingStepTargetAsync(
        DurableTaskTargetVerificationRequest request,
        Func<DurableTaskTargetVerificationContext, CancellationToken, ValueTask<bool>> isMemberAsync,
        TimeSpan clockSkewSafetyMargin = default,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(isMemberAsync);
        if (clockSkewSafetyMargin < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(clockSkewSafetyMargin), clockSkewSafetyMargin, "The clock-skew safety margin cannot be negative.");
        }

        if (string.IsNullOrWhiteSpace(request.TaskId)
            || string.IsNullOrWhiteSpace(request.StepKey)
            || string.IsNullOrWhiteSpace(request.AdmissionOperation)
            || string.IsNullOrWhiteSpace(request.TenantId)
            || string.IsNullOrWhiteSpace(request.OriginalActorId)
            || string.IsNullOrWhiteSpace(request.TargetDomain)
            || string.IsNullOrWhiteSpace(request.TargetId)
            || string.IsNullOrWhiteSpace(request.LeaseOwner)
            || !DurableTaskWorkerIdentity.IsValidWorkerId(request.WorkerId)
            || request.Fence <= 0
            || !IsSha256(request.RequestSha256)
            || !DurableTaskEffectStep.TryParseKey(request.TaskId, request.StepKey, out int stepNumber))
        {
            return DurableTaskTargetVerificationResult.NotMatched;
        }

        DurableTaskAdmissionState? state = await ResolveCommittedStateAsync(request.TaskId, cancellationToken).ConfigureAwait(false);
        if (state is not { Task: { } task, Execution: { PreparedStep: null } execution }
            || !string.Equals(task.Scope.TenantId, request.TenantId, StringComparison.Ordinal)
            || !string.Equals(task.Scope.ActorId, request.OriginalActorId, StringComparison.Ordinal)
            || !string.Equals(task.Scope.Operation, request.AdmissionOperation, StringComparison.Ordinal)
            || !CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(task.RequestSha256),
                Convert.FromHexString(request.RequestSha256))
            || execution.Progress.Status != DurableTaskStatus.Running
            || !execution.Progress.EffectPending
            || execution.Progress.Checkpoint != stepNumber - 1
            || execution.Fence != request.Fence
            || !string.Equals(execution.Owner, request.LeaseOwner, StringComparison.Ordinal)
            || execution.WorkerId is null
            || !string.Equals(execution.WorkerId, request.WorkerId, StringComparison.Ordinal)
            || execution.ExpiresAt is not { } expiresAt
            || !IsWithinExclusiveDeadline(expiresAt, clockSkewSafetyMargin, _time.GetUtcNow()))
        {
            return DurableTaskTargetVerificationResult.NotMatched;
        }

        var context = new DurableTaskTargetVerificationContext(
            task,
            state.PrivateIntent,
            state.DelegationProvenance,
            execution.Progress,
            stepNumber,
            request.StepKey,
            execution.Fence,
            execution.Owner!,
            execution.WorkerId,
            expiresAt,
            request.TargetDomain,
            request.TargetId,
            request.Action,
            request.Phase);

        bool matched = await isMemberAsync(context, cancellationToken).ConfigureAwait(false);
        if (!matched || !IsWithinExclusiveDeadline(expiresAt, clockSkewSafetyMargin, _time.GetUtcNow()))
        {
            return DurableTaskTargetVerificationResult.NotMatched;
        }

        return new DurableTaskTargetVerificationResult(
            Matched: true,
            TenantId: task.Scope.TenantId,
            OriginalActorId: task.Scope.ActorId,
            AdmissionOperation: task.Scope.Operation,
            TaskId: task.TaskId,
            StepNumber: stepNumber,
            StepKey: request.StepKey,
            Fence: execution.Fence,
            LeaseExpiresAt: expiresAt,
            TargetDomain: request.TargetDomain,
            TargetId: request.TargetId,
            Action: request.Action,
            Phase: request.Phase);
    }

    /// <summary>Checks whether <paramref name="now"/> is strictly before the exclusive expiry minus any configured clock-skew margin.</summary>
    internal static bool IsWithinExclusiveDeadline(DateTimeOffset expiresAt, TimeSpan clockSkewSafetyMargin, DateTimeOffset now)
    {
        if (expiresAt <= now)
        {
            return false;
        }

        return expiresAt - now > clockSkewSafetyMargin;
    }

    /// <summary>Resolves a committed admission state row by task identifier for trusted internal verification.</summary>
    internal Task<DurableTaskAdmissionState?> ResolveCommittedStateForVerificationAsync(string taskId, CancellationToken cancellationToken)
        => ResolveCommittedStateAsync(taskId, cancellationToken);

    /// <summary>Resolves a reserved task identifier to its committed admission for a trusted worker.</summary>
    /// <remarks>This lookup does not authorize a caller. Owner effects reauthorize the original actor.</remarks>
    internal async Task<CommittedDurableTaskAdmission?> ResolveCommittedAsync(string taskId, CancellationToken cancellationToken)
        => (await ResolveCommittedStateAsync(taskId, cancellationToken).ConfigureAwait(false))?.Task;

    private async Task<DurableTaskAdmissionState?> ResolveCommittedStateAsync(string taskId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(taskId);
        cancellationToken.ThrowIfCancellationRequested();
        ReadModelEntry<DurableTaskIndexState> index = await _store
            .GetAsync<DurableTaskIndexState>(_storeName, IndexKey(taskId), cancellationToken).ConfigureAwait(false);
        if (index.Value is not { } reservation)
        {
            return null;
        }

        if (reservation.TaskId != taskId || reservation.AdmissionKey?.StartsWith(AdmissionKeyPrefix, StringComparison.Ordinal) != true)
        {
            throw new InvalidOperationException("The persisted Durable Task index is inconsistent.");
        }

        ReadModelEntry<DurableTaskAdmissionState> entry = await _store
            .GetAsync<DurableTaskAdmissionState>(_storeName, reservation.AdmissionKey, cancellationToken).ConfigureAwait(false);
        if (entry.Value is not { } state)
        {
            return null;
        }

        EnsureConsistent(entry, state.Scope);
        if (state.Task is not { } task || task.TaskId != taskId)
        {
            return null;
        }

        return ValidateAndGetKey(state.Scope, task.RequestSha256) == reservation.AdmissionKey ? state
            : throw new InvalidOperationException("The persisted Durable Task admission is inconsistent.");
    }

    /// <summary>Updates only the execution portion of the exact committed admission using the admission CAS boundary.</summary>
    internal async Task<DurableTaskExecutionState> UpdateExecutionAsync(
        CommittedDurableTaskAdmission task,
        Func<DurableTaskExecutionState, DurableTaskExecutionState> update,
        CancellationToken cancellationToken)
    {
        string key = ValidateAndGetKey(task.Scope, task.RequestSha256);
        for (int attempt = 0; attempt < MaxWrites; attempt++)
        {
            ReadModelEntry<DurableTaskAdmissionState> entry = await ReadAsync(task.Scope, key, cancellationToken).ConfigureAwait(false);
            if (entry.Value is not { Task: { } persisted } state || persisted != task)
            {
                throw new InvalidOperationException("The Durable Task admission could not be verified.");
            }

            DurableTaskExecutionState current = state.Execution ?? DurableTaskExecutionState.Initial;
            DurableTaskExecutionState next = update(current);
            if (next == current || await TrySaveAsync(key, entry, state with { Execution = next }, cancellationToken).ConfigureAwait(false))
            {
                return next;
            }
        }

        throw new InvalidOperationException("Durable Task execution contention exceeded the retry budget.");
    }

    private async Task<DurableTaskAdmissionState?> ReadAuthorizedAdmissionAsync(
        DurableTaskScope scope,
        string requestSha256,
        CancellationToken cancellationToken)
    {
        string key = ValidateAndGetKey(scope, requestSha256);
        if (!(await AuthorizeAsync(scope, requestSha256, cancellationToken).ConfigureAwait(false)).Allowed)
        {
            return null;
        }

        ReadModelEntry<DurableTaskAdmissionState> entry = await ReadAsync(scope, key, cancellationToken).ConfigureAwait(false);
        return entry.Value?.Task is { } task && task.RequestSha256 == requestSha256
            && (await AuthorizeAsync(scope, requestSha256, cancellationToken).ConfigureAwait(false)).Allowed ? entry.Value : null;
    }

    private async ValueTask<DurableTaskAdmissionAuthority> AuthorizeAsync(
        DurableTaskScope scope, string requestSha256, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await _authorization.AuthorizeAsync(scope, requestSha256, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Reads and validates the shared admission and execution row.</summary>
    internal static async Task<ReadModelEntry<DurableTaskAdmissionState>> ReadAsync(
        IReadModelStore store, string storeName, DurableTaskScope scope, string key, CancellationToken cancellationToken)
    {
        ReadModelEntry<DurableTaskAdmissionState> entry = await store
            .GetAsync<DurableTaskAdmissionState>(storeName, key, cancellationToken).ConfigureAwait(false);
        EnsureConsistent(entry, scope);
        return entry;
    }

    private Task<ReadModelEntry<DurableTaskAdmissionState>> ReadAsync(
        DurableTaskScope scope, string key, CancellationToken cancellationToken)
        => ReadAsync(_store, _storeName, scope, key, cancellationToken);

    private static void EnsureConsistent(ReadModelEntry<DurableTaskAdmissionState> entry, DurableTaskScope scope)
    {
        if (entry.Value is { } value &&
            (string.IsNullOrEmpty(entry.ETag) || value.Scope is null || value.Scope != scope || value.Task is { Scope: var bound } && bound != scope
                || value.Confirmation is { ConsumedBy: var consumedBy } && consumedBy != value.Task?.TaskId
                || value.PrivateIntent is not null && (value.Task is null || string.IsNullOrWhiteSpace(value.PrivateIntent))
                || value.DelegationProvenance is not null && (value.Task is null || string.IsNullOrWhiteSpace(value.DelegationProvenance))
                || value.Execution is not null && (value.Task is null || !DurableTaskExecutionState.IsConsistent(value.Execution))))
        {
            throw new InvalidOperationException("The persisted Durable Task admission is inconsistent.");
        }
    }

    private async Task<string> ReserveTaskIdAsync(string admissionKey, CancellationToken cancellationToken)
    {
        string taskId = UniqueIdHelper.GenerateSortableUniqueStringId();
        return await _store.TrySaveAsync(
                _storeName, IndexKey(taskId), new DurableTaskIndexState(taskId, admissionKey), string.Empty, cancellationToken)
            .ConfigureAwait(false)
            ? taskId
            : throw new InvalidOperationException("The Durable Task identifier could not be reserved.");
    }

    private Task<bool> TrySaveAsync(string key, ReadModelEntry<DurableTaskAdmissionState> entry,
        DurableTaskAdmissionState next, CancellationToken cancellationToken)
        => _store.TrySaveAsync(_storeName, key, next, entry.ETag ?? string.Empty, cancellationToken);

    private static bool Matches(DurableTaskConfirmationState? state, string? token, string requestSha256,
        string? bindingSha256, DateTimeOffset now)
        => state is { ConsumedBy: null }
            && state.ExpiresAt > now
            && state.RequestSha256 == requestSha256
            && IsSha256(bindingSha256)
            && state.BindingSha256 == bindingSha256
            && IsSha256(token)
            && IsSha256(state.TokenSha256)
            && CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(state.TokenSha256), SHA256.HashData(Convert.FromHexString(token!)));

    /// <summary>Validates the original scope and intent and returns their admission row key.</summary>
    internal static string ValidateAndGetKey(DurableTaskScope scope, string requestSha256)
    {
        string key = ValidateScopeAndGetKey(scope);
        if (!IsSha256(requestSha256))
        {
            throw new ArgumentException("The normalized intent requires a lowercase SHA-256 digest.", nameof(requestSha256));
        }

        return key;
    }

    /// <summary>Validates the original scope values and returns the admission row key.</summary>
    internal static string ValidateScopeAndGetKey(DurableTaskScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (!IsScopedValue(scope.TenantId) || !IsScopedValue(scope.ActorId)
            || !IsScopedValue(scope.Operation) || !IsScopedValue(scope.IdempotencyKey))
        {
            throw new ArgumentException("Durable Task scope values must be nonempty and at most 256 characters.", nameof(scope));
        }

        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new[] { scope.TenantId, scope.ActorId, scope.Operation, scope.IdempotencyKey });
        return AdmissionKeyPrefix + Hash(bytes);
    }

    /// <summary>Returns the canonical index storage key for a reserved task identifier.</summary>
    internal static string IndexKey(string taskId) => IndexKeyPrefix + Hash(Encoding.UTF8.GetBytes(taskId));

    private static bool IsScopedValue(string value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 256;

    /// <summary>Checks for a canonical lowercase SHA-256 digest.</summary>
    internal static bool IsSha256(string? value)
        => value is { Length: 64 } && value.All(static c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    /// <summary>Computes a canonical lowercase SHA-256 digest.</summary>
    internal static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
}
