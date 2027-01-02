using System.Text;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>A bounded, opaque, non-bearer delegation provenance record persisted atomically with a Durable Task admission.</summary>
/// <param name="Payload">The versioned, attested non-bearer provenance payload. Must be non-empty, non-bearer, and within <paramref name="MaxBytes"/> UTF-8 bytes.</param>
/// <param name="MaxBytes">The maximum permitted UTF-8 byte length for <paramref name="Payload"/>. Must be positive.</param>
/// <remarks>EventStore persists this payload as opaque bytes associated with the committed task and exposes it only to trusted host recovery code. Never persist access tokens, refresh tokens, or raw bearer credentials.</remarks>
public sealed record DurableTaskDelegationProvenance(string Payload, int MaxBytes)
{
    /// <summary>Validates that the provenance payload is non-empty, non-bearer, and within <see cref="MaxBytes"/> UTF-8 bytes without exposing payload content.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="MaxBytes"/> is zero or negative.</exception>
    /// <exception cref="ArgumentException"><see cref="Payload"/> is null, whitespace, appears to carry a bearer credential, or exceeds <see cref="MaxBytes"/> UTF-8 bytes.</exception>
    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaxBytes);
        if (string.IsNullOrWhiteSpace(Payload))
        {
            throw new ArgumentException("The Durable Task delegation provenance payload must be non-empty.", nameof(Payload));
        }

        if (Payload.AsSpan().TrimStart().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The Durable Task delegation provenance payload must not contain a raw bearer credential.", nameof(Payload));
        }

        int byteCount = Encoding.UTF8.GetByteCount(Payload);
        if (byteCount > MaxBytes)
        {
            throw new ArgumentException(
                $"The Durable Task delegation provenance payload exceeds the maximum permitted size of {MaxBytes} UTF-8 bytes.",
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
