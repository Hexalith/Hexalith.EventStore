using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// Disjoint, versioned DAPR state-store keys for durable Admin audit records, operation fences,
/// tenant-partitioned indexes, global indexes, and open reconciliation tracking.
/// </summary>
/// <remarks>
/// Mirrors <see cref="Models.Storage.StorageIndexKeys"/> by separating <c>:tenant:{canonicalTenant}</c>
/// from <c>:global</c> so a literal tenant named <c>all</c> never collides with the global partition.
/// </remarks>
public static class AdminAuditKeys {
    /// <summary>Versioned global audit index key (platform/global operators only).</summary>
    public const string GlobalIndex = "admin:audit:v1:index:global";

    /// <summary>Versioned open-reconciliation index key for unresolved Accepted/Pending/Indeterminate records.</summary>
    public const string OpenReconciliationIndex = "admin:audit:v1:reconcile:open";

    /// <summary>Builds the primary durable audit record key.</summary>
    /// <param name="auditId">The stable audit identifier.</param>
    /// <returns>The versioned DAPR state-store key.</returns>
    public static string Record(string auditId) {
        ArgumentException.ThrowIfNullOrWhiteSpace(auditId);
        return $"admin:audit:v1:record:{auditId}";
    }

    /// <summary>
    /// Builds the scope-partitioned operation-identity fence key mapping a stable operation identity
    /// to its single authoritative audit record within that scope.
    /// </summary>
    /// <param name="scopeKind">The audit scope kind.</param>
    /// <param name="tenantId">Canonical tenant identifier when <paramref name="scopeKind"/> is <see cref="AdminAuditScopeKind.Tenant"/>.</param>
    /// <param name="operationId">The stable operation identifier.</param>
    /// <returns>The disjoint operation-identity fence key.</returns>
    public static string Operation(AdminAuditScopeKind scopeKind, string? tenantId, string operationId) {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        return scopeKind == AdminAuditScopeKind.Tenant
            ? $"admin:audit:v1:op:tenant:{CanonicalizeTenant(tenantId)}:{operationId}"
            : $"admin:audit:v1:op:global:{operationId}";
    }

    /// <summary>Builds the disjoint per-tenant audit index key (including literal tenant <c>all</c>).</summary>
    /// <param name="tenantId">The canonicalizable tenant identifier.</param>
    /// <returns>The disjoint tenant-scoped audit index key.</returns>
    public static string TenantIndex(string tenantId)
        => $"admin:audit:v1:index:tenant:{CanonicalizeTenant(tenantId)}";

    /// <summary>Resolves the audit index key for either canonical tenant scope or global scope (<see langword="null"/>).</summary>
    /// <param name="tenantId">Canonical tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <returns>The disjoint audit index key.</returns>
    public static string Index(string? tenantId)
        => tenantId is null ? GlobalIndex : TenantIndex(tenantId);

    private static string CanonicalizeTenant(string? tenantId)
        => TenantCanonicalizer.TryCanonicalize(tenantId, out string canonical)
            ? canonical
            : throw new ArgumentException("Tenant scope is invalid or reserved.", nameof(tenantId));
}
