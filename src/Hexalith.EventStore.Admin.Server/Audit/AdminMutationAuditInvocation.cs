using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Shared controller helper connecting all 21 state-mutating Admin controller actions to
/// <see cref="IAdminMutationAuditExecutor"/> while failing closed in any ASP.NET Core host
/// where the audit executor is absent.
/// </summary>
internal static class AdminMutationAuditInvocation {
    /// <summary>
    /// Executes a state-mutating Admin action through the shared durable audit executor when hosted.
    /// Fails closed with HTTP 503 and zero side effects when <see cref="HttpContext.RequestServices"/>
    /// is present but <see cref="IAdminMutationAuditExecutor"/> is not registered.
    /// </summary>
    /// <param name="httpContext">The current HTTP context.</param>
    /// <param name="auditContext">Canonical action, scope, target, and operation-identity context.</param>
    /// <param name="executeMutationAsync">Business mutation delegate returning a classified execution outcome.</param>
    /// <param name="mapConvergedResultAsync">Optional async custom mapper for duplicate/recovered convergence.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The audited HTTP action result.</returns>
    internal static Task<IActionResult> ExecuteAsync(
        HttpContext? httpContext,
        AdminMutationAuditContext auditContext,
        Func<string, CancellationToken, Task<AdminMutationExecutionOutcome>> executeMutationAsync,
        Func<AdminAuditRecord, CancellationToken, Task<IActionResult>>? mapConvergedResultAsync = null,
        CancellationToken ct = default) {
        ArgumentNullException.ThrowIfNull(executeMutationAsync);
        return ExecuteAsync(httpContext, auditContext, (id, _, token) => executeMutationAsync(id, token), mapConvergedResultAsync, ct);
    }

