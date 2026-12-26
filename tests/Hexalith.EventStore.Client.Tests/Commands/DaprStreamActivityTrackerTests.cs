using System.Globalization;
using System.Text.Json;

using Dapr;
using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Commands;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Client.Tests.Commands;

public sealed class DaprStreamActivityTrackerTests
{
    private const string WatermarkKey = "admin:stream-activity:v2:watermark:tenant-a:orders:Order";
    private static readonly DateTimeOffset FirstActivity = DateTimeOffset.UnixEpoch.AddDays(1);
    private static readonly AggregateIdentity Identity = new("TENANT-A", "Orders", "Order");
    private readonly DaprClient _daprClient = Substitute.For<DaprClient>();
    private readonly Dictionary<string, (byte[] Value, string ETag)> _state = new(StringComparer.Ordinal);
    private readonly string _storeName = new CommandStatusOptions().StateStoreName;
    private readonly DaprStreamActivityTracker _tracker;
    private int _revision;
    private int _failedTransactionsBeforeCommit;
    private bool _loseNextAcknowledgement;
    private int _attempts;

    public DaprStreamActivityTrackerTests()
    {
        _tracker = CreateTracker();
        WireETagReads<long?>();
        WireETagReads<List<StreamSummary>>();
        WireETagReads<VerifiedStreamStorageScope>();
        WireReads<VerifiedStreamStorageScope>();
        _daprClient.ExecuteStateTransactionAsync(_storeName, Arg.Any<IReadOnlyList<StateTransactionRequest>>(),
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call => ApplyTransaction(call.Arg<IReadOnlyList<StateTransactionRequest>>()));
    }

    [Fact]
    public async Task CaseDistinctStreamsKeepSeparateRowsAndContributeTheirAbsoluteCounts()
    {
        await _tracker.TrackCommittedAsync(Identity, 2, 1, FirstActivity);
        await _tracker.TrackCommittedAsync(new("tenant-a", "ORDERS", "order"), 3, 1, FirstActivity.AddMinutes(1));

        List<StreamSummary> recent = Read<List<StreamSummary>>(StreamActivityIndexKeys.VerifiedRecent)!;
        recent.Select(s => (s.TenantId, s.Domain, s.AggregateId, s.EventCount, s.LastEventSequence))
            .ShouldBe([("tenant-a", "orders", "order", 3L, 3L), ("tenant-a", "orders", "Order", 2L, 2L)]);
        foreach (string? targetTenant in new string?[] { null, "tenant-a" })
        {
            Read<List<StreamStorageInfo>>(StorageIndexKeys.HotStreams(targetTenant))!
                .Select(s => (s.AggregateId, s.EventCount)).ShouldBe([("order", 3L), ("Order", 2L)]);
            AssertOverview(targetTenant, 5, 2);
        }

        Read<StreamStorageInfo>("admin:storage-stream-info:tenant-a:orders:Order")!.EventCount.ShouldBe(2);
        Read<StreamStorageInfo>("admin:storage-stream-info:tenant-a:orders:order")!.EventCount.ShouldBe(3);
    }

    [Fact]
    public async Task EvictedStreamReentersAtAbsoluteHeadAndOnlyAdvancesTotalsByOne()
    {
        await _tracker.TrackCommittedAsync(Identity, 7, 1, FirstActivity);
        Seed(StreamActivityIndexKeys.VerifiedRecent, Enumerable.Range(1, 1000)
            .Select(i => new StreamSummary("tenant-a", "orders", $"other-{i}", 1, FirstActivity.AddMinutes(1),
                1, false, StreamStatus.Active)).ToList());

        await CreateTracker().TrackCommittedAsync(Identity, 8, 1, FirstActivity.AddMinutes(2));

        List<StreamSummary> recent = Read<List<StreamSummary>>(StreamActivityIndexKeys.VerifiedRecent)!;
        recent.Count.ShouldBe(1000);
        recent[0].AggregateId.ShouldBe("Order");
        recent[0].LastEventSequence.ShouldBe(8);
        recent[0].EventCount.ShouldBe(8);
        AssertOverview(null, 8, 1);
        AssertOverview("tenant-a", 8, 1);
    }

