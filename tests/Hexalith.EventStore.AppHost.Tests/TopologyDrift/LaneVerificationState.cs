namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Represents the verification state of a topology or runtime qualification lane.
/// </summary>
public enum LaneVerificationState
{
    /// <summary>
    /// The lane was executed against authoritative evidence and passed all invariants.
    /// </summary>
    Verified = 0,

    /// <summary>
    /// The lane executed and detected one or more unapproved topology or runtime mismatches.
    /// </summary>
    Failed = 1,

    /// <summary>
    /// The lane was not executed in this environment or awaits downstream qualification (for example Story 5.7).
    /// </summary>
    Unproven = 2,
}
