namespace Hexalith.EventStore.Server.Tests.Routing;

/// <summary>Derived <see cref="HttpClientHandler"/> whose runtime type cannot be cloned by native property copy.</summary>
internal sealed class DerivedRedirectHttpClientHandler : HttpClientHandler
{
    private int _sendCalls;
    private int _disposeCalls;

    /// <summary>Gets the number of HTTP sends executed directly by this handler.</summary>
    internal int SendCalls => Volatile.Read(ref _sendCalls);

    /// <summary>Gets the number of managed disposals observed by this handler.</summary>
    internal int DisposeCalls => Volatile.Read(ref _disposeCalls);

    /// <inheritdoc/>
    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _sendCalls);
        return base.Send(request, cancellationToken);
    }

    /// <inheritdoc/>
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _sendCalls);
        return base.SendAsync(request, cancellationToken);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Interlocked.Increment(ref _disposeCalls);
        }

        base.Dispose(disposing);
    }
}
