using Hexalith.EventStore.ServiceDefaults.Authentication;

namespace Hexalith.EventStore.Admin.Server.Authorization;

/// <summary>
/// Canonical claim names used by the Admin API.
/// </summary>
public static class AdminClaimTypes {
    /// <summary>Projection of the validated Admin role, never accepted as JWT authority.</summary>
    public const string AdminRole = HumanClaimsNormalization.AdminRoleClaimType;

    /// <summary>Tenant claim type used for multi-tenant authorization.</summary>
    public const string Tenant = HumanClaimsNormalization.TenantClaimType;
}
