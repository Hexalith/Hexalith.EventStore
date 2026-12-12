namespace Hexalith.EventStore.Operations.Models;

/// <summary>
/// Stores the ordered identifiers retained by one topic drain actor.
/// </summary>
/// <param name="MessageIds">The oldest-first message identifiers.</param>
public sealed record DeadLetterIndex(IReadOnlyList<string> MessageIds)
{
    /// <summary>Gets an empty index.</summary>
    public static DeadLetterIndex Empty { get; } = new([]) { Entries = [] };

    /// <summary>
    /// Gets lightweight per-item metadata aligned with <see cref="MessageIds"/>, or null for legacy indexes
    /// persisted before bounded-cost metadata was maintained.
    /// </summary>
    public IReadOnlyList<DeadLetterIndexEntry>? Entries { get; init; }
}
