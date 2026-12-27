using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models.Dapr;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Adapts the shared Admin client to the existing UI methods.</summary>
public class AdminHealthHistoryApiClient(IHttpClientFactory httpClientFactory, ILogger<AdminHealthHistoryApiClient> logger)
{
    private readonly AdminUiAdapter _api = new(httpClientFactory, logger);

    /// <summary>Delegates to the shared Health facet.</summary>
    public virtual Task<DaprComponentHealthTimeline?> GetHealthHistoryAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        string? component = null,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Health.GetHealthHistoryAsync(from, to, component, ct), ct);
}
