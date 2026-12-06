using System.Security.Claims;

using Hexalith.EventStore.ServiceDefaults.Authentication;

namespace Hexalith.EventStore.Authorization;

/// <summary>Determines global-administrator status from the validated human bearer, never from role aliases.</summary>
public static class GlobalAdministratorHelper
{
    /// <summary>Checks for the server-recorded native boolean grant on one authenticated source identity.</summary>
    public static bool IsGlobalAdministrator(ClaimsPrincipal principal)
        => HumanClaimsNormalization.ForPrincipal(principal).IsGlobalAdministrator;
}
