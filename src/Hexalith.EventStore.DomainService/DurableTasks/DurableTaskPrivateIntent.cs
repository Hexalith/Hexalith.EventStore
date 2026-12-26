using System.Text;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>A bounded private workflow intent persisted atomically with a Durable Task admission.</summary>
/// <param name="Payload">The serialized private workflow intent payload. Must be non-empty and within <paramref name="MaxBytes"/> UTF-8 bytes.</param>
/// <param name="MaxBytes">The maximum permitted UTF-8 byte length for <paramref name="Payload"/>. Must be positive.</param>
public sealed record DurableTaskPrivateIntent(string Payload, int MaxBytes)
{
    /// <summary>Validates that the private intent payload is non-empty and within the declared UTF-8 byte limit without exposing payload content.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="MaxBytes"/> is zero or negative.</exception>
    /// <exception cref="ArgumentException"><see cref="Payload"/> is null, whitespace, or exceeds <see cref="MaxBytes"/> UTF-8 bytes.</exception>
    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxBytes);
        if (string.IsNullOrWhiteSpace(Payload))
        {
            throw new ArgumentException("The Durable Task private intent payload must be non-empty.", nameof(Payload));
        }

        int byteCount = Encoding.UTF8.GetByteCount(Payload);
        if (byteCount > MaxBytes)
        {
            throw new ArgumentException(
                $"The Durable Task private intent payload exceeds the maximum permitted size of {MaxBytes} UTF-8 bytes.",
                nameof(Payload));
        }
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("HasPayload = ");
        builder.Append(!string.IsNullOrEmpty(Payload));
        builder.Append(", MaxBytes = ");
        builder.Append(MaxBytes);
        return true;
    }
}
