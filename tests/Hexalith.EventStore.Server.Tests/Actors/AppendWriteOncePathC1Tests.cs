using Dapr.Actors.Runtime;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Replay;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Contracts.Snapshots;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Projections;
using Hexalith.EventStore.Server.Streams;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

using static Hexalith.EventStore.Server.Tests.Actors.AggregateActorTestHelper;

namespace Hexalith.EventStore.Server.Tests.Actors;

/// <summary>
/// Story 4.16 Path C1 deterministic application-layer tests for <see cref="AggregateMetadata.StateRevision"/>,
/// PostgreSQL <c>SQLSTATE 40001</c> conflict classification, unknown-outcome reconciliation, metadata-only saves,
/// manual snapshots, readers, and resumable erasure.
/// </summary>
public sealed class AppendWriteOncePathC1Tests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void IsRetryablePersistenceConflict_ClassifiesSqlState40001AndInvalidOperationOnly()
    {
        AggregateActor.IsRetryablePersistenceConflict(new InvalidOperationException("in-memory conflict"))
            .ShouldBeTrue();
        AggregateActor.IsRetryablePersistenceConflict(
            new Exception("ERR_ACTOR_STATE_TRANSACTION_SAVE: ERROR: write-once violation (SQLSTATE 40001)"))
            .ShouldBeTrue();
        AggregateActor.IsRetryablePersistenceConflict(
            new IOException("outer", new Exception("wrapped (SQLSTATE 40001)")))
            .ShouldBeTrue();
        AggregateActor.IsRetryablePersistenceConflict(
            new AggregateException(new IOException("other"), new Exception("inner (SQLSTATE 40001)")))
            .ShouldBeTrue();

        // ObjectDisposedException (subclass of InvalidOperationException) and InvalidOperationException
        // wrapping a permanent non-40001 SQLSTATE must NOT classify as retryable.
        AggregateActor.IsRetryablePersistenceConflict(new ObjectDisposedException("state-manager"))
            .ShouldBeFalse();
        AggregateActor.IsRetryablePersistenceConflict(
            new InvalidOperationException("outer", new ObjectDisposedException("inner")))
            .ShouldBeFalse();
        AggregateActor.IsRetryablePersistenceConflict(
            new InvalidOperationException("wrapper", new Exception("ERROR: ttl prohibited (SQLSTATE P0001)")))
            .ShouldBeFalse();

        // Permanent contract violations (P0001) and transport/auth failures must NOT classify as retryable.
        AggregateActor.IsRetryablePersistenceConflict(
            new Exception("ERR_ACTOR_STATE_TRANSACTION_SAVE: ERROR: expiredate prohibited (SQLSTATE P0001)"))
            .ShouldBeFalse();
        AggregateActor.IsRetryablePersistenceConflict(
            new Exception("ERR_ACTOR_STATE_TRANSACTION_SAVE: ERROR: post-erasure insert prohibited (SQLSTATE P0001)"))
            .ShouldBeFalse();
        AggregateActor.IsRetryablePersistenceConflict(
            new HttpRequestException("sidecar unavailable"))
            .ShouldBeFalse();
        AggregateActor.IsRetryablePersistenceConflict(
            new UnauthorizedAccessException("auth denied"))
            .ShouldBeFalse();
        AggregateActor.IsRetryablePersistenceConflict(
            new InvalidOperationException("wrapper", new HttpRequestException("sidecar unavailable")))
            .ShouldBeFalse();
        AggregateActor.IsRetryablePersistenceConflict(
            new InvalidOperationException("wrapper", new UnauthorizedAccessException("auth denied")))
            .ShouldBeFalse();
        AggregateActor.IsRetryablePersistenceConflict(new InvalidOperationException("mislabeled (SQLSTATE 400010)"))
            .ShouldBeFalse();
        AggregateActor.IsRetryablePersistenceConflict(new Exception("mislabeled (SQLSTATE 40001_extra)"))
            .ShouldBeFalse();
        AggregateActor.IsRetryablePersistenceConflict(new AggregateException(
            new ObjectDisposedException("state-manager"), new Exception("race (SQLSTATE 40001)")))
            .ShouldBeFalse();
        AggregateActor.IsRetryablePersistenceConflict(new AggregateException(
            new Exception("invalid (SQLSTATE P0001)"), new Exception("race (SQLSTATE 40001)")))
            .ShouldBeFalse();
        AggregateActor.IsRetryablePersistenceConflict(new Exception("race (SQLSTATE 40001), invalid (SQLSTATE P0001)"))
            .ShouldBeFalse();
    }

    [Fact]
    public async Task ProcessCommandAsync_AdvancesStateRevisionMonotonicallyAcrossAppends()
    {
        var state = new FaultInjectingActorStateManager();
        ActorTestContext context = CreateActor(stateManager: state);
        _ = context.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        CommandEnvelope first = CreateTestEnvelope(correlationId: "corr-1") with { MessageId = "msg-1" };
        CommandEnvelope second = CreateTestEnvelope(correlationId: "corr-2") with { MessageId = "msg-2" };

        (await context.Actor.ProcessCommandAsync(first)).Accepted.ShouldBeTrue();
        AggregateMetadata afterFirst = state.CommittedState[first.AggregateIdentity.MetadataKey].ShouldBeOfType<AggregateMetadata>();
        afterFirst.CurrentSequence.ShouldBe(1);
        afterFirst.StateRevision.ShouldBe(1);

        (await context.Actor.ProcessCommandAsync(second)).Accepted.ShouldBeTrue();
        AggregateMetadata afterSecond = state.CommittedState[first.AggregateIdentity.MetadataKey].ShouldBeOfType<AggregateMetadata>();
        afterSecond.CurrentSequence.ShouldBe(2);
        afterSecond.StateRevision.ShouldBe(2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ProcessCommandAsync_RejectsMetadataThatAppearedOrDriftedDuringDomainInvocation(bool startEmpty)
    {
        var state = new FaultInjectingActorStateManager();
        CommandEnvelope command = CreateTestEnvelope(correlationId: startEmpty ? "corr-appear" : "corr-drift")
            with { MessageId = startEmpty ? "msg-appear" : "msg-drift" };
        AggregateIdentity identity = command.AggregateIdentity;

        if (!startEmpty)
        {
            await state.SeedCommittedStateAsync(new Dictionary<string, object>
            {
                [identity.MetadataKey] = new AggregateMetadata(1, FixedNow, null) { StateRevision = 2 },
                [$"{identity.EventStreamKeyPrefix}1"] = CreateValidEvent(identity, 1),
            });
        }

        ActorTestContext context = CreateActor(stateManager: state);
        AggregateMetadata competingMetadata = startEmpty
            ? new AggregateMetadata(1, FixedNow, null) { StateRevision = 1 }
            : new AggregateMetadata(1, FixedNow, null) { StateRevision = 3 };

        _ = context.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                await state.InjectConcurrentWinnerAsync(new Dictionary<string, object>
                {
                    [identity.MetadataKey] = competingMetadata,
                });
                return DomainResult.Success([new TestEvent()]);
            });

        CommandProcessingResult result = await context.Actor.ProcessCommandAsync(command);

        result.Accepted.ShouldBeFalse();
        state.CreateCommittedView()[identity.MetadataKey].ShouldBe(competingMetadata);
    }

    [Fact]
    public async Task ProcessCommandAsync_RetriesOnSqlState40001WithConcurrentWinnerWitnessAndPreservesWinner()
    {
        var state = new FaultInjectingActorStateManager();
        ActorTestContext context = CreateActor(
            concurrencyOptions: new CommandConcurrencyOptions { MaxPersistenceConflictRetries = 2 },
            stateManager: state);
        CommandEnvelope command = CreateTestEnvelope(correlationId: "corr-loser") with { MessageId = "msg-loser" };
        AggregateIdentity identity = command.AggregateIdentity;

        string winnerMessageId = UniqueIdHelper.GenerateSortableUniqueStringId();
        EventEnvelope winnerEvent = new(
            winnerMessageId, identity.AggregateId, "test-aggregate", identity.TenantId, identity.Domain,
            1, 10, FixedNow, "corr-winner", "corr-winner", "user-w", "v1", "WinnerEvent", 1, "json", "{}"u8.ToArray(), null);
        var winnerMetadata = new AggregateMetadata(1, FixedNow, null) { StateRevision = 1 };

        _ = context.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        // Save 1 is Processing checkpoint; Save 2 is the event batch commit.
        // Concurrent winner commits seq=1/rev=1 AND its own EventBatchCommitWitnessKey before Save 2 throws SQLSTATE 40001.
        state.FaultOnCall(
            "SaveState",
            2,
            new IOException("Dapr API failure", new Exception("ERROR: revision conflict (SQLSTATE 40001)")),
            manager => manager.InjectConcurrentWinnerAsync(new Dictionary<string, object>
            {
                [$"{identity.EventStreamKeyPrefix}1"] = winnerEvent,
                [identity.MetadataKey] = winnerMetadata,
                [AggregateActor.EventBatchCommitWitnessKey] = "concurrent-winner-attempt-token",
            }));

        CommandProcessingResult result = await context.Actor.ProcessCommandAsync(command);

        result.Accepted.ShouldBeTrue();
        _ = await context.Invoker.Received(2).InvokeAsync(command, Arg.Any<object?>(), Arg.Any<CancellationToken>());
        IReadOnlyDictionary<string, object> durable = state.CreateCommittedView();
        ((EventEnvelope)durable[$"{identity.EventStreamKeyPrefix}1"]).MessageId.ShouldBe(winnerMessageId);
        ((EventEnvelope)durable[$"{identity.EventStreamKeyPrefix}2"]).CorrelationId.ShouldBe("corr-loser");
        AggregateMetadata finalMetadata = durable[identity.MetadataKey].ShouldBeOfType<AggregateMetadata>();
        finalMetadata.CurrentSequence.ShouldBe(2);
        finalMetadata.StateRevision.ShouldBe(2);
    }

    /// <summary>A turn that lost to an erasure mark must stop before calling the domain again.</summary>
    [Fact]
    public async Task ProcessCommandAsync_StopsBeforeDomainWhenErasureBecamePendingDuringConflict()
    {
        var state = new FaultInjectingActorStateManager();
        CommandEnvelope command = CreateTestEnvelope(correlationId: "corr-erasure-retry");
        AggregateIdentity identity = command.AggregateIdentity;
        var head = new AggregateMetadata(1, FixedNow, null) { StateRevision = 1 };
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [identity.MetadataKey] = head,
            [identity.EventStreamKeyPrefix + "1"] = CreateValidEvent(identity, 1),
        });
        ActorTestContext context = CreateActor(stateManager: state,
            concurrencyOptions: new CommandConcurrencyOptions { MaxPersistenceConflictRetries = 1 });
        _ = context.Invoker.InvokeAsync(command, Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]), DomainResult.NoOp());
        var marked = head with { StateRevision = 2, SourceErasurePending = true };
        state.FaultOnCall("SaveState", 2, new IOException("revision CAS (SQLSTATE 40001)"), manager =>
            manager.InjectConcurrentWinnerAsync(new Dictionary<string, object>
            {
                [identity.MetadataKey] = marked,
                [TrustedEffectErasureProgress.StateName] = new TrustedEffectErasureProgress(1, 1, false, "nonce"),
            }));

        CommandProcessingResult result = await context.Actor.ProcessCommandAsync(command);

        result.Accepted.ShouldBeFalse();
        _ = await context.Invoker.Received(1).InvokeAsync(command, Arg.Any<object?>(), Arg.Any<CancellationToken>());
        state.CommittedState[identity.MetadataKey].ShouldBe(marked);
        state.CommittedState.ShouldNotContainKey(identity.EventStreamKeyPrefix + "2");
    }

    [Fact]
    public async Task ProcessCommandAsync_Non40001TriggerErrorFailsClosedImmediatelyWithoutRetry()
    {
        var state = new FaultInjectingActorStateManager();
        ActorTestContext context = CreateActor(
            concurrencyOptions: new CommandConcurrencyOptions { MaxPersistenceConflictRetries = 3 },
            stateManager: state);
        CommandEnvelope command = CreateTestEnvelope(correlationId: "corr-p0001") with { MessageId = "msg-p0001" };
        _ = context.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        state.FaultOnCall(
            "SaveState",
            2,
            new IOException("Dapr API failure", new Exception("ERROR: post-erasure insert prohibited (SQLSTATE P0001)")));

        CommandProcessingResult result = await context.Actor.ProcessCommandAsync(command);

        result.Accepted.ShouldBeFalse();
        _ = await context.Invoker.Received(1).InvokeAsync(command, Arg.Any<object?>(), Arg.Any<CancellationToken>());
        state.CreateCommittedView().ShouldNotContainKey($"{command.AggregateIdentity.EventStreamKeyPrefix}1");
        state.CreateCommittedView().ShouldNotContainKey(command.AggregateIdentity.MetadataKey);
    }

    [Fact]
    public async Task ProcessCommandAsync_LostAckWithMatchingSequenceAndStateRevisionRecoversOnce()
    {
        var state = new FaultInjectingActorStateManager();
        ActorTestContext context = CreateActor(
            concurrencyOptions: new CommandConcurrencyOptions { MaxPersistenceConflictRetries = 2 },
            stateManager: state);
        CommandEnvelope command = CreateTestEnvelope(correlationId: "corr-lost-ack") with { MessageId = "msg-lost-ack" };
        _ = context.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        // Save 2 commits durably, then throws SQLSTATE 40001 (simulated lost ack).
        state.FaultAfterCall(
            "SaveState",
            2,
            new IOException("lost ack", new Exception("ERROR: ambiguous (SQLSTATE 40001)")));

        CommandProcessingResult result = await context.Actor.ProcessCommandAsync(command);

        result.Accepted.ShouldBeTrue();
        _ = await context.Invoker.Received(1).InvokeAsync(command, Arg.Any<object?>(), Arg.Any<CancellationToken>());
        _ = await context.EventPublisher.Received(1).PublishEventsAsync(
            command.AggregateIdentity,
            Arg.Is<IReadOnlyList<EventEnvelope>>(events => events.Count == 1 && events[0].SequenceNumber == 1),
            command.CorrelationId,
            Arg.Any<CancellationToken>(),
            false);
        AggregateMetadata finalMetadata = state.CreateCommittedView()[command.AggregateIdentity.MetadataKey].ShouldBeOfType<AggregateMetadata>();
        finalMetadata.CurrentSequence.ShouldBe(1);
        finalMetadata.StateRevision.ShouldBe(1);
    }

    [Theory]
    [InlineData("state-revision-mismatch")]
    [InlineData("sequence-mismatch")]
    [InlineData("missing-metadata")]
    [InlineData("readback-exception")]
    public async Task InspectEventBatchSaveFailureAsync_FailsClosedOnMetadataAmbiguityOrReadbackFailure(string failureMode)
    {
        var state = new FaultInjectingActorStateManager();
        ActorTestContext context = CreateActor(
            concurrencyOptions: new CommandConcurrencyOptions { MaxPersistenceConflictRetries = 2 },
            stateManager: state);
        CommandEnvelope command = CreateTestEnvelope(correlationId: $"corr-{failureMode}") with { MessageId = $"msg-{failureMode}" };
        AggregateIdentity identity = command.AggregateIdentity;
        _ = context.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        state.FaultAfterCall("SaveState", 2, new IOException("lost ack"));
        switch (failureMode)
        {
            case "state-revision-mismatch":
                state.ActBeforeCall("ClearCache", 1, manager =>
                {
                    AggregateMetadata committed = manager.CommittedState[identity.MetadataKey].ShouldBeOfType<AggregateMetadata>();
                    return manager.InjectConcurrentWinnerAsync(new Dictionary<string, object>
                    {
                        [identity.MetadataKey] = committed with { StateRevision = committed.StateRevision + 5 },
                    });
                });
                break;

            case "sequence-mismatch":
                state.ActBeforeCall("ClearCache", 1, manager =>
                {
                    AggregateMetadata committed = manager.CommittedState[identity.MetadataKey].ShouldBeOfType<AggregateMetadata>();
                    return manager.InjectConcurrentWinnerAsync(new Dictionary<string, object>
                    {
                        [identity.MetadataKey] = committed with { CurrentSequence = committed.CurrentSequence + 5 },
                    });
                });
                break;

            case "missing-metadata":
                state.ActBeforeCall("ClearCache", 1, async manager =>
                {
                    await manager.RemoveStateAsync(identity.MetadataKey).ConfigureAwait(false);
                    await manager.SaveStateAsync().ConfigureAwait(false);
                });
                break;

            case "readback-exception":
                // TryGetState:metadata call 1 = Step 3 rehydrate, call 2 = EventPersister load, call 3 = InspectEventBatchSaveFailureAsync.
                state.FaultOnCall($"TryGetState:{identity.MetadataKey}", 3, new IOException("metadata readback unavailable"));
                break;
        }

        _ = await Should.ThrowAsync<ActorStateRemediationException>(
            () => context.Actor.ProcessCommandAsync(command));
        _ = await context.Invoker.Received(1).InvokeAsync(command, Arg.Any<object?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCommandAsync_AndReadMethods_RejectNegativeStateRevision()
    {
        var state = new FaultInjectingActorStateManager();
        CommandEnvelope command = CreateTestEnvelope(correlationId: "corr-neg-rev") with { MessageId = "msg-neg-rev" };
        AggregateIdentity identity = command.AggregateIdentity;
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [identity.MetadataKey] = new AggregateMetadata(1, FixedNow, null) { StateRevision = -1 },
            [$"{identity.EventStreamKeyPrefix}1"] = CreateValidEvent(identity, 1),
        });

        // EventStreamReader.RehydrateAsync direct negative StateRevision rejection
        var streamReader = new EventStreamReader(state, NullLogger<EventStreamReader>.Instance);
        _ = await Should.ThrowAsync<InvalidOperationException>(() => streamReader.RehydrateAsync(identity));

        ActorTestContext context = CreateActor(stateManager: state);
        CommandProcessingResult result = await context.Actor.ProcessCommandAsync(command);
        result.Accepted.ShouldBeFalse();
        _ = await context.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>());

        // All actor read methods reject negative StateRevision
        _ = await Should.ThrowAsync<InvalidOperationException>(() => context.Actor.GetEventsAsync(0));
        _ = await Should.ThrowAsync<InvalidOperationException>(() => context.Actor.ReadEventsRangeAsync(0, 1, 10));
        _ = await Should.ThrowAsync<InvalidOperationException>(() => context.Actor.GetStreamMetadataAsync());
        _ = await Should.ThrowAsync<InvalidOperationException>(() => context.Actor.GetRetainedFloorAsync());
        SourceProofInspection proofInspection = await context.Actor.InspectSourceProofAsync();
        proofInspection.Status.ShouldBe(SourceProofInspectionStatus.Invalid);
    }

    /// <summary>Both source-range APIs reject corrupt metadata before consuming the prefix.</summary>
    [Fact]
    public async Task ReadSourceRanges_RejectNegativeStateRevisionBeforeReadingEvents()
    {
        var state = new FaultInjectingActorStateManager();
        AggregateIdentity identity = CreateTestEnvelope().AggregateIdentity;
        EventEnvelope sourceEvent = CreateValidEvent(identity, 1);
        SourceProof proof = SourceProofCodec.Extend(
            SourceProofCodec.CreateSeed(identity, UniqueIdHelper.GenerateSortableUniqueStringId()), sourceEvent);
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [identity.MetadataKey] = new AggregateMetadata(1, FixedNow, null)
            {
                StateRevision = -1,
                SourceProof = proof,
            },
            [identity.EventStreamKeyPrefix + "1"] = sourceEvent,
        });
        ActorTestContext context = CreateActor(stateManager: state);

        SourceEventRange measured = await context.Actor.ReadMeasuredEventsBoundedRangeAsync(0, 1, 1, 4096);
        measured.ReasonCode.ShouldBe("source_conflict");
        measured.Events.ShouldBeEmpty();
        (await Should.ThrowAsync<InvalidOperationException>(
            () => context.Actor.ReadEventsBoundedRangeAsync(0, 1, 1, 4096))).Message.ShouldBe("source_conflict");
        state.Trace.ShouldNotContain("TryGetState:" + identity.EventStreamKeyPrefix + "1");
    }

    [Fact]
    public async Task EventStreamReader_DetectsStateRevisionAndSourceErasurePendingDriftDuringRehydration()
    {
        var identity = new AggregateIdentity("test-tenant", "test-domain", "agg-001");
        var initial = new AggregateMetadata(1, FixedNow, null) { StateRevision = 2 };
        EventEnvelope evt = CreateValidEvent(identity, 1);

        foreach (AggregateMetadata drifted in new[]
        {
            initial with { StateRevision = 3 },
            initial with { SourceErasurePending = true },
        })
        {
            IActorStateManager state = Substitute.For<IActorStateManager>();
            _ = state.TryGetStateAsync<AggregateMetadata>(identity.MetadataKey, Arg.Any<CancellationToken>())
                .Returns(
                    new ConditionalValue<AggregateMetadata>(true, initial),
                    new ConditionalValue<AggregateMetadata>(true, drifted));
            _ = state.TryGetStateAsync<EventEnvelope>($"{identity.EventStreamKeyPrefix}1", Arg.Any<CancellationToken>())
                .Returns(new ConditionalValue<EventEnvelope>(true, evt));
            var reader = new EventStreamReader(state, NullLogger<EventStreamReader>.Instance);

            InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(
                () => reader.RehydrateAsync(identity));
            ex.Message.ShouldContain("SourceHeadChanged");
        }
    }

    [Fact]
    public async Task BootstrapSourceProofAsync_AdvancesStateRevisionOnEmptyAndExistingAndRejectsNegative()
    {
        var identity = new AggregateIdentity("test-tenant", "test-domain", "agg-001");
        IIdempotencyDigestKeyProvider keys = Substitute.For<IIdempotencyDigestKeyProvider>();
        _ = keys.GetKeyRingAsync(Arg.Any<CancellationToken>()).Returns(_ => new ValueTask<IdempotencyDigestKeyRing>(
            new IdempotencyDigestKeyRing("v1", new Dictionary<string, byte[]> { ["v1"] = new byte[32] }, [])));
        var authority = new SourceProofBootstrapAuthority(keys, new FakeTimeProvider(FixedNow));
        using ServiceProvider services = new ServiceCollection().AddSingleton(authority).BuildServiceProvider();

        // 1. Empty stream: 0 -> 1
        var emptyState = new FaultInjectingActorStateManager();
        ActorTestContext emptyCtx = CreateActor(stateManager: emptyState, serviceProvider: services, actorId: identity.ActorId);
        SourceProofBootstrapRequest emptyReq = await authority.AuthorizeAsync(
            new SourceProofBootstrapRequest(
                identity.TenantId, identity.Domain, identity.AggregateId, 0,
                "operator-1", new string('a', 40), "verified-backup-1",
                "78e453a7af3daca5191731c2a6aff5e631db73d6d91993ca1686b6ebd70b8711",
                true, true, default, string.Empty, string.Empty),
            CancellationToken.None);
        SourceProofInspection emptyResult = await emptyCtx.Actor.BootstrapSourceProofAsync(emptyReq);
        emptyResult.Status.ShouldBe(SourceProofInspectionStatus.Available);
        emptyState.CommittedState[identity.MetadataKey].ShouldBeOfType<AggregateMetadata>().StateRevision.ShouldBe(1);

        // 2. Existing stream: rev 4 -> 5
        var existingState = new FaultInjectingActorStateManager();
        EventEnvelope ev1 = CreateValidEvent(identity, 1);
        await existingState.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [identity.MetadataKey] = new AggregateMetadata(1, FixedNow, null) { StateRevision = 4 },
            [$"{identity.EventStreamKeyPrefix}1"] = ev1,
        });
        ActorTestContext existingCtx = CreateActor(stateManager: existingState, serviceProvider: services, actorId: identity.ActorId);
        SourceProofBootstrapRequest existingReq = await authority.AuthorizeAsync(
            new SourceProofBootstrapRequest(
                identity.TenantId, identity.Domain, identity.AggregateId, 1,
                "operator-1", new string('a', 40), "verified-backup-1",
                "78e453a7af3daca5191731c2a6aff5e631db73d6d91993ca1686b6ebd70b8711",
                true, true, default, string.Empty, string.Empty),
            CancellationToken.None);
        SourceProofInspection existingResult = await existingCtx.Actor.BootstrapSourceProofAsync(existingReq);
        existingResult.Status.ShouldBe(SourceProofInspectionStatus.Available);
        existingState.CommittedState[identity.MetadataKey].ShouldBeOfType<AggregateMetadata>().StateRevision.ShouldBe(5);

        // 3. Negative StateRevision rejected
        var corruptState = new FaultInjectingActorStateManager();
        await corruptState.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [identity.MetadataKey] = new AggregateMetadata(0, FixedNow, null) { StateRevision = -1 },
        });
        ActorTestContext corruptCtx = CreateActor(stateManager: corruptState, serviceProvider: services, actorId: identity.ActorId);
        _ = await Should.ThrowAsync<InvalidOperationException>(() => corruptCtx.Actor.BootstrapSourceProofAsync(emptyReq));
    }

    [Fact]
    public async Task CaptureCompleteCommandSourceAsync_AdvancesRevisionSyncsIntraTurnReconcilesLostAckRetries40001AndClearsCacheOnCancel()
    {
        var clock = new FakeTimeProvider(FixedNow);
        CommandEnvelope command = CreateTestEnvelope(correlationId: "corr-ccs-1") with { MessageId = "msg-ccs-1" };
        AggregateIdentity identity = command.AggregateIdentity;
        ICompleteCommandSourceAuthority authority = Substitute.For<ICompleteCommandSourceAuthority>();
        _ = authority.Requires(identity).Returns(true);
        _ = authority.AuthorizeAsync(identity, Arg.Any<CancellationToken>())
            .Returns(new CompleteCommandSourceAuthorization(identity, "epoch-1", FixedNow.AddMinutes(5)));
        using ServiceProvider services = new ServiceCollection().AddSingleton(authority).BuildServiceProvider();

        // 1. Happy path: empty stream metadata-only save advances 0 -> 1, then event append advances 1 -> 2.
        var state = new FaultInjectingActorStateManager();
        ActorTestContext context = CreateActor(stateManager: state, serviceProvider: services, timeProvider: clock);
        long revisionDuringDomainCall = -1;
        _ = context.Invoker.InvokeCompleteSourceAsync(
                Arg.Any<CommandEnvelope>(), Arg.Any<object>(), Arg.Any<CompleteCommandSource>(),
                Arg.Any<string?>(), Arg.Any<TrustedEffectOrigin?>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                revisionDuringDomainCall = state.CommittedState[identity.MetadataKey]
                    .ShouldBeOfType<AggregateMetadata>().StateRevision;
                return DomainResult.Success([new TestEvent()]);
            });

        (await context.Actor.ProcessCommandAsync(command)).Accepted.ShouldBeTrue();
        revisionDuringDomainCall.ShouldBe(1);
        AggregateMetadata finalMetadata = state.CommittedState[identity.MetadataKey].ShouldBeOfType<AggregateMetadata>();
        finalMetadata.CurrentSequence.ShouldBe(1);
        finalMetadata.StateRevision.ShouldBe(2);

        // 2. Local catch ClearCache via OperationCanceledException on Save 2 leaves cache clean for a resumed turn.
        var cancelState = new FaultInjectingActorStateManager();
        ActorTestContext cancelCtx = CreateActor(stateManager: cancelState, serviceProvider: services, timeProvider: clock);
        _ = cancelCtx.Invoker.InvokeCompleteSourceAsync(
                Arg.Any<CommandEnvelope>(), Arg.Any<object>(), Arg.Any<CompleteCommandSource>(),
                Arg.Any<string?>(), Arg.Any<TrustedEffectOrigin?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));
        cancelState.FaultOnCall("SaveState", 2, new OperationCanceledException("canceled during metadata save"));

        _ = await Should.ThrowAsync<OperationCanceledException>(
            () => cancelCtx.Actor.ProcessCommandAsync(CreateTestEnvelope(correlationId: "corr-ccs-cancel") with { MessageId = "msg-ccs-cancel" }));
        cancelState.Trace.ShouldContain("ClearCache");
        cancelState.CreateCommittedView().ShouldNotContainKey(identity.MetadataKey);

        // Resumed turn on the same actor activation succeeds cleanly.
        (await cancelCtx.Actor.ProcessCommandAsync(CreateTestEnvelope(correlationId: "corr-ccs-resume") with { MessageId = "msg-ccs-resume" }))
            .Accepted.ShouldBeTrue();

        // 3. SQLSTATE 40001 conflict on CaptureCompleteCommandSourceAsync SaveState retries via RetryAfterPersistenceConflict.
        var retryState = new FaultInjectingActorStateManager();
        ActorTestContext retryCtx = CreateActor(
            concurrencyOptions: new CommandConcurrencyOptions { MaxPersistenceConflictRetries = 2 },
            stateManager: retryState,
            serviceProvider: services,
            timeProvider: clock);
        _ = retryCtx.Invoker.InvokeCompleteSourceAsync(
                Arg.Any<CommandEnvelope>(), Arg.Any<object>(), Arg.Any<CompleteCommandSource>(),
                Arg.Any<string?>(), Arg.Any<TrustedEffectOrigin?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));
        // Save 1 = Processing checkpoint, Save 2 = CaptureCompleteCommandSource metadata-only save throws SQLSTATE 40001.
        retryState.FaultOnCall(
            "SaveState",
            2,
            new IOException("conflict", new Exception("ERROR: metadata CAS mismatch (SQLSTATE 40001)")));

        CommandProcessingResult retriedResult = await retryCtx.Actor.ProcessCommandAsync(
            CreateTestEnvelope(correlationId: "corr-ccs-40001") with { MessageId = "msg-ccs-40001" });
        retriedResult.Accepted.ShouldBeTrue();
        AggregateMetadata retriedMetadata = retryState.CommittedState[identity.MetadataKey].ShouldBeOfType<AggregateMetadata>();
        retriedMetadata.CurrentSequence.ShouldBe(1);
        retriedMetadata.StateRevision.ShouldBe(2);

        // 4. Lost ack on CaptureCompleteCommandSourceAsync SaveState reconciles durable metadata and continues once.
        var lostAckState = new FaultInjectingActorStateManager();
        ActorTestContext lostAckCtx = CreateActor(stateManager: lostAckState, serviceProvider: services, timeProvider: clock);
        _ = lostAckCtx.Invoker.InvokeCompleteSourceAsync(
                Arg.Any<CommandEnvelope>(), Arg.Any<object>(), Arg.Any<CompleteCommandSource>(),
                Arg.Any<string?>(), Arg.Any<TrustedEffectOrigin?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));
        lostAckState.FaultAfterCall("SaveState", 2, new IOException("lost metadata save ack"));

        (await lostAckCtx.Actor.ProcessCommandAsync(
            CreateTestEnvelope(correlationId: "corr-ccs-lostack") with { MessageId = "msg-ccs-lostack" })).Accepted.ShouldBeTrue();
        lostAckState.CommittedState[identity.MetadataKey].ShouldBeOfType<AggregateMetadata>().StateRevision.ShouldBe(2);
    }

    /// <summary>Only a proven non-commit with a retryable database result may start another capture turn.</summary>
    [Theory]
    [InlineData("retry")]
    [InlineData("exhausted")]
    [InlineData("permanent")]
    [InlineData("unavailable")]
    [InlineData("clear-failed")]
    [InlineData("retry-clear-failed")]
    public async Task CaptureCompleteCommandSourceAsync_OnlyRetriesProvenConflicts(string scenario)
    {
        var state = new FaultInjectingActorStateManager();
        CommandEnvelope command = CreateTestEnvelope(correlationId: "corr-capture-fault");
        AggregateIdentity identity = command.AggregateIdentity;
        ICompleteCommandSourceAuthority authority = Substitute.For<ICompleteCommandSourceAuthority>();
        _ = authority.Requires(identity).Returns(true);
        _ = authority.AuthorizeAsync(identity, Arg.Any<CancellationToken>())
            .Returns(new CompleteCommandSourceAuthorization(identity, "epoch-1", FixedNow.AddMinutes(5)));
        using ServiceProvider services = new ServiceCollection().AddSingleton(authority).BuildServiceProvider();
        ActorTestContext context = CreateActor(stateManager: state, serviceProvider: services,
            timeProvider: new FakeTimeProvider(FixedNow),
            concurrencyOptions: new CommandConcurrencyOptions { MaxPersistenceConflictRetries = scenario == "exhausted" ? 0 : 1 });
        CompleteCommandSource? delivered = null;
        _ = context.Invoker.InvokeCompleteSourceAsync(command, Arg.Any<object>(), Arg.Any<CompleteCommandSource>(),
                Arg.Any<string?>(), Arg.Any<TrustedEffectOrigin?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                delivered = call.Arg<CompleteCommandSource>();
                return DomainResult.Success([new TestEvent()]);
            });
        SourceProof winnerProof = SourceProofCodec.CreateSeed(identity, UniqueIdHelper.GenerateSortableUniqueStringId());
        var winner = new AggregateMetadata(0, FixedNow, null) { SourceProof = winnerProof, StateRevision = 1 };
        state.FaultOnCall("SaveState", 2,
            new InvalidOperationException(scenario == "permanent"
                ? "invalid metadata (SQLSTATE P0001)"
                : "revision CAS (SQLSTATE 40001)"), async manager =>
            {
                if (scenario is "retry" or "exhausted" or "retry-clear-failed")
                {
                    await manager.InjectConcurrentWinnerAsync(new Dictionary<string, object> { [identity.MetadataKey] = winner });
                }

                if (scenario is "clear-failed" or "retry-clear-failed")
                {
                    int clears = manager.Trace.Count(operation => operation == "ClearCache");
                    manager.FaultOnCall("ClearCache", clears + (scenario == "clear-failed" ? 1 : 2),
                        new IOException("actor cache clear unavailable"));
                }

                if (scenario == "unavailable")
                {
                    string op = $"TryGetState:{identity.MetadataKey}";
                    manager.FaultOnCall(op, manager.Trace.Count(operation => operation == op) + 1,
                        new IOException("durable metadata readback unavailable"));
                }
            });

        if (scenario == "retry-clear-failed")
        {
            ActorStateRemediationException failure = await Should.ThrowAsync<ActorStateRemediationException>(
                () => context.Actor.ProcessCommandAsync(command));
            failure.RemediationOperation.ShouldBe("ClearCacheBeforeRetry");
            failure.FailedBatchDiscarded.ShouldBeTrue();
        }
        else
        {
            CommandProcessingResult result = await context.Actor.ProcessCommandAsync(command);
            result.Accepted.ShouldBe(scenario == "retry");
            (result.FailureReason == "ConcurrencyConflict").ShouldBe(scenario == "exhausted");
        }

        if (scenario == "retry")
        {
            delivered.ShouldNotBeNull().Proof.ShouldBe(SourceProofCodec.ToNative(winnerProof));
            AggregateMetadata durable = state.CommittedState[identity.MetadataKey].ShouldBeOfType<AggregateMetadata>();
            durable.StateRevision.ShouldBe(2);
            durable.CurrentSequence.ShouldBe(1);
        }
        else
        {
            delivered.ShouldBeNull();
            state.CommittedState.ShouldNotContainKey(identity.EventStreamKeyPrefix + "1");
            if (scenario is "exhausted" or "retry-clear-failed")
            {
                state.CommittedState[identity.MetadataKey].ShouldBe(winner);
                _ = await context.DeadLetterPublisher.DidNotReceiveWithAnyArgs().PublishDeadLetterAsync(default!, default!, default);
            }
            else
            {
                state.CommittedState.ShouldNotContainKey(identity.MetadataKey);
                _ = await context.DeadLetterPublisher.ReceivedWithAnyArgs(1).PublishDeadLetterAsync(default!, default!, default);
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CompareCompleteCommandSourceAsync_RejectsStateRevisionOnlyDriftOnNoOpAndEventfulPaths(bool isNoOp)
    {
        var clock = new FakeTimeProvider(FixedNow);
        CommandEnvelope command = CreateTestEnvelope(correlationId: isNoOp ? "corr-revdrift-noop" : "corr-revdrift-ev")
            with { MessageId = isNoOp ? "msg-revdrift-noop" : "msg-revdrift-ev" };
        AggregateIdentity identity = command.AggregateIdentity;
        ICompleteCommandSourceAuthority authority = Substitute.For<ICompleteCommandSourceAuthority>();
        _ = authority.Requires(identity).Returns(true);
        _ = authority.AuthorizeAsync(identity, Arg.Any<CancellationToken>())
            .Returns(new CompleteCommandSourceAuthorization(identity, "epoch-1", FixedNow.AddMinutes(5)));
        using ServiceProvider services = new ServiceCollection().AddSingleton(authority).BuildServiceProvider();

        var state = new FaultInjectingActorStateManager();
        ActorTestContext context = CreateActor(stateManager: state, serviceProvider: services, timeProvider: clock);
        _ = context.Invoker.InvokeCompleteSourceAsync(
                Arg.Any<CommandEnvelope>(), Arg.Any<object>(), Arg.Any<CompleteCommandSource>(),
                Arg.Any<string?>(), Arg.Any<TrustedEffectOrigin?>(), Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                // Advance ONLY StateRevision (keeping CurrentSequence and SourceProof identical).
                AggregateMetadata current = state.CommittedState[identity.MetadataKey].ShouldBeOfType<AggregateMetadata>();
                await state.InjectConcurrentWinnerAsync(new Dictionary<string, object>
                {
                    [identity.MetadataKey] = current with { StateRevision = current.StateRevision + 1 },
                });
                return isNoOp ? DomainResult.NoOp() : DomainResult.Success([new TestEvent()]);
            });

        if (isNoOp)
        {
            InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(
                () => context.Actor.ProcessCommandAsync(command));
            ex.Message.ShouldBe("CompleteCommandSourceChanged");
        }
        else
        {
            CommandProcessingResult result = await context.Actor.ProcessCommandAsync(command);
            result.Accepted.ShouldBeFalse();
        }

        state.CreateCommittedView().Keys
            .Count(k => k.StartsWith(identity.EventStreamKeyPrefix, StringComparison.Ordinal))
            .ShouldBe(0);
    }

    [Fact]
    public async Task CreateManualSnapshotAsync_AdvancesStateRevisionRejectsInvalidStatesAndVerifiesReadbackRevision()
    {
        var identity = new AggregateIdentity("tenant-a", "orders", "order-1");
        EventEnvelope ev1 = CreateValidEvent(identity, 1, aggregateType: "OrderAggregate");
        IAggregateStateReconstructor reconstructor = Substitute.For<IAggregateStateReconstructor>();
        _ = reconstructor.ReconstructAsync(
                identity, "OrderAggregate", Arg.Any<IReadOnlyList<EventEnvelope>>(), 1, false, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(AggregateReconstructionResult.Succeeded("""{"count":1}""", 1));
        var qualificationRegistry = new FoldedSnapshotQualificationRegistry([
            new FoldedSnapshotQualification(identity.Domain, "OrderAggregate", typeof(System.Text.Json.JsonElement),
                "test-profile", "test-parity", SnapshotTestLimits.ForState()),
        ]);
        using ServiceProvider services = new ServiceCollection()
            .AddSingleton(reconstructor)
            .AddSingleton(qualificationRegistry)
            .BuildServiceProvider();

        // 1. Happy path advances StateRevision 3 -> 4 in the same SaveStateAsync batch.
        var state = new FaultInjectingActorStateManager();
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [identity.MetadataKey] = new AggregateMetadata(1, FixedNow, null) { StateRevision = 3 },
            [$"{identity.EventStreamKeyPrefix}1"] = ev1,
        });
        ActorTestContext ctx = CreateActor(
            stateManager: state,
            snapshotManager: new SnapshotManager(Options.Create(new SnapshotOptions()), NullLogger<SnapshotManager>.Instance, new NoOpEventPayloadProtectionService()),
            serviceProvider: services,
            actorId: identity.ActorId);

        ManualSnapshotResult created = await ctx.Actor.CreateManualSnapshotAsync("corr-snap-ok");
        created.Outcome.ShouldBe(ManualSnapshotOutcome.Created);
        state.CommittedState[identity.MetadataKey].ShouldBeOfType<AggregateMetadata>().StateRevision.ShouldBe(4);
        state.Trace.Count(op => op == "SaveState").ShouldBe(1);

        // 2. SourceErasurePending == true is rejected with no save.
        var erasingState = new FaultInjectingActorStateManager();
        await erasingState.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [identity.MetadataKey] = new AggregateMetadata(1, FixedNow, null) { StateRevision = 4, SourceErasurePending = true },
            [$"{identity.EventStreamKeyPrefix}1"] = ev1,
        });
        ActorTestContext erasingCtx = CreateActor(
            stateManager: erasingState,
            snapshotManager: new SnapshotManager(Options.Create(new SnapshotOptions()), NullLogger<SnapshotManager>.Instance, new NoOpEventPayloadProtectionService()),
            serviceProvider: services,
            actorId: identity.ActorId);

        ManualSnapshotResult erasingResult = await erasingCtx.Actor.CreateManualSnapshotAsync("corr-snap-erasing");
        erasingResult.Outcome.ShouldBe(ManualSnapshotOutcome.InfrastructureFailure);
        erasingResult.ReasonCode.ShouldBe("SnapshotStreamUnavailable");
        erasingState.Trace.ShouldNotContain("SaveState");

        // 3. Negative StateRevision and long.MaxValue StateRevision are rejected BEFORE SourceErasurePending and with no save.
        foreach (long badRevision in new[] { -2L, long.MaxValue })
        {
            var badState = new FaultInjectingActorStateManager();
            await badState.SeedCommittedStateAsync(new Dictionary<string, object>
            {
                [identity.MetadataKey] = new AggregateMetadata(1, FixedNow, null) { StateRevision = badRevision, SourceErasurePending = true },
                [$"{identity.EventStreamKeyPrefix}1"] = ev1,
            });
            ActorTestContext badCtx = CreateActor(
                stateManager: badState,
                snapshotManager: new SnapshotManager(Options.Create(new SnapshotOptions()), NullLogger<SnapshotManager>.Instance, new NoOpEventPayloadProtectionService()),
                serviceProvider: services,
                actorId: identity.ActorId);

            ManualSnapshotResult badResult = await badCtx.Actor.CreateManualSnapshotAsync("corr-snap-bad");
            badResult.Outcome.ShouldBe(ManualSnapshotOutcome.InfrastructureFailure);
            badResult.ReasonCode.ShouldBe("SnapshotStreamUnavailable");
            badResult.SequenceNumber.ShouldBe(0);
            badState.Trace.ShouldNotContain("SaveState");
        }

        // 4. Post-save readback StateRevision mismatch fails closed with SnapshotReadbackMismatch.
        var readbackMismatchState = new FaultInjectingActorStateManager();
        await readbackMismatchState.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [identity.MetadataKey] = new AggregateMetadata(1, FixedNow, null) { StateRevision = 3 },
            [$"{identity.EventStreamKeyPrefix}1"] = ev1,
        });
        // ClearCache call 1 = initial durable inspection, call 2 = post-save readback clear.
        readbackMismatchState.ActBeforeCall("ClearCache", 2, manager =>
            manager.InjectConcurrentWinnerAsync(new Dictionary<string, object>
            {
                [identity.MetadataKey] = new AggregateMetadata(1, FixedNow, null) { StateRevision = 3 },
            }));
        ActorTestContext readbackCtx = CreateActor(
            stateManager: readbackMismatchState,
            snapshotManager: new SnapshotManager(Options.Create(new SnapshotOptions()), NullLogger<SnapshotManager>.Instance, new NoOpEventPayloadProtectionService()),
            serviceProvider: services,
            actorId: identity.ActorId);

        ManualSnapshotResult readbackMismatch = await readbackCtx.Actor.CreateManualSnapshotAsync("corr-snap-rb");
        readbackMismatch.Outcome.ShouldBe(ManualSnapshotOutcome.InfrastructureFailure);
        readbackMismatch.ReasonCode.ShouldBe("SnapshotReadbackMismatch");

        // 5. Lost-ack reconciliation rejects mismatched StateRevision instead of reporting Created.
        var lostAckMismatchState = new FaultInjectingActorStateManager();
        await lostAckMismatchState.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [identity.MetadataKey] = new AggregateMetadata(1, FixedNow, null) { StateRevision = 3 },
            [$"{identity.EventStreamKeyPrefix}1"] = ev1,
        });
        lostAckMismatchState.FaultAfterCall("SaveState", 1, new IOException("lost snapshot save ack"));
        lostAckMismatchState.ActBeforeCall("ClearCache", 2, manager =>
            manager.InjectConcurrentWinnerAsync(new Dictionary<string, object>
            {
                [identity.MetadataKey] = new AggregateMetadata(1, FixedNow, null) { StateRevision = 99 },
            }));
        ActorTestContext lostAckCtx = CreateActor(
            stateManager: lostAckMismatchState,
            snapshotManager: new SnapshotManager(Options.Create(new SnapshotOptions()), NullLogger<SnapshotManager>.Instance, new NoOpEventPayloadProtectionService()),
            serviceProvider: services,
            actorId: identity.ActorId);

        ManualSnapshotResult lostAckMismatch = await lostAckCtx.Actor.CreateManualSnapshotAsync("corr-snap-la");
        lostAckMismatch.Outcome.ShouldBe(ManualSnapshotOutcome.InfrastructureFailure);
        lostAckMismatch.ReasonCode.ShouldBe("InfrastructureFailure");
    }

    [Fact]
    public async Task EraseTrustedEffectEvidenceAsync_PersistsProgressFirstAdvancesRevisionAcrossBatchesAndResetsCacheSafety()
    {
        var effectId = new EffectIdentity("test-tenant", "test-domain", "source-1", 1, EffectKindCatalog.DateResume, "test-domain", "agg-001", 0);
        var target = new AggregateIdentity("test-tenant", "test-domain", "agg-001");
        var seed = new Dictionary<string, object>
        {
            [target.MetadataKey] = new AggregateMetadata(70, FixedNow, null) { StateRevision = 10 },
        };
        for (int seq = 1; seq <= 70; seq++)
        {
            seed[target.EventStreamKeyPrefix + seq] = CreateValidEvent(target, seq, aggregateType: "work-item");
        }

        var state = new FaultInjectingActorStateManager();
        await state.SeedCommittedStateAsync(seed);

        using var keys = new StaticIdempotencyDigestKeyProvider(
            "test-v1", new Dictionary<string, byte[]> { ["test-v1"] = Enumerable.Repeat((byte)7, 32).ToArray() }, []);
        ITrustedEffectErasureAuthority authority = new TrustedEffectErasureCapability(keys, new FakeTimeProvider(FixedNow));
        ActorTestContext actor = CreateActor(stateManager: state, trustedEffectErasureAuthority: authority, actorId: target.ActorId);

        // Save 1 = effect_erasure_progress (even with 0 sourceErasureRoutes), Save 2 = mark pending (rev 11),
        // Save 3 = delete 1..64 (rev 12), Save 4 = delete 65..70 (fault!).
        state.FaultOnCall("SaveState", 4, new IOException("interrupted erasure batch 2"));

        TrustedEffectAggregateErasure firstRequest = await SignedErasureAsync(authority, effectId);

        _ = await Should.ThrowAsync<IOException>(() => actor.Actor.EraseTrustedEffectEvidenceAsync(firstRequest));

        // Verify Save 1 persisted effect_erasure_progress BEFORE Save 2 marked SourceErasurePending = true.
        state.CommittedSnapshots[0].ShouldContainKey(TrustedEffectErasureProgress.StateName);
        state.CommittedSnapshots[0][target.MetadataKey].ShouldBeOfType<AggregateMetadata>().SourceErasurePending.ShouldBeFalse();
        state.CommittedSnapshots[0][target.MetadataKey].ShouldBeOfType<AggregateMetadata>().StateRevision.ShouldBe(10);

        state.CommittedSnapshots[1][target.MetadataKey].ShouldBeOfType<AggregateMetadata>().SourceErasurePending.ShouldBeTrue();
        state.CommittedSnapshots[1][target.MetadataKey].ShouldBeOfType<AggregateMetadata>().StateRevision.ShouldBe(11);

        state.CommittedSnapshots[2][target.MetadataKey].ShouldBeOfType<AggregateMetadata>().StateRevision.ShouldBe(12);

        // Same-activation cache invalidation: reading events after seq 64 succeeds cleanly (events 65..70 remain),
        // and InspectSourceProofAsync is NOT poisoned with delivery_state_unavailable because ClearCache succeeded.
        EventEnvelope[] remainingEvents = await actor.Actor.GetEventsAsync(64);
        remainingEvents.Length.ShouldBe(6);
        SourceProofInspection midInspection = await actor.Actor.InspectSourceProofAsync();
        midInspection.Status.ShouldBe(SourceProofInspectionStatus.Invalid);
        midInspection.Erased.ShouldBeTrue();

        // Resume with fresh nonce: savedProgress.HasValue == true & 0 routes skips Save 1 ->
        // Save 2 advances 12 -> 13 (still pending), Save 3 deletes 65..70 and advances 13 -> 14, Save 4 removes :metadata and completes.
        TrustedEffectAggregateErasure resumeRequest = await SignedErasureAsync(authority, effectId);
        await actor.Actor.EraseTrustedEffectEvidenceAsync(resumeRequest);

        state.CommittedSnapshots[3][target.MetadataKey].ShouldBeOfType<AggregateMetadata>().StateRevision.ShouldBe(13);
        state.CommittedSnapshots[4][target.MetadataKey].ShouldBeOfType<AggregateMetadata>().StateRevision.ShouldBe(14);
        state.CommittedState.ShouldNotContainKey(target.MetadataKey);
        state.CommittedState.ShouldNotContainKey(target.EventStreamKeyPrefix + "70");
        TrustedEffectErasureProgress finalProgress = state.CommittedState[TrustedEffectErasureProgress.StateName]
            .ShouldBeOfType<TrustedEffectErasureProgress>();
        finalProgress.Completed.ShouldBeTrue();

        // InspectSourceProofAsync succeeds cleanly on the same activation after resume completion.
        SourceProofInspection postInspection = await actor.Actor.InspectSourceProofAsync();
        postInspection.Status.ShouldBe(SourceProofInspectionStatus.Unsupported);
        postInspection.Erased.ShouldBeTrue();
    }

    [Fact]
    public async Task SaveErasureStateAsync_KeepsStateCacheUnsafeWhenClearCacheFaultsDuringRollback()
    {
        var effectId = new EffectIdentity("test-tenant", "test-domain", "source-1", 1, EffectKindCatalog.DateResume, "test-domain", "agg-001", 0);
        var target = new AggregateIdentity("test-tenant", "test-domain", "agg-001");
        var state = new FaultInjectingActorStateManager();
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [target.MetadataKey] = new AggregateMetadata(1, FixedNow, null) { StateRevision = 2 },
            [$"{target.EventStreamKeyPrefix}1"] = CreateValidEvent(target, 1),
        });

        using var keys = new StaticIdempotencyDigestKeyProvider(
            "test-v1", new Dictionary<string, byte[]> { ["test-v1"] = Enumerable.Repeat((byte)7, 32).ToArray() }, []);
        ITrustedEffectErasureAuthority authority = new TrustedEffectErasureCapability(keys, new FakeTimeProvider(FixedNow));
        ActorTestContext actor = CreateActor(stateManager: state, trustedEffectErasureAuthority: authority, actorId: target.ActorId);

        // Save 1 fails AND catch-block ClearCache (call #2: call #1 is top of EraseTrustedEffectEvidenceAsync) fails.
        state.FaultOnCall("SaveState", 1, new IOException("save failed"));
        state.FaultOnCall("ClearCache", 2, new IOException("clear cache failed"));

        _ = await Should.ThrowAsync<IOException>(() => actor.Actor.EraseTrustedEffectEvidenceAsync(
            SignedErasureAsync(authority, effectId).GetAwaiter().GetResult()));

        // Because ClearCache failed in catch, _stateCacheUnsafe remains true and InspectSourceProofAsync fails closed.
        InvalidOperationException poisoned = await Should.ThrowAsync<InvalidOperationException>(
            () => actor.Actor.InspectSourceProofAsync());
        poisoned.Message.ShouldBe("delivery_state_unavailable");
    }

    [Fact]
    public async Task EraseTrustedEffectEvidenceAsync_RejectsNegativeStateRevision()
    {
        var effectId = new EffectIdentity("test-tenant", "test-domain", "source-1", 1, EffectKindCatalog.DateResume, "test-domain", "agg-001", 0);
        var target = new AggregateIdentity("test-tenant", "test-domain", "agg-001");
        var state = new FaultInjectingActorStateManager();
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [target.MetadataKey] = new AggregateMetadata(1, FixedNow, null) { StateRevision = -1 },
        });
        using var keys = new StaticIdempotencyDigestKeyProvider(
            "test-v1", new Dictionary<string, byte[]> { ["test-v1"] = Enumerable.Repeat((byte)7, 32).ToArray() }, []);
        ITrustedEffectErasureAuthority authority = new TrustedEffectErasureCapability(keys, new FakeTimeProvider(FixedNow));
        ActorTestContext actor = CreateActor(stateManager: state, trustedEffectErasureAuthority: authority, actorId: target.ActorId);

        TrustedEffectAggregateErasure request = await SignedErasureAsync(authority, effectId);

        _ = await Should.ThrowAsync<InvalidOperationException>(() => actor.Actor.EraseTrustedEffectEvidenceAsync(request));
        state.Trace.ShouldNotContain("SaveState");
    }

    private static EventEnvelope CreateValidEvent(AggregateIdentity identity, long sequence, string aggregateType = "test-aggregate")
        => new(
            UniqueIdHelper.GenerateSortableUniqueStringId(),
            identity.AggregateId,
            aggregateType,
            identity.TenantId,
            identity.Domain,
            sequence,
            sequence,
            FixedNow,
            "corr-1",
            "corr-1",
            "user-1",
            "v1",
            "TestEvent",
            1,
            "json",
            "{}"u8.ToArray(),
            null);

    private static async Task<TrustedEffectAggregateErasure> SignedErasureAsync(
        ITrustedEffectErasureAuthority authority,
        EffectIdentity identity)
    {
        TrustedEffectAggregateErasure unsigned = TrustedEffectErasureInventory.Build(
                identity.Tenant, [identity], FixedNow.AddDays(-401), FixedNow)
            .Single(request => request.Aggregate == identity.TargetAggregate);
        return unsigned with { Capability = await authority.IssueAsync(unsigned) };
    }
}
