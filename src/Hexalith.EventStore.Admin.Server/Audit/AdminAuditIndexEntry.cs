using Hexalith.EventStore.Admin.Abstractions.Audit;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Compact index entry stored in disjoint tenant and global audit indexes.
/// </summary>
/// <param name="AuditId">Stable ULID of the audit record.</param>
/// <param name="OperationId">Stable operation identifier.</param>
/// <param name="Action">Canonical Admin action name.</param>
/// <param name="State">Last known audit state.</param>
/// <param name="TenantId">Canonical tenant identifier when tenant-scoped; otherwise <see langword="null"/>.</param>
/// <param name="RequestedAtUtc">UTC timestamp of initial admission or denial.</param>
/// <param name="RetentionExpiresAtUtc">Approved retention expiry timestamp.</param>
internal sealed record AdminAuditIndexEntry(
    string AuditId,
    string OperationId,
    string Action,
    AdminAuditState State,
    string? TenantId,
    DateTimeOffset RequestedAtUtc,
    DateTimeOffset RetentionExpiresAtUtc);
