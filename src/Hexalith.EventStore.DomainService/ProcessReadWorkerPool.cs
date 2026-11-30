namespace Hexalith.EventStore.DomainService;

/// <summary>Bounds running and waiting reads while distinguishing live workers from abandoned ones.</summary>
/// <param name="capacity">The maximum number of workers and the maximum number of queued callers.</param>
/// <param name="allowWaiting">Whether a caller can wait for a worker.</param>
internal sealed class ProcessReadWorkerPool(int capacity, bool allowWaiting = true)
{
    private readonly SemaphoreSlim _workers = new(capacity, capacity);
    private readonly SemaphoreSlim? _waiting = allowWaiting ? new(capacity, capacity) : null;
    private int _abandoned;

    /// <summary>Acquires a worker within the caller's remaining admission budget.</summary>
    internal async Task AcquireAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (await _workers.WaitAsync(0, cancellationToken).ConfigureAwait(false)) return;

        if (_waiting is null || timeout <= TimeSpan.Zero || Volatile.Read(ref _abandoned) == capacity
            || !_waiting.Wait(0, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new ProcessReadAdmissionException();
        }

        try
        {
            if (!await _workers.WaitAsync(timeout, cancellationToken).ConfigureAwait(false))
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw new ProcessReadAdmissionException();
            }
        }
        finally
        {
            _waiting.Release();
        }
    }

    /// <summary>Records that a caller has stopped waiting on a worker that is still admitted.</summary>
    internal void Abandon() => Interlocked.Increment(ref _abandoned);

    /// <summary>Returns a worker and clears any abandoned status.</summary>
    internal void Release(bool abandoned)
    {
        if (abandoned) Interlocked.Decrement(ref _abandoned);
        _workers.Release();
    }
}
