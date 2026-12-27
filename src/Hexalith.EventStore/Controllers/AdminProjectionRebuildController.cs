using Dapr;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ErrorHandling;
using Hexalith.EventStore.Server.Projections;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.Controllers;

/// <summary>
/// EventStore-side operator projection rebuild lifecycle endpoints.
/// Requires the authenticated principal to hold the GlobalAdministrator role (P-D1).
/// </summary>
[Hexalith.EventStore.Contracts.Routing.EventStoreTechnicalHttpController]
[ApiController]
[Authorize(Policy = Hexalith.EventStore.ServiceDefaults.Authentication.EventStoreHttpHostSecurityExtensions.HumanPolicy)]
[ServiceFilter(typeof(AdminTenantAuthorizationFilter))]
[Route("api/v1/admin/projections")]
[Tags("Admin - Projection Rebuild")]
public sealed partial class AdminProjectionRebuildController(
    IProjectionRebuildCheckpointStore checkpointStore,
    ILogger<AdminProjectionRebuildController> logger,
    IProjectionRebuildOrchestrator? rebuildOrchestrator = null,
    IProjectionEraseCoordinator? eraseCoordinator = null,
    IServiceProvider? serviceProvider = null) : ControllerBase {
    /// <summary>
    /// Starts or resumes an actor-grounded shared rebuild using a certified source roster.
    /// The route supplies identity only; the producer discovers every owner from the held actor roster.
    /// </summary>
    [HttpPost("{tenantId}/{domain}/{projectionType}/shared-source-rebuild/{operationId}")]
    [ProducesResponseType(typeof(DomainSharedProjectionRebuildResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<IActionResult> RebuildSharedSource(
        string tenantId, string domain, string projectionType, string operationId,
        [FromBody] SharedSourceRebuildRequest? request, CancellationToken ct = default) {
        IActionResult? authFailure = EnsureGlobalAdministrator();
        if (authFailure is not null) return authFailure;
        try {
            _ = CreateScope(tenantId, domain);
            _ = CreateScope(tenantId, projectionType);
            if (string.IsNullOrWhiteSpace(operationId)
                || System.Text.Encoding.UTF8.GetByteCount(operationId) > 256
                || request?.CatalogFingerprint is not { Length: 64 } fingerprint
                || !fingerprint.All(Uri.IsHexDigit)) {
                return BadRequest("A stable operation ID and exact route-catalog fingerprint are required.");
            }

            ISharedProjectionSourceRebuildOperator? source = serviceProvider?
                .GetService<ISharedProjectionSourceRebuildOperator>()
                ?? HttpContext.RequestServices.GetService<ISharedProjectionSourceRebuildOperator>();
            if (source is null) return StatusCode(StatusCodes.Status503ServiceUnavailable);
            DomainSharedProjectionRebuildResponse response = await source.RebuildAsync(new(
                tenantId, domain, projectionType, operationId, fingerprint), ct).ConfigureAwait(false);
            return Ok(response);
        }
        catch (ArgumentException ex) {
            return BadRequest(ex.Message);
        }
        catch (InvalidOperationException ex) {
            return Conflict(ex.Message);
        }
    }
    /// <summary>
    /// Gets the current rebuild status for a projection.
    /// </summary>
    [HttpGet("{tenantId}/{projectionName}/rebuild-status")]
    [ProducesResponseType(typeof(ProjectionRebuildOperation), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<IActionResult> GetRebuildStatus(
        string tenantId,
        string projectionName,
        CancellationToken ct = default) {
        IActionResult? authFailure = EnsureGlobalAdministrator();
        if (authFailure is not null) {
            return authFailure;
        }

        try {
            ProjectionRebuildCheckpointScope scope = CreateScope(tenantId, projectionName);
            ProjectionRebuildCheckpoint? checkpoint = await checkpointStore.ReadAsync(scope, ct).ConfigureAwait(false);
            return Ok(ToOperation(scope, checkpoint));
        }
        catch (ArgumentException ex) {
            // P9-7P (pass-7): non-canonical tenant/projection now throws from CreateScope.
            return ProblemWithReason(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                ex.Message,
                StreamReplayReasonCodes.InvalidAggregateIdentity);
        }
    }

    /// <summary>
    /// Pauses an operator-triggered rebuild. Returns 404 if no rebuild is active (P5).
    /// </summary>
    [HttpPost("{tenantId}/{projectionName}/pause")]
    [ProducesResponseType(typeof(AdminOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> PauseProjection(
        string tenantId,
        string projectionName,
        CancellationToken ct = default)
        => await TransitionExistingAsync(
            tenantId,
            projectionName,
            ProjectionRebuildStatus.Paused,
            // P26: pause is not a failure; do not stuff a sentinel into FailureReasonCode.
            failureReasonCode: null,
            accepted: false,
            ct).ConfigureAwait(false);

    /// <summary>
    /// Resumes a paused operator-triggered rebuild. Returns 404 if no rebuild is active (P5).
    /// </summary>
    [HttpPost("{tenantId}/{projectionName}/resume")]
    [ProducesResponseType(typeof(AdminOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> ResumeProjection(
        string tenantId,
        string projectionName,
        CancellationToken ct = default)
        => await TransitionExistingAsync(
            tenantId,
            projectionName,
            ProjectionRebuildStatus.Running,
            failureReasonCode: null,
            accepted: false,
            ct).ConfigureAwait(false);

    /// <summary>
    /// Resets a projection rebuild checkpoint. NOTE: monotonic clamp on the store currently prevents
    /// LastAppliedSequence regression; this endpoint flips the status only. True rewind is deferred (P3).
    /// </summary>
    [HttpPost("{tenantId}/{projectionName}/reset")]
    [ProducesResponseType(typeof(AdminOperationResult), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<IActionResult> ResetProjection(
        string tenantId,
        string projectionName,
        [FromBody] ProjectionResetRequest? request,
        CancellationToken ct = default) {
        IActionResult? authFailure = EnsureGlobalAdministrator();
        if (authFailure is not null) {
            return authFailure;
        }

        if (request is null) {
            return ProblemWithReason(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                "Reset request body is required.",
                StreamReplayReasonCodes.MissingRequiredField);
        }

        long fromPosition = request.FromPosition ?? 0;
        if (fromPosition < 0) {
            return ProblemWithReason(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                "'fromPosition' must be >= 0.",
                StreamReplayReasonCodes.InvalidRange);
        }

        return await SaveLifecycleAsync(
            tenantId,
            projectionName,
            fromPosition,
            ProjectionRebuildStatus.NotStarted,
            failureReasonCode: null,
            accepted: true,
            allowRewind: true,
            toPosition: null,
            runRebuild: false,
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Starts a projection replay/rebuild operation.
    /// </summary>
    [HttpPost("{tenantId}/{projectionName}/replay")]
    [ProducesResponseType(typeof(AdminOperationResult), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
    public async Task<IActionResult> ReplayProjection(
        string tenantId,
        string projectionName,
        [FromBody] ProjectionReplayRequest? request,
        CancellationToken ct = default) {
        IActionResult? authFailure = EnsureGlobalAdministrator();
        if (authFailure is not null) {
            return authFailure;
        }

        if (request is null) {
            return ProblemWithReason(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                "Replay request body is required.",
                StreamReplayReasonCodes.MissingRequiredField);
        }

        if (request.FromPosition < 0 || request.ToPosition < request.FromPosition) {
            return ProblemWithReason(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                "Replay range is invalid.",
                StreamReplayReasonCodes.InvalidRange);
        }

        return await SaveLifecycleAsync(
            tenantId,
            projectionName,
            Math.Max(0, request.FromPosition - 1),
            ProjectionRebuildStatus.Running,
            failureReasonCode: null,
            accepted: true,
            allowRewind: true,
            toPosition: request.ToPosition,
            runRebuild: true,
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Cancels a projection rebuild operation. Returns 404 if no rebuild is active (P5).
    /// </summary>
    [HttpPost("{tenantId}/{projectionName}/cancel")]
    [ProducesResponseType(typeof(AdminOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> CancelProjection(
        string tenantId,
        string projectionName,
        CancellationToken ct = default)
        => await TransitionExistingAsync(
            tenantId,
            projectionName,
            ProjectionRebuildStatus.Canceled,
            // P26: cancel is not a failure; status field carries the lifecycle state.
            failureReasonCode: null,
            accepted: false,
            ct).ConfigureAwait(false);

    /// <summary>
    /// Retries a failed or canceled projection rebuild operation. Returns 404 if no rebuild is active (P5).
    /// </summary>
    [HttpPost("{tenantId}/{projectionName}/retry")]
    [ProducesResponseType(typeof(AdminOperationResult), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> RetryProjection(
        string tenantId,
        string projectionName,
        CancellationToken ct = default)
        => await TransitionExistingAsync(
            tenantId,
            projectionName,
            ProjectionRebuildStatus.Retrying,
            failureReasonCode: null,
            accepted: true,
            ct).ConfigureAwait(false);

    /// <summary>
    /// Erases the read-model targets, rebuild checkpoint, and delivery checkpoint for a projection
    /// through the coordinated eraser. The request carries only logical identifiers (tenant, domain,
    /// aggregate, projection, logical slot identifiers, operationId); it never accepts store names,
    /// physical keys, or ETags. GlobalAdministrator is required before any state is touched (P-D1).
    /// </summary>
    [HttpPost("{tenantId}/{projectionName}/erase")]
    [ProducesResponseType(typeof(ProjectionEraseResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<IActionResult> EraseProjectionAsync(
        string tenantId,
        string projectionName,
        [FromBody] ProjectionEraseRequestBody? body,
        CancellationToken cancellationToken) {
        // Denial-before-resolution: reject any non-admin caller before building the request or
        // touching the coordinator, so no logical ID is ever resolved for an unauthorized principal.
        IActionResult? authFailure = EnsureGlobalAdministrator();
        if (authFailure is not null) {
            return authFailure;
        }

        if (eraseCoordinator is null) {
            return ProblemWithReason(
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                "Projection erase capability is not available.",
                StreamReplayReasonCodes.ServiceUnavailable);
        }

        if (body is null) {
            return ProblemWithReason(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                "Projection erase request body is required.",
                StreamReplayReasonCodes.MissingRequiredField);
        }

        // Logical IDs only: no store name, physical key, or ETag is accepted (the DTO shape forbids
        // it structurally); we merely validate the logical fields are present.
        if (string.IsNullOrWhiteSpace(body.Domain)
            || string.IsNullOrWhiteSpace(body.AggregateId)
            || string.IsNullOrWhiteSpace(body.OperationId)
            || body.Slots is null
            || body.Slots.Count == 0
            || body.Slots.Any(string.IsNullOrWhiteSpace)) {
            return ProblemWithReason(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                "Projection erase request requires domain, aggregateId, operationId, and at least one non-empty slot.",
                StreamReplayReasonCodes.MissingRequiredField);
        }

        var request = new ProjectionEraseRequest(
            tenantId,
            body.Domain,
            body.AggregateId,
            projectionName,
            body.Slots,
            body.OperationId);
        ProjectionEraseResult result = await eraseCoordinator
            .EraseAsync(request, cancellationToken)
            .ConfigureAwait(false);
        return MapEraseResult(result);
    }

    /// <summary>Activates the store-global projection delivery v2 writer protocol after maintenance quiescence.</summary>
    [HttpPost("delivery-writer-protocol/activate")]
    [ProducesResponseType(typeof(ProjectionDeliveryWriterProtocolResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<IActionResult> ActivateDeliveryWriterProtocolAsync(
        [FromBody] ProjectionDeliveryCutoverRequestBody? body,
        CancellationToken cancellationToken) {
        IActionResult? authFailure = EnsureGlobalAdministrator();
        if (authFailure is not null) {
            return authFailure;
        }

        IProjectionDeliveryCutover? cutover = serviceProvider?.GetService<IProjectionDeliveryCutover>()
            ?? HttpContext.RequestServices.GetService<IProjectionDeliveryCutover>();
        if (cutover is null) {
            return ProblemWithReason(
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                "Projection delivery cutover capability is not available.",
                StreamReplayReasonCodes.ServiceUnavailable);
        }

        if (body is null) {
            return ProblemWithReason(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                "Projection delivery cutover attestations are required.",
                StreamReplayReasonCodes.MissingRequiredField);
        }

        ProjectionDeliveryCutoverStatus status = await cutover.ActivateAsync(
            new ProjectionDeliveryCutoverRequest(
                body.CutoverCommit,
                body.BackupReference,
                body.WritersQuiesced,
                body.RetryWorkersQuiesced,
                body.DowngradeProhibitedAcknowledged),
            cancellationToken).ConfigureAwait(false);
        return status switch {
            ProjectionDeliveryCutoverStatus.Activated => Ok(new ProjectionDeliveryWriterProtocolResponse("Activated")),
            ProjectionDeliveryCutoverStatus.PreconditionsFailed => ProblemWithReason(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                "Backup, writer quiescence, retry-worker quiescence, and no-downgrade attestations are required.",
                StreamReplayReasonCodes.MissingRequiredField),
            ProjectionDeliveryCutoverStatus.Conflict => ProblemWithReason(
                StatusCodes.Status409Conflict,
                "Conflict",
                "A different projection delivery writer protocol marker is already present.",
                StreamReplayReasonCodes.CheckpointConflict),
            _ => ProblemWithReason(
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                "Projection delivery writer protocol storage is unavailable.",
                StreamReplayReasonCodes.ServiceUnavailable),
        };
    }

    /// <summary>Hydrates exact delivery receipts from EventStore without invoking projection handlers.</summary>
    [HttpPost("{tenantId}/{projectionName}/delivery-reconciliation/{domain}/{aggregateId}")]
    [ProducesResponseType(typeof(ProjectionDeliveryReconciliationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<IActionResult> ReconcileDeliveryFromEventStoreAsync(
        string tenantId,
        string projectionName,
        string domain,
        string aggregateId,
        CancellationToken cancellationToken) {
        IActionResult? authFailure = EnsureGlobalAdministrator();
        if (authFailure is not null) {
            return authFailure;
        }

        IProjectionDeliveryReconciler? reconciler = serviceProvider?.GetService<IProjectionDeliveryReconciler>()
            ?? HttpContext.RequestServices.GetService<IProjectionDeliveryReconciler>();
        if (reconciler is null) {
            return ProblemWithReason(
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                "Projection delivery reconciliation capability is not available.",
                StreamReplayReasonCodes.ServiceUnavailable);
        }

        AggregateIdentity identity;
        try {
            identity = new AggregateIdentity(tenantId, domain, aggregateId);
            _ = CreateScope(tenantId, projectionName);
        }
        catch (ArgumentException) {
            return ProblemWithReason(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                "Projection delivery reconciliation scope is invalid.",
                StreamReplayReasonCodes.InvalidAggregateIdentity);
        }

        string? operatorId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value
            ?? User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(operatorId)) {
            return ProblemWithReason(
                StatusCodes.Status403Forbidden,
                "Forbidden",
                "An attributable operator identity is required.",
                StreamReplayReasonCodes.ForbiddenRole);
        }

        ProjectionDeliveryReconciliationResult result = await reconciler
            .ReconcileFromEventStoreAsync(identity, projectionName, operatorId, cancellationToken)
            .ConfigureAwait(false);
        return MapDeliveryReconciliationResult(result);
    }

    private IActionResult MapDeliveryReconciliationResult(ProjectionDeliveryReconciliationResult result)
        => result.Status switch {
            ProjectionDeliveryReconciliationStatus.Completed => Ok(new ProjectionDeliveryReconciliationResponse("Completed", result.ReasonCode, result.PreservedSequence)),
            ProjectionDeliveryReconciliationStatus.ScopeDenied => ProblemWithReason(
                StatusCodes.Status403Forbidden,
                "Forbidden",
                "The requested tenant or projection scope is not authorized for this persisted row.",
                ProjectionDispatchReasonCodes.DeliveryReconciliationRequired),
            ProjectionDeliveryReconciliationStatus.RebuildRequired => ProblemWithReason(
                StatusCodes.Status409Conflict,
                "Conflict",
                "Authoritative EventStore history cannot prove the persisted delivery checkpoint.",
                ProjectionDispatchReasonCodes.DeliveryRebuildRequired),
            _ => ProblemWithReason(
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                "Projection delivery reconciliation state is unavailable.",
                ProjectionDispatchReasonCodes.DeliveryStateUnavailable),
        };

    /// <summary>
    /// Maps a coordinated erase result to an HTTP outcome, disclosing only the outcome kind, the
    /// support-safe reason code, and the per-target outcome classifications (never raw target values).
    /// </summary>
    private IActionResult MapEraseResult(ProjectionEraseResult result) {
        switch (result.Kind) {
            case ProjectionEraseOutcomeKind.Success:
                Log.EraseCompleted(logger, result.TargetOutcomes.Count);
                return Ok(new ProjectionEraseResponse(
                    result.Kind.ToString(),
                    result.ReasonCode,
                    [.. result.TargetOutcomes.Select(static outcome =>
                        new ProjectionEraseTargetOutcomeDto(outcome.TargetKey, outcome.Outcome))]));
            case ProjectionEraseOutcomeKind.Denied:
                return ProblemWithReason(
                    StatusCodes.Status403Forbidden,
                    "Forbidden",
                    "Projection erase request was denied.",
                    result.ReasonCode ?? StreamReplayReasonCodes.ForbiddenRole);
            case ProjectionEraseOutcomeKind.Unsupported:
                return ProblemWithReason(
                    StatusCodes.Status400BadRequest,
                    "Bad Request",
                    "Projection erase is not supported for the requested target set.",
                    result.ReasonCode ?? StreamReplayReasonCodes.InvalidAggregateIdentity);
            case ProjectionEraseOutcomeKind.ActiveRebuild:
                Response.Headers.RetryAfter = "5";
                return ProblemWithReason(
                    StatusCodes.Status409Conflict,
                    "Conflict",
                    "A projection rebuild is active for this domain; erase is refused.",
                    result.ReasonCode ?? StreamReplayReasonCodes.PollerRebuildConflict);
            case ProjectionEraseOutcomeKind.Conflict:
                Response.Headers.RetryAfter = "5";
                return ProblemWithReason(
                    StatusCodes.Status409Conflict,
                    "Conflict",
                    "Projection erase conflicted with a concurrent operation.",
                    result.ReasonCode ?? StreamReplayReasonCodes.CheckpointConflict);
            case ProjectionEraseOutcomeKind.Incomplete:
                Response.Headers.RetryAfter = "5";
                return ProblemWithReason(
                    StatusCodes.Status409Conflict,
                    "Conflict",
                    "Projection erase did not complete for all targets; retry with the same operationId to resume.",
                    result.ReasonCode ?? StreamReplayReasonCodes.RetryableTransientFailure);
            case ProjectionEraseOutcomeKind.Canceled:
                return ProblemWithReason(
                    StatusCodes.Status503ServiceUnavailable,
                    "Service Unavailable",
                    "Projection erase was canceled.",
                    result.ReasonCode ?? StreamReplayReasonCodes.RebuildCanceled);
            case ProjectionEraseOutcomeKind.Unknown:
            default:
                return ProblemWithReason(
                    StatusCodes.Status503ServiceUnavailable,
                    "Service Unavailable",
                    "Projection erase outcome could not be classified; retry with the same operationId to resume.",
                    result.ReasonCode ?? StreamReplayReasonCodes.ServiceUnavailable);
        }
    }

    /// <summary>
    /// Transitions an existing rebuild operation to a new status. Returns 404 when no rebuild exists (P5).
    /// </summary>
    private async Task<IActionResult> TransitionExistingAsync(
        string tenantId,
        string projectionName,
        ProjectionRebuildStatus status,
        string? failureReasonCode,
        bool accepted,
        CancellationToken ct) {
        IActionResult? authFailure = EnsureGlobalAdministrator();
        if (authFailure is not null) {
            return authFailure;
        }

        try {
            ProjectionRebuildCheckpointScope scope = CreateScope(tenantId, projectionName);
            ProjectionRebuildCheckpoint? existing = await checkpointStore.ReadAsync(scope, ct).ConfigureAwait(false);
            if (existing is null) {
                return ProblemWithReason(
                    StatusCodes.Status404NotFound,
                    "Not Found",
                    "No projection rebuild operation found for this projection.",
                    StreamReplayReasonCodes.RebuildOperationNotFound);
            }

            ProjectionRebuildCheckpointSaveResult save;
            string operationIdForResponse;
            ProjectionRebuildCheckpointScope? scopeForRebuild = null;
            if (status == ProjectionRebuildStatus.Retrying) {
                // DEC9: Retry generates a fresh ULID (matches P-D5 design intent for Replay/Reset)
                // so the audit trail distinguishes original-failed-then-retried-and-succeeded
                // from original-never-retried.
                ProjectionRebuildCheckpointScope retryScope = scope with { OperationId = UniqueIdHelper.GenerateSortableUniqueStringId() };
                // P13: preserve the prior failure reason code on Retry so the audit trail
                // surfaces "why did this rebuild fail before retry" even after success.
                save = await checkpointStore
                    .ResetAsync(
                        retryScope,
                        existing.LastAppliedSequence,
                        status,
                        failureReasonCode: existing.FailureReasonCode,
                        cancellationToken: ct,
                        toPosition: existing.ToPosition)
                    .ConfigureAwait(false);
                operationIdForResponse = retryScope.OperationId ?? string.Empty;
                scopeForRebuild = retryScope;
            }
            else {
                // C1-5P (pass-5): The store's IsDifferentOperation guard now rejects writes
                // whose scope OperationId differs from (or is null while) the existing record's
                // OperationId. CreateScope defaults OperationId=null, so without this overlay
                // Pause/Resume/Cancel against any operator-owned active rebuild would return 409
                // OperationInFlight. The lifecycle transition is by the existing operator's
                // identity, so threading existing.OperationId is the correct expression of intent.
                ProjectionRebuildCheckpointScope lifecycleScope = scope with {
                    OperationId = existing.OperationId,
                    ResumeFrom = status == ProjectionRebuildStatus.Running && existing.Status == ProjectionRebuildStatus.Paused
                        ? existing : null,
                };
                save = await checkpointStore
                    .SaveAsync(lifecycleScope, existing.LastAppliedSequence, status, failureReasonCode, ct, existing.ToPosition)
                    .ConfigureAwait(false);
                operationIdForResponse = existing.OperationId ?? scope.OperationId ?? string.Empty;
            }

            if (!save.Succeeded) {
                return MapSaveFailure(save.ReasonCode);
            }

            if (status == ProjectionRebuildStatus.Retrying && scopeForRebuild is not null && rebuildOrchestrator is not null) {
                // P3-6P: the Retry row is already persisted with the fresh OperationId. If the
                // orchestrator throws (transient DAPR, etc.) we MUST surface the new OperationId
                // so the operator can poll / retry rather than seeing an opaque 500 with the row
                // wedged at Retrying owned by a token the caller never received. Read the
                // terminal snapshot to determine the real outcome.
                try {
                    await rebuildOrchestrator.RebuildProjectionAsync(scopeForRebuild, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) {
                    throw;
                }
                catch (Exception) {
                    // P11-8P (pass-8): wrap the post-throw terminal-snapshot ReadAsync. A transient
                    // store failure on this read would propagate as 500 with no structured reason
                    // code, even though the rebuild itself may have written Failed audit data we
                    // could not retrieve. On read failure, fall back to 503 with ServiceUnavailable.
                    ProjectionRebuildCheckpoint? terminalSnap = null;
                    try {
                        terminalSnap = await checkpointStore
                            .ReadAsync(scopeForRebuild, CancellationToken.None)
                            .ConfigureAwait(false);
                    }
                    catch (Exception readEx) when (IsTransientStoreReadFailure(readEx)) {
                        return ProblemWithReason(
                            StatusCodes.Status503ServiceUnavailable,
                            "Service Unavailable",
                            $"Retry started (operation {operationIdForResponse}) but terminal status could not be read: {readEx.GetType().Name}.",
                            StreamReplayReasonCodes.ServiceUnavailable);
                    }

                    // P4-7P (pass-7): If the rebuild wrote Failed with a permanent reasonCode
                    // (ProjectionApplyRejected, ForbiddenRole, InvalidRange, etc.), route through
                    // MapSaveFailure so the operator sees the correct 409/403 status instead of
                    // a uniform 503 (which semantically suggests "transient — retry"). 503 stays
                    // for the no-terminal-snapshot fallthrough where we genuinely don't know the
                    // outcome.
                    // P11-8P (pass-8): treat empty-string FailureReasonCode as null. The original
                    // pattern `{ Length: > 0 }` already excluded empties from this branch, but the
                    // fallthrough then used `terminalSnap?.FailureReasonCode ?? ServiceUnavailable`
                    // which does NOT coalesce empty strings — the empty reasonCode leaked into the
                    // ProblemDetails as a meaningless `reasonCode: ""`. The check below normalizes
                    // empty to null via IsNullOrWhiteSpace.
                    if (terminalSnap is { Status: ProjectionRebuildStatus.Failed, FailureReasonCode: { Length: > 0 } reasonCode }
                        && !string.IsNullOrWhiteSpace(reasonCode)) {
                        return MapSaveFailure(reasonCode);
                    }

                    string reason = string.IsNullOrWhiteSpace(terminalSnap?.FailureReasonCode)
                        ? StreamReplayReasonCodes.ServiceUnavailable
                        : terminalSnap!.FailureReasonCode!;
                    return ProblemWithReason(
                        StatusCodes.Status503ServiceUnavailable,
                        "Service Unavailable",
                        $"Retry started (operation {operationIdForResponse}) but rebuild execution did not complete: {reason}.",
                        reason);
                }
            }

            var result = new AdminOperationResult(
                true,
                operationIdForResponse,
                $"Projection rebuild status is {status}.",
                null);
            return accepted ? Accepted(result) : Ok(result);
        }
        catch (ArgumentException ex) {
            // P20: surface key-shape errors as 400 instead of letting them become 500.
            return ProblemWithReason(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                ex.Message,
                StreamReplayReasonCodes.InvalidRange);
        }
    }

    /// <summary>
    /// Writes the lifecycle checkpoint for Replay/Reset. Used when an existing rebuild may or may not exist.
    /// </summary>
    private async Task<IActionResult> SaveLifecycleAsync(
        string tenantId,
        string projectionName,
        long lastAppliedSequence,
        ProjectionRebuildStatus status,
        string? failureReasonCode,
        bool accepted,
        bool allowRewind,
        long? toPosition,
        bool runRebuild,
        CancellationToken ct) {
        IActionResult? authFailure = EnsureGlobalAdministrator();
        if (authFailure is not null) {
            return authFailure;
        }

        try {
            ProjectionRebuildCheckpointScope scope = CreateScope(tenantId, projectionName, UniqueIdHelper.GenerateSortableUniqueStringId());
            ProjectionRebuildCheckpointSaveResult save = allowRewind
                ? await checkpointStore
                    .ResetAsync(
                        scope,
                        lastAppliedSequence,
                        status,
                        failureReasonCode: failureReasonCode,
                        cancellationToken: ct,
                        toPosition: toPosition)
                    .ConfigureAwait(false)
                : await checkpointStore
                    .SaveAsync(scope, lastAppliedSequence, status, failureReasonCode, ct, toPosition)
                    .ConfigureAwait(false);
            if (!save.Succeeded) {
                return MapSaveFailure(save.ReasonCode);
            }

            if (runRebuild && rebuildOrchestrator is not null) {
                // P14-6P: if the orchestrator re-throws (e.g., transient DAPR not classified as
                // recoverable), the terminal-snapshot read path below is bypassed and the caller
                // sees an unstructured 500. The H1-5P path inside the orchestrator already writes
                // Failed via ResetAsync before re-throwing, so the snapshot is reliable.
                try {
                    await rebuildOrchestrator.RebuildProjectionAsync(scope, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) {
                    throw;
                }
                catch (Exception) {
                    // fall through to the terminal-snapshot read; if Failed was written we
                    // surface the structured 409, otherwise the snapshot will be missing or
                    // non-terminal and we fall through to the default 503 below.
                }

                // DEC7: read terminal checkpoint after synchronous rebuild execution. If the
                // orchestrator wrote Failed, surface a 4xx with the failure reason instead of
                // 202 Accepted + Success=true (which previously misled operators into thinking
                // a Failed rebuild had succeeded).
                ProjectionRebuildCheckpoint? terminalSnap = await checkpointStore.ReadAsync(scope, CancellationToken.None).ConfigureAwait(false);
                if (terminalSnap?.Status == ProjectionRebuildStatus.Failed) {
                    return ProblemWithReason(
                        StatusCodes.Status409Conflict,
                        "Conflict",
                        $"Projection rebuild failed: {terminalSnap.FailureReasonCode ?? StreamReplayReasonCodes.InternalError}.",
                        terminalSnap.FailureReasonCode ?? StreamReplayReasonCodes.InternalError);
                }

                if (terminalSnap?.Status == ProjectionRebuildStatus.Running) {
                    var incomplete = new AdminOperationResult(
                        false,
                        scope.OperationId ?? string.Empty,
                        "Projection rebuild page completed but more events remain; invoke replay again to continue.",
                        StreamReplayReasonCodes.OperationInFlight);
                    return Accepted(incomplete);
                }

                // P8-7P (pass-7): if the orchestrator (or a concurrent cancel) drove the row to
                // a terminal non-Failed status (Succeeded or Canceled), surface the actual
                // terminal status in the message instead of echoing the original requested
                // status (e.g., Running). Before this fix, a Canceled rebuild returned
                // 202 Accepted + "status is Running" which misled operators.
                if (terminalSnap?.Status is ProjectionRebuildStatus.Canceled
                    or ProjectionRebuildStatus.Succeeded) {
                    var terminalResult = new AdminOperationResult(
                        true,
                        scope.OperationId ?? string.Empty,
                        $"Projection rebuild status is {terminalSnap.Status}.",
                        null);
                    return accepted ? Accepted(terminalResult) : Ok(terminalResult);
                }
            }

            var result = new AdminOperationResult(
                true,
                scope.OperationId ?? string.Empty,
                $"Projection rebuild status is {status}.",
                null);
            return accepted ? Accepted(result) : Ok(result);
        }
        catch (ArgumentException ex) {
            return ProblemWithReason(
                StatusCodes.Status400BadRequest,
                "Bad Request",
                ex.Message,
                StreamReplayReasonCodes.InvalidRange);
        }
    }

    private IActionResult MapSaveFailure(string? reasonCode)
        => reasonCode switch {
            StreamReplayReasonCodes.CheckpointConflict => ProblemWithReason(
                StatusCodes.Status409Conflict,
                "Conflict",
                "Projection rebuild checkpoint update conflicted with another worker.",
                StreamReplayReasonCodes.CheckpointConflict),
            StreamReplayReasonCodes.CheckpointUnavailable => ProblemWithReason(
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                "Projection rebuild checkpoint storage is unavailable.",
                StreamReplayReasonCodes.CheckpointUnavailable),
            StreamReplayReasonCodes.OperationInFlight => ProblemWithReason(
                StatusCodes.Status409Conflict,
                "Conflict",
                "Another projection rebuild operation is already in flight.",
                StreamReplayReasonCodes.OperationInFlight),
            StreamReplayReasonCodes.StaleCheckpoint => ProblemWithReason(
                StatusCodes.Status409Conflict,
                "Conflict",
                "Projection rebuild checkpoint progress is stale.",
                StreamReplayReasonCodes.StaleCheckpoint),
            // P11: ForbiddenRole was added to the public taxonomy but MapSaveFailure
            // did not handle it; future code paths threading the reason through a save
            // result would have fallen into the 500 catchall.
            StreamReplayReasonCodes.ForbiddenRole => ProblemWithReason(
                StatusCodes.Status403Forbidden,
                "Forbidden",
                "Caller does not hold the required operator role.",
                StreamReplayReasonCodes.ForbiddenRole),
            StreamReplayReasonCodes.NoDomainService => ProblemWithReason(
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                "No domain service is registered for the requested rebuild.",
                StreamReplayReasonCodes.NoDomainService),
            // P7-7P (pass-7): RebuildPaused/RebuildCanceled are emitted by the store's
            // IsLifecycleProtected branch when an operator attempts to flip Pause/Resume against
            // an already-Canceled/Paused record. They fell through to 500 InternalServerError;
            // operators saw a meaningless body for a routine lifecycle conflict.
            StreamReplayReasonCodes.RebuildPaused => ProblemWithReason(
                StatusCodes.Status409Conflict,
                "Conflict",
                "Projection rebuild is already paused.",
                StreamReplayReasonCodes.RebuildPaused),
            StreamReplayReasonCodes.RebuildCanceled => ProblemWithReason(
                StatusCodes.Status409Conflict,
                "Conflict",
                "Projection rebuild is canceled. Use replay to start a fresh rebuild.",
                StreamReplayReasonCodes.RebuildCanceled),
            // P4-7P (pass-7): ProjectionApplyRejected is a permanent rebuild failure surfaced via
            // the Retry orchestrator-throw path. 409 with the reason code preserves the audit
            // trail; operator must fix the domain service before retrying.
            StreamReplayReasonCodes.ProjectionApplyRejected => ProblemWithReason(
                StatusCodes.Status409Conflict,
                "Conflict",
                "Projection apply rejected by the domain service.",
                StreamReplayReasonCodes.ProjectionApplyRejected),
            _ => ProblemWithReason(
                StatusCodes.Status500InternalServerError,
                "Internal Server Error",
                "Projection rebuild checkpoint update failed.",
                reasonCode ?? StreamReplayReasonCodes.ServiceUnavailable),
        };

    private static bool IsTransientStoreReadFailure(Exception exception)
        => exception is DaprException
            or HttpRequestException
            or System.Net.Sockets.SocketException
            or TaskCanceledException;

    private ObjectResult ProblemWithReason(int statusCode, string title, string detail, string reasonCode) {
        Log.LifecycleRejected(logger, reasonCode);
        var problem = new ProblemDetails {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Type = statusCode switch {
                StatusCodes.Status400BadRequest => ProblemTypeUris.BadRequest,
                StatusCodes.Status403Forbidden => ProblemTypeUris.Forbidden,
                StatusCodes.Status404NotFound => ProblemTypeUris.NotFound,
                StatusCodes.Status409Conflict => ProblemTypeUris.ConcurrencyConflict,
                StatusCodes.Status503ServiceUnavailable => ProblemTypeUris.ServiceUnavailable,
                _ => ProblemTypeUris.InternalServerError,
            },
        };
        problem.Extensions["reasonCode"] = reasonCode;
        // P12: also surface Retry-After on 409 OperationInFlight so polling clients
        // do not converge on a tight retry loop while another operation is in flight.
        if (statusCode == StatusCodes.Status503ServiceUnavailable
            || (statusCode == StatusCodes.Status409Conflict
                && reasonCode is StreamReplayReasonCodes.OperationInFlight
                    or StreamReplayReasonCodes.CheckpointConflict
                    or StreamReplayReasonCodes.StaleCheckpoint)) {
            Response.Headers.RetryAfter = reasonCode == StreamReplayReasonCodes.NoDomainService ? "30" : "5";
        }

        return new ObjectResult(problem) { StatusCode = statusCode };
    }

    /// <summary>
    /// Enforces that the caller holds the GlobalAdministrator role. Returns 403 ProblemDetails when not (P-D1).
    /// Closes the cross-tenant operator hijack: any non-admin authenticated user is denied before scope construction.
    /// </summary>
    private IActionResult? EnsureGlobalAdministrator() {
        if (GlobalAdministratorHelper.IsGlobalAdministrator(User)) {
            return null;
        }

        return ProblemWithReason(
            StatusCodes.Status403Forbidden,
            "Forbidden",
            "Projection rebuild lifecycle endpoints require the GlobalAdministrator role.",
            StreamReplayReasonCodes.ForbiddenRole);
    }

    private static ProjectionRebuildCheckpointScope CreateScope(string tenantId, string projectionName, string? operationId = null) {
        // P9-7P (pass-7): canonicalization guard. Admin endpoints accepting non-canonical
        // tenant/projection identifiers (e.g., "Tenant-A" instead of "tenant-a") created
        // state-store rows the public poller could never address — the rebuild appeared
        // active to the admin but invisible to the poller, breaking conflict isolation.
        // Mirror StreamsController.IsCanonicalTenantOrDomain rules.
        // P12-8P (pass-8): differentiate empty-input from malformed-input. Empty input gets a
        // dedicated "must not be empty" message; only non-empty malformed input gets the longer
        // canonicalization rule description.
        if (string.IsNullOrWhiteSpace(tenantId)) {
            throw new ArgumentException("tenantId must not be empty.", nameof(tenantId));
        }

        if (!TenantCanonicalizer.TryCanonicalize(tenantId, out string canonicalTenant)) {
            throw new ArgumentException(
                "tenantId must be lowercase ASCII alphanumeric (a-z, 0-9, '-'), max 64 chars, alphanumeric first and last.",
                nameof(tenantId));
        }

        if (string.IsNullOrWhiteSpace(projectionName)) {
            throw new ArgumentException("projectionName must not be empty.", nameof(projectionName));
        }

        if (!IsCanonicalTenantOrProjection(projectionName)) {
            throw new ArgumentException(
                "projectionName must be lowercase ASCII alphanumeric (a-z, 0-9, '-'), max 64 chars, alphanumeric first and last.",
                nameof(projectionName));
        }

        return new(
            canonicalTenant,
            projectionName,
            projectionName,
            AggregateId: null,
            OperationId: operationId);
    }

    // P9-7P (pass-7): kept private here (and not factored to a shared helper) to avoid
    // a cross-project dependency from Server into the gateway Controllers layer. Mirrors
    // StreamsController.IsCanonicalTenantOrDomain rules so the public read path and admin
    // rebuild path address the same canonical state-store keys.
    private static bool IsCanonicalTenantOrProjection(string value) {
        if (string.IsNullOrEmpty(value) || value.Length > 64
            || value.Any(c => c is < (char)0x20 or >= (char)0x7F)) {
            return false;
        }

        if (!IsLowerAsciiAlphanumeric(value[0]) || !IsLowerAsciiAlphanumeric(value[^1])) {
            return false;
        }

        return value.All(c => IsLowerAsciiAlphanumeric(c) || c == '-');
    }

    private static bool IsLowerAsciiAlphanumeric(char c)
        => c is >= 'a' and <= 'z' || char.IsAsciiDigit(c);

    private static ProjectionRebuildOperation ToOperation(
        ProjectionRebuildCheckpointScope scope,
        ProjectionRebuildCheckpoint? checkpoint)
        // P23: when no checkpoint exists, surface UpdatedAt as null rather than UnixEpoch.
        // Caller of ProjectionRebuildOperation must treat StartedAt as a nullable hint.
        => new(
            checkpoint?.OperationId ?? scope.OperationId ?? string.Empty,
            scope.Tenant,
            scope.Domain,
            scope.ProjectionName,
            scope.AggregateId,
            checkpoint?.Status ?? ProjectionRebuildStatus.NotStarted,
            checkpoint,
            checkpoint?.UpdatedAt,
            IsTerminal(checkpoint?.Status) ? checkpoint?.UpdatedAt : null,
            checkpoint?.FailureReasonCode);

    private static bool IsTerminal(ProjectionRebuildStatus? status)
        => status is ProjectionRebuildStatus.Succeeded or ProjectionRebuildStatus.Failed or ProjectionRebuildStatus.Canceled;

    private static partial class Log {
        [LoggerMessage(
            EventId = 1195,
            Level = LogLevel.Warning,
            Message = "Projection rebuild lifecycle request rejected: ReasonCode={ReasonCode}, Stage=ProjectionRebuildLifecycleRejected")]
        public static partial void LifecycleRejected(ILogger logger, string reasonCode);

        [LoggerMessage(
            EventId = 1196,
            Level = LogLevel.Information,
            Message = "Projection erase completed: TargetCount={TargetCount}, Stage=ProjectionEraseCompleted")]
        public static partial void EraseCompleted(ILogger logger, int targetCount);
    }
}
