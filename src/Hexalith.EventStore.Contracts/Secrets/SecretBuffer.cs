using System.Security.Cryptography;
using System.Text;

namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Holds a sensitive secret value in an owned byte buffer that is explicitly zeroed on disposal.
/// </summary>
public sealed class SecretBuffer : IDisposable
{
    private readonly Lock _sync = new();
    private byte[]? _bytes;

    /// <summary>
    /// Initializes a new instance of the <see cref="SecretBuffer"/> class by taking ownership of a copy of <paramref name="bytes"/>.
    /// </summary>
    /// <param name="bytes">The sensitive bytes to copy into the owned buffer.</param>
    public SecretBuffer(ReadOnlySpan<byte> bytes)
    {
        _bytes = bytes.ToArray();
    }

    /// <summary>
    /// Creates a <see cref="SecretBuffer"/> containing the UTF-8 encoding of <paramref name="value"/>.
    /// </summary>
    /// <param name="value">The sensitive string value.</param>
    /// <returns>A newly allocated <see cref="SecretBuffer"/>.</returns>
    public static SecretBuffer FromUtf8(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        byte[] encoded = Encoding.UTF8.GetBytes(value);
        try
        {
            return new SecretBuffer(encoded);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(encoded);
        }
    }

    /// <summary>
    /// Gets a value indicating whether this buffer has been disposed and zeroed.
    /// </summary>
    public bool IsDisposed
    {
        get
        {
            lock (_sync)
            {
                return _bytes is null;
            }
        }
    }

    /// <summary>
    /// Gets the byte length of the sensitive buffer.
    /// </summary>
    public int Length
    {
        get
        {
            lock (_sync)
            {
                ObjectDisposedException.ThrowIf(_bytes is null, this);
                return _bytes.Length;
            }
        }
    }

    /// <summary>
    /// Returns a read-only span over the sensitive bytes.
    /// </summary>
    /// <returns>A read-only span over the underlying buffer.</returns>
    public ReadOnlySpan<byte> AsSpan()
    {
        lock (_sync)
        {
            byte[]? bytes = _bytes;
            ObjectDisposedException.ThrowIf(bytes is null, this);
            return bytes;
        }
    }

    /// <summary>
    /// Returns a newly allocated copy of the underlying sensitive bytes; callers must zero the copy after use.
    /// </summary>
    /// <returns>A fresh byte array copy.</returns>
    public byte[] CopyBytes()
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_bytes is null, this);
            return _bytes.ToArray();
        }
    }

    /// <summary>
    /// Decodes the underlying UTF-8 bytes to a string.
    /// </summary>
    /// <returns>The decoded UTF-8 string.</returns>
    public string DecodeUtf8()
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_bytes is null, this);
            return Encoding.UTF8.GetString(_bytes);
        }
    }

    /// <summary>
    /// Creates an independent clone of this sensitive buffer.
    /// </summary>
    /// <returns>A new <see cref="SecretBuffer"/> containing a copy of the bytes.</returns>
    public SecretBuffer Clone()
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_bytes is null, this);
            return new SecretBuffer(_bytes);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_sync)
        {
            byte[]? buffer = _bytes;
            if (buffer is null)
            {
                return;
            }

            _bytes = null;
            CryptographicOperations.ZeroMemory(buffer);
        }
    }

    /// <inheritdoc/>
    public override string ToString() => "[REDACTED]";
}
