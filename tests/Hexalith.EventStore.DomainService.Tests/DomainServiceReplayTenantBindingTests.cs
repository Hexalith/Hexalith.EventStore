using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Client.Aggregates;
using Hexalith.EventStore.Contracts.Replay;
using Hexalith.EventStore.DomainService.Tests.Fixtures;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>
/// Regression tests for QS-2: enforcing a workload assertion's signed tenant binding against the canonical
/// request tenant on domain replay (<c>POST /replay-state</c>) before aggregate reconstruction executes.
/// </summary>
public sealed class DomainServiceReplayTenantBindingTests : DomainServiceTrustBoundaryTestBase
{
    private const string SpyDomain = "replay-spy";

    /// <summary>A matching signed tenant binding (including canonicalizable mixed-case request tenants) is accepted and reconstructs aggregate state.</summary>
    /// <param name="requestTenant">The request tenant supplied in the replay payload.</param>
    [Theory]
    [InlineData("tenant-a")]
    [InlineData("Tenant-A")]
    [InlineData("TENANT-A")]
    public async Task MatchingSignedTenantBinding_IsAcceptedAndReconstructsState(string requestTenant)
    {
        var logs = new CapturingLoggerProvider();
        await using WebApplication app = await StartAsync(logs: logs);
        using HttpRequestMessage request = ReplayRequest(
            tenantId: requestTenant,
            domain: "widget",
            aggregateType: nameof(WidgetAggregate),
            boundTenant: "tenant-a");

        using HttpResponseMessage response = await app.GetTestClient()
            .SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        AggregateReconstructionResult result = (await response.Content
            .ReadFromJsonAsync<AggregateReconstructionResult>(TestContext.Current.CancellationToken))
            .ShouldNotBeNull();
        result.Status.ShouldBe(AggregateReconstructionStatus.Succeeded);
        using JsonDocument state = JsonDocument.Parse(result.StateJson.ShouldNotBeNull());
        state.RootElement.GetProperty("count").GetInt32().ShouldBe(2);
        logs.Messages.ShouldNotContain(static message => message.Contains("InternalAuthenticationDenied", StringComparison.Ordinal));
    }

