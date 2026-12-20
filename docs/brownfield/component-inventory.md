# Component Inventory — Hexalith.EventStore

> UI components, CLI commands, MCP tools, and test/utility components discovered in the scan.
> For library types (aggregates, actors, contracts) see [architecture.md](./architecture.md) and
> [data-models.md](./data-models.md).

## Admin Blazor UI (`src/Hexalith.EventStore.Admin.UI`) — FluentUI

### Pages (24) — grouped

- **Streams & events:** `Streams`, `Events`, `StreamDetail` (timeline, state-at-sequence, diff, causation, correlation)
- **Projections & ops:** `Projections` (status badges, pause/resume/reset), `Snapshots`, `Compaction` (read-only history; trigger deferred), `DeadLetters`
- **Backup & deferred:** `Backups` (read-only history, bounded stream export; create/validate/restore/import deferred), `Deferred` (`/deferred` read-only Deferred & Backlog catalog + legacy deep-link routes)
- **Diagnostics:** `Consistency` (anomalies + severity), `Commands`, `Health`
- **DAPR infra:** `DaprActors`, `DaprComponents`, `DaprPubSub`, `DaprResiliency`, `DaprHealthHistory`, `Services`
- **Admin & routing:** `Tenants` (CRUD + roles), `TypeCatalog`, `Index`, `Settings` (read-only deferred notice), `ModuleRouteRedirect` (non-looping `/event-store-admin/*` compatibility redirects)

### Reusable components (17)

`StreamTimelineGrid`, `EventDetailPanel`, `StateDiffViewer`, `BlameViewer`, `BisectTool`,
`CorrelationTraceMap`, `ProjectionStatusBadge`, `TimelineFilterBar`, `StreamFilterBar`, `ActivityChart`,
`SkeletonCard`, `StatCard`, `EmptyState`, `IssueBanner`, `ConfirmationFacts`, `DeferredOperationBanner`,
`RouteNotFoundState`.

### API clients & services

Typed API clients per controller (`AdminStreamApiClient`, `AdminProjectionApiClient`,
`AdminTenantApiClient`, `AdminBackupApiClient`, `AdminConsistencyApiClient`, `AdminStorageApiClient`,
`AdminCompactionApiClient`, `AdminSnapshotApiClient`, `AdminDeadLetterApiClient`, `AdminDaprApiClient`,
`AdminActorApiClient`, `AdminPubSubApiClient`, `AdminResiliencyApiClient`, `AdminHealthHistoryApiClient`,
`AdminTypeCatalogApiClient`). Auth/services: `TokenAuthenticationStateProvider`,
`AdminApiAuthorizationHandler`, `AdminApiAccessTokenProvider`, `AdminTenantOptionsProvider`
(role-filtered tenant dropdown), `DashboardRefreshService`, `TopologyCacheService`, `ViewportService`,
`AdminUserContext`, `AdminClaimTypes`, `InitiatorFocusService`. Container: `eventstore-admin-ui`.
Destructive confirmations render resource-backed target, impact, and required permission through
`ConfirmationFacts`; cancel, local validation, and denial restore focus through `InitiatorFocusService`.

## Sample Blazor UI (`samples/Hexalith.EventStore.Sample.BlazorUI`)

- Components: `CounterCommandForm`, `CounterValueCard`, `CounterHistoryGrid`.
- Pages demonstrating SignalR refresh patterns: `NotificationPattern`, `SilentReloadPattern`,
  `SelectiveRefreshPattern`, plus `Index`.
- Services: `CounterQueryService` (DAPR queries), `SignalRClientStartup`, `EventStoreApiAccessTokenProvider`.
  Container: `sample-blazor-ui`. See `docs/guides/sample-blazor-ui.md`.

## Admin CLI (`src/Hexalith.EventStore.Admin.Cli`) — `eventstore-admin`

Global options: `--url`, `--token`, `--format` (json/csv/table), `--output`, `--profile`.
Command groups (System.CommandLine):

| Group | Subcommands |
|-------|-------------|
| `health` | default health report, `dapr` |
| `stream` | `list`, `events`, `state`, `diff`, `event`, `causation` |
| `projection` | `list`, `status`, `pause`, `resume`, `reset` |
| `tenant` | `list`, `detail`, `users`, `verify` |
| `snapshot` | `policies`, `create`, `set-policy`, `delete-policy` |
| `backup` | `create`, `restore`, `list` — registered but unavailable in this release; each returns `ExitCodes.Error` without reporting success |
| `config` | `current`, `use`, `completion`, plus `profile add/list/show/remove` |

Output: `IOutputFormatter` (`JsonOutputFormatter`, `TableOutputFormatter`, `SafeOutputValueFormatter`
with credential redaction). Profiles persisted to `.eventstore-admin-profiles.json`. Exit codes:
`0` success, `1` only when a health command reports degraded status, and `2` (`ExitCodes.Error`) for
command failures, including unavailable backup commands. Exit code `1` is not a general failure.
Distributed as a **NuGet tool**. Backup implementation
classes not registered by `BackupCommand.Create` are dormant source, not callable CLI commands.

