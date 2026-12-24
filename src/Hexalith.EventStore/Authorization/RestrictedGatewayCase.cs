namespace Hexalith.EventStore.Authorization;

/// <summary>Expected decision for a fixed, host-selected request in an isolated start.</summary>
public enum RestrictedGatewayCase
{
    /// <summary>A new accepted mutation with a corresponding status location.</summary>
    Submit,
    /// <summary>A successful corresponding status lookup.</summary>
    Poll,
    /// <summary>A successful page at an approved address.</summary>
    Page,
    /// <summary>A denial before a protected fetch.</summary>
    Deny,
    /// <summary>An exact accepted replay without another actor dispatch.</summary>
    Replay,
}
