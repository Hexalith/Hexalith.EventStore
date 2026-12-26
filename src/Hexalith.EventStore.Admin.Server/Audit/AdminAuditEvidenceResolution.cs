using Hexalith.EventStore.Admin.Abstractions.Audit;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Result returned by <see cref="IAdminAuditEvidenceResolver"/> when probing authoritative business evidence
/// for an open or indeterminate Admin audit record.
/// </summary>
/// <param name="Disposition">The authoritative disposition.</param>
/// <param name="ReasonCode">Bounded kebab-case reason code explaining the disposition.</param>
/// <param name="EvidenceReference">Optional bounded authoritative evidence reference.</param>
/// <param name="CachedOutcome">Optional safe cached outcome for duplicate convergence once reconciled.</param>
public sealed record AdminAuditEvidenceResolution(
    AdminAuditEvidenceDisposition Disposition,
    string ReasonCode,
    string? EvidenceReference = null,
    AdminAuditCachedOutcome? CachedOutcome = null);
