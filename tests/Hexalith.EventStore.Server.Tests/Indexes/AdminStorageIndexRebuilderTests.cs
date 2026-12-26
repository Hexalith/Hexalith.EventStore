using System.Globalization;
using System.Text;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Indexes;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Indexes;

public sealed class AdminStorageIndexRebuilderTests
{
    private const string StoreName = "statestore";
    private readonly Dictionary<string, (byte[] Bytes, string ETag)> _state = new(StringComparer.Ordinal);
    private readonly HashSet<string> _readKeys = new(StringComparer.Ordinal);
    private readonly DaprClient _daprClient = Substitute.For<DaprClient>();
    private readonly IActorProxyFactory _actorProxyFactory = Substitute.For<IActorProxyFactory>();
    private readonly Dictionary<string, AggregateStreamMetadata> _actorMetadata = new(StringComparer.Ordinal);
    private readonly FakeTimeProvider _time = new(DateTimeOffset.Parse("2026-12-26T12:00:00Z", CultureInfo.InvariantCulture));
    private int _revision;
    private Func<string, bool>? _failSavePredicate;

    public AdminStorageIndexRebuilderTests()
    {
        WireStateStore();
        _ = _actorProxyFactory.CreateActorProxy<IAggregateActor>(Arg.Any<ActorId>(), "AggregateActor")
            .Returns(call =>
            {
                string actorId = call.ArgAt<ActorId>(0).GetId();
                IAggregateActor actor = Substitute.For<IAggregateActor>();
                _ = actor.GetStreamMetadataAsync().Returns(_ =>
                    _actorMetadata.TryGetValue(actorId, out AggregateStreamMetadata metadata)
                        ? metadata
                        : new AggregateStreamMetadata(false, 0));
                return actor;
            });
    }

