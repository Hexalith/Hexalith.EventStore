using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.DomainServices;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Actors;

/// <summary>Target actor receipt behavior under a committed no-op outcome.</summary>
public class TrustedEffectReceiptTests
{
    /// <summary>The trusted helper forwards snapshot capture arguments and retains the requested authenticated origin.</summary>
    [Fact]
    public async Task TrustedInvokerHelperPreservesSnapshotCaptureContract()
    {
        ActorTestContext actor = AggregateActorTestHelper.CreateActor();
        (TrustedEffectSubmission submission, TrustedEffectContext context, _) = CreateEffect();
        var command = new Hexalith.EventStore.Contracts.Commands.CommandEnvelope(
            "message", submission.Identity.Tenant, submission.Identity.TargetDomain, submission.Identity.TargetAggregate,
            submission.CommandType, submission.CommandPayload, "correlation", context.CausationId, context.Workload, null);
        var origin = new TrustedEffectOrigin(submission.Identity, context.Workload, context.Purpose, context.CausationId,
            submission.CommandType, "digest");
        actor.Invoker.InvokeAsync(command, null, true, "snapshot-profile", Arg.Any<CancellationToken>()).Returns(DomainResult.NoOp());
        await actor.Invoker.InvokeTrustedEffectAsync(command, null, true, "snapshot-profile", origin, TestContext.Current.CancellationToken);
        await actor.Invoker.Received(1).InvokeAsync(command, null, true, "snapshot-profile", TestContext.Current.CancellationToken);
        await actor.Invoker.Received(1).InvokeTrustedEffectAsync(command, null, true, "snapshot-profile", origin, TestContext.Current.CancellationToken);
        await actor.Invoker.DidNotReceive().InvokeAsync(command, null, Arg.Any<CancellationToken>());
    }

