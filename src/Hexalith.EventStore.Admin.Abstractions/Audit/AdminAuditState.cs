namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// Closed lifecycle state set for durable Admin mutation audit records.
/// </summary>
public enum AdminAuditState {
    /// <summary>Durable preflight audit intent has been persisted and read back before business execution.</summary>
    Accepted = 0,

    /// <summary>Business work was accepted asynchronously and awaits terminal authoritative evidence.</summary>
    Pending = 1,

    /// <summary>Terminal read-back-proven success.</summary>
    Succeeded = 2,

    /// <summary>Terminal failure after admission (domain rejection, validation, or non-ambiguous upstream failure).</summary>
    Failed = 3,

    /// <summary>Terminal cancellation during execution or explicit operator cancellation.</summary>
    Cancelled = 4,

    /// <summary>Post-side-effect outcome or terminal audit persistence is ambiguous and requires bounded reconciliation.</summary>
    Indeterminate = 5,

    /// <summary>Terminal pre-admission denial (authentication, authorization, tenant scope, or request validation).</summary>
    Denied = 6,
}