    [Fact]
    public async Task RebuildAsync_RebuildsTwoTenantsIncludingAllFromAuthoritativeSourcesWithoutDoubleCountingOrCopyingLegacyAll()
    {
        // Seed authoritative streams for tenant "all" and tenant "tenant-a" (including case-distinct aggregates).
        SeedAuthoritativeStream("all", "orders", "Order-1", committedSequence: 4);
        SeedAuthoritativeStream("all", "orders", "order-1", committedSequence: 3);
        SeedAuthoritativeStream("tenant-a", "orders", "Alpha-1", committedSequence: 10);

        // Seed verified recent list with two of the three streams; third is provided as an evicted stream seed.
        Seed(StreamActivityIndexKeys.VerifiedRecent, new List<StreamSummary>
        {
            new("all", "orders", "Order-1", 4, _time.GetUtcNow(), 4, false, StreamStatus.Active),
            new("tenant-a", "orders", "Alpha-1", 10, _time.GetUtcNow(), 10, false, StreamStatus.Active),
        });

        // Seed versioned tenant "all" policy + unambiguous legacy tenant-a policy + versioned tenant "all" snapshot job + legacy tenant-a job.
        DateTimeOffset now = _time.GetUtcNow();
        Seed(StorageIndexKeys.TenantSnapshotPolicies("all"), ScopedStorageIndex<SnapshotPolicy>.ForTenant("all", [
            new SnapshotPolicy("all", "orders", "OrderAggregate", 25, now),
        ]));
        Seed("admin:storage-snapshot-policies:tenant-a", new List<SnapshotPolicy>
        {
            new("tenant-a", "orders", "OrderAggregate", 50, now),
        });
        Seed(StorageIndexKeys.TenantSnapshotJobs("all"), ScopedStorageIndex<SnapshotJob>.ForTenant("all", [
            new SnapshotJob("op-all-1", "all", "orders", "Order-1", 4, SnapshotJobStatus.Done, now, now, "k1", null, null),
        ]));
        Seed("admin:storage-snapshot-jobs:tenant-a", new List<SnapshotJob>
        {
            new("op-a-1", "tenant-a", "orders", "Alpha-1", 10, SnapshotJobStatus.Done, now, now, "k2", null, null),
        });

        // Poison ALL legacy ambiguous ":all" buckets and legacy compaction buckets!
        Seed("admin:storage-overview:all", new StorageOverview(99999, null, [new TenantStorageInfo("poison", 99999, null, null)], 999));
        Seed("admin:storage-hot-streams:all", new List<StreamStorageInfo> { new("poison", "orders", "bad", "OrdersAggregate", 99999, null, false, null) });
        Seed("admin:storage-stream-count:all", 999L);
        Seed(StreamActivityIndexKeys.VerifiedStorageScope("all"), new VerifiedStreamStorageScope(
            new StorageOverview(99999, null, [new TenantStorageInfo("poison", 99999, null, null)], 999),
            [new("poison", "orders", "bad", "OrdersAggregate", 99999, null, false, null)]));
        Seed("admin:storage-snapshot-policies:all", new List<SnapshotPolicy> { new("poison", "orders", "PoisonAggregate", 999, now) });
        Seed("admin:storage-compaction-jobs:all", new List<CompactionJob> { new("op-poison", "poison", null, CompactionJobStatus.Completed, now, now, 999, null, null) });
        Seed("admin:storage-compaction-jobs:tenant-a", new List<CompactionJob> { new("op-legacy-a", "tenant-a", null, CompactionJobStatus.Completed, now, now, 10, null, null) });
        Seed("admin:storage-snapshot-jobs:all", new List<SnapshotJob> { new("op-poison-snap", "poison", "orders", "bad", 99, SnapshotJobStatus.Done, now, now, "k", null, null) });

        AdminStorageIndexRebuilder rebuilder = CreateRebuilder();
        var request = new StorageIndexRebuildRequest(
            ["TENANT-A", "ALL", "all"],
            [new StorageRebuildStreamSeed("ALL", "Orders", "order-1")]);

        StorageIndexRebuildResult first = await rebuilder.RebuildAsync(request, TestContext.Current.CancellationToken);

        first.Completed.ShouldBeTrue();
        first.ResumedFromCheckpoint.ShouldBeFalse();
        first.RebuiltTenants.ShouldBe(["all", "tenant-a"]);
        first.GlobalOverview.ShouldNotBeNull();
        first.GlobalOverview.TotalEventCount.ShouldBe(17); // 4 + 3 + 10
        first.GlobalOverview.TotalStreamCount.ShouldBe(3);
        first.GlobalSnapshotPolicyCount.ShouldBe(2);
        first.GlobalSnapshotJobCount.ShouldBe(2);

        // Verify persisted per-tenant and global scopes (zero double counting, zero poisoned rows).
        VerifiedStreamStorageScope allScope = Read<VerifiedStreamStorageScope>(StorageIndexKeys.TenantVerifiedStorageScope("all"))!;
        StorageIndexScopeValidator.TryValidateStorageScope(allScope, "all", out string? allErr).ShouldBeTrue(allErr);
        allScope.Overview.TotalEventCount.ShouldBe(7);
        allScope.Overview.TotalStreamCount.ShouldBe(2);
        allScope.HotStreams.Select(s => (s.AggregateId, s.EventCount)).ShouldBe([("Order-1", 4L), ("order-1", 3L)]);
        Read<StorageOverview>(StorageIndexKeys.TenantStorageOverview("all"))!.TotalEventCount.ShouldBe(7);
        Read<long?>(StorageIndexKeys.TenantStreamCount("all")).ShouldBe(2);

        VerifiedStreamStorageScope tenantAScope = Read<VerifiedStreamStorageScope>(StorageIndexKeys.TenantVerifiedStorageScope("tenant-a"))!;
        StorageIndexScopeValidator.TryValidateStorageScope(tenantAScope, "tenant-a", out string? aErr).ShouldBeTrue(aErr);
        tenantAScope.Overview.TotalEventCount.ShouldBe(10);
        tenantAScope.Overview.TotalStreamCount.ShouldBe(1);

        VerifiedStreamStorageScope globalScope = Read<VerifiedStreamStorageScope>(StorageIndexKeys.GlobalVerifiedStorageScope)!;
        StorageIndexScopeValidator.TryValidateStorageScope(globalScope, null, out string? gErr).ShouldBeTrue(gErr);
        globalScope.Overview.TotalEventCount.ShouldBe(17);
        globalScope.Overview.TotalStreamCount.ShouldBe(3);
        globalScope.Overview.TenantBreakdown.Select(t => (t.TenantId, t.EventCount)).ShouldBe([("all", 7L), ("tenant-a", 10L)]);
        globalScope.HotStreams.Select(s => (s.TenantId, s.AggregateId, s.EventCount))
            .ShouldBe([("tenant-a", "Alpha-1", 10L), ("all", "Order-1", 4L), ("all", "order-1", 3L)]);

        // Verify snapshot policies and snapshot jobs unioned cleanly.
        ScopedStorageIndex<SnapshotPolicy> globalPolicies = Read<ScopedStorageIndex<SnapshotPolicy>>(StorageIndexKeys.GlobalSnapshotPolicies)!;
        StorageIndexScopeValidator.TryValidateSnapshotPolicies(globalPolicies, null, out _).ShouldBeTrue();
        globalPolicies.Items.Select(p => (p.TenantId, p.IntervalEvents)).ShouldBe([("all", 25), ("tenant-a", 50)]);

        ScopedStorageIndex<SnapshotJob> globalJobs = Read<ScopedStorageIndex<SnapshotJob>>(StorageIndexKeys.GlobalSnapshotJobs)!;
        StorageIndexScopeValidator.TryValidateSnapshotJobs(globalJobs, null, out _).ShouldBeTrue();
        globalJobs.Items.Select(j => j.OperationId).OrderBy(x => x, StringComparer.Ordinal).ShouldBe(["op-a-1", "op-all-1"]);

        // Compaction jobs have no authoritative source -> unavailable, never written or copied.
        StorageIndexFamilyRebuildReport compaction = first.Families.Single(f => f.FamilyName == "compaction-jobs");
        compaction.Status.ShouldBe(StorageIndexFamilyStatus.UnavailableNoAuthoritativeSource);
        compaction.GlobalRebuilt.ShouldBeFalse();
        compaction.RepopulationGuidance.ShouldNotBeNullOrWhiteSpace();
        _state.ContainsKey(StorageIndexKeys.GlobalCompactionJobs).ShouldBeFalse();
        _state.ContainsKey(StorageIndexKeys.TenantCompactionJobs("all")).ShouldBeFalse();
        _state.ContainsKey(StorageIndexKeys.TenantCompactionJobs("tenant-a")).ShouldBeFalse();

        // Ambiguous legacy ":all" buckets were NEVER read!
        _readKeys.ShouldNotContain("admin:storage-overview:all");
        _readKeys.ShouldNotContain("admin:storage-hot-streams:all");
        _readKeys.ShouldNotContain("admin:storage-stream-count:all");
        _readKeys.ShouldNotContain(StreamActivityIndexKeys.VerifiedStorageScope("all"));
        _readKeys.ShouldNotContain("admin:storage-snapshot-policies:all");
        _readKeys.ShouldNotContain("admin:storage-compaction-jobs:all");
        _readKeys.ShouldNotContain("admin:storage-compaction-jobs:tenant-a");
        _readKeys.ShouldNotContain("admin:storage-snapshot-jobs:all");

        // Re-running rebuild is strictly idempotent (identical totals and rows).
        StorageIndexRebuildResult rerun = await rebuilder.RebuildAsync(request with { ForceRestart = true }, TestContext.Current.CancellationToken);
        JsonSerializer.Serialize(rerun.GlobalOverview).ShouldBe(JsonSerializer.Serialize(first.GlobalOverview));
        JsonSerializer.Serialize(Read<VerifiedStreamStorageScope>(StorageIndexKeys.GlobalVerifiedStorageScope))
            .ShouldBe(JsonSerializer.Serialize(globalScope));
        JsonSerializer.Serialize(Read<VerifiedStreamStorageScope>(StorageIndexKeys.TenantVerifiedStorageScope("all")))
            .ShouldBe(JsonSerializer.Serialize(allScope));
        JsonSerializer.Serialize(Read<ScopedStorageIndex<SnapshotPolicy>>(StorageIndexKeys.GlobalSnapshotPolicies))
            .ShouldBe(JsonSerializer.Serialize(globalPolicies));
    }

