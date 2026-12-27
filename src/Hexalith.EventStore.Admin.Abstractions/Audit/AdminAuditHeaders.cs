namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// HTTP header names associated with Admin mutation audit attribution and idempotency.
/// </summary>
public static class AdminAuditHeaders {
    /// <summary>Preferred caller-supplied stable operation identity header.</summary>
    public const string IdempotencyKey = "X-Idempotency-Key";

    /// <summary>Standard fallback caller-supplied stable operation identity header.</summary>
    public const string StandardIdempotencyKey = "Idempotency-Key";

    /// <summary>Response header carrying the durable audit identifier.</summary>
    public const string AuditId = "X-Admin-Audit-ID";

    /// <summary>Response header carrying the stable operation identifier.</summary>
    public const string OperationId = "X-Admin-Operation-ID";

    /// <summary>Response header carrying the current durable audit state.</summary>
    public const string AuditState = "X-Admin-Audit-State";
}
