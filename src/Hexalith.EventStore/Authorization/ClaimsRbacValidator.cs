
using System.Security.Claims;

using Hexalith.EventStore.Contracts.Authorization;
using Hexalith.EventStore.Pipeline;
using Hexalith.EventStore.ServiceDefaults.Authentication;

namespace Hexalith.EventStore.Authorization;

/// <summary>
/// Claims-based RBAC validator. Extracts domain and permission authorization logic from
/// <c>AuthorizationBehavior.cs</c> (lines 46-84).
/// Used as the default when <c>EventStoreAuthorizationOptions.RbacValidatorActorName</c> is null.
/// </summary>
/// <remarks>
/// The <c>messageCategory</c> parameter determines which permission set is checked.
/// For "command" category: accepts <c>commands:*</c> (wildcard) or <c>command:submit</c>.
/// For "query" category: accepts <c>queries:*</c> (wildcard), <c>query:read</c>,
/// or the legacy <c>command:query</c> permission still used by the local Keycloak realm.
/// Both categories accept an exact <c>messageType</c> match.
/// </remarks>
public class ClaimsRbacValidator : IRbacValidator {
    private const string LegacyQueryPermission = "command:query";

    /// <inheritdoc/>
    public Task<RbacValidationResult> ValidateAsync(
        ClaimsPrincipal user,
        string tenantId,
        string domain,
        string messageType,
        string messageCategory,
        CancellationToken cancellationToken,
        string? aggregateId = null) {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(domain);

        HumanClaimsAuthority authority = HumanClaimsNormalization.ForPrincipal(user);
        if (!authority.IsValid) {
            return Task.FromResult(RbacValidationResult.Denied(
                "Authorization claims are invalid.", AuthorizationFailureReason.InsufficientPermission));
        }

        // Global administrators bypass domain and permission checks.
        if (authority.IsGlobalAdministrator) {
            return Task.FromResult(RbacValidationResult.Allowed);
        }

        // Domain authorization: only enforce if user has domain claims
        IReadOnlySet<string> domainClaims = authority.Domains;
        if (authority.HasDomainRestriction && !domainClaims.Contains(domain.ToLowerInvariant())) {
            return Task.FromResult(RbacValidationResult.Denied(
                $"Not authorized for domain '{domain}'.",
                AuthorizationFailureReason.InsufficientRole));
        }

        // Permission authorization: only enforce if user has permission claims
        IReadOnlySet<string> permissionClaims = authority.Permissions;

        if (authority.HasPermissionRestriction) {
            bool isQuery = string.Equals(messageCategory, "query", StringComparison.OrdinalIgnoreCase);
            bool hasWildcard;
            bool hasCategoryPermission;

            if (isQuery) {
                hasWildcard = permissionClaims.Contains(AuthorizationConstants.QueryWildcardPermission);
                hasCategoryPermission = permissionClaims.Contains(AuthorizationConstants.ReadPermission) || permissionClaims.Contains(LegacyQueryPermission);
            }
            else {
                hasWildcard = permissionClaims.Contains(AuthorizationConstants.WildcardPermission);
                hasCategoryPermission = permissionClaims.Contains(AuthorizationConstants.SubmitPermission);
            }

            bool hasSpecific = permissionClaims.Contains(messageType);
            string typeLabel = isQuery ? "query type" : "command type";

            if (!hasWildcard && !hasCategoryPermission && !hasSpecific) {
                return Task.FromResult(RbacValidationResult.Denied(
                    $"Not authorized for {typeLabel} '{messageType}'.",
                    AuthorizationFailureReason.InsufficientPermission));
            }
        }

        return Task.FromResult(RbacValidationResult.Allowed);
    }

}
