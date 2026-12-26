namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Authoritative business-evidence disposition observed during crash recovery or background reconciliation.
/// </summary>
public enum AdminAuditEvidenceDisposition {
    /// <summary>Authoritative evidence could not be conclusively read or does not yet prove a transition.</summary>
    Unknown = 0,

    /// <summary>Authoritative evidence confirms no business side effect has been recorded yet for this operation identity.</summary>
    NoEffectObserved = 1,

    /// <summary>Authoritative evidence proves the operation was accepted and remains in progress.</summary>
    Pending = 2,

    /// <summary>Authoritative evidence proves the business mutation succeeded.</summary>
    Succeeded = 3,

    /// <summary>Authoritative evidence proves the business mutation failed terminally.</summary>
    Failed = 4,

    /// <summary>Authoritative evidence proves the business mutation was cancelled terminally.</summary>
    Cancelled = 5,
}
