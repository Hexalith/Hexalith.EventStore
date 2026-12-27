namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// Support-safe cached outcome persisted with an audit record so duplicate requests with the same
/// stable operation identity converge deterministically without re-executing business side effects.
/// </summary>
/// <param name="Success">Whether the cached outcome represents proven success.</param>
/// <param name="OperationId">The stable operation identifier.</param>
/// <param name="State">The bounded lowercase outcome state label (e.g., succeeded, pending, failed, indeterminate).</param>
/// <param name="ErrorCode">Optional bounded error code when not successful.</param>
/// <param name="SafeMessage">Optional support-safe operator message (never raw exception text or payload data).</param>
/// <param name="HttpStatusCode">HTTP status code to emit when replaying the converged response.</param>
public sealed record AdminAuditCachedOutcome(
    bool Success,
    string OperationId,
    string? State,
    string? ErrorCode,
    string? SafeMessage,
    int HttpStatusCode);
