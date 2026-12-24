namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>Interrupts an actual transaction during upload or after the sidecar has handled the request.</summary>
internal sealed class InterruptedArchiveTransport : DelegatingHandler
{
    private readonly bool _inFlight;

    /// <summary>Disables proxy and redirect fallback for the approved loopback endpoint.</summary>
    internal InterruptedArchiveTransport(bool inFlight = false)
        : base(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false }) => _inFlight = inFlight;

    /// <summary>Gets whether the selected boundary was reached.</summary>
    internal bool Interrupted { get; private set; }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_inFlight)
        {
            if (request.RequestUri?.AbsolutePath.EndsWith("/ExecuteStateTransaction", StringComparison.Ordinal) != true
                || request.Content is null)
                throw new InvalidOperationException("Expected a single state transaction.");

            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            request.Content = new InterruptedUpload(request.Content, () =>
            {
                Interrupted = true;
                stop.Cancel();
            });
            return await base.SendAsync(request, stop.Token);
        }

        using var response = await base.SendAsync(request, cancellationToken);
        _ = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        Interrupted = true;
        throw new IOException("Transaction response interrupted.");
    }

    private sealed class InterruptedUpload : HttpContent
    {
        private readonly HttpContent _body;
        private readonly Action _interrupt;

        internal InterruptedUpload(HttpContent body, Action interrupt)
        {
            _body = body;
            _interrupt = interrupt;
            foreach (var header in body.Headers) _ = Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        protected override async Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
        {
            await _body.CopyToAsync(stream, context);
            await stream.FlushAsync();
            // Cancel before HTTP/2 finishes the request stream or delivers a response.
            _interrupt();
            throw new IOException("Transaction upload interrupted.");
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _body.Dispose();
            base.Dispose(disposing);
        }
    }
}
