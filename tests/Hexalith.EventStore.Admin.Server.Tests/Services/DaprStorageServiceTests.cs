#pragma warning disable CS8620 // Nullability mismatch in NSubstitute Returns() with nullable Dapr client methods

using System.Net;

using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Services;
using Hexalith.EventStore.Admin.Server.Tests.Helpers;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Hexalith.EventStore.Admin.Server.Tests.Services;

public class DaprStorageServiceTests {
    private const string StateStoreName = "statestore";
    private const string EventStoreAppId = "eventstore";

    private static DaprStorageQueryService CreateQueryService(DaprClient? daprClient = null) {
        daprClient ??= Substitute.For<DaprClient>();
        IOptions<AdminServerOptions> options = Options.Create(new AdminServerOptions {
            StateStoreName = StateStoreName,
        });

        return new DaprStorageQueryService(
            daprClient,
            options,
            NullLogger<DaprStorageQueryService>.Instance);
    }

    private static (DaprStorageCommandService Service, TestHttpMessageHandler Handler) CreateCommandService(
        DaprClient? daprClient = null,
        IAdminAuthContext? authContext = null) {
        daprClient ??= Substitute.For<DaprClient>();
        authContext ??= new NullAdminAuthContext();
        IOptions<AdminServerOptions> options = Options.Create(new AdminServerOptions {
            EventStoreAppId = EventStoreAppId,
        });

        var handler = new TestHttpMessageHandler();
        HttpClient httpClient = new(handler) { BaseAddress = new Uri("http://localhost") };
        IHttpClientFactory httpClientFactory = Substitute.For<IHttpClientFactory>();
        _ = httpClientFactory.CreateClient(Arg.Any<string>()).Returns(httpClient);

        var service = new DaprStorageCommandService(
            daprClient,
            httpClientFactory,
            options,
            authContext,
            NullLogger<DaprStorageCommandService>.Instance);

        return (service, handler);
    }

    [Fact]
    public async Task GetStorageOverviewAsync_ReturnsOverview_WhenIndexExists() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var overview = new StorageOverview(1000, 50000, [new TenantStorageInfo("tenant1", 1000, 50000, null)], 125);

        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StorageIndexKeys.TenantVerifiedStorageScope("tenant1"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => new VerifiedStreamStorageScope(overview, [])
            {
                ScopeKind = StorageIndexKeys.TenantScopeKind,
                ScopeTenantId = "tenant1",
            });

        DaprStorageQueryService service = CreateQueryService(daprClient);

        StorageOverview result = await service.GetStorageOverviewAsync("tenant1");

