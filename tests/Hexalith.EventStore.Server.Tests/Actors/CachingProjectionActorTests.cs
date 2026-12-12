
using System.Runtime.Serialization;
using System.Text.Json;
using System.Xml.Linq;

using Dapr.Actors.Runtime;

using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Queries;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Actors;

public class CachingProjectionActorTests {
    private static string GenerateTestETag(string projectionType = "counter") =>
        SelfRoutingETag.GenerateNew(projectionType);

    private static QueryEnvelope CreateEnvelope(
        string domain = "counter",
        string tenant = "tenant1",
        string queryType = "GetCounter",
        byte[]? payload = null,
        string userId = "user-1",
        QueryPagingOptions? paging = null) =>
        new(
            tenantId: tenant,
            domain: domain,
            aggregateId: "agg-1",
            queryType: queryType,
            payload: payload ?? [],
            correlationId: "corr-1",
            userId: userId,
            entityId: null,
            isGlobalAdmin: false,
            paging: paging);

    [Fact]
    public async Task QueryAsync_CacheMiss_CallsExecuteQueryAsync() {
        // Arrange
        string currentETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(currentETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":42}").RootElement;
        var expected = QueryResult.FromPayload(payload);

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, expected);

        // Act
        QueryResult result = await actor.QueryAsync(CreateEnvelope());

        // Assert
        result.Success.ShouldBeTrue();
        result.GetPayload().GetProperty("count").GetInt32().ShouldBe(42);
        actor.ExecuteCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task QueryAsync_CacheHit_DoesNotCallExecuteQueryAsync() {
        // Arrange
        string currentETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(currentETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":42}").RootElement;
        var expected = QueryResult.FromPayload(payload);

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, expected);

        // First call populates cache
        _ = await actor.QueryAsync(CreateEnvelope());

        // Act — second call with same ETag should hit cache
        QueryResult result = await actor.QueryAsync(CreateEnvelope());

