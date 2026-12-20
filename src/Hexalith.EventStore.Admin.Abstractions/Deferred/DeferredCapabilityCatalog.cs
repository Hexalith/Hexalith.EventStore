namespace Hexalith.EventStore.Admin.Abstractions.Deferred;

/// <summary>
/// Closed single source of truth for deferred, conditionally deferred, planning-only,
/// and adjacent implemented Admin capabilities across Server, UI, CLI, MCP, and tests.
/// </summary>
public static class DeferredCapabilityCatalog {
    /// <summary>Capability ID for deferred tenant backup creation.</summary>
    public const string BackupCreate = "backup-create";

    /// <summary>Capability ID for deferred backup validation.</summary>
    public const string BackupValidate = "backup-validate";

    /// <summary>Capability ID for deferred backup restore.</summary>
    public const string BackupRestore = "backup-restore";

    /// <summary>Capability ID for deferred CLI backup list stub subcommand.</summary>
    public const string CliBackupList = "cli-backup-list";

    /// <summary>Capability ID for deferred stream import.</summary>
    public const string StreamImport = "stream-import";

    /// <summary>Capability ID for deferred streaming export transport.</summary>
    public const string StreamExportStreaming = "stream-export-streaming";

    /// <summary>Capability ID for deferred storage compaction.</summary>
    public const string CompactionTrigger = "compaction-trigger";

    /// <summary>Capability ID for conditionally disabled DAPR health history.</summary>
    public const string HealthHistory = "health-history";

    /// <summary>Capability ID for preserved Story 22.7c restored-backup admission gate.</summary>
    public const string BackupAdmission = "backup-admission";

    /// <summary>Capability ID for deferred Admin dashboard settings.</summary>
    public const string DashboardSettings = "dashboard-settings";

    /// <summary>Capability ID for implemented bounded stream export.</summary>
    public const string StreamExportBounded = "stream-export-bounded";

    /// <summary>Capability ID for implemented manual aggregate snapshot creation.</summary>
    public const string ManualSnapshot = "manual-snapshot";

    /// <summary>Capability ID for planning-only Story 7.15 (GDPR-1).</summary>
    public const string Gdpr1 = "gdpr-1";

    /// <summary>Capability ID for planning-only Story 7.16 (IAM-1).</summary>
    public const string Iam1 = "iam-1";

    /// <summary>Capability ID for planning-only Story 7.17 (KIT-1).</summary>
    public const string Kit1 = "kit-1";

    /// <summary>Capability ID for planning-only Story 7.18 (REST-GEN-HARDENING).</summary>
    public const string RestGenHardening = "rest-gen-hardening";

    /// <summary>
    /// Legacy deferred UI deep links that must resolve to the read-only <c>/deferred</c> surface.
    /// </summary>
    public static IReadOnlyList<string> LegacyDeferredRoutes { get; } = [
        "/backups/restore",
        "/backups/import",
        "/restore",
        "/import",
        "/backups/create",
        "/backups/validate",
        "/compaction/trigger",
    ];

