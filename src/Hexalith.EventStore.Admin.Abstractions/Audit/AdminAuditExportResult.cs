namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// Bounded support-safe export payload of Admin audit records.
/// </summary>
/// <param name="Format">Canonical export format label (e.g., <c>JSON</c>).</param>
/// <param name="Count">Number of exported audit records.</param>
/// <param name="Truncated">Whether more matching records exist beyond the bounded export cap.</param>
/// <param name="ExportedAtUtc">UTC timestamp when the export was generated.</param>
/// <param name="Records">Ordered sequence of approved safe audit detail records.</param>
public sealed record AdminAuditExportResult(
    string Format,
    int Count,
    bool Truncated,
    DateTimeOffset ExportedAtUtc,
    IReadOnlyList<AdminAuditDetail> Records);
