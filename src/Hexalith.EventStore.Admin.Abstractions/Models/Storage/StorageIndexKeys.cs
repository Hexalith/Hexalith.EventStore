using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.Admin.Abstractions.Models.Storage;

/// <summary>
/// Canonical disjoint versioned DAPR state-store keys for all Admin storage index families.
/// </summary>
/// <remarks>
/// Every storage index family partitions global scope (<c>:global</c>) from canonical tenant scope
/// (<c>:tenant:{canonicalTenant}</c>) under a versioned namespace so a literal tenant named
/// <c>all</c> never shares a physical key with the global index.
/// </remarks>
public static class StorageIndexKeys
{
    /// <summary>Scope discriminator persisted on global storage index records.</summary>
    public const string GlobalScopeKind = "global";

    /// <summary>Scope discriminator persisted on tenant-scoped storage index records.</summary>
    public const string TenantScopeKind = "tenant";

    /// <summary>Versioned global verified storage scope key (overview, hot streams, and stream count).</summary>
    public const string GlobalVerifiedStorageScope = "admin:storage-activity:v3:global";

    /// <summary>Versioned global storage overview key.</summary>
    public const string GlobalStorageOverview = "admin:storage-overview:v2:global";

    /// <summary>Versioned global hot-streams key.</summary>
    public const string GlobalHotStreams = "admin:storage-hot-streams:v2:global";

    /// <summary>Versioned global optional stream-count key.</summary>
    public const string GlobalStreamCount = "admin:storage-stream-count:v2:global";

    /// <summary>Versioned global snapshot policies key.</summary>
    public const string GlobalSnapshotPolicies = "admin:storage-snapshot-policies:v2:global";

    /// <summary>Versioned global compaction jobs key.</summary>
    public const string GlobalCompactionJobs = "admin:storage-compaction-jobs:v2:global";

    /// <summary>Versioned global manual snapshot jobs key.</summary>
    public const string GlobalSnapshotJobs = "admin:storage-snapshot-jobs:v2:global";

    /// <summary>Durable checkpoint key for resumable, idempotent storage index rebuild runs.</summary>
    public const string RebuildCheckpoint = "admin:storage-index-rebuild:v1:checkpoint";

    /// <summary>Gets the versioned verified storage scope key for a canonical tenant.</summary>
    /// <param name="tenantId">The tenant identifier (including literal <c>all</c>).</param>
    /// <returns>The disjoint tenant-scoped verified storage key.</returns>
    public static string TenantVerifiedStorageScope(string tenantId)
        => $"admin:storage-activity:v3:tenant:{CanonicalizeTenant(tenantId)}";

    /// <summary>Gets the versioned verified storage scope key for global (<see langword="null"/>) or canonical tenant scope.</summary>
    /// <param name="tenantId">The canonicalizable tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <returns>The disjoint verified storage scope key.</returns>
    public static string VerifiedStorageScope(string? tenantId)
        => tenantId is null ? GlobalVerifiedStorageScope : TenantVerifiedStorageScope(tenantId);

    /// <summary>Gets the versioned storage overview key for a canonical tenant.</summary>
    /// <param name="tenantId">The tenant identifier (including literal <c>all</c>).</param>
    /// <returns>The disjoint tenant-scoped overview key.</returns>
    public static string TenantStorageOverview(string tenantId)
        => $"admin:storage-overview:v2:tenant:{CanonicalizeTenant(tenantId)}";

    /// <summary>Gets the versioned storage overview key for global (<see langword="null"/>) or canonical tenant scope.</summary>
    /// <param name="tenantId">The canonicalizable tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <returns>The disjoint storage overview key.</returns>
    public static string StorageOverview(string? tenantId)
        => tenantId is null ? GlobalStorageOverview : TenantStorageOverview(tenantId);

    /// <summary>Gets the versioned hot-streams key for a canonical tenant.</summary>
    /// <param name="tenantId">The tenant identifier (including literal <c>all</c>).</param>
    /// <returns>The disjoint tenant-scoped hot-streams key.</returns>
    public static string TenantHotStreams(string tenantId)
        => $"admin:storage-hot-streams:v2:tenant:{CanonicalizeTenant(tenantId)}";

