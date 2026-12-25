using System.Security.Claims;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Rest;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Sample.Counter.Commands;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Routing;

/// <summary>Verifies generated scope admission happens before catalog state access.</summary>
public sealed class GeneratedCatalogScopePreflightTests
{
    /// <summary>Rejects locally invalid scope and grant combinations without acquiring authority or running the action.</summary>
    /// <param name="source">The generated action's effective scope source.</param>
    /// <param name="scenario">The invalid request or grant mutation.</param>
    /// <param name="expected">The bounded denial status.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData(RestTenantSource.Route, "missing", 400)]
    [InlineData(RestTenantSource.Route, "malformed", 400)]
    [InlineData(RestTenantSource.Route, "reserved", 400)]
    [InlineData(RestTenantSource.Route, "duplicate-route", 400)]
    [InlineData(RestTenantSource.Route, "tenant-header", 400)]
    [InlineData(RestTenantSource.Route, "platform-header", 400)]
    [InlineData(RestTenantSource.Route, "malformed-grant", 403)]
    [InlineData(RestTenantSource.Route, "reserved-grant", 403)]
    [InlineData(RestTenantSource.Route, "duplicate-grant", 403)]
    [InlineData(RestTenantSource.Route, "unauthorized", 403)]
    [InlineData(RestTenantSource.Route, "anonymous", 403)]
    [InlineData(RestTenantSource.Claims, "missing", 400)]
    [InlineData(RestTenantSource.Claims, "malformed", 400)]
    [InlineData(RestTenantSource.Claims, "reserved", 400)]
    [InlineData(RestTenantSource.Claims, "duplicate-header", 400)]
    [InlineData(RestTenantSource.Claims, "platform-header", 400)]
    [InlineData(RestTenantSource.Claims, "malformed-grant", 403)]
    [InlineData(RestTenantSource.Claims, "reserved-grant", 403)]
    [InlineData(RestTenantSource.Claims, "duplicate-grant", 403)]
    [InlineData(RestTenantSource.Claims, "unauthorized", 403)]
    [InlineData(RestTenantSource.Claims, "anonymous", 403)]
    [InlineData(RestTenantSource.Platform, "missing", 400)]
    [InlineData(RestTenantSource.Platform, "malformed", 400)]
    [InlineData(RestTenantSource.Platform, "duplicate-header", 400)]
    [InlineData(RestTenantSource.Platform, "tenant-header", 400)]
    [InlineData(RestTenantSource.Platform, "malformed-grant", 403)]
    [InlineData(RestTenantSource.Platform, "reserved-grant", 403)]
    [InlineData(RestTenantSource.Platform, "duplicate-grant", 403)]
    [InlineData(RestTenantSource.Platform, "anonymous", 403)]
    [InlineData(RestTenantSource.System, "reserved", 400)]
    public async Task InvalidScopeOrGrantsNeverAcquireCatalogAuthority(RestTenantSource source, string scenario, int expected)
    {
        IRouteCatalogAuthority authority = Substitute.For<IRouteCatalogAuthority>();
        authority.AcquireAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<RouteCatalogDispatchLease>(new RouteCatalogUnavailableException("Unavailable")));
        ActionExecutingContext context = CreateContext(source, scenario);
        bool actionCalled = false;

        await new GeneratedRouteCatalogFilter(authority).OnActionExecutionAsync(context, () =>
        {
            actionCalled = true;
            return Task.FromResult(new ActionExecutedContext(context, [], context.Controller));
        });

