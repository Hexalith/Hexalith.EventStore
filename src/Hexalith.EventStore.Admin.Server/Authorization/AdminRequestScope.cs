using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace Hexalith.EventStore.Admin.Server.Authorization;

/// <summary>Checks Admin tenant and platform admission against one validated human identity.</summary>
internal static class AdminRequestScope
{
    /// <summary>The header used to select a cataloged platform scope.</summary>
    internal const string ScopeHeader = "X-Hexalith-Scope";

    /// <summary>The tenant header is not a second source of an Admin MVC tenant.</summary>
    internal const string TenantHeader = "X-Hexalith-Tenant";

    /// <summary>Checks the explicit platform request and the permission declared for this action.</summary>
    internal static bool TryAuthorizePlatform(HttpContext context, ControllerActionDescriptor action)
        => HumanAdminPolicyRequirement.HasPlatformScope(context, action, context.User);

    /// <summary>Checks one explicit tenant and returns its canonical value for the protected call.</summary>
    internal static bool TryAuthorizeTenant(HttpContext context, string? requestedTenant, out string tenant)
    {
        tenant = string.Empty;
        if (context.Request.Headers.ContainsKey(TenantHeader) || context.Request.Headers.ContainsKey(ScopeHeader)
            || !TenantCanonicalizer.TryCanonicalize(requestedTenant, out string canonical))
        {
            return false;
        }

        HumanClaimsAuthority authority = HumanClaimsNormalization.ForPrincipal(context.User);
        if (!authority.IsValid || !authority.IsHumanBearer
            || (!authority.IsGlobalAdministrator && !authority.Tenants.Contains(canonical)))
        {
            return false;
        }

        tenant = canonical;
        return true;
    }

    /// <summary>Checks for a tenant declaration in the query, even under an unsupported alias.</summary>
    internal static bool HasTenantQuery(HttpRequest request)
        => request.Query.ContainsKey("tenantId") || request.Query.ContainsKey("tenant");
}
