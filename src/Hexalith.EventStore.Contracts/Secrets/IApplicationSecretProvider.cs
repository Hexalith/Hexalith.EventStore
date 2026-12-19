namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Provider-neutral contract for retrieving and validating runtime logical secrets through the DAPR Secrets API.
/// </summary>
public interface IApplicationSecretProvider
{
    /// <summary>
    /// Retrieves a validated logical secret map using bounded in-memory caching and fail-closed refresh semantics.
    /// Callers must dispose the returned <see cref="SecretRetrievalResult"/> to zero sensitive copies.
    /// </summary>
    /// <param name="descriptor">The exact map key, shape, generation, and cache contract.</param>
    /// <param name="cancellationToken">Cancellation token propagated to the underlying DAPR call.</param>
    /// <returns>A caller-owned, validated <see cref="SecretRetrievalResult"/>.</returns>
    /// <exception cref="SecretRetrievalException">Thrown when retrieval, validation, or refresh fails.</exception>
    ValueTask<SecretRetrievalResult> GetSecretAsync(
        SecretMapDescriptor descriptor,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates readiness for a declared runtime secret without disclosing any secret values.
    /// </summary>
    /// <param name="descriptor">The secret contract to validate.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A value-free <see cref="SecretReadinessSnapshot"/>.</returns>
    ValueTask<SecretReadinessSnapshot> ValidateReadinessAsync(
        SecretMapDescriptor descriptor,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the last-known support-safe readiness and rotation-acknowledgement snapshots for tracked secrets.
    /// </summary>
    /// <returns>A read-only collection of snapshots.</returns>
    IReadOnlyCollection<SecretReadinessSnapshot> GetReadinessSnapshots();

    /// <summary>
    /// Immediately evicts and zeroes any cached buffers for the specified logical secret name.
    /// </summary>
    /// <param name="logicalName">The store-relative logical secret name.</param>
    void Invalidate(string logicalName);
}
