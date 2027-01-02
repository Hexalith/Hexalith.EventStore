namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Permits an authenticated verifier caller (such as Platform's delegation issuer) to verify one candidate target for a registered pending Durable Task step through a trusted local host callback.</summary>
/// <param name="CallerWorkload">The exact authenticated verifier workload permitted to invoke this grant.</param>
/// <param name="AdmissionOperation">The exact versioned Durable Task admission operation.</param>
/// <param name="StepNumber">The one-based pending step number permitted for verification.</param>
/// <param name="TargetDomain">The exact target resource domain evaluated by <paramref name="VerifyTargetAsync"/>.</param>
/// <param name="VerifyTargetAsync">The trusted local host callback checking whether the single candidate target belongs to the committed private intent and phase.</param>
public sealed record DurableTaskTargetVerificationGrant(
    string CallerWorkload,
    string AdmissionOperation,
    int StepNumber,
    string TargetDomain,
    Func<DurableTaskTargetVerificationContext, CancellationToken, ValueTask<bool>> VerifyTargetAsync)
{
    /// <summary>Gets the optional non-negative clock-skew safety margin subtracted from the exclusive lease expiry during verification.</summary>
    public TimeSpan ClockSkewSafetyMargin { get; init; }
}
