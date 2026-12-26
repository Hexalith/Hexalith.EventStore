using Hexalith.EventStore.Admin.Abstractions.Models.Storage;

namespace Hexalith.EventStore.Admin.Abstractions.Services;

/// <summary>
/// Rebuilds versioned Admin storage indexes idempotently and resumably from authoritative tenant-scoped sources.
/// </summary>
public interface IAdminStorageIndexRebuilder
{
    /// <summary>
    /// Rebuilds disjoint tenant and global versioned storage indexes through supported DAPR paths without copying legacy ambiguous <c>:all</c> buckets.
    /// </summary>
    /// <param name="request">The tenants and optional stream seeds to rebuild.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The rebuild outcome including per-family status and repopulation guidance for unavailable families.</returns>
    Task<StorageIndexRebuildResult> RebuildAsync(
        StorageIndexRebuildRequest request,
        CancellationToken ct = default);
}
