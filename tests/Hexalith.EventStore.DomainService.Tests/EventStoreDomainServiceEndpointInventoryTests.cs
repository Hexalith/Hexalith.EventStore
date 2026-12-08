using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>
/// Endpoint inventory security validation tests separated into their own parallel xUnit class.
/// </summary>
public sealed class EventStoreDomainServiceEndpointInventoryTests
{
    /// <summary>
    /// Story 5.5 route override: a host override of an SDK route that drops or weakens the policy, or any extra
    /// anonymous endpoint, is an inventory violation; an override carrying the exact policy is compliant.
    /// </summary>
    [Fact]
    public async Task EndpointInventory_RejectsWeakOverridesAndExtraAnonymousEndpoints()
    {
        await using WebApplication weak = BuildWithOverride(app => app.MapPost("/project", () => "weak"));
        await using WebApplication anonymousExtra = BuildWithOverride(app => app.MapGet("/debug", () => "open").AllowAnonymous());
        await using WebApplication wrongPolicy = BuildWithOverride(app => app.MapPost("/project/v2", () => "wrong")
            .RequireAuthorization(EventStoreDomainServicePolicies.Query));
        await using WebApplication secured = BuildWithOverride(app => app.MapPost("/project", () => "secured")
            .RequireAuthorization(EventStoreDomainServicePolicies.Project));

        EventStoreDomainServiceEndpointInventory.Validate(GetRouteEndpoints(weak), fallbackPolicy: ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationExtensions.CreateAnyWorkloadPolicy(ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationDefaults.WorkloadScheme))
            .ShouldHaveSingleItem().ShouldContain("/project");
        EventStoreDomainServiceEndpointInventory.Validate(GetRouteEndpoints(anonymousExtra), fallbackPolicy: ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationExtensions.CreateAnyWorkloadPolicy(ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationDefaults.WorkloadScheme))
            .ShouldHaveSingleItem().ShouldContain("/debug");
        EventStoreDomainServiceEndpointInventory.Validate(GetRouteEndpoints(wrongPolicy), fallbackPolicy: ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationExtensions.CreateAnyWorkloadPolicy(ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationDefaults.WorkloadScheme))
            .ShouldHaveSingleItem().ShouldContain("/project/v2");
        EventStoreDomainServiceEndpointInventory.Validate(GetRouteEndpoints(secured), fallbackPolicy: ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationExtensions.CreateAnyWorkloadPolicy(ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationDefaults.WorkloadScheme))
            .ShouldBeEmpty();

        static WebApplication BuildWithOverride(Action<WebApplication> mapOverride)
        {
            WebApplicationBuilder builder = CreateBuilder();
            _ = builder.AddEventStoreDomainService();
            WebApplication app = builder.Build();
            mapOverride(app);
            _ = app.UseEventStoreDomainService();
            return app;
        }
    }

    /// <summary>A GET-only canonical route requires its exact policy and cannot rely on fallback or public markers.</summary>
    /// <param name="publicConfiguration">The public metadata applied to the GET route.</param>
    [Theory]
    [InlineData("none")]
    [InlineData("anonymous")]
    [InlineData("marker")]
    public async Task EndpointInventory_GetOnlyCanonicalRouteRequiresPrivateAccess(string publicConfiguration)
    {
        WebApplicationBuilder builder = CreateBuilder();
        _ = builder.AddEventStoreDomainService();
        await using WebApplication app = builder.Build();
        RouteHandlerBuilder route = app.MapGet("/project", () => "diagnostic view");
        if (publicConfiguration == "anonymous")
        {
            _ = route.AllowAnonymous();
        }
        else if (publicConfiguration == "marker")
        {
            _ = route.AllowEventStorePublicEndpoint("/project");
        }

        _ = app.UseEventStoreDomainService();
        Microsoft.AspNetCore.Authorization.AuthorizationPolicy fallback = ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationExtensions
            .CreateAnyWorkloadPolicy(ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationDefaults.WorkloadScheme);
        IReadOnlyList<string> violations = EventStoreDomainServiceEndpointInventory.Validate(GetRouteEndpoints(app), fallback);
        violations.ShouldContain($"/project: the effective endpoint must require policy '{EventStoreDomainServicePolicies.Project}'.");
        if (publicConfiguration != "none")
        {
            violations.ShouldContain("/project: a canonical route cannot be public.");
        }
    }

