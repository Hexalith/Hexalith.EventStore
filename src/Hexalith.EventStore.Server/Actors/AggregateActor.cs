
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Dapr;
using Dapr.Actors;
using Dapr.Actors.Runtime;

using Grpc.Core;

using Hexalith.EventStore.Client.Events;
using Hexalith.EventStore.Client.Handlers;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Replay;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Contracts.Snapshots;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.Diagnostics;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Identity;
using Hexalith.EventStore.Server.Projections;
using Hexalith.EventStore.Server.Telemetry;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using ContractEventEnvelope = Hexalith.EventStore.Contracts.Events.EventEnvelope;
using ContractEventMetadata = Hexalith.EventStore.Contracts.Events.EventMetadata;

namespace Hexalith.EventStore.Server.Actors;
/// <summary>
/// Aggregate actor -- thin orchestrator for command processing.
/// Story 3.2: Implements 5-step delegation pipeline.
/// Steps 1-4 (idempotency, tenant validation, state rehydration, domain invocation) are real.
/// Step 5: Event persistence (Story 3.7). Step 5b: Snapshot creation (Story 3.9).
/// Story 3.10: Step 3 now loads snapshot FIRST, passes to EventStreamReader for tail-only reads.
/// Story 3.11: Checkpointed state machine, OpenTelemetry activities, advisory status writes.
/// Story 4.2: IRemindable for drain recovery of unpublished events after pub/sub outage.
/// Dead-letter routing handles infrastructure failures at Steps 3-5.
/// SECURITY: Never use DaprClient.QueryStateAsync or bulk state queries without explicit tenant
/// filtering. DAPR query API does not enforce actor state scoping. See FR28.
/// SECURITY: Never bypass IActorStateManager with direct DaprClient.GetStateAsync/SetStateAsync.
/// Rule #6 exists to prevent this -- direct state store access bypasses actor state namespacing.
/// </summary>
public partial class AggregateActor(
    ActorHost host,
    ILogger<AggregateActor> logger,
    IDomainServiceInvoker domainServiceInvoker,
    ISnapshotManager snapshotManager,
    IEventPayloadProtectionService payloadProtectionService,
    ICommandStatusStore commandStatusStore,
    IEventPublisher eventPublisher,
    IOptions<EventDrainOptions> drainOptions,
    IOptions<BackpressureOptions> backpressureOptions,
    IDeadLetterPublisher deadLetterPublisher,
    IServiceProvider? serviceProvider = null,
    ICommandAggregateTypeResolver? commandAggregateTypeResolver = null,
    IOptions<CommandConcurrencyOptions>? concurrencyOptions = null,
    IGlobalPositionAllocator? globalPositionAllocator = null,
    IOptions<IdempotencyRetentionOptions>? idempotencyRetentionOptions = null,
    TimeProvider? timeProvider = null,
    IdempotencyExecutionContextProtector? executionContextProtector = null,
    ITrustedEffectAdmissionPolicy? trustedEffectAdmissionPolicy = null,
    ITrustedEffectGatewayProof? trustedEffectGatewayProof = null,
    ITrustedEffectAuditSink? trustedEffectAuditSink = null,
    ITrustedEffectErasureAuthority? trustedEffectErasureAuthority = null)
    : Actor(host), IAggregateActor, IIdempotencyLegacySourceActor, IRemindable {
    private const string TraceParentExtensionKey = "traceparent";
    private const string TraceStateExtensionKey = "tracestate";
    private const string PendingCommandCountKey = "pending_command_count";
    internal const string EventBatchCommitWitnessKey = "event_batch_commit_witness";
    private int _pendingFinalizerCommittedBefore = -1;
    private int _pendingFinalizerExpectedAfter = -1;
    private bool _pendingFinalizerRecoveryRequired;
    private bool _pendingCountReconciliationRequired;
    private bool _stateCacheUnsafe;

    /// <summary>
    /// Story 4.4: the maximum number of index entries one activation re-arms. Activation must stay
    /// cheap (see <c>ITenantValidatorActor</c>: "avoid expensive I/O in OnActivateAsync"), so the
    /// remainder is carried to the next activation rather than blocking this one on many saves plus
    /// reminder registrations.
    /// </summary>
    private const int MaxActivationRearmEntries = 8;

    /// <summary>
    /// Story 4.4: the maximum number of index entries one activation may take past the
    /// already-armed skip into a state-backed recovery path (unarmed drain re-arm or checkpoint
    /// rebuild). Entries whose reminder is already confirmed armed are skipped without charging
    /// this budget — otherwise a hot head of armed entries permanently starves every unarmed
    /// entry past this bound. The scan still starts at the head of the index (oldest first).
    /// </summary>
    private const int MaxActivationProbeEntries = 32;

    private int MaxPersistenceConflictRetries
        => Math.Max(
            0,
            concurrencyOptions?.Value.MaxPersistenceConflictRetries
            ?? CommandConcurrencyOptions.DefaultMaxPersistenceConflictRetries);

    private int IdempotencyRetentionSeconds
        => idempotencyRetentionOptions?.Value.TerminalRetentionSeconds
            ?? IdempotencyRetentionOptions.DefaultTerminalRetentionSeconds;

    private TimeProvider IdempotencyTimeProvider { get; } = timeProvider ?? TimeProvider.System;

    private JsonSerializerOptions ActorStateJsonSerializerOptions
        => (serviceProvider?.GetService(typeof(IOptions<ActorRuntimeOptions>))
                as IOptions<ActorRuntimeOptions>)?.Value.JsonSerializerOptions
            ?? JsonSerializerOptions.Web;

    /// <summary>Gets the normalized bounded drain-attempt budget for one committed range.</summary>
    private int MaxDrainAttempts
        => EventDrainOptions.NormalizeMaxDrainAttempts(drainOptions.Value.MaxDrainAttempts);

    /// <summary>Gets the normalized bound on outstanding publication-recovery index entries.</summary>
    private int MaxOutstandingPublicationEntries
        => EventDrainOptions.NormalizeMaxOutstandingPublicationEntries(
            drainOptions.Value.MaxOutstandingPublicationEntries,
            backpressureOptions.Value.MaxPendingCommandsPerAggregate);

    /// <summary>
    /// Story 4.4: re-arms every committed-but-unpublished command that lost its drain record or its
    /// reminder to a crash in the window between the event commit and the reminder registration.
    /// <para>
    /// Mirrors <see cref="ETagActor"/>: the whole body is wrapped and degrades to a no-op on any
    /// failure, because a throwing activation bricks the aggregate. Activation only RE-ARMS -- it
    /// never publishes and never calls another actor (reentrancy is disabled repo-wide, so an
    /// activation-time actor call would deadlock). The reminder does the publishing.
    /// </para>
    /// </summary>
    protected override async Task OnActivateAsync() {
        if (IsGovernedStream())
            return;
        _pendingCountReconciliationRequired = true;
        try {
            UnpublishedPublicationIndex index = await ReadPublicationIndexAsync().ConfigureAwait(false);
            if (index.Entries.Count > 0) {
                await RearmOutstandingPublicationsAsync(index).ConfigureAwait(false);
            }

            await ReconcilePendingCommandCountAsync().ConfigureAwait(false);
        }
        catch (Exception ex) {
            // Degrade, never fail activation. The entries stay durable for the next activation.
            _pendingCountReconciliationRequired = true;
            Log.PublicationRecoveryDegraded(logger, Host.Id.GetId(), ex.GetType().Name);
        }

        try
        {
            if (!_stateCacheUnsafe)
            {
                await RearmTerminalAdvisoriesAsync().ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Terminal advisory activation repair degraded: ActorId={ActorId}", Host.Id.GetId());
        }

        try
        {
            if (!_stateCacheUnsafe)
            {
                await RearmPayloadProtectionCompletionReminderAsync().ConfigureAwait(false);
            }
        }
        catch (Exception)
        {
            ReportRecoveryRetention(null, "protection_completion_schedule");
        }
    }

    /// <inheritdoc/>
    public Task<CommandProcessingResult> ProcessFencedCommandAsync(FencedCommandEnvelope request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Command);
        ArgumentNullException.ThrowIfNull(request.ExecutionContext);
        return ProcessCommandCoreAsync(request.Command, request.ExecutionContext, CancellationToken.None,
            humanAuthorityReceipt: request.HumanAuthorityReceipt);
    }

    /// <inheritdoc/>
    public async Task<TrustedEffectResult> ProcessTrustedEffectAsync(
        TrustedEffectSubmission submission,
        TrustedEffectContext context,
        string gatewayProof)
    {
        RefuseGovernedStreamWriter();
        ArgumentNullException.ThrowIfNull(submission);
        ArgumentNullException.ThrowIfNull(context);
        if (CurrentBindingGuard.RequiresConditionalOwner(submission.CommandType, submission.CommandPayload, null))
            throw new OwnerCommandRefusedException("current_binding_unavailable", submission.MessageId);
        ITrustedEffectAdmissionPolicy policy = trustedEffectAdmissionPolicy
            ?? throw new InvalidOperationException("Trusted effect admission is unavailable.");
        TrustedEffectAdmission admission = await policy.PrepareAsync(submission, context).ConfigureAwait(false);
        ITrustedEffectGatewayProof proofValidator = trustedEffectGatewayProof
            ?? throw new InvalidOperationException("Trusted effect gateway proof validation is unavailable.");
        try
        {
            await proofValidator.ValidateAsync(admission, gatewayProof).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ITrustedEffectAuditSink audit = trustedEffectAuditSink
                ?? throw new InvalidOperationException("Trusted effect denial audit is unavailable.");
            await audit.AppendAsync(new TrustedEffectAuditRecord(
                "gateway-proof", admission.Submission.Identity.Tenant, null,
                admission.Context.Workload, admission.Context.Purpose, "denied"))
                .ConfigureAwait(false);
            throw;
        }

        string effectId = EffectIdentityCodec.ComputeEffectId(admission.Submission.Identity);
        string expectedMessageId = "wrk-" + effectId;
        string receiptKey = admission.Submission.IdempotencyKey;
        if (!EffectIdentityCodec.IsMessageId(receiptKey)
            || !string.Equals(admission.Submission.MessageId, receiptKey, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(admission.SemanticDigest))
        {
            throw new InvalidOperationException("Trusted effect identity or semantic intent is invalid.");
        }

        var target = new AggregateIdentity(
            admission.Submission.Identity.Tenant,
            admission.Submission.Identity.TargetDomain,
            admission.Submission.Identity.TargetAggregate);
        if (!string.Equals(target.ActorId, Host.Id.GetId(), StringComparison.Ordinal))
        {
            ITrustedEffectAuditSink audit = trustedEffectAuditSink
                ?? throw new InvalidOperationException("Trusted effect denial audit is unavailable.");
            await audit.AppendAsync(new TrustedEffectAuditRecord(
                "target-partition", admission.Submission.Identity.Tenant, null,
                admission.Context.Workload, admission.Context.Purpose, "denied"))
                .ConfigureAwait(false);
            throw new InvalidOperationException("Trusted effect target does not match the actor partition.");
        }

        ConditionalValue<TrustedEffectErasureProgress> erasure = await StateManager
            .TryGetStateAsync<TrustedEffectErasureProgress>(TrustedEffectErasureProgress.StateName)
            .ConfigureAwait(false);
        if (erasure.HasValue)
        {
            await AuditTrustedEffectDenialAsync("erasure-progress", admission, effectId).ConfigureAwait(false);
            throw new InvalidOperationException("Trusted effect target partition is being erased.");
        }

        if (await StateManager.ContainsStateAsync(TrustedEffectDeletionFence.StateName).ConfigureAwait(false))
        {
            await AuditTrustedEffectDenialAsync("deletion-fence", admission, effectId).ConfigureAwait(false);
            throw new InvalidOperationException("Trusted effect target partition is under tenant deletion.");
        }

        // Gateway lifecycle checks run outside this target turn. A lifecycle purge may
        // hold its own turn while awaiting the erasure of this target partition.
        await EnsureStateCacheBarrierAsync(expectedMessageId, activity: null).ConfigureAwait(false);
        string addressedEffectId = receiptKey[4..];
        bool alternateKey = !string.Equals(receiptKey, expectedMessageId, StringComparison.Ordinal);
        string? payloadDigest = EffectPayloadDigest(admission.Submission);
        EffectReceipt? prior = await ReadEffectReceiptAsync(addressedEffectId).ConfigureAwait(false);
        if (prior is not null)
        {
            if (!string.Equals(prior.EffectId, addressedEffectId, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Trusted effect receipt address is invalid.");
            }

            if (alternateKey || !ReceiptMatches(prior, admission, payloadDigest))
            {
                await QuarantineEffectCollisionAsync(prior, admission, payloadDigest).ConfigureAwait(false);
                return new TrustedEffectResult(effectId, TrustedEffectDisposition.Conflict, Replayed: false, null);
            }

            return new TrustedEffectResult(effectId, prior.Disposition, Replayed: true, prior.ResultPayload);
        }

        if (alternateKey)
        {
            await AuditTrustedEffectDenialAsync("receipt-address", admission, effectId).ConfigureAwait(false);
            return new TrustedEffectResult(effectId, TrustedEffectDisposition.Conflict, Replayed: false, null);
        }

        var command = new CommandEnvelope(
            expectedMessageId,
            target.TenantId,
            target.Domain,
            target.AggregateId,
            admission.Submission.CommandType,
            admission.Submission.CommandPayload,
            expectedMessageId,
            admission.Context.CausationId,
            admission.Context.Workload,
            Extensions: null);
        CommandProcessingResult processing = await ProcessCommandCoreAsync(
            command, executionContext: null, CancellationToken.None, admission).ConfigureAwait(false);
        if (processing.AdmissionDeferredBeforeProcessing
            && TrustedRegistryCreationPolicy.AppliesTo(command.Domain, command.CommandType))
        {
            return new TrustedEffectResult(effectId, TrustedEffectDisposition.Unavailable, Replayed: false, null);
        }
        // A failed pipeline may leave a staged receipt in the actor-state cache. Only a fresh
        // committed-state read is allowed to authorize a reported effect outcome.
        await StateManager.ClearCacheAsync().ConfigureAwait(false);
        _stateCacheUnsafe = false;
        EffectReceipt receipt = await ReadEffectReceiptAsync(effectId).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Trusted effect target outcome has no durable receipt.");
        if (!ReceiptMatches(receipt, admission, payloadDigest))
        {
            throw new InvalidOperationException("Trusted effect receipt conflicts with admitted semantics.");
        }

        return new TrustedEffectResult(effectId, receipt.Disposition, Replayed: false, receipt.ResultPayload);
    }

    private async Task AuditTrustedEffectDenialAsync(string action, TrustedEffectAdmission admission, string effectId)
    {
        ITrustedEffectAuditSink audit = trustedEffectAuditSink
            ?? throw new InvalidOperationException("Trusted effect denial audit is unavailable.");
        await audit.AppendAsync(new TrustedEffectAuditRecord(
            action, admission.Submission.Identity.Tenant, effectId,
            admission.Context.Workload, admission.Context.Purpose, "denied"))
            .ConfigureAwait(false);
    }

    // Capability denials are recorded against the actor's own partition tenant, never the
    // request's claimed tenant, which is unverified when the capability is rejected.
    private async Task AuditLifecycleCapabilityDenialAsync(string action, AggregateIdentity identity)
    {
        ITrustedEffectAuditSink audit = trustedEffectAuditSink
            ?? throw new InvalidOperationException("Trusted effect capability denial audit is unavailable.");
        await audit.AppendAsync(new TrustedEffectAuditRecord(
            action, identity.TenantId, null, null, null, "denied"))
            .ConfigureAwait(false);
    }

    private static byte[] LengthPrefixedUtf8(string value)
    {
        byte[] text = Encoding.UTF8.GetBytes(value);
        byte[] result = new byte[sizeof(int) + text.Length];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(result, text.Length);
        text.CopyTo(result, sizeof(int));
        return result;
    }

    private async Task<EffectReceipt?> ReadEffectReceiptAsync(string effectId)
    {
        ConditionalValue<EffectReceipt> state = await StateManager
            .TryGetStateAsync<EffectReceipt>("effect_receipt_" + effectId).ConfigureAwait(false);
        return state.HasValue ? state.Value : null;
    }

    private static string? EffectPayloadDigest(TrustedEffectSubmission submission)
        => TrustedRegistryCreationPolicy.AppliesTo(submission.Identity.TargetDomain, submission.CommandType)
            ? EffectIdentityCodec.RenderDigest(SHA256.HashData(submission.CommandPayload)) : null;

    private static bool ReceiptMatches(EffectReceipt receipt, TrustedEffectAdmission admission, string? payloadDigest)
        => receipt.Identity == admission.Submission.Identity
            && string.Equals(receipt.SemanticDigest, admission.SemanticDigest, StringComparison.Ordinal)
            && string.Equals(receipt.PayloadDigest, payloadDigest, StringComparison.Ordinal)
            && string.Equals(receipt.Workload, admission.Context.Workload, StringComparison.Ordinal)
            && string.Equals(receipt.Purpose, admission.Context.Purpose, StringComparison.Ordinal)
            && string.Equals(receipt.CausationId, admission.Context.CausationId, StringComparison.Ordinal);

    private async Task QuarantineEffectCollisionAsync(
        EffectReceipt receipt,
        TrustedEffectAdmission admission,
        string? payloadDigest)
    {
        ITrustedEffectAuditSink audit = trustedEffectAuditSink
            ?? throw new InvalidOperationException("Trusted effect collision audit is unavailable.");
        await audit.AppendAsync(new TrustedEffectAuditRecord(
            "collision", admission.Submission.Identity.Tenant, receipt.EffectId,
            admission.Context.Workload, admission.Context.Purpose, "quarantined")).ConfigureAwait(false);
        byte[] coordinates = EffectIdentityCodec.Encode(admission.Submission.Identity);
        byte[] payloadBinding = receipt.PayloadDigest is not null || payloadDigest is not null
            ? [.. LengthPrefixedUtf8(receipt.PayloadDigest ?? string.Empty), .. LengthPrefixedUtf8(payloadDigest ?? string.Empty)]
            : [];
        byte[] digest = SHA256.HashData([
            .. coordinates,
            .. LengthPrefixedUtf8(admission.SemanticDigest),
            .. LengthPrefixedUtf8(admission.Context.Workload),
            .. LengthPrefixedUtf8(admission.Context.Purpose),
            .. LengthPrefixedUtf8(admission.Context.CausationId),
            .. payloadBinding]);
        string key = "effect_collision_" + receipt.EffectId + "_" + EffectIdentityCodec.RenderDigest(digest);
        ConditionalValue<EffectCollisionRecord> existing = await StateManager
            .TryGetStateAsync<EffectCollisionRecord>(key).ConfigureAwait(false);
        if (existing.HasValue)
        {
            return;
        }

        var record = new EffectCollisionRecord(
            receipt.EffectId,
            receipt.SemanticDigest,
            admission.Submission.Identity,
            admission.SemanticDigest,
            admission.Context.Workload,
            admission.Context.Purpose,
            admission.Context.CausationId,
            IdempotencyTimeProvider.GetUtcNow())
        {
            OriginalPayloadDigest = receipt.PayloadDigest,
            AttemptedPayloadDigest = payloadDigest,
        };
        await StateManager.SetStateAsync(key, record).ConfigureAwait(false);
        await StageEffectEvidenceIndexAsync(collisionKey: key).ConfigureAwait(false);
        try
        {
            await StateManager.SaveStateAsync().ConfigureAwait(false);
        }
        catch
        {
            await StateManager.ClearCacheAsync().ConfigureAwait(false);
            ConditionalValue<EffectCollisionRecord> observed = await StateManager
                .TryGetStateAsync<EffectCollisionRecord>(key).ConfigureAwait(false);
            if (!observed.HasValue || observed.Value != record)
            {
                throw;
            }
        }
    }

    private async Task StageEffectReceiptAsync(
        TrustedEffectAdmission admission,
        TrustedEffectDisposition disposition,
        string? resultPayload)
    {
        string effectId = EffectIdentityCodec.ComputeEffectId(admission.Submission.Identity);
        string receiptKey = "effect_receipt_" + effectId;
        await StateManager.SetStateAsync(
            receiptKey,
            new EffectReceipt(
                effectId,
                admission.Submission.Identity,
                admission.SemanticDigest,
                disposition,
                admission.Context.Workload,
                admission.Context.Purpose,
                admission.Context.CausationId,
                resultPayload)
            {
                PayloadDigest = EffectPayloadDigest(admission.Submission),
            }).ConfigureAwait(false);
        await StageEffectEvidenceIndexAsync(receiptKey: receiptKey).ConfigureAwait(false);
    }

    private async Task StageEffectEvidenceIndexAsync(string? receiptKey = null, string? collisionKey = null)
    {
        ConditionalValue<TrustedEffectEvidenceIndex> stored = await StateManager
            .TryGetStateAsync<TrustedEffectEvidenceIndex>(TrustedEffectEvidenceIndex.StateName)
            .ConfigureAwait(false);
        TrustedEffectEvidenceIndex index = stored.HasValue
            ? stored.Value : new TrustedEffectEvidenceIndex([], []);
        string[] receipts = receiptKey is not null && !index.ReceiptKeys.Contains(receiptKey, StringComparer.Ordinal)
            ? [.. index.ReceiptKeys, receiptKey] : index.ReceiptKeys;
        string[] collisions = collisionKey is not null && !index.CollisionKeys.Contains(collisionKey, StringComparer.Ordinal)
            ? [.. index.CollisionKeys, collisionKey] : index.CollisionKeys;
        await StateManager.SetStateAsync(TrustedEffectEvidenceIndex.StateName,
            new TrustedEffectEvidenceIndex(receipts, collisions)).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IdempotencyCheckResult> ReconcileFencedCommandAsync(FencedCommandEnvelope request)
    {
        RefuseGovernedStreamWriter();
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Command);
        ArgumentNullException.ThrowIfNull(request.ExecutionContext);
        CurrentBindingGuard.RefuseIfCurrent(request.Command);
        IdempotencyExecutionContextProtector protector = executionContextProtector
            ?? throw new InvalidOperationException("Idempotency execution-fence validation is unavailable.");
        await protector.ValidateReconciliationAsync(
            request.ExecutionContext,
            request.Command,
            CancellationToken.None).ConfigureAwait(false);
        var tenantValidator = new TenantValidator(Host.LoggerFactory.CreateLogger<TenantValidator>());
        tenantValidator.Validate(request.Command.TenantId, Host.Id.GetId());
        await EnsureStateCacheBarrierAsync(
            request.Command.CorrelationId,
            activity: null).ConfigureAwait(false);
        var checker = new IdempotencyChecker(
            StateManager,
            Host.LoggerFactory.CreateLogger<IdempotencyChecker>(),
            IdempotencyTimeProvider);
        IdempotencyCheckResult inspection = await checker
            .InspectAsync(CreateCommandProcessingIdentity(request.Command))
            .ConfigureAwait(false);
        if (!request.ReceiptOnly && inspection.Outcome == IdempotencyCheckOutcome.ExactTerminalDuplicate
            && inspection.Result is { } cached
            && string.Equals(request.Command.CorrelationId, cached.CorrelationId, StringComparison.Ordinal))
        {
            await RepairMatchingTerminalAdvisoryAsync(request.Command, cached).ConfigureAwait(false);
        }

        return inspection;
    }

    /// <inheritdoc/>
    async Task<IdempotencyLegacySourceInspection> IIdempotencyLegacySourceActor.InspectLegacySourceAsync(
        IdempotencyLegacySourceRequest request)
    {
        RefuseGovernedStreamWriter();
        ArgumentNullException.ThrowIfNull(request);
        var tenantValidator = new TenantValidator(Host.LoggerFactory.CreateLogger<TenantValidator>());
        tenantValidator.Validate(request.TenantPartition, Host.Id.GetId());
        await EnsureStateCacheBarrierAsync(
            request.ExecutionCorrelationId,
            activity: null).ConfigureAwait(false);
        var checker = new IdempotencyChecker(
            StateManager,
            Host.LoggerFactory.CreateLogger<IdempotencyChecker>(),
            IdempotencyTimeProvider);
        try
        {
            IdempotencyLegacySourceInspection inspection = await checker
                .InspectLegacySourceAsync(request)
                .ConfigureAwait(false);
            if (inspection.Decision == IdempotencyLegacySourceDecision.Unavailable)
            {
                _ = await TryDiscardFailedBatchAsync().ConfigureAwait(false);
            }

            return inspection;
        }
        catch (OperationCanceledException)
        {
            _ = await TryDiscardFailedBatchAsync().ConfigureAwait(false);
            throw;
        }
        catch (Exception exception)
        {
            (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
                .ConfigureAwait(false);
            if (!discarded)
            {
                Log.ActorStateRemediationFailed(
                    logger,
                    Host.Id.GetId(),
                    request.ExecutionCorrelationId,
                    "LegacySourceInspection",
                    exception.GetType().Name,
                    "DiscardLegacySourceInspection",
                    discardExceptionType,
                    discardExceptionType,
                    failedBatchDiscarded: false,
                    durableStateObservation: "Unobserved");
            }

            return new IdempotencyLegacySourceInspection(IdempotencyLegacySourceDecision.Unavailable);
        }
    }

    /// <inheritdoc/>
    async Task<IdempotencyLegacySourceInspection> IIdempotencyLegacySourceActor.SetLegacySourceRedirectAsync(
        IdempotencyLegacySourceRedirectRequest request)
    {
        RefuseGovernedStreamWriter();
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Source);
        var tenantValidator = new TenantValidator(Host.LoggerFactory.CreateLogger<TenantValidator>());
        tenantValidator.Validate(request.Source.TenantPartition, Host.Id.GetId());
        await EnsureStateCacheBarrierAsync(
            request.Source.ExecutionCorrelationId,
            activity: null).ConfigureAwait(false);
        var checker = new IdempotencyChecker(
            StateManager,
            Host.LoggerFactory.CreateLogger<IdempotencyChecker>(),
            IdempotencyTimeProvider);
        string? expectedRedirectDigest = null;
        bool redirectSaveAttempted = false;
        try
        {
            expectedRedirectDigest = IdempotencyChecker.ComputeLegacyRedirectEvidence(request);
            (IdempotencyLegacySourceInspection staged, bool mutationStaged) = await checker
                .SetLegacySourceRedirectAsync(request)
                .ConfigureAwait(false);
            if (!mutationStaged)
            {
                if (staged.Decision == IdempotencyLegacySourceDecision.Unavailable)
                {
                    _ = await TryDiscardFailedBatchAsync().ConfigureAwait(false);
                }

                return staged;
            }

            redirectSaveAttempted = true;
            await StateManager.SaveStateAsync().ConfigureAwait(false);
            return staged;
        }
        catch (OperationCanceledException)
        {
            _ = await TryDiscardFailedBatchAsync().ConfigureAwait(false);
            throw;
        }
        catch (Exception exception)
        {
            (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
                .ConfigureAwait(false);
            if (!discarded)
            {
                Log.ActorStateRemediationFailed(
                    logger,
                    Host.Id.GetId(),
                    request.Source.ExecutionCorrelationId,
                    "LegacyRedirect",
                    exception.GetType().Name,
                    "DiscardRedirectBatch",
                    discardExceptionType,
                    discardExceptionType,
                    failedBatchDiscarded: false,
                    durableStateObservation: "Unobserved");
                return new IdempotencyLegacySourceInspection(IdempotencyLegacySourceDecision.Unavailable);
            }

            if (!redirectSaveAttempted)
            {
                return new IdempotencyLegacySourceInspection(IdempotencyLegacySourceDecision.Unavailable);
            }

            IdempotencyLegacySourceInspection observed;
            try
            {
                observed = await checker
                    .InspectLegacySourceAsync(request.Source)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception inspectionException)
            {
                _stateCacheUnsafe = true;
                Log.ActorStateRemediationFailed(
                    logger,
                    Host.Id.GetId(),
                    request.Source.ExecutionCorrelationId,
                    "LegacyRedirect",
                    exception.GetType().Name,
                    "InspectLegacyRedirectCommit",
                    inspectionException.GetType().Name,
                    discardExceptionType,
                    failedBatchDiscarded: true,
                    durableStateObservation: "DurableInspectionFailed");
                return new IdempotencyLegacySourceInspection(IdempotencyLegacySourceDecision.Unavailable);
            }
            if (observed.Decision == IdempotencyLegacySourceDecision.Redirected
                && string.Equals(
                    observed.RedirectDigest,
                    expectedRedirectDigest,
                    StringComparison.Ordinal))
            {
                return observed;
            }

            if (observed.Decision is not (IdempotencyLegacySourceDecision.Exact
                or IdempotencyLegacySourceDecision.Expired))
            {
                _stateCacheUnsafe = true;
            }

            return new IdempotencyLegacySourceInspection(IdempotencyLegacySourceDecision.Unavailable);
        }
    }

    /// <inheritdoc/>
    public Task<CommandProcessingResult> ProcessCommandAsync(CommandEnvelope command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return ProcessCommandCoreAsync(command, executionContext: null, CancellationToken.None);
    }

    /// <inheritdoc/>
    public Task<CommandProcessingResult> ProcessAuthorizedCommandAsync(AuthorizedCommandEnvelope request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Command);
        return ProcessCommandCoreAsync(request.Command, executionContext: null, CancellationToken.None,
            humanAuthorityReceipt: request.HumanAuthorityReceipt);
    }

    /// <summary>
    /// Processes a command envelope within the aggregate actor context.
    /// </summary>
    /// <param name="command">The command envelope to process.</param>
    /// <param name="cancellationToken">Cancellation token for local/in-process callers.</param>
    /// <returns>The result of processing the command.</returns>
    public Task<CommandProcessingResult> ProcessCommandAsync(CommandEnvelope command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return ProcessCommandCoreAsync(command, executionContext: null, cancellationToken);
    }

    private async Task<CommandProcessingResult> ProcessCommandCoreAsync(
        CommandEnvelope command,
        IdempotencyExecutionContext? executionContext,
        CancellationToken cancellationToken,
        TrustedEffectAdmission? effectAdmission = null,
        string? humanAuthorityReceipt = null,
        WorkloadRetryEvidence? predecessor = null) {
        ArgumentNullException.ThrowIfNull(command);
        cancellationToken.ThrowIfCancellationRequested();
        RefuseGovernedStreamWriter();
        CurrentBindingGuard.RefuseIfCurrent(command);
        if (effectAdmission is null && command.MessageId.StartsWith("wrk-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The trusted effect message namespace is reserved.");
        }

        await EnsureExecutionFenceAsync(executionContext, command, cancellationToken).ConfigureAwait(false);

        Activity? processActivity;
        if (Activity.Current is null && TryGetFallbackParentContext(command, out ActivityContext fallbackParent)) {
            processActivity = EventStoreActivitySource.Instance.StartActivity(
                EventStoreActivitySource.ProcessCommand,
                ActivityKind.Internal,
                fallbackParent);
        }
        else {
            processActivity = EventStoreActivitySource.Instance.StartActivity(
                EventStoreActivitySource.ProcessCommand,
                ActivityKind.Internal);
        }

        using (processActivity) {
            SetActivityTags(processActivity, command);

            try
            {

            long startTicks = Stopwatch.GetTimestamp();
            bool pendingCommandTracked = false;
            bool drainRecordCreated = false;
            bool staleProcessingSlotOwned = false;
            int pendingCommandCountBeforeAdmission = -1;

            string causationId = string.IsNullOrWhiteSpace(command.CausationId)
                ? command.MessageId
                : command.CausationId;
            var commandIdentity = new CommandProcessingIdentity(
                command.MessageId,
                causationId,
                command.CommandType);

            Log.ActorActivated(logger, Host.Id.GetId(), command.CorrelationId, causationId, command.TenantId, command.Domain, command.AggregateId, command.CommandType);

            // SEC-2 CRITICAL: tenant ownership is validated before any actor-state helper is
            // created or invoked. A mismatched tenant must not learn whether command state exists.
            using (Activity? activity = EventStoreActivitySource.Instance.StartActivity(
                EventStoreActivitySource.TenantValidation,
                ActivityKind.Internal))
            {
                SetActivityTags(activity, command);

                var tenantValidator = new TenantValidator(
                    Host.LoggerFactory.CreateLogger<TenantValidator>());
                try
                {
                    tenantValidator.Validate(command.TenantId, Host.Id.GetId());
                    _ = (activity?.SetStatus(ActivityStatusCode.Ok));
                }
                catch (TenantMismatchException ex)
                {
                    logger.LogWarning(
                        "Security event: SecurityEvent={SecurityEvent}, CorrelationId={CorrelationId}, CommandTenant={CommandTenant}, ActorTenant={ActorTenant}",
                        "TenantMismatch",
                        command.CorrelationId,
                        ex.CommandTenant,
                        ex.ActorTenant);

                    _ = (activity?.AddException(ex));
                    _ = (activity?.SetStatus(ActivityStatusCode.Error, "TenantMismatch"));
                    _ = (processActivity?.SetStatus(ActivityStatusCode.Error, "TenantMismatch"));
                    return new CommandProcessingResult(
                        Accepted: false,
                        ErrorMessage: ex.Message,
                        CorrelationId: command.CorrelationId);
                }
            }

            await EnsureStateCacheBarrierAsync(command.CorrelationId, processActivity).ConfigureAwait(false);
            await RecoverPayloadProtectionCompletionsAsync(command.AggregateIdentity).ConfigureAwait(false);

            // Once trusted-effect erasure starts, its cursor closes the partition to ordinary
            // commands too; otherwise a resumed erasure would orphan new events. A deletion fence
            // alone does not close it: a failed deletion entry can leave a fence on an Active tenant.
            if (effectAdmission is null
                && await StateManager.ContainsStateAsync(TrustedEffectErasureProgress.StateName).ConfigureAwait(false))
            {
                throw new InvalidOperationException("The aggregate partition is closed by tenant deletion.");
            }

            // Per-call helpers (require actor's IActorStateManager)
            var idempotencyChecker = new IdempotencyChecker(
                StateManager,
                Host.LoggerFactory.CreateLogger<IdempotencyChecker>(),
                IdempotencyTimeProvider) { Predecessor = predecessor };
            if (command.Extensions?.ContainsKey(WorkloadRetry.ExtensionKey) == true)
            {
                return executionContext is null && humanAuthorityReceipt is null && effectAdmission is null
                    ? await RetryWorkloadAsync(command, idempotencyChecker, cancellationToken).ConfigureAwait(false)
                    : new CommandProcessingResult(false, "command_identity_conflict", command.CorrelationId);
            }

            var stateMachine = new ActorStateMachine(
                StateManager,
                Host.LoggerFactory.CreateLogger<ActorStateMachine>());
            string pipelineKeyPrefix = command.AggregateIdentity.PipelineKeyPrefix;

            // Idempotency check follows tenant validation and uses exact command identity.
            using (Activity? activity = EventStoreActivitySource.Instance.StartActivity(
                EventStoreActivitySource.IdempotencyCheck,
                ActivityKind.Internal)) {
                SetActivityTags(activity, command);

                try
                {

                IdempotencyCheckResult idempotencyCheck;
                bool migrationSaveAttempted = false;
                IdempotencyRecord? expectedMigratedRecord = null;
                try
                {
                    idempotencyCheck = predecessor is null
                        ? await idempotencyChecker.CheckAsync(commandIdentity).ConfigureAwait(false)
                        : await idempotencyChecker.InspectAsync(commandIdentity).ConfigureAwait(false);
                    if (predecessor is not null && idempotencyCheck.Outcome == IdempotencyCheckOutcome.Miss
                        && !await IsUnchangedWorkloadStreamAsync(command, predecessor, cancellationToken).ConfigureAwait(false))
                    {
                        return new CommandProcessingResult(false, "command_identity_conflict", command.CorrelationId);
                    }

                    if (idempotencyCheck.StateMutationStaged)
                    {
                        ConditionalValue<IdempotencyRecord> stagedMigration = await StateManager
                            .TryGetStateAsync<IdempotencyRecord>(
                                IdempotencyChecker.GetRecordKey(command.MessageId))
                            .ConfigureAwait(false);
                        expectedMigratedRecord = stagedMigration.HasValue
                            ? stagedMigration.Value
                            : throw new InvalidOperationException(
                                "Legacy migration did not stage the message-keyed record.");
                        migrationSaveAttempted = true;
                        await StateManager.SaveStateAsync().ConfigureAwait(false);
                    }
                }
                catch (Exception migrationException)
                {
                    (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
                        .ConfigureAwait(false);
                    if (!discarded)
                    {
                        throw CreateStateRemediationException(
                            command.CorrelationId,
                            migrationSaveAttempted ? "LegacyMigrationSave" : "LegacyMigration",
                            migrationException,
                            "DiscardLegacyMigrationBatch",
                            migrationException,
                            discardExceptionType,
                            failedBatchDiscarded: false,
                            durableStateObservation: "Unobserved");
                    }

                    if (migrationException is OperationCanceledException || !migrationSaveAttempted)
                    {
                        throw;
                    }

                    bool leftoverCausationPlusMiss = false;
                    try
                    {
                        ConditionalValue<IdempotencyRecord> observed = await StateManager
                            .TryGetStateAsync<IdempotencyRecord>(
                                IdempotencyChecker.GetRecordKey(command.MessageId))
                            .ConfigureAwait(false);
                        bool legacyKeyRemoved = true;
                        if (!string.IsNullOrWhiteSpace(command.CausationId)
                            && !string.Equals(command.MessageId, command.CausationId, StringComparison.Ordinal))
                        {
                            ConditionalValue<IdempotencyRecord> leftoverLegacy = await StateManager
                                .TryGetStateAsync<IdempotencyRecord>(
                                    IdempotencyChecker.GetRecordKey(command.CausationId))
                                .ConfigureAwait(false);
                            legacyKeyRemoved = !leftoverLegacy.HasValue;
                        }

                        if (observed.HasValue
                            && observed.Value == expectedMigratedRecord
                            && legacyKeyRemoved)
                        {
                            leftoverCausationPlusMiss = false;
                        }
                        else if (!observed.HasValue && !legacyKeyRemoved)
                        {
                            leftoverCausationPlusMiss = true;
                        }
                        else
                        {
                            _stateCacheUnsafe = true;
                            throw CreateStateRemediationException(
                                command.CorrelationId,
                                "LegacyMigrationSave",
                                migrationException,
                                "InspectLegacyMigrationCommit",
                                new InvalidOperationException("Legacy migration durable state is ambiguous."),
                                discardExceptionType,
                                failedBatchDiscarded: true,
                                durableStateObservation: "AmbiguousLegacyMigration");
                        }
                    }
                    catch (ActorStateRemediationException)
                    {
                        throw;
                    }
                    catch (Exception inspectionException)
                    {
                        _stateCacheUnsafe = true;
                        throw CreateStateRemediationException(
                            command.CorrelationId,
                            "LegacyMigrationSave",
                            migrationException,
                            "InspectLegacyMigrationCommit",
                            inspectionException,
                            discardExceptionType,
                            failedBatchDiscarded: true,
                            durableStateObservation: "DurableInspectionFailed");
                    }

                    if (leftoverCausationPlusMiss)
                    {
                        throw;
                    }

                    idempotencyCheck = new IdempotencyCheckResult(
                        IdempotencyCheckOutcome.LegacyMigration,
                        expectedMigratedRecord?.ToResult()
                            ?? throw new InvalidOperationException(
                                "Legacy migration expected record was not captured."));
                }

                if (idempotencyCheck.Outcome is IdempotencyCheckOutcome.ExactTerminalDuplicate
                    or IdempotencyCheckOutcome.LegacyMigration
                    or IdempotencyCheckOutcome.RetryableRecoverable)
                {
                    CommandProcessingResult cached = idempotencyCheck.Result
                        ?? throw new InvalidOperationException("Cached idempotency outcome did not contain a result.");
                    logger.LogInformation(
                        "Duplicate command detected: MessageId={MessageId}, CorrelationId={CorrelationId}, ActorId={ActorId}. Returning cached result.",
                        command.MessageId,
                        command.CorrelationId,
                        Host.Id);
                    _ = (activity?.SetStatus(ActivityStatusCode.Ok));
                    _ = (processActivity?.SetStatus(ActivityStatusCode.Ok));
                    if (command.StatusVersion is not null)
                        return cached with { ExistingExecution = true };

                    if (idempotencyCheck.Outcome == IdempotencyCheckOutcome.ExactTerminalDuplicate)
                    {
                        if (cached.RetryEvidence is { } proof && !proof.Matches(command, cached))
                            return new CommandProcessingResult(false, "command_identity_conflict", command.CorrelationId);

                        await RepairMatchingTerminalAdvisoryAsync(command, cached).ConfigureAwait(false);
                        if (cached.RetryEvidence is not null)
                            return cached with { ResultPayload = WorkloadRetry.Retained };
                    }

                    return cached;
                }

                if (idempotencyCheck.Outcome == IdempotencyCheckOutcome.IdentityConflict)
                {
                    _ = (activity?.SetStatus(ActivityStatusCode.Error, "CommandIdentityConflict"));
                    _ = (processActivity?.SetStatus(ActivityStatusCode.Error, "CommandIdentityConflict"));
                    return new CommandProcessingResult(
                        Accepted: false,
                        ErrorMessage: "command_identity_conflict",
                        CorrelationId: command.CorrelationId);
                }

                if (idempotencyCheck.Outcome == IdempotencyCheckOutcome.RedirectedLegacy)
                {
                    _ = (activity?.SetStatus(ActivityStatusCode.Error, "LegacyAuthorityRedirected"));
                    _ = (processActivity?.SetStatus(ActivityStatusCode.Error, "LegacyAuthorityRedirected"));
                    return new CommandProcessingResult(
                        Accepted: false,
                        ErrorMessage: "idempotency_legacy_redirected",
                        CorrelationId: command.CorrelationId);
                }

                if (idempotencyCheck.Outcome == IdempotencyCheckOutcome.Expired)
                {
                    _ = (activity?.SetStatus(ActivityStatusCode.Error, "IdempotencyKeyExpired"));
                    _ = (processActivity?.SetStatus(ActivityStatusCode.Error, "IdempotencyKeyExpired"));
                    return new CommandProcessingResult(
                        Accepted: false,
                        ErrorMessage: "idempotency_key_expired",
                        CorrelationId: command.CorrelationId);
                }

                // Step 1b: Check for in-flight pipeline state (resume detection -- AC #8)
                PipelineState? existingPipeline = await stateMachine
                    .LoadPipelineStateAsync(pipelineKeyPrefix, command.CorrelationId)
                    .ConfigureAwait(false);

                if ((await ReadPublicationIndexAsync().ConfigureAwait(false)).Contains(command.MessageId)
                    && (existingPipeline is null || !CanRepresentCommittedEvents(existingPipeline)
                        || !commandIdentity.Matches(existingPipeline)
                        || !string.Equals(existingPipeline.CorrelationId, command.CorrelationId, StringComparison.Ordinal)))
                {
                    ReportRecoveryRetention(command.MessageId, "publication_owner_missing_command");
                    return new CommandProcessingResult(false, "command_identity_conflict", command.CorrelationId);
                }

                if (existingPipeline is not null) {
                    logger.LogWarning(
                        "Resume detected: Actor {ActorId} resuming from stage {Stage}, CorrelationId={CorrelationId}, Tenant={TenantId}, Domain={Domain}, AggregateId={AggregateId}, CommandType={CommandType}",
                        Host.Id,
                        existingPipeline.CurrentStage,
                        command.CorrelationId,
                        command.TenantId,
                        command.Domain,
                        command.AggregateId,
                        command.CommandType);

                    bool exactIdentity = commandIdentity.Matches(existingPipeline)
                        && string.Equals(command.CorrelationId, existingPipeline.CorrelationId, StringComparison.Ordinal)
                        && string.Equals(command.AggregateIdentity.ActorId, Host.Id.GetId(), StringComparison.Ordinal);
                    bool committedCheckpoint = CanRepresentCommittedEvents(existingPipeline);
                    if (committedCheckpoint
                        && (!string.Equals(command.AggregateIdentity.ActorId, Host.Id.GetId(), StringComparison.Ordinal)
                            || !string.Equals(existingPipeline.CorrelationId, command.CorrelationId, StringComparison.Ordinal)))
                    {
                        return new CommandProcessingResult(false, "command_identity_conflict", command.CorrelationId);
                    }

                    if (exactIdentity && committedCheckpoint)
                    {
                        _ = (activity?.SetStatus(ActivityStatusCode.Ok));
                        // Recover the original status address even if the submitting process lost its receipt.
                        var resumed = await ResumeFromEventsStoredAsync(
                            command with { StatusVersion = existingPipeline.StatusVersion }, causationId, existingPipeline,
                            idempotencyChecker, stateMachine, pipelineKeyPrefix, processActivity, startTicks).ConfigureAwait(false);
                        return command.StatusVersion is null ? resumed : resumed with { ExistingExecution = true };
                    }

                    if (!exactIdentity && committedCheckpoint)
                    {
                        // A stale committed checkpoint that lacks a persisted event range (legacy,
                        // pre-range) cannot be handed off safely: its events cannot be identified
                        // without re-deriving from the mutable stream head. Fail closed and preserve it.
                        bool missingCommittedRange = existingPipeline.EventCount is > 0
                            && (existingPipeline.StartSequence is null || existingPipeline.EndSequence is null);

                        if (!HasCompletePipelineIdentity(existingPipeline)
                            || string.Equals(existingPipeline.MessageId, command.MessageId, StringComparison.Ordinal)
                            || missingCommittedRange)
                        {
                            Log.PipelineIdentityConflict(
                                logger,
                                command.CorrelationId,
                                command.MessageId,
                                existingPipeline.CurrentStage.ToString());
                            _ = (activity?.SetStatus(ActivityStatusCode.Error, "CommandIdentityConflict"));
                            _ = (processActivity?.SetStatus(ActivityStatusCode.Error, "CommandIdentityConflict"));
                            return new CommandProcessingResult(
                                Accepted: false,
                                ErrorMessage: "command_identity_conflict",
                                CorrelationId: command.CorrelationId);
                        }

                        try
                        {
                            await HandoffStaleCommittedCheckpointAsync(
                                existingPipeline,
                                stateMachine,
                                pipelineKeyPrefix).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException)
                        {
                            _ = await TryDiscardFailedBatchAsync().ConfigureAwait(false);
                            throw;
                        }
                        catch (DrainStateStoreException)
                        {
                            throw;
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        {
                            // A handoff that cannot complete must not fault the actor turn, which DAPR
                            // would redeliver into the same fault (poison loop). Discard any uncommitted
                            // staged state, preserve the checkpoint, and fail closed on the incoming command.
                            (bool discarded, string discardExceptionType) =
                                await TryDiscardFailedBatchAsync().ConfigureAwait(false);
                            if (!discarded)
                            {
                                throw CreateStateRemediationException(
                                    command.CorrelationId,
                                    "StaleCheckpointHandoff",
                                    ex,
                                    "DiscardStaleHandoffFailure",
                                    ex,
                                    discardExceptionType,
                                    failedBatchDiscarded: false,
                                    durableStateObservation: "Unobserved");
                            }

                            logger.LogError(
                                ex,
                                "Stale committed checkpoint handoff failed: CorrelationId={CorrelationId}, MessageId={MessageId}, Stage={Stage}",
                                command.CorrelationId,
                                command.MessageId,
                                existingPipeline.CurrentStage);
                            _ = (activity?.SetStatus(ActivityStatusCode.Error, "CommandIdentityConflict"));
                            _ = (processActivity?.SetStatus(ActivityStatusCode.Error, "CommandIdentityConflict"));
                            return new CommandProcessingResult(
                                Accepted: false,
                                ErrorMessage: "command_identity_conflict",
                                CorrelationId: command.CorrelationId);
                        }
                    }
                    else
                    {
                        if (existingPipeline.CurrentStage != CommandStatus.Processing)
                        {
                            Log.PipelineIdentityConflict(
                                logger,
                                command.CorrelationId,
                                command.MessageId,
                                existingPipeline.CurrentStage.ToString());
                            _ = (activity?.SetStatus(ActivityStatusCode.Error, "CommandIdentityConflict"));
                            _ = (processActivity?.SetStatus(ActivityStatusCode.Error, "CommandIdentityConflict"));
                            return new CommandProcessingResult(
                                Accepted: false,
                                ErrorMessage: "command_identity_conflict",
                                CorrelationId: command.CorrelationId);
                        }

                        // A Processing checkpoint has no committed events. Replace its pending slot
                        // with the incoming command after committing cleanup.
                        try
                        {
                            await stateMachine.CleanupPipelineAsync(pipelineKeyPrefix, command.CorrelationId)
                                .ConfigureAwait(false);
                            await StateManager.SaveStateAsync().ConfigureAwait(false);
                        }
                        catch (Exception cleanupSaveException)
                        {
                            bool cleanupCommitted = await InspectPipelineCleanupSaveFailureAsync(
                                command.CorrelationId,
                                $"{pipelineKeyPrefix}{command.CorrelationId}",
                                "ProcessingCheckpointCleanup",
                                existingPipeline,
                                cleanupSaveException).ConfigureAwait(false);
                            if (cleanupSaveException is OperationCanceledException)
                            {
                                if (cleanupCommitted)
                                {
                                    // Cleanup committed before cancellation, but ownership was not
                                    // observed yet. Force the next turn to normalize the pending
                                    // projection from the durable publication index.
                                    _pendingCountReconciliationRequired = true;
                                }

                                throw;
                            }

                            if (!cleanupCommitted)
                            {
                                throw;
                            }
                        }

                        // A crashed Processing checkpoint may still own one pending slot, but an
                        // activation reconciliation may already have reduced the idle projection to
                        // publication owners only. Reuse only a proven excess slot; otherwise let
                        // normal admission acquire a new one without consuming another owner's slot.
                        try
                        {
                            UnpublishedPublicationIndex publicationOwners = await ReadPublicationIndexAsync()
                                .ConfigureAwait(false);
                            pendingCommandCountBeforeAdmission = await ReadPendingCommandCountAsync()
                                .ConfigureAwait(false);
                            staleProcessingSlotOwned = pendingCommandCountBeforeAdmission > publicationOwners.OwnerCount;
                            pendingCommandTracked = staleProcessingSlotOwned;
                        }
                        catch (Exception countReadException) when (countReadException is not OperationCanceledException)
                        {
                            _pendingCountReconciliationRequired = true;
                            return await HandleInfrastructureFailureAsync(
                                command,
                                causationId,
                                CommandStatus.Processing,
                                countReadException,
                                stateMachine,
                                pipelineKeyPrefix,
                                processActivity,
                                startTicks,
                                eventCount: null,
                                cancellationToken).ConfigureAwait(false);
                        }
                    }
                }

                _ = (activity?.SetStatus(ActivityStatusCode.Ok));
                }
                catch (ActorStateRemediationException exception)
                {
                    ProtectedDataDiagnosticRedactor.RecordActivityException(
                        activity,
                        exception,
                        "idempotency");
                    _ = (activity?.SetStatus(
                        ActivityStatusCode.Error,
                        "ActorStateRemediationFailed"));
                    _ = (processActivity?.SetStatus(
                        ActivityStatusCode.Error,
                        "ActorStateRemediationFailed"));
                    throw;
                }
            }

            try {
                PipelineState? pipelineState = null;
                bool admissionMutationStarted = false;
                bool admissionSaveAttempted = false;
                try
                {
                // Step 2b: Backpressure check (Story 4.3, FR67)
                // Runs after tenant validation to preserve the existing security invariant that
                // no actor state is read before tenant isolation is confirmed.
                if (!pendingCommandTracked) {
                    using Activity? activity = EventStoreActivitySource.Instance.StartActivity(
                        EventStoreActivitySource.BackpressureCheck,
                        ActivityKind.Internal);
                    SetActivityTags(activity, command);

                    int pendingCount;
                    try {
                        pendingCount = await ReadPendingCommandCountAsync().ConfigureAwait(false);
                        pendingCommandCountBeforeAdmission = pendingCount;
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException) {
                        // A guessed zero must never be persisted over slots owned by committed
                        // publication-recovery entries. Route through the existing bounded
                        // infrastructure failure path, which first proves the cache clean.
                        logger.LogWarning(
                            ex,
                            "Backpressure check state read failed: ActorId={ActorId}, CorrelationId={CorrelationId}. Command admission stopped.",
                            Host.Id,
                            command.CorrelationId);
                        return await HandleInfrastructureFailureAsync(
                            command,
                            causationId,
                            CommandStatus.Processing,
                            ex,
                            stateMachine,
                            pipelineKeyPrefix,
                            processActivity,
                            startTicks,
                            eventCount: null,
                            cancellationToken).ConfigureAwait(false);
                    }

                    BackpressureOptions bpOptions = backpressureOptions.Value;
                    if (pendingCount >= bpOptions.MaxPendingCommandsPerAggregate) {
                        Log.BackpressureRejected(
                            logger,
                            Host.Id.GetId(),
                            command.CorrelationId,
                            command.TenantId,
                            command.Domain,
                            command.AggregateId,
                            pendingCount,
                            bpOptions.MaxPendingCommandsPerAggregate);

                        _ = (activity?.SetStatus(ActivityStatusCode.Error, "BackpressureExceeded"));
                        _ = (processActivity?.SetStatus(ActivityStatusCode.Error, "BackpressureExceeded"));
                    return new CommandProcessingResult(
                        Accepted: false,
                        ErrorMessage: $"Backpressure exceeded: {pendingCount} pending commands (threshold: {bpOptions.MaxPendingCommandsPerAggregate})",
                        CorrelationId: command.CorrelationId,
                        BackpressureExceeded: true,
                        BackpressurePendingCount: pendingCount,
                        BackpressureThreshold: bpOptions.MaxPendingCommandsPerAggregate,
                        FailureReason: "BackpressureExceeded");
                    }

                    admissionMutationStarted = true;
                    await StagePendingCommandCountAsync(pendingCount + 1).ConfigureAwait(false);
                    pendingCommandCountBeforeAdmission = pendingCount;

                    _ = (activity?.SetStatus(ActivityStatusCode.Ok));
                }

                // Checkpoint Processing stage (AC #1, #7)
                pipelineState = new PipelineState(
                    command.CorrelationId,
                    CommandStatus.Processing,
                    command.CommandType,
                    DateTimeOffset.UtcNow,
                    EventCount: null,
                    RejectionEventType: null,
                    ResultPayload: null,
                    MessageId: commandIdentity.MessageId,
                    CausationId: commandIdentity.CausationId) { StatusVersion = command.StatusVersion };
                admissionMutationStarted = true;
                await stateMachine.CheckpointAsync(pipelineKeyPrefix, pipelineState).ConfigureAwait(false);
                admissionSaveAttempted = true;
                await StateManager.SaveStateAsync().ConfigureAwait(false);
                pendingCommandTracked = true;
                }
                catch (Exception admissionException)
                {
                    if (!admissionMutationStarted)
                    {
                        throw;
                    }

                    if (!admissionSaveAttempted)
                    {
                        (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
                            .ConfigureAwait(false);
                        pendingCommandTracked = staleProcessingSlotOwned;
                        if (!discarded)
                        {
                            throw CreateStateRemediationException(
                                command.CorrelationId,
                                "ProcessingAdmission",
                                admissionException,
                                "DiscardProcessingAdmissionBatch",
                                admissionException,
                                discardExceptionType,
                                failedBatchDiscarded: false,
                                durableStateObservation: "Unobserved");
                        }

                        throw;
                    }

                    bool admissionCommitted = await InspectProcessingAdmissionSaveFailureAsync(
                        command,
                        pipelineState
                            ?? throw new InvalidOperationException("Processing admission pipeline was not staged."),
                        pipelineKeyPrefix,
                        pendingCommandCountBeforeAdmission,
                        staleProcessingSlotOwned
                            ? pendingCommandCountBeforeAdmission
                            : checked(pendingCommandCountBeforeAdmission + 1),
                        admissionException).ConfigureAwait(false);
                    if (admissionException is OperationCanceledException)
                    {
                        pendingCommandTracked = admissionCommitted || staleProcessingSlotOwned;
                        throw;
                    }

                    if (!admissionCommitted)
                    {
                        // The replacement did not commit, but a proven excess slot still belongs
                        // to the stale Processing checkpoint and must be reconciled by the finalizer.
                        pendingCommandTracked = staleProcessingSlotOwned;
                        throw;
                    }

                    pendingCommandTracked = true;
                }

                LogStageTransition(CommandStatus.Processing, command, causationId, startTicks);
                await WriteAdvisoryStatusAsync(command, CommandStatus.Processing).ConfigureAwait(false);

                int persistenceConflictRetryCount = 0;
                int maxPersistenceConflictRetries = MaxPersistenceConflictRetries;

                RetryAfterPersistenceConflict:
                // Step 3: State rehydration (Story 3.10 -- snapshot-first flow)
                // Dead-letter routing handles infrastructure exceptions.
                SnapshotRecord? existingSnapshot;
                SnapshotLoadResult? snapshotLoadResult;
                RehydrationResult? rehydrationResult;
                long lastSnapshotSequence;
                object? currentState;
                Hexalith.EventStore.Server.Streams.ICompleteCommandSourceAuthority? completeSourceAuthority =
                    serviceProvider?.GetService<Hexalith.EventStore.Server.Streams.ICompleteCommandSourceAuthority>();
                bool completeSourceRequired = completeSourceAuthority?.Requires(command.AggregateIdentity) == true;
                IRunTenantAdmission? runAdmission = null;
                if (RunTenantAdmission.Operation(command.Domain, command.CommandType) is not null)
                {
                    runAdmission = serviceProvider?.GetService<IRunTenantAdmission>();
                    if (!completeSourceRequired || runAdmission?.IsCurrent(command) != true)
                        throw new UnauthorizedAccessException("RunTenantAdmissionDenied");
                }
                CompleteCommandSource? completeSource = null;
                ConditionalValue<AggregateMetadata> streamHead = default;

                using (Activity? activity = EventStoreActivitySource.Instance.StartActivity(
                    EventStoreActivitySource.StateRehydration,
                    ActivityKind.Internal)) {
                    SetActivityTags(activity, command);

                    try {
                        var eventStreamReader = new EventStreamReader(
                            StateManager,
                            Host.LoggerFactory.CreateLogger<EventStreamReader>());
                        // The addressed stream establishes authority before snapshot inspection can
                        // classify a key as removable corrupt plaintext.
                        streamHead = await eventStreamReader
                            .ReadMetadataAsync(command.AggregateIdentity, cancellationToken)
                            .ConfigureAwait(false);
                        if (!streamHead.HasValue)
                        {
                            if (await StateManager.ContainsStateAsync(command.AggregateIdentity.SnapshotKey,
                                    cancellationToken).ConfigureAwait(false))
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
                            || streamHead.Value.CurrentSequence == 0
                                && !SourceProofCodec.IsQualifiedEmpty(streamHead.Value, command.AggregateIdentity)
                            || streamHead.Value.RetainedFloor < 1
                            || (streamHead.Value.RetainedFloor > streamHead.Value.CurrentSequence
                                && streamHead.Value.RetainedFloor - streamHead.Value.CurrentSequence > 1))
                        {
                            throw new InvalidOperationException("SourceHeadChanged: actor metadata has an invalid stream head, revision, or retained floor.");
                        }

                        if (completeSourceRequired)
                        {
                            snapshotLoadResult = null;
                            existingSnapshot = null;
                        }
                        else if (snapshotManager is SnapshotManager classifiedSnapshotManager)
                        {
                            snapshotLoadResult = await classifiedSnapshotManager
                                .LoadSnapshotForCommandAsync(command.AggregateIdentity, StateManager,
                                    command.CorrelationId, cancellationToken,
                                    authoritativeHead: streamHead.HasValue ? streamHead.Value.CurrentSequence : null)
                                .ConfigureAwait(false);
                            existingSnapshot = snapshotLoadResult.Snapshot;
                        }
                        else
                        {
                            snapshotLoadResult = null;
                            existingSnapshot = await snapshotManager
                                .LoadSnapshotAsync(command.AggregateIdentity, StateManager,
                                    command.CorrelationId, cancellationToken)
                                .ConfigureAwait(false);
                        }

                        DaprProductionLogicalEventReader? productionReader = completeSourceRequired ? null : TryCreateProductionReader(command.Domain);
                        string? replayAggregateType = productionReader is null
                            ? null
                            : await ResolveAggregateTypeAsync(command, cancellationToken).ConfigureAwait(false);

                        rehydrationResult = await eventStreamReader
                            .RehydrateAsync(
                                command.AggregateIdentity,
                                existingSnapshot,
                                cancellationToken,
                                productionReader,
                                replayAggregateType,
                                snapshotManager as SnapshotManager,
                                streamHead)
                            .ConfigureAwait(false);

                        lastSnapshotSequence = rehydrationResult?.LastSnapshotSequence ?? 0;

                        // Story 22.7b: pre-domain readability boundary. Unprotect every rehydrated
                        // event BEFORE constructing DomainServiceCurrentState so domain services
                        // never receive protected bytes through ToContractEventEnvelope. Any
                        // ProviderOpaque envelope or Unreadable provider outcome throws the typed
                        // ProtectedDataUnreadableException which is caught below and routed via the
                        // existing dead-letter path. OperationCanceledException continues to
                        // propagate unchanged.
                        IReadOnlyList<EventEnvelope> readableEvents = rehydrationResult is null
                            ? []
                            : await EnsureEventsReadableForDomainAsync(
                                command.AggregateIdentity,
                                rehydrationResult.Events,
                                cancellationToken).ConfigureAwait(false);
                        IReadOnlyList<EventEnvelope> domainEvents = rehydrationResult?.EffectiveEvents ?? readableEvents;

                        if (completeSourceRequired)
                        {
                            (completeSource, streamHead) = await CaptureCompleteCommandSourceAsync(command, streamHead,
                                rehydrationResult?.Events ?? [], readableEvents, completeSourceAuthority!, cancellationToken).ConfigureAwait(false);
                        }

                        currentState = completeSource is not null
                            ? new DomainServiceCurrentState(null, [.. readableEvents.Select(ToContractEventEnvelope)], 0, completeSource.Proof.HeadSequence)
                            : rehydrationResult is null
                            ? null
                            : new DomainServiceCurrentState(
                                rehydrationResult.SnapshotState,
                                [.. domainEvents.Select(ToContractEventEnvelope)],
                                rehydrationResult.LastSnapshotSequence,
                                rehydrationResult.CurrentSequence);

                        logger.LogInformation(
                            "State rehydrated: {StateType} for ActorId={ActorId}, CorrelationId={CorrelationId}",
                            currentState?.GetType().Name ?? "null",
                            Host.Id,
                            command.CorrelationId);

                        _ = (activity?.SetStatus(ActivityStatusCode.Ok));
                    }
                    catch (ConcurrencyConflictException conflict) {
                        if (persistenceConflictRetryCount < maxPersistenceConflictRetries)
                        {
                            await PreparePersistenceConflictRetryAsync(
                                command, causationId, conflict, ++persistenceConflictRetryCount,
                                maxPersistenceConflictRetries, cancellationToken).ConfigureAwait(false);
                            goto RetryAfterPersistenceConflict;
                        }

                        return await CompleteConcurrencyConflictAsync(
                            command, causationId, conflict, stateMachine, pipelineKeyPrefix,
                            processActivity, startTicks, maxPersistenceConflictRetries).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException) {
                        ProtectedDataDiagnosticRedactor.RecordActivityException(activity, ex, "rehydrate");
                        // State rehydration infrastructure failure -- dead-letter routing
                        return await HandleInfrastructureFailureAsync(
                            command, causationId, CommandStatus.Processing, ex,
                            stateMachine, pipelineKeyPrefix,
                            processActivity, startTicks, eventCount: null, cancellationToken,
                            logicalReadFailure: true).ConfigureAwait(false);
                    }
                }

                // Step 4: Domain service invocation (Story 3.5)
                // Dead-letter routing handles infrastructure exceptions.
                // D3: Domain rejections (IRejectionEvent) are normal events, NOT dead-letter triggers.
                DomainResult domainResult;
                string? aggregateType = null;
                FoldedSnapshotQualification? snapshotQualification = null;
                bool snapshotRequestDue = false;
                bool snapshotPolicyUnavailable = false;
                using (Activity? activity = EventStoreActivitySource.Instance.StartActivity(
                    EventStoreActivitySource.DomainServiceInvoke,
                    ActivityKind.Client)) {
                    SetActivityTags(activity, command);

                    try {
                        aggregateType = await ResolveAggregateTypeAsync(command, cancellationToken).ConfigureAwait(false);
                        try
                        {
                            snapshotQualification = serviceProvider?.GetService<FoldedSnapshotQualificationRegistry>()?
                                .Find(command.Domain, aggregateType);
                        }
                        catch
                        {
                            Log.SnapshotAdvisorySkip(logger, command.CorrelationId,
                                command.TenantId, command.Domain, command.AggregateId,
                                "SnapshotCaptureUnsupported");
                        }
                        if (snapshotQualification is not null
                            && !BoundedSnapshotJsonBuffer.CanSerialize(snapshotQualification.Limits.MaximumCanonicalEnvelopeBytes,
                                ActorStateJsonSerializerOptions, snapshotQualification.Limits.MaximumSerializerScratchBytes,
                                SnapshotEnvelopeInspector.EnvelopeInputBytes(snapshotQualification.Limits.MaximumActorParsedStateBytes)))
                        {
                            Log.SnapshotAdvisorySkip(logger, command.CorrelationId,
                                command.TenantId, command.Domain, command.AggregateId,
                                "SnapshotCaptureLimitExceeded");
                        }
                        if (snapshotQualification is not null
                            && BoundedSnapshotJsonBuffer.CanSerialize(snapshotQualification.Limits.MaximumCanonicalEnvelopeBytes,
                                ActorStateJsonSerializerOptions, snapshotQualification.Limits.MaximumSerializerScratchBytes,
                                SnapshotEnvelopeInspector.EnvelopeInputBytes(snapshotQualification.Limits.MaximumActorParsedStateBytes))
                            && SnapshotEnvelopeInspector.IsSupportedWriteSerializer(ActorStateJsonSerializerOptions,
                                snapshotQualification.Limits.MaximumSerializerScratchBytes))
                        {
                            try
                            {
                                snapshotRequestDue = await snapshotManager.ShouldCreateSnapshotAsync(
                                    command.TenantId, command.Domain, aggregateType,
                                    rehydrationResult?.CurrentSequence ?? 0, lastSnapshotSequence, cancellationToken)
                                    .ConfigureAwait(false);
                            }
                            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                            catch
                            {
                                snapshotPolicyUnavailable = true;
                                Log.SnapshotAdvisorySkip(logger, command.CorrelationId,
                                    command.TenantId, command.Domain, command.AggregateId,
                                    "SnapshotPolicyUnavailable");
                            }
                        }
                        await EnsureExecutionFenceAsync(executionContext, command, cancellationToken).ConfigureAwait(false);
                        if (effectAdmission is not null
                            && TrustedRegistryCreationPolicy.AppliesTo(command.Domain, command.CommandType))
                        {
                            TrustedRegistryCreationPolicy? registry = serviceProvider?.GetService<TrustedRegistryCreationPolicy>();
                            RegistryCreationDecision decision = registry is null
                                ? RegistryCreationDecision.Denied
                                : await registry.ValidateAsync(effectAdmission, command.Payload, cancellationToken)
                                    .ConfigureAwait(false);
                            if (decision != RegistryCreationDecision.Authorized)
                            {
                                await AuditTrustedEffectDenialAsync("registry-creation", effectAdmission,
                                    EffectIdentityCodec.ComputeEffectId(effectAdmission.Submission.Identity)).ConfigureAwait(false);
                                if (decision == RegistryCreationDecision.Unavailable)
                                {
                                    throw new DomainServiceAdmissionDeferredException();
                                }

                                throw new DomainServiceSafeDenialException(403);
                            }
                        }

                        domainResult = completeSource is not null
                            ? await domainServiceInvoker.InvokeCompleteSourceAsync(command, currentState!, completeSource, humanAuthorityReceipt,
                                effectAdmission is null ? null : new TrustedEffectOrigin(effectAdmission.Submission.Identity, effectAdmission.Context.Workload,
                                    effectAdmission.Context.Purpose, effectAdmission.Context.CausationId, command.CommandType,
                                    EffectIdentityCodec.RenderDigest(System.Security.Cryptography.SHA256.HashData(command.Payload))), cancellationToken).ConfigureAwait(false)
                            : effectAdmission is not null
                            ? await domainServiceInvoker.InvokeTrustedEffectAsync(command, currentState, snapshotRequestDue,
                                snapshotQualification?.ProfileId,
                                new TrustedEffectOrigin(effectAdmission.Submission.Identity, effectAdmission.Context.Workload,
                                    effectAdmission.Context.Purpose, effectAdmission.Context.CausationId, command.CommandType,
                                    EffectIdentityCodec.RenderDigest(System.Security.Cryptography.SHA256.HashData(command.Payload))),
                                cancellationToken).ConfigureAwait(false)
                            : humanAuthorityReceipt is null
                            ? snapshotRequestDue
                                ? await domainServiceInvoker.InvokeAsync(command, currentState, true,
                                    snapshotQualification?.ProfileId, cancellationToken).ConfigureAwait(false)
                                : await domainServiceInvoker.InvokeAsync(command, currentState, cancellationToken)
                                    .ConfigureAwait(false)
                            : await domainServiceInvoker.InvokeAsync(command, currentState, snapshotRequestDue,
                                snapshotQualification?.ProfileId, humanAuthorityReceipt, cancellationToken).ConfigureAwait(false);

                        logger.LogInformation(
                            "Domain service result: {ResultType} for ActorId={ActorId}, CorrelationId={CorrelationId}",
                            domainResult.IsSuccess ? "Success" : domainResult.IsRejection ? "Rejection" : "NoOp",
                            Host.Id,
                            command.CorrelationId);

                        _ = (activity?.SetStatus(ActivityStatusCode.Ok));
                    }
                    catch (DomainServiceAdmissionDeferredException) {
                        // Only the pre-processing owner response reaches this branch. No events or
                        // terminal receipt have been staged. Later persistence failures use normal reconciliation.
                        await EnsureExecutionFenceAsync(executionContext, command, cancellationToken).ConfigureAwait(false);
                        await stateMachine.CleanupPipelineAsync(pipelineKeyPrefix, command.CorrelationId).ConfigureAwait(false);
                        await StateManager.SaveStateAsync(CancellationToken.None).ConfigureAwait(false);
                        return new CommandProcessingResult(false, CorrelationId: command.CorrelationId)
                        { AdmissionDeferredBeforeProcessing = true };
                    }
                    catch (DomainServiceSafeDenialException denial) {
                        await EnsureExecutionFenceAsync(executionContext, command, cancellationToken).ConfigureAwait(false);
                        _ = (activity?.SetStatus(ActivityStatusCode.Error, denial.SafeResultCode));
                        return await CompleteTerminalAsync(
                            command, causationId, idempotencyChecker, stateMachine, pipelineKeyPrefix,
                            accepted: false, eventCount: 0, errorMessage: denial.SafeResultCode,
                            expectedPreCommitPipeline: pipelineState, intermediatePipeline: null,
                            processActivity, startTicks,
                            effectAdmission: effectAdmission,
                            effectDisposition: TrustedEffectDisposition.Denied).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException) {
                        ProtectedDataDiagnosticRedactor.RecordActivityException(activity, ex, "domain-service-invoke");
                        // Domain service invocation infrastructure failure -- dead-letter routing
                        return await HandleInfrastructureFailureAsync(
                            command, causationId, CommandStatus.Processing, ex,
                            stateMachine, pipelineKeyPrefix,
                            processActivity, startTicks, eventCount: null, cancellationToken).ConfigureAwait(false);
                    }
                }

                string domainServiceVersion = DaprDomainServiceInvoker.ExtractVersion(command, logger);

                // Handle no-op path (AC #12): Processing -> Completed directly
                if (domainResult.IsNoOp) {
                    await EnsureExecutionFenceAsync(executionContext, command, cancellationToken).ConfigureAwait(false);
                    await CompareCompleteCommandSourceAsync(
                        completeSource,
                        completeSourceAuthority,
                        cancellationToken,
                        streamHead.HasValue ? streamHead.Value.StateRevision : null).ConfigureAwait(false);
                    string? payload = domainResult.ResultPayload;
                    WorkloadRetryEvidence? evidence = null;
                    if (payload?.StartsWith(WorkloadRetry.NoEffectPrefix, StringComparison.Ordinal) == true)
                    {
                        if (predecessor is null && effectAdmission is null && executionContext is null
                            && humanAuthorityReceipt is null && TryMatchActorIdentity(command, out _))
                        {
                            evidence = WorkloadRetryEvidence.Create(command, payload,
                                streamHead.HasValue ? streamHead.Value.CurrentSequence : 0);
                        }

                        payload = null;
                    }

                    return await CompleteTerminalAsync(
                        command, causationId, idempotencyChecker, stateMachine, pipelineKeyPrefix,
                        accepted: true, eventCount: 0, errorMessage: null,
                        expectedPreCommitPipeline: pipelineState,
                        intermediatePipeline: null,
                        processActivity, startTicks,
                        // A no-op carries the same completed-result evidence as an eventful success: the wire result
                        // and the domain-service invoker both preserve ResultPayload for IsNoOp, so dropping it here
                        // was the one link that withheld it from the caller.
                        resultPayload: payload,
                        retryEvidence: evidence,
                        effectAdmission: effectAdmission,
                        effectDisposition: TrustedEffectDisposition.NoOp).ConfigureAwait(false);
                }

                // Step 5: Event persistence (Story 3.7)
                // Dead-letter routing handles infrastructure exceptions.
                EventPersistResult persistResult;
                PipelineState? eventsStoredState = null;
                using (Activity? activity = EventStoreActivitySource.Instance.StartActivity(
                    EventStoreActivitySource.EventsPersist,
                    ActivityKind.Internal)) {
                    SetActivityTags(activity, command);

                    try {
                        var eventPersister = new EventPersister(
                            StateManager,
                            Host.LoggerFactory.CreateLogger<EventPersister>(),
                            payloadProtectionService,
                            globalPositionAllocator);

                        aggregateType ??= await ResolveAggregateTypeAsync(command, cancellationToken).ConfigureAwait(false);

                        await EnsureExecutionFenceAsync(executionContext, command, cancellationToken).ConfigureAwait(false);
                        // Qualified publication namespaces require durable pre-create registration before any event staging.
                        if (serviceProvider?.GetService(typeof(Hexalith.EventStore.Client.Streams.ISourcePublicationWriterRegistration))
                            is Hexalith.EventStore.Client.Streams.ISourcePublicationWriterRegistration publicationRegistration) {
                            await publicationRegistration.RegisterBeforeWriteAsync(command.AggregateIdentity, cancellationToken).ConfigureAwait(false);
                            await EnsureExecutionFenceAsync(executionContext, command, cancellationToken).ConfigureAwait(false);
                        }
                        ISharedProjectionSourceWriteFence? sourceFence = null;
                        string? sourceIntentId = null;
                        if (serviceProvider?.GetService<IOptions<SharedProjectionSourceCaptureOptions>>()?.Value
                            .RequiresRegistration(command.Domain) == true)
                        {
                            sourceFence = serviceProvider.GetRequiredService<ISharedProjectionSourceWriteFence>();
                            sourceIntentId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                                command.AggregateIdentity.ActorId + ":" + command.MessageId)));
                            await sourceFence.BeginWriteAsync(command.AggregateIdentity, sourceIntentId,
                                cancellationToken: cancellationToken)
                                .ConfigureAwait(false);
                        }

                        string? committedReplacementReasonClass = null;
                        try
                        {
                            if (sourceFence is not null)
                            {
                                await EnsureExecutionFenceAsync(executionContext, command, cancellationToken).ConfigureAwait(false);
                            }

                            await CompareCompleteCommandSourceAsync(
                                completeSource,
                                completeSourceAuthority,
                                cancellationToken,
                                streamHead.HasValue ? streamHead.Value.StateRevision : null).ConfigureAwait(false);
                            long expectedCommittedStateRevision = checked((streamHead.HasValue ? streamHead.Value.StateRevision : 0) + 1);
                            persistResult = await eventPersister
                                .PersistEventsAsync(
                                    identity: command.AggregateIdentity,
                                    aggregateType: aggregateType,
                                    command: command with { CausationId = commandIdentity.CausationId },
                                    domainResult: domainResult,
                                    domainServiceVersion: domainServiceVersion,
                                    expectedMetadata: streamHead.HasValue ? streamHead.Value : null,
                                    cancellationToken: cancellationToken)
                                .ConfigureAwait(false);
                            List<PayloadProtectionCompletionContext> batchProtectionCompletions = [.. persistResult.ProtectionCompletions];

                            // Step 5b: Snapshot creation (Story 3.9)
                            JsonElement foldedState = default;
                            string evidenceFailureClass = "SnapshotEvidenceAbsent";
                            bool evidenceRequested = persistResult.NewSequenceNumber > 0 && snapshotRequestDue
                                && !snapshotPolicyUnavailable && snapshotQualification is not null;
                            bool evidenceReady = evidenceRequested
                                && TryParseFoldedSnapshotEvidence(domainResult.PostCommandStateJson,
                                    snapshotQualification!.Limits, out foldedState, out evidenceFailureClass);
                            if (evidenceRequested && !evidenceReady)
                            {
                                Log.SnapshotAdvisorySkip(logger, command.CorrelationId,
                                    command.TenantId, command.Domain, command.AggregateId,
                                    evidenceFailureClass);
                            }
                            if (evidenceReady && snapshotQualification is not null)
                            {
                                bool shouldSnapshot;
                                try
                                {
                                    shouldSnapshot = await snapshotManager.ShouldCreateSnapshotAsync(
                                        command.TenantId, command.Domain, aggregateType,
                                        persistResult.NewSequenceNumber, lastSnapshotSequence, cancellationToken)
                                        .ConfigureAwait(false);
                                }
                                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                                catch
                                {
                                    shouldSnapshot = false;
                                    Log.SnapshotAdvisorySkip(logger, command.CorrelationId,
                                        command.TenantId, command.Domain, command.AggregateId,
                                        "SnapshotPolicyUnavailable");
                                }
                                if (shouldSnapshot)
                                {
                                    await EnsureExecutionFenceAsync(executionContext, command, cancellationToken).ConfigureAwait(false);
                                    string? replacementReasonClass = snapshotLoadResult switch
                                    {
                                        { Outcome: SnapshotLoadOutcome.ProviderOpaque,
                                            ReasonCode: "SnapshotEnvelopeVersionUnknown" } => "SnapshotEnvelopeVersionUnknown",
                                        { Outcome: SnapshotLoadOutcome.ProviderOpaque } => "SnapshotProviderOpaque",
                                        { Outcome: SnapshotLoadOutcome.UnreadableProtected } => "SnapshotUnreadableProtected",
                                        { Outcome: SnapshotLoadOutcome.Corrupt, ReasonCode: "AddressMismatch" } => "AddressMismatch",
                                        { Outcome: SnapshotLoadOutcome.Corrupt, ReasonCode: "SnapshotSequenceInvalid" } => "SnapshotSequenceInvalid",
                                        { Outcome: SnapshotLoadOutcome.Corrupt, ReasonCode: "SnapshotStateInvalid" } => "SnapshotStateInvalid",
                                        { Outcome: SnapshotLoadOutcome.Corrupt, ReasonCode: "SnapshotStateShapeCollision" } => "SnapshotStateShapeCollision",
                                        { Outcome: SnapshotLoadOutcome.Corrupt, ReasonCode: "CorruptSnapshot" } => "CorruptSnapshot",
                                        { Outcome: SnapshotLoadOutcome.InfrastructureFailure, ReasonCode: "SnapshotReadUnavailable" } => "SnapshotReadUnavailable",
                                        { Outcome: SnapshotLoadOutcome.InfrastructureFailure, ReasonCode: "SnapshotUnprotectUnavailable" } => "SnapshotUnprotectUnavailable",
                                        _ => null,
                                    };
                                    if (snapshotManager is SnapshotManager automaticManager
                                        && replacementReasonClass is not null)
                                    {
                                        bool staged = await automaticManager.CreateAutomaticReplacementAsync(
                                            command.AggregateIdentity, persistResult.NewSequenceNumber,
                                            foldedState, StateManager, ActorStateJsonSerializerOptions,
                                            snapshotQualification.Limits, replacementReasonClass,
                                            command.CorrelationId, cancellationToken, batchProtectionCompletions).ConfigureAwait(false);
                                        if (staged) { committedReplacementReasonClass = replacementReasonClass; }
                                    }
                                    else if (snapshotManager is SnapshotManager occurrenceSnapshotManager)
                                    {
                                        await occurrenceSnapshotManager.StageSnapshotAsync(command.AggregateIdentity,
                                            persistResult.NewSequenceNumber, foldedState, StateManager,
                                            ActorStateJsonSerializerOptions, snapshotQualification.Limits,
                                            command.CorrelationId, cancellationToken, false, batchProtectionCompletions)
                                            .ConfigureAwait(false);
                                    }
                                    else
                                    {
                                        await snapshotManager.CreateSnapshotAsync(command.AggregateIdentity,
                                            persistResult.NewSequenceNumber, foldedState, StateManager,
                                            ActorStateJsonSerializerOptions, snapshotQualification.Limits,
                                            command.CorrelationId, cancellationToken)
                                            .ConfigureAwait(false);
                                    }
                                }
                            }

                            // Story 4.4: stage the publication-recovery entry into the SAME batch that
                            // commits the events, so it becomes durable at exactly the instant they do.
                            // FAIL CLOSED on any refusal: committing a range with no recovery entry
                            // recreates the exact crash window this story exists to remove.
                            PublicationIndexAddOutcome indexOutcome =
                                await TryStagePublicationIndexEntryAsync(command.MessageId, command.CorrelationId)
                                    .ConfigureAwait(false);
                            if (indexOutcome != PublicationIndexAddOutcome.Added) {
                                _ = (activity?.SetStatus(
                                    ActivityStatusCode.Error,
                                    indexOutcome == PublicationIndexAddOutcome.AtCapacity
                                        ? "BackpressureExceeded"
                                        : "PublicationIndexEntryInvalid"));
                                return await RejectPublicationIndexRefusalAsync(
                                    command,
                                    causationId,
                                    indexOutcome,
                                    pipelineState,
                                    stateMachine,
                                    pipelineKeyPrefix,
                                    processActivity,
                                    startTicks).ConfigureAwait(false);
                            }

                            // Checkpoint EventsStored in SAME batch as events (AC #9)
                            string? rejectionEventType = domainResult.IsRejection
                                ? GetEventTypeName(domainResult.Events[0])
                                : null;
                            eventsStoredState = new PipelineState(
                                command.CorrelationId,
                                CommandStatus.EventsStored,
                                command.CommandType,
                                pipelineState.StartedAt,
                                EventCount: domainResult.Events.Count,
                                RejectionEventType: rejectionEventType,
                                MessageId: commandIdentity.MessageId,
                                CausationId: commandIdentity.CausationId,
                                StartSequence: persistResult.NewSequenceNumber - domainResult.Events.Count + 1,
                                EndSequence: persistResult.NewSequenceNumber) { StatusVersion = command.StatusVersion };
                            await stateMachine.CheckpointAsync(pipelineKeyPrefix, eventsStoredState).ConfigureAwait(false);

                            // One actor-scoped opaque token proves which complete atomic event batch
                            // committed without rereading every event after an ambiguous save.
                            string eventBatchAttemptToken = Guid.NewGuid().ToString("N");
                            await StateManager.SetStateAsync(
                                EventBatchCommitWitnessKey,
                                eventBatchAttemptToken).ConfigureAwait(false);
                            await StagePayloadProtectionCompletionsAsync(command.AggregateIdentity,
                                batchProtectionCompletions, cancellationToken).ConfigureAwait(false);

                            if (effectAdmission is not null)
                            {
                                await StageEffectReceiptAsync(
                                    effectAdmission,
                                    domainResult.IsRejection
                                        ? TrustedEffectDisposition.Rejection
                                        : TrustedEffectDisposition.Success,
                                    domainResult.ResultPayload).ConfigureAwait(false);
                            }

                            // Atomic commit: events + snapshot + EventsStored checkpoint (AC #9)
                            bool eventBatchSaveAttempted = false;
                            try {
                                await EnsureExecutionFenceAsync(executionContext, command, cancellationToken).ConfigureAwait(false);
                                foreach (PayloadProtectionCompletionContext completion in batchProtectionCompletions)
                                {
                                    await payloadProtectionService.AcquirePayloadProtectionCompletionLeaseAsync(completion,
                                        cancellationToken).ConfigureAwait(false);
                                }
                                await ValidateCompleteCommandSourceAuthorityAsync(completeSource, completeSourceAuthority, cancellationToken).ConfigureAwait(false);
                                cancellationToken.ThrowIfCancellationRequested();
                                if (runAdmission?.IsCurrent(command) == false)
                                    throw new UnauthorizedAccessException("RunTenantAdmissionDenied");
                                eventBatchSaveAttempted = true;
                                await StateManager.SaveStateAsync().ConfigureAwait(false);
                            }
                            catch (Exception ex) {
                                ConcurrencyConflictException? conflict = eventBatchSaveAttempted
                                    && IsRetryablePersistenceConflict(ex)
                                    ? new ConcurrencyConflictException(
                                        command.CorrelationId,
                                        command.AggregateId,
                                        command.TenantId,
                                        conflictSource: "StateStore",
                                        innerException: ex,
                                        messageId: command.MessageId)
                                    : null;

                                bool eventBatchCommitted = await InspectEventBatchSaveFailureAsync(
                                    command,
                                    pipelineState,
                                    eventsStoredState,
                                    eventBatchAttemptToken,
                                    persistResult.NewSequenceNumber,
                                    expectedCommittedStateRevision,
                                    conflict ?? ex,
                                    conflict is null ? CommandStatus.EventsStored.ToString() : "PersistenceConflict",
                                    cancellationToken).ConfigureAwait(false);
                                if (ex is OperationCanceledException)
                                {
                                    if (eventBatchCommitted)
                                    {
                                        await RecoverPayloadProtectionCompletionsAsync(command.AggregateIdentity).ConfigureAwait(false);
                                    }
                                    throw;
                                }

                                if (!eventBatchCommitted && conflict is null)
                                {
                                    throw;
                                }

                                if (!eventBatchCommitted
                                    && persistenceConflictRetryCount < maxPersistenceConflictRetries) {
                                    await PreparePersistenceConflictRetryAsync(
                                        command, causationId, conflict!, ++persistenceConflictRetryCount,
                                        maxPersistenceConflictRetries, cancellationToken).ConfigureAwait(false);
                                    goto RetryAfterPersistenceConflict;
                                }

                                if (!eventBatchCommitted)
                                {
                                    return await CompleteConcurrencyConflictAsync(
                                        command,
                                        causationId,
                                        conflict!,
                                        stateMachine,
                                        pipelineKeyPrefix,
                                        processActivity,
                                        startTicks,
                                        maxPersistenceConflictRetries).ConfigureAwait(false);
                                }
                            }
                        }
                        finally
                        {
                            if (sourceFence is not null)
                            {
                                await TryCompleteSharedProjectionSourceWriteAsync(
                                    sourceFence,
                                    command.AggregateIdentity,
                                    sourceIntentId!,
                                    command.CorrelationId).ConfigureAwait(false);
                            }
                        }

                        await RecoverPayloadProtectionCompletionsAsync(command.AggregateIdentity).ConfigureAwait(false);

                        if (committedReplacementReasonClass is not null)
                        {
                            Log.SnapshotReplacementCommitted(logger,
                                command.CorrelationId, command.TenantId, command.Domain,
                                command.AggregateId, persistResult.NewSequenceNumber,
                                committedReplacementReasonClass);
                        }
                        LogStageTransition(CommandStatus.EventsStored, command, causationId, startTicks);
                        await WriteAdvisoryStatusAsync(command, CommandStatus.EventsStored).ConfigureAwait(false);

                        _ = (activity?.SetStatus(ActivityStatusCode.Ok));
                    }
                    catch (ActorStateRemediationException ex) {
                        ProtectedDataDiagnosticRedactor.RecordActivityException(activity, ex, "event-persist");
                        _ = (processActivity?.SetStatus(ActivityStatusCode.Error, "ActorStateRemediationFailed"));
                        throw;
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException and not ConcurrencyConflictException
                        and not PayloadProtectionRecoveryException) {
                        ProtectedDataDiagnosticRedactor.RecordActivityException(activity, ex, "event-persist");
                        // Event persistence infrastructure failure -- dead-letter routing
                        try
                        {
                            return await HandleInfrastructureFailureAsync(
                                command, causationId, CommandStatus.EventsStored, ex,
                                stateMachine, pipelineKeyPrefix,
                                processActivity, startTicks, eventCount: domainResult.Events.Count, cancellationToken).ConfigureAwait(false);
                        }
                        catch (ActorStateRemediationException remediationException)
                        {
                            ProtectedDataDiagnosticRedactor.RecordActivityException(
                                activity,
                                remediationException,
                                "event-persist");
                            _ = (processActivity?.SetStatus(
                                ActivityStatusCode.Error,
                                "ActorStateRemediationFailed"));
                            throw;
                        }
                    }
                }

                // Story 4.1: Publish events via DAPR pub/sub with CloudEvents 1.0
                // Rejection events ARE published (D3: rejection events are normal events).
                await EnsureExecutionFenceAsync(executionContext, command, cancellationToken).ConfigureAwait(false);
                EventPublishResult publishResult = await eventPublisher
                    .PublishEventsAsync(
                        command.AggregateIdentity,
                        persistResult.PersistedEnvelopes,
                        command.CorrelationId,
                        triggerProjectionUpdate: false)
                    .ConfigureAwait(false);

                if (publishResult.Success) {
                    // Checkpoint EventsPublished
                    var eventsPublishedState = new PipelineState(
                        command.CorrelationId,
                        CommandStatus.EventsPublished,
                        command.CommandType,
                        pipelineState.StartedAt,
                        EventCount: domainResult.Events.Count,
                        RejectionEventType: domainResult.IsRejection ? GetEventTypeName(domainResult.Events[0]) : null,
                        MessageId: commandIdentity.MessageId,
                        CausationId: commandIdentity.CausationId,
                        StartSequence: persistResult.NewSequenceNumber - domainResult.Events.Count + 1,
                        EndSequence: persistResult.NewSequenceNumber) { StatusVersion = command.StatusVersion };
                    LogStageTransition(CommandStatus.EventsPublished, command, causationId, startTicks);
                    await WriteAdvisoryStatusAsync(command, CommandStatus.EventsPublished).ConfigureAwait(false);

                    // Terminal state: Completed (or Rejected advisory)
                    bool accepted = !domainResult.IsRejection;
                    string? rejectionType = domainResult.IsRejection
                        ? GetEventTypeName(domainResult.Events[0])
                        : null;
                    string? errorMessage = rejectionType is not null
                        ? $"Domain rejection: {rejectionType}"
                        : null;

                    await EnsureExecutionFenceAsync(executionContext, command, cancellationToken).ConfigureAwait(false);
                    return await CompleteTerminalAsync(
                        command, causationId, idempotencyChecker, stateMachine, pipelineKeyPrefix,
                        accepted, domainResult.Events.Count, errorMessage,
                        eventsStoredState
                            ?? throw new InvalidOperationException("EventsStored checkpoint was not established."),
                        eventsPublishedState,
                        processActivity, startTicks,
                        rejectionEventType: rejectionType,
                        resultPayload: domainResult.ResultPayload,
                        rangeProofVerified: true).ConfigureAwait(false);
                }
                else {
                    // Publication failed: transition to PublishFailed terminal state
                    string? rejectionEventType = domainResult.IsRejection
                        ? GetEventTypeName(domainResult.Events[0])
                        : null;

                    var publishFailedState = new PipelineState(
                        command.CorrelationId,
                        CommandStatus.PublishFailed,
                        command.CommandType,
                        pipelineState.StartedAt,
                        EventCount: domainResult.Events.Count,
                        RejectionEventType: rejectionEventType,
                        MessageId: commandIdentity.MessageId,
                        CausationId: commandIdentity.CausationId,
                        StartSequence: persistResult.NewSequenceNumber - domainResult.Events.Count + 1,
                        EndSequence: persistResult.NewSequenceNumber) { StatusVersion = command.StatusVersion };
                    await stateMachine.CheckpointAsync(pipelineKeyPrefix, publishFailedState).ConfigureAwait(false);

                    // Cleanup pipeline and commit atomically
                    await stateMachine.CleanupPipelineAsync(pipelineKeyPrefix, command.CorrelationId)
                        .ConfigureAwait(false);

                    CommandProcessingResult failResult = CreatePublishFailedResult(
                        command.CorrelationId,
                        domainResult.Events.Count,
                        publishResult.FailureReason,
                        rejectionEventType) with { StatusVersion = command.StatusVersion };

                    await RecordIdempotencyAsync(
                        idempotencyChecker,
                        commandIdentity,
                        failResult,
                        IdempotencyRecordDisposition.Recoverable).ConfigureAwait(false);

                    // Story 4.2: Store drain record for recovery (committed in same atomic batch)
                    long startSequence = persistResult.NewSequenceNumber - domainResult.Events.Count + 1;
                    var unpublishedRecord = new UnpublishedEventsRecord(
                        command.CorrelationId,
                        startSequence,
                        persistResult.NewSequenceNumber,
                        domainResult.Events.Count,
                        command.CommandType,
                        domainResult.IsRejection,
                        IdempotencyTimeProvider.GetUtcNow(),
                        RetryCount: 0,
                        LastFailureReason: publishResult.FailureReason,
                        MessageId: command.MessageId,
                        CausationId: commandIdentity.CausationId)
                    {
                        RejectionEventType = rejectionEventType,
                        StatusVersion = command.StatusVersion,
                    };
                    PipelineState originalRecoveryPipeline = eventsStoredState
                        ?? throw new InvalidOperationException("EventsStored checkpoint was not established.");
                    UnpublishedPublicationIndex originalPublicationIndex = await ReadPublicationIndexAsync()
                        .ConfigureAwait(false);
                    int originalPendingCount = await ReadPendingCommandCountAsync().ConfigureAwait(false);
                    bool recoveryEntryTracked = await StoreDrainRecordAndRegisterReminderAsync(
                        command.MessageId,
                        unpublishedRecord).ConfigureAwait(false);
                    UnpublishedPublicationIndex expectedPublicationIndex = await ReadPublicationIndexAsync()
                        .ConfigureAwait(false);

                    try {
                        await StateManager.SaveStateAsync().ConfigureAwait(false);
                        drainRecordCreated = true;
                    }
                    catch (Exception ex) {
                        (bool recoveryBatchCommitted, bool recoveryOwnerCommitted) =
                            await InspectPublicationRecoverySaveFailureAsync(
                                command,
                                unpublishedRecord,
                                failResult,
                                idempotencyChecker,
                                pipelineKeyPrefix,
                                ex,
                                originalRecoveryPipeline,
                                originalPublicationIndex,
                                originalPendingCount,
                                expectedPublicationIndex).ConfigureAwait(false);
                        drainRecordCreated = recoveryOwnerCommitted;
                        if (ex is OperationCanceledException)
                        {
                            throw;
                        }

                        if (!recoveryBatchCommitted)
                        {
                            if (IsRetryablePersistenceConflict(ex))
                            {
                                throw new ConcurrencyConflictException(
                                    command.CorrelationId,
                                    command.AggregateId,
                                    command.TenantId,
                                    conflictSource: "StateStore",
                                    innerException: ex,
                                    messageId: command.MessageId);
                            }

                            throw;
                        }
                    }

                    // Story 4.2: Register drain reminder AFTER successful commit
                    // Story 4.4: and stamp the record so the next activation does not reset its
                    // schedule or spend a re-arm slot re-registering a reminder that is already live.
                    bool drainReminderArmed = await ArmDrainReminderAsync(
                        command.MessageId,
                        unpublishedRecord).ConfigureAwait(false);

                    LogStageTransition(CommandStatus.PublishFailed, command, causationId, startTicks);

                    // Story 4.4 (AC3): the poll endpoint must say whether an automatic retry is
                    // actually coming. Leaving Retryable null here would report "legacy record" to a
                    // client polling immediately after a drain was armed. A tracked recovery entry
                    // is equally sufficient: when registration failed, activation re-arms from it,
                    // so reporting false would tell the client to abandon a command the platform is
                    // still going to publish.
                    await WriteAdvisoryStatusAsync(
                        command,
                        CommandStatus.PublishFailed,
                        publishResult.FailureReason,
                        domainResult.Events.Count,
                        rejectionEventType,
                        retryable: drainReminderArmed || recoveryEntryTracked,
                        recoveryReasonCode: DrainReasonCodes.PublishFailed,
                        drainAttemptCount: 0).ConfigureAwait(false);

                    _ = (processActivity?.SetTag("eventstore.publish_failed", true));
                    _ = (processActivity?.SetTag("eventstore.drain_scheduled", true));
                    _ = (processActivity?.SetStatus(
                        failResult.Accepted ? ActivityStatusCode.Ok : ActivityStatusCode.Error,
                        failResult.Accepted ? null : "PublishFailed"));
                    return failResult;
                }

            } // end try (pending command tracking)
            finally {
                // Story 4.3: Decrement counter if incremented and no drain record created.
                // Covers: success, domain rejection, tenant rejection, dead-letter, unhandled exceptions.
                // Skips: backpressure reject (not incremented), idempotent (not incremented),
                //        resume (not incremented), PublishFailed (drain pending).
                if (pendingCommandTracked && !drainRecordCreated) {
                    await FinalizePendingCommandAsync(command, processActivity).ConfigureAwait(false);
                }
            }
            }
            catch (ActorStateRemediationException exception)
            {
                ProtectedDataDiagnosticRedactor.RecordActivityException(
                    processActivity,
                    exception,
                    "pipeline");
                _ = (processActivity?.SetStatus(
                    ActivityStatusCode.Error,
                    "ActorStateRemediationFailed"));
                throw;
            }
        }
    }

    /// <inheritdoc/>
    public async Task<EventEnvelope[]> GetEventsAsync(long fromSequence) {
        fromSequence = Math.Max(0, fromSequence);
        if (IsGovernedStream())
            return await ReadGovernedEventsAsync(fromSequence, null, int.MaxValue).ConfigureAwait(false);
        await EnsureStateCacheBarrierAsync(correlationId: null, activity: null).ConfigureAwait(false);

        AggregateIdentity identity = GetAggregateIdentityFromActorId();

        ConditionalValue<AggregateMetadata> metadataResult;
        try {
            metadataResult = await StateManager
                .TryGetStateAsync<AggregateMetadata>(identity.MetadataKey)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (IsDeserializationFailure(ex)) {
            throw new EventDeserializationException(-1, identity.ActorId, ex);
        }

        if (!metadataResult.HasValue) {
            return [];
        }

        long currentSequence = metadataResult.Value.CurrentSequence;
        if (currentSequence < 0 || metadataResult.Value.StateRevision < 0) {
            throw new InvalidOperationException(
                $"Invalid aggregate metadata: CurrentSequence={currentSequence}, StateRevision={metadataResult.Value.StateRevision} for {identity.ActorId}");
        }

        if (currentSequence <= fromSequence) {
            return [];
        }

        long requestedCount = checked(currentSequence - fromSequence);
        var arrayBudget = new LegacyEventArrayBudget(requestedCount);
        int eventCount = checked((int)requestedCount);
        long startSequence = checked(fromSequence + 1);
        string keyPrefix = identity.EventStreamKeyPrefix;

        var events = new List<EventEnvelope>(eventCount);

        for (int offset = 0; offset < eventCount; offset++) {
            long seq = startSequence + offset;
            ConditionalValue<EventEnvelope> eventResult;
            try {
                eventResult = await StateManager
                    .TryGetStateAsync<EventEnvelope>($"{keyPrefix}{seq}")
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException) {
                throw new EventDeserializationException(seq, identity.ActorId, ex);
            }

            if (!eventResult.HasValue) {
                throw new MissingEventException(seq, identity.TenantId, identity.Domain, identity.AggregateId);
            }

            LegacyEventReadGuard.RequireUnversioned(eventResult.Value);
            arrayBudget.Add(eventResult.Value);
            events.Add(eventResult.Value);
        }

        return [.. events];
    }

    /// <inheritdoc/>
    public async Task<EventEnvelope[]> ReadEventsRangeAsync(long fromSequence, long? toSequence, int maxCount) {
        // P3: explicit negative guard mirrors the fake's contract; the prior `Math.Max(0, ...)`
        // silently coerced negatives, hiding caller bugs.
        ArgumentOutOfRangeException.ThrowIfNegative(fromSequence);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCount);
        if (IsGovernedStream())
            return await ReadGovernedEventsAsync(fromSequence, toSequence, maxCount).ConfigureAwait(false);
        if (toSequence.HasValue && toSequence.Value <= fromSequence) {
            return [];
        }

        await EnsureStateCacheBarrierAsync(correlationId: null, activity: null).ConfigureAwait(false);

        AggregateIdentity identity = GetAggregateIdentityFromActorId();

        // P4: read metadata BEFORE the overflow guard so the empty-stream contract
        // (return []) is honored even when fromSequence is at extreme boundary values.
        ConditionalValue<AggregateMetadata> metadataResult;
        try {
            metadataResult = await StateManager
                .TryGetStateAsync<AggregateMetadata>(identity.MetadataKey)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (IsDeserializationFailure(ex)) {
            // P2: narrow filter — only deserialization-related exceptions are reclassified
            // as EventDeserializationException with the -1 sentinel. Programmer errors
            // (NRE/OOM/InvalidOperation/KeyNotFound) propagate as 500 InternalError.
            throw new EventDeserializationException(-1, identity.ActorId, ex);
        }

        if (!metadataResult.HasValue) {
            return [];
        }

        long currentSequence = metadataResult.Value.CurrentSequence;
        if (currentSequence < 0 || metadataResult.Value.StateRevision < 0) {
            throw new InvalidOperationException(
                $"Invalid aggregate metadata: CurrentSequence={currentSequence}, StateRevision={metadataResult.Value.StateRevision} for {identity.ActorId}");
        }

        if (currentSequence <= fromSequence) {
            return [];
        }

        // Caller passing toSequence == long.MaxValue against an empty stream should still receive
        // the empty-page contract; validate the upper bound only once events may be read.
        if (toSequence is long ts && ts > int.MaxValue) {
            throw new ArgumentOutOfRangeException(nameof(toSequence), "toSequence must be <= int.MaxValue.");
        }

        // P19-7P (pass-7 MEDIUM): only refuse when `fromSequence` itself is at the int boundary
        // (no room to compute `fromSequence + 1`). The prior guard `fromSequence > int.MaxValue -
        // maxCount` was overly conservative — for `fromSequence = int.MaxValue - 100, maxCount =
        // 200, currentSequence = int.MaxValue - 50` we have 50 events to read, but the old guard
        // refused. The available-count clamp below already bounds the actual read to whatever the
        // stream contains.
        if (fromSequence >= int.MaxValue) {
            throw new ArgumentOutOfRangeException(nameof(fromSequence), "Requested event range exceeds the supported sequence boundary.");
        }

        long upperBound = Math.Min(toSequence ?? currentSequence, currentSequence);
        long availableCount = upperBound - fromSequence;
        // Clamp count to the int range explicitly — `Math.Min(availableCount, maxCount)` can still
        // exceed int when callers pass very large maxCount near boundary fromSequence values.
        long boundedAvailable = Math.Min(availableCount, int.MaxValue - fromSequence);
        int count = checked((int)Math.Min(boundedAvailable, maxCount));
        int startSequence = checked((int)(fromSequence + 1));
        return await ReadEventsRangeAsync(identity, startSequence, count).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<long> GetCurrentSequenceAsync() {
        AggregateStreamMetadata metadata = await GetStreamMetadataAsync().ConfigureAwait(false);
        return metadata.Exists ? metadata.CurrentSequence : 0;
    }

    /// <inheritdoc/>
    public async Task<long?> GetRetainedFloorAsync()
    {
        if (IsGovernedStream())
            return (await GovernedOwner.ReadTailAsync(GetAggregateIdentityFromActorId()).ConfigureAwait(false)) is { Erased: false } ? 1 : null;
        await EnsureStateCacheBarrierAsync(correlationId: null, activity: null).ConfigureAwait(false);
        AggregateIdentity identity = GetAggregateIdentityFromActorId();
        ConditionalValue<AggregateMetadata> stored = await StateManager
            .TryGetStateAsync<AggregateMetadata>(identity.MetadataKey).ConfigureAwait(false);
        if (stored.HasValue && stored.Value.StateRevision < 0)
        {
            throw new InvalidOperationException("Aggregate retained source floor is corrupt.");
        }

        if (!stored.HasValue || stored.Value.CurrentSequence < 1)
        {
            return null;
        }

        long floor = stored.Value.RetainedFloor;
        if (floor < 1 || floor > stored.Value.CurrentSequence)
        {
            throw new InvalidOperationException("Aggregate retained source floor is corrupt.");
        }

        return floor;
    }

    /// <inheritdoc/>
    public async Task FenceTrustedEffectsAsync(TrustedEffectAggregateErasure request)
    {
        RefuseGovernedStreamWriter();
        ArgumentNullException.ThrowIfNull(request);
        AggregateIdentity identity = GetAggregateIdentityFromActorId();
        try
        {
            if (request.Purpose != TrustedEffectAggregateErasure.DeletionFencePurpose
                || !string.Equals(request.Tenant, identity.TenantId, StringComparison.Ordinal)
                || !string.Equals(request.Domain, identity.Domain, StringComparison.Ordinal)
                || !string.Equals(request.Aggregate, identity.AggregateId, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Trusted effect deletion fence partition is invalid.");
            }

            ITrustedEffectErasureAuthority authority = trustedEffectErasureAuthority
                ?? throw new InvalidOperationException("Trusted effect deletion fence authority is unavailable.");
            await authority.ValidateAsync(request).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await AuditLifecycleCapabilityDenialAsync("deletion-fence", identity).ConfigureAwait(false);
            throw;
        }

        await StateManager.ClearCacheAsync().ConfigureAwait(false);
        ConditionalValue<TrustedEffectDeletionFence> existing = await StateManager
            .TryGetStateAsync<TrustedEffectDeletionFence>(TrustedEffectDeletionFence.StateName)
            .ConfigureAwait(false);
        if (existing.HasValue
            && string.Equals(existing.Value.Tenant, request.Tenant, StringComparison.Ordinal)
            && existing.Value.DeletionApprovedAt == request.DeletionApprovedAt
            && string.Equals(existing.Value.InventoryDigest, request.InventoryDigest, StringComparison.Ordinal))
        {
            return;
        }

        // A validated lifecycle capability supersedes an earlier fence. A retried deletion entry
        // may carry a new approval time or an inventory that grew after a partial fence failure.
        ITrustedEffectAuditSink audit = trustedEffectAuditSink
            ?? throw new InvalidOperationException("Trusted effect deletion fence audit is unavailable.");
        await audit.AppendAsync(new TrustedEffectAuditRecord(
            "deletion-fence", request.Tenant, null, null, null, existing.HasValue ? "replaced" : "started"))
            .ConfigureAwait(false);
        await StateManager.SetStateAsync(TrustedEffectDeletionFence.StateName,
            new TrustedEffectDeletionFence(request.Tenant, request.DeletionApprovedAt, request.InventoryDigest))
            .ConfigureAwait(false);
        await StateManager.SaveStateAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task EraseTrustedEffectEvidenceAsync(TrustedEffectAggregateErasure request)
    {
        RefuseGovernedStreamWriter();
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.EffectIds);
        AggregateIdentity identity = GetAggregateIdentityFromActorId();
        try
        {
            if (request.Purpose != TrustedEffectAggregateErasure.ErasurePurpose
                || !string.Equals(request.Tenant, identity.TenantId, StringComparison.Ordinal)
                || !string.Equals(request.Domain, identity.Domain, StringComparison.Ordinal)
                || !string.Equals(request.Aggregate, identity.AggregateId, StringComparison.Ordinal)
                || request.EffectIds.Any(string.IsNullOrWhiteSpace)
                || request.EffectIds.Distinct(StringComparer.Ordinal).Count() != request.EffectIds.Length)
            {
                throw new InvalidOperationException("Trusted effect erasure partition or inventory is invalid.");
            }

            ITrustedEffectErasureAuthority authority = trustedEffectErasureAuthority
                ?? throw new InvalidOperationException("Trusted effect erasure authority is unavailable.");
            await authority.ValidateAsync(request).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await AuditLifecycleCapabilityDenialAsync("offboarding-erasure", identity).ConfigureAwait(false);
            throw;
        }

        await StateManager.ClearCacheAsync().ConfigureAwait(false);
        _stateCacheUnsafe = false;
        ConditionalValue<TrustedEffectErasureProgress> savedProgress = await StateManager
            .TryGetStateAsync<TrustedEffectErasureProgress>(TrustedEffectErasureProgress.StateName)
            .ConfigureAwait(false);
        if (savedProgress.HasValue
            && string.Equals(savedProgress.Value.CapabilityNonce, request.Nonce, StringComparison.Ordinal))
        {
            await AuditLifecycleCapabilityDenialAsync("offboarding-erasure", identity).ConfigureAwait(false);
            throw new InvalidOperationException("Trusted effect erasure capability has already been consumed.");
        }

        if (savedProgress.HasValue && savedProgress.Value.Completed)
        {
            string completedOperation = SourceErasureOperation(identity);
            string[] completedRoutes = savedProgress.Value.SourceProjectionRoutes ?? SourceErasureRoutes(identity);
            await AcquireSourceErasureFencesAsync(identity, completedOperation, completedRoutes).ConfigureAwait(false);
            await ReleaseSourceErasureFencesAsync(identity, completedOperation, completedRoutes).ConfigureAwait(false);
            return;
        }

        ISharedProjectionSourceWriteFence? erasureFence = null;
        string? erasureIntentId = null;
        if (serviceProvider?.GetService<IOptions<SharedProjectionSourceCaptureOptions>>()?.Value
            .RequiresRegistration(identity.Domain) == true)
        {
            erasureFence = serviceProvider.GetRequiredService<ISharedProjectionSourceWriteFence>();
            erasureIntentId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                identity.ActorId + ":erase:" + request.Nonce)));
            await erasureFence.BeginWriteAsync(identity, erasureIntentId, isErasure: true).ConfigureAwait(false);
        }

        try
        {
            ConditionalValue<TrustedEffectEvidenceIndex> savedIndex = await StateManager
                .TryGetStateAsync<TrustedEffectEvidenceIndex>(TrustedEffectEvidenceIndex.StateName)
                .ConfigureAwait(false);
            TrustedEffectEvidenceIndex index = savedIndex.HasValue
                ? savedIndex.Value : new TrustedEffectEvidenceIndex([], []);
            string[] expectedReceiptKeys = request.EffectIds.Select(static effectId => "effect_receipt_" + effectId).ToArray();
            if (index.ReceiptKeys.Except(expectedReceiptKeys, StringComparer.Ordinal).Any()
                || index.CollisionKeys.Any(key => !request.EffectIds.Any(effectId =>
                    key.StartsWith("effect_collision_" + effectId + "_", StringComparison.Ordinal))))
            {
                throw new InvalidOperationException("Trusted effect erasure inventory is incomplete.");
            }

            foreach (string receiptKey in expectedReceiptKeys.Except(index.ReceiptKeys, StringComparer.Ordinal))
            {
                if (await StateManager.ContainsStateAsync(receiptKey).ConfigureAwait(false))
                {
                    throw new InvalidOperationException("Trusted effect receipt is missing from its durable index.");
                }
            }

            ConditionalValue<UnpublishedPublicationIndex> publication = await StateManager
                .TryGetStateAsync<UnpublishedPublicationIndex>(UnpublishedPublicationIndex.StateKey)
                .ConfigureAwait(false);
            ConditionalValue<int> pending = await StateManager.TryGetStateAsync<int>(PendingCommandCountKey)
                .ConfigureAwait(false);
            if ((publication.HasValue && publication.Value.Entries.Count != 0)
                || (pending.HasValue && pending.Value != 0))
            {
                throw new InvalidOperationException("Aggregate publication or command work remains pending.");
            }

            string sourceErasureOperation = SourceErasureOperation(identity);
            ConditionalValue<AggregateMetadata> sourceMetadata = await StateManager
                .TryGetStateAsync<AggregateMetadata>(identity.MetadataKey).ConfigureAwait(false);
            if (sourceMetadata.HasValue
                && (sourceMetadata.Value.CurrentSequence < 0 || sourceMetadata.Value.StateRevision is < 0 or long.MaxValue))
            {
                throw new InvalidOperationException("Aggregate stream metadata is corrupt.");
            }

            TrustedEffectErasureProgress progress = savedProgress.HasValue
                ? savedProgress.Value with { CapabilityNonce = request.Nonce }
                : new TrustedEffectErasureProgress(0, 1, Completed: false, request.Nonce);
            bool erasurePending = sourceMetadata.HasValue && sourceMetadata.Value.SourceErasurePending;
            if (!erasurePending || !savedProgress.HasValue)
            {
                // Preparing progress does not freeze the head. If that first save committed but
                // setting SourceErasurePending conflicted, bind the resumed cursor to the newer
                // head before attempting the pending mark against the same metadata revision.
                long lastSequence = sourceMetadata.HasValue ? sourceMetadata.Value.CurrentSequence : 0;
                if (lastSequence < progress.LastSequence)
                {
                    throw new InvalidOperationException("Aggregate stream metadata is corrupt.");
                }

                long lastGlobalPosition = progress.LastGlobalPosition;
                if (lastSequence > 0 && erasureFence is not null
                    && (lastSequence != progress.LastSequence || lastGlobalPosition <= 0))
                {
                    ConditionalValue<EventEnvelope> lastEvent = await StateManager
                        .TryGetStateAsync<EventEnvelope>(identity.EventStreamKeyPrefix + lastSequence)
                        .ConfigureAwait(false);
                    if (!lastEvent.HasValue || lastEvent.Value.Identity != identity
                        || lastEvent.Value.SequenceNumber != lastSequence || lastEvent.Value.GlobalPosition <= 0)
                    {
                        throw new InvalidOperationException("Aggregate erasure has no authoritative final event position.");
                    }

                    lastGlobalPosition = lastEvent.Value.GlobalPosition;
                }

                progress = progress with { LastSequence = lastSequence, LastGlobalPosition = lastGlobalPosition };
            }
            else if (progress.LastSequence != sourceMetadata.Value.CurrentSequence)
            {
                throw new InvalidOperationException("Aggregate erasure progress disagrees with the frozen stream head.");
            }

            string[] sourceErasureRoutes = progress.SourceProjectionRoutes ?? SourceErasureRoutes(identity);
            progress = progress with { SourceProjectionRoutes = sourceErasureRoutes };
            if (!savedProgress.HasValue || sourceErasureRoutes.Length > 0)
            {
                // Persist the initial erasure progress and exact route inventory before the first
                // cross-actor lease or SourceErasurePending update so effect_erasure_progress is
                // durable before :metadata transitions to SourceErasurePending = true regardless of
                // ActorStateManager key enumeration order.
                await StateManager.SetStateAsync(TrustedEffectErasureProgress.StateName, progress)
                    .ConfigureAwait(false);
                await SaveErasureStateAsync().ConfigureAwait(false);
            }

            await AcquireSourceErasureFencesAsync(identity, sourceErasureOperation, sourceErasureRoutes).ConfigureAwait(false);
            await StateManager.SetStateAsync(TrustedEffectErasureProgress.StateName, progress).ConfigureAwait(false);
            AggregateMetadata? currentMetadata = sourceMetadata.HasValue ? sourceMetadata.Value : null;
            if (currentMetadata is not null)
            {
                currentMetadata = currentMetadata with
                {
                    SourceErasurePending = true,
                    StateRevision = checked(currentMetadata.StateRevision + 1),
                };
                await StateManager.SetStateAsync(identity.MetadataKey, currentMetadata).ConfigureAwait(false);
            }

            await SaveErasureStateAsync().ConfigureAwait(false);

            while (progress.NextSequence <= progress.LastSequence)
            {
                long upper = Math.Min(progress.LastSequence, progress.NextSequence + 63);
                for (long sequence = progress.NextSequence; sequence <= upper; sequence++)
                {
                    _ = await StateManager.TryRemoveStateAsync(identity.EventStreamKeyPrefix + sequence)
                        .ConfigureAwait(false);
                }

                if (currentMetadata is not null)
                {
                    currentMetadata = currentMetadata with
                    {
                        StateRevision = checked(currentMetadata.StateRevision + 1),
                    };
                    await StateManager.SetStateAsync(identity.MetadataKey, currentMetadata).ConfigureAwait(false);
                }

                progress = progress with { NextSequence = upper + 1 };
                await StateManager.SetStateAsync(TrustedEffectErasureProgress.StateName, progress)
                    .ConfigureAwait(false);
                await SaveErasureStateAsync().ConfigureAwait(false);
            }

            foreach (string key in index.ReceiptKeys.Concat(index.CollisionKeys))
            {
                _ = await StateManager.TryRemoveStateAsync(key).ConfigureAwait(false);
            }

            foreach (string effectId in request.EffectIds)
            {
                _ = await StateManager.TryRemoveStateAsync(IdempotencyChecker.GetRecordKey("wrk-" + effectId))
                    .ConfigureAwait(false);
            }

            _ = await StateManager.TryRemoveStateAsync(TrustedEffectEvidenceIndex.StateName).ConfigureAwait(false);
            _ = await StateManager.TryRemoveStateAsync(TrustedEffectDeletionFence.StateName).ConfigureAwait(false);
            _ = await StateManager.TryRemoveStateAsync(identity.MetadataKey).ConfigureAwait(false);
            _ = await StateManager.TryRemoveStateAsync(identity.SnapshotKey).ConfigureAwait(false);
            _ = await StateManager.TryRemoveStateAsync(UnpublishedPublicationIndex.StateKey).ConfigureAwait(false);
            _ = await StateManager.TryRemoveStateAsync(PendingCommandCountKey).ConfigureAwait(false);
            _ = await StateManager.TryRemoveStateAsync(EventBatchCommitWitnessKey).ConfigureAwait(false);
            await StateManager.SetStateAsync(TrustedEffectErasureProgress.StateName,
                progress with { Completed = true }).ConfigureAwait(false);
            await SaveErasureStateAsync().ConfigureAwait(false);
            if (await StateManager.ContainsStateAsync(identity.MetadataKey).ConfigureAwait(false)
                || await StateManager.ContainsStateAsync(TrustedEffectEvidenceIndex.StateName).ConfigureAwait(false)
                || await StateManager.ContainsStateAsync(TrustedEffectDeletionFence.StateName).ConfigureAwait(false))
            {
                throw new InvalidOperationException("Trusted effect erasure did not persist.");
            }

            foreach (string key in expectedReceiptKeys.Concat(index.CollisionKeys))
            {
                if (await StateManager.ContainsStateAsync(key).ConfigureAwait(false))
                {
                    throw new InvalidOperationException("Trusted effect erasure left receipt or collision evidence.");
                }
            }

            await ReleaseSourceErasureFencesAsync(identity, sourceErasureOperation, sourceErasureRoutes).ConfigureAwait(false);
        }
        finally
        {
            if (erasureFence is not null)
            {
                await TryCompleteSharedProjectionSourceWriteAsync(
                    erasureFence,
                    identity,
                    erasureIntentId!,
                    erasureIntentId!).ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc/>
    public async Task<AggregateStreamMetadata> GetStreamMetadataAsync() {
        if (IsGovernedStream())
        {
            var tail = await GovernedOwner.ReadTailAsync(GetAggregateIdentityFromActorId()).ConfigureAwait(false);
            return new(tail is { Erased: false }, tail?.EventCount ?? 0, tail?.Erased ?? false);
        }
        await EnsureStateCacheBarrierAsync(correlationId: null, activity: null).ConfigureAwait(false);
        AggregateIdentity identity = GetAggregateIdentityFromActorId();
        ConditionalValue<AggregateMetadata> metadataResult;
        try {
            metadataResult = await StateManager
                .TryGetStateAsync<AggregateMetadata>(identity.MetadataKey)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (IsDeserializationFailure(ex)) {
            // P2: narrow filter — see ReadEventsRangeAsync for rationale.
            throw new EventDeserializationException(-1, identity.ActorId, ex);
        }

        if (!metadataResult.HasValue) {
            ConditionalValue<TrustedEffectErasureProgress> erasure = await StateManager
                .TryGetStateAsync<TrustedEffectErasureProgress>(TrustedEffectErasureProgress.StateName)
                .ConfigureAwait(false);
            return new AggregateStreamMetadata(Exists: false, CurrentSequence: 0,
                Erased: erasure.HasValue && erasure.Value.Completed,
                ErasedPosition: erasure.HasValue && erasure.Value.Completed
                    ? erasure.Value.LastGlobalPosition : 0);
        }

        long currentSequence = metadataResult.Value.CurrentSequence;
        // P4-8P (pass-8): relax from `<= 0` to `< 0`. Per P-DEC3-7P (pass-7), an Exists=true row
        // with CurrentSequence==0 is a valid "touched but empty" stream (ReadEventsRangeAsync's
        // empty-stream short-circuit returns []). The previous `<= 0` check threw on this state,
        // breaking the controller's StreamMetadataAsync → ReadEventsRangeAsync flow for touched
        // empty streams. Only a negative CurrentSequence remains a corruption indicator.
        if (currentSequence < 0 || metadataResult.Value.StateRevision < 0) {
            throw new InvalidOperationException(
                $"Invalid aggregate metadata: CurrentSequence={currentSequence}, StateRevision={metadataResult.Value.StateRevision} for {identity.ActorId}");
        }

        return new AggregateStreamMetadata(Exists: true, CurrentSequence: currentSequence);
    }

    /// <inheritdoc/>
    public async Task<ManualSnapshotResult> CreateManualSnapshotAsync(string? correlationId) {
        RefuseGovernedStreamWriter();
        AggregateIdentity identity = GetAggregateIdentityFromActorId();
        long currentSequence = 0;
        SnapshotRecord? attemptedSnapshot = null;
        AggregateMetadata? attemptedMetadata = null;
        FoldedSnapshotCaptureLimits? attemptedLimits = null;
        bool snapshotSaveAttempted = false;
        List<PayloadProtectionCompletionContext> snapshotProtectionCompletions = [];

        try {
            await EnsureStateCacheBarrierAsync(correlationId, activity: null).ConfigureAwait(false);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30), IdempotencyTimeProvider);
            CancellationToken cancellationToken = timeout.Token;

            // Manual completion must inspect persisted state, including the AlreadyCurrent path.
            await StateManager.ClearCacheAsync(cancellationToken).ConfigureAwait(false);
            await RecoverPayloadProtectionCompletionsAsync(identity).ConfigureAwait(false);
            ConditionalValue<AggregateMetadata> durableMetadata = await StateManager
                .TryGetStateAsync<AggregateMetadata>(identity.MetadataKey, cancellationToken).ConfigureAwait(false);
            if (!durableMetadata.HasValue) {
                return new ManualSnapshotResult(
                    ManualSnapshotOutcome.NotFound,
                    0,
                    identity.SnapshotKey,
                    "NotFound",
                    "Aggregate stream was not found.");
            }
            if (durableMetadata.Value.CurrentSequence <= 0
                || durableMetadata.Value.StateRevision is < 0 or long.MaxValue)
            {
                return new ManualSnapshotResult(ManualSnapshotOutcome.InfrastructureFailure,
                    0, identity.SnapshotKey, "SnapshotStreamUnavailable",
                    "Aggregate stream metadata is invalid.");
            }
            if (durableMetadata.Value.SourceErasurePending)
            {
                return new ManualSnapshotResult(
                    ManualSnapshotOutcome.InfrastructureFailure,
                    durableMetadata.Value.CurrentSequence,
                    identity.SnapshotKey,
                    "SnapshotStreamUnavailable",
                    "Aggregate erasure is in progress.");
            }
            currentSequence = durableMetadata.Value.CurrentSequence;
            var metadata = new AggregateStreamMetadata(true, currentSequence);

            long retainedFloor = durableMetadata.Value.RetainedFloor;
            if (retainedFloor < 1
                || (retainedFloor > currentSequence && retainedFloor - currentSequence > 1))
            {
                return new ManualSnapshotResult(ManualSnapshotOutcome.InfrastructureFailure,
                    currentSequence, identity.SnapshotKey, "SnapshotStreamUnavailable",
                    "Aggregate stream metadata is invalid.");
            }

            SnapshotLoadResult snapshotInspection = await snapshotManager
                .InspectSnapshotForManualOverwriteAsync(identity, StateManager, correlationId, cancellationToken)
                .ConfigureAwait(false);

            if (snapshotInspection.Outcome == SnapshotLoadOutcome.InfrastructureFailure)
            {
                string reasonClass = snapshotInspection.ReasonCode == "SnapshotUnprotectUnavailable"
                    ? "SnapshotUnprotectUnavailable" : "SnapshotReadUnavailable";
                return new ManualSnapshotResult(ManualSnapshotOutcome.InfrastructureFailure,
                    metadata.CurrentSequence, identity.SnapshotKey,
                    reasonClass,
                    "Existing snapshot could not be inspected.");
            }
            if ((snapshotInspection.Outcome is SnapshotLoadOutcome.UnreadableProtected
                or SnapshotLoadOutcome.ProviderOpaque
                or SnapshotLoadOutcome.Corrupt)
                && snapshotInspection.ReasonCode != "SnapshotStateShapeCollision") {
                string reasonClass = snapshotInspection.ReasonCode switch
                {
                    "SnapshotUnreadableProtected" or "SnapshotProtectionOpaque" or
                    "SnapshotEnvelopeVersionUnknown" or "SnapshotRecordUnavailable" or
                    "AddressMismatch" or "SnapshotStateInvalid" or
                    "SnapshotSequenceInvalid" or "CorruptSnapshot" => snapshotInspection.ReasonCode,
                    _ => snapshotInspection.Outcome.ToString(),
                };
                return new ManualSnapshotResult(
                    snapshotInspection.ReasonCode is "SnapshotStateInvalid" or "SnapshotSequenceInvalid"
                        ? ManualSnapshotOutcome.InfrastructureFailure : ManualSnapshotOutcome.UnreadableProtected,
                    metadata.CurrentSequence,
                    identity.SnapshotKey,
                    reasonClass,
                    $"Existing snapshot cannot be safely read: {reasonClass}.");
            }

            if ((snapshotInspection.Snapshot?.SequenceNumber ?? snapshotInspection.CoveredSequence) is long coveredSequence
                && coveredSequence > metadata.CurrentSequence)
            {
                return new ManualSnapshotResult(ManualSnapshotOutcome.InfrastructureFailure,
                    metadata.CurrentSequence, identity.SnapshotKey, "SnapshotSequenceInvalid",
                    "Existing snapshot sequence exceeds the stream head.");
            }
            if (snapshotInspection.Snapshot is { } currentSnapshot
                && currentSnapshot.SequenceNumber == metadata.CurrentSequence
                && currentSnapshot.State is JsonElement currentSnapshotState
                && SnapshotEnvelopeInspector.IsFoldedObject(currentSnapshotState)) {
                return new ManualSnapshotResult(
                    ManualSnapshotOutcome.AlreadyCurrent,
                    metadata.CurrentSequence,
                    identity.SnapshotKey,
                    null,
                    null);
            }

            ConditionalValue<EventEnvelope> firstEvent = await StateManager.TryGetStateAsync<EventEnvelope>(
                $"{identity.EventStreamKeyPrefix}1", cancellationToken).ConfigureAwait(false);
            if (!firstEvent.HasValue)
            {
                return new ManualSnapshotResult(ManualSnapshotOutcome.InfrastructureFailure,
                    metadata.CurrentSequence, identity.SnapshotKey, "ReplayRestartRequired",
                    "The authoritative event prefix is unavailable.");
            }
            FoldedSnapshotQualificationRegistry? qualificationRegistry =
                serviceProvider?.GetService<FoldedSnapshotQualificationRegistry>();
            if (qualificationRegistry is null)
            {
                return new ManualSnapshotResult(ManualSnapshotOutcome.InfrastructureFailure,
                    metadata.CurrentSequence, identity.SnapshotKey, "SnapshotCaptureUnsupported",
                    "No qualified snapshot capture is registered.");
            }
            FoldedSnapshotQualification? qualification =
                qualificationRegistry.Find(identity.Domain, firstEvent.Value.AggregateType);
            if (qualification is null)
            {
                return new ManualSnapshotResult(ManualSnapshotOutcome.InfrastructureFailure,
                    metadata.CurrentSequence, identity.SnapshotKey, "SnapshotCaptureUnsupported",
                    "No qualified snapshot capture is registered.");
            }

            if (!BoundedSnapshotJsonBuffer.CanSerialize(qualification.Limits.MaximumCanonicalEnvelopeBytes,
                ActorStateJsonSerializerOptions, qualification.Limits.MaximumSerializerScratchBytes,
                SnapshotEnvelopeInspector.EnvelopeInputBytes(qualification.Limits.MaximumActorParsedStateBytes)))
            {
                return new ManualSnapshotResult(ManualSnapshotOutcome.InfrastructureFailure,
                    metadata.CurrentSequence, identity.SnapshotKey, "SnapshotCaptureLimitExceeded",
                    "Snapshot serializer workspace is not admitted.");
            }
            if (!SnapshotEnvelopeInspector.IsSupportedWriteSerializer(ActorStateJsonSerializerOptions,
                qualification.Limits.MaximumSerializerScratchBytes))
            {
                return new ManualSnapshotResult(ManualSnapshotOutcome.InfrastructureFailure,
                    metadata.CurrentSequence, identity.SnapshotKey, "SnapshotSerializerUnsupported",
                    "Snapshot serializer is not qualified.");
            }

            var eventStreamReader = new EventStreamReader(
                StateManager,
                Host.LoggerFactory.CreateLogger<EventStreamReader>());

            object? snapshotState = await MaterializeManualSnapshotStateAsync(
                identity,
                eventStreamReader,
                metadata.CurrentSequence,
                qualification.Limits,
                correlationId,
                cancellationToken).ConfigureAwait(false);
            if (snapshotState is null) {
                return new ManualSnapshotResult(
                    ManualSnapshotOutcome.InfrastructureFailure,
                    metadata.CurrentSequence,
                    identity.SnapshotKey,
                    "StateReconstructionFailed",
                    "Manual snapshot state could not be reconstructed.");
            }

            if (snapshotState is not JsonElement candidate
                || !SnapshotEnvelopeInspector.IsFoldedObject(candidate)
                || !IsWithinBoundedSnapshotState(candidate,
                    qualification.Limits, ActorStateJsonSerializerOptions))
            {
                return new ManualSnapshotResult(ManualSnapshotOutcome.InfrastructureFailure,
                    metadata.CurrentSequence, identity.SnapshotKey,
                    snapshotState is JsonElement collision && SnapshotEnvelopeInspector.IsDomainServiceCurrentState(collision)
                        ? "SnapshotStateShapeCollision" : "SnapshotCaptureLimitExceeded",
                    "Reconstructed state is not eligible for a folded snapshot.");
            }

            attemptedLimits = qualification.Limits;
            if (snapshotManager is SnapshotManager occurrenceSnapshotManager)
            {
                await occurrenceSnapshotManager.StageSnapshotAsync(identity, metadata.CurrentSequence, snapshotState,
                    StateManager, ActorStateJsonSerializerOptions, qualification.Limits, correlationId,
                    cancellationToken, true, snapshotProtectionCompletions).ConfigureAwait(false);
            }
            else
            {
                await snapshotManager.CreateSnapshotAsync(identity, metadata.CurrentSequence, snapshotState, StateManager,
                    ActorStateJsonSerializerOptions, qualification.Limits, correlationId, cancellationToken,
                    throwOnFailure: true).ConfigureAwait(false);
            }
            ConditionalValue<SnapshotRecord> stagedSnapshot = await StateManager
                .TryGetStateAsync<SnapshotRecord>(identity.SnapshotKey)
                .ConfigureAwait(false);
            attemptedSnapshot = stagedSnapshot.HasValue
                ? stagedSnapshot.Value
                : throw new InvalidOperationException("Manual snapshot manager did not stage a snapshot record.");
            cancellationToken.ThrowIfCancellationRequested();
            await StagePayloadProtectionCompletionsAsync(identity, snapshotProtectionCompletions,
                cancellationToken).ConfigureAwait(false);
            foreach (PayloadProtectionCompletionContext completion in snapshotProtectionCompletions)
            {
                await payloadProtectionService.AcquirePayloadProtectionCompletionLeaseAsync(completion,
                    cancellationToken).ConfigureAwait(false);
            }
            AggregateMetadata updatedMetadata = durableMetadata.Value with
            {
                StateRevision = checked(durableMetadata.Value.StateRevision + 1),
            };
            attemptedMetadata = updatedMetadata;
            await StateManager.SetStateAsync(identity.MetadataKey, updatedMetadata, cancellationToken)
                .ConfigureAwait(false);
            snapshotSaveAttempted = true;
            await StateManager.SaveStateAsync().ConfigureAwait(false);
            await StateManager.ClearCacheAsync(CancellationToken.None).ConfigureAwait(false);
            ConditionalValue<SnapshotRecord> durableSnapshot = await StateManager
                .TryGetStateAsync<SnapshotRecord>(identity.SnapshotKey, CancellationToken.None).ConfigureAwait(false);
            ConditionalValue<AggregateMetadata> durableReadbackMetadata = await StateManager
                .TryGetStateAsync<AggregateMetadata>(identity.MetadataKey, CancellationToken.None).ConfigureAwait(false);
            if (!durableSnapshot.HasValue
                || !SnapshotRecordsMatch(durableSnapshot.Value, attemptedSnapshot, qualification.Limits)
                || !durableReadbackMetadata.HasValue
                || durableReadbackMetadata.Value.StateRevision != updatedMetadata.StateRevision
                || durableReadbackMetadata.Value.CurrentSequence != metadata.CurrentSequence)
            {
                throw new InvalidOperationException("SnapshotReadbackMismatch");
            }
            await RecoverPayloadProtectionCompletionsAsync(identity).ConfigureAwait(false);

            return new ManualSnapshotResult(
                ManualSnapshotOutcome.Created,
                metadata.CurrentSequence,
                identity.SnapshotKey,
                null,
                null);
        }
        catch (OperationCanceledException) {
            _ = await TryDiscardFailedBatchAsync().ConfigureAwait(false);
            throw;
        }
        catch (ProtectedDataUnreadableException ex) {
            _ = await TryDiscardFailedBatchAsync().ConfigureAwait(false);
            return new ManualSnapshotResult(
                ManualSnapshotOutcome.UnreadableProtected,
                ex.SequenceNumber ?? currentSequence,
                identity.SnapshotKey,
                ex.ReasonCode,
                "Protected event data cannot be safely read.");
        }
        catch (Exception ex) {
            (bool discarded, _) = await TryDiscardFailedBatchAsync().ConfigureAwait(false);
            if (discarded && snapshotSaveAttempted && attemptedSnapshot is not null && attemptedMetadata is not null && attemptedLimits is not null)
            {
                try
                {
                    ConditionalValue<SnapshotRecord> observed = await StateManager
                        .TryGetStateAsync<SnapshotRecord>(identity.SnapshotKey)
                        .ConfigureAwait(false);
                    ConditionalValue<AggregateMetadata> observedMetadata = await StateManager
                        .TryGetStateAsync<AggregateMetadata>(identity.MetadataKey)
                        .ConfigureAwait(false);
                    if (observed.HasValue
                        && SnapshotRecordsMatch(observed.Value, attemptedSnapshot, attemptedLimits)
                        && observedMetadata.HasValue
                        && observedMetadata.Value.StateRevision == attemptedMetadata.StateRevision
                        && observedMetadata.Value.CurrentSequence == currentSequence)
                    {
                        await RecoverPayloadProtectionCompletionsAsync(identity).ConfigureAwait(false);
                        return new ManualSnapshotResult(
                            ManualSnapshotOutcome.Created,
                            currentSequence,
                            identity.SnapshotKey,
                            null,
                            null);
                    }
                }
                catch (Exception)
                {
                    _stateCacheUnsafe = true;
                }
            }

            string reasonCode = LogicalEventReadRejection.IsRejection(ex)
                    ? LogicalEventReadRejection.ReasonCode
                    : ex is InvalidOperationException && ex.Message is
                        ("SnapshotSerializerUnsupported" or "SnapshotCaptureUnsupported" or
                        "SnapshotCaptureLimitExceeded" or "SnapshotStateInvalid" or
                        "SnapshotStateShapeCollision" or "SnapshotEnvelopeBoundExceeded" or
                        "SnapshotReadbackMismatch" or "SnapshotSequenceInvalid" or
                        "SnapshotStateChangedByNoOpProtection")
                    ? ex.Message
                    : "InfrastructureFailure";
            Log.ManualSnapshotCreationFailed(logger, correlationId, identity.TenantId,
                identity.Domain, identity.AggregateId, reasonCode);
            return new ManualSnapshotResult(
                ManualSnapshotOutcome.InfrastructureFailure, currentSequence, identity.SnapshotKey,
                reasonCode, $"Manual snapshot creation failed: {reasonCode}.");
        }
    }

    private bool SnapshotRecordsMatch(SnapshotRecord observed, SnapshotRecord expected, FoldedSnapshotCaptureLimits limits)
        => observed.SequenceNumber == expected.SequenceNumber
            && observed.SnapshotEnvelopeVersion == expected.SnapshotEnvelopeVersion
            && observed.CreatedAt == expected.CreatedAt
            && string.Equals(observed.Domain, expected.Domain, StringComparison.Ordinal)
            && string.Equals(observed.AggregateId, expected.AggregateId, StringComparison.Ordinal)
            && string.Equals(observed.TenantId, expected.TenantId, StringComparison.Ordinal)
            && Equals(observed.ProtectionMetadata, expected.ProtectionMetadata)
            && SnapshotStatesMatch(observed.State, expected.State, limits);

    private bool SnapshotStatesMatch(object observed, object expected, FoldedSnapshotCaptureLimits limits)
    {
        using var observedOutput = new BoundedSnapshotByteStream(limits.MaximumCanonicalEnvelopeBytes,
            ActorStateJsonSerializerOptions, limits.MaximumSerializerScratchBytes, limits.MaximumActorParsedStateBytes);
        using var expectedOutput = new BoundedSnapshotByteStream(limits.MaximumCanonicalEnvelopeBytes,
            ActorStateJsonSerializerOptions, limits.MaximumSerializerScratchBytes, limits.MaximumActorParsedStateBytes);
        BoundedSnapshotJsonBuffer.Serialize(observedOutput, observed, observed.GetType(),
            ActorStateJsonSerializerOptions, limits.MaximumCanonicalEnvelopeBytes, limits.MaximumSerializerScratchBytes,
            limits.MaximumActorParsedStateBytes);
        BoundedSnapshotJsonBuffer.Serialize(expectedOutput, expected, expected.GetType(),
            ActorStateJsonSerializerOptions, limits.MaximumCanonicalEnvelopeBytes, limits.MaximumSerializerScratchBytes,
            limits.MaximumActorParsedStateBytes);
        return observedOutput.WrittenSpan.SequenceEqual(expectedOutput.WrittenSpan);
    }

    private static bool TryParseFoldedSnapshotEvidence(
        string? json, FoldedSnapshotCaptureLimits limits, out JsonElement foldedState,
        out string failureCode)
    {
        foldedState = default;
        failureCode = "SnapshotEvidenceAbsent";
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }
        failureCode = "SnapshotStateInvalid";
        try
        {
            int byteCount = Encoding.UTF8.GetByteCount(json);
            if (byteCount > limits.MaximumActorParsedStateBytes)
            {
                failureCode = "SnapshotCaptureLimitExceeded";
                return false;
            }
            byte[] admittedBytes = Encoding.UTF8.GetBytes(json);
            var reader = new Utf8JsonReader(admittedBytes, new JsonReaderOptions { MaxDepth = limits.MaximumDepth });
            int nodes = 0;
            while (reader.Read())
            {
                if (++nodes > limits.MaximumNodeCount)
                {
                    failureCode = "SnapshotCaptureLimitExceeded";
                    return false;
                }
            }
            if (checked(16L * byteCount + 64L * nodes) > limits.MaximumActorParsedGraphBytes)
            {
                failureCode = "SnapshotCaptureLimitExceeded";
                return false;
            }
            using JsonDocument document = JsonDocument.Parse(admittedBytes,
                new JsonDocumentOptions { MaxDepth = limits.MaximumDepth });
            if (!SnapshotEnvelopeInspector.IsFoldedObject(document.RootElement))
            {
                failureCode = SnapshotEnvelopeInspector.IsDomainServiceCurrentState(document.RootElement)
                    ? "SnapshotStateShapeCollision" : "SnapshotStateInvalid";
                return false;
            }
            foldedState = document.RootElement.Clone();
            return true;
        }
        catch (OperationCanceledException) { throw; }
        catch { return false; }
    }

    private static bool IsWithinBoundedSnapshotState(
        JsonElement state, FoldedSnapshotCaptureLimits limits, JsonSerializerOptions serializerOptions)
    {
        try
        {
            using var output = new BoundedSnapshotByteStream(limits.MaximumCanonicalStateMeasurementBytes,
                serializerOptions, limits.MaximumSerializerScratchBytes, limits.MaximumActorParsedStateBytes);
            BoundedSnapshotJsonBuffer.Serialize(output, state, typeof(JsonElement), serializerOptions,
                limits.MaximumCanonicalStateMeasurementBytes, limits.MaximumSerializerScratchBytes, limits.MaximumActorParsedStateBytes);
            return true;
        }
        catch (OperationCanceledException) { throw; }
        catch { return false; }
    }

    private async Task<object?> MaterializeManualSnapshotStateAsync(
        AggregateIdentity identity,
        EventStreamReader eventStreamReader,
        long currentSequence,
        FoldedSnapshotCaptureLimits limits,
        string? correlationId,
        CancellationToken cancellationToken) {
        if (serviceProvider?.GetService(typeof(IAggregateStateReconstructor)) is not IAggregateStateReconstructor reconstructor) {
            logger.LogWarning(
                "Manual snapshot state reconstruction service is unavailable: CorrelationId={CorrelationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}",
                correlationId,
                identity.TenantId,
                identity.Domain,
                identity.AggregateId);
            return null;
        }

        DaprProductionLogicalEventReader? productionReader = TryCreateProductionReader(identity.Domain);
        AggregateReconstructionResult reconstruction;
        if (productionReader is not null
            && reconstructor is DaprAggregateStateReconstructor addressed
            && snapshotManager is SnapshotManager snapshotPages) {
            string storedAggregateType = await productionReader.ReadStoredAggregateTypeAsync(
                identity, 1, cancellationToken).ConfigureAwait(false);
            reconstruction = await addressed.ReconstructAddressedAsync(
                identity,
                storedAggregateType,
                productionReader,
                snapshotPages,
                currentSequence,
                includeTimeline: false,
                requestId: correlationId,
                cancellationToken).ConfigureAwait(false);
        }
        else {
            RehydrationResult? fullReplay = await eventStreamReader
                .RehydrateAsync(
                    identity,
                    snapshot: null,
                    cancellationToken: cancellationToken,
                    productionReader: productionReader,
                    aggregateType: null,
                    snapshotReplay: snapshotManager as SnapshotManager)
                .ConfigureAwait(false);
            if (fullReplay is null || fullReplay.Events.Count == 0) {
                return null;
            }

            IReadOnlyList<EventEnvelope> readableEvents = await EnsureEventsReadableForDomainAsync(
                identity,
                fullReplay.Events,
                cancellationToken).ConfigureAwait(false);
            IReadOnlyList<EventEnvelope> domainEvents = fullReplay.EffectiveEvents ?? readableEvents;

            string aggregateType = domainEvents[^1].AggregateType;
            reconstruction = await reconstructor
                .ReconstructAsync(
                    identity,
                    aggregateType,
                    domainEvents,
                    currentSequence,
                    includeTimeline: false,
                    requestId: correlationId,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (LogicalEventReadRejection.IsRejection(reconstruction.Message)) {
            throw new InvalidOperationException(reconstruction.Message);
        }

        if (reconstruction.Status != AggregateReconstructionStatus.Succeeded
            || reconstruction.LastAppliedSequenceNumber != currentSequence
            || string.IsNullOrWhiteSpace(reconstruction.StateJson)) {
            logger.LogWarning(
                "Manual snapshot state reconstruction failed: CorrelationId={CorrelationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, Status={Status}, LastAppliedSequenceNumber={LastAppliedSequenceNumber}",
                correlationId,
                identity.TenantId,
                identity.Domain,
                identity.AggregateId,
                reconstruction.Status,
                reconstruction.LastAppliedSequenceNumber);
            return null;
        }

        if (!TryParseFoldedSnapshotEvidence(reconstruction.StateJson, limits,
                out JsonElement foldedState, out string failureCode))
        {
            throw new InvalidOperationException(failureCode);
        }
        return foldedState;
    }

    private const int MaxExceptionFrames = 8;

    // Only treat JSON/serialization failures as data corruption. DAPR exceptions are transport
    // failures and must flow to the service-unavailable path instead.
    private static bool IsDeserializationFailure(Exception exception)
        => IsDeserializationFailure(exception, depth: 0);

    private static bool IsDeserializationFailure(Exception exception, int depth) {
        if (ContainsOperationCanceledException(exception, depth)) {
            return false;
        }

        // P18-7P (pass-7 MEDIUM): short-circuit on OperationCanceledException at every recursion
        // depth. An OCE wrapped inside an AggregateException InnerExceptions[i] must NOT be
        // classified as deserialization (which would consume it as EventDeserializationException
        // and erase the cancellation signal). The depth-0 check already exists for top-level OCE;
        // this extends the contract to nested chains.
        if (depth >= MaxExceptionFrames || exception is OperationCanceledException) {
            return false;
        }

        if (exception is System.Text.Json.JsonException
            or System.IO.InvalidDataException
            or EventDeserializationException) {
            return true;
        }

        // P15-6P: AggregateException carries multiple inner exceptions in InnerExceptions;
        // walking only InnerException loses every branch but the first. A real deserialization
        // failure nested in InnerExceptions[i] would be misclassified as a programmer error.
        if (exception is AggregateException aggregate) {
            // P18-7P (pass-7 MEDIUM): if ANY inner exception is OCE, the entire chain is treated
            // as cancellation, not deserialization. This prevents a JsonException sibling from
            // shadowing the cancellation signal in a Task.WhenAll-style failure.
            foreach (Exception inner in aggregate.InnerExceptions) {
                if (inner is OperationCanceledException) {
                    return false;
                }
            }

            foreach (Exception inner in aggregate.InnerExceptions) {
                if (IsDeserializationFailure(inner, depth + 1)) {
                    return true;
                }
            }

            return false;
        }

        return exception.InnerException is not null && IsDeserializationFailure(exception.InnerException, depth + 1);
    }

    private static bool ContainsOperationCanceledException(Exception exception, int depth) {
        if (depth >= MaxExceptionFrames) {
            return false;
        }

        if (exception is OperationCanceledException) {
            return true;
        }

        if (exception is AggregateException aggregate) {
            foreach (Exception inner in aggregate.InnerExceptions) {
                if (ContainsOperationCanceledException(inner, depth + 1)) {
                    return true;
                }
            }

            return false;
        }

        return exception.InnerException is not null && ContainsOperationCanceledException(exception.InnerException, depth + 1);
    }

    /// <inheritdoc/>
    public async Task ReceiveReminderAsync(string reminderName, byte[] state, TimeSpan dueTime, TimeSpan period) {
        if (IsGovernedStream())
            return;
        ArgumentNullException.ThrowIfNull(reminderName);

        if (reminderName == PayloadProtectionCompletionJournal.ReminderName)
        {
            await RecoverPayloadProtectionCompletionReminderAsync().ConfigureAwait(false);
            return;
        }

        if (reminderName.StartsWith(TerminalAdvisoryIntent.ReminderPrefix, StringComparison.Ordinal))
        {
            string messageId = reminderName[TerminalAdvisoryIntent.ReminderPrefix.Length..];
            await EnsureStateCacheBarrierAsync(messageId, activity: null).ConfigureAwait(false);
            ConditionalValue<TerminalAdvisoryIntent> intent = await StateManager
                .TryGetStateAsync<TerminalAdvisoryIntent>(TerminalAdvisoryIntent.GetStateKey(messageId))
                .ConfigureAwait(false);
            if (intent.HasValue && intent.Value is not null
                && string.Equals(intent.Value.MessageId, messageId, StringComparison.Ordinal))
            {
                await TryRepairTerminalAdvisoryAsync(intent.Value).ConfigureAwait(false);
            }
            else if (!intent.HasValue)
            {
                await UnregisterReminderAsync(reminderName).ConfigureAwait(false);
            }
            else
            {
                ReportRecoveryRetention(messageId, "advisory_key_identity");
            }

            return;
        }

        if (!reminderName.StartsWith("drain-unpublished-", StringComparison.Ordinal)) {
            logger.LogWarning(
                "Unknown reminder ignored: ReminderName={ReminderName}, ActorId={ActorId}",
                reminderName,
                Host.Id);
            return;
        }

        string trackingId = reminderName["drain-unpublished-".Length..];
        await EnsureStateCacheBarrierAsync(trackingId, activity: null).ConfigureAwait(false);
        await DrainUnpublishedEventsAsync(trackingId).ConfigureAwait(false);
    }

    private async Task DrainUnpublishedEventsAsync(string trackingId) {
        AggregateIdentity identity = GetAggregateIdentityFromActorId();

        using Activity? activity = EventStoreActivitySource.Instance.StartActivity(
            EventStoreActivitySource.EventsDrain);
        // Story 4.4: the reminder suffix is a tracking id -- a message id for records created since
        // Story 4.2, but a correlation id for legacy records. It gets its own tag; the
        // eventstore.message_id tag is only set once the record proves a real message identity.
        _ = (activity?.SetTag("eventstore.drain_tracking_id", trackingId));
        _ = (activity?.SetTag(EventStoreActivitySource.TagTenantId, identity.TenantId));
        _ = (activity?.SetTag(EventStoreActivitySource.TagDomain, identity.Domain));
        _ = (activity?.SetTag(EventStoreActivitySource.TagAggregateId, identity.AggregateId));

        // Load the unpublished events record
        ConditionalValue<UnpublishedEventsRecord> recordResult;
        try {
            recordResult = await StateManager
                .TryGetStateAsync<UnpublishedEventsRecord>(UnpublishedEventsRecord.GetStateKey(trackingId))
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            _ = (activity?.SetTag("eventstore.failure_reason", DrainReasonCodes.StateStoreFailure));
            _ = (activity?.SetStatus(ActivityStatusCode.Error, DrainReasonCodes.StateStoreFailure));
            logger.LogWarning(
                ex,
                "Failed to load drain record from state store: TrackingId={TrackingId}, ActorId={ActorId}",
                trackingId,
                Host.Id);
            throw new DrainStateStoreException("Failed to load drain record from state store.", ex);
        }

        if (!recordResult.HasValue) {
            // Orphaned reminder -- record was already drained or removed
            logger.LogWarning(
                "Drain record not found (orphaned reminder): TrackingId={TrackingId}, ActorId={ActorId}",
                trackingId,
                Host.Id);

            try {
                await UnregisterReminderAsync(UnpublishedEventsRecord.GetReminderName(trackingId))
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException) {
                logger.LogWarning(
                    ex,
                    "Failed to unregister orphaned drain reminder: TrackingId={TrackingId}",
                    trackingId);
            }

            return;
        }

        UnpublishedEventsRecord record = recordResult.Value;
        string commandCorrelationId = record.CorrelationId;
        if (!string.IsNullOrWhiteSpace(record.MessageId)) {
            _ = (activity?.SetTag("eventstore.message_id", record.MessageId));
        }

        _ = (activity?.SetTag(EventStoreActivitySource.TagCorrelationId, commandCorrelationId));
        _ = (activity?.SetTag("eventstore.retry_count", record.RetryCount));
        _ = (activity?.SetTag(EventStoreActivitySource.TagEventCount, record.EventCount));
        _ = (activity?.SetTag("eventstore.drain_start_sequence", record.StartSequence));
        _ = (activity?.SetTag("eventstore.drain_end_sequence", record.EndSequence));

        // Verification is outside publication-failure accounting: an unverifiable range must
        // retain its original evidence and retry budget, even when the budget is already spent.
        string? committedCausationId;
        IReadOnlyList<EventEnvelope>? verifiedEvents;
        try
        {
            committedCausationId = await ReadVerifiedDrainCausationAsync(record, trackingId).ConfigureAwait(false);
            verifiedEvents = !string.IsNullOrWhiteSpace(record.CommandType)
                && (string.IsNullOrWhiteSpace(record.MessageId)
                    || string.Equals(record.MessageId, trackingId, StringComparison.Ordinal))
                    ? await TryVerifyPersistedRangeAsync(identity, record.StartSequence, record.EndSequence,
                        record.EventCount, record.CorrelationId, committedCausationId).ConfigureAwait(false)
                    : null;
        }
        catch (DrainStateStoreException exception)
        {
            string reason = ClassifyDrainFailure(exception);
            _ = activity?.SetTag("eventstore.failure_reason", reason);
            _ = activity?.SetStatus(ActivityStatusCode.Error, reason);
            throw;
        }
        if (verifiedEvents is null)
        {
            ReportRecoveryRetention(trackingId, "drain_evidence_invalid");
            _ = activity?.SetTag("eventstore.failure_reason", "command_identity_conflict");
            _ = activity?.SetStatus(ActivityStatusCode.Error, "CommandIdentityConflict");
            return;
        }

        string? rejectionEventType = ResolveDrainRejectionEventType(record, verifiedEvents);

        // Story 4.4: the bound is checked BEFORE publication so it is a real bound -- an
        // unpublishable range can never consume another attempt once its budget is spent.
        // Corrupted negative retry counts fail closed into exhaustion rather than re-entering
        // unbounded retries.
        int maxDrainAttempts = MaxDrainAttempts;
        _ = (activity?.SetTag("eventstore.max_drain_attempts", maxDrainAttempts));
        if (record.IsDrainBudgetExhausted(maxDrainAttempts))
        {
            await CompleteDrainExhaustionAsync(identity, trackingId, record, maxDrainAttempts, activity, rejectionEventType)
                .ConfigureAwait(false);
            return;
        }

        logger.LogInformation(
            "Drain attempt starting: CorrelationId={CorrelationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, RetryCount={RetryCount}, EventCount={EventCount}",
            commandCorrelationId,
            identity.TenantId,
            identity.Domain,
            identity.AggregateId,
            record.RetryCount,
            record.EventCount);

        try {
            IReadOnlyList<EventEnvelope> events = verifiedEvents;

            // Re-publish events
            EventPublishResult publishResult;
            try {
                publishResult = await eventPublisher
                    .PublishEventsAsync(identity, events, commandCorrelationId)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) {
                throw;
            }
            catch (Exception ex) when (IsDrainPublishBoundaryFailure(ex)) {
                throw new DrainPublishException("Drain publish operation failed.", ex);
            }

            if (publishResult.Success) {
                CommandStatus drainStatus = record.IsRejection ? CommandStatus.Rejected : CommandStatus.Completed;
                string drainedMessageId = record.GetTrackingIdentity(trackingId);
                int drainAttemptCount = record.GetNextAttemptCount();
                var terminalAdvisory = new TerminalAdvisoryIntent(identity.TenantId, identity.Domain,
                    identity.AggregateId, drainedMessageId, record.CorrelationId, committedCausationId!,
                    record.CommandType, record.EventCount, record.StartSequence, record.EndSequence,
                    new CommandStatusRecord(drainStatus, IdempotencyTimeProvider.GetUtcNow(), identity.AggregateId,
                        record.EventCount, rejectionEventType, null, null, drainedMessageId, record.CorrelationId,
                        Retryable: false, DrainAttemptCount: drainAttemptCount)
                    {
                        Domain = identity.Domain,
                        CommittedEventSequence = record.IsRejection ? null : record.EndSequence,
                    }) { StatusVersion = record.StatusVersion };
                TerminalAdvisoryRepairIndex? expectedAdvisoryIndex = null;
                // Success: remove record, decrement backpressure counter, unregister reminder, update advisory status.
                // The try region starts before the first mutation so a staging failure cannot hitchhike
                // any earlier cleanup mutation onto the retry-record save in the outer failure path.
                bool cleanupSaveAttempted = false;
                try
                {
                    await StateManager.RemoveStateAsync(UnpublishedEventsRecord.GetStateKey(trackingId))
                        .ConfigureAwait(false);

                    // Story 4.4: release the recovery entry and end the recoverable idempotency
                    // disposition in the SAME batch. Without the Recoverable -> Terminal transition the
                    // record never expires and every later retry of this message id returns
                    // RetryableRecoverable forever, even though the events are now published.
                    string drainedIdentity = record.GetTrackingIdentity(trackingId);
                    UnpublishedPublicationIndex remainingOwners =
                        await StagePublicationIndexRemovalAsync(drainedIdentity).ConfigureAwait(false);
                    _ = await CompleteRecoverableIdempotencyAsync(drainedIdentity).ConfigureAwait(false);

                    // The counter is an ownership projection of the normalized publication index.
                    // Recompute it from the staged post-removal index instead of decrementing a value
                    // that might belong to another recovery owner.
                    await StagePendingCommandCountAsync(remainingOwners.OwnerCount).ConfigureAwait(false);

                    expectedAdvisoryIndex = await StageTerminalAdvisoryAsync(terminalAdvisory).ConfigureAwait(false);
                    cleanupSaveAttempted = true;
                    await StateManager.SaveStateAsync().ConfigureAwait(false);
                }
                catch (Exception cleanupSaveException)
                {
                    if (!cleanupSaveAttempted)
                    {
                        await DiscardDrainMutationBatchAsync(
                            record,
                            "DrainCleanup",
                            "DiscardDrainCleanupBatch",
                            cleanupSaveException).ConfigureAwait(false);
                        throw;
                    }

                    bool cleanupCommitted = await InspectDrainCleanupSaveFailureAsync(
                        trackingId,
                        record,
                        cleanupSaveException,
                        terminalAdvisory,
                        expectedAdvisoryIndex).ConfigureAwait(false);
                    if (cleanupSaveException is OperationCanceledException)
                    {
                        throw;
                    }

                    if (!cleanupCommitted)
                    {
                        throw;
                    }
                }

                try {
                    await UnregisterReminderAsync(UnpublishedEventsRecord.GetReminderName(trackingId))
                        .ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException) {
                    logger.LogWarning(
                        ex,
                        "Failed to unregister drain reminder after success: CorrelationId={CorrelationId}",
                        commandCorrelationId);
                }

                await TryRepairTerminalAdvisoryAsync(terminalAdvisory, expectedAdvisoryIndex).ConfigureAwait(false);

                logger.LogInformation(
                    "Drain succeeded: CorrelationId={CorrelationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, RetryCount={RetryCount}, EventCount={EventCount}",
                    commandCorrelationId,
                    identity.TenantId,
                    identity.Domain,
                    identity.AggregateId,
                    drainAttemptCount,
                    record.EventCount);

                _ = (activity?.SetTag("eventstore.retry_count", drainAttemptCount));
                _ = (activity?.SetStatus(ActivityStatusCode.Ok));
            }
            else {
                // Failure: increment retry, save updated record, reminder continues
                UnpublishedEventsRecord updatedRecord = record.IncrementRetry(publishResult.FailureReason);
                updatedRecord = await PersistDrainRetryAsync(trackingId, record, updatedRecord)
                    .ConfigureAwait(false);

                logger.LogWarning(
                    "Drain failed: CorrelationId={CorrelationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, RetryCount={RetryCount}, EventCount={EventCount}, StartSequence={StartSequence}, EndSequence={EndSequence}, FailureReason={FailureReason}",
                    commandCorrelationId,
                    identity.TenantId,
                    identity.Domain,
                    identity.AggregateId,
                    updatedRecord.RetryCount,
                    updatedRecord.EventCount,
                    updatedRecord.StartSequence,
                    updatedRecord.EndSequence,
                    publishResult.FailureReason);

                _ = (activity?.SetTag("eventstore.retry_count", updatedRecord.RetryCount));
                _ = (activity?.SetTag("eventstore.failure_reason", DrainReasonCodes.PublishFailed));
                _ = (activity?.SetStatus(ActivityStatusCode.Error, DrainReasonCodes.PublishFailed));

                // Story 4.4: retryable only while the budget is genuinely left. When THIS attempt
                // raised the count to the cap, the next firing does nothing but dead-letter, so the
                // status must already say so rather than promise one more try.
                bool retryRemains = !updatedRecord.IsDrainBudgetExhausted(maxDrainAttempts);
                await WriteDrainAdvisoryStatusAsync(
                    identity,
                    updatedRecord,
                    updatedRecord.GetTrackingIdentity(trackingId),
                    CommandStatus.PublishFailed,
                    DrainReasonCodes.PublishFailed,
                    retryable: retryRemains,
                    recoveryReasonCode: retryRemains
                        ? DrainReasonCodes.PublishFailed
                        : DrainReasonCodes.AttemptsExhausted,
                    attemptCount: updatedRecord.RetryCount,
                    rejectionEventType: rejectionEventType).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (ActorStateRemediationException exception) {
            ProtectedDataDiagnosticRedactor.RecordActivityException(activity, exception, "drain");
            _ = (activity?.SetTag("eventstore.failure_reason", "actor_state_remediation_failed"));
            _ = (activity?.SetStatus(ActivityStatusCode.Error, "ActorStateRemediationFailed"));
            throw;
        }
        catch (Exception ex) {
            // Drain infrastructure failure: increment retry, save, reminder continues
            string failureReasonCode = ClassifyDrainFailure(ex);
            _ = (activity?.SetTag("eventstore.failure_reason", failureReasonCode));
            _ = (activity?.SetStatus(ActivityStatusCode.Error, failureReasonCode));

            string safeFailureReason = ProtectedDataDiagnosticRedactor.RedactException(ex, "drain");
            UnpublishedEventsRecord updatedRecord = record.IncrementRetry(safeFailureReason);
            updatedRecord = await PersistDrainRetryAsync(trackingId, record, updatedRecord)
                .ConfigureAwait(false);

            logger.LogWarning(
                "Drain failed with exception: CorrelationId={CorrelationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, RetryCount={RetryCount}, EventCount={EventCount}, StartSequence={StartSequence}, EndSequence={EndSequence}, FailureReason={FailureReason}",
                commandCorrelationId,
                identity.TenantId,
                identity.Domain,
                identity.AggregateId,
                updatedRecord.RetryCount,
                updatedRecord.EventCount,
                updatedRecord.StartSequence,
                updatedRecord.EndSequence,
                safeFailureReason);

            _ = (activity?.SetTag("eventstore.retry_count", updatedRecord.RetryCount));

            // Story 4.4: retryable only while the budget is genuinely left (see the sibling branch).
            bool retryRemains = !updatedRecord.IsDrainBudgetExhausted(maxDrainAttempts);
            await WriteDrainAdvisoryStatusAsync(
                identity,
                updatedRecord,
                updatedRecord.GetTrackingIdentity(trackingId),
                CommandStatus.PublishFailed,
                failureReasonCode,
                retryable: retryRemains,
                recoveryReasonCode: retryRemains
                    ? failureReasonCode
                    : DrainReasonCodes.AttemptsExhausted,
                attemptCount: updatedRecord.RetryCount,
                rejectionEventType: rejectionEventType).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Story 4.4: closes out a committed range whose bounded drain budget is spent.
    /// Ordering is load-bearing: dead-letter first, durably mark the record as dead-lettered, and
    /// only then perform the post-publish mutations. A fault between the mark and the mutations
    /// replays only the mutations, so the same range can never be dead-lettered twice; a fault
    /// before the mark retains record, index entry and reminder, so events are never dropped.
    /// </summary>
    private async Task CompleteDrainExhaustionAsync(
        AggregateIdentity identity,
        string trackingId,
        UnpublishedEventsRecord record,
        int maxDrainAttempts,
        Activity? activity,
        string? rejectionEventType = null) {
        string drainedIdentity = record.GetTrackingIdentity(trackingId);
        int reportedRetryCount = UnpublishedEventsRecord.NormalizeRetryCount(record.RetryCount);
        _ = (activity?.SetTag("eventstore.failure_reason", DrainReasonCodes.AttemptsExhausted));
        _ = (activity?.SetStatus(ActivityStatusCode.Error, DrainReasonCodes.AttemptsExhausted));

        if (!record.DeadLettered)
        {
            bool published;
            try
            {
                published = await deadLetterPublisher
                    .PublishDeadLetterAsync(
                        identity,
                        DeadLetterMessage.FromDrainExhaustion(identity, record, trackingId, reportedRetryCount))
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                published = false;
                logger.LogError(
                    ex,
                    "Drain exhaustion dead-letter publication threw: CorrelationId={CorrelationId}, TrackingId={TrackingId}",
                    record.CorrelationId,
                    drainedIdentity);
            }

            if (!published)
            {
                // Sink unavailable: retain the record, the index entry and the reminder. Committed
                // events are never dropped just because the exhaustion sink is down.
                Log.DrainExhaustionRetained(
                    logger,
                    record.CorrelationId,
                    drainedIdentity,
                    reportedRetryCount);
                return;
            }

            UnpublishedEventsRecord markedRecord = record.MarkDeadLettered(
                DrainReasonCodes.AttemptsExhausted);
            bool markerSaveAttempted = false;
            try
            {
                await StateManager.SetStateAsync(
                    UnpublishedEventsRecord.GetStateKey(trackingId),
                    markedRecord).ConfigureAwait(false);
                markerSaveAttempted = true;
                await StateManager.SaveStateAsync().ConfigureAwait(false);
            }
            catch (Exception markerSaveException)
            {
                if (!markerSaveAttempted)
                {
                    await DiscardDrainMutationBatchAsync(
                        record,
                        "DrainExhaustionMarker",
                        "DiscardDrainMarkerBatch",
                        markerSaveException).ConfigureAwait(false);
                    throw;
                }

                bool markerCommitted = await InspectDrainMarkerSaveFailureAsync(
                    trackingId,
                    record,
                    markedRecord,
                    markerSaveException).ConfigureAwait(false);
                if (markerSaveException is OperationCanceledException)
                {
                    throw;
                }

                if (!markerCommitted)
                {
                    throw;
                }
            }

            record = markedRecord;
        }

        // One atomic batch: record removal, index-entry removal, the Recoverable -> Terminal
        // disposition transition and the pending-slot decrement commit together, which is what
        // keeps the decrement exactly-once across a retried exhaustion turn.
        bool cleanupSaveAttempted = false;
        try
        {
            await StateManager.RemoveStateAsync(UnpublishedEventsRecord.GetStateKey(trackingId))
                .ConfigureAwait(false);
            UnpublishedPublicationIndex remainingOwners =
                await StagePublicationIndexRemovalAsync(drainedIdentity).ConfigureAwait(false);
            _ = await CompleteRecoverableIdempotencyAsync(drainedIdentity).ConfigureAwait(false);
            await StagePendingCommandCountAsync(remainingOwners.OwnerCount).ConfigureAwait(false);
            cleanupSaveAttempted = true;
            await StateManager.SaveStateAsync().ConfigureAwait(false);
        }
        catch (Exception cleanupSaveException)
        {
            if (!cleanupSaveAttempted)
            {
                await DiscardDrainMutationBatchAsync(
                    record,
                    "DrainCleanup",
                    "DiscardDrainCleanupBatch",
                    cleanupSaveException).ConfigureAwait(false);
                throw;
            }

            bool cleanupCommitted = await InspectDrainCleanupSaveFailureAsync(
                trackingId,
                record,
                cleanupSaveException).ConfigureAwait(false);
            if (cleanupSaveException is OperationCanceledException)
            {
                throw;
            }

            if (!cleanupCommitted)
            {
                throw;
            }
        }

        try {
            await UnregisterReminderAsync(UnpublishedEventsRecord.GetReminderName(trackingId))
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            logger.LogWarning(
                ex,
                "Failed to unregister drain reminder after attempt exhaustion: CorrelationId={CorrelationId}",
                record.CorrelationId);
        }

        await WriteDrainAdvisoryStatusAsync(
            identity,
            record,
            drainedIdentity,
            CommandStatus.PublishFailed,
            DrainReasonCodes.AttemptsExhausted,
            retryable: false,
            recoveryReasonCode: DrainReasonCodes.AttemptsExhausted,
            attemptCount: reportedRetryCount,
            rejectionEventType: rejectionEventType).ConfigureAwait(false);

        Log.DrainAttemptsExhausted(
            logger,
            record.CorrelationId,
            identity.TenantId,
            identity.Domain,
            identity.AggregateId,
            reportedRetryCount,
            maxDrainAttempts,
            record.EventCount);
    }

    /// <summary>
    /// Writes the advisory recovery status for a drain outcome. Failures are logged, never thrown
    /// (rule #12).
    /// </summary>
    private async Task WriteDrainAdvisoryStatusAsync(
        AggregateIdentity identity,
        UnpublishedEventsRecord record,
        string statusKey,
        CommandStatus status,
        string? failureReason,
        bool retryable,
        string? recoveryReasonCode,
        int attemptCount,
        string? rejectionEventType = null) {
        string? effectiveRejectionEventType = record.IsRejection
            ? (!string.IsNullOrWhiteSpace(rejectionEventType)
                ? rejectionEventType
                : ResolveDrainRejectionEventType(record))
            : null;
        try {
            await commandStatusStore.WriteStatusAsync(
                identity.TenantId,
                CommandStatusOwnership.StatusAddress(statusKey, record.StatusVersion),
                new CommandStatusRecord(
                    status,
                    DateTimeOffset.UtcNow,
                    identity.AggregateId,
                    EventCount: record.EventCount,
                    RejectionEventType: effectiveRejectionEventType,
                    FailureReason: failureReason,
                    TimeoutDuration: null,
                    MessageId: record.MessageId,
                    CorrelationId: record.CorrelationId,
                    Retryable: retryable,
                    RecoveryReasonCode: recoveryReasonCode,
                    DrainAttemptCount: attemptCount) { Domain = identity.Domain }).ConfigureAwait(false);
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            // Rule #12: Advisory status writes -- failure logged, never thrown.
            logger.LogWarning(
                ex,
                "Advisory drain status write failed: CorrelationId={CorrelationId}, Status={Status}",
                record.CorrelationId,
                status);
        }
    }

    private static string? ResolveDrainRejectionEventType(
        UnpublishedEventsRecord record,
        IReadOnlyList<EventEnvelope>? events = null)
    {
        if (!record.IsRejection)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(record.RejectionEventType))
        {
            return record.RejectionEventType;
        }

        if (events is { Count: > 0 } && !string.IsNullOrWhiteSpace(events[0].EventTypeName))
        {
            return events[0].EventTypeName;
        }

        return null;
    }

    internal static string ClassifyDrainFailure(Exception exception) =>
        exception switch {
            DrainPublishException => DrainReasonCodes.PublishFailed,
            DrainStateStoreException => DrainReasonCodes.StateStoreFailure,
            DrainEventCountMismatchException => DrainReasonCodes.EventCountMismatch,
            MissingEventException => DrainReasonCodes.MissingEvent,
            EventDeserializationException => DrainReasonCodes.StateStoreFailure,
            DaprException when ContainsDaprUnavailableSignal(exception) => DrainReasonCodes.DaprUnavailable,
            RpcException rpc when IsUnavailableStatusCode(rpc.StatusCode) => DrainReasonCodes.DaprUnavailable,
            HttpRequestException { StatusCode: HttpStatusCode.ServiceUnavailable or HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout or HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests } => DrainReasonCodes.DaprUnavailable,
            DaprException => DrainReasonCodes.StateStoreFailure,
            _ => DrainReasonCodes.Unknown,
        };

    private static bool IsDrainStateStoreBoundaryFailure(Exception exception) =>
        exception is EventDeserializationException
        or DaprException
        or RpcException
        or HttpRequestException;

    private static bool IsDrainPublishBoundaryFailure(Exception exception) =>
        exception is DaprException
        or RpcException
        or HttpRequestException
        or IOException
        or TimeoutException;

    private static bool ContainsDaprUnavailableSignal(Exception exception) {
        for (Exception? current = exception; current is not null; current = current.InnerException) {
            if (current is RpcException rpc && IsUnavailableStatusCode(rpc.StatusCode)) {
                return true;
            }

            if (current is HttpRequestException { StatusCode: HttpStatusCode.ServiceUnavailable or HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout or HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests }) {
                return true;
            }
        }

        return false;
    }

    private static bool IsUnavailableStatusCode(StatusCode statusCode) =>
        statusCode is StatusCode.Unavailable
            or StatusCode.DeadlineExceeded
            or StatusCode.ResourceExhausted;

    // Missing legacy state represents zero; activation and the fail-closed barrier reconcile this
    // projection against the normalized publication-owner index before other state access proceeds.
    private async Task<int> ReadPendingCommandCountAsync() {
        ConditionalValue<int> result = await StateManager
            .TryGetStateAsync<int>(PendingCommandCountKey)
            .ConfigureAwait(false);
        return result.HasValue ? result.Value : 0;
    }

    private async Task StagePendingCommandCountAsync(int newCount) => await StateManager.SetStateAsync(PendingCommandCountKey, newCount).ConfigureAwait(false);

    /// <summary>
    /// Reconciles the pending-command projection to the fresh normalized publication-owner count
    /// from a clean cache boundary and resolves an ambiguous save exactly once. A post-commit throw
    /// is observed without a second save; a pre-commit failure is repaired by one clean restage/save.
    /// </summary>
    private async Task FinalizePendingCommandAsync(CommandEnvelope command, Activity? processActivity)
    {
        const string clearOperation = "PendingFinalizerClear";
        const string ownerReadOperation = "PendingFinalizerOwnerRead";
        const string readOperation = "PendingFinalizerRead";
        const string writeOperation = "PendingFinalizerWrite";
        const string saveOperation = "PendingFinalizerSave";

        string operation = clearOperation;
        int committedBefore = -1;
        int expectedAfter = -1;
        try
        {
            await StateManager.ClearCacheAsync(CancellationToken.None).ConfigureAwait(false);
            _stateCacheUnsafe = false;

            operation = ownerReadOperation;
            UnpublishedPublicationIndex publicationOwners = await ReadPublicationIndexAsync()
                .ConfigureAwait(false);
            expectedAfter = publicationOwners.OwnerCount;

            operation = readOperation;
            committedBefore = await ReadPendingCommandCountAsync().ConfigureAwait(false);
            if (committedBefore == expectedAfter)
            {
                ClearPendingFinalizerRecovery();
                return;
            }

            operation = writeOperation;
            await StagePendingCommandCountAsync(expectedAfter).ConfigureAwait(false);

            operation = saveOperation;
            await StateManager.SaveStateAsync(CancellationToken.None).ConfigureAwait(false);
            ClearPendingFinalizerRecovery();
        }
        catch (OperationCanceledException ex)
        {
            (bool discarded, int observed, string consequence, string recoveryExceptionType) =
                await InspectPendingFinalizerFailureAsync(
                    committedBefore,
                    expectedAfter,
                    allowRecovery: false).ConfigureAwait(false);
            RecordPendingFinalizationFailure(
                command,
                processActivity,
                operation,
                ex,
                discarded,
                committedBefore,
                expectedAfter,
                observed,
                consequence,
                recoveryExceptionType);
            throw;
        }
        catch (Exception ex)
        {
            (bool discarded, int observed, string consequence, string recoveryExceptionType) =
                await InspectPendingFinalizerFailureAsync(
                    committedBefore,
                    expectedAfter,
                    allowRecovery: true).ConfigureAwait(false);
            RecordPendingFinalizationFailure(
                command,
                processActivity,
                operation,
                ex,
                discarded,
                committedBefore,
                expectedAfter,
                observed,
                consequence,
                recoveryExceptionType);
        }
    }

    private async Task<(bool Discarded, int Observed, string Consequence, string RecoveryExceptionType)>
        InspectPendingFinalizerFailureAsync(
            int committedBefore,
            int expectedAfter,
            bool allowRecovery)
    {
        try
        {
            await StateManager.ClearCacheAsync(CancellationToken.None).ConfigureAwait(false);
            _stateCacheUnsafe = false;
        }
        catch (Exception clearException)
        {
            _stateCacheUnsafe = true;
            if (expectedAfter >= 0)
            {
                RequirePendingFinalizerRecovery(committedBefore, expectedAfter);
            }
            else
            {
                ClearPendingFinalizerRecovery();
                _pendingCountReconciliationRequired = true;
            }

            return (false, -1, "CacheDiscardUnproved", clearException.GetType().Name);
        }

        if (expectedAfter < 0)
        {
            try
            {
                expectedAfter = (await ReadPublicationIndexAsync().ConfigureAwait(false)).OwnerCount;
            }
            catch (Exception ownerInspectionException)
            {
                _stateCacheUnsafe = true;
                ClearPendingFinalizerRecovery();
                _pendingCountReconciliationRequired = true;
                return (
                    true,
                    -1,
                    "PublicationOwnerCountInspectionFailed",
                    ownerInspectionException.GetType().Name);
            }
        }

        if (committedBefore < 0 && !allowRecovery)
        {
            RequirePendingFinalizerRecovery(committedBefore, expectedAfter);
            return (true, -1, "NoPendingMutationStaged", "None");
        }

        int observed;
        try
        {
            observed = await ReadPendingCommandCountAsync().ConfigureAwait(false);
            if (committedBefore < 0)
            {
                committedBefore = observed;
            }
        }
        catch (Exception inspectionException)
        {
            _stateCacheUnsafe = true;
            RequirePendingFinalizerRecovery(committedBefore, expectedAfter);
            return (true, -1, "DurableInspectionFailed", inspectionException.GetType().Name);
        }

        if (observed == expectedAfter)
        {
            ClearPendingFinalizerRecovery();
            return (true, observed, "CommitObserved", "None");
        }

        if (observed != committedBefore)
        {
            _stateCacheUnsafe = true;
            RequirePendingFinalizerRecovery(committedBefore, expectedAfter);
            return (true, observed, "UnexpectedPendingCount", "None");
        }

        if (!allowRecovery)
        {
            RequirePendingFinalizerRecovery(committedBefore, expectedAfter);
            return (true, observed, "CommitNotObserved", "None");
        }

        try
        {
            await StagePendingCommandCountAsync(expectedAfter).ConfigureAwait(false);
            await StateManager.SaveStateAsync(CancellationToken.None).ConfigureAwait(false);
            ClearPendingFinalizerRecovery();
            return (true, expectedAfter, "RecoveredPreCommitFailure", "None");
        }
        catch (Exception recoveryException)
        {
            bool recoveryDiscarded = false;
            try
            {
                await StateManager.ClearCacheAsync(CancellationToken.None).ConfigureAwait(false);
                recoveryDiscarded = true;
                _stateCacheUnsafe = false;
                int recoveryObserved = await ReadPendingCommandCountAsync().ConfigureAwait(false);
                if (recoveryObserved != expectedAfter)
                {
                    _stateCacheUnsafe = true;
                    RequirePendingFinalizerRecovery(committedBefore, expectedAfter);
                }
                else
                {
                    ClearPendingFinalizerRecovery();
                }

                return (
                    true,
                    recoveryObserved,
                    recoveryObserved == expectedAfter
                        ? "RecoveryCommitObserved"
                        : "RecoveryCommitNotObserved",
                    recoveryException.GetType().Name);
            }
            catch (Exception inspectionException)
            {
                _stateCacheUnsafe = true;
                RequirePendingFinalizerRecovery(committedBefore, expectedAfter);
                return (
                    recoveryDiscarded,
                    -1,
                    recoveryDiscarded ? "RecoveryInspectionFailed" : "RecoveryDiscardUnproved",
                    inspectionException.GetType().Name);
            }
        }
    }

    private void RecordPendingFinalizationFailure(
        CommandEnvelope command,
        Activity? processActivity,
        string operation,
        Exception exception,
        bool failedBatchDiscarded,
        int committedBefore,
        int expectedAfter,
        int observed,
        string durableConsequence,
        string recoveryExceptionType)
    {
        ProtectedDataDiagnosticRedactor.RecordActivityException(processActivity, exception, "pipeline");
        Log.PendingCommandFinalizationFailed(
            logger,
            Host.Id.GetId(),
            command.CorrelationId,
            operation,
            exception.GetType().Name,
            failedBatchDiscarded,
            committedBefore,
            expectedAfter,
            observed,
            durableConsequence,
            recoveryExceptionType);
    }

    private void RequirePendingFinalizerRecovery(int committedBefore, int expectedAfter)
    {
        _pendingFinalizerRecoveryRequired = true;
        _pendingFinalizerCommittedBefore = committedBefore;
        _pendingFinalizerExpectedAfter = expectedAfter;
    }

    private void ClearPendingFinalizerRecovery()
    {
        _pendingFinalizerRecoveryRequired = false;
        _pendingFinalizerCommittedBefore = -1;
        _pendingFinalizerExpectedAfter = -1;
    }

    private AggregateIdentity GetAggregateIdentityFromActorId() {
        string actorId = Host.Id.GetId();
        string[] parts = actorId.Split(':', 3);
        if (parts.Length != 3) {
            logger.LogError(
                "Cannot parse actor ID into AggregateIdentity: ActorId={ActorId}",
                actorId);

            throw new InvalidOperationException(
                $"Cannot parse actor ID into AggregateIdentity: {actorId}");
        }

        return new AggregateIdentity(parts[0], parts[1], parts[2]);
    }

    /// <returns>
    /// <c>true</c> when a publication-recovery entry is tracked for this range, meaning activation
    /// will re-arm the drain even if reminder registration fails.
    /// </returns>
    private async Task<bool> StoreDrainRecordAndRegisterReminderAsync(
        string trackingId,
        UnpublishedEventsRecord record) {
        // Stage the drain record (committed with the same SaveStateAsync batch)
        await StateManager.SetStateAsync(
            UnpublishedEventsRecord.GetStateKey(trackingId),
            record).ConfigureAwait(false);
        _ = await StateManager.TryRemoveStateAsync(EventBatchCommitWitnessKey).ConfigureAwait(false);

        // Story 4.4: this method is the single choke point covering ALL THREE drain-record creation
        // sites (first-pass publish failure, stale-checkpoint handoff, resume publish failure), so
        // staging the recovery entry here is what makes every drain record re-armable.
        PublicationIndexAddOutcome outcome = await TryStagePublicationIndexEntryAsync(
            trackingId,
            record.CorrelationId).ConfigureAwait(false);
        if (outcome == PublicationIndexAddOutcome.Added) {
            return true;
        }

        // The events are already committed on every path that reaches here, so refusing is not
        // an option; record the loss of the crash-window backstop instead. The drain record and
        // its reminder still drive publication. Keep AtCapacity and InvalidEntry diagnostics apart —
        // collapsing them made capacity look like the cause of blank-identity refusals.
        if (outcome == PublicationIndexAddOutcome.InvalidEntry) {
            Log.PublicationIndexEntryInvalid(
                logger,
                Host.Id.GetId(),
                trackingId,
                record.CorrelationId);
        }
        else {
            Log.PublicationIndexEntryRejected(
                logger,
                Host.Id.GetId(),
                trackingId,
                MaxOutstandingPublicationEntries);
        }

        return false;
    }

    /// <summary>Reads the single fixed publication-recovery index key, defaulting to an empty index.</summary>
    private async Task<UnpublishedPublicationIndex> ReadPublicationIndexAsync() {
        ConditionalValue<UnpublishedPublicationIndex> result = await StateManager
            .TryGetStateAsync<UnpublishedPublicationIndex>(UnpublishedPublicationIndex.StateKey)
            .ConfigureAwait(false);

        return result.HasValue && result.Value is not null
            ? result.Value
            : UnpublishedPublicationIndex.Empty;
    }

    /// <summary>
    /// Stages an index entry into the caller's existing batch. Never adds a round trip of its own
    /// and never commits: the caller's <c>SaveStateAsync</c> does that.
    /// </summary>
    /// <returns>Why the entry is tracked, or which of the two distinct refusals applied.</returns>
    private async Task<PublicationIndexAddOutcome> TryStagePublicationIndexEntryAsync(
        string messageId,
        string correlationId) {
        UnpublishedPublicationIndex index = await ReadPublicationIndexAsync().ConfigureAwait(false);
        var entry = new UnpublishedPublicationEntry(
            messageId,
            correlationId,
            IdempotencyTimeProvider.GetUtcNow());
        PublicationIndexAddOutcome outcome = index.TryAdd(
            entry,
            MaxOutstandingPublicationEntries,
            out UnpublishedPublicationIndex updated);
        if (outcome != PublicationIndexAddOutcome.Added) {
            return outcome;
        }

        await StateManager.SetStateAsync(UnpublishedPublicationIndex.StateKey, updated).ConfigureAwait(false);
        return PublicationIndexAddOutcome.Added;
    }

    /// <summary>Stages removal of an index entry into the caller's existing batch.</summary>
    /// <returns>The normalized post-removal owner set staged by this operation.</returns>
    private async Task<UnpublishedPublicationIndex> StagePublicationIndexRemovalAsync(string messageId) {
        UnpublishedPublicationIndex index = await ReadPublicationIndexAsync().ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(messageId)
            || !index.TryRemove(messageId, out UnpublishedPublicationIndex updated)) {
            return index;
        }

        await StateManager.SetStateAsync(UnpublishedPublicationIndex.StateKey, updated).ConfigureAwait(false);
        return updated;
    }

    /// <summary>
    /// Stages the <c>Recoverable</c> -> <c>Terminal</c> idempotency transition for a completed drain.
    /// </summary>
    private async Task<bool> CompleteRecoverableIdempotencyAsync(string messageId) {
        if (string.IsNullOrWhiteSpace(messageId)) {
            return false;
        }

        var checker = new IdempotencyChecker(
            StateManager,
            Host.LoggerFactory.CreateLogger<IdempotencyChecker>(),
            IdempotencyTimeProvider);
        return await checker
            .TryCompleteRecoverableAsync(
                messageId,
                IdempotencyTimeProvider.GetUtcNow().AddSeconds(IdempotencyRetentionSeconds))
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Story 4.4 fail-closed branch: discards the staged events rather than committing a range that
    /// recovery could never find. At capacity this surfaces the existing backpressure rejection; an
    /// invalid entry is a data defect and is surfaced under its own reason so operators are never
    /// told "too many pending commands" while the outstanding count sits far below the threshold.
    /// </summary>
    private async Task<CommandProcessingResult> RejectPublicationIndexRefusalAsync(
        CommandEnvelope command,
        string causationId,
        PublicationIndexAddOutcome outcome,
        PipelineState processingPipeline,
        ActorStateMachine stateMachine,
        string pipelineKeyPrefix,
        Activity? processActivity,
        long startTicks) {
        // Discard everything the persistence step staged. These events must NOT commit.
        try
        {
            await StateManager.ClearCacheAsync(CancellationToken.None).ConfigureAwait(false);
            _stateCacheUnsafe = false;
        }
        catch (Exception discardException)
        {
            _stateCacheUnsafe = true;
            throw CreateStateRemediationException(
                command.CorrelationId,
                "PublicationIndexRefusal",
                new InvalidOperationException("Publication recovery index refused the staged event batch."),
                "DiscardPublicationIndexRefusalBatch",
                discardException,
                discardException.GetType().Name,
                failedBatchDiscarded: false,
                durableStateObservation: "Unobserved");
        }

        UnpublishedPublicationIndex index = await ReadPublicationIndexAsync().ConfigureAwait(false);
        int outstanding = index.OwnerCount;
        int threshold = MaxOutstandingPublicationEntries;
        bool atCapacity = outcome == PublicationIndexAddOutcome.AtCapacity;
        string failureReason = atCapacity ? "BackpressureExceeded" : "PublicationIndexEntryInvalid";

        if (atCapacity) {
            Log.BackpressureRejected(
                logger,
                Host.Id.GetId(),
                command.CorrelationId,
                command.TenantId,
                command.Domain,
                command.AggregateId,
                outstanding,
                threshold);
        }
        else {
            Log.PublicationIndexEntryInvalid(
                logger, Host.Id.GetId(), command.MessageId, command.CorrelationId);
        }

        await stateMachine.CleanupPipelineAsync(pipelineKeyPrefix, command.CorrelationId)
            .ConfigureAwait(false);
        try
        {
            await StateManager.SaveStateAsync().ConfigureAwait(false);
        }
        catch (Exception cleanupSaveException)
        {
            bool cleanupCommitted = await InspectPipelineCleanupSaveFailureAsync(
                command.CorrelationId,
                $"{pipelineKeyPrefix}{command.CorrelationId}",
                "PublicationIndexRefusal",
                processingPipeline,
                cleanupSaveException).ConfigureAwait(false);
            if (cleanupSaveException is OperationCanceledException)
            {
                throw;
            }

            if (!cleanupCommitted)
            {
                throw;
            }
        }

        await WriteAdvisoryStatusAsync(
            command,
            CommandStatus.Rejected,
            failureReason: failureReason,
            retryable: false,
            recoveryReasonCode: failureReason).ConfigureAwait(false);
        LogStageTransition(CommandStatus.Rejected, command, causationId, startTicks);
        LogCommandCompletedSummary(command, causationId, CommandStatus.Rejected, startTicks);

        _ = (processActivity?.SetStatus(ActivityStatusCode.Error, failureReason));
        return atCapacity
            ? new CommandProcessingResult(
                Accepted: false,
                ErrorMessage: $"Backpressure exceeded: {outstanding} pending commands (threshold: {threshold})",
                CorrelationId: command.CorrelationId,
                BackpressureExceeded: true,
                BackpressurePendingCount: outstanding,
                BackpressureThreshold: threshold,
                FailureReason: failureReason)
            : new CommandProcessingResult(
                Accepted: false,
                ErrorMessage: "Publication recovery entry could not be recorded for the committed range.",
                CorrelationId: command.CorrelationId,
                EventCount: 0,
                FailureReason: failureReason,
                ResultPayloadWithheld: true);
    }

    /// <summary>
    /// Re-arms outstanding entries found at activation.
    /// <para>
    /// Two independent budgets. <see cref="MaxActivationProbeEntries"/> bounds how many entries are
    /// taken into a state-backed recovery path (unarmed drain re-arm or checkpoint rebuild);
    /// already-armed entries are skipped without charging it so a hot armed head cannot starve the
    /// unarmed tail. <see cref="MaxActivationRearmEntries"/> bounds how many successful reminder
    /// registrations or checkpoint rebuilds run in this activation. Failed reminder registration
    /// does not consume the re-arm budget — the entry stays unarmed for the next activation and
    /// later siblings still get a chance in this one.
    /// </para>
    /// <para>
    /// Unverifiable entries retain their checkpoint, envelopes, drain and index ownership for exact
    /// restore through the owning recovery path. Verification precedes any reminder stamp or handoff.
    /// </para>
    /// </summary>
    private async Task RearmOutstandingPublicationsAsync(UnpublishedPublicationIndex index) {
        AggregateIdentity identity = GetAggregateIdentityFromActorId();
        var stateMachine = new ActorStateMachine(StateManager, Host.LoggerFactory.CreateLogger<ActorStateMachine>());
        int start = await ReadRecoveryScanOffsetAsync(RecoveryScanProgress.PublicationKey, index.Entries.Count).ConfigureAwait(false);
        int next = start;
        int probes = 0;
        int work = 0;
        for (int visited = 0; visited < index.Entries.Count && work < MaxActivationRearmEntries; visited++)
        {
            int position = (int)(((long)start + visited) % index.Entries.Count);
            UnpublishedPublicationEntry? entry = index.Entries[position];
            string messageId = entry?.MessageId ?? string.Empty;
            bool charged = false;
            bool mutationStarted = false;
            try
            {
                if (entry is null || !entry.IsWellFormed)
                {
                    if (probes >= MaxActivationProbeEntries) { break; }
                    probes++;
                    charged = true;
                    next = (position + 1) % index.Entries.Count;
                    ReportRecoveryRetention(messageId, "publication_index_identity");
                    continue;
                }

                ConditionalValue<UnpublishedEventsRecord> drain = await StateManager
                    .TryGetStateAsync<UnpublishedEventsRecord>(UnpublishedEventsRecord.GetStateKey(messageId)).ConfigureAwait(false);
                if (drain.HasValue && drain.Value.ReminderArmedAt is not null)
                {
                    next = (position + 1) % index.Entries.Count;
                    continue;
                }
                if (probes >= MaxActivationProbeEntries) { break; }
                probes++;
                charged = true;
                next = (position + 1) % index.Entries.Count;
                if (drain.HasValue)
                {
                    UnpublishedEventsRecord record = drain.Value;
                    string? causation = await ReadVerifiedDrainCausationAsync(record, messageId).ConfigureAwait(false);
                    if (!string.Equals(record.CorrelationId, entry.CorrelationId, StringComparison.Ordinal)
                        || !string.Equals(record.GetTrackingIdentity(messageId), messageId, StringComparison.Ordinal)
                        || string.IsNullOrWhiteSpace(record.CommandType)
                        || await TryVerifyPersistedRangeAsync(identity, record.StartSequence, record.EndSequence,
                            record.EventCount, record.CorrelationId, causation).ConfigureAwait(false) is null)
                    {
                        ReportRecoveryRetention(messageId, "drain_evidence_invalid");
                        continue;
                    }
                    if (await RegisterDrainReminderAsync(messageId).ConfigureAwait(false))
                    {
                        mutationStarted = true;
                        await PersistReminderStampAsync(messageId, record).ConfigureAwait(false);
                        work++;
                    }
                    continue;
                }

                PipelineState? checkpoint = await stateMachine.LoadPipelineStateAsync(identity.PipelineKeyPrefix,
                    entry.CorrelationId).ConfigureAwait(false);
                if (checkpoint is null || checkpoint.CurrentStage != CommandStatus.EventsStored
                    || !string.Equals(checkpoint.MessageId, messageId, StringComparison.Ordinal)
                    || !string.Equals(checkpoint.CorrelationId, entry.CorrelationId, StringComparison.Ordinal)
                    || checkpoint.EventCount is not > 0 || !HasVerifiedCheckpointIdentity(identity, checkpoint))
                {
                    ReportRecoveryRetention(messageId, "checkpoint_evidence_invalid");
                    continue;
                }

                // Handoff verifies the exact envelopes once, before its first mutation.
                mutationStarted = true;
                await HandoffStaleCommittedCheckpointAsync(checkpoint, stateMachine, identity.PipelineKeyPrefix).ConfigureAwait(false);
                work++;
            }
            catch (Exception exception) when (exception is not (OperationCanceledException or ActorStateRemediationException)
                && !_stateCacheUnsafe)
            {
                if (!charged)
                {
                    if (probes >= MaxActivationProbeEntries) { break; }
                    probes++;
                    next = (position + 1) % index.Entries.Count;
                }
                if (mutationStarted && !(await TryDiscardFailedBatchAsync().ConfigureAwait(false)).Discarded)
                {
                    throw;
                }
                ReportRecoveryRetention(messageId, "publication_owner_read_or_rearm_failed");
            }
        }
        await PersistRecoveryScanOffsetAsync(RecoveryScanProgress.PublicationKey, start, next).ConfigureAwait(false);
    }

    /// <summary>
    /// Story 4.4: registers a drain reminder and, only once registration is CONFIRMED, stamps the
    /// just-committed record so a later activation knows a reminder is already live.
    /// <para>
    /// Two design points. First, the order is fail-closed: stamping BEFORE registration would let a
    /// crash in the window leave a record claiming to be armed when it is not, and activation would
    /// skip it forever, so the events would never publish. Stamping only after confirmed success
    /// means the worst case is a redundant re-registration -- one wasted re-arm slot and a reset due
    /// time, never a lost drain.
    /// </para>
    /// <para>
    /// Second, the record is passed in rather than re-read. The caller committed this exact instance
    /// microseconds earlier and an actor turn is single-threaded, so a read could only return the
    /// same value at the cost of a round trip. The extra SetState/SaveState is accepted here because
    /// this is the publish-FAILURE path, not the hot success path.
    /// </para>
    /// </summary>
    /// <param name="trackingId">The drain tracking identifier (the command message id).</param>
    /// <param name="committedRecord">The drain record the caller just committed.</param>
    /// <returns><c>true</c> when the reminder was registered.</returns>
    private async Task<bool> ArmDrainReminderAsync(
        string trackingId,
        UnpublishedEventsRecord committedRecord) {
        if (!await RegisterDrainReminderAsync(trackingId).ConfigureAwait(false)) {
            return false;
        }

        await PersistReminderStampAsync(trackingId, committedRecord).ConfigureAwait(false);
        return true;
    }

    private async Task PersistReminderStampAsync(
        string trackingId,
        UnpublishedEventsRecord committedRecord)
    {
        string stateKey = UnpublishedEventsRecord.GetStateKey(trackingId);
        UnpublishedEventsRecord stamped = committedRecord.MarkReminderArmed(
            IdempotencyTimeProvider.GetUtcNow());
        try
        {
            await StateManager.SetStateAsync(stateKey, stamped).ConfigureAwait(false);
            await StateManager.SaveStateAsync().ConfigureAwait(false);
        }
        catch (Exception saveException)
        {
            (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
                .ConfigureAwait(false);
            if (!discarded)
            {
                throw CreateStateRemediationException(
                    committedRecord.CorrelationId,
                    "ReminderStamp",
                    saveException,
                    "DiscardReminderStampBatch",
                    saveException,
                    discardExceptionType,
                    failedBatchDiscarded: false,
                    durableStateObservation: "Unobserved");
            }

            try
            {
                ConditionalValue<UnpublishedEventsRecord> observed = await StateManager
                    .TryGetStateAsync<UnpublishedEventsRecord>(stateKey)
                    .ConfigureAwait(false);
                if (observed.HasValue && observed.Value == stamped)
                {
                    if (saveException is OperationCanceledException)
                    {
                        throw;
                    }

                    return;
                }

                // Registration is already live. A pre-commit stamp failure deliberately leaves
                // the record unarmed so activation may safely re-register it later.
                if (observed.HasValue && observed.Value == committedRecord)
                {
                    if (saveException is OperationCanceledException)
                    {
                        throw;
                    }

                    return;
                }

                _stateCacheUnsafe = true;
                throw CreateStateRemediationException(
                    committedRecord.CorrelationId,
                    "ReminderStamp",
                    saveException,
                    "InspectReminderStampCommit",
                    new InvalidOperationException("Reminder stamp durable state is ambiguous."),
                    discardExceptionType,
                    failedBatchDiscarded: true,
                    durableStateObservation: "AmbiguousReminderStamp");
            }
            catch (ActorStateRemediationException)
            {
                throw;
            }
            catch (OperationCanceledException) when (saveException is OperationCanceledException)
            {
                throw;
            }
            catch (Exception inspectionException)
            {
                _stateCacheUnsafe = true;
                throw CreateStateRemediationException(
                    committedRecord.CorrelationId,
                    "ReminderStamp",
                    saveException,
                    "InspectReminderStampCommit",
                    inspectionException,
                    discardExceptionType,
                    failedBatchDiscarded: true,
                    durableStateObservation: "DurableInspectionFailed");
            }
        }
    }

    private async Task<bool> RegisterDrainReminderAsync(string trackingId) {
        try {
            (TimeSpan dueTime, TimeSpan period) = GetDrainReminderSchedule();
            _ = await RegisterReminderAsync(
                UnpublishedEventsRecord.GetReminderName(trackingId),
                null,
                dueTime,
                period).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            logger.LogWarning(
                ex,
                "Drain reminder registration failed: CorrelationId={CorrelationId}. Manual recovery may be needed.",
                trackingId);
            return false;
        }
    }

    private (TimeSpan DueTime, TimeSpan Period) GetDrainReminderSchedule() {
        EventDrainOptions options = drainOptions.Value;

        TimeSpan dueTime = options.InitialDrainDelay;
        if (dueTime < TimeSpan.Zero) {
            logger.LogWarning(
                "Invalid EventStore:Drain:InitialDrainDelay value {InitialDrainDelay}; defaulting to zero.",
                dueTime);
            dueTime = TimeSpan.Zero;
        }

        TimeSpan period = options.DrainPeriod;
        if (period <= TimeSpan.Zero) {
            logger.LogWarning(
                "Invalid EventStore:Drain:DrainPeriod value {DrainPeriod}; defaulting to 00:01:00.",
                period);
            period = TimeSpan.FromMinutes(1);
        }

        TimeSpan maxPeriod = options.MaxDrainPeriod;
        if (maxPeriod <= TimeSpan.Zero) {
            logger.LogWarning(
                "Invalid EventStore:Drain:MaxDrainPeriod value {MaxDrainPeriod}; defaulting to 00:30:00.",
                maxPeriod);
            maxPeriod = TimeSpan.FromMinutes(30);
        }

        if (period > maxPeriod) {
            logger.LogWarning(
                "EventStore:Drain:DrainPeriod ({DrainPeriod}) exceeds MaxDrainPeriod ({MaxDrainPeriod}); clamping to max.",
                period,
                maxPeriod);
            period = maxPeriod;
        }

        return (dueTime, period);
    }

    private static void SetActivityTags(Activity? activity, CommandEnvelope command) {
        if (activity is null) {
            return;
        }

        _ = activity.SetTag(EventStoreActivitySource.TagCorrelationId, command.CorrelationId);
        _ = activity.SetTag(EventStoreActivitySource.TagTenantId, command.TenantId);
        _ = activity.SetTag(EventStoreActivitySource.TagDomain, command.Domain);
        _ = activity.SetTag(EventStoreActivitySource.TagAggregateId, command.AggregateId);
        _ = activity.SetTag(EventStoreActivitySource.TagCommandType, command.CommandType);
    }

    private static string GetEventTypeName(Hexalith.EventStore.Contracts.Events.IEventPayload eventPayload) =>
        eventPayload is Hexalith.EventStore.Contracts.Events.ISerializedEventPayload serializedPayload
            ? serializedPayload.EventTypeName
            : eventPayload.GetType().Name;

    private static bool TryGetFallbackParentContext(CommandEnvelope command, out ActivityContext parentContext) {
        parentContext = default;

        if (command.Extensions is null ||
            !command.Extensions.TryGetValue(TraceParentExtensionKey, out string? traceParent) ||
            string.IsNullOrWhiteSpace(traceParent)) {
            return false;
        }

        _ = command.Extensions.TryGetValue(TraceStateExtensionKey, out string? traceState);
        return ActivityContext.TryParse(traceParent, traceState, out parentContext);
    }

    private static bool CanRepresentCommittedEvents(PipelineState pipelineState)
    {
        ArgumentNullException.ThrowIfNull(pipelineState);
        return pipelineState.EventCount is > 0
            || pipelineState.CurrentStage is CommandStatus.EventsStored
                or CommandStatus.EventsPublished
                or CommandStatus.Completed
                or CommandStatus.PublishFailed;
    }

    private static bool HasCompletePipelineIdentity(PipelineState pipelineState)
    {
        ArgumentNullException.ThrowIfNull(pipelineState);
        return !string.IsNullOrWhiteSpace(pipelineState.MessageId)
            && !string.IsNullOrWhiteSpace(pipelineState.CausationId)
            && !string.IsNullOrWhiteSpace(pipelineState.CommandType);
    }

    private async Task HandoffStaleCommittedCheckpointAsync(
        PipelineState stalePipeline,
        ActorStateMachine stateMachine,
        string pipelineKeyPrefix)
    {
        string staleMessageId = stalePipeline.MessageId
            ?? throw new InvalidOperationException("A stale committed checkpoint requires a message identity.");
        IReadOnlyList<EventEnvelope>? verified = await TryVerifyCheckpointAsync(
            GetAggregateIdentityFromActorId(), stalePipeline).ConfigureAwait(false);
        if (verified is null)
        {
            throw new InvalidOperationException("A stale checkpoint has unverifiable persisted recovery evidence.");
        }

        int eventCount = stalePipeline.EventCount!.Value;

        if (eventCount == 0)
        {
            await stateMachine.CleanupPipelineAsync(pipelineKeyPrefix, stalePipeline.CorrelationId)
                .ConfigureAwait(false);
            _ = await StateManager.TryRemoveStateAsync(EventBatchCommitWitnessKey).ConfigureAwait(false);
            UnpublishedPublicationIndex currentIndex = await ReadPublicationIndexAsync()
                .ConfigureAwait(false);
            await StagePendingCommandCountAsync(currentIndex.OwnerCount).ConfigureAwait(false);
            try
            {
                await StateManager.SaveStateAsync().ConfigureAwait(false);
            }
            catch (Exception saveException)
            {
                bool committed = await InspectStaleHandoffSaveFailureAsync(
                    stalePipeline,
                    pipelineKeyPrefix,
                    expectedDrain: null,
                    currentIndex,
                    saveException).ConfigureAwait(false);
                if (saveException is OperationCanceledException)
                {
                    throw;
                }

                if (!committed)
                {
                    throw;
                }
            }

            return;
        }

        // Use the checkpoint's persisted committed range -- NEVER re-derive it from the mutable stream
        // head, which an interleaved different-correlation command may have advanced past this command's
        // events. The caller guards against a legacy checkpoint that lacks the range, so it is required here.
        long startSequence = stalePipeline.StartSequence
            ?? throw new InvalidOperationException("Cannot hand off a stale committed checkpoint without a persisted start sequence.");
        long endSequence = stalePipeline.EndSequence
            ?? throw new InvalidOperationException("Cannot hand off a stale committed checkpoint without a persisted end sequence.");
        if (startSequence < 1 || endSequence < startSequence || (endSequence - startSequence + 1) != eventCount)
        {
            throw new InvalidOperationException("Cannot hand off a stale committed checkpoint with an invalid event range.");
        }

        var unpublishedRecord = new UnpublishedEventsRecord(
            stalePipeline.CorrelationId,
            startSequence,
            endSequence,
            eventCount,
            stalePipeline.CommandType,
            stalePipeline.RejectionEventType is not null,
            IdempotencyTimeProvider.GetUtcNow(),
            RetryCount: 0,
            LastFailureReason: "stale_checkpoint_handoff",
            MessageId: staleMessageId,
            CausationId: stalePipeline.CausationId)
        {
            RejectionEventType = stalePipeline.RejectionEventType,
            StatusVersion = stalePipeline.StatusVersion,
        };

        _ = await StoreDrainRecordAndRegisterReminderAsync(staleMessageId, unpublishedRecord)
            .ConfigureAwait(false);
        await stateMachine.CleanupPipelineAsync(pipelineKeyPrefix, stalePipeline.CorrelationId)
            .ConfigureAwait(false);
        UnpublishedPublicationIndex updatedIndex = await ReadPublicationIndexAsync().ConfigureAwait(false);
        await StagePendingCommandCountAsync(updatedIndex.OwnerCount).ConfigureAwait(false);
        try
        {
            await StateManager.SaveStateAsync().ConfigureAwait(false);
        }
        catch (Exception saveException)
        {
            bool committed = await InspectStaleHandoffSaveFailureAsync(
                stalePipeline,
                pipelineKeyPrefix,
                unpublishedRecord,
                updatedIndex,
                saveException).ConfigureAwait(false);
            if (saveException is OperationCanceledException)
            {
                throw;
            }

            if (!committed)
            {
                throw;
            }
        }

        // Story 4.4: stamp on success so activation does not re-register a live reminder.
        _ = await ArmDrainReminderAsync(staleMessageId, unpublishedRecord).ConfigureAwait(false);

        Log.StaleCommittedCheckpointHandedOff(
            logger,
            stalePipeline.CorrelationId,
            staleMessageId,
            stalePipeline.CurrentStage.ToString(),
            eventCount);
    }

    /// <summary>
    /// Resumes from EventsStored stage after crash recovery (AC #2, #8).
    /// Events are already persisted -- skip re-persistence, proceed directly to terminal.
    /// </summary>
    private async Task<CommandProcessingResult> ResumeFromEventsStoredAsync(
        CommandEnvelope command,
        string causationId,
        PipelineState existingPipeline,
        IdempotencyChecker idempotencyChecker,
        ActorStateMachine stateMachine,
        string pipelineKeyPrefix,
        Activity? processActivity,
        long startTicks) {
        IReadOnlyList<EventEnvelope>? persistedEvents = await TryVerifyCheckpointAsync(
            command.AggregateIdentity, existingPipeline).ConfigureAwait(false);
        if (persistedEvents is null
            || !CreateCommandProcessingIdentity(command).Matches(existingPipeline)
            || !string.Equals(command.CorrelationId, existingPipeline.CorrelationId, StringComparison.Ordinal))
        {
            Log.PipelineIdentityConflict(logger, command.CorrelationId, command.MessageId,
                existingPipeline.CurrentStage.ToString());
            _ = processActivity?.SetStatus(ActivityStatusCode.Error, "CommandIdentityConflict");
            return new CommandProcessingResult(false, "command_identity_conflict", command.CorrelationId);
        }

        int eventCount = existingPipeline.EventCount!.Value;
        bool rangeProofVerified = eventCount > 0;
        PipelineState? eventsPublishedState = null;

        if (eventCount > 0) {
            await RecoverPayloadProtectionCompletionsAsync(command.AggregateIdentity).ConfigureAwait(false);
            EventPublishResult publishResult = await eventPublisher
                .PublishEventsAsync(
                    command.AggregateIdentity,
                    persistedEvents,
                    command.CorrelationId,
                    triggerProjectionUpdate: false)
                .ConfigureAwait(false);

            if (!publishResult.Success) {
                return await CompletePublishFailedAsync(
                    command,
                    causationId,
                    stateMachine,
                    pipelineKeyPrefix,
                    idempotencyChecker,
                    existingPipeline,
                    publishResult.FailureReason,
                    persistedEvents,
                    processActivity,
                    startTicks).ConfigureAwait(false);
            }

            eventsPublishedState = new PipelineState(
                command.CorrelationId,
                CommandStatus.EventsPublished,
                command.CommandType,
                existingPipeline.StartedAt,
                EventCount: existingPipeline.EventCount,
                RejectionEventType: existingPipeline.RejectionEventType,
                MessageId: existingPipeline.MessageId,
                CausationId: existingPipeline.CausationId,
                StartSequence: existingPipeline.StartSequence,
                EndSequence: existingPipeline.EndSequence) { StatusVersion = existingPipeline.StatusVersion };

            LogStageTransition(CommandStatus.EventsPublished, command, causationId, startTicks);
            await WriteAdvisoryStatusAsync(command, CommandStatus.EventsPublished).ConfigureAwait(false);
        }

        bool accepted = existingPipeline.RejectionEventType is null;
        string? errorMessage = existingPipeline.RejectionEventType is not null
            ? $"Domain rejection: {existingPipeline.RejectionEventType}"
            : null;

        CommandProcessingResult result = await CompleteTerminalAsync(
            command,
            causationId,
            idempotencyChecker,
            stateMachine,
            pipelineKeyPrefix,
            accepted,
            eventCount,
            errorMessage,
            existingPipeline,
            eventsPublishedState,
            processActivity,
            startTicks,
            rejectionEventType: existingPipeline.RejectionEventType,
            rangeProofVerified: rangeProofVerified).ConfigureAwait(false);

        logger.LogInformation(
            "Resume completed: Actor {ActorId}, CorrelationId={CorrelationId}, Tenant={TenantId}, Domain={Domain}, AggregateId={AggregateId}, CommandType={CommandType}",
            Host.Id,
            command.CorrelationId,
            command.TenantId,
            command.Domain,
            command.AggregateId,
            command.CommandType);

        return result;
    }

    private async Task<IReadOnlyList<EventEnvelope>> LoadPersistedEventsRangeAsync(
        AggregateIdentity identity,
        long startSequence,
        long endSequence) {
        await RecoverPayloadProtectionCompletionsAsync(identity).ConfigureAwait(false);
        if (startSequence < 1) {
            throw new InvalidOperationException(
                $"Invalid drain event range for {identity.ActorId}: startSequence={startSequence}, endSequence={endSequence}.");
        }

        if (endSequence < startSequence) {
            throw new InvalidOperationException(
                $"Invalid drain event range for {identity.ActorId}: startSequence={startSequence}, endSequence={endSequence}.");
        }

        if (endSequence > int.MaxValue)
        {
            throw new InvalidOperationException("The persisted range exceeds the current reader sequence boundary.");
        }

        int count = checked((int)(endSequence - startSequence + 1));
        if (count == 0) {
            return [];
        }

        EventEnvelope[] events = await ReadEventsRangeAsync(identity, (int)startSequence, count, recoveryRead: true)
            .ConfigureAwait(false);

        return events
            .OrderBy(x => x.SequenceNumber)
            .ToList();
    }

    private async Task<CommandProcessingResult> CompletePublishFailedAsync(
        CommandEnvelope command,
        string causationId,
        ActorStateMachine stateMachine,
        string pipelineKeyPrefix,
        IdempotencyChecker idempotencyChecker,
        PipelineState existingPipeline,
        string? failureReason,
        IReadOnlyList<EventEnvelope>? persistedEvents,
        Activity? processActivity,
        long startTicks) {
        CommandProcessingResult failResult = CreatePublishFailedResult(
            command.CorrelationId,
            existingPipeline.EventCount ?? 0,
            failureReason,
            existingPipeline.RejectionEventType) with { StatusVersion = existingPipeline.StatusVersion };
        int eventCount = existingPipeline.EventCount ?? 0;
        bool shouldRegisterReminder = false;
        bool recoveryEntryTracked = false;
        int drainAttemptCount = 0;
        UnpublishedEventsRecord? committedDrainRecord = null;
        UnpublishedPublicationIndex? expectedPublicationIndex = null;
        UnpublishedPublicationIndex? originalPublicationIndex = null;
        int originalPendingCount = 0;
        bool recoverySaveAttempted = false;

        try
        {
        originalPublicationIndex = await ReadPublicationIndexAsync().ConfigureAwait(false);
        originalPendingCount = await ReadPendingCommandCountAsync().ConfigureAwait(false);
        var publishFailedState = new PipelineState(
            command.CorrelationId,
            CommandStatus.PublishFailed,
            command.CommandType,
            existingPipeline.StartedAt,
            EventCount: existingPipeline.EventCount,
            RejectionEventType: existingPipeline.RejectionEventType,
            MessageId: existingPipeline.MessageId,
            CausationId: existingPipeline.CausationId,
            StartSequence: existingPipeline.StartSequence,
            EndSequence: existingPipeline.EndSequence) { StatusVersion = existingPipeline.StatusVersion };
        await stateMachine.CheckpointAsync(pipelineKeyPrefix, publishFailedState).ConfigureAwait(false);

        await stateMachine.CleanupPipelineAsync(pipelineKeyPrefix, command.CorrelationId)
            .ConfigureAwait(false);

        CommandProcessingIdentity resumeIdentity = CreateCommandProcessingIdentity(command);
        await RecordIdempotencyAsync(
            idempotencyChecker,
            resumeIdentity,
            failResult,
            IdempotencyRecordDisposition.Recoverable).ConfigureAwait(false);

        // Story 4.2: Store drain record for recovery on resume path (committed in same atomic batch)
        if (eventCount > 0) {
            bool hasRange = false;
            long startSequence = 0;
            long endSequence = 0;

            if (persistedEvents is { Count: > 0 }) {
                startSequence = persistedEvents.Min(e => e.SequenceNumber);
                endSequence = persistedEvents.Max(e => e.SequenceNumber);
                hasRange = true;
            }
            else if (existingPipeline.StartSequence is long checkpointStart
                && existingPipeline.EndSequence is long checkpointEnd) {
                // Use the checkpoint's persisted committed range -- never re-derive from the mutable
                // stream head, which an interleaved command may have advanced past this command's events.
                startSequence = checkpointStart;
                endSequence = checkpointEnd;
                hasRange = true;
            }

            if (hasRange
                && startSequence >= 1
                && endSequence >= startSequence
                && (endSequence - startSequence + 1) == eventCount) {
                string drainTrackingId = existingPipeline.MessageId ?? command.MessageId;

                // Story 4.4: a drain record for this same range may already exist -- resume can run
                // repeatedly for one committed range. Carry its attempt count AND the Story 4.4
                // durability flags forward: resetting DeadLettered would allow a second dead-letter
                // publish, and clearing ReminderArmedAt would force activation to re-register and
                // reset the reminder due time on every resume.
                ConditionalValue<UnpublishedEventsRecord> existingDrain = await StateManager
                    .TryGetStateAsync<UnpublishedEventsRecord>(
                        UnpublishedEventsRecord.GetStateKey(drainTrackingId))
                    .ConfigureAwait(false);
                UnpublishedEventsRecord? priorDrain = existingDrain.HasValue ? existingDrain.Value : null;
                drainAttemptCount = priorDrain is null
                    ? 0
                    : UnpublishedEventsRecord.NormalizeRetryCount(priorDrain.RetryCount);

                string? drainRejectionEventType = !string.IsNullOrWhiteSpace(existingPipeline.RejectionEventType)
                    ? existingPipeline.RejectionEventType
                    : priorDrain?.IsRejection == true
                        ? priorDrain.RejectionEventType
                        : null;
                bool isRejection = existingPipeline.RejectionEventType is not null
                    || (priorDrain?.IsRejection ?? false);

                var unpublishedRecord = new UnpublishedEventsRecord(
                    command.CorrelationId,
                    startSequence,
                    endSequence,
                    eventCount,
                    command.CommandType,
                    isRejection,
                    IdempotencyTimeProvider.GetUtcNow(),
                    RetryCount: drainAttemptCount,
                    LastFailureReason: failureReason,
                    MessageId: drainTrackingId,
                    DeadLettered: priorDrain?.DeadLettered ?? false,
                    ReminderArmedAt: priorDrain?.ReminderArmedAt,
                    CausationId: resumeIdentity.CausationId)
                {
                    RejectionEventType = drainRejectionEventType,
                    StatusVersion = existingPipeline.StatusVersion,
                };
                recoveryEntryTracked = await StoreDrainRecordAndRegisterReminderAsync(
                    drainTrackingId,
                    unpublishedRecord).ConfigureAwait(false);
                committedDrainRecord = unpublishedRecord;
                shouldRegisterReminder = priorDrain?.ReminderArmedAt is null;
            }
            else {
                throw new InvalidOperationException(
                    $"Unable to determine drain sequence range during resume publish failure: CorrelationId={command.CorrelationId}, EventCount={eventCount}, StartSequence={startSequence}, EndSequence={endSequence}.");
            }
        }

        expectedPublicationIndex = await ReadPublicationIndexAsync().ConfigureAwait(false);
        await StagePendingCommandCountAsync(expectedPublicationIndex.OwnerCount).ConfigureAwait(false);
        recoverySaveAttempted = true;
        await StateManager.SaveStateAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            if (!recoverySaveAttempted)
            {
                (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
                    .ConfigureAwait(false);
                if (!discarded)
                {
                    throw CreateStateRemediationException(
                        command.CorrelationId,
                        "PublishFailedRecovery",
                        ex,
                        "DiscardPublicationRecoveryBatch",
                        ex,
                        discardExceptionType,
                        failedBatchDiscarded: false,
                        durableStateObservation: "Unobserved");
                }

                throw;
            }

            bool committed;
            if (committedDrainRecord is not null)
            {
                (committed, _) = await InspectPublicationRecoverySaveFailureAsync(
                    command,
                    committedDrainRecord,
                    failResult,
                    idempotencyChecker,
                    pipelineKeyPrefix,
                    ex,
                    existingPipeline,
                    originalPublicationIndex
                        ?? throw new InvalidOperationException("Publication recovery original index was not captured."),
                    originalPendingCount,
                    expectedPublicationIndex
                        ?? throw new InvalidOperationException("Publication recovery index was not staged."))
                    .ConfigureAwait(false);
            }
            else
            {
                committed = await InspectIdempotencyCleanupSaveFailureAsync(
                    command,
                    failResult,
                    idempotencyChecker,
                    $"{pipelineKeyPrefix}{command.CorrelationId}",
                    "PublishFailedRecovery",
                    existingPipeline,
                    IdempotencyCheckOutcome.RetryableRecoverable,
                    ex,
                    expectedPublicationIndex
                        ?? throw new InvalidOperationException("Publication recovery index was not staged."))
                    .ConfigureAwait(false);
            }

            if (ex is OperationCanceledException)
            {
                throw;
            }

            if (!committed)
            {
                if (IsRetryablePersistenceConflict(ex))
                {
                    throw new ConcurrencyConflictException(
                        command.CorrelationId,
                        command.AggregateId,
                        command.TenantId,
                        conflictSource: "StateStore",
                        innerException: ex,
                        messageId: command.MessageId);
                }

                throw;
            }
        }

        // Story 4.2: Register drain reminder AFTER successful commit
        // Story 4.4: and stamp the record, so activation neither resets its schedule nor spends a
        // re-arm slot on a reminder that is already live.
        bool drainReminderArmed = shouldRegisterReminder
            && committedDrainRecord is not null
            && await ArmDrainReminderAsync(
                existingPipeline.MessageId ?? command.MessageId,
                committedDrainRecord).ConfigureAwait(false);

        LogStageTransition(CommandStatus.PublishFailed, command, causationId, startTicks);

        bool drainBudgetExhausted = committedDrainRecord is not null
            && committedDrainRecord.IsDrainBudgetExhausted(MaxDrainAttempts);

        // Story 4.4 (AC3): same retryability contract as the first-pass PublishFailed status.
        await WriteAdvisoryStatusAsync(
            command,
            CommandStatus.PublishFailed,
            failureReason,
            existingPipeline.EventCount,
            committedDrainRecord?.RejectionEventType ?? existingPipeline.RejectionEventType,
            retryable: !drainBudgetExhausted && (drainReminderArmed || recoveryEntryTracked),
            recoveryReasonCode: drainBudgetExhausted
                ? DrainReasonCodes.AttemptsExhausted
                : DrainReasonCodes.PublishFailed,
            drainAttemptCount: drainAttemptCount).ConfigureAwait(false);
        LogCommandCompletedSummary(command, causationId, CommandStatus.PublishFailed, startTicks);

        _ = (processActivity?.SetTag("eventstore.publish_failed", true));
        _ = (processActivity?.SetTag("eventstore.drain_scheduled", true));
        _ = (processActivity?.SetStatus(
            failResult.Accepted ? ActivityStatusCode.Ok : ActivityStatusCode.Error,
            failResult.Accepted ? null : "PublishFailed"));
        return failResult;
    }

    private static CommandProcessingResult CreatePublishFailedResult(
        string correlationId,
        int eventCount,
        string? failureReason,
        string? rejectionEventType) {
        bool accepted = string.IsNullOrWhiteSpace(rejectionEventType);
        string? errorMessage = accepted
            ? null
            : $"Domain rejection: {rejectionEventType}";

        return new CommandProcessingResult(
            Accepted: accepted,
            ErrorMessage: errorMessage,
            CorrelationId: correlationId,
            EventCount: eventCount,
            RejectionEventType: rejectionEventType,
            FailureReason: failureReason,
            ResultPayloadWithheld: true);
    }

    private async Task<EventEnvelope[]> ReadEventsRangeAsync(
        AggregateIdentity identity,
        int startSequence,
        int count,
        bool recoveryRead = false) {
        if (count <= 0) {
            return [];
        }

        long endExclusive = (long)startSequence + count;
        if (startSequence < 1 || endExclusive - 1 > int.MaxValue)
        {
            throw new InvalidOperationException("The event range exceeds the current reader sequence boundary.");
        }

        // Missing evidence must be inspected before a persisted count can force a huge allocation.
        var events = new List<EventEnvelope>(Math.Min(count, 256));
        for (long seq = startSequence; seq < endExclusive; seq++) {
            ConditionalValue<EventEnvelope> result;
            try
            {
                result = await StateManager.TryGetStateAsync<EventEnvelope>($"{identity.EventStreamKeyPrefix}{seq}")
                    .ConfigureAwait(false);
            }
            catch (Exception exception) when (recoveryRead && exception is not (OperationCanceledException or JsonException or EventDeserializationException or InvalidDataException))
            {
                throw new DrainStateStoreException("Persisted recovery event read failed; original evidence remains retained.", exception);
            }

            if (!result.HasValue) {
                throw new MissingEventException(seq, identity.TenantId, identity.Domain, identity.AggregateId);
            }

            LegacyEventReadGuard.RequireUnversioned(result.Value);
            events.Add(result.Value);
        }

        return [.. events];
    }

    /// <summary>
    /// Story 22.7b: pre-domain readability boundary. Walks every rehydrated envelope, calls the
    /// metadata-aware typed unprotect entry point, and returns a list of envelopes whose payload
    /// bytes are safe to forward to a domain service (or any caller that needs plaintext). Throws
    /// <see cref="ProtectedDataUnreadableException"/> with a safe reason code (no provider
    /// exception text, no payload bytes, no key alias) when any event is provider-opaque or the
    /// provider classifies it as unreadable.
    /// </summary>
    private async Task<IReadOnlyList<EventEnvelope>> EnsureEventsReadableForDomainAsync(
        AggregateIdentity identity,
        IReadOnlyList<EventEnvelope> events,
        CancellationToken cancellationToken) {
        if (events.Count == 0) {
            return events;
        }

        var readable = new List<EventEnvelope>(events.Count);
        foreach (EventEnvelope envelope in events) {
            EventStorePayloadProtectionMetadata storedMetadata = EventStorePayloadProtectionMetadataCarrier
                .Read(envelope.Extensions);

            // Story 22.7c: route every fail-closed rehydrate decision through the canonical
            // ProtectedDataReadabilityDecisionFactory so the actor, publisher, snapshot manager,
            // and stream reader emit decisions with identical shape.
            if (storedMetadata.State == PayloadProtectionState.ProviderOpaque) {
                ProtectedDataReadabilityDecision opaqueDecision = ProtectedDataReadabilityDecisionFactory.FromMetadata(
                    storedMetadata,
                    ProtectedDataDecisionStage.Rehydrate,
                    identity.TenantId,
                    identity.Domain,
                    identity.AggregateId,
                    envelope.SequenceNumber);
                throw new ProtectedDataUnreadableException(
                    opaqueDecision.UnreadableReason!.Value,
                    stage: ProtectedDataReadabilityDecisionStageCodes.From(opaqueDecision.Stage),
                    sequenceNumber: envelope.SequenceNumber);
            }

            bool engineRepresentation = payloadProtectionService is Hexalith.EventStore.PayloadProtection.InteractionPayloadProtectionService
                && SealedPayloadDistributionGuard.IsEngineEnvelope(envelope, storedMetadata);
            if (engineRepresentation)
            {
                if (envelope.ApplicationPayloadDigest is null) { throw new InvalidOperationException("LogicalDigestMismatch"); }
                EventLogicalDigest.RequireMatching(envelope, envelope.SerializationFormat, envelope.Payload);
            }
            PayloadUnprotectionOutcome outcome;
            bool hasErasedContent = false;
            try {
                PayloadReplayResult replay = payloadProtectionService is Hexalith.EventStore.PayloadProtection.InteractionPayloadProtectionService
                    ? await payloadProtectionService
                    .TryReplayEventPayloadAsync(
                        identity,
                        envelope.EventTypeName,
                        envelope.Payload,
                        envelope.SerializationFormat,
                        storedMetadata,
                        new PayloadProtectionOccurrenceContext(checked((ulong)envelope.SequenceNumber),
                            PayloadProtectionPayloadKind.Event, envelope.EventTypeName),
                        cancellationToken)
                    .ConfigureAwait(false)
                    : new(await payloadProtectionService.TryUnprotectEventPayloadAsync(identity, envelope.EventTypeName,
                        envelope.Payload, envelope.SerializationFormat, storedMetadata, cancellationToken).ConfigureAwait(false));
                outcome = replay.Outcome;
                hasErasedContent = replay.HasErasedContent;
            }
            catch (OperationCanceledException) {
                throw;
            }
            catch {
                outcome = PayloadUnprotectionOutcome.Unreadable(
                    UnreadableProtectedDataReason.ProviderUnavailable,
                    storedMetadata);
            }

            ProtectedDataReadabilityDecision decision = ProtectedDataReadabilityDecisionFactory.FromOutcome(
                outcome,
                ProtectedDataDecisionStage.Rehydrate,
                identity.TenantId,
                identity.Domain,
                identity.AggregateId,
                envelope.SequenceNumber);
            if (!decision.IsReadable) {
                throw new ProtectedDataUnreadableException(
                    decision.UnreadableReason!.Value,
                    stage: ProtectedDataReadabilityDecisionStageCodes.From(decision.Stage),
                    sequenceNumber: envelope.SequenceNumber);
            }

            // The actor's legacy replay route is still active for V1 events. Check
            // the application-owned logical digest before forwarding plaintext to
            // a domain service; older V1 rows without the additive field remain valid.
            if (hasErasedContent && !engineRepresentation) { throw new InvalidOperationException("ErasedReplayMismatch"); }
            if (!engineRepresentation)
            {
                EventLogicalDigest.RequireMatching(envelope, outcome.SerializationFormat!, outcome.PayloadBytes!);
            }

            readable.Add(envelope with {
                Payload = outcome.PayloadBytes!,
                SerializationFormat = outcome.SerializationFormat!,
            });
        }

        return readable;
    }

    internal static ContractEventEnvelope ToContractEventEnvelope(EventEnvelope envelope) =>
        new(
            new ContractEventMetadata(
                envelope.MessageId,
                envelope.AggregateId,
                envelope.AggregateType,
                envelope.TenantId,
                envelope.Domain,
                envelope.SequenceNumber,
                envelope.GlobalPosition,
                envelope.Timestamp,
                envelope.CorrelationId,
                envelope.CausationId,
                envelope.UserId,
                envelope.DomainServiceVersion,
                envelope.EventTypeName,
                envelope.MetadataVersion,
                envelope.SerializationFormat) {
                EventContractType = envelope.EventContractType,
                PayloadVersion = envelope.PayloadVersion,
            },
            envelope.Payload,
            envelope.Extensions is null ? null : new Dictionary<string, string>(envelope.Extensions));

    private DaprProductionLogicalEventReader? TryCreateProductionReader(string domain)
    {
        if (serviceProvider is not IKeyedServiceProvider keyedServices || string.IsNullOrWhiteSpace(domain))
        {
            return null;
        }

        return DaprProductionLogicalEventReader.FromCallerPin(
            StateManager,
            payloadProtectionService,
            keyedServices.GetKeyedService<EventEvolutionManifestCandidate>(domain), trustedDomainReplay: true);
    }

    private async Task<string> ResolveAggregateTypeAsync(CommandEnvelope command, CancellationToken cancellationToken) {
        if (commandAggregateTypeResolver is not null) {
            string? resolved = await commandAggregateTypeResolver
                .ResolveAsync(command, cancellationToken)
                .ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(resolved)) {
                return resolved.Trim();
            }
        }

        return command.Domain;
    }

    private static CommandProcessingIdentity CreateCommandProcessingIdentity(CommandEnvelope command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return new CommandProcessingIdentity(
            command.MessageId,
            string.IsNullOrWhiteSpace(command.CausationId) ? command.MessageId : command.CausationId,
            command.CommandType);
    }

    private async ValueTask EnsureExecutionFenceAsync(
        IdempotencyExecutionContext? executionContext,
        CommandEnvelope command,
        CancellationToken cancellationToken)
    {
        if (executionContext is null)
        {
            return;
        }

        IdempotencyExecutionContextProtector protector = executionContextProtector
            ?? throw new InvalidOperationException("Idempotency execution-fence validation is unavailable.");
        try
        {
            await protector.ValidateAsync(executionContext, command, cancellationToken).ConfigureAwait(false);
        }
        catch (ActorInvokeException error) when (
            error.ActualExceptionType == typeof(InvalidOperationException).FullName
            && error.Message == "The idempotency execution authority is no longer current.")
        {
            // Preserve the admission actor's exact safe denial across this second actor boundary.
            // Other transport failures remain opaque and fail closed.
            throw new InvalidOperationException("The idempotency execution authority is no longer current.", error);
        }
    }

    private Task RecordIdempotencyAsync(
        IdempotencyChecker idempotencyChecker,
        CommandProcessingIdentity identity,
        CommandProcessingResult result,
        IdempotencyRecordDisposition disposition)
    {
        ArgumentNullException.ThrowIfNull(idempotencyChecker);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(result);

        return idempotencyChecker.RecordAsync(
            identity,
            result,
            IdempotencyTimeProvider.GetUtcNow().AddSeconds(IdempotencyRetentionSeconds),
            disposition);
    }

    /// <summary>
    /// Handles infrastructure failures by routing to dead-letter and transitioning to Rejected.
    /// Dead-letter publication is best-effort and non-blocking (AC #7).
    /// Dead-letter publication happens BEFORE SaveStateAsync (task 6.7).
    /// </summary>
    private async Task<CommandProcessingResult> HandleInfrastructureFailureAsync(
        CommandEnvelope command,
        string causationId,
        CommandStatus failureStage,
        Exception exception,
        ActorStateMachine stateMachine,
        string pipelineKeyPrefix,
        Activity? processActivity,
        long startTicks,
        int? eventCount,
        CancellationToken cancellationToken,
        bool logicalReadFailure = false) {
        bool logicalReadRejected = logicalReadFailure && LogicalEventReadRejection.IsRejection(exception);
        string safeFailureReason = logicalReadRejected
            ? ProtectedDataDiagnosticRedactor.BuildSafeText(LogicalEventReadRejection.ReasonCode, failureStage.ToString())
            : ProtectedDataDiagnosticRedactor.RedactException(exception, failureStage.ToString());
        Log.InfrastructureFailure(logger, command.CorrelationId, causationId, command.TenantId, command.Domain, command.AggregateId, command.CommandType, failureStage.ToString(), exception.GetType().Name, safeFailureReason);
        _ = (processActivity?.SetStatus(ActivityStatusCode.Error, "InfrastructureFailure"));

        // Discard any events/metadata staged by the failed persistence step before recording the
        // rejection; otherwise the SaveStateAsync below would durably commit those staged events
        // together with the Rejected result, leaving them persisted but never published. Mirrors the
        // concurrency-conflict path, which already clears the cache before staging its outcome.
        try
        {
            await StateManager.ClearCacheAsync(CancellationToken.None).ConfigureAwait(false);
            _stateCacheUnsafe = false;
        }
        catch (Exception remediationException)
        {
            throw await CreateRemediationExceptionAsync(
                command.CorrelationId,
                failureStage.ToString(),
                exception,
                "ClearCache",
                remediationException,
                attemptDiscard: true).ConfigureAwait(false);
        }

        var deadLetterMessage = DeadLetterMessage.FromException(
            command, failureStage, exception, eventCount);
        if (logicalReadRejected)
        {
            deadLetterMessage = deadLetterMessage with
            {
                ErrorMessage = safeFailureReason,
                ReasonCode = LogicalEventReadRejection.ReasonCode,
            };
        }

        // Best-effort dead-letter publication (AC #7) -- BEFORE SaveStateAsync (task 6.7)
        bool published;
        try
        {
            published = await deadLetterPublisher
                .PublishDeadLetterAsync(command.AggregateIdentity, deadLetterMessage, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
                .ConfigureAwait(false);
            if (!discarded)
            {
                Log.ActorStateRemediationFailed(
                    logger,
                    Host.Id.GetId(),
                    command.CorrelationId,
                    failureStage.ToString(),
                    exception.GetType().Name,
                    "DeadLetterCancellationCleanup",
                    nameof(OperationCanceledException),
                    discardExceptionType,
                    failedBatchDiscarded: false,
                    durableStateObservation: "Unobserved");
            }

            throw;
        }
        catch (Exception deadLetterException)
        {
            published = false;
            Log.AdvisoryDeadLetterPublicationThrew(
                logger,
                command.CorrelationId,
                failureStage.ToString(),
                exception.GetType().Name,
                deadLetterException.GetType().Name,
                ProtectedDataDiagnosticRedactor.RedactException(
                    deadLetterException,
                    "dead-letter-publication"));
        }
        if (!published) {
            logger.LogError(
                "Dead-letter publication failed: CorrelationId={CorrelationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}",
                command.CorrelationId,
                command.TenantId,
                command.Domain,
                command.AggregateId);
        }

        // Transition to Rejected terminal state
        var rejectedState = new PipelineState(
            command.CorrelationId,
            CommandStatus.Rejected,
            command.CommandType,
            DateTimeOffset.UtcNow,
            EventCount: null,
            RejectionEventType: null,
            ResultPayload: null,
            MessageId: command.MessageId,
            CausationId: causationId);
        var failResult = new CommandProcessingResult(
            Accepted: false,
            ErrorMessage: safeFailureReason,
            CorrelationId: command.CorrelationId,
            EventCount: 0,
            FailureReason: safeFailureReason,
            ResultPayloadWithheld: true);

        string remediationOperation = "CheckpointRejected";
        try
        {
            await stateMachine.CheckpointAsync(pipelineKeyPrefix, rejectedState).ConfigureAwait(false);
            remediationOperation = "CleanupPipeline";
            await stateMachine.CleanupPipelineAsync(pipelineKeyPrefix, command.CorrelationId)
                .ConfigureAwait(false);
            remediationOperation = "SaveRejection";
            await StateManager.SaveStateAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception remediationException)
        {
            throw await CreateRemediationExceptionAsync(
                command.CorrelationId,
                failureStage.ToString(),
                exception,
                remediationOperation,
                remediationException,
                attemptDiscard: true,
                pipelineStateKey: $"{pipelineKeyPrefix}{command.CorrelationId}").ConfigureAwait(false);
        }

        // Advisory status write (non-blocking per rule #12)
        await WriteAdvisoryStatusAsync(command, CommandStatus.Rejected, safeFailureReason).ConfigureAwait(false);

        LogStageTransition(CommandStatus.Rejected, command, causationId, startTicks);
        LogCommandCompletedSummary(command, causationId, CommandStatus.Rejected, startTicks);
        return failResult;
    }

    private async Task PreparePersistenceConflictRetryAsync(
        CommandEnvelope command,
        string causationId,
        ConcurrencyConflictException conflict,
        int retryCount,
        int maxRetries,
        CancellationToken cancellationToken)
    {
        Log.PersistenceConflictRetry(
            logger, command.CorrelationId, causationId, command.TenantId, command.Domain,
            command.AggregateId, command.CommandType, retryCount, maxRetries);

        try
        {
            await StateManager.ClearCacheAsync(cancellationToken).ConfigureAwait(false);
            _stateCacheUnsafe = false;
            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync().ConfigureAwait(false);
            if (!discarded)
            {
                Log.ActorStateRemediationFailed(
                    logger, Host.Id.GetId(), command.CorrelationId, "PersistenceConflict", conflict.GetType().Name,
                    "ClearCacheBeforeRetryCancellation", nameof(OperationCanceledException), discardExceptionType,
                    failedBatchDiscarded: false, durableStateObservation: "Unobserved");
            }

            throw;
        }
        catch (Exception remediationException)
        {
            throw await CreateRemediationExceptionAsync(
                command.CorrelationId, "PersistenceConflict", conflict, "ClearCacheBeforeRetry",
                remediationException, attemptDiscard: true).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Completes terminal state: records idempotency, cleans up pipeline, commits, writes advisory status.
    /// </summary>
    private async Task<CommandProcessingResult> CompleteConcurrencyConflictAsync(
        CommandEnvelope command,
        string causationId,
        ConcurrencyConflictException conflict,
        ActorStateMachine stateMachine,
        string pipelineKeyPrefix,
        Activity? processActivity,
        long startTicks,
        int maxPersistenceConflictRetries) {
        try
        {
            await StateManager.ClearCacheAsync(CancellationToken.None).ConfigureAwait(false);
            _stateCacheUnsafe = false;
        }
        catch (Exception remediationException)
        {
            throw await CreateRemediationExceptionAsync(
                command.CorrelationId,
                "PersistenceConflict",
                conflict,
                "ClearCache",
                remediationException,
                attemptDiscard: true).ConfigureAwait(false);
        }

        var result = new CommandProcessingResult(
            Accepted: false,
            ErrorMessage: "ConcurrencyConflict",
            CorrelationId: command.CorrelationId,
            EventCount: 0,
            FailureReason: "ConcurrencyConflict",
            ResultPayloadWithheld: true);

        string remediationOperation = "CleanupPipeline";
        try {
            await stateMachine.CleanupPipelineAsync(pipelineKeyPrefix, command.CorrelationId)
                .ConfigureAwait(false);
            remediationOperation = "SaveConflictRejection";
            await StateManager.SaveStateAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception remediationException) {
            throw await CreateRemediationExceptionAsync(
                command.CorrelationId,
                "PersistenceConflict",
                conflict,
                remediationOperation,
                remediationException,
                attemptDiscard: true,
                pipelineStateKey: $"{pipelineKeyPrefix}{command.CorrelationId}").ConfigureAwait(false);
        }

        await WriteAdvisoryStatusAsync(
            command,
            CommandStatus.Rejected,
            failureReason: "ConcurrencyConflict").ConfigureAwait(false);

        Log.PersistenceConflictExhausted(
            logger,
            command.CorrelationId,
            causationId,
            command.TenantId,
            command.Domain,
            command.AggregateId,
            command.CommandType,
            maxPersistenceConflictRetries,
            conflict.ConflictSource ?? "StateStore");

        LogStageTransition(CommandStatus.Rejected, command, causationId, startTicks);
        LogCommandCompletedSummary(command, causationId, CommandStatus.Rejected, startTicks);
        _ = (processActivity?.SetStatus(ActivityStatusCode.Error, "ConcurrencyConflict"));
        return result;
    }

    private async Task EnsureStateCacheBarrierAsync(string? correlationId, Activity? activity)
    {
        CheckPayloadProtectionIoReady();
        if (!_stateCacheUnsafe
            && !_pendingFinalizerRecoveryRequired
            && !_pendingCountReconciliationRequired)
        {
            return;
        }

        string remediationOperation = "StateCacheBarrierClear";
        bool barrierDiscarded = false;
        try
        {
            await StateManager.ClearCacheAsync(CancellationToken.None).ConfigureAwait(false);
            _stateCacheUnsafe = false;
            barrierDiscarded = true;
            if (_pendingFinalizerRecoveryRequired)
            {
                remediationOperation = "StateCacheBarrierPendingRecovery";
                await RecoverPendingFinalizerAtBarrierAsync().ConfigureAwait(false);
            }

            if (_pendingCountReconciliationRequired)
            {
                remediationOperation = "StateCacheBarrierCounterReconciliation";
                await ReconcilePendingCommandCountAsync().ConfigureAwait(false);
            }

            Log.ActorStateCacheBarrierRecovered(
                logger,
                Host.Id.GetId(),
                correlationId ?? "none");
        }
        catch (Exception exception)
        {
            _stateCacheUnsafe = true;
            var remediationException = new ActorStateRemediationException(
                "UnsafeStateCache",
                "UnprovedDiscard",
                remediationOperation,
                exception.GetType().Name,
                failedBatchDiscarded: barrierDiscarded,
                durableStateObservation: barrierDiscarded
                    ? "BarrierDiscardedRecoveryFailed"
                    : "Unobserved");
            Log.ActorStateRemediationFailed(
                logger,
                Host.Id.GetId(),
                correlationId ?? "none",
                remediationException.PrimaryFailureStage,
                remediationException.PrimaryExceptionType,
                remediationException.RemediationOperation,
                remediationException.RemediationExceptionType,
                remediationException.DiscardExceptionType,
                remediationException.FailedBatchDiscarded,
                remediationException.DurableStateObservation);
            ProtectedDataDiagnosticRedactor.RecordActivityException(
                activity,
                remediationException,
                "pipeline");
            throw remediationException;
        }
    }

    private async Task<bool> InspectProcessingAdmissionSaveFailureAsync(
        CommandEnvelope command,
        PipelineState expectedPipeline,
        string pipelineKeyPrefix,
        int committedBefore,
        int expectedAfter,
        Exception saveException)
    {
        (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
            .ConfigureAwait(false);
        if (!discarded)
        {
            throw CreateStateRemediationException(
                command.CorrelationId,
                "ProcessingAdmission",
                saveException,
                "DiscardProcessingAdmissionBatch",
                saveException,
                discardExceptionType,
                failedBatchDiscarded: false,
                durableStateObservation: "Unobserved");
        }

        try
        {
            ConditionalValue<PipelineState> pipeline = await StateManager
                .TryGetStateAsync<PipelineState>($"{pipelineKeyPrefix}{command.CorrelationId}")
                .ConfigureAwait(false);
            int observedCount = await ReadPendingCommandCountAsync().ConfigureAwait(false);
            if (pipeline.HasValue
                && pipeline.Value == expectedPipeline
                && observedCount == expectedAfter)
            {
                return true;
            }

            if (!pipeline.HasValue && observedCount == committedBefore)
            {
                return false;
            }

            _stateCacheUnsafe = true;
            throw CreateStateRemediationException(
                command.CorrelationId,
                "ProcessingAdmission",
                saveException,
                "InspectProcessingAdmissionCommit",
                new InvalidOperationException("Processing admission durable state is ambiguous."),
                discardExceptionType,
                failedBatchDiscarded: true,
                durableStateObservation: "AmbiguousProcessingAdmission");
        }
        catch (ActorStateRemediationException)
        {
            throw;
        }
        catch (Exception inspectionException)
        {
            _stateCacheUnsafe = true;
            throw CreateStateRemediationException(
                command.CorrelationId,
                "ProcessingAdmission",
                saveException,
                "InspectProcessingAdmissionCommit",
                inspectionException,
                discardExceptionType,
                failedBatchDiscarded: true,
                durableStateObservation: "DurableInspectionFailed");
        }
    }

    private async Task<bool> InspectDrainCleanupSaveFailureAsync(
        string trackingId,
        UnpublishedEventsRecord record,
        Exception saveException,
        TerminalAdvisoryIntent? expectedAdvisory = null,
        TerminalAdvisoryRepairIndex? expectedAdvisoryIndex = null)
    {
        (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
            .ConfigureAwait(false);
        if (!discarded)
        {
            throw CreateStateRemediationException(
                record.CorrelationId,
                "DrainCleanup",
                saveException,
                "DiscardDrainCleanupBatch",
                saveException,
                discardExceptionType,
                failedBatchDiscarded: false,
                durableStateObservation: "Unobserved");
        }

        try
        {
            ConditionalValue<UnpublishedEventsRecord> observedDrain = await StateManager
                .TryGetStateAsync<UnpublishedEventsRecord>(UnpublishedEventsRecord.GetStateKey(trackingId))
                .ConfigureAwait(false);
            if (observedDrain.HasValue)
            {
                if (observedDrain.Value == record
                    && (expectedAdvisory is null || expectedAdvisoryIndex is not null
                        && await TerminalAdvisoryPreCommitStateMatchesAsync(expectedAdvisory, expectedAdvisoryIndex).ConfigureAwait(false)))
                {
                    return false;
                }

                throw new InvalidOperationException("Drain cleanup durable record is ambiguous.");
            }

            UnpublishedPublicationIndex index = await ReadPublicationIndexAsync().ConfigureAwait(false);
            int pendingCount = await ReadPendingCommandCountAsync().ConfigureAwait(false);
            if (!index.Contains(record.GetTrackingIdentity(trackingId))
                && pendingCount == index.OwnerCount
                && (expectedAdvisory is null || expectedAdvisoryIndex is not null
                    && await TerminalAdvisoryStateMatchesAsync(expectedAdvisory, expectedAdvisoryIndex).ConfigureAwait(false)))
            {
                return true;
            }

            throw new InvalidOperationException("Drain cleanup durable ownership is ambiguous.");
        }
        catch (ActorStateRemediationException)
        {
            throw;
        }
        catch (Exception inspectionException)
        {
            _stateCacheUnsafe = true;
            throw CreateStateRemediationException(
                record.CorrelationId,
                "DrainCleanup",
                saveException,
                "InspectDrainCleanupCommit",
                inspectionException,
                discardExceptionType,
                failedBatchDiscarded: true,
                durableStateObservation: "DurableInspectionFailed");
        }
    }

    private async Task DiscardDrainMutationBatchAsync(
        UnpublishedEventsRecord record,
        string primaryStage,
        string remediationOperation,
        Exception primaryException)
    {
        (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
            .ConfigureAwait(false);
        if (discarded)
        {
            return;
        }

        throw CreateStateRemediationException(
            record.CorrelationId,
            primaryStage,
            primaryException,
            remediationOperation,
            primaryException,
            discardExceptionType,
            failedBatchDiscarded: false,
            durableStateObservation: "Unobserved");
    }

    private async Task<UnpublishedEventsRecord> PersistDrainRetryAsync(
        string trackingId,
        UnpublishedEventsRecord committedRecord,
        UnpublishedEventsRecord updatedRecord)
    {
        string stateKey = UnpublishedEventsRecord.GetStateKey(trackingId);
        bool saveAttempted = false;
        try
        {
            await StateManager.SetStateAsync(stateKey, updatedRecord).ConfigureAwait(false);
            saveAttempted = true;
            await StateManager.SaveStateAsync().ConfigureAwait(false);
            return updatedRecord;
        }
        catch (Exception saveException)
        {
            if (!saveAttempted)
            {
                await DiscardDrainMutationBatchAsync(
                    committedRecord,
                    "DrainRetry",
                    "DiscardDrainRetryBatch",
                    saveException).ConfigureAwait(false);
                throw;
            }

            (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
                .ConfigureAwait(false);
            if (!discarded)
            {
                throw CreateStateRemediationException(
                    committedRecord.CorrelationId,
                    "DrainRetry",
                    saveException,
                    "DiscardDrainRetryBatch",
                    saveException,
                    discardExceptionType,
                    failedBatchDiscarded: false,
                    durableStateObservation: "Unobserved");
            }

            ConditionalValue<UnpublishedEventsRecord> observed;
            try
            {
                observed = await StateManager
                    .TryGetStateAsync<UnpublishedEventsRecord>(stateKey)
                    .ConfigureAwait(false);
            }
            catch (Exception inspectionException)
            {
                _stateCacheUnsafe = true;
                throw CreateStateRemediationException(
                    committedRecord.CorrelationId,
                    "DrainRetry",
                    saveException,
                    "InspectDrainRetryCommit",
                    inspectionException,
                    discardExceptionType,
                    failedBatchDiscarded: true,
                    durableStateObservation: "DurableInspectionFailed");
            }

            if (IsExpectedDrainRetry(observed, updatedRecord))
            {
                if (saveException is OperationCanceledException)
                {
                    throw;
                }

                return observed.Value;
            }

            if (!IsExpectedDrainRetry(observed, committedRecord))
            {
                _stateCacheUnsafe = true;
                throw CreateStateRemediationException(
                    committedRecord.CorrelationId,
                    "DrainRetry",
                    saveException,
                    "InspectDrainRetryCommit",
                    new InvalidOperationException("Drain retry durable state is ambiguous."),
                    discardExceptionType,
                    failedBatchDiscarded: true,
                    durableStateObservation: "AmbiguousDrainRetry");
            }

            if (saveException is OperationCanceledException)
            {
                throw;
            }

            try
            {
                await StateManager.SetStateAsync(stateKey, updatedRecord).ConfigureAwait(false);
                await StateManager.SaveStateAsync(CancellationToken.None).ConfigureAwait(false);
                return updatedRecord;
            }
            catch (Exception recoveryException)
            {
                (bool recoveryDiscarded, string recoveryDiscardExceptionType) =
                    await TryDiscardFailedBatchAsync().ConfigureAwait(false);
                if (recoveryDiscarded)
                {
                    try
                    {
                        ConditionalValue<UnpublishedEventsRecord> recoveryObserved = await StateManager
                            .TryGetStateAsync<UnpublishedEventsRecord>(stateKey)
                            .ConfigureAwait(false);
                        if (IsExpectedDrainRetry(recoveryObserved, updatedRecord))
                        {
                            if (recoveryException is OperationCanceledException)
                            {
                                throw;
                            }

                            return recoveryObserved.Value;
                        }
                    }
                    catch (OperationCanceledException) when (recoveryException is OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception recoveryInspectionException)
                    {
                        _stateCacheUnsafe = true;
                        throw CreateStateRemediationException(
                            committedRecord.CorrelationId,
                            "DrainRetry",
                            saveException,
                            "InspectDrainRetryRecoveryCommit",
                            recoveryInspectionException,
                            recoveryDiscardExceptionType,
                            failedBatchDiscarded: true,
                            durableStateObservation: "DurableInspectionFailed");
                    }
                }

                throw CreateStateRemediationException(
                    committedRecord.CorrelationId,
                    "DrainRetry",
                    saveException,
                    "RepairDrainRetrySave",
                    recoveryException,
                    recoveryDiscardExceptionType,
                    recoveryDiscarded,
                    recoveryDiscarded ? "RecoveryNotCommitted" : "Unobserved");
            }
        }
    }

    private static bool IsExpectedDrainRetry(
        ConditionalValue<UnpublishedEventsRecord> observed,
        UnpublishedEventsRecord expected)
        => observed.HasValue && observed.Value == expected;

    private async Task<bool> InspectDrainMarkerSaveFailureAsync(
        string trackingId,
        UnpublishedEventsRecord committedRecord,
        UnpublishedEventsRecord markedRecord,
        Exception saveException)
    {
        (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
            .ConfigureAwait(false);
        if (!discarded)
        {
            throw CreateStateRemediationException(
                committedRecord.CorrelationId,
                "DrainExhaustionMarker",
                saveException,
                "DiscardDrainMarkerBatch",
                saveException,
                discardExceptionType,
                failedBatchDiscarded: false,
                durableStateObservation: "Unobserved");
        }

        try
        {
            ConditionalValue<UnpublishedEventsRecord> observed = await StateManager
                .TryGetStateAsync<UnpublishedEventsRecord>(UnpublishedEventsRecord.GetStateKey(trackingId))
                .ConfigureAwait(false);
            if (observed.HasValue && observed.Value == markedRecord)
            {
                return true;
            }

            if (observed.HasValue && observed.Value == committedRecord)
            {
                return false;
            }

            throw new InvalidOperationException("Drain marker durable state is ambiguous.");
        }
        catch (ActorStateRemediationException)
        {
            throw;
        }
        catch (Exception inspectionException)
        {
            _stateCacheUnsafe = true;
            throw CreateStateRemediationException(
                committedRecord.CorrelationId,
                "DrainExhaustionMarker",
                saveException,
                "InspectDrainMarkerCommit",
                inspectionException,
                discardExceptionType,
                failedBatchDiscarded: true,
                durableStateObservation: "DurableInspectionFailed");
        }
    }

    private async Task<(bool BatchCommitted, bool RecoveryOwnerCommitted)>
        InspectPublicationRecoverySaveFailureAsync(
            CommandEnvelope command,
            UnpublishedEventsRecord expectedDrain,
            CommandProcessingResult expectedResult,
            IdempotencyChecker idempotencyChecker,
            string pipelineKeyPrefix,
            Exception saveException,
            PipelineState originalPipeline,
            UnpublishedPublicationIndex originalPublicationIndex,
            int originalPendingCount,
            UnpublishedPublicationIndex expectedPublicationIndex)
    {
        (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
            .ConfigureAwait(false);
        if (!discarded)
        {
            throw CreateStateRemediationException(
                command.CorrelationId,
                "PublishFailedRecovery",
                saveException,
                "DiscardPublicationRecoveryBatch",
                saveException,
                discardExceptionType,
                failedBatchDiscarded: false,
                durableStateObservation: "Unobserved");
        }

        try
        {
            string trackingId = expectedDrain.GetTrackingIdentity(command.MessageId);
            ConditionalValue<PipelineState> pipeline = await StateManager
                .TryGetStateAsync<PipelineState>($"{pipelineKeyPrefix}{command.CorrelationId}")
                .ConfigureAwait(false);
            ConditionalValue<UnpublishedEventsRecord> drain = await StateManager
                .TryGetStateAsync<UnpublishedEventsRecord>(UnpublishedEventsRecord.GetStateKey(trackingId))
                .ConfigureAwait(false);
            UnpublishedPublicationIndex index = await ReadPublicationIndexAsync().ConfigureAwait(false);
            int pendingCount = await ReadPendingCommandCountAsync().ConfigureAwait(false);
            IdempotencyCheckResult idempotency = await idempotencyChecker
                .InspectAsync(CreateCommandProcessingIdentity(command))
                .ConfigureAwait(false);
            bool recoveryOwnerCommitted = index.Entries.Any(entry =>
                entry.IsWellFormed
                && string.Equals(entry.MessageId, trackingId, StringComparison.Ordinal)
                && string.Equals(entry.CorrelationId, expectedDrain.CorrelationId, StringComparison.Ordinal));
            bool exactDrain = drain.HasValue && drain.Value == expectedDrain;
            bool exactRecoverable = idempotency.Outcome == IdempotencyCheckOutcome.RetryableRecoverable
                && idempotency.Result == expectedResult;
            bool exactExpectedIndex = PublicationIndexesMatch(index, expectedPublicationIndex)
                && pendingCount == expectedPublicationIndex.OwnerCount;

            if (!pipeline.HasValue
                && exactDrain
                && exactRecoverable
                && recoveryOwnerCommitted
                && exactExpectedIndex)
            {
                return (true, true);
            }

            // A still-present exact original checkpoint is the pre-commit witness, including a
            // timestamp-refreshed index that has not yet committed. An already committed recovery
            // owner may pre-date this resume attempt and must not be finalized as though this turn
            // had acquired a new pending slot.
            if (pipeline.HasValue
                && pipeline.Value == originalPipeline
                && PublicationIndexesMatch(index, originalPublicationIndex)
                && pendingCount == originalPendingCount)
            {
                return (false, recoveryOwnerCommitted);
            }

            _stateCacheUnsafe = true;
            throw CreateStateRemediationException(
                command.CorrelationId,
                "PublishFailedRecovery",
                saveException,
                "InspectPublicationRecoveryCommit",
                new InvalidOperationException("Publication recovery durable state is ambiguous."),
                discardExceptionType,
                failedBatchDiscarded: true,
                durableStateObservation: "AmbiguousPublicationRecovery");
        }
        catch (ActorStateRemediationException)
        {
            throw;
        }
        catch (Exception inspectionException)
        {
            _stateCacheUnsafe = true;
            throw CreateStateRemediationException(
                command.CorrelationId,
                "PublishFailedRecovery",
                saveException,
                "InspectPublicationRecoveryCommit",
                inspectionException,
                discardExceptionType,
                failedBatchDiscarded: true,
                durableStateObservation: "DurableInspectionFailed");
        }
    }

    /// <summary>
    /// Classifies a persistence <see cref="IActorStateManager.SaveStateAsync"/> failure as a retryable
    /// concurrency conflict only for in-memory fake <see cref="InvalidOperationException"/> failures or
    /// PostgreSQL <c>SQLSTATE 40001</c> (<c>serialization_failure</c>) anywhere in the exception chain.
    /// Permanent contract violations and transport/auth errors fail closed without conflict retry.
    /// </summary>
    /// <param name="exception">The exception thrown by <see cref="IActorStateManager.SaveStateAsync"/>.</param>
    /// <returns><see langword="true"/> when the conflict is retryable; otherwise <see langword="false"/>.</returns>
    internal static bool IsRetryablePersistenceConflict(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        const string sqlStateMarker = "SQLSTATE ";
        const string serializationFailure = "40001";
        bool sawSerializationFailure = false;
        bool sawNonRetryableSqlState = false;
        var visited = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<Exception>();
        pending.Push(exception);
        while (pending.Count > 0)
        {
            Exception current = pending.Pop();
            if (!visited.Add(current))
            {
                continue;
            }

            if (current is ObjectDisposedException)
            {
                return false;
            }

            ReadOnlySpan<char> message = current.Message.AsSpan();
            int marker;
            while ((marker = message.IndexOf(sqlStateMarker, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                message = message[(marker + sqlStateMarker.Length)..];
                if (message.StartsWith(serializationFailure, StringComparison.Ordinal)
                    && (message.Length == serializationFailure.Length
                        || (!char.IsLetterOrDigit(message[serializationFailure.Length])
                            && message[serializationFailure.Length] != '_')))
                {
                    sawSerializationFailure = true;
                }
                else
                {
                    sawNonRetryableSqlState = true;
                }
            }

            if (current is AggregateException aggregateException)
            {
                foreach (Exception inner in aggregateException.InnerExceptions)
                {
                    if (inner is not null)
                    {
                        pending.Push(inner);
                    }
                }
            }

            if (current.InnerException is not null)
            {
                pending.Push(current.InnerException);
            }
        }

        return !sawNonRetryableSqlState && (sawSerializationFailure
            || (exception.GetType() == typeof(InvalidOperationException) && exception.InnerException is null));
    }

    private async Task SaveErasureStateAsync()
    {
        try
        {
            await StateManager.SaveStateAsync().ConfigureAwait(false);
            await StateManager.ClearCacheAsync().ConfigureAwait(false);
        }
        catch
        {
            _stateCacheUnsafe = true;
            try
            {
                await StateManager.ClearCacheAsync().ConfigureAwait(false);
                _stateCacheUnsafe = false;
            }
            catch
            {
                // Preserve the primary failure while keeping _stateCacheUnsafe = true.
            }

            throw;
        }
    }

    private async Task<bool> InspectEventBatchSaveFailureAsync(
        CommandEnvelope command,
        PipelineState processingPipeline,
        PipelineState eventsStoredPipeline,
        string expectedAttemptToken,
        long expectedCommittedSequence,
        long expectedCommittedStateRevision,
        Exception primaryException,
        string primaryFailureStage,
        CancellationToken cancellationToken)
    {
        string discardExceptionType;
        try
        {
            await StateManager.ClearCacheAsync(CancellationToken.None).ConfigureAwait(false);
            _stateCacheUnsafe = false;
            discardExceptionType = "None";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            (bool discarded, string retryDiscardExceptionType) = await TryDiscardFailedBatchAsync()
                .ConfigureAwait(false);
            if (!discarded)
            {
                Log.ActorStateRemediationFailed(
                    logger,
                    Host.Id.GetId(),
                    command.CorrelationId,
                    primaryFailureStage,
                    primaryException.GetType().Name,
                    "ClearCacheBeforeRetryCancellation",
                    nameof(OperationCanceledException),
                    retryDiscardExceptionType,
                    failedBatchDiscarded: false,
                    durableStateObservation: "Unobserved");
            }

            throw;
        }
        catch (Exception discardException)
        {
            throw await CreateRemediationExceptionAsync(
                command.CorrelationId,
                primaryFailureStage,
                primaryException,
                "ClearCache",
                discardException,
                attemptDiscard: true).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            string pipelineKey = $"{command.AggregateIdentity.PipelineKeyPrefix}{command.CorrelationId}";
            ConditionalValue<PipelineState> pipeline = await StateManager
                .TryGetStateAsync<PipelineState>(pipelineKey)
                .ConfigureAwait(false);
            ConditionalValue<string> attemptToken = await StateManager
                .TryGetStateAsync<string>(EventBatchCommitWitnessKey)
                .ConfigureAwait(false);
            UnpublishedPublicationIndex index = await ReadPublicationIndexAsync().ConfigureAwait(false);
            bool exactRecoveryOwner = index.Entries.Any(entry =>
                string.Equals(entry.MessageId, command.MessageId, StringComparison.Ordinal)
                && string.Equals(entry.CorrelationId, command.CorrelationId, StringComparison.Ordinal));

            if (pipeline.HasValue
                && pipeline.Value == processingPipeline
                && !index.Contains(command.MessageId)
                && (!attemptToken.HasValue
                    || !string.Equals(attemptToken.Value, expectedAttemptToken, StringComparison.Ordinal)))
            {
                return false;
            }

            if (pipeline.HasValue
                && pipeline.Value == eventsStoredPipeline
                && exactRecoveryOwner
                && attemptToken.HasValue
                && string.Equals(attemptToken.Value, expectedAttemptToken, StringComparison.Ordinal))
            {
                ConditionalValue<AggregateMetadata> durableMetadata = await StateManager
                    .TryGetStateAsync<AggregateMetadata>(command.AggregateIdentity.MetadataKey)
                    .ConfigureAwait(false);
                if (durableMetadata.HasValue
                    && durableMetadata.Value.CurrentSequence == expectedCommittedSequence
                    && durableMetadata.Value.StateRevision == expectedCommittedStateRevision)
                {
                    return true;
                }
            }

            _stateCacheUnsafe = true;
            throw CreateStateRemediationException(
                command.CorrelationId,
                primaryFailureStage,
                primaryException,
                "InspectEventBatchCommit",
                new InvalidOperationException("Event batch durable state is ambiguous."),
                discardExceptionType,
                failedBatchDiscarded: true,
                durableStateObservation: "AmbiguousEventBatch");
        }
        catch (ActorStateRemediationException)
        {
            throw;
        }
        catch (Exception inspectionException)
        {
            _stateCacheUnsafe = true;
            throw CreateStateRemediationException(
                command.CorrelationId,
                primaryFailureStage,
                primaryException,
                "InspectEventBatchCommit",
                inspectionException,
                discardExceptionType,
                failedBatchDiscarded: true,
                durableStateObservation: "DurableInspectionFailed");
        }
    }

    private async Task<bool> InspectIdempotencyCleanupSaveFailureAsync(
        CommandEnvelope command,
        CommandProcessingResult expectedResult,
        IdempotencyChecker idempotencyChecker,
        string pipelineStateKey,
        string primaryFailureStage,
        PipelineState expectedPreCommitPipeline,
        IdempotencyCheckOutcome expectedCommittedOutcome,
        Exception saveException,
        UnpublishedPublicationIndex? expectedPublicationIndex = null,
        TerminalAdvisoryIntent? expectedAdvisory = null,
        TerminalAdvisoryRepairIndex? expectedAdvisoryIndex = null)
    {
        (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
            .ConfigureAwait(false);
        if (!discarded)
        {
            throw CreateStateRemediationException(
                command.CorrelationId,
                primaryFailureStage,
                saveException,
                "DiscardIdempotencyCleanupBatch",
                saveException,
                discardExceptionType,
                failedBatchDiscarded: false,
                durableStateObservation: "Unobserved");
        }

        try
        {
            CommandProcessingIdentity identity = CreateCommandProcessingIdentity(command);
            IdempotencyCheckResult idempotency = await idempotencyChecker
                .InspectAsync(identity)
                .ConfigureAwait(false);
            ConditionalValue<PipelineState> pipeline = await StateManager
                .TryGetStateAsync<PipelineState>(pipelineStateKey)
                .ConfigureAwait(false);
            bool exactPublicationState = true;
            if (expectedPublicationIndex is not null)
            {
                UnpublishedPublicationIndex publicationIndex = await ReadPublicationIndexAsync()
                    .ConfigureAwait(false);
                int pendingCount = await ReadPendingCommandCountAsync().ConfigureAwait(false);
                exactPublicationState = PublicationIndexesMatch(
                        publicationIndex,
                        expectedPublicationIndex)
                    && pendingCount == expectedPublicationIndex.OwnerCount;
            }

            if (idempotency.Outcome == expectedCommittedOutcome
                && idempotency.Result == expectedResult
                && !pipeline.HasValue
                && exactPublicationState
                && (expectedAdvisory is null || expectedAdvisoryIndex is not null
                    && await TerminalAdvisoryStateMatchesAsync(expectedAdvisory, expectedAdvisoryIndex).ConfigureAwait(false)))
            {
                return true;
            }

            bool exactPreCommitPipeline = pipeline.HasValue
                && pipeline.Value == expectedPreCommitPipeline;
            if (idempotency.Outcome == IdempotencyCheckOutcome.Miss && exactPreCommitPipeline
                && (expectedAdvisory is null || expectedAdvisoryIndex is not null
                    && await TerminalAdvisoryPreCommitStateMatchesAsync(expectedAdvisory, expectedAdvisoryIndex).ConfigureAwait(false)))
            {
                return false;
            }

            _stateCacheUnsafe = true;
            throw CreateStateRemediationException(
                command.CorrelationId,
                primaryFailureStage,
                saveException,
                "InspectIdempotencyCleanupCommit",
                new InvalidOperationException("Idempotency cleanup durable state is ambiguous."),
                discardExceptionType,
                failedBatchDiscarded: true,
                durableStateObservation: "AmbiguousIdempotencyCleanup");
        }
        catch (ActorStateRemediationException)
        {
            throw;
        }
        catch (Exception inspectionException)
        {
            _stateCacheUnsafe = true;
            throw CreateStateRemediationException(
                command.CorrelationId,
                primaryFailureStage,
                saveException,
                "InspectIdempotencyCleanupCommit",
                inspectionException,
                discardExceptionType,
                failedBatchDiscarded: true,
                durableStateObservation: "DurableInspectionFailed");
        }
    }

    private async Task<bool> InspectPipelineCleanupSaveFailureAsync(
        string correlationId,
        string pipelineStateKey,
        string primaryFailureStage,
        PipelineState expectedPreCommitPipeline,
        Exception saveException)
    {
        (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
            .ConfigureAwait(false);
        if (!discarded)
        {
            throw CreateStateRemediationException(
                correlationId,
                primaryFailureStage,
                saveException,
                "DiscardPipelineCleanupBatch",
                saveException,
                discardExceptionType,
                failedBatchDiscarded: false,
                durableStateObservation: "Unobserved");
        }

        try
        {
            ConditionalValue<PipelineState> observed = await StateManager
                .TryGetStateAsync<PipelineState>(pipelineStateKey)
                .ConfigureAwait(false);
            if (!observed.HasValue)
            {
                return true;
            }

            if (observed.Value == expectedPreCommitPipeline)
            {
                return false;
            }

            _stateCacheUnsafe = true;
            throw CreateStateRemediationException(
                correlationId,
                primaryFailureStage,
                saveException,
                "InspectPipelineCleanupCommit",
                new InvalidOperationException("Pipeline cleanup durable state is ambiguous."),
                discardExceptionType,
                failedBatchDiscarded: true,
                durableStateObservation: "AmbiguousPipelineCleanup");
        }
        catch (ActorStateRemediationException)
        {
            throw;
        }
        catch (Exception inspectionException)
        {
            _stateCacheUnsafe = true;
            throw CreateStateRemediationException(
                correlationId,
                primaryFailureStage,
                saveException,
                "InspectPipelineCleanupCommit",
                inspectionException,
                discardExceptionType,
                failedBatchDiscarded: true,
                durableStateObservation: "DurableInspectionFailed");
        }
    }

    private async Task<bool> InspectStaleHandoffSaveFailureAsync(
        PipelineState stalePipeline,
        string pipelineKeyPrefix,
        UnpublishedEventsRecord? expectedDrain,
        UnpublishedPublicationIndex expectedIndex,
        Exception saveException)
    {
        (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
            .ConfigureAwait(false);
        if (!discarded)
        {
            throw CreateStateRemediationException(
                stalePipeline.CorrelationId,
                "StaleCheckpointHandoff",
                saveException,
                "DiscardStaleHandoffBatch",
                saveException,
                discardExceptionType,
                failedBatchDiscarded: false,
                durableStateObservation: "Unobserved");
        }

        try
        {
            ConditionalValue<PipelineState> pipeline = await StateManager
                .TryGetStateAsync<PipelineState>($"{pipelineKeyPrefix}{stalePipeline.CorrelationId}")
                .ConfigureAwait(false);
            if (pipeline.HasValue)
            {
                if (pipeline.Value == stalePipeline)
                {
                    return false;
                }

                _stateCacheUnsafe = true;
                throw new InvalidOperationException("Stale handoff pipeline witness is ambiguous.");
            }

            UnpublishedPublicationIndex index = await ReadPublicationIndexAsync().ConfigureAwait(false);
            int pendingCount = await ReadPendingCommandCountAsync().ConfigureAwait(false);
            if (pendingCount != expectedIndex.OwnerCount
                || !PublicationIndexesMatch(index, expectedIndex))
            {
                _stateCacheUnsafe = true;
                throw new InvalidOperationException("Stale handoff owner count is ambiguous.");
            }

            if (expectedDrain is null)
            {
                return true;
            }

            string messageId = stalePipeline.MessageId
                ?? throw new InvalidOperationException("Stale handoff message identity is missing.");
            ConditionalValue<UnpublishedEventsRecord> drain = await StateManager
                .TryGetStateAsync<UnpublishedEventsRecord>(UnpublishedEventsRecord.GetStateKey(messageId))
                .ConfigureAwait(false);
            bool exactOwner = index.Entries.Any(entry =>
                entry.IsWellFormed
                && string.Equals(entry.MessageId, messageId, StringComparison.Ordinal)
                && string.Equals(entry.CorrelationId, expectedDrain.CorrelationId, StringComparison.Ordinal));
            if (exactOwner && drain.HasValue && drain.Value == expectedDrain)
            {
                return true;
            }

            _stateCacheUnsafe = true;
            throw new InvalidOperationException("Stale handoff durable postcondition is ambiguous.");
        }
        catch (ActorStateRemediationException)
        {
            throw;
        }
        catch (Exception inspectionException)
        {
            _stateCacheUnsafe = true;
            throw CreateStateRemediationException(
                stalePipeline.CorrelationId,
                "StaleCheckpointHandoff",
                saveException,
                "InspectStaleHandoffCommit",
                inspectionException,
                discardExceptionType,
                failedBatchDiscarded: true,
                durableStateObservation: "DurableInspectionFailed");
        }
    }

    private static bool PublicationIndexesMatch(
        UnpublishedPublicationIndex observed,
        UnpublishedPublicationIndex expected)
        => observed.Entries.SequenceEqual(expected.Entries);

    private async Task RecoverPendingFinalizerAtBarrierAsync()
    {
        int observed = await ReadPendingCommandCountAsync().ConfigureAwait(false);
        int expectedAfter = _pendingFinalizerExpectedAfter;
        if (_pendingFinalizerCommittedBefore < 0)
        {
            _pendingFinalizerCommittedBefore = observed;
        }

        if (expectedAfter < 0)
        {
            ClearPendingFinalizerRecovery();
            _pendingCountReconciliationRequired = true;
            return;
        }

        if (observed == expectedAfter)
        {
            ClearPendingFinalizerRecovery();
            return;
        }

        if (observed != _pendingFinalizerCommittedBefore)
        {
            throw new InvalidOperationException("Pending finalizer durable state is ambiguous.");
        }

        await StagePendingCommandCountAsync(expectedAfter).ConfigureAwait(false);
        await StateManager.SaveStateAsync(CancellationToken.None).ConfigureAwait(false);
        ClearPendingFinalizerRecovery();
    }

    private async Task ReconcilePendingCommandCountAsync()
    {
        _pendingCountReconciliationRequired = true;
        await StateManager.ClearCacheAsync(CancellationToken.None).ConfigureAwait(false);
        _stateCacheUnsafe = false;

        UnpublishedPublicationIndex index = await ReadPublicationIndexAsync().ConfigureAwait(false);
        int expected = index.OwnerCount;
        int observed = await ReadPendingCommandCountAsync().ConfigureAwait(false);
        if (observed == expected)
        {
            _pendingCountReconciliationRequired = false;
            return;
        }

        await StagePendingCommandCountAsync(expected).ConfigureAwait(false);
        try
        {
            await StateManager.SaveStateAsync(CancellationToken.None).ConfigureAwait(false);
            _pendingCountReconciliationRequired = false;
        }
        catch (Exception saveException)
        {
            bool durableReconciled = false;
            try
            {
                await StateManager.ClearCacheAsync(CancellationToken.None).ConfigureAwait(false);
                _stateCacheUnsafe = false;
                UnpublishedPublicationIndex durableIndex = await ReadPublicationIndexAsync()
                    .ConfigureAwait(false);
                int durableCount = await ReadPendingCommandCountAsync().ConfigureAwait(false);
                durableReconciled = durableCount == durableIndex.OwnerCount;
            }
            catch
            {
                _stateCacheUnsafe = true;
            }

            if (durableReconciled)
            {
                _pendingCountReconciliationRequired = false;
                if (saveException is OperationCanceledException)
                {
                    throw;
                }

                return;
            }

            _pendingCountReconciliationRequired = true;
            throw;
        }
    }

    private async Task<ActorStateRemediationException> CreateRemediationExceptionAsync(
        string correlationId,
        string primaryFailureStage,
        Exception primaryException,
        string remediationOperation,
        Exception remediationException,
        bool attemptDiscard,
        string? pipelineStateKey = null)
    {
        (bool failedBatchDiscarded, string discardExceptionType) = attemptDiscard
            ? await TryDiscardFailedBatchAsync().ConfigureAwait(false)
            : (false, "NotAttempted");
        if (!failedBatchDiscarded)
        {
            _stateCacheUnsafe = true;
        }

        string durableStateObservation = failedBatchDiscarded
            ? pipelineStateKey is null
                ? "FailedBatchDiscarded"
                : await ObservePipelineCleanupAsync(pipelineStateKey).ConfigureAwait(false)
            : "Unobserved";
        string safeRemediationType = remediationException.GetType().Name;
        Log.ActorStateRemediationFailed(
            logger,
            Host.Id.GetId(),
            correlationId,
            primaryFailureStage,
            primaryException.GetType().Name,
            remediationOperation,
            safeRemediationType,
            discardExceptionType,
            failedBatchDiscarded,
            durableStateObservation);
        return new ActorStateRemediationException(
            primaryFailureStage,
            primaryException.GetType().Name,
            remediationOperation,
            safeRemediationType,
            failedBatchDiscarded,
            durableStateObservation,
            discardExceptionType);
    }

    private ActorStateRemediationException CreateStateRemediationException(
        string correlationId,
        string primaryFailureStage,
        Exception primaryException,
        string remediationOperation,
        Exception remediationException,
        string discardExceptionType,
        bool failedBatchDiscarded,
        string durableStateObservation)
    {
        string remediationExceptionType = remediationOperation.StartsWith(
                "Discard",
                StringComparison.Ordinal)
            && discardExceptionType is not ("None" or "NotAttempted")
                ? discardExceptionType
                : remediationException.GetType().Name;
        var exception = new ActorStateRemediationException(
            primaryFailureStage,
            primaryException.GetType().Name,
            remediationOperation,
            remediationExceptionType,
            failedBatchDiscarded,
            durableStateObservation,
            discardExceptionType);
        Log.ActorStateRemediationFailed(
            logger,
            Host.Id.GetId(),
            correlationId,
            exception.PrimaryFailureStage,
            exception.PrimaryExceptionType,
            exception.RemediationOperation,
            exception.RemediationExceptionType,
            exception.DiscardExceptionType,
            exception.FailedBatchDiscarded,
            exception.DurableStateObservation);
        return exception;
    }

    private async Task<(bool Discarded, string ExceptionType)> TryDiscardFailedBatchAsync()
    {
        try
        {
            await StateManager.ClearCacheAsync(CancellationToken.None).ConfigureAwait(false);
            _stateCacheUnsafe = false;
            return (true, "None");
        }
        catch (Exception discardException)
        {
            _stateCacheUnsafe = true;
            return (false, discardException.GetType().Name);
        }
    }

    private async Task<string> ObservePipelineCleanupAsync(string pipelineStateKey)
    {
        try
        {
            ConditionalValue<PipelineState> state = await StateManager
                .TryGetStateAsync<PipelineState>(pipelineStateKey, CancellationToken.None)
                .ConfigureAwait(false);
            return state.HasValue ? "CleanupNotCommitted" : "CleanupCommitted";
        }
        catch (Exception exception)
        {
            _stateCacheUnsafe = true;
            return $"DurableInspectionFailed:{exception.GetType().Name}";
        }
    }

    private static bool HasVerifiedCommandRange(CommandEnvelope command, PipelineState checkpoint, int eventCount)
        => eventCount > 0 && checkpoint.EventCount == eventCount
            && checkpoint.StartSequence is > 0 && checkpoint.EndSequence >= checkpoint.StartSequence
            && checkpoint.EndSequence - checkpoint.StartSequence + 1 == eventCount
            && string.Equals(checkpoint.MessageId, command.MessageId, StringComparison.Ordinal)
            && string.Equals(checkpoint.CorrelationId, command.CorrelationId, StringComparison.Ordinal)
            && string.Equals(checkpoint.CommandType, command.CommandType, StringComparison.Ordinal);

    private async Task<string?> TryReadDrainCausationIdAsync(UnpublishedEventsRecord record, string trackingId)
    {
        string messageId = record.GetTrackingIdentity(trackingId);
        if (string.IsNullOrWhiteSpace(messageId)
            || !string.Equals(messageId, trackingId, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(record.CommandType))
        {
            return null;
        }

        try
        {
            ConditionalValue<IdempotencyRecord> stored = await StateManager
                .TryGetStateAsync<IdempotencyRecord>(IdempotencyChecker.GetRecordKey(messageId))
                .ConfigureAwait(false);
            IdempotencyRecord? command = stored.HasValue ? stored.Value : null;
            return command is not null
                && command.Disposition is IdempotencyRecordDisposition.Recoverable
                && (record.IsRejection
                    ? HasDomainRejectionEvidence(command.ToResult())
                    : command.Accepted && !command.BackpressureExceeded && string.IsNullOrWhiteSpace(command.RejectionEventType))
                && command.EventCount == record.EventCount
                && !string.IsNullOrWhiteSpace(command.CausationId)
                && string.Equals(command.MessageId, messageId, StringComparison.Ordinal)
                && string.Equals(command.CorrelationId, record.CorrelationId, StringComparison.Ordinal)
                && string.Equals(command.CommandType, record.CommandType, StringComparison.Ordinal)
                    ? command.CausationId : null;
        }
        catch (Exception exception) when (exception is JsonException or EventDeserializationException or InvalidDataException)
        {
            ReportRecoveryRetention(trackingId, "identity_deserialization");
            return null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ReportRecoveryRetention(trackingId, "identity_read_failed");
            throw new DrainStateStoreException("Persisted recovery command identity read failed; original evidence remains retained.", exception);
        }
    }

    private static bool HasVerifiedEventRange(AggregateIdentity identity, IReadOnlyList<EventEnvelope> events,
        long start, long end, int count, string correlationId, string? causationId)
    {
        if (start <= 0 || end < start || count <= 0 || end - start + 1 != count || events.Count != count
            || string.IsNullOrWhiteSpace(causationId))
        {
            return false;
        }
        var messageIds = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < events.Count; index++)
        {
            EventEnvelope envelope = events[index];
            if (!messageIds.Add(envelope.MessageId)
                || envelope.SequenceNumber != start + index
                || !string.Equals(envelope.TenantId, identity.TenantId, StringComparison.Ordinal)
                || !string.Equals(envelope.Domain, identity.Domain, StringComparison.Ordinal)
                || !string.Equals(envelope.AggregateId, identity.AggregateId, StringComparison.Ordinal)
                || !string.Equals(envelope.CorrelationId, correlationId, StringComparison.Ordinal)
                || !string.Equals(envelope.CausationId, causationId, StringComparison.Ordinal))
            {
                return false;
            }
        }
        return true;
    }

    private async Task<CommandProcessingResult> CompleteTerminalAsync(
        CommandEnvelope command,
        string causationId,
        IdempotencyChecker idempotencyChecker,
        ActorStateMachine stateMachine,
        string pipelineKeyPrefix,
        bool accepted,
        int eventCount,
        string? errorMessage,
        PipelineState expectedPreCommitPipeline,
        PipelineState? intermediatePipeline,
        Activity? processActivity,
        long startTicks,
        string? rejectionEventType = null,
        string? resultPayload = null,
        TrustedEffectAdmission? effectAdmission = null,
        TrustedEffectDisposition? effectDisposition = null,
        bool rangeProofVerified = false,
        WorkloadRetryEvidence? retryEvidence = null) {
        var result = new CommandProcessingResult(
            Accepted: accepted,
            ErrorMessage: errorMessage,
            CorrelationId: command.CorrelationId,
            EventCount: eventCount,
            ResultPayload: resultPayload,
            RejectionEventType: rejectionEventType,
            FailureReason: accepted ? null : "DomainRejected",
            ResultPayloadWithheld: !accepted) { StatusVersion = command.StatusVersion, RetryEvidence = retryEvidence };

        CommandStatus terminalStatus = accepted ? CommandStatus.Completed : CommandStatus.Rejected;
        var terminalAdvisory = new TerminalAdvisoryIntent(command.TenantId, command.Domain, command.AggregateId,
            command.MessageId, command.CorrelationId, CreateCommandProcessingIdentity(command).CausationId,
            command.CommandType, eventCount, expectedPreCommitPipeline.StartSequence, expectedPreCommitPipeline.EndSequence,
            new CommandStatusRecord(terminalStatus, IdempotencyTimeProvider.GetUtcNow(), command.AggregateId,
                EventCount: accepted || eventCount > 0 ? eventCount : null,
                RejectionEventType: rejectionEventType, FailureReason: null, TimeoutDuration: null,
                MessageId: command.MessageId, CorrelationId: command.CorrelationId)
            {
                Domain = command.Domain,
                CommittedEventSequence = accepted && rangeProofVerified
                    && HasVerifiedCommandRange(command, expectedPreCommitPipeline, eventCount)
                        ? expectedPreCommitPipeline.EndSequence : null,
            }) { StatusVersion = command.StatusVersion };
        TerminalAdvisoryRepairIndex? expectedAdvisoryIndex = null;
        UnpublishedPublicationIndex? expectedPublicationIndex = null;
        bool terminalSaveAttempted = false;
        try
        {
            if (effectAdmission is not null)
            {
                TrustedEffectDisposition disposition = effectDisposition
                    ?? (accepted ? TrustedEffectDisposition.NoOp : TrustedEffectDisposition.Denied);
                if (disposition is not (TrustedEffectDisposition.Success or TrustedEffectDisposition.Rejection
                    or TrustedEffectDisposition.NoOp or TrustedEffectDisposition.Denied))
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(effectDisposition),
                        disposition,
                        "Effect disposition must be a defined TrustedEffectDisposition value.");
                }

                if (!accepted && disposition == TrustedEffectDisposition.NoOp)
                {
                    throw new InvalidOperationException(
                        "A non-accepted terminal completion cannot record TrustedEffectDisposition.NoOp.");
                }

                if (accepted && disposition == TrustedEffectDisposition.Denied)
                {
                    throw new InvalidOperationException(
                        "An accepted terminal completion cannot record TrustedEffectDisposition.Denied.");
                }

                await StageEffectReceiptAsync(
                    effectAdmission,
                    disposition,
                    accepted ? resultPayload : null).ConfigureAwait(false);
            }

            if (intermediatePipeline is not null)
            {
                await stateMachine.CheckpointAsync(pipelineKeyPrefix, intermediatePipeline)
                    .ConfigureAwait(false);
            }

            await RecordIdempotencyAsync(
                idempotencyChecker,
                CreateCommandProcessingIdentity(command),
                result,
                IdempotencyRecordDisposition.Terminal).ConfigureAwait(false);
            await stateMachine.CleanupPipelineAsync(pipelineKeyPrefix, command.CorrelationId)
                .ConfigureAwait(false);

            // Release the publication owner and reconcile its pending-count projection in this
            // same terminal batch. Neither an unindexed resume nor another owner's slot is ever
            // consumed by a blind decrement.
            expectedPublicationIndex = await StagePublicationIndexRemovalAsync(command.MessageId)
                .ConfigureAwait(false);
            await StagePendingCommandCountAsync(expectedPublicationIndex.OwnerCount)
                .ConfigureAwait(false);
            _ = await StateManager.TryRemoveStateAsync(EventBatchCommitWitnessKey).ConfigureAwait(false);

            expectedAdvisoryIndex = await StageTerminalAdvisoryAsync(terminalAdvisory).ConfigureAwait(false);
            terminalSaveAttempted = true;
            await StateManager.SaveStateAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            if (!terminalSaveAttempted)
            {
                (bool discarded, string discardExceptionType) = await TryDiscardFailedBatchAsync()
                    .ConfigureAwait(false);
                if (!discarded)
                {
                    throw CreateStateRemediationException(
                        command.CorrelationId,
                        "TerminalCompletion",
                        ex,
                        "DiscardTerminalCompletionBatch",
                        ex,
                        discardExceptionType,
                        failedBatchDiscarded: false,
                        durableStateObservation: "Unobserved");
                }

                throw;
            }

            ConcurrencyConflictException? conflict = IsRetryablePersistenceConflict(ex)
                ? new ConcurrencyConflictException(
                    command.CorrelationId,
                    command.AggregateId,
                    command.TenantId,
                    conflictSource: "StateStore",
                    innerException: ex,
                    messageId: command.MessageId)
                : null;
            bool terminalCommitted = await InspectIdempotencyCleanupSaveFailureAsync(
                command,
                result,
                idempotencyChecker,
                $"{pipelineKeyPrefix}{command.CorrelationId}",
                "TerminalCompletion",
                expectedPreCommitPipeline,
                IdempotencyCheckOutcome.ExactTerminalDuplicate,
                conflict ?? ex,
                expectedPublicationIndex
                    ?? throw new InvalidOperationException("Terminal publication index was not staged."),
                terminalAdvisory,
                expectedAdvisoryIndex)
                .ConfigureAwait(false);
            if (ex is OperationCanceledException)
            {
                throw;
            }

            if (!terminalCommitted)
            {
                if (conflict is not null)
                {
                    throw conflict;
                }

                throw;
            }
        }

        LogStageTransition(terminalStatus, command, causationId, startTicks);
        await TryRepairTerminalAdvisoryAsync(terminalAdvisory, expectedAdvisoryIndex).ConfigureAwait(false);
        LogCommandCompletedSummary(command, causationId, terminalStatus, startTicks);

        _ = (processActivity?.SetStatus(ActivityStatusCode.Ok));
        return result;
    }

    private void LogCommandCompletedSummary(CommandEnvelope command, string causationId, CommandStatus status, long startTicks) {
        double durationMs = Stopwatch.GetElapsedTime(startTicks).TotalMilliseconds;
        Log.CommandCompletedSummary(
            logger,
            command.CorrelationId,
            causationId,
            command.TenantId,
            command.Domain,
            command.AggregateId,
            command.CommandType,
            status.ToString(),
            durationMs);
    }

    /// <summary>
    /// Writes advisory command status. Failures are logged at Warning level and never thrown (rule #12).
    /// </summary>
    private async Task WriteAdvisoryStatusAsync(
        CommandEnvelope command,
        CommandStatus status,
        string? failureReason = null,
        int? eventCount = null,
        string? rejectionEventType = null,
        bool? retryable = null,
        string? recoveryReasonCode = null,
        int? drainAttemptCount = null,
        long? committedEventSequence = null) {
        try {
            await commandStatusStore.WriteStatusAsync(
                command.TenantId,
                CommandStatusOwnership.StatusAddress(command.MessageId, command.StatusVersion),
                new CommandStatusRecord(
                    status,
                    DateTimeOffset.UtcNow,
                    command.AggregateId,
                    EventCount: eventCount,
                    RejectionEventType: rejectionEventType,
                    FailureReason: failureReason,
                    TimeoutDuration: null,
                    MessageId: command.MessageId,
                    CorrelationId: command.CorrelationId,
                    Retryable: retryable,
                    RecoveryReasonCode: recoveryReasonCode,
                    DrainAttemptCount: drainAttemptCount) {
                        Domain = command.Domain, CommittedEventSequence = committedEventSequence,
                    }).ConfigureAwait(false);
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            // Rule #12: Advisory status writes -- failure logged, never thrown.
            logger.LogWarning(
                ex,
                "Advisory status write failed: CorrelationId={CorrelationId}, Status={Status}",
                command.CorrelationId,
                status);
        }
    }

    /// <summary>
    /// Logs a structured stage transition with all required fields (AC #6).
    /// Rule #5: Never logs event payload data -- only envelope metadata fields.
    /// Rule #9: CorrelationId in every structured log entry.
    /// </summary>
    private void LogStageTransition(CommandStatus stage, CommandEnvelope command, string causationId, long startTicks) {
        double durationMs = Stopwatch.GetElapsedTime(startTicks).TotalMilliseconds;
        string stageStr = stage.ToString();

        if (stage == CommandStatus.Rejected) {
            // Domain rejection or infrastructure failure terminal: Warning level
            Log.StageTransitionWarning(logger, Host.Id.GetId(), stageStr, command.CorrelationId, causationId, command.TenantId, command.Domain, command.AggregateId, command.CommandType, durationMs);
        }
        else {
            // Normal flow stages: Information level
            Log.StageTransition(logger, Host.Id.GetId(), stageStr, command.CorrelationId, causationId, command.TenantId, command.Domain, command.AggregateId, command.CommandType, durationMs);
        }
    }

    private async Task TryCompleteSharedProjectionSourceWriteAsync(
        ISharedProjectionSourceWriteFence sourceFence,
        AggregateIdentity identity,
        string intentId,
        string correlationId)
    {
        try
        {
            await sourceFence
                .CompleteWriteAsync(identity, intentId, CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log.SharedProjectionSourceWriteSettlementFailed(
                logger,
                Host.Id.GetId(),
                correlationId,
                identity.TenantId,
                identity.Domain,
                identity.AggregateId,
                ex.GetType().Name);
        }
    }

    private static partial class Log {
        [LoggerMessage(
            EventId = 2034,
            Level = LogLevel.Warning,
            Message = "Shared projection source write intent settlement failed: ActorId={ActorId}, CorrelationId={CorrelationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, ExceptionType={ExceptionType}")]
        public static partial void SharedProjectionSourceWriteSettlementFailed(
            ILogger logger,
            string actorId,
            string correlationId,
            string tenantId,
            string domain,
            string aggregateId,
            string exceptionType);

        [LoggerMessage(
            EventId = 2033,
            Level = LogLevel.Information,
            Message = "Folded snapshot replacement committed: CorrelationId={CorrelationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, SequenceNumber={SequenceNumber}, ReplacementReasonClass={ReplacementReasonClass}")]
        public static partial void SnapshotReplacementCommitted(
            ILogger logger, string correlationId, string tenantId, string domain,
            string aggregateId, long sequenceNumber, string replacementReasonClass);

        [LoggerMessage(
            EventId = 2032,
            Level = LogLevel.Warning,
            Message = "Manual snapshot creation failed: CorrelationId={CorrelationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, FailureClass={FailureClass}")]
        public static partial void ManualSnapshotCreationFailed(
            ILogger logger, string? correlationId, string tenantId, string domain,
            string aggregateId, string failureClass);

        [LoggerMessage(
            EventId = 2031,
            Level = LogLevel.Warning,
            Message = "Optional snapshot skipped: CorrelationId={CorrelationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, FailureClass={FailureClass}")]
        public static partial void SnapshotAdvisorySkip(
            ILogger logger, string correlationId, string tenantId, string domain,
            string aggregateId, string failureClass);

        [LoggerMessage(
            EventId = 2000,
            Level = LogLevel.Debug,
            Message = "Actor activated: ActorId={ActorId}, CorrelationId={CorrelationId}, CausationId={CausationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, CommandType={CommandType}, Stage=ActorActivated")]
        public static partial void ActorActivated(
            ILogger logger,
            string actorId,
            string correlationId,
            string causationId,
            string tenantId,
            string domain,
            string aggregateId,
            string commandType);

        [LoggerMessage(
            EventId = 2001,
            Level = LogLevel.Information,
            Message = "Stage transition: ActorId={ActorId}, Stage={Stage}, CorrelationId={CorrelationId}, CausationId={CausationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, CommandType={CommandType}, DurationMs={DurationMs}")]
        public static partial void StageTransition(
            ILogger logger,
            string actorId,
            string stage,
            string correlationId,
            string causationId,
            string tenantId,
            string domain,
            string aggregateId,
            string commandType,
            double durationMs);

        [LoggerMessage(
            EventId = 2002,
            Level = LogLevel.Warning,
            Message = "Stage transition (rejection): ActorId={ActorId}, Stage={Stage}, CorrelationId={CorrelationId}, CausationId={CausationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, CommandType={CommandType}, DurationMs={DurationMs}")]
        public static partial void StageTransitionWarning(
            ILogger logger,
            string actorId,
            string stage,
            string correlationId,
            string causationId,
            string tenantId,
            string domain,
            string aggregateId,
            string commandType,
            double durationMs);

        [LoggerMessage(
            EventId = 2003,
            Level = LogLevel.Error,
            Message = "Infrastructure failure: CorrelationId={CorrelationId}, CausationId={CausationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, CommandType={CommandType}, FailureStage={FailureStage}, ExceptionType={ExceptionType}, ErrorMessage={ErrorMessage}, Stage=InfrastructureFailure")]
        public static partial void InfrastructureFailure(
            ILogger logger,
            string correlationId,
            string causationId,
            string tenantId,
            string domain,
            string aggregateId,
            string commandType,
            string failureStage,
            string exceptionType,
            string errorMessage);

        [LoggerMessage(
            EventId = 2005,
            Level = LogLevel.Warning,
            Message = "Backpressure rejected: ActorId={ActorId}, CorrelationId={CorrelationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, PendingCount={PendingCount}, Threshold={Threshold}, Stage=BackpressureRejected")]
        public static partial void BackpressureRejected(
            ILogger logger,
            string actorId,
            string correlationId,
            string tenantId,
            string domain,
            string aggregateId,
            int pendingCount,
            int threshold);

        [LoggerMessage(
            EventId = 2004,
            Level = LogLevel.Information,
            Message = "Command completed summary: CorrelationId={CorrelationId}, CausationId={CausationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, CommandType={CommandType}, Status={Status}, DurationMs={DurationMs}, Stage=CommandCompleted")]
        public static partial void CommandCompletedSummary(
            ILogger logger,
            string correlationId,
            string causationId,
            string tenantId,
            string domain,
            string aggregateId,
            string commandType,
            string status,
            double durationMs);

        [LoggerMessage(
            EventId = 2006,
            Level = LogLevel.Warning,
            Message = "Persistence conflict retry: CorrelationId={CorrelationId}, CausationId={CausationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, CommandType={CommandType}, Attempt={Attempt}, MaxRetries={MaxRetries}, Stage=PersistenceConflictRetry")]
        public static partial void PersistenceConflictRetry(
            ILogger logger,
            string correlationId,
            string causationId,
            string tenantId,
            string domain,
            string aggregateId,
            string commandType,
            int attempt,
            int maxRetries);

        [LoggerMessage(
            EventId = 2007,
            Level = LogLevel.Warning,
            Message = "Persistence conflict retries exhausted: CorrelationId={CorrelationId}, CausationId={CausationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, CommandType={CommandType}, MaxRetries={MaxRetries}, ConflictSource={ConflictSource}, Stage=PersistenceConflictExhausted")]
        public static partial void PersistenceConflictExhausted(
            ILogger logger,
            string correlationId,
            string causationId,
            string tenantId,
            string domain,
            string aggregateId,
            string commandType,
            int maxRetries,
            string conflictSource);

        [LoggerMessage(
            EventId = 2008,
            Level = LogLevel.Warning,
            Message = "Pipeline identity conflict: CorrelationId={CorrelationId}, IncomingMessageId={IncomingMessageId}, PersistedStage={PersistedStage}, Stage=PipelineIdentityConflict")]
        public static partial void PipelineIdentityConflict(
            ILogger logger,
            string correlationId,
            string incomingMessageId,
            string persistedStage);

        [LoggerMessage(
            EventId = 2009,
            Level = LogLevel.Warning,
            Message = "Stale committed checkpoint handed to drain recovery: CorrelationId={CorrelationId}, MessageId={MessageId}, PersistedStage={PersistedStage}, EventCount={EventCount}, Stage=StaleCheckpointHandoff")]
        public static partial void StaleCommittedCheckpointHandedOff(
            ILogger logger,
            string correlationId,
            string messageId,
            string persistedStage,
            int eventCount);

        [LoggerMessage(
            EventId = 2010,
            Level = LogLevel.Warning,
            Message = "Publication recovery activation degraded: ActorId={ActorId}, ExceptionType={ExceptionType}, Stage=PublicationRecoveryDegraded")]
        public static partial void PublicationRecoveryDegraded(
            ILogger logger,
            string actorId,
            string exceptionType);

        [LoggerMessage(
            EventId = 2011,
            Level = LogLevel.Information,
            Message = "Publication recovery re-registered a drain reminder: ActorId={ActorId}, MessageId={MessageId}, Stage=PublicationRecoveryReminderRearmed")]
        public static partial void PublicationRecoveryReminderRearmed(
            ILogger logger,
            string actorId,
            string messageId);

        [LoggerMessage(
            EventId = 2012,
            Level = LogLevel.Information,
            Message = "Publication recovery rebuilt a drain record from a committed checkpoint: ActorId={ActorId}, MessageId={MessageId}, Stage=PublicationRecoveryDrainRecordRebuilt")]
        public static partial void PublicationRecoveryDrainRecordRebuilt(
            ILogger logger,
            string actorId,
            string messageId);

        [LoggerMessage(
            EventId = 2013,
            Level = LogLevel.Warning,
            Message = "Publication recovery dropped a stale index entry: ActorId={ActorId}, MessageId={MessageId}, ReasonCode={ReasonCode}, Stage=PublicationRecoveryEntryDropped")]
        public static partial void PublicationRecoveryEntryDropped(
            ILogger logger,
            string actorId,
            string messageId,
            string reasonCode);

        [LoggerMessage(
            EventId = 2014,
            Level = LogLevel.Warning,
            Message = "Publication recovery re-arm failed and will retry on the next activation: ActorId={ActorId}, MessageId={MessageId}, ExceptionType={ExceptionType}, Stage=PublicationRecoveryRearmFailed")]
        public static partial void PublicationRecoveryRearmFailed(
            ILogger logger,
            string actorId,
            string messageId,
            string exceptionType);

        [LoggerMessage(
            EventId = 2015,
            Level = LogLevel.Error,
            Message = "Publication recovery index refused an entry for an already-committed range: ActorId={ActorId}, MessageId={MessageId}, Threshold={Threshold}, Stage=PublicationIndexEntryRejected")]
        public static partial void PublicationIndexEntryRejected(
            ILogger logger,
            string actorId,
            string messageId,
            int threshold);

        [LoggerMessage(
            EventId = 2019,
            Level = LogLevel.Error,
            Message = "Publication recovery entry identity was invalid, committed range refused: ActorId={ActorId}, MessageId={MessageId}, CorrelationId={CorrelationId}, Stage=PublicationIndexEntryInvalid")]
        public static partial void PublicationIndexEntryInvalid(
            ILogger logger,
            string actorId,
            string messageId,
            string correlationId);

        [LoggerMessage(
            EventId = 2016,
            Level = LogLevel.Warning,
            Message = "Publication recovery index release failed: ActorId={ActorId}, MessageId={MessageId}, ExceptionType={ExceptionType}, Stage=PublicationIndexReleaseFailed")]
        public static partial void PublicationIndexReleaseFailed(
            ILogger logger,
            string actorId,
            string messageId,
            string exceptionType);

        [LoggerMessage(
            EventId = 2017,
            Level = LogLevel.Error,
            Message = "Drain attempts exhausted, events dead-lettered: CorrelationId={CorrelationId}, TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}, RetryCount={RetryCount}, MaxDrainAttempts={MaxDrainAttempts}, EventCount={EventCount}, Stage=DrainAttemptsExhausted")]
        public static partial void DrainAttemptsExhausted(
            ILogger logger,
            string correlationId,
            string tenantId,
            string domain,
            string aggregateId,
            int retryCount,
            int maxDrainAttempts,
            int eventCount);

        [LoggerMessage(
            EventId = 2018,
            Level = LogLevel.Error,
            Message = "Drain exhaustion sink unavailable, drain record retained: CorrelationId={CorrelationId}, MessageId={MessageId}, RetryCount={RetryCount}, Stage=DrainExhaustionRetained")]
        public static partial void DrainExhaustionRetained(
            ILogger logger,
            string correlationId,
            string messageId,
            int retryCount);

        [LoggerMessage(
            EventId = 2020,
            Level = LogLevel.Error,
            Message = "Actor state remediation failed: ActorId={ActorId}, CorrelationId={CorrelationId}, PrimaryFailureStage={PrimaryFailureStage}, PrimaryExceptionType={PrimaryExceptionType}, RemediationOperation={RemediationOperation}, RemediationExceptionType={RemediationExceptionType}, DiscardExceptionType={DiscardExceptionType}, FailedBatchDiscarded={FailedBatchDiscarded}, DurableStateObservation={DurableStateObservation}, Stage=ActorStateRemediationFailed")]
        public static partial void ActorStateRemediationFailed(
            ILogger logger,
            string actorId,
            string correlationId,
            string primaryFailureStage,
            string primaryExceptionType,
            string remediationOperation,
            string remediationExceptionType,
            string discardExceptionType,
            bool failedBatchDiscarded,
            string durableStateObservation);

        [LoggerMessage(
            EventId = 2021,
            Level = LogLevel.Error,
            Message = "Advisory dead-letter publication threw: CorrelationId={CorrelationId}, PrimaryFailureStage={PrimaryFailureStage}, PrimaryExceptionType={PrimaryExceptionType}, DeadLetterExceptionType={DeadLetterExceptionType}, FailureReason={FailureReason}, Stage=AdvisoryDeadLetterPublicationFailed")]
        public static partial void AdvisoryDeadLetterPublicationThrew(
            ILogger logger,
            string correlationId,
            string primaryFailureStage,
            string primaryExceptionType,
            string deadLetterExceptionType,
            string failureReason);

        [LoggerMessage(
            EventId = 2022,
            Level = LogLevel.Warning,
            Message = "Pending command finalization failed: ActorId={ActorId}, CorrelationId={CorrelationId}, Operation={Operation}, ExceptionType={ExceptionType}, FailedBatchDiscarded={FailedBatchDiscarded}, CommittedBefore={CommittedBefore}, ExpectedAfter={ExpectedAfter}, ObservedPendingCount={ObservedPendingCount}, DurableStateObservation={DurableStateObservation}, RecoveryExceptionType={RecoveryExceptionType}, Stage=PendingCommandFinalizationFailed")]
        public static partial void PendingCommandFinalizationFailed(
            ILogger logger,
            string actorId,
            string correlationId,
            string operation,
            string exceptionType,
            bool failedBatchDiscarded,
            int committedBefore,
            int expectedAfter,
            int observedPendingCount,
            string durableStateObservation,
            string recoveryExceptionType);

        [LoggerMessage(
            EventId = 2023,
            Level = LogLevel.Information,
            Message = "Actor state cache barrier recovered: ActorId={ActorId}, CorrelationId={CorrelationId}, Stage=ActorStateCacheBarrierRecovered")]
        public static partial void ActorStateCacheBarrierRecovered(
            ILogger logger,
            string actorId,
            string correlationId);
    }
}
