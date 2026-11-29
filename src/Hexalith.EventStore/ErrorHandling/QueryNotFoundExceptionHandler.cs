
using System.Text.Json;

using Hexalith.EventStore.Contracts.Problems;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Middleware;
using Hexalith.EventStore.Server.Queries;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.ErrorHandling;

public class QueryNotFoundExceptionHandler(ILogger<QueryNotFoundExceptionHandler> logger) : IExceptionHandler {
    private const string ProblemJsonContentType = "application/problem+json";

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken) {
        ArgumentNullException.ThrowIfNull(httpContext);

        if (exception is not QueryNotFoundException queryFailure) {
            return false;
        }

        string correlationId = httpContext.Items[CorrelationIdMiddleware.HttpContextKey]?.ToString()
            ?? queryFailure.CorrelationId
            ?? "unknown";

        logger.LogWarning(
            "Query not found: CorrelationId={CorrelationId}",
            correlationId);

        // SECURITY: Do NOT include tenant, domain, aggregateId, or actor ID in response body
        var problemDetails = new ProblemDetails {
            Status = StatusCodes.Status404NotFound,
            Title = "Not Found",
            Type = ProblemTypeUris.NotFound,
            Detail = "The requested resource was not found.",
            Instance = httpContext.Request.Path,
            Extensions =
            {
                [GatewayProblemDetailsExtensions.CorrelationId] = correlationId,
                [GatewayProblemDetailsExtensions.ReasonCode] = QueryProblemReasonCodes.ProjectionMissing,
            },
        };

        httpContext.Response.StatusCode = StatusCodes.Status404NotFound;

        await httpContext.Response.WriteAsJsonAsync(problemDetails, (JsonSerializerOptions?)null, ProblemJsonContentType, cancellationToken).ConfigureAwait(false);

        return true;
    }
}
