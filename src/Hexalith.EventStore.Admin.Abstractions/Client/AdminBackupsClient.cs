using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Contracts.Security;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Typed Backups operations.</summary>
public sealed class AdminBackupsClient
{
    private readonly AdminTransport _transport;

    /// <summary>Uses the shared transport.</summary>
    internal AdminBackupsClient(AdminTransport transport) => _transport = transport;

    /// <summary>Calls Backups.GetBackupJobs through the shared Admin transport.</summary>
    public Task<AdminResult<IReadOnlyList<BackupJob>>> GetBackupJobsAsync(string? tenantId = null, CancellationToken ct = default)
        => _transport.SendAsync<IReadOnlyList<BackupJob>>("backups.jobs.list", ct,
            [("tenantId", tenantId)], valid: tenantId is not null);

    /// <summary>Calls Backups.TriggerBackup through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> TriggerBackupAsync(string tenantId, string? description = null, bool includeSnapshots = true, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>("backups.create.deferred", ct,
            [("tenantId", tenantId), ("description", description), ("includeSnapshots", includeSnapshots)]);

    /// <summary>Calls Backups.ValidateBackup through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> ValidateBackupAsync(string backupId, string? tenantId = null, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>("backups.validate.deferred", ct,
            [("backupId", backupId), ("tenantId", tenantId)],
            valid: tenantId is not null);

    /// <summary>Calls Backups.TriggerRestore through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> TriggerRestoreAsync(string backupId, DateTimeOffset? pointInTime = null, bool dryRun = false, string? tenantId = null, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>("backups.restore.deferred", ct,
            [("backupId", backupId), ("pointInTime", pointInTime), ("dryRun", dryRun), ("tenantId", tenantId)],
            valid: tenantId is not null && !(pointInTime > DateTimeOffset.UtcNow));

    /// <summary>Calls Backups.ExportStream through the shared Admin transport.</summary>
    public Task<AdminResult<StreamExportResult>> ExportStreamAsync(StreamExportRequest request, CancellationToken ct = default)
        => _transport.SendAsync<StreamExportResult>("backups.export-stream.read", ct,
            body: request is null ? null : request with { TenantId = request.TenantId?.ToLowerInvariant()! },
            valid: AdminInput.Export(request));

    /// <summary>Calls Backups.ImportStream through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> ImportStreamAsync(string tenantId, string content, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>("backups.import-stream.deferred", ct,
            [("tenantId", tenantId)],
            body: content,
            valid: !string.IsNullOrWhiteSpace(content) && content.Length <= 10_485_760);

    /// <summary>Calls Backups.SubmitAdmission through the shared Admin transport.</summary>
    public Task<AdminResult<RestoredBackupAdmissionResult>> SubmitAdmissionAsync(RestoredBackupAdmissionRequest request, CancellationToken ct = default)
        => _transport.SendAsync<RestoredBackupAdmissionResult>(AdminMutationAuditCatalog.BackupsAdmissionSubmit, ct,
            body: request,
            valid: request is not null && request.TryValidate(out _) && AdminInput.Tenant(request.TenantId));

    /// <summary>Calls Backups.SubmitAdmissionDecision through the shared Admin transport.</summary>
    public Task<AdminResult<RestoredBackupAdmissionResult>> SubmitAdmissionDecisionAsync(string tenantId, string admissionId, RestoredBackupAdmissionState decision, CancellationToken ct = default)
        => _transport.SendAsync<RestoredBackupAdmissionResult>(AdminMutationAuditCatalog.BackupsAdmissionDecision, ct,
            [("tenantId", tenantId), ("admissionId", admissionId), ("decision", decision)],
            valid: Enum.IsDefined(decision));

    /// <summary>Calls Backups.GetAdmission through the shared Admin transport.</summary>
    public Task<AdminResult<RestoredBackupAdmissionResult>> GetAdmissionAsync(string tenantId, string admissionId, CancellationToken ct = default)
        => _transport.SendAsync<RestoredBackupAdmissionResult>("backups.admission.read", ct,
            [("tenantId", tenantId), ("admissionId", admissionId)]);

    /// <summary>Calls Backups.SubmitCryptoShreddingWorkflow through the shared Admin transport.</summary>
    public Task<AdminResult<CryptoShreddingWorkflowDecision>> SubmitCryptoShreddingWorkflowAsync(CryptoShreddingWorkflowRequest request, CancellationToken ct = default)
        => _transport.SendAsync<CryptoShreddingWorkflowDecision>(AdminMutationAuditCatalog.BackupsCryptoShreddingSubmit, ct,
            body: request,
            valid: request?.Identity is not null && request.TryValidate(out _) && AdminInput.Tenant(request.Identity.TenantId));

    /// <summary>Calls Backups.GetCryptoShreddingWorkflow through the shared Admin transport.</summary>
    public Task<AdminResult<CryptoShreddingWorkflowDecision>> GetCryptoShreddingWorkflowAsync(string tenantId, string workflowId, CancellationToken ct = default)
        => _transport.SendAsync<CryptoShreddingWorkflowDecision>("backups.crypto-shredding.read", ct,
            [("tenantId", tenantId), ("workflowId", workflowId)]);
}
