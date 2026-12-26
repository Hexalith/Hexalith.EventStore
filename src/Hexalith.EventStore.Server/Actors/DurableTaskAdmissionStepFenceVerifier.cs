using Hexalith.EventStore.DomainService.DurableTasks;

namespace Hexalith.EventStore.Server.Actors;

/// <summary>Verifies Durable Task step fences and leases against the authoritative <see cref="DurableTaskAdmission"/> store.</summary>
/// <param name="admission">The authoritative Durable Task admission store.</param>
public sealed class DurableTaskAdmissionStepFenceVerifier(DurableTaskAdmission admission) : IDurableTaskStepFenceVerifier
{
    private readonly DurableTaskAdmission _admission = admission ?? throw new ArgumentNullException(nameof(admission));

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

        DurableTaskStepBinding? binding = await _admission
            .ResolveStepAsync(taskId, stepKey, cancellationToken)
            .ConfigureAwait(false);
        if (binding is null)
        {
            return new DurableTaskStepFenceVerificationResult(
                Accepted: false,
                RefusalReason: "step_binding_not_found");
        }

        if (!string.Equals(binding.Task.Scope.TenantId, tenantId, StringComparison.Ordinal))
        {
            return new DurableTaskStepFenceVerificationResult(
                Accepted: false,
                RefusalReason: "tenant_mismatch");
        }

        if (!string.Equals(binding.Task.RequestSha256, requestSha256, StringComparison.Ordinal))
        {
            return new DurableTaskStepFenceVerificationResult(
                Accepted: false,
                RefusalReason: "request_digest_mismatch");
        }

        if (binding.Number != stepNumber)
        {
            return new DurableTaskStepFenceVerificationResult(
                Accepted: false,
                RefusalReason: "step_number_mismatch");
        }

        if (!binding.AcceptsExecution(fence, now))
        {
            return new DurableTaskStepFenceVerificationResult(
                Accepted: false,
                RefusalReason: "lease_or_fence_inactive");
        }

        return new DurableTaskStepFenceVerificationResult(
            Accepted: true,
            AuthoritativeLeaseExpiresAt: binding.LeaseExpiresAt);
    }
}
