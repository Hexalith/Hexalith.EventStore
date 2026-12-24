using System.Text.Json;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.Client.Gateway;

/// <summary>Outcome of matching a workload receipt to its scoped status. Only the owner can prove the business effect.</summary>
public enum WorkloadRetryOutcome
{
    /// <summary>Unclassified no-op, in-flight work, or incomplete or conflicting evidence.</summary>
    Indeterminate,
    /// <summary>The owner classified the original as a temporary no-effect decision.</summary>
    Eligible,
    /// <summary>Verified domain rejection. Do not retry.</summary>
    Refused,
    /// <summary>The command published events. Verify the exact effect against the owner stream.</summary>
    Committed,
}

/// <summary>Explicit workload retries never fall back to ordinary submission with a different identity.</summary>
public static class WorkloadRetryExtensions
{
    /// <summary>Request the single actor-owned successor within the caller's existing deadline.</summary>
    public static async Task<SubmitCommandResponse> RetryWorkloadCommandAsync(
        this IEventStoreGatewayClient gateway, SubmitCommandRequest original, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(gateway);
        ArgumentNullException.ThrowIfNull(original);
        cancellationToken.ThrowIfCancellationRequested();
        SubmitCommandResponse receipt = await gateway.SubmitWorkloadCommandAsync(WorkloadRetry.Request(original), cancellationToken)
            .WaitAsync(cancellationToken).ConfigureAwait(false);
        if (!MessageIdGrammar.IsValid(receipt.MessageId, 2) || receipt.MessageId == original.MessageId
            || receipt.CorrelationId != original.MessageId)
        {
            throw new EventStoreGatewayException(502, "Unverified workload successor.");
        }

        return receipt;
    }

    /// <summary>Classify a scoped receipt without granting execution authority or trusting a zero count alone.</summary>
    public static WorkloadRetryOutcome ClassifyWorkloadResult(
        this SubmitCommandResponse receipt, SubmitCommandRequest original, CommandStatusQueryResponse? status)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        ArgumentNullException.ThrowIfNull(original);
        if (status is null || receipt.ResultPayloadOmissionReason is not null
            || !MessageIdGrammar.IsValid(receipt.MessageId, 2) || status.MessageId != receipt.MessageId
            || receipt.CorrelationId != original.MessageId || status.CorrelationId != original.MessageId
            || status.TenantId != original.Tenant || status.Domain != original.Domain
            || status.AggregateId != original.AggregateId || status.Retryable is true)
            return WorkloadRetryOutcome.Indeterminate;

        if (status.IsRejected) return WorkloadRetryOutcome.Refused;
        if (status.Status != nameof(CommandStatus.Completed) || status.StatusCode != (int)CommandStatus.Completed
            || status.FailureReason is not null || status.RejectionEventType is not null)
            return WorkloadRetryOutcome.Indeterminate;

        if (status.EventCount > 0 && status.CommittedEventSequence >= status.EventCount)
            return WorkloadRetryOutcome.Committed;

        return status.EventCount == 0 && status.CommittedEventSequence is null && receipt.MessageId == original.MessageId
            && receipt.ResultPayload is { ValueKind: JsonValueKind.Object } payload
            && payload.TryGetProperty("workloadRetry", out JsonElement marker)
            && marker.ValueKind == JsonValueKind.String && marker.GetString() == "retained-v1"
            ? WorkloadRetryOutcome.Eligible
            : WorkloadRetryOutcome.Indeterminate;
    }
}