    [Fact]
    public async Task DuplicateAndOlderObservationsPreserveHeadTimestampAndRank()
    {
        DateTimeOffset latest = FirstActivity.AddMinutes(2);
        await _tracker.TrackCommittedAsync(Identity, 9, 1, latest);
        await _tracker.TrackCommittedAsync(new("tenant-a", "orders", "Another"), 8, 1, FirstActivity.AddMinutes(1));

        await CreateTracker().TrackCommittedAsync(Identity, 9, 1, latest.AddMinutes(1));
        await CreateTracker().TrackCommittedAsync(Identity, 7, 1, latest.AddMinutes(2));

        List<StreamSummary> recent = Read<List<StreamSummary>>(StreamActivityIndexKeys.VerifiedRecent)!;
        recent.Select(s => s.AggregateId).ShouldBe(["Order", "Another"]);
        recent[0].LastActivityUtc.ShouldBe(latest);
        recent[0].LastEventSequence.ShouldBe(9);
        recent[0].EventCount.ShouldBe(9);
        Read<List<StreamStorageInfo>>(StorageIndexKeys.GlobalHotStreams)!
            .Select(s => (s.AggregateId, s.EventCount)).ShouldBe([("Order", 9L), ("Another", 8L)]);
        AssertOverview(null, 17, 2);
        _attempts.ShouldBe(2);
    }

    [Fact]
    public async Task UnverifiedAndPoisonedLegacyRowsNeverSeedVersionedScopes()
    {
        List<StreamSummary> legacyRecent = [new("tenant-a", "orders", "order", 900, FirstActivity.AddDays(1), 900, false, StreamStatus.Active)];
        List<StreamStorageInfo> legacyHot = [new("tenant-a", "orders", "order", "OrdersAggregate", 900, null, false, null)];
        var legacyOverview = new StorageOverview(900, null, [new("tenant-a", 900, null, null)], 500);
        Seed("admin:stream-activity:all", legacyRecent);
        Seed("admin:storage-overview:all", legacyOverview);
        Seed("admin:storage-hot-streams:all", legacyHot);
        Seed("admin:storage-stream-count:all", 500L);
        Seed(StreamActivityIndexKeys.VerifiedStorageScope("all"), new VerifiedStreamStorageScope(legacyOverview, legacyHot));
        Seed("admin:storage-overview:tenant-b", new StorageOverview(300, null, [], 300));

        await _tracker.TrackAsync("tenant-a", "orders", "Order", 1, FirstActivity);
        await _tracker.TrackCommittedAsync(Identity, 0, 1, FirstActivity);
        await _tracker.TrackCommittedAsync(Identity, 5, 0, FirstActivity);
        await _tracker.TrackCommittedAsync(Identity, 5, -1, FirstActivity);
        await _tracker.TrackCommittedAsync(Identity, 2, 3, FirstActivity);

        _state.ContainsKey(StreamActivityIndexKeys.VerifiedRecent).ShouldBeFalse();
        _state.ContainsKey(StorageIndexKeys.GlobalVerifiedStorageScope).ShouldBeFalse();
        _attempts.ShouldBe(0);
        await _daprClient.DidNotReceiveWithAnyArgs().GetStateAndETagAsync<long?>(default!, default!, default, default, default);

        await _tracker.TrackCommittedAsync(Identity, 7, 1, FirstActivity);

        // Legacy colliding buckets remain untouched and never contaminate versioned scopes.
        Read<List<StreamSummary>>("admin:stream-activity:all")!.ShouldBe(legacyRecent);
        Read<StorageOverview>("admin:storage-overview:all")!.TotalEventCount.ShouldBe(900);
        Read<List<StreamSummary>>(StreamActivityIndexKeys.VerifiedRecent)!.Single().AggregateId.ShouldBe("Order");
        Read<List<StreamStorageInfo>>(StorageIndexKeys.GlobalHotStreams)!.Single().AggregateId.ShouldBe("Order");
        AssertOverview(null, 7, 1);
        AssertOverview("tenant-a", 7, 1);
        _state.ContainsKey(StorageIndexKeys.TenantVerifiedStorageScope("tenant-b")).ShouldBeFalse();

        await _tracker.TrackCommittedAsync(new("tenant-b", "orders", "B"), 2, 1, FirstActivity);
        AssertOverview(null, 9, 2);
        AssertOverview("tenant-b", 2, 1);
    }