        // Assert
        result.Success.ShouldBeTrue();
        result.GetPayload().GetProperty("count").GetInt32().ShouldBe(42);
        actor.ExecuteCallCount.ShouldBe(1); // Only called once (first call)
    }

    [Fact]
    public async Task QueryAsync_CacheHit_PreservesStableMetadataAndClearsFreshnessEvidence() {
        // Arrange
        string currentETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(currentETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":42}").RootElement;
        var metadata = new QueryResponseMetadata(
            IsStale: false,
            ProjectionVersion: "counter-v4",
            ServedAt: DateTimeOffset.UtcNow.AddMinutes(-10),
            Paging: new QueryPagingMetadata(PageSize: 10, Offset: 20)) {
            Lifecycle = ProjectionLifecycleState.Current,
        };
        var expected = QueryResult.FromPayload(payload, "counter", metadata);

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, expected);

        _ = await actor.QueryAsync(CreateEnvelope());

        // Act
        QueryResult cached = await actor.QueryAsync(CreateEnvelope());

        // Assert
        actor.ExecuteCallCount.ShouldBe(1);
        _ = cached.Metadata.ShouldNotBeNull();
        cached.Metadata.IsStale.ShouldBeNull();
        cached.Metadata.Lifecycle.ShouldBe(ProjectionLifecycleState.Unknown);
        cached.Metadata.ServedAt.ShouldBeNull();
        cached.Metadata.ProjectionVersion.ShouldBe("counter-v4");
        _ = cached.Metadata.Paging.ShouldNotBeNull();
        cached.Metadata.Paging.Offset.ShouldBe(20);
    }

    [Fact]
    public async Task QueryAsync_ETagChanges_RefreshesCache() {
        // Arrange
        string initialETag = GenerateTestETag();
        string refreshedETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(initialETag, refreshedETag); // Different ETag on second call

        JsonElement payload1 = JsonDocument.Parse("{\"count\":1}").RootElement;
        JsonElement payload2 = JsonDocument.Parse("{\"count\":2}").RootElement;

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService,
            QueryResult.FromPayload(payload1), QueryResult.FromPayload(payload2));

        // First call populates cache
        _ = await actor.QueryAsync(CreateEnvelope());

        // Act — second call with different ETag → cache miss → re-query
        QueryResult result = await actor.QueryAsync(CreateEnvelope());

        // Assert
        result.GetPayload().GetProperty("count").GetInt32().ShouldBe(2);
        actor.ExecuteCallCount.ShouldBe(2); // Called twice (cache invalidated)
    }

    [Fact]
    public async Task QueryAsync_NullETag_AlwaysExecutesQuery() {
        // Arrange — cold start, no ETag
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns((string?)null);

        JsonElement payload = JsonDocument.Parse("{\"count\":1}").RootElement;
        var expected = QueryResult.FromPayload(payload);

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, expected);

        // First call
        _ = await actor.QueryAsync(CreateEnvelope());

        // Act — second call, still null ETag → no caching, always execute
        _ = await actor.QueryAsync(CreateEnvelope());

        // Assert
        actor.ExecuteCallCount.ShouldBe(2);
    }

    [Fact]
    public async Task QueryAsync_ETagServiceFailsReturnsNull_ExecutesQueryWithoutCaching() {
        // Arrange — ETag service returns null (fail-open)
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns((string?)null);

        JsonElement payload = JsonDocument.Parse("{\"data\":\"test\"}").RootElement;
        var expected = QueryResult.FromPayload(payload);

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, expected);

        // Act
        QueryResult result = await actor.QueryAsync(CreateEnvelope());

        // Assert — query executes normally, no caching
        result.Success.ShouldBeTrue();
        actor.ExecuteCallCount.ShouldBe(1);

        // Second call should still execute (nothing cached with null ETag)
        _ = await actor.QueryAsync(CreateEnvelope());
        actor.ExecuteCallCount.ShouldBe(2);
    }

    [Fact]
    public async Task QueryAsync_CacheStoresCorrectPayloadAndETag() {
        // Arrange
        string stableETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(stableETag);

        JsonElement payload = JsonDocument.Parse("{\"value\":99}").RootElement;
        var expected = QueryResult.FromPayload(payload);

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, expected);

        // First call populates cache
        QueryResult first = await actor.QueryAsync(CreateEnvelope());

        // Act — second call should return cached data
        QueryResult second = await actor.QueryAsync(CreateEnvelope());

        // Assert — same payload
        first.GetPayload().GetProperty("value").GetInt32().ShouldBe(99);
        second.GetPayload().GetProperty("value").GetInt32().ShouldBe(99);
        actor.ExecuteCallCount.ShouldBe(1); // Cached
    }

    [Fact]
    public async Task QueryAsync_ExecuteQueryFails_DoesNotUpdateCache() {
        // Arrange
        string currentETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(currentETag);

        var failedResult = QueryResult.Failure("Not found");

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, failedResult);

        // First call — failure, should not cache
        QueryResult first = await actor.QueryAsync(CreateEnvelope());
        first.Success.ShouldBeFalse();

        // Act — second call should still execute (nothing cached)
        _ = await actor.QueryAsync(CreateEnvelope());

        // Assert — called twice because failure was not cached
        actor.ExecuteCallCount.ShouldBe(2);
    }

    [Fact]
    public async Task QueryAsync_SelfRoutingETag_CacheHitUsesSameFullValue() {
        // Arrange
        string currentETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(currentETag, currentETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":7}").RootElement;
        var expected = QueryResult.FromPayload(payload);

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, expected);

        // Act
        _ = await actor.QueryAsync(CreateEnvelope());
        QueryResult second = await actor.QueryAsync(CreateEnvelope());

        // Assert
        second.Success.ShouldBeTrue();
        SelfRoutingETag.TryDecode(currentETag, out string? projectionType, out _).ShouldBeTrue();
        projectionType.ShouldBe("counter");
        actor.ExecuteCallCount.ShouldBe(1);
    }

    // ===== Runtime projection type discovery tests (Story 18-8) =====

    [Fact]
    public async Task QueryAsync_RuntimeDiscovery_SecondCallUsesDiscoveredProjectionType() {
        // Arrange — domain="orders", projection returns "order-list"
        string ordersETag = GenerateTestETag("orders");
        string orderListETag = GenerateTestETag("order-list");
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("orders", "tenant1", Arg.Any<CancellationToken>())
            .Returns(ordersETag);
        _ = eTagService.GetCurrentETagAsync("order-list", "tenant1", Arg.Any<CancellationToken>())
            .Returns(orderListETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":1}").RootElement;
        var result1 = QueryResult.FromPayload(payload, "order-list");
        var result2 = QueryResult.FromPayload(payload, "order-list");

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, result1, result2);

        // Act — first call discovers, second call uses discovered type
        _ = await actor.QueryAsync(CreateEnvelope(domain: "orders"));
        _ = await actor.QueryAsync(CreateEnvelope(domain: "orders"));

        // Assert — second call should use "order-list" for ETag lookup
        _ = await eTagService.Received(1).GetCurrentETagAsync("orders", "tenant1", Arg.Any<CancellationToken>());
        _ = await eTagService.Received(1).GetCurrentETagAsync("order-list", "tenant1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QueryAsync_CacheHit_ReturnsDiscoveredProjectionType() {
        // Arrange — first call discovers, second caches, third is a warm cache hit.
        string ordersETag = GenerateTestETag("orders");
        string orderListETag = GenerateTestETag("order-list");
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("orders", "tenant1", Arg.Any<CancellationToken>())
            .Returns(ordersETag);
        _ = eTagService.GetCurrentETagAsync("order-list", "tenant1", Arg.Any<CancellationToken>())
            .Returns(orderListETag, orderListETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":1}").RootElement;
        var result1 = QueryResult.FromPayload(payload, "order-list");
        var result2 = QueryResult.FromPayload(payload, "order-list");

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, result1, result2);

        // Act
        _ = await actor.QueryAsync(CreateEnvelope(domain: "orders"));
        _ = await actor.QueryAsync(CreateEnvelope(domain: "orders"));
        QueryResult cached = await actor.QueryAsync(CreateEnvelope(domain: "orders"));

        // Assert
        cached.ProjectionType.ShouldBe("order-list");
        actor.ExecuteCallCount.ShouldBe(2);
    }

    [Fact]
    public async Task QueryAsync_WarmUnnamedResultRemainsUnnamedAfterDiscovery() {
        const string ProducerETag = "order-revision";
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("orders", "tenant1", Arg.Any<CancellationToken>())
            .Returns(GenerateTestETag("orders"));
        _ = eTagService.GetCurrentETagAsync("order-list", "tenant1", Arg.Any<CancellationToken>())
            .Returns(GenerateTestETag("order-list"));

        QueryResult named = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { count = 1 }), "order-list");
        QueryResult unnamed = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { count = 2 }),
            projectionType: null,
            metadata: new QueryResponseMetadata(ETag: ProducerETag));
        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, named, unnamed);

        QueryResult discovery = await actor.QueryAsync(CreateEnvelope(domain: "orders", queryType: "GetOrderList"));
        QueryEnvelope unnamedQuery = CreateEnvelope(domain: "orders", queryType: "GetUnnamedOrder");
        QueryResult cold = await actor.QueryAsync(unnamedQuery);
        QueryResult warm = await actor.QueryAsync(unnamedQuery);

        discovery.ProjectionType.ShouldBe("order-list");
        cold.ProjectionType.ShouldBeNull();
        warm.ProjectionType.ShouldBeNull();
        cold.Metadata.ShouldNotBeNull().ETag.ShouldBe(ProducerETag);
        warm.Metadata.ShouldNotBeNull().ETag.ShouldBe(ProducerETag);
        warm.GetPayload().GetProperty("count").GetInt32().ShouldBe(2);
        actor.ExecuteCallCount.ShouldBe(2);
        _ = await eTagService.Received(1).GetCurrentETagAsync("orders", "tenant1", Arg.Any<CancellationToken>());
        _ = await eTagService.Received(2).GetCurrentETagAsync("order-list", "tenant1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QueryAsync_DiscoveryMismatch_FirstCallSkipsCache() {
        // Arrange — domain="orders", projection returns "order-list" (different)
        // First call uses envelope.Domain for ETag → potentially wrong projection.
        // Should NOT cache on first call.
        string ordersETag = GenerateTestETag("orders");
        string orderListETag = GenerateTestETag("order-list");
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("orders", "tenant1", Arg.Any<CancellationToken>())
            .Returns(ordersETag);
        _ = eTagService.GetCurrentETagAsync("order-list", "tenant1", Arg.Any<CancellationToken>())
            .Returns(orderListETag);

        JsonElement payload1 = JsonDocument.Parse("{\"count\":1}").RootElement;
        JsonElement payload2 = JsonDocument.Parse("{\"count\":2}").RootElement;
        var result1 = QueryResult.FromPayload(payload1, "order-list");
        var result2 = QueryResult.FromPayload(payload2, "order-list");

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, result1, result2);

        // Act
        _ = await actor.QueryAsync(CreateEnvelope(domain: "orders")); // cold call, discovers
        _ = await actor.QueryAsync(CreateEnvelope(domain: "orders")); // second call, correct ETag

        // Assert — both calls execute (first skipped cache due to mismatch)
        actor.ExecuteCallCount.ShouldBe(2);
    }

    [Fact]
    public async Task QueryAsync_NullProjectionType_FallsBackToEnvelopeDomain() {
        // Arrange — no ProjectionType in result → use envelope.Domain
        string counterETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(counterETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":1}").RootElement;
        var expected = QueryResult.FromPayload(payload);

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, expected);

        // Act
        _ = await actor.QueryAsync(CreateEnvelope());
        _ = await actor.QueryAsync(CreateEnvelope());

        // Assert — uses "counter" (envelope.Domain), cache hit on second call
        _ = await eTagService.Received(2).GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>());
        actor.ExecuteCallCount.ShouldBe(1); // Cached (no projection type mismatch)
    }

    [Fact]
    public async Task QueryAsync_EmptyProjectionType_FallsBackToEnvelopeDomain() {
        // Arrange — empty ProjectionType treated same as null
        string counterETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(counterETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":1}").RootElement;
        var expected = QueryResult.FromPayload(payload, "");

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, expected);

        // Act
        _ = await actor.QueryAsync(CreateEnvelope());
        _ = await actor.QueryAsync(CreateEnvelope());

        // Assert — fallback to envelope.Domain, caching works
        _ = await eTagService.Received(2).GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>());
        actor.ExecuteCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task QueryAsync_ProjectionTypeWithColon_FallsBackToEnvelopeDomain() {
        // Arrange — colon in ProjectionType is invalid (actor ID separator)
        string counterETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(counterETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":1}").RootElement;
        var expected = QueryResult.FromPayload(payload, "evil:type");

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, expected);

        // Act
        _ = await actor.QueryAsync(CreateEnvelope());
        _ = await actor.QueryAsync(CreateEnvelope());

        // Assert — rejected, falls back to "counter", caching works normally
        _ = await eTagService.Received(2).GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>());
        actor.ExecuteCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task QueryAsync_ProjectionTypeExceeding100Chars_FallsBackToEnvelopeDomain() {
        // Arrange — too-long ProjectionType is rejected
        string counterETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(counterETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":1}").RootElement;
        string longProjectionType = new('x', 101);
        var expected = QueryResult.FromPayload(payload, longProjectionType);

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, expected);

        // Act
        _ = await actor.QueryAsync(CreateEnvelope());
        _ = await actor.QueryAsync(CreateEnvelope());

        // Assert — rejected, falls back to "counter"
        _ = await eTagService.Received(2).GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>());
        actor.ExecuteCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task QueryAsync_FlipFloppingProjectionType_FirstDiscoveryWins() {
        // Arrange — first call returns "order-list", second returns "order-summary"
        // First discovery wins; second value is ignored (logged as warning).
        string orderListETag = GenerateTestETag("order-list");
        IETagService eTagService = Substitute.For<IETagService>();
        // First call uses "counter" (fallback), second+ uses "order-list" (discovered)
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(GenerateTestETag());
        _ = eTagService.GetCurrentETagAsync("order-list", "tenant1", Arg.Any<CancellationToken>())
            .Returns(orderListETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":1}").RootElement;
        var result1 = QueryResult.FromPayload(payload, "order-list");
        var result2 = QueryResult.FromPayload(payload, "order-summary"); // different!

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, result1, result2);

        // Act — first call discovers "order-list" (domain=counter, so first call skips cache)
        _ = await actor.QueryAsync(CreateEnvelope(domain: "counter"));
        // Second call uses "order-list" for ETag (discovered), returns "order-summary" (flip-flop)
        _ = await actor.QueryAsync(CreateEnvelope(domain: "counter"));

        // Assert — second call uses "order-list" (first discovery), NOT "order-summary"
        _ = await eTagService.Received(1).GetCurrentETagAsync("order-list", "tenant1", Arg.Any<CancellationToken>());
        // Should NOT have called with "order-summary"
        _ = await eTagService.DidNotReceive().GetCurrentETagAsync("order-summary", "tenant1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QueryAsync_ProjectionTypeMismatchAfterDiscovery_LogsWarningSkipsCacheAndPreservesDiscoveredType() {
        // Arrange — discover "orders", then serve a mismatched valid "invoices" result under the same "orders" ETag.
        string ordersETag = GenerateTestETag("orders");
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("orders", "tenant1", Arg.Any<CancellationToken>())
            .Returns(ordersETag);

        QueryResult ordersResult = QueryResult.FromPayload(
            JsonSerializer.SerializeToElement(new { order = 1 }),
            projectionType: "orders",
            metadata: new QueryResponseMetadata(ETag: "orders-v1"));
        QueryResult invoicesV1 = QueryResult.FromPayload(
            JsonSerializer.SerializeToElement(new { invoice = 1 }),
            projectionType: "invoices",
            metadata: new QueryResponseMetadata(ETag: "invoices-v1"));
        QueryResult invoicesV2 = QueryResult.FromPayload(
            JsonSerializer.SerializeToElement(new { invoice = 2 }),
            projectionType: "invoices",
            metadata: new QueryResponseMetadata(ETag: "invoices-v2"));

        var logEntries = new List<LogEntry>();
        var testLogger = new TestLoggerInstance(logEntries);
        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, testLogger, ordersResult, invoicesV1, invoicesV2);

        QueryEnvelope ordersQuery = CreateEnvelope(domain: "orders", queryType: "GetOrders");
        QueryEnvelope invoicesQuery = CreateEnvelope(domain: "orders", queryType: "GetInvoices");

        // Act
        QueryResult discoveredOrders = await actor.QueryAsync(ordersQuery);
        QueryResult firstMismatch = await actor.QueryAsync(invoicesQuery);
        QueryResult secondMismatch = await actor.QueryAsync(invoicesQuery);
        QueryResult cachedOrders = await actor.QueryAsync(ordersQuery);

        // Assert — mismatched results return fresh origin data and are never cached under "orders"'s stamp.
        discoveredOrders.ProjectionType.ShouldBe("orders");
        discoveredOrders.Metadata.ShouldNotBeNull().ETag.ShouldBe("orders-v1");

        firstMismatch.Success.ShouldBeTrue();
        firstMismatch.ProjectionType.ShouldBe("invoices");
        firstMismatch.GetPayload().GetProperty("invoice").GetInt32().ShouldBe(1);
        firstMismatch.Metadata.ShouldNotBeNull().ETag.ShouldBe("invoices-v1");

        secondMismatch.Success.ShouldBeTrue();
        secondMismatch.ProjectionType.ShouldBe("invoices");
        secondMismatch.GetPayload().GetProperty("invoice").GetInt32().ShouldBe(2);
        secondMismatch.Metadata.ShouldNotBeNull().ETag.ShouldBe("invoices-v2");

        // Normal "orders" queries continue to hit cache and _discoveredProjectionType stays "orders".
        cachedOrders.Success.ShouldBeTrue();
        cachedOrders.ProjectionType.ShouldBe("orders");
        cachedOrders.GetPayload().GetProperty("order").GetInt32().ShouldBe(1);
        cachedOrders.Metadata.ShouldNotBeNull().ETag.ShouldBe("orders-v1");

        actor.ExecuteCallCount.ShouldBe(3);
        _ = await eTagService.Received(4).GetCurrentETagAsync("orders", "tenant1", Arg.Any<CancellationToken>());
        _ = await eTagService.DidNotReceive().GetCurrentETagAsync("invoices", "tenant1", Arg.Any<CancellationToken>());

        logEntries.Count(e =>
            e.Level == LogLevel.Warning
            && e.EventId.Id == 1075
            && e.Message.Contains("CachedProjectionType=orders", StringComparison.Ordinal)
            && e.Message.Contains("NewProjectionType=invoices", StringComparison.Ordinal))
            .ShouldBe(2);
    }

    [Fact]
    public async Task QueryAsync_ProjectionTypeMismatchAfterStampRotation_DoesNotCacheAndResumesCachingOnMatch() {
        // Arrange — same cache key returns "orders" under stamp 1, mismatches under stamp 2, then matches "orders" again.
        string ordersETag1 = GenerateTestETag("orders");
        string ordersETag2 = GenerateTestETag("orders");
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("orders", "tenant1", Arg.Any<CancellationToken>())
            .Returns(ordersETag1, ordersETag2, ordersETag2, ordersETag2, ordersETag2);

        QueryResult ordersV1 = QueryResult.FromPayload(
            JsonSerializer.SerializeToElement(new { order = 1 }),
            projectionType: "orders",
            metadata: new QueryResponseMetadata(ETag: "orders-v1"));
        QueryResult mismatchV1 = QueryResult.FromPayload(
            JsonSerializer.SerializeToElement(new { invoice = 1 }),
            projectionType: "invoices",
            metadata: new QueryResponseMetadata(ETag: "invoices-v1"));
        QueryResult mismatchV2 = QueryResult.FromPayload(
            JsonSerializer.SerializeToElement(new { invoice = 2 }),
            projectionType: "invoices",
            metadata: new QueryResponseMetadata(ETag: "invoices-v2"));
        QueryResult ordersV2 = QueryResult.FromPayload(
            JsonSerializer.SerializeToElement(new { order = 2 }),
            projectionType: "orders",
            metadata: new QueryResponseMetadata(ETag: "orders-v2"));

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, ordersV1, mismatchV1, mismatchV2, ordersV2);
        QueryEnvelope query = CreateEnvelope(domain: "orders", queryType: "GetOrders");

        // Act
        _ = await actor.QueryAsync(query); // Discovers and caches ordersV1 under ordersETag1
        QueryResult firstMismatch = await actor.QueryAsync(query); // Stamp rotates to ordersETag2; mismatch skips cache
        QueryResult secondMismatch = await actor.QueryAsync(query); // Still ordersETag2; misses cache and reads fresh mismatchV2
        QueryResult refreshedOrders = await actor.QueryAsync(query); // Still ordersETag2; matches "orders" and caches ordersV2
        QueryResult warmOrders = await actor.QueryAsync(query); // Still ordersETag2; hits cache for ordersV2

        // Assert
        firstMismatch.GetPayload().GetProperty("invoice").GetInt32().ShouldBe(1);
        firstMismatch.Metadata.ShouldNotBeNull().ETag.ShouldBe("invoices-v1");
        secondMismatch.GetPayload().GetProperty("invoice").GetInt32().ShouldBe(2);
        secondMismatch.Metadata.ShouldNotBeNull().ETag.ShouldBe("invoices-v2");
        refreshedOrders.GetPayload().GetProperty("order").GetInt32().ShouldBe(2);
        warmOrders.GetPayload().GetProperty("order").GetInt32().ShouldBe(2);
        warmOrders.Metadata.ShouldNotBeNull().ETag.ShouldBe("orders-v2");
        actor.ExecuteCallCount.ShouldBe(4);
        _ = await eTagService.DidNotReceive().GetCurrentETagAsync("invoices", "tenant1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QueryAsync_SameProjectionTypeAsDomain_CachesNormally() {
        // Arrange — domain="counter", projection returns "counter" (same)
        string counterETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(counterETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":1}").RootElement;
        var expected = QueryResult.FromPayload(payload, "counter");

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, expected);

        // Act
        _ = await actor.QueryAsync(CreateEnvelope());
        _ = await actor.QueryAsync(CreateEnvelope());

        // Assert — projection type matches domain, no mismatch, caches normally
        actor.ExecuteCallCount.ShouldBe(1); // Cached on first call
    }

    [Fact]
    public void QueryResult_DataContractBackwardCompat_OldFormatWithoutProjectionType_DeserializesWithNullProjectionType() {
        // Arrange — simulate an old serialized QueryResult without ProjectionType.
        QueryResult original = new(true, null, null, "order-list");

        var serializer = new DataContractSerializer(typeof(QueryResult));
        using var ms = new MemoryStream();
        serializer.WriteObject(ms, original);

        ms.Position = 0;
        string xml = new StreamReader(ms).ReadToEnd();
        var document = XDocument.Parse(xml);
        document.Descendants().Where(e => e.Name.LocalName == "ProjectionType").Remove();
        string oldFormatXml = document.ToString(SaveOptions.DisableFormatting);

        oldFormatXml.ShouldNotContain("ProjectionType");

        using var ms2 = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(oldFormatXml));
        var deserialized = (QueryResult?)serializer.ReadObject(ms2);

        // Assert — deserialization succeeds and ProjectionType defaults to null.
        _ = deserialized.ShouldNotBeNull();
        deserialized.Success.ShouldBeTrue();
        deserialized.ProjectionType.ShouldBeNull();
    }

    // ===== Story 9-5: Audit gap-filling tests — log assertion on empty/whitespace ProjectionType =====

    [Fact]
    public async Task QueryAsync_EmptyProjectionType_FallsBackToEnvelopeDomainAndLogsWarning() {
        // Arrange — empty ProjectionType should log InvalidProjectionType warning (EventId 1076)
        string counterETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(counterETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":1}").RootElement;
        var expected = QueryResult.FromPayload(payload, "");

        var logEntries = new List<LogEntry>();
        var testLogger = new TestLoggerInstance(logEntries);
        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, testLogger, expected);

        // Act
        _ = await actor.QueryAsync(CreateEnvelope());
        _ = await actor.QueryAsync(CreateEnvelope());

        // Assert — behavioral: fallback to envelope.Domain, caching works
        _ = await eTagService.Received(2).GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>());
        actor.ExecuteCallCount.ShouldBe(1);

        // Assert — observability: warning logged with EventId 1076 and reason "empty or whitespace"
        logEntries.ShouldContain(e =>
            e.Level == LogLevel.Warning
            && e.EventId.Id == 1076
            && e.Message.Contains("empty or whitespace", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task QueryAsync_WhitespaceOnlyProjectionType_FallsBackToEnvelopeDomainAndLogsWarning() {
        // Arrange — whitespace-only ProjectionType treated same as empty
        string counterETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(counterETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":1}").RootElement;
        var expected = QueryResult.FromPayload(payload, "   ");

        var logEntries = new List<LogEntry>();
        var testLogger = new TestLoggerInstance(logEntries);
        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, testLogger, expected);

        // Act
        _ = await actor.QueryAsync(CreateEnvelope());
        _ = await actor.QueryAsync(CreateEnvelope());

        // Assert — behavioral: fallback to envelope.Domain, caching works
        _ = await eTagService.Received(2).GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>());
        actor.ExecuteCallCount.ShouldBe(1);

        // Assert — observability: warning logged with EventId 1076 and reason "empty or whitespace"
        logEntries.ShouldContain(e =>
            e.Level == LogLevel.Warning
            && e.EventId.Id == 1076
            && e.Message.Contains("empty or whitespace", StringComparison.OrdinalIgnoreCase));
    }

    // ===== Story 9-4: Gap-filling tests =====

    [Fact]
    public async Task QueryAsync_DeactivationReactivation_FreshInstanceHasNullCachedState() {
        // Arrange — simulate actor deactivation by creating a new instance (DAPR destroys the old one).
        // Use a domain/projection mismatch so we can verify mapping reset + relearn on the fresh instance.
        string domainETag = GenerateTestETag("orders");
        string projectionETag = GenerateTestETag("order-list");
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("orders", "tenant1", Arg.Any<CancellationToken>())
            .Returns(domainETag, domainETag);
        _ = eTagService.GetCurrentETagAsync("order-list", "tenant1", Arg.Any<CancellationToken>())
            .Returns(projectionETag, projectionETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":42}").RootElement;
        var expected = QueryResult.FromPayload(payload, "order-list");
        QueryEnvelope envelope = CreateEnvelope(domain: "orders");

        var host1 = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor1 = new TestCachingProjectionActor(host1, eTagService, expected);

        // Warm/discover on first actor instance
        _ = await actor1.QueryAsync(envelope); // learns projection type
        _ = await actor1.QueryAsync(envelope); // now uses learned type
        actor1.ExecuteCallCount.ShouldBe(2);

        // Act — simulate deactivation: create a fresh actor instance (new object = cleared fields)
        var host2 = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor2 = new TestCachingProjectionActor(host2, eTagService, expected);
        QueryResult first = await actor2.QueryAsync(envelope); // should fallback to domain again
        QueryResult second = await actor2.QueryAsync(envelope); // should use re-learned projection type

        // Assert — fresh instance starts with null mapping and re-learns projection type
        actor2.ExecuteCallCount.ShouldBe(2);
        first.Success.ShouldBeTrue();
        second.Success.ShouldBeTrue();
        first.GetPayload().GetProperty("count").GetInt32().ShouldBe(42);
        second.GetPayload().GetProperty("count").GetInt32().ShouldBe(42);
        _ = await eTagService.Received(2).GetCurrentETagAsync("orders", "tenant1", Arg.Any<CancellationToken>());
        _ = await eTagService.Received(2).GetCurrentETagAsync("order-list", "tenant1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QueryAsync_FullCacheLifecycle_MissHitInvalidationMiss() {
        // Arrange — full cycle: cold miss → warm hit → ETag changes → cache miss (re-query)
        string etag1 = GenerateTestETag();
        string etag2 = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(etag1, etag1, etag2, etag2);

        JsonElement payload1 = JsonDocument.Parse("{\"count\":1}").RootElement;
        JsonElement payload2 = JsonDocument.Parse("{\"count\":2}").RootElement;

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService,
            QueryResult.FromPayload(payload1), QueryResult.FromPayload(payload2));

        // Act 1: Cold miss — first call, nothing cached
        QueryResult miss1 = await actor.QueryAsync(CreateEnvelope());
        miss1.GetPayload().GetProperty("count").GetInt32().ShouldBe(1);
        actor.ExecuteCallCount.ShouldBe(1);

        // Act 2: Warm hit — same ETag, cached payload returned
        QueryResult hit = await actor.QueryAsync(CreateEnvelope());
        hit.GetPayload().GetProperty("count").GetInt32().ShouldBe(1); // cached data
        actor.ExecuteCallCount.ShouldBe(1); // NOT called again

        // Act 3: ETag changes (projection updated) — cache invalidation, re-query
        QueryResult miss2 = await actor.QueryAsync(CreateEnvelope());
        miss2.GetPayload().GetProperty("count").GetInt32().ShouldBe(2); // fresh data
        actor.ExecuteCallCount.ShouldBe(2); // called again on cache miss

        // Act 4: Same refreshed ETag — cached fresh data should now be reused
        QueryResult hit2 = await actor.QueryAsync(CreateEnvelope());

        // Assert — cache is re-warmed after invalidation miss
        hit2.GetPayload().GetProperty("count").GetInt32().ShouldBe(2);
        actor.ExecuteCallCount.ShouldBe(2); // still 2 = no extra microservice call
    }

    [Fact]
    public async Task QueryAsync_InvalidThenValidProjectionType_DiscoverySucceedsOnSecondCall() {
        // Arrange — first response has invalid ProjectionType (contains colon),
        // second response has valid ProjectionType. Force cache miss between calls
        // by changing ETag so second ExecuteQueryAsync fires.
        string counterETag1 = GenerateTestETag();
        string counterETag2 = GenerateTestETag();
        string validETag = GenerateTestETag("valid-type");
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(counterETag1, counterETag2); // different ETags → cache miss on second call
        _ = eTagService.GetCurrentETagAsync("valid-type", "tenant1", Arg.Any<CancellationToken>())
            .Returns(validETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":1}").RootElement;
        var result1 = QueryResult.FromPayload(payload, "evil:type"); // invalid (colon)
        var result2 = QueryResult.FromPayload(payload, "valid-type"); // valid

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, result1, result2);

        // Act — first call: invalid projection type rejected, no discovery, caches normally
        _ = await actor.QueryAsync(CreateEnvelope());
        actor.ExecuteCallCount.ShouldBe(1);

        // Second call: ETag changed → cache miss → ExecuteQueryAsync returns valid type → discovered
        // Discovery mismatch (valid-type != counter) → first call with discovery skips cache
        _ = await actor.QueryAsync(CreateEnvelope());
        actor.ExecuteCallCount.ShouldBe(2);

        // Assert — third call uses discovered "valid-type" for ETag lookup
        _ = await actor.QueryAsync(CreateEnvelope());
        _ = await eTagService.Received(1).GetCurrentETagAsync("valid-type", "tenant1", Arg.Any<CancellationToken>());
    }

    // ===== Cache key isolation (cache-poisoning regression — trace 7a976a4) =====

    [Fact]
    public async Task QueryAsync_DifferentQueryTypes_DoNotShareCache() {
        // Regression: a single projection actor instance is shared across QueryTypes for the same
        // (projectionType, tenantId, entityId) — see QueryActorIdHelper.DeriveActorId. Before the fix,
        // the cache was keyed only by ETag, so the first QueryType to populate it served its payload
        // back for every other QueryType on the same actor (e.g. get-tenant-users poisoning get-tenant
        // and triggering ArgumentException on TenantDetail deserialization in the admin server).
        string stableETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(stableETag);

        JsonElement payloadA = JsonDocument.Parse("{\"qt\":\"A\"}").RootElement;
        JsonElement payloadB = JsonDocument.Parse("{\"qt\":\"B\"}").RootElement;

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService,
            QueryResult.FromPayload(payloadA), QueryResult.FromPayload(payloadB));

        // Cold misses populate two distinct cache entries.
        QueryResult coldA = await actor.QueryAsync(CreateEnvelope(queryType: "QueryA"));
        QueryResult coldB = await actor.QueryAsync(CreateEnvelope(queryType: "QueryB"));

        // Warm hits must each return their own payload — not the other QueryType's.
        QueryResult warmA = await actor.QueryAsync(CreateEnvelope(queryType: "QueryA"));
        QueryResult warmB = await actor.QueryAsync(CreateEnvelope(queryType: "QueryB"));

        coldA.GetPayload().GetProperty("qt").GetString().ShouldBe("A");
        coldB.GetPayload().GetProperty("qt").GetString().ShouldBe("B");
        warmA.GetPayload().GetProperty("qt").GetString().ShouldBe("A");
        warmB.GetPayload().GetProperty("qt").GetString().ShouldBe("B");
        actor.ExecuteCallCount.ShouldBe(2);
    }

    [Fact]
    public async Task QueryAsync_DifferentPayloads_DoNotShareCache() {
        // Different pagination cursors (or any payload variation) must produce separate cache entries.
        string stableETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(stableETag);

        JsonElement page1 = JsonDocument.Parse("{\"page\":1}").RootElement;
        JsonElement page2 = JsonDocument.Parse("{\"page\":2}").RootElement;

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService,
            QueryResult.FromPayload(page1), QueryResult.FromPayload(page2));

        QueryResult cold1 = await actor.QueryAsync(CreateEnvelope(payload: [1]));
        QueryResult cold2 = await actor.QueryAsync(CreateEnvelope(payload: [2]));
        QueryResult warm1 = await actor.QueryAsync(CreateEnvelope(payload: [1]));
        QueryResult warm2 = await actor.QueryAsync(CreateEnvelope(payload: [2]));

        cold1.GetPayload().GetProperty("page").GetInt32().ShouldBe(1);
        cold2.GetPayload().GetProperty("page").GetInt32().ShouldBe(2);
        warm1.GetPayload().GetProperty("page").GetInt32().ShouldBe(1);
        warm2.GetPayload().GetProperty("page").GetInt32().ShouldBe(2);
        actor.ExecuteCallCount.ShouldBe(2);
    }

    [Fact]
    public async Task QueryAsync_DifferentPagingPolicies_DoNotShareCache() {
        string stableETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(stableETag);

        JsonElement page1 = JsonDocument.Parse("{\"page\":1}").RootElement;
        JsonElement page2 = JsonDocument.Parse("{\"page\":2}").RootElement;

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService,
            QueryResult.FromPayload(page1), QueryResult.FromPayload(page2));

        QueryResult cold1 = await actor.QueryAsync(CreateEnvelope(paging: new QueryPagingOptions(PageSize: 10, Cursor: "cursor-1")));
        QueryResult cold2 = await actor.QueryAsync(CreateEnvelope(paging: new QueryPagingOptions(PageSize: 10, Cursor: "cursor-2")));
        QueryResult warm1 = await actor.QueryAsync(CreateEnvelope(paging: new QueryPagingOptions(PageSize: 10, Cursor: "cursor-1")));
        QueryResult warm2 = await actor.QueryAsync(CreateEnvelope(paging: new QueryPagingOptions(PageSize: 10, Cursor: "cursor-2")));

        cold1.GetPayload().GetProperty("page").GetInt32().ShouldBe(1);
        cold2.GetPayload().GetProperty("page").GetInt32().ShouldBe(2);
        warm1.GetPayload().GetProperty("page").GetInt32().ShouldBe(1);
        warm2.GetPayload().GetProperty("page").GetInt32().ShouldBe(2);
        actor.ExecuteCallCount.ShouldBe(2);
    }

    [Fact]
    public async Task QueryAsync_DifferentOffsetsAndPageSizes_DoNotShareCacheByDefault() {
        string stableETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(stableETag);

        JsonElement page1 = JsonDocument.Parse("{\"page\":1}").RootElement;
        JsonElement page2 = JsonDocument.Parse("{\"page\":2}").RootElement;
        JsonElement page3 = JsonDocument.Parse("{\"page\":3}").RootElement;

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService,
            QueryResult.FromPayload(page1), QueryResult.FromPayload(page2), QueryResult.FromPayload(page3));

        _ = await actor.QueryAsync(CreateEnvelope(paging: new QueryPagingOptions(PageSize: 10, Offset: 0)));
        _ = await actor.QueryAsync(CreateEnvelope(paging: new QueryPagingOptions(PageSize: 10, Offset: 10)));
        _ = await actor.QueryAsync(CreateEnvelope(paging: new QueryPagingOptions(PageSize: 20, Offset: 0)));
        QueryResult warm = await actor.QueryAsync(CreateEnvelope(paging: new QueryPagingOptions(PageSize: 10, Offset: 10)));

        warm.GetPayload().GetProperty("page").GetInt32().ShouldBe(2);
        actor.ExecuteCallCount.ShouldBe(3);
    }

    [Fact]
    public async Task QueryAsync_DifferentUsers_DoNotShareCache() {
        // Some queries return per-user views (e.g. get-user-tenants for non-admin filters on the caller).
        // Cache must isolate per UserId so user A doesn't observe user B's authorized-only result.
        string stableETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(stableETag);

        JsonElement aliceView = JsonDocument.Parse("{\"caller\":\"alice\"}").RootElement;
        JsonElement bobView = JsonDocument.Parse("{\"caller\":\"bob\"}").RootElement;

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService,
            QueryResult.FromPayload(aliceView), QueryResult.FromPayload(bobView));

        _ = await actor.QueryAsync(CreateEnvelope(userId: "alice"));
        _ = await actor.QueryAsync(CreateEnvelope(userId: "bob"));
        QueryResult aliceHit = await actor.QueryAsync(CreateEnvelope(userId: "alice"));
        QueryResult bobHit = await actor.QueryAsync(CreateEnvelope(userId: "bob"));

        aliceHit.GetPayload().GetProperty("caller").GetString().ShouldBe("alice");
        bobHit.GetPayload().GetProperty("caller").GetString().ShouldBe("bob");
        actor.ExecuteCallCount.ShouldBe(2);
    }

    [Fact]
    public async Task QueryAsync_PreCancelledToken_DoesNotReadETagOrExecuteQuery() {
        IETagService eTagService = Substitute.For<IETagService>();
        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, QueryResult.FromPayload(JsonDocument.Parse("{}").RootElement));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        _ = await Should.ThrowAsync<OperationCanceledException>(
            () => actor.QueryAsync(CreateEnvelope(), cts.Token));

        _ = await eTagService.DidNotReceive().GetCurrentETagAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
        actor.ExecuteCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task QueryAsync_CancellationToken_IsPassedToETagAndExecuteQuery() {
        string currentETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(currentETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":42}").RootElement;
        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, QueryResult.FromPayload(payload));
        using var cts = new CancellationTokenSource();

        _ = await actor.QueryAsync(CreateEnvelope(), cts.Token);

        _ = await eTagService.Received(1).GetCurrentETagAsync(
            "counter",
            "tenant1",
            Arg.Is<CancellationToken>(token => token == cts.Token));
        actor.LastCancellationToken.ShouldBe(cts.Token);
    }

    [Fact]
    public async Task QueryAsync_PreCancelledToken_TakesPrecedenceOverWarmCacheHit() {
        string currentETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(currentETag);

        JsonElement payload = JsonDocument.Parse("{\"count\":42}").RootElement;
        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, QueryResult.FromPayload(payload));
        QueryEnvelope envelope = CreateEnvelope();
        _ = await actor.QueryAsync(envelope);
        actor.ExecuteCallCount.ShouldBe(1);

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        _ = await Should.ThrowAsync<OperationCanceledException>(
            () => actor.QueryAsync(envelope, cts.Token));

        actor.ExecuteCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task QueryAsync_ETagChange_InvalidatesAllCachedEntries() {
        // When the projection's ETag changes, EVERY cached entry (regardless of QueryType) must
        // be invalidated — the underlying read model has moved.
        string etag1 = GenerateTestETag();
        string etag2 = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(etag1, etag1, etag2, etag2);

        JsonElement aV1 = JsonDocument.Parse("{\"v\":1,\"qt\":\"A\"}").RootElement;
        JsonElement bV1 = JsonDocument.Parse("{\"v\":1,\"qt\":\"B\"}").RootElement;
        JsonElement aV2 = JsonDocument.Parse("{\"v\":2,\"qt\":\"A\"}").RootElement;
        JsonElement bV2 = JsonDocument.Parse("{\"v\":2,\"qt\":\"B\"}").RootElement;

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService,
            QueryResult.FromPayload(aV1),
            QueryResult.FromPayload(bV1),
            QueryResult.FromPayload(aV2),
            QueryResult.FromPayload(bV2));

        // Round 1 — etag1: cold misses populate two cache entries.
        _ = await actor.QueryAsync(CreateEnvelope(queryType: "A"));
        _ = await actor.QueryAsync(CreateEnvelope(queryType: "B"));
        actor.ExecuteCallCount.ShouldBe(2);

        // Round 2 — etag flips: every cached entry must be invalidated.
        QueryResult freshA = await actor.QueryAsync(CreateEnvelope(queryType: "A"));
        QueryResult freshB = await actor.QueryAsync(CreateEnvelope(queryType: "B"));
        freshA.GetPayload().GetProperty("v").GetInt32().ShouldBe(2);
        freshB.GetPayload().GetProperty("v").GetInt32().ShouldBe(2);
        actor.ExecuteCallCount.ShouldBe(4);
    }

    [Fact]
    public async Task QueryAsync_CacheCapExceeded_PurgesEntries() {
        // Bound per-actor memory: filling the cache beyond MaxCacheEntries (32) triggers a wholesale
        // purge. Re-querying any of the original entries must re-execute (their cached bytes are gone).
        string stableETag = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(stableETag);

        var responses = new QueryResult[40];
        for (int i = 0; i < responses.Length; i++) {
            JsonElement p = JsonDocument.Parse($"{{\"i\":{i}}}").RootElement;
            responses[i] = QueryResult.FromPayload(p);
        }

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, responses);

        // Fill cache to the cap (32 entries — payloads 0..31 are distinct byte sequences).
        for (int i = 0; i < 32; i++) {
            _ = await actor.QueryAsync(CreateEnvelope(payload: BitConverter.GetBytes(i)));
        }
        actor.ExecuteCallCount.ShouldBe(32);

        // 33rd distinct query — count was 32, hits the cap, purges the map, then stores entry #33.
        _ = await actor.QueryAsync(CreateEnvelope(payload: BitConverter.GetBytes(32)));
        actor.ExecuteCallCount.ShouldBe(33);

        // Re-query payload #0 — the original entry was purged, so this must re-execute.
        _ = await actor.QueryAsync(CreateEnvelope(payload: BitConverter.GetBytes(0)));
        actor.ExecuteCallCount.ShouldBe(34);
    }

    // ===== Stamp-loss fail-open invalidation and recovery tests (spec-2-18) =====

    [Fact]
    public async Task QueryAsync_NullETagAfterWarmCache_InvalidatesEarlierEntriesAndDoesNotResurrectOnStampRecovery()
    {
        // Arrange — warm cache under stamp-1, then stamp lookup returns null (degraded),
        // then the old stamp-1 recovers before an update notification arrives.
        string stamp1 = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(stamp1, stamp1, null, stamp1, stamp1);

        QueryResult payloadA = QueryResult.FromPayload(
            JsonSerializer.SerializeToElement(new { count = 1 }),
            projectionType: "counter",
            metadata: new QueryResponseMetadata(ETag: "v1"));
        QueryResult payloadB = QueryResult.FromPayload(
            JsonSerializer.SerializeToElement(new { count = 2 }),
            projectionType: "counter",
            metadata: new QueryResponseMetadata(ETag: "v2"));
        QueryResult payloadC = QueryResult.FromPayload(
            JsonSerializer.SerializeToElement(new { count = 3 }),
            projectionType: "counter",
            metadata: new QueryResponseMetadata(ETag: "v3"));

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, payloadA, payloadB, payloadC);
        QueryEnvelope envelope = CreateEnvelope();

        // Act
        QueryResult initial = await actor.QueryAsync(envelope); // cold miss -> caches payloadA under stamp1
        QueryResult warmBeforeOutage = await actor.QueryAsync(envelope); // warm hit -> payloadA
        QueryResult duringNullStamp = await actor.QueryAsync(envelope); // null stamp -> invalidates cache, queries origin (payloadB)
        QueryResult afterStampRecovery = await actor.QueryAsync(envelope); // stamp1 returns -> MUST NOT serve stale payloadA; queries origin (payloadC)
        QueryResult warmAfterRecovery = await actor.QueryAsync(envelope); // stamp1 still valid -> hits cache with payloadC

        // Assert
        initial.GetPayload().GetProperty("count").GetInt32().ShouldBe(1);
        warmBeforeOutage.GetPayload().GetProperty("count").GetInt32().ShouldBe(1);
        warmBeforeOutage.Metadata.ShouldNotBeNull().ETag.ShouldBe("v1");

        duringNullStamp.GetPayload().GetProperty("count").GetInt32().ShouldBe(2);
        duringNullStamp.Metadata.ShouldNotBeNull().ETag.ShouldBe("v2");

        afterStampRecovery.GetPayload().GetProperty("count").GetInt32().ShouldBe(3);
        afterStampRecovery.Metadata.ShouldNotBeNull().ETag.ShouldBe("v3");

        warmAfterRecovery.GetPayload().GetProperty("count").GetInt32().ShouldBe(3);
        warmAfterRecovery.Metadata.ShouldNotBeNull().ETag.ShouldBe("v3");
        actor.ExecuteCallCount.ShouldBe(3);
    }

    [Fact]
    public async Task QueryAsync_ETagServiceThrowsTransientError_FailsOpenInvalidatesCacheAndDoesNotResurrectOnRecovery()
    {
        // Arrange — custom IETagService throws a transient error after cache warmup, then recovers with stamp-1.
        string stamp1 = GenerateTestETag();
        int callNumber = 0;
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callNumber++;
                return callNumber switch
                {
                    1 or 2 => Task.FromResult<string?>(stamp1),
                    3 => Task.FromException<string?>(new InvalidOperationException("ETag actor unavailable")),
                    _ => Task.FromResult<string?>(stamp1),
                };
            });

        QueryResult payloadA = QueryResult.FromPayload(
            JsonSerializer.SerializeToElement(new { count = 1 }),
            projectionType: "counter",
            metadata: new QueryResponseMetadata(ETag: "v1"));
        QueryResult payloadB = QueryResult.FromPayload(
            JsonSerializer.SerializeToElement(new { count = 2 }),
            projectionType: "counter",
            metadata: new QueryResponseMetadata(ETag: "v2"));
        QueryResult payloadC = QueryResult.FromPayload(
            JsonSerializer.SerializeToElement(new { count = 3 }),
            projectionType: "counter",
            metadata: new QueryResponseMetadata(ETag: "v3"));

        var logEntries = new List<LogEntry>();
        var testLogger = new TestLoggerInstance(logEntries);
        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, testLogger, payloadA, payloadB, payloadC);
        QueryEnvelope envelope = CreateEnvelope();

        // Act
        _ = await actor.QueryAsync(envelope); // caches payloadA under stamp1
        QueryResult warmBeforeError = await actor.QueryAsync(envelope); // warm hit -> payloadA
        QueryResult duringError = await actor.QueryAsync(envelope); // throws -> fail-open + invalidate -> payloadB
        QueryResult afterRecovery = await actor.QueryAsync(envelope); // stamp1 recovers -> re-queries origin -> payloadC
        QueryResult warmAfterRecovery = await actor.QueryAsync(envelope); // warm hit -> payloadC

        // Assert
        warmBeforeError.GetPayload().GetProperty("count").GetInt32().ShouldBe(1);
        duringError.Success.ShouldBeTrue();
        duringError.GetPayload().GetProperty("count").GetInt32().ShouldBe(2);
        duringError.Metadata.ShouldNotBeNull().ETag.ShouldBe("v2");

        afterRecovery.GetPayload().GetProperty("count").GetInt32().ShouldBe(3);
        afterRecovery.Metadata.ShouldNotBeNull().ETag.ShouldBe("v3");
        warmAfterRecovery.GetPayload().GetProperty("count").GetInt32().ShouldBe(3);
        actor.ExecuteCallCount.ShouldBe(3);

        logEntries.ShouldContain(e =>
            e.Level == LogLevel.Warning
            && e.EventId.Id == 1072
            && e.Message.Contains("ExceptionType=InvalidOperationException", StringComparison.Ordinal));
        logEntries.ShouldContain(e =>
            e.Level == LogLevel.Debug
            && e.EventId.Id == 1073);
    }

    [Fact]
    public async Task QueryAsync_ETagServiceThrowsHttpTimeoutTaskCanceledException_FailsOpenAndInvalidatesCache()
    {
        // Arrange — HttpClient wraps request timeout in TaskCanceledException(inner: TimeoutException)
        // while the caller's CancellationToken is NOT cancelled. Treat this as a transient stamp failure.
        string stamp1 = GenerateTestETag();
        int callNumber = 0;
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callNumber++;
                return callNumber switch
                {
                    1 => Task.FromResult<string?>(stamp1),
                    2 => Task.FromException<string?>(new TaskCanceledException("Request timed out", new TimeoutException("Timed out"))),
                    _ => Task.FromResult<string?>(stamp1),
                };
            });

        QueryResult payloadA = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { count = 1 }));
        QueryResult payloadB = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { count = 2 }));
        QueryResult payloadC = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { count = 3 }));

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, payloadA, payloadB, payloadC);
        QueryEnvelope envelope = CreateEnvelope();

        // Act
        _ = await actor.QueryAsync(envelope); // caches payloadA
        QueryResult duringTimeout = await actor.QueryAsync(envelope); // fails open -> payloadB, invalidates cache
        QueryResult afterRecovery = await actor.QueryAsync(envelope); // stamp1 recovers -> re-queries origin -> payloadC

        // Assert
        duringTimeout.GetPayload().GetProperty("count").GetInt32().ShouldBe(2);
        afterRecovery.GetPayload().GetProperty("count").GetInt32().ShouldBe(3);
        actor.ExecuteCallCount.ShouldBe(3);
    }

    [Fact]
    public async Task QueryAsync_ETagServiceThrowsOperationCanceledException_PropagatesCancellationWithoutFailOpen()
    {
        // Arrange — bare OperationCanceledException must propagate and NOT degrade into a fail-open origin call.
        string stamp1 = GenerateTestETag();
        int callNumber = 0;
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callNumber++;
                return callNumber == 1
                    ? Task.FromResult<string?>(stamp1)
                    : Task.FromException<string?>(new OperationCanceledException("ETag lookup cancelled"));
            });

        QueryResult payloadA = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { count = 1 }));
        var logEntries = new List<LogEntry>();
        var testLogger = new TestLoggerInstance(logEntries);
        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, testLogger, payloadA);

        _ = await actor.QueryAsync(CreateEnvelope());
        actor.ExecuteCallCount.ShouldBe(1);

        // Act & Assert
        _ = await Should.ThrowAsync<OperationCanceledException>(() => actor.QueryAsync(CreateEnvelope()));
        actor.ExecuteCallCount.ShouldBe(1);
        logEntries.ShouldNotContain(e => e.EventId.Id == 1072);
    }

    [Fact]
    public async Task QueryAsync_NullETagAfterMultipleCachedKeys_InvalidatesAllEarlierEntriesBeforeStampRecovery()
    {
        // Arrange — populate multiple distinct query keys under stamp-1, then observe a null stamp on
        // QueryA only. When stamp-1 recovers, QueryB (which never directly saw the null stamp) AND
        // QueryA must both miss cache and re-fetch from origin.
        string stamp1 = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(stamp1, stamp1, null, stamp1, stamp1, stamp1, stamp1);

        QueryResult aV1 = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { qt = "A", v = 1 }));
        QueryResult bV1 = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { qt = "B", v = 1 }));
        QueryResult aV2 = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { qt = "A", v = 2 }));
        QueryResult bV2 = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { qt = "B", v = 2 }));
        QueryResult aV3 = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { qt = "A", v = 3 }));

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, aV1, bV1, aV2, bV2, aV3);

        QueryEnvelope queryA = CreateEnvelope(queryType: "QueryA");
        QueryEnvelope queryB = CreateEnvelope(queryType: "QueryB");

        // Warm both keys under stamp1
        _ = await actor.QueryAsync(queryA);
        _ = await actor.QueryAsync(queryB);
        actor.ExecuteCallCount.ShouldBe(2);

        // Act — null stamp observed via QueryA wipes the entire actor cache
        QueryResult aDuringNull = await actor.QueryAsync(queryA);
        aDuringNull.GetPayload().GetProperty("v").GetInt32().ShouldBe(2);
        actor.ExecuteCallCount.ShouldBe(3);

        // Stamp recovers to old stamp1 — QueryB must NOT return stale bV1, and QueryA must NOT return stale aV1
        QueryResult bAfterRecovery = await actor.QueryAsync(queryB);
        QueryResult aAfterRecovery = await actor.QueryAsync(queryA);
        QueryResult bWarmHit = await actor.QueryAsync(queryB);
        QueryResult aWarmHit = await actor.QueryAsync(queryA);

        // Assert
        bAfterRecovery.GetPayload().GetProperty("qt").GetString().ShouldBe("B");
        bAfterRecovery.GetPayload().GetProperty("v").GetInt32().ShouldBe(2);
        aAfterRecovery.GetPayload().GetProperty("qt").GetString().ShouldBe("A");
        aAfterRecovery.GetPayload().GetProperty("v").GetInt32().ShouldBe(3);
        bWarmHit.GetPayload().GetProperty("v").GetInt32().ShouldBe(2);
        aWarmHit.GetPayload().GetProperty("v").GetInt32().ShouldBe(3);
        actor.ExecuteCallCount.ShouldBe(5);
    }

    [Fact]
    public async Task QueryAsync_NullETagAndOriginReturnsFailure_StillInvalidatesCacheBeforeStampRecovery()
    {
        // Arrange — warm cache under stamp-1, then stamp returns null AND origin returns a failed QueryResult.
        // Earlier cached entry must still be invalidated so recovery to stamp-1 does not serve pre-outage data.
        string stamp1 = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(stamp1, null, stamp1, stamp1);

        QueryResult payloadA = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { count = 1 }));
        QueryResult originFailure = QueryResult.Failure("Origin temporarily unavailable");
        QueryResult payloadB = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { count = 2 }));

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, payloadA, originFailure, payloadB);
        QueryEnvelope envelope = CreateEnvelope();

        // Act
        _ = await actor.QueryAsync(envelope); // caches payloadA
        QueryResult failed = await actor.QueryAsync(envelope); // null stamp -> invalidates cache; origin returns failure
        QueryResult recovered = await actor.QueryAsync(envelope); // stamp1 recovers -> re-queries origin -> payloadB
        QueryResult warmRecovered = await actor.QueryAsync(envelope); // warm hit -> payloadB

        // Assert
        failed.Success.ShouldBeFalse();
        failed.ErrorMessage.ShouldBe("Origin temporarily unavailable");
        recovered.Success.ShouldBeTrue();
        recovered.GetPayload().GetProperty("count").GetInt32().ShouldBe(2);
        warmRecovered.GetPayload().GetProperty("count").GetInt32().ShouldBe(2);
        actor.ExecuteCallCount.ShouldBe(3);
    }

    [Fact]
    public async Task QueryAsync_NullETagAndOriginThrows_StillInvalidatesCacheBeforeStampRecovery()
    {
        // Arrange — warm cache under stamp-1, then stamp returns null AND origin throws an exception.
        // Cache must already be invalidated before ExecuteQueryAsync runs so recovery to stamp-1 does not
        // resurrect pre-outage data.
        string stamp1 = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(stamp1, null, stamp1, stamp1);

        QueryResult payloadA = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { count = 1 }));
        QueryResult payloadB = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { count = 2 }));

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(
            host,
            eTagService,
            (callIndex, _) => callIndex switch
            {
                0 => Task.FromResult(payloadA),
                1 => Task.FromException<QueryResult>(new InvalidOperationException("Origin store unavailable")),
                _ => Task.FromResult(payloadB),
            });
        QueryEnvelope envelope = CreateEnvelope();

        // Act
        _ = await actor.QueryAsync(envelope); // caches payloadA
        _ = await Should.ThrowAsync<InvalidOperationException>(() => actor.QueryAsync(envelope)); // null stamp invalidates, then origin throws
        QueryResult recovered = await actor.QueryAsync(envelope); // stamp1 recovers -> must NOT serve payloadA; re-queries origin -> payloadB
        QueryResult warmRecovered = await actor.QueryAsync(envelope); // warm hit -> payloadB

        // Assert
        recovered.Success.ShouldBeTrue();
        recovered.GetPayload().GetProperty("count").GetInt32().ShouldBe(2);
        warmRecovered.GetPayload().GetProperty("count").GetInt32().ShouldBe(2);
        actor.ExecuteCallCount.ShouldBe(3);
    }

    [Fact]
    public async Task QueryAsync_NullETagAfterDiscovery_InvalidatesCachePreservesDiscoveredProjectionTypeAndRecovers()
    {
        // Arrange — domain="orders" discovers "order-list", caches under "order-list" stamp-1,
        // then "order-list" stamp returns null and later recovers with the same stamp-1.
        string ordersStamp = GenerateTestETag("orders");
        string orderListStamp1 = GenerateTestETag("order-list");
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("orders", "tenant1", Arg.Any<CancellationToken>())
            .Returns(ordersStamp);
        _ = eTagService.GetCurrentETagAsync("order-list", "tenant1", Arg.Any<CancellationToken>())
            .Returns(orderListStamp1, orderListStamp1, null, orderListStamp1, orderListStamp1);

        QueryResult discoveryPayload = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { v = 0 }), "order-list");
        QueryResult payloadA = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { v = 1 }), "order-list");
        QueryResult payloadB = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { v = 2 }), "order-list");
        QueryResult payloadC = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { v = 3 }), "order-list");

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, discoveryPayload, payloadA, payloadB, payloadC);
        QueryEnvelope envelope = CreateEnvelope(domain: "orders");

        // Act
        _ = await actor.QueryAsync(envelope); // Call 1: looks up "orders", discovers "order-list", skips cache
        _ = await actor.QueryAsync(envelope); // Call 2: looks up "order-list" (orderListStamp1), caches payloadA
        QueryResult warmA = await actor.QueryAsync(envelope); // Call 3: warm hit -> payloadA
        QueryResult duringNull = await actor.QueryAsync(envelope); // Call 4: "order-list" stamp null -> invalidates cache, queries origin -> payloadB
        QueryResult recovered = await actor.QueryAsync(envelope); // Call 5: "order-list" stamp recovers -> misses cache, queries origin -> payloadC
        QueryResult warmC = await actor.QueryAsync(envelope); // Call 6: warm hit -> payloadC

        // Assert
        warmA.GetPayload().GetProperty("v").GetInt32().ShouldBe(1);
        duringNull.GetPayload().GetProperty("v").GetInt32().ShouldBe(2);
        recovered.GetPayload().GetProperty("v").GetInt32().ShouldBe(3);
        recovered.ProjectionType.ShouldBe("order-list");
        warmC.GetPayload().GetProperty("v").GetInt32().ShouldBe(3);
        warmC.ProjectionType.ShouldBe("order-list");
        actor.ExecuteCallCount.ShouldBe(4);
        _ = await eTagService.Received(1).GetCurrentETagAsync("orders", "tenant1", Arg.Any<CancellationToken>());
        _ = await eTagService.Received(5).GetCurrentETagAsync("order-list", "tenant1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QueryAsync_WhitespaceETagAfterWarmCache_TreatedAsMissingStampAndInvalidatesCache()
    {
        // Arrange — whitespace-only stamp is treated as missing (same as null).
        string stamp1 = GenerateTestETag();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync("counter", "tenant1", Arg.Any<CancellationToken>())
            .Returns(stamp1, "   ", stamp1, stamp1);

        QueryResult payloadA = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { count = 1 }));
        QueryResult payloadB = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { count = 2 }));
        QueryResult payloadC = QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { count = 3 }));

        var host = ActorHost.CreateForTest<TestCachingProjectionActor>();
        var actor = new TestCachingProjectionActor(host, eTagService, payloadA, payloadB, payloadC);
        QueryEnvelope envelope = CreateEnvelope();

        // Act
        _ = await actor.QueryAsync(envelope); // caches payloadA
        QueryResult duringBlank = await actor.QueryAsync(envelope); // whitespace -> invalidates cache, returns payloadB
        QueryResult recovered = await actor.QueryAsync(envelope); // stamp1 recovers -> re-queries origin -> payloadC
        QueryResult warmRecovered = await actor.QueryAsync(envelope); // warm hit -> payloadC

        // Assert
        duringBlank.GetPayload().GetProperty("count").GetInt32().ShouldBe(2);
        recovered.GetPayload().GetProperty("count").GetInt32().ShouldBe(3);
        warmRecovered.GetPayload().GetProperty("count").GetInt32().ShouldBe(3);
        actor.ExecuteCallCount.ShouldBe(3);
    }

    /// <summary>
    /// Concrete test implementation of <see cref="CachingProjectionActor"/>.
    /// Returns preconfigured results in sequence.
    /// </summary>
    private sealed class TestCachingProjectionActor : CachingProjectionActor {
        private readonly QueryResult[] _results;
        private readonly Func<int, QueryEnvelope, Task<QueryResult>>? _executeFunc;

        public TestCachingProjectionActor(
            ActorHost host,
            IETagService eTagService,
            params QueryResult[] results)
            : base(host, eTagService, NullLogger<TestCachingProjectionActor>.Instance) => _results = results;

        public TestCachingProjectionActor(
            ActorHost host,
            IETagService eTagService,
            ILogger logger,
            params QueryResult[] results)
            : base(host, eTagService, logger) => _results = results;

        public TestCachingProjectionActor(
            ActorHost host,
            IETagService eTagService,
            Func<int, QueryEnvelope, Task<QueryResult>> executeFunc,
            ILogger? logger = null)
            : base(host, eTagService, logger ?? NullLogger<TestCachingProjectionActor>.Instance)
        {
            _results = [];
            _executeFunc = executeFunc;
        }

        public int ExecuteCallCount { get; private set; }

        protected override Task<QueryResult> ExecuteQueryAsync(QueryEnvelope envelope) {
            LastCancellationToken = CancellationToken.None;
            return ExecuteCoreAsync(envelope);
        }

        public CancellationToken LastCancellationToken { get; private set; }

        protected override Task<QueryResult> ExecuteQueryAsync(QueryEnvelope envelope, CancellationToken cancellationToken) {
            LastCancellationToken = cancellationToken;
            cancellationToken.ThrowIfCancellationRequested();
            return ExecuteCoreAsync(envelope);
        }

        private Task<QueryResult> ExecuteCoreAsync(QueryEnvelope envelope) {
            int callIndex = ExecuteCallCount;
            ExecuteCallCount++;
            if (_executeFunc is not null)
            {
                return _executeFunc(callIndex, envelope);
            }

            int index = Math.Min(callIndex, _results.Length - 1);
            return Task.FromResult(_results[index]);
        }
    }

    private sealed class TestLoggerInstance(List<LogEntry> entries) : ILogger {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => entries.Add(new LogEntry(logLevel, eventId, formatter(state, exception)));
    }

    private record LogEntry(LogLevel Level, EventId EventId, string Message);
}