    /// <summary>Gets the versioned hot-streams key for global (<see langword="null"/>) or canonical tenant scope.</summary>
    /// <param name="tenantId">The canonicalizable tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <returns>The disjoint hot-streams key.</returns>
    public static string HotStreams(string? tenantId)
        => tenantId is null ? GlobalHotStreams : TenantHotStreams(tenantId);

    /// <summary>Gets the versioned optional stream-count key for a canonical tenant.</summary>
    /// <param name="tenantId">The tenant identifier (including literal <c>all</c>).</param>
    /// <returns>The disjoint tenant-scoped stream-count key.</returns>
    public static string TenantStreamCount(string tenantId)
        => $"admin:storage-stream-count:v2:tenant:{CanonicalizeTenant(tenantId)}";

    /// <summary>Gets the versioned optional stream-count key for global (<see langword="null"/>) or canonical tenant scope.</summary>
    /// <param name="tenantId">The canonicalizable tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <returns>The disjoint stream-count key.</returns>
    public static string StreamCount(string? tenantId)
        => tenantId is null ? GlobalStreamCount : TenantStreamCount(tenantId);

    /// <summary>Gets the versioned snapshot policies key for a canonical tenant.</summary>
    /// <param name="tenantId">The tenant identifier (including literal <c>all</c>).</param>
    /// <returns>The disjoint tenant-scoped snapshot policies key.</returns>
    public static string TenantSnapshotPolicies(string tenantId)
        => $"admin:storage-snapshot-policies:v2:tenant:{CanonicalizeTenant(tenantId)}";

    /// <summary>Gets the versioned snapshot policies key for global (<see langword="null"/>) or canonical tenant scope.</summary>
    /// <param name="tenantId">The canonicalizable tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <returns>The disjoint snapshot policies key.</returns>
    public static string SnapshotPolicies(string? tenantId)
        => tenantId is null ? GlobalSnapshotPolicies : TenantSnapshotPolicies(tenantId);

    /// <summary>Gets the versioned compaction jobs key for a canonical tenant.</summary>
    /// <param name="tenantId">The tenant identifier (including literal <c>all</c>).</param>
    /// <returns>The disjoint tenant-scoped compaction jobs key.</returns>
    public static string TenantCompactionJobs(string tenantId)
        => $"admin:storage-compaction-jobs:v2:tenant:{CanonicalizeTenant(tenantId)}";

    /// <summary>Gets the versioned compaction jobs key for global (<see langword="null"/>) or canonical tenant scope.</summary>
    /// <param name="tenantId">The canonicalizable tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <returns>The disjoint compaction jobs key.</returns>
    public static string CompactionJobs(string? tenantId)
        => tenantId is null ? GlobalCompactionJobs : TenantCompactionJobs(tenantId);

    /// <summary>Gets the versioned manual snapshot jobs key for a canonical tenant.</summary>
    /// <param name="tenantId">The tenant identifier (including literal <c>all</c>).</param>
    /// <returns>The disjoint tenant-scoped manual snapshot jobs key.</returns>
    public static string TenantSnapshotJobs(string tenantId)
        => $"admin:storage-snapshot-jobs:v2:tenant:{CanonicalizeTenant(tenantId)}";

    /// <summary>Gets the versioned manual snapshot jobs key for global (<see langword="null"/>) or canonical tenant scope.</summary>
    /// <param name="tenantId">The canonicalizable tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <returns>The disjoint manual snapshot jobs key.</returns>
    public static string SnapshotJobs(string? tenantId)
        => tenantId is null ? GlobalSnapshotJobs : TenantSnapshotJobs(tenantId);

