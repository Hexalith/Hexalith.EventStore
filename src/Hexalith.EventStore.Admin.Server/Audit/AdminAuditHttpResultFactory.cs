using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Server.Authorization;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Constructs support-safe HTTP responses and attaches canonical audit response headers
/// for Admin mutation audit admission, convergence, conflict, outage, and ambiguity outcomes.
/// </summary>
internal static class AdminAuditHttpResultFactory {
    /// <summary>Attaches standard Admin audit attribution headers to the HTTP response.</summary>
    /// <param name="context">The current HTTP context.</param>
    /// <param name="auditId">The durable audit record identifier.</param>
    /// <param name="operationId">The stable operation identifier.</param>
    /// <param name="state">The current audit lifecycle state.</param>
    internal static void AttachAuditHeaders(HttpContext context, string auditId, string operationId, AdminAuditState state) {
        ArgumentNullException.ThrowIfNull(context);
        context.Response.Headers[AdminAuditHeaders.AuditId] = auditId;
        context.Response.Headers[AdminAuditHeaders.OperationId] = operationId;
        context.Response.Headers[AdminAuditHeaders.AuditState] = ToStateLabel(state);
    }

    /// <summary>Creates a fail-closed HTTP 503 response when preflight audit persistence or readback fails.</summary>
    /// <param name="context">The current HTTP context.</param>
    /// <param name="actionName">The canonical action name.</param>
    /// <param name="reasonCode">The bounded reason code.</param>
    /// <returns>A support-safe HTTP 503 <see cref="ObjectResult"/>.</returns>
    internal static ObjectResult CreateAuditUnavailableResult(HttpContext context, string actionName, string reasonCode) {
        ArgumentNullException.ThrowIfNull(context);
        string correlationId = AdminAuthorizationDenial.EnsureUlidCorrelationId(context);
        context.Response.Headers.RetryAfter = "5";
        var problem = new ProblemDetails {
            Type = AdminAuditProblem.TypeUriUnavailable,
            Title = "Service Unavailable",
            Status = StatusCodes.Status503ServiceUnavailable,
            Detail = AdminAuditProblem.UnavailableDetail,
            Instance = context.Request.Path,
            Extensions = {
                [AdminAuditProblem.ExtensionCorrelationId] = correlationId,
                [AdminAuditProblem.ExtensionReasonCode] = reasonCode,
                [AdminAuditProblem.ExtensionAction] = actionName,
            },
        };

        return new ObjectResult(problem) {
            StatusCode = StatusCodes.Status503ServiceUnavailable,
            ContentTypes = { "application/problem+json" },
        };
    }

    /// <summary>Creates a bounded HTTP 400 validation error without echoing caller input.</summary>
    /// <param name="context">The current HTTP context.</param>
    /// <param name="detail">A static support-safe validation detail message.</param>
    /// <param name="reasonCode">The bounded reason code.</param>
    /// <returns>A support-safe HTTP 400 <see cref="ObjectResult"/>.</returns>
    internal static ObjectResult CreateBadRequestResult(HttpContext context, string detail, string reasonCode = AdminAuditReasonCodes.ValidationFailed) {
        ArgumentNullException.ThrowIfNull(context);
        string correlationId = AdminAuthorizationDenial.EnsureUlidCorrelationId(context);
        var problem = new ProblemDetails {
            Type = AdminAuditProblem.TypeUriValidation,
            Title = "Bad Request",
            Status = StatusCodes.Status400BadRequest,
            Detail = detail,
            Instance = context.Request.Path,
            Extensions = {
                [AdminAuditProblem.ExtensionCorrelationId] = correlationId,
                [AdminAuditProblem.ExtensionReasonCode] = reasonCode,
            },
        };

        return new ObjectResult(problem) {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = { "application/problem+json" },
        };
    }

    /// <summary>Creates an HTTP 409 Conflict response when an operation identity is reused for a different action or target.</summary>
    /// <param name="context">The current HTTP context.</param>
    /// <param name="operationId">The conflicting stable operation identifier.</param>
    /// <param name="conflictAuditId">Optional audit identifier of the recorded conflict event.</param>
    /// <returns>A support-safe HTTP 409 <see cref="ObjectResult"/>.</returns>
    internal static ObjectResult CreateOperationConflictResult(
        HttpContext context,
        string operationId,
        string? conflictAuditId) {
        ArgumentNullException.ThrowIfNull(context);
        string correlationId = AdminAuthorizationDenial.EnsureUlidCorrelationId(context);
        var problem = new ProblemDetails {
            Type = AdminAuditProblem.TypeUriConflict,
            Title = "Operation Identity Conflict",
            Status = StatusCodes.Status409Conflict,
            Detail = AdminAuditProblem.ConflictDetail,
            Instance = context.Request.Path,
            Extensions = {
                [AdminAuditProblem.ExtensionCorrelationId] = correlationId,
                [AdminAuditProblem.ExtensionReasonCode] = AdminAuditReasonCodes.OperationIdentityConflict,
                [AdminAuditProblem.ExtensionOperationId] = operationId,
            },
        };

        if (!string.IsNullOrWhiteSpace(conflictAuditId)) {
            problem.Extensions[AdminAuditProblem.ExtensionAuditId] = conflictAuditId;
        }

        return new ObjectResult(problem) {
            StatusCode = StatusCodes.Status409Conflict,
            ContentTypes = { "application/problem+json" },
        };
    }

