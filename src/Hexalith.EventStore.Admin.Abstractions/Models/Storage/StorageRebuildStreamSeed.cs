namespace Hexalith.EventStore.Admin.Abstractions.Models.Storage;

/// <summary>
/// Identifies a known stream whose authoritative committed state should be inspected during a storage index rebuild.
/// </summary>
/// <param name="TenantId">The tenant identifier (normalized canonically during rebuild).</param>
/// <param name="Domain">The domain name (normalized canonically during rebuild).</param>
/// <param name="AggregateId">The case-sensitive aggregate identifier.</param>
public sealed record StorageRebuildStreamSeed(
    string TenantId,
    string Domain,
    string AggregateId);
