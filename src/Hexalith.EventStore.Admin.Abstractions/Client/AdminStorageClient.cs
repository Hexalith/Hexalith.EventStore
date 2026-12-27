using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Typed Storage operations.</summary>
public sealed class AdminStorageClient
{
    private readonly AdminTransport _transport;

    /// <summary>Uses the shared transport.</summary>
    internal AdminStorageClient(AdminTransport transport) => _transport = transport;

    /// <summary>Calls Storage.GetCompactionJobs through the shared Admin transport.</summary>
    public Task<AdminResult<IReadOnlyList<CompactionJob>>> GetCompactionJobsAsync(string? tenantId = null, CancellationToken ct = default)
        => _transport.SendAsync<IReadOnlyList<CompactionJob>>("storage.compaction-jobs.read", ct,
            [("tenantId", tenantId)]);

    /// <summary>Calls Storage.TriggerCompaction through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> TriggerCompactionAsync(string tenantId, string? domain = null, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>("storage.compact.deferred", ct,
            [("tenantId", tenantId), ("domain", domain)]);

    /// <summary>Calls Storage.GetSnapshotPolicies through the shared Admin transport.</summary>
    public Task<AdminResult<IReadOnlyList<SnapshotPolicy>>> GetSnapshotPoliciesAsync(string? tenantId = null, CancellationToken ct = default)
        => _transport.SendAsync<IReadOnlyList<SnapshotPolicy>>("storage.snapshot-policies.read", ct,
            [("tenantId", tenantId)]);

    /// <summary>Calls Storage.SetSnapshotPolicy through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> SetSnapshotPolicyAsync(string tenantId, string domain, string aggregateType, int intervalEvents, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.StorageSnapshotPolicySet, ct,
            [("tenantId", tenantId), ("domain", domain), ("aggregateType", aggregateType), ("intervalEvents", intervalEvents)]);

    /// <summary>Calls Storage.CreateSnapshot through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> CreateSnapshotAsync(string tenantId, string domain, string aggregateId, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.StorageSnapshotCreate, ct,
            [("tenantId", tenantId), ("domain", domain), ("aggregateId", aggregateId)]);

    /// <summary>Calls Storage.DeleteSnapshotPolicy through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> DeleteSnapshotPolicyAsync(string tenantId, string domain, string aggregateType, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.StorageSnapshotPolicyDelete, ct,
            [("tenantId", tenantId), ("domain", domain), ("aggregateType", aggregateType)]);

    /// <summary>Calls Storage.GetStorageOverview through the shared Admin transport.</summary>
    public Task<AdminResult<StorageOverview>> GetStorageOverviewAsync(string? tenantId = null, CancellationToken ct = default)
        => _transport.SendAsync<StorageOverview>("storage.overview.read", ct,
            [("tenantId", tenantId)]);

    /// <summary>Calls Storage.GetHotStreams through the shared Admin transport.</summary>
    public Task<AdminResult<IReadOnlyList<StreamStorageInfo>>> GetHotStreamsAsync(string? tenantId = null, int count = 100, CancellationToken ct = default)
        => _transport.SendAsync<IReadOnlyList<StreamStorageInfo>>("storage.hot-streams.read", ct,
            [("tenantId", tenantId), ("count", count)]);
}
