using System.Reflection;

using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Admin.Server.Controllers;
using Hexalith.EventStore.Tests.Shared;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hexalith.EventStore.Admin.Server.Tests.Authorization;

public class AdminTenantAuthorizationFilterTests
{
    private readonly AdminTenantAuthorizationFilter _sut = new(NullLogger<AdminTenantAuthorizationFilter>.Instance);

    [Theory]
    [InlineData("?tenantId=TENANT-A", null, true)]
    [InlineData(null, "TENANT-A", true)]
    [InlineData(null, null, false)]
    [InlineData("?tenantId=tenant-b", null, false)]
    [InlineData("?tenantId=tenant-a&tenantId=tenant-a", null, false)]
    [InlineData("?tenantId=tenant-a", "tenant-a", false)]
    [InlineData("?tenantId=system", null, false)]
    [InlineData("?tenantId=tenant-a&tenant=tenant-b", null, false)]
    public async Task RequiresOneExplicitCanonicalTenant(string? query, string? route, bool allowed)
    {
        var validated = await HumanClaimsFixtures.ValidateShapeAsync(
            """{"sub":"reader","eventstore:tenant":"tenant-a","permissions":"admin:read"}""");
        var http = new DefaultHttpContext { User = validated.Principal.ShouldNotBeNull() };
        http.Items["CorrelationId"] = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
        if (query is not null)
        {
            http.Request.QueryString = new QueryString(query);
        }

        var routeData = new RouteData();
        if (route is not null)
        {
            routeData.Values["tenantId"] = route;
        }

        var descriptor = new ControllerActionDescriptor
        {
            ControllerTypeInfo = typeof(AdminProjectionsController).GetTypeInfo(),
            MethodInfo = typeof(AdminProjectionsController).GetMethod(nameof(AdminProjectionsController.ListProjections))!,
            Parameters = [new ParameterDescriptor { Name = "tenantId" }],
        };
        var context = new ActionExecutingContext(
            new ActionContext(http, routeData, descriptor), [], new Dictionary<string, object?>(), new object());
        int work = 0;
        await _sut.OnActionExecutionAsync(context, () =>
        {
            work++;
            context.ActionArguments["tenantId"].ShouldBe("tenant-a");
            return Task.FromResult(new ActionExecutedContext(context, [], context.Controller));
        });

        work.ShouldBe(allowed ? 1 : 0);
        if (!allowed)
        {
            ObjectResult denied = context.Result.ShouldBeOfType<ObjectResult>();
            denied.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
            ProblemDetails problem = denied.Value.ShouldBeOfType<ProblemDetails>();
            problem.Instance.ShouldBeNull();
            problem.Extensions["correlationId"].ShouldBe("01ARZ3NDEKTSV4RRFFQ69G5FAV");
        }
    }
}
