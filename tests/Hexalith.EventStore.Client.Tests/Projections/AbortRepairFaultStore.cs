using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Testing.Fakes;

namespace Hexalith.EventStore.Client.Tests.Projections;

/// <summary>Injects bounded interruptions after durable repair or journal state writes.</summary>
/// <param name="inner">The store retained across recreation.</param>
internal sealed class AbortRepairFaultStore(InMemoryReadModelStore inner) : IReadModelStore
{
    /// <summary>Gets or sets whether the external repair evidence write fails.</summary>
    public bool FailEvidence { get; set; }

    /// <summary>Gets or sets whether the external repair evidence write returns false without persisting.</summary>
    public bool RejectEvidenceWrite { get; set; }

    /// <summary>Gets or sets an optional hook invoked immediately before saving an external repair evidence key.</summary>
    public Action<string>? BeforeEvidenceTrySave { get; set; }

    /// <summary>Gets or sets the predicate selecting a committed state write to interrupt.</summary>
    public Func<object, bool>? InterruptAfterSave { get; set; }

    /// <summary>Gets the number of write attempts made against the store.</summary>
    public int SaveCount { get; private set; }

    /// <summary>Gets the number of write attempts targeting external abort-repair evidence keys.</summary>
    public int EvidenceSaveAttemptCount { get; private set; }

    /// <inheritdoc />
    public Task<ReadModelEntry<T>> GetAsync<T>(string storeName, string key, CancellationToken cancellationToken = default) where T : class
        => inner.GetAsync<T>(storeName, key, cancellationToken);

    /// <inheritdoc />
    public Task SaveAsync<T>(string storeName, string key, T value, CancellationToken cancellationToken = default) where T : class
    {
        SaveCount++;
        return inner.SaveAsync(storeName, key, value, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> TrySaveAsync<T>(string storeName, string key, T value, string etag, CancellationToken cancellationToken = default) where T : class
    {
        SaveCount++;
        if (key.Contains(":abort-repair:", StringComparison.Ordinal))
        {
            EvidenceSaveAttemptCount++;
            if (FailEvidence)
            {
                throw new IOException("Interrupted repair evidence write");
            }

            if (RejectEvidenceWrite)
            {
                return false;
            }

            BeforeEvidenceTrySave?.Invoke(key);
        }

        bool saved = await inner.TrySaveAsync(storeName, key, value, etag, cancellationToken);
        if (saved && InterruptAfterSave?.Invoke(value) == true)
        {
            throw new IOException("Interrupted after durable state write");
        }
        return saved;
    }
}