    [Fact]
    public async Task RebuildAsync_ResumesAfterInterruptionAndProducesIdenticalTotalsAndRows()
    {
        SeedAuthoritativeStream("all", "orders", "all-1", committedSequence: 6);
        SeedAuthoritativeStream("tenant-a", "orders", "a-1", committedSequence: 9);
        Seed(StreamActivityIndexKeys.VerifiedRecent, new List<StreamSummary>
        {
            new("all", "orders", "all-1", 6, _time.GetUtcNow(), 6, false, StreamStatus.Active),
            new("tenant-a", "orders", "a-1", 9, _time.GetUtcNow(), 9, false, StreamStatus.Active),
        });

        // Inject interruption right when committing tenant-a (after tenant "all" has already committed and checkpointed).
        _failSavePredicate = key => key == StorageIndexKeys.TenantVerifiedStorageScope("tenant-a");

        AdminStorageIndexRebuilder rebuilder = CreateRebuilder();
        var request = new StorageIndexRebuildRequest(["all", "tenant-a"]);

        _ = await Should.ThrowAsync<IOException>(() => rebuilder.RebuildAsync(request, TestContext.Current.CancellationToken));

        // Verify partial state before resume: "all" is committed, "tenant-a" and "global" are NOT yet written, checkpoint is incomplete.
        StorageIndexRebuildCheckpoint partialCheckpoint = Read<StorageIndexRebuildCheckpoint>(StorageIndexKeys.RebuildCheckpoint)!;
        partialCheckpoint.Completed.ShouldBeFalse();
        partialCheckpoint.CompletedActivityTenants.ShouldBe(["all"]);
        partialCheckpoint.GlobalActivityCompleted.ShouldBeFalse();
        _state.ContainsKey(StorageIndexKeys.TenantVerifiedStorageScope("all")).ShouldBeTrue();
        _state.ContainsKey(StorageIndexKeys.TenantVerifiedStorageScope("tenant-a")).ShouldBeFalse();
        _state.ContainsKey(StorageIndexKeys.GlobalVerifiedStorageScope).ShouldBeFalse();

        // Clear fault and resume!
        _failSavePredicate = null;
        StorageIndexRebuildResult resumed = await rebuilder.RebuildAsync(request, TestContext.Current.CancellationToken);

        resumed.ResumedFromCheckpoint.ShouldBeTrue();
        resumed.RunId.ShouldBe(partialCheckpoint.RunId);
        resumed.Completed.ShouldBeTrue();
        resumed.GlobalOverview!.TotalEventCount.ShouldBe(15);
        resumed.GlobalOverview.TotalStreamCount.ShouldBe(2);
        resumed.GlobalOverview.TenantBreakdown.Select(t => (t.TenantId, t.EventCount)).ShouldBe([("all", 6L), ("tenant-a", 9L)]);

        // Re-running a fresh pass yields identical persisted totals and rows.
        StorageIndexRebuildResult fresh = await rebuilder.RebuildAsync(request with { ForceRestart = true }, TestContext.Current.CancellationToken);
        fresh.ResumedFromCheckpoint.ShouldBeFalse();
        JsonSerializer.Serialize(fresh.GlobalOverview).ShouldBe(JsonSerializer.Serialize(resumed.GlobalOverview));
    }

