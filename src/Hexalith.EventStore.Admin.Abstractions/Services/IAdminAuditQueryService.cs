using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;

namespace Hexalith.EventStore.Admin.Abstractions.Services;

/// <summary>
/// Read-only query and safe export service for durable Admin mutation audit records.
/// </summary>
public interface IAdminAuditQueryService {
    /// <summary>
    /// Queries bounded, stably ordered, tenant-filtered Admin audit summaries with opaque cursor pagination.
    /// </summary>
    /// <param name="filter">The validated scope and filter parameters.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A paged result containing approved safe audit summaries and an optional opaque cursor.</returns>
    Task<PagedResult<AdminAuditSummary>> QueryAuditRecordsAsync(
        AdminAuditQueryFilter filter,
        CancellationToken ct = default);

    /// <summary>
    /// Retrieves a single support-safe Admin audit detail record by <paramref name="auditId"/> within
    /// the authorized scope (<paramref name="tenantId"/> or <see langword="null"/> for validated platform scope).
    /// Returns <see langword="null"/> when absent or outside the requested scope (never disclosing cross-tenant existence).
    /// </summary>
    /// <param name="auditId">The durable audit identifier.</param>
    /// <param name="tenantId">Canonical tenant scope, or <see langword="null"/> for validated platform scope.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The approved safe audit detail, or <see langword="null"/> when not visible in scope.</returns>
    Task<AdminAuditDetail?> GetAuditRecordAsync(
        string auditId,
        string? tenantId,
        CancellationToken ct = default);

    /// <summary>
    /// Retrieves a single support-safe Admin audit detail record by stable <paramref name="operationId"/>
    /// within the authorized scope (<paramref name="tenantId"/> or <see langword="null"/> for validated platform scope).
    /// </summary>
    /// <param name="operationId">The stable operation identifier.</param>
    /// <param name="tenantId">Canonical tenant scope, or <see langword="null"/> for validated platform scope.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The approved safe audit detail, or <see langword="null"/> when not visible in scope.</returns>
    Task<AdminAuditDetail?> GetAuditRecordByOperationAsync(
        string operationId,
        string? tenantId,
        CancellationToken ct = default);

    /// <summary>
    /// Exports bounded, stably ordered, approved safe Admin audit detail records within the authorized scope.
    /// </summary>
    /// <param name="filter">The validated scope and filter parameters.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A bounded safe export result.</returns>
    Task<AdminAuditExportResult> ExportAuditRecordsAsync(
        AdminAuditQueryFilter filter,
        CancellationToken ct = default);
}
