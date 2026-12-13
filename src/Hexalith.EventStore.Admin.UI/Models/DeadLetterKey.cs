using Hexalith.EventStore.Admin.Abstractions.Models.DeadLetters;

namespace Hexalith.EventStore.Admin.UI.Models;

/// <summary>
/// Uniquely identifies a dead-letter entry by tenant and message identifier using ordinal comparison.
/// </summary>
/// <param name="TenantId">The tenant identifier.</param>
/// <param name="MessageId">The message identifier.</param>
public readonly record struct DeadLetterKey(string TenantId, string MessageId)
{
    /// <summary>
    /// Creates a composite key from a dead-letter entry.
    /// </summary>
    /// <param name="entry">The dead-letter entry.</param>
    /// <returns>The composite <see cref="DeadLetterKey"/> for the entry.</returns>
    public static DeadLetterKey FromEntry(DeadLetterEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new DeadLetterKey(entry.TenantId, entry.MessageId);
    }

    /// <summary>
    /// Determines whether this key equals another key using ordinal comparison for both tenant and message identifiers.
    /// </summary>
    /// <param name="other">The other key to compare against.</param>
    /// <returns><c>true</c> if both identifiers match ordinally; otherwise, <c>false</c>.</returns>
    public bool Equals(DeadLetterKey other) =>
        StringComparer.Ordinal.Equals(TenantId, other.TenantId)
        && StringComparer.Ordinal.Equals(MessageId, other.MessageId);

    /// <summary>
    /// Computes an ordinal hash code for the composite key.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(TenantId, StringComparer.Ordinal);
        hash.Add(MessageId, StringComparer.Ordinal);
        return hash.ToHashCode();
    }
}
