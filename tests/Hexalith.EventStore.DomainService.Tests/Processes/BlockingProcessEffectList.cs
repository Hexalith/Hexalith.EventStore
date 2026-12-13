using System.Collections;

using Hexalith.EventStore.Contracts.Processes;

namespace Hexalith.EventStore.DomainService.Tests.Processes;

/// <summary>An <see cref="IReadOnlyList{T}"/> test double whose access and enumeration stages can signal, block, or run hooks.</summary>
internal sealed class BlockingProcessEffectList(
    IReadOnlyList<ProcessEffect> items,
    Action? onCount = null,
    Action? onGetEnumerator = null,
    Action<int>? onMoveNext = null,
    Action<int>? onCurrent = null) : IReadOnlyList<ProcessEffect>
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
            onCount?.Invoke();
            return items.Count;
        }
    }

    /// <inheritdoc/>
    public ProcessEffect this[int index] => items[index];

    /// <inheritdoc/>
    public IEnumerator<ProcessEffect> GetEnumerator()
    {
        _ = Interlocked.Increment(ref _getEnumeratorCalls);
        onGetEnumerator?.Invoke();
        return new BlockingProcessEffectEnumerator(
            items,
            index =>
            {
                _ = Interlocked.Increment(ref _moveNextCalls);
                onMoveNext?.Invoke(index);
            },
            index =>
            {
                _ = Interlocked.Increment(ref _currentReads);
                onCurrent?.Invoke(index);
            });
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
