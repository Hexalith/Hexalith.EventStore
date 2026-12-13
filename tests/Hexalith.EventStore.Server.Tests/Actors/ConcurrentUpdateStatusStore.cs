using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Testing.Fakes;

namespace Hexalith.EventStore.Server.Tests.Actors;

/// <summary>
/// Wraps <see cref="InMemoryCommandStatusStore"/> to inject a concurrent status update between
/// <see cref="ObserveStatusAsync"/> and <see cref="TryWriteStatusAsync"/> while tracking calls.
/// </summary>
/// <param name="inner">The backing in-memory status store.</param>
/// <param name="onAfterObserve">
/// Optional callback executed immediately after <see cref="ObserveStatusAsync"/> returns,
/// simulating a concurrent writer mutating the key before the conditional repair write executes.
/// </param>
internal sealed class ConcurrentUpdateStatusStore(
    InMemoryCommandStatusStore inner,
    Func<CommandStatusObservation, Task>? onAfterObserve = null) : IConditionalCommandStatusStore
{
    /// <summary>Gets the number of unconditional <see cref="WriteStatusAsync"/> calls observed.</summary>
    public int UnconditionalWriteCount { get; private set; }

    /// <summary>Gets the number of conditional <see cref="TryWriteStatusAsync"/> calls observed.</summary>
    public int ConditionalWriteCount { get; private set; }

    /// <summary>Gets the result returned by the most recent <see cref="TryWriteStatusAsync"/> call.</summary>
    public bool? LastConditionalWriteResult { get; private set; }

    /// <inheritdoc />
    public Task WriteStatusAsync(
        string tenantId,
        string messageId,
        CommandStatusRecord status,
        CancellationToken cancellationToken = default)
    {
        UnconditionalWriteCount++;
        return inner.WriteStatusAsync(tenantId, messageId, status, cancellationToken);
    }

    /// <inheritdoc />
    public Task<CommandStatusRecord?> ReadStatusAsync(
        string tenantId,
        string messageId,
        CancellationToken cancellationToken = default)
        => inner.ReadStatusAsync(tenantId, messageId, cancellationToken);

    /// <inheritdoc />
    public async Task<CommandStatusObservation> ObserveStatusAsync(
        string tenantId,
        string messageId,
        CancellationToken cancellationToken = default)
    {
        CommandStatusObservation observation = await inner
            .ObserveStatusAsync(tenantId, messageId, cancellationToken)
            .ConfigureAwait(false);
        if (onAfterObserve is not null)
        {
            await onAfterObserve(observation).ConfigureAwait(false);
        }

        return observation;
    }

    /// <inheritdoc />
    public async Task<bool> TryWriteStatusAsync(
        string tenantId,
        string messageId,
        CommandStatusRecord status,
        string? expectedETag,
        CancellationToken cancellationToken = default)
    {
        ConditionalWriteCount++;
        bool result = await inner
            .TryWriteStatusAsync(tenantId, messageId, status, expectedETag, cancellationToken)
            .ConfigureAwait(false);
        LastConditionalWriteResult = result;
        return result;
    }
}
