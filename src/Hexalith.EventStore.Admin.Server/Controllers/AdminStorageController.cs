using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Audit;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Routing;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Hexalith.EventStore.Admin.Server.Controllers;

/// <summary>
/// REST API controller for querying and managing storage, snapshots, and compaction.
/// </summary>
[Hexalith.EventStore.Contracts.Routing.EventStoreTechnicalHttpController]
[ApiController]
[Authorize(Policy = "EventStoreHuman")]
[Route("api/v1/admin/storage")]
[Tags("Admin - Storage")]
public class AdminStorageController(
    IStorageQueryService storageQueryService,
    IStorageCommandService storageCommandService,
    ILogger<AdminStorageController> logger) : ControllerBase {
    /// <summary>
    /// Gets the storage overview, for an explicit canonical tenant or authorized platform scope.
    /// </summary>
    [HttpGet("overview")]
    [Authorize(Policy = AdminAuthorizationPolicies.ReadOnly)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(StorageOverview), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetStorageOverview(
        [FromQuery] string? tenantId,
        CancellationToken ct = default) {
        if (!TryResolveStorageScope(tenantId, out string? resolvedTenant)) {
            return AdminAuthorizationDenial.Forbidden(HttpContext);
        }

        try {
            StorageOverview result = await storageQueryService
                .GetStorageOverviewAsync(resolvedTenant, ct)
                .ConfigureAwait(false);
            return Ok(result);
        }
        catch (UnauthorizedAccessException) {
            return AdminAuthorizationDenial.Forbidden(HttpContext);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetStorageOverview), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetStorageOverview), ex);
        }
    }

    /// <summary>
    /// Gets the streams with the highest storage usage, for an explicit canonical tenant or authorized platform scope.
    /// </summary>
    [HttpGet("hot-streams")]
    [Authorize(Policy = AdminAuthorizationPolicies.ReadOnly)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(IReadOnlyList<StreamStorageInfo>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetHotStreams(
        [FromQuery] string? tenantId,
        [FromQuery] int count = 100,
        CancellationToken ct = default) {
        if (!TryResolveStorageScope(tenantId, out string? resolvedTenant)) {
            return AdminAuthorizationDenial.Forbidden(HttpContext);
        }

        try {
            IReadOnlyList<StreamStorageInfo> result = await storageQueryService
                .GetHotStreamsAsync(resolvedTenant, count, ct)
                .ConfigureAwait(false);
            return Ok(result);
        }
        catch (UnauthorizedAccessException) {
            return AdminAuthorizationDenial.Forbidden(HttpContext);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetHotStreams), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetHotStreams), ex);
        }
    }

    /// <summary>
    /// Gets the snapshot policies, for an explicit canonical tenant or authorized platform scope.
    /// </summary>
    [HttpGet("snapshot-policies")]
    [Authorize(Policy = AdminAuthorizationPolicies.ReadOnly)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(IReadOnlyList<SnapshotPolicy>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetSnapshotPolicies(
        [FromQuery] string? tenantId,
        CancellationToken ct = default) {
        if (!TryResolveStorageScope(tenantId, out string? resolvedTenant)) {
            return AdminAuthorizationDenial.Forbidden(HttpContext);
        }

        try {
            IReadOnlyList<SnapshotPolicy> result = await storageQueryService
                .GetSnapshotPoliciesAsync(resolvedTenant, ct)
                .ConfigureAwait(false);
            return Ok(result);
        }
        catch (UnauthorizedAccessException) {
            return AdminAuthorizationDenial.Forbidden(HttpContext);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetSnapshotPolicies), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetSnapshotPolicies), ex);
        }
    }

    /// <summary>
    /// Gets compaction job history, for an explicit canonical tenant or authorized platform scope.
    /// </summary>
    [HttpGet("compaction-jobs")]
    [Authorize(Policy = AdminAuthorizationPolicies.ReadOnly)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(IReadOnlyList<CompactionJob>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetCompactionJobs(
        [FromQuery] string? tenantId = null,
        CancellationToken ct = default) {
        if (!TryResolveStorageScope(tenantId, out string? resolvedTenant)) {
            return AdminAuthorizationDenial.Forbidden(HttpContext);
        }

        try {
            IReadOnlyList<CompactionJob> result = await storageQueryService
                .GetCompactionJobsAsync(resolvedTenant, ct)
                .ConfigureAwait(false);
            return Ok(result);
        }
        catch (UnauthorizedAccessException) {
            return AdminAuthorizationDenial.Forbidden(HttpContext);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(GetCompactionJobs), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(GetCompactionJobs), ex);
        }
    }

    /// <summary>
    /// Deferred storage compaction endpoint. Always returns typed HTTP 501 Not Implemented after
    /// authentication, canonical tenant authorization, and bounded input validation.
    /// </summary>
    [HttpPost("{tenantId}/compact")]
    [EventStoreDeferredHttpAction]
    [Authorize(Policy = AdminAuthorizationPolicies.Operator)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status501NotImplemented)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> TriggerCompaction(
        string tenantId,
        [FromQuery] string? domain,
        CancellationToken ct = default) {
        _ = ct;
        await Task.CompletedTask.ConfigureAwait(false);
        if (!TenantCanonicalizer.TryCanonicalize(tenantId, out _)) {
            return AdminDeferredOperationResult.BadRequest(
                HttpContext,
                "Invalid Compaction Request",
                "Tenant identifier must be a valid canonical tenant identifier.");
        }

        if (!AdminDeferredOperationResult.TryReadOptionalQueryParameter(HttpContext, "domain", domain, out string? rawDomain)
            || !AdminDeferredOperationResult.IsValidOptionalDomain(rawDomain)) {
            return AdminDeferredOperationResult.BadRequest(
                HttpContext,
                "Invalid Compaction Request",
                "Domain identifier must be 1 to 128 ASCII letters, digits, dots, hyphens, or underscores.");
        }

        return AdminDeferredOperationResult.Create(
            HttpContext,
            DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.CompactionTrigger));
    }

    /// <summary>
    /// Creates a snapshot for a specific aggregate.
    /// </summary>
    [HttpPost("{tenantId}/{domain}/{aggregateId}/snapshot")]
    [Authorize(Policy = AdminAuthorizationPolicies.Operator)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(AdminOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> CreateSnapshot(
        string tenantId,
        string domain,
        string aggregateId,
        CancellationToken ct = default) {
        try {
            AdminMutationAuditContext auditContext = new(
                AdminMutationAuditCatalog.StorageSnapshotCreate,
                AdminAuditScopeKind.Tenant,
                tenantId,
                AdminAuditSanitizer.BuildTargetIdentity("stream", domain, aggregateId),
                RequestParameterDiscriminator: JsonSerializer.Serialize(new { domain, aggregateId }));

            return await AdminMutationAuditInvocation.ExecuteAsync(
                HttpContext,
                auditContext,
                async (operationId, token) => {
                    AdminOperationResult result = await storageCommandService
                        .CreateSnapshotAsync(tenantId, domain, aggregateId, token)
                        .ConfigureAwait(false);
                    IActionResult mapped = MapOperationResult(result);
                    string? evidenceRef = !string.IsNullOrWhiteSpace(result?.OperationId)
                        ? AdminAuditSanitizer.BuildTargetIdentity("snapshot-job", result.OperationId)
                        : null;
                    return AdminMutationAuditInvocation.ClassifyOperationResult(
                        operationId,
                        result,
                        mapped,
                        isAsyncPending: false,
                        evidenceReference: evidenceRef);
                },
                ct: ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (IsServiceUnavailable(ex)) {
            return ServiceUnavailable(nameof(CreateSnapshot), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(CreateSnapshot), ex);
        }
    }

    /// <summary>
    /// Sets the automatic snapshot policy for an aggregate type.
    /// </summary>
    [HttpPut("{tenantId}/{domain}/{aggregateType}/snapshot-policy")]
    [Authorize(Policy = AdminAuthorizationPolicies.Operator)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(AdminOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SetSnapshotPolicy(
        string tenantId,
        string domain,
        string aggregateType,
        [FromQuery] int intervalEvents,
        CancellationToken ct = default) {
        try {
            AdminMutationAuditContext auditContext = new(
                AdminMutationAuditCatalog.StorageSnapshotPolicySet,
                AdminAuditScopeKind.Tenant,
                tenantId,
                AdminAuditSanitizer.BuildTargetIdentity("snapshot-policy", domain, aggregateType),
                EvidenceReferenceHint: AdminAuditSanitizer.BuildTargetIdentity("snapshot-policy", tenantId, domain, aggregateType),
                RequestParameterDiscriminator: JsonSerializer.Serialize(new { domain, aggregateType, intervalEvents }));

            return await AdminMutationAuditInvocation.ExecuteAsync(
                HttpContext,
                auditContext,
                async (operationId, token) => {
                    AdminOperationResult result = await storageCommandService
                        .SetSnapshotPolicyAsync(tenantId, domain, aggregateType, intervalEvents, token)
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
            return ServiceUnavailable(nameof(SetSnapshotPolicy), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(SetSnapshotPolicy), ex);
        }
    }

    /// <summary>
    /// Deletes the automatic snapshot policy for an aggregate type.
    /// </summary>
    [HttpDelete("{tenantId}/{domain}/{aggregateType}/snapshot-policy")]
    [Authorize(Policy = AdminAuthorizationPolicies.Operator)]
    [ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
    [ProducesResponseType(typeof(AdminOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> DeleteSnapshotPolicy(
        string tenantId,
        string domain,
        string aggregateType,
        CancellationToken ct = default) {
        try {
            AdminMutationAuditContext auditContext = new(
                AdminMutationAuditCatalog.StorageSnapshotPolicyDelete,
                AdminAuditScopeKind.Tenant,
                tenantId,
                AdminAuditSanitizer.BuildTargetIdentity("snapshot-policy", domain, aggregateType),
                EvidenceReferenceHint: AdminAuditSanitizer.BuildTargetIdentity("snapshot-policy", tenantId, domain, aggregateType),
                RequestParameterDiscriminator: JsonSerializer.Serialize(new { domain, aggregateType }));

            return await AdminMutationAuditInvocation.ExecuteAsync(
                HttpContext,
                auditContext,
                async (operationId, token) => {
                    AdminOperationResult result = await storageCommandService
                        .DeleteSnapshotPolicyAsync(tenantId, domain, aggregateType, token)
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
            return ServiceUnavailable(nameof(DeleteSnapshotPolicy), ex);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            return UnexpectedError(nameof(DeleteSnapshotPolicy), ex);
        }
    }

    private IActionResult MapOperationResult(AdminOperationResult? result) {
        if (result is null) {
            return CreateProblemResult(StatusCodes.Status500InternalServerError, "Internal Server Error", "No result returned from the service.");
        }

        if (result.Success) {
            return Ok(result);
        }

        if (IsTypedBusinessOutcome(result.ErrorCode)) {
            return Ok(result);
        }

        return result.ErrorCode switch {
            "NotFound" => CreateProblemResult(StatusCodes.Status404NotFound, "Not Found", result.Message),
            "Unauthorized" => CreateProblemResult(StatusCodes.Status403Forbidden, "Forbidden", result.Message),
            "InvalidOperation" => CreateProblemResult(StatusCodes.Status422UnprocessableEntity, "Invalid Operation", result.Message),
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

    private static bool IsTypedBusinessOutcome(string? errorCode)
        => errorCode is "Blocked"
            or "RejectedValidation"
            or "RejectedUnauthorized"
            or "NotFound"
            or "UpstreamUnavailable"
            or "UnsupportedBackend"
            or "UnexpectedError";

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

    private bool TryResolveStorageScope(string? requestedTenantId, out string? resolvedTenant) {
        bool hasValidatedPlatformScope = HttpContext.Items.TryGetValue(AdminPlatformScopeCatalog.ValidatedContextKey, out object? validated)
            && string.Equals(validated as string, AdminPlatformScopeCatalog.Namespace, StringComparison.Ordinal);
        if (requestedTenantId is null) {
            resolvedTenant = null;
            return hasValidatedPlatformScope;
        }

        if (hasValidatedPlatformScope) {
            resolvedTenant = null;
            return false;
        }

        bool valid = TenantCanonicalizer.TryCanonicalize(requestedTenantId, out string canonicalTenant);
        resolvedTenant = valid ? canonicalTenant : null;
        return valid;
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
