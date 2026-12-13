using System.Net;
using System.Net.Http.Headers;

namespace Hexalith.EventStore.Server.Tests.DomainServices;

/// <summary>
/// Custom <see cref="HttpContent"/> that detects premature whole-body buffering (as occurs under
/// <see cref="HttpCompletionOption.ResponseContentRead"/>) and tracks whether the body stream was opened.
/// </summary>
internal sealed class StreamingReplayHttpContent : HttpContent
{
    private readonly Func<Stream> _streamFactory;
    private readonly long? _declaredContentLength;
    private readonly bool _failOnBuffer;

    /// <summary>Creates streaming HTTP content with optional explicit Content-Length.</summary>
    internal StreamingReplayHttpContent(
        Func<Stream> streamFactory,
        long? declaredContentLength = null,
        bool failOnBuffer = true)
    {
        ArgumentNullException.ThrowIfNull(streamFactory);
        _streamFactory = streamFactory;
        _declaredContentLength = declaredContentLength;
        _failOnBuffer = failOnBuffer;
        Headers.ContentType = new MediaTypeHeaderValue("application/json");
        if (declaredContentLength.HasValue)
        {
            Headers.ContentLength = declaredContentLength.Value;
        }
    }

    /// <summary>Gets whether <see cref="CreateContentReadStreamAsync"/> was invoked.</summary>
    internal bool ReadStreamRequested { get; private set; }

    /// <summary>Gets whether <see cref="SerializeToStreamAsync(Stream, TransportContext?)"/> was invoked.</summary>
    internal bool SerializeToStreamCalled { get; private set; }

    /// <inheritdoc/>
    protected override Task<Stream> CreateContentReadStreamAsync()
    {
        ReadStreamRequested = true;
        return Task.FromResult(_streamFactory());
    }

    /// <inheritdoc/>
    protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken)
    {
        ReadStreamRequested = true;
        return Task.FromResult(_streamFactory());
    }

    /// <inheritdoc/>
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        => SerializeToStreamAsync(stream, context, CancellationToken.None);

    /// <inheritdoc/>
    protected override async Task SerializeToStreamAsync(
        Stream stream,
        TransportContext? context,
        CancellationToken cancellationToken)
    {
        SerializeToStreamCalled = true;
        if (_failOnBuffer)
        {
            throw new InvalidOperationException(
                "Response body was eagerly buffered instead of streamed with HttpCompletionOption.ResponseHeadersRead.");
        }

        using Stream source = _streamFactory();
        await source.CopyToAsync(stream, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override bool TryComputeLength(out long length)
    {
        if (_declaredContentLength.HasValue)
        {
            length = _declaredContentLength.Value;
            return true;
        }

        length = 0;
        return false;
    }
}
