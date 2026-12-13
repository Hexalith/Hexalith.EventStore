using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Authorization;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>
/// HTTP endpoint and route-catalog guard regression tests for malformed rebuild transport parts
/// and shared-projection dispatch payloads.
/// </summary>
public sealed class DomainProjectionRebuildTransportEndpointTests : DomainServiceTrustBoundaryTestBase
{
    private static readonly string s_fingerprint = ProjectionRouteCatalogFingerprint.Compute(
        AppId,
        "v1",
        [new ProjectionDispatchRoute("widget", "detail")],
        [new ProjectionDispatchRoute("widget", "detail")]);

    /// <summary>
    /// Verifies that HTTP <c>POST /project/rebuild/part/v1</c> returns HTTP 400 with
    /// <see cref="ProjectionDispatchReasonCodes.MalformedOutcome"/> and performs zero storage
    /// reads or writes for malformed JSON transport parts, while still admitting a valid part.
    /// </summary>
    /// <param name="scenario">The malformed JSON transport part scenario.</param>
    [Theory]
    [InlineData("empty-object")]
    [InlineData("null-header")]
    [InlineData("null-header-with-replay-context")]
    [InlineData("null-request")]
    [InlineData("null-projection-types")]
    [InlineData("empty-projection-types")]
    [InlineData("null-projection-type-element")]
    [InlineData("blank-projection-type-element")]
    [InlineData("null-rebuild-transport")]
    [InlineData("null-data")]
    public async Task PostRebuildPartEndpoint_MalformedJson_Returns400MalformedOutcomeWithZeroStorageWrites(string scenario)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var store = new RecordingReadModelStore(inner);
        var handler = new TransportRebuildHandler();

        await using WebApplication app = await StartAsync(
            configureServices: services =>
            {
                services.RemoveAll<IDomainProjectionHandler>();
                services.RemoveAll<IAsyncDomainProjectionHandler>();
                services.RemoveAll<IReadModelStore>();
                services.RemoveAll<IReadModelExpiringStore>();
                services.RemoveAll<IReadModelBatchStore>();
                services.AddSingleton<IAsyncDomainProjectionHandler>(handler);
                services.AddSingleton<IReadModelStore>(store);
                services.AddSingleton<IReadModelBatchStore>(inner);
                services.Configure<DomainProjectionIdentityOptions>(options =>
                {
                    options.AppId = AppId;
                    options.ServiceVersion = "v1";
                });
            },
            cancellationToken: ct);

        byte[] validData = "[]"u8.ToArray();
        string validBase64 = Convert.ToBase64String(validData);
        string validDigest = Convert.ToHexString(SHA256.HashData(validData));

