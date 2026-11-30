using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Testing.Fakes;

namespace Hexalith.EventStore.DomainService.Tests.Processes;

/// <summary>Lets a source write attempt its original CAS after the caller has stopped waiting.</summary>
internal sealed class LateProcessTransitionStore(InMemoryReadModelStore inner, string sourceKey) : IReadModelStore
{
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<bool> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _armed = 1;

    /// <summary>Completes when the provider has received the stalled source CAS.</summary>
    public Task Started => _started.Task;

    /// <summary>Gets the outcome of the provider's late CAS.</summary>
    public Task<bool> Result => _result.Task;

    /// <summary>Allows the stalled source write to attempt the original CAS.</summary>
    public void Release() => _release.TrySetResult();

    /// <inheritdoc/>
    public Task<ReadModelEntry<T>> GetAsync<T>(string storeName, string key, CancellationToken cancellationToken = default) where T : class
        => inner.GetAsync<T>(storeName, key, cancellationToken);

    /// <inheritdoc/>
    public Task SaveAsync<T>(string storeName, string key, T value, CancellationToken cancellationToken = default) where T : class
        => inner.SaveAsync(storeName, key, value, cancellationToken);

    /// <inheritdoc/>
    public async Task<bool> TrySaveAsync<T>(string storeName, string key, T value, string etag, CancellationToken cancellationToken = default) where T : class
    {
        if (key != sourceKey || value is not ProcessSourceState { Status: ProcessSourceStatus.Incomplete }
            || Interlocked.Exchange(ref _armed, 0) == 0)
        {
            return await inner.TrySaveAsync(storeName, key, value, etag, cancellationToken).ConfigureAwait(false);
        }

        _started.TrySetResult();
        await _release.Task.ConfigureAwait(false);
        bool saved = await inner.TrySaveAsync(storeName, key, value, etag, CancellationToken.None).ConfigureAwait(false);
        _result.TrySetResult(saved);
        return saved;
    }
}
