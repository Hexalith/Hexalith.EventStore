using System.Security.Cryptography;
using System.Text.Json;

using Dapr;
using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;

using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Indexes;

/// <summary>
/// Rebuilds versioned, disjoint tenant and global Admin storage indexes idempotently and resumably
/// from authoritative tenant-scoped sources through supported DAPR APIs.
/// </summary>
public sealed partial class AdminStorageIndexRebuilder(
    DaprClient daprClient,
    IOptions<CommandStatusOptions> options,
    ILogger<AdminStorageIndexRebuilder> logger,
    IActorProxyFactory? actorProxyFactory = null,
    TimeProvider? timeProvider = null,
    IOptions<EventStoreActorOptions>? actorOptions = null) : IAdminStorageIndexRebuilder
{
    private const string DefaultAggregateActorTypeName = "AggregateActor";
    private const int MaxHotEntries = 100;
    private const int MaxSnapshotJobsPerIndex = 100;
    private const int MaxWriteAttempts = 3;
    private const string CompactionRepopulationGuidance =
        "Compaction execution is deferred (501 Not Implemented / BACKLOG-COMPACTION) and has no authoritative rebuild source. Legacy admin:storage-compaction-jobs:* buckets are withheld and never copied. Versioned indexes (admin:storage-compaction-jobs:v2:tenant:{tenantId} and admin:storage-compaction-jobs:v2:global) will populate when compaction execution is implemented.";

    private static readonly StateOptions FirstWrite = new()
    {
        Concurrency = ConcurrencyMode.FirstWrite,
        Consistency = ConsistencyMode.Strong,
    };

    private readonly string _stateStoreName = options.Value.StateStoreName;
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    private readonly string _aggregateActorTypeName = string.IsNullOrWhiteSpace(actorOptions?.Value.AggregateActorTypeName)
        ? DefaultAggregateActorTypeName
        : actorOptions.Value.AggregateActorTypeName;

    /// <inheritdoc/>
    public async Task<StorageIndexRebuildResult> RebuildAsync(
        StorageIndexRebuildRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.TenantIds);

        List<string> targetTenants = CanonicalizeTargetTenants(request.TenantIds);
        HashSet<string> targetTenantSet = new(targetTenants, StringComparer.Ordinal);
        List<StorageRebuildStreamSeed> targetStreams = CanonicalizeStreamSeeds(request.AdditionalStreams, targetTenantSet);

        (StorageIndexRebuildCheckpoint checkpoint, bool resumed) = await LoadOrInitializeCheckpointAsync(
            targetTenants,
            targetStreams,
            request.ForceRestart,
            ct).ConfigureAwait(false);

        LogRebuildStarted(logger, checkpoint.RunId, resumed, targetTenants.Count);

        // 1. Storage activity (overview, optional stream count, hot streams) — rebuilt from authoritative per-stream evidence.
        (StorageIndexFamilyRebuildReport activityReport, StorageOverview globalOverview, checkpoint) =
            await RebuildStorageActivityAsync(checkpoint, targetTenants, targetStreams, ct).ConfigureAwait(false);

        // 2. Snapshot policies — rebuilt from verified v2 tenant keys and unambiguous non-"all" legacy tenant keys.
        (StorageIndexFamilyRebuildReport policyReport, int? globalPolicyCount, checkpoint) =
            await RebuildSnapshotPoliciesAsync(checkpoint, targetTenants, ct).ConfigureAwait(false);

        // 3. Manual snapshot jobs — rebuilt from verified v2 tenant keys and unambiguous non-"all" legacy tenant keys.
        (StorageIndexFamilyRebuildReport snapshotJobReport, int? globalSnapshotJobCount, checkpoint) =
            await RebuildSnapshotJobsAsync(checkpoint, targetTenants, ct).ConfigureAwait(false);

        // 4. Compaction jobs — no authoritative source exists; withhold legacy buckets and report repopulation guidance.
        var compactionReport = new StorageIndexFamilyRebuildReport(
            "compaction-jobs",
            StorageIndexFamilyStatus.UnavailableNoAuthoritativeSource,
            TenantsRebuilt: 0,
            GlobalRebuilt: false,
            CompactionRepopulationGuidance);

        checkpoint = checkpoint with
        {
            UpdatedAtUtc = _timeProvider.GetUtcNow(),
            Completed = true,
        };
        await SaveCheckpointAsync(checkpoint, ct).ConfigureAwait(false);

        LogRebuildCompleted(logger, checkpoint.RunId, targetTenants.Count, globalOverview.TotalEventCount, globalOverview.TotalStreamCount ?? 0);

        return new StorageIndexRebuildResult(
            checkpoint.RunId,
            resumed,
            Completed: true,
            targetTenants,
            [activityReport, policyReport, snapshotJobReport, compactionReport],
            globalOverview,
            globalPolicyCount,
            globalSnapshotJobCount);
    }

    private async Task<(StorageIndexFamilyRebuildReport Report, StorageOverview GlobalOverview, StorageIndexRebuildCheckpoint Checkpoint)> RebuildStorageActivityAsync(
        StorageIndexRebuildCheckpoint checkpoint,
        IReadOnlyList<string> targetTenants,
        IReadOnlyList<StorageRebuildStreamSeed> targetStreams,
        CancellationToken ct)
    {
        Dictionary<string, List<AggregateIdentity>> discoveredByTenant = await DiscoverCandidateStreamsByTenantAsync(
            targetTenants,
            targetStreams,
            ct).ConfigureAwait(false);

        HashSet<string> completedTenants = new(checkpoint.CompletedActivityTenants, StringComparer.Ordinal);
        foreach (string tenantId in targetTenants)
        {
            ct.ThrowIfCancellationRequested();

            if (completedTenants.Contains(tenantId)
                && await HasValidVersionedStorageScopeAsync(tenantId, ct).ConfigureAwait(false))
            {
                continue;
            }

            (VerifiedStreamStorageScope tenantScope, List<StreamStorageInfo> authoritativeStreams) = await BuildTenantStorageScopeAsync(
                tenantId,
                discoveredByTenant.GetValueOrDefault(tenantId) ?? [],
                ct).ConfigureAwait(false);

            await CommitStorageScopeAtomicallyAsync(tenantId, tenantScope, authoritativeStreams, ct).ConfigureAwait(false);

            _ = completedTenants.Add(tenantId);
            checkpoint = checkpoint with
            {
                UpdatedAtUtc = _timeProvider.GetUtcNow(),
                CompletedActivityTenants = [.. completedTenants.OrderBy(t => t, StringComparer.Ordinal)],
                GlobalActivityCompleted = false,
            };
            await SaveCheckpointAsync(checkpoint, ct).ConfigureAwait(false);
        }

        // Always compute the global union from every verified versioned tenant scope (zero double counting).
        VerifiedStreamStorageScope globalScope = await BuildGlobalStorageScopeFromTenantsAsync(targetTenants, ct).ConfigureAwait(false);
        await CommitStorageScopeAtomicallyAsync(targetTenantId: null, globalScope, authoritativeStreams: [], ct).ConfigureAwait(false);

        checkpoint = checkpoint with
        {
            UpdatedAtUtc = _timeProvider.GetUtcNow(),
            GlobalActivityCompleted = true,
        };
        await SaveCheckpointAsync(checkpoint, ct).ConfigureAwait(false);

        var report = new StorageIndexFamilyRebuildReport(
            "storage-activity",
            StorageIndexFamilyStatus.Rebuilt,
            targetTenants.Count,
            GlobalRebuilt: true,
            RepopulationGuidance: null);

        return (report, globalScope.Overview, checkpoint);
    }

    private async Task<Dictionary<string, List<AggregateIdentity>>> DiscoverCandidateStreamsByTenantAsync(
        IReadOnlyList<string> targetTenants,
        IReadOnlyList<StorageRebuildStreamSeed> targetStreams,
        CancellationToken ct)
    {
        HashSet<string> tenantSet = new(targetTenants, StringComparer.Ordinal);
        var identitiesByTenant = new Dictionary<string, Dictionary<(string Domain, string AggregateId), AggregateIdentity>>(StringComparer.Ordinal);
        foreach (string tenant in targetTenants)
        {
            identitiesByTenant[tenant] = [];
        }

        foreach (StorageRebuildStreamSeed seed in targetStreams)
        {
            var identity = new AggregateIdentity(seed.TenantId, seed.Domain, seed.AggregateId);
            identitiesByTenant[identity.TenantId][(identity.Domain, identity.AggregateId)] = identity;
        }

        // Read bounded verified recent activity (each entry carries explicit canonical TenantId/Domain and case-sensitive AggregateId).
        List<StreamSummary>? recent = await daprClient.GetStateAsync<List<StreamSummary>>(
            _stateStoreName,
            StreamActivityIndexKeys.VerifiedRecent,
            ConsistencyMode.Strong,
            cancellationToken: ct).ConfigureAwait(false);

        if (recent is not null)
        {
            foreach (StreamSummary? summary in recent)
            {
                if (summary is null)
                {
                    continue;
                }

                if (!TenantCanonicalizer.TryCanonicalize(summary.TenantId, out string canonicalTenant)
                    || !tenantSet.Contains(canonicalTenant))
                {
                    continue;
                }

                try
                {
                    var identity = new AggregateIdentity(canonicalTenant, summary.Domain, summary.AggregateId);
                    identitiesByTenant[canonicalTenant][(identity.Domain, identity.AggregateId)] = identity;
                }
                catch (ArgumentException)
                {
                    // Skip malformed summary rows rather than importing unverifiable stream identities.
                }
            }
        }

        // Also include already-verified v3 tenant hot stream identities and unambiguous non-"all" legacy v2 hot stream identities
        // so re-runs retain streams deterministically even after recent-list eviction (never reading any ":all" legacy key).
        foreach (string tenant in targetTenants)
        {
            VerifiedStreamStorageScope? existingV3 = await ReadStorageScopeSafelyAsync(
                StorageIndexKeys.TenantVerifiedStorageScope(tenant), ct).ConfigureAwait(false);
            if (existingV3 is not null
                && StorageIndexScopeValidator.TryValidateStorageScope(existingV3, tenant, out _))
            {
                AddCandidateStreams(identitiesByTenant[tenant], existingV3.HotStreams);
            }

            if (StorageIndexKeys.TryLegacyUnambiguousTenantVerifiedStorageScope(tenant, out string legacyV2Key))
            {
                VerifiedStreamStorageScope? legacyV2 = await ReadStorageScopeSafelyAsync(legacyV2Key, ct).ConfigureAwait(false);
                if (legacyV2 is not null
                    && StorageIndexScopeValidator.TryValidateStorageContent(legacyV2.Overview, legacyV2.HotStreams, tenant, out _))
                {
                    AddCandidateStreams(identitiesByTenant[tenant], legacyV2.HotStreams);
                }
            }
        }

        return identitiesByTenant.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Values
                .OrderBy(i => i.Domain, StringComparer.Ordinal)
                .ThenBy(i => i.AggregateId, StringComparer.Ordinal)
                .ToList(),
            StringComparer.Ordinal);
    }

    private static void AddCandidateStreams(
        Dictionary<(string Domain, string AggregateId), AggregateIdentity> target,
        IReadOnlyList<StreamStorageInfo> streams)
    {
        foreach (StreamStorageInfo stream in streams)
        {
            try
            {
                var identity = new AggregateIdentity(stream.TenantId, stream.Domain, stream.AggregateId);
                target[(identity.Domain, identity.AggregateId)] = identity;
            }
            catch (ArgumentException)
            {
                // Ignore malformed identity.
            }
        }
    }

    private async Task<(VerifiedStreamStorageScope Scope, List<StreamStorageInfo> AuthoritativeStreams)> BuildTenantStorageScopeAsync(
        string tenantId,
        IReadOnlyList<AggregateIdentity> candidateStreams,
        CancellationToken ct)
    {
        var authoritativeStreams = new List<StreamStorageInfo>();
        foreach (AggregateIdentity identity in candidateStreams)
        {
            ct.ThrowIfCancellationRequested();
            StreamStorageInfo? resolved = await ResolveAuthoritativeStreamAsync(identity, ct).ConfigureAwait(false);
            if (resolved is not null)
            {
                authoritativeStreams.Add(resolved);
            }
        }

        List<StreamStorageInfo> orderedStreams = [.. authoritativeStreams
            .OrderByDescending(s => s.EventCount)
            .ThenBy(s => s.TenantId, StringComparer.Ordinal)
            .ThenBy(s => s.Domain, StringComparer.Ordinal)
            .ThenBy(s => s.AggregateId, StringComparer.Ordinal)];

        long totalEvents = 0;
        long? totalSizeBytes = null;
        foreach (StreamStorageInfo stream in orderedStreams)
        {
            totalEvents = checked(totalEvents + stream.EventCount);
            if (stream.SizeBytes.HasValue)
            {
                totalSizeBytes = checked((totalSizeBytes ?? 0) + stream.SizeBytes.Value);
            }
        }

        long totalStreams = orderedStreams.Count;
        IReadOnlyList<TenantStorageInfo> breakdown = totalStreams > 0
            ? [new TenantStorageInfo(tenantId, totalEvents, totalSizeBytes, GrowthRatePerDay: null)]
            : [];
        StorageIndexStatus status = totalStreams > 0 ? StorageIndexStatus.Populated : StorageIndexStatus.Empty;
        var overview = new StorageOverview(totalEvents, totalSizeBytes, breakdown, totalStreams, status);
        List<StreamStorageInfo> hotStreams = [.. orderedStreams.Take(MaxHotEntries)];

        var scope = new VerifiedStreamStorageScope(overview, hotStreams)
        {
            ScopeKind = StorageIndexKeys.TenantScopeKind,
            ScopeTenantId = tenantId,
        };

        return (scope, orderedStreams);
    }

    private async Task<StreamStorageInfo?> ResolveAuthoritativeStreamAsync(
        AggregateIdentity identity,
        CancellationToken ct)
    {
        long eventCount;
        if (actorProxyFactory is not null)
        {
            IAggregateActor actor = actorProxyFactory.CreateActorProxy<IAggregateActor>(
                new ActorId(identity.ActorId),
                _aggregateActorTypeName);
            AggregateStreamMetadata metadata = await actor.GetStreamMetadataAsync().ConfigureAwait(false);
            if (!metadata.Exists || metadata.CurrentSequence <= 0)
            {
                return null;
            }

            eventCount = metadata.CurrentSequence;
        }
        else
        {
            long? v3Watermark = await daprClient.GetStateAsync<long?>(
                _stateStoreName,
                StorageIndexKeys.StorageActivityWatermark(identity.ActorId),
                ConsistencyMode.Strong,
                cancellationToken: ct).ConfigureAwait(false);
            long? v2Watermark = await daprClient.GetStateAsync<long?>(
                _stateStoreName,
                StorageIndexKeys.StreamActivityWatermark(identity.ActorId),
                ConsistencyMode.Strong,
                cancellationToken: ct).ConfigureAwait(false);
            long bestWatermark = Math.Max(v3Watermark ?? 0, v2Watermark ?? 0);
            StreamStorageInfo? fallbackInfo = await ReadStreamInfoSafelyAsync(identity, ct).ConfigureAwait(false);

            if (bestWatermark > 0)
            {
                eventCount = bestWatermark;
            }
            else if (fallbackInfo is { EventCount: > 0 })
            {
                eventCount = fallbackInfo.EventCount;
            }
            else
            {
                return null;
            }
        }

        StreamStorageInfo? storedInfo = await ReadStreamInfoSafelyAsync(identity, ct).ConfigureAwait(false);
        string aggregateType = !string.IsNullOrWhiteSpace(storedInfo?.AggregateType)
            ? storedInfo.AggregateType
            : $"{char.ToUpperInvariant(identity.Domain[0])}{identity.Domain[1..]}Aggregate";

        return new StreamStorageInfo(
            identity.TenantId,
            identity.Domain,
            identity.AggregateId,
            aggregateType,
            eventCount,
            storedInfo?.SizeBytes,
            storedInfo?.HasSnapshot ?? false,
            storedInfo?.SnapshotAge);
    }

    private async Task<VerifiedStreamStorageScope> BuildGlobalStorageScopeFromTenantsAsync(
        IReadOnlyList<string> targetTenants,
        CancellationToken ct)
    {
        long totalEvents = 0;
        long totalStreams = 0;
        long? totalSizeBytes = null;
        var breakdown = new List<TenantStorageInfo>();
        var hotByIdentity = new Dictionary<(string TenantId, string Domain, string AggregateId), StreamStorageInfo>();

        foreach (string tenantId in targetTenants)
        {
            ct.ThrowIfCancellationRequested();
            string tenantKey = StorageIndexKeys.TenantVerifiedStorageScope(tenantId);
            VerifiedStreamStorageScope? tenantScope = await ReadStorageScopeSafelyAsync(tenantKey, ct).ConfigureAwait(false);
            string? failureReason = null;
            if (tenantScope is null
                || !StorageIndexScopeValidator.TryValidateStorageScope(tenantScope, tenantId, out failureReason))
            {
                throw new InvalidOperationException(
                    $"Cannot compute global storage scope because tenant '{tenantId}' scope '{tenantKey}' is missing or invalid: {failureReason ?? "Missing."}");
            }

            totalEvents = checked(totalEvents + tenantScope.Overview.TotalEventCount);
            totalStreams = checked(totalStreams + (tenantScope.Overview.TotalStreamCount ?? 0));
            if (tenantScope.Overview.TotalSizeBytes.HasValue)
            {
                totalSizeBytes = checked((totalSizeBytes ?? 0) + tenantScope.Overview.TotalSizeBytes.Value);
            }

            foreach (TenantStorageInfo row in tenantScope.Overview.TenantBreakdown)
            {
                breakdown.Add(row);
            }

            foreach (StreamStorageInfo stream in tenantScope.HotStreams)
            {
                hotByIdentity[(stream.TenantId, stream.Domain, stream.AggregateId)] = stream;
            }
        }

        List<TenantStorageInfo> orderedBreakdown = [.. breakdown.OrderBy(t => t.TenantId, StringComparer.Ordinal)];
        List<StreamStorageInfo> orderedHot = [.. hotByIdentity.Values
            .OrderByDescending(s => s.EventCount)
            .ThenBy(s => s.TenantId, StringComparer.Ordinal)
            .ThenBy(s => s.Domain, StringComparer.Ordinal)
            .ThenBy(s => s.AggregateId, StringComparer.Ordinal)
            .Take(MaxHotEntries)];

        StorageIndexStatus status = totalStreams > 0 ? StorageIndexStatus.Populated : StorageIndexStatus.Empty;
        var overview = new StorageOverview(totalEvents, totalSizeBytes, orderedBreakdown, totalStreams, status);

        return new VerifiedStreamStorageScope(overview, orderedHot)
        {
            ScopeKind = StorageIndexKeys.GlobalScopeKind,
            ScopeTenantId = null,
        };
    }

    private async Task CommitStorageScopeAtomicallyAsync(
        string? targetTenantId,
        VerifiedStreamStorageScope scope,
        IReadOnlyList<StreamStorageInfo> authoritativeStreams,
        CancellationToken ct)
    {
        string scopeKey = StorageIndexKeys.VerifiedStorageScope(targetTenantId);
        for (int attempt = 1; attempt <= MaxWriteAttempts; attempt++)
        {
            string? scopeETag = null;
            bool useEtag = true;
            try
            {
                (VerifiedStreamStorageScope? existing, string etag) = await daprClient.GetStateAndETagAsync<VerifiedStreamStorageScope>(
                    _stateStoreName,
                    scopeKey,
                    ConsistencyMode.Strong,
                    cancellationToken: ct).ConfigureAwait(false);
                scopeETag = !string.IsNullOrEmpty(etag) ? etag : existing is null ? string.Empty : null;
                if (scopeETag is null)
                {
                    useEtag = false;
                }
            }
            catch (Exception ex) when (ex is JsonException or ArgumentException)
            {
                // Replace unreadable/poisoned payload unconditionally with freshly rebuilt authoritative state.
                useEtag = false;
            }

            long streamCount = scope.Overview.TotalStreamCount ?? 0;
            List<StateTransactionRequest> operations =
            [
                Upsert(scopeKey, scope, useEtag ? scopeETag : null),
                Upsert(StorageIndexKeys.StorageOverview(targetTenantId), scope.Overview),
                Upsert(StorageIndexKeys.HotStreams(targetTenantId), scope.HotStreams),
                Upsert(StorageIndexKeys.StreamCount(targetTenantId), streamCount),
            ];

            if (targetTenantId is not null)
            {
                foreach (StreamStorageInfo stream in authoritativeStreams)
                {
                    var identity = new AggregateIdentity(stream.TenantId, stream.Domain, stream.AggregateId);
                    string v3WatermarkKey = StorageIndexKeys.StorageActivityWatermark(identity.ActorId);
                    (long? existingV3Watermark, string wmETag) = await daprClient.GetStateAndETagAsync<long?>(
                        _stateStoreName,
                        v3WatermarkKey,
                        ConsistencyMode.Strong,
                        cancellationToken: ct).ConfigureAwait(false);

                    // Advance v3 storage watermark monotonically so the next live commit never double-counts rebuilt streams.
                    if ((existingV3Watermark ?? 0) < stream.EventCount)
                    {
                        string? effectiveEtag = !string.IsNullOrEmpty(wmETag)
                            ? wmETag
                            : existingV3Watermark is null
                                ? string.Empty
                                : null;
                        operations.Add(Upsert(v3WatermarkKey, stream.EventCount, effectiveEtag));
                        operations.Add(Upsert(StorageIndexKeys.StreamStorageInfo(identity.ActorId), stream));
                    }
                }
            }

            try
            {
                await daprClient.ExecuteStateTransactionAsync(_stateStoreName, operations, cancellationToken: ct).ConfigureAwait(false);
                return;
            }
            catch (DaprException ex) when (attempt < MaxWriteAttempts)
            {
                LogWriteRetry(logger, scopeKey, attempt, ex);
                await Task.Delay(ComputeRetryDelay(attempt), _timeProvider, ct).ConfigureAwait(false);
            }
        }
    }

    private async Task<(StorageIndexFamilyRebuildReport Report, int? GlobalCount, StorageIndexRebuildCheckpoint Checkpoint)> RebuildSnapshotPoliciesAsync(
        StorageIndexRebuildCheckpoint checkpoint,
        IReadOnlyList<string> targetTenants,
        CancellationToken ct)
    {
        HashSet<string> completedTenants = new(checkpoint.CompletedPolicyTenants, StringComparer.Ordinal);
        var verifiedPoliciesByKey = new Dictionary<(string TenantId, string Domain, string AggregateTypeKey), SnapshotPolicy>();
        var unavailableTenants = new List<string>();
        int rebuiltTenantCount = 0;

        foreach (string tenantId in targetTenants)
        {
            ct.ThrowIfCancellationRequested();
            string tenantKey = StorageIndexKeys.TenantSnapshotPolicies(tenantId);
            (bool existingReadable, ScopedStorageIndex<SnapshotPolicy>? existingV2) =
                await ReadScopedIndexSafelyAsync<SnapshotPolicy>(tenantKey, ct).ConfigureAwait(false);

            if (!existingReadable)
            {
                // Corrupt v2 tenant key must be withheld fail-closed; never wipe to [] or roll back to legacy.
                unavailableTenants.Add(tenantId);
            }
            else if (existingV2 is not null)
            {
                if (StorageIndexScopeValidator.TryValidateSnapshotPolicies(existingV2, tenantId, out _))
                {
                    AddPolicies(verifiedPoliciesByKey, existingV2.Items);
                    rebuiltTenantCount++;
                }
                else
                {
                    // Poisoned v2 tenant key must be withheld fail-closed; never wipe to [] or roll back to legacy.
                    unavailableTenants.Add(tenantId);
                }
            }
            else if (StorageIndexKeys.TryLegacyUnambiguousTenantSnapshotPolicies(tenantId, out string legacyKey))
            {
                (bool readable, List<SnapshotPolicy>? legacyItems) = await ReadLegacyListSafelyAsync<SnapshotPolicy>(legacyKey, ct).ConfigureAwait(false);
                if (!readable)
                {
                    unavailableTenants.Add(tenantId);
                }
                else if (legacyItems is null)
                {
                    await SaveScopedIndexAsync(tenantKey, ScopedStorageIndex<SnapshotPolicy>.ForTenant(tenantId, []), ct).ConfigureAwait(false);
                    rebuiltTenantCount++;
                }
                else if (StorageIndexScopeValidator.TryValidateSnapshotPolicyItems(legacyItems, tenantId, out _))
                {
                    List<SnapshotPolicy> sorted = SortPolicies(legacyItems);
                    await SaveScopedIndexAsync(tenantKey, ScopedStorageIndex<SnapshotPolicy>.ForTenant(tenantId, sorted), ct).ConfigureAwait(false);
                    AddPolicies(verifiedPoliciesByKey, sorted);
                    rebuiltTenantCount++;
                }
                else
                {
                    // Legacy tenant bucket contains poisoned or foreign-tenant rows; do not copy.
                    unavailableTenants.Add(tenantId);
                }
            }
            else
            {
                // Literal tenant "all" has no unambiguous legacy bucket. Never read or copy admin:storage-snapshot-policies:all.
                unavailableTenants.Add(tenantId);
            }

            _ = completedTenants.Add(tenantId);
            checkpoint = checkpoint with
            {
                UpdatedAtUtc = _timeProvider.GetUtcNow(),
                CompletedPolicyTenants = [.. completedTenants.OrderBy(t => t, StringComparer.Ordinal)],
                GlobalPoliciesCompleted = false,
            };
            await SaveCheckpointAsync(checkpoint, ct).ConfigureAwait(false);
        }

        if (unavailableTenants.Count == 0)
        {
            List<SnapshotPolicy> globalPolicies = SortPolicies(verifiedPoliciesByKey.Values);
            await SaveScopedIndexAsync(
                StorageIndexKeys.GlobalSnapshotPolicies,
                ScopedStorageIndex<SnapshotPolicy>.Global(globalPolicies),
                ct).ConfigureAwait(false);

            checkpoint = checkpoint with
            {
                UpdatedAtUtc = _timeProvider.GetUtcNow(),
                GlobalPoliciesCompleted = true,
            };
            await SaveCheckpointAsync(checkpoint, ct).ConfigureAwait(false);

            return (
                new StorageIndexFamilyRebuildReport(
                    "snapshot-policies",
                    StorageIndexFamilyStatus.Rebuilt,
                    rebuiltTenantCount,
                    GlobalRebuilt: true,
                    RepopulationGuidance: null),
                globalPolicies.Count,
                checkpoint);
        }

        // Actively clear any stale or partial global policy index so readers fail closed (503) until every tenant is verified.
        await daprClient.DeleteStateAsync(_stateStoreName, StorageIndexKeys.GlobalSnapshotPolicies, cancellationToken: ct).ConfigureAwait(false);

        string tenantList = string.Join(", ", unavailableTenants);
        string guidance =
            $"No authoritative snapshot-policy source was available for tenant(s): {tenantList}. Legacy admin:storage-snapshot-policies:all is ambiguous and was never copied. Repopulate each missing tenant via PUT /api/v1/admin/storage/{{tenantId}}/{{domain}}/{{aggregateType}}/snapshot-policy and re-run rebuild to complete the global union.";
        StorageIndexFamilyStatus status = rebuiltTenantCount > 0
            ? StorageIndexFamilyStatus.PartiallyRebuilt
            : StorageIndexFamilyStatus.UnavailableNoAuthoritativeSource;

        return (
            new StorageIndexFamilyRebuildReport(
                "snapshot-policies",
                status,
                rebuiltTenantCount,
                GlobalRebuilt: false,
                guidance),
            null,
            checkpoint);
    }

    private async Task<(StorageIndexFamilyRebuildReport Report, int? GlobalCount, StorageIndexRebuildCheckpoint Checkpoint)> RebuildSnapshotJobsAsync(
        StorageIndexRebuildCheckpoint checkpoint,
        IReadOnlyList<string> targetTenants,
        CancellationToken ct)
    {
        HashSet<string> completedTenants = new(checkpoint.CompletedSnapshotJobTenants, StringComparer.Ordinal);
        var verifiedJobsById = new Dictionary<string, SnapshotJob>(StringComparer.Ordinal);
        var unavailableTenants = new List<string>();
        int rebuiltTenantCount = 0;

        foreach (string tenantId in targetTenants)
        {
            ct.ThrowIfCancellationRequested();
            string tenantKey = StorageIndexKeys.TenantSnapshotJobs(tenantId);
            (bool existingReadable, ScopedStorageIndex<SnapshotJob>? existingV2) =
                await ReadScopedIndexSafelyAsync<SnapshotJob>(tenantKey, ct).ConfigureAwait(false);

            if (!existingReadable)
            {
                unavailableTenants.Add(tenantId);
            }
            else if (existingV2 is not null)
            {
                if (StorageIndexScopeValidator.TryValidateSnapshotJobs(existingV2, tenantId, out _))
                {
                    foreach (SnapshotJob job in existingV2.Items)
                    {
                        verifiedJobsById[job.OperationId] = job;
                    }

                    rebuiltTenantCount++;
                }
                else
                {
                    unavailableTenants.Add(tenantId);
                }
            }
            else if (StorageIndexKeys.TryLegacyUnambiguousTenantSnapshotJobs(tenantId, out string legacyKey))
            {
                (bool readable, List<SnapshotJob>? legacyItems) = await ReadLegacyListSafelyAsync<SnapshotJob>(legacyKey, ct).ConfigureAwait(false);
                if (!readable)
                {
                    unavailableTenants.Add(tenantId);
                }
                else if (legacyItems is null)
                {
                    await SaveScopedIndexAsync(tenantKey, ScopedStorageIndex<SnapshotJob>.ForTenant(tenantId, []), ct).ConfigureAwait(false);
                    rebuiltTenantCount++;
                }
                else if (StorageIndexScopeValidator.TryValidateSnapshotJobItems(legacyItems, tenantId, out _))
                {
                    List<SnapshotJob> sorted = SortSnapshotJobs(legacyItems);
                    await SaveScopedIndexAsync(tenantKey, ScopedStorageIndex<SnapshotJob>.ForTenant(tenantId, sorted), ct).ConfigureAwait(false);
                    foreach (SnapshotJob job in sorted)
                    {
                        verifiedJobsById[job.OperationId] = job;
                    }

                    rebuiltTenantCount++;
                }
                else
                {
                    unavailableTenants.Add(tenantId);
                }
            }
            else
            {
                // Literal tenant "all" has no unambiguous legacy bucket. Never read or copy admin:storage-snapshot-jobs:all.
                unavailableTenants.Add(tenantId);
            }

            _ = completedTenants.Add(tenantId);
            checkpoint = checkpoint with
            {
                UpdatedAtUtc = _timeProvider.GetUtcNow(),
                CompletedSnapshotJobTenants = [.. completedTenants.OrderBy(t => t, StringComparer.Ordinal)],
                GlobalSnapshotJobsCompleted = false,
            };
            await SaveCheckpointAsync(checkpoint, ct).ConfigureAwait(false);
        }

        if (unavailableTenants.Count == 0)
        {
            List<SnapshotJob> globalJobs = SortSnapshotJobs(verifiedJobsById.Values);
            await SaveScopedIndexAsync(
                StorageIndexKeys.GlobalSnapshotJobs,
                ScopedStorageIndex<SnapshotJob>.Global(globalJobs),
                ct).ConfigureAwait(false);

            checkpoint = checkpoint with
            {
                UpdatedAtUtc = _timeProvider.GetUtcNow(),
                GlobalSnapshotJobsCompleted = true,
            };
            await SaveCheckpointAsync(checkpoint, ct).ConfigureAwait(false);

            return (
                new StorageIndexFamilyRebuildReport(
                    "snapshot-jobs",
                    StorageIndexFamilyStatus.Rebuilt,
                    rebuiltTenantCount,
                    GlobalRebuilt: true,
                    RepopulationGuidance: null),
                globalJobs.Count,
                checkpoint);
        }

        // Actively clear any stale or partial global snapshot-job index so it is never forged from incomplete data.
        await daprClient.DeleteStateAsync(_stateStoreName, StorageIndexKeys.GlobalSnapshotJobs, cancellationToken: ct).ConfigureAwait(false);

        string tenantList = string.Join(", ", unavailableTenants);
        string guidance =
            $"No authoritative manual snapshot-job source was available for tenant(s): {tenantList}. Legacy admin:storage-snapshot-jobs:all is ambiguous and was never copied. New manual snapshots via POST /api/v1/admin/storage/{{tenantId}}/{{domain}}/{{aggregateId}}/snapshot populate the versioned tenant and global keys.";
        StorageIndexFamilyStatus status = rebuiltTenantCount > 0
            ? StorageIndexFamilyStatus.PartiallyRebuilt
            : StorageIndexFamilyStatus.UnavailableNoAuthoritativeSource;

        return (
            new StorageIndexFamilyRebuildReport(
                "snapshot-jobs",
                status,
                rebuiltTenantCount,
                GlobalRebuilt: false,
                guidance),
            null,
            checkpoint);
    }

    private async Task<(StorageIndexRebuildCheckpoint Checkpoint, bool Resumed)> LoadOrInitializeCheckpointAsync(
        IReadOnlyList<string> targetTenants,
        IReadOnlyList<StorageRebuildStreamSeed> targetStreams,
        bool forceRestart,
        CancellationToken ct)
    {
        if (!forceRestart)
        {
            StorageIndexRebuildCheckpoint? existing = await daprClient.GetStateAsync<StorageIndexRebuildCheckpoint>(
                _stateStoreName,
                StorageIndexKeys.RebuildCheckpoint,
                ConsistencyMode.Strong,
                cancellationToken: ct).ConfigureAwait(false);
            if (existing is not null
                && !existing.Completed
                && MatchesTargetScope(existing, targetTenants, targetStreams))
            {
                return (existing, true);
            }
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        var fresh = new StorageIndexRebuildCheckpoint(
            UniqueIdHelper.GenerateSortableUniqueStringId(),
            now,
            now,
            targetTenants,
            targetStreams,
            CompletedActivityTenants: [],
            GlobalActivityCompleted: false,
            CompletedPolicyTenants: [],
            GlobalPoliciesCompleted: false,
            CompletedSnapshotJobTenants: [],
            GlobalSnapshotJobsCompleted: false,
            Completed: false);
        await SaveCheckpointAsync(fresh, ct).ConfigureAwait(false);
        return (fresh, false);
    }

    private async Task SaveCheckpointAsync(StorageIndexRebuildCheckpoint checkpoint, CancellationToken ct)
        => await daprClient.SaveStateAsync(
            _stateStoreName,
            StorageIndexKeys.RebuildCheckpoint,
            checkpoint,
            cancellationToken: ct).ConfigureAwait(false);

    private async Task SaveScopedIndexAsync<T>(string key, ScopedStorageIndex<T> envelope, CancellationToken ct)
        => await daprClient.SaveStateAsync(_stateStoreName, key, envelope, cancellationToken: ct).ConfigureAwait(false);

    private async Task<bool> HasValidVersionedStorageScopeAsync(string tenantId, CancellationToken ct)
    {
        VerifiedStreamStorageScope? existing = await ReadStorageScopeSafelyAsync(
            StorageIndexKeys.TenantVerifiedStorageScope(tenantId), ct).ConfigureAwait(false);
        return existing is not null && StorageIndexScopeValidator.TryValidateStorageScope(existing, tenantId, out _);
    }

    private async Task<VerifiedStreamStorageScope?> ReadStorageScopeSafelyAsync(string key, CancellationToken ct)
    {
        try
        {
            return await daprClient.GetStateAsync<VerifiedStreamStorageScope>(
                _stateStoreName, key, ConsistencyMode.Strong, cancellationToken: ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            return null;
        }
    }

    private async Task<StreamStorageInfo?> ReadStreamInfoSafelyAsync(AggregateIdentity identity, CancellationToken ct)
    {
        try
        {
            StreamStorageInfo? info = await daprClient.GetStateAsync<StreamStorageInfo>(
                _stateStoreName,
                StorageIndexKeys.StreamStorageInfo(identity.ActorId),
                ConsistencyMode.Strong,
                cancellationToken: ct).ConfigureAwait(false);
            if (info is not null
                && string.Equals(info.TenantId, identity.TenantId, StringComparison.Ordinal)
                && string.Equals(info.Domain, identity.Domain, StringComparison.Ordinal)
                && string.Equals(info.AggregateId, identity.AggregateId, StringComparison.Ordinal))
            {
                return info;
            }

            return null;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            return null;
        }
    }

    private async Task<(bool Readable, ScopedStorageIndex<T>? Envelope)> ReadScopedIndexSafelyAsync<T>(string key, CancellationToken ct)
    {
        try
        {
            ScopedStorageIndex<T>? envelope = await daprClient.GetStateAsync<ScopedStorageIndex<T>>(
                _stateStoreName, key, ConsistencyMode.Strong, cancellationToken: ct).ConfigureAwait(false);
            return (true, envelope);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            return (false, null);
        }
    }

    private async Task<(bool Readable, List<T>? Items)> ReadLegacyListSafelyAsync<T>(string key, CancellationToken ct)
    {
        try
        {
            List<T>? items = await daprClient.GetStateAsync<List<T>>(
                _stateStoreName, key, ConsistencyMode.Strong, cancellationToken: ct).ConfigureAwait(false);
            return (true, items);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            return (false, null);
        }
    }

    private StateTransactionRequest Upsert<T>(string key, T value, string? etag = null)
        => new(key, JsonSerializer.SerializeToUtf8Bytes(value, daprClient.JsonSerializerOptions),
            StateOperationType.Upsert, etag, options: etag is null ? null : FirstWrite);

    private static List<string> CanonicalizeTargetTenants(IReadOnlyList<string> tenantIds)
    {
        var canonical = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string tenantId in tenantIds)
        {
            if (!TenantCanonicalizer.TryCanonicalize(tenantId, out string normalized))
            {
                throw new ArgumentException($"Tenant identifier '{tenantId}' is invalid or reserved.", nameof(tenantIds));
            }

            _ = canonical.Add(normalized);
        }

        if (canonical.Count == 0)
        {
            throw new ArgumentException("At least one valid canonical tenant identifier is required.", nameof(tenantIds));
        }

        return [.. canonical];
    }

    private static List<StorageRebuildStreamSeed> CanonicalizeStreamSeeds(
        IReadOnlyList<StorageRebuildStreamSeed>? additionalStreams,
        HashSet<string> targetTenantSet)
    {
        if (additionalStreams is null or { Count: 0 })
        {
            return [];
        }

        var deduplicated = new Dictionary<(string TenantId, string Domain, string AggregateId), StorageRebuildStreamSeed>();
        foreach (StorageRebuildStreamSeed seed in additionalStreams)
        {
            ArgumentNullException.ThrowIfNull(seed);
            var identity = new AggregateIdentity(seed.TenantId, seed.Domain, seed.AggregateId);
            if (!targetTenantSet.Contains(identity.TenantId))
            {
                throw new ArgumentException(
                    $"Stream seed tenant '{identity.TenantId}' is not included in the rebuild request tenant set.",
                    nameof(additionalStreams));
            }

            deduplicated[(identity.TenantId, identity.Domain, identity.AggregateId)] =
                new StorageRebuildStreamSeed(identity.TenantId, identity.Domain, identity.AggregateId);
        }

        return [.. deduplicated.Values
            .OrderBy(s => s.TenantId, StringComparer.Ordinal)
            .ThenBy(s => s.Domain, StringComparer.Ordinal)
            .ThenBy(s => s.AggregateId, StringComparer.Ordinal)];
    }

    private static bool MatchesTargetScope(
        StorageIndexRebuildCheckpoint checkpoint,
        IReadOnlyList<string> targetTenants,
        IReadOnlyList<StorageRebuildStreamSeed> targetStreams)
        => checkpoint.TargetTenants.SequenceEqual(targetTenants, StringComparer.Ordinal)
        && checkpoint.TargetStreams.SequenceEqual(targetStreams);

    private static void AddPolicies(
        Dictionary<(string TenantId, string Domain, string AggregateTypeKey), SnapshotPolicy> target,
        IEnumerable<SnapshotPolicy> policies)
    {
        foreach (SnapshotPolicy policy in policies)
        {
            string domainKey = policy.Domain.Trim().ToLowerInvariant();
            string aggregateKey = NormalizeAggregateTypeKey(policy.AggregateType);
            target[(policy.TenantId, domainKey, aggregateKey)] = policy;
        }
    }

    private static List<SnapshotPolicy> SortPolicies(IEnumerable<SnapshotPolicy> policies)
        => [.. policies
            .OrderBy(p => p.TenantId, StringComparer.Ordinal)
            .ThenBy(p => p.Domain, StringComparer.Ordinal)
            .ThenBy(p => p.AggregateType, StringComparer.OrdinalIgnoreCase)];

    private static List<SnapshotJob> SortSnapshotJobs(IEnumerable<SnapshotJob> jobs)
        => [.. jobs
            .OrderByDescending(j => j.CompletedAtUtc ?? j.StartedAtUtc)
            .ThenBy(j => j.OperationId, StringComparer.Ordinal)
            .Take(MaxSnapshotJobsPerIndex)];

    private static string NormalizeAggregateTypeKey(string aggregateType)
    {
        string trimmed = aggregateType.Trim();
        int lastDot = trimmed.LastIndexOf('.');
        string simpleName = lastDot >= 0 ? trimmed[(lastDot + 1)..] : trimmed;
        return simpleName.ToLowerInvariant();
    }

    private static TimeSpan ComputeRetryDelay(int attempt)
    {
        int baseMs = 10 * (1 << (attempt - 1));
        int jitterMs = RandomNumberGenerator.GetInt32(0, baseMs + 1);
        return TimeSpan.FromMilliseconds(baseMs + jitterMs);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting Admin storage index rebuild RunId={RunId}, Resumed={Resumed}, TenantCount={TenantCount}.")]
    private static partial void LogRebuildStarted(ILogger logger, string runId, bool resumed, int tenantCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Completed Admin storage index rebuild RunId={RunId}, TenantCount={TenantCount}, GlobalEvents={GlobalEvents}, GlobalStreams={GlobalStreams}.")]
    private static partial void LogRebuildCompleted(ILogger logger, string runId, int tenantCount, long globalEvents, long globalStreams);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Retrying storage scope commit for '{ScopeKey}' after attempt {Attempt}.")]
    private static partial void LogWriteRetry(ILogger logger, string scopeKey, int attempt, Exception exception);
}
