using System.Collections.Frozen;

namespace Hexalith.EventStore.ServiceDefaults.Authentication;

/// <summary>Normalized claims from one authenticated source identity.</summary>
public sealed class HumanClaimsAuthority
{
    internal HumanClaimsAuthority(
        bool isValid,
        bool isHumanBearer,
        bool isGlobalAdministrator,
        IEnumerable<string> tenants,
        IEnumerable<string> domains,
        IEnumerable<string> permissions,
        IEnumerable<string> directTenants,
        string? subject,
        bool hasDomainRestriction = false,
        bool hasPermissionRestriction = false)
    {
        IsValid = isValid;
        IsHumanBearer = isHumanBearer;
        IsGlobalAdministrator = isValid && isHumanBearer && isGlobalAdministrator;
        Tenants = tenants.ToFrozenSet(StringComparer.Ordinal);
        Domains = domains.ToFrozenSet(StringComparer.Ordinal);
        Permissions = permissions.ToFrozenSet(StringComparer.Ordinal);
        DirectTenants = directTenants.ToFrozenSet(StringComparer.Ordinal);
        Subject = subject;
        HasDomainRestriction = hasDomainRestriction;
        HasPermissionRestriction = hasPermissionRestriction;
    }

    /// <summary>Whether all supplied authority restrictions passed normalization.</summary>
    public bool IsValid { get; }

    /// <summary>Whether the source is the successfully validated public human bearer scheme.</summary>
    public bool IsHumanBearer { get; }

    /// <summary>Whether the validated human bearer contained exactly one native boolean global grant.</summary>
    public bool IsGlobalAdministrator { get; }

    /// <summary>Gets canonical tenant grants.</summary>
    public IReadOnlySet<string> Tenants { get; }

    /// <summary>Whether the source supplied a domain restriction, including an explicit empty array.</summary>
    public bool HasDomainRestriction { get; }

    /// <summary>Whether the source supplied a permission restriction, including an explicit empty array.</summary>
    public bool HasPermissionRestriction { get; }

    /// <summary>Gets canonical domain restrictions.</summary>
    public IReadOnlySet<string> Domains { get; }

    /// <summary>Gets ordinal, case-sensitive permissions.</summary>
    public IReadOnlySet<string> Permissions { get; }

    /// <summary>Gets signed canonical tenant grants, without aliases, for the forwarded owner boundary.</summary>
    public IReadOnlySet<string> DirectTenants { get; }

    /// <summary>Gets the normalized subject identifier.</summary>
    public string? Subject { get; }
}
