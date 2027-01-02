namespace Hexalith.EventStore.Server.Actors;

/// <summary>Authoritatively verifies that a Durable Task step lease and worker fence are currently active before aggregate writes.</summary>
public interface IDurableTaskStepFenceVerifier
{
    /// <summary>Verifies that the presented Durable Task step, request digest, and worker fence currently hold an active, unexpired lease.</summary>
    /// <param name="tenantId">The aggregate tenant identifier.</param>
    /// <param name="domain">The aggregate domain name.</param>
    /// <param name="aggregateId">The aggregate identifier.</param>
    /// <param name="taskId">The committed Durable Task identifier.</param>
    /// <param name="stepNumber">The one-based Durable Task step number.</param>
    /// <param name="stepKey">The canonical step key.</param>
    /// <param name="fence">The worker lease generation presented by the caller.</param>
    /// <param name="requestSha256">The canonical lowercase SHA-256 request digest.</param>
    /// <param name="now">The UTC instant at which exclusive lease expiry is evaluated.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The authoritative verification outcome and lease expiry when accepted.</returns>
    Task<DurableTaskStepFenceVerificationResult> VerifyAsync(
        string tenantId,
        string domain,
        string aggregateId,
        string taskId,
        int stepNumber,
        string stepKey,
        long fence,
        string requestSha256,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    /// <summary>Verifies that the presented Durable Task step, request digest, worker fence, and optional lease-owner/worker binding currently hold an active, unexpired lease.</summary>
    /// <param name="tenantId">The aggregate tenant identifier.</param>
    /// <param name="domain">The aggregate domain name.</param>
    /// <param name="aggregateId">The aggregate identifier.</param>
    /// <param name="taskId">The committed Durable Task identifier.</param>
    /// <param name="stepNumber">The one-based Durable Task step number.</param>
    /// <param name="stepKey">The canonical step key.</param>
    /// <param name="fence">The worker lease generation presented by the caller.</param>
    /// <param name="requestSha256">The canonical lowercase SHA-256 request digest.</param>
    /// <param name="leaseOwner">Optional EventStore-generated lease owner identifier.</param>
    /// <param name="workerId">Optional authenticated worker identifier bound to the lease.</param>
    /// <param name="now">The UTC instant at which exclusive lease expiry is evaluated.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The authoritative verification outcome and lease expiry when accepted.</returns>
    Task<DurableTaskStepFenceVerificationResult> VerifyAsync(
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
        => leaseOwner is null && workerId is null
            ? VerifyAsync(tenantId, domain, aggregateId, taskId, stepNumber, stepKey, fence, requestSha256, now, cancellationToken)
            : Task.FromResult(new DurableTaskStepFenceVerificationResult(
                Accepted: false,
                RefusalReason: "worker_binding_verification_unsupported"));
}
