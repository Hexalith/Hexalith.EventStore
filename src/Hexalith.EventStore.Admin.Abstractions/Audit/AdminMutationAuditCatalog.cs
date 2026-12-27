namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// Closed single source of truth classifying every Admin.Server controller action,
/// background continuation, background collector, and deferred settings capability for Story 7.3.
/// </summary>
public static class AdminMutationAuditCatalog {
    /// <summary>Shared audit integration point name for all implemented state-mutating Admin actions.</summary>
    public const string SharedCoordinatorIntegrationPoint = "AdminMutationAuditCoordinator";

    // ---- Canonical State-Mutating Action Names (21) ----

    /// <summary>Canonical action name for pausing a projection.</summary>
    public const string ProjectionsPause = "projections.pause";

    /// <summary>Canonical action name for resuming a projection.</summary>
    public const string ProjectionsResume = "projections.resume";

    /// <summary>Canonical action name for resetting a projection.</summary>
    public const string ProjectionsReset = "projections.reset";

    /// <summary>Canonical action name for replaying a projection range.</summary>
    public const string ProjectionsReplay = "projections.replay";

    /// <summary>Canonical action name for creating a manual aggregate snapshot.</summary>
    public const string StorageSnapshotCreate = "storage.snapshot.create";

    /// <summary>Canonical action name for setting an automatic snapshot policy.</summary>
    public const string StorageSnapshotPolicySet = "storage.snapshot-policy.set";

    /// <summary>Canonical action name for deleting an automatic snapshot policy.</summary>
    public const string StorageSnapshotPolicyDelete = "storage.snapshot-policy.delete";

    /// <summary>Canonical action name for retrying dead-letter messages.</summary>
    public const string DeadLettersRetry = "dead-letters.retry";

    /// <summary>Canonical action name for skipping dead-letter messages.</summary>
    public const string DeadLettersSkip = "dead-letters.skip";

    /// <summary>Canonical action name for archiving dead-letter messages.</summary>
    public const string DeadLettersArchive = "dead-letters.archive";

    /// <summary>Canonical action name for creating a tenant.</summary>
    public const string TenantsCreate = "tenants.create";

    /// <summary>Canonical action name for disabling a tenant.</summary>
    public const string TenantsDisable = "tenants.disable";

    /// <summary>Canonical action name for enabling a tenant.</summary>
    public const string TenantsEnable = "tenants.enable";

    /// <summary>Canonical action name for adding a user to a tenant.</summary>
    public const string TenantsUserAdd = "tenants.user.add";

    /// <summary>Canonical action name for removing a user from a tenant.</summary>
    public const string TenantsUserRemove = "tenants.user.remove";

    /// <summary>Canonical action name for changing a user's role in a tenant.</summary>
    public const string TenantsUserChangeRole = "tenants.user.change-role";

    /// <summary>Canonical action name for triggering a consistency check.</summary>
    public const string ConsistencyCheckTrigger = "consistency.check.trigger";

    /// <summary>Canonical action name for cancelling a consistency check.</summary>
    public const string ConsistencyCheckCancel = "consistency.check.cancel";

    /// <summary>Canonical action name for submitting a restored-backup admission record.</summary>
    public const string BackupsAdmissionSubmit = "backups.admission.submit";

    /// <summary>Canonical action name for submitting an operator decision on a restored-backup admission.</summary>
    public const string BackupsAdmissionDecision = "backups.admission.decision";

    /// <summary>Canonical action name for submitting a crypto-shredding workflow request.</summary>
    public const string BackupsCryptoShreddingSubmit = "backups.crypto-shredding.submit";

