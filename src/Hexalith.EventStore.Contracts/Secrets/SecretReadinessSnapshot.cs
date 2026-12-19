namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Support-safe, value-free readiness and rotation-acknowledgement status for a logical secret.
/// </summary>
/// <param name="LogicalName">The store-relative logical secret name.</param>
/// <param name="IsReady">Whether the secret is currently validated and unexpired.</param>
/// <param name="AcknowledgedGeneration">The latest non-secret generation acknowledged while ready, or <see langword="null"/> when unready.</param>
/// <param name="LastSuccessfulRefreshUtc">The UTC timestamp of the last successful refresh, if any.</param>
/// <param name="CacheExpiresAtUtc">The UTC expiration timestamp of the active bounded cache entry, if ready.</param>
/// <param name="FailureCategory">A bounded, value-free failure category when <paramref name="IsReady"/> is <see langword="false"/>.</param>
public sealed record SecretReadinessSnapshot(
    string LogicalName,
    bool IsReady,
    string? AcknowledgedGeneration,
    DateTimeOffset? LastSuccessfulRefreshUtc,
    DateTimeOffset? CacheExpiresAtUtc,
    string? FailureCategory);
