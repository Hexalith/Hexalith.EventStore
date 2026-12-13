namespace Hexalith.EventStore.Contracts.Routing;

/// <summary>Schema v2 execution metadata for one actual handler; outputs are not independently dispatchable routes.</summary>
/// <param name="HandlerType">Qualified CLR identity of the owner handler or command type.</param>
/// <param name="AliasPolicy">Exactly exact or clr-short-name-v1, matching the existing aggregate dispatcher.</param>
/// <param name="Aliases">Finite accepted lookup keys for this actual handler.</param>
/// <param name="TargetKind">Exactly domain-service or projection-actor.</param>
/// <param name="QueryKind">Projection or computed for queries; null otherwise.</param>
/// <param name="ProjectionOutputs">Complete outputs of a projection dispatch; empty for other routes.</param>
/// <param name="ActorType">Exact actor type for actor targets; null for HTTP handlers.</param>
/// <param name="RequiresDelegatedContext">Whether an internal query requires the existing delegated caller context.</param>
public sealed record RouteExecutionDeclaration(
    string HandlerType,
    string AliasPolicy,
    IReadOnlyList<string> Aliases,
    string TargetKind,
    string? QueryKind,
    IReadOnlyList<string> ProjectionOutputs,
    string? ActorType = null,
    bool RequiresDelegatedContext = false)
{
    /// <summary>Finite owner-enrolled legacy query selectors; assertions about this HTTP projection query, never executable actor targets.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? CompatibilityProjectionActorTypes { get; init; }

    /// <summary>Gets whether a command route declares support for closed, metadata-only authorization denials (<c>X-Hexalith-Authorization-Denial: v1</c>); absent (<see langword="null"/>) when the route does not opt in.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? SupportsSafeDenial { get; init; }
}
