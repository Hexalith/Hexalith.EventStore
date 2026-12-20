using System.Security.Claims;

using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Resolves explicit job history scope against the authorized tenant directory.</summary>
internal static class HistoryTenantSelection
{
    /// <summary>Removes malformed directory records before rendering options.</summary>
    internal static IReadOnlyList<TenantOption> ValidOptions(TenantOptionsResult directory, ClaimsPrincipal user)
    {
        IReadOnlyList<TenantOption> options = directory.Status is TenantOptionsLoadStatus.Loaded or TenantOptionsLoadStatus.Partial
            ? directory.Options.Where(option => option is not null
                && TenantCanonicalizer.TryCanonicalize(option.TenantId, out string canonical)
                && option.TenantId == canonical).ToArray()
            : [];
        if (directory.Status == TenantOptionsLoadStatus.Unauthorized || user.Identity?.IsAuthenticated != true)
        {
            return [];
        }

        Dictionary<string, TenantOption> byId = options.ToDictionary(option => option.TenantId, StringComparer.Ordinal);
        foreach (Claim grant in user.Identities.Where(identity => identity.IsAuthenticated).SelectMany(identity => identity.FindAll("eventstore:tenant")))
        {
            if (TenantCanonicalizer.TryCanonicalize(grant.Value, out string tenant))
            {
                _ = byId.TryAdd(tenant, new TenantOption(tenant, tenant, TenantProvenance.Granted));
            }
        }

        return byId.Values.ToArray();
    }

    /// <summary>Requires a canonical directory match without whitespace repair or inference.</summary>
    internal static string? Resolve(string? value, IReadOnlyList<TenantOption> options)
        => TenantCanonicalizer.TryCanonicalize(value, out string canonical)
            && options.Any(option => option.TenantId == canonical)
            ? canonical
            : null;
}
