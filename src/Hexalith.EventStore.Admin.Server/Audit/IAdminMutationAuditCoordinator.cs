using Hexalith.EventStore.Admin.Abstractions.Audit;

using Microsoft.AspNetCore.Http;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Public Admin mutation audit boundary for recording bounded pre-admission denials
/// and triggering bounded reconciliation of open audit records.
/// </summary>
public interface IAdminMutationAuditCoordinator {
    /// <summary>
    /// Persists a bounded denial audit when authentication, authorization, tenant scope, or request validation
    /// denies a state-mutating Admin endpoint, without performing protected lookups or disclosing hidden scope.
    /// Never admits an audit record for deferred HTTP 501 or read-only endpoints.
    /// </summary>
    /// <param name="httpContext">The current HTTP context.</param>
    /// <param name="controllerType">Simple controller class name.</param>
    /// <param name="controllerAction">Controller method name.</param>
    /// <param name="statusCode">HTTP denial status code (400, 401, 403, 413).</param>
    /// <param name="reasonCode">Bounded kebab-case denial reason code.</param>
    /// <param name="validatedAuthorizedTenantId">Canonical tenant ID ONLY when already authorized for the caller; otherwise <see langword="null"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    Task RecordDenialAsync(
        HttpContext httpContext,
        string controllerType,
        string controllerAction,
        int statusCode,
        string reasonCode,
        string? validatedAuthorizedTenantId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Attempts bounded reconciliation of a single open or indeterminate audit record against
    /// authoritative business evidence without executing duplicate mutations.
    /// </summary>
    /// <param name="auditId">The durable audit identifier to reconcile.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The latest audit record after probing, or <see langword="null"/> when absent.</returns>
    Task<AdminAuditRecord?> TryReconcileAsync(string auditId, CancellationToken ct = default);
}
