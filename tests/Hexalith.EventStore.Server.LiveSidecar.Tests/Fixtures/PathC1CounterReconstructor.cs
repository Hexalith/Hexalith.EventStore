using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Replay;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Events;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>
/// Deterministic counter state reconstructor for manual snapshot tests in the Path C1 PostgreSQL fixture.
/// </summary>
internal sealed class PathC1CounterReconstructor : IAggregateStateReconstructor
{
    /// <inheritdoc/>
    public Task<AggregateReconstructionResult> ReconstructAsync(
        AggregateIdentity identity,
        string aggregateType,
        IReadOnlyList<EventEnvelope> events,
        long targetSequence,
        bool isDryRun = false,
        string? correlationId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(events);
        cancellationToken.ThrowIfCancellationRequested();

        string stateJson = $$"""{"count":{{events.Count}}}""";
        return Task.FromResult(AggregateReconstructionResult.Succeeded(stateJson, targetSequence));
    }
}