        authority.ReceivedCalls().ShouldBeEmpty();
        actionCalled.ShouldBeFalse();
        ObjectResult result = context.Result.ShouldBeOfType<ObjectResult>();
        result.StatusCode.ShouldBe(expected);
        result.Value.ShouldBeOfType<ProblemDetails>().Status.ShouldBe(expected);
        result.ContentTypes.ShouldContain("application/problem+json");
    }

    /// <summary>Retains catalog authorization for valid explicit scopes.</summary>
    /// <param name="source">The generated action's effective scope source.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData(RestTenantSource.Route)]
    [InlineData(RestTenantSource.Claims)]
    [InlineData(RestTenantSource.Platform)]
    public async Task CanonicalExplicitScopeStillUsesCatalogAuthority(RestTenantSource source)
    {
        IRouteCatalogAuthority authority = Substitute.For<IRouteCatalogAuthority>();
        // Admission must reach the existing authority even when it is unavailable; a local
        // scope check never substitutes for catalog declaration or operation authorization.
        authority.AcquireAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<RouteCatalogDispatchLease>(new RouteCatalogUnavailableException("Unavailable")));
        ActionExecutingContext context = CreateContext(source, "valid");

        await new GeneratedRouteCatalogFilter(authority).OnActionExecutionAsync(context,
            () => throw new InvalidOperationException("Unavailable authority must refuse before action execution."));

        await authority.Received(1).AcquireAsync(Arg.Any<CancellationToken>());
        context.Result.ShouldBeOfType<StatusCodeResult>().StatusCode.ShouldBe(503);
    }

    /// <summary>Checks the managed target before a generated Tenants action acquires a catalog lease.</summary>
    [Theory]
    [InlineData("system", "system", "tenant-id-reserved")]
    [InlineData("SyStEm", "SyStEm", "tenant-id-reserved")]
    [InlineData("system-1", "system", "tenant-id-reserved")]
    [InlineData("system", "systemic", "tenant-id-reserved")]
    [InlineData("system-1", "System-1", "invalid-request")]
    [InlineData(" system", " system", "invalid-request")]
    [InlineData("system-1", "system-1", null)]
    [InlineData("systemic", "systemic", null)]
    public async Task ProvisioningValidatesManagedTarget(string id, string bodyId, string? code)
    {
        var authority = Substitute.For<IRouteCatalogAuthority>();
        authority.AcquireAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<RouteCatalogDispatchLease>(new RouteCatalogUnavailableException("Unavailable")));
        var context = CreateContext(RestTenantSource.Platform, "valid");
        context.ActionDescriptor.EndpointMetadata = [new RouteCatalogEndpointAttribute(
            typeof(Hexalith.Tenants.Contracts.Commands.CreateTenant), "command") { TenantSource = RestTenantSource.Platform }];
        context.RouteData.Values["tenantId"] = id;
        context.ActionArguments["body"] = new Hexalith.Tenants.Contracts.Commands.CreateTenant(bodyId, "Example", null);

        var filter = new GeneratedRouteCatalogFilter(authority);
        using var input = new MemoryStream(Encoding.Unicode.GetBytes(JsonSerializer.Serialize(new { tenantId = bodyId })));
        context.HttpContext.Request.ContentType = "application/json; charset=utf-16";
        context.HttpContext.Request.Body = input;
        var resource = new ResourceExecutingContext(context, [], []);
        await filter.OnResourceExecutionAsync(resource, () =>
        {
            input.Position.ShouldBe(0);
            return Task.FromResult(new ResourceExecutedContext(context, []));
        });
        resource.Result.ShouldBeNull();
        await filter.OnActionExecutionAsync(context,
            () => throw new InvalidOperationException("The generated action must not run."));
        if (code is not null)
        {
            var refusal = context.Result.ShouldBeAssignableTo<ObjectResult>();
            refusal.StatusCode.ShouldBe(400);
            refusal.Value.ShouldBeOfType<ValidationProblemDetails>().Extensions["code"].ShouldBe(code);
            authority.ReceivedCalls().ShouldBeEmpty();
        }
        else
        {
            context.Result.ShouldBeOfType<StatusCodeResult>().StatusCode.ShouldBe(503);
            await authority.Received(1).AcquireAsync(Arg.Any<CancellationToken>());
        }
    }

    /// <summary>MVC must not collapse duplicate tenant fields before provisioning validation.</summary>
    [Theory]
    [InlineData("systemic", """{"tenantId":"system","TenantId":"systemic"}""", "invalid-request", false)]
    [InlineData("systemic", """{"tenantId":"system","tenant\u0049d":"systemic"}""", "invalid-request", false)]
    [InlineData("systemic", """{"\ud800":"ignored","tenantId":"systemic"}""", "invalid-request", false)]
    [InlineData("systemic", """{"tenantId":"system","TenantId":"systemic"}""", "invalid-request", true)]
    [InlineData("system", """{}""", "tenant-id-reserved", false)]
    [InlineData("system", """{"tenantId":"system","TenantId":"system"}""", "tenant-id-reserved", false)]
    public async Task ProvisioningRejectsAmbiguousBodyBeforeBinding(string routeId, string json, string expectedCode, bool unicode = false)
    {
        ArgumentNullException.ThrowIfNull(json);
        var authority = Substitute.For<IRouteCatalogAuthority>();
        var context = CreateContext(RestTenantSource.Platform, "valid");
        context.ActionDescriptor.EndpointMetadata = [new RouteCatalogEndpointAttribute(
            typeof(Hexalith.Tenants.Contracts.Commands.CreateTenant), "command") { TenantSource = RestTenantSource.Platform }];
        context.RouteData.Values["tenantId"] = routeId;
        Encoding encoding = unicode ? Encoding.Unicode : Encoding.UTF8;
        context.HttpContext.Request.ContentType = "application/json; charset=" + encoding.WebName;
        using var input = new MemoryStream(encoding.GetBytes(json));
        context.HttpContext.Request.Body = input;
        var filter = new GeneratedRouteCatalogFilter(authority);
        var resource = new ResourceExecutingContext(context, [], []);
        await filter.OnResourceExecutionAsync(resource, () => Task.FromResult(new ResourceExecutedContext(context, [])));
        resource.Result.ShouldBeNull();
        await filter.OnActionExecutionAsync(context,
            () => throw new InvalidOperationException("The generated action must not run."));
        context.Result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBeOfType<ValidationProblemDetails>()
            .Extensions["code"].ShouldBe(expectedCode);
        authority.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Scope and grant checks precede body-shape inspection on generated provisioning routes.</summary>
    [Theory]
    [InlineData("reserved-grant", """{}""", 403)]
    [InlineData("reserved-grant", """{"tenantId":"acme","TenantId":"acme"}""", 403)]
    [InlineData("missing", """{}""", 400)]
    public async Task ProvisioningChecksScopeBeforeBodyShape(string scenario, string json, int expectedStatus)
    {
        var authority = Substitute.For<IRouteCatalogAuthority>();
        var context = CreateContext(RestTenantSource.Platform, scenario);
        context.ActionDescriptor.EndpointMetadata = [new RouteCatalogEndpointAttribute(
            typeof(Hexalith.Tenants.Contracts.Commands.CreateTenant), "command") { TenantSource = RestTenantSource.Platform }];
        context.RouteData.Values["tenantId"] = "acme";
        context.HttpContext.Request.ContentType = "application/json; charset=utf-8";
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(json));
        context.HttpContext.Request.Body = input;
        var filter = new GeneratedRouteCatalogFilter(authority);
        var resource = new ResourceExecutingContext(context, [], []);
        await filter.OnResourceExecutionAsync(resource, () => Task.FromResult(new ResourceExecutedContext(context, [])));
        resource.Result.ShouldBeNull();
        await filter.OnActionExecutionAsync(context,
            () => throw new InvalidOperationException("The generated action must not run."));
        ObjectResult result = context.Result.ShouldBeOfType<ObjectResult>();
        result.StatusCode.ShouldBe(expectedStatus);
        result.Value.ShouldBeOfType<ProblemDetails>().Status.ShouldBe(expectedStatus);
        authority.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Route catalog filter registration runs before ApiController ModelStateInvalidFilter.</summary>
    [Fact]
    public void RouteCatalogFilterRegistersBeforeModelStateInvalidFilter()
    {
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder().Build();
        services.AddEventStoreRouteCatalog(config);
        using ServiceProvider provider = services.BuildServiceProvider();
        MvcOptions mvc = provider.GetRequiredService<IOptions<MvcOptions>>().Value;
        ServiceFilterAttribute filter = mvc.Filters.OfType<ServiceFilterAttribute>()
            .Single(f => f.ServiceType == typeof(GeneratedRouteCatalogFilter));
        filter.Order.ShouldBeLessThan(-2000);
    }

    /// <summary>Incomplete CreateTenant payloads with a reserved tenant ID still return tenant-id-reserved when model binding fails.</summary>
    [Theory]
    [InlineData("system", """{"tenantId":"system"}""")]
    [InlineData("system-1", """{"tenantId":"system"}""")]
    public async Task ProvisioningRejectsReservedTargetEvenWithoutBoundBody(string routeId, string json)
    {
        var authority = Substitute.For<IRouteCatalogAuthority>();
        var context = CreateContext(RestTenantSource.Platform, "valid");
        context.ActionDescriptor.EndpointMetadata = [new RouteCatalogEndpointAttribute(
            typeof(Hexalith.Tenants.Contracts.Commands.CreateTenant), "command") { TenantSource = RestTenantSource.Platform }];
        context.RouteData.Values["tenantId"] = routeId;
        context.ModelState.AddModelError("Name", "The Name field is required.");
        context.HttpContext.Request.ContentType = "application/json; charset=utf-8";
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(json));
        context.HttpContext.Request.Body = input;
        var filter = new GeneratedRouteCatalogFilter(authority);
        var resource = new ResourceExecutingContext(context, [], []);
        await filter.OnResourceExecutionAsync(resource, () => Task.FromResult(new ResourceExecutedContext(context, [])));
        await filter.OnActionExecutionAsync(context,
            () => throw new InvalidOperationException("The generated action must not run."));
        context.Result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBeOfType<ValidationProblemDetails>()
            .Extensions["code"].ShouldBe("tenant-id-reserved");
        authority.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Invalid models keep the host's validation response even when the catalog is unavailable.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InvalidModelPreservesMvcResponseBeforeCatalogAcquisition(bool provisioning)
    {
        var authority = Substitute.For<IRouteCatalogAuthority>();
        authority.AcquireAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<RouteCatalogDispatchLease>(new RouteCatalogUnavailableException("Unavailable")));
        var context = CreateContext(provisioning ? RestTenantSource.Platform : RestTenantSource.Route, "valid");
        using var input = new MemoryStream("""{"tenantId":"system-1"}"""u8.ToArray());
        if (provisioning)
        {
            context.ActionDescriptor.EndpointMetadata = [new RouteCatalogEndpointAttribute(
                typeof(Hexalith.Tenants.Contracts.Commands.CreateTenant), "command") { TenantSource = RestTenantSource.Platform }];
            context.RouteData.Values["tenantId"] = "system-1";
            context.HttpContext.Request.ContentType = "application/json";
            context.HttpContext.Request.Body = input;
        }

        context.ModelState.AddModelError("Name", "The Name field is required.");
        var refusal = new BadRequestObjectResult(new ValidationProblemDetails(context.ModelState));
        context.Filters.Add(new ModelStateInvalidFilter(
            new ApiBehaviorOptions { InvalidModelStateResponseFactory = _ => refusal }, NullLogger.Instance));

        await new GeneratedRouteCatalogFilter(authority).OnActionExecutionAsync(context,
            () => throw new InvalidOperationException("The generated action must not run."));

        context.Result.ShouldBeSameAs(refusal);
        authority.ReceivedCalls().ShouldBeEmpty();
    }

    private static ActionExecutingContext CreateContext(RestTenantSource source, string scenario)
    {
        var http = new DefaultHttpContext();
        var routes = new RouteData();
        var claims = new List<Claim> { new("eventstore:tenant", "ACME"), new("eventstore:tenant", "other") };
        if (source == RestTenantSource.Route)
            routes.Values["tenantId"] = "AcMe";
        else if (source == RestTenantSource.Claims)
            http.Request.Headers["X-Hexalith-Tenant"] = "AcMe";
        else if (source == RestTenantSource.Platform)
        {
            http.Request.Headers["X-Hexalith-Scope"] = "platform:tenants";
            // This route value is a domain aggregate identifier, not a request scope.
            routes.Values["tenantId"] = "system";
        }

        switch (scenario)
        {
            case "missing":
                routes.Values.Clear();
                http.Request.Headers.Clear();
                break;
            case "malformed":
            case "reserved":
                string invalid = scenario == "reserved" ? "SYSTEM" : " acme";
                if (source == RestTenantSource.Route) routes.Values["tenantId"] = invalid;
                else http.Request.Headers[source == RestTenantSource.Platform ? "X-Hexalith-Scope" : "X-Hexalith-Tenant"] = invalid;
                break;
            case "duplicate-route": routes.Values["tenant"] = "acme"; break;
            case "duplicate-header":
                http.Request.Headers[source == RestTenantSource.Platform ? "X-Hexalith-Scope" : "X-Hexalith-Tenant"] = new[] { "acme", "acme" };
                break;
            case "tenant-header": http.Request.Headers["X-Hexalith-Tenant"] = "acme"; break;
            case "platform-header": http.Request.Headers["X-Hexalith-Scope"] = "platform:tenants"; break;
            case "malformed-grant": claims.Add(new("eventstore:tenant", " acme")); break;
            case "reserved-grant": claims.Add(new("eventstore:tenant", "SYSTEM")); break;
            case "duplicate-grant": claims.Add(new("eventstore:tenant", "acme")); break;
            case "unauthorized": claims = [new("eventstore:tenant", "other")]; break;
        }

        http.User = new ClaimsPrincipal(new ClaimsIdentity(claims, scenario == "anonymous" ? null : "test"));
        var action = new ActionDescriptor
        {
            EndpointMetadata = [new RouteCatalogEndpointAttribute(typeof(IncrementCounter), "command") { TenantSource = source }],
        };
        return new ActionExecutingContext(new ActionContext(http, routes, action), [], new Dictionary<string, object?>(), new object());
    }
}
