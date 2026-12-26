using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Tenants;
using Hexalith.EventStore.Admin.Server.Audit;
using Hexalith.EventStore.Admin.Server.Controllers;
using Hexalith.EventStore.Admin.Server.Models;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;

namespace Hexalith.EventStore.Admin.Server.Authorization;

/// <summary>Enforces exactly one explicit, authorized scope before Admin MVC actions run.</summary>
public class AdminTenantAuthorizationFilter(ILogger<AdminTenantAuthorizationFilter> logger) : IAsyncActionFilter, IAsyncResourceFilter
{
    /// <inheritdoc />
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        if (IsAdminAction(context.ActionDescriptor as ControllerActionDescriptor, out ControllerActionDescriptor? action)
            && HasBodyTenant(action!))
        {
            context.HttpContext.Request.EnableBuffering();
        }

        _ = await next().ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        if (!IsAdminAction(context.ActionDescriptor as ControllerActionDescriptor, out ControllerActionDescriptor? action))
        {
            _ = await next().ConfigureAwait(false);
            return;
        }

        HttpContext http = context.HttpContext;
        PlatformAdmissionDeclaration? platform = AdminPlatformScopeCatalog.ForAction(
            action!.ControllerTypeInfo.FullName!, action.MethodInfo.Name);
        if (http.Request.Headers.ContainsKey(AdminRequestScope.ScopeHeader))
        {
            if (HasBodyTenant(action) || !AdminRequestScope.TryAuthorizePlatform(http, action))
            {
                await DenyAsync(context, action).ConfigureAwait(false);
                return;
            }

            http.Items[AdminPlatformScopeCatalog.ValidatedContextKey] = platform!.Namespace;
        }
        else if (HasBodyTenant(action))
        {
            if (AdminRequestScope.HasTenantQuery(http.Request) || context.RouteData.Values.ContainsKey("tenantId")
                || http.Request.Headers.ContainsKey(AdminRequestScope.TenantHeader)
                || !await HasUnambiguousBodyTenantAsync(http.Request, action).ConfigureAwait(false))
            {
                await DenyAsync(context, action).ConfigureAwait(false);
                return;
            }

            if (context.ActionArguments.TryGetValue("request", out object? body) && body is CreateTenantRequest create
                && TenantProvisioningGuard.Validate(create.TenantId, out _) == TenantProvisioningGuard.ReservedCode)
            {
                await RecordDenialAsync(context, action, StatusCodes.Status400BadRequest, AdminAuditReasonCodes.ValidationFailed).ConfigureAwait(false);
                context.Result = TenantProvisioningProblem.Create(TenantProvisioningGuard.ReservedCode);
                return;
            }

            if (!SetCanonicalBodyTenant(context))
            {
                await DenyAsync(context, action).ConfigureAwait(false);
                return;
            }
        }
        else if (action.Parameters.Any(static parameter => parameter.Name == "tenantId"))
        {
            bool hasRoute = context.RouteData.Values.TryGetValue("tenantId", out object? routeTenant);
            bool hasQuery = http.Request.Query.TryGetValue("tenantId", out var queryTenant);
            string? requested = hasRoute ? routeTenant as string : hasQuery && queryTenant.Count == 1 ? queryTenant[0] : null;
            if (hasRoute && hasQuery || http.Request.Query.ContainsKey("tenant")
                || !AdminRequestScope.TryAuthorizeTenant(http, requested, out string tenant))
            {
                await DenyAsync(context, action).ConfigureAwait(false);
                return;
            }

            context.ActionArguments["tenantId"] = tenant;
        }
        else
        {
            // Tenantless work is legal only under a cataloged, explicitly selected platform scope.
            await DenyAsync(context, action).ConfigureAwait(false);
            return;
        }

