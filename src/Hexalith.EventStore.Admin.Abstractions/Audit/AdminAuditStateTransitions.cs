namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// Enforces the closed state transition table for <see cref="AdminAuditState"/>.
/// </summary>
public static class AdminAuditStateTransitions {
    /// <summary>
    /// Determines whether <paramref name="state"/> is a terminal audit state that cannot be overwritten.
    /// </summary>
    /// <param name="state">The audit state to evaluate.</param>
    /// <returns><see langword="true"/> when the state is terminal; otherwise <see langword="false"/>.</returns>
    public static bool IsTerminal(AdminAuditState state)
        => state is AdminAuditState.Succeeded
            or AdminAuditState.Failed
            or AdminAuditState.Cancelled
            or AdminAuditState.Denied;

    /// <summary>
    /// Determines whether <paramref name="state"/> represents an open, unresolved record eligible for reconciliation.
    /// </summary>
    /// <param name="state">The audit state to evaluate.</param>
    /// <returns><see langword="true"/> when the state is unresolved; otherwise <see langword="false"/>.</returns>
    public static bool IsUnresolved(AdminAuditState state)
        => state is AdminAuditState.Accepted
            or AdminAuditState.Pending
            or AdminAuditState.Indeterminate;

    /// <summary>
    /// Determines whether advancing an audit record from <paramref name="from"/> to <paramref name="to"/> is legal.
    /// Terminal states have no outgoing transitions.
    /// </summary>
    /// <param name="from">The current persisted audit state.</param>
    /// <param name="to">The target audit state.</param>
    /// <returns><see langword="true"/> when the transition is allowed; otherwise <see langword="false"/>.</returns>
    public static bool IsAllowed(AdminAuditState from, AdminAuditState to)
        => from switch {
            AdminAuditState.Accepted => to is AdminAuditState.Pending
                or AdminAuditState.Succeeded
                or AdminAuditState.Failed
                or AdminAuditState.Cancelled
                or AdminAuditState.Indeterminate,
            AdminAuditState.Pending => to is AdminAuditState.Succeeded
                or AdminAuditState.Failed
                or AdminAuditState.Cancelled
                or AdminAuditState.Indeterminate,
            AdminAuditState.Indeterminate => to is AdminAuditState.Pending
                or AdminAuditState.Succeeded
                or AdminAuditState.Failed
                or AdminAuditState.Cancelled,
            _ => false,
        };
}
