using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Consistency;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Typed Consistency operations.</summary>
public sealed class AdminConsistencyClient
{
    private readonly AdminTransport _transport;

    /// <summary>Uses the shared transport.</summary>
    internal AdminConsistencyClient(AdminTransport transport) => _transport = transport;

    /// <summary>Calls Consistency.GetCheckResult through the shared Admin transport.</summary>
    public Task<AdminResult<ConsistencyCheckResult>> GetCheckResultAsync(string checkId, CancellationToken ct = default)
        => _transport.SendAsync<ConsistencyCheckResult>("consistency.check.read", ct,
            [("checkId", checkId)]);

    /// <summary>Calls Consistency.GetChecks through the shared Admin transport.</summary>
    public Task<AdminResult<IReadOnlyList<ConsistencyCheckSummary>>> GetChecksAsync(string? tenantId = null, CancellationToken ct = default)
        => _transport.SendAsync<IReadOnlyList<ConsistencyCheckSummary>>("consistency.checks.list", ct,
            [("tenantId", tenantId)], valid: tenantId is not null);

    /// <summary>Calls Consistency.TriggerCheck through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> TriggerCheckAsync(string? tenantId, string? domain, IReadOnlyList<ConsistencyCheckType> checkTypes, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.ConsistencyCheckTrigger, ct,
            body: new { TenantId = tenantId?.ToLowerInvariant(), Domain = domain, CheckTypes = checkTypes },
            valid: AdminInput.Checks(tenantId, domain, checkTypes));

    /// <summary>Calls Consistency.CancelCheck through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> CancelCheckAsync(string checkId, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.ConsistencyCheckCancel, ct,
            [("checkId", checkId)]);
}
