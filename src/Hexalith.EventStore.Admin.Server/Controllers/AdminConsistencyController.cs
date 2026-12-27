using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Consistency;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Audit;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Models;
using Hexalith.EventStore.Contracts.Identity;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Hexalith.EventStore.Admin.Server.Controllers;

/// <summary>
/// REST API controller for consistency check operations.
/// </summary>
[Hexalith.EventStore.Contracts.Routing.EventStoreTechnicalHttpController]
[ApiController]
[Authorize(Policy = "EventStoreHuman")]
[Route("api/v1/admin/consistency")]
[Tags("Admin - Consistency")]
public class AdminConsistencyController(
    IConsistencyQueryService queryService,
    IConsistencyCommandService commandService,
    ILogger<AdminConsistencyController> logger) : ControllerBase {
    /// <summary>
    /// Gets the full result of a consistency check including anomaly details.
    /// </summary>
    [HttpGet("checks/{checkId}")]
    [Authorize(Policy = AdminAuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(ConsistencyCheckResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetCheckResult(
        string checkId,
        CancellationToken ct = default) {
        try {
            ConsistencyCheckResult? result = await queryService
                .GetCheckResultAsync(checkId, ct)
                .ConfigureAwait(false);

            if (result is null) {
                return CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", $"Consistency check '{checkId}' not found.");
            }

            return Ok(result);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetCheckResult), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetCheckResult), ex);
        }
    }

    /// <summary>
    /// Gets consistency check summaries, for the explicit tenant.
    /// </summary>
    [HttpGet("checks")]
    [Authorize(Policy = AdminAuthorizationPolicies.ReadOnly)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(IReadOnlyList<ConsistencyCheckSummary>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetChecks(
        [FromQuery] string? tenantId,
        CancellationToken ct = default) {
        try {
            IReadOnlyList<ConsistencyCheckSummary> result = await queryService
                .GetChecksAsync(tenantId, ct)
                .ConfigureAwait(false);
            return Ok(result);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetChecks), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetChecks), ex);
        }
    }

    /// <summary>
    /// Triggers a new consistency check.
    /// </summary>
    [HttpPost("checks")]
    [Authorize(Policy = AdminAuthorizationPolicies.Operator)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [RequestSizeLimit(AdminRequestSizeLimits.OrdinaryJsonBody)]
    [ProducesResponseType(typeof(AdminOperationResult), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> TriggerCheck(
        [FromBody] ConsistencyCheckRequest request,
        CancellationToken ct = default) {
        try {
            ArgumentNullException.ThrowIfNull(request);
            IReadOnlyList<ConsistencyCheckType> checkTypes = request.CheckTypes ?? [];
            if (checkTypes.Count == 0 || checkTypes.Any(static type => !Enum.IsDefined(type))) {
                return new AdminAuditDeniedBadRequestResult(nameof(AdminConsistencyController), nameof(TriggerCheck), request.TenantId);
            }

            AdminMutationAuditContext auditContext = new(
                AdminMutationAuditCatalog.ConsistencyCheckTrigger,
                AdminAuditScopeKind.Tenant,
                request.TenantId,
                AdminAuditSanitizer.BuildTargetIdentity("consistency-check", request.Domain ?? "all"),
                SafeOnCrashResume: false,
                RequestParameterDiscriminator: JsonSerializer.Serialize(new { request.Domain, CheckTypes = checkTypes.OrderBy(static t => t) }));

            return await AdminMutationAuditInvocation.ExecuteAsync(
                HttpContext,
                auditContext,
                async (operationId, token) => {
                    AdminOperationResult result = await commandService
                        .TriggerCheckAsync(request.TenantId, request.Domain, checkTypes, token)
                        .ConfigureAwait(false);
                    IActionResult mapped = MapAsyncOperationResult(result);
                    string? evidenceRef = result is not null && ((result.Success && !string.IsNullOrWhiteSpace(result.OperationId))
                        || (result.ErrorCode == "TIMEOUT" && MessageIdGrammar.IsValid(result.OperationId, 2)))
                        ? $"consistency-check:{result.OperationId}"
                        : null;
                    return AdminMutationAuditInvocation.ClassifyOperationResult(
                        operationId,
                        result,
                        mapped,
                        isAsyncPending: true,
                        evidenceReference: evidenceRef);
                },
                ct: ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(TriggerCheck), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(TriggerCheck), ex);
        }
    }

    /// <summary>
    /// Cancels a running consistency check.
    /// </summary>
    [HttpPost("checks/{checkId}/cancel")]
    [Authorize(Policy = AdminAuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(AdminOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> CancelCheck(
        string checkId,
        CancellationToken ct = default) {
        try {
            AdminMutationAuditContext auditContext = new(
                AdminMutationAuditCatalog.ConsistencyCheckCancel,
                AdminAuditScopeKind.Global,
                TenantId: null,
                AdminAuditSanitizer.BuildTargetIdentity("consistency-check", checkId),
                EvidenceReferenceHint: AdminAuditSanitizer.BuildTargetIdentity("consistency-check", checkId));

            return await AdminMutationAuditInvocation.ExecuteAsync(
                HttpContext,
                auditContext,
                async (operationId, token) => {
                    AdminOperationResult result = await commandService
                        .CancelCheckAsync(checkId, token)
                        .ConfigureAwait(false);
                    IActionResult mapped = MapOperationResult(result);
                    return AdminMutationAuditInvocation.ClassifyOperationResult(
                        operationId,
                        result,
                        mapped,
                        isAsyncPending: false,
                        evidenceReference: auditContext.EvidenceReferenceHint);
                },
                ct: ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(CancelCheck), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(CancelCheck), ex);
        }
    }

    private IActionResult MapOperationResult(AdminOperationResult? result) {
        if (result is null) {
            return CreateProblemResult(StatusCodes.Status500InternalServerError, "Internal Server Error", "No result returned from the service.");
        }

        if (result.Success) {
            return Ok(result);
        }

        return result.ErrorCode switch {
            "NotFound" => CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", result.Message),
            "Unauthorized" => CreateProblemResult(StatusCodes.Status403Forbidden, "Forbidden", result.Message),
            "InvalidOperation" => CreateProblemResult(StatusCodes.Status422UnprocessableEntity, "Invalid Operation", result.Message),
            "Conflict" => CreateProblemResult(StatusCodes.Status409Conflict, "Conflict", result.Message),
            _ => CreateProblemResult(StatusCodes.Status500InternalServerError, "Internal Server Error", result.Message),
        };
    }

    private IActionResult MapAsyncOperationResult(AdminOperationResult? result) {
        if (result is null) {
            return CreateProblemResult(StatusCodes.Status500InternalServerError, "Internal Server Error", "No result returned from the service.");
        }

        if (result.Success) {
            return Accepted(result);
        }

        return result.ErrorCode switch {
            "NotFound" => CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", result.Message),
            "Unauthorized" => CreateProblemResult(StatusCodes.Status403Forbidden, "Forbidden", result.Message),
            "InvalidOperation" => CreateProblemResult(StatusCodes.Status422UnprocessableEntity, "Invalid Operation", result.Message),
            "Conflict" => CreateProblemResult(StatusCodes.Status409Conflict, "Conflict", result.Message),
            _ => CreateProblemResult(StatusCodes.Status500InternalServerError, "Internal Server Error", result.Message),
        };
    }

    private static bool IsServiceUnavailable(Exception ex)
        => ex is HttpRequestException or TimeoutException
            || (ex is Grpc.Core.RpcException rpc && rpc.StatusCode is
                Grpc.Core.StatusCode.Unavailable or
                Grpc.Core.StatusCode.DeadlineExceeded or
                Grpc.Core.StatusCode.Aborted or
                Grpc.Core.StatusCode.ResourceExhausted);

    private ObjectResult ServiceUnavailable(string method, Exception ex) {
        logger.LogError(ex, "Admin service unavailable: {Method}", method);
        return CreateProblemResult(
            StatusCodes.Status503ServiceUnavailable,
            "Service Unavailable",
            "The admin backend service is temporarily unavailable. Retry shortly.");
    }

    private ObjectResult UnexpectedError(string method, Exception ex) {
        logger.LogError(ex, "Unexpected error in {Method}", method);
        return CreateProblemResult(
            StatusCodes.Status500InternalServerError,
            "Internal Server Error",
            "An unexpected error occurred.");
    }

    private ObjectResult CreateProblemResult(int statusCode, string title, string? detail = null) {
        string correlationId = AdminAuthorizationDenial.EnsureUlidCorrelationId(HttpContext);
        return new ObjectResult(new ProblemDetails {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = HttpContext.Request.Path,
            Extensions = { ["correlationId"] = correlationId },
        }) { StatusCode = statusCode };
    }
}
