
using System.Text.Json;

using Hexalith.EventStore.Contracts.Authorization;
using Hexalith.EventStore.Contracts.Problems;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Middleware;
using Hexalith.EventStore.Server.Queries;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.ErrorHandling;

public class QueryExecutionFailedExceptionHandler(ILogger<QueryExecutionFailedExceptionHandler> logger) : IExceptionHandler {
    private const string ProblemJsonContentType = "application/problem+json";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken) {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is not QueryExecutionFailedException queryFailure) {
            return false;
        }

        string correlationId = httpContext.Items[CorrelationIdMiddleware.HttpContextKey]?.ToString()
            ?? queryFailure.CorrelationId;

        int statusCode = queryFailure.StatusCode is StatusCodes.Status400BadRequest
            or StatusCodes.Status403Forbidden
            or StatusCodes.Status404NotFound
            or StatusCodes.Status501NotImplemented
            ? queryFailure.StatusCode
            : StatusCodes.Status500InternalServerError;

        logger.LogWarning(
            "Query failed with mapped HTTP status: CorrelationId={CorrelationId}, Tenant={Tenant}, Domain={Domain}, AggregateId={AggregateId}, QueryType={QueryType}, StatusCode={StatusCode}",
            correlationId,
            queryFailure.Tenant,
            queryFailure.Domain,
            queryFailure.AggregateId,
            queryFailure.QueryType,
            statusCode);

        string reasonCode = GetSafeReasonCode(statusCode, queryFailure.ReasonCode);
        string detail = QueryAdapterFailureClassifier.GetSafeDetail(
            statusCode, reasonCode, queryFailure.AdapterFailureReason);

        var problemDetails = new ProblemDetails {
            Status = statusCode,
            Title = GetTitle(statusCode),
            Type = GetProblemTypeUri(statusCode),
            Detail = detail,
            Instance = httpContext.Request.Path,
            Extensions =
            {
                [GatewayProblemDetailsExtensions.CorrelationId] = correlationId,
                [GatewayProblemDetailsExtensions.ReasonCode] = reasonCode,
            },
        };

        if (statusCode == StatusCodes.Status500InternalServerError) {
            problemDetails.Extensions[GatewayProblemDetailsExtensions.RetryAfter] = "30";
            problemDetails.Extensions[GatewayProblemDetailsExtensions.Degradation] = "projection-query-unavailable";
            problemDetails.Extensions[GatewayProblemDetailsExtensions.Reason] =
                "Projection query could not be completed safely. Retry after the advised interval.";
            httpContext.Response.Headers.RetryAfter = "30";
        }

        if (statusCode == StatusCodes.Status403Forbidden) {
            problemDetails.Extensions[GatewayProblemDetailsExtensions.TenantId] = queryFailure.Tenant;
        }

        if (reasonCode == QueryProblemReasonCodes.InvalidPage)
        {
            problemDetails.Extensions[GatewayProblemDetailsExtensions.Reason] = queryFailure.AdapterFailureReason == QueryAdapterFailureReason.InvalidPage
                ? QueryAdapterFailureReason.InvalidPage
                : QueryAdapterFailureReason.InvalidCursor;
        }

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, (JsonSerializerOptions?)null, ProblemJsonContentType, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private static string GetTitle(int statusCode)
        => statusCode switch {
            StatusCodes.Status400BadRequest => "Bad Request",
            StatusCodes.Status403Forbidden => "Forbidden",
            StatusCodes.Status404NotFound => "Not Found",
            StatusCodes.Status501NotImplemented => "Not Implemented",
            _ => "Query Failed",
        };

    private static string GetProblemTypeUri(int statusCode)
        => statusCode switch {
            StatusCodes.Status400BadRequest => ProblemTypeUris.BadRequest,
            StatusCodes.Status403Forbidden => ProblemTypeUris.Forbidden,
            StatusCodes.Status404NotFound => ProblemTypeUris.NotFound,
            StatusCodes.Status501NotImplemented => ProblemTypeUris.NotImplemented,
            _ => ProblemTypeUris.InternalServerError,
        };

    private static string GetSafeReasonCode(int statusCode, string? reasonCode)
        => (statusCode, reasonCode) switch {
            (StatusCodes.Status400BadRequest, QueryProblemReasonCodes.InvalidPage
                or QueryProblemReasonCodes.ProjectionStale
                or QueryProblemReasonCodes.UnsupportedFilter
                or QueryProblemReasonCodes.UnsupportedSearch
                or QueryProblemReasonCodes.UnsupportedOrder) => reasonCode,
            (StatusCodes.Status400BadRequest, _) => QueryProblemReasonCodes.MalformedRequest,
            (StatusCodes.Status403Forbidden, _) => AuthorizationFailureReasonExtensions.InsufficientPermission,
            (StatusCodes.Status404NotFound, _) => QueryProblemReasonCodes.ProjectionMissing,
            (StatusCodes.Status500InternalServerError, QueryProblemReasonCodes.MalformedProjectionResponse) => reasonCode,
            (StatusCodes.Status501NotImplemented, _) => QueryProblemReasonCodes.NotImplemented,
            _ => QueryProblemReasonCodes.InternalError,
        };
}