    /// <summary>
    /// The complete closed matrix of deferred, conditional, planning-only, and adjacent implemented capabilities.
    /// </summary>
    public static IReadOnlyList<DeferredCapabilityEntry> Entries { get; } = [
        new(
            CapabilityId: BackupCreate,
            DisplayName: "Create Backup",
            HttpMethod: "POST",
            ServerRoute: "/api/v1/admin/backups/{tenantId}",
            ControllerAction: "AdminBackupsController.TriggerBackup",
            RequiredPolicy: "AdminFull",
            UiControl: "Create Backup button and dialog",
            CanonicalDestination: "/backups",
            UiDisposition: DeferredUiDisposition.Hidden,
            ServerDisposition: DeferredServerDisposition.NotImplemented501,
            ReasonCode: AdminDeferredOperationProblem.ReasonCodeOperationDeferred,
            TrackingArtifact: "NFR15",
            TrackingStory: "7.22",
            Summary: "Tenant backup execution requires an approved backup engine and manifest contract."),
        new(
            CapabilityId: BackupValidate,
            DisplayName: "Validate Backup",
            HttpMethod: "POST",
            ServerRoute: "/api/v1/admin/backups/{backupId}/validate",
            ControllerAction: "AdminBackupsController.ValidateBackup",
            RequiredPolicy: "AdminFull",
            UiControl: "Validate backup button and dialog",
            CanonicalDestination: "/backups",
            UiDisposition: DeferredUiDisposition.Hidden,
            ServerDisposition: DeferredServerDisposition.NotImplemented501,
            ReasonCode: AdminDeferredOperationProblem.ReasonCodeOperationDeferred,
            TrackingArtifact: "NFR15",
            TrackingStory: "7.22",
            Summary: "Backup integrity validation requires an approved backup manifest and verification model."),
        new(
            CapabilityId: BackupRestore,
            DisplayName: "Restore from Backup",
            HttpMethod: "POST",
            ServerRoute: "/api/v1/admin/backups/{backupId}/restore",
            ControllerAction: "AdminBackupsController.TriggerRestore",
            RequiredPolicy: "AdminFull",
            UiControl: "Restore button, acknowledgement workflow, and dialog",
            CanonicalDestination: "/backups",
            UiDisposition: DeferredUiDisposition.Hidden,
            ServerDisposition: DeferredServerDisposition.NotImplemented501,
            ReasonCode: AdminDeferredOperationProblem.ReasonCodeOperationDeferred,
            TrackingArtifact: "NFR15",
            TrackingStory: "7.22",
            Summary: "Backup restore requires a qualified restore namespace, idempotency, tenant isolation, and audit model."),
        new(
            CapabilityId: StreamImport,
            DisplayName: "Import Stream",
            HttpMethod: "POST",
            ServerRoute: "/api/v1/admin/backups/import-stream",
            ControllerAction: "AdminBackupsController.ImportStream",
            RequiredPolicy: "AdminFull",
            UiControl: "Import Stream button, file picker, and dialog",
            CanonicalDestination: "/backups",
            UiDisposition: DeferredUiDisposition.Hidden,
            ServerDisposition: DeferredServerDisposition.NotImplemented501,
            ReasonCode: AdminDeferredOperationProblem.ReasonCodeOperationDeferred,
            TrackingArtifact: "NFR15",
            TrackingStory: "7.22",
            Summary: "Stream import requires approved payload validation, idempotency, target namespace, and audit guarantees."),
        new(
            CapabilityId: CliBackupList,
            DisplayName: "CLI Backup List",
            HttpMethod: null,
            ServerRoute: null,
            ControllerAction: null,
            RequiredPolicy: "AdminReadOnly",
            UiControl: "eventstore-admin backup list stub command",
            CanonicalDestination: "/deferred",
            UiDisposition: DeferredUiDisposition.ReadOnly,
            ServerDisposition: DeferredServerDisposition.NoServerRoute,
            ReasonCode: AdminDeferredOperationProblem.ReasonCodeOperationDeferred,
            TrackingArtifact: "AD-35 / NFR15",
            TrackingStory: "7.22",
            Summary: "CLI backup list subcommand is unavailable in this release while read-only backup history is served via Admin.Server GET /api/v1/admin/backups."),
        new(
            CapabilityId: StreamExportStreaming,
            DisplayName: "Streaming Export Transport",
            HttpMethod: null,
            ServerRoute: null,
            ControllerAction: null,
            RequiredPolicy: "AdminFull",
            UiControl: "Read-only Deferred & Backlog entry",
            CanonicalDestination: "/deferred",
            UiDisposition: DeferredUiDisposition.ReadOnly,
            ServerDisposition: DeferredServerDisposition.NoServerRoute,
            ReasonCode: AdminDeferredOperationProblem.ReasonCodeOperationDeferred,
            TrackingArtifact: "FR34 / BACKLOG-STREAMING-EXPORT",
            TrackingStory: "BACKLOG-STREAMING-EXPORT",
            Summary: "Unbounded streaming export transport is deferred; bounded stream export remains available on /backups."),
        new(
            CapabilityId: CompactionTrigger,
            DisplayName: "Storage Compaction",
            HttpMethod: "POST",
            ServerRoute: "/api/v1/admin/storage/{tenantId}/compact",
            ControllerAction: "AdminStorageController.TriggerCompaction",
            RequiredPolicy: "AdminOperator",
            UiControl: "Compaction trigger action and Storage compaction link",
            CanonicalDestination: "/compaction",
            UiDisposition: DeferredUiDisposition.Hidden,
            ServerDisposition: DeferredServerDisposition.NotImplemented501,
            ReasonCode: AdminDeferredOperationProblem.ReasonCodeOperationDeferred,
            TrackingArtifact: "NFR15 / BACKLOG-COMPACTION",
            TrackingStory: "BACKLOG-COMPACTION",
            Summary: "EventStore write-once event keys require an approved non-destructive compaction model."),
        new(
            CapabilityId: HealthHistory,
            DisplayName: "DAPR Health History (When Disabled)",
            HttpMethod: "GET",
            ServerRoute: "/api/v1/admin/health/dapr/history",
            ControllerAction: "AdminHealthController.GetComponentHealthHistoryAsync",
            RequiredPolicy: "AdminReadOnly",
            UiControl: "Read-only unavailable banner when HealthHistoryEnabled is false",
            CanonicalDestination: "/dapr/health-history",
            UiDisposition: DeferredUiDisposition.ReadOnly,
            ServerDisposition: DeferredServerDisposition.ConditionalNotImplemented501,
            ReasonCode: AdminDeferredOperationProblem.ReasonCodeHealthHistoryDisabled,
            TrackingArtifact: "FR34 / NFR15",
            TrackingStory: "7.19",
            Summary: "Returns typed HTTP 501 when AdminServer:HealthHistoryEnabled is disabled."),
        new(
            CapabilityId: BackupAdmission,
            DisplayName: "Restored-Backup Admission Gate",
            HttpMethod: "POST",
            ServerRoute: "/api/v1/admin/backups/admissions",
            ControllerAction: "AdminBackupsController.SubmitAdmission",
            RequiredPolicy: "AdminFull",
            UiControl: "Read-only Deferred & Backlog entry",
            CanonicalDestination: "/deferred",
            UiDisposition: DeferredUiDisposition.ReadOnly,
            ServerDisposition: DeferredServerDisposition.DeferredValidation503,
            ReasonCode: "deferred-validation",
            TrackingArtifact: "Story 22.7c",
            TrackingStory: "22.7c",
            Summary: "Preserved fail-closed admission seam returning HTTP 503 DeferredValidation until backup validation lands."),
        new(
            CapabilityId: DashboardSettings,
            DisplayName: "Admin Dashboard Settings",
            HttpMethod: null,
            ServerRoute: null,
            ControllerAction: null,
            RequiredPolicy: "AdminFull",
            UiControl: "Read-only Settings notice",
            CanonicalDestination: "/settings",
            UiDisposition: DeferredUiDisposition.ReadOnly,
            ServerDisposition: DeferredServerDisposition.NoServerRoute,
            ReasonCode: AdminDeferredOperationProblem.ReasonCodeOperationDeferred,
            TrackingArtifact: "UX-DR22",
            TrackingStory: "7.20",
            Summary: "Editable Admin dashboard preferences are deferred to the Admin shell and accessibility slice."),
        new(
            CapabilityId: StreamExportBounded,
            DisplayName: "Bounded Stream Export",
            HttpMethod: "POST",
            ServerRoute: "/api/v1/admin/backups/export-stream",
            ControllerAction: "AdminBackupsController.ExportStream",
            RequiredPolicy: "AdminFull",
            UiControl: "Export Stream button and dialog on /backups",
            CanonicalDestination: "/backups",
            UiDisposition: DeferredUiDisposition.Implemented,
            ServerDisposition: DeferredServerDisposition.Implemented,
            ReasonCode: "implemented",
            TrackingArtifact: "FR34",
            TrackingStory: "Implemented",
            Summary: "Implemented bounded JSON and CloudEvents single-stream export."),
        new(
            CapabilityId: ManualSnapshot,
            DisplayName: "Manual Aggregate Snapshot",
            HttpMethod: "POST",
            ServerRoute: "/api/v1/admin/storage/{tenantId}/{domain}/{aggregateId}/snapshot",
            ControllerAction: "AdminStorageController.CreateSnapshot",
            RequiredPolicy: "AdminOperator",
            UiControl: "Snapshot controls on /snapshots",
            CanonicalDestination: "/snapshots",
            UiDisposition: DeferredUiDisposition.Implemented,
            ServerDisposition: DeferredServerDisposition.Implemented,
            ReasonCode: "implemented",
            TrackingArtifact: "FR34",
            TrackingStory: "Implemented",
            Summary: "Implemented manual aggregate snapshot creation and snapshot policy management."),
        new(
            CapabilityId: Gdpr1,
            DisplayName: "GDPR Aggregate Erasure",
            HttpMethod: null,
            ServerRoute: null,
            ControllerAction: null,
            RequiredPolicy: null,
            UiControl: "Read-only Planning-Only Backlog entry on /deferred",
            CanonicalDestination: "/deferred",
            UiDisposition: DeferredUiDisposition.PlanningOnly,
            ServerDisposition: DeferredServerDisposition.NoServerRoute,
            ReasonCode: "planning-only",
            TrackingArtifact: "GDPR-1",
            TrackingStory: "7.15",
            Summary: "Post-MVP multi-facet GDPR aggregate erasure workflow remains planning-only.",
            DependenciesAndRisks: "Dependencies: event identity, snapshot/projection semantics, secret-store key management, and retention/legal policy. Risks: immutability conflict, personal data persisting in snapshots/read models/backups/logs/dead letters, and cross-tenant erasure incidents."),
        new(
            CapabilityId: Iam1,
            DisplayName: "Admin Interactive OIDC Login",
            HttpMethod: null,
            ServerRoute: null,
            ControllerAction: null,
            RequiredPolicy: null,
            UiControl: "Read-only Planning-Only Backlog entry on /deferred",
            CanonicalDestination: "/deferred",
            UiDisposition: DeferredUiDisposition.PlanningOnly,
            ServerDisposition: DeferredServerDisposition.NoServerRoute,
            ReasonCode: "planning-only",
            TrackingArtifact: "IAM-1",
            TrackingStory: "7.16",
            Summary: "Interactive human OIDC login for Admin UI hosts remains planning-only.",
            DependenciesAndRisks: "Dependencies: Story 5.3 production auth guards, Story 7.2 claims normalization, Story 7.3 audit, and IdP callback decisions. Risks: blurred service vs user identity, missing tenant/permission normalization, and denied-state disclosure."),
        new(
            CapabilityId: Kit1,
            DisplayName: "Aggregate Test Kit",
            HttpMethod: null,
            ServerRoute: null,
            ControllerAction: null,
            RequiredPolicy: null,
            UiControl: "Read-only Planning-Only Backlog entry on /deferred",
            CanonicalDestination: "/deferred",
            UiDisposition: DeferredUiDisposition.PlanningOnly,
            ServerDisposition: DeferredServerDisposition.NoServerRoute,
            ReasonCode: "planning-only",
            TrackingArtifact: "KIT-1",
            TrackingStory: "7.17",
            Summary: "Aggregate test kit backlog artifact remains planning-only.",
            DependenciesAndRisks: "Dependencies: stable domain-service SDK contracts, testing package split, and event versioning/upcasting decisions. Risks: bypassing platform identity/serialization rules, pulling Server internals into lightweight test packages, and obscuring domain invariants."),
        new(
            CapabilityId: RestGenHardening,
            DisplayName: "REST Generator Hardening",
            HttpMethod: null,
            ServerRoute: null,
            ControllerAction: null,
            RequiredPolicy: null,
            UiControl: "Read-only Planning-Only Backlog entry on /deferred",
            CanonicalDestination: "/deferred",
            UiDisposition: DeferredUiDisposition.PlanningOnly,
            ServerDisposition: DeferredServerDisposition.NoServerRoute,
            ReasonCode: "planning-only",
            TrackingArtifact: "REST-GEN-HARDENING",
            TrackingStory: "7.18",
            Summary: "REST generator hardening backlog artifact remains planning-only.",
            DependenciesAndRisks: "Dependencies: Epic D/Epic 2 retro findings, Story 1.2/2.11 provenance metadata, and Epic 2 action item 3 status Location policy. Risks: runtime contract failures, stale incremental generation, gateway error divergence, missing 1 MiB limit, and unvalidated tenant route mismatch."),
    ];

