using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.Admin.UI.Routing;

/// <summary>
/// Enforces fail-closed AD-27 canonical route-parameter and tenant-scope validation without
/// echoing rejected values or disclosing resource existence.
/// </summary>
public static partial class AdminRouteParameterGuard {
    private const string InvalidStreamRouteMessage =
        "The requested stream route contains invalid or unsupported scope parameters. No lookup was performed.";

    private const string ReservedTenantMessage =
        "The requested tenant scope is reserved and cannot be accessed through this route. No lookup was performed.";

    private const string DeniedTenantScopeMessage =
        "Access cannot be confirmed for this scope.";

    /// <summary>
    /// Validates the <c>/streams/{tenant}/{domain}/{aggregate}</c> route parameters against AD-27
    /// and <see cref="AggregateIdentity"/> rules without trimming or repairing malformed input.
    /// </summary>
    /// <param name="tenantId">The raw tenant route segment.</param>
    /// <param name="domain">The raw domain route segment.</param>
    /// <param name="aggregateId">The raw aggregate route segment.</param>
    /// <returns>A fail-closed validation result containing only support-safe diagnostics.</returns>
    public static AdminRouteParameterValidationResult ValidateStreamRoute(
        string? tenantId,
        string? domain,
        string? aggregateId) {
        if (string.Equals(tenantId, TenantCanonicalizer.ReservedStorageTenant, StringComparison.OrdinalIgnoreCase)) {
            return Invalid(ReservedTenantMessage);
        }

        if (!TenantCanonicalizer.TryCanonicalize(tenantId, out string canonicalTenant)) {
            return Invalid(InvalidStreamRouteMessage);
        }

        if (!TryValidateDomain(domain, out string canonicalDomain)) {
            return Invalid(InvalidStreamRouteMessage);
        }

        if (!TryValidateAggregateId(aggregateId, out string validatedAggregateId)) {
            return Invalid(InvalidStreamRouteMessage);
        }

        return new AdminRouteParameterValidationResult(
            IsValid: true,
            CanonicalTenantId: canonicalTenant,
            CanonicalDomain: canonicalDomain,
            AggregateId: validatedAggregateId,
            SafeMessage: null);
    }

    /// <summary>
    /// Validates whether the authenticated principal is permitted to inspect the specified canonical tenant.
    /// Global administrators and principals without explicit tenant restriction pass; tenant-scoped principals
    /// must carry a matching canonical tenant grant, otherwise access fails closed without existence disclosure.
    /// </summary>
    /// <param name="principal">The current authenticated principal, if any.</param>
    /// <param name="canonicalTenantId">A tenant identifier already canonicalized via <see cref="TenantCanonicalizer"/>.</param>
    /// <param name="safeMessage">Receives support-safe denial text when authorization fails.</param>
    /// <returns><see langword="true"/> when the tenant scope is permitted; otherwise <see langword="false"/>.</returns>
    public static bool IsTenantAuthorized(
        ClaimsPrincipal? principal,
        string canonicalTenantId,
        out string? safeMessage) {
        if (principal?.Identity?.IsAuthenticated != true
            || !TenantCanonicalizer.TryCanonicalize(canonicalTenantId, out string normalizedTenant)) {
            safeMessage = DeniedTenantScopeMessage;
            return false;
        }

        if (IsGlobalAdministrator(principal)) {
            safeMessage = null;
            return true;
        }

        (HashSet<string> grantedTenants, bool hasAnyTenantClaim) = ExtractGrantedTenants(principal);
        if (hasAnyTenantClaim) {
            if (grantedTenants.Contains(normalizedTenant)) {
                safeMessage = null;
                return true;
            }

            safeMessage = DeniedTenantScopeMessage;
            return false;
        }

        // Principals authenticated with a recognized explicit AdminRole claim and no tenant-grant
        // claims defer tenant filtering to Admin.Server authorization.
        if (HasRecognizedAdminRoleClaim(principal)) {
            safeMessage = null;
            return true;
        }

        safeMessage = DeniedTenantScopeMessage;
        return false;
    }

    /// <summary>
    /// Validates a domain route segment against the lowercase <see cref="AggregateIdentity"/> grammar.
    /// </summary>
    /// <param name="domain">The raw domain segment.</param>
    /// <param name="canonicalDomain">The canonical lowercase domain when valid.</param>
    /// <returns><see langword="true"/> when valid; otherwise <see langword="false"/>.</returns>
    public static bool TryValidateDomain(string? domain, out string canonicalDomain) {
        canonicalDomain = string.Empty;
        if (domain is null or { Length: < 1 or > 64 } || !Ascii.IsValid(domain)) {
            return false;
        }

        string candidate = domain.ToLowerInvariant();
        if (!TenantDomainRegex().IsMatch(candidate)) {
            return false;
        }

        canonicalDomain = candidate;
        return true;
    }

