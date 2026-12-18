using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Queries;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace Hexalith.EventStore.ServiceDefaults.Authentication;

/// <summary>Validated, single-tenant selection shared by the external and owner boundaries.</summary>
/// <param name="TenantId">Canonical public tenant.</param>
/// <param name="Domain">Optional canonical domain.</param>
/// <param name="Count">Requested page size.</param>
/// <param name="ContinuationToken">Opaque owner cursor.</param>
/// <param name="Authority">Authority captured by the local human JWT validator.</param>
public sealed record AdminActivityRequest(
    string TenantId, string? Domain, int Count, string? ContinuationToken, HumanClaimsAuthority Authority)
{
    /// <summary>The required operation grant.</summary>
    public const string Permission = "admin:streams:activity:read";

    /// <summary>Checks an individual resource against the admitted selection and signed restrictions.</summary>
    public bool Includes(string tenantId, string domain)
        => TenantId == tenantId && (Domain is null || Domain == domain)
            && (!Authority.HasDomainRestriction || Authority.Domains.Contains(domain));

    /// <summary>Rejects framed bodies even when the protocol does not send a content length.</summary>
    internal static bool CanHaveBody(HttpRequest request)
        => request.HttpContext.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true
            || (request.Headers.ContainsKey("Content-Length") && request.ContentLength != 0)
            || request.Headers.ContainsKey("Transfer-Encoding");

    /// <summary>Returns the support-safe rejection status or zero for an admitted request.</summary>
    public static int Admit(HttpContext context, out AdminActivityRequest? selection)
    {
        ArgumentNullException.ThrowIfNull(context);
        selection = null;
        HttpRequest request = context.Request;
        HumanClaimsAuthority authority = HumanClaimsNormalization.ForPrincipal(context.User);
        if (!authority.IsHumanBearer || !authority.IsValid || request.Headers.Authorization.Count != 1
            || !context.User.HasClaim("aud", "hexalith-eventstore")
            || request.Headers.ContainsKey(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName))
        {
            return StatusCodes.Status401Unauthorized;
        }

        IQueryCollection query = request.Query;
        string? domain = query["domain"].FirstOrDefault();
        string? cursor = query["continuationToken"].FirstOrDefault();
        int count = 50;
        if (request.Headers.ContainsKey("X-Hexalith-Tenant") || request.Headers.ContainsKey("X-Hexalith-Scope")
            || CanHaveBody(request)
            || query.Any(pair => pair.Value.Count != 1 || string.IsNullOrEmpty(pair.Value[0])
                || pair.Key is not ("tenantId" or "domain" or "count" or "continuationToken"))
            || !TenantCanonicalizer.TryCanonicalize(query["tenantId"].FirstOrDefault(), out string tenant)
            || (domain is not null && !TryNormalizeDomain(tenant, domain, out domain))
            || (query.ContainsKey("count") && (!query["count"][0]!.All(char.IsAsciiDigit)
                || !int.TryParse(query["count"], NumberStyles.None,
                CultureInfo.InvariantCulture, out count) || count is < 1 or > 100))
            || (cursor is not null && !IsCursorFormatValid(cursor)))
        {
            return StatusCodes.Status400BadRequest;
        }

        if (HumanAdminPolicyRequirement.GetRole(context.User) is null
            || !authority.Permissions.Contains(Permission) || !authority.Tenants.Contains(tenant)
            || (domain is not null && authority.HasDomainRestriction && !authority.Domains.Contains(domain)))
        {
            return StatusCodes.Status403Forbidden;
        }

        selection = new(tenant, domain, count, cursor, authority);
        return 0;
    }

    /// <summary>Checks the opaque unpadded base64url representation. Only the owner authenticates the cursor.</summary>
    internal static bool IsCursorFormatValid(string cursor)
        => cursor.Length is > 0 and <= QueryPolicyLimits.MaxCursorLength && cursor.Length % 4 != 1
            && cursor.All(static c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    private static bool TryNormalizeDomain(string tenant, string value, [NotNullWhen(true)] out string? domain)
    {
        try
        {
            domain = new AggregateIdentity(tenant, value, "validation").Domain;
            return value.All(char.IsAscii);
        }
        catch (ArgumentException)
        {
            domain = null;
            return false;
        }
    }
}