    private static readonly Dictionary<string, DeferredCapabilityEntry> _byId =
        Entries.ToDictionary(static entry => entry.CapabilityId, StringComparer.Ordinal);

    /// <summary>
    /// Gets the deferred and conditional operational entries displayed in the Deferred Operations section.
    /// </summary>
    public static IReadOnlyList<DeferredCapabilityEntry> DeferredOperations { get; } =
        Entries.Where(static entry => !entry.IsImplemented && !entry.IsPlanningOnly).ToArray();

    /// <summary>
    /// Gets the planning-only backlog entries (Stories 7.15–7.18).
    /// </summary>
    public static IReadOnlyList<DeferredCapabilityEntry> PlanningOnlyArtifacts { get; } =
        Entries.Where(static entry => entry.IsPlanningOnly).ToArray();

    /// <summary>
    /// Gets the retained server routes that unconditionally return HTTP 501 Not Implemented.
    /// </summary>
    public static IReadOnlyList<DeferredCapabilityEntry> AlwaysDeferredServerEndpoints { get; } =
        Entries.Where(static entry => entry.IsAlwaysDeferred501).ToArray();

    /// <summary>
    /// Gets the adjacent implemented capabilities tracked in the closed matrix.
    /// </summary>
    public static IReadOnlyList<DeferredCapabilityEntry> ImplementedEntries { get; } =
        Entries.Where(static entry => entry.IsImplemented).ToArray();

