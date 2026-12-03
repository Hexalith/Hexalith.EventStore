namespace Hexalith.EventStore.Server.Governed;

/// <summary>Owner policy decisions are phase specific and repeated at the effect or disclosure boundary.</summary>
public enum GovernedCommandPhase
{
    /// <summary>Authorization before the owner can inspect authoritative state.</summary>
    Submit,
    /// <summary>Authorization against the current owner fence before attempting the transaction.</summary>
    Commit,
    /// <summary>Authorization before looking up or returning a lifetime receipt.</summary>
    Receipt,
}
