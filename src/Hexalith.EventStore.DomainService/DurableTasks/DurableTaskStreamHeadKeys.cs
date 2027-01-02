using System.Text.Json;

using Hexalith.EventStore.Client.Projections;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Shared O(1) stream-head key derivation, validation and transaction-profile guards for Durable Task persistence.</summary>
internal static class DurableTaskStreamHeadKeys
{
    private const string HeadKeyPrefix = "durable-task-stream-head-v1-";

    /// <summary>Computes the canonical SHA-256 hash identifying an aggregate stream target.</summary>
    /// <param name="target">The validated aggregate target.</param>
    /// <returns>The lowercase SHA-256 hex digest of the target identity.</returns>
    internal static string TargetHash(DurableTaskAggregateTarget target)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new[] { target.TenantId, target.Domain, target.AggregateId });
        return DurableTaskAdmission.Hash(bytes);
    }

    /// <summary>Returns the canonical O(1) stream-head storage key for an aggregate target.</summary>
    /// <param name="target">The validated aggregate target.</param>
    /// <returns>The stream-head state key.</returns>
    internal static string HeadKey(DurableTaskAggregateTarget target)
        => HeadKeyPrefix + TargetHash(target);

    /// <summary>Reads and validates the persisted stream-head row for an aggregate target.</summary>
    /// <param name="store">The state store.</param>
    /// <param name="storeName">The state-store component name.</param>
    /// <param name="target">The validated aggregate target.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The validated stream-head entry and its storage ETag.</returns>
    internal static async Task<ReadModelEntry<DurableTaskStreamHeadState>> ReadStreamHeadStateAsync(
        IReadModelStore store,
        string storeName,
        DurableTaskAggregateTarget target,
        CancellationToken cancellationToken)
    {
        string headKey = HeadKey(target);
        ReadModelEntry<DurableTaskStreamHeadState> entry = await store
            .GetAsync<DurableTaskStreamHeadState>(storeName, headKey, cancellationToken)
            .ConfigureAwait(false);
        if (entry.Value is { } state
            && (string.IsNullOrEmpty(entry.ETag)
                || state.Version < 0
                || state.LastGlobalPosition < 0
                || !string.Equals(state.TenantId, target.TenantId, StringComparison.Ordinal)
                || !string.Equals(state.Domain, target.Domain, StringComparison.Ordinal)
                || !string.Equals(state.AggregateId, target.AggregateId, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("The persisted Durable Task stream head is inconsistent.");
        }

        return entry;
    }

    /// <summary>Creates the canonical empty stream-head sentinel state for version 0.</summary>
    /// <param name="target">The validated aggregate target.</param>
    /// <returns>A version-0 stream-head state for guarding initial writes.</returns>
    internal static DurableTaskStreamHeadState EmptyHead(DurableTaskAggregateTarget target)
        => new(target.TenantId, target.Domain, target.AggregateId, 0, 0, null);

    /// <summary>Verifies that the configured store implements <see cref="IReadModelBatchStore"/> with the <see cref="ReadModelBatchStoreProfile.TransactionQualified"/> profile.</summary>
    /// <param name="store">The configured state store.</param>
    /// <param name="storeName">The state-store component name.</param>
    /// <returns>The transaction-qualified batch store.</returns>
    /// <exception cref="InvalidOperationException">The store does not support atomic transactions or is not configured as <see cref="ReadModelBatchStoreProfile.TransactionQualified"/>.</exception>
    internal static IReadModelBatchStore RequireTransactionQualified(IReadModelStore store, string storeName)
    {
        if (store is not IReadModelBatchStore batchStore
            || batchStore.GetStoreProfile(storeName) != ReadModelBatchStoreProfile.TransactionQualified)
        {
            throw new InvalidOperationException(
                $"Durable Task atomic operations on store '{storeName}' require an IReadModelBatchStore configured with ReadModelBatchStoreProfile.TransactionQualified; non-atomic fallback is disallowed.");
        }

        return batchStore;
    }
}
