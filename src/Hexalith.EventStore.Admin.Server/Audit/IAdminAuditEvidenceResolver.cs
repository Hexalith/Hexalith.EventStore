using Hexalith.EventStore.Admin.Abstractions.Audit;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Resolves authoritative business-state evidence for open or indeterminate Admin mutation audit records
/// without executing duplicate mutations.
/// </summary>
public interface IAdminAuditEvidenceResolver {
    /// <summary>
    /// Inspects authoritative business evidence for <paramref name="record"/> to support crash recovery,
    /// duplicate convergence, and bounded background reconciliation.
    /// </summary>
    /// <param name="record">The open or indeterminate durable audit record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The observed authoritative evidence disposition.</returns>
    Task<AdminAuditEvidenceResolution> ResolveAsync(AdminAuditRecord record, CancellationToken ct = default);
}
