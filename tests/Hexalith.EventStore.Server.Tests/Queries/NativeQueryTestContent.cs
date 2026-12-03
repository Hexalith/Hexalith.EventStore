using System.Net;
using System.Net.Http.Headers;

namespace Hexalith.EventStore.Server.Tests.Queries;

/// <summary>Provides independently observable body consumption for the named native query transport.</summary>
internal sealed class NativeQueryTestContent(Func<Stream, CancellationToken, Task> write) : HttpContent
{
    private readonly TaskCompletionSource<CancellationToken> _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal Task<CancellationToken> Started => _started.Task;

    internal bool Disposed { get; private set; }

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        => SerializeToStreamAsync(stream, context, CancellationToken.None);

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
    {
        Headers.ContentType = new MediaTypeHeaderValue("application/json");
        _started.SetResult(cancellationToken);
        return write(stream, cancellationToken);
    }

    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }

    protected override void Dispose(bool disposing)
    {
        Disposed = disposing;
        base.Dispose(disposing);
    }
}
