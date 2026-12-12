using Hexalith.EventStore.Contracts.Queries;

namespace Hexalith.EventStore.ServiceDefaults.Authentication;

/// <summary>
/// Captures platform-owned outbound resource bindings that tie a legacy domain-service query invocation carrying
/// an administrator hint to its authenticated tenant, domain, and acting user.
/// </summary>
public static class QueryActorAuthorityBinding
{
    /// <summary>A platform-only outbound request option; wire headers and body fields cannot populate this option.</summary>
    public static readonly HttpRequestOptionsKey<IReadOnlyDictionary<string, string>> RequestBindings = new("Hexalith.QueryActorAuthorityBindings");

    /// <summary>
    /// Builds the signed resource-binding claims tying a legacy query invocation to its tenant, domain, and acting user.
    /// </summary>
    /// <param name="query">The query envelope to bind.</param>
    /// <returns>The exact resource-binding claims for the outbound workload assertion request.</returns>
    public static IReadOnlyDictionary<string, string> Bind(QueryEnvelope query)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentException.ThrowIfNullOrWhiteSpace(query.UserId);
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = query.TenantId,
            [EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] = query.Domain,
            [EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] = query.UserId,
        };
    }
}
