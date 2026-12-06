using Hexalith.EventStore.Admin.Abstractions.Models.Commands;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Services;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Routing;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Hexalith.EventStore.Admin.Server.Controllers;

/// <summary>
/// REST API controller for browsing and inspecting event streams.
/// </summary>
[Hexalith.EventStore.Contracts.Routing.EventStoreTechnicalHttpController]
[ApiController]
[Authorize(Policy = "EventStoreHuman")]
[Authorize(Policy = AdminAuthorizationPolicies.ReadOnly)]
[Route("api/v1/admin/streams")]
[Tags("Admin - Streams")]
public class AdminStreamsController(
    IStreamQueryService streamQueryService,
    ILogger<AdminStreamsController> logger) : ControllerBase {

    /// <summary>
    /// Performs a binary search through event history to find the exact event where aggregate state diverged.
    /// </summary>
    [HttpGet("{tenantId}/{domain}/{aggregateId}/bisect")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(BisectResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> BisectAggregateStateAsync(
        string tenantId,
        string domain,
        string aggregateId,
        [FromQuery] long good,
        [FromQuery] long bad,
        [FromQuery] string? fields,
        CancellationToken ct = default) {
        if (good < 0) {
            return CreateProblemResult(StatusCodes.Status400BadRequest, "Bad Request", "Parameter 'good' must be >= 0.");
        }

        if (bad <= 0) {
            return CreateProblemResult(StatusCodes.Status400BadRequest, "Bad Request", "Parameter 'bad' must be > 0.");
        }

        if (good >= bad) {
            return CreateProblemResult(StatusCodes.Status400BadRequest, "Bad Request", "Parameter 'good' must be less than 'bad'.");
        }

        IReadOnlyList<string>? fieldPaths = string.IsNullOrWhiteSpace(fields)
            ? null
            : fields.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        try {
            BisectResult result = await streamQueryService
                .BisectAsync(tenantId, domain, aggregateId, good, bad, fieldPaths, ct)
                .ConfigureAwait(false);
            return result is null
                ? CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", "Stream not found.")
                : Ok(result);
        }
        catch (ArgumentException ex) {
            return CreateProblemResult(StatusCodes.Status400BadRequest, "Bad Request", ex.Message);
        }
        catch (AdminUpstreamProblemException ex) {
            return UpstreamProblem(ex);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(BisectAggregateStateAsync), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(BisectAggregateStateAsync), ex);
        }
    }

    /// <summary>
    /// Diffs aggregate state between two sequence positions.
    /// </summary>
    [HttpGet("{tenantId}/{domain}/{aggregateId}/diff")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(AggregateStateDiff), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> DiffAggregateStateAsync(
        string tenantId,
        string domain,
        string aggregateId,
        [FromQuery] long fromSequence,
        [FromQuery] long toSequence,
        CancellationToken ct = default) {
        try {
            AggregateStateDiff result = await streamQueryService
                .DiffAggregateStateAsync(tenantId, domain, aggregateId, fromSequence, toSequence, ct)
                .ConfigureAwait(false);
            return result is null
                ? CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", "Aggregate state not found for the specified range.")
                : Ok(result);
        }
        catch (KeyNotFoundException) {
            return CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", "Aggregate state diff not found for the specified range.");
        }
        catch (ArgumentException ex) {
            return CreateProblemResult(StatusCodes.Status400BadRequest, "Bad Request", ex.Message);
        }
        catch (AdminUpstreamProblemException ex) {
            return UpstreamProblem(ex);
        }
        catch (HttpRequestException ex) when (TryMapUpstreamStatus(ex, out IActionResult? mapped)) {
            return mapped!;
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(DiffAggregateStateAsync), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(DiffAggregateStateAsync), ex);
        }
    }

    /// <summary>
    /// Gets per-field blame (provenance) for an aggregate's state.
    /// </summary>
    [HttpGet("{tenantId}/{domain}/{aggregateId}/blame")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(AggregateBlameView), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetAggregateBlameAsync(
        string tenantId,
        string domain,
        string aggregateId,
        [FromQuery] long? at,
        CancellationToken ct = default) {
        if (at.HasValue && at.Value < 1) {
            return CreateProblemResult(StatusCodes.Status400BadRequest, "Bad Request", "Parameter 'at' must be >= 1 when provided.");
        }

        try {
            AggregateBlameView result = await streamQueryService
                .GetAggregateBlameAsync(tenantId, domain, aggregateId, at, ct)
                .ConfigureAwait(false);
            return result is null
                ? CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", "Stream not found.")
                : Ok(result);
        }
        catch (AdminUpstreamProblemException ex) {
            return UpstreamProblem(ex);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetAggregateBlameAsync), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetAggregateBlameAsync), ex);
        }
    }

    /// <summary>
    /// Gets the aggregate state at a specific sequence position.
    /// </summary>
    [HttpGet("{tenantId}/{domain}/{aggregateId}/state")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(AggregateStateSnapshot), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetAggregateStateAsync(
        string tenantId,
        string domain,
        string aggregateId,
        [FromQuery] long sequenceNumber,
        CancellationToken ct = default) {
        try {
            AggregateStateSnapshot result = await streamQueryService
                .GetAggregateStateAtPositionAsync(tenantId, domain, aggregateId, sequenceNumber, ct)
                .ConfigureAwait(false);
            return result is null
                ? CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", "Aggregate state not found at the specified position.")
                : Ok(result);
        }
        catch (KeyNotFoundException) {
            return CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", "Aggregate state not found at the specified position.");
        }
        catch (ArgumentException ex) {
            return CreateProblemResult(StatusCodes.Status400BadRequest, "Bad Request", ex.Message);
        }
        catch (AdminUpstreamProblemException ex) {
            return UpstreamProblem(ex);
        }
        catch (HttpRequestException ex) when (TryMapUpstreamStatus(ex, out IActionResult? mapped)) {
            return mapped!;
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetAggregateStateAsync), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetAggregateStateAsync), ex);
        }
    }

    /// <summary>
    /// Gets detailed information about a single event.
    /// </summary>
    [HttpGet("{tenantId}/{domain}/{aggregateId}/events/{sequenceNumber:long}")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(EventDetail), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetEventDetailAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long sequenceNumber,
        CancellationToken ct = default) {
        if (sequenceNumber <= 0) {
            return CreateProblemResult(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                "Parameter 'sequenceNumber' must be >= 1.");
        }

        try {
            EventDetail result = await streamQueryService
                .GetEventDetailAsync(tenantId, domain, aggregateId, sequenceNumber, ct)
                .ConfigureAwait(false);
            return result is null
                ? CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", "Event not found.")
                : Ok(result);
        }
        catch (KeyNotFoundException) {
            return CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", "Event not found.");
        }
        catch (ArgumentException ex) {
            return CreateProblemResult(StatusCodes.Status400BadRequest, "Bad Request", ex.Message);
        }
        catch (AdminUpstreamProblemException ex) {
            return UpstreamProblem(ex);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetEventDetailAsync), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetEventDetailAsync), ex);
        }
    }

    /// <summary>
    /// Gets a single step-through debugging frame combining event metadata, aggregate state,
    /// and field changes at the specified sequence position.
    /// </summary>
    [HttpGet("{tenantId}/{domain}/{aggregateId}/step")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(EventStepFrame), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetEventStepFrameAsync(
        string tenantId,
        string domain,
        string aggregateId,
        [FromQuery] long at,
        CancellationToken ct = default) {
        if (at < 1) {
            return CreateProblemResult(StatusCodes.Status400BadRequest, "Bad Request", "Parameter 'at' must be >= 1.");
        }

        try {
            EventStepFrame result = await streamQueryService
                .GetEventStepFrameAsync(tenantId, domain, aggregateId, at, ct)
                .ConfigureAwait(false);
            return result is null
                ? CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", "Stream not found.")
                : Ok(result);
        }
        catch (ArgumentException ex) {
            return CreateProblemResult(StatusCodes.Status400BadRequest, "Bad Request", ex.Message);
        }
        catch (AdminUpstreamProblemException ex) {
            return UpstreamProblem(ex);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetEventStepFrameAsync), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetEventStepFrameAsync), ex);
        }
    }

    /// <summary>
    /// Gets recent commands across all streams, optionally filtered by tenant, status, and command type.
    /// </summary>
    [HttpGet("commands")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(PagedResult<CommandSummary>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetRecentCommandsAsync(
        [FromQuery] string? tenantId,
        [FromQuery] string? status,
        [FromQuery] string? commandType,
        [FromQuery] int count = 1000,
        CancellationToken ct = default) {
        try {
            if (!TryResolveTenantScope(tenantId, out string? effectiveTenantId))
                return AdminAuthorizationDenial.Forbidden(HttpContext);
            int boundedCount = Math.Clamp(count, 1, 1000);
            PagedResult<CommandSummary> result = await streamQueryService
                .GetRecentCommandsAsync(effectiveTenantId, status, commandType, boundedCount, ct)
                .ConfigureAwait(false);
            return Ok(result);
        }
        catch (AdminUpstreamProblemException ex) {
            return UpstreamProblem(ex);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetRecentCommandsAsync), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetRecentCommandsAsync), ex);
        }
    }

    /// <summary>
    /// Gets recently active streams, optionally filtered by tenant and domain.
    /// </summary>
    [HttpGet("GetRecentlyActiveStreams")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(PagedResult<StreamSummary>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetRecentlyActiveStreamsAsync(
        [FromQuery] string? tenantId,
        [FromQuery] string? domain,
        [FromQuery] int count = 1000,
        CancellationToken ct = default) {
        try {
            if (!TryResolveTenantScope(tenantId, out string? effectiveTenantId))
                return AdminAuthorizationDenial.Forbidden(HttpContext);
            PagedResult<StreamSummary> result = await streamQueryService
                .GetRecentlyActiveStreamsAsync(effectiveTenantId, domain, count, ct)
                .ConfigureAwait(false);
            return Ok(result);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetRecentlyActiveStreamsAsync), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetRecentlyActiveStreamsAsync), ex);
        }
    }

    /// <summary>
    /// Gets the timeline of commands, events, and queries for a specific stream.
    /// </summary>
    [HttpGet("{tenantId}/{domain}/{aggregateId}/timeline")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(PagedResult<TimelineEntry>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetStreamTimelineAsync(
        string tenantId,
        string domain,
        string aggregateId,
        [FromQuery] long? fromSequence,
        [FromQuery] long? toSequence,
        [FromQuery] int count = 100,
        CancellationToken ct = default) {
        try {
            PagedResult<TimelineEntry> result = await streamQueryService
                .GetStreamTimelineAsync(tenantId, domain, aggregateId, fromSequence, toSequence, count, ct)
                .ConfigureAwait(false);
            return Ok(result);
        }
        catch (AdminUpstreamProblemException ex) {
            return UpstreamProblem(ex);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetStreamTimelineAsync), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetStreamTimelineAsync), ex);
        }
    }

    /// <summary>
    /// Executes a command in sandbox (dry-run) mode against reconstructed aggregate state.
    /// No events are persisted — the domain service Handle method is invoked to show what would happen.
    /// </summary>
    [HttpPost("{tenantId}/{domain}/{aggregateId}/sandbox")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [RequestSizeLimit(AdminRequestSizeLimits.OrdinaryJsonBody)]
    [ProducesResponseType(typeof(SandboxResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SandboxCommandAsync(
        string tenantId,
        string domain,
        string aggregateId,
        [FromBody] SandboxCommandRequest request,
        CancellationToken ct = default) {
        if (request is null) {
            return CreateProblemResult(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                "Request body is required.");
        }

        if (string.IsNullOrWhiteSpace(request.CommandType)) {
            return CreateProblemResult(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                "CommandType is required.");
        }

        try {
            SandboxResult? result = await streamQueryService
                .SandboxCommandAsync(tenantId, domain, aggregateId, request, ct)
                .ConfigureAwait(false);
            return result is null
                ? CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", "Stream not found.")
                : Ok(result);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(SandboxCommandAsync), ex);
        }
        catch (AdminUpstreamProblemException ex) {
            return UpstreamProblem(ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(SandboxCommandAsync), ex);
        }
    }

    /// <summary>
    /// Traces the causation chain starting from a specific event.
    /// </summary>
    [HttpGet("{tenantId}/{domain}/{aggregateId}/causation")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(CausationChain), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> TraceCausationChainAsync(
        string tenantId,
        string domain,
        string aggregateId,
        [FromQuery] long sequenceNumber,
        CancellationToken ct = default) {
        try {
            CausationChain result = await streamQueryService
                .TraceCausationChainAsync(tenantId, domain, aggregateId, sequenceNumber, ct)
                .ConfigureAwait(false);
            return result is null
                ? CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", "Causation chain not found.")
                : Ok(result);
        }
        catch (KeyNotFoundException) {
            return CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", "Causation chain not found.");
        }
        catch (ArgumentException ex) {
            return CreateProblemResult(StatusCodes.Status400BadRequest, "Bad Request", ex.Message);
        }
        catch (AdminUpstreamProblemException ex) {
            return UpstreamProblem(ex);
        }
        catch (HttpRequestException ex) when (TryMapUpstreamStatus(ex, out IActionResult? mapped)) {
            return mapped!;
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(TraceCausationChainAsync), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(TraceCausationChainAsync), ex);
        }
    }

    private static bool IsServiceUnavailable(Exception ex)
        => ex is TimeoutException
            || (ex is HttpRequestException http && IsTransportFailure(http))
            || (ex is Grpc.Core.RpcException rpc && rpc.StatusCode is
                Grpc.Core.StatusCode.Unavailable or
                Grpc.Core.StatusCode.DeadlineExceeded or
                Grpc.Core.StatusCode.Aborted or
                Grpc.Core.StatusCode.ResourceExhausted);

    // A transport failure is one where no response was produced (StatusCode is null) or where
    // the upstream explicitly returned 503. Other status codes (401/403/404/400/500) are NOT
    // transport failures and must surface their own typed mapping rather than collapsing to 503.
    private static bool IsTransportFailure(HttpRequestException ex)
        => ex.StatusCode is null or System.Net.HttpStatusCode.ServiceUnavailable;

    private ObjectResult CreateProblemResult(int statusCode, string title, string? detail = null) {
        string correlationId = HttpContext.Items["CorrelationId"]?.ToString()
            ?? Guid.NewGuid().ToString();
        return new ObjectResult(new ProblemDetails {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = HttpContext.Request.Path,
            Extensions = { ["correlationId"] = correlationId },
        }) { StatusCode = statusCode };
    }

    private bool TryResolveTenantScope(string? requestedTenantId, out string? storageTenant) {
        if (requestedTenantId is null
            && HttpContext.Items.TryGetValue(AdminPlatformScopeCatalog.ValidatedContextKey, out object? validated)
            && string.Equals(validated as string, AdminPlatformScopeCatalog.Namespace, StringComparison.Ordinal)) {
            storageTenant = null;
            return true;
        }

        bool valid = TenantCanonicalizer.TryCanonicalize(requestedTenantId, out string canonicalTenant);
        storageTenant = valid ? canonicalTenant : null;
        return valid;
    }

    private ObjectResult ServiceUnavailable(string method, Exception ex) {
        logger.LogError(ex, "Admin service unavailable: {Method}", method);
        return CreateProblemResult(
            StatusCodes.Status503ServiceUnavailable,
            "Service Unavailable",
            "The admin backend service is temporarily unavailable. Retry shortly.");
    }

    private bool TryMapUpstreamStatus(HttpRequestException ex, out IActionResult? mapped) {
        switch (ex.StatusCode) {
            case System.Net.HttpStatusCode.Unauthorized:
                mapped = CreateProblemResult(StatusCodes.Status401Unauthorized, "Unauthorized", "Authentication is required.");
                return true;

            case System.Net.HttpStatusCode.Forbidden:
                mapped = CreateProblemResult(StatusCodes.Status403Forbidden, "Forbidden", "Access to the requested resource is denied.");
                return true;

            case System.Net.HttpStatusCode.InternalServerError:
                logger.LogError(ex, "Upstream EventStore returned 500.");
                mapped = CreateProblemResult(StatusCodes.Status502BadGateway, "Bad Gateway", "Upstream EventStore service failed to compute the response.");
                return true;

            default:
                mapped = null;
                return false;
        }
    }

    private ObjectResult UnexpectedError(string method, Exception ex) {
        logger.LogError(ex, "Unexpected error in {Method}", method);
        return CreateProblemResult(
            StatusCodes.Status500InternalServerError,
            "Internal Server Error",
            "An unexpected error occurred.");
    }

    private ObjectResult UpstreamProblem(AdminUpstreamProblemException ex) {
        if (!ex.ProblemDetails.Extensions.ContainsKey("correlationId")) {
            ex.ProblemDetails.Extensions["correlationId"] = HttpContext.Items["CorrelationId"]?.ToString()
                ?? Guid.NewGuid().ToString();
        }

        ex.ProblemDetails.Instance ??= HttpContext.Request.Path;
        return new ObjectResult(ex.ProblemDetails) {
            StatusCode = (int)ex.StatusCode
        };
    }
}
