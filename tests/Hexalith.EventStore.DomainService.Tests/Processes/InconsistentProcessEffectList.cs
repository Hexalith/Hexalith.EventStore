using System.Collections;

using Hexalith.EventStore.Contracts.Processes;

namespace Hexalith.EventStore.DomainService.Tests.Processes;

/// <summary>
/// An <see cref="IReadOnlyList{T}"/> test double whose reported <see cref="Count"/> can differ from the
/// items yielded by enumeration, supporting mutating or unbounded sequences.
/// </summary>
internal sealed class InconsistentProcessEffectList(
    Func<int> countProvider,
    Func<int, bool> hasItemAt,
    Func<int, ProcessEffect> itemAt) : IReadOnlyList<ProcessEffect>
{
    private int _countReads;
    private int _getEnumeratorCalls;
    private int _moveNextCalls;
    private int _currentReads;

    /// <summary>Gets the number of times <see cref="Count"/> was read.</summary>
    public int CountReads => Volatile.Read(ref _countReads);

    /// <summary>Gets the number of times <see cref="GetEnumerator"/> was called.</summary>
    public int GetEnumeratorCalls => Volatile.Read(ref _getEnumeratorCalls);

    /// <summary>Gets the number of times <see cref="IEnumerator.MoveNext"/> was called.</summary>
    public int MoveNextCalls => Volatile.Read(ref _moveNextCalls);

    /// <summary>Gets the number of times <see cref="IEnumerator{T}.Current"/> was read.</summary>
    public int CurrentReads => Volatile.Read(ref _currentReads);

    /// <inheritdoc/>
    public int Count
    {
        get
        {
            _ = Interlocked.Increment(ref _countReads);
            return countProvider();
        }
    }

    /// <inheritdoc/>
    public ProcessEffect this[int index] => itemAt(index);

    /// <inheritdoc/>
    public IEnumerator<ProcessEffect> GetEnumerator()
    {
        _ = Interlocked.Increment(ref _getEnumeratorCalls);
        return new InconsistentProcessEffectEnumerator(
            index =>
            {
                _ = Interlocked.Increment(ref _moveNextCalls);
                return hasItemAt(index);
            },
            index =>
            {
                _ = Interlocked.Increment(ref _currentReads);
                return itemAt(index);
            });
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
