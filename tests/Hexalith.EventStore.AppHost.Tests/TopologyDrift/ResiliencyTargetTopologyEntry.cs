namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Represents a single normalized Dapr resiliency target binding and its resolved retry, timeout,
/// and circuit-breaker policy parameters.
/// </summary>
/// <param name="TargetKind">The resiliency target category (<c>app</c>, <c>component</c>, or <c>sidecar</c>).</param>
/// <param name="TargetName">The target application or component name.</param>
/// <param name="Direction">The target direction (<c>default</c>, <c>outbound</c>, <c>inbound</c>, or <c>loaded</c>).</param>
/// <param name="RetryPolicy">The referenced retry policy name, if any.</param>
/// <param name="TimeoutPolicy">The referenced timeout policy name, if any.</param>
/// <param name="CircuitBreakerPolicy">The referenced circuit breaker policy name, if any.</param>
/// <param name="RetryPolicyMode">The resolved retry policy mode (for example <c>constant</c> or <c>exponential</c>), if resolved.</param>
/// <param name="RetryMaxRetries">The resolved retry policy <c>maxRetries</c> value (for example <c>-1</c> for unbounded inbound retry), if resolved.</param>
/// <param name="RetryMaxInterval">The resolved retry policy <c>maxInterval</c> or <c>duration</c> value, if resolved.</param>
/// <param name="TimeoutDuration">The resolved timeout policy duration value, if resolved.</param>
/// <param name="CircuitBreakerMaxRequests">The resolved circuit breaker <c>maxRequests</c> value, if resolved.</param>
/// <param name="CircuitBreakerInterval">The resolved circuit breaker <c>interval</c> value, if resolved.</param>
/// <param name="CircuitBreakerTimeout">The resolved circuit breaker <c>timeout</c> value, if resolved.</param>
/// <param name="CircuitBreakerTrip">The resolved circuit breaker <c>trip</c> expression, if resolved.</param>
public sealed record ResiliencyTargetTopologyEntry(
    string TargetKind,
    string TargetName,
    string Direction,
    string? RetryPolicy,
    string? TimeoutPolicy,
    string? CircuitBreakerPolicy,
    int? RetryMaxRetries,
    string? RetryMaxInterval,
    string? TimeoutDuration,
    string? RetryPolicyMode = null,
    int? CircuitBreakerMaxRequests = null,
    string? CircuitBreakerInterval = null,
    string? CircuitBreakerTimeout = null,
    string? CircuitBreakerTrip = null)
{
    /// <summary>
    /// Gets the canonical composite identity key for exact resiliency target matching and diagnostics.
    /// </summary>
    public string TargetKey => $"{TargetKind}:{TargetName}:{Direction}";
}
