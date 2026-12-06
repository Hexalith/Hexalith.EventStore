using System.Security.Claims;

using Hexalith.EventStore.Contracts.Routing;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace Hexalith.EventStore.ServiceDefaults.Authentication;

/// <summary>Requires Admin authority derived from exactly one validated human bearer identity.</summary>
public sealed class HumanAdminPolicyRequirement(string policy) : AuthorizationHandler<HumanAdminPolicyRequirement>, IAuthorizationRequirement
{
    /// <summary>The exact named policy this requirement implements.</summary>
    public string Policy { get; } = policy;

    /// <summary>Derives one role from validated claims rather than reading the projected role claim.</summary>
    public static string? GetRole(ClaimsPrincipal principal)
    {
        HumanClaimsAuthority authority = HumanClaimsNormalization.ForPrincipal(principal);
        if (!authority.IsValid || !authority.IsHumanBearer)
        {
            return null;
        }

        return authority.IsGlobalAdministrator ? "Admin"
            : authority.Tenants.Count == 0 ? null
            : authority.Permissions.Contains("command:replay") ? "Operator"
            : authority.Permissions.Contains("admin:read") ? "ReadOnly"
            : null;
    }

    /// <inheritdoc />
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, HumanAdminPolicyRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requirement);
        string? role = GetRole(context.User);
        bool authorized = requirement.Policy switch
        {
            "AdminReadOnly" => role is not null || IsCatalogedPlatformRead(context),
            "AdminOperator" => role is "Operator" or "Admin",
            "AdminFull" => role == "Admin",
            _ => false,
        };
        if (authorized)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }

    private static bool IsCatalogedPlatformRead(AuthorizationHandlerContext context)
        => context.Resource is HttpContext httpContext
            && httpContext.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() is { } action
            && HasPlatformScope(httpContext, action, context.User);

    /// <summary>Checks an explicitly cataloged platform scope with no competing tenant scope.</summary>
    public static bool HasPlatformScope(HttpContext context, ControllerActionDescriptor action, ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(action);
        HumanClaimsAuthority authority = HumanClaimsNormalization.ForPrincipal(principal);
        PlatformAdmissionDeclaration? admission = AdminPlatformScopeCatalog.ForAction(
            action.ControllerTypeInfo.FullName!, action.MethodInfo.Name);
        return admission is not null && authority.IsValid && authority.IsHumanBearer
            && context.Request.Headers.TryGetValue("X-Hexalith-Scope", out var scope)
            && scope.Count == 1 && string.Equals(scope[0], admission.Namespace, StringComparison.Ordinal)
            && !context.Request.RouteValues.ContainsKey("tenantId") && !context.Request.Query.ContainsKey("tenantId")
            && !context.Request.Query.ContainsKey("tenant") && !context.Request.Headers.ContainsKey("X-Hexalith-Tenant")
            && authority.Permissions.Contains(admission.RequiredHumanPermission);
    }
}
