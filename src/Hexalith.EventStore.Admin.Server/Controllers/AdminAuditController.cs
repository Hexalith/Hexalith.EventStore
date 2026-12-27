using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Audit;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Hexalith.EventStore.Admin.Server.Controllers;

/// <summary>
/// Read-only REST API controller for querying and safely exporting durable Admin mutation audit evidence.
/// Requires explicit canonical tenant scoping or explicit <c>platform:eventstore-admin</c> scope with <c>admin:read</c>.
/// </summary>
[Hexalith.EventStore.Contracts.Routing.EventStoreTechnicalHttpController]
[ApiController]
[Authorize(Policy = "EventStoreHuman")]
[Authorize(Policy = AdminAuthorizationPolicies.ReadOnly)]
[Route("api/v1/admin/audit")]
[Tags("Admin - Audit")]
public class AdminAuditController(
    IAdminAuditQueryService auditQueryService,
    ILogger<AdminAuditController> logger) : ControllerBase {
    /// <summary>
    /// Queries bounded, stably ordered, tenant-filtered Admin audit summaries with opaque cursor pagination.
    /// </summary>
    [HttpGet]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(PagedResult<AdminAuditSummary>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> QueryAuditRecordsAsync(
        [FromQuery] string? tenantId = null,
        [FromQuery] string? action = null,
        [FromQuery] AdminAuditState? state = null,
        [FromQuery] string? actorSubject = null,
        [FromQuery] string? correlationId = null,
        [FromQuery] string? operationId = null,
        [FromQuery] DateTimeOffset? fromUtc = null,
        [FromQuery] DateTimeOffset? toUtc = null,
        [FromQuery] int count = 50,
        [FromQuery] string? cursor = null,
        CancellationToken ct = default) {
        if (!TryResolveAuditScope(tenantId, out string? resolvedTenant)) {
            return AdminAuthorizationDenial.Forbidden(HttpContext);
        }

        if (count <= 0) {
            return AdminAuditHttpResultFactory.CreateBadRequestResult(
                HttpContext,
                "Parameter 'count' must be a positive integer.");
        }

        if (fromUtc.HasValue && toUtc.HasValue && fromUtc.Value > toUtc.Value) {
            return AdminAuditHttpResultFactory.CreateBadRequestResult(
                HttpContext,
                "'fromUtc' must be earlier than or equal to 'toUtc'.");
        }

        if (state.HasValue && !Enum.IsDefined(state.Value)) {
            return AdminAuditHttpResultFactory.CreateBadRequestResult(
                HttpContext,
                "Audit state filter is invalid.");
        }

        if (!IsValidOptionalFilter(action, 128)
            || !IsValidOptionalFilter(actorSubject, 256)
            || !IsValidOptionalFilter(correlationId, 128)
            || !IsValidOptionalFilter(operationId, 128)) {
            return AdminAuditHttpResultFactory.CreateBadRequestResult(
                HttpContext,
                "One or more audit query filter parameters are invalid.");
        }

        try {
            Response.Headers.CacheControl = "no-store";
            AdminAuditQueryFilter filter = new(
                TenantId: resolvedTenant,
                Action: action,
                State: state,
                ActorSubject: actorSubject,
                CorrelationId: correlationId,
                OperationId: operationId,
                FromUtc: fromUtc,
                ToUtc: toUtc,
                Count: count,
                Cursor: cursor);
            PagedResult<AdminAuditSummary> result = await auditQueryService
                .QueryAuditRecordsAsync(filter, ct)
                .ConfigureAwait(false);
            return Ok(result);
        }
        catch (ArgumentException) {
            return AdminAuditHttpResultFactory.CreateBadRequestResult(
                HttpContext,
                "The audit query filter or pagination cursor is invalid for this scope.",
                AdminAuditReasonCodes.InvalidCursor);
        }
        catch (AdminAuditStoreCorruptException ex) {
            return AuditStoreCorrupt(nameof(QueryAuditRecordsAsync), ex);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(QueryAuditRecordsAsync), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(QueryAuditRecordsAsync), ex);
        }
    }

    /// <summary>
    /// Gets a single support-safe Admin audit detail record by <paramref name="auditId"/> within
    /// the caller's authorized tenant or explicit platform scope.
    /// </summary>
    [HttpGet("{auditId}")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(AdminAuditDetail), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetAuditRecordAsync(
        string auditId,
        [FromQuery] string? tenantId = null,
        CancellationToken ct = default) {
        if (!TryResolveAuditScope(tenantId, out string? resolvedTenant)) {
            return AdminAuthorizationDenial.Forbidden(HttpContext);
        }

        if (!AdminAuditSanitizer.TryValidateOperationId(auditId, out string validAuditId)) {
            return AdminAuditHttpResultFactory.CreateBadRequestResult(
                HttpContext,
                "Audit identifier must be a bounded safe identifier.");
        }

        try {
            Response.Headers.CacheControl = "no-store";
            AdminAuditDetail? detail = await auditQueryService
                .GetAuditRecordAsync(validAuditId, resolvedTenant, ct)
                .ConfigureAwait(false);
            return detail is null
                ? CreateOpaqueNotFound()
                : Ok(detail);
        }
        catch (AdminAuditStoreCorruptException ex) {
            return AuditStoreCorrupt(nameof(GetAuditRecordAsync), ex);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetAuditRecordAsync), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetAuditRecordAsync), ex);
        }
    }

    /// <summary>
    /// Gets a single support-safe Admin audit detail record by stable <paramref name="operationId"/>
    /// within the caller's authorized tenant or explicit platform scope.
    /// </summary>
    [HttpGet("operations/{operationId}")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(AdminAuditDetail), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetAuditRecordByOperationAsync(
        string operationId,
        [FromQuery] string? tenantId = null,
        CancellationToken ct = default) {
        if (!TryResolveAuditScope(tenantId, out string? resolvedTenant)) {
            return AdminAuthorizationDenial.Forbidden(HttpContext);
        }

        if (!AdminAuditSanitizer.TryValidateOperationId(operationId, out string validOperationId)) {
            return AdminAuditHttpResultFactory.CreateBadRequestResult(
                HttpContext,
                "Operation identifier must be a bounded safe identifier.");
        }

        try {
            Response.Headers.CacheControl = "no-store";
            AdminAuditDetail? detail = await auditQueryService
                .GetAuditRecordByOperationAsync(validOperationId, resolvedTenant, ct)
                .ConfigureAwait(false);
            return detail is null
                ? CreateOpaqueNotFound()
                : Ok(detail);
        }
        catch (AdminAuditStoreCorruptException ex) {
            return AuditStoreCorrupt(nameof(GetAuditRecordByOperationAsync), ex);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetAuditRecordByOperationAsync), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetAuditRecordByOperationAsync), ex);
        }
    }

    /// <summary>
    /// Exports bounded, support-safe Admin audit detail records within the caller's authorized scope.
    /// </summary>
    [HttpGet("export")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(AdminAuditExportResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ExportAuditRecordsAsync(
        [FromQuery] string? tenantId = null,
        [FromQuery] string? action = null,
        [FromQuery] AdminAuditState? state = null,
        [FromQuery] string? actorSubject = null,
        [FromQuery] string? correlationId = null,
        [FromQuery] string? operationId = null,
        [FromQuery] DateTimeOffset? fromUtc = null,
        [FromQuery] DateTimeOffset? toUtc = null,
        [FromQuery] int count = 500,
        CancellationToken ct = default) {
        if (!TryResolveAuditScope(tenantId, out string? resolvedTenant)) {
            return AdminAuthorizationDenial.Forbidden(HttpContext);
        }

        if (count <= 0) {
            return AdminAuditHttpResultFactory.CreateBadRequestResult(
                HttpContext,
                "Parameter 'count' must be a positive integer.");
        }

        if (fromUtc.HasValue && toUtc.HasValue && fromUtc.Value > toUtc.Value) {
            return AdminAuditHttpResultFactory.CreateBadRequestResult(
                HttpContext,
                "'fromUtc' must be earlier than or equal to 'toUtc'.");
        }

        if (state.HasValue && !Enum.IsDefined(state.Value)) {
            return AdminAuditHttpResultFactory.CreateBadRequestResult(
                HttpContext,
                "Audit state filter is invalid.");
        }

        if (!IsValidOptionalFilter(action, 128)
            || !IsValidOptionalFilter(actorSubject, 256)
            || !IsValidOptionalFilter(correlationId, 128)
            || !IsValidOptionalFilter(operationId, 128)) {
            return AdminAuditHttpResultFactory.CreateBadRequestResult(
                HttpContext,
                "One or more audit export filter parameters are invalid.");
        }

        try {
            Response.Headers.CacheControl = "no-store";
            AdminAuditQueryFilter filter = new(
                TenantId: resolvedTenant,
                Action: action,
                State: state,
                ActorSubject: actorSubject,
                CorrelationId: correlationId,
                OperationId: operationId,
                FromUtc: fromUtc,
                ToUtc: toUtc,
                Count: count);
            AdminAuditExportResult result = await auditQueryService
                .ExportAuditRecordsAsync(filter, ct)
                .ConfigureAwait(false);
            return Ok(result);
        }
        catch (ArgumentException) {
            return AdminAuditHttpResultFactory.CreateBadRequestResult(
                HttpContext,
                "One or more audit export filter parameters are invalid.");
        }
        catch (AdminAuditStoreCorruptException ex) {
            return AuditStoreCorrupt(nameof(ExportAuditRecordsAsync), ex);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(ExportAuditRecordsAsync), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(ExportAuditRecordsAsync), ex);
        }
    }

    private bool TryResolveAuditScope(string? requestedTenantId, out string? resolvedTenant) {
        bool hasValidatedPlatformScope = HttpContext.Items.TryGetValue(AdminPlatformScopeCatalog.ValidatedContextKey, out object? validated)
            && string.Equals(validated as string, AdminPlatformScopeCatalog.Namespace, StringComparison.Ordinal);
        if (requestedTenantId is null) {
            resolvedTenant = null;
            if (!hasValidatedPlatformScope) {
                return false;
            }

            // Tenant-scoped callers (carrying tenant grants without global_admin) must never elevate
            // to cross-tenant/global audit reads merely by adding X-Hexalith-Scope.
            HumanClaimsAuthority authority = HumanClaimsNormalization.ForPrincipal(HttpContext.User);
            return authority.IsValid
                && authority.IsHumanBearer
                && (authority.IsGlobalAdministrator || authority.Tenants.Count == 0);
        }

        if (hasValidatedPlatformScope) {
            resolvedTenant = null;
            return false;
        }

        bool valid = TenantCanonicalizer.TryCanonicalize(requestedTenantId, out string canonicalTenant);
        resolvedTenant = valid ? canonicalTenant : null;
        return valid;
    }

    private static bool IsValidOptionalFilter(string? value, int maxLength) {
        if (value is null) {
            return true;
        }

        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength) {
            return false;
        }

        foreach (char character in value) {
            if (char.IsControl(character)) {
                return false;
            }
        }

        return true;
    }

    private ObjectResult CreateOpaqueNotFound() {
        string correlationId = AdminAuthorizationDenial.EnsureUlidCorrelationId(HttpContext);
        return new ObjectResult(new ProblemDetails {
            Status = StatusCodes.Status404NotFound,
            Title = "Not Found",
            Detail = "No audit record is available for the requested scope.",
            Instance = HttpContext.Request.Path,
            Extensions = { [AdminAuditProblem.ExtensionCorrelationId] = correlationId },
        }) {
            StatusCode = StatusCodes.Status404NotFound,
            ContentTypes = { "application/problem+json" },
        };
    }

    private ObjectResult AuditStoreCorrupt(string method, Exception ex) {
        logger.LogError("Admin audit store integrity failure in {Method}. FailureType={FailureType}", method, ex.GetType().Name);
        string correlationId = AdminAuthorizationDenial.EnsureUlidCorrelationId(HttpContext);
        return new ObjectResult(new ProblemDetails {
            Status = StatusCodes.Status503ServiceUnavailable,
            Title = "Service Unavailable",
            Detail = "Audit evidence could not be verified safely.",
            Instance = HttpContext.Request.Path,
            Extensions = {
                [AdminAuditProblem.ExtensionCorrelationId] = correlationId,
                [AdminAuditProblem.ExtensionReasonCode] = AdminAuditReasonCodes.CorruptAuditState,
            },
        }) {
            StatusCode = StatusCodes.Status503ServiceUnavailable,
            ContentTypes = { "application/problem+json" },
        };
    }

    private ObjectResult ServiceUnavailable(string method, Exception ex) {
        logger.LogError("Admin audit service unavailable in {Method}. FailureType={FailureType}", method, ex.GetType().Name);
        string correlationId = AdminAuthorizationDenial.EnsureUlidCorrelationId(HttpContext);
        return new ObjectResult(new ProblemDetails {
            Status = StatusCodes.Status503ServiceUnavailable,
            Title = "Service Unavailable",
            Detail = "The admin audit store is temporarily unavailable. Retry shortly.",
            Instance = HttpContext.Request.Path,
            Extensions = {
                [AdminAuditProblem.ExtensionCorrelationId] = correlationId,
                [AdminAuditProblem.ExtensionReasonCode] = AdminAuditReasonCodes.AuditUnavailable,
            },
        }) {
            StatusCode = StatusCodes.Status503ServiceUnavailable,
            ContentTypes = { "application/problem+json" },
        };
    }

    private ObjectResult UnexpectedError(string method, Exception ex) {
        logger.LogError("Unexpected error in {Method}. FailureType={FailureType}", method, ex.GetType().Name);
        string correlationId = AdminAuthorizationDenial.EnsureUlidCorrelationId(HttpContext);
        return new ObjectResult(new ProblemDetails {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Internal Server Error",
            Detail = "An unexpected error occurred.",
            Instance = HttpContext.Request.Path,
            Extensions = { [AdminAuditProblem.ExtensionCorrelationId] = correlationId },
        }) {
            StatusCode = StatusCodes.Status500InternalServerError,
            ContentTypes = { "application/problem+json" },
        };
    }

    private static bool IsServiceUnavailable(Exception ex)
        => ex is AdminAuditStoreUnavailableException or HttpRequestException or TimeoutException
            || (ex is Grpc.Core.RpcException rpc && rpc.StatusCode is
                Grpc.Core.StatusCode.Unavailable or
                Grpc.Core.StatusCode.DeadlineExceeded or
                Grpc.Core.StatusCode.Aborted or
                Grpc.Core.StatusCode.ResourceExhausted);
}
