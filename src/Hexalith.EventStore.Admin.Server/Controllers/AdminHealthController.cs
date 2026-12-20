using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Dapr;
using Hexalith.EventStore.Admin.Abstractions.Models.Health;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Admin.Server.Configuration;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Admin.Server.Controllers;

/// <summary>
/// REST API controller for querying system health and DAPR component status.
/// Global aggregate metrics require the explicit cataloged Admin read scope.
/// </summary>
[Hexalith.EventStore.Contracts.Routing.EventStoreTechnicalHttpController]
[ApiController]
[Authorize(Policy = "EventStoreHuman")]
[Authorize(Policy = AdminAuthorizationPolicies.ReadOnly)]
[Route("api/v1/admin/health")]
[Tags("Admin - Health")]
public class AdminHealthController(
    IHealthQueryService healthQueryService,
    ILogger<AdminHealthController> logger,
    IOptions<AdminServerOptions>? options = null) : ControllerBase {
    private readonly AdminServerOptions _options = options?.Value ?? new AdminServerOptions();
    /// <summary>
    /// Gets the overall system health report.
    /// </summary>
    [HttpGet]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(SystemHealthReport), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetSystemHealth(CancellationToken ct = default) {
        try {
            SystemHealthReport result = await healthQueryService
                .GetSystemHealthAsync(ct)
                .ConfigureAwait(false);
            return Ok(result);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetSystemHealth), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetSystemHealth), ex);
        }
    }

    /// <summary>
    /// Gets the health status of all DAPR components.
    /// </summary>
    [HttpGet("dapr")]
    [ProducesResponseType(typeof(IReadOnlyList<DaprComponentHealth>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetDaprComponentStatus(CancellationToken ct = default) {
        try {
            IReadOnlyList<DaprComponentHealth> result = await healthQueryService
                .GetDaprComponentStatusAsync(ct)
                .ConfigureAwait(false);
            return Ok(result);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetDaprComponentStatus), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetDaprComponentStatus), ex);
        }
    }

    /// <summary>
    /// Gets DAPR component health history for a time range, or returns typed HTTP 501 when
    /// health history collection is disabled.
    /// </summary>
    [HttpGet("dapr/history")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(DaprComponentHealthTimeline), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status501NotImplemented)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetComponentHealthHistoryAsync(
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery] string? component = null,
        CancellationToken ct = default) {
        if (!AdminDeferredOperationResult.TryReadOptionalQueryParameter(HttpContext, "from", null, out _)
            || !AdminDeferredOperationResult.TryReadOptionalQueryParameter(HttpContext, "to", null, out _)) {
            return AdminDeferredOperationResult.BadRequest(HttpContext, "Invalid time range", "Specify each time bound once or omit it.");
        }

        DateTimeOffset effectiveFrom = from ?? DateTimeOffset.UtcNow.AddHours(-24);
        DateTimeOffset effectiveTo = to ?? DateTimeOffset.UtcNow;

        if (effectiveFrom > effectiveTo) {
            return AdminDeferredOperationResult.BadRequest(
                HttpContext,
                "Invalid time range",
                "'from' must be earlier than 'to'.");
        }

        if ((effectiveTo - effectiveFrom).TotalDays > 7) {
            return AdminDeferredOperationResult.BadRequest(
                HttpContext,
                "Time range too large",
                "Maximum queryable range is 7 days.");
        }

        if (!AdminDeferredOperationResult.TryReadOptionalQueryParameter(HttpContext, "component", component, out string? rawComponent)
            || !AdminDeferredOperationResult.IsValidOptionalComponentName(rawComponent)) {
            return AdminDeferredOperationResult.BadRequest(
                HttpContext,
                "Invalid component filter",
                "Component filter must be 1 to 128 ASCII letters, digits, dots, hyphens, or underscores.");
        }

        if (!_options.HealthHistoryEnabled) {
            return AdminDeferredOperationResult.Create(
                HttpContext,
                DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.HealthHistory));
        }

        try {
            DaprComponentHealthTimeline timeline = await healthQueryService
                .GetComponentHealthHistoryAsync(effectiveFrom, effectiveTo, rawComponent, ct)
                .ConfigureAwait(false);
            return Ok(timeline);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetComponentHealthHistoryAsync), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetComponentHealthHistoryAsync), ex);
        }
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
        string correlationId = AdminAuthorizationDenial.EnsureCorrelationId(HttpContext);
        return new ObjectResult(new ProblemDetails {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = HttpContext.Request.Path,
            Extensions = { ["correlationId"] = correlationId },
        }) { StatusCode = statusCode };
    }
}
