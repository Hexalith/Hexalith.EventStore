using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Models.Commands;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Commands;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Middleware;
using Hexalith.EventStore.Tests.Shared;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Authorization;

public class AdminTenantAuthorizationFilterTests {
    [Fact]
    public async Task OnActionExecutionAsync_MatchingRouteTenant_CallsNext() {
        AdminTenantAuthorizationFilter filter = CreateFilter();
        ActionExecutingContext context = CreateContext(
            CreatePrincipal(new Claim(AdminTenantAuthorizationFilter.TenantClaimType, "tenant-a")),
            routeTenantId: "tenant-a");

        bool called = await InvokeAsync(filter, context);

        called.ShouldBeTrue();
        context.Result.ShouldBeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnActionExecutionAsync_MixedCaseTenant_ForwardsCanonicalTenant(bool useRoute) {
        AdminTenantAuthorizationFilter filter = CreateFilter();
        ActionExecutingContext context = CreateContext(
            CreatePrincipal(new Claim(AdminTenantAuthorizationFilter.TenantClaimType, "TENANT-A")),
            routeTenantId: useRoute ? "Tenant-A" : null,
            queryTenantId: useRoute ? null : "Tenant-A");

        bool called = await InvokeAsync(filter, context);

        called.ShouldBeTrue();
        context.ActionArguments["tenantId"].ShouldBe("tenant-a");
        context.Result.ShouldBeNull();
    }

    [Theory]
    [InlineData(true, "X-Hexalith-Tenant", "tenant-a")]
    [InlineData(true, "X-Hexalith-Tenant", "tenant-b")]
    [InlineData(true, "X-Hexalith-Scope", "platform:tenants")]
    [InlineData(true, "X-Hexalith-Scope", "")]
    [InlineData(false, "X-Hexalith-Tenant", "tenant-a")]
    [InlineData(false, "X-Hexalith-Tenant", "tenant-b")]
    [InlineData(false, "X-Hexalith-Scope", "platform:tenants")]
    [InlineData(false, "X-Hexalith-Scope", "")]
    public async Task OnActionExecutionAsync_AdditionalScopeHeader_ReturnsForbiddenBeforeAction(
        bool useRoute, string headerName, string headerValue) {
        AdminTenantAuthorizationFilter filter = CreateFilter();
        ActionExecutingContext context = CreateContext(
            CreatePrincipal(new Claim(AdminTenantAuthorizationFilter.TenantClaimType, "tenant-a")),
            routeTenantId: useRoute ? "tenant-a" : null,
            queryTenantId: useRoute ? null : "tenant-a");
        context.HttpContext.Request.Headers[headerName] = headerValue;

        bool called = await InvokeAsync(filter, context);

        called.ShouldBeFalse();
        ObjectResult result = context.Result.ShouldBeOfType<ObjectResult>();
        result.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        result.Value.ShouldBeOfType<ProblemDetails>().Extensions["correlationId"].ShouldBe("corr-1");
    }

    [Fact]
    public async Task OnActionExecutionAsync_BlockedRouteTenant_ReturnsForbidden() {
        AdminTenantAuthorizationFilter filter = CreateFilter();
        ActionExecutingContext context = CreateContext(
            CreatePrincipal(new Claim(AdminTenantAuthorizationFilter.TenantClaimType, "tenant-a")),
            routeTenantId: "tenant-b");

        bool called = await InvokeAsync(filter, context);

        called.ShouldBeFalse();
        ObjectResult result = context.Result.ShouldBeOfType<ObjectResult>();
        result.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        ProblemDetails problem = result.Value.ShouldBeOfType<ProblemDetails>();
        problem.Extensions["correlationId"].ShouldBe("corr-1");
    }

    [Fact]
    public async Task OnActionExecutionAsync_BlockedQueryTenant_ReturnsForbidden() {
        AdminTenantAuthorizationFilter filter = CreateFilter();
        ActionExecutingContext context = CreateContext(
            CreatePrincipal(new Claim(AdminTenantAuthorizationFilter.TenantClaimType, "tenant-a")),
            queryTenantId: "tenant-b");

        bool called = await InvokeAsync(filter, context);

        called.ShouldBeFalse();
        ObjectResult result = context.Result.ShouldBeOfType<ObjectResult>();
        result.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task OnActionExecutionAsync_UnfilteredTenantArgument_RequiresExplicitTenant() {
        AdminTenantAuthorizationFilter filter = CreateFilter();
        ActionExecutingContext context = CreateContext(
            CreatePrincipal(
                new Claim(AdminTenantAuthorizationFilter.TenantClaimType, "tenant-a"),
                new Claim(AdminTenantAuthorizationFilter.TenantClaimType, "tenant-b")),
            includeTenantArgument: true);

        bool called = await InvokeAsync(filter, context);

        called.ShouldBeFalse();
        context.Result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task OnActionExecutionAsync_UnfilteredTenantArgumentWithoutTenantClaim_ReturnsForbidden() {
        AdminTenantAuthorizationFilter filter = CreateFilter();
        ActionExecutingContext context = CreateContext(
            CreatePrincipal(new Claim("sub", "readonly-user")),
            includeTenantArgument: true);

        bool called = await InvokeAsync(filter, context);

        called.ShouldBeFalse();
        ObjectResult result = context.Result.ShouldBeOfType<ObjectResult>();
        result.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task OnActionExecutionAsync_GlobalAdmin_StillRequiresExplicitTenant() {
        AdminTenantAuthorizationFilter filter = CreateFilter();
        ActionExecutingContext context = CreateContext(
            CreatePrincipal(new Claim("global_admin", "true")),
            includeTenantArgument: true);

        bool called = await InvokeAsync(filter, context);

        called.ShouldBeFalse();
        context.Result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task OnActionExecutionAsync_NoTenantInRequestOrAction_CallsNext() {
        AdminTenantAuthorizationFilter filter = CreateFilter();
        ActionExecutingContext context = CreateContext(
            CreatePrincipal(new Claim("sub", "readonly-user")));

        bool called = await InvokeAsync(filter, context);

        called.ShouldBeTrue();
        context.Result.ShouldBeNull();
    }

    [Theory]
    [InlineData("tenant-only", "tenant-a", null)]
    [InlineData("read-only", "private-tenant", null)]
    [InlineData("read-only", "TENANT-A", "tenant-a")]
    [InlineData("global", "PRIVATE-TENANT", "private-tenant")]
    [InlineData("global", null, null)]
    public async Task CommandActivityRequiresAnAuthorizedExplicitTenantBeforeReader(
        string scenario, string? tenant, string? expectedTenant) {
        string payload = scenario switch {
            "global" => """{"sub":"reader","global_admin":true}""",
            "read-only" => """{"sub":"reader","tenant_id":"TENANT-A","permissions":"admin:read"}""",
            _ => """{"sub":"reader","tenant_id":"tenant-a"}""",
        };
        var credential = await HumanClaimsFixtures.ValidateShapeAsync(payload);
        var context = CreateCommandActivityContext(credential.Principal.ShouldNotBeNull(), tenant);
        context.HttpContext.Request.Path = "/private-tenant/private-activity";
        ICommandActivityReader reader = Substitute.For<ICommandActivityReader>();
        _ = reader.GetRecentCommandsAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
                Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<CommandSummary>([], 0, null));
        var controller = new AdminCommandsQueryController(reader);

        await CreateFilter().OnActionExecutionAsync(context, async () => {
            var result = await controller.GetRecentCommands((string?)context.ActionArguments["tenantId"], null, null);
            return new ActionExecutedContext(context, [], controller) { Result = result };
        });

        if (expectedTenant is not null) {
            _ = await reader.Received(1).GetRecentCommandsAsync(expectedTenant, null, null, 1000, Arg.Any<CancellationToken>());
        }
        else {
            reader.ReceivedCalls().ShouldBeEmpty();
            var denial = context.Result.ShouldBeOfType<ObjectResult>();
            denial.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
            ProblemDetails problem = denial.Value.ShouldBeOfType<ProblemDetails>();
            problem.Instance.ShouldBeNull();
            problem.Extensions["correlationId"].ShouldBe("corr-1");
            JsonSerializer.Serialize(problem).ShouldNotContain("private-tenant");
        }
    }

    [Theory]
    [InlineData("admin:read", true)]
    [InlineData("other:read", false)]
    [InlineData(null, false)]
    public async Task OnActionExecutionAsync_CatalogedCommandList_RequiresReadPermission(string? permission, bool allowed) {
        ActionExecutingContext context = await CreatePlatformContextAsync(permission is null ? [] : [new Claim("eventstore:permission", permission)]);

        bool called = await InvokeAsync(CreateFilter(), context);

        called.ShouldBe(allowed);
        if (allowed) {
            context.HttpContext.Items[AdminPlatformScopeCatalog.ValidatedContextKey].ShouldBe(AdminPlatformScopeCatalog.Namespace);
            context.ActionArguments["tenantId"].ShouldBeNull();
        }
        else {
            context.Result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        }
    }

    [Theory]
    [InlineData("route")]
    [InlineData("query")]
    [InlineData("header")]
    [InlineData("argument")]
    public async Task OnActionExecutionAsync_PlatformWithTenant_ReturnsForbiddenBeforeAction(string source) {
        ActionExecutingContext context = await CreatePlatformContextAsync(new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission));
        switch (source) {
            case "route": context.RouteData.Values["tenantId"] = "tenant-a"; break;
            case "query": context.HttpContext.Request.QueryString = QueryString.Create("tenantId", "tenant-a"); break;
            case "header": context.HttpContext.Request.Headers["X-Hexalith-Tenant"] = "tenant-a"; break;
            case "argument": context.ActionArguments["tenantId"] = "tenant-a"; break;
        }

        bool called = await InvokeAsync(CreateFilter(), context);

        called.ShouldBeFalse();
        context.Result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        context.HttpContext.Items.ContainsKey(AdminPlatformScopeCatalog.ValidatedContextKey).ShouldBeFalse();
    }

    [Theory]
    [InlineData("platform:tenants")]
    [InlineData("platform:Eventstore-admin")]
    [InlineData("")]
    public async Task OnActionExecutionAsync_WrongPlatformScope_ReturnsForbidden(string scope) {
        ActionExecutingContext context = await CreatePlatformContextAsync(new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission));
        context.HttpContext.Request.Headers["X-Hexalith-Scope"] = scope;

        bool called = await InvokeAsync(CreateFilter(), context);

        called.ShouldBeFalse();
        context.Result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Theory]
    [InlineData("scope", false)]
    [InlineData("permission", true)]
    [InlineData("grant", false)]
    public async Task OnActionExecutionAsync_PlatformReadRejectsDuplicateScopeAndDirectGrantButDeduplicatesPermission(string duplicate, bool allowed) {
        Claim[] claims = duplicate switch {
            "permission" => [new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission), new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission)],
            "grant" => [new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission), new Claim("eventstore:tenant", "Acme"), new Claim("eventstore:tenant", "acme")],
            _ => [new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission)],
        };
        ActionExecutingContext context = await CreatePlatformContextAsync(claims);
        if (duplicate == "scope") {
            context.HttpContext.Request.Headers["X-Hexalith-Scope"] = new Microsoft.Extensions.Primitives.StringValues(
                [AdminPlatformScopeCatalog.Namespace, AdminPlatformScopeCatalog.Namespace]);
        }

        bool called = await InvokeAsync(CreateFilter(), context);

        called.ShouldBe(allowed);
        if (!allowed) {
            context.Result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        }
    }

    [Fact]
    public async Task OnActionExecutionAsync_PlatformScopeOnUncatalogedAction_ReturnsForbidden() {
        ActionExecutingContext context = await CreatePlatformContextAsync(new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission));
        context.ActionDescriptor = new ControllerActionDescriptor {
            ControllerTypeInfo = typeof(AdminTraceQueryController).GetTypeInfo(),
            MethodInfo = typeof(AdminTraceQueryController).GetMethod(nameof(AdminTraceQueryController.GetCorrelationTraceMap))!,
        };

        bool called = await InvokeAsync(CreateFilter(), context);

        called.ShouldBeFalse();
        context.Result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task OnActionExecutionAsync_UnauthenticatedPlatformRequest_ReturnsForbidden() {
        ActionExecutingContext context = await CreatePlatformContextAsync();
        context.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission)]));

        bool called = await InvokeAsync(CreateFilter(), context);

        called.ShouldBeFalse();
        context.Result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task MaintenanceWithoutTenantArgument_RequiresExactSeparateAdmission() {
        ActionExecutingContext context = CreateMaintenanceContext();
        (await InvokeAsync(CreateFilter(), context)).ShouldBeTrue();
        context.Result.ShouldBeNull();
        context.HttpContext.Items[ProjectionDeliveryMaintenanceScopeCatalog.ValidatedContextKey]
            .ShouldBe(ProjectionDeliveryMaintenanceScopeCatalog.Namespace);
        context.HttpContext.Items.ContainsKey(AdminPlatformScopeCatalog.ValidatedContextKey).ShouldBeFalse();
        AdminPlatformScopeCatalog.ForAction(typeof(AdminProjectionRebuildController).FullName!,
            nameof(AdminProjectionRebuildController.ReconcileGlobalAdministratorsDeliveryFromEventStoreAsync)).ShouldBeNull();
        ProjectionDeliveryMaintenanceScopeCatalog.ForAction(typeof(AdminProjectionRebuildController).FullName!,
            nameof(AdminProjectionRebuildController.ReconcileDeliveryFromEventStoreAsync)).ShouldBeNull();
    }

    [Theory]
    [InlineData("missing-scope")]
    [InlineData("duplicate-scope")]
    [InlineData("wrong-scope")]
    [InlineData("read-scope")]
    [InlineData("missing-permission")]
    [InlineData("duplicate-permission")]
    [InlineData("read-permission")]
    [InlineData("foreign-permission")]
    [InlineData("route")]
    [InlineData("query")]
    [InlineData("header")]
    [InlineData("argument")]
    [InlineData("reserved-grant")]
    [InlineData("duplicate-grant")]
    [InlineData("unauthenticated")]
    public async Task MaintenanceInvalidAdmission_DeniesBeforeAction(string invalid) {
        ActionExecutingContext context = CreateMaintenanceContext();
        switch (invalid) {
            case "missing-scope": context.HttpContext.Request.Headers.Remove("X-Hexalith-Scope"); break;
            case "duplicate-scope": context.HttpContext.Request.Headers["X-Hexalith-Scope"] = new Microsoft.Extensions.Primitives.StringValues(
                [ProjectionDeliveryMaintenanceScopeCatalog.Namespace, ProjectionDeliveryMaintenanceScopeCatalog.Namespace]); break;
            case "wrong-scope": context.HttpContext.Request.Headers["X-Hexalith-Scope"] = "platform:global-administrators"; break;
            case "read-scope": context.HttpContext.Request.Headers["X-Hexalith-Scope"] = AdminPlatformScopeCatalog.Namespace; break;
            case "route": context.RouteData.Values["tenantId"] = "tenant-a"; break;
            case "query": context.HttpContext.Request.QueryString = QueryString.Create("tenantId", "tenant-a"); break;
            case "header": context.HttpContext.Request.Headers["X-Hexalith-Tenant"] = "tenant-a"; break;
            case "argument": context.ActionArguments["tenantId"] = null; break;
            default:
                Claim[] claims = invalid switch {
                    "missing-permission" => [],
                    "read-permission" => [new Claim("eventstore:permission", AdminPlatformScopeCatalog.ReadPermission)],
                    "foreign-permission" => [new Claim("eventstore:permission", ProjectionDeliveryMaintenanceScopeCatalog.Permission + ":other")],
                    "duplicate-permission" => [new Claim("eventstore:permission", ProjectionDeliveryMaintenanceScopeCatalog.Permission),
                        new Claim("eventstore:permission", ProjectionDeliveryMaintenanceScopeCatalog.Permission)],
                    "reserved-grant" => [new Claim("eventstore:permission", ProjectionDeliveryMaintenanceScopeCatalog.Permission), new Claim("eventstore:tenant", "system")],
                    "duplicate-grant" => [new Claim("eventstore:permission", ProjectionDeliveryMaintenanceScopeCatalog.Permission),
                        new Claim("eventstore:tenant", "Acme"), new Claim("eventstore:tenant", "acme")],
                    _ => [new Claim("eventstore:permission", ProjectionDeliveryMaintenanceScopeCatalog.Permission)],
                };
                context.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(claims,
                    invalid == "unauthenticated" ? null : "Test"));
                break;
        }
        (await InvokeAsync(CreateFilter(), context)).ShouldBeFalse();
        context.Result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        context.HttpContext.Items.ContainsKey(ProjectionDeliveryMaintenanceScopeCatalog.ValidatedContextKey).ShouldBeFalse();
    }

    private static ActionExecutingContext CreateMaintenanceContext() {
        ActionExecutingContext context = CreateContext(CreatePrincipal(
            new Claim("eventstore:permission", ProjectionDeliveryMaintenanceScopeCatalog.Permission),
            new Claim("eventstore:tenant", "tenant-a")));
        context.ActionDescriptor = new ControllerActionDescriptor {
            ControllerTypeInfo = typeof(AdminProjectionRebuildController).GetTypeInfo(),
            MethodInfo = typeof(AdminProjectionRebuildController).GetMethod(
                nameof(AdminProjectionRebuildController.ReconcileGlobalAdministratorsDeliveryFromEventStoreAsync))!,
        };
        context.HttpContext.Request.Headers["X-Hexalith-Scope"] = ProjectionDeliveryMaintenanceScopeCatalog.Namespace;
        return context;
    }

    private static async Task<ActionExecutingContext> CreatePlatformContextAsync(params Claim[] claims) {
        var input = claims.GroupBy(c => c.Type, StringComparer.Ordinal).ToDictionary(
            group => group.Key, group => (object)group.Select(c => c.Value).ToArray(), StringComparer.Ordinal);
        input["sub"] = "operator";
        var credential = await HumanClaimsFixtures.ValidateShapeAsync(JsonSerializer.Serialize(input));
        ActionExecutingContext context = CreateCommandActivityContext(credential.Principal.ShouldNotBeNull());
        context.HttpContext.Request.Headers["X-Hexalith-Scope"] = AdminPlatformScopeCatalog.Namespace;
        return context;
    }

    [Fact]
    public async Task OnResourceExecutionAsync_StorageMutation_EnablesRequestBuffering()
    {
        AdminTenantAuthorizationFilter filter = CreateFilter();
        var httpContext = new DefaultHttpContext();
        byte[] payload = Encoding.UTF8.GetBytes("""{"tenantId":"tenant-a","domain":"orders","aggregateId":"order-1"}""");
        httpContext.Request.Body = new NonSeekableReadStream(payload);
        httpContext.Request.Body.CanSeek.ShouldBeFalse();

        var descriptor = new ControllerActionDescriptor
        {
            ControllerTypeInfo = typeof(AdminStorageCommandController).GetTypeInfo(),
            MethodInfo = typeof(AdminStorageCommandController).GetMethod(nameof(AdminStorageCommandController.CreateSnapshot))!,
        };
        var resourceContext = new ResourceExecutingContext(
            new ActionContext(httpContext, new RouteData(), descriptor),
            [],
            []);

        bool nextCalled = false;
        await filter.OnResourceExecutionAsync(resourceContext, () =>
        {
            nextCalled = true;
            httpContext.Request.Body.CanSeek.ShouldBeTrue();
            return Task.FromResult(new ResourceExecutedContext(resourceContext, []));
        });

        nextCalled.ShouldBeTrue();
    }

    [Fact]
    public async Task OnActionExecutionAsync_StorageMutation_UnbufferedNonSeekableBody_ReturnsForbidden()
    {
        AdminTenantAuthorizationFilter filter = CreateFilter();
        var validated = await HumanClaimsFixtures.ValidateShapeAsync(
            """{"sub":"operator","eventstore:tenant":"tenant-a","permissions":"command:replay"}""");
        var httpContext = new DefaultHttpContext
        {
            User = validated.Principal.ShouldNotBeNull(),
        };
        httpContext.Items[CorrelationIdMiddleware.HttpContextKey] = "corr-1";
        httpContext.Request.Body = new NonSeekableReadStream(
            Encoding.UTF8.GetBytes("""{"tenantId":"tenant-a","domain":"orders","aggregateId":"order-1"}"""));

        var descriptor = new ControllerActionDescriptor
        {
            ControllerTypeInfo = typeof(AdminStorageCommandController).GetTypeInfo(),
            MethodInfo = typeof(AdminStorageCommandController).GetMethod(nameof(AdminStorageCommandController.CreateSnapshot))!,
        };
        var context = new ActionExecutingContext(
            new ActionContext(httpContext, new RouteData(), descriptor),
            [],
            new Dictionary<string, object?>
            {
                ["request"] = new ManualSnapshotRequest("tenant-a", "orders", "order-1"),
            },
            controller: new object());

        bool called = await InvokeAsync(filter, context);

        called.ShouldBeFalse();
        ObjectResult denied = context.Result.ShouldBeOfType<ObjectResult>();
        denied.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        denied.Value.ShouldBeOfType<ProblemDetails>().Extensions["correlationId"].ShouldBe("corr-1");
    }

    private static ActionExecutingContext CreateCommandActivityContext(ClaimsPrincipal principal, string? tenant = null) {
        ActionExecutingContext context = CreateContext(principal, queryTenantId: tenant, includeTenantArgument: true);
        context.ActionDescriptor = new ControllerActionDescriptor {
            ControllerTypeInfo = typeof(AdminCommandsQueryController).GetTypeInfo(),
            MethodInfo = typeof(AdminCommandsQueryController).GetMethod(nameof(AdminCommandsQueryController.GetRecentCommands))!,
        };
        return context;
    }

    private static AdminTenantAuthorizationFilter CreateFilter()
        => new(NullLogger<AdminTenantAuthorizationFilter>.Instance);

    private static ClaimsPrincipal CreatePrincipal(params Claim[] claims)
        => new(new ClaimsIdentity(claims, "Test"));

    private static ActionExecutingContext CreateContext(
        ClaimsPrincipal user,
        string? routeTenantId = null,
        string? queryTenantId = null,
        bool includeTenantArgument = false) {
        var httpContext = new DefaultHttpContext {
            User = user,
        };
        httpContext.Items[CorrelationIdMiddleware.HttpContextKey] = "corr-1";

        if (!string.IsNullOrWhiteSpace(queryTenantId)) {
            httpContext.Request.QueryString = QueryString.Create("tenantId", queryTenantId);
        }

        var actionContext = new ActionContext(
            httpContext,
            new RouteData(),
            new ActionDescriptor());

        if (!string.IsNullOrWhiteSpace(routeTenantId)) {
            actionContext.RouteData.Values["tenantId"] = routeTenantId;
        }

        var actionArguments = new Dictionary<string, object?>();
        if (includeTenantArgument || routeTenantId is not null || queryTenantId is not null) {
            actionArguments["tenantId"] = routeTenantId ?? queryTenantId;
        }

        return new ActionExecutingContext(
            actionContext,
            [],
            actionArguments,
            controller: new object());
    }

    private static async Task<bool> InvokeAsync(AdminTenantAuthorizationFilter filter, ActionExecutingContext context) {
        bool called = false;
        ActionExecutionDelegate next = () => {
            called = true;
            var actionContext = new ActionContext(
                context.HttpContext,
                context.RouteData,
                context.ActionDescriptor,
                context.ModelState);
            return Task.FromResult(new ActionExecutedContext(actionContext, [], context.Controller));
        };

        await filter.OnActionExecutionAsync(context, next).ConfigureAwait(false);
        return called;
    }
}
