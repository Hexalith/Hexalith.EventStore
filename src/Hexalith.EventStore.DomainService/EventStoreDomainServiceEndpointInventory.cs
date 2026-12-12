using Dapr;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Hexalith.EventStore.DomainService;

/// <summary>
/// Verifies the authorization metadata of every endpoint a domain-service host exposes.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>Only the exact health, alive, and ready probes may carry anonymous metadata.</description></item>
/// <item><description>Every canonical operational route must carry its exact catalog policy (<see cref="EventStoreDomainServiceRoutes"/>).
/// No canonical route may be public.</description></item>
/// <item><description>Every non-canonical sidecar-originated route — <c>dapr/subscribe</c>, pub/sub subscriptions, and
/// Dapr actor route — must carry <see cref="EventStoreDomainServicePolicies.SidecarChannel"/>, including one a host
/// mapped itself before the SDK. Canonical operation policies take precedence over subscription metadata.</description></item>
/// <item><description>Every other endpoint must name an explicit authorization policy. The fallback never classifies it.</description></item>
/// </list>
/// </remarks>
public static class EventStoreDomainServiceEndpointInventory
{
    private static readonly string[] SidecarExactRoutes = ["/dapr/subscribe", "/dapr/config", "/healthz"];

    /// <summary>
    /// Returns every support-safe inventory violation.
    /// </summary>
    /// <param name="endpoints">The endpoints exposed by the host.</param>
    /// <param name="fallbackPolicy">The host fallback policy, or <see langword="null"/> when none is configured.</param>
    /// <returns>The violations; empty when the inventory is compliant.</returns>
    public static IReadOnlyList<string> Validate(IEnumerable<Endpoint> endpoints, AuthorizationPolicy? fallbackPolicy)
        => Validate(endpoints, fallbackPolicy, hostRouteOptions: null);

    /// <summary>
    /// Returns every support-safe inventory violation, evaluating parameterized route templates with host constraint metadata.
    /// </summary>
    /// <param name="endpoints">The endpoints exposed by the host.</param>
    /// <param name="fallbackPolicy">The host fallback policy, or <see langword="null"/> when none is configured.</param>
    /// <param name="hostRouteOptions">Optional host route options used to verify built-in constraints were not replaced.</param>
    /// <returns>The violations; empty when the inventory is compliant.</returns>
    internal static IReadOnlyList<string> Validate(
        IEnumerable<Endpoint> endpoints,
        AuthorizationPolicy? fallbackPolicy,
        RouteOptions? hostRouteOptions)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        var violations = new List<string>();
        foreach (RouteEndpoint endpoint in endpoints.OfType<RouteEndpoint>())
        {
            string route = EventStoreDomainServiceRoutes.Normalize(EventStoreDomainServiceRouteMatcher.GetDisplayRoute(endpoint.RoutePattern));
            bool isProbe = Hexalith.EventStore.ServiceDefaults.Authentication.EventStoreHttpEndpointInventory.IsProbe(endpoint.RoutePattern.RawText);
            bool isAnonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
            IReadOnlyList<IAuthorizeData> authorizeData = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
            IReadOnlyList<EventStorePublicEndpointMetadata> publicMarkers = endpoint.Metadata.GetOrderedMetadata<EventStorePublicEndpointMetadata>();
            if (isProbe)
            {
                if (publicMarkers.Count > 0)
                {
                    violations.Add($"{route}: a probe cannot carry a public-endpoint marker.");
                }

                continue;
            }

            IReadOnlyList<EventStoreDomainServiceRoute> canonicalRoutes =
                EventStoreDomainServiceRouteMatcher.GetMatchedCanonicalRoutes(endpoint, hostRouteOptions);
            if (canonicalRoutes.Count > 0)
            {
                ValidateCanonicalEndpoint(route, canonicalRoutes, isAnonymous, authorizeData, publicMarkers, violations);
                continue;
            }

            if (IsSidecarOriginated(endpoint, route, hostRouteOptions))
            {
                if (isAnonymous || publicMarkers.Count > 0)
                {
                    violations.Add($"{route}: a sidecar-originated route cannot allow anonymous access or carry a public marker.");
                }

                if (!authorizeData.Any(static data => string.Equals(data.Policy, EventStoreDomainServicePolicies.SidecarChannel, StringComparison.Ordinal)))
                {
                    violations.Add($"{route}: a sidecar-originated route must require policy '{EventStoreDomainServicePolicies.SidecarChannel}' (call RequireEventStoreSidecarChannel()).");
                }

                continue;
            }

            if (isAnonymous)
            {
                violations.Add($"{route}: only exact health, alive, and ready probes may be anonymous.");
                continue;
            }

            if (publicMarkers.Count > 0)
            {
                violations.Add($"{route}: a public-endpoint marker requires anonymous metadata.");
                continue;
            }

            if (authorizeData.Count == 0 || authorizeData.Any(static data => string.IsNullOrWhiteSpace(data.Policy)))
            {
                violations.Add($"{route}: the endpoint must name an explicit authorization policy.");
            }
        }

