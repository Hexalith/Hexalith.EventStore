using Hexalith.EventStore.Contracts.Queries;

namespace Hexalith.EventStore.Authentication;

/// <summary>
/// Represents the outcome of authenticating the forwarded human bearer on an owner-authority workload query.
/// </summary>
/// <param name="Authority">The verified delegated caller authority when authentication succeeded.</param>
/// <param name="VerifierUnavailable">Whether verification infrastructure (such as OIDC discovery) was unavailable.</param>
internal sealed record ForwardedOwnerQueryAuthenticationResult(
    QueryCallerAuthority? Authority,
    bool VerifierUnavailable = false)
{
    /// <summary>Gets a denied authentication result for an invalid, missing, or unbound forwarded human credential.</summary>
    internal static ForwardedOwnerQueryAuthenticationResult Denied { get; } = new(Authority: null);

    /// <summary>Gets an unavailable authentication result when verification infrastructure cannot be reached.</summary>
    internal static ForwardedOwnerQueryAuthenticationResult Unavailable { get; } = new(Authority: null, VerifierUnavailable: true);

    /// <summary>Creates a successful authentication result with the verified delegated caller authority.</summary>
    /// <param name="authority">The verified delegated caller authority.</param>
    /// <returns>The successful authentication result.</returns>
    internal static ForwardedOwnerQueryAuthenticationResult Succeeded(QueryCallerAuthority authority)
    {
        ArgumentNullException.ThrowIfNull(authority);
        return new(authority);
    }
}