    /// <summary>
    /// Looks up a catalog entry by capability identifier.
    /// </summary>
    /// <param name="capabilityId">The capability identifier.</param>
    /// <param name="entry">The matching catalog entry, when found.</param>
    /// <returns><see langword="true"/> when the entry exists; otherwise <see langword="false"/>.</returns>
    public static bool TryGet(string? capabilityId, out DeferredCapabilityEntry? entry) {
        if (string.IsNullOrWhiteSpace(capabilityId)) {
            entry = null;
            return false;
        }

        return _byId.TryGetValue(capabilityId, out entry);
    }

    /// <summary>
    /// Returns the required catalog entry for the specified capability identifier.
    /// </summary>
    /// <param name="capabilityId">The capability identifier.</param>
    /// <returns>The matching <see cref="DeferredCapabilityEntry"/>.</returns>
    /// <exception cref="KeyNotFoundException">Thrown when the capability identifier is not in the catalog.</exception>
    public static DeferredCapabilityEntry GetRequired(string capabilityId) {
        ArgumentException.ThrowIfNullOrWhiteSpace(capabilityId);
        return _byId.TryGetValue(capabilityId, out DeferredCapabilityEntry? entry)
            ? entry
            : throw new KeyNotFoundException($"Deferred capability '{capabilityId}' is not defined in {nameof(DeferredCapabilityCatalog)}.");
    }

