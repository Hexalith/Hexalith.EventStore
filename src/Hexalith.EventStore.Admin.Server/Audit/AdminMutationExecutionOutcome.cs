using Hexalith.EventStore.Admin.Abstractions.Audit;

using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Outcome produced by the business mutation delegate passed to <see cref="IAdminMutationAuditCoordinator"/>.
/// </summary>
/// <param name="TargetState">The target audit lifecycle state produced by executing the mutation.</param>
/// <param name="ReasonCode">Bounded support-safe kebab-case reason code.</param>
/// <param name="EvidenceReference">Optional bounded authoritative evidence reference produced by the mutation.</param>
/// <param name="CachedOutcome">Support-safe cached outcome for idempotent duplicate convergence.</param>
/// <param name="ActionResult">The HTTP <see cref="IActionResult"/> to emit once audit terminalization is read-back-proven.</param>
public sealed record AdminMutationExecutionOutcome(
    AdminAuditState TargetState,
    string ReasonCode,
    string? EvidenceReference,
    AdminAuditCachedOutcome CachedOutcome,
    IActionResult ActionResult);
