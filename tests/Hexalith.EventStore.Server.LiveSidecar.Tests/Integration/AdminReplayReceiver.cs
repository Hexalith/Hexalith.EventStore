extern alias operations;

using Dapr.Client;

using operations::Hexalith.EventStore.Operations.Replay;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Acknowledges the drain reminder only after the replayed bytes are durable in the fixture store.</summary>
internal sealed class AdminReplayReceiver(DaprClient state) : IDeadLetterReplayTransport
{
    /// <inheritdoc/>
    public Task DeliverAsync(byte[] body, CancellationToken cancellationToken = default)
        => state.SaveStateAsync("statestore", "replay-receipt", body, cancellationToken: cancellationToken);
}
