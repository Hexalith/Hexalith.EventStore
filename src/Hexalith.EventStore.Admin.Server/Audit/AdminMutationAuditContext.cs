using Hexalith.EventStore.Admin.Abstractions.Audit;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Input metadata describing a single state-mutating Admin request submitted to
/// <see cref="IAdminMutationAuditExecutor"/>.
/// </summary>
/// <param name="ActionName">Canonical action name from <see cref="AdminMutationAuditCatalog"/>.</param>
/// <param name="ScopeKind">Authorization scope kind.</param>
/// <param name="TenantId">Canonical tenant identifier when tenant-scoped; otherwise <see langword="null"/>.</param>
/// <param name="TargetIdentity">Support-safe target description built with <see cref="AdminAuditSanitizer"/>.</param>
/// <param name="DomainOperationId">Optional validated operation/action identifier from the request contract (e.g., ActionId, AdmissionId, WorkflowId).</param>
/// <param name="EvidenceReferenceHint">Optional authoritative evidence reference known prior to execution (e.g., admission or workflow ID).</param>
/// <param name="SafeOnCrashResume">Whether re-running missing work after an expired Accepted crash lease (when evidence proves no effect) is safe.</param>
/// <param name="RequestParameterDiscriminator">Optional canonical mutating parameters hashed into <see cref="AdminAuditRecord.RequestFingerprint"/> (SHA-256 only; never stored in plaintext).</param>
/// <param name="AllowIdempotentPendingReplay">Whether a duplicate retry on a <see cref="AdminAuditState.Pending"/> record may invoke the idempotent downstream handler to poll/re-arm terminal state (e.g., DeadLetterDrainActor).</param>
public sealed record AdminMutationAuditContext(
    string ActionName,
    AdminAuditScopeKind ScopeKind,
    string? TenantId,
    string TargetIdentity,
    string? DomainOperationId = null,
    string? EvidenceReferenceHint = null,
    bool SafeOnCrashResume = true,
    string? RequestParameterDiscriminator = null,
    bool AllowIdempotentPendingReplay = false);
