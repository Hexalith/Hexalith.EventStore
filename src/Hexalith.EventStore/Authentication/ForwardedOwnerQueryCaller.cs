using System.Net.Http.Headers;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication;

namespace Hexalith.EventStore.Authentication;

/// <summary>Reauthenticates the original human for a workload-signed owner query without forwarding privileges.</summary>
internal static class ForwardedOwnerQueryCaller
{
    /// <summary>The bearer scheme explicitly invoked only by the owner-query controller.</summary>
    internal const string Scheme = "ForwardedOwnerQueryCaller";

    /// <summary>The audience reserved for this scheme, independent of general EventStore ingress.</summary>
    internal const string AudienceKey = "Authentication:BoundOwnerQuery:ForwardedHumanAudience";

    /// <summary>Gets the opt-in scope mode for the exact workload, domain and query.</summary>
    internal static string? Scope(IConfiguration? configuration, string workload, SubmitQueryRequest query)
        => configuration?[$"Authentication:BoundOwnerQuery:ForwardedHumanQueries:{workload}:{query.Domain}:{query.QueryType}"];

    /// <summary>Validates an independent bearer and binds its actor and tenant to the signed query.</summary>
    internal static async Task<QueryCallerAuthority?> AuthenticateAsync(HttpContext context, BoundOwnerQueryRequest request, string scope)
    {
        SubmitQueryRequest query = request.Query;
        string? tenant = scope switch
        {
            "tenant" => query.Tenant,
            "tenant-subject" when query.Tenant == TenantCanonicalizer.ReservedStorageTenant => query.AggregateId,
            _ => null,
        };
        if (!TenantCanonicalizer.TryCanonicalize(tenant, out string canonical) || tenant != canonical ||
            context.Request.Headers.Authorization is not { Count: 1 } values ||
            !AuthenticationHeaderValue.TryParse(values[0], out AuthenticationHeaderValue? header) ||
            !string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(header.Parameter))
            return null;

        AuthenticateResult result = await context.AuthenticateAsync(Scheme).ConfigureAwait(false);
        // Claims transformation appends an unauthenticated identity with legacy tenant aliases.
        // This scheme accepts only tenant grants issued in the validated bearer itself.
        if (!result.Succeeded || result.Principal is not { } principal ||
            RouteCatalogSurfacePolicy.Surface(principal) != "ui" ||
            !principal.FindAll("sub").Select(static claim => claim.Value).SequenceEqual([request.PrincipalId], StringComparer.Ordinal) ||
            principal.HasClaim(static claim => claim.Type is "act" or "act.sub" || claim.Type == EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType) ||
            !TenantCanonicalizer.TryCanonicalizeGrants(principal.Identities.Where(static identity => identity.IsAuthenticated)
                .SelectMany(static identity => identity.Claims).Where(static claim => claim.Type == EventStoreClaimsTransformation.TenantClaimType)
                .Select(static claim => claim.Value), out IReadOnlySet<string> tenants) ||
            !tenants.Contains(canonical))
            return null;

        return new QueryCallerAuthority("delegated-owner-query", [], [])
        {
            OriginatingContext = new(request.PrincipalId, null, false, null, null,
                principal.FindAll("aud").Select(static claim => claim.Value).ToArray()),
        };
    }
}
