namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Internal versioned payload protected inside opaque Admin audit pagination cursors.
/// </summary>
/// <param name="Version">Schema version (currently 1).</param>
/// <param name="Scope">Authorized tenant or platform scope binding.</param>
/// <param name="FilterHash">SHA-256 hex digest of query filter criteria.</param>
/// <param name="LastRequestedAtUtc">Timestamp of the last item on the previous page.</param>
/// <param name="LastAuditId">Audit identifier tiebreaker of the last item on the previous page.</param>
internal sealed record AdminAuditCursorPayload(
    int Version,
    string Scope,
    string FilterHash,
    DateTimeOffset LastRequestedAtUtc,
    string LastAuditId);
