using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Server.DomainServices;

namespace Hexalith.EventStore.Server.Tests.DomainServices;

/// <summary>Implements up to the five-argument capture invoker signature without overriding the human-authority overload.</summary>
/// <param name="response">The domain result returned when invoked.</param>
internal sealed class FiveArgOnlyDomainServiceInvoker(DomainResult response) : IDomainServiceInvoker
{
    /// <summary>Gets the number of invocations received by the five-argument overload.</summary>
    internal int FiveArgCallCount { get; private set; }

    /// <summary>Gets the last <c>includePostCommandState</c> flag received by the five-argument overload.</summary>
    internal bool LastIncludePostCommandState { get; private set; }

    /// <summary>Gets the last <c>snapshotCaptureProfileId</c> received by the five-argument overload.</summary>
    internal string? LastSnapshotCaptureProfileId { get; private set; }

    /// <inheritdoc/>
    public Task<DomainResult> InvokeAsync(
        CommandEnvelope command,
        object? currentState,
        CancellationToken cancellationToken = default)
        => InvokeAsync(command, currentState, includePostCommandState: false, snapshotCaptureProfileId: null, cancellationToken);

    /// <inheritdoc/>
    public Task<DomainResult> InvokeAsync(
        CommandEnvelope command,
        object? currentState,
        bool includePostCommandState,
        string? snapshotCaptureProfileId,
        CancellationToken cancellationToken = default)
    {
        FiveArgCallCount++;
        LastIncludePostCommandState = includePostCommandState;
        LastSnapshotCaptureProfileId = snapshotCaptureProfileId;
        return Task.FromResult(response);
    }
}
