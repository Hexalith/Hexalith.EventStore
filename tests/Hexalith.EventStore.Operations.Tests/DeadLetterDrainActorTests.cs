using System.Reflection;
using System.Diagnostics.Metrics;

using Dapr.Actors;
using Dapr.Actors.Runtime;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Client.Subscriptions;

using Hexalith.EventStore.Operations.Actors;
using Hexalith.EventStore.Operations.Configuration;
using Hexalith.EventStore.Operations.Models;
using Hexalith.EventStore.Operations.Replay;
using Hexalith.EventStore.Operations.Telemetry;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NSubstitute;
using NSubstitute.ClearExtensions;
using NSubstitute.Core;

using Shouldly;

namespace Hexalith.EventStore.Operations.Tests;

/// <summary>
/// Verifies the actor's durable capture, deduplication, conflict, and replay state machine.
/// </summary>
public sealed class DeadLetterDrainActorTests
{
    private static readonly ServiceProvider s_services = new ServiceCollection().AddMetrics().BuildServiceProvider();

    private static readonly PropertyInfo s_stateManagerProperty = typeof(Actor)
        .GetProperty("StateManager", BindingFlags.Public | BindingFlags.Instance)
        ?? throw new InvalidOperationException("Dapr Actor.StateManager property was not found.");

    /// <summary>Verifies capture commits the raw item and its index before returning.</summary>
    [Fact]
    public async Task CaptureCommitsRawItemAndIndexAtomically()
    {
        (DeadLetterDrainActor actor, InMemoryStateManager stateManager, _) = CreateActor();
        DeadLetterCaptureRequest request = CaptureRequest("message-a", [1, 2, 3]);

        DeadLetterCaptureResult result = await actor.CaptureAsync(request);

        result.Outcome.ShouldBe(DeadLetterCaptureOutcome.Captured);
        stateManager.CommittedState.Keys.ShouldBe([
            DeadLetterDrainActor.IndexStateName,
            DeadLetterDrainActor.ItemStateName("message-a"),
        ], ignoreOrder: true);
        DeadLetterRecord record = stateManager.CommittedState[DeadLetterDrainActor.ItemStateName("message-a")]
            .ShouldBeOfType<DeadLetterRecord>();
        record.Body.ShouldBe([1, 2, 3]);
        stateManager.CommittedState[DeadLetterDrainActor.IndexStateName]
            .ShouldBeOfType<DeadLetterIndex>()
            .MessageIds.ShouldBe(["message-a"]);
    }

