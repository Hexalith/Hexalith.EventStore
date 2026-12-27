using Hexalith.EventStore.Admin.Abstractions.Models.Dapr;
using Hexalith.EventStore.Admin.Abstractions.Models.Health;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Typed Health operations.</summary>
public sealed class AdminHealthClient
{
    private readonly AdminTransport _transport;

    /// <summary>Uses the shared transport.</summary>
    internal AdminHealthClient(AdminTransport transport) => _transport = transport;

    /// <summary>Calls Health.GetComponentHealthHistory through the shared Admin transport.</summary>
    public Task<AdminResult<DaprComponentHealthTimeline>> GetHealthHistoryAsync(DateTimeOffset from, DateTimeOffset to, string? component = null, CancellationToken ct = default)
        => _transport.SendAsync<DaprComponentHealthTimeline>("health.dapr-history.read", ct,
            [("from", from), ("to", to), ("component", component)],
            valid: from <= to && to - from <= TimeSpan.FromDays(7));

    /// <summary>Calls Health.GetSystemHealth through the shared Admin transport.</summary>
    public Task<AdminResult<SystemHealthReport>> GetSystemHealthAsync(CancellationToken ct = default)
        => _transport.SendAsync<SystemHealthReport>("health.system.read", ct);

    /// <summary>Calls Health.GetDaprComponentStatus through the shared Admin transport.</summary>
    public Task<AdminResult<IReadOnlyList<DaprComponentHealth>>> GetDaprComponentStatusAsync(CancellationToken ct = default)
        => _transport.SendAsync<IReadOnlyList<DaprComponentHealth>>("health.dapr.read", ct);
}