    /// <summary>
    /// Validates an aggregate route segment against the case-sensitive <see cref="AggregateIdentity"/> grammar
    /// while rejecting path-traversal sequences.
    /// </summary>
    /// <param name="aggregateId">The raw aggregate segment.</param>
    /// <param name="validatedAggregateId">The validated aggregate identifier when valid.</param>
    /// <returns><see langword="true"/> when valid; otherwise <see langword="false"/>.</returns>
    public static bool TryValidateAggregateId(string? aggregateId, out string validatedAggregateId) {
        validatedAggregateId = string.Empty;
        if (aggregateId is null or { Length: < 1 or > 256 }
            || !Ascii.IsValid(aggregateId)
            || aggregateId.Contains("..", StringComparison.Ordinal)) {
            return false;
        }

        if (!AggregateIdRegex().IsMatch(aggregateId)) {
            return false;
        }

        validatedAggregateId = aggregateId;
        return true;
    }

    private static AdminRouteParameterValidationResult Invalid(string safeMessage)
        => new(false, string.Empty, string.Empty, string.Empty, safeMessage);

    private static bool IsGlobalAdministrator(ClaimsPrincipal principal) {
        foreach (Claim claim in principal.Claims) {
            if (claim.Type is "global_admin" or "is_global_admin"
                && bool.TryParse(claim.Value, out bool flag)
                && flag) {
                return true;
            }

            if (claim.Type is ClaimTypes.Role or "role"
                && IsGlobalAdministratorValue(claim.Value)) {
                return true;
            }

            if (claim.Type == "roles" && ContainsGlobalAdministratorValue(claim.Value)) {
                return true;
            }
        }

        return false;
    }

    private static bool HasRecognizedAdminRoleClaim(ClaimsPrincipal principal) {
        foreach (Claim claim in principal.FindAll(Services.AdminClaimTypes.Role)) {
            if (claim.Value is nameof(AdminRole.ReadOnly) or nameof(AdminRole.Operator) or nameof(AdminRole.Admin)) {
                return true;
            }
        }

        return false;
    }

    private static bool IsGlobalAdministratorValue(string value)
        => string.Equals(value, "GlobalAdministrator", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "global-administrator", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "global-admin", StringComparison.OrdinalIgnoreCase);

    private static bool ContainsGlobalAdministratorValue(string value) {
        if (string.IsNullOrWhiteSpace(value)) {
            return false;
        }

        if (value.StartsWith('[')) {
            try {
                string[]? roles = JsonSerializer.Deserialize<string[]>(value);
                if (roles is not null) {
                    return roles.Any(IsGlobalAdministratorValue);
                }
            }
            catch (JsonException) {
                // Fall through to delimiter-based parsing below.
            }
        }

        return value.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries)
            .Any(IsGlobalAdministratorValue);
    }

    private static (HashSet<string> Grants, bool HasAnyTenantClaim) ExtractGrantedTenants(ClaimsPrincipal principal) {
        HashSet<string> grants = new(StringComparer.Ordinal);
        bool hasAnyTenantClaim = false;
        foreach (Claim claim in principal.Claims) {
            if (claim.Type == "eventstore:tenant") {
                hasAnyTenantClaim = true;
                if (TenantCanonicalizer.TryCanonicalize(claim.Value, out string canonical)) {
                    _ = grants.Add(canonical);
                }
            }
            else if (claim.Type == "tenants") {
                hasAnyTenantClaim = true;
                if (string.IsNullOrWhiteSpace(claim.Value)) {
                    continue;
                }

                if (claim.Value.StartsWith('[')) {
                    try {
                        string[]? parsed = JsonSerializer.Deserialize<string[]>(claim.Value);
                        if (parsed is not null) {
                            foreach (string value in parsed) {
                                if (TenantCanonicalizer.TryCanonicalize(value, out string canonical)) {
                                    _ = grants.Add(canonical);
                                }
                            }
                        }
                    }
                    catch (JsonException) {
                        // Malformed tenant claim is ignored so authorization fails closed.
                    }
                }
                else if (TenantCanonicalizer.TryCanonicalize(claim.Value, out string canonical)) {
                    _ = grants.Add(canonical);
                }
            }
        }

        return (grants, hasAnyTenantClaim);
    }

    [GeneratedRegex(@"^[a-z0-9]([a-z0-9-]*[a-z0-9])?$", RegexOptions.CultureInvariant)]
    private static partial Regex TenantDomainRegex();

    [GeneratedRegex(@"^[a-zA-Z0-9]([a-zA-Z0-9._-]*[a-zA-Z0-9])?$", RegexOptions.CultureInvariant)]
    private static partial Regex AggregateIdRegex();
}
