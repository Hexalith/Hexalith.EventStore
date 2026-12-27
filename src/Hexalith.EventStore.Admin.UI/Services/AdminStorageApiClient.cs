using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Adapts the shared Admin client to the existing UI methods.</summary>
public class AdminStorageApiClient(IHttpClientFactory httpClientFactory, ILogger<AdminStorageApiClient> logger)
{
    private readonly AdminUiAdapter _api = new(httpClientFactory, logger);

    /// <summary>Delegates to the shared Storage facet.</summary>
    public virtual Task<StorageOverview> GetStorageOverviewAsync(
        string? tenantId = null,
        CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Storage.GetStorageOverviewAsync(tenantId, ct), ct);

    /// <summary>Delegates to the shared Storage facet.</summary>
    public virtual Task<IReadOnlyList<StreamStorageInfo>> GetHotStreamsAsync(
        string? tenantId = null,
        int count = 100,
        CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Storage.GetHotStreamsAsync(tenantId, count, ct), ct);
}
