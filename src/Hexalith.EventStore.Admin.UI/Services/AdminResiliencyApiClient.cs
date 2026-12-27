using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models.Dapr;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Adapts the shared Admin client to the existing UI methods.</summary>
public class AdminResiliencyApiClient(IHttpClientFactory httpClientFactory, ILogger<AdminResiliencyApiClient> logger)
{
    private readonly AdminUiAdapter _api = new(httpClientFactory, logger);

    /// <summary>Delegates to the shared Topology facet.</summary>
    public virtual Task<DaprResiliencySpec?> GetResiliencySpecAsync(CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Topology.GetResiliencySpecAsync(ct), ct, optional: true);
}
