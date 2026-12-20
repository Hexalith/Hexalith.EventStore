namespace Hexalith.EventStore.Admin.UI.Routing;

/// <summary>
/// Classifies the ownership and routing role of an entry in <see cref="AdminRouteManifest"/>.
/// </summary>
public enum AdminRouteKind {
    /// <summary>The canonical root route for one of the ten dashboard tabs.</summary>
    CanonicalRoot,

    /// <summary>A canonical child or deep-link route owned by one of the ten dashboard tabs.</summary>
    CanonicalChild,

    /// <summary>A Story 7.4 legacy deferred alias owned by the Deferred &amp; Backlog catalog page.</summary>
    LegacyDeferredAlias,

    /// <summary>A non-looping compatibility redirect route targeting a canonical flat route.</summary>
    CompatibilityRedirect,

    /// <summary>An explicit fail-closed not-found recovery route outside the ten dashboard tabs.</summary>
    NotFoundFallback,
}
