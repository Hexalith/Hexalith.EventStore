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

    /// <summary>Gets whether the request carries a single non-whitespace bearer authorization header.</summary>
    internal static bool HasBearerToken(HttpRequest request)
        => request.Headers.Authorization is { Count: 1 } values
            && AuthenticationHeaderValue.TryParse(values[0], out AuthenticationHeaderValue? header)
            && string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(header.Parameter);

    /// <summary>Validates an independent bearer and binds its actor and tenant to the signed query.</summary>
    internal static async Task<ForwardedOwnerQueryAuthenticationResult> AuthenticateAsync(
        HttpContext context, BoundOwnerQueryRequest request, string scope)
    {
        SubmitQueryRequest query = request.Query;
        string? tenant = scope switch
        {
            "tenant" => query.Tenant,
            "tenant-subject" when query.Tenant == TenantCanonicalizer.ReservedStorageTenant => query.AggregateId,
            _ => null,
        };
        if (!TenantCanonicalizer.TryCanonicalize(tenant, out string canonical) || tenant != canonical ||
            !HasBearerToken(context.Request))
        {
            return ForwardedOwnerQueryAuthenticationResult.Denied;
        }

        AuthenticateResult result = await context.AuthenticateAsync(Scheme).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            return WorkloadAssertionEvaluator.ClassifyFailure(result.Failure) == WorkloadAuthenticationReasons.VerifierUnavailable
                ? ForwardedOwnerQueryAuthenticationResult.Unavailable
                : ForwardedOwnerQueryAuthenticationResult.Denied;
        }

        // This scheme accepts only explicit canonical tenant grants from the signed payload.
        if (result.Principal is not { } principal ||
            RouteCatalogSurfacePolicy.Surface(principal) != "ui" ||
            !principal.FindAll("sub").Select(static claim => claim.Value).SequenceEqual([request.PrincipalId], StringComparer.Ordinal) ||
            principal.HasClaim(static claim => claim.Type is "act" or "act.sub" || claim.Type == EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType) ||
            !HumanClaimsNormalization.ForPrincipal(principal).DirectTenants.Contains(canonical))
        {
            return ForwardedOwnerQueryAuthenticationResult.Denied;
        }

        return ForwardedOwnerQueryAuthenticationResult.Succeeded(new QueryCallerAuthority("delegated-owner-query", [], [])
        {
            OriginatingContext = new(request.PrincipalId, null, false, null, null,
                principal.FindAll("aud").Select(static claim => claim.Value).ToArray()),
        });
    }
}
