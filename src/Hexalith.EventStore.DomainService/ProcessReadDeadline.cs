using System.Diagnostics;

namespace Hexalith.EventStore.DomainService;

/// <summary>Bounds workers used to isolate synchronous blocking in read-only and effect adapters.</summary>
internal static class ProcessReadDeadline
{
    private static readonly ProcessReadWorkerPool AdapterWorkers = new(16);
    private static readonly ProcessReadWorkerPool ControlWorkers = new(8);
    private static readonly ProcessReadWorkerPool ConvergenceWorkers = new(8, allowWaiting: false);
    private static readonly ProcessReadWorkerPool EffectWorkers = new(16);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(object Scope, string ActorId), byte> Converging = new();

    /// <summary>Bounds a read-only domain adapter operation within the adapter worker pool.</summary>
    internal static async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> operation, TimeSpan timeout, CancellationToken cancellationToken)
        => await RunAsync(AdapterWorkers, operation, timeout, cancellationToken).ConfigureAwait(false);

    /// <summary>Isolates control-state reads from exhausted domain-adapter workers.</summary>
    internal static async Task<T> RunControlAsync<T>(Func<CancellationToken, Task<T>> operation, TimeSpan timeout, CancellationToken cancellationToken)
        => await RunAsync(ControlWorkers, operation, timeout, cancellationToken).ConfigureAwait(false);

    /// <summary>Isolates delegation and effect-submission calls from read and control-state workers.</summary>
    internal static async Task<T> RunEffectAsync<T>(Func<CancellationToken, Task<T>> operation, TimeSpan timeout, CancellationToken cancellationToken)
        => await RunAsync(EffectWorkers, operation, timeout, cancellationToken).ConfigureAwait(false);

    /// <summary>Bounds actor convergence separately so abandoned turns cannot exhaust control-state service.</summary>
    internal static async Task<T> RunConvergenceAsync<T>(object scope, string actorId, Func<CancellationToken, Task<T>> operation, TimeSpan timeout, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Converging.TryAdd((scope, actorId), 0)) throw new ProcessReadAdmissionException();
        return await RunAsync(ConvergenceWorkers, operation, timeout, cancellationToken,
            () => Converging.TryRemove((scope, actorId), out _)).ConfigureAwait(false);
    }

    /// <summary>Bounds a composite control operation without re-entering the control-read worker pool.</summary>
    internal static Task<T> RunDeadlineAsync<T>(Func<CancellationToken, Task<T>> operation, TimeSpan timeout, CancellationToken cancellationToken)
        => RunIsolatedAsync(workers: null, operation, timeout, cancellationToken, completed: null);

    /// <summary>Bounds a void composite control operation without re-entering the control-read worker pool.</summary>
    internal static async Task RunDeadlineAsync(Func<CancellationToken, Task> operation, TimeSpan timeout, CancellationToken cancellationToken)
        => _ = await RunIsolatedAsync(
            workers: null,
            async ct =>
            {
                await operation(ct).ConfigureAwait(false);
                return true;
            },
            timeout,
            cancellationToken,
            completed: null).ConfigureAwait(false);

    private static Task<T> RunAsync<T>(ProcessReadWorkerPool workers, Func<CancellationToken, Task<T>> operation, TimeSpan timeout,
        CancellationToken cancellationToken, Action? completed = null)
        => RunIsolatedAsync(workers, operation, timeout, cancellationToken, completed);

    private static async Task<T> RunIsolatedAsync<T>(ProcessReadWorkerPool? workers, Func<CancellationToken, Task<T>> operation, TimeSpan timeout,
        CancellationToken cancellationToken, Action? completed)
    {
        long started = Stopwatch.GetTimestamp();
        TimeSpan remaining;
        if (workers is not null)
        {
            try
            {
                await workers.AcquireAsync(timeout - Stopwatch.GetElapsedTime(started), cancellationToken).ConfigureAwait(false);
                remaining = timeout - Stopwatch.GetElapsedTime(started);
                if (remaining <= TimeSpan.Zero || cancellationToken.IsCancellationRequested)
                {
                    workers.Release(abandoned: false);
                    cancellationToken.ThrowIfCancellationRequested();
                    throw new ProcessReadAdmissionException();
                }
            }
            catch
            {
                completed?.Invoke();
                throw;
            }
        }
        else
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (timeout <= TimeSpan.Zero)
            {
                throw new TimeoutException();
            }
        }

        // Provider callbacks must not run inline with the caller's cancellation.
        var work = new CancellationTokenSource();
        CancellationToken providerToken = work.Token;
        Task<T> task = Task.Run(() => operation(providerToken), providerToken);
        Task? providerCancellation = null;
        try
        {
            // Charge admission and scheduling to the same bound as the provider operation.
            remaining = timeout - Stopwatch.GetElapsedTime(started);
            return await task.WaitAsync(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero, cancellationToken).ConfigureAwait(false);
        }
        catch when (!task.IsCompleted)
        {
            workers?.Abandon();
            providerCancellation = work.CancelAsync();
            throw;
        }
        finally
        {
            if (providerCancellation is null)
            {
                // The provider may have faulted as the caller stopped waiting.
                _ = task.Exception;
                ReleaseWorker(abandoned: false);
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
            ReleaseWorker(abandoned: true);
        }

        static async Task ObserveCompletionAsync(Task pending)
            => await pending.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        void ReleaseWorker(bool abandoned)
        {
            work.Dispose();
            workers?.Release(abandoned);
            completed?.Invoke();
        }
    }
}
