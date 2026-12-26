namespace Hexalith.EventStore.Server.Actors;

/// <summary>Result of authoritatively verifying a Durable Task step lease and worker fence.</summary>
/// <param name="Accepted"><see langword="true"/> when the step, request digest, fence, and lease are currently active; otherwise <see langword="false"/>.</param>
/// <param name="AuthoritativeLeaseExpiresAt">The authoritative exclusive UTC lease expiry when <paramref name="Accepted"/> is <see langword="true"/>.</param>
/// <param name="RefusalReason">A non-sensitive reason describing why verification refused the step when <paramref name="Accepted"/> is <see langword="false"/>.</param>
public sealed record DurableTaskStepFenceVerificationResult(
    bool Accepted,
    DateTimeOffset? AuthoritativeLeaseExpiresAt = null,
    string? RefusalReason = null);
