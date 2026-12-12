using Dapr.Actors.Runtime;

using Hexalith.EventStore.Testing.Fakes;

namespace Hexalith.EventStore.Operations.Tests;

/// <summary>
/// Wraps <see cref="InMemoryStateManager"/> to record every state-read key and value type for bounded-scan assertions.
/// </summary>
internal sealed class CountingActorStateManager : IActorStateManager
{
    private readonly InMemoryStateManager _inner = new();
    private readonly List<(string StateName, Type ValueType)> _reads = [];

    /// <summary>Gets the underlying committed state dictionary.</summary>
    public IReadOnlyDictionary<string, object> CommittedState => _inner.CommittedState;

    /// <summary>Gets the recorded state reads since construction or the last <see cref="ResetReadCounts"/> call.</summary>
    public IReadOnlyList<(string StateName, Type ValueType)> Reads => _reads;

    /// <summary>Clears recorded state reads without altering persisted state.</summary>
    public void ResetReadCounts() => _reads.Clear();

    /// <summary>Counts recorded reads of a specific CLR type.</summary>
    /// <typeparam name="T">The state value type to count.</typeparam>
    /// <returns>The number of recorded reads requesting <typeparamref name="T"/>.</returns>
    public int CountReadsOf<T>() => _reads.Count(static entry => entry.ValueType == typeof(T));

    /// <inheritdoc/>
    public Task AddStateAsync<T>(string stateName, T value, CancellationToken cancellationToken = default)
        => _inner.AddStateAsync(stateName, value, cancellationToken);

    /// <inheritdoc/>
    public Task AddStateAsync<T>(string stateName, T value, TimeSpan ttl, CancellationToken cancellationToken = default)
        => _inner.AddStateAsync(stateName, value, ttl, cancellationToken);

    /// <inheritdoc/>
    public Task<T> AddOrUpdateStateAsync<T>(string stateName, T addValue, Func<string, T, T> updateValueFactory, CancellationToken cancellationToken = default)
        => _inner.AddOrUpdateStateAsync(stateName, addValue, updateValueFactory, cancellationToken);

    /// <inheritdoc/>
    public Task<T> AddOrUpdateStateAsync<T>(string stateName, T addValue, Func<string, T, T> updateValueFactory, TimeSpan ttl, CancellationToken cancellationToken = default)
        => _inner.AddOrUpdateStateAsync(stateName, addValue, updateValueFactory, ttl, cancellationToken);

    /// <inheritdoc/>
    public Task ClearCacheAsync(CancellationToken cancellationToken = default)
        => _inner.ClearCacheAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<bool> ContainsStateAsync(string stateName, CancellationToken cancellationToken = default)
        => _inner.ContainsStateAsync(stateName, cancellationToken);

    /// <inheritdoc/>
    public Task<T> GetOrAddStateAsync<T>(string stateName, T value, CancellationToken cancellationToken = default)
    {
        _reads.Add((stateName, typeof(T)));
        return _inner.GetOrAddStateAsync(stateName, value, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<T> GetOrAddStateAsync<T>(string stateName, T value, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        _reads.Add((stateName, typeof(T)));
        return _inner.GetOrAddStateAsync(stateName, value, ttl, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<T> GetStateAsync<T>(string stateName, CancellationToken cancellationToken = default)
    {
        _reads.Add((stateName, typeof(T)));
        return _inner.GetStateAsync<T>(stateName, cancellationToken);
    }

    /// <inheritdoc/>
    public Task RemoveStateAsync(string stateName, CancellationToken cancellationToken = default)
        => _inner.RemoveStateAsync(stateName, cancellationToken);

    /// <inheritdoc/>
    public Task SaveStateAsync(CancellationToken cancellationToken = default)
        => _inner.SaveStateAsync(cancellationToken);

    /// <inheritdoc/>
    public Task SetStateAsync<T>(string stateName, T value, CancellationToken cancellationToken = default)
        => _inner.SetStateAsync(stateName, value, cancellationToken);

    /// <inheritdoc/>
    public Task SetStateAsync<T>(string stateName, T value, TimeSpan ttl, CancellationToken cancellationToken = default)
        => _inner.SetStateAsync(stateName, value, ttl, cancellationToken);

    /// <inheritdoc/>
    public Task<bool> TryAddStateAsync<T>(string stateName, T value, CancellationToken cancellationToken = default)
        => _inner.TryAddStateAsync(stateName, value, cancellationToken);

    /// <inheritdoc/>
    public Task<bool> TryAddStateAsync<T>(string stateName, T value, TimeSpan ttl, CancellationToken cancellationToken = default)
        => _inner.TryAddStateAsync(stateName, value, ttl, cancellationToken);

    /// <inheritdoc/>
    public Task<ConditionalValue<T>> TryGetStateAsync<T>(string stateName, CancellationToken cancellationToken = default)
    {
        _reads.Add((stateName, typeof(T)));
        return _inner.TryGetStateAsync<T>(stateName, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<bool> TryRemoveStateAsync(string stateName, CancellationToken cancellationToken = default)
        => _inner.TryRemoveStateAsync(stateName, cancellationToken);

    /// <inheritdoc/>
    public Task UnloadStateAsync(string stateName, UnloadStateOptions? options = null, CancellationToken cancellationToken = default)
        => _inner.UnloadStateAsync(stateName, options, cancellationToken);
}
