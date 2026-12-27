namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Versioned index of unresolved (Accepted, Pending, Indeterminate) audit record identifiers
/// tracked for bounded reconciliation and abandonment discovery.
/// </summary>
/// <param name="Version">Schema version (currently 1).</param>
/// <param name="AuditIds">Distinct audit record identifiers awaiting terminal reconciliation.</param>
internal sealed record AdminAuditOpenIndexDocument(
    int Version,
    IReadOnlyList<string> AuditIds);
