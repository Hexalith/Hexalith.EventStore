using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>
/// Story 5.5 (QF-1): domain-service query administrator verification requires authenticated actor binding before any
/// registered <see cref="IDomainServiceAdministratorVerifier"/> is invoked, including on the legacy unbound query
/// lane, while preserving legitimate actor-bound legacy and <see cref="QueryCallerAuthorityBinding"/> queries.
/// </summary>
public sealed class DomainServiceQueryActorBindingTests : DomainServiceTrustBoundaryTestBase
{
    /// <summary>
    /// On the legacy query lane (no <see cref="QueryCallerAuthority"/> and no signed <c>eventstore:bound-actor</c>),
    /// an unbound workload assertion never invokes any registered administrator verifier and never preserves
    /// <see cref="QueryEnvelope.IsGlobalAdmin"/>, while still dispatching the query as a normal non-admin read.
    /// </summary>
    /// <param name="verifierBehavior">Whether the registered verifier would allow or throw if invoked.</param>
    [Theory]
    [InlineData("allow")]
    [InlineData("throw")]
    public async Task LegacyQuery_UnboundAssertion_NeverInvokesVerifierOrPreservesAdminHint(string verifierBehavior)
    {
        var observed = new ConcurrentQueue<QueryEnvelope>();
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        IDomainQueryHandler handler = CreateCapturingHandler("probe-legacy-unbound", observed);
        await using WebApplication app = await StartAsync(configureServices: services =>
        {
            _ = services.AddScoped(_ => handler);
            _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
            {
                verifierCalls.Enqueue(claim);
                if (verifierBehavior == "throw")
                {
                    throw new InvalidOperationException("Verifier must not be called for unbound legacy queries.");
                }

                return true;
            }));
        });

        var query = new QueryEnvelope(
            "tenant-a",
            "widget",
            "widget-1",
            "probe-legacy-unbound",
            [],
            "corr-legacy-unbound",
            "acting-user",
            isGlobalAdmin: true);
        using HttpRequestMessage request = QueryRequest(
            query,
            Assertion([EventStoreWorkloadOperations.DomainServiceQuery]));

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        QueryResult result = (await response.Content.ReadFromJsonAsync<QueryResult>(TestContext.Current.CancellationToken))!;
        result.Success.ShouldBeTrue();
        verifierCalls.ShouldBeEmpty();
        QueryEnvelope dispatched = observed.ShouldHaveSingleItem();
        dispatched.IsGlobalAdmin.ShouldBeFalse();
        dispatched.UserId.ShouldBe("acting-user");
    }

    /// <summary>
    /// Mismatched, non-canonical, wildcard, or reserved-for-public signed actor, tenant, or domain bindings on a
    /// legacy query fail closed with HTTP 403 before any administrator verifier or query handler runs, regardless of
    /// whether <see cref="QueryEnvelope.IsGlobalAdmin"/> is set.
    /// </summary>
    /// <param name="scenario">The mismatched binding scenario.</param>
    /// <param name="isGlobalAdmin">Whether the untrusted administrator hint is set.</param>
    [Theory]
    [InlineData("mismatched-actor", true)]
    [InlineData("mismatched-actor", false)]
    [InlineData("case-mismatched-actor", true)]
    [InlineData("mismatched-original-actor", true)]
    [InlineData("mismatched-tenant", true)]
    [InlineData("wildcard-tenant", true)]
    [InlineData("non-canonical-tenant", true)]
    [InlineData("reserved-tenant-for-public", true)]
    [InlineData("mismatched-domain", true)]
    public async Task LegacyQuery_MismatchedSignedBinding_FailsClosedBeforeVerifierAndHandler(string scenario, bool isGlobalAdmin)
    {
        var observed = new ConcurrentQueue<QueryEnvelope>();
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        IDomainQueryHandler handler = CreateCapturingHandler("probe-binding-mismatch", observed);
        await using WebApplication app = await StartAsync(configureServices: services =>
        {
            _ = services.AddScoped(_ => handler);
            _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
            {
                verifierCalls.Enqueue(claim);
                return true;
            }));
        });

        var bindings = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = "tenant-a",
            [EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] = "widget",
            [EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] = "acting-user",
        };
        QueryEnvelope query = new(
            "tenant-a",
            "widget",
            "widget-1",
            "probe-binding-mismatch",
            [],
            "corr-mismatch",
            "acting-user",
            isGlobalAdmin: isGlobalAdmin);
        switch (scenario)
        {
            case "mismatched-actor":
                bindings[EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] = "other-user";
                break;
            case "case-mismatched-actor":
                bindings[EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] = "ACTING-USER";
                break;
            case "mismatched-original-actor":
                query = query with { OriginalActorId = "spoofed-actor" };
                break;
            case "mismatched-tenant":
                bindings[EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = "tenant-b";
                break;
            case "wildcard-tenant":
                bindings[EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = "*";
                break;
            case "non-canonical-tenant":
                bindings[EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = "Tenant-A";
                break;
            case "reserved-tenant-for-public":
                bindings[EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = "system";
                break;
            case "mismatched-domain":
                bindings[EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] = "orders";
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null);
        }

        using HttpRequestMessage request = QueryRequest(
            query,
            Assertion([EventStoreWorkloadOperations.DomainServiceQuery], extraClaims: bindings));

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, scenario);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty(scenario);
        verifierCalls.ShouldBeEmpty(scenario);
        observed.ShouldBeEmpty(scenario);
    }

    /// <summary>
    /// A legacy query carrying a valid signed <c>eventstore:bound-actor</c> (plus matching tenant and domain bindings,
    /// including reserved <c>system</c> tenant and legitimately delegated queries) invokes registered administrator
    /// verifiers and preserves or strips <see cref="QueryEnvelope.IsGlobalAdmin"/> according to their verdict.
    /// </summary>
    /// <param name="tenant">The request and bound tenant.</param>
    /// <param name="delegated">Whether the query is legitimately delegated.</param>
    /// <param name="verifierAllows">Whether the registered administrator verifier confirms current membership.</param>
    [Theory]
    [InlineData("tenant-a", false, true)]
    [InlineData("tenant-a", false, false)]
    [InlineData("system", false, true)]
    [InlineData("tenant-a", true, true)]
    [InlineData("system", true, true)]
    public async Task LegacyQuery_ValidSignedActorBinding_InvokesVerifierAndHonorsConfirmedAuthority(
        string tenant,
        bool delegated,
        bool verifierAllows)
    {
        var observed = new ConcurrentQueue<QueryEnvelope>();
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        IDomainQueryHandler handler = CreateCapturingHandler("probe-bound-legacy", observed);
        await using WebApplication app = await StartAsync(configureServices: services =>
        {
            _ = services.AddScoped(_ => handler);
            _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
            {
                verifierCalls.Enqueue(claim);
                return verifierAllows;
            }));
        });

        QueryEnvelope query = new(
            tenant,
            "widget",
            "widget-1",
            "probe-bound-legacy",
            [],
            "corr-bound-legacy",
            "admin-user",
            isGlobalAdmin: true)
        {
            OriginalActorId = delegated ? "admin-user" : null,
            IsDelegated = delegated,
            DelegationId = delegated ? "delegation-1" : null,
            AuthenticatedWorkloadId = delegated ? "delegating-client" : null,
        };
        var bindings = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = tenant,
            [EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] = "widget",
            [EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] = "admin-user",
        };
        using HttpRequestMessage request = QueryRequest(
            query,
            Assertion([EventStoreWorkloadOperations.DomainServiceQuery], extraClaims: bindings));

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        QueryResult result = (await response.Content.ReadFromJsonAsync<QueryResult>(TestContext.Current.CancellationToken))!;
        result.Success.ShouldBeTrue();
        DomainServiceAdministratorClaim claim = verifierCalls.ShouldHaveSingleItem();
        claim.TenantId.ShouldBe(tenant);
        claim.Domain.ShouldBe("widget");
        claim.UserId.ShouldBe("admin-user");
        claim.CorrelationId.ShouldBe("corr-bound-legacy");
        observed.ShouldHaveSingleItem().IsGlobalAdmin.ShouldBe(verifierAllows);
    }

    /// <summary>
    /// A legacy query with inconsistent delegation metadata never invokes any administrator verifier and strips
    /// <see cref="QueryEnvelope.IsGlobalAdmin"/> even when <c>eventstore:bound-actor</c> matches
    /// <see cref="QueryEnvelope.UserId"/>.
    /// </summary>
    /// <param name="scenario">The inconsistent delegation metadata scenario.</param>
    [Theory]
    [InlineData("delegated-missing-original-actor")]
    [InlineData("delegated-blank-original-actor")]
    [InlineData("delegated-blank-delegation-id")]
    [InlineData("undelegated-with-delegation-id")]
    public async Task LegacyQuery_InconsistentDelegationMetadata_NeverInvokesVerifierOrRestoresAdminHint(string scenario)
    {
        var observed = new ConcurrentQueue<QueryEnvelope>();
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        IDomainQueryHandler handler = CreateCapturingHandler("probe-delegation-inconsistent", observed);
        await using WebApplication app = await StartAsync(configureServices: services =>
        {
            _ = services.AddScoped(_ => handler);
            _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
            {
                verifierCalls.Enqueue(claim);
                return true;
            }));
        });

        QueryEnvelope baseQuery = new(
            "tenant-a",
            "widget",
            "widget-1",
            "probe-delegation-inconsistent",
            [],
            "corr-delegation",
            "admin-user",
            isGlobalAdmin: true);
        QueryEnvelope query = scenario switch
        {
            "delegated-missing-original-actor" => baseQuery with { IsDelegated = true, OriginalActorId = null },
            "delegated-blank-original-actor" => baseQuery with { IsDelegated = true, OriginalActorId = "   " },
            "delegated-blank-delegation-id" => baseQuery with { IsDelegated = true, OriginalActorId = "admin-user", DelegationId = "   " },
            "undelegated-with-delegation-id" => baseQuery with { IsDelegated = false, DelegationId = "delegation-1" },
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null),
        };

        var bindings = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = "tenant-a",
            [EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] = "widget",
            [EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] = "admin-user",
        };
        using HttpRequestMessage request = QueryRequest(
            query,
            Assertion([EventStoreWorkloadOperations.DomainServiceQuery], extraClaims: bindings));

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        if (scenario == "delegated-blank-original-actor")
        {
            // TryValidateSuppliedBindings rejects non-null OriginalActorId != boundActor before dispatch.
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, scenario);
            observed.ShouldBeEmpty(scenario);
        }
        else
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK, scenario);
            observed.ShouldHaveSingleItem().IsGlobalAdmin.ShouldBeFalse(scenario);
        }

        verifierCalls.ShouldBeEmpty(scenario);
    }

    /// <summary>
    /// A query bound with a valid <see cref="QueryCallerAuthorityBinding"/> satisfies authenticated actor binding
    /// and invokes the administrator verifier to restore confirmed administrator context.
    /// </summary>
    [Fact]
    public async Task AuthorityBoundQuery_ValidBinding_InvokesVerifierAndPreservesConfirmedAdminHint()
    {
        var observed = new ConcurrentQueue<QueryEnvelope>();
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        IDomainQueryHandler handler = CreateCapturingHandler("probe-authority-admin", observed);
        await using WebApplication app = await StartAsync(configureServices: services =>
        {
            _ = services.AddScoped(_ => handler);
            _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
            {
                verifierCalls.Enqueue(claim);
                return true;
            }));
        });

        var query = new QueryEnvelope(
            "tenant-a",
            "widget",
            "widget-1",
            "probe-authority-admin",
            "{}"u8.ToArray(),
            "corr-authority-admin",
            "admin-user",
            isGlobalAdmin: true)
        {
            OriginalActorId = "admin-user",
            CallerAuthority = new("authenticated-caller", ["ProjectUser"], ["read_metadata"]),
        };
        Dictionary<string, object> bindings = QueryCallerAuthorityBinding.Bind(query)
            .ToDictionary(static pair => pair.Key, static pair => (object)pair.Value, StringComparer.Ordinal);
        using HttpRequestMessage request = QueryRequest(
            query,
            Assertion([EventStoreWorkloadOperations.DomainServiceQuery], extraClaims: bindings));

        using HttpResponseMessage response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        QueryResult result = (await response.Content.ReadFromJsonAsync<QueryResult>(TestContext.Current.CancellationToken))!;
        result.Success.ShouldBeTrue();
        DomainServiceAdministratorClaim claim = verifierCalls.ShouldHaveSingleItem();
        claim.UserId.ShouldBe("admin-user");
        observed.ShouldHaveSingleItem().IsGlobalAdmin.ShouldBeTrue();
    }

    /// <summary>
    /// Direct calls to <see cref="DomainServiceAdministratorAssertions.RebuildAsync(IServiceProvider, QueryEnvelope, CancellationToken)"/>
    /// fail closed without invoking any registered verifier when no valid authenticated <c>EventStoreWorkload</c>
    /// actor binding is present on <see cref="IHttpContextAccessor"/>.
    /// </summary>
    /// <param name="scenario">The missing, unauthenticated, or ambiguous principal shape.</param>
    [Theory]
    [InlineData("no-http-context")]
    [InlineData("unauthenticated-identity")]
    [InlineData("non-workload-scheme")]
    [InlineData("wrong-operation")]
    [InlineData("missing-actor-binding")]
    [InlineData("blank-actor-binding")]
    [InlineData("duplicate-actor-binding")]
    [InlineData("duplicate-actor-binding-across-identities")]
    [InlineData("mismatched-actor-binding")]
    [InlineData("missing-workload-claim")]
    [InlineData("duplicate-workload-claim")]
    [InlineData("tampered-authority-query")]
    public async Task DirectRebuild_WithoutValidAuthenticatedWorkloadActorBinding_NeverInvokesVerifier(string scenario)
    {
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        var logs = new CapturingLoggerProvider();
        QueryEnvelope query = new(
            "tenant-a",
            "widget",
            "widget-1",
            "probe-direct-rebuild",
            [],
            "corr-direct",
            "admin-user",
            isGlobalAdmin: true);
        if (scenario == "tampered-authority-query")
        {
            query = query with
            {
                OriginalActorId = "admin-user",
                CallerAuthority = new("authenticated-caller", ["Reader"], []),
            };
        }

        ClaimsPrincipal? principal = scenario switch
        {
            "no-http-context" => null,
            "unauthenticated-identity" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                ])),
            "non-workload-scheme" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                ],
                "Bearer")),
            "wrong-operation" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceProcess),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                ],
                EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
            "missing-actor-binding" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                ],
                EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
            "blank-actor-binding" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "   "),
                ],
                EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
            "duplicate-actor-binding" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                ],
                EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
            "duplicate-actor-binding-across-identities" => new ClaimsPrincipal(
                [
                    new ClaimsIdentity(
                        [
                            new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                            new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                            new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                        ],
                        EventStoreWorkloadAuthenticationDefaults.WorkloadScheme),
                    new ClaimsIdentity(
                        [
                            new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                        ],
                        "Secondary"),
                ]),
            "mismatched-actor-binding" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "other-user"),
                ],
                EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
            "missing-workload-claim" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                ],
                EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
            "duplicate-workload-claim" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "admin-user"),
                ],
                EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
            "tampered-authority-query" => new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                    new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                    .. QueryCallerAuthorityBinding.Bind(query with { Payload = "[]"u8.ToArray() })
                        .Select(static pair => new Claim(pair.Key, pair.Value)),
                ],
                EventStoreWorkloadAuthenticationDefaults.WorkloadScheme)),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null),
        };

        ServiceCollection services = new();
        _ = services.AddLogging(builder =>
        {
            _ = builder.ClearProviders();
            _ = builder.AddFilter(typeof(DomainServiceAdministratorAssertions).FullName, LogLevel.Debug);
            _ = builder.AddProvider(logs);
        });
        _ = services.AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
        {
            verifierCalls.Enqueue(claim);
            return true;
        }));
        if (principal is not null)
        {
            _ = services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext { User = principal },
            });
        }

        await using ServiceProvider provider = services.BuildServiceProvider();

        QueryEnvelope rebuilt = await DomainServiceAdministratorAssertions.RebuildAsync(
            provider,
            query,
            TestContext.Current.CancellationToken);

        rebuilt.IsGlobalAdmin.ShouldBeFalse(scenario);
        verifierCalls.ShouldBeEmpty(scenario);
        var removal = logs.Entries.Where(static entry => entry.EventId.Id == 5521).ShouldHaveSingleItem(scenario);
        removal.Level.ShouldBe(LogLevel.Warning);
        removal.Message.ShouldContain("SecurityEvent=WireAdminAssertionRemoved", Case.Sensitive);
    }

    /// <summary>
    /// Direct calls to <see cref="DomainQueryDispatcher"/> deny supplied mismatched or ambiguous bindings before
    /// administrator verification or handler execution runs.
    /// </summary>
    /// <param name="scenario">The supplied binding fault.</param>
    [Theory]
    [InlineData("mismatched-actor")]
    [InlineData("duplicate-actor")]
    [InlineData("blank-actor")]
    [InlineData("mismatched-tenant")]
    [InlineData("mismatched-domain")]
    public async Task DirectDispatcher_InvalidSuppliedBinding_ReturnsSafeDenialBeforeVerifierAndHandler(string scenario)
    {
        var observed = new ConcurrentQueue<QueryEnvelope>();
        var verifierCalls = new ConcurrentQueue<DomainServiceAdministratorClaim>();
        IDomainQueryHandler handler = CreateCapturingHandler("probe-direct-dispatch", observed);
        QueryEnvelope query = new(
            "tenant-a",
            "widget",
            "widget-1",
            "probe-direct-dispatch",
            [],
            "corr-direct-dispatch",
            "acting-user",
            isGlobalAdmin: true);
        Claim[] claims = scenario switch
        {
            "mismatched-actor" =>
            [
                new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "other-user"),
            ],
            "duplicate-actor" =>
            [
                new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "acting-user"),
                new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "acting-user"),
            ],
            "blank-actor" =>
            [
                new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, "   "),
            ],
            "mismatched-tenant" =>
            [
                new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                new Claim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, "tenant-b"),
            ],
            "mismatched-domain" =>
            [
                new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                new Claim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                new Claim(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType, "orders"),
            ],
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null),
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, EventStoreWorkloadAuthenticationDefaults.WorkloadScheme));
        await using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IHttpContextAccessor>(new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext { User = principal },
            })
            .AddSingleton(handler)
            .AddSingleton<IDomainServiceAdministratorVerifier>(new DelegateVerifier(claim =>
            {
                verifierCalls.Enqueue(claim);
                return true;
            }))
            .BuildServiceProvider();

        QueryResult verifiedResult = await DomainQueryDispatcher.ExecuteWithAdministratorVerificationAsync(
            provider,
            query,
            TestContext.Current.CancellationToken);
        QueryResult directResult = await DomainQueryDispatcher.ExecuteAsync(
            provider,
            query,
            TestContext.Current.CancellationToken);

        verifiedResult.Success.ShouldBeFalse(scenario);
        verifiedResult.ErrorMessage.ShouldBe("safe-denial", scenario);
        directResult.Success.ShouldBeFalse(scenario);
        directResult.ErrorMessage.ShouldBe("safe-denial", scenario);
        verifierCalls.ShouldBeEmpty(scenario);
        observed.ShouldBeEmpty(scenario);
    }

    private static IDomainQueryHandler CreateCapturingHandler(string queryType, ConcurrentQueue<QueryEnvelope> observed)
    {
        IDomainQueryHandler handler = Substitute.For<IDomainQueryHandler>();
        _ = handler.Domain.Returns("widget");
        _ = handler.QueryType.Returns(queryType);
        _ = handler.ExecuteAsync(Arg.Any<QueryEnvelope>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            observed.Enqueue(call.Arg<QueryEnvelope>());
            return QueryResult.FromPayload(JsonSerializer.SerializeToElement(new { ok = true }));
        });
        return handler;
    }

    private static HttpRequestMessage QueryRequest(QueryEnvelope query, string assertion)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/query")
        {
            Content = JsonContent.Create(query, options: JsonSerializerOptions.Web),
        };
        AddInternalHeaders(request, assertion, [ChannelToken]);
        return request;
    }
}
