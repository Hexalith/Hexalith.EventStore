# Admin storage index isolation cutover

Admin storage operational indexes separate global reads from canonical tenant reads under disjoint versioned key namespaces. Because `all` is a valid canonical tenant identifier, every storage index family assigns global scope to `:global` and canonical tenant scope to `:tenant:{tenantId}` so literal tenant `all` (`:tenant:all`) never collides with global state.

## Storage index family inventory

All storage index families previously sharing the `:all` suffix are governed by `StorageIndexKeys` and validated by `StorageIndexScopeValidator`.

| Family | Legacy colliding key | Versioned global key | Versioned tenant key | Persisted type | Writer / reader | Authoritative rebuild source |
| --- | --- | --- | --- | --- | --- | --- |
| Verified storage scope (overview, hot streams, embedded stream count) | `admin:storage-activity:v2:scope:{scope}` | `admin:storage-activity:v3:global` | `admin:storage-activity:v3:tenant:{tenantId}` | `VerifiedStreamStorageScope` (`ScopeKind`, `ScopeTenantId`) | `DaprStreamActivityTracker` / `DaprStorageQueryService` | Owning `IAggregateActor.GetStreamMetadataAsync()`, per-stream `admin:storage-activity:v3:watermark:{actorId}`, `admin:stream-activity:v2:watermark:{actorId}`, `admin:storage-stream-info:{actorId}`, and candidate stream identities from non-`all` `admin:storage-activity:v2:scope:{tenantId}` |
| Storage overview | `admin:storage-overview:{scope}` | `admin:storage-overview:v2:global` | `admin:storage-overview:v2:tenant:{tenantId}` | `StorageOverview` | `DaprStreamActivityTracker` / `AdminStorageIndexRebuilder` | Derived atomically with verified storage scope |
| Hot streams | `admin:storage-hot-streams:{scope}` | `admin:storage-hot-streams:v2:global` | `admin:storage-hot-streams:v2:tenant:{tenantId}` | `List<StreamStorageInfo>` | `DaprStreamActivityTracker` / `AdminStorageIndexRebuilder` | Derived atomically with verified storage scope |
| Optional stream count | `admin:storage-stream-count:{scope}` | `admin:storage-stream-count:v2:global` | `admin:storage-stream-count:v2:tenant:{tenantId}` | `long` | `DaprStreamActivityTracker` / `AdminStorageIndexRebuilder` | Derived atomically with verified storage scope |
| Snapshot policies | `admin:storage-snapshot-policies:{scope}` | `admin:storage-snapshot-policies:v2:global` | `admin:storage-snapshot-policies:v2:tenant:{tenantId}` | `ScopedStorageIndex<SnapshotPolicy>` | `DaprSnapshotPolicyRepository` / `DaprStorageQueryService` | Existing verified `v2:tenant:{tenantId}` and unambiguous non-`all` `admin:storage-snapshot-policies:{tenantId}`; no legacy source for tenant `all` |
| Compaction jobs | `admin:storage-compaction-jobs:{scope}` (and temporary `:tenant:all`) | `admin:storage-compaction-jobs:v2:global` | `admin:storage-compaction-jobs:v2:tenant:{tenantId}` | `ScopedStorageIndex<CompactionJob>` | Deferred writer / `DaprStorageQueryService` | None — compaction execution is deferred (`501 Not Implemented`) |
| Manual snapshot jobs | `admin:storage-snapshot-jobs:{scope}` | `admin:storage-snapshot-jobs:v2:global` | `admin:storage-snapshot-jobs:v2:tenant:{tenantId}` | `ScopedStorageIndex<SnapshotJob>` | `AdminStorageCommandController` | Existing verified `v2:tenant:{tenantId}` and unambiguous non-`all` `admin:storage-snapshot-jobs:{tenantId}`; no legacy source for tenant `all` |

Per-stream keys (`admin:storage-activity:v3:watermark:{tenant}:{domain}:{aggregate}`, `admin:stream-activity:v2:watermark:{tenant}:{domain}:{aggregate}`, and `admin:storage-stream-info:{tenant}:{domain}:{aggregate}`) are already keyed by canonical actor identity and never collide with `:all`. Separating `v3:watermark` from `v2:watermark` guarantees pre-upgrade and evicted streams compute v3 deltas relative to what is actually reflected in v3 scopes rather than legacy v2 watermarks. Non-storage operational indexes (such as projections, backups, and type catalogs) are outside this cutover.

## Containment before cutover

Versioned readers (`DaprStorageQueryService` and `DaprSnapshotPolicyRepository.GetIntervalAsync`) read only the versioned disjoint keys and never fall back to legacy `:all` or unversioned buckets:

- **Overview (`GET /api/v1/admin/storage/overview`)**: returns `StorageIndexStatus.MissingWriter` with zeroed totals when the versioned key is absent, and `StorageIndexStatus.Unavailable` with zeroed totals when persisted data fails scope or consistency validation.
- **Hot streams (`GET /api/v1/admin/storage/hot-streams`)**: returns an empty list when the versioned key is absent (paired with `MissingWriter` on overview), and HTTP `503 Service Unavailable` when persisted data fails scope or consistency validation.
- **Snapshot policies (`GET /api/v1/admin/storage/snapshot-policies`)**: returns HTTP `503 Service Unavailable` when the versioned key is absent or fails scope validation. Runtime interval lookup (`GetIntervalAsync`) falls back to static `SnapshotOptions` without reading legacy buckets.
- **Compaction jobs (`GET /api/v1/admin/storage/compaction-jobs`)**: returns HTTP `503 Service Unavailable` when the versioned key is absent or fails scope validation.
- **Authorization boundary**: tenant reads require one explicit canonical tenant (`?tenantId={tenant}`, including `all`); global reads require `X-Hexalith-Scope: platform:eventstore-admin` with `admin:read` and no tenant selector. Unscoped or mixed requests fail closed with HTTP `403 Forbidden`.

