using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Dapr.Actors.Runtime;

using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Projections;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Server.Actors;

public partial class AggregateActor
{
    private const string DurableTaskStepKeyPrefix = "durable-task-step:";

    /// <inheritdoc/>
    public async Task<DurableTaskStepActorOutcome> LookupDurableTaskStepAsync(DurableTaskStepLookupQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        ValidateDurableTaskStepBinding(
            query.TaskId,
            query.StepNumber,
            query.StepKey,
            query.ExpectedVersion,
            query.RequestSha256);

        var requestedIdentity = new AggregateIdentity(query.TenantId, query.Domain, query.AggregateId);
        AggregateIdentity actorIdentity = GetAggregateIdentityFromActorId();
        if (!string.Equals(requestedIdentity.ActorId, Host.Id.GetId(), StringComparison.Ordinal)
            || !string.Equals(requestedIdentity.TenantId, actorIdentity.TenantId, StringComparison.Ordinal)
            || !string.Equals(requestedIdentity.Domain, actorIdentity.Domain, StringComparison.Ordinal)
            || !string.Equals(requestedIdentity.AggregateId, actorIdentity.AggregateId, StringComparison.Ordinal))
        {
            throw new ArgumentException("Target identity does not match aggregate actor identity.", nameof(query));
        }

        await EnsureStateCacheBarrierAsync(correlationId: null, activity: null).ConfigureAwait(false);

        ConditionalValue<DurableTaskStepActorReceipt> existing = await StateManager
            .TryGetStateAsync<DurableTaskStepActorReceipt>(DurableTaskStepStateKey(query.StepKey))
            .ConfigureAwait(false);
        if (!existing.HasValue)
        {
            return new DurableTaskStepActorOutcome(DurableTaskEffectLookup.Absent);
        }

        return EvaluateDurableTaskStepReceipt(
            existing.Value,
            actorIdentity.TenantId,
            actorIdentity.Domain,
            actorIdentity.AggregateId,
            query.TaskId,
            query.StepNumber,
            query.StepKey,
            query.ExpectedVersion,
            query.RequestSha256);
    }

    /// <inheritdoc/>
    public async Task<DurableTaskStepActorOutcome> SubmitDurableTaskStepAsync(DurableTaskStepSubmissionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Command);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(request.Fence);
        ValidateDurableTaskStepBinding(
            request.TaskId,
            request.StepNumber,
            request.StepKey,
            request.ExpectedVersion,
            request.RequestSha256);

        if (!TryMatchActorIdentity(request.Command, out AggregateIdentity? identity))
        {
            throw new ArgumentException("Command target identity does not match aggregate actor identity.", nameof(request));
        }

        RefuseGovernedStreamWriter();

        if (serviceProvider?.GetService(typeof(IDurableTaskStepFenceVerifier))
            is not IDurableTaskStepFenceVerifier fenceVerifier)
        {
            throw new InvalidOperationException("Durable task step fence verifier is unavailable.");
        }

        await EnsureStateCacheBarrierAsync(request.Command.CorrelationId, activity: null).ConfigureAwait(false);
        await RecoverPayloadProtectionCompletionsAsync(identity).ConfigureAwait(false);

        if (await StateManager.ContainsStateAsync(TrustedEffectErasureProgress.StateName).ConfigureAwait(false))
        {
            throw new InvalidOperationException("The aggregate partition is closed by tenant deletion.");
        }

        string receiptKey = DurableTaskStepStateKey(request.StepKey);
        ConditionalValue<DurableTaskStepActorReceipt> existing = await StateManager
            .TryGetStateAsync<DurableTaskStepActorReceipt>(receiptKey)
            .ConfigureAwait(false);
        if (existing.HasValue)
        {
            return EvaluateDurableTaskStepReceipt(
                existing.Value,
                identity.TenantId,
                identity.Domain,
                identity.AggregateId,
                request.TaskId,
                request.StepNumber,
                request.StepKey,
                request.ExpectedVersion,
                request.RequestSha256);
        }

        DateTimeOffset effectiveExpiry = await VerifyDurableTaskFenceAsync(
            fenceVerifier,
            identity,
            request).ConfigureAwait(false);

