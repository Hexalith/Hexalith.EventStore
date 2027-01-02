using Hexalith.EventStore.Server.Actors;

namespace Hexalith.EventStore.Server.Tests.Actors;

/// <summary>Custom 12-parameter <see cref="IDurableTaskStepFenceVerifier"/> used to verify AggregateActor dispatches custom verifiers through the 12-parameter overload even when LeaseOwner and WorkerId are omitted.</summary>
internal sealed class WorkerAwareCustomStepFenceVerifier : IDurableTaskStepFenceVerifier
{
    /// <summary>Gets the number of 12-parameter calls received.</summary>
    public int TwelveParamCallCount { get; private set; }

    /// <summary>Gets the number of 10-parameter calls received.</summary>
    public int TenParamCallCount { get; private set; }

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
    {
        TenParamCallCount++;
        return Task.FromResult(new DurableTaskStepFenceVerificationResult(
            Accepted: true,
            AuthoritativeLeaseExpiresAt: now.AddSeconds(30)));
    }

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
        string? leaseOwner,
        string? workerId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        TwelveParamCallCount++;
        return Task.FromResult(new DurableTaskStepFenceVerificationResult(
            Accepted: false,
            RefusalReason: "custom_worker_binding_required"));
    }
}
