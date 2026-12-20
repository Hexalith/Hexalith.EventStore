namespace Hexalith.EventStore.Admin.UI.Routing;

/// <summary>
/// Represents the fail-closed validation result for stream route parameters.
/// </summary>
/// <param name="IsValid">Whether all parameters satisfy the AD-27 canonical boundary contract.</param>
/// <param name="CanonicalTenantId">The canonical lowercase tenant identifier when valid; otherwise empty.</param>
/// <param name="CanonicalDomain">The canonical lowercase domain identifier when valid; otherwise empty.</param>
/// <param name="AggregateId">The validated aggregate identifier when valid; otherwise empty.</param>
/// <param name="SafeMessage">A support-safe explanation when invalid, never echoing raw route values.</param>
public sealed record AdminRouteParameterValidationResult(
    bool IsValid,
    string CanonicalTenantId,
    string CanonicalDomain,
    string AggregateId,
    string? SafeMessage);