    /// <summary>
    /// Creates an honest HTTP 202 Accepted indeterminate response for post-side-effect audit or upstream ambiguity
    /// so callers never mistake unproven execution for confirmed success.
    /// </summary>
    /// <param name="context">The current HTTP context.</param>
    /// <param name="auditId">The durable audit record identifier.</param>
    /// <param name="operationId">The stable operation identifier.</param>
    /// <param name="reasonCode">The bounded reason code.</param>
    /// <returns>An HTTP 202 <see cref="ObjectResult"/> carrying <see cref="AdminOperationResult"/>.</returns>
    internal static ObjectResult CreateIndeterminateResult(
        HttpContext context,
        string auditId,
        string operationId,
        string reasonCode) {
        ArgumentNullException.ThrowIfNull(context);
        _ = AdminAuthorizationDenial.EnsureUlidCorrelationId(context);
        AttachAuditHeaders(context, auditId, operationId, AdminAuditState.Indeterminate);

        AdminOperationResult payload = new(
            Success: false,
            OperationId: operationId,
            Message: AdminAuditProblem.IndeterminateDetail,
            ErrorCode: reasonCode) {
            State = "indeterminate",
            AuditId = auditId,
        };

        return new ObjectResult(payload) { StatusCode = StatusCodes.Status202Accepted };
    }

    /// <summary>
    /// Creates a converged response from an existing read-back-proven audit record without re-executing business work.
    /// </summary>
    /// <param name="context">The current HTTP context.</param>
    /// <param name="record">The persisted audit record.</param>
    /// <returns>The converged HTTP <see cref="IActionResult"/>.</returns>
    internal static IActionResult CreateConvergedResult(HttpContext context, AdminAuditRecord record) {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(record);

        string correlationId = AdminAuthorizationDenial.EnsureUlidCorrelationId(context);
        AttachAuditHeaders(context, record.AuditId, record.OperationId, record.State);

        if (record.State == AdminAuditState.Indeterminate) {
            return CreateIndeterminateResult(context, record.AuditId, record.OperationId, record.ReasonCode);
        }

        if (record.State == AdminAuditState.Accepted) {
            AdminOperationResult acceptedPayload = new(
                Success: false,
                OperationId: record.OperationId,
                Message: "Operation is already admitted and in progress.",
                ErrorCode: null) {
                State = "accepted",
                AuditId = record.AuditId,
            };
            return new ObjectResult(acceptedPayload) { StatusCode = StatusCodes.Status202Accepted };
        }

        if (record.CachedOutcome is { } cached) {
            if (cached.HttpStatusCode is StatusCodes.Status200OK or StatusCodes.Status202Accepted) {
                AdminOperationResult opResult = new(
                    cached.Success,
                    cached.OperationId,
                    cached.SafeMessage,
                    cached.ErrorCode) {
                    State = cached.State ?? ToStateLabel(record.State),
                    AuditId = record.AuditId,
                };
                return new ObjectResult(opResult) { StatusCode = cached.HttpStatusCode };
            }

            if (cached.HttpStatusCode == StatusCodes.Status422UnprocessableEntity && cached.State == "failed") {
                AdminOperationResult failedOp = new(
                    false,
                    cached.OperationId,
                    cached.SafeMessage ?? "The operation failed.",
                    cached.ErrorCode ?? record.ReasonCode) {
                    State = "failed",
                    AuditId = record.AuditId,
                };
                return new ObjectResult(failedOp) { StatusCode = cached.HttpStatusCode };
            }

            var cachedProblem = new ProblemDetails {
                Status = cached.HttpStatusCode,
                Title = GetTitleForStatus(cached.HttpStatusCode),
                Detail = cached.SafeMessage ?? "The operation did not succeed.",
                Instance = context.Request.Path,
                Extensions = {
                    [AdminAuditProblem.ExtensionCorrelationId] = correlationId,
                    [AdminAuditProblem.ExtensionAuditId] = record.AuditId,
                    [AdminAuditProblem.ExtensionOperationId] = record.OperationId,
                    [AdminAuditProblem.ExtensionAuditState] = ToStateLabel(record.State),
                    [AdminAuditProblem.ExtensionReasonCode] = record.ReasonCode,
                },
            };
            return new ObjectResult(cachedProblem) {
                StatusCode = cached.HttpStatusCode,
                ContentTypes = { "application/problem+json" },
            };
        }

        if (record.State == AdminAuditState.Pending) {
            AdminOperationResult pendingPayload = new(
                Success: true,
                OperationId: record.OperationId,
                Message: "Operation was accepted and awaits terminal evidence.",
                ErrorCode: null) {
                State = "pending",
                AuditId = record.AuditId,
            };
            return new ObjectResult(pendingPayload) { StatusCode = StatusCodes.Status202Accepted };
        }

        if (record.State == AdminAuditState.Succeeded) {
            AdminOperationResult succeededPayload = new(
                Success: true,
                OperationId: record.OperationId,
                Message: "Operation completed.",
                ErrorCode: null) {
                State = "succeeded",
                AuditId = record.AuditId,
            };
            return new ObjectResult(succeededPayload) { StatusCode = StatusCodes.Status200OK };
        }

        int fallbackStatus = record.State == AdminAuditState.Cancelled
            ? StatusCodes.Status200OK
            : StatusCodes.Status422UnprocessableEntity;
        var problem = new ProblemDetails {
            Status = fallbackStatus,
            Title = GetTitleForStatus(fallbackStatus),
            Detail = record.State == AdminAuditState.Cancelled
                ? "The operation was cancelled."
                : "The operation failed.",
            Instance = context.Request.Path,
            Extensions = {
                [AdminAuditProblem.ExtensionCorrelationId] = correlationId,
                [AdminAuditProblem.ExtensionAuditId] = record.AuditId,
                [AdminAuditProblem.ExtensionOperationId] = record.OperationId,
                [AdminAuditProblem.ExtensionAuditState] = ToStateLabel(record.State),
                [AdminAuditProblem.ExtensionReasonCode] = record.ReasonCode,
            },
        };
        return new ObjectResult(problem) {
            StatusCode = fallbackStatus,
            ContentTypes = { "application/problem+json" },
        };
    }

