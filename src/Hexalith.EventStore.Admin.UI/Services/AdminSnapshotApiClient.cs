using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Adapts the shared Admin client to the existing UI methods.</summary>
public class AdminSnapshotApiClient(IHttpClientFactory httpClientFactory, ILogger<AdminSnapshotApiClient> logger)
{
    private readonly AdminUiAdapter _api = new(httpClientFactory, logger);

    /// <summary>Delegates to the shared Storage facet.</summary>
    public virtual Task<IReadOnlyList<SnapshotPolicy>> GetSnapshotPoliciesAsync(
        string? tenantId = null,
        CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Storage.GetSnapshotPoliciesAsync(tenantId, ct), ct);

    /// <summary>Delegates to the shared Storage facet.</summary>
    public virtual Task<AdminOperationResult?> SetSnapshotPolicyAsync(
        string tenantId,
        string domain,
        string aggregateType,
        int intervalEvents,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Storage.SetSnapshotPolicyAsync(tenantId, domain, aggregateType, intervalEvents, ct), ct);

    /// <summary>Delegates to the shared Storage facet.</summary>
    public virtual Task<AdminOperationResult?> CreateSnapshotAsync(
        string tenantId,
        string domain,
        string aggregateId,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Storage.CreateSnapshotAsync(tenantId, domain, aggregateId, ct), ct);

    /// <summary>Delegates to the shared Storage facet.</summary>
    public virtual Task<AdminOperationResult?> DeleteSnapshotPolicyAsync(
        string tenantId,
        string domain,
        string aggregateType,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Storage.DeleteSnapshotPolicyAsync(tenantId, domain, aggregateType, ct), ct);
}
