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
        foreach (string scope in new[] { "all", "tenant-a" })
        {
            Read<List<StreamStorageInfo>>($"admin:storage-hot-streams:{scope}")!
                .Select(s => (s.AggregateId, s.EventCount)).ShouldBe([("order", 3L), ("Order", 2L)]);
            AssertOverview(scope, 5, 2);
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
        AssertOverview("all", 8, 1);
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
        Read<List<StreamStorageInfo>>("admin:storage-hot-streams:all")!
            .Select(s => (s.AggregateId, s.EventCount)).ShouldBe([("Order", 9L), ("Another", 8L)]);
        AssertOverview("all", 17, 2);
        _attempts.ShouldBe(2);
    }

    [Fact]
    public async Task UnverifiedRowsNeverSeedTheVerifiedRecentOrStorageScope()
    {
        List<StreamSummary> legacyRecent = [new("tenant-a", "orders", "order", 900, FirstActivity.AddDays(1), 900, false, StreamStatus.Active)];
        List<StreamStorageInfo> legacyHot = [new("tenant-a", "orders", "order", "OrdersAggregate", 900, null, false, null)];
        Seed("admin:stream-activity:all", legacyRecent);
        Seed("admin:storage-overview:all", new StorageOverview(900, null, [new("tenant-a", 900, null, null)], 500));
        Seed("admin:storage-hot-streams:all", legacyHot);
        Seed("admin:storage-stream-count:all", 500L);
        Seed("admin:storage-activity:v2:all", true);
        Seed("admin:storage-overview:tenant-b", new StorageOverview(300, null, [], 300));

        await _tracker.TrackAsync("tenant-a", "orders", "Order", 1, FirstActivity);
        await _tracker.TrackCommittedAsync(Identity, 0, 1, FirstActivity);
        await _tracker.TrackCommittedAsync(Identity, 5, 0, FirstActivity);
        await _tracker.TrackCommittedAsync(Identity, 5, -1, FirstActivity);
        await _tracker.TrackCommittedAsync(Identity, 2, 3, FirstActivity);

        _state.ContainsKey(StreamActivityIndexKeys.VerifiedRecent).ShouldBeFalse();
        _state.ContainsKey(StreamActivityIndexKeys.VerifiedStorageScope("all")).ShouldBeFalse();
        _attempts.ShouldBe(0);
        await _daprClient.DidNotReceiveWithAnyArgs().GetStateAndETagAsync<long?>(default!, default!, default, default, default);

        await _tracker.TrackCommittedAsync(Identity, 7, 1, FirstActivity);

        Read<List<StreamSummary>>("admin:stream-activity:all")!.ShouldBe(legacyRecent);
        Read<List<StreamSummary>>(StreamActivityIndexKeys.VerifiedRecent)!.Single().AggregateId.ShouldBe("Order");
        Read<List<StreamStorageInfo>>("admin:storage-hot-streams:all")!.Single().AggregateId.ShouldBe("Order");
        AssertOverview("all", 7, 1);
        AssertOverview("tenant-a", 7, 1);
        _state.ContainsKey(StreamActivityIndexKeys.VerifiedStorageScope("tenant-b")).ShouldBeFalse();

        await _tracker.TrackCommittedAsync(new("tenant-b", "orders", "B"), 2, 1, FirstActivity);
        AssertOverview("all", 9, 2);
        AssertOverview("tenant-b", 2, 1);
    }

    [Fact]
    public async Task LegacyWriterOverwritesCannotAdvanceVerifiedTotalsAfterReupgrade()
    {
        await _tracker.TrackCommittedAsync(Identity, 7, 1, FirstActivity);
        foreach (string scope in new[] { "all", "tenant-a" })
        {
            Seed($"admin:storage-overview:{scope}", new StorageOverview(90, null, [new("tenant-a", 90, null, null)], 2));
            Seed($"admin:storage-hot-streams:{scope}", new List<StreamStorageInfo>
            {
                new("tenant-a", "orders", "legacy", "OrdersAggregate", 90, null, false, null),
            });
            Seed($"admin:storage-stream-count:{scope}", 2L);
        }

        await CreateTracker().TrackCommittedAsync(Identity, 8, 1, FirstActivity.AddMinutes(1));

        foreach (string scope in new[] { "all", "tenant-a" })
        {
            AssertOverview(scope, 8, 1);
            VerifiedStreamStorageScope state = Read<VerifiedStreamStorageScope>(StreamActivityIndexKeys.VerifiedStorageScope(scope))!;
            state.HotStreams.Single().AggregateId.ShouldBe(Identity.AggregateId);
            state.HotStreams.Single().EventCount.ShouldBe(8);
            Read<List<StreamStorageInfo>>($"admin:storage-hot-streams:{scope}")!.ShouldBe(state.HotStreams);
        }
    }

    [Fact]
    public async Task TransactionRetryRecomputesFromDurableWatermarkAfterAnAmbiguousCommit()
    {
        _failedTransactionsBeforeCommit = 1;
        _loseNextAcknowledgement = true;
        await _tracker.TrackCommittedAsync(Identity, 4, 1, FirstActivity);

        _attempts.ShouldBe(2);
        AssertOverview("all", 4, 1);
        AssertOverview("tenant-a", 4, 1);
        Read<long?>(WatermarkKey).ShouldBe(4);
        Read<List<StreamSummary>>(StreamActivityIndexKeys.VerifiedRecent)!.Single().EventCount.ShouldBe(4);

        await CreateTracker().TrackCommittedAsync(Identity, 6, 1, FirstActivity.AddMinutes(1));

        _attempts.ShouldBe(3);
        AssertOverview("all", 6, 1);
        AssertOverview("tenant-a", 6, 1);
    }

    [Fact]
    public async Task ExhaustedTransactionRetriesLeaveAllRowsAtTheirPriorObservation()
    {
        await _tracker.TrackCommittedAsync(Identity, 4, 1, FirstActivity);
        _failedTransactionsBeforeCommit = 3;

        await _tracker.TrackCommittedAsync(Identity, 5, 1, FirstActivity.AddMinutes(1));

        _attempts.ShouldBe(4);
        AssertOverview("all", 4, 1);
        AssertOverview("tenant-a", 4, 1);
        Read<long?>(WatermarkKey).ShouldBe(4);
        Read<List<StreamSummary>>(StreamActivityIndexKeys.VerifiedRecent)!.Single().EventCount.ShouldBe(4);
        Read<StreamStorageInfo>("admin:storage-stream-info:tenant-a:orders:Order")!.EventCount.ShouldBe(4);
    }

    [Fact]
    public async Task LiteralAllTenantDoesNotAdvanceTheSharedPhysicalScopeTwice()
    {
        await _tracker.TrackCommittedAsync(new("ALL", "orders", "A"), 2, 1, FirstActivity);

        AssertOverview("all", 2, 1);
        Read<StorageOverview>("admin:storage-overview:all")!.TenantBreakdown.Single().TenantId.ShouldBe("all");
    }

    [Fact]
    public async Task HotStreamsCapRetainsTopHundredStreamsAndStillCountsEvictedStreams()
    {
        List<StreamStorageInfo> existingHot = [.. Enumerable.Range(2, 100)
            .Select(count => new StreamStorageInfo("tenant-a", "orders", $"stream-{count}", "OrdersAggregate", count, null, false, null))];
        var existingOverview = new StorageOverview(existingHot.Sum(s => s.EventCount), null,
            [new TenantStorageInfo("tenant-a", existingHot.Sum(s => s.EventCount), null, null)], existingHot.Count, StorageIndexStatus.Populated);
        foreach (string scope in new[] { "all", "tenant-a" })
        {
            Seed(StreamActivityIndexKeys.VerifiedStorageScope(scope), new VerifiedStreamStorageScope(existingOverview, existingHot));
        }

        await _tracker.TrackCommittedAsync(new("tenant-a", "orders", "hottest"), 150, 1, FirstActivity);

        foreach (string scope in new[] { "all", "tenant-a" })
        {
            VerifiedStreamStorageScope state = Read<VerifiedStreamStorageScope>(StreamActivityIndexKeys.VerifiedStorageScope(scope))!;
            state.HotStreams.Count.ShouldBe(100);
            state.HotStreams[0].AggregateId.ShouldBe("hottest");
            state.HotStreams[0].EventCount.ShouldBe(150);
            state.HotStreams.ShouldNotContain(s => s.AggregateId == "stream-2");
            AssertOverview(scope, existingOverview.TotalEventCount + 150, 101);
        }

        await _tracker.TrackCommittedAsync(new("tenant-a", "orders", "coldest"), 1, 1, FirstActivity.AddMinutes(1));

        foreach (string scope in new[] { "all", "tenant-a" })
        {
            VerifiedStreamStorageScope state = Read<VerifiedStreamStorageScope>(StreamActivityIndexKeys.VerifiedStorageScope(scope))!;
            state.HotStreams.Count.ShouldBe(100);
            state.HotStreams.ShouldNotContain(s => s.AggregateId == "coldest");
            AssertOverview(scope, existingOverview.TotalEventCount + 151, 102);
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

    private void AssertOverview(string scope, long events, long streams)
    {
        StorageOverview overview = Read<VerifiedStreamStorageScope>(StreamActivityIndexKeys.VerifiedStorageScope(scope))!.Overview;
        overview.TotalEventCount.ShouldBe(events);
        overview.TenantBreakdown.Sum(t => t.EventCount).ShouldBe(events);
        overview.TotalStreamCount.ShouldBe(streams);
        Read<StorageOverview>($"admin:storage-overview:{scope}")!.TotalEventCount.ShouldBe(events);
        Read<long?>($"admin:storage-stream-count:{scope}").ShouldBe(streams);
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
                || operation.Key.StartsWith("admin:stream-activity:v2:watermark:", StringComparison.Ordinal))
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
