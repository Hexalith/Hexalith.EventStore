namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Represents a validated, caller-owned secret map retrieved from the DAPR secret boundary.
/// Disposing this result zeroes all owned sensitive buffers.
/// </summary>
public sealed class SecretRetrievalResult : IDisposable
{
    private readonly Dictionary<string, SecretBuffer> _sensitiveValues;
    private readonly Dictionary<string, string> _nonSecretValues;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SecretRetrievalResult"/> class.
    /// </summary>
    /// <param name="logicalName">The store-relative logical secret name.</param>
    /// <param name="generation">The validated non-secret generation marker.</param>
    /// <param name="retrievedAtUtc">The UTC timestamp when the secret was fetched.</param>
    /// <param name="expiresAtUtc">The UTC timestamp when the bounded cache entry expires.</param>
    /// <param name="sensitiveValues">Owned sensitive buffers keyed by map key.</param>
    /// <param name="nonSecretValues">Validated non-secret values keyed by map key.</param>
    public SecretRetrievalResult(
        string logicalName,
        string generation,
        DateTimeOffset retrievedAtUtc,
        DateTimeOffset expiresAtUtc,
        IDictionary<string, SecretBuffer> sensitiveValues,
        IDictionary<string, string> nonSecretValues)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logicalName);
        ArgumentException.ThrowIfNullOrWhiteSpace(generation);
        ArgumentNullException.ThrowIfNull(sensitiveValues);
        ArgumentNullException.ThrowIfNull(nonSecretValues);

        LogicalName = logicalName;
        Generation = generation;
        RetrievedAtUtc = retrievedAtUtc;
        ExpiresAtUtc = expiresAtUtc;
        _sensitiveValues = new Dictionary<string, SecretBuffer>(sensitiveValues, StringComparer.Ordinal);
        _nonSecretValues = new Dictionary<string, string>(nonSecretValues, StringComparer.Ordinal);
    }

    /// <summary>Gets the store-relative logical secret name.</summary>
    public string LogicalName { get; }

    /// <summary>Gets the validated non-secret generation identifier.</summary>
    public string Generation { get; }

    /// <summary>Gets the UTC timestamp when this generation was retrieved from DAPR.</summary>
    public DateTimeOffset RetrievedAtUtc { get; }

    /// <summary>Gets the UTC timestamp when the bounded in-memory cache entry expires.</summary>
    public DateTimeOffset ExpiresAtUtc { get; }

    /// <summary>Gets the read-only map of non-secret values.</summary>
    public IReadOnlyDictionary<string, string> NonSecretValues => _nonSecretValues;

    /// <summary>Gets the read-only map of owned sensitive buffers.</summary>
    public IReadOnlyDictionary<string, SecretBuffer> SensitiveValues => _sensitiveValues;

    /// <summary>
    /// Attempts to decode a sensitive UTF-8 string value by map key.
    /// </summary>
    /// <param name="key">The map key name.</param>
    /// <param name="value">The decoded string value if present.</param>
    /// <returns><see langword="true"/> when the sensitive key exists.</returns>
    public bool TryGetSensitiveUtf8(string key, out string value)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_sensitiveValues.TryGetValue(key, out SecretBuffer? buffer))
        {
            value = buffer.DecodeUtf8();
            return true;
        }

        value = string.Empty;
        return false;
    }

    /// <summary>
    /// Attempts to copy sensitive bytes for a map key. Callers must zero the returned array after use.
    /// </summary>
    /// <param name="key">The map key name.</param>
    /// <param name="bytes">A newly allocated copy of the sensitive bytes if present.</param>
    /// <returns><see langword="true"/> when the sensitive key exists.</returns>
    public bool TryCopySensitiveBytes(string key, out byte[] bytes)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_sensitiveValues.TryGetValue(key, out SecretBuffer? buffer))
        {
            bytes = buffer.CopyBytes();
            return true;
        }

        bytes = [];
        return false;
    }

    /// <summary>
    /// Attempts to read a non-secret value by map key.
    /// </summary>
    /// <param name="key">The map key name.</param>
    /// <param name="value">The non-secret value if present.</param>
    /// <returns><see langword="true"/> when the non-secret key exists.</returns>
    public bool TryGetNonSecret(string key, out string value)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_nonSecretValues.TryGetValue(key, out string? found))
        {
            value = found;
            return true;
        }

        value = string.Empty;
        return false;
    }

    /// <summary>
    /// Creates an independent caller-owned clone with freshly copied sensitive buffers.
    /// </summary>
    /// <returns>A cloned <see cref="SecretRetrievalResult"/>.</returns>
    public SecretRetrievalResult Clone()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var clonedSensitive = new Dictionary<string, SecretBuffer>(_sensitiveValues.Count, StringComparer.Ordinal);
        try
        {
            foreach ((string key, SecretBuffer buffer) in _sensitiveValues)
            {
                clonedSensitive[key] = buffer.Clone();
            }

            return new SecretRetrievalResult(
                LogicalName,
                Generation,
                RetrievedAtUtc,
                ExpiresAtUtc,
                clonedSensitive,
                _nonSecretValues);
        }
        catch
        {
            foreach (SecretBuffer buffer in clonedSensitive.Values)
            {
                buffer.Dispose();
            }

            throw;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (SecretBuffer buffer in _sensitiveValues.Values)
        {
            buffer.Dispose();
        }
    }

    /// <inheritdoc/>
    public override string ToString()
        => $"SecretRetrievalResult(LogicalName={LogicalName}, Generation={Generation}, ExpiresAtUtc={ExpiresAtUtc:O})";
}
