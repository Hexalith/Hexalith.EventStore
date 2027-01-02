namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Execution and atomicity policy options for <see cref="DurableTaskStepCommitStore"/>.</summary>
/// <param name="RequireTransactionQualified">When <see langword="true"/>, requires an <see cref="Client.Projections.IReadModelBatchStore"/> configured with <see cref="Client.Projections.ReadModelBatchStoreProfile.TransactionQualified"/> and rejects any non-atomic fallback.</param>
/// <param name="ClockSkewSafetyMargin">Optional non-negative clock-skew safety margin subtracted from the exclusive lease expiry before dispatching a fenced step write.</param>
/// <param name="RequireRunningStatus">When <see langword="true"/>, requires <see cref="DurableTaskStatus.Running"/> and rejects <see cref="DurableTaskStatus.WaitingForDependency"/> during step commit and rejection.</param>
public sealed record DurableTaskStepCommitOptions(
    bool RequireTransactionQualified = false,
    TimeSpan ClockSkewSafetyMargin = default,
    bool RequireRunningStatus = false)
{
    /// <summary>Validates that the configured commit options are well-formed.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="ClockSkewSafetyMargin"/> is negative.</exception>
    public void Validate()
    {
        if (ClockSkewSafetyMargin < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(ClockSkewSafetyMargin),
                ClockSkewSafetyMargin,
                "The Durable Task commit clock-skew safety margin cannot be negative.");
        }
    }
}
