using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Adapts the shared Admin client to the existing UI methods.</summary>
public class AdminCompactionApiClient(IHttpClientFactory httpClientFactory, ILogger<AdminCompactionApiClient> logger)
{
    private readonly AdminUiAdapter _api = new(httpClientFactory, logger);

    /// <summary>Delegates to the shared Storage facet.</summary>
    public virtual Task<IReadOnlyList<CompactionJob>> GetCompactionJobsAsync(
        string? tenantId = null,
        CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Storage.GetCompactionJobsAsync(tenantId, ct), ct);

    /// <summary>Delegates to the shared Storage facet.</summary>
    public virtual Task<AdminOperationResult?> TriggerCompactionAsync(
        string tenantId,
        string? domain = null,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Storage.TriggerCompactionAsync(tenantId, domain, ct), ct);
}
