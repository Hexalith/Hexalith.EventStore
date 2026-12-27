namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// Canonical RFC 9457 ProblemDetails constants for Admin mutation audit responses.
/// </summary>
public static class AdminAuditProblem {
    /// <summary>Problem type URI when preflight durable audit persistence is unavailable.</summary>
    public const string TypeUriUnavailable = "https://hexalith.io/problems/admin-audit-unavailable";

    /// <summary>Problem type URI when a stable operation identity conflicts with an existing audited operation.</summary>
    public const string TypeUriConflict = "https://hexalith.io/problems/admin-audit-conflict";

    /// <summary>Problem type URI when audit query input or cursor validation fails.</summary>
    public const string TypeUriValidation = "https://hexalith.io/problems/validation-error";

    /// <summary>Extension key for the durable audit record identifier.</summary>
    public const string ExtensionAuditId = "auditId";

    /// <summary>Extension key for the stable operation identifier.</summary>
    public const string ExtensionOperationId = "operationId";

    /// <summary>Extension key for the current audit lifecycle state.</summary>
    public const string ExtensionAuditState = "auditState";

    /// <summary>Extension key for the support-safe kebab-case reason code.</summary>
    public const string ExtensionReasonCode = "reasonCode";

    /// <summary>Extension key for the ULID-safe correlation identifier.</summary>
    public const string ExtensionCorrelationId = "correlationId";

    /// <summary>Extension key for the canonical Admin action name.</summary>
    public const string ExtensionAction = "action";

    /// <summary>Support-safe detail message when preflight durable audit admission cannot be proven.</summary>
    public const string UnavailableDetail = "Durable audit admission is unavailable. No state change was performed.";

    /// <summary>Support-safe detail message when a mutation outcome or terminal audit is indeterminate.</summary>
    public const string IndeterminateDetail = "The operation was admitted, but its terminal audit state could not be confirmed yet. Query the audit record by operationId or auditId rather than submitting a new operation.";

    /// <summary>Support-safe detail message when an operation identity is reused for a different mutation.</summary>
    public const string ConflictDetail = "The supplied operation identity is already bound to a different administrative action or target.";
}
