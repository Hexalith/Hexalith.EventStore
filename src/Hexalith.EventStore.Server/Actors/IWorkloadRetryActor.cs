using Dapr.Actors;

using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.EventStore.Server.Actors;

/// <summary>Separate RPC so an older actor cannot mistake a retry for an ordinary first submission.</summary>
public interface IWorkloadRetryActor : IActor
{
    /// <summary>Resolve a workload retry against the retained actor receipt.</summary>
    Task<CommandProcessingResult> RetryWorkloadCommandAsync(CommandEnvelope command);
}