    /// <summary>
    /// Complete closed classification matrix covering every Admin.Server HTTP action,
    /// background continuation, background collector, and deferred no-route surface.
    /// </summary>
    public static IReadOnlyList<AdminMutationAuditCatalogEntry> Entries { get; } = [
        // ---- Implemented State-Mutating Operations (21) ----
        new(ProjectionsPause, AdminAuditOperationKind.StateMutating, "AdminProjectionsController", "PauseProjection", "POST",
            "/api/v1/admin/projections/{tenantId}/{projectionName}/pause", AdminAuditScopeKind.Tenant,
            "projection:{projectionName}", "AdminOperator (command:replay)", "IProjectionCommandService -> EventStore",
            "EventStore projection rebuild checkpoint", SharedCoordinatorIntegrationPoint),
        new(ProjectionsResume, AdminAuditOperationKind.StateMutating, "AdminProjectionsController", "ResumeProjection", "POST",
            "/api/v1/admin/projections/{tenantId}/{projectionName}/resume", AdminAuditScopeKind.Tenant,
            "projection:{projectionName}", "AdminOperator (command:replay)", "IProjectionCommandService -> EventStore",
            "EventStore projection rebuild checkpoint", SharedCoordinatorIntegrationPoint),
        new(ProjectionsReset, AdminAuditOperationKind.StateMutating, "AdminProjectionsController", "ResetProjection", "POST",
            "/api/v1/admin/projections/{tenantId}/{projectionName}/reset", AdminAuditScopeKind.Tenant,
            "projection:{projectionName}", "AdminOperator (command:replay)", "IProjectionCommandService -> EventStore",
            "EventStore projection rebuild checkpoint", SharedCoordinatorIntegrationPoint),
        new(ProjectionsReplay, AdminAuditOperationKind.StateMutating, "AdminProjectionsController", "ReplayProjection", "POST",
            "/api/v1/admin/projections/{tenantId}/{projectionName}/replay", AdminAuditScopeKind.Tenant,
            "projection:{projectionName}", "AdminOperator (command:replay)", "IProjectionCommandService -> EventStore",
            "EventStore projection rebuild checkpoint", SharedCoordinatorIntegrationPoint),

        new(StorageSnapshotCreate, AdminAuditOperationKind.StateMutating, "AdminStorageController", "CreateSnapshot", "POST",
            "/api/v1/admin/storage/{tenantId}/{domain}/{aggregateId}/snapshot", AdminAuditScopeKind.Tenant,
            "stream:{domain}/{aggregateId}", "AdminOperator (command:replay)", "IStorageCommandService -> EventStore",
            "EventStore snapshot job index", SharedCoordinatorIntegrationPoint),
        new(StorageSnapshotPolicySet, AdminAuditOperationKind.StateMutating, "AdminStorageController", "SetSnapshotPolicy", "PUT",
            "/api/v1/admin/storage/{tenantId}/{domain}/{aggregateType}/snapshot-policy", AdminAuditScopeKind.Tenant,
            "snapshot-policy:{domain}/{aggregateType}", "AdminOperator (command:replay)", "IStorageCommandService -> EventStore",
            "EventStore snapshot policy index", SharedCoordinatorIntegrationPoint),
        new(StorageSnapshotPolicyDelete, AdminAuditOperationKind.StateMutating, "AdminStorageController", "DeleteSnapshotPolicy", "DELETE",
            "/api/v1/admin/storage/{tenantId}/{domain}/{aggregateType}/snapshot-policy", AdminAuditScopeKind.Tenant,
            "snapshot-policy:{domain}/{aggregateType}", "AdminOperator (command:replay)", "IStorageCommandService -> EventStore",
            "EventStore snapshot policy index", SharedCoordinatorIntegrationPoint),

        new(DeadLettersRetry, AdminAuditOperationKind.StateMutating, "AdminDeadLettersController", "RetryDeadLetters", "POST",
            "/api/v1/admin/dead-letters/{tenantId}/retry", AdminAuditScopeKind.Tenant,
            "dead-letters:count={count}", "AdminOperator (command:replay)", "IDeadLetterCommandService -> Operations",
            "Operations DeadLetterDrainActor action evidence", SharedCoordinatorIntegrationPoint),
        new(DeadLettersSkip, AdminAuditOperationKind.StateMutating, "AdminDeadLettersController", "SkipDeadLetters", "POST",
            "/api/v1/admin/dead-letters/{tenantId}/skip", AdminAuditScopeKind.Tenant,
            "dead-letters:count={count}", "AdminOperator (command:replay)", "IDeadLetterCommandService -> Operations",
            "Operations DeadLetterDrainActor action evidence", SharedCoordinatorIntegrationPoint),
        new(DeadLettersArchive, AdminAuditOperationKind.StateMutating, "AdminDeadLettersController", "ArchiveDeadLetters", "POST",
            "/api/v1/admin/dead-letters/{tenantId}/archive", AdminAuditScopeKind.Tenant,
            "dead-letters:count={count}", "AdminOperator (command:replay)", "IDeadLetterCommandService -> Operations",
            "Operations DeadLetterDrainActor action evidence", SharedCoordinatorIntegrationPoint),

        new(TenantsCreate, AdminAuditOperationKind.StateMutating, "AdminTenantsController", "CreateTenantAsync", "POST",
            "/api/v1/admin/tenants", AdminAuditScopeKind.Tenant,
            "tenant:{tenantId}", "AdminFull (global_admin)", "ITenantCommandService -> EventStore",
            "EventStore command status store", SharedCoordinatorIntegrationPoint),
        new(TenantsDisable, AdminAuditOperationKind.StateMutating, "AdminTenantsController", "DisableTenantAsync", "POST",
            "/api/v1/admin/tenants/{tenantId}/disable", AdminAuditScopeKind.Tenant,
            "tenant:{tenantId}", "AdminFull (global_admin)", "ITenantCommandService -> EventStore",
            "EventStore command status store", SharedCoordinatorIntegrationPoint),
        new(TenantsEnable, AdminAuditOperationKind.StateMutating, "AdminTenantsController", "EnableTenantAsync", "POST",
            "/api/v1/admin/tenants/{tenantId}/enable", AdminAuditScopeKind.Tenant,
            "tenant:{tenantId}", "AdminFull (global_admin)", "ITenantCommandService -> EventStore",
            "EventStore command status store", SharedCoordinatorIntegrationPoint),
        new(TenantsUserAdd, AdminAuditOperationKind.StateMutating, "AdminTenantsController", "AddUserToTenantAsync", "POST",
            "/api/v1/admin/tenants/{tenantId}/users", AdminAuditScopeKind.Tenant,
            "tenant-user:{tenantId}/role:{role}", "AdminFull (global_admin)", "ITenantCommandService -> EventStore",
            "EventStore command status store", SharedCoordinatorIntegrationPoint),
        new(TenantsUserRemove, AdminAuditOperationKind.StateMutating, "AdminTenantsController", "RemoveUserFromTenantAsync", "POST",
            "/api/v1/admin/tenants/{tenantId}/remove-user", AdminAuditScopeKind.Tenant,
            "tenant-user:{tenantId}/remove", "AdminFull (global_admin)", "ITenantCommandService -> EventStore",
            "EventStore command status store", SharedCoordinatorIntegrationPoint),
        new(TenantsUserChangeRole, AdminAuditOperationKind.StateMutating, "AdminTenantsController", "ChangeUserRoleAsync", "POST",
            "/api/v1/admin/tenants/{tenantId}/change-role", AdminAuditScopeKind.Tenant,
            "tenant-user:{tenantId}/role:{newRole}", "AdminFull (global_admin)", "ITenantCommandService -> EventStore",
            "EventStore command status store", SharedCoordinatorIntegrationPoint),

        new(ConsistencyCheckTrigger, AdminAuditOperationKind.StateMutating, "AdminConsistencyController", "TriggerCheck", "POST",
            "/api/v1/admin/consistency/checks", AdminAuditScopeKind.Tenant,
            "consistency-check:{domain}", "AdminOperator (command:replay)", "IConsistencyCommandService -> Admin.Server",
            "Admin consistency check state store", SharedCoordinatorIntegrationPoint),
        new(ConsistencyCheckCancel, AdminAuditOperationKind.StateMutating, "AdminConsistencyController", "CancelCheck", "POST",
            "/api/v1/admin/consistency/checks/{checkId}/cancel", AdminAuditScopeKind.Global,
            "consistency-check:{checkId}", "AdminFull (global_admin)", "IConsistencyCommandService -> Admin.Server",
            "Admin consistency check state store", SharedCoordinatorIntegrationPoint),

        new(BackupsAdmissionSubmit, AdminAuditOperationKind.StateMutating, "AdminBackupsController", "SubmitAdmission", "POST",
            "/api/v1/admin/backups/admissions", AdminAuditScopeKind.Tenant,
            "admission:{admissionId}", "AdminFull (global_admin)", "IBackupCommandService -> Admin.Server",
            "Admin restore-admission state store", SharedCoordinatorIntegrationPoint),
        new(BackupsAdmissionDecision, AdminAuditOperationKind.StateMutating, "AdminBackupsController", "SubmitAdmissionDecision", "POST",
            "/api/v1/admin/backups/admissions/{tenantId}/{admissionId}/decision", AdminAuditScopeKind.Tenant,
            "admission:{admissionId}/decision:{decision}", "AdminFull (global_admin)", "IBackupCommandService -> Admin.Server",
            "Admin restore-admission state store", SharedCoordinatorIntegrationPoint),
        new(BackupsCryptoShreddingSubmit, AdminAuditOperationKind.StateMutating, "AdminBackupsController", "SubmitCryptoShreddingWorkflow", "POST",
            "/api/v1/admin/backups/crypto-shredding/workflows", AdminAuditScopeKind.Tenant,
            "crypto-shredding:{workflowId}", "AdminFull (global_admin)", "IBackupCommandService -> Admin.Server",
            "Admin crypto-shredding workflow state store", SharedCoordinatorIntegrationPoint),

        // ---- Unconditionally Deferred 501 Routes (5) — Zero Mutation Audit Admitted (NFR15) ----
        new("backups.create.deferred", AdminAuditOperationKind.Deferred501, "AdminBackupsController", "TriggerBackup", "POST",
            "/api/v1/admin/backups/{tenantId}", AdminAuditScopeKind.Tenant,
            "backup-deferred:{tenantId}", "AdminFull (global_admin)", "None (Deferred501)", "None", "None (Deferred501 - NFR15)"),
        new("backups.validate.deferred", AdminAuditOperationKind.Deferred501, "AdminBackupsController", "ValidateBackup", "POST",
            "/api/v1/admin/backups/{backupId}/validate", AdminAuditScopeKind.Tenant,
            "backup-deferred:{backupId}", "AdminFull (global_admin)", "None (Deferred501)", "None", "None (Deferred501 - NFR15)"),
        new("backups.restore.deferred", AdminAuditOperationKind.Deferred501, "AdminBackupsController", "TriggerRestore", "POST",
            "/api/v1/admin/backups/{backupId}/restore", AdminAuditScopeKind.Tenant,
            "backup-deferred:{backupId}", "AdminFull (global_admin)", "None (Deferred501)", "None", "None (Deferred501 - NFR15)"),
        new("backups.import-stream.deferred", AdminAuditOperationKind.Deferred501, "AdminBackupsController", "ImportStream", "POST",
            "/api/v1/admin/backups/import-stream", AdminAuditScopeKind.Tenant,
            "stream-import-deferred", "AdminFull (global_admin)", "None (Deferred501)", "None", "None (Deferred501 - NFR15)"),
        new("storage.compact.deferred", AdminAuditOperationKind.Deferred501, "AdminStorageController", "TriggerCompaction", "POST",
            "/api/v1/admin/storage/{tenantId}/compact", AdminAuditScopeKind.Tenant,
            "compaction-deferred:{tenantId}", "AdminOperator (command:replay)", "None (Deferred501)", "None", "None (Deferred501 - NFR15)"),

        // ---- Read-Only Operations (46, including dry-run SandboxCommand, bounded ExportStream, and AdminAuditController) ----
        new("types.events.list", AdminAuditOperationKind.ReadOnly, "AdminTypeCatalogController", "ListEventTypes", "GET",
            "/api/v1/admin/types/events", AdminAuditScopeKind.Global, "type-catalog:events", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("types.commands.list", AdminAuditOperationKind.ReadOnly, "AdminTypeCatalogController", "ListCommandTypes", "GET",
            "/api/v1/admin/types/commands", AdminAuditScopeKind.Global, "type-catalog:commands", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("types.aggregates.list", AdminAuditOperationKind.ReadOnly, "AdminTypeCatalogController", "ListAggregateTypes", "GET",
            "/api/v1/admin/types/aggregates", AdminAuditScopeKind.Global, "type-catalog:aggregates", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),

        new("streams.bisect.read", AdminAuditOperationKind.ReadOnly, "AdminStreamsController", "BisectAggregateStateAsync", "GET",
            "/api/v1/admin/streams/{tenantId}/{domain}/{aggregateId}/bisect", AdminAuditScopeKind.Tenant, "stream:{domain}/{aggregateId}", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("streams.diff.read", AdminAuditOperationKind.ReadOnly, "AdminStreamsController", "DiffAggregateStateAsync", "GET",
            "/api/v1/admin/streams/{tenantId}/{domain}/{aggregateId}/diff", AdminAuditScopeKind.Tenant, "stream:{domain}/{aggregateId}", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("streams.blame.read", AdminAuditOperationKind.ReadOnly, "AdminStreamsController", "GetAggregateBlameAsync", "GET",
            "/api/v1/admin/streams/{tenantId}/{domain}/{aggregateId}/blame", AdminAuditScopeKind.Tenant, "stream:{domain}/{aggregateId}", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("streams.state.read", AdminAuditOperationKind.ReadOnly, "AdminStreamsController", "GetAggregateStateAsync", "GET",
            "/api/v1/admin/streams/{tenantId}/{domain}/{aggregateId}/state", AdminAuditScopeKind.Tenant, "stream:{domain}/{aggregateId}", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("streams.event.read", AdminAuditOperationKind.ReadOnly, "AdminStreamsController", "GetEventDetailAsync", "GET",
            "/api/v1/admin/streams/{tenantId}/{domain}/{aggregateId}/events/{sequenceNumber}", AdminAuditScopeKind.Tenant, "stream:{domain}/{aggregateId}", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("streams.step.read", AdminAuditOperationKind.ReadOnly, "AdminStreamsController", "GetEventStepFrameAsync", "GET",
            "/api/v1/admin/streams/{tenantId}/{domain}/{aggregateId}/step", AdminAuditScopeKind.Tenant, "stream:{domain}/{aggregateId}", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("streams.commands.list", AdminAuditOperationKind.ReadOnly, "AdminStreamsController", "GetRecentCommandsAsync", "GET",
            "/api/v1/admin/streams/commands", AdminAuditScopeKind.Tenant, "streams:commands", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("streams.active.list", AdminAuditOperationKind.ReadOnly, "AdminStreamsController", "GetRecentlyActiveStreamsAsync", "GET",
            "/api/v1/admin/streams/GetRecentlyActiveStreams", AdminAuditScopeKind.Tenant, "streams:active", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("streams.timeline.read", AdminAuditOperationKind.ReadOnly, "AdminStreamsController", "GetStreamTimelineAsync", "GET",
            "/api/v1/admin/streams/{tenantId}/{domain}/{aggregateId}/timeline", AdminAuditScopeKind.Tenant, "stream:{domain}/{aggregateId}", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("streams.sandbox.dry-run", AdminAuditOperationKind.ReadOnly, "AdminStreamsController", "SandboxCommandAsync", "POST",
            "/api/v1/admin/streams/{tenantId}/{domain}/{aggregateId}/sandbox", AdminAuditScopeKind.Tenant, "stream:{domain}/{aggregateId}", "AdminReadOnly (admin:read)", "None (DryRun)", "None", "None (ReadOnly)"),
        new("streams.causation.read", AdminAuditOperationKind.ReadOnly, "AdminStreamsController", "TraceCausationChainAsync", "GET",
            "/api/v1/admin/streams/{tenantId}/{domain}/{aggregateId}/causation", AdminAuditScopeKind.Tenant, "stream:{domain}/{aggregateId}", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),

        new("storage.overview.read", AdminAuditOperationKind.ReadOnly, "AdminStorageController", "GetStorageOverview", "GET",
            "/api/v1/admin/storage/overview", AdminAuditScopeKind.Tenant, "storage:overview", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("storage.hot-streams.read", AdminAuditOperationKind.ReadOnly, "AdminStorageController", "GetHotStreams", "GET",
            "/api/v1/admin/storage/hot-streams", AdminAuditScopeKind.Tenant, "storage:hot-streams", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("storage.snapshot-policies.read", AdminAuditOperationKind.ReadOnly, "AdminStorageController", "GetSnapshotPolicies", "GET",
            "/api/v1/admin/storage/snapshot-policies", AdminAuditScopeKind.Tenant, "storage:snapshot-policies", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("storage.compaction-jobs.read", AdminAuditOperationKind.ReadOnly, "AdminStorageController", "GetCompactionJobs", "GET",
            "/api/v1/admin/storage/compaction-jobs", AdminAuditScopeKind.Tenant, "storage:compaction-jobs", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),

        new("projections.list", AdminAuditOperationKind.ReadOnly, "AdminProjectionsController", "ListProjections", "GET",
            "/api/v1/admin/projections", AdminAuditScopeKind.Tenant, "projections:list", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("projections.detail.read", AdminAuditOperationKind.ReadOnly, "AdminProjectionsController", "GetProjectionDetail", "GET",
            "/api/v1/admin/projections/{tenantId}/{projectionName}", AdminAuditScopeKind.Tenant, "projection:{projectionName}", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),

        new("health.system.read", AdminAuditOperationKind.ReadOnly, "AdminHealthController", "GetSystemHealth", "GET",
            "/api/v1/admin/health", AdminAuditScopeKind.Platform, "health:system", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("health.dapr.read", AdminAuditOperationKind.ReadOnly, "AdminHealthController", "GetDaprComponentStatus", "GET",
            "/api/v1/admin/health/dapr", AdminAuditScopeKind.Global, "health:dapr", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("health.dapr-history.read", AdminAuditOperationKind.ReadOnly, "AdminHealthController", "GetComponentHealthHistoryAsync", "GET",
            "/api/v1/admin/health/dapr/history", AdminAuditScopeKind.Platform, "health:dapr-history", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),

        new("dead-letters.count.read", AdminAuditOperationKind.ReadOnly, "AdminDeadLettersController", "GetDeadLetterCount", "GET",
            "/api/v1/admin/dead-letters/count", AdminAuditScopeKind.Tenant, "dead-letters:count", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("dead-letters.list", AdminAuditOperationKind.ReadOnly, "AdminDeadLettersController", "ListDeadLetters", "GET",
            "/api/v1/admin/dead-letters", AdminAuditScopeKind.Tenant, "dead-letters:list", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),

        new("dapr.components.read", AdminAuditOperationKind.ReadOnly, "AdminDaprController", "GetComponents", "GET",
            "/api/v1/admin/dapr/components", AdminAuditScopeKind.Global, "dapr:components", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("dapr.sidecar.read", AdminAuditOperationKind.ReadOnly, "AdminDaprController", "GetSidecar", "GET",
            "/api/v1/admin/dapr/sidecar", AdminAuditScopeKind.Global, "dapr:sidecar", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("dapr.overview.read", AdminAuditOperationKind.ReadOnly, "AdminDaprController", "GetInfrastructureOverview", "GET",
            "/api/v1/admin/dapr/overview", AdminAuditScopeKind.Global, "dapr:overview", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("dapr.actors.read", AdminAuditOperationKind.ReadOnly, "AdminDaprController", "GetActorRuntimeInfoAsync", "GET",
            "/api/v1/admin/dapr/actors", AdminAuditScopeKind.Global, "dapr:actors", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("dapr.actor-state.read", AdminAuditOperationKind.ReadOnly, "AdminDaprController", "GetActorInstanceStateAsync", "GET",
            "/api/v1/admin/dapr/actors/{actorType}/state", AdminAuditScopeKind.Global, "dapr:actor-state", "AdminFull (global_admin)", "None", "None", "None (ReadOnly)"),
        new("dapr.pubsub.read", AdminAuditOperationKind.ReadOnly, "AdminDaprController", "GetPubSubOverviewAsync", "GET",
            "/api/v1/admin/dapr/pubsub", AdminAuditScopeKind.Global, "dapr:pubsub", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("dapr.resiliency.read", AdminAuditOperationKind.ReadOnly, "AdminDaprController", "GetResiliencySpecAsync", "GET",
            "/api/v1/admin/dapr/resiliency", AdminAuditScopeKind.Global, "dapr:resiliency", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),

        new("consistency.check.read", AdminAuditOperationKind.ReadOnly, "AdminConsistencyController", "GetCheckResult", "GET",
            "/api/v1/admin/consistency/checks/{checkId}", AdminAuditScopeKind.Global, "consistency-check:{checkId}", "AdminFull (global_admin)", "None", "None", "None (ReadOnly)"),
        new("consistency.checks.list", AdminAuditOperationKind.ReadOnly, "AdminConsistencyController", "GetChecks", "GET",
            "/api/v1/admin/consistency/checks", AdminAuditScopeKind.Tenant, "consistency-checks:list", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),

        new("backups.jobs.list", AdminAuditOperationKind.ReadOnly, "AdminBackupsController", "GetBackupJobs", "GET",
            "/api/v1/admin/backups", AdminAuditScopeKind.Tenant, "backups:jobs", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("backups.export-stream.read", AdminAuditOperationKind.ReadOnly, "AdminBackupsController", "ExportStream", "POST",
            "/api/v1/admin/backups/export-stream", AdminAuditScopeKind.Tenant, "stream-export:{domain}/{aggregateId}", "AdminFull (global_admin)", "None (ReadOnlyExport)", "None", "None (ReadOnly)"),
        new("backups.admission.read", AdminAuditOperationKind.ReadOnly, "AdminBackupsController", "GetAdmission", "GET",
            "/api/v1/admin/backups/admissions/{tenantId}/{admissionId}", AdminAuditScopeKind.Tenant, "admission:{admissionId}", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("backups.crypto-shredding.read", AdminAuditOperationKind.ReadOnly, "AdminBackupsController", "GetCryptoShreddingWorkflow", "GET",
            "/api/v1/admin/backups/crypto-shredding/workflows/{tenantId}/{workflowId}", AdminAuditScopeKind.Tenant, "crypto-shredding:{workflowId}", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),

        new("traces.correlation.read", AdminAuditOperationKind.ReadOnly, "AdminTracesController", "GetCorrelationTraceMap", "GET",
            "/api/v1/admin/traces/{tenantId}/{correlationId}", AdminAuditScopeKind.Tenant, "trace:{correlationId}", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),

        new("tenants.detail.read", AdminAuditOperationKind.ReadOnly, "AdminTenantsController", "GetTenantDetailAsync", "GET",
            "/api/v1/admin/tenants/{tenantId}", AdminAuditScopeKind.Tenant, "tenant:{tenantId}", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("tenants.users.read", AdminAuditOperationKind.ReadOnly, "AdminTenantsController", "GetTenantUsersAsync", "GET",
            "/api/v1/admin/tenants/{tenantId}/users", AdminAuditScopeKind.Tenant, "tenant-users:{tenantId}", "AdminReadOnly (admin:read)", "None", "None", "None (ReadOnly)"),
        new("tenants.list", AdminAuditOperationKind.ReadOnly, "AdminTenantsController", "ListTenantsAsync", "GET",
            "/api/v1/admin/tenants", AdminAuditScopeKind.Global, "tenants:list", "AdminFull (global_admin)", "None", "None", "None (ReadOnly)"),

        new("audit.records.query", AdminAuditOperationKind.ReadOnly, "AdminAuditController", "QueryAuditRecordsAsync", "GET",
            "/api/v1/admin/audit", AdminAuditScopeKind.Tenant, "audit:query", "AdminReadOnly (admin:read)", "None", "Admin durable audit store", "None (ReadOnly)"),
        new("audit.record.read", AdminAuditOperationKind.ReadOnly, "AdminAuditController", "GetAuditRecordAsync", "GET",
            "/api/v1/admin/audit/{auditId}", AdminAuditScopeKind.Tenant, "audit:{auditId}", "AdminReadOnly (admin:read)", "None", "Admin durable audit store", "None (ReadOnly)"),
        new("audit.operation.read", AdminAuditOperationKind.ReadOnly, "AdminAuditController", "GetAuditRecordByOperationAsync", "GET",
            "/api/v1/admin/audit/operations/{operationId}", AdminAuditScopeKind.Tenant, "audit-operation:{operationId}", "AdminReadOnly (admin:read)", "None", "Admin durable audit store", "None (ReadOnly)"),
        new("audit.records.export", AdminAuditOperationKind.ReadOnly, "AdminAuditController", "ExportAuditRecordsAsync", "GET",
            "/api/v1/admin/audit/export", AdminAuditScopeKind.Tenant, "audit:export", "AdminReadOnly (admin:read)", "None", "Admin durable audit store", "None (ReadOnly)"),

        // ---- Background Continuations, System Collectors, and Deferred No-Route Settings (4) ----
        new("consistency.check.background-scan", AdminAuditOperationKind.BackgroundContinuation, null, null, null, null,
            AdminAuditScopeKind.Tenant, "consistency-check:{checkId}", "System (Bound to parent TriggerCheck audit)",
            "DaprConsistencyCommandService.RunBackgroundScanAsync", "Admin consistency check state store",
            "Reconciled via AdminAuditReconciliationService against Admin consistency check state store"),
        new("audit.reconciliation.background", AdminAuditOperationKind.BackgroundContinuation, null, null, null, null,
            AdminAuditScopeKind.Global, "audit:{auditId}", "System (Internal Reconciliation)",
            "AdminAuditReconciliationService", "Per-owner authoritative business evidence",
            "Advances open Accepted/Pending/Indeterminate records without duplicating mutations"),
        new("health.history.collector", AdminAuditOperationKind.BackgroundSystem, null, null, null, null,
            AdminAuditScopeKind.Platform, "health-history:{yyyyMMdd}", "System (Internal Telemetry)",
            "DaprHealthHistoryCollector", "DAPR metadata and health probes",
            "None (BackgroundSystem - non-operator telemetry)"),
        new("settings.dashboard.update", AdminAuditOperationKind.DeferredNoServerRoute, null, null, null, null,
            AdminAuditScopeKind.Global, "settings:dashboard", "AdminFull (global_admin)",
            "None (Deferred to Story 7.20)", "None", "None (DeferredNoServerRoute - UX-DR22)"),
    ];

    private static readonly Dictionary<string, AdminMutationAuditCatalogEntry> _byActionName =
        Entries.ToDictionary(static entry => entry.ActionName, StringComparer.Ordinal);

    private static readonly Dictionary<(string Controller, string Action), AdminMutationAuditCatalogEntry> _byControllerAction =
        Entries
            .Where(static entry => entry.ControllerType is not null && entry.ControllerAction is not null)
            .ToDictionary(static entry => (entry.ControllerType!, entry.ControllerAction!));

    /// <summary>Gets all implemented state-mutating Admin actions requiring durable preflight and terminal audit.</summary>
    public static IReadOnlyList<AdminMutationAuditCatalogEntry> StateMutatingEntries { get; } =
        Entries.Where(static entry => entry.OperationKind == AdminAuditOperationKind.StateMutating).ToArray();

    /// <summary>Gets all unconditionally deferred HTTP 501 endpoints.</summary>
    public static IReadOnlyList<AdminMutationAuditCatalogEntry> Deferred501Entries { get; } =
        Entries.Where(static entry => entry.OperationKind == AdminAuditOperationKind.Deferred501).ToArray();

    /// <summary>Gets all read-only Admin endpoints.</summary>
    public static IReadOnlyList<AdminMutationAuditCatalogEntry> ReadOnlyEntries { get; } =
        Entries.Where(static entry => entry.OperationKind == AdminAuditOperationKind.ReadOnly).ToArray();

    /// <summary>Gets all non-HTTP background continuations, collectors, and deferred no-route classifications.</summary>
    public static IReadOnlyList<AdminMutationAuditCatalogEntry> NonHttpEntries { get; } =
        Entries.Where(static entry => entry.ControllerType is null).ToArray();

    /// <summary>Gets all HTTP controller entries.</summary>
    public static IReadOnlyList<AdminMutationAuditCatalogEntry> HttpControllerEntries { get; } =
        Entries.Where(static entry => entry.ControllerType is not null && entry.ControllerAction is not null).ToArray();

    /// <summary>Looks up a catalog entry by canonical action name.</summary>
    /// <param name="actionName">The canonical action name.</param>
    /// <param name="entry">The matching catalog entry, when found.</param>
    /// <returns><see langword="true"/> when found; otherwise <see langword="false"/>.</returns>
    public static bool TryGetByActionName(string? actionName, out AdminMutationAuditCatalogEntry? entry) {
        if (string.IsNullOrWhiteSpace(actionName)) {
            entry = null;
            return false;
        }

        return _byActionName.TryGetValue(actionName, out entry);
    }

    /// <summary>Looks up a catalog entry by simple controller type name and action method name.</summary>
    /// <param name="controllerType">The simple controller class name (e.g. <c>AdminProjectionsController</c>).</param>
    /// <param name="controllerAction">The controller method name.</param>
    /// <param name="entry">The matching catalog entry, when found.</param>
    /// <returns><see langword="true"/> when found; otherwise <see langword="false"/>.</returns>
    public static bool TryGetByControllerAction(
        string? controllerType,
        string? controllerAction,
        out AdminMutationAuditCatalogEntry? entry) {
        if (string.IsNullOrWhiteSpace(controllerType) || string.IsNullOrWhiteSpace(controllerAction)) {
            entry = null;
            return false;
        }

        return _byControllerAction.TryGetValue((controllerType, controllerAction), out entry);
    }

    /// <summary>Returns the required catalog entry for a canonical action name.</summary>
    /// <param name="actionName">The canonical action name.</param>
    /// <returns>The matching catalog entry.</returns>
    /// <exception cref="KeyNotFoundException">Thrown when <paramref name="actionName"/> is not registered.</exception>
    public static AdminMutationAuditCatalogEntry GetRequired(string actionName) {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionName);
        return _byActionName.TryGetValue(actionName, out AdminMutationAuditCatalogEntry? entry)
            ? entry
            : throw new KeyNotFoundException($"Admin audit action '{actionName}' is not registered in {nameof(AdminMutationAuditCatalog)}.");
    }

    /// <summary>Determines whether the given controller action is classified as a state-mutating Admin operation.</summary>
    /// <param name="controllerType">The simple controller class name.</param>
    /// <param name="controllerAction">The controller method name.</param>
    /// <returns><see langword="true"/> when the action is state-mutating; otherwise <see langword="false"/>.</returns>
    public static bool IsStateMutating(string? controllerType, string? controllerAction)
        => TryGetByControllerAction(controllerType, controllerAction, out AdminMutationAuditCatalogEntry? entry)
            && entry!.OperationKind == AdminAuditOperationKind.StateMutating;
}
