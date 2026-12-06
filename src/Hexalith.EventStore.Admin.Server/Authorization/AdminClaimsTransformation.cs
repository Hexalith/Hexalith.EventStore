using System.Security.Claims;

using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;

namespace Hexalith.EventStore.Admin.Server.Authorization;

/// <summary>Projects the highest supported Admin role from shared human bearer authority.</summary>
public class AdminClaimsTransformation(ILogger<AdminClaimsTransformation> logger) : IClaimsTransformation
{
    /// <inheritdoc />
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        ArgumentNullException.ThrowIfNull(logger);

        HumanClaimsNormalization.Normalize(principal);
        string? role = HumanAdminPolicyRequirement.GetRole(principal);
        foreach (ClaimsIdentity identity in principal.Identities.Where(static identity => identity.IsAuthenticated))
        {
            foreach (Claim claim in identity.FindAll(AdminClaimTypes.AdminRole).ToArray())
            {
                _ = identity.TryRemoveClaim(claim);
            }

            if (role is not null)
            {
                identity.AddClaim(new Claim(AdminClaimTypes.AdminRole, role));
            }
        }

        return Task.FromResult(principal);
    }
}
