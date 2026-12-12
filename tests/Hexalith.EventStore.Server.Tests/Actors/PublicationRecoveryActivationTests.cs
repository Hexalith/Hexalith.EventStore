
using System.Reflection;

using Dapr.Actors;
using Dapr.Actors.Runtime;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Tests.TestUtilities;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

using EventEnvelope = Hexalith.EventStore.Server.Events.EventEnvelope;

namespace Hexalith.EventStore.Server.Tests.Actors;

/// <summary>
/// Story 4.4: committed-event publication recovery.
/// Covers every row of the story I/O matrix for the activation hook plus the per-creation-site
/// proof that a drain record always has a matching recovery index entry.
/// <para>
/// Deliberate separation of concerns: a test that <em>seeds</em> the index re-stubs
/// <c>TryGetStateAsync&lt;UnpublishedPublicationIndex&gt;</c> with a fixed value and therefore
/// cannot also prove that staging happened. Seeding tests assert re-arm/prune behavior; staging
/// tests never seed.
/// </para>
/// </summary>
public class PublicationRecoveryActivationTests {
    private const string ActorId = "test-tenant:test-domain:agg-001";
    private const string PipelineKeyPrefix = "test-tenant:test-domain:agg-001:pipeline:";

    private sealed record ActivationContext(
        AggregateActor Actor,
        IActorStateManager StateManager,
        ActorTimerManager TimerManager,
        IEventPublisher EventPublisher,
        IDeadLetterPublisher DeadLetterPublisher,
        IDomainServiceInvoker Invoker);

    private static ActivationContext CreateActorForBoundedDrain(
        EventDrainOptions? drainOptions = null,
        IActorStateManager? stateManager = null) {
        stateManager ??= Substitute.For<IActorStateManager>();
        ILogger<AggregateActor> logger = Substitute.For<ILogger<AggregateActor>>();
        IDomainServiceInvoker invoker = Substitute.For<IDomainServiceInvoker>();
        ISnapshotManager snapshotManager = Substitute.For<ISnapshotManager>();
        ICommandStatusStore statusStore = Substitute.For<ICommandStatusStore>();
        IEventPublisher eventPublisher = Substitute.For<IEventPublisher>();
        IDeadLetterPublisher deadLetterPublisher = Substitute.For<IDeadLetterPublisher>();
        ActorTimerManager timerManager = Substitute.For<ActorTimerManager>();
        var host = ActorHost.CreateForTest<AggregateActor>(
            new ActorTestOptions { ActorId = new ActorId(ActorId), TimerManager = timerManager });
        var actor = new AggregateActor(
            host,
            logger,
            invoker,
            snapshotManager,
            new NoOpEventPayloadProtectionService(),
            statusStore,
            eventPublisher,
            Options.Create(drainOptions ?? new EventDrainOptions()),
            Options.Create(new BackpressureOptions()),
            deadLetterPublisher);

        ActorStateManagerTestHelper.SetStateManager(actor, stateManager);

        return new ActivationContext(actor, stateManager, timerManager, eventPublisher, deadLetterPublisher, invoker);
    }

