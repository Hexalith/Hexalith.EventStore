using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Consistency;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Adapts the shared Admin client to the existing UI methods.</summary>
public class AdminConsistencyApiClient(IHttpClientFactory httpClientFactory, ILogger<AdminConsistencyApiClient> logger)
{
    private readonly AdminUiAdapter _api = new(httpClientFactory, logger);

    /// <summary>Delegates to the shared Consistency facet.</summary>
    public virtual Task<ConsistencyCheckResult?> GetCheckResultAsync(
        string checkId,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Consistency.GetCheckResultAsync(checkId, ct), ct, optional: true);

    /// <summary>Delegates to the shared Consistency facet.</summary>
    public virtual Task<IReadOnlyList<ConsistencyCheckSummary>> GetChecksAsync(
        string? tenantId = null,
        CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Consistency.GetChecksAsync(tenantId, ct), ct);

    /// <summary>Delegates to the shared Consistency facet.</summary>
    public virtual Task<AdminOperationResult?> TriggerCheckAsync(
        string? tenantId,
        string? domain,
        IReadOnlyList<ConsistencyCheckType> checkTypes,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Consistency.TriggerCheckAsync(tenantId, domain, checkTypes, ct), ct);

    /// <summary>Delegates to the shared Consistency facet.</summary>
    public virtual Task<AdminOperationResult?> CancelCheckAsync(
        string checkId,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Consistency.CancelCheckAsync(checkId, ct), ct);
}
