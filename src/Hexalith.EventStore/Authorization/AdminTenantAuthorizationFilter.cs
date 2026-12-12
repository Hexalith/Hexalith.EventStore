using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Middleware;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Hexalith.EventStore.Authorization;

/// <summary>
/// Action filter that enforces tenant claims for direct gateway admin computation endpoints.
/// </summary>
public class AdminTenantAuthorizationFilter(ILogger<AdminTenantAuthorizationFilter> logger) : IAsyncActionFilter, IAsyncResourceFilter {
    /// <summary>
    /// Claim type used to authorize tenant-scoped admin reads.
    /// </summary>
    public const string TenantClaimType = "eventstore:tenant";

    /// <inheritdoc/>
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        if (IsStorageMutationAction(context.ActionDescriptor as ControllerActionDescriptor))
        {
            context.HttpContext.Request.EnableBuffering();
        }

        _ = await next().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next) {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var maintenanceAction = context.ActionDescriptor as ControllerActionDescriptor;
        if (maintenanceAction?.ControllerTypeInfo.AsType() == typeof(AdminCommandsQueryController)
            && maintenanceAction.MethodInfo.Name == nameof(AdminCommandsQueryController.GetRecentCommands)) {
            if (TryAdmitCommandActivity(context, maintenanceAction)) {
                _ = await next().ConfigureAwait(false);
            }
            else {
                DenyCommandActivity(context);
            }

            return;
        }

        if (IsStorageMutationAction(maintenanceAction))
        {
            if (await TryAdmitStorageMutationAsync(context).ConfigureAwait(false))
            {
                _ = await next().ConfigureAwait(false);
            }
            else
            {
                DenyStorageMutation(context);
            }

            return;
        }

        PlatformAdmissionDeclaration? maintenance = maintenanceAction is null ? null
            : ProjectionDeliveryMaintenanceScopeCatalog.ForAction(
                maintenanceAction.ControllerTypeInfo.FullName!, maintenanceAction.MethodInfo.Name);
        if (maintenance is not null) {
            List<string> grants = GetAuthorizedTenantClaims(context);
            if (!context.HttpContext.Request.Headers.TryGetValue("X-Hexalith-Scope", out var maintenanceScope)
                || maintenanceScope.Count != 1
                || !string.Equals(maintenanceScope[0], maintenance.Namespace, StringComparison.Ordinal)
                || context.RouteData.Values.ContainsKey("tenantId")
                || context.HttpContext.Request.Query.ContainsKey("tenantId")
                || context.ActionArguments.ContainsKey("tenantId")
                || context.HttpContext.Request.Headers.ContainsKey("X-Hexalith-Tenant")
                || context.HttpContext.User.Identity?.IsAuthenticated != true
                || context.HttpContext.User.FindAll("eventstore:permission").Count(claim =>
                    string.Equals(claim.Value, maintenance.RequiredHumanPermission, StringComparison.Ordinal)) != 1
                || !TenantCanonicalizer.TryCanonicalizeGrants(grants, out _)) {
                Deny(context, null, grants);
                return;
            }

            context.HttpContext.Items[ProjectionDeliveryMaintenanceScopeCatalog.ValidatedContextKey] = maintenance.Namespace;
            _ = await next().ConfigureAwait(false);
            return;
        }

        if (!HasTenantArgument(context)) {
            _ = await next().ConfigureAwait(false);
            return;
        }

        List<string> tenantClaims = GetAuthorizedTenantClaims(context);
        if (!TryResolveRequestedTenantId(context, out string tenantId)
            || context.HttpContext.Request.Headers.ContainsKey("X-Hexalith-Tenant")
            || context.HttpContext.Request.Headers.ContainsKey("X-Hexalith-Scope")
            || !TenantCanonicalizer.TryCanonicalizeGrants(tenantClaims, out IReadOnlySet<string> canonicalGrants)
            || !canonicalGrants.Contains(tenantId)) {
            Deny(context, tenantId, tenantClaims);
            return;
        }

        context.ActionArguments["tenantId"] = tenantId;
        _ = await next().ConfigureAwait(false);
    }

    private static bool TryAdmitCommandActivity(ActionExecutingContext context, ControllerActionDescriptor action) {
        HttpContext http = context.HttpContext;
        if (http.Request.Headers.ContainsKey("X-Hexalith-Scope")) {
            if (context.RouteData.Values.ContainsKey("tenantId")
                || context.ActionArguments.TryGetValue("tenantId", out object? boundTenant) && boundTenant is not null
                || !HumanAdminPolicyRequirement.HasPlatformScope(http, action, http.User)) {
                return false;
            }

            http.Items[AdminPlatformScopeCatalog.ValidatedContextKey] = AdminPlatformScopeCatalog.Namespace;
            return true;
        }

        if (http.Request.Headers.ContainsKey("X-Hexalith-Tenant")
            || http.Request.Query.ContainsKey("tenant")
            || !http.Request.Query.ContainsKey("tenantId")
            || !TryResolveRequestedTenantId(context, out string tenant)
            || HumanAdminPolicyRequirement.GetRole(http.User) is not { } role
            || role != "Admin" && !HumanClaimsNormalization.ForPrincipal(http.User).Tenants.Contains(tenant)) {
            return false;
        }

        context.ActionArguments["tenantId"] = tenant;
        return true;
    }

    private static bool IsStorageMutationAction(ControllerActionDescriptor? action)
        => action?.ControllerTypeInfo.AsType() == typeof(AdminStorageCommandController)
        && action.MethodInfo.Name is nameof(AdminStorageCommandController.CreateSnapshot)
            or nameof(AdminStorageCommandController.SetSnapshotPolicy)
            or nameof(AdminStorageCommandController.DeleteSnapshotPolicy);

    private static async Task<bool> TryAdmitStorageMutationAsync(ActionExecutingContext context)
    {
        HttpContext http = context.HttpContext;
        if (http.Request.Headers.ContainsKey("X-Hexalith-Tenant")
            || http.Request.Headers.ContainsKey("X-Hexalith-Scope")
            || http.Request.Query.ContainsKey("tenantId")
            || http.Request.Query.ContainsKey("tenant")
            || context.RouteData.Values.ContainsKey("tenantId")
            || context.RouteData.Values.ContainsKey("tenant"))
        {
            return false;
        }

        (bool hasUnambiguousBodyTenant, string? rawTenantId) = await TryReadSingleBodyTenantAsync(http.Request)
            .ConfigureAwait(false);
        if (!hasUnambiguousBodyTenant
            || !context.ActionArguments.TryGetValue("request", out object? body))
        {
            return false;
        }

        string? boundTenant = body switch
        {
            ManualSnapshotRequest request => request.TenantId,
            SnapshotPolicySetRequest request => request.TenantId,
            SnapshotPolicyDeleteRequest request => request.TenantId,
            _ => null,
        };
        if (!string.Equals(boundTenant, rawTenantId, StringComparison.Ordinal)
            || !TenantCanonicalizer.TryCanonicalize(boundTenant, out string canonicalTenant))
        {
            return false;
        }

        HumanClaimsAuthority authority = HumanClaimsNormalization.ForPrincipal(http.User);
        if (!authority.IsValid || !authority.IsHumanBearer
            || (!authority.IsGlobalAdministrator && !authority.Tenants.Contains(canonicalTenant)))
        {
            return false;
        }

        context.ActionArguments["request"] = body switch
        {
            ManualSnapshotRequest request => request with { TenantId = canonicalTenant },
            SnapshotPolicySetRequest request => request with { TenantId = canonicalTenant },
            SnapshotPolicyDeleteRequest request => request with { TenantId = canonicalTenant },
            _ => body,
        };
        return true;
    }

    private static async Task<(bool Success, string? TenantId)> TryReadSingleBodyTenantAsync(HttpRequest request)
    {
        // The MVC body binder uses case-insensitive property names and can otherwise silently use the last of duplicate fields.
        if (!request.Body.CanSeek)
        {
            return (false, null);
        }

        request.Body.Position = 0;
        try
        {
            using JsonDocument document = await JsonDocument.ParseAsync(
                    request.Body,
                    cancellationToken: request.HttpContext.RequestAborted)
                .ConfigureAwait(false);
            return TryGetSingleBodyTenant(document.RootElement, out string? tenantId)
                ? (true, tenantId)
                : (false, null);
        }
        catch (JsonException)
        {
            return (false, null);
        }
        finally
        {
            request.Body.Position = 0;
        }
    }

    private static bool TryGetSingleBodyTenant(JsonElement value, out string? tenantId)
    {
        tenantId = null;
        if (value.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        bool found = false;
        foreach (JsonProperty property in value.EnumerateObject())
        {
            if (string.Equals(property.Name, "tenant", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (string.Equals(property.Name, "tenantId", StringComparison.OrdinalIgnoreCase))
            {
                if (found || property.Value.ValueKind != JsonValueKind.String)
                {
                    return false;
                }

                found = true;
                tenantId = property.Value.GetString();
            }
        }

        return found && tenantId is not null;
    }

    private void DenyCommandActivity(ActionExecutingContext context)
    {
        string safeCorrelation = GetSafeCorrelationId(context.HttpContext);
        logger.LogWarning("Gateway Admin command activity access denied. CorrelationId={CorrelationId}", safeCorrelation);
        SetBoundedForbiddenResult(context, safeCorrelation);
    }

    private void DenyStorageMutation(ActionExecutingContext context)
    {
        string safeCorrelation = GetSafeCorrelationId(context.HttpContext);
        logger.LogWarning("Gateway Admin storage mutation scope access denied. CorrelationId={CorrelationId}", safeCorrelation);
        SetBoundedForbiddenResult(context, safeCorrelation);
    }

    private static string GetSafeCorrelationId(HttpContext httpContext)
    {
        string? correlation = httpContext.Items[CorrelationIdMiddleware.HttpContextKey] as string;
        return CorrelationIdGrammar.IsValid(correlation) ? correlation : "unknown";
    }

    private static void SetBoundedForbiddenResult(ActionExecutingContext context, string safeCorrelation)
        => context.Result = new ObjectResult(new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Forbidden",
            Detail = "The request is not authorized for this resource.",
            Extensions = { ["correlationId"] = safeCorrelation },
        })
        {
            StatusCode = StatusCodes.Status403Forbidden,
            ContentTypes = { "application/problem+json" },
        };

    private static List<string> GetAuthorizedTenantClaims(ActionExecutingContext context)
        => context.HttpContext.User
            .FindAll(TenantClaimType)
            .Select(c => c.Value)
            .ToList();

    private static bool TryResolveRequestedTenantId(ActionExecutingContext context, out string tenantId) {
        bool hasRoute = context.RouteData.Values.TryGetValue("tenantId", out object? routeValue);
        bool hasQuery = context.HttpContext.Request.Query.TryGetValue("tenantId", out Microsoft.Extensions.Primitives.StringValues queryValue);
        string? requested = hasRoute ? routeValue?.ToString()
            : hasQuery && queryValue.Count == 1 ? queryValue[0]
            : !hasQuery && context.ActionArguments.TryGetValue("tenantId", out object? actionValue) ? actionValue?.ToString() : null;
        if (hasRoute && hasQuery || hasQuery && queryValue.Count != 1)
        {
            tenantId = string.Empty;
            return false;
        }

        return TenantCanonicalizer.TryCanonicalize(requested, out tenantId);
    }

    private static bool HasTenantArgument(ActionExecutingContext context)
        => context.ActionArguments.ContainsKey("tenantId")
           || context.ActionDescriptor.Parameters.Any(parameter =>
               string.Equals(parameter.Name, "tenantId", StringComparison.Ordinal));

    private void Deny(ActionExecutingContext context, string? requestedTenantId, IReadOnlyCollection<string> tenantClaims) {
        logger.LogWarning(
            "Gateway admin tenant access denied: requested={TenantId}, authorized=[{AuthorizedTenants}]",
            requestedTenantId ?? "<none>",
            string.Join(",", tenantClaims));

        string correlationId = context.HttpContext.Items[CorrelationIdMiddleware.HttpContextKey]?.ToString()
            ?? "unknown";

        context.Result = new ObjectResult(new ProblemDetails {
            Status = StatusCodes.Status403Forbidden,
            Title = "Tenant Access Denied",
            Detail = "Not authorized for the requested tenant.",
            Instance = context.HttpContext.Request.Path,
            Extensions = { ["correlationId"] = correlationId },
        }) {
            StatusCode = StatusCodes.Status403Forbidden,
        };
    }
}
