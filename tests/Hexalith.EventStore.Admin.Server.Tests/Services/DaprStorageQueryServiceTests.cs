#pragma warning disable CS8620 // Nullability mismatch in NSubstitute Returns() with nullable Dapr client methods

using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Services;
using Hexalith.EventStore.Admin.Server.Tests.Helpers;
using Hexalith.EventStore.Contracts.Routing;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Hexalith.EventStore.Admin.Server.Tests.Services;

public class DaprStorageQueryServiceTests
{
    private const string StateStoreName = "statestore";

    private static DaprStorageQueryService CreateService(
        DaprClient? daprClient = null,
        ILogger<DaprStorageQueryService>? logger = null,
        string? validatedPlatformScope = null)
    {
        daprClient ??= Substitute.For<DaprClient>();
        IOptions<AdminServerOptions> options = Options.Create(new AdminServerOptions
        {
            StateStoreName = StateStoreName,
        });
        IAdminAuthContext authContext = Substitute.For<IAdminAuthContext>();
        _ = authContext.GetValidatedPlatformScope().Returns(validatedPlatformScope);

        return new DaprStorageQueryService(
            daprClient,
            options,
            authContext,
            logger ?? NullLogger<DaprStorageQueryService>.Instance);
    }

    private static StreamStorageInfo CreateStreamInfo(string tenantId, string aggregateId, long eventCount)
        => new(tenantId, "Counter", aggregateId, "CounterAggregate", eventCount, 1024, false, null);

    private static VerifiedStreamStorageScope CreateTenantScope(
        string tenantId,
        StorageOverview overview,
        IReadOnlyList<StreamStorageInfo> hotStreams)
        => new(overview, hotStreams)
        {
            ScopeKind = StorageIndexKeys.TenantScopeKind,
            ScopeTenantId = tenantId,
        };

    private static VerifiedStreamStorageScope CreateGlobalScope(
        StorageOverview overview,
        IReadOnlyList<StreamStorageInfo> hotStreams)
        => new(overview, hotStreams)
        {
            ScopeKind = StorageIndexKeys.GlobalScopeKind,
            ScopeTenantId = null,
        };

    // === Containment & Disjoint Keys ===

