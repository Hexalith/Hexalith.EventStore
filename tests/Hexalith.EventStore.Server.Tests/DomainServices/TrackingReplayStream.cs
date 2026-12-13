namespace Hexalith.EventStore.Server.Tests.DomainServices;

/// <summary>
/// Wraps a source stream or generates an unbounded repeating stream while recording exact bytes read
/// and optionally enforcing a maximum chunk size per read or cancellation mid-stream.
/// </summary>
internal sealed class TrackingReplayStream : Stream
{
    private readonly Stream? _inner;
    private readonly byte[]? _infinitePattern;
    private readonly int _maxChunkSize;
    private readonly long? _cancelAfterBytes;
    private readonly CancellationTokenSource? _cancellationToTrigger;
    private int _patternOffset;

    /// <summary>Creates a tracking stream over a finite inner stream.</summary>
    internal TrackingReplayStream(
        Stream inner,
        int maxChunkSize = int.MaxValue,
        long? cancelAfterBytes = null,
        CancellationTokenSource? cancellationToTrigger = null)
    {
        ArgumentNullException.ThrowIfNull(inner);
        _inner = inner;
        _maxChunkSize = maxChunkSize;
        _cancelAfterBytes = cancelAfterBytes;
        _cancellationToTrigger = cancellationToTrigger;
    }

    /// <summary>Creates an unbounded streaming body repeating the supplied UTF-8 pattern.</summary>
    internal TrackingReplayStream(
        byte[] infinitePattern,
        int maxChunkSize = 4096,
        long? cancelAfterBytes = null,
        CancellationTokenSource? cancellationToTrigger = null)
    {
        ArgumentNullException.ThrowIfNull(infinitePattern);
        if (infinitePattern.Length == 0)
        {
            throw new ArgumentException("Pattern must be non-empty.", nameof(infinitePattern));
        }

        _infinitePattern = infinitePattern;
        _maxChunkSize = maxChunkSize;
        _cancelAfterBytes = cancelAfterBytes;
        _cancellationToTrigger = cancellationToTrigger;
    }

    /// <summary>Gets total bytes returned across all reads.</summary>
    internal long TotalBytesRead { get; private set; }

    /// <summary>Gets whether the stream has been disposed.</summary>
    internal bool IsDisposed { get; private set; }

    /// <inheritdoc/>
    public override bool CanRead => !IsDisposed;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => false;

    /// <inheritdoc/>
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void Flush() => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count)
        => ReadAsync(buffer.AsMemory(offset, count), CancellationToken.None).AsTask().GetAwaiter().GetResult();

    /// <inheritdoc/>
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        if (_cancelAfterBytes is long cancelThreshold
            && TotalBytesRead >= cancelThreshold
            && _cancellationToTrigger is not null)
        {
            await _cancellationToTrigger.CancelAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }

        int limit = Math.Min(buffer.Length, _maxChunkSize);
        if (limit == 0)
        {
            return 0;
        }

        int read;
        if (_inner is not null)
        {
            read = await _inner.ReadAsync(buffer[..limit], cancellationToken).ConfigureAwait(false);
        }
        else
        {
            Span<byte> target = buffer.Span[..limit];
            byte[] pattern = _infinitePattern!;
            for (int i = 0; i < limit; i++)
            {
                target[i] = pattern[_patternOffset];
                _patternOffset = (_patternOffset + 1) % pattern.Length;
            }

            read = limit;
        }

        TotalBytesRead += read;
        return read;
    }

    /// <inheritdoc/>
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (!IsDisposed)
        {
            IsDisposed = true;
            if (disposing)
            {
                _inner?.Dispose();
            }
        }

        base.Dispose(disposing);
    }
}
