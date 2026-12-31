using System.Net;
using System.Text;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Contracts.Snapshots;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;
using Hexalith.EventStore.Testing.Builders;
using Hexalith.EventStore.Testing.Fakes;
using Hexalith.EventStore.Testing.Integration.Benchmarking;

using Microsoft.Extensions.DependencyInjection;

using Shouldly;

using EventEnvelope = Hexalith.EventStore.Server.Events.EventEnvelope;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Actors;

/// <summary>
/// Story 4.16 Path C1 disposable Docker PostgreSQL + Dapr <c>state.postgresql</c> v1 candidate-feasibility suite.
/// Exercises AC1–AC4, AC6–AC7, and AC10 barrier-removal falsification via fresh owning-actor readback against a
/// real <c>daprd</c> sidecar and the test-only reference AD-5 PL/pgSQL trigger. The Story 4.16 verification
/// record tracks candidate conformance gaps that a passing suite does not resolve.
/// </summary>
[Collection("PathC1PostgresqlLive")]
[Trait("Category", "LiveSidecar")]
[Trait("Category", "PathC1Postgresql")]
public sealed class AppendWriteOncePathC1PostgresqlLiveSidecarTests
{
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(30);
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private readonly PathC1PostgresqlLiveFixture _fixture;
    private readonly ITestOutputHelper _output;

    /// <summary>Initializes the Path C1 PostgreSQL candidate-feasibility test class.</summary>
    /// <param name="fixture">The shared disposable PostgreSQL + Dapr fixture.</param>
    /// <param name="output">The xUnit test output sink.</param>
    public AppendWriteOncePathC1PostgresqlLiveSidecarTests(
        PathC1PostgresqlLiveFixture fixture,
        ITestOutputHelper output)
    {
        _fixture = fixture;
        _output = output;
        _fixture.ResetTestState();
        _fixture.SetupCounterDomain();
    }