    /// <summary>Mismatched, non-canonical, wildcard, reserved, or malformed tenant scopes are denied with 403 before aggregate reconstruction runs.</summary>
    /// <param name="boundTenant">The signed <c>eventstore:bound-tenant</c> claim value.</param>
    /// <param name="requestTenant">The request tenant supplied in the replay payload.</param>
    [Theory]
    [InlineData("tenant-a", "tenant-b")]
    [InlineData("tenant-a", "Tenant-B")]
    [InlineData("TENANT-A", "tenant-a")]
    [InlineData("Tenant-A", "Tenant-A")]
    [InlineData("*", "tenant-a")]
    [InlineData("tenant-a", "system")]
    [InlineData("tenant-a", "SYSTEM")]
    [InlineData("system", "system")]
    [InlineData("tenant-a", "")]
    [InlineData("tenant-a", "   ")]
    [InlineData("tenant-a", " tenant-a ")]
    [InlineData("tenant-a", "-tenant-a")]
    [InlineData("tenant-a", "tenant/a")]
    public async Task MismatchedOrInvalidSignedTenantBinding_IsDeniedBeforeReconstruction(string boundTenant, string requestTenant)
    {
        var logs = new CapturingLoggerProvider();
        IAsyncAggregateReplay asyncReplay = CreateReplaySpy();
        IAggregateReplay syncReplay = CreateSyncReplaySpy();
        await using WebApplication app = await StartAsync(logs: logs, configureServices: services =>
        {
            _ = services.AddKeyedSingleton<IAsyncAggregateReplay>(SpyDomain, asyncReplay);
            _ = services.AddKeyedSingleton<IAggregateReplay>(SpyDomain, syncReplay);
        });
        using HttpRequestMessage request = ReplayRequest(
            tenantId: requestTenant,
            domain: SpyDomain,
            aggregateType: "SpyAggregate",
            boundTenant: boundTenant);

        using HttpResponseMessage response = await app.GetTestClient()
            .SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty();
        asyncReplay.ReceivedCalls().ShouldBeEmpty();
        syncReplay.ReceivedCalls().ShouldBeEmpty();
        logs.Messages.ShouldContain(static message =>
            message.Contains("SecurityEvent=InternalAuthenticationDenied", StringComparison.Ordinal)
            && message.Contains("Scheme=" + EventStoreWorkloadAuthenticationDefaults.WorkloadScheme, StringComparison.Ordinal)
            && message.Contains("Reason=" + WorkloadAuthenticationReasons.BindingMismatch, StringComparison.Ordinal)
            && message.Contains("StatusCode=403", StringComparison.Ordinal)
            && message.Contains("Path=/replay-state", StringComparison.Ordinal)
            && message.Contains("CorrelationId=story-5-5-domain", StringComparison.Ordinal));
        logs.Messages.ShouldNotContain(static message =>
            message.Contains("tenant-a", StringComparison.OrdinalIgnoreCase)
            || message.Contains("tenant-b", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>An assertion with duplicate signed tenant binding claims is denied before aggregate reconstruction runs.</summary>
    /// <param name="firstTenant">The first signed tenant binding value.</param>
    /// <param name="secondTenant">The second signed tenant binding value.</param>
    [Theory]
    [InlineData("tenant-a", "tenant-b")]
    [InlineData("tenant-a", "tenant-a")]
    public async Task DuplicateSignedTenantBinding_IsDeniedBeforeReconstruction(string firstTenant, string secondTenant)
    {
        var logs = new CapturingLoggerProvider();
        IAsyncAggregateReplay asyncReplay = CreateReplaySpy();
        await using WebApplication app = await StartAsync(logs: logs, configureServices: services =>
            _ = services.AddKeyedSingleton<IAsyncAggregateReplay>(SpyDomain, asyncReplay));
        string assertion = Assertion(
            [EventStoreWorkloadOperations.DomainServiceReplayState],
            extraClaims: new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = new[] { firstTenant, secondTenant },
            });
        using HttpRequestMessage request = ReplayRequest(
            tenantId: "tenant-a",
            domain: SpyDomain,
            aggregateType: "SpyAggregate",
            assertionOverride: assertion);

        using HttpResponseMessage response = await app.GetTestClient()
            .SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        asyncReplay.ReceivedCalls().ShouldBeEmpty();
        logs.Messages.ShouldContain(static message =>
            message.Contains("Reason=" + WorkloadAuthenticationReasons.BindingAmbiguous, StringComparison.Ordinal));
    }

    /// <summary>An operation-only (unbound) workload assertion remains accepted for both public and reserved-partition replay.</summary>
    /// <param name="requestTenant">The request tenant supplied in the replay payload.</param>
    [Theory]
    [InlineData("tenant-a")]
    [InlineData("system")]
    public async Task UnboundOperationAssertion_IsAcceptedAndReconstructsState(string requestTenant)
    {
        IAsyncAggregateReplay asyncReplay = CreateReplaySpy();
        await using WebApplication app = await StartAsync(configureServices: services =>
            _ = services.AddKeyedSingleton<IAsyncAggregateReplay>(SpyDomain, asyncReplay));
        using HttpRequestMessage request = ReplayRequest(
            tenantId: requestTenant,
            domain: SpyDomain,
            aggregateType: "SpyAggregate",
            boundTenant: null);

        using HttpResponseMessage response = await app.GetTestClient()
            .SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        AggregateReconstructionResult result = (await response.Content
            .ReadFromJsonAsync<AggregateReconstructionResult>(TestContext.Current.CancellationToken))
            .ShouldNotBeNull();
        result.Status.ShouldBe(AggregateReconstructionStatus.Succeeded);
        _ = await asyncReplay.Received(1).ReplayAsync(
            Arg.Is<AggregateReconstructionRequest>(value => value.TenantId == requestTenant),
            Arg.Any<CancellationToken>());
    }

    /// <summary>Direct router replay calls fail closed before invoking replay handlers when an active HTTP principal carries a mismatched signed tenant binding.</summary>
    /// <param name="asynchronous">Whether to invoke <see cref="DomainServiceRequestRouter.ReplayAsync"/> or <see cref="DomainServiceRequestRouter.Replay"/>.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DirectRouterReplay_DeniesMismatchedSignedTenantBindingBeforeReconstruction(bool asynchronous)
    {
        IAsyncAggregateReplay asyncReplay = CreateReplaySpy();
        IAggregateReplay syncReplay = CreateSyncReplaySpy();
        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, "tenant-a"),
                ],
                EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
            },
        };
        var services = new ServiceCollection();
        _ = services.AddSingleton<IHttpContextAccessor>(accessor);
        _ = services.AddKeyedSingleton<IAsyncAggregateReplay>(SpyDomain, asyncReplay);
        _ = services.AddKeyedSingleton<IAggregateReplay>(SpyDomain, syncReplay);
        using ServiceProvider provider = services.BuildServiceProvider();
        AggregateReconstructionRequest payload = BuildPayload("tenant-b", SpyDomain, "SpyAggregate");

        if (asynchronous)
        {
            _ = await Should.ThrowAsync<UnauthorizedAccessException>(() =>
                DomainServiceRequestRouter.ReplayAsync(provider, payload, TestContext.Current.CancellationToken));
        }
        else
        {
            _ = Should.Throw<UnauthorizedAccessException>(() =>
                DomainServiceRequestRouter.Replay(provider, payload));
        }

        asyncReplay.ReceivedCalls().ShouldBeEmpty();
        syncReplay.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Physical duplicate or blank tenant-binding claims on a principal fail closed as ambiguous.</summary>
    /// <param name="scenario">The malformed principal scenario.</param>
    [Theory]
    [InlineData("duplicate-identical")]
    [InlineData("duplicate-distinct")]
    [InlineData("split-identities")]
    [InlineData("whitespace")]
    public void TryAuthorize_RejectsDuplicateOrBlankPhysicalTenantBindingsAsAmbiguous(string scenario)
    {
        ClaimsPrincipal principal = scenario switch
        {
            "duplicate-identical" => new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, "tenant-a"),
                new Claim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, "tenant-a"),
            ],
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
            "duplicate-distinct" => new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, "tenant-a"),
                new Claim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, "tenant-b"),
            ],
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
            "split-identities" => new ClaimsPrincipal(
            [
                new ClaimsIdentity(
                    [new Claim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, "tenant-a")],
                    EventStoreWorkloadAuthenticationDefaults.WorkloadScheme),
                new ClaimsIdentity(
                    [new Claim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, "tenant-a")],
                    EventStoreWorkloadAuthenticationDefaults.WorkloadScheme),
            ]),
            "whitespace" => new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, "   "),
            ],
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null),
        };

        bool authorized = DomainReplayTenantBinding.TryMatchTenant(
            principal,
            BuildPayload("tenant-a", SpyDomain, "SpyAggregate"),
            out string? denialReason);

        authorized.ShouldBeFalse();
        denialReason.ShouldBe(WorkloadAuthenticationReasons.BindingAmbiguous);
    }

    private static IAsyncAggregateReplay CreateReplaySpy()
    {
        IAsyncAggregateReplay replay = Substitute.For<IAsyncAggregateReplay>();
        _ = replay.CanReplayAggregateType(Arg.Any<string>()).Returns(true);
        _ = replay.ReplayAsync(Arg.Any<AggregateReconstructionRequest>(), Arg.Any<CancellationToken>())
            .Returns(AggregateReconstructionResult.Succeeded("{\"replayed\":true}", 2));
        return replay;
    }

    private static IAggregateReplay CreateSyncReplaySpy()
    {
        IAggregateReplay replay = Substitute.For<IAggregateReplay>();
        _ = replay.CanReplayAggregateType(Arg.Any<string>()).Returns(true);
        _ = replay.Replay(Arg.Any<AggregateReconstructionRequest>())
            .Returns(AggregateReconstructionResult.Succeeded("{\"replayed\":true}", 2));
        return replay;
    }

    private static AggregateReconstructionRequest BuildPayload(string tenantId, string domain, string aggregateType)
        => new(
            TenantId: tenantId,
            Domain: domain,
            AggregateType: aggregateType,
            AggregateId: "widget-1",
            UpToSequence: 2,
            Events:
            [
                new ReplayEventEnvelope(1, nameof(WidgetCreated), Encoding.UTF8.GetBytes("{}"), "json", 1, "01J00000000000000000000001", "corr-1", null),
                new ReplayEventEnvelope(2, nameof(WidgetCreated), Encoding.UTF8.GetBytes("{}"), "json", 1, "01J00000000000000000000002", "corr-1", null),
            ],
            IncludeTimeline: false,
            RequestId: "replay-req-1");

    private static HttpRequestMessage ReplayRequest(
        string tenantId,
        string domain,
        string aggregateType,
        string? boundTenant = null,
        string? assertionOverride = null)
    {
        IReadOnlyDictionary<string, object>? extraClaims = boundTenant is null
            ? null
            : new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = boundTenant,
            };
        string assertion = assertionOverride
            ?? Assertion([EventStoreWorkloadOperations.DomainServiceReplayState], extraClaims: extraClaims);
        var request = new HttpRequestMessage(HttpMethod.Post, "/replay-state")
        {
            Content = JsonContent.Create(BuildPayload(tenantId, domain, aggregateType), options: JsonSerializerOptions.Web),
        };
        AddInternalHeaders(request, assertion, [ChannelToken]);
        return request;
    }
}