    [Fact]
    public async Task LegacyWriterOverwritesCannotAdvanceVersionedTotalsAfterReupgrade()
    {
        await _tracker.TrackCommittedAsync(Identity, 7, 1, FirstActivity);
        foreach (string legacyScope in new[] { "all", "tenant-a" })
        {
            Seed($"admin:storage-overview:{legacyScope}", new StorageOverview(90, null, [new("tenant-a", 90, null, null)], 2));
            Seed($"admin:storage-hot-streams:{legacyScope}", new List<StreamStorageInfo>
            {
                new("tenant-a", "orders", "legacy", "OrdersAggregate", 90, null, false, null),
            });
            Seed($"admin:storage-stream-count:{legacyScope}", 2L);
            Seed(StreamActivityIndexKeys.VerifiedStorageScope(legacyScope), new VerifiedStreamStorageScope(
                new StorageOverview(90, null, [new("tenant-a", 90, null, null)], 2),
                [new("tenant-a", "orders", "legacy", "OrdersAggregate", 90, null, false, null)]));
        }

        await CreateTracker().TrackCommittedAsync(Identity, 8, 1, FirstActivity.AddMinutes(1));

        foreach (string? targetTenant in new string?[] { null, "tenant-a" })
        {
            AssertOverview(targetTenant, 8, 1);
            VerifiedStreamStorageScope state = Read<VerifiedStreamStorageScope>(StorageIndexKeys.VerifiedStorageScope(targetTenant))!;
            state.HotStreams.Single().AggregateId.ShouldBe(Identity.AggregateId);
            state.HotStreams.Single().EventCount.ShouldBe(8);
            Read<List<StreamStorageInfo>>(StorageIndexKeys.HotStreams(targetTenant))!.ShouldBe(state.HotStreams);
        }
    }

    [Fact]
    public async Task TransactionRetryRecomputesFromDurableWatermarkAfterAnAmbiguousCommit()
    {
        _failedTransactionsBeforeCommit = 1;
        _loseNextAcknowledgement = true;
        await _tracker.TrackCommittedAsync(Identity, 4, 1, FirstActivity);

        _attempts.ShouldBe(2);
        AssertOverview(null, 4, 1);
        AssertOverview("tenant-a", 4, 1);
        Read<long?>(WatermarkKey).ShouldBe(4);
        Read<List<StreamSummary>>(StreamActivityIndexKeys.VerifiedRecent)!.Single().EventCount.ShouldBe(4);

        await CreateTracker().TrackCommittedAsync(Identity, 6, 1, FirstActivity.AddMinutes(1));

        _attempts.ShouldBe(3);
        AssertOverview(null, 6, 1);
        AssertOverview("tenant-a", 6, 1);
    }

    [Fact]
    public async Task ExhaustedTransactionRetriesLeaveAllRowsAtTheirPriorObservation()
    {
        await _tracker.TrackCommittedAsync(Identity, 4, 1, FirstActivity);
        _failedTransactionsBeforeCommit = 3;

        await _tracker.TrackCommittedAsync(Identity, 5, 1, FirstActivity.AddMinutes(1));

        _attempts.ShouldBe(4);
        AssertOverview(null, 4, 1);
        AssertOverview("tenant-a", 4, 1);
        Read<long?>(WatermarkKey).ShouldBe(4);
        Read<List<StreamSummary>>(StreamActivityIndexKeys.VerifiedRecent)!.Single().EventCount.ShouldBe(4);
        Read<StreamStorageInfo>("admin:storage-stream-info:tenant-a:orders:Order")!.EventCount.ShouldBe(4);
    }

