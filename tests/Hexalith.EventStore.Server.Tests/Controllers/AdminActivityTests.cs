using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;

using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Server.Tests.TestUtilities;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Controllers;

/// <summary>Exercises the direct owner boundary with a counted, read-only verified window.</summary>
public sealed class AdminActivityTests : IDisposable
{
    private const string Path = "/internal/admin/v1/streams/activity?tenantId=TENANT-A";
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
    private readonly DaprClient _state = Substitute.For<DaprClient>();
    private readonly ActivityOwnerFactory _factory;
    private readonly HttpClient _client;
    private readonly ITenantValidator _tenants = Substitute.For<ITenantValidator>();
    private readonly IRbacValidator _rbac = Substitute.For<IRbacValidator>();
    private List<StreamSummary>? _rows;
    private int _reads;
    private int _probes;
    private bool _healthy = true;

    public AdminActivityTests()
    {
        _rows = [Row("a"), Row("A"), Row("hidden"), Row("outside", tenant: "tenant-b"), Row("other", domain: "other")];
        _state.GetStateAsync<List<StreamSummary>>("statestore", StreamActivityIndexKeys.VerifiedRecent, ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>()).Returns(_ => { _reads++; return _rows!; });
        _rbac.ValidateAsync(Arg.Any<ClaimsPrincipal>(), "tenant-a", "orders", AdminActivityRequest.Permission,
            "query", Arg.Any<CancellationToken>(), Arg.Any<string>()).Returns(call =>
                call.ArgAt<string>(6) == "hidden" ? RbacValidationResult.Denied("denied") : RbacValidationResult.Allowed);
        _tenants.ValidateAsync(Arg.Any<ClaimsPrincipal>(), "tenant-a", Arg.Any<CancellationToken>())
            .Returns(TenantValidationResult.AllowedFor("tenant-a"));
        _factory = new ActivityOwnerFactory(_state, services =>
        {
            services.AddSingleton<TimeProvider>(_time);
            services.AddSingleton(_rbac);
            services.AddSingleton(_tenants);
            services.PostConfigure<HealthCheckServiceOptions>(checks => checks.Registrations.Clear());
            services.PostConfigure<HealthCheckServiceOptions>(checks => checks.Registrations.Add(
                new HealthCheckRegistration("private", new ActivityHealthCheck(() =>
                {
                    _probes++;
                    return _healthy;
                }), HealthStatus.Unhealthy, ["ready"])));
        });
        _client = _factory.CreateClient();
        _client.DefaultRequestHeaders.Add("dapr-api-token", _factory.Channel);
        _client.DefaultRequestHeaders.Authorization = new("Bearer", _factory.Human());
    }

