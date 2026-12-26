using Hexalith.EventStore.ServiceDefaults.Routing;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

using EventStoreTenantValidator = Hexalith.EventStore.Authorization.ITenantValidator;

namespace Hexalith.EventStore.Controllers;

/// <summary>
/// EventStore-owned admin storage write routes.
/// </summary>
[Hexalith.EventStore.Contracts.Routing.EventStoreTechnicalHttpController]
[ApiController]
[Authorize(Policy = Hexalith.EventStore.ServiceDefaults.Authentication.EventStoreHttpHostSecurityExtensions.HumanPolicy)]
[ServiceFilter(typeof(AdminTenantAuthorizationFilter), Order = -2001)]
[Route("api/v1/admin/storage")]
[Tags("Admin - Storage Writes")]
public sealed class AdminStorageCommandController(
    IActorProxyFactory actorProxyFactory,
    DaprClient daprClient,
    DaprSnapshotPolicyRepository snapshotPolicyRepository,
    EventStoreTenantValidator tenantValidator,
    IRbacValidator rbacValidator,
    IOptions<CommandStatusOptions> commandStatusOptions,
    ILogger<AdminStorageCommandController> logger) : ControllerBase {
    private const int MaxJobsPerIndex = 100;
    private const int MaxEtagRetries = 3;

    private readonly string _stateStoreName = commandStatusOptions.Value.StateStoreName;

    /// <summary>
    /// Sets an exact automatic snapshot policy.
    /// </summary>
    /// <param name="request">Policy set request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A typed admin operation result.</returns>
    [HttpPut("snapshot-policy")]
    [ProducesResponseType(typeof(AdminOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AdminOperationResult>> SetSnapshotPolicy(
        [FromBody] SnapshotPolicySetRequest? request,
        CancellationToken ct = default) {
        if (request is null) {
            return Ok(new AdminOperationResult(
                false,
                "snapshot-policy-set-request-invalid",
                "Snapshot policy request body is required.",
                "RejectedValidation"));
        }

        AdminOperationResult? validationResult = DaprSnapshotPolicyRepository.Validate(request);
        if (validationResult is not null) {
            return Ok(validationResult);
        }

        if (!TenantCanonicalizer.TryCanonicalize(request.TenantId, out string canonicalTenant))
        {
            return Ok(new AdminOperationResult(false, "snapshot-policy-set-request-invalid",
                "Tenant is invalid or reserved.", "RejectedValidation"));
        }
        request = request with { TenantId = canonicalTenant };

        AdminOperationResult? authResult = await AuthorizePolicyMutationAsync(
            request.TenantId,
            request.Domain,
            request.AggregateType,
            "snapshot-policy-set",
            ct).ConfigureAwait(false);
        if (authResult is not null) {
            return Ok(authResult);
        }

        return Ok(await snapshotPolicyRepository.SetPolicyAsync(request, ct).ConfigureAwait(false));
    }

    /// <summary>
    /// Deletes an exact automatic snapshot policy.
    /// </summary>
    /// <param name="request">Policy delete request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A typed admin operation result.</returns>
    [HttpDelete("snapshot-policy")]
    [ProducesResponseType(typeof(AdminOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AdminOperationResult>> DeleteSnapshotPolicy(
        [FromBody] SnapshotPolicyDeleteRequest? request,
        CancellationToken ct = default) {
        if (request is null) {
            return Ok(new AdminOperationResult(
                false,
                "snapshot-policy-delete-request-invalid",
                "Snapshot policy request body is required.",
                "RejectedValidation"));
        }

        AdminOperationResult? validationResult = DaprSnapshotPolicyRepository.Validate(request);
        if (validationResult is not null) {
            return Ok(validationResult);
        }

        if (!TenantCanonicalizer.TryCanonicalize(request.TenantId, out string canonicalTenant))
        {
            return Ok(new AdminOperationResult(false, "snapshot-policy-delete-request-invalid",
                "Tenant is invalid or reserved.", "RejectedValidation"));
        }
        request = request with { TenantId = canonicalTenant };

        AdminOperationResult? authResult = await AuthorizePolicyMutationAsync(
            request.TenantId,
            request.Domain,
            request.AggregateType,
            "snapshot-policy-delete",
            ct).ConfigureAwait(false);
        if (authResult is not null) {
            return Ok(authResult);
        }

        return Ok(await snapshotPolicyRepository.DeletePolicyAsync(request, ct).ConfigureAwait(false));
    }

    /// <summary>
    /// Creates a manual aggregate snapshot inside the target aggregate actor boundary.
    /// </summary>
    /// <param name="request">Manual snapshot request payload.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A typed admin operation result.</returns>
    [HttpPost("snapshot")]
    [ProducesResponseType(typeof(AdminOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<AdminOperationResult>> CreateSnapshot(
        [FromBody] ManualSnapshotRequest? request,
        CancellationToken ct = default) {
        if (request is null) {
            return Ok(new AdminOperationResult(
                false,
                "manual-snapshot-request-invalid",
                "Manual snapshot request body is required.",
                "RejectedValidation"));
        }

        string requestOperationId = CreateRequestOperationId(request);
        if (!HasRequiredFields(request)) {
            return Ok(new AdminOperationResult(
                false,
                requestOperationId,
                "Tenant, domain, and aggregate identifier are required.",
                "RejectedValidation"));
        }

        if (!TenantCanonicalizer.TryCanonicalize(request.TenantId, out string canonicalTenant))
        {
            return Ok(new AdminOperationResult(false, requestOperationId,
                "Tenant is invalid or reserved.", "RejectedValidation"));
        }
        if (!HasUnambiguousTenantScope())
        {
            return Ok(new AdminOperationResult(false, requestOperationId,
                "Tenant scope or grants are invalid or ambiguous.", "RejectedUnauthorized"));
        }
        request = request with { TenantId = canonicalTenant };
        requestOperationId = CreateRequestOperationId(request);

        if (HumanAdminPolicyRequirement.GetRole(User) is not ("Operator" or "Admin")) {
            return Ok(new AdminOperationResult(false, requestOperationId,
                "Operator permission is required.", "RejectedUnauthorized"));
        }

        TenantValidationResult tenantResult = await tenantValidator
            .ValidateAsync(User, request.TenantId, ct, request.AggregateId)
            .ConfigureAwait(false);
        if (!tenantResult.IsAuthorized) {
            return Ok(new AdminOperationResult(
                false,
                requestOperationId,
                tenantResult.Reason ?? "Tenant access denied.",
                "RejectedUnauthorized"));
        }

        RbacValidationResult rbacResult = await rbacValidator
            .ValidateAsync(User, request.TenantId, request.Domain, "command:replay", "command", ct, request.AggregateId)
            .ConfigureAwait(false);
        if (!rbacResult.IsAuthorized) {
            return Ok(new AdminOperationResult(
                false,
                requestOperationId,
                rbacResult.Reason ?? "Operator permission is required.",
                "RejectedUnauthorized"));
        }

        AggregateIdentity identity;
        try {
            identity = new AggregateIdentity(request.TenantId, request.Domain, request.AggregateId);
        }
        catch (ArgumentException ex) {
            logger.LogWarning(
                ex,
                "Manual snapshot request rejected by tuple validation: TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}",
                request.TenantId,
                request.Domain,
                request.AggregateId);
            return Ok(new AdminOperationResult(
                false,
                requestOperationId,
                "Invalid tenant, domain, or aggregate identifier.",
                "RejectedValidation"));
        }

        IAggregateActor actor = actorProxyFactory.CreateActorProxy<IAggregateActor>(
            new ActorId(identity.ActorId),
            "AggregateActor");

        ManualSnapshotResult actorResult = await RouteCatalogRemoteExecution.InvokeAsync(() => actor.CreateManualSnapshotAsync(request.CorrelationId), ct)
            .ConfigureAwait(false);

        string operationId = actorResult.SequenceNumber > 0
            ? CreateSequenceOperationId(identity, actorResult.SequenceNumber)
            : requestOperationId;
        DateTimeOffset now = DateTimeOffset.UtcNow;

        SnapshotJob? job = CreateJob(operationId, identity, actorResult, now);
        if (job is not null) {
            bool evidenceWritten = await WriteJobEvidenceAsync(job, ct).ConfigureAwait(false);
            if (!evidenceWritten) {
                return Ok(new AdminOperationResult(
                    false,
                    operationId,
                    "Manual snapshot completed but job evidence could not be recorded.",
                    "JobEvidenceWriteFailed"));
            }
        }

        return Ok(CreateOperationResult(operationId, actorResult));
    }

    private static AdminOperationResult CreateOperationResult(string operationId, ManualSnapshotResult result)
        => result.Outcome switch {
            ManualSnapshotOutcome.Created => new(true, operationId, "Manual snapshot created.", null),
            ManualSnapshotOutcome.AlreadyCurrent => new(true, operationId, "Snapshot is already current.", null),
            ManualSnapshotOutcome.NotFound => new(false, operationId, "Aggregate stream was not found.", "NotFound"),
            ManualSnapshotOutcome.UnreadableProtected => new(false, operationId, result.Message ?? "Snapshot data cannot be safely read.", result.ReasonCode ?? "UnreadableProtected"),
            _ => new(false, operationId, result.Message ?? "Manual snapshot creation failed.", result.ReasonCode ?? "InfrastructureFailure"),
        };

    private static SnapshotJob? CreateJob(
        string operationId,
        AggregateIdentity identity,
        ManualSnapshotResult result,
        DateTimeOffset now) {
        SnapshotJobStatus status = result.Outcome switch {
            ManualSnapshotOutcome.Created => SnapshotJobStatus.Done,
            ManualSnapshotOutcome.AlreadyCurrent => SnapshotJobStatus.AlreadyCurrent,
            _ => SnapshotJobStatus.Failed,
        };

        return new SnapshotJob(
            operationId,
            identity.TenantId,
            identity.Domain,
            identity.AggregateId,
            result.SequenceNumber,
            status,
            now,
            now,
            result.SnapshotKey ?? identity.SnapshotKey,
            status == SnapshotJobStatus.Failed ? result.ReasonCode : null,
            status == SnapshotJobStatus.Failed ? result.Message : null);
    }

    private async Task<bool> WriteJobEvidenceAsync(SnapshotJob job, CancellationToken ct) {
        bool withholdGlobal = await IsGlobalSnapshotJobRebuildIncompleteAsync(ct).ConfigureAwait(false);
        bool tenantWritten = await UpsertJobIndexAsync(
            StorageIndexKeys.TenantSnapshotJobs(job.TenantId),
            expectedTenantId: job.TenantId,
            job,
            ct).ConfigureAwait(false);
        bool globalWritten = tenantWritten && (withholdGlobal || await UpsertJobIndexAsync(
            StorageIndexKeys.GlobalSnapshotJobs,
            expectedTenantId: null,
            job,
            ct).ConfigureAwait(false));
        return tenantWritten && globalWritten;
    }

    private async Task<bool> IsGlobalSnapshotJobRebuildIncompleteAsync(CancellationToken ct) {
        try {
            StorageIndexRebuildCheckpoint? checkpoint = await RouteCatalogRemoteExecution.InvokeAsync(() => daprClient
                .GetStateAsync<StorageIndexRebuildCheckpoint>(_stateStoreName, StorageIndexKeys.RebuildCheckpoint, ConsistencyMode.Strong, cancellationToken: ct), ct)
                .ConfigureAwait(false);
            return checkpoint is { GlobalSnapshotJobsCompleted: false };
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException) {
            return true;
        }
    }

    private async Task<bool> UpsertJobIndexAsync(string key, string? expectedTenantId, SnapshotJob job, CancellationToken ct) {
        for (int attempt = 0; attempt < MaxEtagRetries; attempt++) {
            ScopedStorageIndex<SnapshotJob>? existing;
            string etag;
            try {
                (existing, etag) = await RouteCatalogRemoteExecution.InvokeAsync(() => daprClient
                    .GetStateAndETagAsync<ScopedStorageIndex<SnapshotJob>>(_stateStoreName, key, ConsistencyMode.Strong, cancellationToken: ct), ct)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is JsonException or ArgumentException) {
                logger.LogWarning(
                    ex,
                    "Refusing to update manual snapshot job index with unreadable payload: IndexKey={IndexKey}, OperationId={OperationId}",
                    key,
                    job.OperationId);
                return false;
            }

            if (existing is not null
                && !StorageIndexScopeValidator.TryValidateSnapshotJobs(existing, expectedTenantId, out string? failureReason)) {
                logger.LogWarning(
                    "Refusing to update manual snapshot job index with unverified scope: IndexKey={IndexKey}, OperationId={OperationId}, Reason={Reason}",
                    key,
                    job.OperationId,
                    failureReason);
                return false;
            }

            List<SnapshotJob> updated = [.. (existing?.Items ?? [])
                .Where(j => !string.Equals(j.OperationId, job.OperationId, StringComparison.Ordinal))
                .Append(job)
                .OrderByDescending(j => j.CompletedAtUtc ?? j.StartedAtUtc)
                .ThenBy(j => j.OperationId, StringComparer.Ordinal)
                .Take(MaxJobsPerIndex)];

            ScopedStorageIndex<SnapshotJob> envelope = expectedTenantId is null
                ? ScopedStorageIndex<SnapshotJob>.Global(updated)
                : ScopedStorageIndex<SnapshotJob>.ForTenant(expectedTenantId, updated);

            bool saved = await RouteCatalogRemoteExecution.InvokeAsync(() => daprClient
                .TrySaveStateAsync(_stateStoreName, key, envelope, etag, cancellationToken: ct), ct)
                .ConfigureAwait(false);
            if (saved) {
                return true;
            }
        }

        logger.LogWarning(
            "Failed to update manual snapshot job index after retries: IndexKey={IndexKey}, OperationId={OperationId}",
            key,
            job.OperationId);
        return false;
    }

    private static string CreateRequestOperationId(ManualSnapshotRequest request)
        => $"manual-snapshot-request-{Hash($"{request.TenantId ?? string.Empty}|{request.Domain ?? string.Empty}|{request.AggregateId ?? string.Empty}|{request.CorrelationId ?? string.Empty}")}";

    private static string CreateSequenceOperationId(AggregateIdentity identity, long sequence)
        => $"manual-snapshot-{Hash($"{identity.TenantId}|{identity.Domain}|{identity.AggregateId}|{sequence}")}";

    private static bool HasRequiredFields(ManualSnapshotRequest request)
        => !string.IsNullOrWhiteSpace(request.TenantId)
        && !string.IsNullOrWhiteSpace(request.Domain)
        && !string.IsNullOrWhiteSpace(request.AggregateId);

    private bool HasUnambiguousTenantScope()
        => !Request.Headers.ContainsKey("X-Hexalith-Tenant")
        && !Request.Headers.ContainsKey("X-Hexalith-Scope")
        && !Request.Query.ContainsKey("tenantId")
        && !Request.Query.ContainsKey("tenant")
        && !(RouteData?.Values.ContainsKey("tenantId") ?? false)
        && !(RouteData?.Values.ContainsKey("tenant") ?? false)
        && HumanClaimsNormalization.ForPrincipal(User).IsValid;

    private async Task<AdminOperationResult?> AuthorizePolicyMutationAsync(
        string? tenantId,
        string? domain,
        string? aggregateType,
        string operationPrefix,
        CancellationToken ct) {
        string safeTenantId = tenantId ?? string.Empty;
        string safeDomain = domain ?? string.Empty;
        string safeAggregateType = aggregateType ?? string.Empty;
        string operationId = $"{operationPrefix}-{Hash($"{safeTenantId}|{safeDomain}|{safeAggregateType}")}";

        if (!HasUnambiguousTenantScope())
        {
            return new AdminOperationResult(false, operationId,
                "Tenant scope or grants are invalid or ambiguous.", "RejectedUnauthorized");
        }

        if (!HasSnapshotPolicyAccess(User)) {
            return new AdminOperationResult(
                false,
                operationId,
                "Operator permission is required.",
                "RejectedUnauthorized");
        }

        TenantValidationResult tenantResult = await tenantValidator
            .ValidateAsync(User, safeTenantId, ct, safeAggregateType)
            .ConfigureAwait(false);
        if (!tenantResult.IsAuthorized) {
            return new AdminOperationResult(
                false,
                operationId,
                tenantResult.Reason ?? "Tenant access denied.",
                "RejectedUnauthorized");
        }

        RbacValidationResult rbacResult = await rbacValidator
            .ValidateAsync(User, safeTenantId, safeDomain, "snapshot:policy", "admin", ct, safeAggregateType)
            .ConfigureAwait(false);
        return rbacResult.IsAuthorized
            ? null
            : new AdminOperationResult(
                false,
                operationId,
                rbacResult.Reason ?? "Operator permission is required.",
                "RejectedUnauthorized");
    }

    private static bool HasSnapshotPolicyAccess(System.Security.Claims.ClaimsPrincipal user)
    {
        if (HumanAdminPolicyRequirement.GetRole(user) is "Operator" or "Admin")
        {
            return true;
        }

        HumanClaimsAuthority authority = HumanClaimsNormalization.ForPrincipal(user);
        return authority.IsValid && authority.IsHumanBearer && authority.Tenants.Count > 0
            && (authority.Permissions.Contains("admin:*") || authority.Permissions.Contains("storage:*")
                || authority.Permissions.Contains("snapshot:policy"));
    }

    private static string Hash(string value) {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