    [Fact]
    public async Task LiteralAllTenantUpdatesDisjointTenantAllAndGlobalWithoutDoubleCounting()
    {
        await _tracker.TrackCommittedAsync(new("ALL", "orders", "A"), 2, 1, FirstActivity);
        await _tracker.TrackCommittedAsync(new("tenant-a", "orders", "B"), 5, 1, FirstActivity.AddMinutes(1));

        AssertOverview("all", 2, 1);
        AssertOverview("tenant-a", 5, 1);
        AssertOverview(null, 7, 2);

        VerifiedStreamStorageScope tenantAll = Read<VerifiedStreamStorageScope>(StorageIndexKeys.TenantVerifiedStorageScope("all"))!;
        tenantAll.ScopeKind.ShouldBe(StorageIndexKeys.TenantScopeKind);
        tenantAll.ScopeTenantId.ShouldBe("all");
        tenantAll.Overview.TenantBreakdown.ShouldHaveSingleItem().TenantId.ShouldBe("all");
        tenantAll.HotStreams.ShouldHaveSingleItem().TenantId.ShouldBe("all");

        VerifiedStreamStorageScope global = Read<VerifiedStreamStorageScope>(StorageIndexKeys.GlobalVerifiedStorageScope)!;
        global.ScopeKind.ShouldBe(StorageIndexKeys.GlobalScopeKind);
        global.ScopeTenantId.ShouldBeNull();
        global.Overview.TenantBreakdown.Select(t => (t.TenantId, t.EventCount)).ShouldBe([("all", 2L), ("tenant-a", 5L)]);
        global.HotStreams.Select(s => (s.TenantId, s.AggregateId, s.EventCount))
            .ShouldBe([("tenant-a", "B", 5L), ("all", "A", 2L)]);

        // Legacy colliding keys were never written.
        _state.ContainsKey("admin:storage-overview:all").ShouldBeFalse();
        _state.ContainsKey("admin:storage-hot-streams:all").ShouldBeFalse();
        _state.ContainsKey("admin:storage-stream-count:all").ShouldBeFalse();
        _state.ContainsKey(StreamActivityIndexKeys.VerifiedStorageScope("all")).ShouldBeFalse();
    }

    [Fact]
    public async Task CorruptedExistingV3ScopeFailsClosedWithoutOverwritingOrRetrying()
    {
        // Seed a global envelope inside tenant "all"'s key to simulate scope poisoning.
        var poisoned = new VerifiedStreamStorageScope(
            new StorageOverview(99, null, [new TenantStorageInfo("tenant-a", 99, null, null)], 1, StorageIndexStatus.Populated),
            [new StreamStorageInfo("tenant-a", "orders", "poison", "OrdersAggregate", 99, null, false, null)])
        {
            ScopeKind = StorageIndexKeys.GlobalScopeKind,
            ScopeTenantId = null,
        };
        Seed(StorageIndexKeys.TenantVerifiedStorageScope("all"), poisoned);

        await Should.NotThrowAsync(() => _tracker.TrackCommittedAsync(new("all", "orders", "A"), 2, 1, FirstActivity));

        _attempts.ShouldBe(0);
        Read<VerifiedStreamStorageScope>(StorageIndexKeys.TenantVerifiedStorageScope("all"))!.Overview.TotalEventCount.ShouldBe(99);
        _state.ContainsKey(StorageIndexKeys.GlobalVerifiedStorageScope).ShouldBeFalse();
    }