        result.TotalEventCount.ShouldBe(1000);
        result.TotalSizeBytes.ShouldBe(50000);
        result.TotalStreamCount.ShouldBe(125);
    }

    [Fact]
    public async Task GetStorageOverviewAsync_WithholdsLegacyStreamCount_WhenVerifiedCountIsMissing() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var overview = new StorageOverview(1000, 50000, [new TenantStorageInfo("tenant1", 1000, 50000, null)]);

        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StorageIndexKeys.TenantVerifiedStorageScope("tenant1"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => new VerifiedStreamStorageScope(overview, [])
            {
                ScopeKind = StorageIndexKeys.TenantScopeKind,
                ScopeTenantId = "tenant1",
            });

        _ = daprClient.GetStateAsync<long?>(
            StateStoreName,
            "admin:storage-stream-count:tenant1",
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => 321L);

        DaprStorageQueryService service = CreateQueryService(daprClient);

        StorageOverview result = await service.GetStorageOverviewAsync("tenant1");

        result.TotalStreamCount.ShouldBeNull();
        _ = daprClient.DidNotReceive().GetStateAsync<long?>(
            StateStoreName,
            "admin:storage-stream-count:tenant1",
            consistencyMode: Arg.Any<ConsistencyMode?>(),
            metadata: Arg.Any<IReadOnlyDictionary<string, string>>(),
            cancellationToken: Arg.Any<CancellationToken>());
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

        DaprStorageQueryService service = CreateQueryService(daprClient);

        StorageOverview result = await service.GetStorageOverviewAsync("tenant1");

        result.TotalEventCount.ShouldBe(0);
        result.TotalSizeBytes.ShouldBeNull();
        result.TenantBreakdown.ShouldBeEmpty();
        result.TotalStreamCount.ShouldBeNull();
        result.IndexStatus.ShouldBe(StorageIndexStatus.MissingWriter);
    }

    [Fact]
    public async Task GetHotStreamsAsync_ReturnsLimitedResults() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var streams = new List<StreamStorageInfo>
        {
            new("t1", "d1", "a1", "OrderAggregate", 100, null, false, null),
            new("t1", "d1", "a2", "OrderAggregate", 50, null, true, TimeSpan.FromHours(1)),
            new("t1", "d1", "a3", "OrderAggregate", 200, null, false, null),
        };

        _ = daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            StateStoreName,
            StorageIndexKeys.TenantVerifiedStorageScope("t1"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => new VerifiedStreamStorageScope(
                new StorageOverview(350, null, [new TenantStorageInfo("t1", 350, null, null)], 3),
                streams)
            {
                ScopeKind = StorageIndexKeys.TenantScopeKind,
                ScopeTenantId = "t1",
            });

        DaprStorageQueryService service = CreateQueryService(daprClient);

        IReadOnlyList<StreamStorageInfo> result = await service.GetHotStreamsAsync("t1", 2);

        result.Count.ShouldBe(2);
        result[0].EventCount.ShouldBe(200); // Sorted descending
        result[1].EventCount.ShouldBe(100);
    }

    [Fact]
    public async Task TriggerCompactionAsync_ReturnsDeferred_WithoutCallingEventStore() {
        (DaprStorageCommandService service, TestHttpMessageHandler handler) = CreateCommandService();

        AdminOperationResult result = await service.TriggerCompactionAsync("tenant1", "orders");

        result.Success.ShouldBeFalse();
        result.ErrorCode.ShouldBe(AdminDeferredOperationProblem.ReasonCodeOperationDeferred);
        result.Message.ShouldBe(AdminDeferredOperationProblem.UnavailableDetail);
        handler.RequestCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateSnapshotAsync_InvokesEventStoreAndReturnsTypedResult() {
        (DaprStorageCommandService service, TestHttpMessageHandler handler) = CreateCommandService();
        handler.SetupJsonResponse(new AdminOperationResult(true, "manual-snapshot-abc", "Manual snapshot created.", null));

        AdminOperationResult result = await service.CreateSnapshotAsync("tenant1", "orders", "order-1");

        result.Success.ShouldBeTrue();
        result.OperationId.ShouldBe("manual-snapshot-abc");
        result.ErrorCode.ShouldBeNull();
        handler.RequestCount.ShouldBe(1);
        string body = handler.LastRequestBody.ShouldNotBeNull();
        body.ShouldContain("\"tenantId\":\"tenant1\"");
        body.ShouldContain("\"domain\":\"orders\"");
        body.ShouldContain("\"aggregateId\":\"order-1\"");
    }

    [Fact]
    public async Task TriggerCompactionAsync_DoesNotInvokeEventStore_WhenHandlerWouldThrow() {
        (DaprStorageCommandService service, TestHttpMessageHandler handler) = CreateCommandService();
        handler.SetupException(new InvalidOperationException("Timeout"));

        AdminOperationResult result = await service.TriggerCompactionAsync("tenant1", null);

        result.Success.ShouldBeFalse();
        result.ErrorCode.ShouldBe(AdminDeferredOperationProblem.ReasonCodeOperationDeferred);
        result.Message.ShouldBe(AdminDeferredOperationProblem.UnavailableDetail);
        handler.RequestCount.ShouldBe(0);
    }

    [Fact]
    public async Task SetSnapshotPolicyAsync_InvokesEventStoreAndReturnsTypedResult() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        IAdminAuthContext authContext = Substitute.For<IAdminAuthContext>();
        _ = authContext.GetToken().Returns("storage-token");

        (DaprStorageCommandService service, TestHttpMessageHandler handler) = CreateCommandService(daprClient, authContext);
        handler.SetupJsonResponse(new AdminOperationResult(true, "snapshot-policy-set-abc", "Snapshot policy saved.", null));

        AdminOperationResult result = await service.SetSnapshotPolicyAsync("tenant1", "orders", "OrderAggregate", 100);

        result.Success.ShouldBeTrue();
        result.OperationId.ShouldBe("snapshot-policy-set-abc");
        result.ErrorCode.ShouldBeNull();
        handler.RequestCount.ShouldBe(1);
        handler.LastRequest!.Method.ShouldBe(HttpMethod.Put);
        handler.LastRequest.Headers.Authorization!.Parameter.ShouldBe("storage-token");
    }

    [Fact]
    public async Task TriggerCompactionAsync_ReturnsDeferred_WhenCancellationAlreadyRequested() {
        using CancellationTokenSource cts = new();
        await cts.CancelAsync();

        (DaprStorageCommandService service, TestHttpMessageHandler handler) = CreateCommandService();

        AdminOperationResult result = await service.TriggerCompactionAsync("tenant1", null, cts.Token);

        result.Success.ShouldBeFalse();
        result.ErrorCode.ShouldBe(AdminDeferredOperationProblem.ReasonCodeOperationDeferred);
        result.Message.ShouldBe(AdminDeferredOperationProblem.UnavailableDetail);
        handler.RequestCount.ShouldBe(0);
    }

    [Fact]
    public async Task GetHotStreamsAsync_ThrowsOnZeroCount() {
        DaprStorageQueryService service = CreateQueryService();

        _ = await Should.ThrowAsync<ArgumentOutOfRangeException>(
            () => service.GetHotStreamsAsync("tenant1", 0));
    }

    [Fact]
    public async Task SetSnapshotPolicyAsync_ReturnsTypedInvocationFailure_WhenHandlerReturnsForbidden() {
        (DaprStorageCommandService service, TestHttpMessageHandler handler) = CreateCommandService();
        handler.SetupErrorResponse(HttpStatusCode.Forbidden);

        AdminOperationResult result = await service.SetSnapshotPolicyAsync("tenant1", "orders", "OrderAggregate", 100);

        result.Success.ShouldBeFalse();
        result.ErrorCode.ShouldBe("403");
        handler.RequestCount.ShouldBe(1);
    }

    [Fact]
    public async Task GetSnapshotPoliciesAsync_ReturnsPolicies_WhenIndexExists() {
        DaprClient daprClient = Substitute.For<DaprClient>();
        var policies = new List<SnapshotPolicy>
        {
            new("tenant1", "orders", "OrderAggregate", 100, DateTimeOffset.UtcNow),
        };

        _ = daprClient.GetStateAsync<ScopedStorageIndex<SnapshotPolicy>>(
            StateStoreName,
            StorageIndexKeys.TenantSnapshotPolicies("tenant1"),
            ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>())
            .Returns(_ => ScopedStorageIndex<SnapshotPolicy>.ForTenant("tenant1", policies));

        DaprStorageQueryService service = CreateQueryService(daprClient);

        IReadOnlyList<SnapshotPolicy> result = await service.GetSnapshotPoliciesAsync("tenant1");

        result.Count.ShouldBe(1);
        result[0].AggregateType.ShouldBe("OrderAggregate");
    }
}