    [Fact]
    public async Task RebuildAsync_WithMissingLiteralAllPoliciesAndPoisonedLegacyTenant_WithholdsUnverifiableScopesAndRecordsGuidance()
    {
        DateTimeOffset now = _time.GetUtcNow();
        // Legacy tenant-a policy list poisoned with foreign tenant row!
        Seed("admin:storage-snapshot-policies:tenant-a", new List<SnapshotPolicy>
        {
            new("tenant-a", "orders", "OrderAggregate", 50, now),
            new("foreign", "orders", "OrderAggregate", 50, now),
        });
        // Legacy ambiguous ":all" bucket present (MUST NEVER be copied!).
        Seed("admin:storage-snapshot-policies:all", new List<SnapshotPolicy>
        {
            new("all", "orders", "OrderAggregate", 25, now),
        });

        AdminStorageIndexRebuilder rebuilder = CreateRebuilder();
        StorageIndexRebuildResult result = await rebuilder.RebuildAsync(
            new StorageIndexRebuildRequest(["all", "tenant-a"]),
            TestContext.Current.CancellationToken);

        StorageIndexFamilyRebuildReport policyReport = result.Families.Single(f => f.FamilyName == "snapshot-policies");
        policyReport.Status.ShouldBe(StorageIndexFamilyStatus.UnavailableNoAuthoritativeSource);
        policyReport.TenantsRebuilt.ShouldBe(0);
        policyReport.GlobalRebuilt.ShouldBeFalse();
        policyReport.RepopulationGuidance.ShouldNotBeNullOrWhiteSpace();
        result.GlobalSnapshotPolicyCount.ShouldBeNull();

        _state.ContainsKey(StorageIndexKeys.TenantSnapshotPolicies("all")).ShouldBeFalse();
        _state.ContainsKey(StorageIndexKeys.TenantSnapshotPolicies("tenant-a")).ShouldBeFalse();
        _state.ContainsKey(StorageIndexKeys.GlobalSnapshotPolicies).ShouldBeFalse();
        _readKeys.ShouldNotContain("admin:storage-snapshot-policies:all");
    }

