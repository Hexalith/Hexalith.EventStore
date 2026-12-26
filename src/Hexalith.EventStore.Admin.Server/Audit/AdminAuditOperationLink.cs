using Hexalith.EventStore.Admin.Abstractions.Audit;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Internal durable mapping from a scope-partitioned stable operation identity to its authoritative audit record.
/// </summary>
/// <param name="AuditId">Stable audit record identifier.</param>
/// <param name="OperationId">Stable operation identifier.</param>
/// <param name="Action">Canonical Admin action name.</param>
/// <param name="ScopeKind">Authorization scope kind.</param>
/// <param name="TenantId">Canonical tenant identifier when tenant-scoped; otherwise <see langword="null"/>.</param>
/// <param name="RequestFingerprint">SHA-256 fingerprint of canonical action, scope, tenant, and safe target.</param>
/// <param name="CreatedAtUtc">UTC timestamp when the link was created.</param>
internal sealed record AdminAuditOperationLink(
    string AuditId,
    string OperationId,
    string Action,
    AdminAuditScopeKind ScopeKind,
    string? TenantId,
    string RequestFingerprint,
    DateTimeOffset CreatedAtUtc);
