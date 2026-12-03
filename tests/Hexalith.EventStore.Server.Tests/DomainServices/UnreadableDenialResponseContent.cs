using System.Net;

namespace Hexalith.EventStore.Server.Tests.DomainServices;

/// <summary>Detects any attempt to acquire or buffer a metadata-only denial's body.</summary>
internal sealed class UnreadableDenialResponseContent : HttpContent
{
    /// <summary>Gets the number of attempted reads, including failures caught by the caller.</summary>
    internal int ReadAttempts { get; private set; }

    /// <inheritdoc/>
    protected override Stream CreateContentReadStream(CancellationToken cancellationToken) => throw ReadAttempted();

    /// <inheritdoc/>
    protected override Task<Stream> CreateContentReadStreamAsync() => throw ReadAttempted();

    /// <inheritdoc/>
    protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken) => throw ReadAttempted();

    /// <inheritdoc/>
    protected override void SerializeToStream(Stream stream, TransportContext? context, CancellationToken cancellationToken)
        => throw ReadAttempted();

    /// <inheritdoc/>
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => throw ReadAttempted();

    /// <inheritdoc/>
    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }

    private InvalidOperationException ReadAttempted()
    {
        ReadAttempts++;
        return new InvalidOperationException("The invoker attempted to read a metadata-only denial body.");
    }
}
