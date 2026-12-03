namespace Hexalith.EventStore.Contracts.Commands;

/// <summary>Closed owner classifications, separate from ordinary admission and advisory status.</summary>
public enum GovernedCommandStatus
{
    /// <summary>A committed lifetime receipt was found.</summary>
    Committed,
    /// <summary>The request or current authority was refused without disclosure.</summary>
    Refused,
    /// <summary>The protected key was consumed by a different intent or the owner fence became stale.</summary>
    Conflict,
    /// <summary>No exact committed outcome was visible to a read-only lookup.</summary>
    NotFound,
    /// <summary>The owner cannot prove the disposition. Reconcile using read-only lookup.</summary>
    Unknown,
}
