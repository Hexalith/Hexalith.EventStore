using System.Security.Claims;

using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication;

namespace Hexalith.EventStore.Authentication;

/// <summary>Projects the shared human claim contract on the Gateway principal.</summary>
public class EventStoreClaimsTransformation(ILogger<EventStoreClaimsTransformation> logger) : IClaimsTransformation
{
    internal const string TenantClaimType = HumanClaimsNormalization.TenantClaimType;
    internal const string DomainClaimType = HumanClaimsNormalization.DomainClaimType;
    internal const string PermissionClaimType = JwtBearerAuthenticationContract.HumanPermissionClaimType;
    internal const string SubjectClaimType = "sub";

    /// <inheritdoc />
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        ArgumentNullException.ThrowIfNull(logger);
        HumanClaimsNormalization.Normalize(principal);
        return Task.FromResult(principal);
    }
}
