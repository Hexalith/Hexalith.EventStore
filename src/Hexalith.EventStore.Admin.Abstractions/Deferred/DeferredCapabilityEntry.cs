namespace Hexalith.EventStore.Admin.Abstractions.Deferred;

/// <summary>
/// Represents a single entry in the closed Admin deferred-capability matrix.
/// </summary>
/// <param name="CapabilityId">The stable machine-readable capability identifier.</param>
/// <param name="DisplayName">The human-readable capability name.</param>
/// <param name="HttpMethod">The HTTP method for server-backed entries, or <see langword="null"/>.</param>
/// <param name="ServerRoute">The canonical Admin.Server route template, or <see langword="null"/>.</param>
/// <param name="ControllerAction">The owning <c>Controller.Action</c> symbol, or <see langword="null"/>.</param>
/// <param name="RequiredPolicy">The documented authorization policy name, or <see langword="null"/>.</param>
/// <param name="UiControl">The hidden or read-only UI control/surface label.</param>
/// <param name="CanonicalDestination">The canonical Admin UI route owning this capability.</param>
/// <param name="UiDisposition">The required Admin UI presentation disposition.</param>
/// <param name="ServerDisposition">The required Admin.Server execution disposition.</param>
/// <param name="ReasonCode">The machine-readable reason code emitted for deferred/conditional responses.</param>
/// <param name="TrackingArtifact">The approved requirement, artifact, or backlog identifier.</param>
/// <param name="TrackingStory">The owning story identifier or <c>Implemented</c>.</param>
/// <param name="Summary">Concise support-safe operator explanation.</param>
/// <param name="DependenciesAndRisks">Approved dependency and risk summary for planning-only backlog artifacts, or <see langword="null"/>.</param>
public sealed record DeferredCapabilityEntry(
    string CapabilityId,
    string DisplayName,
    string? HttpMethod,
    string? ServerRoute,
    string? ControllerAction,
    string? RequiredPolicy,
    string? UiControl,
    string CanonicalDestination,
    DeferredUiDisposition UiDisposition,
    DeferredServerDisposition ServerDisposition,
    string ReasonCode,
    string TrackingArtifact,
    string TrackingStory,
    string Summary,
    string? DependenciesAndRisks = null) {
    /// <summary>
    /// Gets a value indicating whether the capability is always deferred to HTTP 501 on Admin.Server.
    /// </summary>
    public bool IsAlwaysDeferred501 => ServerDisposition == DeferredServerDisposition.NotImplemented501;

    /// <summary>
    /// Gets a value indicating whether the capability is implemented.
    /// </summary>
    public bool IsImplemented => ServerDisposition == DeferredServerDisposition.Implemented
        && UiDisposition == DeferredUiDisposition.Implemented;

    /// <summary>
    /// Gets a value indicating whether the entry is a planning-only backlog artifact.
    /// </summary>
    public bool IsPlanningOnly => UiDisposition == DeferredUiDisposition.PlanningOnly;
}
