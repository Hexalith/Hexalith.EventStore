namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// Approved support-safe detail and export view of a durable Admin audit record, including
/// its append-only transition history and retention metadata.
/// Excludes ETags, provider keys, storage paths, raw claims, payloads, and stack traces.
/// </summary>
/// <param name="AuditId">Stable ULID identifying this audit record.</param>
/// <param name="OperationId">Stable operation identity.</param>
/// <param name="Action">Canonical Admin action name.</param>
/// <param name="State">Current audit lifecycle state.</param>
/// <param name="ActorSubject">Canonical authenticated subject or <c>unauthenticated</c>.</param>
/// <param name="PermissionContext">Bounded safe role/policy label.</param>
/// <param name="ScopeKind">Authorization scope kind.</param>
/// <param name="TenantId">Canonical tenant identifier when tenant-scoped; otherwise <see langword="null"/>.</param>
/// <param name="TargetIdentity">Bounded safe target identity.</param>
/// <param name="CorrelationId">ULID-safe correlation identifier.</param>
/// <param name="RequestedAtUtc">UTC timestamp when admitted or denied.</param>
/// <param name="UpdatedAtUtc">UTC timestamp of last state transition.</param>
/// <param name="CompletedAtUtc">UTC timestamp of terminal transition, when completed.</param>
/// <param name="ReasonCode">Bounded kebab-case reason code.</param>
/// <param name="EvidenceReference">Optional authoritative evidence reference.</param>
/// <param name="RetentionExpiresAtUtc">Approved retention expiry timestamp.</param>
/// <param name="AgeSeconds">Elapsed seconds since admission for unresolved records, or <see langword="null"/> when terminal.</param>
/// <param name="ReconciliationAttempts">Number of bounded reconciliation probes executed.</param>
/// <param name="LastReconciledAtUtc">UTC timestamp of the last reconciliation attempt, if any.</param>
/// <param name="History">Append-only state transition history.</param>
public sealed record AdminAuditDetail(
    string AuditId,
    string OperationId,
    string Action,
    AdminAuditState State,
    string ActorSubject,
    string PermissionContext,
    AdminAuditScopeKind ScopeKind,
    string? TenantId,
    string TargetIdentity,
    string CorrelationId,
    DateTimeOffset RequestedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string ReasonCode,
    string? EvidenceReference,
    DateTimeOffset RetentionExpiresAtUtc,
    double? AgeSeconds,
    int ReconciliationAttempts,
    DateTimeOffset? LastReconciledAtUtc,
    IReadOnlyList<AdminAuditTransition> History);
