using Hexalith.EventStore.Contracts.Identity;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.ServiceDefaults.Routing;

/// <summary>Creates the same input-independent validation response at each HTTP provisioning boundary.</summary>
public static class TenantProvisioningProblem
{
    /// <summary>Returns a field error without echoing the submitted identifier or resource state.</summary>
    public static BadRequestObjectResult Create(string code)
        => new(new ValidationProblemDetails(new Dictionary<string, string[]>
        {
            [TenantProvisioningGuard.Field] = [TenantProvisioningGuard.Message],
        })
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Invalid tenant ID",
            Extensions = { ["code"] = code },
        })
        {
            ContentTypes = { "application/problem+json" },
        };
}
