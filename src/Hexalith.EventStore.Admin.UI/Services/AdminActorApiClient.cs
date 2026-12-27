using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models.Dapr;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Adapts the shared Admin client to the existing UI methods.</summary>
public class AdminActorApiClient(IHttpClientFactory httpClientFactory, ILogger<AdminActorApiClient> logger)
{
    private readonly AdminUiAdapter _api = new(httpClientFactory, logger);

    /// <summary>Delegates to the shared Topology facet.</summary>
    public virtual Task<DaprActorRuntimeInfo?> GetActorRuntimeInfoAsync(CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Topology.GetActorRuntimeInfoAsync(ct), ct, optional: true);

    /// <summary>Delegates to the shared Topology facet.</summary>
    public virtual async Task<DaprActorInstanceState?> GetActorInstanceStateAsync(
        string actorType, string actorId, CancellationToken ct = default)
    {
        AdminResult<DaprActorInstanceState> result = await _api.Client.Topology
            .GetActorInstanceStateAsync(actorType, actorId, ct).ConfigureAwait(false);
        return result.Outcome switch
        {
            AdminOutcome.NotFound => new(actorType, actorId, [], 0, DateTimeOffset.UtcNow,
                DaprActorLookupStatus.NotFound, Message: "Actor instance not found."),
            AdminOutcome.Unavailable or AdminOutcome.Timeout => new(actorType, actorId, [], 0, DateTimeOffset.UtcNow,
                DaprActorLookupStatus.LookupUnavailable, Message: "Actor lookup unavailable."),
            AdminOutcome.Read => result.Value,
            _ => throw AdminUiAdapter.Error(result, ct),
        };
    }
}
