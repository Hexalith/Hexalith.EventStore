using System.Diagnostics.Metrics;
using System.Reflection;
using System.Security.Cryptography;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Actors.Runtime;

using Hexalith.EventStore.Client.Subscriptions;
using Hexalith.EventStore.Operations.Actors;
using Hexalith.EventStore.Operations.Configuration;
using Hexalith.EventStore.Operations.Models;
using Hexalith.EventStore.Operations.Replay;
using Hexalith.EventStore.Operations.Telemetry;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NSubstitute;
using NSubstitute.ClearExtensions;

using Shouldly;

namespace Hexalith.EventStore.Operations.Tests;

/// <summary>
/// Verifies bounded-cost count and list scans, mutation consistency, and legacy index fallback on <see cref="DeadLetterDrainActor"/>.
/// </summary>
public sealed class DeadLetterBoundedScanTests
{
    private static readonly DateTimeOffset s_baseTime = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);
    private static readonly ServiceProvider s_services = new ServiceCollection().AddMetrics().BuildServiceProvider();

    private static readonly PropertyInfo s_stateManagerProperty = typeof(Actor)
        .GetProperty("StateManager", BindingFlags.Public | BindingFlags.Instance)
        ?? throw new InvalidOperationException("Dapr Actor.StateManager property was not found.");

    /// <summary>
    /// Verifies global and tenant-scoped counts over a large retained index execute with zero full-record reads.
    /// </summary>
    [Fact]
    public async Task CountExecutesInZeroFullRecordReadsAcrossLargeMultiTenantIndex()
    {
        (DeadLetterDrainActor actor, CountingActorStateManager state, _, _) = CreateActor();
        await PopulateLargeIndexAsync(actor);

        state.ResetReadCounts();
        DeadLetterCountResult global = await actor.CountAsync(new DeadLetterCountRequest(null));
        state.CountReadsOf<DeadLetterRecord>().ShouldBe(0);
        state.CountReadsOf<DeadLetterIndex>().ShouldBe(1);
        global.TotalCount.ShouldBe(100);
        global.OldestFailureAt.ShouldBe(s_baseTime.AddMinutes(-30));

        state.ResetReadCounts();
        DeadLetterCountResult tenantA = await actor.CountAsync(new DeadLetterCountRequest("tenant-a"));
        state.CountReadsOf<DeadLetterRecord>().ShouldBe(0);
        state.CountReadsOf<DeadLetterIndex>().ShouldBe(1);
        tenantA.TotalCount.ShouldBe(40);
        tenantA.OldestFailureAt.ShouldBe(s_baseTime.AddMinutes(80));

        state.ResetReadCounts();
        DeadLetterCountResult tenantB = await actor.CountAsync(new DeadLetterCountRequest("tenant-b"));
        state.CountReadsOf<DeadLetterRecord>().ShouldBe(0);
        state.CountReadsOf<DeadLetterIndex>().ShouldBe(1);
        tenantB.TotalCount.ShouldBe(40);
        tenantB.OldestFailureAt.ShouldBe(s_baseTime.AddMinutes(-30));

        state.ResetReadCounts();
        DeadLetterCountResult unidentified = await actor.CountAsync(
            new DeadLetterCountRequest(DeadLetterSafeIdentity.UnidentifiedTenantId));
        state.CountReadsOf<DeadLetterRecord>().ShouldBe(0);
        state.CountReadsOf<DeadLetterIndex>().ShouldBe(1);
        unidentified.TotalCount.ShouldBe(20);
        unidentified.OldestFailureAt.ShouldBe(s_baseTime.AddMinutes(140));

        state.ResetReadCounts();
        DeadLetterCountResult emptyTenant = await actor.CountAsync(new DeadLetterCountRequest("tenant-empty"));
        state.CountReadsOf<DeadLetterRecord>().ShouldBe(0);
        state.CountReadsOf<DeadLetterIndex>().ShouldBe(1);
        emptyTenant.TotalCount.ShouldBe(0);
        emptyTenant.OldestFailureAt.ShouldBeNull();
    }

    /// <summary>
    /// Verifies listing a small page over a large retained index reads at most the requested page of full records.
    /// </summary>
    [Fact]
    public async Task ListBoundsFullRecordReadsToRequestedPageAcrossLargeIndex()
    {
        (DeadLetterDrainActor actor, CountingActorStateManager state, _, _) = CreateActor();
        await PopulateLargeIndexAsync(actor);

        state.ResetReadCounts();
        DeadLetterListResult page1 = await actor.ListAsync(new DeadLetterListRequest("tenant-a", 10, 0));
        state.CountReadsOf<DeadLetterRecord>().ShouldBe(10);
        state.CountReadsOf<DeadLetterIndex>().ShouldBe(1);
        page1.Items.Count.ShouldBe(10);
        page1.TotalCount.ShouldBe(40);
        page1.OldestFailureAt.ShouldBe(s_baseTime.AddMinutes(80));
        page1.NextOffset.ShouldBe(90);
        page1.Items.Select(static item => item.Identity.MessageId)
            .ShouldBe(Enumerable.Range(80, 10).Select(static i => $"msg-{i:D3}"));

        state.ResetReadCounts();
        DeadLetterListResult page2 = await actor.ListAsync(
            new DeadLetterListRequest("tenant-a", 10, page1.NextOffset!.Value));
        state.CountReadsOf<DeadLetterRecord>().ShouldBe(10);
        state.CountReadsOf<DeadLetterIndex>().ShouldBe(1);
        page2.Items.Count.ShouldBe(10);
        page2.TotalCount.ShouldBe(40);
        page2.OldestFailureAt.ShouldBe(s_baseTime.AddMinutes(80));
        page2.NextOffset.ShouldBe(100);
        page2.Items.Select(static item => item.Identity.MessageId)
            .ShouldBe(Enumerable.Range(90, 10).Select(static i => $"msg-{i:D3}"));

        state.ResetReadCounts();
        DeadLetterListResult pastEnd = await actor.ListAsync(new DeadLetterListRequest("tenant-a", 10, 500));
        state.CountReadsOf<DeadLetterRecord>().ShouldBe(0);
        state.CountReadsOf<DeadLetterIndex>().ShouldBe(1);
        pastEnd.Items.ShouldBeEmpty();
        pastEnd.TotalCount.ShouldBe(40);
        pastEnd.OldestFailureAt.ShouldBe(s_baseTime.AddMinutes(80));
        pastEnd.NextOffset.ShouldBeNull();
    }

    /// <summary>
    /// Verifies every lifecycle mutation keeps counts, oldest failure timestamps, and backlog telemetry exact.
    /// </summary>
    [Fact]
    public async Task EveryMutationKeepsCountsOldestFailureAndTelemetryExact()
    {
        (DeadLetterDrainActor actor, CountingActorStateManager state, IDeadLetterReplayTransport transport, EventStoreOperationsTelemetry telemetry) =
            CreateActor(options: new EventStoreOperationsOptions { MaxReplayAttempts = 2 });

        DateTimeOffset t1Failure = s_baseTime.AddMinutes(-10);
        DateTimeOffset t1Captured = s_baseTime;
        DateTimeOffset t2Captured = s_baseTime.AddMinutes(5);
        DateTimeOffset t3Captured = s_baseTime.AddMinutes(10);
        DateTimeOffset t4Captured = s_baseTime.AddMinutes(15);

        _ = await actor.CaptureAsync(CaptureRequest("m1", "tenant-a", t1Captured, firstFailure: t1Failure));
        _ = await actor.CaptureAsync(CaptureRequest("m2", "tenant-a", t2Captured));
        _ = await actor.CaptureAsync(CaptureRequest("m3", "tenant-a", t3Captured));
        _ = await actor.CaptureAsync(CaptureRequest("m4", "tenant-b", t4Captured));

        await AssertCountAsync(actor, state, null, 4, t1Failure);
        await AssertCountAsync(actor, state, "tenant-a", 3, t1Failure);
        await AssertCountAsync(actor, state, "tenant-b", 1, t4Captured);
        telemetry.CurrentBacklog.Count.ShouldBe(4);

        // Skip m1 -> oldest failure advances from t1Failure to t2Captured.
        (await actor.SkipAsync(new DeadLetterActionRequest("tenant-a", ["m1"]))).Success.ShouldBeTrue();
        await AssertCountAsync(actor, state, null, 3, t2Captured);
        await AssertCountAsync(actor, state, "tenant-a", 2, t2Captured);
        telemetry.CurrentBacklog.Count.ShouldBe(3);

        // Archive m2 -> oldest failure advances to t3Captured.
        (await actor.ArchiveAsync(new DeadLetterActionRequest("tenant-a", ["m2"]))).Success.ShouldBeTrue();
        await AssertCountAsync(actor, state, null, 2, t3Captured);
        await AssertCountAsync(actor, state, "tenant-a", 1, t3Captured);
        telemetry.CurrentBacklog.Count.ShouldBe(2);

        // Attributed retry on m3 stays open while pending.
        var attributedRetry = new DeadLetterActionRequest("tenant-a", ["m3"], "operator-a") { ActionId = "retry-m3" };
        (await actor.RetryAsync(attributedRetry)).State.ShouldBe("pending");
        await AssertCountAsync(actor, state, null, 2, t3Captured);
        await AssertCountAsync(actor, state, "tenant-a", 1, t3Captured);
        telemetry.CurrentBacklog.Count.ShouldBe(2);

        // Replay completion removes m3 from open backlog; oldest advances to t4Captured.
        await actor.ReceiveReminderAsync(DeadLetterDrainActor.ReplayReminderName, [], TimeSpan.Zero, TimeSpan.FromMinutes(1));
        await AssertCountAsync(actor, state, null, 1, t4Captured);
        await AssertCountAsync(actor, state, "tenant-a", 0, null);
        await AssertCountAsync(actor, state, "tenant-b", 1, t4Captured);
        telemetry.CurrentBacklog.Count.ShouldBe(1);

        // Replay exhaustion archives m4 and clears open backlog.
        _ = transport
            .DeliverAsync(Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException(new HttpRequestException("unavailable")));
        var exhaustRetry = new DeadLetterActionRequest("tenant-b", ["m4"], "operator-b") { ActionId = "retry-m4-exhaust" };
        (await actor.RetryAsync(exhaustRetry)).State.ShouldBe("pending");
        await actor.ReceiveReminderAsync(DeadLetterDrainActor.ReplayReminderName, [], TimeSpan.Zero, TimeSpan.FromMinutes(1));
        await AssertCountAsync(actor, state, "tenant-b", 1, t4Captured);
        await actor.ReceiveReminderAsync(DeadLetterDrainActor.ReplayReminderName, [], TimeSpan.Zero, TimeSpan.FromMinutes(1));
        await AssertCountAsync(actor, state, null, 0, null);
        await AssertCountAsync(actor, state, "tenant-b", 0, null);
        telemetry.CurrentBacklog.Count.ShouldBe(0);

        // Re-opening an exhausted item via attributed retry restores it to the open backlog immediately.
        transport.ClearSubstitute(ClearOptions.ReturnValues);
        var reopenRetry = new DeadLetterActionRequest("tenant-b", ["m4"], "operator-b") { ActionId = "retry-m4-reopen" };
        (await actor.RetryAsync(reopenRetry)).State.ShouldBe("pending");
        await AssertCountAsync(actor, state, null, 1, t4Captured);
        await AssertCountAsync(actor, state, "tenant-b", 1, t4Captured);
        telemetry.CurrentBacklog.Count.ShouldBe(1);

        // Completing the reopened replay clears the backlog again.
        await actor.ReceiveReminderAsync(DeadLetterDrainActor.ReplayReminderName, [], TimeSpan.Zero, TimeSpan.FromMinutes(1));
        await AssertCountAsync(actor, state, null, 0, null);
        telemetry.CurrentBacklog.Count.ShouldBe(0);
    }

    /// <summary>
    /// Verifies legacy persisted state without lightweight index entries transparently falls back to scanning
    /// and upgrades cleanly on subsequent mutations.
    /// </summary>
    [Fact]
    public async Task LegacyPersistedIndexWithoutEntriesFallsBackToScanAndUpgradesOnMutation()
    {
        (DeadLetterDrainActor actor, CountingActorStateManager state, _, _) = CreateActor();

        DateTimeOffset failureA = s_baseTime.AddMinutes(-20);
        DateTimeOffset capturedA1 = s_baseTime;
        DateTimeOffset capturedA2 = s_baseTime.AddMinutes(5);
        DateTimeOffset capturedB = s_baseTime.AddMinutes(2);

        await SeedLegacyRecordAsync(state, "legacy-1", "tenant-a", capturedA1, DeadLetterReplayState.Pending, failureA);
        await SeedLegacyRecordAsync(state, "legacy-2", "tenant-a", capturedA2, DeadLetterReplayState.Archived);
        await SeedLegacyRecordAsync(state, "legacy-3", "tenant-b", capturedB, DeadLetterReplayState.Pending);
        await state.SetStateAsync(
            DeadLetterDrainActor.IndexStateName,
            new DeadLetterIndex(["legacy-1", "legacy-2", "legacy-3"]) { Entries = null });
        await state.SaveStateAsync();

        state.ResetReadCounts();
        DeadLetterCountResult global = await actor.CountAsync(new DeadLetterCountRequest(null));
        global.TotalCount.ShouldBe(2);
        global.OldestFailureAt.ShouldBe(failureA);
        state.CountReadsOf<DeadLetterRecord>().ShouldBe(3);

        state.ResetReadCounts();
        DeadLetterCountResult tenantB = await actor.CountAsync(new DeadLetterCountRequest("tenant-b"));
        tenantB.TotalCount.ShouldBe(1);
        tenantB.OldestFailureAt.ShouldBe(capturedB);

        state.ResetReadCounts();
        DeadLetterListResult listA = await actor.ListAsync(new DeadLetterListRequest("tenant-a", 10, 0));
        listA.TotalCount.ShouldBe(1);
        listA.OldestFailureAt.ShouldBe(failureA);
        listA.Items.ShouldHaveSingleItem().Identity.MessageId.ShouldBe("legacy-1");
        listA.NextOffset.ShouldBeNull();

        // First mutation upgrades the persisted index with lightweight metadata.
        DateTimeOffset capturedNew = s_baseTime.AddMinutes(20);
        (await actor.CaptureAsync(CaptureRequest("new-4", "tenant-a", capturedNew))).Outcome
            .ShouldBe(DeadLetterCaptureOutcome.Captured);

        DeadLetterIndex upgraded = state.CommittedState[DeadLetterDrainActor.IndexStateName]
            .ShouldBeOfType<DeadLetterIndex>();
        upgraded.Entries.ShouldNotBeNull().Count.ShouldBe(4);

        state.ResetReadCounts();
        DeadLetterCountResult afterUpgrade = await actor.CountAsync(new DeadLetterCountRequest("tenant-a"));
        state.CountReadsOf<DeadLetterRecord>().ShouldBe(0);
        afterUpgrade.TotalCount.ShouldBe(2);
        afterUpgrade.OldestFailureAt.ShouldBe(failureA);
    }

    /// <summary>
    /// Verifies legacy persisted state with a missing indexed record still fails closed on count and list.
    /// </summary>
    [Fact]
    public async Task LegacyPersistedIndexWithMissingRecordFailsClosed()
    {
        (DeadLetterDrainActor actor, CountingActorStateManager state, _, _) = CreateActor();
        await state.SetStateAsync(
            DeadLetterDrainActor.IndexStateName,
            new DeadLetterIndex(["missing-1"]) { Entries = null });
        await state.SaveStateAsync();

        _ = await Should.ThrowAsync<InvalidOperationException>(() => actor.CountAsync(new DeadLetterCountRequest("tenant-a")));
        _ = await Should.ThrowAsync<InvalidOperationException>(() => actor.ListAsync(new DeadLetterListRequest("tenant-a", 10, 0)));
    }

    /// <summary>
    /// Verifies startup backlog reconciliation activates the actor through <see cref="IDeadLetterDrainActor.CountAsync"/>
    /// instead of scanning a list page.
    /// </summary>
    [Fact]
    public async Task BacklogReconcilerActivatesActorViaCountAsync()
    {
        IDeadLetterDrainActor actor = Substitute.For<IDeadLetterDrainActor>();
        _ = actor.CountAsync(Arg.Any<DeadLetterCountRequest>()).Returns(new DeadLetterCountResult(0));
        IActorProxyFactory proxyFactory = Substitute.For<IActorProxyFactory>();
        _ = proxyFactory.CreateActorProxy<IDeadLetterDrainActor>(Arg.Any<ActorId>(), Arg.Any<string>()).Returns(actor);

        using var reconciler = new DeadLetterBacklogReconciler(
            proxyFactory,
            Options.Create(new EventStoreOperationsOptions()));
        await reconciler.StartAsync(TestContext.Current.CancellationToken);
        await (reconciler.ExecuteTask ?? Task.CompletedTask);
        await reconciler.StopAsync(TestContext.Current.CancellationToken);

        _ = await actor.Received(1).CountAsync(new DeadLetterCountRequest(null));
        _ = await actor.DidNotReceiveWithAnyArgs().ListAsync(default!);
    }

    /// <summary>A slow primary activation must not hide another drain's retained backlog.</summary>
    [Fact]
    public async Task ReconcileEachTopicIndependentlyAndPreserveBothGauges()
    {
        const string work = "deadletter.work.events";
        const string tree = "deadletter.work-tree.events";
        var options = Options.Create(new EventStoreOperationsOptions
        {
            IsolatedSubscriberRecovery = true,
            AdditionalSubscriberDomains = ["work-tree"],
        });
        using var services = new ServiceCollection().AddMetrics().BuildServiceProvider();
        var meters = services.GetRequiredService<IMeterFactory>();
        var telemetry = new EventStoreOperationsTelemetry(meters, TimeProvider.System, options);
        var counts = new System.Collections.Concurrent.ConcurrentDictionary<string, long>();
        var ages = new System.Collections.Concurrent.ConcurrentDictionary<string, double>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, active) =>
        {
            if (ReferenceEquals(instrument.Meter.Scope, meters) && instrument.Name.Contains(".backlog.", StringComparison.Ordinal))
            {
                active.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) => counts[Topic(tags)] = value);
        listener.SetMeasurementEventCallback<double>((_, value, tags, _) => ages[Topic(tags)] = value);
        listener.Start();

        var pending = new TaskCompletionSource<DeadLetterCountResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var activated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var primary = Substitute.For<IDeadLetterDrainActor>();
        var additional = Substitute.For<IDeadLetterDrainActor>();
        primary.CountAsync(Arg.Any<DeadLetterCountRequest>()).Returns(pending.Task);
        additional.CountAsync(Arg.Any<DeadLetterCountRequest>()).Returns(_ =>
        {
            telemetry.SetBacklog(tree, 2, DateTimeOffset.UtcNow.AddMinutes(-2));
            activated.TrySetResult();
            return new DeadLetterCountResult(2);
        });
        var proxies = Substitute.For<IActorProxyFactory>();
        proxies.CreateActorProxy<IDeadLetterDrainActor>(Arg.Is<ActorId>(id => id.GetId() == work), DeadLetterDrainActor.ActorTypeName)
            .Returns(primary);
        proxies.CreateActorProxy<IDeadLetterDrainActor>(Arg.Is<ActorId>(id => id.GetId() == tree), DeadLetterDrainActor.ActorTypeName)
            .Returns(additional);
        using var reconciler = new DeadLetterBacklogReconciler(proxies, options);
        await reconciler.StartAsync(TestContext.Current.CancellationToken);
        await activated.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        telemetry.SetBacklog(work, 1, DateTimeOffset.UtcNow.AddMinutes(-1));
        pending.SetResult(new DeadLetterCountResult(1));
        await reconciler.ExecuteTask.ShouldNotBeNull();
        await reconciler.StopAsync(TestContext.Current.CancellationToken);
        _ = await primary.Received(1).CountAsync(new DeadLetterCountRequest(null));
        listener.RecordObservableInstruments();
        counts[work].ShouldBe(1);
        ages[work].ShouldBeGreaterThanOrEqualTo(60);
        counts[tree].ShouldBe(2);
        ages[tree].ShouldBeGreaterThanOrEqualTo(120);

        telemetry.SetBacklog(work, 0, null);
        counts.Clear();
        ages.Clear();
        listener.RecordObservableInstruments();
        counts[work].ShouldBe(0);
        ages[work].ShouldBe(0);
        counts[tree].ShouldBe(2);
        ages[tree].ShouldBeGreaterThanOrEqualTo(120);

        static string Topic(ReadOnlySpan<KeyValuePair<string, object?>> tags)
            => (string)tags.ToArray().Single(tag => tag.Key == "topic").Value!;
    }

    /// <summary>
    /// Populates 160 retained records across multiple tenants and lifecycle states:
    /// 0..39 tenant-a Archived (40 terminal), 40..59 tenant-b Replayed (20 terminal),
    /// 60..79 tenant-b Pending (20 open), 80..119 tenant-a Pending (40 open),
    /// 120..139 tenant-b ReplayRequested (20 open), and 140..159 unidentified Pending (20 open).
    /// Totals: 60 terminal + 100 open (40 tenant-a, 40 tenant-b, 20 unidentified).
    /// </summary>
    private static async Task PopulateLargeIndexAsync(DeadLetterDrainActor actor)
    {
        // 0..39: tenant-a captured then archived (40 terminal)
        for (int i = 0; i < 40; i++)
        {
            string id = $"msg-{i:D3}";
            _ = await actor.CaptureAsync(CaptureRequest(id, "tenant-a", s_baseTime.AddMinutes(i)));
            _ = await actor.ArchiveAsync(new DeadLetterActionRequest("tenant-a", [id]));
        }

        // 40..59: tenant-b captured then replayed (20 terminal)
        for (int i = 40; i < 60; i++)
        {
            string id = $"msg-{i:D3}";
            _ = await actor.CaptureAsync(CaptureRequest(id, "tenant-b", s_baseTime.AddMinutes(i)));
            _ = await actor.RetryAsync(new DeadLetterActionRequest("tenant-b", [id]));
        }

        // 60..79: tenant-b Pending (20 open; msg-065 carries an earlier FirstFailure at baseTime - 30 min)
        for (int i = 60; i < 80; i++)
        {
            string id = $"msg-{i:D3}";
            DateTimeOffset? firstFailure = i == 65 ? s_baseTime.AddMinutes(-30) : null;
            _ = await actor.CaptureAsync(CaptureRequest(id, "tenant-b", s_baseTime.AddMinutes(i), firstFailure));
        }

        // 80..119: tenant-a Pending (40 open; oldest failure at baseTime + 80 min)
        for (int i = 80; i < 120; i++)
        {
            string id = $"msg-{i:D3}";
            _ = await actor.CaptureAsync(CaptureRequest(id, "tenant-a", s_baseTime.AddMinutes(i)));
        }

        // 120..139: tenant-b ReplayRequested (20 open via attributed retry so it stays ReplayRequested)
        for (int i = 120; i < 140; i++)
        {
            string id = $"msg-{i:D3}";
            _ = await actor.CaptureAsync(CaptureRequest(id, "tenant-b", s_baseTime.AddMinutes(i)));
            _ = await actor.RetryAsync(new DeadLetterActionRequest("tenant-b", [id], "operator-b") { ActionId = $"retry-{id}" });
        }

        // 140..159: unidentified Pending (20 open; oldest failure at baseTime + 140 min)
        for (int i = 140; i < 160; i++)
        {
            string id = $"msg-{i:D3}";
            _ = await actor.CaptureAsync(CaptureRequest(id, null, s_baseTime.AddMinutes(i)));
        }
    }

    private static async Task AssertCountAsync(
        DeadLetterDrainActor actor,
        CountingActorStateManager state,
        string? tenantId,
        int expectedCount,
        DateTimeOffset? expectedOldestFailure)
    {
        state.ResetReadCounts();
        DeadLetterCountResult result = await actor.CountAsync(new DeadLetterCountRequest(tenantId));
        state.CountReadsOf<DeadLetterRecord>().ShouldBe(0);
        state.CountReadsOf<DeadLetterIndex>().ShouldBe(1);
        result.TotalCount.ShouldBe(expectedCount);
        result.OldestFailureAt.ShouldBe(expectedOldestFailure);
    }

    private static DeadLetterCaptureRequest CaptureRequest(
        string messageId,
        string? tenantId,
        DateTimeOffset capturedAtUtc,
        DateTimeOffset? firstFailure = null)
    {
        byte[] body = [1, 2, 3, (byte)(messageId.Length % 251)];
        string hash = Convert.ToHexStringLower(SHA256.HashData(body));
        DeadLetterSafeIdentity identity = tenantId is null
            ? new DeadLetterSafeIdentity(messageId, null, null, null, null, null)
            : new DeadLetterSafeIdentity(messageId, tenantId, "work", "work-a", "correlation-a", "WorkItemCreated");
        return new DeadLetterCaptureRequest(identity, "deadletter.work.events", body, hash, capturedAtUtc)
        {
            DeliveryFailure = firstFailure is { } failure
                ? new SubscriberFailureEvidence(
                    hash,
                    2,
                    failure,
                    capturedAtUtc,
                    EventStoreSubscriberFailureReason.ProcessingFailure,
                    true)
                : null,
        };
    }

    private static async Task SeedLegacyRecordAsync(
        CountingActorStateManager state,
        string messageId,
        string tenantId,
        DateTimeOffset capturedAtUtc,
        DeadLetterReplayState replayState,
        DateTimeOffset? firstFailure = null)
    {
        byte[] body = [4, 5, 6];
        string hash = Convert.ToHexStringLower(SHA256.HashData(body));
        var record = new DeadLetterRecord(
            new DeadLetterSafeIdentity(messageId, tenantId, "work", "work-a", "correlation-a", "WorkItemCreated"),
            "deadletter.work.events",
            body,
            hash,
            capturedAtUtc,
            replayState,
            0,
            null)
        {
            DeliveryFailure = firstFailure is { } failure
                ? new SubscriberFailureEvidence(
                    hash,
                    2,
                    failure,
                    capturedAtUtc,
                    EventStoreSubscriberFailureReason.ProcessingFailure,
                    true)
                : null,
        };
        await state.SetStateAsync(DeadLetterDrainActor.ItemStateName(messageId), record);
    }

    private static (DeadLetterDrainActor Actor, CountingActorStateManager StateManager, IDeadLetterReplayTransport Transport, EventStoreOperationsTelemetry Telemetry) CreateActor(
        EventStoreOperationsOptions? options = null)
    {
        var stateManager = new CountingActorStateManager();
        ActorTimerManager timerManager = Substitute.For<ActorTimerManager>();
        var host = ActorHost.CreateForTest<DeadLetterDrainActor>(new ActorTestOptions
        {
            ActorId = new ActorId("deadletter.work.events"),
            TimerManager = timerManager,
        });
        IDeadLetterReplayTransport transport = Substitute.For<IDeadLetterReplayTransport>();
        var telemetry = new EventStoreOperationsTelemetry(
            s_services.GetRequiredService<IMeterFactory>(),
            TimeProvider.System,
            Options.Create(options ?? new EventStoreOperationsOptions()));
        var actor = new DeadLetterDrainActor(
            host,
            transport,
            telemetry,
            Options.Create(options ?? new EventStoreOperationsOptions()));
        s_stateManagerProperty.SetValue(actor, stateManager);
        return (actor, stateManager, transport, telemetry);
    }
}
