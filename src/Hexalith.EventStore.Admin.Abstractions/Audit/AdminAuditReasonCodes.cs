namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// Closed support-safe kebab-case reason codes persisted on Admin audit records and emitted on ProblemDetails.
/// </summary>
public static class AdminAuditReasonCodes {
    /// <summary>Preflight audit intent admitted and read back before side effects.</summary>
    public const string Accepted = "accepted";

    /// <summary>Mutation succeeded and terminal audit was read back.</summary>
    public const string Completed = "completed";

    /// <summary>Mutation was accepted asynchronously and awaits terminal authoritative evidence.</summary>
    public const string PendingEvidence = "pending-evidence";

    /// <summary>Mutation was rejected by domain or target business rules after admission.</summary>
    public const string DomainRejected = "domain-rejected";

    /// <summary>Request failed canonical parameter or model validation before admission.</summary>
    public const string ValidationFailed = "validation-failed";

    /// <summary>Request failed authentication before admission.</summary>
    public const string Unauthenticated = "unauthenticated";

    /// <summary>Request failed Admin role/policy authorization before admission.</summary>
    public const string ForbiddenPolicy = "forbidden-policy";

    /// <summary>Request failed canonical tenant or platform scope authorization before admission.</summary>
    public const string ForbiddenTenantScope = "forbidden-tenant-scope";

    /// <summary>Request body exceeded the declared size limit before admission.</summary>
    public const string PayloadTooLarge = "payload-too-large";

    /// <summary>Mutation was cancelled before completing.</summary>
    public const string Cancelled = "cancelled";

    /// <summary>Durable audit intent persistence or readback was unavailable; zero side effects occurred.</summary>
    public const string AuditUnavailable = "audit-unavailable";

    /// <summary>Business mutation ran, but terminal audit persistence or readback could not be proven.</summary>
    public const string AuditTerminalizationAmbiguous = "audit-terminalization-ambiguous";

    /// <summary>Downstream mutation response timed out or returned an ambiguous outcome after admission.</summary>
    public const string UpstreamAmbiguous = "upstream-ambiguous";

    /// <summary>Downstream mutation service reported a clear unavailable or error state without proven mutation.</summary>
    public const string UpstreamUnavailable = "upstream-unavailable";

    /// <summary>A caller reused an existing operation identity for a different action, scope, or target.</summary>
    public const string OperationIdentityConflict = "operation-identity-conflict";

    /// <summary>Another concurrent host is actively executing the same stable operation identity.</summary>
    public const string OperationInProgress = "operation-in-progress";

    /// <summary>Background or retry reconciliation confirmed terminal success from authoritative evidence.</summary>
    public const string ReconciledSucceeded = "reconciled-succeeded";

    /// <summary>Background or retry reconciliation confirmed terminal failure from authoritative evidence.</summary>
    public const string ReconciledFailed = "reconciled-failed";

    /// <summary>Background or retry reconciliation confirmed terminal cancellation from authoritative evidence.</summary>
    public const string ReconciledCancelled = "reconciled-cancelled";

    /// <summary>Background or retry reconciliation confirmed the operation remains pending.</summary>
    public const string ReconciledPending = "reconciled-pending";

    /// <summary>Unresolved record remains discoverable pending authoritative evidence or manual inspection.</summary>
    public const string AbandonedUnresolved = "abandoned-unresolved";

    /// <summary>Stored audit data failed structural validation or integrity checks.</summary>
    public const string CorruptAuditState = "corrupt-audit-state";

    /// <summary>Pagination cursor was malformed, tampered, or bound to a different query scope.</summary>
    public const string InvalidCursor = "invalid-cursor";

    /// <summary>Downstream target resource was not found.</summary>
    public const string TargetNotFound = "target-not-found";

    /// <summary>Downstream target reported a business conflict.</summary>
    public const string TargetConflict = "target-conflict";
}