    /// <summary>
    /// Determines whether the specified capability identifier is an unconditionally deferred 501 server endpoint.
    /// </summary>
    /// <param name="capabilityId">The capability identifier.</param>
    /// <returns><see langword="true"/> when the server endpoint is deferred to HTTP 501; otherwise <see langword="false"/>.</returns>
    public static bool IsDeferredServerEndpoint(string? capabilityId)
        => TryGet(capabilityId, out DeferredCapabilityEntry? entry) && entry!.IsAlwaysDeferred501;

    /// <summary>
    /// Determines whether the given relative or absolute path matches a legacy deferred deep link.
    /// </summary>
    /// <param name="path">The path to evaluate.</param>
    /// <returns><see langword="true"/> when the path is a legacy deferred deep link; otherwise <see langword="false"/>.</returns>
    public static bool IsLegacyDeferredRoute(string? path) {
        if (string.IsNullOrWhiteSpace(path)) {
            return false;
        }

        string normalized = path.Split('?', '#')[0].Trim();
        if (!normalized.StartsWith('/')) {
            normalized = "/" + normalized;
        }

        normalized = normalized.TrimEnd('/');
        return LegacyDeferredRoutes.Any(route => string.Equals(route, normalized, StringComparison.OrdinalIgnoreCase));
    }
}
