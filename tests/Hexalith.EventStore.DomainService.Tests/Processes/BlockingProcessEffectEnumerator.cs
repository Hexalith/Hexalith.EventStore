using System.Collections;

using Hexalith.EventStore.Contracts.Processes;

namespace Hexalith.EventStore.DomainService.Tests.Processes;

/// <summary>An <see cref="IEnumerator{T}"/> test double that invokes per-element hooks during enumeration.</summary>
internal sealed class BlockingProcessEffectEnumerator(
    IReadOnlyList<ProcessEffect> items,
    Action<int>? onMoveNext = null,
    Action<int>? onCurrent = null) : IEnumerator<ProcessEffect>
{
    private int _index = -1;

    /// <inheritdoc/>
    public ProcessEffect Current
    {
        get
        {
            onCurrent?.Invoke(_index);
            return items[_index];
        }
    }

    /// <inheritdoc/>
    object IEnumerator.Current => Current;

    /// <inheritdoc/>
    public bool MoveNext()
    {
        int next = _index + 1;
        onMoveNext?.Invoke(next);
        if (next >= items.Count)
        {
            return false;
        }

        _index = next;
        return true;
    }

    /// <inheritdoc/>
    public void Reset() => _index = -1;

    /// <inheritdoc/>
    public void Dispose()
    {
    }
}
