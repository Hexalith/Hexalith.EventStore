#pragma warning disable CS8620 // Nullability mismatch in NSubstitute Returns() with nullable Dapr client methods

using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Services;
using Hexalith.EventStore.Admin.Server.Tests.Helpers;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Hexalith.EventStore.Admin.Server.Tests.Services;

public class DaprStorageQueryServiceTests {
    private const string StateStoreName = "statestore";

    private static DaprStorageQueryService CreateService(
        DaprClient? daprClient = null,
        ILogger<DaprStorageQueryService>? logger = null) {
        daprClient ??= Substitute.For<DaprClient>();
        IOptions<AdminServerOptions> options = Options.Create(new AdminServerOptions {
            StateStoreName = StateStoreName,
        });

        return new DaprStorageQueryService(
            daprClient,
            options,
            logger ?? NullLogger<DaprStorageQueryService>.Instance);
    }

    private static StreamStorageInfo CreateStreamInfo(string tenantId, string aggregateId, long eventCount)
        => new(tenantId, "Counter", aggregateId, "CounterAggregate", eventCount, 1024, false, null);

    // === GetStorageOverviewAsync ===

    [Theory]
    [InlineData("tenant-a", false)]
    [InlineData("all", true)]
    public async Task StorageQueriesWithholdUnverifiedOrUnattributableScope(string tenantId, bool hasVerifiedScope) {
        DaprClient daprClient = Substitute.For<DaprClient>();
        string overviewKey = $"admin:storage-overview:{tenantId}";
        string hotKey = $"admin:storage-hot-streams:{tenantId}";
        _ = daprClient.GetStateAsync<StorageOverview>(
            StateStoreName,
            overviewKey,
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => new StorageOverview(900, null, [], 700));
        _ = daprClient.GetStateAsync<List<StreamStorageInfo>>(
            StateStoreName,
            hotKey,
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => new List<StreamStorageInfo> { CreateStreamInfo("tenant-a", "counter-1", 900) });

        if (hasVerifiedScope) {
            _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
                StateStoreName, StreamActivityIndexKeys.VerifiedStorageScope("all"), ConsistencyMode.Strong, cancellationToken: Arg.Any<CancellationToken>())
                .Returns(_ => new VerifiedStreamStorageScope(new StorageOverview(900, null, [], 700),
                    [CreateStreamInfo("tenant-a", "counter-1", 900)]));
        }

        DaprStorageQueryService service = CreateService(daprClient);

        (await service.GetStorageOverviewAsync(tenantId)).IndexStatus.ShouldBe(StorageIndexStatus.MissingWriter);
        (await service.GetHotStreamsAsync(tenantId, 10)).ShouldBeEmpty();
        _ = daprClient.DidNotReceive().GetStateAsync<StorageOverview>(
            StateStoreName,
            overviewKey,
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
        _ = daprClient.DidNotReceive().GetStateAsync<List<StreamStorageInfo>>(
            StateStoreName,
            hotKey,
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StorageQueriesCanonicalizeTenantScopeBeforeReadingVerifiedKey() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var expectedOverview = new StorageOverview(42, null, [new TenantStorageInfo("tenant-a", 42, null, null)], 2);
        var expectedHot = new List<StreamStorageInfo> { CreateStreamInfo("tenant-a", "counter-1", 42) };
        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StreamActivityIndexKeys.VerifiedStorageScope("tenant-a"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => new VerifiedStreamStorageScope(expectedOverview, expectedHot));

        DaprStorageQueryService service = CreateService(daprClient);

        (await service.GetStorageOverviewAsync("TENANT-A")).TotalEventCount.ShouldBe(42);
        (await service.GetHotStreamsAsync("TENANT-A", 10)).ShouldHaveSingleItem().EventCount.ShouldBe(42);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("system")]
    [InlineData("bad:tenant")]
    public async Task StorageQueriesRejectInvalidOrReservedTenantScope(string invalidTenant) {
        DaprClient daprClient = Substitute.For<DaprClient>();
        DaprStorageQueryService service = CreateService(daprClient);

        _ = await Should.ThrowAsync<ArgumentException>(() => service.GetStorageOverviewAsync(invalidTenant));
        _ = await Should.ThrowAsync<ArgumentException>(() => service.GetHotStreamsAsync(invalidTenant, 10));
        daprClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task GetHotStreamsAsync_ReturnsEmpty_WhenVerifiedHotStreamsIsNull() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StreamActivityIndexKeys.VerifiedStorageScope("tenant-a"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => new VerifiedStreamStorageScope(new StorageOverview(10, null, [], 1), null!));

        DaprStorageQueryService service = CreateService(daprClient);

        IReadOnlyList<StreamStorageInfo> result = await service.GetHotStreamsAsync("tenant-a", 10);

        result.ShouldBeEmpty();
    }

    [Fact]
    public async Task StorageQueriesLogWarning_WhenVerifiedIndexIsMissing() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            Arg.Any<string>(),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (VerifiedStreamStorageScope?)null);
        var logger = new RecordingLogger<DaprStorageQueryService>();
        DaprStorageQueryService service = CreateService(daprClient, logger);

