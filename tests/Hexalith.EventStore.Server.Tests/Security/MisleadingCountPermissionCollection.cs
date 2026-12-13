using System.Collections;

namespace Hexalith.EventStore.Server.Tests.Security;

/// <summary>
/// Test collection that exposes a configurable <see cref="Count"/> while tracking how many elements were enumerated.
/// </summary>
/// <param name="reportedCount">The value returned by <see cref="Count"/>.</param>
/// <param name="actualCount">The number of elements yielded by enumeration.</param>
/// <param name="itemFactory">Factory producing each yielded element from its zero-based index.</param>
internal sealed class MisleadingCountPermissionCollection(
    int reportedCount,
    int actualCount,
    Func<int, string> itemFactory) : IReadOnlyCollection<string>
{
    /// <summary>Gets the number of elements yielded so far.</summary>
    public int EnumeratedCount { get; private set; }

    /// <inheritdoc />
    public int Count => reportedCount;

    /// <inheritdoc />
    public IEnumerator<string> GetEnumerator()
    {
        for (int index = 0; index < actualCount; index++)
        {
            EnumeratedCount++;
            yield return itemFactory(index);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