    /// <summary>Configures the command-processing defaults required to drive a full command turn.</summary>
    private static void ConfigureCommandDefaults(ActivationContext context, int domainEventCount = 1) {
        _ = context.StateManager.TryGetStateAsync<IdempotencyRecord>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<IdempotencyRecord>(false, default!));
        _ = context.StateManager.TryGetStateAsync<AggregateMetadata>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(false, default!));
        _ = context.StateManager.TryGetStateAsync<PipelineState>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<PipelineState>(false, default!));

        TestEvent[] events = [.. Enumerable.Range(0, domainEventCount).Select(_ => new TestEvent())];
        _ = context.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>())
            .Returns(DomainResult.Success(events));

        // Default: publication succeeds. Individual tests override this with a failure result.
        _ = context.EventPublisher.PublishEventsAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<bool>())
            .Returns(callInfo => new EventPublishResult(true, callInfo.ArgAt<IReadOnlyList<EventEnvelope>>(1).Count, null));
    }

    private static CommandEnvelope CreateEnvelope(
        string messageId = "msg-primary",
        string correlationId = "corr-primary") => new(
        MessageId: messageId,
        TenantId: "test-tenant",
        Domain: "test-domain",
        AggregateId: "agg-001",
        CommandType: "CreateOrder",
        Payload: [1, 2, 3],
        CorrelationId: correlationId,
        CausationId: null,
        UserId: "system",
        Extensions: null);

    private static void SeedPublicationIndex(
        IActorStateManager stateManager,
        params UnpublishedPublicationEntry[] entries)
        => _ = stateManager.TryGetStateAsync<UnpublishedPublicationIndex>(
            UnpublishedPublicationIndex.StateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<UnpublishedPublicationIndex>(true, new UnpublishedPublicationIndex(entries)));

    private static UnpublishedPublicationEntry Entry(string messageId, string correlationId)
        => new(messageId, correlationId, DateTimeOffset.UtcNow);

    private static void SeedCheckpoint(
        IActorStateManager stateManager,
        string correlationId,
        PipelineState checkpoint)
    {
        _ = stateManager.TryGetStateAsync<PipelineState>(
            $"{PipelineKeyPrefix}{correlationId}", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<PipelineState>(true, checkpoint));
        if (checkpoint.StartSequence is long start && checkpoint.EndSequence is long end)
        {
            SeedExactEvents(stateManager, start, end, checkpoint.CorrelationId, checkpoint.CausationId ?? checkpoint.MessageId ?? "cause");
        }
    }

    private static void SeedDrainRecord(
        IActorStateManager stateManager, string trackingId, UnpublishedEventsRecord record)
    {
        record = record with { CausationId = record.CausationId ?? record.MessageId ?? trackingId };
        _ = stateManager.TryGetStateAsync<UnpublishedEventsRecord>(
            UnpublishedEventsRecord.GetStateKey(trackingId), Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<UnpublishedEventsRecord>(true, record));
        SeedExactEvents(stateManager, record.StartSequence, record.EndSequence, record.CorrelationId, record.CausationId);
    }

    private static void SeedExactEvents(IActorStateManager stateManager, long start, long end, string correlationId, string causationId)
    {
        if (start < 1 || end < start || end - start > 32) { return; }
        for (long sequence = start; sequence <= end; sequence++)
        {
            _ = stateManager.TryGetStateAsync<EventEnvelope>($"{ActorId}:events:{sequence}", Arg.Any<CancellationToken>())
                .Returns(new ConditionalValue<EventEnvelope>(true, new EventEnvelope(Guid.NewGuid().ToString(),
                    "agg-001", "test-domain", "test-tenant", "test-domain", sequence, 0, DateTimeOffset.UtcNow,
                    correlationId, causationId, "system", "1.0.0", "Created", 1, "json", [1], null)));
        }
    }

    private static void SeedRecoverableIdempotency(IActorStateManager stateManager, string messageId)
        => _ = stateManager.TryGetStateAsync<IdempotencyRecord>(
            $"idempotency:{messageId}", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<IdempotencyRecord>(true, new IdempotencyRecord(
                messageId,
                "corr-x",
                Accepted: true,
                ErrorMessage: null,
                ProcessedAt: DateTimeOffset.UtcNow.AddMinutes(-10),
                MessageId: messageId,
                ExpiresAt: DateTimeOffset.UtcNow.AddMinutes(-1),
                Disposition: IdempotencyRecordDisposition.Recoverable)));

    /// <summary>Asserts the Recoverable -> Terminal transition was staged for a message id.</summary>
    private static async Task ShouldHaveReleasedRecoverableIdempotencyAsync(
        IActorStateManager stateManager,
        string messageId)
        => await stateManager.Received(1).SetStateAsync(
            $"idempotency:{messageId}",
            Arg.Is<IdempotencyRecord>(r => r.Disposition == IdempotencyRecordDisposition.Terminal),
            Arg.Any<CancellationToken>());

    /// <summary>Mirrors AggregateActor.MaxActivationProbeEntries, which is private.</summary>
    private const int MaxActivationProbeEntries = 32;

    private static int CountStateReads(IActorStateManager stateManager, string keyPrefix)
        => stateManager.ReceivedCalls()
            .Count(c => c.GetMethodInfo().Name == nameof(IActorStateManager.TryGetStateAsync)
                && c.GetArguments().Length > 0
                && c.GetArguments()[0] is string key
                && key.StartsWith(keyPrefix, StringComparison.Ordinal));

    private static Task InvokeOnActivateAsync(AggregateActor actor) {
        MethodInfo method = typeof(AggregateActor)
            .GetMethod("OnActivateAsync", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("AggregateActor.OnActivateAsync was not found.");
        return (Task)method.Invoke(actor, null)!;
    }

    // ===== PR1: pruning ends the Recoverable exemption from bounded expiry =====
    // A pruned entry means the events are no longer outstanding. Leaving the idempotency record
    // Recoverable makes it immortal (IdempotencyChecker.IsExpired exempts Recoverable
    // unconditionally), so every later retry of that message id returns RetryableRecoverable
    // forever -- the exact failure this story was reverted for once already.

    [Fact]
    public async Task OnActivate_MalformedEntry_RetainsRecoverableIdempotency() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(ctx.StateManager, Entry("msg-malformed", string.Empty));
        SeedRecoverableIdempotency(ctx.StateManager, "msg-malformed");

        await InvokeOnActivateAsync(ctx.Actor);

        // Unverifiable recovery evidence remains owned for exact restore and later retry.
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            UnpublishedPublicationIndex.StateKey, Arg.Any<UnpublishedPublicationIndex>(), Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            Arg.Is<string>(key => key.StartsWith("idempotency:", StringComparison.Ordinal)),
            Arg.Any<IdempotencyRecord>(), Arg.Any<CancellationToken>());
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
        _ = await ctx.EventPublisher.DidNotReceive().PublishEventsAsync(Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<bool>());
    }

    [Fact]
    public async Task OnActivate_BlankMessageIdEntry_IsRetainedWithoutThrowing() {
        // CompleteRecoverableIdempotencyAsync must absorb the blank id; TryCompleteRecoverableAsync
        // throws ArgumentException on one, which would brick the activation hook.
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(ctx.StateManager, Entry(string.Empty, "corr-blank"));

        await Should.NotThrowAsync(() => InvokeOnActivateAsync(ctx.Actor));

        // Unverifiable recovery evidence remains owned for exact restore and later retry.
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            UnpublishedPublicationIndex.StateKey, Arg.Any<UnpublishedPublicationIndex>(), Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            Arg.Is<string>(key => key.StartsWith("idempotency:", StringComparison.Ordinal)),
            Arg.Any<IdempotencyRecord>(), Arg.Any<CancellationToken>());
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
        _ = await ctx.EventPublisher.DidNotReceive().PublishEventsAsync(Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<bool>());
    }

    [Fact]
    // Keep this historical executable selector for CI; missing evidence now retains recovery ownership.
    public async Task OnActivate_MissingCheckpointPruned_ReleasesTheRecoverableIdempotencyRecord() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(ctx.StateManager, Entry("msg-nocheckpoint", "corr-nocheckpoint"));
        SeedRecoverableIdempotency(ctx.StateManager, "msg-nocheckpoint");

        await InvokeOnActivateAsync(ctx.Actor);

        // Unverifiable recovery evidence remains owned for exact restore and later retry.
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            UnpublishedPublicationIndex.StateKey, Arg.Any<UnpublishedPublicationIndex>(), Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            Arg.Is<string>(key => key.StartsWith("idempotency:", StringComparison.Ordinal)),
            Arg.Any<IdempotencyRecord>(), Arg.Any<CancellationToken>());
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
        _ = await ctx.EventPublisher.DidNotReceive().PublishEventsAsync(Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<bool>());
    }

    [Fact]
    public async Task OnActivate_IncompleteCheckpoint_RetainsRecoverableIdempotency() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(ctx.StateManager, Entry("msg-badrange2", "corr-badrange2"));
        SeedRecoverableIdempotency(ctx.StateManager, "msg-badrange2");
        SeedCheckpoint(ctx.StateManager, "corr-badrange2", new PipelineState(
            "corr-badrange2",
            CommandStatus.EventsStored,
            "CreateOrder",
            DateTimeOffset.UtcNow.AddMinutes(-1),
            EventCount: 2,
            RejectionEventType: null,
            MessageId: "msg-badrange2",
            CausationId: "msg-badrange2",
            StartSequence: 4,
            EndSequence: 9));

        await InvokeOnActivateAsync(ctx.Actor);

        // Unverifiable recovery evidence remains owned for exact restore and later retry.
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            UnpublishedPublicationIndex.StateKey, Arg.Any<UnpublishedPublicationIndex>(), Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            Arg.Is<string>(key => key.StartsWith("idempotency:", StringComparison.Ordinal)),
            Arg.Any<IdempotencyRecord>(), Arg.Any<CancellationToken>());
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
        _ = await ctx.EventPublisher.DidNotReceive().PublishEventsAsync(Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<bool>());
    }

    // ===== Checkpoint stage is load-bearing and is not enforced downstream =====

    [Fact]
    public async Task OnActivate_AlreadyPublishedCheckpoint_IsRetainedWithoutPublication() {
        // HandoffStaleCommittedCheckpointAsync validates identity, event count and range but NOT the
        // stage, and its other caller admits Completed/EventsPublished. Without the stage term a
        // terminal batch that failed after publishing would leave a Completed checkpoint plus a live
        // index entry, and activation would rebuild a drain record and publish the range twice.
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(ctx.StateManager, Entry("msg-published", "corr-published"));
        SeedCheckpoint(ctx.StateManager, "corr-published", new PipelineState(
            "corr-published",
            CommandStatus.Completed,
            "CreateOrder",
            DateTimeOffset.UtcNow.AddMinutes(-1),
            EventCount: 2,
            RejectionEventType: null,
            MessageId: "msg-published",
            CausationId: "msg-published",
            StartSequence: 1,
            EndSequence: 2));

        await InvokeOnActivateAsync(ctx.Actor);

        // Unverifiable recovery evidence remains owned for exact restore and later retry.
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            UnpublishedPublicationIndex.StateKey, Arg.Any<UnpublishedPublicationIndex>(), Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            Arg.Is<string>(key => key.StartsWith("idempotency:", StringComparison.Ordinal)),
            Arg.Any<IdempotencyRecord>(), Arg.Any<CancellationToken>());
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
        _ = await ctx.EventPublisher.DidNotReceive().PublishEventsAsync(Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<bool>());
    }

    // ===== PR6: already-armed entries must not starve the unarmed tail =====

    [Fact]
    public async Task OnActivate_ArmedHeadDoesNotStarveUnarmedTailBeyondFormerProbeBound() {
        // Regression: charging ReminderArmedAt skips against MaxActivationProbeEntries left every
        // unarmed entry past index slot 32 permanently unexamined on a continuously active actor.
        const int armedCount = MaxActivationProbeEntries;
        ActivationContext ctx = CreateActorForBoundedDrain();
        var entries = new List<UnpublishedPublicationEntry>();
        for (int i = 0; i < armedCount; i++) {
            entries.Add(Entry($"msg-p{i:D3}", $"corr-p{i:D3}"));
            SeedDrainRecord(ctx.StateManager, $"msg-p{i:D3}", new UnpublishedEventsRecord(
                $"corr-p{i:D3}", 1, 1, 1, "CreateOrder", false, DateTimeOffset.UtcNow,
                RetryCount: 0, LastFailureReason: null, MessageId: $"msg-p{i:D3}",
                DeadLettered: false, ReminderArmedAt: DateTimeOffset.UtcNow.AddMinutes(-1)));
        }

        entries.Add(Entry("msg-tail", "corr-tail"));
        SeedDrainRecord(ctx.StateManager, "msg-tail", new UnpublishedEventsRecord(
            "corr-tail", 1, 1, 1, "CreateOrder", false, DateTimeOffset.UtcNow,
            RetryCount: 0, LastFailureReason: null, MessageId: "msg-tail"));

        SeedPublicationIndex(ctx.StateManager, [.. entries]);

        await InvokeOnActivateAsync(ctx.Actor);

        await ctx.TimerManager.Received(1).RegisterReminderAsync(
            Arg.Is<ActorReminder>(r => r.Name == "drain-unpublished-msg-tail"));
    }

    [Fact]
    public async Task OnActivate_EntriesWithoutDrainRecords_AreChargedOneProbeEach() {
        // Regression guard for a double-charged probe budget. An entry with no drain record costs a
        // drain read AND a checkpoint read; if both are charged, the effective ceiling halves and
        // the scan silently stops after 16 entries instead of 32, leaving the tail unexamined for
        // this activation. Armed entries cannot catch this -- they return before the second charge.
        const int seeded = 40;
        ActivationContext ctx = CreateActorForBoundedDrain();
        var entries = new List<UnpublishedPublicationEntry>();
        for (int i = 0; i < seeded; i++) {
            entries.Add(Entry($"msg-q{i:D3}", $"corr-q{i:D3}"));
        }

        SeedPublicationIndex(ctx.StateManager, [.. entries]);

        await InvokeOnActivateAsync(ctx.Actor);

        // Probe is charged only after the drain classifying read proves the entry is not already
        // armed. Hitting the bound therefore performs one extra drain peek, then breaks before the
        // checkpoint load — so drain reads are bound+1 and checkpoint reads equal the bound.
        CountStateReads(ctx.StateManager, "drain:").ShouldBe(MaxActivationProbeEntries + 1);
        CountStateReads(ctx.StateManager, PipelineKeyPrefix).ShouldBe(MaxActivationProbeEntries);
    }

    // ===== I/O matrix row: crash after event commit, before drain record =====

    [Fact]
    public async Task OnActivate_CommittedCheckpointWithoutDrainRecord_RebuildsDrainRecordAndRegistersReminder() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(ctx.StateManager, Entry("msg-orphan", "corr-orphan"));
        SeedCheckpoint(ctx.StateManager, "corr-orphan", new PipelineState(
            "corr-orphan",
            CommandStatus.EventsStored,
            "CreateOrder",
            DateTimeOffset.UtcNow.AddMinutes(-1),
            EventCount: 2,
            RejectionEventType: null,
            MessageId: "msg-orphan",
            CausationId: "msg-orphan",
            StartSequence: 4,
            EndSequence: 5));

        await InvokeOnActivateAsync(ctx.Actor);

        // The rebuilt record is written twice: once by the handoff and once by the post-registration
        // ReminderArmedAt stamp. Pin the rebuilt range on the first (unstamped) write.
        await ctx.StateManager.Received(1).SetStateAsync(
            "drain:msg-orphan",
            Arg.Is<UnpublishedEventsRecord>(r =>
                r.CorrelationId == "corr-orphan"
                && r.MessageId == "msg-orphan"
                && r.StartSequence == 4
                && r.EndSequence == 5
                && r.EventCount == 2
                && r.RetryCount == 0
                && r.ReminderArmedAt == null),
            Arg.Any<CancellationToken>());
        await ctx.TimerManager.Received(1).RegisterReminderAsync(
            Arg.Is<ActorReminder>(r => r.Name == "drain-unpublished-msg-orphan"));

        // ...and the stamp follows, so the next activation does not re-register this live reminder.
        await ctx.StateManager.Received(1).SetStateAsync(
            "drain:msg-orphan",
            Arg.Is<UnpublishedEventsRecord>(r => r.ReminderArmedAt != null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OnActivate_CommittedCheckpointWithoutDrainRecord_DoesNotPublishDuringActivation() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(ctx.StateManager, Entry("msg-orphan", "corr-orphan"));
        SeedCheckpoint(ctx.StateManager, "corr-orphan", new PipelineState(
            "corr-orphan",
            CommandStatus.EventsStored,
            "CreateOrder",
            DateTimeOffset.UtcNow.AddMinutes(-1),
            EventCount: 2,
            RejectionEventType: null,
            MessageId: "msg-orphan",
            CausationId: "msg-orphan",
            StartSequence: 4,
            EndSequence: 5));

        await InvokeOnActivateAsync(ctx.Actor);

        // Activation re-arms only. Publication belongs to the reminder path.
        _ = await ctx.EventPublisher.DidNotReceive().PublishEventsAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<bool>());
        _ = await ctx.DeadLetterPublisher.DidNotReceive().PublishDeadLetterAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<DeadLetterMessage>(),
            Arg.Any<CancellationToken>());
    }

    // ===== I/O matrix row: checkpoint missing or lacking the persisted range =====

    [Fact]
    public async Task OnActivate_CheckpointMissing_RetainsEvidenceWithoutFabricatingRange() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(ctx.StateManager, Entry("msg-gone", "corr-gone"));

        await InvokeOnActivateAsync(ctx.Actor);

        // Unverifiable recovery evidence remains owned for exact restore and later retry.
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            UnpublishedPublicationIndex.StateKey, Arg.Any<UnpublishedPublicationIndex>(), Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            Arg.Is<string>(key => key.StartsWith("idempotency:", StringComparison.Ordinal)),
            Arg.Any<IdempotencyRecord>(), Arg.Any<CancellationToken>());
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
        _ = await ctx.EventPublisher.DidNotReceive().PublishEventsAsync(Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<bool>());
    }

    [Theory]
    [InlineData(null, 2L)]
    [InlineData(1L, null)]
    public async Task OnActivate_CheckpointWithoutPersistedRange_RetainsEvidenceWithoutFabricatingRange(
        long? startSequence,
        long? endSequence) {
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(ctx.StateManager, Entry("msg-legacy", "corr-legacy"));
        SeedCheckpoint(ctx.StateManager, "corr-legacy", new PipelineState(
            "corr-legacy",
            CommandStatus.EventsStored,
            "CreateOrder",
            DateTimeOffset.UtcNow.AddMinutes(-1),
            EventCount: 2,
            RejectionEventType: null,
            MessageId: "msg-legacy",
            CausationId: "msg-legacy",
            StartSequence: startSequence,
            EndSequence: endSequence));

        await InvokeOnActivateAsync(ctx.Actor);

        // Unverifiable recovery evidence remains owned for exact restore and later retry.
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            UnpublishedPublicationIndex.StateKey, Arg.Any<UnpublishedPublicationIndex>(), Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            Arg.Is<string>(key => key.StartsWith("idempotency:", StringComparison.Ordinal)),
            Arg.Any<IdempotencyRecord>(), Arg.Any<CancellationToken>());
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
        _ = await ctx.EventPublisher.DidNotReceive().PublishEventsAsync(Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<bool>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public async Task OnActivate_CheckpointWithoutCommittedEvents_RetainsEvidence(int? eventCount) {
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(ctx.StateManager, Entry("msg-noevents", "corr-noevents"));
        SeedCheckpoint(ctx.StateManager, "corr-noevents", new PipelineState(
            "corr-noevents",
            CommandStatus.Processing,
            "CreateOrder",
            DateTimeOffset.UtcNow.AddMinutes(-1),
            EventCount: eventCount,
            RejectionEventType: null,
            MessageId: "msg-noevents",
            CausationId: "msg-noevents",
            StartSequence: 1,
            EndSequence: 2));

        await InvokeOnActivateAsync(ctx.Actor);

        // Unverifiable recovery evidence remains owned for exact restore and later retry.
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            UnpublishedPublicationIndex.StateKey, Arg.Any<UnpublishedPublicationIndex>(), Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            Arg.Is<string>(key => key.StartsWith("idempotency:", StringComparison.Ordinal)),
            Arg.Any<IdempotencyRecord>(), Arg.Any<CancellationToken>());
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
        _ = await ctx.EventPublisher.DidNotReceive().PublishEventsAsync(Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<bool>());
    }

    [Fact]
    public async Task OnActivate_CheckpointBelongsToAnotherMessage_RetainsEvidence() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(ctx.StateManager, Entry("msg-mine", "corr-shared"));
        SeedCheckpoint(ctx.StateManager, "corr-shared", new PipelineState(
            "corr-shared",
            CommandStatus.EventsStored,
            "CreateOrder",
            DateTimeOffset.UtcNow.AddMinutes(-1),
            EventCount: 2,
            RejectionEventType: null,
            MessageId: "msg-someone-else",
            CausationId: "msg-someone-else",
            StartSequence: 1,
            EndSequence: 2));

        await InvokeOnActivateAsync(ctx.Actor);

        // Unverifiable recovery evidence remains owned for exact restore and later retry.
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            UnpublishedPublicationIndex.StateKey, Arg.Any<UnpublishedPublicationIndex>(), Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            Arg.Is<string>(key => key.StartsWith("idempotency:", StringComparison.Ordinal)),
            Arg.Any<IdempotencyRecord>(), Arg.Any<CancellationToken>());
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
        _ = await ctx.EventPublisher.DidNotReceive().PublishEventsAsync(Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<bool>());
    }

    [Fact]
    public async Task OnActivate_MalformedEntry_IsRetained() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(
            ctx.StateManager,
            new UnpublishedPublicationEntry(string.Empty, "corr-blank", DateTimeOffset.UtcNow));

        await InvokeOnActivateAsync(ctx.Actor);

        // Unverifiable recovery evidence remains owned for exact restore and later retry.
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            UnpublishedPublicationIndex.StateKey, Arg.Any<UnpublishedPublicationIndex>(), Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            Arg.Is<string>(key => key.StartsWith("idempotency:", StringComparison.Ordinal)),
            Arg.Any<IdempotencyRecord>(), Arg.Any<CancellationToken>());
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
        _ = await ctx.EventPublisher.DidNotReceive().PublishEventsAsync(Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<bool>());
    }

    [Fact]
    public async Task OnActivate_NonblankMalformedEntries_RemainDurable() {
        const int entryCount = 40;
        ActivationContext ctx = CreateActorForBoundedDrain();
        UnpublishedPublicationEntry[] entries = [.. Enumerable.Range(0, entryCount)
            .Select(i => new UnpublishedPublicationEntry(
                $"msg-malformed-{i:D2}",
                string.Empty,
                DateTimeOffset.UtcNow))];
        SeedPublicationIndex(ctx.StateManager, entries);
        foreach (UnpublishedPublicationEntry entry in entries) {
            SeedRecoverableIdempotency(ctx.StateManager, entry.MessageId);
        }

        await InvokeOnActivateAsync(ctx.Actor);

        // Unverifiable recovery evidence remains owned for exact restore and later retry.
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            UnpublishedPublicationIndex.StateKey, Arg.Any<UnpublishedPublicationIndex>(), Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            Arg.Is<string>(key => key.StartsWith("idempotency:", StringComparison.Ordinal)),
            Arg.Any<IdempotencyRecord>(), Arg.Any<CancellationToken>());
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
        _ = await ctx.EventPublisher.DidNotReceive().PublishEventsAsync(Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<bool>());
    }

    [Fact]
    public async Task OnActivate_MoreMalformedEntriesThanTheProbeBudget_LeavesTheUnprocessedTailCommitted() {
        const int entryCount = 40;
        var stateManager = new FaultInjectingActorStateManager();
        UnpublishedPublicationEntry[] entries = [.. Enumerable.Range(0, entryCount)
            .Select(i => new UnpublishedPublicationEntry(
                $"msg-malformed-{i:D2}",
                string.Empty,
                DateTimeOffset.UtcNow))];
        await stateManager.SeedCommittedStateAsync(new Dictionary<string, object> {
            [UnpublishedPublicationIndex.StateKey] = new UnpublishedPublicationIndex(entries),
        });
        ActivationContext ctx = CreateActorForBoundedDrain(stateManager: stateManager);

        await InvokeOnActivateAsync(ctx.Actor);

        ((UnpublishedPublicationIndex)stateManager.CommittedState[UnpublishedPublicationIndex.StateKey]).Entries.Count.ShouldBe(entryCount);
        stateManager.CommittedState.Values.OfType<IdempotencyRecord>().ShouldAllBe(record => record.Disposition == IdempotencyRecordDisposition.Recoverable);
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
    }

    [Fact]
    public async Task OnActivate_DrainRecordWithoutReminder_ReRegistersReminderAndLeavesRetryCountUnchanged() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(ctx.StateManager, Entry("msg-armed", "corr-armed"));
        SeedDrainRecord(ctx.StateManager, "msg-armed", new UnpublishedEventsRecord(
            "corr-armed", 1, 2, 2, "CreateOrder", false, DateTimeOffset.UtcNow,
            RetryCount: 3, LastFailureReason: "pubsub down", MessageId: "msg-armed"));

        await InvokeOnActivateAsync(ctx.Actor);

        await ctx.TimerManager.Received(1).RegisterReminderAsync(
            Arg.Is<ActorReminder>(r => r.Name == "drain-unpublished-msg-armed"));

        // The record is stamped so no later activation resets the live schedule, and RetryCount is
        // left exactly as persisted — activation must not consume an attempt.
        await ctx.StateManager.Received(1).SetStateAsync(
            "drain:msg-armed",
            Arg.Is<UnpublishedEventsRecord>(r => r.RetryCount == 3 && r.ReminderArmedAt != null),
            Arg.Any<CancellationToken>());

        // A live entry is not pruned.
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            UnpublishedPublicationIndex.StateKey,
            Arg.Any<UnpublishedPublicationIndex>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OnActivate_DrainRecordAlreadyArmed_DoesNotResetTheLiveReminderSchedule() {
        // Re-registering resets dueTime to InitialDrainDelay. An aggregate that activates more often
        // than that delay would postpone its own drain indefinitely.
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(ctx.StateManager, Entry("msg-live", "corr-live"));
        SeedDrainRecord(ctx.StateManager, "msg-live", new UnpublishedEventsRecord(
            "corr-live", 1, 2, 2, "CreateOrder", false, DateTimeOffset.UtcNow,
            RetryCount: 1, LastFailureReason: "pubsub down", MessageId: "msg-live",
            DeadLettered: false, ReminderArmedAt: DateTimeOffset.UtcNow.AddMinutes(-5)));

        await InvokeOnActivateAsync(ctx.Actor);

        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            "drain:msg-live", Arg.Any<UnpublishedEventsRecord>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OnActivate_AlreadyArmedEntries_DoNotConsumeTheReArmBudget() {
        // Regression guard: counting every examined entry against the re-arm budget let the first
        // eight already-armed entries starve every entry behind them on a hot aggregate.
        const int armedCount = 8;
        const int unarmedCount = 3;
        ActivationContext ctx = CreateActorForBoundedDrain();
        var entries = new List<UnpublishedPublicationEntry>();
        for (int i = 0; i < armedCount; i++) {
            entries.Add(Entry($"msg-armed-{i:D2}", $"corr-armed-{i:D2}"));
            SeedDrainRecord(ctx.StateManager, $"msg-armed-{i:D2}", new UnpublishedEventsRecord(
                $"corr-armed-{i:D2}", 1, 1, 1, "CreateOrder", false, DateTimeOffset.UtcNow,
                RetryCount: 0, LastFailureReason: null, MessageId: $"msg-armed-{i:D2}",
                DeadLettered: false, ReminderArmedAt: DateTimeOffset.UtcNow.AddMinutes(-1)));
        }

        for (int i = 0; i < unarmedCount; i++) {
            entries.Add(Entry($"msg-new-{i:D2}", $"corr-new-{i:D2}"));
            SeedDrainRecord(ctx.StateManager, $"msg-new-{i:D2}", new UnpublishedEventsRecord(
                $"corr-new-{i:D2}", i + 1, i + 1, 1, "CreateOrder", false, DateTimeOffset.UtcNow,
                RetryCount: 0, LastFailureReason: null, MessageId: $"msg-new-{i:D2}"));
        }

        SeedPublicationIndex(ctx.StateManager, [.. entries]);

        await InvokeOnActivateAsync(ctx.Actor);

        for (int i = 0; i < unarmedCount; i++) {
            string expected = $"drain-unpublished-msg-new-{i:D2}";
            await ctx.TimerManager.Received(1).RegisterReminderAsync(
                Arg.Is<ActorReminder>(r => r.Name == expected));
        }

        await ctx.TimerManager.Received(unarmedCount).RegisterReminderAsync(Arg.Any<ActorReminder>());
    }

    [Fact]
    public async Task OnActivate_ReminderRegistrationThrows_DoesNotStampTheRecordAsArmed() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(ctx.StateManager, Entry("msg-armed", "corr-armed"));
        SeedDrainRecord(ctx.StateManager, "msg-armed", new UnpublishedEventsRecord(
            "corr-armed", 1, 2, 2, "CreateOrder", false, DateTimeOffset.UtcNow,
            RetryCount: 1, LastFailureReason: "pubsub down", MessageId: "msg-armed"));
        _ = ctx.TimerManager.RegisterReminderAsync(Arg.Any<ActorReminder>())
            .Returns(Task.FromException(new InvalidOperationException("reminder store unavailable")));

        await Should.NotThrowAsync(() => InvokeOnActivateAsync(ctx.Actor));

        // Registration WAS attempted...
        await ctx.TimerManager.Received(1).RegisterReminderAsync(
            Arg.Is<ActorReminder>(r => r.Name == "drain-unpublished-msg-armed"));

        // ...and because it failed, the record must NOT be stamped armed. This is what distinguishes
        // the throwing case from the succeeding one, which does write the stamp.
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            "drain:msg-armed",
            Arg.Is<UnpublishedEventsRecord>(r => r.ReminderArmedAt != null),
            Arg.Any<CancellationToken>());

        // Entry and record survive for the next activation.
        await ctx.StateManager.DidNotReceive().RemoveStateAsync(
            "drain:msg-armed", Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            UnpublishedPublicationIndex.StateKey,
            Arg.Any<UnpublishedPublicationIndex>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OnActivate_CheckpointRangeInconsistentWithEventCount_IsRetained() {
        // EventCount 2 but a 6-wide range: HandoffStaleCommittedCheckpointAsync would throw on every
        // activation, and the catch does not prune, so the entry would hold a re-arm slot and an
        // index capacity slot permanently.
        ActivationContext ctx = CreateActorForBoundedDrain();
        SeedPublicationIndex(ctx.StateManager, Entry("msg-badrange", "corr-badrange"));
        SeedCheckpoint(ctx.StateManager, "corr-badrange", new PipelineState(
            "corr-badrange",
            CommandStatus.EventsStored,
            "CreateOrder",
            DateTimeOffset.UtcNow.AddMinutes(-1),
            EventCount: 2,
            RejectionEventType: null,
            MessageId: "msg-badrange",
            CausationId: "msg-badrange",
            StartSequence: 4,
            EndSequence: 9));

        await InvokeOnActivateAsync(ctx.Actor);

        // Unverifiable recovery evidence remains owned for exact restore and later retry.
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            UnpublishedPublicationIndex.StateKey, Arg.Any<UnpublishedPublicationIndex>(), Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            Arg.Is<string>(key => key.StartsWith("idempotency:", StringComparison.Ordinal)),
            Arg.Any<IdempotencyRecord>(), Arg.Any<CancellationToken>());
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
        _ = await ctx.EventPublisher.DidNotReceive().PublishEventsAsync(Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<bool>());
    }

    // ===== I/O matrix row: activation with nothing outstanding =====

    [Fact]
    public async Task OnActivate_NoOutstandingEntries_ReconcilesWithoutSaving() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        _ = ctx.StateManager.TryGetStateAsync<UnpublishedPublicationIndex>(
            UnpublishedPublicationIndex.StateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<UnpublishedPublicationIndex>(false, default!));

        await InvokeOnActivateAsync(ctx.Actor);

        await ctx.StateManager.Received(2).TryGetStateAsync<UnpublishedPublicationIndex>(
            UnpublishedPublicationIndex.StateKey, Arg.Any<CancellationToken>());
        await ctx.StateManager.Received(1).ClearCacheAsync(Arg.Any<CancellationToken>());
        await ctx.StateManager.Received(1).TryGetStateAsync<int>(
            "pending_command_count", Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().TryGetStateAsync<UnpublishedEventsRecord>(
            Arg.Any<string>(), Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().TryGetStateAsync<PipelineState>(
            Arg.Any<string>(), Arg.Any<CancellationToken>());
        await ctx.StateManager.DidNotReceive().SaveStateAsync(Arg.Any<CancellationToken>());
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
    }

    [Fact]
    public async Task OnActivate_EmptyIndexWithNonzeroPendingCount_ReconcilesToZero() {
        var stateManager = new FaultInjectingActorStateManager();
        await stateManager.SeedCommittedStateAsync(new Dictionary<string, object> {
            ["pending_command_count"] = 4,
        });
        ActivationContext ctx = CreateActorForBoundedDrain(stateManager: stateManager);

        await InvokeOnActivateAsync(ctx.Actor);

        stateManager.CommittedState["pending_command_count"].ShouldBe(0);
        stateManager.Trace.Count(operation => operation == "SaveState").ShouldBe(1);
    }

    [Fact]
    public async Task OnActivate_NonemptyIndex_ReconcilesPendingCountToDistinctOwners() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        UnpublishedPublicationEntry[] entries = [
            Entry("msg-owner-1", "corr-owner-1"),
            Entry("msg-owner-2", "corr-owner-2"),
        ];
        SeedPublicationIndex(ctx.StateManager, entries);
        foreach (UnpublishedPublicationEntry entry in entries) {
            SeedDrainRecord(ctx.StateManager, entry.MessageId, new UnpublishedEventsRecord(
                entry.CorrelationId, entries.ToList().IndexOf(entry) + 1, entries.ToList().IndexOf(entry) + 1, 1, "CreateOrder", false, DateTimeOffset.UtcNow,
                RetryCount: 0, LastFailureReason: null, MessageId: entry.MessageId,
                ReminderArmedAt: DateTimeOffset.UtcNow));
        }

        _ = ctx.StateManager.TryGetStateAsync<int>(
            "pending_command_count", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<int>(true, 7));

        await InvokeOnActivateAsync(ctx.Actor);

        await ctx.StateManager.Received(1).SetStateAsync(
            "pending_command_count", 2, Arg.Any<CancellationToken>());
        await ctx.StateManager.Received(1).SaveStateAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OnActivate_ReconciliationSaveCommitsThenThrows_ObservesCommitWithoutSecondSave() {
        var stateManager = new FaultInjectingActorStateManager();
        var index = new UnpublishedPublicationIndex([
            Entry("msg-owner-1", "corr-owner-1"),
            Entry("msg-owner-2", "corr-owner-2"),
        ]);
        await stateManager.SeedCommittedStateAsync(new Dictionary<string, object> {
            [UnpublishedPublicationIndex.StateKey] = index,
            ["pending_command_count"] = 0,
            ["drain:msg-owner-1"] = new UnpublishedEventsRecord(
                "corr-owner-1", 1, 1, 1, "CreateOrder", false, DateTimeOffset.UtcNow,
                0, null, "msg-owner-1", ReminderArmedAt: DateTimeOffset.UtcNow),
            ["drain:msg-owner-2"] = new UnpublishedEventsRecord(
                "corr-owner-2", 2, 2, 1, "CreateOrder", false, DateTimeOffset.UtcNow,
                0, null, "msg-owner-2", ReminderArmedAt: DateTimeOffset.UtcNow),
        });
        stateManager.FaultAfterCall("SaveState", 1, new InvalidOperationException("commit uncertain"));
        ActivationContext ctx = CreateActorForBoundedDrain(stateManager: stateManager);

        await InvokeOnActivateAsync(ctx.Actor);

        stateManager.CommittedState["pending_command_count"].ShouldBe(2);
        stateManager.Trace.Count(operation => operation == "SaveState").ShouldBe(1);
    }

    [Fact]
    public async Task OnActivate_ReconciliationSaveCommitsThenCancels_NextTurnStillRunsBarrier() {
        var stateManager = new FaultInjectingActorStateManager();
        await stateManager.SeedCommittedStateAsync(new Dictionary<string, object> {
            ["pending_command_count"] = 3,
        });
        stateManager.FaultAfterCall(
            "SaveState",
            1,
            new OperationCanceledException("commit canceled"));
        ActivationContext ctx = CreateActorForBoundedDrain(stateManager: stateManager);

        await InvokeOnActivateAsync(ctx.Actor);
        _ = await ctx.Actor.GetStreamMetadataAsync();

        stateManager.CommittedState["pending_command_count"].ShouldBe(0);
        stateManager.Trace.Count(operation => operation == "ClearCache").ShouldBe(4);
    }

    [Fact]
    public async Task OnActivate_ReconciliationSaveFailsBeforeCommit_FirstLaterReadRepairsIt() {
        var stateManager = new FaultInjectingActorStateManager();
        var index = new UnpublishedPublicationIndex([Entry("msg-owner", "corr-owner")]);
        await stateManager.SeedCommittedStateAsync(new Dictionary<string, object> {
            [UnpublishedPublicationIndex.StateKey] = index,
            ["pending_command_count"] = 0,
            ["drain:msg-owner"] = new UnpublishedEventsRecord(
                "corr-owner", 1, 1, 1, "CreateOrder", false, DateTimeOffset.UtcNow,
                0, null, "msg-owner", ReminderArmedAt: DateTimeOffset.UtcNow),
        });
        stateManager.FaultOnCall("SaveState", 1, new InvalidOperationException("pre-commit failure"));
        ActivationContext ctx = CreateActorForBoundedDrain(stateManager: stateManager);

        await InvokeOnActivateAsync(ctx.Actor);
        stateManager.CommittedState["pending_command_count"].ShouldBe(0);

        _ = await ctx.Actor.GetStreamMetadataAsync();

        stateManager.CommittedState["pending_command_count"].ShouldBe(1);
        stateManager.Trace.Count(operation => operation == "SaveState").ShouldBe(2);
    }

    [Fact]
    public async Task OnActivate_PrecommitReconciliationFailure_NextActivationUsingSameDurableManagerRepairsIt() {
        var stateManager = new FaultInjectingActorStateManager();
        var index = new UnpublishedPublicationIndex([Entry("msg-owner", "corr-owner")]);
        await stateManager.SeedCommittedStateAsync(new Dictionary<string, object> {
            [UnpublishedPublicationIndex.StateKey] = index,
            ["pending_command_count"] = 0,
            ["drain:msg-owner"] = new UnpublishedEventsRecord(
                "corr-owner", 1, 1, 1, "CreateOrder", false, DateTimeOffset.UtcNow,
                0, null, "msg-owner", ReminderArmedAt: DateTimeOffset.UtcNow),
        });
        stateManager.FaultOnCall("SaveState", 1, new InvalidOperationException("pre-commit failure"));
        ActivationContext first = CreateActorForBoundedDrain(stateManager: stateManager);

        await InvokeOnActivateAsync(first.Actor);
        stateManager.CommittedState["pending_command_count"].ShouldBe(0);

        ActivationContext next = CreateActorForBoundedDrain(stateManager: stateManager);
        await InvokeOnActivateAsync(next.Actor);

        stateManager.CommittedState["pending_command_count"].ShouldBe(1);
    }

    [Fact]
    public async Task OnActivate_ReminderStampCommitsThenThrows_ObservesStampWithoutSecondSave() {
        var stateManager = new FaultInjectingActorStateManager();
        UnpublishedEventsRecord record = new(
            "corr-owner", 1, 1, 1, "CreateOrder", false, DateTimeOffset.UtcNow,
            0, null, "msg-owner", CausationId: "msg-owner");
        await stateManager.SeedCommittedStateAsync(new Dictionary<string, object> {
            [UnpublishedPublicationIndex.StateKey] = new UnpublishedPublicationIndex([
                Entry("msg-owner", "corr-owner"),
            ]),
            ["pending_command_count"] = 1,
            ["drain:msg-owner"] = record,
            [ActorId + ":events:1"] = new EventEnvelope(Guid.NewGuid().ToString(), "agg-001", "test-domain", "test-tenant", "test-domain", 1, 0,
                DateTimeOffset.UtcNow, "corr-owner", "msg-owner", "system", "1.0.0", "Created", 1, "json", [1], null),
        });
        stateManager.FaultAfterCall("SaveState", 1, new InvalidOperationException("commit uncertain"));
        ActivationContext ctx = CreateActorForBoundedDrain(stateManager: stateManager);

        await InvokeOnActivateAsync(ctx.Actor);

        ((UnpublishedEventsRecord)stateManager.CommittedState["drain:msg-owner"])
            .ReminderArmedAt.ShouldNotBeNull();
        stateManager.Trace.Count(operation => operation == "SaveState").ShouldBe(1);
    }

    [Fact]
    public async Task OnActivate_ReminderStampFailsBeforeCommit_LeavesRecordUnstampedWithoutCachedMutation() {
        var stateManager = new FaultInjectingActorStateManager();
        UnpublishedEventsRecord record = new(
            "corr-owner", 1, 1, 1, "CreateOrder", false, DateTimeOffset.UtcNow,
            0, null, "msg-owner", CausationId: "msg-owner");
        await stateManager.SeedCommittedStateAsync(new Dictionary<string, object> {
            [UnpublishedPublicationIndex.StateKey] = new UnpublishedPublicationIndex([
                Entry("msg-owner", "corr-owner"),
            ]),
            ["pending_command_count"] = 1,
            ["drain:msg-owner"] = record,
            [ActorId + ":events:1"] = new EventEnvelope(Guid.NewGuid().ToString(), "agg-001", "test-domain", "test-tenant", "test-domain", 1, 0,
                DateTimeOffset.UtcNow, "corr-owner", "msg-owner", "system", "1.0.0", "Created", 1, "json", [1], null),
        });
        stateManager.FaultOnCall("SaveState", 1, new InvalidOperationException("pre-commit failure"));
        ActivationContext ctx = CreateActorForBoundedDrain(stateManager: stateManager);

        await InvokeOnActivateAsync(ctx.Actor);

        ((UnpublishedEventsRecord)stateManager.CommittedState["drain:msg-owner"])
            .ReminderArmedAt.ShouldBeNull();
        stateManager.Trace.Count(operation => operation == "SaveState").ShouldBe(1);
        stateManager.Trace.ShouldContain("ClearCache");
    }

    [Fact]
    public async Task OnActivate_IndexReadFails_DegradesToNoOpWithoutFailingActivation() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        _ = ctx.StateManager.TryGetStateAsync<UnpublishedPublicationIndex>(
            UnpublishedPublicationIndex.StateKey, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ConditionalValue<UnpublishedPublicationIndex>>(
                new InvalidOperationException("state store unavailable")));

        await Should.NotThrowAsync(() => InvokeOnActivateAsync(ctx.Actor));

        await ctx.StateManager.DidNotReceive().SaveStateAsync(Arg.Any<CancellationToken>());
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
    }

    // ===== Bounded per-activation work =====

    [Fact]
    public async Task OnActivate_MoreEntriesThanTheActivationBudget_RearmsOnlyTheBudgetAndDefersTheRest() {
        const int entryCount = 12;
        const int activationBudget = 8;
        ActivationContext ctx = CreateActorForBoundedDrain();
        UnpublishedPublicationEntry[] entries = [.. Enumerable.Range(0, entryCount)
            .Select(i => Entry($"msg-{i:D2}", $"corr-{i:D2}"))];
        SeedPublicationIndex(ctx.StateManager, entries);
        foreach (UnpublishedPublicationEntry entry in entries) {
            SeedDrainRecord(ctx.StateManager, entry.MessageId, new UnpublishedEventsRecord(
                entry.CorrelationId, entries.ToList().IndexOf(entry) + 1, entries.ToList().IndexOf(entry) + 1, 1, "CreateOrder", false, DateTimeOffset.UtcNow,
                RetryCount: 0, LastFailureReason: null, MessageId: entry.MessageId));
        }

        await InvokeOnActivateAsync(ctx.Actor);

        await ctx.TimerManager.Received(activationBudget).RegisterReminderAsync(Arg.Any<ActorReminder>());
        for (int i = 0; i < activationBudget; i++) {
            string expected = $"drain-unpublished-msg-{i:D2}";
            await ctx.TimerManager.Received(1).RegisterReminderAsync(
                Arg.Is<ActorReminder>(r => r.Name == expected));
        }

        for (int i = activationBudget; i < entryCount; i++) {
            string deferred = $"drain-unpublished-msg-{i:D2}";
            await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(
                Arg.Is<ActorReminder>(r => r.Name == deferred));
        }
    }

    // ===== Per-creation-site index staging (never seeds the index) =====

    [Fact]
    public async Task ProcessCommand_PublishFails_StagesIndexEntryForTheFirstPassCreationSite() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        ConfigureCommandDefaults(ctx);
        CommandEnvelope envelope = CreateEnvelope("msg-first-pass", "corr-first-pass");
        _ = ctx.EventPublisher.PublishEventsAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<bool>())
            .Returns(new EventPublishResult(false, 0, "Pub/sub unavailable"));

        _ = await ctx.Actor.ProcessCommandAsync(envelope);

        await ctx.StateManager.Received().SetStateAsync(
            "drain:msg-first-pass",
            Arg.Any<UnpublishedEventsRecord>(),
            Arg.Any<CancellationToken>());
        await ctx.StateManager.Received().SetStateAsync(
            UnpublishedPublicationIndex.StateKey,
            Arg.Is<UnpublishedPublicationIndex>(i => i.Contains("msg-first-pass")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCommand_StaleCommittedCheckpointHandoff_StagesIndexEntryForTheHandoffCreationSite() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        ConfigureCommandDefaults(ctx);

        // A committed checkpoint left by a DIFFERENT message under the same correlation id.
        SeedCheckpoint(ctx.StateManager, "corr-shared", new PipelineState(
            "corr-shared",
            CommandStatus.EventsStored,
            "CreateOrder",
            DateTimeOffset.UtcNow.AddMinutes(-5),
            EventCount: 2,
            RejectionEventType: null,
            MessageId: "msg-stale",
            CausationId: "msg-stale",
            StartSequence: 1,
            EndSequence: 2));

        _ = await ctx.Actor.ProcessCommandAsync(CreateEnvelope("msg-incoming", "corr-shared"));

        await ctx.StateManager.Received().SetStateAsync(
            "drain:msg-stale",
            Arg.Any<UnpublishedEventsRecord>(),
            Arg.Any<CancellationToken>());
        await ctx.StateManager.Received().SetStateAsync(
            UnpublishedPublicationIndex.StateKey,
            Arg.Is<UnpublishedPublicationIndex>(i => i.Contains("msg-stale")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCommand_StaleHandoffWhenIndexAtCapacity_StillPersistsDrainRecordAndDoesNotReject() {
        // Post-commit choke point must fail open: already-committed ranges keep their drain record
        // even when the recovery index refuses a new entry. Pre-commit capacity tests must not be
        // the only coverage of StoreDrainRecordAndRegisterReminderAsync refusal.
        ActivationContext ctx = CreateActorForBoundedDrain(
            new EventDrainOptions { MaxOutstandingPublicationEntries = 1 });
        ConfigureCommandDefaults(ctx);

        _ = ctx.StateManager.TryGetStateAsync<UnpublishedPublicationIndex>(
            UnpublishedPublicationIndex.StateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<UnpublishedPublicationIndex>(
                true,
                new UnpublishedPublicationIndex([
                    new UnpublishedPublicationEntry("msg-other", "corr-other", DateTimeOffset.UtcNow),
                ])));

        SeedCheckpoint(ctx.StateManager, "corr-shared", new PipelineState(
            "corr-shared",
            CommandStatus.EventsStored,
            "CreateOrder",
            DateTimeOffset.UtcNow.AddMinutes(-5),
            EventCount: 2,
            RejectionEventType: null,
            MessageId: "msg-stale",
            CausationId: "msg-stale",
            StartSequence: 1,
            EndSequence: 2));

        CommandProcessingResult result = await ctx.Actor.ProcessCommandAsync(
            CreateEnvelope("msg-incoming", "corr-shared"));

        // The handoff must persist the drain even when the index is full. The incoming command may
        // still be fail-closed at its own pre-commit index staging — that is a separate path.
        _ = result;
        await ctx.StateManager.Received().SetStateAsync(
            "drain:msg-stale",
            Arg.Any<UnpublishedEventsRecord>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCommand_ResumePublishFails_PreservesDeadLetteredAndReminderArmedAt() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        ConfigureCommandDefaults(ctx);

        SeedCheckpoint(ctx.StateManager, "corr-resume", new PipelineState(
            "corr-resume",
            CommandStatus.EventsStored,
            "CreateOrder",
            DateTimeOffset.UtcNow.AddSeconds(-5),
            EventCount: 2,
            RejectionEventType: null,
            MessageId: "msg-resume",
            CausationId: "msg-resume",
            StartSequence: 1,
            EndSequence: 2));

        DateTimeOffset armedAt = new(2026, 8, 1, 12, 0, 0, TimeSpan.Zero);
        SeedDrainRecord(ctx.StateManager, "msg-resume", new UnpublishedEventsRecord(
            "corr-resume", 1, 2, 2, "CreateOrder", false, DateTimeOffset.UtcNow.AddMinutes(-10),
            RetryCount: 3, LastFailureReason: "prior", MessageId: "msg-resume",
            DeadLettered: true, ReminderArmedAt: armedAt));

        _ = ctx.StateManager.TryGetStateAsync<AggregateMetadata>(
            "test-tenant:test-domain:agg-001:metadata", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(true, new AggregateMetadata(2, DateTimeOffset.UtcNow, null)));
        for (int seq = 1; seq <= 2; seq++) {
            var evt = new EventEnvelope(
                Guid.NewGuid().ToString(), "agg-001", "test-aggregate", "test-tenant", "test-domain", seq, 0,
                DateTimeOffset.UtcNow, "corr-resume", "msg-resume", "system", "1.0.0", "TestEvent", 1,
                "json", [1], null);
            _ = ctx.StateManager.TryGetStateAsync<EventEnvelope>(
                $"test-tenant:test-domain:agg-001:events:{seq}", Arg.Any<CancellationToken>())
                .Returns(new ConditionalValue<EventEnvelope>(true, evt));
        }

        _ = ctx.EventPublisher.PublishEventsAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<bool>())
            .Returns(new EventPublishResult(false, 0, "Pub/sub unavailable"));

        _ = await ctx.Actor.ProcessCommandAsync(CreateEnvelope("msg-resume", "corr-resume"));

        await ctx.StateManager.Received().SetStateAsync(
            "drain:msg-resume",
            Arg.Is<UnpublishedEventsRecord>(r =>
                r.RetryCount == 3
                && r.DeadLettered
                && r.ReminderArmedAt == armedAt),
            Arg.Any<CancellationToken>());
        await ctx.TimerManager.DidNotReceive().RegisterReminderAsync(Arg.Any<ActorReminder>());
    }

    [Fact]
    public async Task ProcessCommand_ResumePublishFails_StagesIndexEntryForTheResumeCreationSite() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        ConfigureCommandDefaults(ctx);

        SeedCheckpoint(ctx.StateManager, "corr-resume", new PipelineState(
            "corr-resume",
            CommandStatus.EventsStored,
            "CreateOrder",
            DateTimeOffset.UtcNow.AddSeconds(-5),
            EventCount: 2,
            RejectionEventType: null,
            MessageId: "msg-resume",
            CausationId: "msg-resume",
            StartSequence: 1,
            EndSequence: 2));

        _ = ctx.StateManager.TryGetStateAsync<AggregateMetadata>(
            "test-tenant:test-domain:agg-001:metadata", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(true, new AggregateMetadata(2, DateTimeOffset.UtcNow, null)));
        for (int seq = 1; seq <= 2; seq++) {
            var evt = new EventEnvelope(
                Guid.NewGuid().ToString(), "agg-001", "test-aggregate", "test-tenant", "test-domain", seq, 0,
                DateTimeOffset.UtcNow, "corr-resume", "msg-resume", "system", "1.0.0", "TestEvent", 1,
                "json", [1], null);
            _ = ctx.StateManager.TryGetStateAsync<EventEnvelope>(
                $"test-tenant:test-domain:agg-001:events:{seq}", Arg.Any<CancellationToken>())
                .Returns(new ConditionalValue<EventEnvelope>(true, evt));
        }

        _ = ctx.EventPublisher.PublishEventsAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<bool>())
            .Returns(new EventPublishResult(false, 0, "Pub/sub unavailable"));

        _ = await ctx.Actor.ProcessCommandAsync(CreateEnvelope("msg-resume", "corr-resume"));

        await ctx.StateManager.Received().SetStateAsync(
            "drain:msg-resume",
            Arg.Any<UnpublishedEventsRecord>(),
            Arg.Any<CancellationToken>());
        await ctx.StateManager.Received().SetStateAsync(
            UnpublishedPublicationIndex.StateKey,
            Arg.Is<UnpublishedPublicationIndex>(i => i.Contains("msg-resume")),
            Arg.Any<CancellationToken>());
    }

    // ===== PR2: every arming site stamps ReminderArmedAt =====
    // A record created by a command and left unstamped reaches the next activation looking unarmed
    // despite a live reminder, so activation re-registers it: the due time resets to
    // InitialDrainDelay and one of the 8 re-arm slots is spent. With more than 8 outstanding records
    // the first activation after an outage still starves the tail -- the exact condition the
    // two-budget design exists to remove.

    [Fact]
    public async Task ProcessCommand_PublishFails_StampsReminderArmedAtForTheFirstPassCreationSite() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        ConfigureCommandDefaults(ctx);
        _ = ctx.EventPublisher.PublishEventsAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<bool>())
            .Returns(new EventPublishResult(false, 0, "Pub/sub unavailable"));

        _ = await ctx.Actor.ProcessCommandAsync(CreateEnvelope("msg-stamp-first", "corr-stamp-first"));

        await ctx.StateManager.Received(1).SetStateAsync(
            "drain:msg-stamp-first",
            Arg.Is<UnpublishedEventsRecord>(r => r.ReminderArmedAt != null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCommand_ReminderStampCommitsThenCancels_PropagatesCancellation() {
        var stateManager = new FaultInjectingActorStateManager();
        ActivationContext ctx = CreateActorForBoundedDrain(stateManager: stateManager);
        _ = ctx.Invoker.InvokeAsync(
                Arg.Any<CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));
        _ = ctx.EventPublisher.PublishEventsAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<IReadOnlyList<EventEnvelope>>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<bool>())
            .Returns(new EventPublishResult(false, 0, "Pub/sub unavailable"));
        stateManager.FaultAfterCall(
            "SaveState",
            4,
            new OperationCanceledException("stamp canceled"));
        CommandEnvelope command = CreateEnvelope("msg-stamp-cancel", "corr-stamp-cancel");

        _ = await Should.ThrowAsync<OperationCanceledException>(
            () => ctx.Actor.ProcessCommandAsync(command));

        ((UnpublishedEventsRecord)stateManager.CommittedState["drain:msg-stamp-cancel"])
            .ReminderArmedAt.ShouldNotBeNull();
        stateManager.CommittedState.ShouldNotContainKey(AggregateActor.EventBatchCommitWitnessKey);
        stateManager.Trace.Count(operation => operation == "SaveState").ShouldBe(4);
    }

    [Fact]
    public async Task ProcessCommand_StaleCommittedCheckpointHandoff_StampsReminderArmedAt() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        ConfigureCommandDefaults(ctx);
        SeedCheckpoint(ctx.StateManager, "corr-shared-stamp", new PipelineState(
            "corr-shared-stamp",
            CommandStatus.EventsStored,
            "CreateOrder",
            DateTimeOffset.UtcNow.AddMinutes(-5),
            EventCount: 2,
            RejectionEventType: null,
            MessageId: "msg-stale-stamp",
            CausationId: "msg-stale-stamp",
            StartSequence: 1,
            EndSequence: 2));

        _ = await ctx.Actor.ProcessCommandAsync(CreateEnvelope("msg-incoming", "corr-shared-stamp"));

        await ctx.StateManager.Received(1).SetStateAsync(
            "drain:msg-stale-stamp",
            Arg.Is<UnpublishedEventsRecord>(r => r.ReminderArmedAt != null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCommand_ResumePublishFails_StampsReminderArmedAt() {
        ActivationContext ctx = CreateActorForBoundedDrain();
        ConfigureCommandDefaults(ctx);
        SeedCheckpoint(ctx.StateManager, "corr-resume-stamp", new PipelineState(
            "corr-resume-stamp",
            CommandStatus.EventsStored,
            "CreateOrder",
            DateTimeOffset.UtcNow.AddSeconds(-5),
            EventCount: 2,
            RejectionEventType: null,
            MessageId: "msg-resume-stamp",
            CausationId: "msg-resume-stamp",
            StartSequence: 1,
            EndSequence: 2));
        _ = ctx.StateManager.TryGetStateAsync<AggregateMetadata>(
            "test-tenant:test-domain:agg-001:metadata", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(true, new AggregateMetadata(2, DateTimeOffset.UtcNow, null)));
        for (int seq = 1; seq <= 2; seq++) {
            var evt = new EventEnvelope(
                Guid.NewGuid().ToString(), "agg-001", "test-aggregate", "test-tenant", "test-domain", seq, 0,
                DateTimeOffset.UtcNow, "corr-resume-stamp", "msg-resume-stamp", "system", "1.0.0", "TestEvent", 1,
                "json", [1], null);
            _ = ctx.StateManager.TryGetStateAsync<EventEnvelope>(
                $"test-tenant:test-domain:agg-001:events:{seq}", Arg.Any<CancellationToken>())
                .Returns(new ConditionalValue<EventEnvelope>(true, evt));
        }

        _ = ctx.EventPublisher.PublishEventsAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<bool>())
            .Returns(new EventPublishResult(false, 0, "Pub/sub unavailable"));

        _ = await ctx.Actor.ProcessCommandAsync(CreateEnvelope("msg-resume-stamp", "corr-resume-stamp"));

        await ctx.StateManager.Received(1).SetStateAsync(
            "drain:msg-resume-stamp",
            Arg.Is<UnpublishedEventsRecord>(r => r.ReminderArmedAt != null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCommand_ReminderRegistrationFails_LeavesRecordUnstampedSoActivationReArms() {
        // Fail-closed direction: an unstamped record costs a redundant re-registration later; a
        // record wrongly stamped armed would be skipped by activation forever and never publish.
        ActivationContext ctx = CreateActorForBoundedDrain();
        ConfigureCommandDefaults(ctx);
        _ = ctx.EventPublisher.PublishEventsAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<bool>())
            .Returns(new EventPublishResult(false, 0, "Pub/sub unavailable"));
        _ = ctx.TimerManager.RegisterReminderAsync(Arg.Any<ActorReminder>())
            .Returns(Task.FromException(new InvalidOperationException("reminder store unavailable")));

        _ = await ctx.Actor.ProcessCommandAsync(CreateEnvelope("msg-unstamped", "corr-unstamped"));

        await ctx.StateManager.DidNotReceive().SetStateAsync(
            "drain:msg-unstamped",
            Arg.Is<UnpublishedEventsRecord>(r => r.ReminderArmedAt != null),
            Arg.Any<CancellationToken>());
        await ctx.StateManager.Received().SetStateAsync(
            "drain:msg-unstamped",
            Arg.Is<UnpublishedEventsRecord>(r => r.ReminderArmedAt == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCommand_EventsCommittedAndPublicationSucceeds_StagesIndexEntryInTheCommitBatch()
    {
        // The commit-batch staging site is the ONLY one that runs on a path where publication later
        // succeeds — the choke point never executes because no drain record is created. This test
        // must therefore drive a SUCCEEDING publication and must NOT seed the index, or the
        // assertion would be satisfied by the fixture instead of by the staging call.
        ActivationContext ctx = CreateActorForBoundedDrain();
        ConfigureCommandDefaults(ctx);
        CommandEnvelope envelope = CreateEnvelope("msg-commit-batch", "corr-commit-batch");

        var calls = new List<string>();
        ctx.StateManager
            .When(s => s.SetStateAsync(Arg.Any<string>(), Arg.Any<EventEnvelope>(), Arg.Any<CancellationToken>()))
            .Do(call => calls.Add($"SetState:{call.ArgAt<string>(0)}"));
        ctx.StateManager
            .When(s => s.SetStateAsync(Arg.Any<string>(), Arg.Any<AggregateMetadata>(), Arg.Any<CancellationToken>()))
            .Do(call => calls.Add($"SetState:{call.ArgAt<string>(0)}"));
        ctx.StateManager
            .When(s => s.SetStateAsync(
                Arg.Any<string>(),
                Arg.Any<UnpublishedPublicationIndex>(),
                Arg.Any<CancellationToken>()))
            .Do(call => calls.Add(
                $"SetState:{call.ArgAt<string>(0)}:contains={call.ArgAt<UnpublishedPublicationIndex>(1).Contains("msg-commit-batch")}"));
        ctx.StateManager
            .When(s => s.SetStateAsync(Arg.Any<string>(), Arg.Any<PipelineState>(), Arg.Any<CancellationToken>()))
            .Do(call => calls.Add(
                $"SetState:{call.ArgAt<string>(0)}:{call.ArgAt<PipelineState>(1).CurrentStage}"));
        ctx.StateManager
            .When(s => s.SaveStateAsync(Arg.Any<CancellationToken>()))
            .Do(_ => calls.Add("SaveState"));
        _ = ctx.EventPublisher.PublishEventsAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<IReadOnlyList<EventEnvelope>>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<bool>())
            .Returns(callInfo =>
            {
                calls.Add("PublishEvents");
                return new EventPublishResult(true, callInfo.ArgAt<IReadOnlyList<EventEnvelope>>(1).Count, null);
            });

        CommandProcessingResult result = await ctx.Actor.ProcessCommandAsync(envelope);

        result.Accepted.ShouldBeTrue();

        // No drain record was created, so the choke point cannot have staged this entry.
        await ctx.StateManager.DidNotReceive().SetStateAsync(
            Arg.Is<string>(s => s.StartsWith("drain:", StringComparison.Ordinal)),
            Arg.Any<UnpublishedEventsRecord>(),
            Arg.Any<CancellationToken>());
        await ctx.StateManager.Received().SetStateAsync(
            UnpublishedPublicationIndex.StateKey,
            Arg.Is<UnpublishedPublicationIndex>(i => i.Contains("msg-commit-batch")),
            Arg.Any<CancellationToken>());

        // DW-311: prove the publication-index entry is staged strictly BEFORE the first event-commit
        // SaveStateAsync() in the exact same atomic batch as the committed events, metadata, and
        // EventsStored checkpoint (and strictly before event publication begins).
        int admissionSaveOrder = calls.IndexOf("SaveState");
        int eventStageOrder = calls.IndexOf($"SetState:{ActorId}:events:1");
        int metadataStageOrder = calls.IndexOf($"SetState:{ActorId}:metadata");
        int indexStageOrder = calls.IndexOf($"SetState:{UnpublishedPublicationIndex.StateKey}:contains=True");
        int eventsStoredStageOrder = calls.IndexOf($"SetState:{PipelineKeyPrefix}corr-commit-batch:EventsStored");
        int firstCommitSaveOrder = calls.IndexOf("SaveState", eventStageOrder);
        int publishOrder = calls.IndexOf("PublishEvents");

        admissionSaveOrder.ShouldBeGreaterThanOrEqualTo(0);
        eventStageOrder.ShouldBeGreaterThan(admissionSaveOrder);
        metadataStageOrder.ShouldBeGreaterThan(admissionSaveOrder);
        indexStageOrder.ShouldBeGreaterThan(admissionSaveOrder);
        eventsStoredStageOrder.ShouldBeGreaterThan(admissionSaveOrder);
        firstCommitSaveOrder.ShouldBeGreaterThan(eventStageOrder);
        metadataStageOrder.ShouldBeLessThan(firstCommitSaveOrder);
        indexStageOrder.ShouldBeLessThan(firstCommitSaveOrder);
        eventsStoredStageOrder.ShouldBeLessThan(firstCommitSaveOrder);
        publishOrder.ShouldBeGreaterThan(firstCommitSaveOrder);
    }

    [Fact]
    public async Task ProcessCommand_EventsCommittedAndPublicationSucceeds_CommitsIndexAtomicallyWithEventsThenReleasesInTerminalBatch()
    {
        var stateManager = new FaultInjectingActorStateManager();
        ActivationContext ctx = CreateActorForBoundedDrain(stateManager: stateManager);
        int publishTraceIndex = -1;
        ConfigureDomainAndPublisher(
            ctx,
            publishSucceeds: true,
            onPublish: () => publishTraceIndex = stateManager.Trace.Count);
        CommandEnvelope envelope = CreateEnvelope("msg-atomic-happy", "corr-atomic-happy");

        CommandProcessingResult result = await ctx.Actor.ProcessCommandAsync(envelope);

        result.Accepted.ShouldBeTrue();

        List<int> saveIndices = FindTraceIndices(stateManager.Trace, "SaveState");
        saveIndices.Count.ShouldBeGreaterThanOrEqualTo(3);

        int admissionSaveOrder = saveIndices[0];
        int firstCommitSaveOrder = saveIndices[1];
        int terminalSaveOrder = saveIndices[2];

        int eventStageOrder = stateManager.Trace.IndexOf($"SetState:{ActorId}:events:1");
        int metadataStageOrder = stateManager.Trace.IndexOf($"SetState:{ActorId}:metadata");
        List<int> indexStageOrders = FindTraceIndices(
            stateManager.Trace,
            $"SetState:{UnpublishedPublicationIndex.StateKey}");

        indexStageOrders.Count.ShouldBe(2);
        int commitBatchIndexStageOrder = indexStageOrders[0];
        int terminalCleanupIndexStageOrder = indexStageOrders[1];

        // Event-commit batch: event, metadata, and publication-index entry are staged together
        // strictly between the admission save and the first event-commit SaveStateAsync().
        eventStageOrder.ShouldBeGreaterThan(admissionSaveOrder);
        metadataStageOrder.ShouldBeGreaterThan(admissionSaveOrder);
        commitBatchIndexStageOrder.ShouldBeGreaterThan(admissionSaveOrder);
        eventStageOrder.ShouldBeLessThan(firstCommitSaveOrder);
        metadataStageOrder.ShouldBeLessThan(firstCommitSaveOrder);
        commitBatchIndexStageOrder.ShouldBeLessThan(firstCommitSaveOrder);

        // Post-publish cleanup batch: index removal is staged strictly after PublishEventsAsync()
        // and strictly before the terminal SaveStateAsync().
        publishTraceIndex.ShouldBeGreaterThan(firstCommitSaveOrder);
        terminalCleanupIndexStageOrder.ShouldBeGreaterThan(publishTraceIndex);
        terminalCleanupIndexStageOrder.ShouldBeLessThan(terminalSaveOrder);

        // Verify durable committed snapshots across batch boundaries.
        IReadOnlyDictionary<string, object> afterAdmission = stateManager.CommittedSnapshots[0];
        afterAdmission.ShouldNotContainKey($"{ActorId}:events:1");
        afterAdmission.ShouldNotContainKey($"{ActorId}:metadata");
        afterAdmission.ShouldNotContainKey(UnpublishedPublicationIndex.StateKey);

        IReadOnlyDictionary<string, object> afterEventCommit = stateManager.CommittedSnapshots[1];
        afterEventCommit.ShouldContainKey($"{ActorId}:events:1");
        afterEventCommit.ShouldContainKey($"{ActorId}:metadata");
        afterEventCommit.ShouldNotContainKey("drain:msg-atomic-happy");
        ((UnpublishedPublicationIndex)afterEventCommit[UnpublishedPublicationIndex.StateKey])
            .Contains("msg-atomic-happy").ShouldBeTrue();

        IReadOnlyDictionary<string, object> afterTerminalCleanup = stateManager.CommittedSnapshots[2];
        ((UnpublishedPublicationIndex)afterTerminalCleanup[UnpublishedPublicationIndex.StateKey])
            .Entries.ShouldBeEmpty();
        ((IdempotencyRecord)afterTerminalCleanup["idempotency:msg-atomic-happy"])
            .Disposition.ShouldBe(IdempotencyRecordDisposition.Terminal);
    }

    [Fact]
    public async Task ProcessCommand_PublishFails_StagesIndexBeforeEventCommitSaveAndDrainRecordBeforeDrainSave()
    {
        var stateManager = new FaultInjectingActorStateManager();
        ActivationContext ctx = CreateActorForBoundedDrain(stateManager: stateManager);
        int publishTraceIndex = -1;
        ConfigureDomainAndPublisher(
            ctx,
            publishSucceeds: false,
            onPublish: () => publishTraceIndex = stateManager.Trace.Count);
        CommandEnvelope envelope = CreateEnvelope("msg-commit-then-drain", "corr-commit-then-drain");

        CommandProcessingResult result = await ctx.Actor.ProcessCommandAsync(envelope);

        result.Accepted.ShouldBeTrue();

        List<int> saveIndices = FindTraceIndices(stateManager.Trace, "SaveState");
        saveIndices.Count.ShouldBeGreaterThanOrEqualTo(3);

        int admissionSaveOrder = saveIndices[0];
        int firstCommitSaveOrder = saveIndices[1];
        int drainCommitSaveOrder = saveIndices[2];

        int eventStageOrder = stateManager.Trace.IndexOf($"SetState:{ActorId}:events:1");
        int metadataStageOrder = stateManager.Trace.IndexOf($"SetState:{ActorId}:metadata");
        int drainRecordStageOrder = stateManager.Trace.IndexOf("SetState:drain:msg-commit-then-drain");
        List<int> indexStageOrders = FindTraceIndices(
            stateManager.Trace,
            $"SetState:{UnpublishedPublicationIndex.StateKey}");

        indexStageOrders.Count.ShouldBe(2);
        int commitBatchIndexStageOrder = indexStageOrders[0];
        int drainBatchIndexStageOrder = indexStageOrders[1];

        // First commit batch stages events, metadata, and index entry strictly before SaveStateAsync().
        eventStageOrder.ShouldBeGreaterThan(admissionSaveOrder);
        metadataStageOrder.ShouldBeGreaterThan(admissionSaveOrder);
        commitBatchIndexStageOrder.ShouldBeGreaterThan(admissionSaveOrder);
        eventStageOrder.ShouldBeLessThan(firstCommitSaveOrder);
        metadataStageOrder.ShouldBeLessThan(firstCommitSaveOrder);
        commitBatchIndexStageOrder.ShouldBeLessThan(firstCommitSaveOrder);

        // Drain batch stages UnpublishedEventsRecord and publication-index entry strictly after
        // PublishEventsAsync() failure and strictly before the drain SaveStateAsync().
        publishTraceIndex.ShouldBeGreaterThan(firstCommitSaveOrder);
        drainRecordStageOrder.ShouldBeGreaterThan(publishTraceIndex);
        drainBatchIndexStageOrder.ShouldBeGreaterThan(publishTraceIndex);
        drainRecordStageOrder.ShouldBeLessThan(drainCommitSaveOrder);
        drainBatchIndexStageOrder.ShouldBeLessThan(drainCommitSaveOrder);

        // Durable snapshots confirm atomic visibility in both batches.
        IReadOnlyDictionary<string, object> afterEventCommit = stateManager.CommittedSnapshots[1];
        afterEventCommit.ShouldContainKey($"{ActorId}:events:1");
        afterEventCommit.ShouldContainKey($"{ActorId}:metadata");
        afterEventCommit.ShouldNotContainKey("drain:msg-commit-then-drain");
        ((UnpublishedPublicationIndex)afterEventCommit[UnpublishedPublicationIndex.StateKey])
            .Contains("msg-commit-then-drain").ShouldBeTrue();

        IReadOnlyDictionary<string, object> afterDrainCommit = stateManager.CommittedSnapshots[2];
        afterDrainCommit.ShouldContainKey("drain:msg-commit-then-drain");
        ((UnpublishedPublicationIndex)afterDrainCommit[UnpublishedPublicationIndex.StateKey])
            .Contains("msg-commit-then-drain").ShouldBeTrue();
    }

    [Fact]
    public async Task ProcessCommand_FirstCommitSaveFails_IndexStagedOnlyForAbortedBatchAndNeverSavedSeparately()
    {
        var stateManager = new FaultInjectingActorStateManager();
        // SaveState #1 is admission; SaveState #2 is the first event-commit SaveStateAsync().
        stateManager.FaultOnCall("SaveState", 2, new IOException("event commit save failed"));
        ActivationContext ctx = CreateActorForBoundedDrain(stateManager: stateManager);
        ConfigureDomainAndPublisher(ctx, publishSucceeds: true);
        CommandEnvelope envelope = CreateEnvelope("msg-commit-crash", "corr-commit-crash");

        CommandProcessingResult result = await ctx.Actor.ProcessCommandAsync(envelope);

        result.Accepted.ShouldBeFalse();
        _ = await ctx.EventPublisher.DidNotReceive().PublishEventsAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<bool>());

        List<int> saveIndices = FindTraceIndices(stateManager.Trace, "SaveState");
        saveIndices.Count.ShouldBeGreaterThanOrEqualTo(2);
        int admissionSaveOrder = saveIndices[0];
        int failedCommitSaveOrder = saveIndices[1];

        // The publication-index entry was staged ONCE — strictly inside the aborted commit batch
        // before the failing SaveStateAsync() — and no subsequent batch ever stages or saves it.
        int indexStageOrder = FindTraceIndices(
            stateManager.Trace,
            $"SetState:{UnpublishedPublicationIndex.StateKey}").ShouldHaveSingleItem();
        int eventStageOrder = stateManager.Trace.IndexOf($"SetState:{ActorId}:events:1");
        int metadataStageOrder = stateManager.Trace.IndexOf($"SetState:{ActorId}:metadata");
        int clearCacheAfterFailure = stateManager.Trace.IndexOf("ClearCache", failedCommitSaveOrder);

        eventStageOrder.ShouldBeGreaterThan(admissionSaveOrder);
        metadataStageOrder.ShouldBeGreaterThan(admissionSaveOrder);
        indexStageOrder.ShouldBeGreaterThan(admissionSaveOrder);
        eventStageOrder.ShouldBeLessThan(failedCommitSaveOrder);
        metadataStageOrder.ShouldBeLessThan(failedCommitSaveOrder);
        indexStageOrder.ShouldBeLessThan(failedCommitSaveOrder);
        clearCacheAfterFailure.ShouldBeGreaterThan(failedCommitSaveOrder);

        // No committed snapshot (including subsequent rejection/finalization saves) contains the
        // aborted batch's events, metadata, or publication-index entry.
        foreach (IReadOnlyDictionary<string, object> snapshot in stateManager.CommittedSnapshots)
        {
            snapshot.ShouldNotContainKey(UnpublishedPublicationIndex.StateKey);
            snapshot.ShouldNotContainKey($"{ActorId}:events:1");
            snapshot.ShouldNotContainKey($"{ActorId}:metadata");
        }

        stateManager.CommittedState.ShouldNotContainKey(UnpublishedPublicationIndex.StateKey);
        stateManager.CommittedState.ShouldNotContainKey($"{ActorId}:events:1");
        stateManager.CommittedState.ShouldNotContainKey($"{ActorId}:metadata");
    }

    [Fact]
    public async Task ProcessCommand_MultiCommandWithPendingDrain_PreservesPriorOwnerAndStagesNewOwnerBeforeSecondCommitSave()
    {
        var stateManager = new FaultInjectingActorStateManager();
        ActivationContext ctx = CreateActorForBoundedDrain(stateManager: stateManager);

        // Command 1: publication fails so msg-first stays in publication-index as an outstanding owner.
        ConfigureDomainAndPublisher(ctx, publishSucceeds: false);
        CommandProcessingResult firstResult = await ctx.Actor.ProcessCommandAsync(
            CreateEnvelope("msg-first", "corr-first"));
        firstResult.Accepted.ShouldBeTrue();
        ((UnpublishedPublicationIndex)stateManager.CommittedState[UnpublishedPublicationIndex.StateKey])
            .Contains("msg-first").ShouldBeTrue();

        int cmd2TraceStart = stateManager.Trace.Count;
        int cmd2SnapshotStart = stateManager.CommittedSnapshots.Count;
        int cmd2PublishTraceIndex = -1;

        // Command 2: publication succeeds; must stage [msg-first, msg-second] before its event-commit
        // SaveStateAsync() and remove only msg-second in its post-publish terminal cleanup batch.
        ConfigureDomainAndPublisher(
            ctx,
            publishSucceeds: true,
            onPublish: () => cmd2PublishTraceIndex = stateManager.Trace.Count);
        CommandProcessingResult secondResult = await ctx.Actor.ProcessCommandAsync(
            CreateEnvelope("msg-second", "corr-second"));
        secondResult.Accepted.ShouldBeTrue();

        List<int> cmd2SaveIndices = FindTraceIndices(stateManager.Trace, "SaveState", cmd2TraceStart);
        cmd2SaveIndices.Count.ShouldBeGreaterThanOrEqualTo(3);
        int cmd2AdmissionSaveOrder = cmd2SaveIndices[0];
        int cmd2FirstCommitSaveOrder = cmd2SaveIndices[1];
        int cmd2TerminalSaveOrder = cmd2SaveIndices[2];

        int cmd2EventStageOrder = stateManager.Trace.IndexOf($"SetState:{ActorId}:events:2", cmd2TraceStart);
        int cmd2MetadataStageOrder = stateManager.Trace.IndexOf($"SetState:{ActorId}:metadata", cmd2TraceStart);
        List<int> cmd2IndexStageOrders = FindTraceIndices(
            stateManager.Trace,
            $"SetState:{UnpublishedPublicationIndex.StateKey}",
            cmd2TraceStart);

        cmd2IndexStageOrders.Count.ShouldBe(2);
        int cmd2CommitBatchIndexOrder = cmd2IndexStageOrders[0];
        int cmd2TerminalCleanupIndexOrder = cmd2IndexStageOrders[1];

        cmd2EventStageOrder.ShouldBeGreaterThan(cmd2AdmissionSaveOrder);
        cmd2MetadataStageOrder.ShouldBeGreaterThan(cmd2AdmissionSaveOrder);
        cmd2CommitBatchIndexOrder.ShouldBeGreaterThan(cmd2AdmissionSaveOrder);
        cmd2EventStageOrder.ShouldBeLessThan(cmd2FirstCommitSaveOrder);
        cmd2MetadataStageOrder.ShouldBeLessThan(cmd2FirstCommitSaveOrder);
        cmd2CommitBatchIndexOrder.ShouldBeLessThan(cmd2FirstCommitSaveOrder);

        cmd2PublishTraceIndex.ShouldBeGreaterThan(cmd2FirstCommitSaveOrder);
        cmd2TerminalCleanupIndexOrder.ShouldBeGreaterThan(cmd2PublishTraceIndex);
        cmd2TerminalCleanupIndexOrder.ShouldBeLessThan(cmd2TerminalSaveOrder);

        // Immediately after Command 2's event-commit save, both owners are durably tracked.
        IReadOnlyDictionary<string, object> afterCmd2Commit = stateManager.CommittedSnapshots[cmd2SnapshotStart + 1];
        afterCmd2Commit.ShouldContainKey($"{ActorId}:events:2");
        ((AggregateMetadata)afterCmd2Commit[$"{ActorId}:metadata"]).CurrentSequence.ShouldBe(2);
        var indexAfterCmd2Commit = (UnpublishedPublicationIndex)afterCmd2Commit[UnpublishedPublicationIndex.StateKey];
        indexAfterCmd2Commit.Contains("msg-first").ShouldBeTrue();
        indexAfterCmd2Commit.Contains("msg-second").ShouldBeTrue();

        // Immediately after Command 2's terminal cleanup save, msg-second is released while msg-first remains.
        IReadOnlyDictionary<string, object> afterCmd2Terminal = stateManager.CommittedSnapshots[cmd2SnapshotStart + 2];
        var indexAfterCmd2Terminal = (UnpublishedPublicationIndex)afterCmd2Terminal[UnpublishedPublicationIndex.StateKey];
        indexAfterCmd2Terminal.Contains("msg-first").ShouldBeTrue();
        indexAfterCmd2Terminal.Contains("msg-second").ShouldBeFalse();

        var finalIndex = (UnpublishedPublicationIndex)stateManager.CommittedState[UnpublishedPublicationIndex.StateKey];
        finalIndex.Contains("msg-first").ShouldBeTrue();
        finalIndex.Contains("msg-second").ShouldBeFalse();
    }

    [Fact]
    public async Task ProcessCommand_PublishSucceeds_ReleasesTheIndexEntryInTheTerminalBatch()
    {
        ActivationContext ctx = CreateActorForBoundedDrain();
        ConfigureCommandDefaults(ctx);
        CommandEnvelope envelope = CreateEnvelope("msg-happy", "corr-happy");
        SeedPublicationIndex(ctx.StateManager, Entry("msg-happy", "corr-happy"));
        // A pre-existing publication owner must be backed by this command's committed checkpoint.
        SeedCheckpoint(ctx.StateManager, envelope.CorrelationId, new PipelineState(envelope.CorrelationId,
            CommandStatus.EventsStored, envelope.CommandType, DateTimeOffset.UnixEpoch, 1, null,
            MessageId: envelope.MessageId, CausationId: envelope.MessageId, StartSequence: 1, EndSequence: 1));
        var calls = new List<string>();
        ctx.StateManager
            .When(s => s.SetStateAsync(
                UnpublishedPublicationIndex.StateKey,
                Arg.Any<UnpublishedPublicationIndex>(),
                Arg.Any<CancellationToken>()))
            .Do(call => calls.Add(
                $"SetState:{UnpublishedPublicationIndex.StateKey}:contains={call.ArgAt<UnpublishedPublicationIndex>(1).Contains("msg-happy")}"));
        ctx.StateManager
            .When(s => s.SaveStateAsync(Arg.Any<CancellationToken>()))
            .Do(_ => calls.Add("SaveState"));
        _ = ctx.EventPublisher.PublishEventsAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<IReadOnlyList<EventEnvelope>>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<bool>())
            .Returns(callInfo =>
            {
                calls.Add("PublishEvents");
                return new EventPublishResult(true, callInfo.ArgAt<IReadOnlyList<EventEnvelope>>(1).Count, null);
            });

        CommandProcessingResult result = await ctx.Actor.ProcessCommandAsync(envelope);

        result.Accepted.ShouldBeTrue();
        await ctx.StateManager.Received().SetStateAsync(
            UnpublishedPublicationIndex.StateKey,
            Arg.Is<UnpublishedPublicationIndex>(i => !i.Contains("msg-happy")),
            Arg.Any<CancellationToken>());

        int publishOrder = calls.IndexOf("PublishEvents");
        int releaseStageOrder = calls.IndexOf($"SetState:{UnpublishedPublicationIndex.StateKey}:contains=False");
        int terminalSaveOrder = calls.IndexOf("SaveState", releaseStageOrder);

        publishOrder.ShouldBeGreaterThanOrEqualTo(0);
        releaseStageOrder.ShouldBeGreaterThan(publishOrder);
        terminalSaveOrder.ShouldBeGreaterThan(releaseStageOrder);
    }

    private static void ConfigureDomainAndPublisher(
        ActivationContext context,
        bool publishSucceeds = true,
        Action? onPublish = null,
        int domainEventCount = 1)
    {
        TestEvent[] events = [.. Enumerable.Range(0, domainEventCount).Select(_ => new TestEvent())];
        _ = context.Invoker.InvokeAsync(
                Arg.Any<CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success(events));
        _ = context.EventPublisher.PublishEventsAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<IReadOnlyList<EventEnvelope>>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<bool>())
            .Returns(callInfo =>
            {
                onPublish?.Invoke();
                return publishSucceeds
                    ? new EventPublishResult(true, callInfo.ArgAt<IReadOnlyList<EventEnvelope>>(1).Count, null)
                    : new EventPublishResult(false, 0, "Pub/sub unavailable");
            });
    }

    private static List<int> FindTraceIndices(IReadOnlyList<string> trace, string operation, int startIndex = 0)
    {
        var indices = new List<int>();
        for (int i = startIndex; i < trace.Count; i++)
        {
            if (string.Equals(trace[i], operation, StringComparison.Ordinal))
            {
                indices.Add(i);
            }
        }

        return indices;
    }

    [Fact]
    public async Task ProcessCommand_RecoverableRecordPastRetention_ReturnsRecoverableWithoutReExecutingTheDomain() {
        // Matrix row: a stored-but-unpublished command retried after the 24h window must still be
        // classified Recoverable. Failing open to Expired/Miss would re-execute the domain over an
        // aggregate that already has the events committed.
        ActivationContext ctx = CreateActorForBoundedDrain();
        ConfigureCommandDefaults(ctx);
        CommandEnvelope envelope = CreateEnvelope("msg-stale-recoverable", "corr-stale-recoverable");
        var expired = new IdempotencyRecord(
            CausationId: envelope.MessageId,
            CorrelationId: envelope.CorrelationId,
            Accepted: true,
            ErrorMessage: null,
            ProcessedAt: DateTimeOffset.UtcNow.AddDays(-3),
            EventCount: 2,
            MessageId: envelope.MessageId,
            CommandType: envelope.CommandType,
            ExpiresAt: DateTimeOffset.UtcNow.AddDays(-2),
            Disposition: IdempotencyRecordDisposition.Recoverable);
        _ = ctx.StateManager.TryGetStateAsync<IdempotencyRecord>(
            $"idempotency:{envelope.MessageId}", Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<IdempotencyRecord>(true, expired));

        CommandProcessingResult result = await ctx.Actor.ProcessCommandAsync(envelope);

        result.Accepted.ShouldBeTrue();
        result.ErrorMessage.ShouldNotBe("idempotency_key_expired");
        result.EventCount.ShouldBe(2);
        _ = await ctx.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>());
        _ = await ctx.EventPublisher.DidNotReceive().PublishEventsAsync(
            Arg.Any<AggregateIdentity>(),
            Arg.Any<IReadOnlyList<EventEnvelope>>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<bool>());
    }

    private sealed record TestEvent : Hexalith.EventStore.Contracts.Events.IEventPayload;
}
