using Hexalith.EventStore.Server.Actors;

namespace Hexalith.EventStore.Server.Tests.Actors;

/// <summary>Legacy v8.0.0 <see cref="IDurableTaskStepFenceVerifier"/> implementing only the 10-parameter overload.</summary>
internal sealed class LegacyTenParamStepFenceVerifier : IDurableTaskStepFenceVerifier
{
    /// <summary>Gets the number of 10-parameter calls received.</summary>
    public int LegacyCallCount { get; private set; }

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
        LegacyCallCount++;
        return Task.FromResult(new DurableTaskStepFenceVerificationResult(
            Accepted: true,
            AuthoritativeLeaseExpiresAt: now.AddSeconds(30)));
    }
}