    [Theory]
    [InlineData("tenant-a")]
    [InlineData("all")]
    public async Task StorageQueriesWithholdLegacyAndUnverifiedBuckets(string tenantId)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        string legacyOverviewKey = $"admin:storage-overview:{tenantId}";
        string legacyHotKey = $"admin:storage-hot-streams:{tenantId}";
        string legacyV2ScopeKey = StreamActivityIndexKeys.VerifiedStorageScope(tenantId);
        _ = daprClient.GetStateAsync<StorageOverview>(
            StateStoreName,
            legacyOverviewKey,
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => new StorageOverview(900, null, [new TenantStorageInfo("foreign", 900, null, null)], 700));
        _ = daprClient.GetStateAsync<List<StreamStorageInfo>>(
            StateStoreName,
            legacyHotKey,
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => new List<StreamStorageInfo> { CreateStreamInfo("foreign", "counter-1", 900) });
        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            legacyV2ScopeKey,
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => CreateGlobalScope(
                new StorageOverview(900, null, [new TenantStorageInfo("foreign", 900, null, null)], 700),
                [CreateStreamInfo("foreign", "counter-1", 900)]));

        DaprStorageQueryService service = CreateService(daprClient);

        (await service.GetStorageOverviewAsync(tenantId)).IndexStatus.ShouldBe(StorageIndexStatus.MissingWriter);
        (await service.GetHotStreamsAsync(tenantId, 10)).ShouldBeEmpty();
        _ = daprClient.DidNotReceive().GetStateAsync<StorageOverview>(
            StateStoreName,
            legacyOverviewKey,
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
        _ = daprClient.DidNotReceive().GetStateAsync<List<StreamStorageInfo>>(
            StateStoreName,
            legacyHotKey,
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
        _ = daprClient.DidNotReceive().GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            legacyV2ScopeKey,
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LiteralTenantAllReadsDisjointTenantAllKeyAndNeverGlobalKey()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var tenantAllOverview = new StorageOverview(12, null, [new TenantStorageInfo("all", 12, null, null)], 1);
        var tenantAllHot = new List<StreamStorageInfo> { CreateStreamInfo("all", "stream-all", 12) };
        var globalOverview = new StorageOverview(50, null, [new TenantStorageInfo("all", 12, null, null), new TenantStorageInfo("tenant-a", 38, null, null)], 2);
        var globalHot = new List<StreamStorageInfo> { CreateStreamInfo("tenant-a", "stream-a", 38), CreateStreamInfo("all", "stream-all", 12) };

        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StorageIndexKeys.TenantVerifiedStorageScope("all"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => CreateTenantScope("all", tenantAllOverview, tenantAllHot));
        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StorageIndexKeys.GlobalVerifiedStorageScope,
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => CreateGlobalScope(globalOverview, globalHot));

        DaprStorageQueryService tenantService = CreateService(daprClient);
        DaprStorageQueryService globalService = CreateService(daprClient, validatedPlatformScope: AdminPlatformScopeCatalog.Namespace);

        StorageOverview allResult = await tenantService.GetStorageOverviewAsync("ALL");
        allResult.TotalEventCount.ShouldBe(12);
        allResult.TenantBreakdown.ShouldHaveSingleItem().TenantId.ShouldBe("all");
        (await tenantService.GetHotStreamsAsync("all", 10)).ShouldHaveSingleItem().TenantId.ShouldBe("all");

        StorageOverview globalResult = await globalService.GetStorageOverviewAsync(null);
        globalResult.TotalEventCount.ShouldBe(50);
        globalResult.TenantBreakdown.Count.ShouldBe(2);
        (await globalService.GetHotStreamsAsync(null, 10)).Count.ShouldBe(2);
    }

    [Fact]
    public async Task StorageQueriesCanonicalizeTenantScopeBeforeReadingVersionedKey()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var expectedOverview = new StorageOverview(42, null, [new TenantStorageInfo("tenant-a", 42, null, null)], 2);
        var expectedHot = new List<StreamStorageInfo> { CreateStreamInfo("tenant-a", "counter-1", 42) };
        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StorageIndexKeys.TenantVerifiedStorageScope("tenant-a"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => CreateTenantScope("tenant-a", expectedOverview, expectedHot));

        DaprStorageQueryService service = CreateService(daprClient);

        (await service.GetStorageOverviewAsync("TENANT-A")).TotalEventCount.ShouldBe(42);
        (await service.GetHotStreamsAsync("TENANT-A", 10)).ShouldHaveSingleItem().EventCount.ShouldBe(42);
    }

    [Fact]
    public async Task GlobalStorageReads_RequireValidatedPlatformScopeAndForbidMixedScope()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        DaprStorageQueryService unscoped = CreateService(daprClient);
        DaprStorageQueryService platformScoped = CreateService(daprClient, validatedPlatformScope: AdminPlatformScopeCatalog.Namespace);

        _ = await Should.ThrowAsync<UnauthorizedAccessException>(() => unscoped.GetStorageOverviewAsync(null));
        _ = await Should.ThrowAsync<UnauthorizedAccessException>(() => unscoped.GetHotStreamsAsync(null, 10));
        _ = await Should.ThrowAsync<UnauthorizedAccessException>(() => unscoped.GetSnapshotPoliciesAsync(null));
        _ = await Should.ThrowAsync<UnauthorizedAccessException>(() => unscoped.GetCompactionJobsAsync(null));

        _ = await Should.ThrowAsync<UnauthorizedAccessException>(() => platformScoped.GetStorageOverviewAsync("all"));
        _ = await Should.ThrowAsync<UnauthorizedAccessException>(() => platformScoped.GetHotStreamsAsync("all", 10));
        _ = await Should.ThrowAsync<UnauthorizedAccessException>(() => platformScoped.GetSnapshotPoliciesAsync("all"));
        _ = await Should.ThrowAsync<UnauthorizedAccessException>(() => platformScoped.GetCompactionJobsAsync("all"));
        daprClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("system")]
    [InlineData("bad:tenant")]
    public async Task StorageQueriesRejectInvalidOrReservedTenantScope(string invalidTenant)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        DaprStorageQueryService service = CreateService(daprClient);

        _ = await Should.ThrowAsync<ArgumentException>(() => service.GetStorageOverviewAsync(invalidTenant));
        _ = await Should.ThrowAsync<ArgumentException>(() => service.GetHotStreamsAsync(invalidTenant, 10));
        _ = await Should.ThrowAsync<ArgumentException>(() => service.GetSnapshotPoliciesAsync(invalidTenant));
        _ = await Should.ThrowAsync<ArgumentException>(() => service.GetCompactionJobsAsync(invalidTenant));
        daprClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task StorageQueriesRejectPoisonedOrInconsistentVersionedData()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        // Foreign tenant row injected into tenant "all"'s versioned key.
        var poisoned = CreateTenantScope(
            "all",
            new StorageOverview(100, null, [new TenantStorageInfo("tenant-a", 100, null, null)], 1),
            [CreateStreamInfo("tenant-a", "foreign-stream", 100)]);
        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StorageIndexKeys.TenantVerifiedStorageScope("all"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => poisoned);

        DaprStorageQueryService service = CreateService(daprClient);

        StorageOverview overview = await service.GetStorageOverviewAsync("all");
        overview.IndexStatus.ShouldBe(StorageIndexStatus.Unavailable);
        overview.TotalEventCount.ShouldBe(0);
        overview.TenantBreakdown.ShouldBeEmpty();
        overview.TotalStreamCount.ShouldBeNull();

        _ = await Should.ThrowAsync<HttpRequestException>(() => service.GetHotStreamsAsync("all", 10));
    }

    [Fact]
    public async Task StorageQueriesRejectCorruptJsonPayloadFailClosed()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StorageIndexKeys.TenantVerifiedStorageScope("all"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .ThrowsAsync(new JsonException("Poisoned JSON"));

        DaprStorageQueryService service = CreateService(daprClient);

        (await service.GetStorageOverviewAsync("all")).IndexStatus.ShouldBe(StorageIndexStatus.Unavailable);
        _ = await Should.ThrowAsync<HttpRequestException>(() => service.GetHotStreamsAsync("all", 10));
    }

    [Fact]
    public async Task StorageQueriesRejectNullHotStreamsInVersionedScope()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StorageIndexKeys.TenantVerifiedStorageScope("tenant-a"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => CreateTenantScope("tenant-a", new StorageOverview(10, null, [new TenantStorageInfo("tenant-a", 10, null, null)], 1), null!));

        DaprStorageQueryService service = CreateService(daprClient);

        (await service.GetStorageOverviewAsync("tenant-a")).IndexStatus.ShouldBe(StorageIndexStatus.Unavailable);
        _ = await Should.ThrowAsync<HttpRequestException>(() => service.GetHotStreamsAsync("tenant-a", 10));
    }

    [Fact]
    public async Task StorageQueriesLogWarning_WhenVersionedIndexIsMissing()
    {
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

        string expectedKey = StorageIndexKeys.TenantVerifiedStorageScope("tenant-a");
        logger.Records.Count(r => r.Level == LogLevel.Warning && r.Message.Contains(expectedKey, StringComparison.Ordinal)).ShouldBe(2);
    }

    [Fact]
    public async Task GetStorageOverviewAsync_ReturnsOverview_WhenIndexExists()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var expected = new StorageOverview(1000, 50000, [new TenantStorageInfo("tenant-a", 1000, 50000, null)], 10);

        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StorageIndexKeys.TenantVerifiedStorageScope("tenant-a"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => CreateTenantScope("tenant-a", expected, []));

        DaprStorageQueryService service = CreateService(daprClient);

        StorageOverview result = await service.GetStorageOverviewAsync("tenant-a");

        result.TotalEventCount.ShouldBe(1000);
        result.TotalSizeBytes.ShouldBe(50000);
        result.TotalStreamCount.ShouldBe(10);
    }

    [Fact]
    public async Task GetStorageOverviewAsync_UsesGlobalKey_WhenPlatformScopeValidated()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var expected = new StorageOverview(5000, 250000, [new TenantStorageInfo("tenant-a", 5000, 250000, null)], 50);

        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StorageIndexKeys.GlobalVerifiedStorageScope,
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => CreateGlobalScope(expected, []));

        DaprStorageQueryService service = CreateService(daprClient, validatedPlatformScope: AdminPlatformScopeCatalog.Namespace);

        StorageOverview result = await service.GetStorageOverviewAsync(null);

        result.TotalEventCount.ShouldBe(5000);
    }

    [Fact]
    public async Task GetStorageOverviewAsync_ReturnsMissingWriter_WhenIndexNotFound()
    {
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
    public async Task GetStorageOverviewAsync_Throws_WhenExceptionThrown()
    {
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
    public async Task GetStorageOverviewAsync_PropagatesCancellation()
    {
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
    public async Task GetHotStreamsAsync_ReturnsTopStreams_OrderedByEventCount()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var streams = new List<StreamStorageInfo>
        {
            CreateStreamInfo("tenant-a", "counter-1", 100),
            CreateStreamInfo("tenant-a", "counter-2", 500),
            CreateStreamInfo("tenant-a", "counter-3", 200),
        };

        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StorageIndexKeys.TenantVerifiedStorageScope("tenant-a"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => CreateTenantScope(
                "tenant-a",
                new StorageOverview(800, null, [new TenantStorageInfo("tenant-a", 800, null, null)], 3),
                streams));

        DaprStorageQueryService service = CreateService(daprClient);

        IReadOnlyList<StreamStorageInfo> result = await service.GetHotStreamsAsync("tenant-a", 2);

        result.Count.ShouldBe(2);
        result[0].EventCount.ShouldBe(500);
        result[1].EventCount.ShouldBe(200);
    }

    [Fact]
    public async Task GetHotStreamsAsync_ReturnsEmpty_WhenIndexNotFound()
    {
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
    public async Task GetHotStreamsAsync_Throws_WhenExceptionThrown()
    {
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
    public async Task GetCompactionJobsAsync_RejectsMixedTenantIndexInsteadOfFiltering(string tenant)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        DaprClient daprClient = Substitute.For<DaprClient>();
        var job = new CompactionJob("op-1", tenant, null, CompactionJobStatus.Completed, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow, 500, 1024, null);
        var mixedEnvelope = ScopedStorageIndex<CompactionJob>.ForTenant(tenant, [job, job with { OperationId = "op-2", TenantId = "foreign" }]);
        _ = daprClient.GetStateAsync<ScopedStorageIndex<CompactionJob>>(
            StateStoreName,
            StorageIndexKeys.TenantCompactionJobs(tenant),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => mixedEnvelope);

        DaprStorageQueryService service = CreateService(daprClient);

        _ = await Should.ThrowAsync<HttpRequestException>(() => service.GetCompactionJobsAsync(tenant));
        daprClient.ReceivedCalls().Count().ShouldBe(1);
    }

    [Theory]
    [InlineData("tenant-a")]
    [InlineData("all")]
    public async Task GetCompactionJobsAsync_ReturnsVerifiedVersionedJobs(string tenant)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        DaprClient daprClient = Substitute.For<DaprClient>();
        var job = new CompactionJob("op-1", tenant, null, CompactionJobStatus.Completed, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow, 500, 1024, null);
        _ = daprClient.GetStateAsync<ScopedStorageIndex<CompactionJob>>(
            StateStoreName,
            StorageIndexKeys.TenantCompactionJobs(tenant),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ScopedStorageIndex<CompactionJob>.ForTenant(tenant, [job]));

        DaprStorageQueryService service = CreateService(daprClient);

        IReadOnlyList<CompactionJob> result = await service.GetCompactionJobsAsync(tenant.ToUpperInvariant());
        result.ShouldBe([job]);
    }

    [Theory]
    [InlineData("tenant-a")]
    [InlineData("all")]
    [InlineData(null)]
    public async Task GetCompactionJobsAsync_MissingVersionedIndex_ThrowsUnavailableAndNeverReadsLegacy(string? tenant)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        DaprStorageQueryService service = CreateService(
            daprClient,
            validatedPlatformScope: tenant is null ? AdminPlatformScopeCatalog.Namespace : null);

        _ = await Should.ThrowAsync<HttpRequestException>(() => service.GetCompactionJobsAsync(tenant));
        daprClient.ReceivedCalls().Single().GetArguments()[1].ShouldBe(StorageIndexKeys.CompactionJobs(tenant));
    }

    // === GetSnapshotPoliciesAsync ===

    [Theory]
    [InlineData("tenant-a")]
    [InlineData("all")]
    public async Task GetSnapshotPoliciesAsync_ReturnsVerifiedVersionedPolicies(string tenant)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        DaprClient daprClient = Substitute.For<DaprClient>();
        var policies = new List<SnapshotPolicy>
        {
            new(tenant, "orders", "OrderAggregate", 100, DateTimeOffset.UtcNow),
        };

        _ = daprClient.GetStateAsync<ScopedStorageIndex<SnapshotPolicy>>(
            StateStoreName,
            StorageIndexKeys.TenantSnapshotPolicies(tenant),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ScopedStorageIndex<SnapshotPolicy>.ForTenant(tenant, policies));

        DaprStorageQueryService service = CreateService(daprClient);

        IReadOnlyList<SnapshotPolicy> result = await service.GetSnapshotPoliciesAsync(tenant.ToUpperInvariant());

        result.Count.ShouldBe(1);
        result[0].TenantId.ShouldBe(tenant);
        result[0].IntervalEvents.ShouldBe(100);
    }

    [Theory]
    [InlineData("tenant-a")]
    [InlineData("all")]
    [InlineData(null)]
    public async Task GetSnapshotPoliciesAsync_MissingVersionedIndex_ThrowsUnavailableAndNeverReadsLegacy(string? tenant)
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        DaprStorageQueryService service = CreateService(
            daprClient,
            validatedPlatformScope: tenant is null ? AdminPlatformScopeCatalog.Namespace : null);

        _ = await Should.ThrowAsync<HttpRequestException>(() => service.GetSnapshotPoliciesAsync(tenant));
        daprClient.ReceivedCalls().Single().GetArguments()[1].ShouldBe(StorageIndexKeys.SnapshotPolicies(tenant));
    }

    [Fact]
    public async Task GetSnapshotPoliciesAsync_RejectsForeignTenantRowInTenantAllIndex()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var poisoned = ScopedStorageIndex<SnapshotPolicy>.ForTenant("all", [
            new SnapshotPolicy("all", "orders", "OrderAggregate", 100, DateTimeOffset.UtcNow),
            new SnapshotPolicy("tenant-a", "orders", "OrderAggregate", 50, DateTimeOffset.UtcNow),
        ]);
        _ = daprClient.GetStateAsync<ScopedStorageIndex<SnapshotPolicy>>(
            StateStoreName,
            StorageIndexKeys.TenantSnapshotPolicies("all"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => poisoned);

        DaprStorageQueryService service = CreateService(daprClient);

        _ = await Should.ThrowAsync<HttpRequestException>(() => service.GetSnapshotPoliciesAsync("all"));
    }

    [Fact]
    public async Task PoisonedJsonViolatingRecordConstructorGuard_FailsClosedAcrossAllStorageReadMethods()
    {
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StorageIndexKeys.TenantVerifiedStorageScope("all"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns<VerifiedStreamStorageScope?>(_ => throw new ArgumentNullException("tenantBreakdown"));
        _ = daprClient.GetStateAsync<ScopedStorageIndex<CompactionJob>>(
            StateStoreName,
            StorageIndexKeys.TenantCompactionJobs("all"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns<ScopedStorageIndex<CompactionJob>?>(_ => throw new ArgumentException("Invalid compaction job field."));
        _ = daprClient.GetStateAsync<ScopedStorageIndex<SnapshotPolicy>>(
            StateStoreName,
            StorageIndexKeys.TenantSnapshotPolicies("all"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns<ScopedStorageIndex<SnapshotPolicy>?>(_ => throw new ArgumentException("Invalid policy field."));

        DaprStorageQueryService service = CreateService(daprClient);

        StorageOverview overview = await service.GetStorageOverviewAsync("all");
        overview.IndexStatus.ShouldBe(StorageIndexStatus.Unavailable);
        overview.TotalEventCount.ShouldBe(0);

        _ = await Should.ThrowAsync<HttpRequestException>(() => service.GetHotStreamsAsync("all", 10));
        _ = await Should.ThrowAsync<HttpRequestException>(() => service.GetCompactionJobsAsync("all"));
        _ = await Should.ThrowAsync<HttpRequestException>(() => service.GetSnapshotPoliciesAsync("all"));
    }
}