## Reader and writer rollout order

Follow this exact deployment sequence to prevent cross-tenant disclosure during upgrade:

1. **Upgrade Admin readers first (`Hexalith.EventStore.Admin.Server` / `Admin.Server.Host`).** Deploying the versioned readers across every Admin replica immediately disables all legacy `:all` reads. Until writers and rebuild complete, Admin endpoints fail closed with `MissingWriter` or HTTP `503 Service Unavailable` instead of serving ambiguous legacy buckets.
2. **Upgrade EventStore writers second (`Hexalith.EventStore`).** Deploy `DaprStreamActivityTracker`, `DaprSnapshotPolicyRepository`, `AdminStorageCommandController`, and `AdminStorageIndexRebuilder` across every EventStore replica. New activity, snapshot policy updates, and manual snapshot jobs immediately write disjoint versioned tenant and global keys. Any partial global snapshot-policy or snapshot-job index written during Step 2 before rebuild is reconciled (or actively cleared when any target tenant lacks an authoritative source) during Step 4.
3. **Constrain mixed-version writers.** While old and new EventStore replicas overlap during rollout, old replicas write only to legacy unversioned keys that versioned readers ignore. Complete the EventStore rollout so zero old writers remain active before running the final rebuild pass.
4. **Run the resumable rebuild (`IAdminStorageIndexRebuilder.RebuildAsync`).** Execute the rebuild across all managed canonical tenants (including `all` if present) and any evicted stream seeds through supported DAPR APIs. Progress is checkpointed at `admin:storage-index-rebuild:v1:checkpoint`. If interrupted, re-run with the same scope to resume; re-running after completion is idempotent and produces identical totals and rows without double counting.
5. **Verify persisted state and Admin HTTP responses.** Issue scoped tenant requests (including `?tenantId=all`) and authorized global requests (`X-Hexalith-Scope: platform:eventstore-admin`), and inspect the versioned state keys to confirm exact per-tenant counts and the global union.

## Unavailable families and repopulation guidance

The rebuild never copies any ambiguous legacy `:all` bucket into either tenant `all` or global scope:

- **Compaction jobs (`compaction-jobs`)**: always reported as `UnavailableNoAuthoritativeSource`. Compaction execution is deferred (`501 Not Implemented`) and has no authoritative source. Versioned `admin:storage-compaction-jobs:v2:tenant:{tenantId}` and `admin:storage-compaction-jobs:v2:global` keys will populate when compaction execution is implemented.
- **Snapshot policies for literal tenant `all`**: if `admin:storage-snapshot-policies:v2:tenant:all` does not yet exist, `admin:storage-snapshot-policies:all` is withheld and never copied, any partial `v2:global` key is actively cleared, and `admin:storage-index-rebuild:v1:checkpoint` records `GlobalPoliciesCompleted = false`. While that checkpoint flag is false, `PUT`/`DELETE` policy mutations write only the authoritative tenant key and keep `v2:global` withheld (`503`). Repopulate tenant `all` policies through `PUT /api/v1/admin/storage/all/{domain}/{aggregateType}/snapshot-policy`, then re-run `RebuildAsync` to complete the global union.
- **Manual snapshot jobs for literal tenant `all`**: if `admin:storage-snapshot-jobs:v2:tenant:all` does not yet exist, `admin:storage-snapshot-jobs:all` is withheld and never copied, any partial `v2:global` key is actively cleared, and `admin:storage-index-rebuild:v1:checkpoint` records `GlobalSnapshotJobsCompleted = false`. Subsequent manual snapshots via `POST /api/v1/admin/storage/all/{domain}/{aggregateId}/snapshot` populate the versioned tenant key; re-run `RebuildAsync` to publish the complete global union.
- **Corrupt or poisoned tenant buckets**: if any versioned or non-`all` legacy tenant bucket is corrupt or contains foreign/non-canonical rows, the rebuild refuses to copy or wipe it, clears any partial global bucket, and leaves that tenant unavailable until repopulated through the supported write endpoint.

## Rollback constraints

- **Keep unsafe legacy reads disabled.** Never roll back `Admin.Server` / `Admin.Server.Host` to a build that reads unversioned `:all` buckets while literal tenant `all` can exist. If an Admin rollback is unavoidable during an incident, keep the storage read routes blocked at ingress until a versioned reader build is restored.
- **Writer rollback safety.** Rolling back `Hexalith.EventStore` writers causes old replicas to write only legacy unversioned keys; versioned `v3`/`v2` keys remain isolated from legacy overwrites, and versioned readers never fall back to those legacy keys.
- **Recovery after writer rollback.** Re-deploy the versioned `Hexalith.EventStore` writers, ensure all old writers are stopped, and re-run `IAdminStorageIndexRebuilder.RebuildAsync` with `ForceRestart = true` to recompute exact versioned tenant and global indexes from authoritative actor and watermark state.
