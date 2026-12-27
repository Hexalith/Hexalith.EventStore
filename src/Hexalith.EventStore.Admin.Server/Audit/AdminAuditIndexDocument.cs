namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Versioned audit index document stored per canonical tenant or globally.
/// </summary>
/// <param name="Version">Schema version (currently 1).</param>
/// <param name="Entries">Ordered audit index entries (newest first by RequestedAtUtc DESC, AuditId DESC).</param>
internal sealed record AdminAuditIndexDocument(
    int Version,
    IReadOnlyList<AdminAuditIndexEntry> Entries);
