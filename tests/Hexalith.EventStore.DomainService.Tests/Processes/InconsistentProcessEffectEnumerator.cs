using System.Collections;

using Hexalith.EventStore.Contracts.Processes;

namespace Hexalith.EventStore.DomainService.Tests.Processes;

/// <summary>An <see cref="IEnumerator{T}"/> test double that tracks <see cref="MoveNext"/> and <see cref="Current"/> independently.</summary>
internal sealed class InconsistentProcessEffectEnumerator(
    Func<int, bool> moveNext,
    Func<int, ProcessEffect> getCurrent) : IEnumerator<ProcessEffect>
{
    private int _index = -1;

    /// <inheritdoc/>
    public ProcessEffect Current => getCurrent(_index);

    /// <inheritdoc/>
    object IEnumerator.Current => Current;

    /// <inheritdoc/>
    public bool MoveNext()
    {
        int next = _index + 1;
        if (!moveNext(next))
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
