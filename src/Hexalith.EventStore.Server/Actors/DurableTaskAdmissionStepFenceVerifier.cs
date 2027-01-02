using Hexalith.EventStore.DomainService.DurableTasks;

namespace Hexalith.EventStore.Server.Actors;

/// <summary>Verifies Durable Task step fences and leases against the authoritative <see cref="DurableTaskAdmission"/> store.</summary>
/// <param name="admission">The authoritative Durable Task admission store.</param>
public sealed class DurableTaskAdmissionStepFenceVerifier(DurableTaskAdmission admission) : IDurableTaskStepFenceVerifier
{
    private readonly DurableTaskAdmission _admission = admission ?? throw new ArgumentNullException(nameof(admission));

    /// <inheritdoc/>
    public Task<DurableTaskStepFenceVerificationResult> VerifyAsync(
        string tenantId,
        string domain,
        string aggregateId,
        string taskId,
        int stepNumber,
        string stepKey,
        long fence,
        string requestSha256,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
        => VerifyAsync(
            tenantId,
            domain,
            aggregateId,
            taskId,
            stepNumber,
            stepKey,
            fence,
            requestSha256,
            leaseOwner: null,
            workerId: null,
            now,
            cancellationToken);

    /// <inheritdoc/>
    public async Task<DurableTaskStepFenceVerificationResult> VerifyAsync(
        string tenantId,
        string domain,
        string aggregateId,
        string taskId,
        int stepNumber,
        string stepKey,
        long fence,
        string requestSha256,
        string? leaseOwner,
        string? workerId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        ArgumentException.ThrowIfNullOrWhiteSpace(aggregateId);
        ArgumentException.ThrowIfNullOrWhiteSpace(taskId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stepNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(stepKey);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fence);
        ArgumentException.ThrowIfNullOrWhiteSpace(requestSha256);

        if (!DurableTaskEffectStep.TryParseKey(taskId, stepKey, out int parsedNumber))
        {
            return new DurableTaskStepFenceVerificationResult(
                Accepted: false,
                RefusalReason: "step_binding_not_found");
        }

        if (parsedNumber != stepNumber)
        {
            return new DurableTaskStepFenceVerificationResult(
                Accepted: false,
                RefusalReason: "step_number_mismatch");
        }

        DurableTaskAdmissionState? state = await _admission
            .ResolveCommittedStateForVerificationAsync(taskId, cancellationToken)
            .ConfigureAwait(false);
        if (state is not { Task: { } task, Execution: { PreparedStep: null } execution })
        {
            return new DurableTaskStepFenceVerificationResult(
                Accepted: false,
                RefusalReason: "step_binding_not_found");
        }

        if (!string.Equals(task.Scope.TenantId, tenantId, StringComparison.Ordinal))
        {
            return new DurableTaskStepFenceVerificationResult(
                Accepted: false,
                RefusalReason: "tenant_mismatch");
        }

        if (!string.Equals(task.RequestSha256, requestSha256, StringComparison.Ordinal))
        {
            return new DurableTaskStepFenceVerificationResult(
                Accepted: false,
                RefusalReason: "request_digest_mismatch");
        }

        if (execution.Progress.Checkpoint != stepNumber - 1 || !execution.Progress.EffectPending)
        {
            return new DurableTaskStepFenceVerificationResult(
                Accepted: false,
                RefusalReason: "step_not_pending");
        }

        bool workerBound = execution.WorkerId is not null || workerId is not null;
        if (!DurableTaskAdmission.WorkerMatches(execution.WorkerId, workerId))
        {
            return new DurableTaskStepFenceVerificationResult(
                Accepted: false,
                RefusalReason: "worker_identity_mismatch");
        }

        if ((workerBound || leaseOwner is not null)
            && !string.Equals(execution.Owner, leaseOwner, StringComparison.Ordinal))
        {
            return new DurableTaskStepFenceVerificationResult(
                Accepted: false,
                RefusalReason: "lease_owner_mismatch");
        }

        bool statusActive = workerBound
            ? execution.Progress.Status == DurableTaskStatus.Running
            : DurableTaskExecutionState.IsLeased(execution.Progress.Status);
        if (!statusActive
            || execution.Fence != fence
            || execution.ExpiresAt is not { } expiresAt
            || expiresAt <= now)
        {
            return new DurableTaskStepFenceVerificationResult(
                Accepted: false,
                RefusalReason: "lease_or_fence_inactive");
        }

        return new DurableTaskStepFenceVerificationResult(
            Accepted: true,
            AuthoritativeLeaseExpiresAt: expiresAt);
    }
}
