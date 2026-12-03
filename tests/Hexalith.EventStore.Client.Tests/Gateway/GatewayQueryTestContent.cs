using System.Net;
using System.Net.Http.Headers;

namespace Hexalith.EventStore.Client.Tests.Gateway;

/// <summary>Observes the SDK token while providing an artificial query body.</summary>
internal sealed class GatewayQueryTestContent : HttpContent
{
    private readonly TaskCompletionSource<CancellationToken> _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Func<Stream, CancellationToken, Task> _write;
    private readonly long? _contentLength;

    internal GatewayQueryTestContent(Func<Stream, CancellationToken, Task> write, long? contentLength = null)
    {
        _write = write;
        _contentLength = contentLength;
        Headers.ContentType = new MediaTypeHeaderValue("application/json");
    }

    internal Task<CancellationToken> Started => _started.Task;

    internal bool Disposed { get; private set; }

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        => SerializeToStreamAsync(stream, context, CancellationToken.None);

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
    {
        _started.SetResult(cancellationToken);
        return _write(stream, cancellationToken);
    }

    protected override bool TryComputeLength(out long length)
    {
        length = _contentLength.GetValueOrDefault();
        return _contentLength.HasValue;
    }

    protected override void Dispose(bool disposing)
    {
        Disposed = disposing;
        base.Dispose(disposing);
    }
}