        return violations;
    }

    /// <summary>
    /// Validates the selected runtime endpoint against both its route template and the effective selected request path.
    /// </summary>
    /// <param name="context">The HTTP context for the selected request.</param>
    /// <param name="endpoint">The selected endpoint.</param>
    /// <param name="effectiveCanonicalRoutes">The canonical routes applicable to the selected request and endpoint.</param>
    /// <param name="hostRouteOptions">Optional host route options used to verify built-in constraints were not replaced.</param>
    /// <returns>The violations; empty when the selected endpoint is compliant.</returns>
    internal static IReadOnlyList<string> ValidateSelectedEndpoint(
        HttpContext context,
        Endpoint endpoint,
        IReadOnlyList<EventStoreDomainServiceRoute> effectiveCanonicalRoutes,
        RouteOptions? hostRouteOptions)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(effectiveCanonicalRoutes);

        List<string> violations = endpoint is RouteEndpoint routeEndpoint
            ? [.. Validate([routeEndpoint], fallbackPolicy: null, hostRouteOptions)]
            : [];
        if (violations.Count > 0)
        {
            return violations;
        }

        bool isAnonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
        IReadOnlyList<IAuthorizeData> authorizeData = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
        IReadOnlyList<EventStorePublicEndpointMetadata> publicMarkers = endpoint.Metadata.GetOrderedMetadata<EventStorePublicEndpointMetadata>();
        string effectiveRoute = EventStoreDomainServiceRouteMatcher.GetEffectiveDisplayRoute(context, endpoint);

        if (effectiveCanonicalRoutes.Count > 0)
        {
            ValidateCanonicalEndpoint(effectiveRoute, effectiveCanonicalRoutes, isAnonymous, authorizeData, publicMarkers, violations);
            return violations;
        }

        if (EventStoreDomainServiceRouteMatcher.IsEffectiveSidecarPath(context, endpoint, SidecarExactRoutes))
        {
            if (isAnonymous || publicMarkers.Count > 0)
            {
                violations.Add($"{effectiveRoute}: a sidecar-originated route cannot allow anonymous access or carry a public marker.");
            }

            if (!authorizeData.Any(static data => string.Equals(data.Policy, EventStoreDomainServicePolicies.SidecarChannel, StringComparison.Ordinal)))
            {
                violations.Add($"{effectiveRoute}: a sidecar-originated route must require policy '{EventStoreDomainServicePolicies.SidecarChannel}' (call RequireEventStoreSidecarChannel()).");
            }

            return violations;
        }

        if (endpoint is not RouteEndpoint)
        {
            if (isAnonymous)
            {
                violations.Add($"{effectiveRoute}: only exact health, alive, and ready probes may be anonymous.");
            }
            else if (publicMarkers.Count > 0)
            {
                violations.Add($"{effectiveRoute}: a public-endpoint marker requires anonymous metadata.");
            }
            else if (authorizeData.Count == 0 || authorizeData.Any(static data => string.IsNullOrWhiteSpace(data.Policy)))
            {
                violations.Add($"{effectiveRoute}: the endpoint must name an explicit authorization policy.");
            }
        }

        return violations;
    }

    /// <summary>
    /// Gets whether a fallback policy denies anonymous callers. A fallback that admits anonymous callers protects
    /// nothing, so the inventory never counts it.
    /// </summary>
    /// <param name="policy">The fallback policy.</param>
    /// <returns><see langword="true"/> when the policy requires an authenticated user.</returns>
    public static bool DeniesAnonymous(AuthorizationPolicy? policy)
        => policy?.Requirements.Any(static requirement => requirement is DenyAnonymousAuthorizationRequirement) == true;

    /// <summary>Checks the resolved policy, since registration under a catalog name does not prove its requirements.</summary>
    internal static async Task<bool> HasCanonicalOperationPolicyAsync(
        EventStoreDomainServiceRoute route, IAuthorizationPolicyProvider policies)
    {
        AuthorizationPolicy? policy = await policies.GetPolicyAsync(route.Policy).ConfigureAwait(false);
        return policy is not null
            && DeniesAnonymous(policy)
            && policy.AuthenticationSchemes.Count == 1
            && policy.AuthenticationSchemes[0] == ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationDefaults.WorkloadScheme
            && policy.Requirements.OfType<ClaimsAuthorizationRequirement>().Any(static requirement =>
                requirement.ClaimType == ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType)
            && policy.Requirements.OfType<ClaimsAuthorizationRequirement>().Any(requirement =>
                requirement.ClaimType == ServiceDefaults.Authentication.EventStoreWorkloadAuthenticationDefaults.OperationClaimType
                && requirement.AllowedValues?.SequenceEqual([route.Operation], StringComparer.Ordinal) == true);
    }

    /// <summary>
    /// Gets whether an endpoint receives deliveries the Dapr sidecar itself originates: subscription discovery, pub/sub
    /// subscriptions, and actor runtime calls.
    /// </summary>
    /// <param name="endpoint">The endpoint.</param>
    /// <param name="normalizedRoute">The endpoint route normalized with <see cref="EventStoreDomainServiceRoutes.Normalize"/>.</param>
    /// <returns><see langword="true"/> for a sidecar-originated route.</returns>
    public static bool IsSidecarOriginated(RouteEndpoint endpoint, string normalizedRoute)
        => IsSidecarOriginated(endpoint, normalizedRoute, hostRouteOptions: null);

    private static bool IsSidecarOriginated(RouteEndpoint endpoint, string normalizedRoute, RouteOptions? hostRouteOptions)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(normalizedRoute);
        return SidecarExactRoutes.Contains(normalizedRoute, StringComparer.OrdinalIgnoreCase)
            || normalizedRoute.StartsWith("/actors/", StringComparison.OrdinalIgnoreCase)
            || endpoint.Metadata.GetMetadata<ITopicMetadata>() is not null
            || EventStoreDomainServiceRouteMatcher.MatchesSidecarExactRoute(endpoint, SidecarExactRoutes, hostRouteOptions);
    }

    private static void ValidateCanonicalEndpoint(
        string routeLabel,
        IReadOnlyList<EventStoreDomainServiceRoute> canonicalRoutes,
        bool isAnonymous,
        IReadOnlyList<IAuthorizeData> authorizeData,
        IReadOnlyList<EventStorePublicEndpointMetadata> publicMarkers,
        List<string> violations)
    {
        if (isAnonymous || publicMarkers.Count > 0)
        {
            violations.Add($"{routeLabel}: a canonical route cannot be public.");
        }

        HashSet<string> reportedPolicies = new(StringComparer.Ordinal);
        foreach (EventStoreDomainServiceRoute catalogRoute in canonicalRoutes)
        {
            if (!authorizeData.Any(data => string.Equals(data.Policy, catalogRoute.Policy, StringComparison.Ordinal))
                && reportedPolicies.Add(catalogRoute.Policy))
            {
                if (string.Equals(routeLabel, catalogRoute.Route, StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"{routeLabel}: the effective endpoint must require policy '{catalogRoute.Policy}'.");
                }
                else
                {
                    violations.Add($"{routeLabel} (matches canonical '{catalogRoute.Route}'): the effective endpoint must require policy '{catalogRoute.Policy}'.");
                }
            }
        }
    }

}