        _ = await next().ConfigureAwait(false);
    }

    private static bool IsAdminAction(ControllerActionDescriptor? descriptor, out ControllerActionDescriptor? action)
    {
        action = descriptor;
        return action?.ControllerTypeInfo.Assembly == typeof(AdminStreamsController).Assembly;
    }

    private static bool HasBodyTenant(ControllerActionDescriptor action)
        => action.MethodInfo.Name is nameof(AdminBackupsController.ExportStream)
            or nameof(AdminBackupsController.SubmitAdmission)
            or nameof(AdminBackupsController.SubmitCryptoShreddingWorkflow)
            or nameof(AdminConsistencyController.TriggerCheck)
            or nameof(AdminTenantsController.CreateTenantAsync);

    private static async Task<bool> HasUnambiguousBodyTenantAsync(HttpRequest request, ControllerActionDescriptor action)
    {
        // The MVC body binder uses case-insensitive property names and can otherwise silently use the last of duplicate fields.
        if (!request.Body.CanSeek)
        {
            return false;
        }

        request.Body.Position = 0;
        try
        {
            // MVC accepts both UTF-8 and UTF-16LE. Inspect the decoded names without replacing the binder's stream.
            using Stream? utf8 = MediaTypeHeaderValue.TryParse(request.ContentType, out MediaTypeHeaderValue? type)
                && type.Encoding?.CodePage == Encoding.Unicode.CodePage
                ? Encoding.CreateTranscodingStream(request.Body, Encoding.Unicode, Encoding.UTF8, leaveOpen: true)
                : null;
            using JsonDocument document = await JsonDocument.ParseAsync(utf8 ?? request.Body, cancellationToken: request.HttpContext.RequestAborted)
                .ConfigureAwait(false);
            JsonElement value = document.RootElement;
            if (action.MethodInfo.Name == nameof(AdminBackupsController.SubmitCryptoShreddingWorkflow)
                && !TryGetSingleProperty(value, "identity", out value))
            {
                return false;
            }

            return TryGetSingleProperty(value, "tenantId", out JsonElement tenant) && tenant.ValueKind == JsonValueKind.String;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return false;
        }
        finally
        {
            request.Body.Position = 0;
        }
    }

    private static bool TryGetSingleProperty(JsonElement value, string name, out JsonElement result)
    {
        result = default;
        if (value.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        bool found = false;
        foreach (JsonProperty property in value.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                if (found)
                {
                    return false;
                }

                found = true;
                result = property.Value;
            }
        }

        return found;
    }

    private static bool SetCanonicalBodyTenant(ActionExecutingContext context)
    {
        if (!context.ActionArguments.TryGetValue("request", out object? body))
        {
            return false;
        }

        string? requested = body switch
        {
            StreamExportRequest request => request.TenantId,
            RestoredBackupAdmissionRequest request => request.TenantId,
            CryptoShreddingWorkflowRequest request => request.Identity?.TenantId,
            ConsistencyCheckRequest request => request.TenantId,
            CreateTenantRequest request => request.TenantId,
            _ => null,
        };
        if (!AdminRequestScope.TryAuthorizeTenant(context.HttpContext, requested, out string tenant))
        {
            return false;
        }

        context.ActionArguments["request"] = body switch
        {
            StreamExportRequest request => request with { TenantId = tenant },
            RestoredBackupAdmissionRequest request => request with { TenantId = tenant },
            CryptoShreddingWorkflowRequest request => request with { Identity = request.Identity with { TenantId = tenant } },
            ConsistencyCheckRequest request => request with { TenantId = tenant },
            CreateTenantRequest request => request with { TenantId = tenant },
            _ => body,
        };
        return true;
    }

    private async Task DenyAsync(ActionExecutingContext context, ControllerActionDescriptor action)
    {
        context.Result = AdminAuthorizationDenial.Forbidden(context.HttpContext);
        await RecordDenialAsync(context, action, StatusCodes.Status403Forbidden, AdminAuditReasonCodes.ForbiddenTenantScope)
            .ConfigureAwait(false);
        logger.LogWarning("Admin scope access denied. CorrelationId={CorrelationId}", context.HttpContext.Items["CorrelationId"]);
    }

    private static Task RecordDenialAsync(
        ActionExecutingContext context,
        ControllerActionDescriptor action,
        int statusCode,
        string reasonCode)
    {
        IAdminMutationAuditCoordinator? coordinator = context.HttpContext.RequestServices?
            .GetService<IAdminMutationAuditCoordinator>();
        return coordinator is null
            ? Task.CompletedTask
            : coordinator.RecordDenialAsync(
                context.HttpContext,
                action.ControllerTypeInfo.Name,
                action.MethodInfo.Name,
                statusCode,
                reasonCode,
                validatedAuthorizedTenantId: null,
                context.HttpContext.RequestAborted);
    }
}