## Admin MCP (`src/Hexalith.EventStore.Admin.Mcp`) — AI-callable tools

Stdio JSON-RPC 2.0. Env: `EVENTSTORE_ADMIN_URL`, `EVENTSTORE_ADMIN_TOKEN`. Tools auto-discovered via
`[McpServerTool]`:

- **Read-only:** `stream-list`, `stream-events`, `stream-state`, `stream-event-detail`, `stream-diff`,
  `causation-chain`, `projection-list`, `projection-detail`, `health-status`, `health-dapr`, `ping`,
  `consistency-list`, `consistency-detail`, `storage-overview`, `tenant-list`, `tenant-detail`,
  `tenant-users`, `types-list`.
- **Write (exact callable set):** `projection-pause`, `projection-resume`, `projection-reset`,
  `projection-replay`, `consistency-trigger`, `consistency-cancel`, `backup-trigger` (deferred;
  does not prove execution and returns `unavailable` with approved tracking context on both
  `confirm=false` and `confirm=true` without sending an Admin API request). Every implemented write requires valid bounded inputs and
  `confirm=true` before it sends an Admin API request. For valid inputs, an omitted or false
  confirmation returns a non-mutating preview with the target, impact, and required permission;
  invalid inputs return a bounded `invalid-input` result. Neither path sends a request. Projection
  writes and consistency trigger require Operator permission; consistency
  cancel and backup trigger require Admin permission.
- **Session context:** `session-set-context`, `session-get-context`, `session-clear-context`
  (`InvestigationSession` singleton keeps agent investigation scope across calls).

## Domain-service host surface (`src/Hexalith.EventStore.DomainService`)

The **domain-service SDK** a domain module hosts itself with. It builds on the client libraries —
`AddEventStore()` (convention discovery + keyed `IDomainProcessor` registration via `AssemblyScanner` /
`NamingConventionEngine`), `UseEventStore()` (5-layer per-domain config cascade), and `AddServiceDefaults()`
/ `MapDefaultEndpoints()` from `Hexalith.EventStore.ServiceDefaults` — and wraps them in
`AddEventStoreDomainService()` / `UseEventStoreDomainService()` / `MapEventStoreDomainService()`, which
reduce the host to ~2 lines and map `/`, `/process`, `/replay-state`, `/query`, `/project`, and
`/admin/operational-index-metadata`. A domain module references **only** this SDK
(Client/ServiceDefaults/Contracts flow transitively) and implements `IDomainQueryHandler` /
`IDomainProjectionHandler` instead of hand-mapping canonical endpoints. The initialized Tenants host keeps a
documented transitional `/project` pre-map for persisted multi-read-model projection behavior. The SDK and
ServiceDefaults are part of the manifest-driven NuGet package set in `tools/release-packages.json`.

## Testing components (`src/Hexalith.EventStore.Testing`)

- **Builders:** `AggregateIdentityBuilder`, `CommandEnvelopeBuilder`, `EventEnvelopeBuilder`,
  `StreamReadPageBuilder`, `EventStoreGatewayExceptionBuilder`, `CryptoShreddingWorkflowBuilder`,
  `RestoredBackupAdmissionBuilder`.
- **Fakes:** `FakeEventStoreGatewayClient`, `FakeEventPublisher`, `FakeEventPersister`,
  `FakeEventStreamReader`, `FakeSnapshotManager`, `FakeDomainServiceInvoker`, `FakeCommandRouter`,
  `FakeAggregateActor`, `FakeProjectionActor`, `FakeProjectionWriteActor`, `FakeRbacValidatorActor`,
  `FakeTenantValidatorActor`, `FakeETagActor`, `FakeActorStateMachine`, `FakeDeadLetterPublisher`,
  `FakeUnreadableProtectionService`.
- **In-memory stores:** `InMemoryStateManager` (DAPR turn-based semantics), `InMemoryCommandStatusStore`,
  `InMemoryCommandArchiveStore`.
- **Assertions:** `EventSequenceAssertions.ShouldHaveSequentialNumbers()`,
  `StorageKeyIsolationAssertions` (`AssertKeyBelongsToTenant`, `AssertKeysDisjoint`, `AssertEventStreamKey`),
  `EventEnvelopeAssertions`, `DomainResultAssertions`.
- **Compliance:** `TerminatableComplianceAssertions.AssertTerminatableCompliance<TState>()`.
- **HTTP mocks:** `MockHttpMessageHandler`, `QueuedMockHttpMessageHandler`.
- **Constants:** `TestDataConstants` (`TenantId="test-tenant"`, `Domain="counter"`, etc.).
