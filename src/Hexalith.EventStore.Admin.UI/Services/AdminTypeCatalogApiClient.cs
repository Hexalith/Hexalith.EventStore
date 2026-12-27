using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models.TypeCatalog;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Adapts the shared Admin client to the existing UI methods.</summary>
public class AdminTypeCatalogApiClient(IHttpClientFactory httpClientFactory, ILogger<AdminTypeCatalogApiClient> logger)
{
    private readonly AdminUiAdapter _api = new(httpClientFactory, logger);

    /// <summary>Delegates to the shared Types facet.</summary>
    public virtual Task<IReadOnlyList<EventTypeInfo>> ListEventTypesAsync(
        string? domain,
        CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Types.ListEventTypesAsync(domain, ct), ct, fallback: []);

    /// <summary>Delegates to the shared Types facet.</summary>
    public virtual Task<IReadOnlyList<CommandTypeInfo>> ListCommandTypesAsync(
        string? domain,
        CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Types.ListCommandTypesAsync(domain, ct), ct, fallback: []);

    /// <summary>Delegates to the shared Types facet.</summary>
    public virtual Task<IReadOnlyList<AggregateTypeInfo>> ListAggregateTypesAsync(
        string? domain,
        CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Types.ListAggregateTypesAsync(domain, ct), ct, fallback: []);
}
