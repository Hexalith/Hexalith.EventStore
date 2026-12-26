namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// Classifies every Admin operation, background continuation, and deferred surface
/// for Story 7.3 mutation audit coverage.
/// </summary>
public enum AdminAuditOperationKind {
    /// <summary>Implemented state-changing Admin operation requiring durable preflight and terminal audit.</summary>
    StateMutating = 0,

    /// <summary>Read-only Admin operation (including dry-run sandbox and bounded read-only stream export).</summary>
    ReadOnly = 1,

    /// <summary>Retained deferred HTTP 501 endpoint that must never admit a mutation audit or mutate state.</summary>
    Deferred501 = 2,

    /// <summary>Background continuation or bounded reconciliation updating an existing audited operation.</summary>
    BackgroundContinuation = 3,

    /// <summary>Non-operator system background collector (not an operator-triggered state mutation).</summary>
    BackgroundSystem = 4,

    /// <summary>Deferred capability with no server mutation route in this release.</summary>
    DeferredNoServerRoute = 5,
}
