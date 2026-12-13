using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.EventStore.Client.Gateway;

/// <summary>Issues a proof binding one workload command, represented principal and every metadata byte.</summary>
public interface IEventStoreGatewayBoundCommandProofSource
{
    /// <summary>Returns a signed proof, or null when the exact command scope is not authorized.</summary>
    ValueTask<string?> IssueAsync(BoundWorkloadCommandRequest request, CancellationToken cancellationToken);

    /// <summary>Returns a signed proof for polling one exact tenant and message status, or null when unavailable.</summary>
    /// <param name="tenant">The tenant identifier for the command status.</param>
    /// <param name="messageId">The exact command message identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A signed status lookup proof, or <see langword="null"/> when the scope is invalid or unavailable.</returns>
    ValueTask<string?> IssueStatusLookupAsync(string tenant, string messageId, CancellationToken cancellationToken)
        => ValueTask.FromResult<string?>(null);
}