    [Fact]
    public async Task HotStreamsCapRetainsTopHundredStreamsAndStillCountsEvictedStreams()
    {
        List<StreamStorageInfo> existingHot = [.. Enumerable.Range(2, 100)
            .Select(count => new StreamStorageInfo("tenant-a", "orders", $"stream-{count}", "OrdersAggregate", count, null, false, null))];
        var existingOverview = new StorageOverview(existingHot.Sum(s => s.EventCount), null,
            [new TenantStorageInfo("tenant-a", existingHot.Sum(s => s.EventCount), null, null)], existingHot.Count, StorageIndexStatus.Populated);
        Seed(StorageIndexKeys.GlobalVerifiedStorageScope, new VerifiedStreamStorageScope(existingOverview, existingHot)
        {
            ScopeKind = StorageIndexKeys.GlobalScopeKind,
            ScopeTenantId = null,
        });
        Seed(StorageIndexKeys.TenantVerifiedStorageScope("tenant-a"), new VerifiedStreamStorageScope(existingOverview, existingHot)
        {
            ScopeKind = StorageIndexKeys.TenantScopeKind,
            ScopeTenantId = "tenant-a",
        });

        await _tracker.TrackCommittedAsync(new("tenant-a", "orders", "hottest"), 150, 1, FirstActivity);

        foreach (string? targetTenant in new string?[] { null, "tenant-a" })
        {
            VerifiedStreamStorageScope state = Read<VerifiedStreamStorageScope>(StorageIndexKeys.VerifiedStorageScope(targetTenant))!;
            state.HotStreams.Count.ShouldBe(100);
            state.HotStreams[0].AggregateId.ShouldBe("hottest");
            state.HotStreams[0].EventCount.ShouldBe(150);
            state.HotStreams.ShouldNotContain(s => s.AggregateId == "stream-2");
            AssertOverview(targetTenant, existingOverview.TotalEventCount + 150, 101);
        }

        await _tracker.TrackCommittedAsync(new("tenant-a", "orders", "coldest"), 1, 1, FirstActivity.AddMinutes(1));

        foreach (string? targetTenant in new string?[] { null, "tenant-a" })
        {
            VerifiedStreamStorageScope state = Read<VerifiedStreamStorageScope>(StorageIndexKeys.VerifiedStorageScope(targetTenant))!;
            state.HotStreams.Count.ShouldBe(100);
            state.HotStreams.ShouldNotContain(s => s.AggregateId == "coldest");
            AssertOverview(targetTenant, existingOverview.TotalEventCount + 151, 102);
        }
    }

    [Fact]
    public async Task CallerCancellationPropagatesOutOfTrackCommittedAsync()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        DaprClient cancellingClient = Substitute.For<DaprClient>();
        _ = cancellingClient.GetStateAndETagAsync<long?>(_storeName, Arg.Any<string>(), ConsistencyMode.Strong,
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns<Task<(long?, string)>>(_ => Task.FromCanceled<(long?, string)>(cts.Token));
        var tracker = new DaprStreamActivityTracker(
            cancellingClient, Options.Create(new CommandStatusOptions()), NullLogger<DaprStreamActivityTracker>.Instance);

        _ = await Should.ThrowAsync<OperationCanceledException>(() => tracker.TrackCommittedAsync(Identity, 1, 1, FirstActivity, cts.Token));
    }