    /// <summary>Gets the per-stream committed activity watermark key (inherently tenant-scoped via actor ID).</summary>
    /// <param name="actorId">The canonical <c>{tenant}:{domain}:{aggregate}</c> actor identifier.</param>
    /// <returns>The per-stream watermark key.</returns>
    public static string StreamActivityWatermark(string actorId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);
        return $"admin:stream-activity:v2:watermark:{actorId}";
    }

    /// <summary>Gets the per-stream v3 storage-activity watermark key used to compute v3 scope deltas independently of legacy v2 watermarks.</summary>
    /// <param name="actorId">The canonical <c>{tenant}:{domain}:{aggregate}</c> actor identifier.</param>
    /// <returns>The per-stream v3 storage-activity watermark key.</returns>
    public static string StorageActivityWatermark(string actorId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);
        return $"admin:storage-activity:v3:watermark:{actorId}";
    }

    /// <summary>Gets the per-stream storage info key (inherently tenant-scoped via actor ID).</summary>
    /// <param name="actorId">The canonical <c>{tenant}:{domain}:{aggregate}</c> actor identifier.</param>
    /// <returns>The per-stream storage info key.</returns>
    public static string StreamStorageInfo(string actorId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);
        return $"admin:storage-stream-info:{actorId}";
    }

    /// <summary>
    /// Resolves the legacy tenant-scoped snapshot policy key ONLY when the tenant is unambiguous (never <c>all</c>).
    /// </summary>
    /// <param name="tenantId">The canonicalizable tenant identifier.</param>
    /// <param name="legacyKey">The unambiguous legacy key, or empty when the tenant is <c>all</c> or invalid.</param>
    /// <returns><see langword="true"/> when an unambiguous legacy tenant key exists; otherwise <see langword="false"/>.</returns>
    public static bool TryLegacyUnambiguousTenantSnapshotPolicies(string? tenantId, out string legacyKey)
        => TryLegacyUnambiguousTenantKey("admin:storage-snapshot-policies:", tenantId, out legacyKey);

    /// <summary>
    /// Resolves the legacy tenant-scoped manual snapshot jobs key ONLY when the tenant is unambiguous (never <c>all</c>).
    /// </summary>
    /// <param name="tenantId">The canonicalizable tenant identifier.</param>
    /// <param name="legacyKey">The unambiguous legacy key, or empty when the tenant is <c>all</c> or invalid.</param>
    /// <returns><see langword="true"/> when an unambiguous legacy tenant key exists; otherwise <see langword="false"/>.</returns>
    public static bool TryLegacyUnambiguousTenantSnapshotJobs(string? tenantId, out string legacyKey)
        => TryLegacyUnambiguousTenantKey("admin:storage-snapshot-jobs:", tenantId, out legacyKey);

    /// <summary>
    /// Resolves the Story 7.23 v2 verified storage scope key ONLY when the tenant is unambiguous (never <c>all</c>).
    /// </summary>
    /// <param name="tenantId">The canonicalizable tenant identifier.</param>
    /// <param name="legacyKey">The unambiguous legacy v2 scope key, or empty when the tenant is <c>all</c> or invalid.</param>
    /// <returns><see langword="true"/> when an unambiguous legacy tenant key exists; otherwise <see langword="false"/>.</returns>
    public static bool TryLegacyUnambiguousTenantVerifiedStorageScope(string? tenantId, out string legacyKey)
        => TryLegacyUnambiguousTenantKey("admin:storage-activity:v2:scope:", tenantId, out legacyKey);

    private static bool TryLegacyUnambiguousTenantKey(string prefix, string? tenantId, out string legacyKey)
    {
        if (!TenantCanonicalizer.TryCanonicalize(tenantId, out string canonical)
            || string.Equals(canonical, "all", StringComparison.Ordinal))
        {
            legacyKey = string.Empty;
            return false;
        }

        legacyKey = $"{prefix}{canonical}";
        return true;
    }

    private static string CanonicalizeTenant(string tenantId)
        => TenantCanonicalizer.TryCanonicalize(tenantId, out string canonical)
            ? canonical
            : throw new ArgumentException("Tenant scope is invalid or reserved.", nameof(tenantId));
}