    [Theory]
    [InlineData("system")]
    [InlineData("")]
    [InlineData("bad:tenant")]
    public async Task RebuildAsync_RejectsInvalidOrReservedTenants(string invalidTenant)
    {
        AdminStorageIndexRebuilder rebuilder = CreateRebuilder();
        _ = await Should.ThrowAsync<ArgumentException>(() =>
            rebuilder.RebuildAsync(new StorageIndexRebuildRequest([invalidTenant]), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RebuildAsync_AdvancesStorageWatermarkSoSubsequentLiveCommitDoesNotDoubleCount()
    {
        // Actor has 10 committed events, while watermark is absent (e.g. pre-7.23 stream or prior advisory failure).
        var id = new AggregateIdentity("tenant-a", "orders", "order-1");
        _actorMetadata[id.ActorId] = new AggregateStreamMetadata(true, 10);

        AdminStorageIndexRebuilder rebuilder = CreateRebuilder();
        _ = await rebuilder.RebuildAsync(
            new StorageIndexRebuildRequest(["tenant-a"], [new StorageRebuildStreamSeed("tenant-a", "orders", "order-1")]),
            TestContext.Current.CancellationToken);

        // Next live commit (event 11) must advance totals to 11 events / 1 stream, never 21 events / 2 streams!
        var tracker = new DaprStreamActivityTracker(
            _daprClient,
            Options.Create(new CommandStatusOptions { StateStoreName = StoreName }),
            NullLogger<DaprStreamActivityTracker>.Instance);
        await tracker.TrackCommittedAsync(id, 11, 1, _time.GetUtcNow().AddMinutes(1), TestContext.Current.CancellationToken);

        VerifiedStreamStorageScope tenantScope = Read<VerifiedStreamStorageScope>(StorageIndexKeys.TenantVerifiedStorageScope("tenant-a"))!;
        StorageIndexScopeValidator.TryValidateStorageScope(tenantScope, "tenant-a", out string? tErr).ShouldBeTrue(tErr);
        tenantScope.Overview.TotalEventCount.ShouldBe(11);
        tenantScope.Overview.TotalStreamCount.ShouldBe(1);

        VerifiedStreamStorageScope globalScope = Read<VerifiedStreamStorageScope>(StorageIndexKeys.GlobalVerifiedStorageScope)!;
        StorageIndexScopeValidator.TryValidateStorageScope(globalScope, null, out string? gErr).ShouldBeTrue(gErr);
        globalScope.Overview.TotalEventCount.ShouldBe(11);
        globalScope.Overview.TotalStreamCount.ShouldBe(1);
    }

    [Fact]
    public async Task RebuildAsync_RerunWithForceRestartAfterLegacyV2_IsStrictlyIdempotent()
    {
        // Legacy v2 tenant scope claims 105 streams (100 in HotStreams + 5 evicted), with no VerifiedRecent rows.
        List<StreamStorageInfo> hot100 = [];
        for (int i = 1; i <= 100; i++)
        {
            string aggId = $"stream-{i:D3}";
            SeedAuthoritativeStream("tenant-a", "orders", aggId, committedSequence: 2);
            hot100.Add(new StreamStorageInfo("tenant-a", "orders", aggId, "OrdersAggregate", 2, null, false, null));
        }

        var legacyOverview = new StorageOverview(210, null, [new TenantStorageInfo("tenant-a", 210, null, null)], 105, StorageIndexStatus.Populated);
        Seed("admin:storage-activity:v2:scope:tenant-a", new VerifiedStreamStorageScope(legacyOverview, hot100));

        AdminStorageIndexRebuilder rebuilder = CreateRebuilder();
        var request = new StorageIndexRebuildRequest(["tenant-a"]);

        StorageIndexRebuildResult run1 = await rebuilder.RebuildAsync(request, TestContext.Current.CancellationToken);
        string run1ScopeJson = JsonSerializer.Serialize(Read<VerifiedStreamStorageScope>(StorageIndexKeys.TenantVerifiedStorageScope("tenant-a")));

        StorageIndexRebuildResult run2 = await rebuilder.RebuildAsync(request with { ForceRestart = true }, TestContext.Current.CancellationToken);
        string run2ScopeJson = JsonSerializer.Serialize(Read<VerifiedStreamStorageScope>(StorageIndexKeys.TenantVerifiedStorageScope("tenant-a")));

        run2ScopeJson.ShouldBe(run1ScopeJson);
        JsonSerializer.Serialize(run2.GlobalOverview).ShouldBe(JsonSerializer.Serialize(run1.GlobalOverview));
    }

    [Fact]
    public async Task RebuildAsync_CorruptOrPoisonedV2PoliciesAndJobs_AreWithheldNotWipedOrRolledBack()
    {
        DateTimeOffset now = _time.GetUtcNow();
        // Corrupt JSON in v2 tenant-a policies + poisoned foreign-tenant envelope in v2 tenant-b policies,
        // plus valid legacy buckets for both AND a pre-existing incomplete global key!
        SeedRaw(StorageIndexKeys.TenantSnapshotPolicies("tenant-a"), "{not-valid-json");
        Seed(StorageIndexKeys.TenantSnapshotPolicies("tenant-b"), ScopedStorageIndex<SnapshotPolicy>.ForTenant("tenant-b", [
            new SnapshotPolicy("foreign", "orders", "OrderAggregate", 50, now),
        ]));
        Seed("admin:storage-snapshot-policies:tenant-a", new List<SnapshotPolicy> { new("tenant-a", "orders", "OldA", 50, now) });
        Seed("admin:storage-snapshot-policies:tenant-b", new List<SnapshotPolicy> { new("tenant-b", "orders", "OldB", 50, now) });
        Seed(StorageIndexKeys.GlobalSnapshotPolicies, ScopedStorageIndex<SnapshotPolicy>.Global([
            new SnapshotPolicy("tenant-a", "orders", "StaleGlobal", 50, now),
        ]));

        // Same for snapshot jobs.
        SeedRaw(StorageIndexKeys.TenantSnapshotJobs("tenant-a"), "{not-valid-json");
        Seed(StorageIndexKeys.TenantSnapshotJobs("tenant-b"), ScopedStorageIndex<SnapshotJob>.ForTenant("tenant-b", [
            new SnapshotJob("op-foreign", "foreign", "orders", "a-1", 1, SnapshotJobStatus.Done, now, now, "k", null, null),
        ]));
        Seed("admin:storage-snapshot-jobs:tenant-a", new List<SnapshotJob>
        {
            new("op-old-a", "tenant-a", "orders", "a-1", 1, SnapshotJobStatus.Done, now, now, "k", null, null),
        });
        Seed(StorageIndexKeys.GlobalSnapshotJobs, ScopedStorageIndex<SnapshotJob>.Global([
            new SnapshotJob("op-stale", "tenant-a", "orders", "a-1", 1, SnapshotJobStatus.Done, now, now, "k", null, null),
        ]));

        AdminStorageIndexRebuilder rebuilder = CreateRebuilder();
        StorageIndexRebuildResult result = await rebuilder.RebuildAsync(
            new StorageIndexRebuildRequest(["tenant-a", "tenant-b"]),
            TestContext.Current.CancellationToken);

        StorageIndexFamilyRebuildReport policyReport = result.Families.Single(f => f.FamilyName == "snapshot-policies");
        policyReport.Status.ShouldBe(StorageIndexFamilyStatus.UnavailableNoAuthoritativeSource);
        policyReport.GlobalRebuilt.ShouldBeFalse();
        policyReport.TenantsRebuilt.ShouldBe(0);
        // Corrupted v2 tenant keys were NOT wiped to [] or rolled back to legacy!
        Encoding.UTF8.GetString(_state[StorageIndexKeys.TenantSnapshotPolicies("tenant-a")].Bytes).ShouldBe("{not-valid-json");
        Read<ScopedStorageIndex<SnapshotPolicy>>(StorageIndexKeys.TenantSnapshotPolicies("tenant-b"))!.Items.Single().TenantId.ShouldBe("foreign");
        // Incomplete global policy key was actively cleared/withheld!
        _state.ContainsKey(StorageIndexKeys.GlobalSnapshotPolicies).ShouldBeFalse();

        StorageIndexFamilyRebuildReport jobReport = result.Families.Single(f => f.FamilyName == "snapshot-jobs");
        jobReport.Status.ShouldBe(StorageIndexFamilyStatus.UnavailableNoAuthoritativeSource);
        jobReport.GlobalRebuilt.ShouldBeFalse();
        jobReport.TenantsRebuilt.ShouldBe(0);
        Encoding.UTF8.GetString(_state[StorageIndexKeys.TenantSnapshotJobs("tenant-a")].Bytes).ShouldBe("{not-valid-json");
        _state.ContainsKey(StorageIndexKeys.GlobalSnapshotJobs).ShouldBeFalse();
    }

    [Fact]
    public async Task RebuildAsync_PoisonedJsonViolatingRecordConstructorGuards_IsHandledFailClosed()
    {
        SeedAuthoritativeStream("tenant-a", "orders", "order-1", committedSequence: 5);
        Seed(StreamActivityIndexKeys.VerifiedRecent, new List<StreamSummary>
        {
            new("tenant-a", "orders", "order-1", 5, _time.GetUtcNow(), 5, false, StreamStatus.Active),
        });
        // JSON payload whose null tenantBreakdown throws ArgumentNullException in StorageOverview constructor!
        SeedRaw(
            StorageIndexKeys.TenantVerifiedStorageScope("tenant-a"),
            "{\"scopeKind\":\"tenant\",\"scopeTenantId\":\"tenant-a\",\"overview\":{\"totalEventCount\":1,\"tenantBreakdown\":null},\"hotStreams\":[]}");
        // Legacy policy JSON with empty tenantId throws ArgumentException in SnapshotPolicy constructor!
        SeedRaw(
            "admin:storage-snapshot-policies:tenant-a",
            "[{\"tenantId\":\"\",\"domain\":\"orders\",\"aggregateType\":\"Order\",\"intervalEvents\":10,\"createdAtUtc\":\"2026-12-26T12:00:00Z\"}]");

        AdminStorageIndexRebuilder rebuilder = CreateRebuilder();
        StorageIndexRebuildResult result = await rebuilder.RebuildAsync(
            new StorageIndexRebuildRequest(["tenant-a"]),
            TestContext.Current.CancellationToken);

        result.Completed.ShouldBeTrue();
        result.GlobalOverview!.TotalEventCount.ShouldBe(5);
        result.GlobalOverview.TotalStreamCount.ShouldBe(1);
        result.Families.Single(f => f.FamilyName == "snapshot-policies").Status
            .ShouldBe(StorageIndexFamilyStatus.UnavailableNoAuthoritativeSource);
        _state.ContainsKey(StorageIndexKeys.TenantSnapshotPolicies("tenant-a")).ShouldBeFalse();
    }

    [Fact]
    public async Task RebuildAsync_WhenActorReportsStreamDoesNotExist_IgnoresOrphanedWatermark()
    {
        // Purged stream: VerifiedRecent + v2 watermark exist, but IAggregateActor reports Exists=false!
        var purgedId = new AggregateIdentity("tenant-a", "orders", "purged-1");
        _actorMetadata[purgedId.ActorId] = new AggregateStreamMetadata(false, 0);
        Seed(StorageIndexKeys.StreamActivityWatermark(purgedId.ActorId), 42L);
        Seed(StreamActivityIndexKeys.VerifiedRecent, new List<StreamSummary>
        {
            new("tenant-a", "orders", "purged-1", 42, _time.GetUtcNow(), 42, false, StreamStatus.Active),
        });

        AdminStorageIndexRebuilder rebuilder = CreateRebuilder();
        StorageIndexRebuildResult result = await rebuilder.RebuildAsync(
            new StorageIndexRebuildRequest(["tenant-a"]),
            TestContext.Current.CancellationToken);

        result.GlobalOverview!.TotalEventCount.ShouldBe(0);
        result.GlobalOverview.TotalStreamCount.ShouldBe(0);
        Read<VerifiedStreamStorageScope>(StorageIndexKeys.TenantVerifiedStorageScope("tenant-a"))!.Overview.TotalEventCount.ShouldBe(0);
    }

    private AdminStorageIndexRebuilder CreateRebuilder()
        => new(
            _daprClient,
            Options.Create(new CommandStatusOptions { StateStoreName = StoreName }),
            NullLogger<AdminStorageIndexRebuilder>.Instance,
            _actorProxyFactory,
            _time);

    private void SeedAuthoritativeStream(string tenantId, string domain, string aggregateId, long committedSequence)
    {
        var id = new AggregateIdentity(tenantId, domain, aggregateId);
        _actorMetadata[id.ActorId] = new AggregateStreamMetadata(true, committedSequence);
        Seed(StorageIndexKeys.StreamActivityWatermark(id.ActorId), committedSequence);
    }

    private void Seed<T>(string key, T value)
        => _state[key] = (JsonSerializer.SerializeToUtf8Bytes(value), (++_revision).ToString(CultureInfo.InvariantCulture));

    private void SeedRaw(string key, string rawJson)
        => _state[key] = (Encoding.UTF8.GetBytes(rawJson), (++_revision).ToString(CultureInfo.InvariantCulture));

    private T? Read<T>(string key)
        => _state.TryGetValue(key, out var entry) ? JsonSerializer.Deserialize<T>(entry.Bytes) : default;

    private void WireStateStore()
    {
        WireGet<StorageIndexRebuildCheckpoint>();
        WireGet<List<StreamSummary>>();
        WireGet<VerifiedStreamStorageScope>();
        WireGet<long?>();
        WireGet<StreamStorageInfo>();
        WireGet<ScopedStorageIndex<SnapshotPolicy>>();
        WireGet<List<SnapshotPolicy>>();
        WireGet<ScopedStorageIndex<SnapshotJob>>();
        WireGet<List<SnapshotJob>>();

        WireGetETag<VerifiedStreamStorageScope>();
        WireGetETag<long?>();
        WireGetETag<List<StreamSummary>>();

        WireSave<StorageIndexRebuildCheckpoint>();
        WireSave<ScopedStorageIndex<SnapshotPolicy>>();
        WireSave<ScopedStorageIndex<SnapshotJob>>();

        _ = _daprClient.DeleteStateAsync(
                StoreName, Arg.Any<string>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _ = _state.Remove(call.ArgAt<string>(1));
                return Task.CompletedTask;
            });

        _ = _daprClient.ExecuteStateTransactionAsync(
                StoreName, Arg.Any<IReadOnlyList<StateTransactionRequest>>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                IReadOnlyList<StateTransactionRequest> ops = call.ArgAt<IReadOnlyList<StateTransactionRequest>>(1);
                foreach (StateTransactionRequest op in ops)
                {
                    if (_failSavePredicate is not null && _failSavePredicate(op.Key))
                    {
                        throw new IOException($"Injected interruption on '{op.Key}'.");
                    }
                }

                foreach (StateTransactionRequest op in ops)
                {
                    _state[op.Key] = (op.Value!, (++_revision).ToString(CultureInfo.InvariantCulture));
                }

                return Task.CompletedTask;
            });
    }

    private void WireGetETag<T>()
        => _ = _daprClient.GetStateAndETagAsync<T>(
                StoreName, Arg.Any<string>(), ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string key = call.ArgAt<string>(1);
                _ = _readKeys.Add(key);
                return (Read<T>(key)!, _state.TryGetValue(key, out var item) ? item.ETag : string.Empty);
            });

    private void WireGet<T>()
        => _ = _daprClient.GetStateAsync<T>(
                StoreName, Arg.Any<string>(), ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string key = call.ArgAt<string>(1);
                _ = _readKeys.Add(key);
                return Read<T>(key)!;
            });

    private void WireSave<T>()
        => _ = _daprClient.SaveStateAsync(
                StoreName, Arg.Any<string>(), Arg.Any<T>(), cancellationToken: Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                string key = call.ArgAt<string>(1);
                if (_failSavePredicate is not null && _failSavePredicate(key))
                {
                    throw new IOException($"Injected interruption on '{key}'.");
                }

                Seed(key, call.ArgAt<T>(2));
                return Task.CompletedTask;
            });
}
