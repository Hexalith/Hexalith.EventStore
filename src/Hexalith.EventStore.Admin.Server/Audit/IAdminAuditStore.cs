using Hexalith.EventStore.Admin.Abstractions.Audit;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Durable state-store abstraction for Admin mutation audit persistence, conditional fencing,
/// readback proof, denial recording, and bounded query/reconciliation indexing.
/// </summary>
internal interface IAdminAuditStore {
    /// <summary>
    /// Atomically persists and reads back a new <see cref="AdminAuditState.Accepted"/> intent under
    /// the scope-partitioned stable operation identity, or returns the winning existing record if
    /// the operation identity was already claimed.
    /// </summary>
    /// <param name="intent">The validated preflight audit intent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The admission outcome proving either a new read-back admission or an existing winner.</returns>
    Task<AdminAuditAdmissionOutcome> TryAdmitAsync(AdminAuditRecord intent, CancellationToken ct = default);

    /// <summary>
    /// Conditionally advances an existing audit record using ETag first-write concurrency and reads back
    /// the stored record to prove durable persistence. Never overwrites a terminal record or mutates
    /// immutable identity/attribution fields.
    /// </summary>
    /// <param name="auditId">The target audit record identifier.</param>
    /// <param name="expectedEtag">The ETag observed on the prior read.</param>
    /// <param name="updated">The next validated audit state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transition outcome indicating either read-back-proven commit or concurrency conflict.</returns>
    Task<AdminAuditTransitionOutcome> TryAdvanceAsync(
        string auditId,
        string expectedEtag,
        AdminAuditRecord updated,
        CancellationToken ct = default);

    /// <summary>
    /// Atomically acquires a recovery execution lease on an expired <see cref="AdminAuditState.Accepted"/>
    /// record so only one host resumes missing safe work after a process crash.
    /// </summary>
    /// <param name="auditId">The audit record identifier.</param>
    /// <param name="expectedEtag">The ETag observed on the prior read.</param>
    /// <param name="newLeaseOwner">The fresh recovery host lease token.</param>
    /// <param name="newLeaseExpiresAtUtc">UTC timestamp when the recovery lease expires.</param>
    /// <param name="nowUtc">Current UTC timestamp.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transition outcome indicating whether this host won the recovery lease.</returns>
    Task<AdminAuditTransitionOutcome> TryAcquireRecoveryLeaseAsync(
        string auditId,
        string expectedEtag,
        string newLeaseOwner,
        DateTimeOffset newLeaseExpiresAtUtc,
        DateTimeOffset nowUtc,
        CancellationToken ct = default);

    /// <summary>
    /// Persists a bounded pre-admission denial audit without claiming an operation-identity fence.
    /// </summary>
    /// <param name="denial">The validated <see cref="AdminAuditState.Denied"/> record.</param>
    /// <param name="ct">Cancellation token.</param>
    Task RecordDenialAsync(AdminAuditRecord denial, CancellationToken ct = default);

    /// <summary>
    /// Reads and validates a single audit record and its ETag by <paramref name="auditId"/>.
    /// </summary>
    /// <param name="auditId">The audit identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record and ETag when found, or <see langword="null"/> when absent.</returns>
    Task<(AdminAuditRecord Record, string ETag)?> GetRecordAsync(string auditId, CancellationToken ct = default);

    /// <summary>
    /// Resolves and validates the audit record bound to a scope-partitioned stable <paramref name="operationId"/>.
    /// </summary>
    /// <param name="scopeKind">The scope kind.</param>
    /// <param name="tenantId">Canonical tenant identifier when tenant-scoped; otherwise <see langword="null"/>.</param>
    /// <param name="operationId">The stable operation identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The record and ETag when found, or <see langword="null"/> when absent.</returns>
    Task<(AdminAuditRecord Record, string ETag)?> GetByOperationAsync(
        AdminAuditScopeKind scopeKind,
        string? tenantId,
        string operationId,
        CancellationToken ct = default);

    /// <summary>
    /// Reads index entries for either one canonical tenant (<paramref name="tenantId"/>) or the global index (<see langword="null"/>).
    /// </summary>
    /// <param name="tenantId">Canonical tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Ordered index entries (newest first).</returns>
    Task<IReadOnlyList<AdminAuditIndexEntry>> GetIndexEntriesAsync(string? tenantId, CancellationToken ct = default);

    /// <summary>
    /// Reads the list of open audit record identifiers tracked for bounded reconciliation.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Distinct open audit record identifiers.</returns>
    Task<IReadOnlyList<string>> GetOpenAuditIdsAsync(CancellationToken ct = default);

    /// <summary>
    /// Removes a terminal or missing audit identifier from the open reconciliation index so stale
    /// entries cannot starve active records or exhaust open-index capacity.
    /// </summary>
    /// <param name="auditId">The audit identifier to prune.</param>
    /// <param name="ct">Cancellation token.</param>
    Task RemoveFromOpenIndexAsync(string auditId, CancellationToken ct = default);
}