        var eventStreamReader = new EventStreamReader(
            StateManager,
            Host.LoggerFactory.CreateLogger<EventStreamReader>());
        ConditionalValue<AggregateMetadata> streamHead = await eventStreamReader
            .ReadMetadataAsync(identity, CancellationToken.None)
            .ConfigureAwait(false);
        if (!streamHead.HasValue)
        {
            if (await StateManager.ContainsStateAsync(identity.SnapshotKey, CancellationToken.None).ConfigureAwait(false))
            {
                throw new InvalidOperationException("SnapshotStreamUnavailable");
            }
        }
        else if (streamHead.Value.SourceErasurePending)
        {
            throw new InvalidOperationException("SourceHeadChanged: actor source erasure is pending.");
        }
        else if (streamHead.Value.CurrentSequence < 0
            || streamHead.Value.StateRevision < 0
            || (streamHead.Value.CurrentSequence == 0 && !SourceProofCodec.IsQualifiedEmpty(streamHead.Value, identity))
            || streamHead.Value.RetainedFloor < 1
            || (streamHead.Value.RetainedFloor > streamHead.Value.CurrentSequence
                && streamHead.Value.RetainedFloor - streamHead.Value.CurrentSequence > 1))
        {
            throw new InvalidOperationException("SourceHeadChanged: actor metadata has an invalid stream head, revision, or retained floor.");
        }

        long currentSequence = streamHead.HasValue ? streamHead.Value.CurrentSequence : 0;
        if (currentSequence != request.ExpectedVersion)
        {
            return await SaveDurableTaskRejectionReceiptAsync(
                fenceVerifier,
                identity,
                request,
                effectiveExpiry,
                receiptKey,
                "expected_version_mismatch").ConfigureAwait(false);
        }

        SnapshotRecord? existingSnapshot;
        if (snapshotManager is SnapshotManager classifiedSnapshotManager)
        {
            SnapshotLoadResult loadResult = await classifiedSnapshotManager
                .LoadSnapshotForCommandAsync(
                    identity,
                    StateManager,
                    request.Command.CorrelationId,
                    CancellationToken.None,
                    authoritativeHead: streamHead.HasValue ? streamHead.Value.CurrentSequence : null)
                .ConfigureAwait(false);
            existingSnapshot = loadResult.Snapshot;
        }
        else
        {
            existingSnapshot = await snapshotManager
                .LoadSnapshotAsync(identity, StateManager, request.Command.CorrelationId, CancellationToken.None)
                .ConfigureAwait(false);
        }

        DaprProductionLogicalEventReader? productionReader = TryCreateProductionReader(request.Command.Domain);
        string? replayAggregateType = productionReader is null
            ? null
            : await ResolveAggregateTypeAsync(request.Command, CancellationToken.None).ConfigureAwait(false);

        RehydrationResult? rehydrationResult = await eventStreamReader
            .RehydrateAsync(
                identity,
                existingSnapshot,
                CancellationToken.None,
                productionReader,
                replayAggregateType,
                snapshotManager as SnapshotManager,
                streamHead)
            .ConfigureAwait(false);

        IReadOnlyList<EventEnvelope> readableEvents = rehydrationResult is null
            ? []
            : await EnsureEventsReadableForDomainAsync(
                identity,
                rehydrationResult.Events,
                CancellationToken.None).ConfigureAwait(false);
        IReadOnlyList<EventEnvelope> domainEvents = rehydrationResult?.EffectiveEvents ?? readableEvents;

        DomainServiceCurrentState? currentState = rehydrationResult is null
            ? null
            : new DomainServiceCurrentState(
                rehydrationResult.SnapshotState,
                [.. domainEvents.Select(ToContractEventEnvelope)],
                rehydrationResult.LastSnapshotSequence,
                rehydrationResult.CurrentSequence);

