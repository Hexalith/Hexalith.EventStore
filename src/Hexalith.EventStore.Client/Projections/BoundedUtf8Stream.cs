using System.Buffers;

namespace Hexalith.EventStore.Client.Projections;

/// <summary>Buffers UTF-8 bytes up to an inclusive maximum and fails immediately once that limit is exceeded.</summary>
internal sealed class BoundedUtf8Stream : Stream
{
    private const int DefaultInitialCapacity = 4096;

    private readonly int _maxBytes;
    private byte[]? _buffer;
    private int _written;

    /// <summary>Initializes a new bounded UTF-8 stream.</summary>
    /// <param name="maxBytes">The inclusive maximum number of bytes that can be written.</param>
    internal BoundedUtf8Stream(int maxBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);
        _maxBytes = maxBytes;
        _buffer = maxBytes == 0 ? [] : ArrayPool<byte>.Shared.Rent(Math.Min(DefaultInitialCapacity, maxBytes));
    }

    /// <summary>Gets the UTF-8 bytes written so far.</summary>
    internal ReadOnlySpan<byte> WrittenSpan
    {
        get
        {
            ObjectDisposedException.ThrowIf(_buffer is null, this);
            return _buffer.AsSpan(0, _written);
        }
    }

    /// <inheritdoc/>
    public override bool CanRead => false;

    /// <inheritdoc/>
    public override bool CanSeek => false;

    /// <inheritdoc/>
    public override bool CanWrite => _buffer is not null;

    /// <inheritdoc/>
    public override long Length
    {
        get
        {
            ObjectDisposedException.ThrowIf(_buffer is null, this);
            return _written;
        }
    }

    /// <inheritdoc/>
    public override long Position
    {
        get
        {
            ObjectDisposedException.ThrowIf(_buffer is null, this);
            return _written;
        }
        set => throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void Flush()
    {
    }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        Write(buffer.AsSpan(offset, count));
    }

    /// <inheritdoc/>
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_buffer is null, this);
        if (buffer.IsEmpty)
        {
            return;
        }

        if (buffer.Length > _maxBytes - _written)
        {
            throw new BoundedUtf8StreamLimitExceededException(_maxBytes);
        }

        EnsureCapacity(_written + buffer.Length);
        buffer.CopyTo(_buffer.AsSpan(_written));
        _written += buffer.Length;
    }

    /// <inheritdoc/>
    public override void WriteByte(byte value)
    {
        ObjectDisposedException.ThrowIf(_buffer is null, this);
        if (_written >= _maxBytes)
        {
            throw new BoundedUtf8StreamLimitExceededException(_maxBytes);
        }

        EnsureCapacity(_written + 1);
        _buffer[_written++] = value;
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && _buffer is { } buffer)
        {
            _buffer = null;
            if (buffer.Length > 0)
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        base.Dispose(disposing);
    }

    private void EnsureCapacity(int required)
    {
        if (_buffer!.Length >= required)
        {
            return;
        }

        int target = (int)Math.Min(Math.Max((long)required, (long)_buffer.Length * 2), _maxBytes);
        byte[] next = ArrayPool<byte>.Shared.Rent(target);
        _buffer.AsSpan(0, _written).CopyTo(next);
        ArrayPool<byte>.Shared.Return(_buffer);
        _buffer = next;
    }
}