    /// <summary>A GET-only canonical route with explicit authorization must use its catalog policy.</summary>
    /// <param name="authorization">The authorization applied to the GET route.</param>
    [Theory]
    [InlineData("default")]
    [InlineData("wrong-policy")]
    [InlineData("project-policy")]
    public async Task EndpointInventory_GetOnlyCanonicalRouteRejectsWeakExplicitAuthorization(string authorization)
    {
        WebApplicationBuilder builder = CreateBuilder();
        _ = builder.AddEventStoreDomainService();
        await using WebApplication app = builder.Build();
        RouteHandlerBuilder route = app.MapGet("/project", () => "diagnostic view");
        if (authorization == "default")
        {
            _ = route.RequireAuthorization();
        }
        else if (authorization == "wrong-policy")
        {
            _ = route.RequireAuthorization(EventStoreDomainServicePolicies.Query);
        }
        else
        {
            _ = route.RequireAuthorization(EventStoreDomainServicePolicies.Project);
        }

        _ = app.UseEventStoreDomainService();
        Microsoft.AspNetCore.Authorization.AuthorizationPolicy fallback = ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationExtensions
            .CreateAnyWorkloadPolicy(ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationDefaults.WorkloadScheme);
        IReadOnlyList<string> violations = EventStoreDomainServiceEndpointInventory.Validate(GetRouteEndpoints(app), fallback);
        if (authorization == "project-policy")
        {
            violations.ShouldBeEmpty();
        }
        else
        {
            violations.ShouldHaveSingleItem().ShouldContain($"/project: the effective endpoint must require policy '{EventStoreDomainServicePolicies.Project}'.");
        }
    }

    /// <summary>Explicit public metadata cannot create anonymous exceptions on conforming hosts.</summary>
    /// <param name="route">The literal public route.</param>
    /// <param name="method">Its single HTTP method.</param>
    [Theory]
    [InlineData("/metadata/timesheets", "GET")]
    [InlineData("/api/timesheets/magic-links/confirm", "GET")]
    [InlineData("/api/timesheets/magic-links/confirm/submit", "POST")]
    [InlineData("/api/timesheets/magic-links/adjust", "GET")]
    [InlineData("/api/timesheets/magic-links/adjust/submit", "POST")]
    public async Task EndpointInventory_RejectsExplicitPublicRoutes(string route, string method)
    {
        WebApplicationBuilder builder = CreateBuilder();
        _ = builder.AddEventStoreDomainService();
        await using WebApplication app = builder.Build();
        if (method == HttpMethods.Get)
        {
            _ = app.MapGet(route, () => "public").AllowEventStorePublicEndpoint(route);
        }
        else
        {
            _ = app.MapPost(route, () => "public").AllowEventStorePublicEndpoint(route);
        }

        _ = app.UseEventStoreDomainService();
        EventStoreDomainServiceEndpointInventory.Validate(GetRouteEndpoints(app), fallbackPolicy: null)
            .ShouldHaveSingleItem().ShouldContain("only exact health, alive, and ready probes may be anonymous.");
    }

    /// <summary>A marker cannot make a bare, protected, mismatched, or broad route public.</summary>
    /// <param name="scenario">The invalid endpoint configuration.</param>
    [Theory]
    [InlineData("bare")]
    [InlineData("canonical")]
    [InlineData("sidecar")]
    [InlineData("mismatched")]
    [InlineData("template")]
    [InlineData("all-methods")]
    [InlineData("multi-method")]
    [InlineData("group")]
    [InlineData("mixed-authorization")]
    [InlineData("duplicate-marker")]
    public async Task EndpointInventory_RejectsInvalidPublicOptIns(string scenario)
    {
        WebApplicationBuilder builder = CreateBuilder();
        _ = builder.AddEventStoreDomainService();
        await using WebApplication app = builder.Build();
        switch (scenario)
        {
            case "bare":
                _ = app.MapGet("/public", () => "open").AllowAnonymous();
                break;
            case "canonical":
                _ = app.MapPost("/project/v2", () => "open")
                    .RequireAuthorization(EventStoreDomainServicePolicies.Project)
                    .AllowEventStorePublicEndpoint("/project/v2");
                break;
            case "sidecar":
                _ = app.MapPost("/widget/events", () => "open")
                    .WithTopic("pubsub", "widget.events")
                    .RequireEventStoreSidecarChannel()
                    .AllowEventStorePublicEndpoint("/widget/events");
                break;
            case "mismatched":
                _ = app.MapGet("/public", () => "open").AllowEventStorePublicEndpoint("/other");
                break;
            case "template":
                _ = app.MapGet("/public/{id}", (string id) => id).AllowEventStorePublicEndpoint("/public/{id}");
                break;
            case "all-methods":
                _ = app.Map("/public", () => "open").AllowEventStorePublicEndpoint("/public");
                break;
            case "multi-method":
                _ = app.MapMethods("/public", [HttpMethods.Get, HttpMethods.Post], () => "open")
                    .AllowEventStorePublicEndpoint("/public");
                break;
            case "mixed-authorization":
                _ = app.MapGet("/public", () => "open")
                    .RequireAuthorization(EventStoreDomainServicePolicies.AnyWorkload)
                    .AllowEventStorePublicEndpoint("/public");
                break;
            case "duplicate-marker":
                _ = app.MapGet("/public", () => "open")
                    .AllowEventStorePublicEndpoint("/public")
                    .AllowEventStorePublicEndpoint("/public");
                break;
            default:
                _ = app.MapGroup("/public").AllowEventStorePublicEndpoint("/public")
                    .MapGet("/child", () => "open");
                break;
        }

        _ = app.UseEventStoreDomainService();
        EventStoreDomainServiceEndpointInventory.Validate(GetRouteEndpoints(app), fallbackPolicy: null)
            .ShouldNotBeEmpty(scenario);
    }