    [Fact]
    public async Task FiltersBeforeOrdinalPagingAndBindsContinuationBeforeReading()
    {
        var ct = TestContext.Current.CancellationToken;
        StreamActivityPage first = (await _client.GetFromJsonAsync<StreamActivityPage>(Path + "&count=1", ct)).ShouldNotBeNull();
        first.TotalCount.ShouldBe(2);
        first.Items.Single().AggregateId.ShouldBe("A");
        first.Items.Single().RetainedEventCount.ShouldBeNull();
        first.PartialCoverage.ShouldBeTrue();
        first.SourceStatus.ShouldBe("Current");
        string path = Path + "&count=1&continuationToken=" + first.ContinuationToken.ShouldNotBeNull();
        StreamActivityPage second = (await _client.GetFromJsonAsync<StreamActivityPage>(path, ct)).ShouldNotBeNull();
        second.Items.Single().AggregateId.ShouldBe("a");
        second.ContinuationToken.ShouldBeNull();
        _rbac.ReceivedCalls().Count().ShouldBe(6);
        foreach (string changed in new[] { path + "x", path + "&domain=orders", path.Replace("count=1", "count=2", StringComparison.Ordinal) })
        {
            (await _client.GetAsync(changed, ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        foreach (string changed in new[] { _factory.Human("bob"), _factory.Human(global: true) })
        {
            _client.DefaultRequestHeaders.Authorization = new("Bearer", changed);
            (await _client.GetAsync(path, ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        _client.DefaultRequestHeaders.Authorization = new("Bearer", _factory.Human());
        _time.Advance(TimeSpan.FromMinutes(5));
        (await _client.GetAsync(path, ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _reads.ShouldBe(2);
    }

    /// <summary>Exercises the inclusive page and source boundaries using distinct committed rows.</summary>
    [Theory]
    [InlineData("", 50)]
    [InlineData("&count=100", 100)]
    public async Task PagesTheFullVerifiedWindow(string query, int expected)
    {
        _rows = [.. Enumerable.Range(1, 1000).Select(i => Row($"r{i}"))];
        var ct = TestContext.Current.CancellationToken;
        using var response = await _client.GetAsync(Path + query, ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsByteArrayAsync(ct)).Length.ShouldBeLessThanOrEqualTo(128 * 1024);
        var page = (await response.Content.ReadFromJsonAsync<StreamActivityPage>(ct)).ShouldNotBeNull();
        page.Items.Count.ShouldBe(expected);
        page.TotalCount.ShouldBe(1000);
        page.ContinuationToken.ShouldNotBeNullOrEmpty();
        page.PartialCoverage.ShouldBeTrue();
        _reads.ShouldBe(1);
    }

    [Fact]
    public async Task EscapedMaximumLengthSubjectHasBoundedCallerSpecificCursor()
    {
        var ct = TestContext.Current.CancellationToken;
        _client.DefaultRequestHeaders.Authorization = new("Bearer", _factory.Human(new string('<', 512)));
        var first = (await _client.GetFromJsonAsync<StreamActivityPage>(Path + "&count=1", ct)).ShouldNotBeNull();
        string path = Path + "&count=1&continuationToken=" + first.ContinuationToken.ShouldNotBeNull();
        (await _client.GetAsync(path, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        _client.DefaultRequestHeaders.Authorization = new("Bearer", _factory.Human(new string('>', 512)));
        (await _client.GetAsync(path, ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _reads.ShouldBe(2);
    }

    [Fact]
    public async Task TenantValidatorCanRefuseAnOtherwiseAuthorizedSelection()
    {
        _tenants.ValidateAsync(Arg.Any<ClaimsPrincipal>(), "tenant-a", Arg.Any<CancellationToken>())
            .Returns(TenantValidationResult.Denied("denied"), TenantValidationResult.AllowedFor("different"),
                TenantValidationResult.Denied("offline", Contracts.Authorization.AuthorizationFailureReason.TenantUnavailable));
        foreach (var status in new[] { HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.ServiceUnavailable })
        {
            (await _client.GetAsync(Path, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(status);
        }

        _reads.ShouldBe(0);
        _rbac.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task ActorTenantValidationIsRefusedWithoutInvokingTheActor()
    {
        await using var owner = new ActivityOwnerFactory(_state, services =>
            services.AddScoped<ITenantValidator, ActorTenantValidator>());
        using var client = owner.CreateClient();
        client.DefaultRequestHeaders.Add("dapr-api-token", owner.Channel);
        client.DefaultRequestHeaders.Authorization = new("Bearer", owner.Human());
        (await client.GetAsync(Path, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        _reads.ShouldBe(0);
    }

    [Fact]
    public async Task EmptyFramedGetRemainsBodyless()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Path) { Content = new ByteArrayContent([]) };
        request.Content.Headers.ContentLength = 0;
        (await _client.SendAsync(request, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        _reads.ShouldBe(1);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task BothOwnerOperationsRefuseFramedOrStreamingBodies(int protocol)
    {
        foreach (bool ready in new[] { false, true })
        {
            var result = await _factory.Server.SendAsync(context =>
            {
                context.Request.Protocol = protocol == 1 ? "HTTP/1.1" : $"HTTP/{protocol}";
                context.Request.Method = HttpMethods.Get;
                context.Request.Headers["dapr-api-token"] = _factory.Channel;
                if (protocol == 1)
                {
                    context.Request.Headers.TransferEncoding = "chunked";
                }
                else
                {
                    var feature = Substitute.For<IHttpRequestBodyDetectionFeature>();
                    feature.CanHaveBody.Returns(true);
                    context.Features.Set(feature);
                }

                if (ready)
                {
                    context.Request.Path = "/internal/admin/v1/ready";
                    context.Request.Headers[EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName] =
                        _factory.Token("eventstore", new() { ["azp"] = "eventstore-admin", ["eventstore:operation"] = "admin:ready" });
                }
                else
                {
                    context.Request.Path = "/internal/admin/v1/streams/activity";
                    context.Request.QueryString = new QueryString("?tenantId=tenant-a");
                    context.Request.Headers.Authorization = "Bearer " + _factory.Human();
                }
            }, TestContext.Current.CancellationToken);
            result.Response.StatusCode.ShouldBe(400);
        }
        _reads.ShouldBe(0);
        _probes.ShouldBe(0);
    }

    [Fact]
    public async Task DirectDenialsNeverReadState()
    {
        var ct = TestContext.Current.CancellationToken;
        _client.DefaultRequestHeaders.Add("dapr-caller-app-id", "forged");
        (await _client.GetAsync(Path, ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _client.DefaultRequestHeaders.Remove("dapr-caller-app-id");
        _client.DefaultRequestHeaders.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName, "conflict");
        (await _client.GetAsync(Path, ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _client.DefaultRequestHeaders.Remove(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName);
        (await _client.GetAsync(Path + "&tenantId=tenant-a", ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _client.GetAsync(Path + "&domain=other", ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        foreach (string token in new[] { _factory.Human(global: true, tenant: "other"), _factory.Human(permission: "other") })
        {
            _client.DefaultRequestHeaders.Authorization = new("Bearer", token);
            (await _client.GetAsync(Path, ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        _client.DefaultRequestHeaders.Authorization = new("Bearer", _factory.Human());
        _client.DefaultRequestHeaders.Remove("dapr-api-token");
        _client.DefaultRequestHeaders.Add("dapr-caller-app-id", "eventstore-admin");
        (await _client.GetAsync(Path, ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _reads.ShouldBe(0);
    }

    [Fact]
    public async Task DistinguishesEmptySelectionFromMissingOrInvalidEvidence()
    {
        var ct = TestContext.Current.CancellationToken;
        foreach (List<StreamSummary>? rows in new List<StreamSummary>?[]
        {
            null, [], [Row("a", age: -1)], [Row("a", age: 86401)], [Row("a"), Row("a")],
            [Row("a", tenant: "TENANT-A")], [.. Enumerable.Range(1, 1001).Select(i => Row($"r{i}"))],
        })
        {
            _rows = rows;
            (await _client.GetAsync(Path, ct)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        }

        foreach (int seconds in new[] { 300, 301, 86400 })
        {
            _rows = [Row("hidden", age: seconds), Row("outside", tenant: "tenant-b", age: seconds + 10)];
            var page = (await _client.GetFromJsonAsync<StreamActivityPage>(Path, ct)).ShouldNotBeNull();
            page.TotalCount.ShouldBe(0);
            page.Items.ShouldBeEmpty();
            page.SourceAge.ShouldBe(TimeSpan.FromSeconds(seconds));
            page.SourceStatus.ShouldBe(seconds == 300 ? "Current" : "Stale");
        }
    }

    [Fact]
    public async Task UnavailableDecisionRefusesWholePage()
    {
        _rbac.ValidateAsync(Arg.Any<ClaimsPrincipal>(), "tenant-a", "orders", AdminActivityRequest.Permission,
            "query", Arg.Any<CancellationToken>(), "A").Returns(RbacValidationResult.Denied("unavailable",
                Contracts.Authorization.AuthorizationFailureReason.AuthorizationServiceUnavailable));
        (await _client.GetAsync(Path, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task ReadyRequiresTheDedicatedAssertionAndFreshHealthyObservationWithoutStateAccess()
    {
        const string ready = "/internal/admin/v1/ready";
        const string assertion = EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName;
        var ct = TestContext.Current.CancellationToken;
        string token = _factory.Token("eventstore", new() { ["azp"] = "eventstore-admin", ["eventstore:operation"] = "admin:ready" });
        _client.DefaultRequestHeaders.Add(assertion, token);
        (await _client.GetAsync(ready, ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _client.DefaultRequestHeaders.Authorization = null;
        (await _client.GetAsync(ready, ct)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        _probes.ShouldBe(0);
        (await _client.GetAsync("/ready", ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        using var success = await _client.GetAsync(ready, ct);
        success.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await success.Content.ReadAsStringAsync(ct)).ShouldBeEmpty();
        _time.Advance(TimeSpan.FromSeconds(31));
        (await _client.GetAsync(ready, ct)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        _probes.ShouldBe(1);
        _healthy = false;
        (await _client.GetAsync("/ready", ct)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await _client.GetAsync(ready, ct)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        _probes.ShouldBe(2);
        _reads.ShouldBe(0);
    }

    private StreamSummary Row(string id, string tenant = "tenant-a", string domain = "orders", int age = 0)
        => new(tenant, domain, id, 7, _time.GetUtcNow().AddSeconds(-age), 7, false, StreamStatus.Active);

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _state.Dispose();
    }
}
