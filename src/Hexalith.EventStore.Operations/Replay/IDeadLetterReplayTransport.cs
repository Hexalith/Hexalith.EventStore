namespace Hexalith.EventStore.Operations.Replay;

/// <summary>
/// Delivers one retained structured CloudEvent through Dapr service invocation.
/// </summary>
public interface IDeadLetterReplayTransport
{
    /// <summary>Delivers the original bytes to the configured subscriber route.</summary>
    Task DeliverAsync(byte[] body, CancellationToken cancellationToken = default);

    /// <summary>Delivers to the configured replay method of a specific, isolated drain actor.</summary>
    Task DeliverScopedAsync(string actorId, byte[] body, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("The replay transport does not support isolated actor scopes.");
}
