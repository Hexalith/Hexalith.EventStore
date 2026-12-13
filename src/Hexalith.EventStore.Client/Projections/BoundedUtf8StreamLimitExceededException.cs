namespace Hexalith.EventStore.Client.Projections;

/// <summary>Signals that a bounded UTF-8 stream write exceeded its configured inclusive byte limit.</summary>
/// <param name="maxBytes">The configured inclusive maximum byte limit.</param>
internal sealed class BoundedUtf8StreamLimitExceededException(int maxBytes)
    : InvalidOperationException($"Bounded UTF-8 stream exceeded the maximum limit of {maxBytes} bytes.")
{
    /// <summary>Gets the configured inclusive maximum byte limit.</summary>
    public int MaxBytes { get; } = maxBytes;
}
