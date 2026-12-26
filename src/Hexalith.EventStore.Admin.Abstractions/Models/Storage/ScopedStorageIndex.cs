namespace Hexalith.EventStore.Admin.Abstractions.Models.Storage;

/// <summary>
/// Versioned storage index envelope that binds persisted rows to one explicit global or canonical-tenant scope.
/// </summary>
/// <typeparam name="T">The persisted storage index row type.</typeparam>
/// <param name="ScopeKind">The explicit scope discriminator (<see cref="StorageIndexKeys.GlobalScopeKind"/> or <see cref="StorageIndexKeys.TenantScopeKind"/>).</param>
/// <param name="ScopeTenantId">The canonical tenant identifier when <paramref name="ScopeKind"/> is <see cref="StorageIndexKeys.TenantScopeKind"/>; otherwise <see langword="null"/>.</param>
/// <param name="Items">The items belonging to the declared scope.</param>
public sealed record ScopedStorageIndex<T>(
    string ScopeKind,
    string? ScopeTenantId,
    IReadOnlyList<T> Items)
{
    /// <summary>Creates a global-scoped versioned index envelope.</summary>
    /// <param name="items">The global items.</param>
    /// <returns>A global-scoped envelope.</returns>
    public static ScopedStorageIndex<T> Global(IReadOnlyList<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new ScopedStorageIndex<T>(StorageIndexKeys.GlobalScopeKind, null, items);
    }

    /// <summary>Creates a tenant-scoped versioned index envelope.</summary>
    /// <param name="canonicalTenantId">The canonical tenant identifier.</param>
    /// <param name="items">The tenant-scoped items.</param>
    /// <returns>A tenant-scoped envelope.</returns>
    public static ScopedStorageIndex<T> ForTenant(string canonicalTenantId, IReadOnlyList<T> items)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(canonicalTenantId);
        ArgumentNullException.ThrowIfNull(items);
        return new ScopedStorageIndex<T>(StorageIndexKeys.TenantScopeKind, canonicalTenantId, items);
    }
}
