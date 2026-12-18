using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.ServiceDefaults;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.Controllers;

/// <summary>Exposes the last readiness status to the single admitted workload.</summary>
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Authorize(Policy = EventStoreWorkloadAuthenticationDefaults.AdminReadyScheme + ":" + EventStoreWorkloadOperations.AdminReady)]
public sealed class AdminReadyController(
    OwnerReadinessObservation observation, ITenantValidator tenants, IRbacValidator rbac) : ControllerBase
{
    /// <summary>Returns status alone without probing or disclosing a dependency.</summary>
    [HttpGet("/internal/admin/v1/ready")]
    public IResult Ready()
    {
        Response.Headers.CacheControl = "no-store";
        if (Request.QueryString.HasValue || Request.Headers.ContainsKey("X-Hexalith-Tenant")
            || Request.Headers.ContainsKey("X-Hexalith-Scope") || AdminActivityRequest.CanHaveBody(Request))
        {
            return Results.StatusCode(400);
        }

        return Results.StatusCode(observation.IsReady && AdminActivityController.SupportsLocalRead(tenants, rbac) ? 200 : 503);
    }
}
