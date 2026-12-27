using Hexalith.EventStore.Admin.Abstractions.Models.Commands;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Typed Commands operations.</summary>
public sealed class AdminCommandsClient
{
    private readonly AdminTransport _transport;

    /// <summary>Uses the shared transport.</summary>
    internal AdminCommandsClient(AdminTransport transport) => _transport = transport;

    /// <summary>Calls Streams.GetRecentCommands through the shared Admin transport.</summary>
    public Task<AdminResult<PagedResult<CommandSummary>>> GetRecentCommandsAsync(string? tenantId, string? status, string? commandType, int count = 1000, CancellationToken ct = default)
        => _transport.SendAsync<PagedResult<CommandSummary>>("streams.commands.list", ct,
            [("count", count), ("tenantId", tenantId), ("status", status), ("commandType", commandType)]);
}
