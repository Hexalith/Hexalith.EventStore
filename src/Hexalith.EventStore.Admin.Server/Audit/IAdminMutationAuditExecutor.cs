using Hexalith.EventStore.Admin.Abstractions.Audit;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Internal execution coordinator governing durable preflight intent persistence, readback proof,
/// idempotent convergence, terminalization, post-side-effect ambiguity handling, crash recovery,
/// and multi-host fencing for all 21 state-mutating Admin controller actions.
/// </summary>
internal interface IAdminMutationAuditExecutor {
    /// <summary>
    /// Executes a state-mutating Admin operation inside the fail-closed durable audit lifecycle.
    /// </summary>
    /// <param name="httpContext">The authenticated and authorized HTTP context.</param>
    /// <param name="mutationContext">Canonical action, scope, target, and operation-identity metadata.</param>
    /// <param name="executeMutationAsync">Business mutation delegate invoked ONLY after read-back-proven audit admission.</param>
    /// <param name="mapConvergedResultAsync">Optional async custom mapper for replaying a converged existing audit record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The final HTTP action result reflecting read-back-proven or honest indeterminate state.</returns>
    Task<IActionResult> ExecuteAsync(
        HttpContext httpContext,
        AdminMutationAuditContext mutationContext,
        Func<string, AdminAuditRecord?, CancellationToken, Task<AdminMutationExecutionOutcome>> executeMutationAsync,
        Func<AdminAuditRecord, CancellationToken, Task<IActionResult>>? mapConvergedResultAsync = null,
        CancellationToken ct = default);
}
