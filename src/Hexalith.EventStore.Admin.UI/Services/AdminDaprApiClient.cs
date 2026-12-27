using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models.Dapr;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Adapts the shared Admin client to the existing UI methods.</summary>
public class AdminDaprApiClient(IHttpClientFactory httpClientFactory, ILogger<AdminDaprApiClient> logger)
{
    private readonly AdminUiAdapter _api = new(httpClientFactory, logger);

    /// <summary>Delegates to the shared Topology facet.</summary>
    public virtual Task<IReadOnlyList<DaprComponentDetail>> GetComponentsAsync(CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Topology.GetComponentsAsync(ct), ct, fallback: []);

    /// <summary>Delegates to the shared Topology facet.</summary>
    public virtual Task<DaprSidecarInfo?> GetSidecarInfoAsync(CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Topology.GetSidecarInfoAsync(ct), ct, optional: true);

    /// <summary>Delegates to the shared Topology facet.</summary>
    public virtual Task<DaprInfrastructureOverview?> GetInfrastructureOverviewAsync(CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Topology.GetInfrastructureOverviewAsync(ct), ct, optional: true);
}
