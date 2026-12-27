using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Typed Audit operations.</summary>
public sealed class AdminAuditClient
{
    private readonly AdminTransport _transport;

    /// <summary>Uses the shared transport.</summary>
    internal AdminAuditClient(AdminTransport transport) => _transport = transport;

    /// <summary>Calls Audit.QueryAuditRecords through the shared Admin transport.</summary>
    public Task<AdminResult<PagedResult<AdminAuditSummary>>> QueryAuditRecordsAsync(AdminAuditQueryFilter filter, CancellationToken ct = default)
        => _transport.SendAsync<PagedResult<AdminAuditSummary>>("audit.records.query", ct,
            [("tenantId", filter?.TenantId), ("action", filter?.Action), ("state", filter?.State), ("actorSubject", filter?.ActorSubject), ("correlationId", filter?.CorrelationId), ("operationId", filter?.OperationId), ("fromUtc", filter?.FromUtc), ("toUtc", filter?.ToUtc), ("count", filter?.Count), ("cursor", filter?.Cursor)],
            valid: AdminInput.Audit(filter, export: false));

    /// <summary>Calls Audit.ExportAuditRecords through the shared Admin transport.</summary>
    public Task<AdminResult<AdminAuditExportResult>> ExportAuditRecordsAsync(AdminAuditQueryFilter filter, CancellationToken ct = default)
        => _transport.SendAsync<AdminAuditExportResult>("audit.records.export", ct,
            [("tenantId", filter?.TenantId), ("action", filter?.Action), ("state", filter?.State), ("actorSubject", filter?.ActorSubject), ("correlationId", filter?.CorrelationId), ("operationId", filter?.OperationId), ("fromUtc", filter?.FromUtc), ("toUtc", filter?.ToUtc), ("count", filter?.Count)],
            valid: AdminInput.Audit(filter, export: true));

    /// <summary>Calls Audit.GetAuditRecord through the shared Admin transport.</summary>
    public Task<AdminResult<AdminAuditDetail>> GetAuditRecordAsync(string auditId, string? tenantId = null, CancellationToken ct = default)
        => _transport.SendAsync<AdminAuditDetail>("audit.record.read", ct,
            [("auditId", auditId), ("tenantId", tenantId)]);

    /// <summary>Calls Audit.GetAuditRecordByOperation through the shared Admin transport.</summary>
    public Task<AdminResult<AdminAuditDetail>> GetAuditRecordByOperationAsync(string operationId, string? tenantId = null, CancellationToken ct = default)
        => _transport.SendAsync<AdminAuditDetail>("audit.operation.read", ct,
            [("operationId", operationId), ("tenantId", tenantId)]);
}