    /// <summary>Provides the admitted record to business operations that also persist attribution.
    /// Only direct controller calls outside a host have no durable record.</summary>
    internal static async Task<IActionResult> ExecuteAsync(
        HttpContext? httpContext,
        AdminMutationAuditContext auditContext,
        Func<string, AdminAuditRecord?, CancellationToken, Task<AdminMutationExecutionOutcome>> executeMutationAsync,
        Func<AdminAuditRecord, CancellationToken, Task<IActionResult>>? mapConvergedResultAsync = null,
        CancellationToken ct = default) {
        ArgumentNullException.ThrowIfNull(auditContext);
        ArgumentNullException.ThrowIfNull(executeMutationAsync);

        if (httpContext?.RequestServices is null) {
            // Isolated unit test constructing a controller directly without DI container.
            string fallbackOperationId = !string.IsNullOrWhiteSpace(auditContext.DomainOperationId)
                ? auditContext.DomainOperationId
                : "unit-test-operation";
            AdminMutationExecutionOutcome outcome = await executeMutationAsync(fallbackOperationId, null, ct).ConfigureAwait(false);
            return outcome.ActionResult;
        }

        IAdminMutationAuditExecutor? executor = httpContext.RequestServices.GetService<IAdminMutationAuditExecutor>()
            ?? httpContext.RequestServices.GetService<IAdminMutationAuditCoordinator>() as IAdminMutationAuditExecutor;
        if (executor is null) {
            // Fail closed inside any hosted pipeline if durable audit is missing — zero business calls.
            return AdminAuditHttpResultFactory.CreateAuditUnavailableResult(
                httpContext,
                auditContext.ActionName,
                AdminAuditReasonCodes.AuditUnavailable);
        }

        return await executor.ExecuteAsync(
            httpContext,
            auditContext,
            executeMutationAsync,
            mapConvergedResultAsync,
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Records a bounded validation or authorization denial audit when hosted via DI.
    /// Never throws or weakens the caller's safe denial response.
    /// </summary>
    /// <param name="httpContext">The current HTTP context.</param>
    /// <param name="controllerType">Simple controller class name.</param>
    /// <param name="controllerAction">Controller method name.</param>
    /// <param name="statusCode">HTTP denial status code.</param>
    /// <param name="reasonCode">Bounded kebab-case denial reason code.</param>
    /// <param name="validatedAuthorizedTenantId">Canonical tenant ID only when already authorized.</param>
    /// <param name="ct">Cancellation token.</param>
    internal static Task RecordDenialIfHostedAsync(
        HttpContext? httpContext,
        string controllerType,
        string controllerAction,
        int statusCode,
        string reasonCode,
        string? validatedAuthorizedTenantId = null,
        CancellationToken ct = default) {
        IAdminMutationAuditCoordinator? coordinator = httpContext?.RequestServices?.GetService<IAdminMutationAuditCoordinator>();
        return coordinator is null || httpContext is null
            ? Task.CompletedTask
            : coordinator.RecordDenialAsync(
                httpContext,
                controllerType,
                controllerAction,
                statusCode,
                reasonCode,
                validatedAuthorizedTenantId,
                ct);
    }

    /// <summary>
    /// Classifies an <see cref="AdminOperationResult"/> and its mapped HTTP <see cref="IActionResult"/>
    /// into a closed <see cref="AdminMutationExecutionOutcome"/>.
    /// </summary>
    /// <param name="operationId">The stable audit operation identifier.</param>
    /// <param name="result">The business service result.</param>
    /// <param name="actionResult">The controller's mapped HTTP result.</param>
    /// <param name="isAsyncPending">Whether a successful result represents accepted async work awaiting terminal evidence.</param>
    /// <param name="evidenceReference">Optional bounded authoritative evidence reference.</param>
    /// <returns>A classified execution outcome ready for durable audit terminalization.</returns>
    internal static AdminMutationExecutionOutcome ClassifyOperationResult(
        string operationId,
        AdminOperationResult? result,
        IActionResult actionResult,
        bool isAsyncPending,
        string? evidenceReference) {
        int httpStatus = actionResult is ObjectResult obj && obj.StatusCode.HasValue
            ? obj.StatusCode.Value
            : actionResult is StatusCodeResult statusResult
                ? statusResult.StatusCode
                : StatusCodes.Status200OK;

        if (result is null) {
            return new AdminMutationExecutionOutcome(
                AdminAuditState.Indeterminate,
                AdminAuditReasonCodes.UpstreamAmbiguous,
                evidenceReference,
                new AdminAuditCachedOutcome(false, operationId, "indeterminate", AdminAuditReasonCodes.UpstreamAmbiguous, AdminAuditProblem.IndeterminateDetail, StatusCodes.Status202Accepted),
                actionResult);
        }

        if (string.Equals(result.State, "pending", StringComparison.OrdinalIgnoreCase)) {
            string pendingOpId = !string.IsNullOrWhiteSpace(result.OperationId) ? result.OperationId : operationId;
            return new AdminMutationExecutionOutcome(
                AdminAuditState.Pending,
                AdminAuditReasonCodes.PendingEvidence,
                evidenceReference,
                new AdminAuditCachedOutcome(
                    result.Success,
                    pendingOpId,
                    "pending",
                    string.IsNullOrWhiteSpace(result.ErrorCode) ? null : result.ErrorCode,
                    AdminAuditSanitizer.SanitizeSafeMessage(result.Message, "Operation accepted and pending terminal evidence."),
                    StatusCodes.Status202Accepted),
                actionResult);
        }

        if (result.State == "indeterminate" || IsAmbiguousErrorCode(result.ErrorCode)) {
            return new AdminMutationExecutionOutcome(
                AdminAuditState.Indeterminate,
                AdminAuditReasonCodes.UpstreamAmbiguous,
                evidenceReference,
                new AdminAuditCachedOutcome(false, operationId, "indeterminate", AdminAuditReasonCodes.UpstreamAmbiguous, AdminAuditProblem.IndeterminateDetail, StatusCodes.Status202Accepted),
                actionResult);
        }

        if (result.Success) {
            AdminAuditState targetState = isAsyncPending ? AdminAuditState.Pending : AdminAuditState.Succeeded;
            string reason = isAsyncPending ? AdminAuditReasonCodes.PendingEvidence : AdminAuditReasonCodes.Completed;
            string stateLabel = isAsyncPending ? "pending" : "succeeded";
            string safeMsg = AdminAuditSanitizer.SanitizeSafeMessage(
                result.Message,
                isAsyncPending ? "Operation accepted and awaiting terminal evidence." : "Operation completed.");
            string effectiveOpId = !string.IsNullOrWhiteSpace(result.OperationId) ? result.OperationId : operationId;
            return new AdminMutationExecutionOutcome(
                targetState,
                reason,
                evidenceReference,
                new AdminAuditCachedOutcome(true, effectiveOpId, stateLabel, null, safeMsg, httpStatus),
                actionResult);
        }

        string failureReason = MapFailureReasonCode(result.ErrorCode);
        string safeFailureMessage = AdminAuditSanitizer.SanitizeSafeMessage(result.Message, "The operation failed.");
        string safeErrorCode = string.IsNullOrWhiteSpace(result.ErrorCode) ? failureReason : result.ErrorCode;
        return new AdminMutationExecutionOutcome(
            AdminAuditState.Failed,
            failureReason,
            evidenceReference,
            new AdminAuditCachedOutcome(false, operationId, "failed", safeErrorCode, safeFailureMessage, httpStatus),
            actionResult);
    }

    private static bool IsAmbiguousErrorCode(string? errorCode) {
        if (string.IsNullOrWhiteSpace(errorCode)) {
            return false;
        }

        string normalized = errorCode.Trim();
        return string.Equals(normalized, "TIMEOUT", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "JsonException", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "NULL_RESPONSE", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "UNEXPECTED_STATUS", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "JobEvidenceWriteFailed", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "408", StringComparison.Ordinal)
            || string.Equals(normalized, "504", StringComparison.Ordinal)
            || string.Equals(normalized, "TimeoutException", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "HttpRequestException", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "SocketException", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "IOException", StringComparison.OrdinalIgnoreCase);
    }

    private static string MapFailureReasonCode(string? errorCode)
        => errorCode?.Trim().ToLowerInvariant() switch {
            "notfound" or "404" => AdminAuditReasonCodes.TargetNotFound,
            "conflict" or "409" => AdminAuditReasonCodes.TargetConflict,
            "unauthorized" or "rejectedunauthorized" or "401" or "403" => AdminAuditReasonCodes.ForbiddenPolicy,
            "invalid-request" or "rejectedvalidation" or "400" => AdminAuditReasonCodes.ValidationFailed,
            "unavailable" or "upstreamunavailable" or "502" or "503" => AdminAuditReasonCodes.UpstreamUnavailable,
            _ => AdminAuditReasonCodes.DomainRejected,
        };
}