        string json = scenario switch
        {
            "empty-object" => "{}",
            "null-header" or "null-header-with-replay-context" =>
                $$$"""{"header":null,"ordinal":0,"data":"{{{validBase64}}}"}""",
            "null-request" =>
                $$$"""{"header":{"request":null,"projectionTypes":["detail"],"dispatchId":"d1","catalogFingerprint":"{{{s_fingerprint}}}","rebuildTransport":{"partCount":1,"digest":"{{{validDigest}}}"}},"ordinal":0,"data":"{{{validBase64}}}"}""",
            "null-projection-types" =>
                $$$"""{"header":{"request":{"tenantId":"tenant-a","domain":"widget","aggregateId":"owner","events":[]},"projectionTypes":null,"dispatchId":"d1","catalogFingerprint":"{{{s_fingerprint}}}","rebuildTransport":{"partCount":1,"digest":"{{{validDigest}}}"}},"ordinal":0,"data":"{{{validBase64}}}"}""",
            "empty-projection-types" =>
                $$$"""{"header":{"request":{"tenantId":"tenant-a","domain":"widget","aggregateId":"owner","events":[]},"projectionTypes":[],"dispatchId":"d1","catalogFingerprint":"{{{s_fingerprint}}}","rebuildTransport":{"partCount":1,"digest":"{{{validDigest}}}"}},"ordinal":0,"data":"{{{validBase64}}}"}""",
            "null-projection-type-element" =>
                $$$"""{"header":{"request":{"tenantId":"tenant-a","domain":"widget","aggregateId":"owner","events":[]},"projectionTypes":[null],"dispatchId":"d1","catalogFingerprint":"{{{s_fingerprint}}}","rebuildTransport":{"partCount":1,"digest":"{{{validDigest}}}"}},"ordinal":0,"data":"{{{validBase64}}}"}""",
            "blank-projection-type-element" =>
                $$$"""{"header":{"request":{"tenantId":"tenant-a","domain":"widget","aggregateId":"owner","events":[]},"projectionTypes":[""],"dispatchId":"d1","catalogFingerprint":"{{{s_fingerprint}}}","rebuildTransport":{"partCount":1,"digest":"{{{validDigest}}}"}},"ordinal":0,"data":"{{{validBase64}}}"}""",
            "null-rebuild-transport" =>
                $$$"""{"header":{"request":{"tenantId":"tenant-a","domain":"widget","aggregateId":"owner","events":[]},"projectionTypes":["detail"],"dispatchId":"d1","catalogFingerprint":"{{{s_fingerprint}}}","rebuildTransport":null},"ordinal":0,"data":"{{{validBase64}}}"}""",
            "null-data" =>
                $$$"""{"header":{"request":{"tenantId":"tenant-a","domain":"widget","aggregateId":"owner","events":[]},"projectionTypes":["detail"],"dispatchId":"d1","catalogFingerprint":"{{{s_fingerprint}}}","rebuildTransport":{"partCount":1,"digest":"{{{validDigest}}}"}},"ordinal":0,"data":null}""",
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null),
        };

        using HttpRequestMessage request = CreateProjectPost("/project/rebuild/part/v1", json);
        if (scenario == "null-header-with-replay-context")
        {
            request.Headers.Add(
                "x-hexalith-projection-replay-context",
                """{"version":1,"headMessageId":"d1","ownerGenerations":null,"ownerIdentities":null}""");
        }

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, ct);
        string body = await response.Content.ReadAsStringAsync(ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, body);
        JsonSerializer.Deserialize<string>(body).ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);
        store.Reads.ShouldBeEmpty();
        store.Writes.ShouldBeEmpty();

        // Positive control: a valid part posted to the exact same host succeeds and persists once.
        string validJson = $$$"""{"header":{"request":{"tenantId":"tenant-a","domain":"widget","aggregateId":"owner","events":[]},"projectionTypes":["detail"],"dispatchId":"d1","catalogFingerprint":"{{{s_fingerprint}}}","rebuildTransport":{"partCount":1,"digest":"{{{validDigest}}}"}},"ordinal":0,"data":"{{{validBase64}}}"}""";
        using HttpRequestMessage validRequest = CreateProjectPost("/project/rebuild/part/v1", validJson);
        using HttpResponseMessage validResponse = await app.GetTestClient().SendAsync(validRequest, ct);
        validResponse.StatusCode.ShouldBe(HttpStatusCode.OK, await validResponse.Content.ReadAsStringAsync(ct));
        store.Writes.Count.ShouldBe(1);
    }

    /// <summary>
    /// Verifies that HTTP <c>POST</c> to staged rebuild, guarded reclaim, and shared rebuild endpoints
    /// rejects malformed JSON payloads with HTTP 400 <see cref="ProjectionDispatchReasonCodes.MalformedOutcome"/>
    /// and zero storage writes.
    /// </summary>
    /// <param name="route">The rebuild endpoint route under test.</param>
    /// <param name="json">The malformed JSON request body.</param>
    [Theory]
    [InlineData("/project/rebuild/stage/v1", """{"request":null,"projectionTypes":["detail"],"dispatchId":"d1","catalogFingerprint":"fp"}""")]
    [InlineData("/project/rebuild/stage/v1", """{"request":{"tenantId":"tenant-a","domain":"widget","aggregateId":"owner","events":[]},"projectionTypes":null,"dispatchId":"d1","catalogFingerprint":"fp"}""")]
    [InlineData("/project/rebuild/reclaim-guarded/v1", """{"request":null,"projectionTypes":null,"dispatchId":"d1","catalogFingerprint":"fp"}""")]
    [InlineData("/project/rebuild/shared/v1", """{"version":1,"action":0,"identity":null}""")]
    public async Task PostRebuildEndpoints_MalformedJson_Returns400MalformedOutcomeWithZeroStorageWrites(string route, string json)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var store = new RecordingReadModelStore(inner);
        var handler = new TransportRebuildHandler();

        await using WebApplication app = await StartAsync(
            configureServices: services =>
            {
                services.RemoveAll<IDomainProjectionHandler>();
                services.RemoveAll<IAsyncDomainProjectionHandler>();
                services.RemoveAll<IReadModelStore>();
                services.RemoveAll<IReadModelExpiringStore>();
                services.RemoveAll<IReadModelBatchStore>();
                services.AddSingleton<IAsyncDomainProjectionHandler>(handler);
                services.AddSingleton<IReadModelStore>(store);
                services.AddSingleton<IReadModelBatchStore>(inner);
                services.Configure<DomainProjectionIdentityOptions>(options =>
                {
                    options.AppId = AppId;
                    options.ServiceVersion = "v1";
                });
            },
            cancellationToken: ct);

        using HttpRequestMessage request = CreateProjectPost(route, json);
        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, ct);
        string body = await response.Content.ReadAsStringAsync(ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, body);
        JsonSerializer.Deserialize<string>(body).ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);
        store.Reads.ShouldBeEmpty();
        store.Writes.ShouldBeEmpty();
    }

    /// <summary>
    /// Verifies that <see cref="DomainRouteCatalogGuard"/> fails closed with
    /// <see cref="RouteCatalogUnavailableException"/> (never <see cref="NullReferenceException"/> or
    /// <see cref="ArgumentNullException"/>), releases its catalog lease, and blocks endpoint execution
    /// when receiving malformed projection transport parts or dispatch payloads.
    /// </summary>
    /// <param name="scenario">The malformed catalog-guarded payload scenario.</param>
    [Theory]
    [InlineData("part-null-header")]
    [InlineData("part-null-request")]
    [InlineData("part-null-projection-types")]
    [InlineData("part-empty-projection-types")]
    [InlineData("part-null-projection-type-element")]
    [InlineData("dispatch-null-request")]
    [InlineData("dispatch-null-projection-types")]
    [InlineData("shared-null-identity")]
    [InlineData("receipt-null-scope")]
    public async Task RouteCatalogGuard_MalformedProjectionPayloads_FailsClosedAndReleasesLease(string scenario)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var declaration = new RouteContractDeclaration(
            "widget-detail",
            "projection",
            "widget",
            null,
            "detail",
            "v2",
            null,
            "workload",
            EventStoreOperationIdentifiers.DomainServiceProject,
            null,
            [],
            new("widget.detail", "exact", ["detail"], "domain-service", null, ["detail"]));
        var envelope = RouteCatalogCodec.Seal(new RouteCatalogEnvelope(
            2,
            1,
            "Development",
            false,
            [declaration],
            [new(
                declaration.RouteId,
                1,
                RouteCatalogCodec.ComputeDeclarationDigest(declaration),
                AppId,
                "project/v2",
                "v2",
                "workload",
                declaration.Operation,
                false,
                "tenant-a")],
            [],
            string.Empty,
            string.Empty));
        var snapshot = new CommittedRouteCatalogSnapshot(
            RouteCatalogCodec.Encode(envelope),
            RouteCatalogCodec.ComputeRootDigest(envelope),
            1,
            auxiliaryOperations:
            [
                new RouteCatalogAuxiliaryOperation(AppId, "project/rebuild/part/v1", EventStoreOperationIdentifiers.DomainServiceProject, "widget"),
                new RouteCatalogAuxiliaryOperation(AppId, "project/rebuild/shared/v1", EventStoreOperationIdentifiers.DomainServiceProject, "widget"),
                new RouteCatalogAuxiliaryOperation(AppId, "project/source-guard/applied-receipt/v1", EventStoreOperationIdentifiers.DomainServiceProject, "widget"),
            ],
            projectionCapabilities: [new(AppId, "widget", "v1", s_fingerprint, ["detail"])],
            localAppId: AppId);

        int acquired = 0;
        int released = 0;
        IRouteCatalogAuthority authority = Substitute.For<IRouteCatalogAuthority>();
        authority.AcquireAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            acquired++;
            return new RouteCatalogDispatchLease(snapshot, () =>
            {
                released++;
                return Task.CompletedTask;
            });
        });

        var guard = new DomainRouteCatalogGuard(
            authority,
            Options.Create(new RouteCatalogHostOptions
            {
                Identity = new(AppId, AppId, "inventory", "topology", "authentication"),
            }));

        ProjectionDispatchRequest validHeader = new(
            new ProjectionRequest("tenant-a", "widget", "owner", []),
            ["detail"],
            "d1",
            s_fingerprint);

        (string path, object argument) = scenario switch
        {
            "part-null-header" => ("/project/rebuild/part/v1", (object)new ProjectionRebuildTransportPartRequest(null!, 0, "[]"u8.ToArray())),
            "part-null-request" => ("/project/rebuild/part/v1", new ProjectionRebuildTransportPartRequest(validHeader with { Request = null! }, 0, "[]"u8.ToArray())),
            "part-null-projection-types" => ("/project/rebuild/part/v1", new ProjectionRebuildTransportPartRequest(validHeader with { ProjectionTypes = null! }, 0, "[]"u8.ToArray())),
            "part-empty-projection-types" => ("/project/rebuild/part/v1", new ProjectionRebuildTransportPartRequest(validHeader with { ProjectionTypes = [] }, 0, "[]"u8.ToArray())),
            "part-null-projection-type-element" => ("/project/rebuild/part/v1", new ProjectionRebuildTransportPartRequest(validHeader with { ProjectionTypes = [null!] }, 0, "[]"u8.ToArray())),
            "dispatch-null-request" => ("/project/v2", validHeader with { Request = null! }),
            "dispatch-null-projection-types" => ("/project/v2", validHeader with { ProjectionTypes = null! }),
            "shared-null-identity" => ("/project/rebuild/shared/v1", new DomainSharedProjectionRebuildRequest(DomainSharedProjectionRebuildProtocol.Version, DomainSharedProjectionRebuildAction.Begin, null!)),
            "receipt-null-scope" => ("/project/source-guard/applied-receipt/v1", new ProjectionAppliedReceiptRequest(null!, 1, "m1", "owner", "gen")),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null),
        };

        var httpContext = new DefaultHttpContext
        {
            RequestAborted = ct,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("eventstore:surface", "service")], "verified-workload")),
        };
        httpContext.Request.Path = path;
        httpContext.Request.Method = HttpMethods.Post;
        httpContext.Request.Headers[RouteCatalogInvocationHandler.RootHeader] = snapshot.RootDigest;
        httpContext.Request.Headers[RouteCatalogInvocationHandler.EpochHeader] = "1";
        var invocation = new DefaultEndpointFilterInvocationContext(httpContext, argument);

        await Should.ThrowAsync<RouteCatalogUnavailableException>(() => guard.AcquireAsync(invocation));
        acquired.ShouldBe(1);
        released.ShouldBe(1);

        bool endpointInvoked = false;
        object? filtered = await new DomainRouteCatalogFilter(guard).InvokeAsync(invocation, _ =>
        {
            endpointInvoked = true;
            return ValueTask.FromResult<object?>(Results.Ok());
        });

        endpointInvoked.ShouldBeFalse();
        ((IStatusCodeHttpResult)filtered!).StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
        acquired.ShouldBe(2);
        released.ShouldBe(2);

        // Positive control: a well-formed transport part against the same committed snapshot is admitted.
        var validContext = new DefaultHttpContext
        {
            RequestAborted = ct,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("eventstore:surface", "service")], "verified-workload")),
        };
        validContext.Request.Path = "/project/rebuild/part/v1";
        validContext.Request.Method = HttpMethods.Post;
        validContext.Request.Headers[RouteCatalogInvocationHandler.RootHeader] = snapshot.RootDigest;
        validContext.Request.Headers[RouteCatalogInvocationHandler.EpochHeader] = "1";
        var validInvocation = new DefaultEndpointFilterInvocationContext(
            validContext,
            new ProjectionRebuildTransportPartRequest(validHeader, 0, "[]"u8.ToArray()));
        await using RouteCatalogDispatchLease? admitted = await guard.AcquireAsync(validInvocation);
        admitted.ShouldNotBeNull();
        acquired.ShouldBe(3);
        released.ShouldBe(2);
    }

    private static HttpRequestMessage CreateProjectPost(string route, string json)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, route)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        AddInternalHeaders(request, Assertion([EventStoreWorkloadOperations.DomainServiceProject]), [ChannelToken]);
        return request;
    }

    private sealed class RecordingReadModelStore(InMemoryReadModelStore inner) : IReadModelStore
    {
        private readonly List<string> _reads = [];
        private readonly List<string> _writes = [];

        internal IReadOnlyList<string> Reads => _reads;

        internal IReadOnlyList<string> Writes => _writes;

        public Task<ReadModelEntry<TValue>> GetAsync<TValue>(
            string storeName,
            string key,
            CancellationToken cancellationToken = default)
            where TValue : class
        {
            _reads.Add(key);
            return inner.GetAsync<TValue>(storeName, key, cancellationToken);
        }

        public Task SaveAsync<TValue>(
            string storeName,
            string key,
            TValue value,
            CancellationToken cancellationToken = default)
            where TValue : class
        {
            _writes.Add(key);
            return inner.SaveAsync(storeName, key, value, cancellationToken);
        }

        public Task<bool> TrySaveAsync<TValue>(
            string storeName,
            string key,
            TValue value,
            string etag,
            CancellationToken cancellationToken = default)
            where TValue : class
        {
            _writes.Add(key);
            return inner.TrySaveAsync(storeName, key, value, etag, cancellationToken);
        }
    }

    private sealed class TransportRebuildHandler : IAsyncDomainProjectionRebuildHandler, IAsyncDomainProjectionRebuildTransportHandler
    {
        public string Domain => "widget";

        public string ProjectionType => "detail";

        public bool OrdinaryDeliveryEnabled => true;

        public DomainProjectionRebuildSemantics RebuildSemantics => DomainProjectionRebuildSemantics.FullReplay;

        public string RebuildTransportStoreName => "statestore";

        public Task<DomainProjectionHandlerResult> ProjectAsync(
            ProjectionRequest request,
            string dispatchId,
            CancellationToken cancellationToken)
            => Task.FromResult(DomainProjectionHandlerResult.Completed());

        public Task<DomainProjectionRebuildPlan> PrepareRebuildAsync(
            ProjectionRequest request,
            string operationId,
            CancellationToken cancellationToken)
            => Task.FromResult(new DomainProjectionRebuildPlan(
                "statestore",
                [ReadModelBatchOperation.Write("view-detail", new[] { request.Events.Length }, ReadModelBatchConcurrency.LastWrite)]));
    }
}
