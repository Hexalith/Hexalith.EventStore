using Hexalith.EventStore.Admin.Abstractions.Models.TypeCatalog;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Typed Types operations.</summary>
public sealed class AdminTypesClient
{
    private readonly AdminTransport _transport;

    /// <summary>Uses the shared transport.</summary>
    internal AdminTypesClient(AdminTransport transport) => _transport = transport;

    /// <summary>Calls TypeCatalog.ListEventTypes through the shared Admin transport.</summary>
    public Task<AdminResult<IReadOnlyList<EventTypeInfo>>> ListEventTypesAsync(string? domain, CancellationToken ct = default)
        => _transport.SendAsync<IReadOnlyList<EventTypeInfo>>("types.events.list", ct,
            [("domain", domain)]);

    /// <summary>Calls TypeCatalog.ListCommandTypes through the shared Admin transport.</summary>
    public Task<AdminResult<IReadOnlyList<CommandTypeInfo>>> ListCommandTypesAsync(string? domain, CancellationToken ct = default)
        => _transport.SendAsync<IReadOnlyList<CommandTypeInfo>>("types.commands.list", ct,
            [("domain", domain)]);

    /// <summary>Calls TypeCatalog.ListAggregateTypes through the shared Admin transport.</summary>
    public Task<AdminResult<IReadOnlyList<AggregateTypeInfo>>> ListAggregateTypesAsync(string? domain, CancellationToken ct = default)
        => _transport.SendAsync<IReadOnlyList<AggregateTypeInfo>>("types.aggregates.list", ct,
            [("domain", domain)]);
}
