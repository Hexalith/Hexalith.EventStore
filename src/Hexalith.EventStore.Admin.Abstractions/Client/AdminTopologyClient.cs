using Hexalith.EventStore.Admin.Abstractions.Models.Dapr;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Typed Topology operations.</summary>
public sealed class AdminTopologyClient
{
    private readonly AdminTransport _transport;

    /// <summary>Uses the shared transport.</summary>
    internal AdminTopologyClient(AdminTransport transport) => _transport = transport;

    /// <summary>Calls Dapr.GetActorRuntimeInfo through the shared Admin transport.</summary>
    public Task<AdminResult<DaprActorRuntimeInfo>> GetActorRuntimeInfoAsync(CancellationToken ct = default)
        => _transport.SendAsync<DaprActorRuntimeInfo>("dapr.actors.read", ct);

    /// <summary>Calls Dapr.GetActorInstanceState through the shared Admin transport.</summary>
    public Task<AdminResult<DaprActorInstanceState>> GetActorInstanceStateAsync(string actorType, string actorId, CancellationToken ct = default)
        => _transport.SendAsync<DaprActorInstanceState>("dapr.actor-state.read", ct,
            [("actorType", actorType), ("id", actorId)],
            valid: AdminInput.Text(actorId));

    /// <summary>Calls Dapr.GetComponents through the shared Admin transport.</summary>
    public Task<AdminResult<IReadOnlyList<DaprComponentDetail>>> GetComponentsAsync(CancellationToken ct = default)
        => _transport.SendAsync<IReadOnlyList<DaprComponentDetail>>("dapr.components.read", ct);

    /// <summary>Calls Dapr.GetSidecar through the shared Admin transport.</summary>
    public Task<AdminResult<DaprSidecarInfo>> GetSidecarInfoAsync(CancellationToken ct = default)
        => _transport.SendAsync<DaprSidecarInfo>("dapr.sidecar.read", ct);

    /// <summary>Calls Dapr.GetInfrastructureOverview through the shared Admin transport.</summary>
    public Task<AdminResult<DaprInfrastructureOverview>> GetInfrastructureOverviewAsync(CancellationToken ct = default)
        => _transport.SendAsync<DaprInfrastructureOverview>("dapr.overview.read", ct);

    /// <summary>Calls Dapr.GetPubSubOverview through the shared Admin transport.</summary>
    public Task<AdminResult<DaprPubSubOverview>> GetPubSubOverviewAsync(CancellationToken ct = default)
        => _transport.SendAsync<DaprPubSubOverview>("dapr.pubsub.read", ct);

    /// <summary>Calls Dapr.GetResiliencySpec through the shared Admin transport.</summary>
    public Task<AdminResult<DaprResiliencySpec>> GetResiliencySpecAsync(CancellationToken ct = default)
        => _transport.SendAsync<DaprResiliencySpec>("dapr.resiliency.read", ct);
}
