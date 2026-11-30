namespace Hexalith.EventStore.DomainService;

/// <summary>Bounds workers used to isolate synchronous blocking in read-only adapters.</summary>
internal static class ProcessReadDeadline
{
    private static readonly SemaphoreSlim AdapterSlots = new(16, 16);
    private static readonly SemaphoreSlim ControlSlots = new(8, 8);
    private static readonly SemaphoreSlim ConvergenceSlots = new(8, 8);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(object Scope, string ActorId), byte> Converging = new();

    internal static async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> operation, TimeSpan timeout, CancellationToken cancellationToken)
        => await RunAsync(AdapterSlots, operation, timeout, cancellationToken).ConfigureAwait(false);

    /// <summary>Isolates control-state reads from exhausted domain-adapter workers.</summary>
    internal static async Task<T> RunControlAsync<T>(Func<CancellationToken, Task<T>> operation, TimeSpan timeout, CancellationToken cancellationToken)
        => await RunAsync(ControlSlots, operation, timeout, cancellationToken).ConfigureAwait(false);

    /// <summary>Bounds actor convergence separately so abandoned turns cannot exhaust control-state service.</summary>
    internal static async Task<T> RunConvergenceAsync<T>(object scope, string actorId, Func<CancellationToken, Task<T>> operation, TimeSpan timeout, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Converging.TryAdd((scope, actorId), 0)) throw new ProcessReadAdmissionException();
        return await RunAsync(ConvergenceSlots, operation, timeout, cancellationToken,
            () => Converging.TryRemove((scope, actorId), out _)).ConfigureAwait(false);
    }

    private static async Task<T> RunAsync<T>(SemaphoreSlim slots, Func<CancellationToken, Task<T>> operation, TimeSpan timeout,
        CancellationToken cancellationToken, Action? completed = null)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!await slots.WaitAsync(0, cancellationToken).ConfigureAwait(false))
                throw new ProcessReadAdmissionException();
        }
        catch
        {
            completed?.Invoke();
            throw;
        }
        // Provider callbacks must not run inline with the caller's cancellation.
        var work = new CancellationTokenSource();
        CancellationToken providerToken = work.Token;
        Task<T> task = Task.Run(() => operation(providerToken), providerToken);
        Task? providerCancellation = null;
        try
        {
            return await task.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
        }
        catch when (!task.IsCompleted)
        {
            providerCancellation = work.CancelAsync();
            throw;
        }
        finally
        {
            if (providerCancellation is null)
            {
                // The provider may have faulted as the caller stopped waiting.
                _ = task.Exception;
                ReleaseWorker();
            }
            else
            {
                _ = ReleaseAbandonedWorkerAsync(providerCancellation);
            }
        }

        async Task ReleaseAbandonedWorkerAsync(Task cancellation)
        {
            // Observe each fault independently, even if the other task never finishes.
            await Task.WhenAll(ObserveCompletionAsync(task), ObserveCompletionAsync(cancellation)).ConfigureAwait(false);
            ReleaseWorker();
        }

        static async Task ObserveCompletionAsync(Task pending)
            => await pending.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        void ReleaseWorker()
        {
            work.Dispose();
            slots.Release();
            completed?.Invoke();
        }
    }
}
