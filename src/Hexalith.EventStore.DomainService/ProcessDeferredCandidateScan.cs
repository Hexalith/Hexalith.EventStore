namespace Hexalith.EventStore.DomainService;

/// <summary>The exact candidate probe deferred while later tenants receive a turn in the same sweep cycle.</summary>
/// <param name="TenantPage">Registry page containing the original tenant.</param>
/// <param name="TenantOffset">Original tenant's position within the registry page.</param>
/// <param name="CandidatePage">Next candidate page to probe in the original tenant.</param>
/// <param name="ExpectedTenantPage">Whether a persisted registry link requires this page.</param>
/// <param name="TenantProbeMisses">Consecutive registry page probes that have not yielded an entry.</param>
/// <param name="CandidateProbeMisses">Candidate page probes already recorded before yielding.</param>
/// <param name="Replaying">Whether this cycle is completing the exact scan after its later-tenant turn.</param>
internal sealed record ProcessDeferredCandidateScan(
    int TenantPage,
    int TenantOffset,
    int CandidatePage,
    bool ExpectedTenantPage,
    int TenantProbeMisses,
    int CandidateProbeMisses,
    bool Replaying);
