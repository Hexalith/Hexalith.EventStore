using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.EventStore.ServiceDefaults.Authentication;

/// <summary>
/// Captures platform-owned outbound resource bindings that tie a domain-service command invocation to its
/// authenticated tenant, domain, and acting user.
/// </summary>
public static class CommandActorAuthorityBinding
{
    private const string GlobalAdminExtensionKey = "actor:globalAdmin";

    /// <summary>A platform-only outbound request option; wire headers and body fields cannot populate this option.</summary>
    public static readonly HttpRequestOptionsKey<IReadOnlyDictionary<string, string>> RequestBindings = new("Hexalith.CommandActorAuthorityBindings");

    /// <summary>
    /// Determines whether <paramref name="command"/> carries a wire global-administrator assertion requiring
    /// authenticated actor binding at the domain-service boundary.
    /// </summary>
    /// <param name="command">The command envelope to inspect.</param>
    /// <returns>
    /// <see langword="true"/> when any case-insensitive <c>actor:globalAdmin</c> extension equals <c>true</c>;
    /// otherwise <see langword="false"/>.
    /// </returns>
    public static bool HasGlobalAdminAssertion(CommandEnvelope command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return command.Extensions is not null
            && command.Extensions.Any(static extension =>
                string.Equals(extension.Key, GlobalAdminExtensionKey, StringComparison.OrdinalIgnoreCase)
                && string.Equals(extension.Value, "true", StringComparison.Ordinal));
    }

    /// <summary>
    /// Builds the signed resource-binding claims tying a command invocation to its tenant, domain, and acting user.
    /// </summary>
    /// <param name="command">The command envelope to bind.</param>
    /// <returns>The exact resource-binding claims for the outbound workload assertion request.</returns>
    public static IReadOnlyDictionary<string, string> Bind(CommandEnvelope command)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.UserId);
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = command.TenantId,
            [EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] = command.Domain,
            [EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] = command.UserId,
        };
    }
}
