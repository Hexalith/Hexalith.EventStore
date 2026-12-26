using Hexalith.EventStore.Admin.Abstractions.Audit;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Result of attempting preflight durable admission for an Admin mutation audit intent.
/// </summary>
/// <param name="IsNewAdmission"><see langword="true"/> when this call won the operation-identity fence and persisted a new read-back-proven intent; <see langword="false"/> when an existing record already owned the operation identity.</param>
/// <param name="Record">The read-back-proven authoritative audit record.</param>
/// <param name="ETag">The current state-store ETag of <paramref name="Record"/>.</param>
internal sealed record AdminAuditAdmissionOutcome(
    bool IsNewAdmission,
    AdminAuditRecord Record,
    string ETag);
