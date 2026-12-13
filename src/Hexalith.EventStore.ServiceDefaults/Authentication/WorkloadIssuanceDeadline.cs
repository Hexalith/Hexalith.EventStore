namespace Hexalith.EventStore.ServiceDefaults.Authentication;

/// <summary>
/// Enforces one overall issuance deadline across queue waits, authority discovery, signing-key retrieval,
/// and token acquisition while preserving caller cancellation semantics.
/// </summary>
internal readonly struct WorkloadIssuanceDeadline : IDisposable
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(100);
    private readonly CancellationTokenSource _timeout;
    private readonly CancellationTokenSource? _linked;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkloadIssuanceDeadline"/> struct.
    /// </summary>
    /// <param name="client">The authority HTTP client whose timeout defines the overall issuance budget.</param>
    /// <param name="clock">The workload security clock supplying the timer source.</param>
    /// <param name="callerCancellationToken">The caller cancellation token.</param>
    public WorkloadIssuanceDeadline(HttpClient client, WorkloadSecurityClock clock, CancellationToken callerCancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(clock);
        TimeSpan budget = client.Timeout == Timeout.InfiniteTimeSpan ? DefaultTimeout : client.Timeout;
        _timeout = clock.CreateTimeoutSource(budget);
        _linked = callerCancellationToken.CanBeCanceled
            ? CancellationTokenSource.CreateLinkedTokenSource(callerCancellationToken, _timeout.Token)
            : null;
    }

    /// <summary>Gets the combined cancellation token for the issuance attempt.</summary>
    public CancellationToken Token => (_linked ?? _timeout).Token;

    /// <inheritdoc />
    public void Dispose()
    {
        _linked?.Dispose();
        _timeout.Dispose();
    }
}