        _ = await service.GetStorageOverviewAsync("tenant-a");
        _ = await service.GetHotStreamsAsync("tenant-a", 10);

        string expectedKey = StreamActivityIndexKeys.VerifiedStorageScope("tenant-a");
        logger.Records.Count(r => r.Level == LogLevel.Warning && r.Message.Contains(expectedKey, StringComparison.Ordinal)).ShouldBe(2);
    }

    [Fact]
    public async Task GetStorageOverviewAsync_ReturnsOverview_WhenIndexExists() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var expected = new StorageOverview(1000, 50000, [], 10);

        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StreamActivityIndexKeys.VerifiedStorageScope("tenant-a"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => new VerifiedStreamStorageScope(expected, []));

        DaprStorageQueryService service = CreateService(daprClient);

        StorageOverview result = await service.GetStorageOverviewAsync("tenant-a");

        result.TotalEventCount.ShouldBe(1000);
        result.TotalSizeBytes.ShouldBe(50000);
        result.TotalStreamCount.ShouldBe(10);
    }

    [Fact]
    public async Task GetStorageOverviewAsync_UsesAllScope_WhenTenantIdIsNull() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var expected = new StorageOverview(5000, 250000, [], 50);

        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StreamActivityIndexKeys.VerifiedStorageScope("all"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => new VerifiedStreamStorageScope(expected, []));

        DaprStorageQueryService service = CreateService(daprClient);

        StorageOverview result = await service.GetStorageOverviewAsync(null);

        result.TotalEventCount.ShouldBe(5000);
    }

    [Fact]
    public async Task GetStorageOverviewAsync_ReturnsMissingWriter_WhenIndexNotFound() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            Arg.Any<string>(),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (VerifiedStreamStorageScope?)null);

        DaprStorageQueryService service = CreateService(daprClient);

        StorageOverview result = await service.GetStorageOverviewAsync("tenant-a");

        result.TotalEventCount.ShouldBe(0);
        result.TotalStreamCount.ShouldBeNull();
        result.IndexStatus.ShouldBe(StorageIndexStatus.MissingWriter);
    }

    [Fact]
    public async Task GetStorageOverviewAsync_Throws_WhenExceptionThrown() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            Arg.Any<string>(),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("State store down"));

        DaprStorageQueryService service = CreateService(daprClient);

        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => service.GetStorageOverviewAsync("tenant-a"));
    }

    [Fact]
    public async Task GetStorageOverviewAsync_PropagatesCancellation() {
        using CancellationTokenSource cts = new();
        await cts.CancelAsync();

        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            Arg.Any<string>(),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns<VerifiedStreamStorageScope?>(_ => throw new OperationCanceledException());

        DaprStorageQueryService service = CreateService(daprClient);

        _ = await Should.ThrowAsync<OperationCanceledException>(
            () => service.GetStorageOverviewAsync("tenant-a", cts.Token));
    }

    // === GetHotStreamsAsync ===

    [Fact]
    public async Task GetHotStreamsAsync_ReturnsTopStreams_OrderedByEventCount() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var streams = new List<StreamStorageInfo>
        {
            CreateStreamInfo("tenant-a", "counter-1", 100),
            CreateStreamInfo("tenant-a", "counter-2", 500),
            CreateStreamInfo("tenant-a", "counter-3", 200),
        };

        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StreamActivityIndexKeys.VerifiedStorageScope("tenant-a"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => new VerifiedStreamStorageScope(new StorageOverview(0, null, []), streams));

        DaprStorageQueryService service = CreateService(daprClient);

        IReadOnlyList<StreamStorageInfo> result = await service.GetHotStreamsAsync("tenant-a", 2);

        result.Count.ShouldBe(2);
        result[0].EventCount.ShouldBe(500);
        result[1].EventCount.ShouldBe(200);
    }

    [Fact]
    public async Task GetHotStreamsAsync_ReturnsEmpty_WhenIndexNotFound() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            Arg.Any<string>(),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (VerifiedStreamStorageScope?)null);

        DaprStorageQueryService service = CreateService(daprClient);

        IReadOnlyList<StreamStorageInfo> result = await service.GetHotStreamsAsync("tenant-a", 10);

        result.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetHotStreamsAsync_Throws_WhenExceptionThrown() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            Arg.Any<string>(),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("State store down"));

        DaprStorageQueryService service = CreateService(daprClient);

        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => service.GetHotStreamsAsync("tenant-a", 10));
    }

    // === GetCompactionJobsAsync ===

    [Theory]
    [InlineData("tenant-a")]
    [InlineData("all")]
    public async Task GetCompactionJobsAsync_FiltersMixedIndex(string tenant) {
        ArgumentNullException.ThrowIfNull(tenant);
        DaprClient daprClient = Substitute.For<DaprClient>();
        var jobs = new List<CompactionJob>
        {
            new("op-1", tenant, null, CompactionJobStatus.Completed, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow, 500, 1024, null),
        };

        jobs.Add(jobs[0] with { TenantId = "foreign" });
        jobs.Add(jobs[0] with { TenantId = tenant.ToUpperInvariant() });
        _ = daprClient.GetStateAsync<List<CompactionJob>>(
            StateStoreName,
            tenant == "all" ? "admin:storage-compaction-jobs:tenant:all" : $"admin:storage-compaction-jobs:{tenant}",
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => jobs);

        DaprStorageQueryService service = CreateService(daprClient);

        IReadOnlyList<CompactionJob> result = await service.GetCompactionJobsAsync(tenant);

        result.ShouldBe([jobs[0]]);
        daprClient.ReceivedCalls().Count().ShouldBe(1);
    }

    [Fact]
    public async Task GetCompactionJobsAsync_MissingLiteralAllIndex_NeverReadsGlobalHistory() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        DaprStorageQueryService service = CreateService(daprClient);

        _ = await Should.ThrowAsync<HttpRequestException>(() => service.GetCompactionJobsAsync("all"));
        daprClient.ReceivedCalls().Single().GetArguments()[1].ShouldBe("admin:storage-compaction-jobs:tenant:all");
    }

    [Fact]
    public async Task GetCompactionJobsAsync_ReturnsEmpty_WhenIndexNotFound() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAsync<List<CompactionJob>>(
            StateStoreName,
            Arg.Any<string>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (List<CompactionJob>?)null);

        DaprStorageQueryService service = CreateService(daprClient);

        IReadOnlyList<CompactionJob> result = await service.GetCompactionJobsAsync("tenant-a");

        result.ShouldBeEmpty();
    }

    // === GetSnapshotPoliciesAsync ===

    [Fact]
    public async Task GetSnapshotPoliciesAsync_ReturnsPolicies_WhenIndexExists() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var policies = new List<SnapshotPolicy>
        {
            new("tenant-a", "Counter", "CounterAggregate", 100, DateTimeOffset.UtcNow),
        };

        _ = daprClient.GetStateAsync<List<SnapshotPolicy>>(
            StateStoreName,
            "admin:storage-snapshot-policies:tenant-a",
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => policies);

        DaprStorageQueryService service = CreateService(daprClient);

        IReadOnlyList<SnapshotPolicy> result = await service.GetSnapshotPoliciesAsync("tenant-a");

        result.Count.ShouldBe(1);
        result[0].IntervalEvents.ShouldBe(100);
    }

    [Fact]
    public async Task GetSnapshotPoliciesAsync_ReturnsEmpty_WhenIndexNotFound() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAsync<List<SnapshotPolicy>>(
            StateStoreName,
            Arg.Any<string>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => (List<SnapshotPolicy>?)null);

        DaprStorageQueryService service = CreateService(daprClient);

        IReadOnlyList<SnapshotPolicy> result = await service.GetSnapshotPoliciesAsync("tenant-a");

        result.ShouldBeEmpty();
    }
}
