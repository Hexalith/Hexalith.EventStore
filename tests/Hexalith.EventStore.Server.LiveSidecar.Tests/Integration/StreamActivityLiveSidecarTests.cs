using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

using Dapr;
using Dapr.Actors;
using Dapr.Client;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Commands;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Projections;
using Hexalith.EventStore.Testing.Integration;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Shouldly;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Verifies the stream activity index against a live Dapr Redis store.</summary>
[Trait("Category", "LiveSidecar")]
public sealed class StreamActivityLiveSidecarTests(ITestOutputHelper output)
{
    private const string Store = "statestore";
    private const string LegacyRecentKey = "admin:stream-activity:all";
    private const string VerifiedRecentKey = "admin:stream-activity:v2:all";
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    /// <summary>Matches case-distinct, evicted and replayed index entries to persisted actor events.</summary>
    [Fact]
    public async Task CommittedActivitySurvivesCaseDistinctionEvictionAndReplay()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var fixture = new DaprTestContainerFixture();
        await fixture.InitializeAsync();
        fixture.SetupCounterDomain();
        DaprClient client = fixture.Services.GetRequiredService<DaprClient>();
        DaprStreamActivityTracker tracker = CreateTracker(client);
        SubmitCommandHandler untracked = CreateSubmission(fixture, tracker: null);
        SubmitCommandHandler tracked = CreateSubmission(fixture, tracker);
        var lower = new AggregateIdentity("TENANT-A", "COUNTER", "activity-case");
        var upper = new AggregateIdentity("tenant-a", "counter", "Activity-Case");
        var newest = new AggregateIdentity("tenant-a", "counter", "activity-eviction-trigger");

        var legacy = new StreamSummary(lower.TenantId, lower.Domain, "ACTIVITY-CASE", 99,
            DateTimeOffset.UtcNow, 99, HasSnapshot: false, StreamStatus.Active);
        await client.SaveStateAsync(Store, LegacyRecentKey, new[] { legacy }, cancellationToken: ct);
        await client.SaveStateAsync(Store, "admin:storage-overview:all",
            new StorageOverview(99, null, [new TenantStorageInfo(lower.TenantId, 99, null, null)], 1), cancellationToken: ct);
        (await client.GetStateAsync<List<StreamSummary>>(Store, StreamActivityIndexKeys.VerifiedRecent, cancellationToken: ct)).ShouldBeNull();

        for (int sequence = 1; sequence < 7; sequence++)
        {
            await untracked.Handle(NewIncrement(lower), ct);
        }

        CommandStatusRecord atSeven = await SubmitAndReadStatusAsync(fixture, tracked, lower, ct);
        atSeven.CommittedEventSequence.ShouldBe(7);
        _ = await SubmitAndReadStatusAsync(fixture, tracked, upper, ct);
        List<StreamSummary> beforeEviction = await ReadIndexAsync<List<StreamSummary>>(client, StreamActivityIndexKeys.VerifiedRecent, ct);
        beforeEviction.Count.ShouldBe(2);
        await AssertCommittedStreamAsync(fixture, beforeEviction, lower, 7);
        await AssertCommittedStreamAsync(fixture, beforeEviction, upper, 1);
        await AssertStorageAsync(client, ct, (lower, 7), (upper, 1));

        // Fill only the recent-view window so the next observed stream evicts the row at head 7.
        // The three observed actor streams still supply all evidence for the storage totals.
        DateTimeOffset newerThanSeven = atSeven.Timestamp.AddTicks(1);
        beforeEviction.AddRange(Enumerable.Range(1, 998).Select(i =>
            new StreamSummary(lower.TenantId, lower.Domain, $"window-fixture-{i}", 1, newerThanSeven, 1,
                HasSnapshot: false, StreamStatus.Active)));
        (_, string recentTag) = await client.GetStateAndETagAsync<List<StreamSummary>>(
            Store, StreamActivityIndexKeys.VerifiedRecent, cancellationToken: ct);
        (await client.TrySaveStateAsync(Store, StreamActivityIndexKeys.VerifiedRecent, beforeEviction, recentTag,
            cancellationToken: ct)).ShouldBeTrue();
        _ = await SubmitAndReadStatusAsync(fixture, tracked, newest, ct);
        List<StreamSummary> evicted = await ReadIndexAsync<List<StreamSummary>>(client, StreamActivityIndexKeys.VerifiedRecent, ct);
        evicted.Count.ShouldBe(1000);
        evicted.ShouldNotContain(row => row.AggregateId == lower.AggregateId);
        (await GetActor(fixture, lower).GetStreamMetadataAsync()).CurrentSequence.ShouldBe(7);
        await AssertStorageAsync(client, ct, (lower, 7), (upper, 1), (newest, 1));