    /// <summary>Without a fallback policy every endpoint lacking authorization metadata is a violation.</summary>
    [Fact]
    public async Task EndpointInventory_WithoutFallbackPolicy_RequiresExplicitMetadata()
    {
        WebApplicationBuilder builder = CreateBuilder();
        _ = builder.AddEventStoreDomainService();
        await using WebApplication app = builder.Build();
        _ = app.MapGet("/unprotected", () => "x");
        _ = app.UseEventStoreDomainService();

        EventStoreDomainServiceEndpointInventory.Validate(GetRouteEndpoints(app), fallbackPolicy: null)
            .ShouldHaveSingleItem().ShouldContain("/unprotected");
    }

    /// <summary>
    /// Endpoints without a named policy fail inventory validation regardless of the fallback policy.
    /// </summary>
    [Fact]
    public async Task EndpointInventory_NeverClassifiesEndpointsUsingFallback()
    {
        WebApplicationBuilder builder = CreateBuilder();
        _ = builder.AddEventStoreDomainService();
        await using WebApplication app = builder.Build();
        _ = app.MapGet("/unprotected", () => "x");
        _ = app.UseEventStoreDomainService();
        Microsoft.AspNetCore.Authorization.AuthorizationPolicy admitsAnonymous = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
            .RequireAssertion(static _ => true)
            .Build();
        Microsoft.AspNetCore.Authorization.AuthorizationPolicy deniesAnonymous = ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationExtensions
            .CreateAnyWorkloadPolicy(ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationDefaults.WorkloadScheme);

        EventStoreDomainServiceEndpointInventory.DeniesAnonymous(admitsAnonymous).ShouldBeFalse();
        EventStoreDomainServiceEndpointInventory.DeniesAnonymous(null).ShouldBeFalse();
        EventStoreDomainServiceEndpointInventory.DeniesAnonymous(deniesAnonymous).ShouldBeTrue();
        EventStoreDomainServiceEndpointInventory.Validate(GetRouteEndpoints(app), admitsAnonymous)
            .ShouldHaveSingleItem().ShouldContain("/unprotected");
        EventStoreDomainServiceEndpointInventory.Validate(GetRouteEndpoints(app), deniesAnonymous)
            .ShouldHaveSingleItem().ShouldContain("/unprotected");
    }

    /// <summary>
    /// Story 5.5 (P-3): a host that maps subscription discovery, a pub/sub subscription, or the Dapr actor routes
    /// itself must attach the sidecar-channel policy; falling through to the any-workload fallback would deny every
    /// sidecar delivery silently, so the inventory reports it.
    /// </summary>
    /// <param name="premapped">What the host maps before the SDK.</param>
    /// <param name="expectedRoute">A route the violation names, or <see langword="null"/> when compliant.</param>
    [Theory]
    [InlineData("subscribe", "/dapr/subscribe")]
    [InlineData("subscription", "/widget/premapped-events")]
    [InlineData("actors", "/actors/")]
    [InlineData("secured", null)]
    public async Task EndpointInventory_RequiresTheSidecarChannelPolicyOnSidecarRoutes(string premapped, string? expectedRoute)
    {
        ArgumentNullException.ThrowIfNull(premapped);
        WebApplicationBuilder builder = CreateBuilder();
        _ = builder.AddEventStoreDomainService();
        builder.Services.AddActors(configure: null);
        await using WebApplication app = builder.Build();
        switch (premapped)
        {
            case "subscribe":
                _ = app.MapSubscribeHandler();
                break;
            case "subscription":
                _ = app.MapPost("/widget/premapped-events", () => Results.Ok()).WithTopic("pubsub", "widget.events");
                break;
            case "actors":
                _ = app.MapActorsHandlers();
                break;
            default:
                _ = app.MapSubscribeHandler().RequireEventStoreSidecarChannel();
                _ = app.MapPost("/widget/premapped-events", () => Results.Ok())
                    .WithTopic("pubsub", "widget.events")
                    .RequireEventStoreSidecarChannel();
                _ = app.MapActorsHandlers().RequireEventStoreSidecarChannel();
                break;
        }

        _ = app.UseEventStoreDomainService();

        IReadOnlyList<string> violations = EventStoreDomainServiceEndpointInventory.Validate(
            GetRouteEndpoints(app),
            ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationExtensions.CreateAnyWorkloadPolicy(
                ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationDefaults.WorkloadScheme));
        if (expectedRoute is null)
        {
            violations.ShouldBeEmpty();
            return;
        }

        violations.ShouldNotBeEmpty();
        violations.ShouldAllBe(static violation => violation.Contains(EventStoreDomainServicePolicies.SidecarChannel, StringComparison.Ordinal)
            || violation.Contains("anonymous", StringComparison.Ordinal));
        violations.ShouldContain(violation => violation.Contains(expectedRoute, StringComparison.Ordinal));
    }

    private static WebApplicationBuilder CreateBuilder()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        return builder;
    }

    private static RouteEndpoint[] GetRouteEndpoints(IEndpointRouteBuilder endpoints)
        => endpoints.DataSources
            .SelectMany(static ds => ds.Endpoints)
            .OfType<RouteEndpoint>()
            .ToArray();
}
