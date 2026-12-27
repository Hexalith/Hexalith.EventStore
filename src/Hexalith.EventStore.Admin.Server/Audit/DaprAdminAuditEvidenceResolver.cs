using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Consistency;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Helpers;
using Hexalith.EventStore.Admin.Server.Services;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Problems;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Contracts.Streams;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Reads authoritative persisted business state across Admin-owned and EventStore-owned state stores
/// to reconcile open or crashed Admin mutation audit records without re-executing mutations.
/// </summary>
internal sealed class DaprAdminAuditEvidenceResolver : IAdminAuditEvidenceResolver {
    private const string ConsistencyCheckKeyPrefix = "admin:consistency:";

    private readonly DaprClient _daprClient;
    private readonly ILogger<DaprAdminAuditEvidenceResolver> _logger;
    private readonly AdminServerOptions _options;
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new instance of the <see cref="DaprAdminAuditEvidenceResolver"/> class.</summary>
    /// <param name="daprClient">The DAPR client.</param>
    /// <param name="options">Admin server options.</param>
    /// <param name="logger">Logger instance.</param>
    /// <param name="timeProvider">Optional time provider.</param>
    public DaprAdminAuditEvidenceResolver(
        DaprClient daprClient,
        IOptions<AdminServerOptions> options,
        ILogger<DaprAdminAuditEvidenceResolver> logger,
        TimeProvider? timeProvider = null) {
        ArgumentNullException.ThrowIfNull(daprClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        _daprClient = daprClient;
        _options = options.Value;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public async Task<AdminAuditEvidenceResolution> ResolveAsync(AdminAuditRecord record, CancellationToken ct = default) {
        ArgumentNullException.ThrowIfNull(record);

        try {
            return record.Action switch {
                AdminMutationAuditCatalog.ConsistencyCheckTrigger => await ResolveConsistencyCheckAsync(record, ct).ConfigureAwait(false),
                // CancelCheck rejects repeats. A Cancelled check alone never identifies the winning request.
                AdminMutationAuditCatalog.ConsistencyCheckCancel => new(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved),
                AdminMutationAuditCatalog.BackupsAdmissionSubmit
                    or AdminMutationAuditCatalog.BackupsAdmissionDecision => await ResolveBackupAdmissionAsync(record, ct).ConfigureAwait(false),
                AdminMutationAuditCatalog.BackupsCryptoShreddingSubmit => await ResolveCryptoShreddingAsync(record, ct).ConfigureAwait(false),
                AdminMutationAuditCatalog.StorageSnapshotCreate => await ResolveSnapshotJobAsync(record, ct).ConfigureAwait(false),
                AdminMutationAuditCatalog.ProjectionsReset
                    or AdminMutationAuditCatalog.ProjectionsReplay => await ResolveProjectionRebuildAsync(record, ct).ConfigureAwait(false),
                AdminMutationAuditCatalog.TenantsCreate
                    or AdminMutationAuditCatalog.TenantsDisable
                    or AdminMutationAuditCatalog.TenantsEnable
                    or AdminMutationAuditCatalog.TenantsUserAdd
                    or AdminMutationAuditCatalog.TenantsUserRemove
                    or AdminMutationAuditCatalog.TenantsUserChangeRole => await ResolveTenantCommandAsync(record, ct).ConfigureAwait(false),
                _ => new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved),
            };
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) {
            throw;
        }
        catch (Exception ex) {
            _logger.LogDebug(
                "Authoritative evidence probe deferred. AuditId={AuditId} Action={Action} FailureType={FailureType}",
                record.AuditId,
                record.Action,
                ex.GetType().Name);
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }
    }

    private async Task<AdminAuditEvidenceResolution> ResolveConsistencyCheckAsync(
        AdminAuditRecord record,
        CancellationToken ct) {
        string? checkId = ExtractSuffixAfterPrefix(record.EvidenceReference, "consistency-check:");
        // Never claim NoEffectObserved when checkId is unknown: TriggerCheckAsync generates random checkIds
        // inside DaprConsistencyCommandService after preflight admission, so absence cannot be proven without an ID.
        if (string.IsNullOrWhiteSpace(checkId)) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        string key = $"{ConsistencyCheckKeyPrefix}{checkId}";
        ConsistencyCheckResult? check = await RouteCatalogRemoteExecution.InvokeAsync(
            () => _daprClient.GetStateAsync<ConsistencyCheckResult>(_options.StateStoreName, key, ConsistencyMode.Strong, cancellationToken: ct),
            ct).ConfigureAwait(false);

        if (check is null || check.CheckId != checkId || check.TenantId != record.TenantId) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        string evidenceRef = $"consistency-check:{check.CheckId}";
        return check.Status switch {
            ConsistencyCheckStatus.Completed => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Succeeded,
                AdminAuditReasonCodes.ReconciledSucceeded,
                evidenceRef,
                new AdminAuditCachedOutcome(true, record.OperationId, "succeeded", null, "Consistency check completed.", StatusCodes.Status200OK)),
            ConsistencyCheckStatus.Cancelled => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Cancelled,
                AdminAuditReasonCodes.ReconciledCancelled,
                evidenceRef,
                new AdminAuditCachedOutcome(false, record.OperationId, "cancelled", "Cancelled", "Consistency check was cancelled.", StatusCodes.Status200OK)),
            ConsistencyCheckStatus.Failed => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Failed,
                AdminAuditReasonCodes.ReconciledFailed,
                evidenceRef,
                new AdminAuditCachedOutcome(false, record.OperationId, "failed", "Failed", "Consistency check failed.", StatusCodes.Status422UnprocessableEntity)),
            ConsistencyCheckStatus.Running when _timeProvider.GetUtcNow() > check.TimeoutUtc => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Failed,
                AdminAuditReasonCodes.ReconciledFailed,
                evidenceRef,
                new AdminAuditCachedOutcome(false, record.OperationId, "failed", "Timeout", "Consistency check timed out.", StatusCodes.Status422UnprocessableEntity)),
            _ => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Pending,
                AdminAuditReasonCodes.ReconciledPending,
                evidenceRef,
                new AdminAuditCachedOutcome(true, record.OperationId, "pending", null, "Consistency check is in progress.", StatusCodes.Status202Accepted)),
        };
    }

    private async Task<AdminAuditEvidenceResolution> ResolveBackupAdmissionAsync(AdminAuditRecord record, CancellationToken ct) {
        if (string.IsNullOrWhiteSpace(record.TenantId)) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        bool submission = record.Action == AdminMutationAuditCatalog.BackupsAdmissionSubmit;
        var original = await BackupAdmissionReceipt.ReadAsync(_daprClient, _options.StateStoreName, record, ct).ConfigureAwait(false);
        if (original is null) {
            // Absence permits takeover of a create-only submission only if no business row exists.
            // A mutable row alone cannot establish which operation produced it.
            if (submission && record.State == AdminAuditState.Accepted && record.TargetIdentity == $"admission:{record.OperationId}") {
                string key = DaprBackupCommandService.AdmissionKey(record.TenantId, record.OperationId);
                var existing = await RouteCatalogRemoteExecution.InvokeAsync(
                    () => _daprClient.GetStateAsync<RestoredBackupAdmissionResult>(_options.StateStoreName, key,
                        ConsistencyMode.Strong, cancellationToken: ct), ct).ConfigureAwait(false);
                if (existing is null) {
                    return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.NoEffectObserved, AdminAuditReasonCodes.Accepted);
                }
            }

            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        var (disposition, reason, label) = original.State switch {
            RestoredBackupAdmissionState.Pending => (AdminAuditEvidenceDisposition.Pending, AdminAuditReasonCodes.ReconciledPending, "pending"),
            RestoredBackupAdmissionState.Accepted => (AdminAuditEvidenceDisposition.Succeeded, AdminAuditReasonCodes.ReconciledSucceeded, "succeeded"),
            _ when submission => (AdminAuditEvidenceDisposition.Failed, AdminAuditReasonCodes.ReconciledFailed, "failed"),
            _ => (AdminAuditEvidenceDisposition.Succeeded, AdminAuditReasonCodes.ReconciledSucceeded, "succeeded"),
        };
        bool success = disposition != AdminAuditEvidenceDisposition.Failed;
        return new AdminAuditEvidenceResolution(disposition, reason, $"admission:{original.AdmissionId}",
            new AdminAuditCachedOutcome(success, record.OperationId, label, success ? null : original.ReasonCode,
                RestoredBackupAdmissionProblem.GetSafeOperatorGuidance(original.State),
                RestoredBackupAdmissionProblem.GetStatusCode(original.State)));
    }

    private async Task<AdminAuditEvidenceResolution> ResolveCryptoShreddingAsync(AdminAuditRecord record, CancellationToken ct) {
        if (string.IsNullOrWhiteSpace(record.TenantId)) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        string? workflowId = ExtractSuffixAfterPrefix(record.EvidenceReference, "workflow:") ?? record.OperationId;
        if (string.IsNullOrWhiteSpace(workflowId)) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        string key = DaprBackupCommandService.WorkflowIdKey(record.TenantId, workflowId);
        CryptoShreddingWorkflowDecision? existing = await RouteCatalogRemoteExecution.InvokeAsync(
            () => _daprClient.GetStateAsync<CryptoShreddingWorkflowDecision>(_options.StateStoreName, key, ConsistencyMode.Strong, cancellationToken: ct),
            ct).ConfigureAwait(false);

        // A scope decision can already exist even when the workflow-id write was interrupted.
        if (existing is null || existing.Identity.WorkflowId != workflowId || existing.Identity.TenantId != record.TenantId) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        string evidenceRef = $"workflow:{existing.Identity.WorkflowId}";
        int statusCode = CryptoShreddingWorkflowProblem.GetStatusCode(existing.State);
        string guidance = CryptoShreddingWorkflowProblem.GetSafeOperatorGuidance(existing.State);

        return existing.State switch {
            CryptoShreddingWorkflowState.Completed
                or CryptoShreddingWorkflowState.Invalidated
                or CryptoShreddingWorkflowState.Deleted => new AdminAuditEvidenceResolution(
                    AdminAuditEvidenceDisposition.Succeeded,
                    AdminAuditReasonCodes.ReconciledSucceeded,
                    evidenceRef,
                    new AdminAuditCachedOutcome(true, record.OperationId, "succeeded", null, guidance, StatusCodes.Status200OK)),
            CryptoShreddingWorkflowState.CancelledBeforeDecision => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Cancelled,
                AdminAuditReasonCodes.ReconciledCancelled,
                evidenceRef,
                new AdminAuditCachedOutcome(false, record.OperationId, "cancelled", existing.ReasonCode, guidance, StatusCodes.Status200OK)),
            CryptoShreddingWorkflowState.Requested
                or CryptoShreddingWorkflowState.Approved
                or CryptoShreddingWorkflowState.PendingProvider => new AdminAuditEvidenceResolution(
                    AdminAuditEvidenceDisposition.Pending,
                    AdminAuditReasonCodes.ReconciledPending,
                    evidenceRef,
                    new AdminAuditCachedOutcome(true, record.OperationId, "pending", null, guidance, StatusCodes.Status202Accepted)),
            _ => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Failed,
                AdminAuditReasonCodes.ReconciledFailed,
                evidenceRef,
                new AdminAuditCachedOutcome(false, record.OperationId, "failed", existing.ReasonCode, guidance, statusCode)),
        };
    }

    private async Task<AdminAuditEvidenceResolution> ResolveProjectionRebuildAsync(AdminAuditRecord record, CancellationToken ct) {
        if (string.IsNullOrWhiteSpace(record.TenantId)) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        string? projectionName = ExtractSuffixAfterPrefix(record.TargetIdentity, "projection:");
        if (string.IsNullOrWhiteSpace(projectionName)) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        // The rebuild endpoint uses the projection name as its domain and a wildcard aggregate.
        string? operationId = record.CachedOutcome?.OperationId;
        if (string.IsNullOrWhiteSpace(operationId) || record.CachedOutcome?.State != "pending") {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        string key = $"projection-rebuild-checkpoints:{record.TenantId}:{projectionName}:{projectionName}:*";
        ProjectionRebuildCheckpoint? checkpoint = await RouteCatalogRemoteExecution.InvokeAsync(
            () => _daprClient.GetStateAsync<ProjectionRebuildCheckpoint>(_options.StateStoreName, key, ConsistencyMode.Strong, cancellationToken: ct),
            ct).ConfigureAwait(false);
        if (checkpoint is null || checkpoint.Tenant != record.TenantId || checkpoint.Domain != projectionName
            || checkpoint.ProjectionName != projectionName || !string.IsNullOrWhiteSpace(checkpoint.AggregateId)
            || checkpoint.OperationId != operationId || checkpoint.UpdatedAt < record.RequestedAtUtc || !Enum.IsDefined(checkpoint.Status)) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        string evidenceRef = $"projection-rebuild:{record.TenantId}/{projectionName}";
        return checkpoint.Status switch {
            ProjectionRebuildStatus.Succeeded => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Succeeded, AdminAuditReasonCodes.ReconciledSucceeded, evidenceRef,
                new AdminAuditCachedOutcome(true, operationId, "succeeded", null, "Projection rebuild completed.", StatusCodes.Status200OK)),
            ProjectionRebuildStatus.Failed => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Failed, AdminAuditReasonCodes.ReconciledFailed, evidenceRef,
                new AdminAuditCachedOutcome(false, operationId, "failed", "ProjectionError", "Projection rebuild failed.", StatusCodes.Status422UnprocessableEntity)),
            ProjectionRebuildStatus.Canceled => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Cancelled, AdminAuditReasonCodes.ReconciledCancelled, evidenceRef,
                new AdminAuditCachedOutcome(false, operationId, "cancelled", "Cancelled", "Projection rebuild cancelled.", StatusCodes.Status409Conflict)),
            _ => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Pending, AdminAuditReasonCodes.ReconciledPending, evidenceRef, record.CachedOutcome),
        };
    }

    private async Task<AdminAuditEvidenceResolution> ResolveSnapshotJobAsync(AdminAuditRecord record, CancellationToken ct) {
        if (string.IsNullOrWhiteSpace(record.TenantId)) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        // The manual-snapshot-* keys identify a stream and sequence, so a later attempt can
        // replace them. Only an exact, request-specific operation ULID can establish this outcome.
        string? jobId = ExtractSuffixAfterPrefix(record.EvidenceReference, "snapshot-job:");
        if (jobId != record.OperationId || !MessageIdGrammar.IsValid(jobId, 2)) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        string indexKey = StorageIndexKeys.TenantSnapshotJobs(record.TenantId);
        ScopedStorageIndex<SnapshotJob>? index = await RouteCatalogRemoteExecution.InvokeAsync(
            () => _daprClient.GetStateAsync<ScopedStorageIndex<SnapshotJob>>(_options.StateStoreName, indexKey, ConsistencyMode.Strong, cancellationToken: ct),
            ct).ConfigureAwait(false);

        if (index?.Items is null || !StorageIndexScopeValidator.TryValidateSnapshotJobs(index, record.TenantId, out _)) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        SnapshotJob? match = index.Items.FirstOrDefault(item =>
            item.OperationId == jobId
            && item.StartedAtUtc >= record.RequestedAtUtc
            && AdminAuditSanitizer.BuildTargetIdentity("stream", item.Domain, item.AggregateId) == record.TargetIdentity);
        if (match is null) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        string evidenceRef = $"snapshot-job:{match.OperationId}";
        return match.Status switch {
            SnapshotJobStatus.Done or SnapshotJobStatus.AlreadyCurrent => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Succeeded,
                AdminAuditReasonCodes.ReconciledSucceeded,
                evidenceRef,
                new AdminAuditCachedOutcome(true, record.OperationId, "succeeded", null, "Manual snapshot confirmed.", StatusCodes.Status200OK)),
            SnapshotJobStatus.Failed => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Failed,
                AdminAuditReasonCodes.ReconciledFailed,
                evidenceRef,
                new AdminAuditCachedOutcome(false, record.OperationId, "failed", match.ErrorCode ?? "Failed", "Manual snapshot failed.", StatusCodes.Status200OK)),
            _ => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Pending,
                AdminAuditReasonCodes.ReconciledPending,
                evidenceRef),
        };
    }

    private async Task<AdminAuditEvidenceResolution> ResolveTenantCommandAsync(AdminAuditRecord record, CancellationToken ct) {
        string? commandRef = ExtractSuffixAfterPrefix(record.EvidenceReference, "command:");
        if (string.IsNullOrWhiteSpace(commandRef)) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        string[] parts = commandRef.Split(':', 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved);
        }

        string statusKey = AdminStateStoreKeys.CommandStatusKey(parts[0], parts[1]);
        CommandStatusRecord? status = await RouteCatalogRemoteExecution.InvokeAsync(
            () => _daprClient.GetStateAsync<CommandStatusRecord>(_options.StateStoreName, statusKey, ConsistencyMode.Strong, cancellationToken: ct),
            ct).ConfigureAwait(false);

        if (status is null) {
            return new AdminAuditEvidenceResolution(AdminAuditEvidenceDisposition.Unknown, AdminAuditReasonCodes.AbandonedUnresolved, record.EvidenceReference);
        }

        return status.Status switch {
            CommandStatus.Completed => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Succeeded,
                AdminAuditReasonCodes.ReconciledSucceeded,
                record.EvidenceReference,
                new AdminAuditCachedOutcome(true, record.OperationId, "succeeded", null, "Tenant command completed.", StatusCodes.Status200OK)),
            CommandStatus.Rejected or CommandStatus.PublishFailed or CommandStatus.TimedOut
                when status.Status != CommandStatus.PublishFailed || status.Retryable is false => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Failed,
                AdminAuditReasonCodes.ReconciledFailed,
                record.EvidenceReference,
                new AdminAuditCachedOutcome(false, record.OperationId, "failed", status.Status.ToString(), "Tenant command did not complete.", StatusCodes.Status422UnprocessableEntity)),
            _ => new AdminAuditEvidenceResolution(
                AdminAuditEvidenceDisposition.Pending,
                AdminAuditReasonCodes.ReconciledPending,
                record.EvidenceReference,
                new AdminAuditCachedOutcome(true, record.OperationId, "pending", null, "Tenant command is processing.", StatusCodes.Status202Accepted)),
        };
    }

    private static string? ExtractSuffixAfterPrefix(string? value, string prefix) {
        if (string.IsNullOrWhiteSpace(value) || !value.StartsWith(prefix, StringComparison.Ordinal)) {
            return null;
        }

        string suffix = value[prefix.Length..];
        return string.IsNullOrWhiteSpace(suffix) ? null : suffix;
    }
}
