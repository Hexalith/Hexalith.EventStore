namespace Hexalith.EventStore.Admin.Server.Tests.Audit;

/// <summary>Simulates committing a remote mutation immediately before the caller disconnects.</summary>
/// <param name="caller">Caller cancellation source.</param>
internal sealed class CancelAfterDispatchHandler(CancellationTokenSource caller) : HttpMessageHandler
{
    /// <summary>Gets the number of committed remote calls.</summary>
    internal int Commits { get; private set; }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Commits++;
        await caller.CancelAsync();
        cancellationToken.ThrowIfCancellationRequested();
        throw new InvalidOperationException("Cancellation did not reach the dispatched call.");
    }
}