    [Fact]
    public async Task NonCallerOperationCanceledExceptionIsHandledAsAdvisoryAndNotRethrown()
    {
        DaprClient timeoutClient = Substitute.For<DaprClient>();
        int calls = 0;
        _ = timeoutClient.GetStateAndETagAsync<long?>(_storeName, Arg.Any<string>(), ConsistencyMode.Strong,
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns<Task<(long?, string)>>(_ =>
            {
                calls++;
                return Task.FromException<(long?, string)>(new TaskCanceledException("Dapr sidecar timeout."));
            });
        var tracker = new DaprStreamActivityTracker(
            timeoutClient, Options.Create(new CommandStatusOptions()), NullLogger<DaprStreamActivityTracker>.Instance);

        await Should.NotThrowAsync(() => tracker.TrackCommittedAsync(Identity, 1, 1, FirstActivity, CancellationToken.None));
        calls.ShouldBe(3);
    }

    [Fact]
    public async Task MissingETagOnExistingRowFailsClosedWithoutRetryingOrWriting()
    {
        DaprClient client = Substitute.For<DaprClient>();
        int watermarkReads = 0;
        _ = client.GetStateAndETagAsync<long?>(_storeName, WatermarkKey, ConsistencyMode.Strong,
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                watermarkReads++;
                return (3L, string.Empty);
            });
        _ = client.GetStateAndETagAsync<List<StreamSummary>>(_storeName, StreamActivityIndexKeys.VerifiedRecent, ConsistencyMode.Strong,
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(((List<StreamSummary>?)null!, string.Empty));
        var tracker = new DaprStreamActivityTracker(
            client, Options.Create(new CommandStatusOptions()), NullLogger<DaprStreamActivityTracker>.Instance);

        await Should.NotThrowAsync(() => tracker.TrackCommittedAsync(Identity, 5, 1, FirstActivity));

        watermarkReads.ShouldBe(1);
        await client.DidNotReceiveWithAnyArgs().ExecuteStateTransactionAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task DeterministicFailureIsNotRetried()
    {
        DaprClient client = Substitute.For<DaprClient>();
        int reads = 0;
        _ = client.GetStateAndETagAsync<long?>(_storeName, Arg.Any<string>(), ConsistencyMode.Strong,
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns<Task<(long?, string)>>(_ =>
            {
                reads++;
                return Task.FromException<(long?, string)>(new JsonException("Corrupted state payload."));
            });
        var tracker = new DaprStreamActivityTracker(
            client, Options.Create(new CommandStatusOptions()), NullLogger<DaprStreamActivityTracker>.Instance);

        await Should.NotThrowAsync(() => tracker.TrackCommittedAsync(Identity, 1, 1, FirstActivity));

        reads.ShouldBe(1);
    }

    [Theory]
    [InlineData(5, 0)]
    [InlineData(5, -2)]
    [InlineData(2, 3)]
    public async Task InterfaceDefaultTrackCommittedAsyncIgnoresInvalidCounts(long committedSequence, long newEventsAppended)
    {
        var recording = new RecordingLegacyStreamActivityTracker();
        IStreamActivityTracker tracker = recording;

        await tracker.TrackCommittedAsync(Identity, committedSequence, newEventsAppended, FirstActivity);

        recording.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task InterfaceDefaultTrackCommittedAsyncForwardsValidCounts()
    {
        var recording = new RecordingLegacyStreamActivityTracker();
        IStreamActivityTracker tracker = recording;

        await tracker.TrackCommittedAsync(Identity, 5, 2, FirstActivity);

        recording.Calls.ShouldBe(1);
    }

    [Fact]
    public async Task PreUpgradeStreamWithExistingV2Watermark_DoesNotSelfPoisonV3ScopesAndLeavesOtherTenantsWorking()
    {
        // Pre-upgrade state: v2 watermark already exists at 10, while v3 storage scopes do not yet exist.
        Seed(WatermarkKey, 10L);

        // Commit event 11 for tenant-a, then commit event 1 for an unrelated tenant-b.
        await _tracker.TrackCommittedAsync(Identity, 11, 1, FirstActivity);
        await _tracker.TrackCommittedAsync(new AggregateIdentity("tenant-b", "orders", "Other"), 1, 1, FirstActivity.AddMinutes(1));

        AssertOverview("tenant-a", events: 11, streams: 1);
        AssertOverview("tenant-b", events: 1, streams: 1);
        AssertOverview(targetTenant: null, events: 12, streams: 2);
    }

    [Fact]
    public async Task ReservedSystemTenant_SkipsActivityWritesWithoutWarningOrDaprCalls()
    {
        var systemIdentity = new AggregateIdentity("system", "tenants", "global-config");

        await _tracker.TrackCommittedAsync(systemIdentity, 1, 1, FirstActivity);

        _daprClient.ReceivedCalls().ShouldBeEmpty();
        _state.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void VerifiedStorageScopeRejectsNullOrWhitespaceScope(string? scope)
        => _ = Should.Throw<ArgumentException>(() => StreamActivityIndexKeys.VerifiedStorageScope(scope!));

    private sealed class RecordingLegacyStreamActivityTracker : IStreamActivityTracker
    {
        public int Calls { get; private set; }

        public Task TrackAsync(
            string tenantId,
            string domain,
            string aggregateId,
            long newEventsAppended,
            DateTimeOffset timestamp,
            CancellationToken ct = default)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }

    private DaprStreamActivityTracker CreateTracker()
        => new(_daprClient, Options.Create(new CommandStatusOptions()), NullLogger<DaprStreamActivityTracker>.Instance);

    private void AssertOverview(string? targetTenant, long events, long streams)
    {
        VerifiedStreamStorageScope scopeState = Read<VerifiedStreamStorageScope>(StorageIndexKeys.VerifiedStorageScope(targetTenant))!;
        StorageIndexScopeValidator.TryValidateStorageScope(scopeState, targetTenant, out string? error).ShouldBeTrue(error);
        StorageOverview overview = scopeState.Overview;
        overview.TotalEventCount.ShouldBe(events);
        overview.TenantBreakdown.Sum(t => t.EventCount).ShouldBe(events);
        overview.TotalStreamCount.ShouldBe(streams);
        Read<StorageOverview>(StorageIndexKeys.StorageOverview(targetTenant))!.TotalEventCount.ShouldBe(events);
        Read<long?>(StorageIndexKeys.StreamCount(targetTenant)).ShouldBe(streams);
    }

    private T? Read<T>(string key)
        => _state.TryGetValue(key, out var item) ? JsonSerializer.Deserialize<T>(item.Value) : default;

    private void Seed<T>(string key, T value) => Save(key, JsonSerializer.SerializeToUtf8Bytes(value));

    private void Save(string key, byte[] value)
        => _state[key] = (value, (++_revision).ToString(CultureInfo.InvariantCulture));

    private void WireETagReads<T>()
        => _daprClient.GetStateAndETagAsync<T>(_storeName, Arg.Any<string>(), ConsistencyMode.Strong,
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string key = call.ArgAt<string>(1);
                return (Read<T>(key)!, _state.TryGetValue(key, out var item) ? item.ETag : string.Empty);
            });

    private void WireReads<T>()
        => _daprClient.GetStateAsync<T>(_storeName, Arg.Any<string>(), ConsistencyMode.Strong,
                cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call => Read<T>(call.ArgAt<string>(1))!);

    private Task ApplyTransaction(IReadOnlyList<StateTransactionRequest> operations)
    {
        _attempts++;
        if (_failedTransactionsBeforeCommit > 0)
        {
            _failedTransactionsBeforeCommit--;
            return Task.FromException(new DaprException("Transaction rejected."));
        }

        operations.Select(op => op.Key).Distinct().Count().ShouldBe(operations.Count);
        foreach (StateTransactionRequest operation in operations)
        {
            operation.OperationType.ShouldBe(StateOperationType.Upsert);
            if (operation.Key == StreamActivityIndexKeys.VerifiedRecent
                || operation.Key.StartsWith("admin:stream-activity:v2:watermark:", StringComparison.Ordinal)
                || operation.Key.StartsWith("admin:storage-activity:v3:", StringComparison.Ordinal))
            {
                operation.Options!.Concurrency.ShouldBe(ConcurrencyMode.FirstWrite);
                operation.Options!.Consistency.ShouldBe(ConsistencyMode.Strong);
                operation.ETag.ShouldBe(_state.TryGetValue(operation.Key, out var item) ? item.ETag : string.Empty);
            }
        }

        foreach (StateTransactionRequest operation in operations)
        {
            Save(operation.Key, operation.Value);
        }

        if (_loseNextAcknowledgement)
        {
            _loseNextAcknowledgement = false;
            return Task.FromException(new IOException("Transaction acknowledgement lost."));
        }

        return Task.CompletedTask;
    }
}
