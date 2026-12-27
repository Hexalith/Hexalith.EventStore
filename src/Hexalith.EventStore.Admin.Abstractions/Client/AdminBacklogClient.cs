using Hexalith.EventStore.Admin.Abstractions.Models.DeadLetters;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Typed Backlog operations.</summary>
public sealed class AdminBacklogClient
{
    private readonly AdminTransport _transport;

    /// <summary>Uses the shared transport.</summary>
    internal AdminBacklogClient(AdminTransport transport) => _transport = transport;

    /// <summary>Calls DeadLetters.GetDeadLetterCount through the shared Admin transport.</summary>
    public Task<AdminResult<DeadLetterSummary>> GetDeadLetterSummaryAsync(string tenantId, CancellationToken ct = default)
        => _transport.SendAsync<DeadLetterSummary>("dead-letters.count.read", ct,
            [("tenantId", tenantId), ("detailed", true)], valid: tenantId is not null);
}
