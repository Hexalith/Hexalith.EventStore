namespace Hexalith.EventStore.Contracts.Effects;

/// <summary>Target effect outcome, including responses without a receipt.</summary>
public enum TrustedEffectDisposition
{
    /// <summary>The target accepted and emitted events.</summary>
    Success,

    /// <summary>The target emitted a domain rejection.</summary>
    Rejection,

    /// <summary>The target accepted without emitting events.</summary>
    NoOp,

    /// <summary>The target denied authorization without emitting events.</summary>
    Denied,

    /// <summary>The authenticated receipt address conflicts with the submitted effect.</summary>
    Conflict,

    /// <summary>Committed authorization evidence could not be read. The caller can retry.</summary>
    Unavailable,
}
