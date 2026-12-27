using Hexalith.EventStore.Admin.Abstractions.Security;
using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// Durable, append-preserving audit record persisted in DAPR state before any Admin state mutation
/// and conditionally advanced through closed lifecycle states.
/// </summary>
/// <param name="AuditId">Stable ULID identifying this audit record.</param>
/// <param name="OperationId">Stable operation identity used for deduplication, crash recovery, and fencing.</param>
/// <param name="Action">Canonical action name from <see cref="AdminMutationAuditCatalog"/>.</param>
/// <param name="State">Current closed lifecycle state.</param>
/// <param name="ActorSubject">Canonical authenticated human subject, or <c>unauthenticated</c> on 401 denials.</param>
/// <param name="PermissionContext">Bounded safe role/policy label evaluated for the request.</param>
/// <param name="ScopeKind">Authorization and isolation scope kind.</param>
/// <param name="TenantId">Canonical tenant identifier when tenant-scoped and safe; otherwise <see langword="null"/>.</param>
/// <param name="TargetIdentity">Bounded support-safe target description (never raw payloads, secrets, or hidden IDs).</param>
/// <param name="CorrelationId">ULID-safe diagnostic correlation identifier.</param>
/// <param name="RequestFingerprint">SHA-256 hex digest of canonical action, scope, tenant, and safe target for conflict detection.</param>
/// <param name="RequestedAtUtc">Immutable UTC timestamp when admission or denial was recorded.</param>
/// <param name="UpdatedAtUtc">UTC timestamp of the most recent state transition.</param>
/// <param name="CompletedAtUtc">UTC timestamp when a terminal state was reached, or <see langword="null"/> while open.</param>
/// <param name="ReasonCode">Current bounded support-safe kebab-case reason code.</param>
/// <param name="EvidenceReference">Optional bounded authoritative business evidence reference.</param>
/// <param name="RetentionExpiresAtUtc">Approved retention boundary; unresolved records are never silently expired.</param>
/// <param name="LeaseOwner">Optional host/instance execution lease token used to coordinate crash takeover.</param>
/// <param name="LeaseExpiresAtUtc">Optional UTC expiration of the active admission execution lease.</param>
/// <param name="ReconciliationAttempts">Number of bounded reconciliation probes executed against authoritative evidence.</param>
/// <param name="LastReconciledAtUtc">UTC timestamp of the most recent reconciliation attempt, if any.</param>
/// <param name="CachedOutcome">Optional support-safe cached outcome for idempotent duplicate convergence.</param>
/// <param name="History">Append-only ordered sequence of state transitions.</param>
public sealed record AdminAuditRecord(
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
    string RequestFingerprint,
    DateTimeOffset RequestedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string ReasonCode,
    string? EvidenceReference,
    DateTimeOffset RetentionExpiresAtUtc,
    string? LeaseOwner,
    DateTimeOffset? LeaseExpiresAtUtc,
    int ReconciliationAttempts,
    DateTimeOffset? LastReconciledAtUtc,
    AdminAuditCachedOutcome? CachedOutcome,
    IReadOnlyList<AdminAuditTransition> History) {
    /// <summary>Maximum allowed length of bounded text identifiers in durable audit records.</summary>
    public const int MaxIdentifierLength = 256;

    /// <summary>Maximum allowed length of safe target identity or evidence reference text.</summary>
    public const int MaxSafeTextLength = 512;

    /// <summary>Maximum allowed transition entries in append-only history.</summary>
    public const int MaxHistoryEntries = 64;

    /// <summary>
    /// Validates structural, safety, and immutability invariants on this durable audit record.
    /// </summary>
    /// <param name="rejectionReason">Receives a bounded diagnostic reason when validation fails.</param>
    /// <returns><see langword="true"/> when the record is structurally valid and safe; otherwise <see langword="false"/>.</returns>
    public bool TryValidate(out string? rejectionReason) {
        if (!IsSafeRequired(AuditId, MaxIdentifierLength)) {
            rejectionReason = "AuditId is required and must be bounded safe text.";
            return false;
        }

        if (!IsSafeRequired(OperationId, MaxIdentifierLength)) {
            rejectionReason = "OperationId is required and must be bounded safe text.";
            return false;
        }

        if (!IsSafeRequired(Action, MaxIdentifierLength)) {
            rejectionReason = "Action is required and must be bounded safe text.";
            return false;
        }

        if (!Enum.IsDefined(State)) {
            rejectionReason = "State is outside the closed AdminAuditState enum.";
            return false;
        }

        if (!IsSafeRequired(ActorSubject, MaxIdentifierLength)) {
            rejectionReason = "ActorSubject is required and must be bounded safe text.";
            return false;
        }

        if (!IsSafeRequired(PermissionContext, MaxIdentifierLength)) {
            rejectionReason = "PermissionContext is required and must be bounded safe text.";
            return false;
        }

        if (!Enum.IsDefined(ScopeKind)) {
            rejectionReason = "ScopeKind is outside the closed AdminAuditScopeKind enum.";
            return false;
        }

        if (ScopeKind == AdminAuditScopeKind.Tenant) {
            if (!TenantCanonicalizer.TryCanonicalize(TenantId, out string canonical)
                || !string.Equals(canonical, TenantId, StringComparison.Ordinal)) {
                rejectionReason = "Tenant-scoped audit records require a canonical TenantId.";
                return false;
            }
        }
        else if (TenantId is not null) {
            rejectionReason = "Non-tenant-scoped audit records must not carry a TenantId.";
            return false;
        }

        if (!IsSafeRequired(TargetIdentity, MaxSafeTextLength)) {
            rejectionReason = "TargetIdentity is required and must be bounded safe text.";
            return false;
        }

        if (!CorrelationIdGrammar.IsValid(CorrelationId)) {
            rejectionReason = "CorrelationId must satisfy CorrelationIdGrammar.";
            return false;
        }

        if (!IsValidHexDigest(RequestFingerprint)) {
            rejectionReason = "RequestFingerprint must be a 64-character lowercase SHA-256 hex string.";
            return false;
        }

        if (!IsSafeRequired(ReasonCode, MaxIdentifierLength)) {
            rejectionReason = "ReasonCode is required and must be bounded safe text.";
            return false;
        }

        if (EvidenceReference is not null && !IsSafeRequired(EvidenceReference, MaxSafeTextLength)) {
            rejectionReason = "EvidenceReference must be bounded safe text when present.";
            return false;
        }

        if (UpdatedAtUtc < RequestedAtUtc) {
            rejectionReason = "UpdatedAtUtc cannot precede RequestedAtUtc.";
            return false;
        }

        if (AdminAuditStateTransitions.IsTerminal(State) && !CompletedAtUtc.HasValue) {
            rejectionReason = "Terminal audit records require CompletedAtUtc.";
            return false;
        }

        if (!AdminAuditStateTransitions.IsTerminal(State) && CompletedAtUtc.HasValue) {
            rejectionReason = "Non-terminal audit records must not set CompletedAtUtc.";
            return false;
        }

        if (CompletedAtUtc.HasValue && CompletedAtUtc.Value < RequestedAtUtc) {
            rejectionReason = "CompletedAtUtc cannot precede RequestedAtUtc.";
            return false;
        }

        if (RetentionExpiresAtUtc < RequestedAtUtc) {
            rejectionReason = "RetentionExpiresAtUtc cannot precede RequestedAtUtc.";
            return false;
        }

        if (ReconciliationAttempts < 0) {
            rejectionReason = "ReconciliationAttempts must be non-negative.";
            return false;
        }

        if (History is null || History.Count == 0 || History.Count > MaxHistoryEntries) {
            rejectionReason = "History must contain between 1 and 64 transitions.";
            return false;
        }

        if (History[^1]?.ToState != State) {
            rejectionReason = "Latest history transition must match the current audit state.";
            return false;
        }

        AdminAuditState? previous = null;
        DateTimeOffset previousTime = RequestedAtUtc;
        foreach (AdminAuditTransition entry in History) {
            if (entry is null || entry.FromState != previous || entry.OccurredAtUtc < previousTime || entry.OccurredAtUtc > UpdatedAtUtc
                || (previous is null && entry.ToState is not (AdminAuditState.Accepted or AdminAuditState.Denied))
                || (previous.HasValue && !AdminAuditStateTransitions.IsAllowed(previous.Value, entry.ToState)
                    && !(previous.Value == entry.ToState && AdminAuditStateTransitions.IsUnresolved(entry.ToState)))
                || !Enum.IsDefined(entry.ToState)
                || (entry.FromState.HasValue && !Enum.IsDefined(entry.FromState.Value))
                || !IsSafeRequired(entry.ReasonCode, MaxIdentifierLength)
                || (entry.EvidenceReference is not null && !IsSafeRequired(entry.EvidenceReference, MaxSafeTextLength))) {
                rejectionReason = "History contains an invalid or unsafe transition.";
                return false;
            }

            previous = entry.ToState;
            previousTime = entry.OccurredAtUtc;
        }

        if (CachedOutcome is not null) {
            if ((CachedOutcome.State is not null && !string.Equals(CachedOutcome.State, State.ToString(), StringComparison.OrdinalIgnoreCase))
                || (CachedOutcome.Success && State is not (AdminAuditState.Pending or AdminAuditState.Succeeded))
                || (State == AdminAuditState.Succeeded && !CachedOutcome.Success)
                || !IsSafeRequired(CachedOutcome.OperationId, MaxIdentifierLength)
                || (CachedOutcome.State is not null && !IsSafeRequired(CachedOutcome.State, MaxIdentifierLength))
                || (CachedOutcome.ErrorCode is not null && !IsSafeRequired(CachedOutcome.ErrorCode, MaxIdentifierLength))
                || (CachedOutcome.SafeMessage is not null && !IsSafeRequired(CachedOutcome.SafeMessage, MaxSafeTextLength))) {
                rejectionReason = "CachedOutcome contains invalid or unsafe fields.";
                return false;
            }
        }

        rejectionReason = null;
        return true;
    }

    /// <summary>
    /// Checks whether the immutable identity and attribution fields match <paramref name="other"/>.
    /// </summary>
    /// <param name="other">The record to compare against.</param>
    /// <returns><see langword="true"/> when immutable fields agree; otherwise <see langword="false"/>.</returns>
    public bool HasSameImmutableIdentity(AdminAuditRecord other) {
        ArgumentNullException.ThrowIfNull(other);
        return string.Equals(AuditId, other.AuditId, StringComparison.Ordinal)
            && string.Equals(OperationId, other.OperationId, StringComparison.Ordinal)
            && string.Equals(Action, other.Action, StringComparison.Ordinal)
            && string.Equals(ActorSubject, other.ActorSubject, StringComparison.Ordinal)
            && string.Equals(PermissionContext, other.PermissionContext, StringComparison.Ordinal)
            && ScopeKind == other.ScopeKind
            && string.Equals(TenantId, other.TenantId, StringComparison.Ordinal)
            && string.Equals(TargetIdentity, other.TargetIdentity, StringComparison.Ordinal)
            && string.Equals(CorrelationId, other.CorrelationId, StringComparison.Ordinal)
            && string.Equals(RequestFingerprint, other.RequestFingerprint, StringComparison.Ordinal)
            && RequestedAtUtc == other.RequestedAtUtc;
    }

    /// <summary>
    /// Projects this durable record into a bounded, operator-safe summary view excluding internal storage metadata.
    /// </summary>
    /// <param name="nowUtc">Reference UTC timestamp for computing unresolved age.</param>
    /// <returns>An approved <see cref="AdminAuditSummary"/>.</returns>
    public AdminAuditSummary ToSummary(DateTimeOffset nowUtc) {
        double? ageSeconds = AdminAuditStateTransitions.IsUnresolved(State)
            ? Math.Max(0, (nowUtc - RequestedAtUtc).TotalSeconds)
            : null;
        return new AdminAuditSummary(
            AuditId,
            OperationId,
            Action,
            State,
            ActorSubject,
            PermissionContext,
            ScopeKind,
            TenantId,
            TargetIdentity,
            CorrelationId,
            RequestedAtUtc,
            UpdatedAtUtc,
            CompletedAtUtc,
            ReasonCode,
            EvidenceReference,
            ageSeconds,
            ReconciliationAttempts);
    }

    /// <summary>
    /// Projects this durable record into a bounded, operator-safe detail view excluding ETags, keys, and internal fingerprints.
    /// </summary>
    /// <param name="nowUtc">Reference UTC timestamp for computing unresolved age.</param>
    /// <returns>An approved <see cref="AdminAuditDetail"/>.</returns>
    public AdminAuditDetail ToDetail(DateTimeOffset nowUtc) {
        double? ageSeconds = AdminAuditStateTransitions.IsUnresolved(State)
            ? Math.Max(0, (nowUtc - RequestedAtUtc).TotalSeconds)
            : null;
        return new AdminAuditDetail(
            AuditId,
            OperationId,
            Action,
            State,
            ActorSubject,
            PermissionContext,
            ScopeKind,
            TenantId,
            TargetIdentity,
            CorrelationId,
            RequestedAtUtc,
            UpdatedAtUtc,
            CompletedAtUtc,
            ReasonCode,
            EvidenceReference,
            RetentionExpiresAtUtc,
            ageSeconds,
            ReconciliationAttempts,
            LastReconciledAtUtc,
            History);
    }

    private static bool IsSafeRequired(string? value, int maxLength) {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength) {
            return false;
        }

        if (UnsafeMarkerDetection.ContainsUnsafeMarker(value)) {
            return false;
        }

        foreach (char character in value) {
            if (char.IsControl(character)) {
                return false;
            }
        }

        return true;
    }

    private static bool IsValidHexDigest(string? value) {
        if (string.IsNullOrEmpty(value) || value.Length != 64) {
            return false;
        }

        foreach (char character in value) {
            if (character is not ((>= '0' and <= '9') or (>= 'a' and <= 'f'))) {
                return false;
            }
        }

        return true;
    }
}
