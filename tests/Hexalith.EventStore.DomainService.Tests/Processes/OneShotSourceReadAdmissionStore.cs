using Hexalith.EventStore.Client.Projections;

namespace Hexalith.EventStore.DomainService.Tests.Processes;

/// <summary>Refuses the next read of a selected source when armed by a test stage.</summary>
internal sealed class OneShotSourceReadAdmissionStore(IReadModelStore inner, string sourceKey) : IReadModelStore
{
    private int _armed;

    /// <summary>Whether the test's selected read was refused.</summary>
    public bool Fired { get; private set; }

    /// <summary>Arms one refusal for the selected source.</summary>
    public void Arm() => Interlocked.Exchange(ref _armed, 1);

    /// <inheritdoc/>
    public Task<ReadModelEntry<T>> GetAsync<T>(string storeName, string key, CancellationToken cancellationToken = default) where T : class
    {
        if (key == sourceKey && Interlocked.Exchange(ref _armed, 0) != 0)
        {
            Fired = true;
            return Task.FromException<ReadModelEntry<T>>(new ProcessReadAdmissionException());
        }

        return inner.GetAsync<T>(storeName, key, cancellationToken);
    }

    /// <inheritdoc/>
    public Task SaveAsync<T>(string storeName, string key, T value, CancellationToken cancellationToken = default) where T : class
        => inner.SaveAsync(storeName, key, value, cancellationToken);

    /// <inheritdoc/>
    public Task<bool> TrySaveAsync<T>(string storeName, string key, T value, string etag, CancellationToken cancellationToken = default) where T : class
        => inner.TrySaveAsync(storeName, key, value, etag, cancellationToken);
}