    /// <summary>
    /// Enriches an action result with durable audit metadata when the payload is an <see cref="AdminOperationResult"/>
    /// or <see cref="ProblemDetails"/>.
    /// </summary>
    /// <param name="context">The current HTTP context.</param>
    /// <param name="record">The read-back-proven audit record.</param>
    /// <param name="actionResult">The controller's mapped action result.</param>
    /// <returns>The enriched action result.</returns>
    internal static IActionResult EnrichResult(HttpContext context, AdminAuditRecord record, IActionResult actionResult) {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(actionResult);

        AttachAuditHeaders(context, record.AuditId, record.OperationId, record.State);

        if (actionResult is ObjectResult objectResult) {
            if (objectResult.Value is AdminOperationResult opResult) {
                AdminOperationResult enriched = opResult with {
                    AuditId = record.AuditId,
                    State = opResult.State ?? ToStateLabel(record.State),
                };
                return new ObjectResult(enriched) { StatusCode = objectResult.StatusCode };
            }

            if (objectResult.Value is ProblemDetails problem) {
                // Preserve domain-specific auditId extension (e.g. RestoredBackupAdmissionProblem / CryptoShreddingWorkflowProblem)
                // when already populated; X-Admin-Audit-ID response header always carries record.AuditId.
                _ = problem.Extensions.TryAdd(AdminAuditProblem.ExtensionAuditId, record.AuditId);
                _ = problem.Extensions.TryAdd(AdminAuditProblem.ExtensionOperationId, record.OperationId);
                problem.Extensions[AdminAuditProblem.ExtensionAuditState] = ToStateLabel(record.State);
                _ = problem.Extensions.TryAdd(AdminAuditProblem.ExtensionReasonCode, record.ReasonCode);
            }
        }

        return actionResult;
    }

    /// <summary>Converts an <see cref="AdminAuditState"/> to its canonical lowercase wire label.</summary>
    /// <param name="state">The audit state.</param>
    /// <returns>The lowercase state label.</returns>
    internal static string ToStateLabel(AdminAuditState state)
        => state switch {
            AdminAuditState.Accepted => "accepted",
            AdminAuditState.Pending => "pending",
            AdminAuditState.Succeeded => "succeeded",
            AdminAuditState.Failed => "failed",
            AdminAuditState.Cancelled => "cancelled",
            AdminAuditState.Indeterminate => "indeterminate",
            AdminAuditState.Denied => "denied",
            _ => "indeterminate",
        };

    private static string GetTitleForStatus(int statusCode)
        => statusCode switch {
            StatusCodes.Status400BadRequest => "Bad Request",
            StatusCodes.Status401Unauthorized => "Unauthorized",
            StatusCodes.Status403Forbidden => "Forbidden",
            StatusCodes.Status404NotFound => "Not Found",
            StatusCodes.Status409Conflict => "Conflict",
            StatusCodes.Status422UnprocessableEntity => "Operation Failed",
            StatusCodes.Status503ServiceUnavailable => "Service Unavailable",
            StatusCodes.Status504GatewayTimeout => "Operation Timed Out",
            _ => "Operation Result",
        };
}