    /// <summary>
    /// AC1: Lawful appends, zero-event no-ops, metadata-only bootstrap saves, manual &amp; automatic snapshots,
    /// and actor host/sidecar restart preserve existing behavior and advance <see cref="AggregateMetadata.StateRevision"/>
    /// by +1 on every protected save.
    /// </summary>
    [Fact]
    public async Task AC1_LawfulOperations_AdvanceStateRevisionMonotonicallyAndSurviveRestart()
    {
        _output.WriteLine($"Observed daprd version: {_fixture.ObservedDaprdVersion}");

        // 1. Lawful appends + zero-event no-op + manual snapshot + restart
        AggregateIdentity identity = NewCounterIdentity("ac1-main");
        IAggregateActor actor = _fixture.CreateAggregateActorProxy(identity);

        CommandProcessingResult append1 = await actor.ProcessCommandAsync(BuildCommand(identity, "IncrementCounter"));
        append1.Accepted.ShouldBeTrue();
        AggregateMetadata meta1 = (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull();
        meta1.CurrentSequence.ShouldBe(1);
        meta1.StateRevision.ShouldBe(1);

        CommandProcessingResult append2 = await actor.ProcessCommandAsync(BuildCommand(identity, "IncrementCounterTwo"));
        append2.Accepted.ShouldBeTrue();
        AggregateMetadata meta2 = (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull();
        meta2.CurrentSequence.ShouldBe(3);
        meta2.StateRevision.ShouldBe(2);

        // Zero-event / no-op preserves revision and sequence
        CommandProcessingResult noop = await actor.ProcessCommandAsync(BuildCommand(identity, "NoOpCounter"));
        noop.Accepted.ShouldBeTrue();
        AggregateMetadata metaAfterNoop = (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull();
        metaAfterNoop.CurrentSequence.ShouldBe(3);
        metaAfterNoop.StateRevision.ShouldBe(2);

        // Manual snapshot advances StateRevision by +1 in the same SaveStateAsync batch
        ManualSnapshotResult manualSnap = await _fixture.InvokeManualSnapshotAsync(identity, UniqueIdHelper.GenerateSortableUniqueStringId());
        manualSnap.Outcome.ShouldBe(ManualSnapshotOutcome.Created);
        AggregateMetadata metaAfterSnap = (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull();
        metaAfterSnap.CurrentSequence.ShouldBe(3);
        metaAfterSnap.StateRevision.ShouldBe(3);

        // 2. Metadata-only BootstrapSourceProofAsync on empty stream (0 -> 1), then append (1 -> 2)
        AggregateIdentity bootstrapIdentity = NewCounterIdentity("ac1-boot");
        IAggregateActor bootstrapActor = _fixture.CreateAggregateActorProxy(bootstrapIdentity);
        SourceProofBootstrapRequest bootReq = await _fixture.CreateSignedBootstrapAsync(bootstrapIdentity, expectedHead: 0);
        SourceProofInspection bootResult = await bootstrapActor.BootstrapSourceProofAsync(bootReq);
        bootResult.Status.ShouldBe(SourceProofInspectionStatus.Available);
        AggregateMetadata bootMeta = (await _fixture.TryReadActorMetadataAsync(bootstrapIdentity)).ShouldNotBeNull();
        bootMeta.CurrentSequence.ShouldBe(0);
        bootMeta.StateRevision.ShouldBe(1);

        CommandProcessingResult postBootAppend = await bootstrapActor.ProcessCommandAsync(BuildCommand(bootstrapIdentity, "IncrementCounter"));
        postBootAppend.Accepted.ShouldBeTrue();
        AggregateMetadata postBootMeta = (await _fixture.TryReadActorMetadataAsync(bootstrapIdentity)).ShouldNotBeNull();
        postBootMeta.CurrentSequence.ShouldBe(1);
        postBootMeta.StateRevision.ShouldBe(2);

        // 3. Automatic snapshot alongside event append (interval = 10: 10 events then 11th sees rehydrated CurrentSequence == 10 >= 10)
        AggregateIdentity autoSnapIdentity = NewCounterIdentity("ac1-autosnap");
        int autoSnapCall = 0;
        _fixture.DomainServiceInvoker.SetupAggregateHandler(
            autoSnapIdentity,
            (_, _) =>
            {
                int call = Interlocked.Increment(ref autoSnapCall);
                if (call == 1)
                {
                    return Task.FromResult(DomainResult.Success(
                        Enumerable.Range(0, 10)
                            .Select(_ => (IEventPayload)new Hexalith.EventStore.Sample.Counter.Events.CounterIncremented())
                            .ToArray()));
                }

                return Task.FromResult(DomainResult.Success(
                    [new Hexalith.EventStore.Sample.Counter.Events.CounterIncremented()])
                    with { PostCommandStateJson = """{"count":11}""" });
            });
        IAggregateActor autoSnapActor = _fixture.CreateAggregateActorProxy(autoSnapIdentity);
        (await autoSnapActor.ProcessCommandAsync(BuildCommand(autoSnapIdentity, "IncrementCounter"))).Accepted.ShouldBeTrue();
        (await autoSnapActor.ProcessCommandAsync(BuildCommand(autoSnapIdentity, "IncrementCounter"))).Accepted.ShouldBeTrue();
        AggregateMetadata autoSnapMeta = (await _fixture.TryReadActorMetadataAsync(autoSnapIdentity)).ShouldNotBeNull();
        autoSnapMeta.CurrentSequence.ShouldBe(11);
        autoSnapMeta.StateRevision.ShouldBe(2);
        (HttpStatusCode snapStatus, _, _) = await _fixture.GetRawActorStateAsync(autoSnapIdentity, autoSnapIdentity.SnapshotKey);
        snapStatus.ShouldBe(HttpStatusCode.OK);

        // 4. Publication failure persists events monotonically (seq=1, rev=1) and recovers via drain once pub/sub returns
        AggregateIdentity pubFailIdentity = NewCounterIdentity("ac1-pubfail");
        int publishedBeforeFailure = _fixture.EventPublisher.TotalEventsPublished;
        _fixture.EventPublisher.SetupFailure("ac1-transient-pubsub-outage");
        try
        {
            IAggregateActor pubFailActor = _fixture.CreateAggregateActorProxy(pubFailIdentity);
            CommandProcessingResult pubFailResult = await pubFailActor.ProcessCommandAsync(BuildCommand(pubFailIdentity, "IncrementCounter"));
            pubFailResult.Accepted.ShouldBeTrue();
            _fixture.EventPublisher.TotalEventsPublished.ShouldBe(publishedBeforeFailure);

            AggregateMetadata pubFailMeta = (await _fixture.TryReadActorMetadataAsync(pubFailIdentity)).ShouldNotBeNull();
            pubFailMeta.CurrentSequence.ShouldBe(1);
            pubFailMeta.StateRevision.ShouldBe(1);
        }
        finally
        {
            _fixture.EventPublisher.ClearFailure();
        }

        DateTimeOffset drainDeadline = DateTimeOffset.UtcNow.AddSeconds(20);
        while (_fixture.EventPublisher.TotalEventsPublished < publishedBeforeFailure + 1
            && DateTimeOffset.UtcNow < drainDeadline)
        {
            await Task.Delay(200);
        }

        _fixture.EventPublisher.TotalEventsPublished.ShouldBeGreaterThanOrEqualTo(publishedBeforeFailure + 1);
        AggregateMetadata drainedMeta = (await _fixture.TryReadActorMetadataAsync(pubFailIdentity)).ShouldNotBeNull();
        drainedMeta.CurrentSequence.ShouldBe(1);
        drainedMeta.StateRevision.ShouldBe(1);

        // 5. Restart host + sidecar and confirm fresh owning-actor readback & monotonic continuation
        await _fixture.RestartHostAndSidecarAsync();
        IAggregateActor freshActor = _fixture.CreateAggregateActorProxy(identity);
        EventEnvelope[] beforeRestartEvents = await freshActor.GetEventsAsync(0);
        beforeRestartEvents.Length.ShouldBe(3);

        EventEnvelope[] drainedRestartEvents = await _fixture.CreateAggregateActorProxy(pubFailIdentity).GetEventsAsync(0);
        drainedRestartEvents.Length.ShouldBe(1);

        CommandProcessingResult afterRestart = await freshActor.ProcessCommandAsync(BuildCommand(identity, "IncrementCounter"));
        afterRestart.Accepted.ShouldBeTrue();
        EventEnvelope[] afterRestartEvents = await freshActor.GetEventsAsync(0);
        afterRestartEvents.Length.ShouldBe(4);
        AggregateMetadata metaAfterRestart = (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull();
        metaAfterRestart.CurrentSequence.ShouldBe(4);
        metaAfterRestart.StateRevision.ShouldBe(4);
        _fixture.WireFaultProxy.TotalFaultsInjected.ShouldBe(0);
    }

    /// <summary>
    /// AC2: Raw Dapr replacement of committed event 1 with omitted, stale, or current ETag — plus generic
    /// <c>/v1.0/state/statestore</c> and <c>/transaction</c> composite-key alias probes — is rejected at the
    /// storage boundary, and fresh post-restart owning-actor readback retains original identity and bytes.
    /// </summary>
    [Fact]
    public async Task AC2_ExistingEvent_RawReplacementWithOmittedStaleAndCurrentETagIsRejected()
    {
        AggregateIdentity identity = NewCounterIdentity("ac2-writeonce");
        IAggregateActor actor = _fixture.CreateAggregateActorProxy(identity);

        (await actor.ProcessCommandAsync(BuildCommand(identity, "IncrementCounter"))).Accepted.ShouldBeTrue();

        EventEnvelope[] originalEvents = await actor.GetEventsAsync(0);
        EventEnvelope original = originalEvents.ShouldHaveSingleItem();
        string eventKey = $"{identity.EventStreamKeyPrefix}1";

        (HttpStatusCode getStatus, _, string? headerETag) = await _fixture.GetRawActorStateAsync(identity, eventKey);
        getStatus.ShouldBe(HttpStatusCode.OK);
        string currentETag = !string.IsNullOrWhiteSpace(headerETag)
            ? headerETag
            : await _fixture.QueryDiagnosticETagAsync(identity, eventKey);
        currentETag.ShouldNotBeNullOrWhiteSpace();

        EventEnvelope forged = CreateRawEvent(identity, sequence: 1, tag: "ac2-forged");

        // (a) Omitted ETag
        (HttpStatusCode omittedStatus, string omittedBody) = await _fixture.ExecuteRawActorStateTransactionAsync(
            identity,
            SerializeUpsert(eventKey, forged, etag: null));
        omittedStatus.ShouldNotBe(HttpStatusCode.NoContent);
        omittedStatus.ShouldNotBe(HttpStatusCode.OK);
        omittedBody.ShouldContain("40001");

        // (b) Stale ETag (syntactically valid xid different from current xmin)
        string staleETag = string.Equals(currentETag, "1", StringComparison.Ordinal) ? "2" : "1";
        (HttpStatusCode staleStatus, _) = await _fixture.ExecuteRawActorStateTransactionAsync(
            identity,
            SerializeUpsert(eventKey, forged, etag: staleETag));
        staleStatus.ShouldNotBe(HttpStatusCode.NoContent);
        staleStatus.ShouldNotBe(HttpStatusCode.OK);

        // (c) Current ETag (proves trigger stops even a caller that fetched the live ETag)
        (HttpStatusCode currentStatus, string currentBody) = await _fixture.ExecuteRawActorStateTransactionAsync(
            identity,
            SerializeUpsert(eventKey, forged, etag: currentETag));
        currentStatus.ShouldNotBe(HttpStatusCode.NoContent);
        currentStatus.ShouldNotBe(HttpStatusCode.OK);
        currentBody.ShouldContain("40001");

        // (d) Generic /v1.0/state/statestore alias probe targeting the actor's composite event key
        string aliasKey = _fixture.GetGenericStateActorAliasKey(identity, eventKey);
        string genericStatePayload = JsonSerializer.Serialize(new object[]
        {
            new { key = aliasKey, value = forged },
        }, WebJson);
        (HttpStatusCode genericStatus, string genericBody) = await _fixture.ExecuteRawGenericStatePostAsync(
            string.Empty,
            genericStatePayload);
        _output.WriteLine($"AC2 generic state alias probe ({(int)genericStatus}): {genericBody}");
        ((int)genericStatus).ShouldNotBeInRange(200, 299);

        // (e) Generic /v1.0/state/statestore/transaction alias probe targeting the actor's composite event key
        string genericTxPayload = JsonSerializer.Serialize(new
        {
            operations = new object[]
            {
                new { operation = "upsert", request = new { key = aliasKey, value = forged } },
            },
        }, WebJson);
        (HttpStatusCode genericTxStatus, string genericTxBody) = await _fixture.ExecuteRawGenericStatePostAsync(
            "/transaction",
            genericTxPayload);
        _output.WriteLine($"AC2 generic transaction alias probe ({(int)genericTxStatus}): {genericTxBody}");
        ((int)genericTxStatus).ShouldNotBeInRange(200, 299);

        // Restart host + sidecar so fresh owning-actor readback loads directly from PostgreSQL rather than warm actor cache.
        await _fixture.RestartHostAndSidecarAsync();
        IAggregateActor freshReader = _fixture.CreateAggregateActorProxy(identity);
        EventEnvelope readBack = (await freshReader.GetEventsAsync(0)).ShouldHaveSingleItem();
        readBack.MessageId.ShouldBe(original.MessageId);
        readBack.Payload.ShouldBe(original.Payload);
        _fixture.WireFaultProxy.TotalFaultsInjected.ShouldBe(0);
    }

    /// <summary>
    /// AC3: Suspended-actor races on empty and non-empty streams in both commit orders plus unguarded omitted revision,
    /// followed by fresh post-restart owning-actor readback directly from PostgreSQL.
    /// </summary>
    [Fact]
    public async Task AC3_RawFirstRace_BothCommitOrdersAndUnguardedOmittedRevision()
    {
        // Case A: Unguarded raw writer omitting stateRevision fails (P0001); suspended actor commits cleanly (0 -> 1).
        AggregateIdentity unguardedIdentity = NewCounterIdentity("ac3-unguarded");
        using (AppendDurabilityRaceSession session = _fixture.AppendDurabilityRaceControl.BeginSession("ac3-unguarded"))
        {
            _fixture.DomainServiceInvoker.SetupAggregateHandler(
                unguardedIdentity,
                (cmd, _) =>
                {
                    session.Arm(unguardedIdentity.ActorId, cmd.MessageId);
                    return Task.FromResult(DomainResult.Success([new Hexalith.EventStore.Sample.Counter.Events.CounterIncremented()]));
                });

            IAggregateActor actor = _fixture.CreateAggregateActorProxy(unguardedIdentity);
            Task<CommandProcessingResult> actorTask = actor.ProcessCommandAsync(BuildCommand(unguardedIdentity, "IncrementCounter"));
            try
            {
                using var cts = new CancellationTokenSource(OperationTimeout);
                await session.WaitForFirstAllocationAsync(cts.Token);

                EventEnvelope rawEvent = CreateRawEvent(unguardedIdentity, sequence: 1, tag: "unguarded-raw");
                string noRevTx = JsonSerializer.Serialize(new object[]
                {
                    new { operation = "upsert", request = new { key = $"{unguardedIdentity.EventStreamKeyPrefix}1", value = rawEvent } },
                    new { operation = "upsert", request = new { key = unguardedIdentity.MetadataKey, value = new { currentSequence = 1, lastModified = DateTimeOffset.UtcNow, retainedFloor = 1 } } },
                }, WebJson);
                (HttpStatusCode rawStatus, string rawBody) = await _fixture.ExecuteRawActorStateTransactionAsync(unguardedIdentity, noRevTx);
                rawStatus.ShouldNotBe(HttpStatusCode.NoContent);
                rawBody.ShouldContain("P0001");
            }
            finally
            {
                session.Release();
            }

            CommandProcessingResult actorResult = await actorTask;
            actorResult.Accepted.ShouldBeTrue();
        }

        // Case B: Empty stream — guarded raw-first wins (0 -> 1) while actor is suspended after reading empty stream;
        // stale actor hits SQLSTATE 40001, retries on fresh readback, and appends at seq=2/rev=2 with ZERO overwrite of event 1.
        AggregateIdentity rawWinsIdentity = NewCounterIdentity("ac3-rawwins");
        EventEnvelope rawWinnerEvent = CreateRawEvent(rawWinsIdentity, sequence: 1, tag: "guarded-raw-winner");
        using (AppendDurabilityRaceSession session = _fixture.AppendDurabilityRaceControl.BeginSession("ac3-rawwins"))
        {
            int invocationCount = 0;
            _fixture.DomainServiceInvoker.SetupAggregateHandler(
                rawWinsIdentity,
                (cmd, _) =>
                {
                    if (Interlocked.Increment(ref invocationCount) == 1)
                    {
                        session.Arm(rawWinsIdentity.ActorId, cmd.MessageId);
                    }

                    return Task.FromResult(DomainResult.Success([new Hexalith.EventStore.Sample.Counter.Events.CounterIncremented()]));
                });

            IAggregateActor actor = _fixture.CreateAggregateActorProxy(rawWinsIdentity);
            Task<CommandProcessingResult> actorTask = actor.ProcessCommandAsync(BuildCommand(rawWinsIdentity, "IncrementCounter"));
            try
            {
                using var cts = new CancellationTokenSource(OperationTimeout);
                await session.WaitForFirstAllocationAsync(cts.Token);

                var rawWinnerMeta = new AggregateMetadata(1, rawWinnerEvent.Timestamp, null) { StateRevision = 1 };
                string guardedRawTx = JsonSerializer.Serialize(new object[]
                {
                    new { operation = "upsert", request = new { key = $"{rawWinsIdentity.EventStreamKeyPrefix}1", value = rawWinnerEvent } },
                    new { operation = "upsert", request = new { key = rawWinsIdentity.MetadataKey, value = rawWinnerMeta } },
                }, WebJson);
                (HttpStatusCode rawStatus, _) = await _fixture.ExecuteRawActorStateTransactionAsync(rawWinsIdentity, guardedRawTx);
                rawStatus.ShouldBe(HttpStatusCode.NoContent);
            }
            finally
            {
                session.Release();
            }

            CommandProcessingResult actorResult = await actorTask;
            actorResult.Accepted.ShouldBeTrue();
            invocationCount.ShouldBeGreaterThanOrEqualTo(2);
        }

        // Case B2: Non-empty stream race — stream already at seq=1/rev=1; actor suspends after reading seq=1/rev=1;
        // guarded raw writer advances seq=2/rev=2; actor hits SQLSTATE 40001, retries, and appends at seq=3/rev=3 without overwriting 1 or 2.
        AggregateIdentity nonEmptyIdentity = NewCounterIdentity("ac3-nonempty");
        IAggregateActor nonEmptyActor = _fixture.CreateAggregateActorProxy(nonEmptyIdentity);
        (await nonEmptyActor.ProcessCommandAsync(BuildCommand(nonEmptyIdentity, "IncrementCounter"))).Accepted.ShouldBeTrue();
        EventEnvelope nonEmptyEvent1 = (await nonEmptyActor.GetEventsAsync(0)).ShouldHaveSingleItem();
        EventEnvelope nonEmptyRawEvent2 = CreateRawEvent(nonEmptyIdentity, sequence: 2, tag: "nonempty-raw-ev2");
        using (AppendDurabilityRaceSession session = _fixture.AppendDurabilityRaceControl.BeginSession("ac3-nonempty"))
        {
            int invocationCount = 0;
            _fixture.DomainServiceInvoker.SetupAggregateHandler(
                nonEmptyIdentity,
                (cmd, _) =>
                {
                    if (Interlocked.Increment(ref invocationCount) == 1)
                    {
                        session.Arm(nonEmptyIdentity.ActorId, cmd.MessageId);
                    }

                    return Task.FromResult(DomainResult.Success([new Hexalith.EventStore.Sample.Counter.Events.CounterIncremented()]));
                });

            Task<CommandProcessingResult> actorTask = nonEmptyActor.ProcessCommandAsync(BuildCommand(nonEmptyIdentity, "IncrementCounter"));
            try
            {
                using var cts = new CancellationTokenSource(OperationTimeout);
                await session.WaitForFirstAllocationAsync(cts.Token);

                AggregateMetadata currentMeta = (await _fixture.TryReadActorMetadataAsync(nonEmptyIdentity)).ShouldNotBeNull();
                currentMeta.CurrentSequence.ShouldBe(1);
                currentMeta.StateRevision.ShouldBe(1);

                string guardedRawEv2Tx = JsonSerializer.Serialize(new object[]
                {
                    new { operation = "upsert", request = new { key = $"{nonEmptyIdentity.EventStreamKeyPrefix}2", value = nonEmptyRawEvent2 } },
                    new { operation = "upsert", request = new { key = nonEmptyIdentity.MetadataKey, value = currentMeta with { CurrentSequence = 2, StateRevision = 2, SourceProof = null } } },
                }, WebJson);
                (HttpStatusCode rawStatus, _) = await _fixture.ExecuteRawActorStateTransactionAsync(nonEmptyIdentity, guardedRawEv2Tx);
                rawStatus.ShouldBe(HttpStatusCode.NoContent);
            }
            finally
            {
                session.Release();
            }

            CommandProcessingResult actorResult = await actorTask;
            actorResult.Accepted.ShouldBeTrue();
            invocationCount.ShouldBeGreaterThanOrEqualTo(2);
        }

        // Case C: Concurrent suspended actor-first race — actor suspends post-read (0 -> 1); raw contender prepares competing
        // seq=1/rev=1 payload against the same pre-commit snapshot; actor is released to commit first (0 -> 1) and contender fails (SQLSTATE 40001).
        AggregateIdentity actorWinsIdentity = NewCounterIdentity("ac3-actorwins");
        EventEnvelope actorOriginal;
        using (AppendDurabilityRaceSession session = _fixture.AppendDurabilityRaceControl.BeginSession("ac3-actorwins"))
        {
            _fixture.DomainServiceInvoker.SetupAggregateHandler(
                actorWinsIdentity,
                (cmd, _) =>
                {
                    session.Arm(actorWinsIdentity.ActorId, cmd.MessageId);
                    return Task.FromResult(DomainResult.Success([new Hexalith.EventStore.Sample.Counter.Events.CounterIncremented()]));
                });

            IAggregateActor actorWins = _fixture.CreateAggregateActorProxy(actorWinsIdentity);
            Task<CommandProcessingResult> actorTask = actorWins.ProcessCommandAsync(BuildCommand(actorWinsIdentity, "IncrementCounter"));

            EventEnvelope lateRawEvent = CreateRawEvent(actorWinsIdentity, sequence: 1, tag: "late-raw");
            var lateRawMeta = new AggregateMetadata(1, lateRawEvent.Timestamp, null) { StateRevision = 1 };
            string lateRawTx = JsonSerializer.Serialize(new object[]
            {
                new { operation = "upsert", request = new { key = $"{actorWinsIdentity.EventStreamKeyPrefix}1", value = lateRawEvent } },
                new { operation = "upsert", request = new { key = actorWinsIdentity.MetadataKey, value = lateRawMeta } },
            }, WebJson);

            try
            {
                using var cts = new CancellationTokenSource(OperationTimeout);
                await session.WaitForFirstAllocationAsync(cts.Token);
            }
            finally
            {
                session.Release();
            }

            (await actorTask).Accepted.ShouldBeTrue();
            actorOriginal = (await actorWins.GetEventsAsync(0)).ShouldHaveSingleItem();

            (HttpStatusCode lateStatus, string lateBody) = await _fixture.ExecuteRawActorStateTransactionAsync(actorWinsIdentity, lateRawTx);
            lateStatus.ShouldNotBe(HttpStatusCode.NoContent);
            lateBody.ShouldContain("40001");
        }

        // Restart host + sidecar so fresh owning-actor readbacks load directly from PostgreSQL for all AC3 cases.
        await _fixture.RestartHostAndSidecarAsync();

        EventEnvelope unguardedCommitted = (await _fixture.CreateAggregateActorProxy(unguardedIdentity).GetEventsAsync(0)).ShouldHaveSingleItem();
        unguardedCommitted.UserId.ShouldNotBe("pathc1-raw-writer");

        EventEnvelope[] rawWinsEvents = await _fixture.CreateAggregateActorProxy(rawWinsIdentity).GetEventsAsync(0);
        rawWinsEvents.Length.ShouldBe(2);
        rawWinsEvents[0].MessageId.ShouldBe(rawWinnerEvent.MessageId);
        rawWinsEvents[0].Payload.ShouldBe(rawWinnerEvent.Payload);
        rawWinsEvents[1].SequenceNumber.ShouldBe(2);
        AggregateMetadata rawWinsMeta = (await _fixture.TryReadActorMetadataAsync(rawWinsIdentity)).ShouldNotBeNull();
        rawWinsMeta.CurrentSequence.ShouldBe(2);
        rawWinsMeta.StateRevision.ShouldBe(2);

        EventEnvelope[] nonEmptyEvents = await _fixture.CreateAggregateActorProxy(nonEmptyIdentity).GetEventsAsync(0);
        nonEmptyEvents.Length.ShouldBe(3);
        nonEmptyEvents[0].MessageId.ShouldBe(nonEmptyEvent1.MessageId);
        nonEmptyEvents[0].Payload.ShouldBe(nonEmptyEvent1.Payload);
        nonEmptyEvents[1].MessageId.ShouldBe(nonEmptyRawEvent2.MessageId);
        nonEmptyEvents[1].Payload.ShouldBe(nonEmptyRawEvent2.Payload);
        nonEmptyEvents[2].SequenceNumber.ShouldBe(3);
        AggregateMetadata nonEmptyMeta = (await _fixture.TryReadActorMetadataAsync(nonEmptyIdentity)).ShouldNotBeNull();
        nonEmptyMeta.CurrentSequence.ShouldBe(3);
        nonEmptyMeta.StateRevision.ShouldBe(3);

        EventEnvelope surviving = (await _fixture.CreateAggregateActorProxy(actorWinsIdentity).GetEventsAsync(0)).ShouldHaveSingleItem();
        surviving.MessageId.ShouldBe(actorOriginal.MessageId);
        surviving.Payload.ShouldBe(actorOriginal.Payload);
        _fixture.WireFaultProxy.TotalFaultsInjected.ShouldBe(0);
    }

    /// <summary>AC3 requires an exact append interval even when the component applies metadata first.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AC3_AppendAndMetadataAreInseparableAcrossStatementOrder(bool existing)
    {
        AggregateIdentity identity = NewCounterIdentity("ac3-coupled");
        IAggregateActor actor = _fixture.CreateAggregateActorProxy(identity);
        if (existing)
            (await actor.ProcessCommandAsync(BuildCommand(identity, "IncrementCounter"))).Accepted.ShouldBeTrue();
        else
            (await actor.GetStreamMetadataAsync()).Exists.ShouldBeFalse();

        long head = existing ? 1 : 0;
        long revision = existing ? 2 : 1;
        const string marker = "ac3-coupled-state";
        object Upsert(string key, object value) => new { operation = "upsert", request = new { key, value } };
        object Event(long position) => Upsert($"{identity.EventStreamKeyPrefix}{position}",
            CreateRawEvent(identity, position, "coupled"));
        object Metadata(long position) => Upsert(identity.MetadataKey,
            new AggregateMetadata(position, DateTimeOffset.UtcNow, null) { StateRevision = revision });

        object[][] invalid =
        [
            [Event(head + 1)],
            [Metadata(head + 1)],
            [Metadata(head), Event(head + 1)],
            [Event(head + 1), Event(head + 3), Metadata(head + 3)],
            [Metadata(head + 1), Event(head + 2)],
            [Event(head + 1), Metadata(head + 1), Event(head + 2)],
        ];
        foreach (object[] batch in invalid)
        {
            string body = JsonSerializer.Serialize(batch.Prepend(Upsert(marker, new { saved = true })), WebJson);
            var failure = await _fixture.ExecuteRawActorStateTransactionAsync(identity, body);
            failure.StatusCode.ShouldNotBe(HttpStatusCode.NoContent);
            failure.Body.ShouldContain("P0001");
            (await _fixture.GetRawActorStateAsync(identity, marker)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
            for (long position = head + 1; position <= head + 3; position++)
                (await _fixture.GetRawActorStateAsync(identity, $"{identity.EventStreamKeyPrefix}{position}"))
                    .StatusCode.ShouldBe(HttpStatusCode.NoContent);
            AggregateMetadata? metadata = await _fixture.TryReadActorMetadataAsync(identity);
            if (existing)
            {
                metadata.ShouldNotBeNull().CurrentSequence.ShouldBe(head);
                metadata.StateRevision.ShouldBe(revision - 1);
            }
            else
                metadata.ShouldBeNull();
        }

        object[] valid = [Metadata(head + 2), Event(head + 2), Event(head + 1)];
        if (existing) Array.Reverse(valid);
        var saved = await _fixture.ExecuteRawActorStateTransactionAsync(identity, JsonSerializer.Serialize(valid, WebJson));
        saved.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await _fixture.RestartHostAndSidecarAsync();
        EventEnvelope[] committed = await _fixture.CreateAggregateActorProxy(identity).GetEventsAsync(0);
        committed.Select(item => item.SequenceNumber).ShouldBe(Enumerable.Range(1, (int)head + 2).Select(i => (long)i));
        (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull().StateRevision.ShouldBe(revision);
    }

    /// <summary>
    /// AC4: Multi-operation Dapr <c>Multi</c> batch with a late event collision or invalid/stale/skipped/regressing metadata
    /// rolls back atomically with explicit <c>40001</c> vs. <c>P0001</c> classification, leaving zero partial writes
    /// verified via fresh post-restart owning-actor readback.
    /// </summary>
    [Fact]
    public async Task AC4_AtomicRollback_LateCollisionAndInvalidMetadataLeaveZeroPartialWrites()
    {
        AggregateIdentity identity = NewCounterIdentity("ac4-atomic");
        IAggregateActor actor = _fixture.CreateAggregateActorProxy(identity);
        (await actor.ProcessCommandAsync(BuildCommand(identity, "IncrementCounterTwo"))).Accepted.ShouldBeTrue();
        AggregateMetadata baseline = (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull();
        baseline.CurrentSequence.ShouldBe(2);
        baseline.StateRevision.ShouldBe(1);

        // 1. Late collision at the end of a batch staging all coupled state, including publication and effect evidence.
        EventEnvelope event3 = CreateRawEvent(identity, sequence: 3, tag: "ac4-ev3");
        EventEnvelope collidingEvent1 = CreateRawEvent(identity, sequence: 1, tag: "ac4-collide-ev1");
        var publication = new UnpublishedPublicationIndex(
            [new(event3.MessageId, event3.CorrelationId, event3.Timestamp)]);
        var effect = new EffectIdentity(identity.TenantId, identity.Domain, identity.AggregateId, 2,
            "PathC1RollbackProbe", identity.Domain, identity.AggregateId, 0);
        string receiptKey = $"effect_receipt_{event3.MessageId}";
        var receipt = new EffectReceipt(event3.MessageId, effect, "rollback-probe", TrustedEffectDisposition.Success,
            "pathc1-test", "rollback-probe", event3.CausationId, ResultPayload: null);
        var publicationBefore = await _fixture.GetRawActorStateAsync(identity, UnpublishedPublicationIndex.StateKey);
        string lateCollisionTx = JsonSerializer.Serialize(new object[]
        {
            new { operation = "upsert", request = new { key = $"{identity.EventStreamKeyPrefix}3", value = event3 } },
            new { operation = "upsert", request = new { key = identity.MetadataKey, value = baseline with { CurrentSequence = 3, StateRevision = 2 } } },
            new { operation = "upsert", request = new { key = identity.SnapshotKey, value = new { sequenceNumber = 3 } } },
            new { operation = "upsert", request = new { key = $"{identity.PipelineKeyPrefix}ac4-cp", value = new { status = "EventsStored" } } },
            new { operation = "upsert", request = new { key = UnpublishedPublicationIndex.StateKey, value = publication } },
            new { operation = "upsert", request = new { key = receiptKey, value = receipt } },
            new { operation = "upsert", request = new { key = AggregateActor.EventBatchCommitWitnessKey, value = "ac4-witness" } },
            new { operation = "upsert", request = new { key = $"{identity.EventStreamKeyPrefix}1", value = collidingEvent1 } },
        }, WebJson);
        (HttpStatusCode collisionStatus, string collisionBody) = await _fixture.ExecuteRawActorStateTransactionAsync(identity, lateCollisionTx);
        collisionStatus.ShouldNotBe(HttpStatusCode.NoContent);
        collisionBody.ShouldContain("40001");

        // Confirm zero partial writes survived
        (await _fixture.GetRawActorStateAsync(identity, $"{identity.EventStreamKeyPrefix}3")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _fixture.GetRawActorStateAsync(identity, identity.SnapshotKey)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _fixture.GetRawActorStateAsync(identity, $"{identity.PipelineKeyPrefix}ac4-cp")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _fixture.GetRawActorStateAsync(identity, UnpublishedPublicationIndex.StateKey)).ShouldBe(publicationBefore);
        (await _fixture.GetRawActorStateAsync(identity, receiptKey)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _fixture.GetRawActorStateAsync(identity, AggregateActor.EventBatchCommitWitnessKey)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        AggregateMetadata afterCollision = (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull();
        afterCollision.CurrentSequence.ShouldBe(2);
        afterCollision.StateRevision.ShouldBe(1);

        // 2. Metadata-only saves with explicit 40001 (retryable revision CAS) vs. P0001 (permanent contract violation) classification
        (string Label, object Payload, string ExpectedSqlState)[] badMetadataCases =
        [
            ("missing-rev", new { currentSequence = 2, lastModified = DateTimeOffset.UtcNow, retainedFloor = 1 }, "P0001"),
            ("non-integer-rev", new { currentSequence = 2, lastModified = DateTimeOffset.UtcNow, retainedFloor = 1, stateRevision = 1.5 }, "P0001"),
            ("zero-rev", new { currentSequence = 2, lastModified = DateTimeOffset.UtcNow, retainedFloor = 1, stateRevision = 0 }, "40001"),
            ("stale-rev", new { currentSequence = 2, lastModified = DateTimeOffset.UtcNow, retainedFloor = 1, stateRevision = 1 }, "40001"),
            ("skipped-forward-rev", new { currentSequence = 2, lastModified = DateTimeOffset.UtcNow, retainedFloor = 1, stateRevision = 3 }, "40001"),
            ("regressing-seq", new { currentSequence = 1, lastModified = DateTimeOffset.UtcNow, retainedFloor = 1, stateRevision = 2 }, "P0001"),
        ];
        for (int i = 0; i < badMetadataCases.Length; i++)
        {
            (string label, object payload, string expectedSqlState) = badMetadataCases[i];
            string canaryKey = $"ac4-canary-{i}-{label}";
            string badMetaTx = JsonSerializer.Serialize(new object[]
            {
                new { operation = "upsert", request = new { key = canaryKey, value = "should-rollback" } },
                new { operation = "upsert", request = new { key = identity.MetadataKey, value = payload } },
            }, WebJson);
            (HttpStatusCode badStatus, string badBody) = await _fixture.ExecuteRawActorStateTransactionAsync(identity, badMetaTx);
            badStatus.ShouldNotBe(HttpStatusCode.NoContent, $"Expected rejection for {label}");
            badBody.ShouldContain(expectedSqlState, Case.Sensitive, $"Expected SQLSTATE {expectedSqlState} for {label}; got: {badBody}");
            (await _fixture.GetRawActorStateAsync(identity, canaryKey)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        // Restart host + sidecar so fresh owning-actor readback verifies durable PostgreSQL state directly.
        await _fixture.RestartHostAndSidecarAsync();
        EventEnvelope[] durableEvents = await _fixture.CreateAggregateActorProxy(identity).GetEventsAsync(0);
        durableEvents.Length.ShouldBe(2);
        AggregateMetadata unchanged = (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull();
        unchanged.CurrentSequence.ShouldBe(2);
        unchanged.StateRevision.ShouldBe(1);
        _fixture.WireFaultProxy.TotalFaultsInjected.ShouldBe(0);
    }

    /// <summary>
    /// AC6: Validates post-commit idempotent replay over PostgreSQL — replaying a committed command recovers the exact
    /// single batch with unchanged <see cref="AggregateMetadata.StateRevision"/> and zero duplicate publication.
    /// Live wire-level post-commit lost-ack recovery and unavailable-readback fail-closed tests run immediately below.
    /// </summary>
    [Fact]
    public async Task AC6_IdempotentReplayAfterCommit_PreservesSingleEventAndRevisionWithoutDuplicatePublication()
    {
        AggregateIdentity identity = NewCounterIdentity("ac6-replay");
        IAggregateActor actor = _fixture.CreateAggregateActorProxy(identity);
        CommandEnvelope command = BuildCommand(identity, "IncrementCounter");

        CommandProcessingResult first = await actor.ProcessCommandAsync(command);
        first.Accepted.ShouldBeTrue();
        int publishCountAfterFirst = _fixture.EventPublisher.PublishCalls.Count;
        publishCountAfterFirst.ShouldBe(1);

        // Retry same command after simulated lost client acknowledgement through a fresh actor proxy
        IAggregateActor freshProxy = _fixture.CreateAggregateActorProxy(identity);
        CommandProcessingResult replay = await freshProxy.ProcessCommandAsync(command);
        replay.Accepted.ShouldBeTrue();

        _fixture.EventPublisher.PublishCalls.Count.ShouldBe(publishCountAfterFirst);
        (await freshProxy.GetEventsAsync(0)).Length.ShouldBe(1);
        AggregateMetadata meta = (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull();
        meta.CurrentSequence.ShouldBe(1);
        meta.StateRevision.ShouldBe(1);
        _fixture.WireFaultProxy.TotalFaultsInjected.ShouldBe(0);
    }

    /// <summary>
    /// AC6 (live wire fault, healthy readback): Drops PostgreSQL's <c>CommandComplete "COMMIT"</c> acknowledgement
    /// via TCP RST after PostgreSQL commits the event batch, proving <c>AggregateActor.InspectEventBatchSaveFailureAsync</c>
    /// reconciles via fresh <c>daprd</c> readback without re-invoking domain logic or duplicating publication.
    /// </summary>
    [Fact]
    public async Task AC6_WireLostCommitAck_HealthyReadbackRecoversWithoutReinvokingDomainOrDuplicatingPublication()
    {
        AggregateIdentity identity = NewCounterIdentity("ac6-wire-lostack");
        int domainInvocationCount = 0;
        _fixture.DomainServiceInvoker.SetupAggregateHandler(
            identity,
            (_, _) =>
            {
                _ = Interlocked.Increment(ref domainInvocationCount);
                return Task.FromResult(DomainResult.Success(
                    [new Hexalith.EventStore.Sample.Counter.Events.CounterIncremented()]));
            });

        _fixture.WireFaultProxy.ArmCommitAckDrop(identity.ActorId, dropSubsequentReadbacks: false);
        CommandEnvelope command = BuildCommand(identity, "IncrementCounter");
        CommandProcessingResult result;
        try
        {
            IAggregateActor actor = _fixture.CreateAggregateActorProxy(identity);
            result = await actor.ProcessCommandAsync(command);
        }
        finally
        {
            _fixture.WireFaultProxy.Disarm();
        }

        result.Accepted.ShouldBeTrue();
        result.EventCount.ShouldBe(1);
        _fixture.WireFaultProxy.CommitAckDropsInjected.ShouldBe(1);
        _fixture.WireFaultProxy.ReadbackDropsInjected.ShouldBe(0);
        domainInvocationCount.ShouldBe(1);
        FakeEventPublisher.PublishCall publishCall = _fixture.EventPublisher.PublishCalls
            .Where(call => string.Equals(call.Identity.AggregateId, identity.AggregateId, StringComparison.Ordinal))
            .ShouldHaveSingleItem();
        EventEnvelope publishedEvent = publishCall.Events.ShouldHaveSingleItem();
        publishedEvent.MessageId.ShouldNotBeNullOrWhiteSpace();
        publishedEvent.CorrelationId.ShouldBe(command.CorrelationId);
        publishedEvent.CausationId.ShouldBe(command.CausationId);
        (await _fixture.GetRawActorStateAsync(identity, AggregateActor.EventBatchCommitWitnessKey))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await _fixture.RestartHostAndSidecarAsync();
        IAggregateActor freshActor = _fixture.CreateAggregateActorProxy(identity);
        EventEnvelope durableEvent = (await freshActor.GetEventsAsync(0)).ShouldHaveSingleItem();
        durableEvent.MessageId.ShouldBe(publishedEvent.MessageId);
        durableEvent.CorrelationId.ShouldBe(command.CorrelationId);
        durableEvent.CausationId.ShouldBe(command.CausationId);
        AggregateMetadata meta = (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull();
        meta.CurrentSequence.ShouldBe(1);
        meta.StateRevision.ShouldBe(1);
        (await _fixture.GetRawActorStateAsync(identity, AggregateActor.EventBatchCommitWitnessKey))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Idempotent replay of the recovered command must not re-invoke domain logic or publish again.
        CommandProcessingResult replay = await freshActor.ProcessCommandAsync(command);
        replay.Accepted.ShouldBeTrue();
        domainInvocationCount.ShouldBe(1);
        _fixture.EventPublisher.PublishCalls
            .Count(call => string.Equals(call.Identity.AggregateId, identity.AggregateId, StringComparison.Ordinal))
            .ShouldBe(1);

        // Subsequent append must advance StateRevision cleanly from 1 to 2.
        CommandProcessingResult followUp = await freshActor.ProcessCommandAsync(BuildCommand(identity, "IncrementCounter"));
        followUp.Accepted.ShouldBeTrue();
        domainInvocationCount.ShouldBe(2);
        AggregateMetadata postFollowUpMeta = (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull();
        postFollowUpMeta.CurrentSequence.ShouldBe(2);
        postFollowUpMeta.StateRevision.ShouldBe(2);
        (await freshActor.GetEventsAsync(0)).Length.ShouldBe(2);
    }

    /// <summary>
    /// AC6 (live wire fault, unavailable readback): Drops PostgreSQL's <c>CommandComplete "COMMIT"</c> acknowledgement
    /// and subsequent readbacks for the target actor, proving <c>AggregateActor.InspectEventBatchSaveFailureAsync</c>
    /// fails closed without re-invoking domain logic or publishing, while post-disarm fresh readback confirms the single event.
    /// </summary>
    [Fact]
    public async Task AC6_WireLostCommitAck_UnavailableReadbackFailsClosedAndPostDisarmReadbackConfirmsSingleEvent()
    {
        AggregateIdentity identity = NewCounterIdentity("ac6-wire-unavail");
        int domainInvocationCount = 0;
        _fixture.DomainServiceInvoker.SetupAggregateHandler(
            identity,
            (_, _) =>
            {
                _ = Interlocked.Increment(ref domainInvocationCount);
                return Task.FromResult(DomainResult.Success(
                    [new Hexalith.EventStore.Sample.Counter.Events.CounterIncremented()]));
            });

        _fixture.WireFaultProxy.ArmCommitAckDrop(identity.ActorId, dropSubsequentReadbacks: true);
        ActorMethodInvocationException failure;
        try
        {
            IAggregateActor actor = _fixture.CreateAggregateActorProxy(identity);
            failure = await Should.ThrowAsync<ActorMethodInvocationException>(
                () => actor.ProcessCommandAsync(BuildCommand(identity, "IncrementCounter")));
        }
        finally
        {
            _fixture.WireFaultProxy.Disarm();
        }

        ActorInvokeException remoteFailure = failure.InnerException.ShouldBeOfType<ActorInvokeException>();
        remoteFailure.ActualExceptionType.ShouldBe(typeof(ActorStateRemediationException).FullName);
        _output.WriteLine($"AC6 unavailable-readback fail-closed exception ({remoteFailure.ActualExceptionType}): {remoteFailure.Message}");
        _fixture.WireFaultProxy.CommitAckDropsInjected.ShouldBe(1);
        _fixture.WireFaultProxy.ReadbackDropsInjected.ShouldBeGreaterThanOrEqualTo(1);
        domainInvocationCount.ShouldBe(1);
        _fixture.EventPublisher.PublishCalls
            .Count(call => string.Equals(call.Identity.AggregateId, identity.AggregateId, StringComparison.Ordinal))
            .ShouldBe(0);
        _fixture.DeadLetterPublisher.AssertNoDeadLetters();

        await _fixture.RestartHostAndSidecarAsync();
        EventEnvelope[] durableEvents = await _fixture.CreateAggregateActorProxy(identity).GetEventsAsync(0);
        durableEvents.Length.ShouldBe(1);
        AggregateMetadata meta = (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull();
        meta.CurrentSequence.ShouldBe(1);
        meta.StateRevision.ShouldBe(1);

        // Wait for OnActivateAsync's drain recovery reminder to complete for this actor so it publishes once
        // without re-invoking domain logic, clears the witness, and does not leak a delayed publish into a subsequent test.
        DateTimeOffset drainDeadline = DateTimeOffset.UtcNow.AddSeconds(15);
        while ((_fixture.EventPublisher.PublishCalls.Count(call => string.Equals(call.Identity.AggregateId, identity.AggregateId, StringComparison.Ordinal)) < 1
                || (await _fixture.GetRawActorStateAsync(identity, AggregateActor.EventBatchCommitWitnessKey)).StatusCode != HttpStatusCode.NoContent)
            && DateTimeOffset.UtcNow < drainDeadline)
        {
            await Task.Delay(200, TestContext.Current.CancellationToken);
        }

        _fixture.EventPublisher.PublishCalls
            .Count(call => string.Equals(call.Identity.AggregateId, identity.AggregateId, StringComparison.Ordinal))
            .ShouldBe(1);
        (await _fixture.GetRawActorStateAsync(identity, AggregateActor.EventBatchCommitWitnessKey))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _fixture.DeadLetterPublisher.AssertNoDeadLetters();
        domainInvocationCount.ShouldBe(1);
        AggregateMetadata postDrainMeta = (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull();
        postDrainMeta.CurrentSequence.ShouldBe(1);
        postDrainMeta.StateRevision.ShouldBe(1);
    }

    /// <summary>
    /// Each bounded benchmark append publishes its own revision. The final snapshot advances
    /// the revision without moving the head, and the next actor append continues the stream.
    /// </summary>
    [Fact]
    public async Task BenchmarkDatasetBuilder_LivePathC1SeedWithSnapshot_AdvancesEveryBatchAndNextAppend()
    {
        AggregateIdentity identity = NewCounterIdentity("bench-pathc1");
        DateTimeOffset seedTimestamp = new(2026, 7, 14, 10, 0, 0, TimeSpan.Zero);
        BenchmarkEventDefinition[] events =
        [
            .. Enumerable.Range(1, 3).Select(sequence => new BenchmarkEventDefinition(
                UniqueIdHelper.GenerateSortableUniqueStringId(),
                seedTimestamp.AddSeconds(sequence),
                $"pathc1-bench-corr-{sequence}",
                $"pathc1-bench-caus-{sequence}",
                "benchmark-user",
                "1.0.0",
                typeof(Hexalith.EventStore.Sample.Counter.Events.CounterIncremented).FullName!,
                1,
                "json",
                JsonSerializer.SerializeToUtf8Bytes(new Hexalith.EventStore.Sample.Counter.Events.CounterIncremented()),
                EventStorePayloadProtectionMetadata.Unprotected())),
        ];
        var snapshot = new BenchmarkSnapshotDefinition(
            1,
            JsonSerializer.SerializeToElement(new { Count = 1 }),
            seedTimestamp,
            EventStorePayloadProtectionMetadata.Unprotected());
        var definition = new BenchmarkDatasetDefinition(
            "pathc1-live-benchmark-proof",
            [new BenchmarkAggregateDefinition(identity, "Counter", events, snapshot)]);
        var options = new BenchmarkDatasetBuilderOptions
        {
            MaxOperationsPerTransaction = 2,
            MaxTransactionBytes = 16 * 1024,
            MaxConcurrentActors = 1,
        };

        using var actorHostHttpClient = new HttpClient();
        var actorProxyFactory = new ActorProxyFactory(new ActorProxyOptions
        {
            HttpEndpoint = _fixture.DaprHttpEndpoint,
            RequestTimeout = OperationTimeout,
        });
        var actorLifecycle = new DaprBenchmarkActorLifecycle(
            actorProxyFactory,
            actorHostHttpClient,
            new Uri(_fixture.AppHttpEndpoint),
            _fixture.AggregateActorTypeName);
        using var builder = new BenchmarkDatasetBuilder(
            new Uri(_fixture.DaprHttpEndpoint),
            _fixture.Services.GetRequiredService<IGlobalPositionAllocator>(),
            _fixture.AggregateActorTypeName,
            actorLifecycle,
            options);

        BenchmarkDatasetReceipt receipt = await builder.SeedAsync(
            definition,
            TestContext.Current.CancellationToken);
        receipt.EventCount.ShouldBe(3);

        (HttpStatusCode rawMetaStatus, string rawMetaBody, _) = await _fixture.GetRawActorStateAsync(identity, identity.MetadataKey);
        rawMetaStatus.ShouldBe(HttpStatusCode.OK);
        rawMetaBody.ShouldNotContain("\"StateRevision\"", Case.Sensitive);
        using (JsonDocument metadataDoc = JsonDocument.Parse(rawMetaBody))
        {
            metadataDoc.RootElement.GetProperty("stateRevision").GetInt64().ShouldBe(4);
            metadataDoc.RootElement.GetProperty("currentSequence").GetInt64().ShouldBe(3);
            metadataDoc.RootElement.TryGetProperty("StateRevision", out _).ShouldBeFalse();
        }

        IAggregateActor actor = _fixture.CreateAggregateActorProxy(identity);
        CommandProcessingResult appendResult = await actor.ProcessCommandAsync(BuildCommand(identity, "IncrementCounter"));
        appendResult.Accepted.ShouldBeTrue();
        appendResult.EventCount.ShouldBe(1);

        (_, object? capturedState) = _fixture.DomainServiceInvoker.InvocationsWithState
            .Last(item => string.Equals(item.Command.AggregateId, identity.AggregateId, StringComparison.Ordinal));
        DomainServiceCurrentState rehydratedState = capturedState.ShouldBeOfType<DomainServiceCurrentState>();
        rehydratedState.LastSnapshotSequence.ShouldBe(1);
        rehydratedState.CurrentSequence.ShouldBe(3);
        rehydratedState.Events.Select(static item => item.Metadata.SequenceNumber).ShouldBe([2L, 3L]);
        JsonElement snapshotState = rehydratedState.SnapshotState.ShouldBeOfType<JsonElement>();
        int snapshotCount = snapshotState.GetProperty("Count").GetInt32();
        snapshotCount.ShouldBe(1);
        (snapshotCount + rehydratedState.Events.Count).ShouldBe(3);

        await _fixture.RestartHostAndSidecarAsync();
        IAggregateActor freshActor = _fixture.CreateAggregateActorProxy(identity);
        EventEnvelope[] durableEvents = await freshActor.GetEventsAsync(0);
        durableEvents.Length.ShouldBe(4);
        for (int i = 0; i < events.Length; i++)
        {
            durableEvents[i].MessageId.ShouldBe(events[i].MessageId);
        }

        durableEvents[3].SequenceNumber.ShouldBe(4);
        durableEvents[3].GlobalPosition.ShouldBe(receipt.LastGlobalPosition + 1);

        AggregateMetadata postAppendMeta = (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull();
        postAppendMeta.CurrentSequence.ShouldBe(4);
        postAppendMeta.StateRevision.ShouldBe(5);
        _fixture.WireFaultProxy.TotalFaultsInjected.ShouldBe(0);
    }

    /// <summary>
    /// AC7: Authorized bounded erasure (70 events across two 64-event batches) succeeds and advances <c>StateRevision</c>,
    /// while raw deletes, an unsupported pending mark, clearing pending, TTL, post-erasure recreation, tombstone
    /// tampering, and suspended pre-erasure writers fail closed. The forced-erasure race does not prove that the
    /// reference trigger can authenticate the origin of the pending-erasure progress record.
    /// </summary>
    [Fact]
    public async Task AC7_AuthorizedResumableErasure_AndAdversarialRejections()
    {
        // 1. Seed a 70-event aggregate so erasure exercises two bounded 64-event delete batches
        AggregateIdentity identity = NewCounterIdentity("ac7-erase70");
        _fixture.DomainServiceInvoker.SetupAggregateHandler(
            identity,
            (_, _) => Task.FromResult(DomainResult.Success(
                Enumerable.Range(0, 70)
                    .Select(_ => (IEventPayload)new Hexalith.EventStore.Sample.Counter.Events.CounterIncremented())
                    .ToArray())));
        IAggregateActor actor = _fixture.CreateAggregateActorProxy(identity);
        (await actor.ProcessCommandAsync(BuildCommand(identity, "IncrementCounter"))).Accepted.ShouldBeTrue();
        AggregateMetadata seededMeta = (await _fixture.TryReadActorMetadataAsync(identity)).ShouldNotBeNull();
        seededMeta.CurrentSequence.ShouldBe(70);
        seededMeta.StateRevision.ShouldBe(1);

        // 2. Adversarial attempts against an active non-erasing stream must all fail (P0001)
        // (a) Raw delete of event 1
        string deleteEvent1 = JsonSerializer.Serialize(new object[]
        {
            new { operation = "delete", request = new { key = $"{identity.EventStreamKeyPrefix}1" } },
        }, WebJson);
        (HttpStatusCode rawDelEvStatus, string rawDelEvBody) = await _fixture.ExecuteRawActorStateTransactionAsync(identity, deleteEvent1);
        rawDelEvStatus.ShouldNotBe(HttpStatusCode.NoContent);
        rawDelEvBody.ShouldContain("P0001");

        // (b) Raw delete of :metadata
        string deleteMeta = JsonSerializer.Serialize(new object[]
        {
            new { operation = "delete", request = new { key = identity.MetadataKey } },
        }, WebJson);
        (HttpStatusCode rawDelMetaStatus, string rawDelMetaBody) = await _fixture.ExecuteRawActorStateTransactionAsync(identity, deleteMeta);
        rawDelMetaStatus.ShouldNotBe(HttpStatusCode.NoContent);
        rawDelMetaBody.ShouldContain("P0001");

        // (c) Forged sourceErasurePending = true without active effect_erasure_progress
        string forgePending = SerializeUpsert(
            identity.MetadataKey,
            seededMeta with { SourceErasurePending = true, StateRevision = 2 },
            etag: null);
        (HttpStatusCode forgeStatus, string forgeBody) = await _fixture.ExecuteRawActorStateTransactionAsync(identity, forgePending);
        forgeStatus.ShouldNotBe(HttpStatusCode.NoContent);
        forgeBody.ShouldContain("P0001");

        // (d) TTL (expiredate) on raw upsert
        string ttlTx = JsonSerializer.Serialize(new object[]
        {
            new
            {
                operation = "upsert",
                request = new
                {
                    key = "ac7-ttl-key",
                    value = "should-fail",
                    metadata = new { ttlInSeconds = "60" },
                },
            },
        }, WebJson);
        (HttpStatusCode ttlStatus, string ttlBody) = await _fixture.ExecuteRawActorStateTransactionAsync(identity, ttlTx);
        _output.WriteLine($"AC7 ttl response ({(int)ttlStatus}): {ttlBody}");
        ttlStatus.ShouldNotBe(HttpStatusCode.NoContent);
        ttlBody.ShouldContain("P0001");

        // (e) Clearing sourceErasurePending once legitimately set is rejected
        AggregateIdentity clearPendingIdentity = NewCounterIdentity("ac7-clearpending");
        IAggregateActor clearPendingActor = _fixture.CreateAggregateActorProxy(clearPendingIdentity);
        (await clearPendingActor.ProcessCommandAsync(BuildCommand(clearPendingIdentity, "IncrementCounter"))).Accepted.ShouldBeTrue();
        AggregateMetadata cpMeta = (await _fixture.TryReadActorMetadataAsync(clearPendingIdentity)).ShouldNotBeNull();
        string markPendingWithProgress = JsonSerializer.Serialize(new object[]
        {
            new
            {
                operation = "upsert",
                request = new
                {
                    key = TrustedEffectErasureProgress.StateName,
                    value = new { lastSequence = 1, nextSequence = 1, completed = false, capabilityNonce = "nonce-test" },
                },
            },
            new
            {
                operation = "upsert",
                request = new
                {
                    key = clearPendingIdentity.MetadataKey,
                    value = cpMeta with { SourceErasurePending = true, StateRevision = cpMeta.StateRevision + 1 },
                },
            },
        }, WebJson);
        (await _fixture.ExecuteRawActorStateTransactionAsync(clearPendingIdentity, markPendingWithProgress))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        string clearPendingTx = SerializeUpsert(
            clearPendingIdentity.MetadataKey,
            cpMeta with { SourceErasurePending = false, StateRevision = cpMeta.StateRevision + 2 },
            etag: null);
        (HttpStatusCode clearStatus, string clearBody) = await _fixture.ExecuteRawActorStateTransactionAsync(clearPendingIdentity, clearPendingTx);
        clearStatus.ShouldNotBe(HttpStatusCode.NoContent);
        clearBody.ShouldContain("P0001");

        // (f) Mid-erasure event re-insert while sourceErasurePending = true is rejected (P0001)
        EventEnvelope midErasureEvent = CreateRawEvent(clearPendingIdentity, sequence: 2, tag: "ac7-mid-erasure-reinsert");
        (HttpStatusCode midInsertStatus, string midInsertBody) = await _fixture.ExecuteRawActorStateTransactionAsync(
            clearPendingIdentity,
            SerializeUpsert($"{clearPendingIdentity.EventStreamKeyPrefix}2", midErasureEvent, etag: null));
        midInsertStatus.ShouldNotBe(HttpStatusCode.NoContent);
        midInsertBody.ShouldContain("P0001");
        (await _fixture.GetRawActorStateAsync(clearPendingIdentity, $"{clearPendingIdentity.EventStreamKeyPrefix}2"))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // (g) Invalid/tampered erasure capability against an active stream is rejected and leaves stream intact
        AggregateIdentity invalidEraseIdentity = NewCounterIdentity("ac7-invalid-erase");
        IAggregateActor invalidEraseActor = _fixture.CreateAggregateActorProxy(invalidEraseIdentity);
        (await invalidEraseActor.ProcessCommandAsync(BuildCommand(invalidEraseIdentity, "IncrementCounter"))).Accepted.ShouldBeTrue();
        var invalidEffect = new EffectIdentity(
            invalidEraseIdentity.TenantId, invalidEraseIdentity.Domain, "source-erase-invalid", 1,
            EffectKindCatalog.DateResume, invalidEraseIdentity.Domain, invalidEraseIdentity.AggregateId, 0);
        TrustedEffectAggregateErasure validForInvalidTarget = await _fixture.CreateSignedErasureAsync(invalidEraseIdentity, invalidEffect);
        TrustedEffectAggregateErasure tamperedErasure = validForInvalidTarget with { Capability = "tampered-invalid-capability" };
        _ = await Should.ThrowAsync<Exception>(() => invalidEraseActor.EraseTrustedEffectEvidenceAsync(tamperedErasure));
        AggregateMetadata intactMeta = (await _fixture.TryReadActorMetadataAsync(invalidEraseIdentity)).ShouldNotBeNull();
        intactMeta.CurrentSequence.ShouldBe(1);
        intactMeta.StateRevision.ShouldBe(1);
        intactMeta.SourceErasurePending.ShouldBeFalse();

        // 3. Execute authorized bounded erasure of all 70 events through the owning actor
        var effect = new EffectIdentity(
            identity.TenantId, identity.Domain, "source-erase", 1,
            EffectKindCatalog.DateResume, identity.Domain, identity.AggregateId, 0);
        TrustedEffectAggregateErasure signedErasure = await _fixture.CreateSignedErasureAsync(identity, effect);
        await actor.EraseTrustedEffectEvidenceAsync(signedErasure);

        // Replaying the already-consumed erasure request must be rejected
        _ = await Should.ThrowAsync<Exception>(() => actor.EraseTrustedEffectEvidenceAsync(signedErasure));

        IAggregateActor freshReader = _fixture.CreateAggregateActorProxy(identity);
        AggregateStreamMetadata postEraseMetadata = await freshReader.GetStreamMetadataAsync();
        postEraseMetadata.Exists.ShouldBeFalse();
        postEraseMetadata.Erased.ShouldBeTrue();
        (await _fixture.TryReadActorMetadataAsync(identity)).ShouldBeNull();
        (await _fixture.GetRawActorStateAsync(identity, $"{identity.EventStreamKeyPrefix}1")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _fixture.GetRawActorStateAsync(identity, $"{identity.EventStreamKeyPrefix}70")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // 4. Post-erasure recreation and tombstone tampering must all fail closed
        // (a) Raw post-erasure insert
        EventEnvelope recreatedEvent = CreateRawEvent(identity, sequence: 1, tag: "ac7-recreate");
        (HttpStatusCode rawRecreateStatus, string rawRecreateBody) = await _fixture.ExecuteRawActorStateTransactionAsync(
            identity,
            SerializeUpsert($"{identity.EventStreamKeyPrefix}1", recreatedEvent, etag: null));
        rawRecreateStatus.ShouldNotBe(HttpStatusCode.NoContent);
        rawRecreateBody.ShouldContain("P0001");

        // (b) Clearing completed = true on effect_erasure_progress
        string clearTombstoneTx = SerializeUpsert(
            TrustedEffectErasureProgress.StateName,
            new { lastSequence = 70, nextSequence = 71, completed = false, capabilityNonce = "tamper" },
            etag: null);
        (HttpStatusCode clearTombstoneStatus, string clearTombstoneBody) = await _fixture.ExecuteRawActorStateTransactionAsync(identity, clearTombstoneTx);
        clearTombstoneStatus.ShouldNotBe(HttpStatusCode.NoContent);
        clearTombstoneBody.ShouldContain("P0001");

        // (c) Deleting completed effect_erasure_progress
        string deleteTombstoneTx = JsonSerializer.Serialize(new object[]
        {
            new { operation = "delete", request = new { key = TrustedEffectErasureProgress.StateName } },
        }, WebJson);
        (HttpStatusCode delTombstoneStatus, string delTombstoneBody) = await _fixture.ExecuteRawActorStateTransactionAsync(identity, deleteTombstoneTx);
        delTombstoneStatus.ShouldNotBe(HttpStatusCode.NoContent);
        delTombstoneBody.ShouldContain("P0001");

        // (d) Owning-actor ProcessCommandAsync after erasure fails closed without recreating stream
        CommandProcessingResult? postEraseCmd = null;
        Exception? postEraseFailure = null;
        try
        {
            postEraseCmd = await freshReader.ProcessCommandAsync(BuildCommand(identity, "IncrementCounter"));
        }
        catch (Exception ex)
        {
            // Trigger P0001 rejection on Processing checkpoint or event save also satisfies fail-closed.
            postEraseFailure = ex;
        }

        (postEraseFailure is not null || (postEraseCmd is not null && !postEraseCmd.Accepted)).ShouldBeTrue();

        AggregateStreamMetadata stillErased = await _fixture.CreateAggregateActorProxy(identity).GetStreamMetadataAsync();
        stillErased.Exists.ShouldBeFalse();
        stillErased.Erased.ShouldBeTrue();

        // 5. Suspended pre-erasure writer fails closed after erasure completes
        AggregateIdentity suspendedEraseIdentity = NewCounterIdentity("ac7-suspended-writer");
        IAggregateActor suspendedActor = _fixture.CreateAggregateActorProxy(suspendedEraseIdentity);
        (await suspendedActor.ProcessCommandAsync(BuildCommand(suspendedEraseIdentity, "IncrementCounter"))).Accepted.ShouldBeTrue();

        using (AppendDurabilityRaceSession session = _fixture.AppendDurabilityRaceControl.BeginSession("ac7-suspended"))
        {
            _fixture.DomainServiceInvoker.SetupAggregateHandler(
                suspendedEraseIdentity,
                (cmd, _) =>
                {
                    session.Arm(suspendedEraseIdentity.ActorId, cmd.MessageId);
                    return Task.FromResult(DomainResult.Success([new Hexalith.EventStore.Sample.Counter.Events.CounterIncremented()]));
                });

            Task<CommandProcessingResult> staleWriterTask = suspendedActor.ProcessCommandAsync(BuildCommand(suspendedEraseIdentity, "IncrementCounter"));
            try
            {
                using var cts = new CancellationTokenSource(OperationTimeout);
                await session.WaitForFirstAllocationAsync(cts.Token);

                // While the actor is suspended post-read, complete erasure of this stream at the storage boundary.
                AggregateMetadata preEraseMeta = (await _fixture.TryReadActorMetadataAsync(suspendedEraseIdentity)).ShouldNotBeNull();
                string completeErasureTx = JsonSerializer.Serialize(new object[]
                {
                    new
                    {
                        operation = "upsert",
                        request = new
                        {
                            key = TrustedEffectErasureProgress.StateName,
                            value = new { lastSequence = 1, nextSequence = 1, completed = false, capabilityNonce = "pre-erase-nonce" },
                        },
                    },
                    new
                    {
                        operation = "upsert",
                        request = new
                        {
                            key = suspendedEraseIdentity.MetadataKey,
                            value = preEraseMeta with { SourceErasurePending = true, StateRevision = preEraseMeta.StateRevision + 1 },
                        },
                    },
                    new { operation = "delete", request = new { key = $"{suspendedEraseIdentity.EventStreamKeyPrefix}1" } },
                    new { operation = "delete", request = new { key = suspendedEraseIdentity.MetadataKey } },
                    new { operation = "delete", request = new { key = "pending_command_count" } },
                    new
                    {
                        operation = "upsert",
                        request = new
                        {
                            key = TrustedEffectErasureProgress.StateName,
                            value = new { lastSequence = 1, nextSequence = 2, completed = true, capabilityNonce = "pre-erase-nonce" },
                        },
                    },
                }, WebJson);
                (await _fixture.ExecuteRawActorStateTransactionAsync(suspendedEraseIdentity, completeErasureTx))
                    .StatusCode.ShouldBe(HttpStatusCode.NoContent);
            }
            finally
            {
                session.Release();
            }

            CommandProcessingResult? staleResult = null;
            Exception? staleFailure = null;
            try
            {
                staleResult = await staleWriterTask;
            }
            catch (Exception ex)
            {
                // Fail-closed exception on post-erasure P0001 rejection is also valid.
                staleFailure = ex;
            }

            (staleFailure is not null || (staleResult is not null && !staleResult.Accepted)).ShouldBeTrue();

            // Restart host + sidecar so a fresh owning-actor activation verifies durable erased state directly from PostgreSQL.
            await _fixture.RestartHostAndSidecarAsync();
            AggregateStreamMetadata postRaceState = await _fixture.CreateAggregateActorProxy(suspendedEraseIdentity).GetStreamMetadataAsync();
            postRaceState.Exists.ShouldBeFalse();
            postRaceState.Erased.ShouldBeTrue();
        }

        _fixture.WireFaultProxy.TotalFaultsInjected.ShouldBe(0);
    }

    /// <summary>
    /// AC10: Independently disables each of the four trigger barriers one at a time, proving that lawful controls
    /// continue to pass while the paired prevention oracle detects loss of that specific barrier via fresh
    /// post-restart owning-actor readback.
    /// </summary>
    [Theory]
    [InlineData(PathC1PostgresqlTriggerSql.WriteOnceBarrier)]
    [InlineData(PathC1PostgresqlTriggerSql.StateRevisionCasBarrier)]
    [InlineData(PathC1PostgresqlTriggerSql.TtlRejectBarrier)]
    [InlineData(PathC1PostgresqlTriggerSql.ErasureGateBarrier)]
    public async Task AC10_BarrierRemovalFalsification_DetectsLossOfEachBarrierWhileLawfulControlPasses(string disabledBarrier)
    {
        await _fixture.SetBarrierEnabledAsync(disabledBarrier, enabled: false);
        try
        {
            // Lawful control on a fresh aggregate MUST still succeed when this barrier is disabled
            AggregateIdentity controlIdentity = NewCounterIdentity($"ac10-ctrl-{disabledBarrier}");
            IAggregateActor controlActor = _fixture.CreateAggregateActorProxy(controlIdentity);
            (await controlActor.ProcessCommandAsync(BuildCommand(controlIdentity, "IncrementCounter"))).Accepted.ShouldBeTrue();
            AggregateMetadata controlMeta = (await _fixture.TryReadActorMetadataAsync(controlIdentity)).ShouldNotBeNull();
            controlMeta.CurrentSequence.ShouldBe(1);
            controlMeta.StateRevision.ShouldBe(1);

            // Paired prevention oracle MUST detect the loss of the disabled barrier
            AggregateIdentity targetIdentity = NewCounterIdentity($"ac10-oracle-{disabledBarrier}");
            IAggregateActor targetActor = _fixture.CreateAggregateActorProxy(targetIdentity);

            switch (disabledBarrier)
            {
                case PathC1PostgresqlTriggerSql.WriteOnceBarrier:
                {
                    (await targetActor.ProcessCommandAsync(BuildCommand(targetIdentity, "IncrementCounter"))).Accepted.ShouldBeTrue();
                    EventEnvelope originalEvent = (await targetActor.GetEventsAsync(0)).ShouldHaveSingleItem();
                    EventEnvelope overwritten = CreateRawEvent(targetIdentity, sequence: 1, tag: "ac10-overwritten");
                    (HttpStatusCode status, _) = await _fixture.ExecuteRawActorStateTransactionAsync(
                        targetIdentity,
                        SerializeUpsert($"{targetIdentity.EventStreamKeyPrefix}1", overwritten, etag: null));
                    status.ShouldBe(HttpStatusCode.NoContent);
                    // Restart host + sidecar so fresh owning-actor readback loads directly from PostgreSQL rather than warm in-memory actor cache.
                    await _fixture.RestartHostAndSidecarAsync();
                    EventEnvelope observed = (await _fixture.CreateAggregateActorProxy(targetIdentity).GetEventsAsync(0)).ShouldHaveSingleItem();
                    observed.MessageId.ShouldBe(overwritten.MessageId);
                    observed.MessageId.ShouldNotBe(originalEvent.MessageId);
                    break;
                }

                case PathC1PostgresqlTriggerSql.StateRevisionCasBarrier:
                {
                    (await targetActor.ProcessCommandAsync(BuildCommand(targetIdentity, "IncrementCounterTwo"))).Accepted.ShouldBeTrue();

                    // Falsify stale StateRevision (1 -> 0) AND regressed CurrentSequence (2 -> 1)
                    AggregateMetadata staleMeta = new(2, DateTimeOffset.UtcNow, null) { StateRevision = 0 };
                    (HttpStatusCode staleStatus, _) = await _fixture.ExecuteRawActorStateTransactionAsync(
                        targetIdentity,
                        SerializeUpsert(targetIdentity.MetadataKey, staleMeta, etag: null));
                    staleStatus.ShouldBe(HttpStatusCode.NoContent);

                    await _fixture.RestartHostAndSidecarAsync();
                    AggregateStreamMetadata observedStaleStream = await _fixture.CreateAggregateActorProxy(targetIdentity).GetStreamMetadataAsync();
                    observedStaleStream.CurrentSequence.ShouldBe(2);
                    AggregateMetadata observedStale = (await _fixture.TryReadActorMetadataAsync(targetIdentity)).ShouldNotBeNull();
                    observedStale.StateRevision.ShouldBe(0);

                    AggregateMetadata regressedMeta = new(1, DateTimeOffset.UtcNow, null) { StateRevision = 2 };
                    (HttpStatusCode regressStatus, string regressBody) = await _fixture.ExecuteRawActorStateTransactionAsync(
                        targetIdentity,
                        SerializeUpsert(targetIdentity.MetadataKey, regressedMeta, etag: null));
                    regressStatus.ShouldBe(HttpStatusCode.NoContent, $"Expected regressed metadata upsert to succeed when barrier disabled; body: {regressBody}");

                    await _fixture.RestartHostAndSidecarAsync();
                    AggregateStreamMetadata observedRegressedStream = await _fixture.CreateAggregateActorProxy(targetIdentity).GetStreamMetadataAsync();
                    observedRegressedStream.CurrentSequence.ShouldBe(1);
                    AggregateMetadata observedRegressed = (await _fixture.TryReadActorMetadataAsync(targetIdentity)).ShouldNotBeNull();
                    observedRegressed.CurrentSequence.ShouldBe(1);
                    observedRegressed.StateRevision.ShouldBe(2);
                    break;
                }

                case PathC1PostgresqlTriggerSql.TtlRejectBarrier:
                {
                    (await targetActor.ProcessCommandAsync(BuildCommand(targetIdentity, "IncrementCounter"))).Accepted.ShouldBeTrue();
                    string ttlKey = "ac10-ttl-probe";
                    string ttlTx = JsonSerializer.Serialize(new object[]
                    {
                        new
                        {
                            operation = "upsert",
                            request = new
                            {
                                key = ttlKey,
                                value = "ttl-allowed-when-disabled",
                                metadata = new { ttlInSeconds = "120" },
                            },
                        },
                    }, WebJson);
                    (HttpStatusCode status, string body) = await _fixture.ExecuteRawActorStateTransactionAsync(targetIdentity, ttlTx);
                    _output.WriteLine($"AC10 ttl_reject disabled response ({(int)status}): {body}");
                    status.ShouldBe(HttpStatusCode.NoContent);
                    string expireDate = await _fixture.QueryDiagnosticExpireDateAsync(targetIdentity, ttlKey);
                    expireDate.ShouldNotBeNullOrWhiteSpace();
                    break;
                }

                case PathC1PostgresqlTriggerSql.ErasureGateBarrier:
                {
                    (await targetActor.ProcessCommandAsync(BuildCommand(targetIdentity, "IncrementCounter"))).Accepted.ShouldBeTrue();
                    string deleteTx = JsonSerializer.Serialize(new object[]
                    {
                        new { operation = "delete", request = new { key = $"{targetIdentity.EventStreamKeyPrefix}1" } },
                    }, WebJson);
                    (HttpStatusCode status, _) = await _fixture.ExecuteRawActorStateTransactionAsync(targetIdentity, deleteTx);
                    status.ShouldBe(HttpStatusCode.NoContent);
                    (await _fixture.GetRawActorStateAsync(targetIdentity, $"{targetIdentity.EventStreamKeyPrefix}1"))
                        .StatusCode.ShouldBe(HttpStatusCode.NoContent);

                    // Restart host + sidecar so fresh owning-actor readback loads directly from PostgreSQL and detects the missing event.
                    await _fixture.RestartHostAndSidecarAsync();
                    _ = await Should.ThrowAsync<Exception>(() => _fixture.CreateAggregateActorProxy(targetIdentity).GetEventsAsync(0));
                    break;
                }

                default:
                    throw new ArgumentOutOfRangeException(nameof(disabledBarrier), disabledBarrier, "Unexpected barrier.");
            }

            _fixture.WireFaultProxy.TotalFaultsInjected.ShouldBe(0);
        }
        finally
        {
            await _fixture.SetBarrierEnabledAsync(disabledBarrier, enabled: true);
        }
    }

    private static AggregateIdentity NewCounterIdentity(string prefix)
        => new("tenant-a", "counter", $"{prefix}-{UniqueIdHelper.GenerateSortableUniqueStringId()}");

    private static CommandEnvelope BuildCommand(AggregateIdentity identity, string commandType)
    {
        string id = UniqueIdHelper.GenerateSortableUniqueStringId();
        return new CommandEnvelopeBuilder()
            .WithMessageId(id)
            .WithCorrelationId(id)
            .WithCausationId(id)
            .WithTenantId(identity.TenantId)
            .WithDomain(identity.Domain)
            .WithAggregateId(identity.AggregateId)
            .WithCommandType(commandType)
            .Build();
    }

    private static EventEnvelope CreateRawEvent(AggregateIdentity identity, long sequence, string tag)
    {
        string messageId = UniqueIdHelper.GenerateSortableUniqueStringId();
        return new EventEnvelope(
            MessageId: messageId,
            AggregateId: identity.AggregateId,
            AggregateType: "counter",
            TenantId: identity.TenantId,
            Domain: identity.Domain,
            SequenceNumber: sequence,
            GlobalPosition: 0,
            Timestamp: DateTimeOffset.UtcNow,
            CorrelationId: messageId,
            CausationId: messageId,
            UserId: "pathc1-raw-writer",
            DomainServiceVersion: "pathc1-probe",
            EventTypeName: typeof(Hexalith.EventStore.Sample.Counter.Events.CounterIncremented).FullName!,
            MetadataVersion: 1,
            SerializationFormat: "json",
            Payload: Encoding.UTF8.GetBytes($$"""{"tag":"{{tag}}"}"""),
            Extensions: null);
    }

    private static string SerializeUpsert(string key, object value, string? etag)
    {
        object request = etag is null
            ? new { key, value }
            : new { key, value, etag };
        return JsonSerializer.Serialize(new object[]
        {
            new { operation = "upsert", request },
        }, WebJson);
    }
}