    /// <summary>Exact replay reads the committed receipt without invoking the domain again.</summary>
    [Fact]
    public async Task ExactReplayReturnsReceiptWithoutHandle()
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, TrustedEffectAdmission admission) = CreateEffect();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            trustedEffectAdmissionPolicy: policy);

        TrustedEffectResult first = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");
        TrustedEffectResult replay = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");

        first.Disposition.ShouldBe(TrustedEffectDisposition.NoOp);
        first.Replayed.ShouldBeFalse();
        replay.Disposition.ShouldBe(TrustedEffectDisposition.NoOp);
        replay.Replayed.ShouldBeTrue();
        _ = await actor.Invoker.Received(1).InvokeAsync(
            Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
            Arg.Any<object?>(),
            Arg.Any<bool>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
        _ = policy.DidNotReceiveWithAnyArgs().CompleteAsync(default!);
        state.CommittedState.Keys.ShouldContain("effect_receipt_" + first.EffectId);
    }

    /// <summary>An older guarded Create receipt without a bytes digest cannot disclose its result.</summary>
    [Fact]
    public async Task LegacyGuardedCreateReceiptWithoutPayloadDigestFailsClosed()
    {
        var identity = new EffectIdentity("test-tenant", "work-tree", "registry", 1,
            EffectKindCatalog.Registry, "work", "agg-001", EffectKindCatalog.PrimaryTargetOrdinal);
        string effectId = EffectIdentityCodec.ComputeEffectId(identity);
        string key = "wrk-" + effectId;
        var submission = new TrustedEffectSubmission(identity, "CreateWorkItem", [123, 125], key, key);
        var context = new TrustedEffectContext("reactor", TrustedRegistryCreationPolicy.Purpose, "cause", "signed-token");
        var admission = new TrustedEffectAdmission(submission, context, "semantic-digest");
        var legacy = new EffectReceipt(effectId, identity, admission.SemanticDigest, TrustedEffectDisposition.Success,
            context.Workload, context.Purpose, context.CausationId, "protected-result");
        var state = new FaultInjectingActorStateManager();
        await state.SeedCommittedStateAsync(new Dictionary<string, object> { ["effect_receipt_" + effectId] = legacy });
        var policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        ActorTestContext target = AggregateActorTestHelper.CreateActor(stateManager: state,
            trustedEffectAdmissionPolicy: policy, actorId: "test-tenant:work:agg-001");

        TrustedEffectResult response = await target.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");

        response.Disposition.ShouldBe(TrustedEffectDisposition.Conflict);
        response.ResultPayload.ShouldBeNull();
        state.CommittedState["effect_receipt_" + effectId].ShouldBe(legacy);
        var collision = (EffectCollisionRecord)state.CommittedState.Single(
            entry => entry.Key.StartsWith("effect_collision_", StringComparison.Ordinal)).Value;
        collision.OriginalPayloadDigest.ShouldBeNull();
        collision.AttemptedPayloadDigest.ShouldNotBeNull();
        await target.Invoker.DidNotReceiveWithAnyArgs().InvokeTrustedEffectAsync(default!, default, default, default, default!, default);
    }

    /// <summary>A changed semantic command with the same identity cannot invoke Handle again.</summary>
    [Fact]
    public async Task SemanticCollisionDoesNotHandleAgain()
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, TrustedEffectAdmission admission) = CreateEffect();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            trustedEffectAdmissionPolicy: policy);
        _ = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>())
            .Returns(admission with { SemanticDigest = "CHANGED" });

        (await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof"))
            .Disposition.ShouldBe(TrustedEffectDisposition.Conflict);
        _ = await actor.Invoker.Received(1).InvokeAsync(
            Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
            Arg.Any<object?>(),
            Arg.Any<bool>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
        state.CommittedState.Keys.ShouldContain(key => key.StartsWith("effect_collision_", StringComparison.Ordinal));
    }

    /// <summary>An unavailable privileged audit sink prevents a collision quarantine write.</summary>
    [Fact]
    public async Task CollisionAuditFailureDoesNotMutateTarget()
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        ITrustedEffectAuditSink audit = Substitute.For<ITrustedEffectAuditSink>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, TrustedEffectAdmission admission) = CreateEffect();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            trustedEffectAdmissionPolicy: policy,
            trustedEffectAuditSink: audit);
        _ = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>())
            .Returns(admission with { SemanticDigest = "CHANGED" });
        _ = audit.AppendAsync(Arg.Any<TrustedEffectAuditRecord>(), Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new IOException("audit unavailable"));

        await Should.ThrowAsync<IOException>(
            () => actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof"));

        state.CommittedState.Keys.ShouldNotContain(key => key.StartsWith("effect_collision_", StringComparison.Ordinal));
        _ = await actor.Invoker.Received(1).InvokeAsync(
            Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
            Arg.Any<object?>(),
            Arg.Any<bool>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>Admission must complete before target receipt state is read.</summary>
    [Fact]
    public async Task DeniedCallerCannotInspectReceipt()
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, _) = CreateEffect();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>())
            .Returns<TrustedEffectAdmission>(_ => throw new InvalidOperationException("Denied"));
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            trustedEffectAdmissionPolicy: policy);

        await Should.ThrowAsync<InvalidOperationException>(
            () => actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof"));
        state.Trace.ShouldBeEmpty();
    }

    /// <summary>A forged direct actor call cannot register evidence or inspect receipt state.</summary>
    [Fact]
    public async Task InvalidGatewayProofDeniesBeforeRetentionMutation()
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        ITrustedEffectGatewayProof proof = Substitute.For<ITrustedEffectGatewayProof>();
        ITrustedEffectAuditSink audit = Substitute.For<ITrustedEffectAuditSink>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, TrustedEffectAdmission admission) = CreateEffect();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        _ = proof.ValidateAsync(admission, "forged", Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new InvalidOperationException("Invalid proof"));
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            trustedEffectAdmissionPolicy: policy,
            trustedEffectAuditSink: audit,
            trustedEffectGatewayProof: proof);

        await Should.ThrowAsync<InvalidOperationException>(
            () => actor.Actor.ProcessTrustedEffectAsync(submission, context, "forged"));

        _ = policy.DidNotReceiveWithAnyArgs().CompleteAsync(default!);
        state.Trace.ShouldBeEmpty();
        await audit.Received(1).AppendAsync(
            Arg.Is<TrustedEffectAuditRecord>(record => record.Action == "gateway-proof"
                && record.Disposition == "denied"),
            Arg.Any<CancellationToken>());
    }

    /// <summary>A proof for another actor partition cannot register tenant evidence here.</summary>
    [Fact]
    public async Task WrongTargetActorDeniesBeforeRetentionMutation()
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        ITrustedEffectAuditSink audit = Substitute.For<ITrustedEffectAuditSink>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, _) = CreateEffect();
        EffectIdentity wrongTarget = submission.Identity with { TargetAggregate = "another-target" };
        string messageId = EffectIdentityCodec.ComputeMessageId(wrongTarget);
        submission = submission with
        {
            Identity = wrongTarget,
            MessageId = messageId,
            IdempotencyKey = messageId,
        };
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>())
            .Returns(new TrustedEffectAdmission(submission, context, "DIGEST"));
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            trustedEffectAdmissionPolicy: policy,
            trustedEffectAuditSink: audit);

        await Should.ThrowAsync<InvalidOperationException>(
            () => actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof"));

        _ = policy.DidNotReceiveWithAnyArgs().CompleteAsync(default!);
        state.Trace.ShouldBeEmpty();
        await audit.Received(1).AppendAsync(
            Arg.Is<TrustedEffectAuditRecord>(record => record.Action == "target-partition"
                && record.Disposition == "denied"),
            Arg.Any<CancellationToken>());
    }

    /// <summary>A failed receipt write prevents a no-op from being reported as accepted.</summary>
    [Fact]
    public async Task ReceiptWriteFailureDoesNotReturnSuccess()
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, TrustedEffectAdmission admission) = CreateEffect();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            trustedEffectAdmissionPolicy: policy);
        string receiptKey = "effect_receipt_" + EffectIdentityCodec.ComputeEffectId(submission.Identity);
        state.FaultOnCall("SetState:" + receiptKey, 1, new IOException("receipt write failed"));

        await Should.ThrowAsync<IOException>(() => actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof"));
        state.CommittedState.ContainsKey(receiptKey).ShouldBeFalse();
    }

    /// <summary>The first target event and receipt appear in one committed state snapshot.</summary>
    [Fact]
    public async Task EventfulOutcomeCommitsReceiptWithEventBatch()
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, TrustedEffectAdmission admission) = CreateEffect();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        IDomainServiceInvoker invoker = Substitute.For<IDomainServiceInvoker>();
        _ = invoker.InvokeAsync(
                Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<bool>(), Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new AggregateActorTestHelper.TestEvent()]));
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            invoker: invoker,
            configureTrustedInvokerSubstitute: true,
            trustedEffectAdmissionPolicy: policy);

        TrustedEffectResult result = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");

        result.Disposition.ShouldBe(TrustedEffectDisposition.Success);
        string receiptKey = "effect_receipt_" + result.EffectId;
        state.CommittedSnapshots.ShouldContain(snapshot =>
            snapshot.ContainsKey(receiptKey)
            && snapshot.Keys.Any(key => key.Contains(":events:1", StringComparison.Ordinal)));
    }

    /// <summary>A lost acknowledgement after the event batch can be recovered from its receipt.</summary>
    [Fact]
    public async Task EventBatchAcknowledgementLossPreservesReceipt()
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, TrustedEffectAdmission admission) = CreateEffect();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        IDomainServiceInvoker invoker = Substitute.For<IDomainServiceInvoker>();
        _ = invoker.InvokeAsync(
                Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<bool>(), Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new AggregateActorTestHelper.TestEvent()]));
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            invoker: invoker,
            configureTrustedInvokerSubstitute: true,
            trustedEffectAdmissionPolicy: policy);
        state.FaultAfterCall("SaveState", 3, new IOException("acknowledgement lost"));

        TrustedEffectResult first = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");
        first.Disposition.ShouldBe(TrustedEffectDisposition.Success);
        string receiptKey = "effect_receipt_" + EffectIdentityCodec.ComputeEffectId(submission.Identity);
        state.CommittedState.ContainsKey(receiptKey).ShouldBeTrue();
        var restoredState = new FaultInjectingActorStateManager();
        await restoredState.SeedCommittedStateAsync(state.CreateCommittedView());
        IDomainServiceInvoker restoredInvoker = Substitute.For<IDomainServiceInvoker>();
        ActorTestContext restored = AggregateActorTestHelper.CreateActor(
            stateManager: restoredState,
            invoker: restoredInvoker,
            trustedEffectAdmissionPolicy: policy);
        TrustedEffectResult replay = await restored.Actor.ProcessTrustedEffectAsync(
            submission, context, "test-proof");
        replay.Replayed.ShouldBeTrue();
        _ = await invoker.Received(1).InvokeAsync(
            Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
            Arg.Any<object?>(),
            Arg.Any<bool>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
        _ = await restoredInvoker.DidNotReceiveWithAnyArgs().InvokeAsync(default!, default, default, default, default);
    }

    /// <summary>A domain rejection is a recorded target outcome whose receipt commits with the rejection event.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RejectionOutcomeCommitsRejectionReceiptWithEventBatch(bool missingParent)
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, TrustedEffectAdmission admission) = CreateEffect();
        if (missingParent)
        {
            var identity = new EffectIdentity("test-tenant", "work-tree", "registry", 1,
                EffectKindCatalog.Registry, "work", "missing-parent", EffectKindCatalog.PrimaryTargetOrdinal);
            string key = EffectIdentityCodec.ComputeMessageId(identity);
            submission = new TrustedEffectSubmission(identity, "AdmitChild", "{}"u8.ToArray(), key, key);
            context = new TrustedEffectContext("works", "works.registry-admit", "request", "signed-token");
            admission = new TrustedEffectAdmission(submission, context, "DIGEST");
        }

        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        IDomainServiceInvoker invoker = Substitute.For<IDomainServiceInvoker>();
        _ = invoker.InvokeAsync(
                Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<bool>(), Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Rejection([new AggregateActorTestHelper.TestRejectionEvent()]));
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            actorId: $"test-tenant:{submission.Identity.TargetDomain}:{submission.Identity.TargetAggregate}",
            stateManager: state,
            invoker: invoker,
            configureTrustedInvokerSubstitute: true,
            trustedEffectAdmissionPolicy: policy);

        TrustedEffectResult first = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");
        TrustedEffectResult replay = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");

        first.Disposition.ShouldBe(TrustedEffectDisposition.Rejection);
        first.Replayed.ShouldBeFalse();
        replay.Disposition.ShouldBe(TrustedEffectDisposition.Rejection);
        replay.Replayed.ShouldBeTrue();
        string receiptKey = "effect_receipt_" + first.EffectId;
        // A final snapshot with both keys would also pass if they had been saved in separate turns.
        state.CommittedSnapshots.ShouldContain(snapshot => snapshot.ContainsKey(receiptKey));
        state.CommittedSnapshots.ShouldAllBe(snapshot =>
            snapshot.ContainsKey(receiptKey) == snapshot.Keys.Any(key => key.Contains(":events:1", StringComparison.Ordinal)));
        var receipt = (EffectReceipt)state.CreateCommittedView()[receiptKey];
        receipt.Disposition.ShouldBe(TrustedEffectDisposition.Rejection);
        receipt.Identity.ShouldBe(submission.Identity);
        receipt.SemanticDigest.ShouldBe(admission.SemanticDigest);
        receipt.Workload.ShouldBe(context.Workload);
        receipt.Purpose.ShouldBe(context.Purpose);
        receipt.CausationId.ShouldBe(context.CausationId);
        state.CommittedState.Keys.ShouldNotContain(key => key.Contains(":events:2", StringComparison.Ordinal));
        _ = await invoker.Received(1).InvokeAsync(
            Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
            Arg.Any<object?>(),
            Arg.Any<bool>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>A colliding replay of an eventful outcome appends nothing and leaves audited quarantine evidence.</summary>
    [Fact]
    public async Task CollisionAfterEventfulOutcomeAppendsNoTargetEventAndAuditsQuarantine()
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        ITrustedEffectAuditSink audit = Substitute.For<ITrustedEffectAuditSink>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, TrustedEffectAdmission admission) = CreateEffect();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        IDomainServiceInvoker invoker = Substitute.For<IDomainServiceInvoker>();
        _ = invoker.InvokeAsync(
                Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<bool>(), Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new AggregateActorTestHelper.TestEvent()]));
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            invoker: invoker,
            configureTrustedInvokerSubstitute: true,
            trustedEffectAdmissionPolicy: policy,
            trustedEffectAuditSink: audit);
        TrustedEffectResult first = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");
        first.Disposition.ShouldBe(TrustedEffectDisposition.Success);
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>())
            .Returns(admission with { SemanticDigest = "CHANGED" });

        (await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof"))
            .Disposition.ShouldBe(TrustedEffectDisposition.Conflict);

        IReadOnlyDictionary<string, object> committed = state.CreateCommittedView();
        committed.Keys.ShouldContain(key => key.Contains(":events:1", StringComparison.Ordinal));
        committed.Keys.ShouldNotContain(key => key.Contains(":events:2", StringComparison.Ordinal));
        ((EffectReceipt)committed["effect_receipt_" + first.EffectId]).SemanticDigest.ShouldBe("DIGEST");
        var collision = (EffectCollisionRecord)committed.Single(
            static entry => entry.Key.StartsWith("effect_collision_", StringComparison.Ordinal)).Value;
        collision.EffectId.ShouldBe(first.EffectId);
        collision.OriginalSemanticDigest.ShouldBe("DIGEST");
        collision.AttemptedSemanticDigest.ShouldBe("CHANGED");
        collision.AttemptedIdentity.ShouldBe(submission.Identity);
        await audit.Received(1).AppendAsync(
            Arg.Is<TrustedEffectAuditRecord>(record => record.Action == "collision"
                && record.Disposition == "quarantined"
                && record.EffectId == first.EffectId
                && record.Tenant == submission.Identity.Tenant),
            Arg.Any<CancellationToken>());
        _ = await invoker.Received(1).InvokeAsync(
            Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
            Arg.Any<object?>(),
            Arg.Any<bool>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Expired idempotency and gateway status records do not authorize redispatch; the committed
    /// target receipt alone decides replay after a restore.
    /// </summary>
    [Fact]
    public async Task ExpiredIdempotencyAndStatusRecordsDoNotAuthorizeRedispatch()
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, TrustedEffectAdmission admission) = CreateEffect();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        IDomainServiceInvoker invoker = Substitute.For<IDomainServiceInvoker>();
        _ = invoker.InvokeAsync(
                Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<bool>(), Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new AggregateActorTestHelper.TestEvent()]));
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            invoker: invoker,
            configureTrustedInvokerSubstitute: true,
            trustedEffectAdmissionPolicy: policy);
        TrustedEffectResult first = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");
        first.Disposition.ShouldBe(TrustedEffectDisposition.Success);

        // Model TTL expiry of every actor idempotency record before an actor restore.
        Dictionary<string, object> restoredView = state.CreateCommittedView()
            .Where(static entry => !entry.Key.StartsWith("idempotency:", StringComparison.Ordinal))
            .ToDictionary(static entry => entry.Key, static entry => entry.Value, StringComparer.Ordinal);
        state.CommittedState.Keys.ShouldContain(key => key.StartsWith("idempotency:", StringComparison.Ordinal));
        restoredView.Keys.ShouldNotContain(key => key.StartsWith("idempotency:", StringComparison.Ordinal));
        var restoredState = new FaultInjectingActorStateManager();
        await restoredState.SeedCommittedStateAsync(restoredView);
        IDomainServiceInvoker restoredInvoker = Substitute.For<IDomainServiceInvoker>();
        ActorTestContext restored = AggregateActorTestHelper.CreateActor(
            stateManager: restoredState,
            invoker: restoredInvoker,
            trustedEffectAdmissionPolicy: policy);

        TrustedEffectResult replay = await restored.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");

        replay.EffectId.ShouldBe(first.EffectId);
        replay.Disposition.ShouldBe(TrustedEffectDisposition.Success);
        replay.Replayed.ShouldBeTrue();
        _ = await restoredInvoker.DidNotReceiveWithAnyArgs().InvokeAsync(default!, default, default, default, default);
        _ = await restored.StatusStore.DidNotReceiveWithAnyArgs().ReadStatusAsync(default!, default!, default);
        restoredState.CommittedState.Keys.ShouldNotContain(key => key.Contains(":events:2", StringComparison.Ordinal));
        restoredState.CommittedState.Keys.ShouldNotContain(key => key.StartsWith("idempotency:", StringComparison.Ordinal));
    }

    /// <summary>Ordinary command processing cannot claim the reserved trusted-effect namespace.</summary>
    [Fact]
    public async Task OrdinaryCommandCannotUseReservedEffectNamespace()
    {
        var state = new FaultInjectingActorStateManager();
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(stateManager: state);
        (TrustedEffectSubmission submission, _, _) = CreateEffect();
        Hexalith.EventStore.Contracts.Commands.CommandEnvelope command = AggregateActorTestHelper.CreateTestEnvelope() with
        {
            MessageId = submission.MessageId,
        };

        await Should.ThrowAsync<InvalidOperationException>(() => actor.Actor.ProcessCommandAsync(command));

        state.Trace.ShouldBeEmpty();
        _ = await actor.Invoker.DidNotReceiveWithAnyArgs().InvokeAsync(default!, default, default, default, default);
    }

    /// <summary>
    /// A same-aggregate effect whose causation is the source command's message is not a legacy
    /// replay of that command, so the target still commits its own receipt.
    /// </summary>
    [Fact]
    public async Task SameAggregateSourceCommandRecordDoesNotBlockEffectReceipt()
    {
        var state = new FaultInjectingActorStateManager();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [IdempotencyChecker.GetRecordKey("source-command")] = IdempotencyRecord.FromResult(
                new CommandProcessingIdentity("source-command", "source-command", "ScheduleResume"),
                new CommandProcessingResult(true, CorrelationId: "source-command"),
                now,
                now.AddHours(24),
                IdempotencyRecordDisposition.Terminal),
        });
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        var identity = new EffectIdentity(
            "test-tenant", "test-domain", "agg-001", 1,
            EffectKindCatalog.DateResume, "test-domain", "agg-001", 0);
        string messageId = EffectIdentityCodec.ComputeMessageId(identity);
        var submission = new TrustedEffectSubmission(identity, "CreateOrder", [1, 2, 3], messageId, messageId);
        var context = new TrustedEffectContext("reactor", "date-resume", "source-command", "signed-token");
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>())
            .Returns(new TrustedEffectAdmission(submission, context, "DIGEST"));
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            trustedEffectAdmissionPolicy: policy);

        TrustedEffectResult result = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");

        result.Disposition.ShouldBe(TrustedEffectDisposition.NoOp);
        result.Replayed.ShouldBeFalse();
        state.CommittedState.Keys.ShouldContain("effect_receipt_" + result.EffectId);
        _ = await actor.Invoker.Received(1).InvokeAsync(
            Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
            Arg.Any<object?>(),
            Arg.Any<bool>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>An in-progress erasure closes the partition to ordinary commands.</summary>
    [Fact]
    public async Task OrdinaryCommandIsRejectedWhileErasureProgressExists()
    {
        var state = new FaultInjectingActorStateManager();
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [TrustedEffectErasureProgress.StateName] = new TrustedEffectErasureProgress(
                3, 2, Completed: false, new string('A', 32)),
        });
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(stateManager: state);

        await Should.ThrowAsync<InvalidOperationException>(
            () => actor.Actor.ProcessCommandAsync(AggregateActorTestHelper.CreateTestEnvelope()));

        _ = await actor.Invoker.DidNotReceiveWithAnyArgs().InvokeAsync(default!, default, default, default, default);
        state.CommittedState.Keys.ShouldNotContain(key => key.Contains(":events:", StringComparison.Ordinal));
        state.CommittedState.Keys.ShouldNotContain(key => key.StartsWith("idempotency:", StringComparison.Ordinal));
    }

    /// <summary>
    /// A deletion fence alone leaves ordinary commands open. A failed deletion entry can leave a
    /// fence on an Active tenant, and only erasure progress closes the partition.
    /// </summary>
    [Fact]
    public async Task OrdinaryCommandIsAcceptedWhileOnlyDeletionFenceExists()
    {
        var state = new FaultInjectingActorStateManager();
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [TrustedEffectDeletionFence.StateName] = new TrustedEffectDeletionFence(
                "test-tenant", DateTimeOffset.UnixEpoch, "INVENTORY"),
        });
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(stateManager: state);
        _ = actor.Invoker.InvokeAsync(
                Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new AggregateActorTestHelper.TestEvent()]));

        CommandProcessingResult result = await actor.Actor.ProcessCommandAsync(
            AggregateActorTestHelper.CreateTestEnvelope());

        result.Accepted.ShouldBeTrue();
        _ = await actor.Invoker.Received(1).InvokeAsync(
            Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
            Arg.Any<object?>(),
            Arg.Any<CancellationToken>());
        state.CommittedState.Keys.ShouldContain(key => key.Contains(":events:1", StringComparison.Ordinal));
        state.CommittedState.Keys.ShouldContain(TrustedEffectDeletionFence.StateName);
    }

    /// <summary>Fence and erasure denials are audited before any receipt read.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeletionDenialsAreAuditedBeforeReceiptAccess(bool erasing)
    {
        var state = new FaultInjectingActorStateManager();
        await state.SeedCommittedStateAsync(erasing
            ? new Dictionary<string, object>
            {
                [TrustedEffectErasureProgress.StateName] = new TrustedEffectErasureProgress(
                    0, 1, Completed: true, new string('A', 32)),
            }
            : new Dictionary<string, object>
            {
                [TrustedEffectDeletionFence.StateName] = new TrustedEffectDeletionFence(
                    "test-tenant", DateTimeOffset.UnixEpoch, "INVENTORY"),
            });
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        ITrustedEffectAuditSink audit = Substitute.For<ITrustedEffectAuditSink>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, TrustedEffectAdmission admission) = CreateEffect();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            trustedEffectAdmissionPolicy: policy,
            trustedEffectAuditSink: audit);

        await Should.ThrowAsync<InvalidOperationException>(
            () => actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof"));

        await audit.Received(1).AppendAsync(
            Arg.Is<TrustedEffectAuditRecord>(record => record.Action == (erasing ? "erasure-progress" : "deletion-fence")
                && record.Disposition == "denied"
                && record.Tenant == submission.Identity.Tenant
                && record.EffectId == EffectIdentityCodec.ComputeEffectId(submission.Identity)),
            Arg.Any<CancellationToken>());
        state.Trace.ShouldNotContain(entry => entry.StartsWith("TryGetState:effect_receipt_", StringComparison.Ordinal));
    }

    /// <summary>
    /// Field boundaries are part of the collision key, so attempts whose concatenated text is
    /// equal still leave two distinct quarantine records.
    /// </summary>
    [Fact]
    public async Task CollisionKeysSeparateAmbiguousFieldBoundaries()
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, TrustedEffectAdmission admission) = CreateEffect();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            trustedEffectAdmissionPolicy: policy);
        _ = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");

        TrustedEffectContext first = context with { Workload = "b" };
        TrustedEffectContext second = context with { Workload = "ab" };
        _ = policy.PrepareAsync(submission, first, Arg.Any<CancellationToken>())
            .Returns(new TrustedEffectAdmission(submission, first, "CHANGEDa"));
        _ = policy.PrepareAsync(submission, second, Arg.Any<CancellationToken>())
            .Returns(new TrustedEffectAdmission(submission, second, "CHANGED"));
        (await actor.Actor.ProcessTrustedEffectAsync(submission, first, "test-proof"))
            .Disposition.ShouldBe(TrustedEffectDisposition.Conflict);
        (await actor.Actor.ProcessTrustedEffectAsync(submission, second, "test-proof"))
            .Disposition.ShouldBe(TrustedEffectDisposition.Conflict);

        state.CreateCommittedView().Keys
            .Count(static key => key.StartsWith("effect_collision_", StringComparison.Ordinal))
            .ShouldBe(2);
    }

    /// <summary>
    /// A trusted-effect command receiving a safe authorization denial commits a
    /// <see cref="TrustedEffectDisposition.Denied"/> receipt (never <see cref="TrustedEffectDisposition.NoOp"/>),
    /// records a terminal non-accepted idempotency outcome with <see cref="DomainServiceSafeDenialException.SafeResultCode"/>,
    /// and replays as denied without invoking the domain service again.
    /// </summary>
    [Theory]
    [InlineData(401, "domain_service_safe_denial_401")]
    [InlineData(403, "domain_service_safe_denial_403")]
    [InlineData(404, "domain_service_safe_denial_404")]
    [InlineData(503, "domain_service_safe_denial_503")]
    public async Task SafeDenialOutcomeCommitsDeniedReceiptAndReplaysDenied(int statusCode, string expectedSafeCode)
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, TrustedEffectAdmission admission) = CreateEffect();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        IDomainServiceInvoker invoker = Substitute.For<IDomainServiceInvoker>();
        _ = invoker.InvokeAsync(
                Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<bool>(), Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns<Task<DomainResult>>(_ =>
                Task.FromException<DomainResult>(new DomainServiceSafeDenialException(statusCode)));
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            invoker: invoker,
            configureTrustedInvokerSubstitute: true,
            trustedEffectAdmissionPolicy: policy);

        TrustedEffectResult first = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");
        TrustedEffectResult replay = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");

        first.Disposition.ShouldBe(TrustedEffectDisposition.Denied);
        first.Disposition.ShouldNotBe(TrustedEffectDisposition.NoOp);
        first.Replayed.ShouldBeFalse();
        first.ResultPayload.ShouldBeNull();
        replay.EffectId.ShouldBe(first.EffectId);
        replay.Disposition.ShouldBe(TrustedEffectDisposition.Denied);
        replay.Replayed.ShouldBeTrue();
        replay.ResultPayload.ShouldBeNull();

        IReadOnlyDictionary<string, object> committed = state.CreateCommittedView();
        string receiptKey = "effect_receipt_" + first.EffectId;
        committed.ShouldContainKey(receiptKey);
        EffectReceipt receipt = committed[receiptKey].ShouldBeOfType<EffectReceipt>();
        receipt.Disposition.ShouldBe(TrustedEffectDisposition.Denied);
        receipt.ResultPayload.ShouldBeNull();
        receipt.Identity.ShouldBe(submission.Identity);
        receipt.SemanticDigest.ShouldBe(admission.SemanticDigest);
        receipt.Workload.ShouldBe(context.Workload);
        receipt.Purpose.ShouldBe(context.Purpose);
        receipt.CausationId.ShouldBe(context.CausationId);

        TrustedEffectEvidenceIndex index = committed[TrustedEffectEvidenceIndex.StateName]
            .ShouldBeOfType<TrustedEffectEvidenceIndex>();
        index.ReceiptKeys.ShouldContain(receiptKey);

        string idempotencyKey = IdempotencyChecker.GetRecordKey(submission.MessageId);
        committed.ShouldContainKey(idempotencyKey);
        IdempotencyRecord idempotencyRecord = committed[idempotencyKey].ShouldBeOfType<IdempotencyRecord>();
        idempotencyRecord.Accepted.ShouldBeFalse();
        idempotencyRecord.EventCount.ShouldBe(0);
        idempotencyRecord.ErrorMessage.ShouldBe(expectedSafeCode);
        idempotencyRecord.FailureReason.ShouldBe("DomainRejected");
        idempotencyRecord.ResultPayload.ShouldBeNull();
        idempotencyRecord.ResultPayloadWithheld.ShouldBeTrue();
        idempotencyRecord.Disposition.ShouldBe(IdempotencyRecordDisposition.Terminal);

        CommandProcessingResult terminalResult = idempotencyRecord.ToResult();
        terminalResult.Accepted.ShouldBeFalse();
        terminalResult.EventCount.ShouldBe(0);
        terminalResult.ErrorMessage.ShouldBe(expectedSafeCode);
        terminalResult.ResultPayload.ShouldBeNull();
        terminalResult.ResultPayloadWithheld.ShouldBeTrue();

        committed.Keys.ShouldNotContain(key => key.Contains(":events:", StringComparison.Ordinal));
        committed.Keys.ShouldNotContain(key => key.Contains(":pipeline:", StringComparison.Ordinal));
        _ = await invoker.Received(1).InvokeAsync(
            Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
            Arg.Any<object?>(),
            Arg.Any<bool>(), Arg.Any<string?>(),
            Arg.Any<CancellationToken>());

        // Replay after actor restore and idempotency TTL expiry still returns the Denied receipt.
        Dictionary<string, object> restoredView = committed
            .Where(static entry => !entry.Key.StartsWith("idempotency:", StringComparison.Ordinal))
            .ToDictionary(static entry => entry.Key, static entry => entry.Value, StringComparer.Ordinal);
        var restoredState = new FaultInjectingActorStateManager();
        await restoredState.SeedCommittedStateAsync(restoredView);
        IDomainServiceInvoker restoredInvoker = Substitute.For<IDomainServiceInvoker>();
        ActorTestContext restored = AggregateActorTestHelper.CreateActor(
            stateManager: restoredState,
            invoker: restoredInvoker,
            trustedEffectAdmissionPolicy: policy);

        TrustedEffectResult restoredReplay = await restored.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");

        restoredReplay.EffectId.ShouldBe(first.EffectId);
        restoredReplay.Disposition.ShouldBe(TrustedEffectDisposition.Denied);
        restoredReplay.Replayed.ShouldBeTrue();
        restoredReplay.ResultPayload.ShouldBeNull();
        _ = await restoredInvoker.DidNotReceiveWithAnyArgs().InvokeAsync(default!, default, default, default, default);
        restoredState.CreateCommittedView()[receiptKey].ShouldBeOfType<EffectReceipt>()
            .Disposition.ShouldBe(TrustedEffectDisposition.Denied);
    }

    /// <summary>A lost acknowledgement after committing a safe-denial receipt still recovers as Denied.</summary>
    [Fact]
    public async Task SafeDenialAcknowledgementLossPreservesDeniedReceipt()
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, TrustedEffectAdmission admission) = CreateEffect();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        IDomainServiceInvoker invoker = Substitute.For<IDomainServiceInvoker>();
        _ = invoker.InvokeAsync(
                Arg.Any<Hexalith.EventStore.Contracts.Commands.CommandEnvelope>(),
                Arg.Any<object?>(),
                Arg.Any<bool>(), Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns<Task<DomainResult>>(_ =>
                Task.FromException<DomainResult>(new DomainServiceSafeDenialException(403)));
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            invoker: invoker,
            configureTrustedInvokerSubstitute: true,
            trustedEffectAdmissionPolicy: policy);
        state.FaultAfterCall("SaveState", 2, new IOException("acknowledgement lost"));

        TrustedEffectResult first = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");

        first.Disposition.ShouldBe(TrustedEffectDisposition.Denied);
        first.Replayed.ShouldBeFalse();
        string receiptKey = "effect_receipt_" + first.EffectId;
        state.CreateCommittedView()[receiptKey].ShouldBeOfType<EffectReceipt>()
            .Disposition.ShouldBe(TrustedEffectDisposition.Denied);

        var restoredState = new FaultInjectingActorStateManager();
        await restoredState.SeedCommittedStateAsync(state.CreateCommittedView());
        IDomainServiceInvoker restoredInvoker = Substitute.For<IDomainServiceInvoker>();
        ActorTestContext restored = AggregateActorTestHelper.CreateActor(
            stateManager: restoredState,
            invoker: restoredInvoker,
            trustedEffectAdmissionPolicy: policy);

        TrustedEffectResult replay = await restored.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");

        replay.Disposition.ShouldBe(TrustedEffectDisposition.Denied);
        replay.Replayed.ShouldBeTrue();
        replay.ResultPayload.ShouldBeNull();
        _ = await restoredInvoker.DidNotReceiveWithAnyArgs().InvokeAsync(default!, default, default, default, default);
    }

    /// <summary>A genuine <see cref="DomainResult.NoOp"/> trusted-effect command still records NoOp and Accepted.</summary>
    [Fact]
    public async Task GenuineNoOpOutcomeStillCommitsNoOpReceiptAndAcceptedIdempotencyRecord()
    {
        var state = new FaultInjectingActorStateManager();
        ITrustedEffectAdmissionPolicy policy = Substitute.For<ITrustedEffectAdmissionPolicy>();
        (TrustedEffectSubmission submission, TrustedEffectContext context, TrustedEffectAdmission admission) = CreateEffect();
        _ = policy.PrepareAsync(submission, context, Arg.Any<CancellationToken>()).Returns(admission);
        ActorTestContext actor = AggregateActorTestHelper.CreateActor(
            stateManager: state,
            trustedEffectAdmissionPolicy: policy);

        TrustedEffectResult first = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");
        TrustedEffectResult replay = await actor.Actor.ProcessTrustedEffectAsync(submission, context, "test-proof");

        first.Disposition.ShouldBe(TrustedEffectDisposition.NoOp);
        first.Replayed.ShouldBeFalse();
        replay.Disposition.ShouldBe(TrustedEffectDisposition.NoOp);
        replay.Replayed.ShouldBeTrue();

        IReadOnlyDictionary<string, object> committed = state.CreateCommittedView();
        committed["effect_receipt_" + first.EffectId].ShouldBeOfType<EffectReceipt>()
            .Disposition.ShouldBe(TrustedEffectDisposition.NoOp);
        IdempotencyRecord idempotencyRecord = committed[IdempotencyChecker.GetRecordKey(submission.MessageId)]
            .ShouldBeOfType<IdempotencyRecord>();
        idempotencyRecord.Accepted.ShouldBeTrue();
        idempotencyRecord.ErrorMessage.ShouldBeNull();
        idempotencyRecord.Disposition.ShouldBe(IdempotencyRecordDisposition.Terminal);
    }

    private static (TrustedEffectSubmission, TrustedEffectContext, TrustedEffectAdmission) CreateEffect()
    {
        var identity = new EffectIdentity(
            "test-tenant", "test-domain", "source-001", 1,
            EffectKindCatalog.DateResume, "test-domain", "agg-001", 0);
        string messageId = EffectIdentityCodec.ComputeMessageId(identity);
        var submission = new TrustedEffectSubmission(identity, "CreateOrder", [1, 2, 3], messageId, messageId);
        var context = new TrustedEffectContext("reactor", "date-resume", "source-cause", "signed-token");
        return (submission, context, new TrustedEffectAdmission(submission, context, "DIGEST"));
    }
}
