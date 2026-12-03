using System.Text.Json;

using Hexalith.EventStore.Contracts.Problems;
using Hexalith.EventStore.Middleware;
using Hexalith.EventStore.Server.Commands;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.ErrorHandling;

/// <summary>Surfaces an owner refusal as a nonretryable problem, without a command receipt.</summary>
internal sealed class OwnerCommandRefusedExceptionHandler : IExceptionHandler
{
    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not OwnerCommandRefusedException refusal)
            return false;

        var problem = new ProblemDetails
        {
            Type = ProblemTypeUris.OwnerCommandRefused,
            Title = "Command execution unavailable.",
            Status = StatusCodes.Status503ServiceUnavailable,
            Detail = refusal.Message,
            Instance = httpContext.Request.Path,
            Extensions =
            {
                [GatewayProblemDetailsExtensions.CorrelationId] =
                    httpContext.Items[CorrelationIdMiddleware.HttpContextKey]?.ToString() ?? refusal.CorrelationId,
                [GatewayProblemDetailsExtensions.Code] = refusal.Code,
                [GatewayProblemDetailsExtensions.ReasonCode] = refusal.Code,
                [GatewayProblemDetailsExtensions.Category] = "service_unavailable",
                [GatewayProblemDetailsExtensions.Retryable] = false,
                [GatewayProblemDetailsExtensions.ClientAction] = "none",
            },
        };
        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await httpContext.Response.WriteAsJsonAsync(problem, (JsonSerializerOptions?)null,
            "application/problem+json", cancellationToken).ConfigureAwait(false);
        return true;
    }
}