        DomainResult domainResult;
        try
        {
            domainResult = await domainServiceInvoker
                .InvokeAsync(request.Command, currentState, CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (DomainServiceSafeDenialException denial)
        {
            return await SaveDurableTaskRejectionReceiptAsync(
                fenceVerifier,
                identity,
                request,
                effectiveExpiry,
                receiptKey,
                denial.SafeResultCode).ConfigureAwait(false);
        }

        if (domainResult.IsRejection || domainResult.Events.Count == 0)
        {
            string failureReason = domainResult.IsRejection
                ? $"domain_rejection:{GetEventTypeName(domainResult.Events[0])}"
                : "no_events_produced";
            return await SaveDurableTaskRejectionReceiptAsync(
                fenceVerifier,
                identity,
                request,
                effectiveExpiry,
                receiptKey,
                failureReason).ConfigureAwait(false);
        }

        EnsureDurableTaskLeaseNotExpired(effectiveExpiry);

        string aggregateType = replayAggregateType
            ?? await ResolveAggregateTypeAsync(request.Command, CancellationToken.None).ConfigureAwait(false);
        string domainServiceVersion = DaprDomainServiceInvoker.ExtractVersion(request.Command, logger);
        string causationId = !string.IsNullOrWhiteSpace(request.Command.CausationId)
            ? request.Command.CausationId
            : request.Command.MessageId;

        if (serviceProvider?.GetService(typeof(ISourcePublicationWriterRegistration))
            is ISourcePublicationWriterRegistration publicationRegistration)
        {
            await publicationRegistration.RegisterBeforeWriteAsync(identity, CancellationToken.None).ConfigureAwait(false);
            EnsureDurableTaskLeaseNotExpired(effectiveExpiry);
        }

        ISharedProjectionSourceWriteFence? sourceFence = null;
        string? sourceIntentId = null;
        if (serviceProvider?.GetService<IOptions<SharedProjectionSourceCaptureOptions>>()?.Value
            .RequiresRegistration(request.Command.Domain) == true)
        {
            sourceFence = serviceProvider.GetRequiredService<ISharedProjectionSourceWriteFence>();
            sourceIntentId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                identity.ActorId + ":" + request.Command.MessageId)));
            await sourceFence
                .BeginWriteAsync(identity, sourceIntentId, cancellationToken: CancellationToken.None)
                .ConfigureAwait(false);
        }

        EventPersistResult? persistResult = null;
        string receipt;
        try
        {
            if (sourceFence is not null)
            {
                EnsureDurableTaskLeaseNotExpired(effectiveExpiry);
            }

            var eventPersister = new EventPersister(
                StateManager,
                Host.LoggerFactory.CreateLogger<EventPersister>(),
                payloadProtectionService,
                globalPositionAllocator);

            bool saveAttempted = false;
            try
            {
                persistResult = await eventPersister
                    .PersistEventsAsync(
                        identity: identity,
                        aggregateType: aggregateType,
                        command: request.Command with { CausationId = causationId },
                        domainResult: domainResult,
                        domainServiceVersion: domainServiceVersion,
                        expectedMetadata: streamHead.HasValue ? streamHead.Value : null,
                        cancellationToken: CancellationToken.None)
                    .ConfigureAwait(false);

                PublicationIndexAddOutcome indexOutcome = await TryStagePublicationIndexEntryAsync(
                    request.Command.MessageId,
                    request.Command.CorrelationId).ConfigureAwait(false);
                if (indexOutcome != PublicationIndexAddOutcome.Added)
                {
                    throw new InvalidOperationException(
                        indexOutcome == PublicationIndexAddOutcome.AtCapacity
                            ? "BackpressureExceeded: publication recovery index is at capacity."
                            : "PublicationIndexEntryInvalid: publication recovery entry could not be staged.");
                }

                receipt = string.Create(CultureInfo.InvariantCulture, $"step-committed:v{persistResult.NewSequenceNumber}");
                var committedReceipt = new DurableTaskStepActorReceipt(
                    identity.TenantId,
                    identity.Domain,
                    identity.AggregateId,
                    request.TaskId,
                    request.StepNumber,
                    request.StepKey,
                    request.ExpectedVersion,
                    request.RequestSha256,
                    DurableTaskEffectLookup.Committed,
                    persistResult.NewSequenceNumber,
                    domainResult.Events.Count,
                    receipt,
                    null,
                    IdempotencyTimeProvider.GetUtcNow())
                {
                    Fence = request.Fence,
                };

                await StateManager.SetStateAsync(receiptKey, committedReceipt).ConfigureAwait(false);
                await StagePayloadProtectionCompletionsAsync(
                    identity,
                    persistResult.ProtectionCompletions,
                    CancellationToken.None).ConfigureAwait(false);

                EnsureDurableTaskLeaseNotExpired(effectiveExpiry);
                DateTimeOffset latestExpiry = await VerifyDurableTaskFenceAsync(
                    fenceVerifier,
                    identity,
                    request).ConfigureAwait(false);
                if (latestExpiry < effectiveExpiry)
                {
                    effectiveExpiry = latestExpiry;
                }

                foreach (PayloadProtectionCompletionContext completion in persistResult.ProtectionCompletions)
                {
                    await payloadProtectionService
                        .AcquirePayloadProtectionCompletionLeaseAsync(completion, CancellationToken.None)
                        .ConfigureAwait(false);
                }

                EnsureDurableTaskLeaseNotExpired(effectiveExpiry);

                saveAttempted = true;
                await StateManager.SaveStateAsync().ConfigureAwait(false);
            }
            catch
            {
                if (!saveAttempted)
                {
                    await DiscardStagedDurableTaskStateAsync().ConfigureAwait(false);
                    if (persistResult is not null && persistResult.ProtectionCompletions.Count > 0)
                    {
                        await CompleteDurableTaskPayloadProtectionNotPersistedAsync(persistResult.ProtectionCompletions)
                            .ConfigureAwait(false);
                    }
                }
                else
                {
                    _stateCacheUnsafe = true;
                }

                throw;
            }
        }
        finally
        {
            if (sourceFence is not null)
            {
                await TryCompleteSharedProjectionSourceWriteAsync(
                    sourceFence,
                    identity,
                    sourceIntentId!,
                    request.Command.CorrelationId).ConfigureAwait(false);
            }
        }

        await RecoverPayloadProtectionCompletionsAsync(identity).ConfigureAwait(false);

        EventPublishResult? publishResult = null;
        string? publishFailureReason = null;
        try
        {
            publishResult = await eventPublisher
                .PublishEventsAsync(
                    identity,
                    persistResult!.PersistedEnvelopes,
                    request.Command.CorrelationId,
                    triggerProjectionUpdate: false)
                .ConfigureAwait(false);
            if (!publishResult.Success)
            {
                publishFailureReason = publishResult.FailureReason ?? "PublishFailed";
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            publishFailureReason = ex.GetType().Name;
            logger.LogWarning(
                "Durable task step committed but event publication threw {ExceptionType}: ActorId={ActorId}, TaskId={TaskId}, StepKey={StepKey}, CommittedVersion={CommittedVersion}",
                ex.GetType().Name,
                Host.Id.GetId(),
                request.TaskId,
                request.StepKey,
                persistResult!.NewSequenceNumber);
        }

        if (publishResult is { Success: true })
        {
            try
            {
                UnpublishedPublicationIndex beforeRemoval = await ReadPublicationIndexAsync().ConfigureAwait(false);
                UnpublishedPublicationIndex afterRemoval = await StagePublicationIndexRemovalAsync(request.Command.MessageId)
                    .ConfigureAwait(false);
                if (afterRemoval.OwnerCount != beforeRemoval.OwnerCount
                    || persistResult.ProtectionCompletions.Count > 0)
                {
                    await StateManager.SaveStateAsync().ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _stateCacheUnsafe = true;
                logger.LogWarning(
                    "Durable task step committed and published but publication index cleanup failed with {ExceptionType}: ActorId={ActorId}, TaskId={TaskId}, StepKey={StepKey}",
                    ex.GetType().Name,
                    Host.Id.GetId(),
                    request.TaskId,
                    request.StepKey);
            }
        }
        else
        {
            logger.LogWarning(
                "Durable task step committed but event publication reported failure: ActorId={ActorId}, TaskId={TaskId}, StepKey={StepKey}, CommittedVersion={CommittedVersion}, EventCount={EventCount}, FailureReason={FailureReason}",
                Host.Id.GetId(),
                request.TaskId,
                request.StepKey,
                persistResult!.NewSequenceNumber,
                domainResult.Events.Count,
                publishFailureReason);

            long startSequence = persistResult.NewSequenceNumber - domainResult.Events.Count + 1;
            var unpublishedRecord = new UnpublishedEventsRecord(
                request.Command.CorrelationId,
                startSequence,
                persistResult.NewSequenceNumber,
                domainResult.Events.Count,
                request.Command.CommandType,
                IsRejection: false,
                IdempotencyTimeProvider.GetUtcNow(),
                RetryCount: 0,
                LastFailureReason: publishFailureReason,
                MessageId: request.Command.MessageId,
                CausationId: causationId)
            {
                StatusVersion = request.Command.StatusVersion,
            };

            try
            {
                _ = await StoreDrainRecordAndRegisterReminderAsync(
                    request.Command.MessageId,
                    unpublishedRecord).ConfigureAwait(false);
                await StateManager.SaveStateAsync().ConfigureAwait(false);
                _ = await ArmDrainReminderAsync(
                    request.Command.MessageId,
                    unpublishedRecord).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _stateCacheUnsafe = true;
                logger.LogWarning(
                    "Durable task step committed but drain record persistence or reminder registration failed with {ExceptionType}: ActorId={ActorId}, TaskId={TaskId}, StepKey={StepKey}",
                    ex.GetType().Name,
                    Host.Id.GetId(),
                    request.TaskId,
                    request.StepKey);
            }
        }

        return new DurableTaskStepActorOutcome(
            DurableTaskEffectLookup.Committed,
            persistResult.NewSequenceNumber,
            domainResult.Events.Count,
            receipt);
    }

    private async Task<DateTimeOffset> VerifyDurableTaskFenceAsync(
        IDurableTaskStepFenceVerifier verifier,
        AggregateIdentity identity,
        DurableTaskStepSubmissionRequest request)
    {
        DateTimeOffset now = IdempotencyTimeProvider.GetUtcNow();
        if (request.LeaseExpiresAt <= now)
        {
            throw new InvalidOperationException("The Durable Task lease or fence is no longer active.");
        }

        DurableTaskStepFenceVerificationResult? result = await verifier
            .VerifyAsync(
                identity.TenantId,
                identity.Domain,
                identity.AggregateId,
                request.TaskId,
                request.StepNumber,
                request.StepKey,
                request.Fence,
                request.RequestSha256,
                request.LeaseOwner,
                request.WorkerId,
                now,
                CancellationToken.None)
            .ConfigureAwait(false);
        if (result is null && request.LeaseOwner is null && request.WorkerId is null)
        {
            result = await verifier
                .VerifyAsync(
                    identity.TenantId,
                    identity.Domain,
                    identity.AggregateId,
                    request.TaskId,
                    request.StepNumber,
                    request.StepKey,
                    request.Fence,
                    request.RequestSha256,
                    now,
                    CancellationToken.None)
                .ConfigureAwait(false);
        }
        if (result is null
            || !result.Accepted
            || result.AuthoritativeLeaseExpiresAt is not { } authExpiry
            || authExpiry <= now)
        {
            throw new InvalidOperationException("The Durable Task lease or fence is no longer active.");
        }

        DateTimeOffset effectiveExpiry = request.LeaseExpiresAt < authExpiry
            ? request.LeaseExpiresAt
            : authExpiry;
        if (effectiveExpiry <= IdempotencyTimeProvider.GetUtcNow())
        {
            throw new InvalidOperationException("The Durable Task lease or fence is no longer active.");
        }

        return effectiveExpiry;
    }

    private async Task<DurableTaskStepActorOutcome> SaveDurableTaskRejectionReceiptAsync(
        IDurableTaskStepFenceVerifier fenceVerifier,
        AggregateIdentity identity,
        DurableTaskStepSubmissionRequest request,
        DateTimeOffset effectiveExpiry,
        string receiptKey,
        string failureReason)
    {
        EnsureDurableTaskLeaseNotExpired(effectiveExpiry);
        DateTimeOffset latestExpiry = await VerifyDurableTaskFenceAsync(
            fenceVerifier,
            identity,
            request).ConfigureAwait(false);
        if (latestExpiry < effectiveExpiry)
        {
            effectiveExpiry = latestExpiry;
        }

        var rejectedReceipt = new DurableTaskStepActorReceipt(
            identity.TenantId,
            identity.Domain,
            identity.AggregateId,
            request.TaskId,
            request.StepNumber,
            request.StepKey,
            request.ExpectedVersion,
            request.RequestSha256,
            DurableTaskEffectLookup.Rejected,
            null,
            0,
            null,
            failureReason,
            IdempotencyTimeProvider.GetUtcNow())
        {
            Fence = request.Fence,
        };

        bool saveAttempted = false;
        try
        {
            await StateManager.SetStateAsync(receiptKey, rejectedReceipt).ConfigureAwait(false);
            EnsureDurableTaskLeaseNotExpired(effectiveExpiry);
            saveAttempted = true;
            await StateManager.SaveStateAsync().ConfigureAwait(false);
        }
        catch
        {
            if (!saveAttempted)
            {
                await DiscardStagedDurableTaskStateAsync().ConfigureAwait(false);
            }
            else
            {
                _stateCacheUnsafe = true;
            }

            throw;
        }

        return new DurableTaskStepActorOutcome(
            DurableTaskEffectLookup.Rejected,
            FailureReason: failureReason);
    }

    private async Task CompleteDurableTaskPayloadProtectionNotPersistedAsync(
        IReadOnlyList<PayloadProtectionCompletionContext> completions)
    {
        if (completions.Count == 0)
        {
            return;
        }

        using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(30), IdempotencyTimeProvider);
        foreach (PayloadProtectionCompletionContext completion in completions)
        {
            try
            {
                await payloadProtectionService
                    .CompletePayloadProtectionAsync(
                        completion,
                        PayloadProtectionPersistenceOutcome.NotPersisted,
                        recovery.Token)
                    .WaitAsync(recovery.Token)
                    .ConfigureAwait(false);
            }
            catch (Exception)
            {
                if (recovery.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }

    private async Task DiscardStagedDurableTaskStateAsync()
    {
        _stateCacheUnsafe = true;
        try
        {
            await StateManager.ClearCacheAsync(CancellationToken.None).ConfigureAwait(false);
            _stateCacheUnsafe = false;
        }
        catch
        {
            // Keep _stateCacheUnsafe = true so the next turn barrier clears the actor cache.
        }
    }

    private void EnsureDurableTaskLeaseNotExpired(DateTimeOffset leaseExpiresAt)
    {
        if (leaseExpiresAt <= IdempotencyTimeProvider.GetUtcNow())
        {
            throw new InvalidOperationException("The Durable Task lease or fence is no longer active.");
        }
    }

    private static string DurableTaskStepStateKey(string stepKey) => DurableTaskStepKeyPrefix + stepKey;

    internal static void ValidateDurableTaskStepBinding(
        string taskId,
        int stepNumber,
        string stepKey,
        long expectedVersion,
        string requestSha256)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(taskId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stepNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(stepKey);
        ArgumentOutOfRangeException.ThrowIfNegative(expectedVersion);

        if (!DurableTaskEffectStep.TryParseKey(taskId, stepKey, out int parsedNumber)
            || parsedNumber != stepNumber)
        {
            throw new ArgumentException("The Durable Task step key must match the canonical {taskId}/step/{number} format.", nameof(stepKey));
        }

        if (!DurableTaskAdmission.IsSha256(requestSha256))
        {
            throw new ArgumentException("The Durable Task request digest must be a canonical lowercase SHA-256 hex string.", nameof(requestSha256));
        }
    }

    internal static DurableTaskStepActorOutcome EvaluateDurableTaskStepReceipt(
        DurableTaskStepActorReceipt receipt,
        string tenantId,
        string domain,
        string aggregateId,
        string taskId,
        int stepNumber,
        string stepKey,
        long expectedVersion,
        string requestSha256)
    {
        bool matches =
            string.Equals(receipt.TenantId, tenantId, StringComparison.Ordinal)
            && string.Equals(receipt.Domain, domain, StringComparison.Ordinal)
            && string.Equals(receipt.AggregateId, aggregateId, StringComparison.Ordinal)
            && string.Equals(receipt.TaskId, taskId, StringComparison.Ordinal)
            && receipt.StepNumber == stepNumber
            && string.Equals(receipt.StepKey, stepKey, StringComparison.Ordinal)
            && receipt.ExpectedVersion == expectedVersion
            && string.Equals(receipt.RequestSha256, requestSha256, StringComparison.Ordinal);

        if (!matches)
        {
            return new DurableTaskStepActorOutcome(
                DurableTaskEffectLookup.Unresolved,
                FailureReason: "step_receipt_binding_mismatch");
        }

        return receipt.Outcome switch
        {
            DurableTaskEffectLookup.Committed when receipt.CommittedVersion is { } committedVersion
                && receipt.EventCount > 0
                && committedVersion == checked(expectedVersion + receipt.EventCount)
                && !string.IsNullOrWhiteSpace(receipt.Receipt)
                => new DurableTaskStepActorOutcome(
                    DurableTaskEffectLookup.Committed,
                    committedVersion,
                    receipt.EventCount,
                    receipt.Receipt),

            DurableTaskEffectLookup.Rejected when receipt.CommittedVersion is null
                && receipt.EventCount == 0
                && receipt.Receipt is null
                => new DurableTaskStepActorOutcome(
                    DurableTaskEffectLookup.Rejected,
                    FailureReason: receipt.FailureReason),

            _ => new DurableTaskStepActorOutcome(
                DurableTaskEffectLookup.Unresolved,
                FailureReason: receipt.FailureReason ?? "step_receipt_unresolved"),
        };
    }
}
