namespace Hexalith.EventStore.Admin.Abstractions.Models.Storage;

/// <summary>
/// Request parameters for rebuilding versioned Admin storage indexes from authoritative tenant-scoped sources.
/// </summary>
/// <param name="TenantIds">Canonicalizable tenant identifiers to rebuild (including literal <c>all</c> when present).</param>
/// <param name="AdditionalStreams">Optional stream seeds beyond those present in the bounded recent stream activity index.</param>
/// <param name="ForceRestart">When <see langword="true"/>, starts a fresh deterministic pass instead of resuming an in-progress checkpoint.</param>
public sealed record StorageIndexRebuildRequest(
    IReadOnlyList<string> TenantIds,
    IReadOnlyList<StorageRebuildStreamSeed>? AdditionalStreams = null,
    bool ForceRestart = false);
