namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Typed data and bounded diagnostics. Only Succeeded confirms a business mutation.</summary>
/// <param name="Outcome">Closed outcome category.</param>
/// <param name="Status">HTTP status if received.</param>
/// <param name="Value">Typed data when available, including opaque paging information.</param>
public sealed record AdminResult<T>(AdminOutcome Outcome, int? Status = null, T? Value = default)
{
    /// <summary>Gets the correlation identity.</summary>
    public string? CorrelationId { get; internal init; }

    /// <summary>Gets the durable audit identity.</summary>
    public string? AuditId { get; internal init; }

    /// <summary>Gets the operation identity for explicit audit refresh.</summary>
    public string? OperationId { get; internal init; }

    /// <summary>Gets the server's bounded retry delay, if supplied.</summary>
    public TimeSpan? RetryAfter { get; internal init; }

    /// <summary>Gets whether a read may be retried. Never resubmit mutations automatically.</summary>
    public bool Retryable { get; internal init; }

    /// <summary>Gets approved scalar problem fields.</summary>
    public IReadOnlyDictionary<string, string> Fields { get; internal init; } = new Dictionary<string, string>();

    /// <summary>Gets the safe reason code.</summary>
    public string? ReasonCode => Fields.GetValueOrDefault("reasonCode");

    /// <inheritdoc/>
    public override string ToString() => $"Admin {Outcome} (HTTP {Status})";
}