        CommandStatusRecord atEight = await SubmitAndReadStatusAsync(fixture, tracked, lower, ct);
        atEight.CommittedEventSequence.ShouldBe(8);
        long newHead = atEight.CommittedEventSequence!.Value;
        DaprStreamActivityTracker replayTracker = CreateTracker(client);
        await replayTracker.TrackCommittedAsync(lower, newHead, atEight.EventCount!.Value, atEight.Timestamp, ct);
        await replayTracker.TrackCommittedAsync(lower, atSeven.CommittedEventSequence!.Value, atSeven.EventCount!.Value,
            atSeven.Timestamp, ct);

        List<StreamSummary> afterReplay = await ReadIndexAsync<List<StreamSummary>>(client, StreamActivityIndexKeys.VerifiedRecent, ct);
        afterReplay.Count.ShouldBe(1000);
        afterReplay[0].AggregateId.ShouldBe(lower.AggregateId);
        afterReplay[0].LastActivityUtc.ShouldBe(atEight.Timestamp);
        await AssertCommittedStreamAsync(fixture, afterReplay, lower, 8);
        await AssertCommittedStreamAsync(fixture, afterReplay, upper, 1);
        await AssertCommittedStreamAsync(fixture, afterReplay, newest, 1);
        await AssertStorageAsync(client, ct, (lower, 8), (upper, 1), (newest, 1));
        (await ReadIndexAsync<List<StreamSummary>>(client, LegacyRecentKey, ct)).ShouldBe([legacy]);
    }

    /// <summary>Confirms the Redis transaction rejects both conflicting creates and stale updates atomically.</summary>
    [Fact]
    public async Task ConditionalStateTransactionRejectsPartialWrites()
    {
        const string RowKey = "activity-probe-row";
        const string PartnerKey = "activity-probe-partner";
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var fixture = new DaprTestContainerFixture();
        await fixture.InitializeAsync();
        DaprClient client = fixture.Services.GetRequiredService<DaprClient>();

        await client.ExecuteStateTransactionAsync(Store,
            [ConditionalWrite(RowKey, 1, string.Empty)], cancellationToken: ct);
        (_, string originalTag) = await client.GetStateAndETagAsync<int>(Store, RowKey, cancellationToken: ct);
        originalTag.ShouldNotBeNullOrWhiteSpace();

        await Should.ThrowAsync<DaprException>(() => client.ExecuteStateTransactionAsync(Store,
            [ConditionalWrite(PartnerKey, 10, string.Empty), ConditionalWrite(RowKey, 2, string.Empty)], cancellationToken: ct));
        (await client.GetStateAsync<int?>(Store, PartnerKey, cancellationToken: ct)).ShouldBeNull();
        (await client.GetStateAsync<int>(Store, RowKey, cancellationToken: ct)).ShouldBe(1);

        await client.ExecuteStateTransactionAsync(Store,
            [ConditionalWrite(RowKey, 2, originalTag), ConditionalWrite(PartnerKey, 10, string.Empty)], cancellationToken: ct);
        await Should.ThrowAsync<DaprException>(() => client.ExecuteStateTransactionAsync(Store,
            [ConditionalWrite("activity-probe-retry", 3, string.Empty), ConditionalWrite(RowKey, 3, originalTag)], cancellationToken: ct));
        (await client.GetStateAsync<int?>(Store, "activity-probe-retry", cancellationToken: ct)).ShouldBeNull();
        (await client.GetStateAsync<int>(Store, RowKey, cancellationToken: ct)).ShouldBe(2);
        (await client.GetStateAsync<int>(Store, PartnerKey, cancellationToken: ct)).ShouldBe(10);
    }

    /// <summary>Measures the real submission path against a fresh live-sidecar store.</summary>
    [DaprPerformanceFact]
    public async Task SequentialActivityCommandProfile()
    {
        const int Warmup = 16;
        const int Samples = 200;
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var fixture = new DaprTestContainerFixture();
        await fixture.InitializeAsync();
        fixture.SetupCounterDomain();
        DaprClient daprClient = fixture.Services.GetRequiredService<DaprClient>();
        SubmitCommandHandler submit = CreateSubmission(fixture, CreateTracker(daprClient));
        AggregateIdentity[] streams = [.. Enumerable.Range(1, 4)
            .Select(i => new AggregateIdentity("tenant-a", "counter", $"activity-profile-{i}"))];

        for (int i = 0; i < Warmup; i++)
        {
            await submit.Handle(NewIncrement(streams[i % streams.Length]), ct);
        }

        IReadOnlyDictionary<string, long> before = await fixture.CaptureNativeAttemptsAsync();
        double[] milliseconds = new double[Samples];
        for (int i = 0; i < Samples; i++)
        {
            SubmitCommand command = NewIncrement(streams[i % streams.Length]);
            long start = Stopwatch.GetTimestamp();
            await submit.Handle(command, ct);
            milliseconds[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        IReadOnlyDictionary<string, long> after = await fixture.CaptureNativeAttemptsAsync();
        IReadOnlyDictionary<string, long> attempts = DaprTestContainerFixture.NativeAttemptDelta(before, after);
        Array.Sort(milliseconds);
        output.WriteLine(FormattableString.Invariant(
            $"eventstore-7.23-redis-live-sequential warmup={Warmup} samples={Samples} streams={streams.Length} min={milliseconds[0]:F3} p50={Percentile(milliseconds, 0.50):F3} p95={Percentile(milliseconds, 0.95):F3} p99={Percentile(milliseconds, 0.99):F3} max={milliseconds[^1]:F3} ms"));
        foreach ((string method, long count) in attempts.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (count > 0)
            {
                output.WriteLine($"{method}={count.ToString(CultureInfo.InvariantCulture)}");
            }
        }

        // The baseline and candidate use distinct keys, but each must index every sampled append.
        List<StreamSummary> recent = (await daprClient.GetStateAsync<List<StreamSummary>>(Store, VerifiedRecentKey, cancellationToken: ct)
            ?? await daprClient.GetStateAsync<List<StreamSummary>>(Store, LegacyRecentKey, cancellationToken: ct))
            .ShouldNotBeNull();
        foreach (AggregateIdentity stream in streams)
        {
            await AssertCommittedStreamAsync(fixture, recent, stream, (Warmup + Samples) / streams.Length);
        }
    }

    private static IAggregateActor GetActor(DaprTestContainerFixture fixture, AggregateIdentity stream)
        => fixture.CreateObservedActorProxyFactory().CreateActorProxy<IAggregateActor>(
            new ActorId(stream.ActorId), fixture.AggregateActorTypeName);

    private static async Task<T> ReadIndexAsync<T>(DaprClient client, string key, CancellationToken ct)
        where T : class
        => (await client.GetStateAsync<T>(Store, key, ConsistencyMode.Strong, cancellationToken: ct)).ShouldNotBeNull();

    private static async Task AssertCommittedStreamAsync(
        DaprTestContainerFixture fixture, List<StreamSummary> recent, AggregateIdentity stream, int count)
    {
        IAggregateActor actor = GetActor(fixture, stream);
        EventEnvelope[] committed = await actor.ReadEventsBoundedRangeAsync(0, count, count, 128 * 1024);
        AggregateStreamMetadata metadata = await actor.GetStreamMetadataAsync();
        metadata.Exists.ShouldBeTrue();
        metadata.CurrentSequence.ShouldBe(count);
        committed.Length.ShouldBe(count);
        for (int index = 0; index < committed.Length; index++)
        {
            EventEnvelope envelope = committed[index];
            envelope.TenantId.ShouldBe(stream.TenantId);
            envelope.Domain.ShouldBe(stream.Domain);
            envelope.AggregateId.ShouldBe(stream.AggregateId);
            envelope.SequenceNumber.ShouldBe(index + 1);
        }

        StreamSummary row = recent.Single(entry => entry.AggregateId == stream.AggregateId);
        row.TenantId.ShouldBe(stream.TenantId);
        row.Domain.ShouldBe(stream.Domain);
        row.LastEventSequence.ShouldBe(metadata.CurrentSequence);
        row.EventCount.ShouldBe(committed.Length);
    }

    private static async Task AssertStorageAsync(
        DaprClient client, CancellationToken ct, params (AggregateIdentity Stream, long Count)[] streams)
    {
        long totalEvents = streams.Sum(stream => stream.Count);
        foreach (string scope in new[] { "all", streams[0].Stream.TenantId })
        {
            VerifiedStreamStorageScope verified = await ReadIndexAsync<VerifiedStreamStorageScope>(
                client, StreamActivityIndexKeys.VerifiedStorageScope(scope), ct);
            StorageOverview overview = verified.Overview;
            overview.TotalEventCount.ShouldBe(totalEvents);
            overview.TotalStreamCount.ShouldBe(streams.Length);
            overview.TenantBreakdown.ShouldHaveSingleItem().EventCount.ShouldBe(totalEvents);
            verified.HotStreams.Count.ShouldBe(streams.Length);
            foreach ((AggregateIdentity stream, long count) in streams)
            {
                StreamStorageInfo row = verified.HotStreams.Single(row => row.AggregateId == stream.AggregateId);
                row.TenantId.ShouldBe(stream.TenantId);
                row.Domain.ShouldBe(stream.Domain);
                row.EventCount.ShouldBe(count);
            }
        }
    }

    private static async Task<CommandStatusRecord> SubmitAndReadStatusAsync(
        DaprTestContainerFixture fixture, SubmitCommandHandler submit, AggregateIdentity stream, CancellationToken ct)
    {
        SubmitCommand command = NewIncrement(stream);
        await submit.Handle(command, ct);
        return (await fixture.CommandStatusStore.ReadStatusAsync(stream.TenantId, command.MessageId, ct)).ShouldNotBeNull();
    }

    private static SubmitCommandHandler CreateSubmission(DaprTestContainerFixture fixture, IStreamActivityTracker? tracker)
    {
        DaprClient client = fixture.Services.GetRequiredService<DaprClient>();
        return new SubmitCommandHandler(
            fixture.Services.GetRequiredService<ICommandStatusStore>(),
            new DaprCommandArchiveStore(client, Options.Create(new CommandStatusOptions { StateStoreName = Store }),
                NullLogger<DaprCommandArchiveStore>.Instance),
            new CommandRouter(fixture.CreateObservedActorProxyFactory(), Options.Create(new EventStoreActorOptions
            {
                AggregateActorTypeName = fixture.AggregateActorTypeName,
            }), NullLogger<CommandRouter>.Instance),
            null, tracker, new NoOpProjectionUpdateOrchestrator(), NullLogger<SubmitCommandHandler>.Instance);
    }

    private static DaprStreamActivityTracker CreateTracker(DaprClient client)
        => new(client, Options.Create(new CommandStatusOptions { StateStoreName = Store }),
            NullLogger<DaprStreamActivityTracker>.Instance);

    private static SubmitCommand NewIncrement(AggregateIdentity stream)
    {
        string id = UniqueIdHelper.GenerateSortableUniqueStringId();
        return new SubmitCommand(id, stream.TenantId, stream.Domain, stream.AggregateId,
            "IncrementCounter", "{}"u8.ToArray(), id, "activity-test");
    }

    private static double Percentile(double[] sorted, double fraction)
        => sorted[checked((int)Math.Ceiling(sorted.Length * fraction) - 1)];

    private static StateTransactionRequest ConditionalWrite(string key, int value, string etag)
        => new(key, JsonSerializer.SerializeToUtf8Bytes(value, _json), StateOperationType.Upsert, etag,
            options: new StateOptions { Concurrency = ConcurrencyMode.FirstWrite, Consistency = ConsistencyMode.Strong });
}
