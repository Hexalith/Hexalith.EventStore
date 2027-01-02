namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Specifies the exact expected aggregate stream version guarded atomically during Durable Task admission or step-receipt persistence.</summary>
/// <param name="Target">The aggregate stream whose head version must match <paramref name="ExpectedVersion"/>.</param>
/// <param name="ExpectedVersion">The non-negative aggregate stream version required at the atomic write boundary.</param>
public sealed record DurableTaskExpectedStreamVersion(DurableTaskAggregateTarget Target, long ExpectedVersion)
{
    /// <summary>Validates the target identity and non-negative expected stream version.</summary>
    /// <exception cref="ArgumentNullException"><see cref="Target"/> is null.</exception>
    /// <exception cref="ArgumentException"><see cref="Target"/> has invalid identity components.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="ExpectedVersion"/> is negative.</exception>
    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(Target);
        Target.Validate();
        ArgumentOutOfRangeException.ThrowIfNegative(ExpectedVersion);
    }
}