    /// <summary>Verifies same-id redelivery deduplicates and conflicting bytes fail closed.</summary>
    [Fact]
    public async Task DuplicateAndHashConflictDoNotCreateAnotherItem()
    {
        (DeadLetterDrainActor actor, InMemoryStateManager stateManager, _) = CreateActor();
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1, 2, 3]));

        DeadLetterCaptureResult duplicate = await actor.CaptureAsync(CaptureRequest("message-a", [1, 2, 3]));
        DeadLetterCaptureResult conflict = await actor.CaptureAsync(CaptureRequest("message-a", [3, 2, 1]));

        duplicate.Outcome.ShouldBe(DeadLetterCaptureOutcome.Duplicate);
        conflict.Outcome.ShouldBe(DeadLetterCaptureOutcome.HashConflict);
        stateManager.CommittedState.Values.OfType<DeadLetterRecord>().ShouldHaveSingleItem();
    }

    [Fact]
    public async Task ExhaustedDeliveryRetainsExactScopedEvidenceAndRejectsConflicts()
    {
        var options = new EventStoreOperationsOptions { MaximumDeliveryAttempts = 2 };
        (DeadLetterDrainActor actor, InMemoryStateManager state, _) = CreateActor(options: options);
        string id = UniqueIdHelper.GenerateSortableUniqueStringId();
        DateTimeOffset timestamp = DateTimeOffset.UnixEpoch.AddDays(1);
        DateTimeOffset failure = timestamp.AddMinutes(1);
        var envelope = new EventStoreDomainEventEnvelope(id, "work-a", "tenant-a", "WorkItemCreated", 1,
            timestamp, "correlation-a", "json", "{}"u8.ToArray()) { Domain = "work" };
        var delivery = new EventStoreSubscriberDelivery("pubsub", "work.events", "/work/events",
            "hexalith-eventstore/tenant-a/work", id, envelope) { SubscriberAppId = "works" };
        var observation = new SubscriberDeliveryObservation(delivery,
            new EventStoreSubscriberFailure(EventStoreSubscriberFailureReason.ProcessingFailure, true, 2), failure);

        (await actor.ObserveSubscriberDeliveryAsync(observation)).ShouldBe(EventStoreSubscriberPoisonOutcome.Retryable);
        state.CommittedState.Values.OfType<SubscriberFailureEvidence>().ShouldHaveSingleItem().Attempts.ShouldBe(1);
        state.CommittedState.Values.OfType<DeadLetterRecord>().ShouldBeEmpty();
        DateTimeOffset lastFailure = failure.AddSeconds(1);

        (await actor.ObserveSubscriberDeliveryAsync(observation)).ShouldBe(EventStoreSubscriberPoisonOutcome.Retryable);
        (await actor.ObserveSubscriberDeliveryAsync(observation with
        {
            Failure = observation.Failure.ShouldNotBeNull() with { ObservationId = Guid.NewGuid() },
            ObservedAtUtc = lastFailure,
        }))
            .ShouldBe(EventStoreSubscriberPoisonOutcome.Retained);
        (await actor.ObserveSubscriberDeliveryAsync(observation with { Failure = null }))
            .ShouldBe(EventStoreSubscriberPoisonOutcome.Retained);
        (await actor.ObserveSubscriberDeliveryAsync(observation with
        {
            Delivery = delivery with { Envelope = envelope with { Payload = """{"other":1}"""u8.ToArray() } },
        })).ShouldBe(EventStoreSubscriberPoisonOutcome.Conflict);

        state.CommittedState.Values.OfType<SubscriberFailureEvidence>().ShouldBeEmpty();
        DeadLetterRecord retained = state.CommittedState.Values.OfType<DeadLetterRecord>().ShouldHaveSingleItem();
        retained.Identity.OriginalTopic.ShouldBe("work.events");
        retained.Identity.OriginalTimestamp.ShouldBe(timestamp);
        retained.DeliveryFailure.ShouldNotBeNull().Attempts.ShouldBe(2);
        retained.DeliveryFailure.FirstFailure.ShouldBe(failure);
        retained.DeliveryFailure.LastFailure.ShouldBe(lastFailure);
        (await actor.ListAsync(new DeadLetterListRequest("tenant-b", 1, 0))).TotalCount.ShouldBe(0);
        DeadLetterListResult visible = await actor.ListAsync(new DeadLetterListRequest("tenant-a", 1, 0));
        visible.TotalCount.ShouldBe(1);
        visible.OldestFailureAt.ShouldBe(failure);
    }

    /// <summary>The same message ID can be retained once per configured drain and never cross a scope.</summary>
    [Fact]
    public async Task AdditionalSubscriberHasAnIndependentPoisonRecordAndRefusesCrossedRoutes()
    {
        var options = new EventStoreOperationsOptions { IsolatedSubscriberRecovery = true, AdditionalSubscriberDomains = ["work-tree"] };
        var (transport, dapr, handler) = DaprDeadLetterReplayTransportTests.CreateTransport(
            System.Net.HttpStatusCode.OK, additionalDomains: options.AdditionalSubscriberDomains);
        dapr.CreateInvokeMethodRequest(HttpMethod.Post, "works", "work-tree/events")
            .Returns(new HttpRequestMessage(HttpMethod.Post, "http://localhost/invoke/works/work-tree/events"));
        var (work, workState, primaryTransport) = CreateActor(options: options);
        var (tree, treeState, _) = CreateActor(options: options, actorId: "deadletter.work-tree.events", transport: transport);
        string id = UniqueIdHelper.GenerateSortableUniqueStringId();
        var envelope = new EventStoreDomainEventEnvelope(id, "registry", "tenant-a", "Created", 1,
            DateTimeOffset.UnixEpoch, "correlation-a", "json", "{}"u8.ToArray()) { Domain = "work" };
        var primary = new EventStoreSubscriberDelivery("pubsub", "work.events", "/work/events",
            "hexalith-eventstore/tenant-a/work", id, envelope) { SubscriberAppId = "works" };
        var secondary = primary with
        {
            TopicName = "work-tree.events", SubscriptionRoute = "/work-tree/events",
            Source = "hexalith-eventstore/tenant-a/work-tree", Envelope = envelope with { Domain = "work-tree" },
        };
        var observation = new SubscriberDeliveryObservation(secondary,
            new EventStoreSubscriberFailure(EventStoreSubscriberFailureReason.UnknownEventType, false, 10), DateTimeOffset.UtcNow);
        (await work.ObserveSubscriberDeliveryAsync(observation)).ShouldBe(EventStoreSubscriberPoisonOutcome.Conflict);
        (await tree.ObserveSubscriberDeliveryAsync(observation with
        {
            Delivery = secondary with { SubscriptionRoute = primary.SubscriptionRoute },
        })).ShouldBe(EventStoreSubscriberPoisonOutcome.Conflict);
        (await tree.ObserveSubscriberDeliveryAsync(observation with
        {
            Delivery = secondary with { Source = primary.Source, Envelope = primary.Envelope },
        })).ShouldBe(EventStoreSubscriberPoisonOutcome.Conflict);
        (await tree.CaptureAsync(CaptureRequest(id, [1]))).Outcome.ShouldBe(DeadLetterCaptureOutcome.Unretainable);
        (await work.CaptureAsync(CaptureRequest(id, [1]) with { Topic = "deadletter.work-tree.events" }))
            .Outcome.ShouldBe(DeadLetterCaptureOutcome.Unretainable);
        workState.CommittedState.ShouldBeEmpty();
        treeState.CommittedState.ShouldBeEmpty();
        (await tree.ObserveSubscriberDeliveryAsync(observation)).ShouldBe(EventStoreSubscriberPoisonOutcome.Retained);
        (await work.ObserveSubscriberDeliveryAsync(observation with { Delivery = primary })).ShouldBe(EventStoreSubscriberPoisonOutcome.Retained);
        treeState.CommittedState.Values.OfType<DeadLetterRecord>().Single().Topic.ShouldBe("deadletter.work-tree.events");
        workState.CommittedState.Values.OfType<DeadLetterRecord>().Single().Topic.ShouldBe("deadletter.work.events");
        Should.Throw<InvalidOperationException>(() => CreateActor(options: options, actorId: "deadletter.other.events"));

        var originalWork = Record(workState, id);
        byte[] retained = Record(treeState, id).Body.ToArray();
        var action = new DeadLetterActionRequest("tenant-a", [id], "operator");
        (await tree.RetryAsync(action)).State.ShouldBe("pending");
        await tree.ReceiveReminderAsync(DeadLetterDrainActor.ReplayReminderName, [], TimeSpan.Zero, TimeSpan.FromMinutes(1));
        (await tree.RetryAsync(action)).State.ShouldBe("completed");
        Record(treeState, id).State.ShouldBe(DeadLetterReplayState.Replayed);
        Record(workState, id).ShouldBe(originalWork);
        _ = dapr.Received(1).CreateInvokeMethodRequest(HttpMethod.Post, "works", "work-tree/events");
        handler.Body.ShouldBe(retained);
        handler.ReplayHeader.ShouldBe([id]);
        primaryTransport.ReceivedCalls().ShouldBeEmpty();

        (await work.RetryAsync(action)).State.ShouldBe("pending");
        await work.ReceiveReminderAsync(DeadLetterDrainActor.ReplayReminderName, [], TimeSpan.Zero, TimeSpan.FromMinutes(1));
        await primaryTransport.Received(1).DeliverAsync(Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
        Record(workState, id).State.ShouldBe(DeadLetterReplayState.Replayed);
    }

    /// <summary>Verifies a null options value fails with ArgumentNullException rather than NullReferenceException.</summary>
    [Fact]
    public void ConstructorRejectsNullOptionsValueWithArgumentNullException()
    {
        var host = ActorHost.CreateForTest<DeadLetterDrainActor>(new ActorTestOptions
        {
            ActorId = new ActorId("deadletter.work.events"),
        });
        var telemetry = new EventStoreOperationsTelemetry(
            s_services.GetRequiredService<IMeterFactory>(),
            TimeProvider.System,
            Options.Create(new EventStoreOperationsOptions()));
        IOptions<EventStoreOperationsOptions> nullValueOptions = Substitute.For<IOptions<EventStoreOperationsOptions>>();
        nullValueOptions.Value.Returns((EventStoreOperationsOptions)null!);

        _ = Should.Throw<ArgumentNullException>(() => new DeadLetterDrainActor(
            host,
            Substitute.For<IDeadLetterReplayTransport>(),
            telemetry,
            nullValueOptions));
    }

    [Fact]
    public async Task AttributedRetryDecisionsAreIdempotentAndPublishPersistedCompletion()
    {
        (DeadLetterDrainActor actor, InMemoryStateManager state, IDeadLetterReplayTransport transport) = CreateActor();
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));
        var request = new DeadLetterActionRequest("tenant-a", ["message-a"], "operator-a") { ActionId = "action-one" };

        DeadLetterActorActionResult accepted = await actor.RetryAsync(request);
        accepted.State.ShouldBe("pending");
        accepted.OperationId.ShouldNotBeNullOrWhiteSpace();
        (await actor.RetryAsync(request)).ShouldBe(accepted);
        (await actor.RetryAsync(request with { MessageIds = ["message-b"] })).Success.ShouldBeFalse();
        await transport.DidNotReceiveWithAnyArgs().DeliverAsync(default!, default);
        Record(state, "message-a").State.ShouldBe(DeadLetterReplayState.ReplayRequested);

        await actor.ReceiveReminderAsync(DeadLetterDrainActor.ReplayReminderName, [], TimeSpan.Zero, TimeSpan.FromMinutes(1));
        DeadLetterActorActionResult completed = await actor.RetryAsync(request);
        completed.OperationId.ShouldBe(accepted.OperationId);
        completed.State.ShouldBe("completed");
        completed.Success.ShouldBeTrue();
        Record(state, "message-a").State.ShouldBe(DeadLetterReplayState.Replayed);
        await transport.Received(1).DeliverAsync(Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RepeatedAttributedRetryRearmsUnregisteredReminder()
    {
        ActorTimerManager timerManager = Substitute.For<ActorTimerManager>();
        _ = timerManager.RegisterReminderAsync(Arg.Any<ActorReminder>())
            .Returns(_ => throw new InvalidOperationException("scheduler unavailable"), _ => Task.CompletedTask);
        (DeadLetterDrainActor actor, InMemoryStateManager state, IDeadLetterReplayTransport transport) = CreateActor(timerManager);
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));
        var request = new DeadLetterActionRequest("tenant-a", ["message-a"], "operator-a") { ActionId = "action-one" };

        _ = await Should.ThrowAsync<InvalidOperationException>(() => actor.RetryAsync(request));
        DeadLetterActorActionResult accepted = await actor.RetryAsync(request);

        accepted.State.ShouldBe("pending");
        state.CommittedState.Values.OfType<DeadLetterActionEvidence>().ShouldHaveSingleItem().Result.ShouldBe(accepted);
        Record(state, "message-a").ReplayAttempts.ShouldBe(0);
        await timerManager.Received(2).RegisterReminderAsync(Arg.Any<ActorReminder>());
        await actor.ReceiveReminderAsync(DeadLetterDrainActor.ReplayReminderName, [], TimeSpan.Zero, TimeSpan.FromMinutes(1));
        (await actor.RetryAsync(request)).State.ShouldBe("completed");
        await transport.Received(1).DeliverAsync(Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AttributedRetryCampaignThatExhaustsEndsFailed()
    {
        (DeadLetterDrainActor actor, InMemoryStateManager state, IDeadLetterReplayTransport transport) =
            CreateActor(options: new EventStoreOperationsOptions { MaxReplayAttempts = 2 });
        _ = transport
            .DeliverAsync(Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException(new HttpRequestException("rejected", null, System.Net.HttpStatusCode.BadRequest)));
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));
        var request = new DeadLetterActionRequest("tenant-a", ["message-a"], "operator-a") { ActionId = "action-exhaust" };

        (await actor.RetryAsync(request)).State.ShouldBe("pending");
        await actor.ReceiveReminderAsync(DeadLetterDrainActor.ReplayReminderName, [], TimeSpan.Zero, TimeSpan.FromMinutes(1));
        (await actor.RetryAsync(request)).State.ShouldBe("pending");
        await actor.ReceiveReminderAsync(DeadLetterDrainActor.ReplayReminderName, [], TimeSpan.Zero, TimeSpan.FromMinutes(1));

        DeadLetterActorActionResult failed = await actor.RetryAsync(request);
        failed.State.ShouldBe("failed");
        failed.Success.ShouldBeFalse();
        failed.ReasonCode.ShouldBe("replay-failed");
        Record(state, "message-a").State.ShouldBe(DeadLetterReplayState.Archived);
        await transport.Received(2).DeliverAsync(Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("skip")]
    [InlineData("archive")]
    public async Task SkipAndArchiveReportActionPendingWhileAnAttributedRetryIsPending(string operation)
    {
        (DeadLetterDrainActor actor, InMemoryStateManager state, IDeadLetterReplayTransport transport) = CreateActor();
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));
        var retry = new DeadLetterActionRequest("tenant-a", ["message-a"], "operator-a") { ActionId = "action-retry" };
        (await actor.RetryAsync(retry)).State.ShouldBe("pending");
        var decision = new DeadLetterActionRequest("tenant-a", ["message-a"], "operator-a") { ActionId = "action-" + operation };

        DeadLetterActorActionResult refused = operation == "skip"
            ? await actor.SkipAsync(decision)
            : await actor.ArchiveAsync(decision);

        refused.Success.ShouldBeFalse();
        refused.ReasonCode.ShouldBe("action-pending");
        refused.OperationId.ShouldBeNull();
        Record(state, "message-a").State.ShouldBe(DeadLetterReplayState.ReplayRequested);
        state.CommittedState.Values.OfType<DeadLetterActionEvidence>().ShouldHaveSingleItem().Result.State.ShouldBe("pending");
        await transport.DidNotReceiveWithAnyArgs().DeliverAsync(default!, default);
    }

    /// <summary>Verifies a persisted replay request converges after reminder recovery.</summary>
    [Fact]
    public async Task ReminderRecoveryReplaysOriginalBytesAndMarksItemReplayed()
    {
        (DeadLetterDrainActor actor, InMemoryStateManager stateManager, IDeadLetterReplayTransport transport) = CreateActor();
        DeadLetterCaptureRequest capture = CaptureRequest("message-a", [1, 2, 3]);
        _ = await actor.CaptureAsync(capture);
        DeadLetterRecord record = stateManager.CommittedState[DeadLetterDrainActor.ItemStateName("message-a")]
            .ShouldBeOfType<DeadLetterRecord>();
        await stateManager.SetStateAsync(
            DeadLetterDrainActor.ItemStateName("message-a"),
            record with { State = DeadLetterReplayState.ReplayRequested });
        await stateManager.SaveStateAsync();

        await actor.ReceiveReminderAsync(DeadLetterDrainActor.ReplayReminderName, [], TimeSpan.Zero, TimeSpan.FromMinutes(1));

        await transport.Received(1).DeliverAsync(
            Arg.Is<byte[]>(body => body.SequenceEqual(new byte[] { 1, 2, 3 })),
            Arg.Any<CancellationToken>());
        DeadLetterRecord replayed = stateManager.CommittedState[DeadLetterDrainActor.ItemStateName("message-a")]
            .ShouldBeOfType<DeadLetterRecord>();
        replayed.State.ShouldBe(DeadLetterReplayState.Replayed);
        replayed.ReplayAttempts.ShouldBe(1);
        replayed.LastReasonCode.ShouldBe("target-acknowledged");
    }

    /// <summary>Verifies tenant mismatch is opaque and cannot mutate the retained item.</summary>
    [Fact]
    public async Task CrossTenantActionRevealsNothingAndDoesNotMutate()
    {
        (DeadLetterDrainActor actor, InMemoryStateManager stateManager, _) = CreateActor();
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));

        DeadLetterActorActionResult result = await actor.ArchiveAsync(
            new DeadLetterActionRequest("tenant-b", ["message-a"]));

        result.ShouldBe(new DeadLetterActorActionResult(false, "not-found"));
        stateManager.CommittedState[DeadLetterDrainActor.ItemStateName("message-a")]
            .ShouldBeOfType<DeadLetterRecord>()
            .State.ShouldBe(DeadLetterReplayState.Pending);
    }

    /// <summary>Verifies an unidentified envelope remains replay-ineligible but can be archived safely.</summary>
    [Fact]
    public async Task UnidentifiedEnvelopeCanBeListedAndArchivedInItsOpaqueScope()
    {
        (DeadLetterDrainActor actor, InMemoryStateManager stateManager, IDeadLetterReplayTransport transport) = CreateActor();
        byte[] body = [0xff, 0x00];
        string hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(body));
        _ = await actor.CaptureAsync(new DeadLetterCaptureRequest(
            new DeadLetterSafeIdentity("unidentified-123", null, null, null, null, null),
            "deadletter.work.events",
            body,
            hash,
            new DateTimeOffset(2026, 8, 28, 10, 0, 0, TimeSpan.Zero)));

        DeadLetterListResult list = await actor.ListAsync(new DeadLetterListRequest(
            DeadLetterSafeIdentity.UnidentifiedTenantId,
            10,
            0));
        DeadLetterActorActionResult retry = await actor.RetryAsync(new DeadLetterActionRequest(
            DeadLetterSafeIdentity.UnidentifiedTenantId,
            ["unidentified-123"]));
        DeadLetterActorActionResult archive = await actor.ArchiveAsync(new DeadLetterActionRequest(
            DeadLetterSafeIdentity.UnidentifiedTenantId,
            ["unidentified-123"]));

        list.Items.ShouldHaveSingleItem();
        retry.ShouldBe(new DeadLetterActorActionResult(false, "invalid-operation"));
        archive.ShouldBe(new DeadLetterActorActionResult(true, "operator-archive"));
        stateManager.CommittedState[DeadLetterDrainActor.ItemStateName("unidentified-123")]
            .ShouldBeOfType<DeadLetterRecord>()
            .State.ShouldBe(DeadLetterReplayState.Archived);
        await transport.DidNotReceiveWithAnyArgs().DeliverAsync(default!);
    }

    /// <summary>Verifies one failed replay cannot starve later requested items in the same drain.</summary>
    [Fact]
    public async Task FailedOldestReplayDoesNotStarveLaterRequestedItem()
    {
        (DeadLetterDrainActor actor, InMemoryStateManager stateManager, IDeadLetterReplayTransport transport) = CreateActor();
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));
        _ = await actor.CaptureAsync(CaptureRequest("message-b", [2]));
        await SetStateAsync(stateManager, "message-a", DeadLetterReplayState.ReplayRequested);
        await SetStateAsync(stateManager, "message-b", DeadLetterReplayState.ReplayRequested);
        _ = transport.DeliverAsync(Arg.Is<byte[]>(body => body.SequenceEqual(new byte[] { 1 })), Arg.Any<CancellationToken>())
            .Returns(_ => throw new HttpRequestException("unavailable"));

        await actor.ReceiveReminderAsync(DeadLetterDrainActor.ReplayReminderName, [], TimeSpan.Zero, TimeSpan.FromMinutes(1));

        await transport.Received(1).DeliverAsync(Arg.Is<byte[]>(body => body.SequenceEqual(new byte[] { 2 })), Arg.Any<CancellationToken>());
        Record(stateManager, "message-a").State.ShouldBe(DeadLetterReplayState.ReplayRequested);
        Record(stateManager, "message-b").State.ShouldBe(DeadLetterReplayState.Replayed);
    }

    /// <summary>Verifies durable replay intent is retained while reminder-registration failure propagates.</summary>
    [Fact]
    public async Task RetryPropagatesReminderRegistrationFailureAfterPersistingIntent()
    {
        ActorTimerManager timerManager = Substitute.For<ActorTimerManager>();
        _ = timerManager.RegisterReminderAsync(Arg.Any<ActorReminder>())
            .Returns(_ => throw new InvalidOperationException("scheduler unavailable"));
        (DeadLetterDrainActor actor, InMemoryStateManager stateManager, IDeadLetterReplayTransport transport) = CreateActor(timerManager);
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));

        _ = await Should.ThrowAsync<InvalidOperationException>(() => actor.RetryAsync(
            new DeadLetterActionRequest("tenant-a", ["message-a"])));

        Record(stateManager, "message-a").State.ShouldBe(DeadLetterReplayState.ReplayRequested);
    }

    /// <summary>Verifies a reminder recovers a persisted in-flight item and saturates attempt arithmetic.</summary>
    [Fact]
    public async Task ReminderNormalizesReplayingAndSaturatesAttemptCount()
    {
        (DeadLetterDrainActor actor, InMemoryStateManager stateManager, IDeadLetterReplayTransport transport) = CreateActor();
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));
        await SetStateAsync(stateManager, "message-a", DeadLetterReplayState.Replaying, int.MaxValue);

        await actor.ReceiveReminderAsync(DeadLetterDrainActor.ReplayReminderName, [], TimeSpan.Zero, TimeSpan.FromMinutes(1));

        await transport.Received(1).DeliverAsync(Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
        DeadLetterRecord record = Record(stateManager, "message-a");
        record.State.ShouldBe(DeadLetterReplayState.Replayed);
        record.ReplayAttempts.ShouldBe(int.MaxValue);
    }

    /// <summary>
    /// Verifies a permanently failing replay stops retrying once the attempt ceiling is reached.
    /// </summary>
    /// <remarks>
    /// Without a ceiling, a target that rejects the item forever re-delivers it every reminder period
    /// indefinitely. On exhaustion the item leaves the open backlog as archived and keeps both the exhaustion
    /// marker and the last failure reason, so an operator can still see why it stopped.
    /// </remarks>
    [Fact]
    public async Task PermanentlyFailingReplayStopsAtTheAttemptCeiling()
    {
        (DeadLetterDrainActor actor, InMemoryStateManager stateManager, IDeadLetterReplayTransport transport) =
            CreateActor(options: new EventStoreOperationsOptions { MaxReplayAttempts = 3 });
        _ = transport
            .DeliverAsync(Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException(new HttpRequestException(
                "rejected",
                null,
                System.Net.HttpStatusCode.BadRequest)));
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));

        _ = await actor.RetryAsync(new DeadLetterActionRequest("tenant-a", ["message-a"]));
        for (int attempt = 0; attempt < 5; attempt++)
        {
            await actor.ReceiveReminderAsync(
                DeadLetterDrainActor.ReplayReminderName,
                [],
                TimeSpan.Zero,
                TimeSpan.FromMinutes(1));
        }

        DeadLetterRecord record = Record(stateManager, "message-a");
        record.State.ShouldBe(DeadLetterReplayState.Archived);
        record.ReplayAttempts.ShouldBe(3);
        record.LastReasonCode.ShouldBe("replay-exhausted:target-invalid");
        await transport.Received(3).DeliverAsync(Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
        DeadLetterListResult open = await actor.ListAsync(new DeadLetterListRequest(null, 10, 0));
        open.TotalCount.ShouldBe(0);
    }

    /// <summary>Verifies real activation preserves requested intent and normalizes in-flight work before arming recovery.</summary>
    [Theory]
    [InlineData(DeadLetterReplayState.ReplayRequested, null)]
    [InlineData(DeadLetterReplayState.Replaying, "restart-recovery")]
    public async Task ActivationArmsRecoveryForPersistedReplayStates(
        DeadLetterReplayState state,
        string? expectedReason)
    {
        ActorTimerManager timerManager = Substitute.For<ActorTimerManager>();
        (DeadLetterDrainActor actor, InMemoryStateManager stateManager, IDeadLetterReplayTransport transport) = CreateActor(timerManager);
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));
        await SetStateAsync(stateManager, "message-a", state);

        await InvokeOnActivateAsync(actor);

        await timerManager.Received(1).RegisterReminderAsync(Arg.Is<ActorReminder>(value =>
            value.Name == DeadLetterDrainActor.ReplayReminderName));
        DeadLetterRecord record = Record(stateManager, "message-a");
        record.State.ShouldBe(DeadLetterReplayState.ReplayRequested);
        record.LastReasonCode.ShouldBe(expectedReason);
        await actor.ReceiveReminderAsync(DeadLetterDrainActor.ReplayReminderName, [], TimeSpan.Zero, TimeSpan.FromMinutes(1));
        await transport.Received(1).DeliverAsync(Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
        Record(stateManager, "message-a").State.ShouldBe(DeadLetterReplayState.Replayed);
    }

    /// <summary>Verifies activation fails retryably when durable recovery cannot arm its reminder.</summary>
    [Fact]
    public async Task ActivationPropagatesReminderRegistrationFailure()
    {
        ActorTimerManager timerManager = Substitute.For<ActorTimerManager>();
        _ = timerManager.RegisterReminderAsync(Arg.Any<ActorReminder>())
            .Returns(_ => throw new InvalidOperationException("scheduler unavailable"));
        (DeadLetterDrainActor actor, InMemoryStateManager stateManager, _) = CreateActor(timerManager);
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));
        await SetStateAsync(stateManager, "message-a", DeadLetterReplayState.ReplayRequested);

        _ = await Should.ThrowAsync<InvalidOperationException>(() => InvokeOnActivateAsync(actor));

        Record(stateManager, "message-a").State.ShouldBe(DeadLetterReplayState.ReplayRequested);
    }

    /// <summary>Verifies the raw-index cursor remains stable when an earlier item becomes terminal.</summary>
    [Fact]
    public async Task PaginationCursorSurvivesTerminalMutationBetweenPages()
    {
        (DeadLetterDrainActor actor, _, _) = CreateActor();
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));
        _ = await actor.CaptureAsync(CaptureRequest("message-b", [2]));
        _ = await actor.CaptureAsync(CaptureRequest("message-c", [3]));

        DeadLetterListResult first = await actor.ListAsync(new DeadLetterListRequest("tenant-a", 1, 0));
        _ = await actor.ArchiveAsync(new DeadLetterActionRequest("tenant-a", ["message-a"]));
        DeadLetterListResult second = await actor.ListAsync(new DeadLetterListRequest(
            "tenant-a",
            1,
            first.NextOffset.ShouldNotBeNull()));

        first.Items.ShouldHaveSingleItem().Identity.MessageId.ShouldBe("message-a");
        second.Items.ShouldHaveSingleItem().Identity.MessageId.ShouldBe("message-b");
    }

    /// <summary>Verifies extreme cursors and unknown future states fail closed without overflow.</summary>
    [Fact]
    public async Task ExtremeCursorAndUnknownStateFailClosed()
    {
        (DeadLetterDrainActor actor, InMemoryStateManager stateManager, _) = CreateActor();
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));
        DeadLetterListResult result = await actor.ListAsync(new DeadLetterListRequest("tenant-a", 500, int.MaxValue));
        result.Items.ShouldBeEmpty();
        result.NextOffset.ShouldBeNull();

        await SetStateAsync(stateManager, "message-a", (DeadLetterReplayState)int.MaxValue);

        _ = await Should.ThrowAsync<InvalidOperationException>(() => actor.ListAsync(new DeadLetterListRequest("tenant-a", 500, 0)));
        (await actor.ListAsync(new DeadLetterListRequest("tenant-b", 500, 0))).TotalCount.ShouldBe(0);
        DeadLetterActorActionResult action = await actor.ArchiveAsync(
            new DeadLetterActionRequest("tenant-a", ["message-a"]));

        action.ShouldBe(new DeadLetterActorActionResult(false, "not-found"));
    }

    /// <summary>Verifies a tenant-filtered list cannot replace the global backlog observation.</summary>
    [Fact]
    public async Task TenantFilteredListDoesNotOverwriteGlobalBacklogObservation()
    {
        var telemetry = new EventStoreOperationsTelemetry(s_services.GetRequiredService<IMeterFactory>(), TimeProvider.System, Options.Create(new EventStoreOperationsOptions()));
        (DeadLetterDrainActor actor, _, _) = CreateActor(telemetry: telemetry);
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));
        DeadLetterCaptureRequest second = CaptureRequest("message-b", [2]);
        _ = await actor.CaptureAsync(second with
        {
            Identity = second.Identity with { TenantId = "tenant-b" },
        });

        _ = await actor.ListAsync(new DeadLetterListRequest("tenant-a", 10, 0));

        telemetry.CurrentBacklog.Count.ShouldBe(2);
    }

    /// <summary>
    /// Verifies an operator retry after a fixed target gets a fresh attempt budget instead of inheriting the
    /// outage's attempts.
    /// </summary>
    /// <remarks>
    /// The ceiling exists to stop an item being re-delivered every reminder period forever. Carrying the counter
    /// across an explicit retry turns it into a lifetime cap: an item that burned its budget while the target was
    /// down would be archived on the first delivery after the fix, so the triage-fix-retry loop the operator
    /// surface exists for could never complete.
    /// </remarks>
    [Fact]
    public async Task OperatorRetryRestartsTheReplayAttemptBudget()
    {
        (DeadLetterDrainActor actor, InMemoryStateManager stateManager, IDeadLetterReplayTransport transport) =
            CreateActor(options: new EventStoreOperationsOptions { MaxReplayAttempts = 2 });
        _ = transport
            .DeliverAsync(Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException(new HttpRequestException("down")));
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));
        _ = await actor.RetryAsync(new DeadLetterActionRequest("tenant-a", ["message-a"]));

        Record(stateManager, "message-a").ReplayAttempts.ShouldBe(1);

        transport.ClearSubstitute(ClearOptions.ReturnValues);
        _ = await actor.RetryAsync(new DeadLetterActionRequest("tenant-a", ["message-a"]));

        DeadLetterRecord record = Record(stateManager, "message-a");
        record.State.ShouldBe(DeadLetterReplayState.Replayed);
        record.ReplayAttempts.ShouldBe(1);
    }

    /// <summary>
    /// Verifies an item archived by replay exhaustion can be retried again, while one an operator archived
    /// deliberately cannot.
    /// </summary>
    /// <remarks>
    /// Exhaustion is an automatic outcome of a failing target, so it must be reversible once the target is fixed;
    /// a skip or archive is an operator decision, and re-opening it would undo that decision.
    /// </remarks>
    [Fact]
    public async Task ExhaustedItemIsRetryableButOperatorArchivedItemIsNot()
    {
        (DeadLetterDrainActor actor, InMemoryStateManager stateManager, IDeadLetterReplayTransport transport) =
            CreateActor(options: new EventStoreOperationsOptions { MaxReplayAttempts = 1 });
        _ = transport
            .DeliverAsync(Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException(new HttpRequestException("down")));
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));
        _ = await actor.CaptureAsync(CaptureRequest("message-b", [2]));
        _ = await actor.RetryAsync(new DeadLetterActionRequest("tenant-a", ["message-a"]));
        _ = await actor.ArchiveAsync(new DeadLetterActionRequest("tenant-a", ["message-b"]));

        Record(stateManager, "message-a").LastReasonCode.ShouldStartWith(DeadLetterDrainActor.ReplayExhaustedPrefix);

        transport.ClearSubstitute(ClearOptions.ReturnValues);
        DeadLetterActorActionResult exhausted = await actor.RetryAsync(
            new DeadLetterActionRequest("tenant-a", ["message-a"]));
        DeadLetterActorActionResult archived = await actor.RetryAsync(
            new DeadLetterActionRequest("tenant-a", ["message-b"]));

        exhausted.Success.ShouldBeTrue();
        Record(stateManager, "message-a").State.ShouldBe(DeadLetterReplayState.Replayed);
        archived.Success.ShouldBeFalse();
        archived.ReasonCode.ShouldBe("not-found");
        Record(stateManager, "message-b").State.ShouldBe(DeadLetterReplayState.Archived);
    }

    /// <summary>
    /// Verifies the continuation cursor points at an entry the same request would actually return.
    /// </summary>
    /// <remarks>
    /// The cursor is a raw index position, and the index keeps terminal and other-tenant entries. Deriving it
    /// from the position where the page filled hands the operator a token whose page is empty.
    /// </remarks>
    [Fact]
    public async Task ContinuationCursorSkipsNonMatchingTailAndIsAbsentWhenNoneRemain()
    {
        (DeadLetterDrainActor actor, _, _) = CreateActor();
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));
        _ = await actor.CaptureAsync(CaptureRequest("message-b", [2]));
        _ = await actor.ArchiveAsync(new DeadLetterActionRequest("tenant-a", ["message-b"]));

        DeadLetterListResult exhaustedTail = await actor.ListAsync(new DeadLetterListRequest(null, 1, 0));

        exhaustedTail.Items.ShouldHaveSingleItem().Identity.MessageId.ShouldBe("message-a");
        exhaustedTail.NextOffset.ShouldBeNull();

        _ = await actor.CaptureAsync(CaptureRequest("message-c", [3]));
        DeadLetterListResult withTail = await actor.ListAsync(new DeadLetterListRequest(null, 1, 0));

        withTail.NextOffset.ShouldNotBeNull();
        DeadLetterListResult next = await actor.ListAsync(
            new DeadLetterListRequest(null, 1, withTail.NextOffset!.Value));
        next.Items.ShouldHaveSingleItem().Identity.MessageId.ShouldBe("message-c");
    }

    /// <summary>Verifies the actor rejects a page size above the configured list bound.</summary>
    [Fact]
    public async Task ListRejectsPageSizeAboveConfiguredBound()
    {
        (DeadLetterDrainActor actor, _, _) = CreateActor(
            options: new EventStoreOperationsOptions { MaxListItems = 5 });

        _ = await Should.ThrowAsync<ArgumentOutOfRangeException>(
            () => actor.ListAsync(new DeadLetterListRequest(null, 6, 0)));
        _ = await actor.ListAsync(new DeadLetterListRequest(null, 5, 0));
    }

    [Fact]
    public async Task MissingIndexedRecordMakesListEvidenceUnavailable()
    {
        (DeadLetterDrainActor actor, InMemoryStateManager state, _) = CreateActor();
        _ = await actor.CaptureAsync(CaptureRequest("message-a", [1]));
        _ = await state.TryRemoveStateAsync(DeadLetterDrainActor.ItemStateName("message-a"));
        await state.SaveStateAsync();

        _ = await Should.ThrowAsync<InvalidOperationException>(() => actor.ListAsync(new DeadLetterListRequest("tenant-a", 1, 0)));
    }

    /// <summary>
    /// Verifies a delivery the actor can never retain is reported, not thrown, and retains nothing.
    /// </summary>
    /// <remarks>
    /// A Dapr actor proxy does not carry the remote exception type, so an exception could not tell the capture
    /// endpoint whether redelivery might succeed. The endpoint must acknowledge this outcome: the sidecar's
    /// inbound retry budget is finite and the dead-letter topic has no onward destination, so spending it on a
    /// rejection these exact bytes always produce only delays the same loss.
    /// </remarks>
    [Fact]
    public async Task CaptureReportsUnretainableInsteadOfThrowing()
    {
        (DeadLetterDrainActor actor, InMemoryStateManager stateManager, _) = CreateActor();
        DeadLetterCaptureRequest valid = CaptureRequest("message-a", [1, 2, 3]);
        var tampered = valid with { Body = [9, 9, 9] };

        DeadLetterCaptureResult result = await actor.CaptureAsync(tampered);

        result.Outcome.ShouldBe(DeadLetterCaptureOutcome.Unretainable);
        stateManager.CommittedState.ShouldBeEmpty();
    }

    private static DeadLetterCaptureRequest CaptureRequest(string messageId, byte[] body)
    {
        string hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(body));
        return new DeadLetterCaptureRequest(
            new DeadLetterSafeIdentity(messageId, "tenant-a", "work", "work-a", "correlation-a", "WorkItemCreated"),
            "deadletter.work.events",
            body,
            hash,
            new DateTimeOffset(2026, 8, 28, 10, 0, 0, TimeSpan.Zero));
    }

    private static (DeadLetterDrainActor Actor, InMemoryStateManager StateManager, IDeadLetterReplayTransport Transport) CreateActor(
        ActorTimerManager? timerManager = null,
        EventStoreOperationsTelemetry? telemetry = null,
        EventStoreOperationsOptions? options = null,
        string actorId = "deadletter.work.events",
        IDeadLetterReplayTransport? transport = null)
    {
        var stateManager = new InMemoryStateManager();
        timerManager ??= Substitute.For<ActorTimerManager>();
        var host = ActorHost.CreateForTest<DeadLetterDrainActor>(new ActorTestOptions
        {
            ActorId = new ActorId(actorId),
            TimerManager = timerManager,
        });
        transport ??= Substitute.For<IDeadLetterReplayTransport>();
        telemetry ??= new EventStoreOperationsTelemetry(s_services.GetRequiredService<IMeterFactory>(), TimeProvider.System, Options.Create(options ?? new EventStoreOperationsOptions()));
        var actor = new DeadLetterDrainActor(
            host,
            transport,
            telemetry,
            Options.Create(options ?? new EventStoreOperationsOptions()));
        s_stateManagerProperty.SetValue(actor, stateManager);
        return (actor, stateManager, transport);
    }

    private static Task InvokeOnActivateAsync(DeadLetterDrainActor actor)
    {
        MethodInfo method = typeof(DeadLetterDrainActor)
            .GetMethod("OnActivateAsync", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("DeadLetterDrainActor.OnActivateAsync was not found.");
        return (Task)method.Invoke(actor, null)!;
    }

    private static DeadLetterRecord Record(InMemoryStateManager stateManager, string messageId)
        => stateManager.CommittedState[DeadLetterDrainActor.ItemStateName(messageId)]
            .ShouldBeOfType<DeadLetterRecord>();

    private static async Task SetStateAsync(
        InMemoryStateManager stateManager,
        string messageId,
        DeadLetterReplayState state,
        int? replayAttempts = null)
    {
        DeadLetterRecord record = Record(stateManager, messageId);
        await stateManager.SetStateAsync(
            DeadLetterDrainActor.ItemStateName(messageId),
            record with
            {
                State = state,
                ReplayAttempts = replayAttempts ?? record.ReplayAttempts,
            });
        await stateManager.SaveStateAsync();
    }
}
