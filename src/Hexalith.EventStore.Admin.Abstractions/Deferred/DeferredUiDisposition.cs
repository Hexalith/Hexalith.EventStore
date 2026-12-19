namespace Hexalith.EventStore.Admin.Abstractions.Deferred;

/// <summary>
/// Describes how an Admin UI surface presents a cataloged capability.
/// </summary>
public enum DeferredUiDisposition {
    /// <summary>
    /// Action controls, forms, dialogs, file pickers, and runnable palette entries are hidden.
    /// </summary>
    Hidden = 0,

    /// <summary>
    /// A read-only view or banner renders the canonical unavailable message and tracking context.
    /// </summary>
    ReadOnly = 1,

    /// <summary>
    /// The capability is implemented and available through its documented Admin UI surface.
    /// </summary>
    Implemented = 2,

    /// <summary>
    /// A planning-only backlog artifact displayed read-only on the Deferred &amp; Backlog catalog page.
    /// </summary>
    PlanningOnly = 3,
}
