using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Audit;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Services;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Problems;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Hexalith.EventStore.Admin.Server.Controllers;

/// <summary>
/// REST API controller for backup and restore operations.
/// </summary>
[Hexalith.EventStore.Contracts.Routing.EventStoreTechnicalHttpController]
[ApiController]
[Authorize(Policy = "EventStoreHuman")]
[Route("api/v1/admin/backups")]
[Tags("Admin - Backups")]
public class AdminBackupsController(
    IBackupQueryService backupQueryService,
    IBackupCommandService backupCommandService,
    ILogger<AdminBackupsController> logger) : ControllerBase {
    /// <summary>
    /// Gets backup jobs, for the explicit tenant.
    /// </summary>
    [HttpGet]
    [Authorize(Policy = AdminAuthorizationPolicies.ReadOnly)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(IReadOnlyList<BackupJob>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetBackupJobs(
        [FromQuery] string? tenantId,
        CancellationToken ct = default) {
        try {
            IReadOnlyList<BackupJob> result = await backupQueryService
                .GetBackupJobsAsync(tenantId, ct)
                .ConfigureAwait(false);
            return Ok(result);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetBackupJobs), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetBackupJobs), ex);
        }
    }

    /// <summary>
    /// Deferred tenant backup creation endpoint. Always returns typed HTTP 501 Not Implemented after
    /// authentication, canonical tenant authorization, and bounded input validation.
    /// </summary>
    [HttpPost("{tenantId:regex(^(?!export-stream$|import-stream$).+$)}")]
    [EventStoreDeferredHttpAction]
    [Authorize(Policy = AdminAuthorizationPolicies.Admin)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status501NotImplemented)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> TriggerBackup(
        string tenantId,
        [FromQuery] string? description,
        [FromQuery] bool includeSnapshots = true,
        CancellationToken ct = default) {
        _ = includeSnapshots;
        _ = ct;
        await Task.CompletedTask.ConfigureAwait(false);
        if (!TenantCanonicalizer.TryCanonicalize(tenantId, out _)) {
            return AdminDeferredOperationResult.BadRequest(
                HttpContext,
                "Invalid Backup Request",
                "Tenant identifier must be a valid canonical tenant identifier.");
        }

        if (!AdminDeferredOperationResult.TryReadOptionalQueryParameter(HttpContext, "includeSnapshots", null, out _)) {
            return AdminDeferredOperationResult.BadRequest(HttpContext, "Invalid Backup Request", "Specify includeSnapshots once or omit it.");
        }

        if (!AdminDeferredOperationResult.TryReadOptionalQueryParameter(HttpContext, "description", description, out string? rawDescription)
            || !AdminDeferredOperationResult.IsValidOptionalDescription(rawDescription)) {
            return AdminDeferredOperationResult.BadRequest(
                HttpContext,
                "Invalid Backup Request",
                "Backup description must be support-safe text of at most 256 characters.");
        }

        return AdminDeferredOperationResult.Create(
            HttpContext,
            DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.BackupCreate));
    }

    /// <summary>
    /// Deferred backup validation endpoint. Always returns typed HTTP 501 Not Implemented after
    /// authentication, canonical tenant authorization, and bounded input validation.
    /// </summary>
    [HttpPost("{backupId}/validate")]
    [EventStoreDeferredHttpAction]
    [Authorize(Policy = AdminAuthorizationPolicies.Admin)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status501NotImplemented)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ValidateBackup(
        string backupId,
        [FromQuery] string tenantId,
        CancellationToken ct = default) {
        _ = ct;
        await Task.CompletedTask.ConfigureAwait(false);
        if (!TenantCanonicalizer.TryCanonicalize(tenantId, out _)) {
            return AdminDeferredOperationResult.BadRequest(
                HttpContext,
                "Invalid Backup Validation Request",
                "Tenant identifier must be a valid canonical tenant identifier.");
        }

        if (!AdminDeferredOperationResult.IsValidBackupId(backupId)) {
            return AdminDeferredOperationResult.BadRequest(
                HttpContext,
                "Invalid Backup Validation Request",
                "Backup identifier must be 1 to 128 ASCII letters, digits, hyphens, or underscores.");
        }

        return AdminDeferredOperationResult.Create(
            HttpContext,
            DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.BackupValidate));
    }

    /// <summary>
    /// Deferred backup restore endpoint. Always returns typed HTTP 501 Not Implemented after
    /// authentication, canonical tenant authorization, and bounded input validation.
    /// </summary>
    [HttpPost("{backupId}/restore")]
    [EventStoreDeferredHttpAction]
    [Authorize(Policy = AdminAuthorizationPolicies.Admin)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status501NotImplemented)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> TriggerRestore(
        string backupId,
        [FromQuery] string tenantId,
        [FromQuery] DateTimeOffset? pointInTime = null,
        [FromQuery] bool dryRun = false,
        CancellationToken ct = default) {
        _ = dryRun;
        _ = ct;
        await Task.CompletedTask.ConfigureAwait(false);
        if (!TenantCanonicalizer.TryCanonicalize(tenantId, out _)) {
            return AdminDeferredOperationResult.BadRequest(
                HttpContext,
                "Invalid Restore Request",
                "Tenant identifier must be a valid canonical tenant identifier.");
        }

        if (!AdminDeferredOperationResult.IsValidBackupId(backupId)) {
            return AdminDeferredOperationResult.BadRequest(
                HttpContext,
                "Invalid Restore Request",
                "Backup identifier must be 1 to 128 ASCII letters, digits, hyphens, or underscores.");
        }

        if (!AdminDeferredOperationResult.TryReadOptionalQueryParameter(HttpContext, "pointInTime", null, out _)
            || !AdminDeferredOperationResult.TryReadOptionalQueryParameter(HttpContext, "dryRun", null, out _)) {
            return AdminDeferredOperationResult.BadRequest(HttpContext, "Invalid Restore Request", "Specify each restore option once or omit it.");
        }

        if (pointInTime.HasValue && pointInTime.Value > DateTimeOffset.UtcNow) {
            return AdminDeferredOperationResult.BadRequest(
                HttpContext,
                "Invalid Restore Request",
                "Point-in-time cutoff cannot be in the future.");
        }

        return AdminDeferredOperationResult.Create(
            HttpContext,
            DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.BackupRestore));
    }

    /// <summary>
    /// Exports a single stream as downloadable content.
    /// </summary>
    [HttpPost("export-stream")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [Authorize(Policy = AdminAuthorizationPolicies.Admin)]
    [RequestSizeLimit(AdminRequestSizeLimits.OrdinaryJsonBody)]
    [ProducesResponseType(typeof(StreamExportResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ExportStream(
        [FromBody] StreamExportRequest request,
        CancellationToken ct = default) {
        try {
            ArgumentNullException.ThrowIfNull(request);

            StreamExportResult result = await backupCommandService
                .ExportStreamAsync(request, ct)
                .ConfigureAwait(false);
            return Ok(result);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(ExportStream), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(ExportStream), ex);
        }
    }

    /// <summary>
    /// Deferred stream import endpoint. Always returns typed HTTP 501 Not Implemented after
    /// authentication, canonical tenant authorization, body-size enforcement, and bounded input validation.
    /// </summary>
    [HttpPost("import-stream")]
    [EventStoreDeferredHttpAction]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [Authorize(Policy = AdminAuthorizationPolicies.Admin)]
    [RequestSizeLimit(AdminRequestSizeLimits.BackupImportJsonBody)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status501NotImplemented)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ImportStream(
        [FromQuery] string tenantId,
        [FromBody] string content,
        CancellationToken ct = default) {
        _ = ct;
        await Task.CompletedTask.ConfigureAwait(false);
        if (!TenantCanonicalizer.TryCanonicalize(tenantId, out _)) {
            return AdminDeferredOperationResult.BadRequest(
                HttpContext,
                "Invalid Stream Import Request",
                "Tenant identifier must be a valid canonical tenant identifier.");
        }

        if (string.IsNullOrWhiteSpace(content)) {
            return AdminDeferredOperationResult.BadRequest(
                HttpContext,
                "Invalid Stream Import Request",
                "Stream import content is required and must not be blank.");
        }

        if (Encoding.UTF8.GetByteCount(content) > AdminRequestSizeLimits.BackupImportJsonBody) {
            return AdminDeferredOperationResult.PayloadTooLarge(
                HttpContext,
                "Stream import content exceeds the maximum allowed size.");
        }

        return AdminDeferredOperationResult.Create(
            HttpContext,
            DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.StreamImport));
    }

    /// <summary>
    /// Story 22.7c — submits a restored-backup admission request. The response carries a safe
    /// admission status with reason code, watermark conflict description, and operator next action.
    /// Until the backup engine lands, the implementation returns <c>DeferredValidation</c>: callers
    /// must NOT serve protected content based on the response.
    /// </summary>
    /// <param name="request">The admission request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The admission result or a ProblemDetails describing the conflict.</returns>
    [HttpPost("admissions")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [Authorize(Policy = AdminAuthorizationPolicies.Admin)]
    [RequestSizeLimit(AdminRequestSizeLimits.OrdinaryJsonBody)]
    [ProducesResponseType(typeof(RestoredBackupAdmissionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SubmitAdmission(
        [FromBody] RestoredBackupAdmissionRequest request,
        CancellationToken ct = default) {
        try {
            ArgumentNullException.ThrowIfNull(request);
            if (!request.TryValidate(out string? rejectionReason)) {
                await AdminMutationAuditInvocation.RecordDenialIfHostedAsync(
                    HttpContext,
                    nameof(AdminBackupsController),
                    nameof(SubmitAdmission),
                    StatusCodes.Status400BadRequest,
                    AdminAuditReasonCodes.ValidationFailed,
                    request.TenantId,
                    ct).ConfigureAwait(false);
                return CreateProblemResult(
                    StatusCodes.Status400BadRequest,
                    "Invalid Admission Request",
                    rejectionReason);
            }

            AdminMutationAuditContext auditContext = new(
                AdminMutationAuditCatalog.BackupsAdmissionSubmit,
                AdminAuditScopeKind.Tenant,
                request.TenantId,
                AdminAuditSanitizer.BuildTargetIdentity("admission", request.AdmissionId),
                DomainOperationId: request.AdmissionId,
                EvidenceReferenceHint: AdminAuditSanitizer.BuildTargetIdentity("admission", request.AdmissionId),
                RequestParameterDiscriminator: JsonSerializer.Serialize(request with {
                    TenantId = request.TenantId.ToLowerInvariant(),
                    OperatorActorId = string.Empty,
                    CorrelationId = null,
                }));

            return await AdminMutationAuditInvocation.ExecuteAsync(
                HttpContext,
                auditContext,
                async (operationId, intent, token) => {
                    if (intent is not null) {
                        request = request with { TenantId = intent.TenantId!, OperatorActorId = intent.ActorSubject, CorrelationId = intent.CorrelationId };
                    }

                    try {
                        RestoredBackupAdmissionResult result = backupCommandService is DaprBackupCommandService dapr
                            ? await dapr.AdmitRestoredBackupAsync(request, intent, token).ConfigureAwait(false)
                            : await backupCommandService.AdmitRestoredBackupAsync(request, token).ConfigureAwait(false);
                        IActionResult mapped = MapAdmissionResult(result);
                        int statusCode = RestoredBackupAdmissionProblem.GetStatusCode(result.State);
                        AdminAuditState targetState = result.State switch {
                            RestoredBackupAdmissionState.Accepted => AdminAuditState.Succeeded,
                            RestoredBackupAdmissionState.Pending => AdminAuditState.Pending,
                            _ => AdminAuditState.Failed,
                        };
                        string reasonCode = result.State switch {
                            RestoredBackupAdmissionState.Accepted => AdminAuditReasonCodes.Completed,
                            RestoredBackupAdmissionState.Pending => AdminAuditReasonCodes.PendingEvidence,
                            _ => AdminAuditSanitizer.SanitizeSegment(result.ReasonCode, AdminAuditReasonCodes.DomainRejected),
                        };
                        return new AdminMutationExecutionOutcome(
                            targetState,
                            reasonCode,
                            auditContext.EvidenceReferenceHint,
                            new AdminAuditCachedOutcome(
                                targetState is AdminAuditState.Succeeded or AdminAuditState.Pending,
                                operationId,
                                AdminAuditHttpResultFactory.ToStateLabel(targetState),
                                targetState == AdminAuditState.Failed ? reasonCode : null,
                                RestoredBackupAdmissionProblem.GetSafeOperatorGuidance(result.State),
                                statusCode),
                            mapped);
                    }
                    catch (ArgumentException ex) {
                        IActionResult badRequest = CreateProblemResult(StatusCodes.Status400BadRequest, "Invalid Admission Request", ex.Message);
                        return new AdminMutationExecutionOutcome(
                            AdminAuditState.Failed,
                            AdminAuditReasonCodes.ValidationFailed,
                            auditContext.EvidenceReferenceHint,
                            new AdminAuditCachedOutcome(false, operationId, "failed", AdminAuditReasonCodes.ValidationFailed, "Invalid admission request.", StatusCodes.Status400BadRequest),
                            badRequest);
                    }
                },
                mapConvergedResultAsync: (record, token) => ReplayAdmissionAsync(record, request, token),
                ct: ct).ConfigureAwait(false);
        }
        catch (ArgumentException ex) {
            return CreateProblemResult(StatusCodes.Status400BadRequest, "Invalid Admission Request", ex.Message);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(SubmitAdmission), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(SubmitAdmission), ex);
        }
    }

    /// <summary>
    /// Story 22.7c — records an operator decision for an existing admission record.
    /// </summary>
    /// <param name="tenantId">The tenant scope of the admission.</param>
    /// <param name="admissionId">The admission identifier.</param>
    /// <param name="decision">The operator decision.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The updated admission result.</returns>
    [HttpPost("admissions/{tenantId}/{admissionId}/decision")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [Authorize(Policy = AdminAuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(RestoredBackupAdmissionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SubmitAdmissionDecision(
        string tenantId,
        string admissionId,
        [FromQuery] RestoredBackupAdmissionState decision,
        CancellationToken ct = default) {
        try {
            HumanClaimsAuthority authority = HumanClaimsNormalization.ForPrincipal(User);
            if (!authority.IsHumanBearer || authority.Subject is not { } operatorActorId) {
                await AdminMutationAuditInvocation.RecordDenialIfHostedAsync(
                    HttpContext,
                    nameof(AdminBackupsController),
                    nameof(SubmitAdmissionDecision),
                    StatusCodes.Status403Forbidden,
                    AdminAuditReasonCodes.ForbiddenPolicy,
                    validatedAuthorizedTenantId: null,
                    ct).ConfigureAwait(false);
                return AdminAuthorizationDenial.Forbidden(HttpContext);
            }

            if (!Enum.IsDefined(decision)) {
                await AdminMutationAuditInvocation.RecordDenialIfHostedAsync(
                    HttpContext,
                    nameof(AdminBackupsController),
                    nameof(SubmitAdmissionDecision),
                    StatusCodes.Status400BadRequest,
                    AdminAuditReasonCodes.ValidationFailed,
                    tenantId,
                    ct).ConfigureAwait(false);
                return CreateProblemResult(StatusCodes.Status400BadRequest, "Invalid Admission Decision", "Unknown restored-backup admission decision.");
            }

            AdminMutationAuditContext auditContext = new(
                AdminMutationAuditCatalog.BackupsAdmissionDecision,
                AdminAuditScopeKind.Tenant,
                tenantId,
                AdminAuditSanitizer.BuildTargetIdentity("admission", admissionId, decision.ToString()),
                EvidenceReferenceHint: AdminAuditSanitizer.BuildTargetIdentity("admission", admissionId));

            return await AdminMutationAuditInvocation.ExecuteAsync(
                HttpContext,
                auditContext,
                async (operationId, intent, token) => {
                    try {
                        RestoredBackupAdmissionResult result = backupCommandService is DaprBackupCommandService dapr
                            ? await dapr.SubmitRestoreAdmissionDecisionAsync(intent?.TenantId ?? tenantId, admissionId, decision,
                                operatorActorId, intent, token).ConfigureAwait(false)
                            : await backupCommandService.SubmitRestoreAdmissionDecisionAsync(tenantId, admissionId, decision,
                                intent?.ActorSubject ?? operatorActorId, token).ConfigureAwait(false);
                        IActionResult mapped = MapAdmissionResult(result);
                        int statusCode = RestoredBackupAdmissionProblem.GetStatusCode(result.State);
                        AdminAuditState targetState = result.State switch {
                            RestoredBackupAdmissionState.Accepted => AdminAuditState.Succeeded,
                            RestoredBackupAdmissionState.Pending => AdminAuditState.Pending,
                            _ => AdminAuditState.Succeeded,
                        };
                        return new AdminMutationExecutionOutcome(
                            targetState,
                            AdminAuditReasonCodes.Completed,
                            auditContext.EvidenceReferenceHint,
                            new AdminAuditCachedOutcome(
                                true,
                                operationId,
                                AdminAuditHttpResultFactory.ToStateLabel(targetState),
                                null,
                                RestoredBackupAdmissionProblem.GetSafeOperatorGuidance(result.State),
                                statusCode),
                            mapped);
                    }
                    catch (ArgumentException ex) {
                        IActionResult badRequest = CreateProblemResult(StatusCodes.Status400BadRequest, "Invalid Admission Decision", ex.Message);
                        return new AdminMutationExecutionOutcome(
                            AdminAuditState.Failed,
                            AdminAuditReasonCodes.ValidationFailed,
                            auditContext.EvidenceReferenceHint,
                            new AdminAuditCachedOutcome(false, operationId, "failed", AdminAuditReasonCodes.ValidationFailed, "Invalid admission decision.", StatusCodes.Status400BadRequest),
                            badRequest);
                    }
                    catch (KeyNotFoundException ex) {
                        IActionResult notFound = CreateProblemResult(StatusCodes.Status404NotFound, "Admission Not Found", ex.Message);
                        return new AdminMutationExecutionOutcome(
                            AdminAuditState.Failed,
                            AdminAuditReasonCodes.TargetNotFound,
                            auditContext.EvidenceReferenceHint,
                            new AdminAuditCachedOutcome(false, operationId, "failed", AdminAuditReasonCodes.TargetNotFound, "Admission record was not found.", StatusCodes.Status404NotFound),
                            notFound);
                    }
                    catch (InvalidOperationException ex) {
                        IActionResult conflict = CreateProblemResult(StatusCodes.Status409Conflict, "Admission Conflict", ex.Message);
                        return new AdminMutationExecutionOutcome(
                            AdminAuditState.Failed,
                            AdminAuditReasonCodes.TargetConflict,
                            auditContext.EvidenceReferenceHint,
                            new AdminAuditCachedOutcome(false, operationId, "failed", AdminAuditReasonCodes.TargetConflict, "Admission state transition conflict.", StatusCodes.Status409Conflict),
                            conflict);
                    }
                },
                mapConvergedResultAsync: (record, token) => ReplayAdmissionAsync(record, null, token),
                ct: ct).ConfigureAwait(false);
        }
        catch (ArgumentException ex) {
            return CreateProblemResult(StatusCodes.Status400BadRequest, "Invalid Admission Decision", ex.Message);
        }
        catch (KeyNotFoundException ex) {
            return CreateProblemResult(StatusCodes.Status404NotFound, "Admission Not Found", ex.Message);
        }
        catch (InvalidOperationException ex) {
            return CreateProblemResult(StatusCodes.Status409Conflict, "Admission Conflict", ex.Message);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(SubmitAdmissionDecision), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(SubmitAdmissionDecision), ex);
        }
    }

    /// <summary>
    /// Story 22.7c — gets the current status of a restored-backup admission record.
    /// </summary>
    /// <param name="tenantId">The tenant scope of the admission.</param>
    /// <param name="admissionId">The admission identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The admission status, or 404 when no record exists.</returns>
    [HttpGet("admissions/{tenantId}/{admissionId}")]
    [Authorize(Policy = AdminAuthorizationPolicies.ReadOnly)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(RestoredBackupAdmissionResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAdmission(
        string tenantId,
        string admissionId,
        CancellationToken ct = default) {
        try {
            RestoredBackupAdmissionResult? result = await backupQueryService
                .GetRestoreAdmissionAsync(tenantId, admissionId, ct)
                .ConfigureAwait(false);
            if (result is null) {
                return CreateProblemResult(
                    StatusCodes.Status404NotFound,
                    "Admission Not Found",
                    "No restored-backup admission record exists with the supplied identifier.");
            }

            return Ok(result);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetAdmission), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetAdmission), ex);
        }
    }

    /// <summary>
    /// Story 22.7c — records an operator-initiated crypto-shredding workflow request.
    /// </summary>
    [HttpPost("crypto-shredding/workflows")]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [Authorize(Policy = AdminAuthorizationPolicies.Admin)]
    [RequestSizeLimit(AdminRequestSizeLimits.OrdinaryJsonBody)]
    [ProducesResponseType(typeof(CryptoShreddingWorkflowDecision), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    public async Task<IActionResult> SubmitCryptoShreddingWorkflow(
        [FromBody] CryptoShreddingWorkflowRequest request,
        CancellationToken ct = default) {
        try {
            ArgumentNullException.ThrowIfNull(request);
            if (!request.TryValidate(out string? rejectionReason)) {
                await AdminMutationAuditInvocation.RecordDenialIfHostedAsync(
                    HttpContext,
                    nameof(AdminBackupsController),
                    nameof(SubmitCryptoShreddingWorkflow),
                    StatusCodes.Status400BadRequest,
                    AdminAuditReasonCodes.ValidationFailed,
                    request.Identity?.TenantId,
                    ct).ConfigureAwait(false);
                return CreateProblemResult(
                    StatusCodes.Status400BadRequest,
                    "Invalid Crypto-Shredding Workflow Request",
                    rejectionReason);
            }

            AdminMutationAuditContext auditContext = new(
                AdminMutationAuditCatalog.BackupsCryptoShreddingSubmit,
                AdminAuditScopeKind.Tenant,
                request.Identity.TenantId,
                AdminAuditSanitizer.BuildTargetIdentity("crypto-shredding", request.Identity.WorkflowId),
                DomainOperationId: request.Identity.WorkflowId,
                EvidenceReferenceHint: AdminAuditSanitizer.BuildTargetIdentity("workflow", request.Identity.WorkflowId),
                RequestParameterDiscriminator: JsonSerializer.Serialize(new {
                    Identity = request.Identity with { TenantId = request.Identity.TenantId.ToLowerInvariant() },
                    request.RequestedAction,
                }));

            return await AdminMutationAuditInvocation.ExecuteAsync(
                HttpContext,
                auditContext,
                async (operationId, intent, token) => {
                    if (intent is not null) {
                        request = request with { OperatorActorId = intent.ActorSubject, CorrelationId = intent.CorrelationId };
                    }

                    try {
                        CryptoShreddingWorkflowDecision result = await backupCommandService
                            .SubmitCryptoShreddingWorkflowAsync(request, token)
                            .ConfigureAwait(false);
                        IActionResult mapped = MapWorkflowResult(result);
                        int statusCode = CryptoShreddingWorkflowProblem.GetStatusCode(result.State);
                        AdminAuditState targetState = statusCode == StatusCodes.Status202Accepted
                            ? AdminAuditState.Pending
                            : AdminAuditState.Failed;
                        string reasonCode = targetState == AdminAuditState.Pending
                            ? AdminAuditReasonCodes.PendingEvidence
                            : AdminAuditSanitizer.SanitizeSegment(result.ReasonCode, AdminAuditReasonCodes.DomainRejected);
                        return new AdminMutationExecutionOutcome(
                            targetState,
                            reasonCode,
                            AdminAuditSanitizer.BuildTargetIdentity("workflow", result.Identity.WorkflowId),
                            new AdminAuditCachedOutcome(
                                targetState == AdminAuditState.Pending,
                                operationId,
                                AdminAuditHttpResultFactory.ToStateLabel(targetState),
                                targetState == AdminAuditState.Failed ? reasonCode : null,
                                CryptoShreddingWorkflowProblem.GetSafeOperatorGuidance(result.State),
                                statusCode),
                            mapped);
                    }
                    catch (ArgumentException ex) {
                        IActionResult badRequest = CreateProblemResult(StatusCodes.Status400BadRequest, "Invalid Crypto-Shredding Workflow Request", ex.Message);
                        return new AdminMutationExecutionOutcome(
                            AdminAuditState.Failed,
                            AdminAuditReasonCodes.ValidationFailed,
                            auditContext.EvidenceReferenceHint,
                            new AdminAuditCachedOutcome(false, operationId, "failed", AdminAuditReasonCodes.ValidationFailed, "Invalid crypto-shredding workflow request.", StatusCodes.Status400BadRequest),
                            badRequest);
                    }
                },
                mapConvergedResultAsync: async (record, token) => {
                    string workflowId = record.EvidenceReference is string reference && reference.StartsWith("workflow:", StringComparison.Ordinal)
                        ? reference["workflow:".Length..]
                        : request.Identity.WorkflowId;
                    CryptoShreddingWorkflowDecision? persisted = await backupQueryService
                        .GetCryptoShreddingWorkflowAsync(request.Identity.TenantId, workflowId, token)
                        .ConfigureAwait(false);
                    return persisted is not null && record.CachedOutcome?.HttpStatusCode == CryptoShreddingWorkflowProblem.GetStatusCode(persisted.State)
                        ? AdminAuditHttpResultFactory.EnrichResult(HttpContext, record, MapWorkflowResult(persisted with { IdempotentReplay = true }))
                        : AdminAuditHttpResultFactory.CreateConvergedResult(HttpContext, record);
                },
                ct: ct).ConfigureAwait(false);
        }
        catch (ArgumentException ex) {
            return CreateProblemResult(StatusCodes.Status400BadRequest, "Invalid Crypto-Shredding Workflow Request", ex.Message);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(SubmitCryptoShreddingWorkflow), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(SubmitCryptoShreddingWorkflow), ex);
        }
    }

    /// <summary>
    /// Story 22.7c — gets the current status of a crypto-shredding workflow record.
    /// </summary>
    [HttpGet("crypto-shredding/workflows/{tenantId}/{workflowId}")]
    [Authorize(Policy = AdminAuthorizationPolicies.ReadOnly)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(CryptoShreddingWorkflowDecision), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCryptoShreddingWorkflow(
        string tenantId,
        string workflowId,
        CancellationToken ct = default) {
        try {
            CryptoShreddingWorkflowDecision? result = await backupQueryService
                .GetCryptoShreddingWorkflowAsync(tenantId, workflowId, ct)
                .ConfigureAwait(false);
            if (result is null) {
                return CreateProblemResult(
                    StatusCodes.Status404NotFound,
                    "Workflow Not Found",
                    "No crypto-shredding workflow record exists with the supplied identifier.");
            }

            return Ok(result);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetCryptoShreddingWorkflow), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetCryptoShreddingWorkflow), ex);
        }
    }

    private async Task<IActionResult> ReplayAdmissionAsync(
        AdminAuditRecord record, RestoredBackupAdmissionRequest? submission, CancellationToken ct) {
        RestoredBackupAdmissionResult? original = null;
        if (record.CachedOutcome is not null && record.State is AdminAuditState.Succeeded or AdminAuditState.Pending or AdminAuditState.Failed) {
            if (backupCommandService is DaprBackupCommandService dapr) {
                original = await dapr.ReadAdmissionReceiptAsync(record, ct).ConfigureAwait(false);
            }
            else if (submission is not null && record.State == AdminAuditState.Succeeded) {
                // Older providers have no receipt API. Only reconstruct an already-proven terminal
                // acceptance with the original scope, actor and correlation. Never infer a decision.
                var accepted = await backupQueryService.GetRestoreAdmissionAsync(record.TenantId!, submission.AdmissionId, ct).ConfigureAwait(false);
                if (accepted is { State: RestoredBackupAdmissionState.Accepted }
                    && accepted.TenantId == record.TenantId && accepted.AdmissionId == record.OperationId
                    && accepted.CorrelationId == record.CorrelationId && accepted.DecisionActorId == record.ActorSubject
                    && accepted.BackupManifestId == submission.BackupManifestId && accepted.Domain == submission.Domain
                    && accepted.AggregateId == submission.AggregateId && accepted.FromSequence == submission.FromSequence
                    && accepted.ToSequence == submission.ToSequence) {
                    original = accepted;
                }
            }
        }

        return original is not null && record.CachedOutcome?.HttpStatusCode == RestoredBackupAdmissionProblem.GetStatusCode(original.State)
            ? AdminAuditHttpResultFactory.EnrichResult(HttpContext, record, MapAdmissionResult(original with { IdempotentReplay = true }))
            : AdminAuditHttpResultFactory.CreateConvergedResult(HttpContext, record);
    }

    private IActionResult MapAdmissionResult(RestoredBackupAdmissionResult result) {
        ArgumentNullException.ThrowIfNull(result);
        int statusCode = RestoredBackupAdmissionProblem.GetStatusCode(result.State);
        if (result.State == RestoredBackupAdmissionState.Accepted) {
            return Ok(result);
        }

        if (result.State == RestoredBackupAdmissionState.Pending) {
            return StatusCode(statusCode, result);
        }

        // Conflict states return a ProblemDetails surface carrying the safe admission metadata.
        var problem = new ProblemDetails {
            Status = statusCode,
            Type = RestoredBackupAdmissionProblem.TypeUri,
            Title = RestoredBackupAdmissionProblem.DefaultTitle,
            Detail = RestoredBackupAdmissionProblem.GetSafeOperatorGuidance(result.State),
            Instance = HttpContext.Request.Path,
        };
        problem.Extensions[RestoredBackupAdmissionProblem.ExtensionAdmissionId] = result.AdmissionId;
        problem.Extensions[RestoredBackupAdmissionProblem.ExtensionAdmissionState] = result.State.ToString();
        problem.Extensions[RestoredBackupAdmissionProblem.ExtensionReasonCode] = result.ReasonCode;
        problem.Extensions[RestoredBackupAdmissionProblem.ExtensionNextAction] = result.NextAction.ToString();
        problem.Extensions[RestoredBackupAdmissionProblem.ExtensionTenantId] = result.TenantId;
        problem.Extensions[RestoredBackupAdmissionProblem.ExtensionDomain] = result.Domain;
        problem.Extensions[RestoredBackupAdmissionProblem.ExtensionBackupManifestId] = result.BackupManifestId;
        problem.Extensions[RestoredBackupAdmissionProblem.ExtensionMetadataVersion] = result.ProtectionMetadataVersion;
        if (!string.IsNullOrWhiteSpace(result.WatermarkConflict)) {
            problem.Extensions[RestoredBackupAdmissionProblem.ExtensionWatermarkConflict] = result.WatermarkConflict;
        }

        if (!string.IsNullOrWhiteSpace(result.CorrelationId)) {
            problem.Extensions[RestoredBackupAdmissionProblem.ExtensionCorrelationId] = result.CorrelationId;
        }

        if (!string.IsNullOrWhiteSpace(result.AuditId)) {
            problem.Extensions[RestoredBackupAdmissionProblem.ExtensionAuditId] = result.AuditId;
        }

        if (statusCode == StatusCodes.Status503ServiceUnavailable) {
            Response.Headers.RetryAfter = "5";
        }

        return StatusCode(statusCode, problem);
    }

    private IActionResult MapWorkflowResult(CryptoShreddingWorkflowDecision result) {
        ArgumentNullException.ThrowIfNull(result);
        int statusCode = CryptoShreddingWorkflowProblem.GetStatusCode(result.State);
        if (statusCode == StatusCodes.Status202Accepted) {
            return StatusCode(statusCode, result);
        }

        var problem = new ProblemDetails {
            Status = statusCode,
            Type = CryptoShreddingWorkflowProblem.TypeUri,
            Title = CryptoShreddingWorkflowProblem.DefaultTitle,
            Detail = CryptoShreddingWorkflowProblem.GetSafeOperatorGuidance(result.State),
            Instance = HttpContext.Request.Path,
        };
        problem.Extensions[CryptoShreddingWorkflowProblem.ExtensionWorkflowId] = result.Identity.WorkflowId;
        problem.Extensions[CryptoShreddingWorkflowProblem.ExtensionWorkflowState] = result.State.ToString();
        problem.Extensions[CryptoShreddingWorkflowProblem.ExtensionReasonCode] = result.ReasonCode;
        problem.Extensions[CryptoShreddingWorkflowProblem.ExtensionNextAction] = result.NextAction.ToString();
        problem.Extensions[CryptoShreddingWorkflowProblem.ExtensionTenantId] = result.Identity.TenantId;
        problem.Extensions[CryptoShreddingWorkflowProblem.ExtensionDomain] = result.Identity.Domain;
        problem.Extensions[CryptoShreddingWorkflowProblem.ExtensionIrreversibleDecisionRecorded] = result.IrreversibleDecisionRecorded;
        if (!string.IsNullOrWhiteSpace(result.Identity.AggregateId)) {
            problem.Extensions[CryptoShreddingWorkflowProblem.ExtensionAggregateId] = result.Identity.AggregateId;
        }

        if (result.Identity.FromSequence.HasValue) {
            problem.Extensions[CryptoShreddingWorkflowProblem.ExtensionFromSequence] = result.Identity.FromSequence.Value;
        }

        if (result.Identity.ToSequence.HasValue) {
            problem.Extensions[CryptoShreddingWorkflowProblem.ExtensionToSequence] = result.Identity.ToSequence.Value;
        }

        if (!string.IsNullOrWhiteSpace(result.CorrelationId)) {
            problem.Extensions[CryptoShreddingWorkflowProblem.ExtensionCorrelationId] = result.CorrelationId;
        }

        if (!string.IsNullOrWhiteSpace(result.AuditId)) {
            problem.Extensions[CryptoShreddingWorkflowProblem.ExtensionAuditId] = result.AuditId;
        }

        return StatusCode(statusCode, problem);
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
