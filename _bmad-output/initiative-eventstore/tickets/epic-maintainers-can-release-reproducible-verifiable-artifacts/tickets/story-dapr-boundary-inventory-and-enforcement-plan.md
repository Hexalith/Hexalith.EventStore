---
title: 'Dapr Boundary Inventory And Enforcement'
type: feature
ticket: 17
created: '2026-12-06'
status: done
baseline_revision: '39f2053ddfbad43c75ff91c4c387600a43632de1'
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
  - docs/architecture/dapr-infrastructure-exceptions.yaml
  - docs/concepts/dapr-infrastructure-boundary.md
  - tools/release-packages.json
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R1, R2, R10, R11, R19, R22

**Problem:** EventStore lacks its machine-checked AD-34 operation/component inventory (`docs/architecture/dapr-infrastructure-inventory.yaml`), complete actor reader/writer handoff matrix for Stories 5.6, 5.7, and 4.16, synchronized boundary guide/register, and deterministic Contracts packaging guard (`DaprInfrastructureBoundaryTests`) to block prohibited provider coupling, raw HTTP/credential bypasses, and stale or overbroad exceptions.

**Approach:** Publish the Builds-gitlink-bound, profile-keyed Dapr infrastructure and actor reader/writer inventory across the evaluated solution graph (Debug/source and Release/package modes, linked and generated inputs, configuration, and call sites), synchronize `docs/concepts/dapr-infrastructure-boundary.md` and `docs/architecture/dapr-infrastructure-exceptions.yaml`, and enforce the inventory and exception schema with deterministic guard tests and isolated negative/positive fixtures in `Hexalith.EventStore.Contracts.Tests`.

## Boundaries & Constraints

**Always:**
- Bind `docs/architecture/dapr-infrastructure-inventory.yaml` to supported profiles and the exact `references/Hexalith.Builds` gitlink (`e4c75d97deb0a22ea277dcffe4712f65ba62aad0`) so a gitlink change altering a bound version fails the guard until requalified (AD-34).
- Cover the closed solution universe: all 22 `src/`, 6 `samples/`, 41 `tests/`, 1 `perf/`, and 4 `tools/` `.csproj` files (64 in `Hexalith.EventStore.slnx`, 14 release packages in `tools/release-packages.json`), linked `<Compile>` files (including Gateway's 146 linked files and Server's 171 linked `PayloadProtection` files), and `RestApi.Generators` emitted inputs.
- Classify every row into the 7 required buckets: `shipped-runtime`, `public-client-transport`, `telemetry-transport`, `provisioning-orchestration`, `test-tooling-diagnostics`, `accepted-scoped-exception`, or `unresolved`.
- Enumerate every actor-hosting app ID (`eventstore`, `eventstore-operations`, `DomainService` reminder hosts), actor type, `IActorStateManager` path, out-of-band raw HTTP/gRPC/generic-state/direct-Redis actor-state reader/writer, delete/TTL/erasure path, component/target/value-free principal ref, shared reader/default alias, and AppHost vs `deploy/dapr/` discrepancy as unqualified handoff inputs for Stories 5.6, 5.7, and 4.16.
- Explicitly separate what the repository proves today (static evaluated graph, compiled/config/call-site coverage, fixture guard negatives/positives) from what remains Platform-owned qualification or Story 3.21 runtime/broker Phase B evidence.
- Retain zero secret values, keep `conformance_status: partial-unresolved` while unresolved rows exist, keep negative fixtures failing beside positive controls, follow single-type-per-`.cs`-file C# rules, and preserve the uncommitted initiative reconciliation (`initiative-eventstore.md`, `tickets/tickets.toml`).
- Apply the owner's 2026-12-06 `single-maintainer-attested` pin-refresh decision (Option 2) in `docs/architecture/dapr-infrastructure-exceptions.yaml`: update `Microsoft.AspNetCore.SignalR.StackExchangeRedis` `10.0.13 -> 11.0.0` (.NET 11 host alignment) and `Azure.Core` `1.64.0 -> 1.65.0` (Builds catalog bump) while preserving all existing `allowed_paths`, `not_granted` limits, historical SHA-256 digests, non-production boundaries, and unresolved Story 8.6 live-conformance status; enforce one strict `evaluatedVersion == registerPin` rule with no drift carve-out.
- Record verification commands, pass/fail counts, commit SHA, and blockers in this plan (AD-12; never write under `_bmad-output/**/evidence/` or `docs/evidence/`).

**Never:**
- Start or edit scope belonging to Story 5.6 (AppHost parity/Admin repair), Story 5.7 (production component/ACL parity/DB role isolation), Story 3.21 (runtime/broker qualification execution), Story 4.16 (append write-once tests/Path C1 enforcement), Story 7.11 (Redis test-helper repairs), Story 3.18/3.19/7.22, or Story 8.6/8.7/8.12 (Azure/K8s payload custody & activation).
- Qualify rows against a concrete Platform profile, mark append-protection/8.12/8.6/3.21-production rows qualified, or claim whole-runtime conformance while unresolved rows remain.
- Add new or widened accepted exceptions without a separate exact-content owner decision, promote unresolved gaps or synthetic test fixtures into `dapr-infrastructure-exceptions.yaml`, or permit global `tests/` or provider-namespace allowlists.
- Modify other story states, commit, or push.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| R1, R2 | Closed graph & linked/generated inputs | Debug/source + Release/package MSBuild evaluation across `src/`, `samples/`, `tools/`, `tests/`, Gateway linked files, `RestApi.Generators` | Every project, direct/transitive provider edge, linked source, generated host input, and runtime asset maps to an exact inventory row with provenance | Missing row, stale Builds gitlink, or unobserved branch fails guard with exact path and safe reason code |
| R1, R10, R11 | Actor-state reader/writer & alias handoff | 20 actor types (`IActorStateManager`), 5 out-of-band actor-state readers/writers, AppHost + `deploy/dapr/` components/ACLs | Complete unqualified handoff rows for 5.6, 5.7, and 4.16 AC2 (including erasure, delete, TTL, `Admin` `statestore` writes, `keyPrefix`/scope/ACL drift) | Unlisted actor-hosting app, raw/generic actor-state writer, or secret literal fails guard |
| R11, R19, R22 | Exception schema & trigger enforcement | `docs/architecture/dapr-infrastructure-exceptions.yaml` (3 scoped entries) + synthetic validator fixtures | Valid entries pass only for exact operation, path, package/config bounds, owner, decision, evidence, and trigger | Duplicates, unknown fields/dispositions, missing owner/decision/trigger, broadened path, or violated trigger fail deterministically |
| R1, R2, R10, R19 | Isolated negative vs positive fixtures | Direct DB driver, broker/cloud SDK, transitive provider, linked runtime source, generated-host provider, raw provider HTTP, app provider credentials, test-file packed/compiled into runtime, expanded exception path; plus valid Dapr, bounded tooling, synthetic exception positives | Every prohibited negative fails with actionable path/reason code; positive controls pass only their intended scope; synthetic exceptions never enter production register | Any false negative or scope escape fails `DaprInfrastructureBoundaryTests` |
| R10, R11, R22 | Credential & transport boundary | Runtime options, `appsettings*.json`, AppHost/fault-injection switches, SignalR/OTLP/OIDC transports | Provider credentials/direct SDK fallback blocked where Dapr supplies operation; SignalR/OTLP/OIDC explicitly classified; fault injection path-bounded | Leaked provider connection string/endpoint/credential or blanket network exemption fails guard |
| R1, R19, R22 | Unresolved work & analysis limits | Known unresolved gaps (3 audit gaps + 4.16/3.21-prod/8.6/8.12/5.6/5.7) + static analysis boundaries | Inventory, register, and boundary guide agree; `conformance_status` stays `partial-unresolved`; dynamic/reflection/native/external/egress limits stated explicitly | Claiming `conformant` while unresolved rows exist or dropping an owner/story/trigger fails guard |

</frozen-after-approval>

## Code Map

- `docs/architecture/dapr-infrastructure-inventory.yaml` -- **Create**: authoritative AD-34 profile-keyed, Builds-gitlink-bound operation, dependency, and actor reader/writer inventory (consumes 3.21 Phase A unqualified Kafka row and supplies 5.6/5.7/4.16/3.19/7.22 handoffs).
- `docs/architecture/dapr-infrastructure-exceptions.yaml` -- **Update**: finalize schema metadata and record the owner's 2026-12-06 `single-maintainer-attested` pin refresh (`Microsoft.AspNetCore.SignalR.StackExchangeRedis` `10.0.13 -> 11.0.0`, `Azure.Core` `1.64.0 -> 1.65.0`) across the 3 existing scoped decisions (`signalr-replica-distribution`, `payload-production-key-operations`, `postgresql-append-write-once-trigger`) without widening paths, packages, or production/Azure eligibility.
- `docs/concepts/dapr-infrastructure-boundary.md` -- **Update**: synchronize preliminary narrative to reference the published inventory/guard, add the 2026-11-29 `postgresql-append-write-once-trigger` exception, keep the 3 unresolved module gaps + 8.6/8.12/3.21/4.16 limits explicit, and document static analysis limits.
- `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DependencyModeEvaluationTests.cs` & `PackagingRepositoryPaths.cs` -- **Reuse (do not break)**: MSBuild JSON evaluation pattern (`dotnet msbuild -nologo -getProperty:... -getItem:...`) and git/root validation helpers; baseline verified `25/25 PASS`.
- `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DaprInfrastructureBoundaryTests.cs` -- **Create**: deterministic xUnit v3 guard validating inventory completeness, Builds gitlink/version lock, exception register schema/triggers, runtime/linked/generated/config/credential scans, and isolated negative/positive fixtures.
- `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DaprInfrastructureBoundaryEvaluator.cs` (plus small single-type model records as needed, one type per `.cs` file) -- **Create**: pure evaluation/scanning helper consumed by `DaprInfrastructureBoundaryTests.cs`.
- `tests/Hexalith.EventStore.Contracts.Tests/Packaging/Fixtures/DaprBoundary/` -- **Create**: isolated negative/positive `.csproj`/`.cs`/`.yaml`/`appsettings.json` fixture files covering all AC4 scenarios without touching the production register.
- **Evaluated repo inputs (read-only evidence; do not edit):**
  - `Hexalith.EventStore.slnx` (64 projects), `tools/release-packages.json` (14 packable `src/` packages), `Directory.Build.props`, `Directory.Packages.props`, `references/Hexalith.Builds/Props/Directory.Packages.props` (gitlink `e4c75d97deb0a22ea277dcffe4712f65ba62aad0`, Dapr runtime `1.19.2`, SDK/CLI `1.19.1`, Aspire `17.0.1`).
  - Linked/generated boundaries: `src/Hexalith.EventStore.Gateway/Hexalith.EventStore.Gateway.csproj` (146 linked files from `src/Hexalith.EventStore/` incl. `SignalRHub/SignalRServiceCollectionExtensions.cs`), `src/Hexalith.EventStore.Server/Hexalith.EventStore.Server.csproj` (171 linked `PayloadProtection/*.cs`), `src/Hexalith.EventStore.RestApi.Generators/` + `samples/Hexalith.EventStore.Sample.Api` + `Sample.Api.GeneratedCodeQuality`, `tools/ProductionProfileBridge` (39 linked files).
  - Non-Dapr direct package edges (13 total across 74 `.csproj`): `Microsoft.AspNetCore.SignalR.StackExchangeRedis` (`EventStore`, `Gateway`), `StackExchange.Redis` (`Testing.Integration` RP, `IntegrationTests`, `Platform.IntegrationTests`), `Aspire.Hosting.{Redis,Keycloak}` (`Aspire` RP), `Aspire.Hosting.{Azure.AppContainers,Docker,Kubernetes}` (`AppHost`), `Azure.{Core,Identity,Security.KeyVault.Keys}` (`PayloadProtection.AzureKeyVault`, non-packable).
  - Actor hosts (3) & 20 actor types: `eventstore` (`Program.cs:21,87` -> 14 core + 3 opt-in + 1 unregistered actor; `AggregateActor` + helpers `EventPersister`, `EventStreamReader`, `DaprLogicalEventReader`, `DaprProductionLogicalEventReader`, `SnapshotManager`, `ActorStateMachine`, `IdempotencyChecker`, erasure `EraseTrustedEffectEvidenceAsync`), `eventstore-operations` (`DeadLetterDrainActor`), `DomainService` reminder hosts (`ReminderActor`).
  - Out-of-band actor-state readers/writers (5): `Admin.Server/Services/DaprInfrastructureQueryService.cs:601-615` (generic `GetStateAsync` composite actor key) & `:645-655` (raw HTTP `v1.0/actors/.../state`), `DaprConsistencyCommandService.cs:792-796` (generic snapshot probe), `Testing.Integration/Benchmarking/BenchmarkDatasetBuilder.cs:764-837` (raw HTTP `v1.0/actors/.../state` read/write), `Testing.Integration/TestEnvironmentStreamReader.cs:34-78` (direct `StackExchange.Redis` actor-key scan).
  - AppHost & deploy topology (`src/Hexalith.EventStore.AppHost/Program.cs`, `DaprComponents/`, `src/Hexalith.EventStore.Aspire/`, `deploy/dapr/`, `samples/dapr-components/`, `samples/deploy/kubernetes/`): record `pubsub.yaml`/`resiliency.yaml` not loaded by AppHost, `{env:...}` vs OpenBao `secretKeyRef`, `keyPrefix` mismatch (`none` vs default `appid`), `Admin.Server` `statestore` write conflict (`DaprBackupCommandService`, `DaprConsistencyCommandService`, `DaprHealthHistoryCollector`), `configstore` absent component, missing `eventstore-operations`/`tenants` scopes & ACL mismatches, and `PathC1PostgresqlTriggerSql.cs` test fault-injection path.
  - `scripts/check-committed-files.sh` -- **Run**: verifies no `evidence/` files or oversized artifacts are staged/tracked.

## Tasks & Acceptance

**Execution:**
- [x] `docs/architecture/dapr-infrastructure-inventory.yaml` -- Create the profile-keyed, Builds-gitlink-bound inventory covering the 74-project universe, all Dapr runtime APIs (state, pub/sub, invocation, secrets, crypto gRPC, bindings, config, metadata/health, raw HTTP/gRPC), all 20 actors + 5 out-of-band actor-state paths, non-Dapr transports/tooling/exceptions/unresolved gaps, 5.6/5.7/4.16/3.21/8.6/8.12 handoff rows, and explicit repository-vs-Platform/3.21 boundaries and static analysis limits -- satisfies AC1, AC2, AC5, AC6 and downstream handoffs.
- [x] `docs/architecture/dapr-infrastructure-exceptions.yaml` & `docs/concepts/dapr-infrastructure-boundary.md` -- Finalize the exception register schema and apply the owner's 2026-12-06 `single-maintainer-attested` pin refresh (`SignalR.StackExchangeRedis 11.0.0`, `Azure.Core 1.65.0`) while preserving all 3 scoped decisions, historical digests, and non-production limits (zero synthetic or broadened entries); synchronize the boundary guide with the inventory, Path C1 exception, unresolved gaps, and static analysis limits -- satisfies AC3 and AC6.
- [x] `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DaprInfrastructureBoundaryEvaluator.cs` (+ single-type model files as needed) -- Implement deterministic MSBuild graph/compiled-input evaluator (reusing `DependencyModeEvaluationTests` JSON pattern), source/config/credential scanner, and YAML inventory/exception validator -- keeps test code modular and single-type-per-file.
- [x] `tests/Hexalith.EventStore.Contracts.Tests/Packaging/Fixtures/DaprBoundary/` -- Add isolated negative fixtures (direct DB driver, broker/cloud SDK, transitive provider, linked runtime source, generated-host provider, raw provider HTTP, app provider credentials, test-file-to-runtime leakage, invalid/stale/overbroad exceptions) and positive controls (valid Dapr, bounded tooling, synthetic accepted exception) -- satisfies AC4.
- [x] `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DaprInfrastructureBoundaryTests.cs` -- Implement xUnit v3 guard tests verifying the live repository against the inventory/register/Builds gitlink in Debug/source and Release/package modes plus all negative/positive fixture matrices -- satisfies AC1–AC6.
- [x] Plan `## Verification` -- Run focused `DaprInfrastructureBoundaryTests`, full `Hexalith.EventStore.Contracts.Tests` executable, and `scripts/check-committed-files.sh`; record exact commands, pass/fail counts, baseline revision, and any remaining blockers in this plan without modifying other story states or committing -- satisfies AD-12 and user verification rules.

**Acceptance Criteria:**
- R1, R2: WHEN the Contracts packaging guard evaluates Debug/source and Release/package graphs, linked `<Compile>` inputs (Gateway, Server, Tools), and `RestApi.Generators` emitted inputs, the system shall verify every project, direct/transitive provider edge, runtime asset, configuration key, and call site maps to an exact row in `docs/architecture/dapr-infrastructure-inventory.yaml` bound to the `references/Hexalith.Builds` gitlink.
- R1, R10, R11: WHEN the inventory is inspected by Stories 5.6, 5.7, and 4.16, the system shall provide complete unqualified rows for every actor-hosting app ID, actor type, `IActorStateManager` path, raw/generic/direct-Redis actor-state reader/writer, erasure/delete/TTL path, component/target/value-free principal ref, shared binding/alias, and AppHost-vs-deploy discrepancy, with zero secret values.
- R11, R19, R22: WHEN `DaprInfrastructureBoundaryTests` validates `docs/architecture/dapr-infrastructure-exceptions.yaml` and synthetic fixtures, the system shall deterministically reject duplicates, unknown fields/dispositions, missing owners/decisions/evidence/triggers, broadened paths, and invalidated triggers while preserving the scoped 2.13, 8.6, and 4.16 Path C1 decisions.
- R1, R2, R10, R19: WHEN `DaprInfrastructureBoundaryTests` evaluates the isolated AC4 fixtures, the system shall fail every prohibited fixture (DB driver, broker/cloud SDK, transitive provider, linked source, generated host, direct provider HTTP, app credentials, test-to-runtime leak, expanded exception path) beside passing positive controls (valid Dapr, bounded tooling, synthetic exception outside production register).
- R10, R11, R22: WHEN runtime options, `appsettings*.json`, and fault-injection/provisioning paths are checked, the system shall prevent application provider credentials and direct SDK/HTTP fallback where Dapr supplies the operation, keep SignalR/OTLP/OIDC explicitly classified, and keep AppHost/fault-injection scoped out of shared clients and generated hosts.
- R1, R19, R22: WHEN the inventory, exception register, and boundary guide are compared, the system shall enforce agreement on evaluated denominator, unresolved owners/stories/triggers (3.21 Phase B, 4.16, 5.6, 5.7, 7.11, 8.6, 8.12), non-conformant status (`partial-unresolved`), and explicit static-analysis limits.

## Implementation Notes

- Published `docs/architecture/dapr-infrastructure-inventory.yaml` bound to `references/Hexalith.Builds` gitlink `e4c75d97deb0a22ea277dcffe4712f65ba62aad0`, enumerating all 74 tracked `.csproj` files (64 in `Hexalith.EventStore.slnx`, 14 release packages in `tools/release-packages.json`), all 13 direct non-Dapr provider/orchestration package edges, all 20 concrete `src/` actor types across 3 actor hosts (`eventstore`, `eventstore-operations`, `DomainService` reminder hosts), all 5 out-of-band actor-state readers/writers, AppHost-vs-`deploy/dapr/` discrepancies, repository-proven vs Platform/Story 3.21 evidence boundaries, and explicit static analysis limits while keeping `conformance_status: partial-unresolved`.
- Updated `docs/architecture/dapr-infrastructure-exceptions.yaml` with finalized schema metadata (`conformance_status: partial-unresolved`, `inventory` link) and the owner's 2026-12-06 `single-maintainer-attested` pin-refresh decision (`Microsoft.AspNetCore.SignalR.StackExchangeRedis` `10.0.13 -> 11.0.0`, `Azure.Core` `1.64.0 -> 1.65.0`), preserving all 3 scoped decisions, historical SHA-256 digests, `allowed_paths`, `not_granted`, and `unresolved: []`.
- Synchronized `docs/concepts/dapr-infrastructure-boundary.md` with the published inventory/guard, the 2026-11-29 Path C1 `postgresql-append-write-once-trigger` exception, the 3 unresolved audit gaps, downstream Story 3.21/4.16/5.6/5.7/7.11/8.6/8.7/8.12 boundaries, and the explicit `## Static Analysis Limits` section.
- Added single-type-per-file evaluator/models (`DaprBoundaryViolation.cs`, `DaprBoundaryEvaluationReport.cs`, `DaprBoundaryProjectEvaluation.cs`, `DaprBoundaryCatalogSnapshot.cs`, `DaprBoundaryExceptionEntry.cs`, `DaprInfrastructureBoundaryEvaluator.cs`), `DaprInfrastructureBoundaryTests.cs`, and isolated `.csproj.fixture`/`.cs.fixture`/`.yaml`/`appsettings.json` fixtures under `tests/Hexalith.EventStore.Contracts.Tests/Packaging/Fixtures/DaprBoundary/` (copied via `None Update`, keeping repo-wide `*.csproj` CPM checks clean and materializing real `.csproj`/`.cs` files into isolated temp directories during test execution).
- Live repository evaluation caught and verified two nuance details: `src/Hexalith.EventStore/Hexalith.EventStore.csproj` only references `Hexalith.EventStore.Testing` under the explicit Debug-only `EnablePrivateCatalogInvocationProof == 'true'` condition (verified absent in default Debug/source and Release/package MSBuild evaluations), and `AdminDeadLetterApiClient.cs` / `DaprDiagnostics.cs` contain bare `"redis://"`/`"amqp://"` strings solely inside redaction/sanitization patterns (distinguished from real provider endpoint URIs via host-qualified endpoint regex).

## Plan Change Log

## Review Triage Log

### Pass 1 (`quick` lens — 2026-12-06)
**Verdict counts:** high: 6, medium: 7, low: 1, false: 0, maybe-false: 0

| # | Finding | Verdict | Route | Evidence |
|---|---|---|---|---|
| 1 | `DaprInfrastructureBoundaryEvaluator.cs` (`ScanWorkspace` transitive check uses `depProj` instead of `relProj`) | high | patch | Verified: `IsPackageAuthorizedByException(depProj, depPkg, ...)` allows any unauthorized runtime project referencing `PayloadProtection.AzureKeyVault` or `Gateway` to inherit exception-scoped SDK packages silently. |
| 2 | `DaprInfrastructureBoundaryEvaluator.cs` (`ScanSourceFile` skips raw provider endpoint check for any exception `allowed_paths`) | high | patch | Verified: `postgresql-append-write-once-trigger` lists `src/Hexalith.EventStore.Server/Actors/`, so blanket-skipping raw endpoints for all exceptions leaves all actors unguarded against direct DB/provider URIs. |
| 3 | `DaprInfrastructureBoundaryEvaluator.cs` / `DaprInfrastructureBoundaryTests.cs` (transitive NuGet `obj/project.assets.json` not scanned; conditional `$(HexalithCommonsRoot)`/`$(HexalithTenantsBasePath)` literal path mismatch) | high | patch | Verified: `ScanWorkspace` uses raw `XDocument.Load` without reading `obj/project.assets.json` transitive NuGet libraries, while inventory/guide claim transitive NuGet inspection; conditional property refs resolve to non-existent literal paths. |
| 4 | `DaprInfrastructureBoundaryEvaluator.cs` (`ConcreteActorClassRegex` misses `IdentityActorRegistryActor`; substring match in `ValidateActorStateMatrix`) | high | patch | Verified in `IdentityActorRegistryActor.cs:14-17`: `[FromKeyedServices("identity-registry")]` breaks `[^)]*`, omitting 1 of 20 actors; `Contains` on concatenated text allows substring collisions. |
| 5 | `DaprInfrastructureBoundaryEvaluator.cs` (`ValidateActorStateMatrix` never scans `src/` for actor hosts or out-of-band raw/generic actor-state accessors) | high | patch | Verified: only checks YAML contains hardcoded strings/4 paths; adding a new actor host or raw `v1.0/actors/.../state` writer in `src/` passes undetected. |
| 6 | `DaprInfrastructureBoundaryEvaluator.cs` (`allowedToolingProjects` skips `Sample.Api.GeneratedCodeQuality`, `AppHost` `appsettings*.json`, and `tests/` source scans; blanket `StackExchange.Redis` in tooling) | high | patch | Verified: `Sample.Api.GeneratedCodeQuality` compiles emitted REST controllers and `AppHost` has `appsettings*.json`, yet both are skipped by `allowedToolingProjects` and `StackExchange.Redis` is broadly allowed across all 40 test projects. |
| 7 | `DaprInfrastructureBoundaryEvaluator.cs` (`ScanJsonElement` misses `JsonValueKind.Array`, unscoped `allowedConfigKeys`, skips recursing into object-valued `AzureKeyVault` config) | medium | patch | Verified: arrays are ignored, `allowedConfigKeys` is flattened across all hosts, and `continue` on matched object keys allows nested secrets under `EventStore:PayloadProtection:AzureKeyVault`. |
| 8 | `DaprInfrastructureBoundaryEvaluator.cs` (`UsingDirectiveRegex` misses `global using`, aliases, and fully-qualified provider namespace calls) | medium | patch | Verified: `^\s*using\s+(?:static\s+)?(...)` misses `global using Npgsql;`, `using Pg = Npgsql;`, and fully-qualified `Npgsql.NpgsqlConnection` references. |
| 9 | `DaprInfrastructureBoundaryTests.cs` (`GeneratedRestApiGeneratorEmitsGatewayClientWithoutProviderDependencies` checks only 6 substrings on generator `.cs` sources, not emitted `*.g.cs`) | medium | patch | Verified: `samples/Hexalith.EventStore.Sample.Api/obj/.../*.g.cs` exists and is not scanned; 6 hardcoded substrings omit other prohibited providers and raw HTTP endpoints. |
| 10 | `docs/architecture/dapr-infrastructure-inventory.yaml` (`SourcePublicationNamespaceActor` & `SourcePublicationIndexActor` classified as `core-default`) | medium | patch | Verified in `ServiceCollectionExtensions.cs:47-80,361-388`: default `AddEventStoreServer` registers 12 actors; both publication actors are opt-in via `AddEventStoreSourcePublication` / `AddEventStoreSourcePublicationAuthority`. |
| 11 | `docs/architecture/dapr-infrastructure-inventory.yaml` (`actor_state_matrix` `delete_ttl_erasure_paths` missing 5 actor delete paths and 3 `ttlInSeconds` writers) | medium | patch | Verified: `ActorStateMachine.cs:66`, `AggregateActor.CommandRecovery.cs:233`, `SharedProjectionSourceRosterActor.cs:428,553`, `SourcePublicationIndexActor.cs:241`, `SourcePublicationNamespaceActor.cs:130`, and `DaprCommandArchiveStore`/`DaprCommandCorrelationIndex`/`DaprConsistencyCommandService` TTL writers were omitted. |
| 12 | `docs/architecture/dapr-infrastructure-inventory.yaml` (missing 4 `Admin.Server` query services; `DaprNativeSourceMetadataReader.cs` misclassified as `linked-compile` `/v1.0/metadata`) | medium | patch | Verified in `DaprNativeSourceMetadataReader.cs:34-36`: direct-source in `Client`, POSTs to `/v1.0/actors/AggregateActor/{actorId}/method/InspectSourceProofAsync`; 4 Admin state query services (`DaprBackupQueryService`, `DaprConsistencyQueryService`, `DaprStorageQueryService`, `DaprTypeCatalogService`) were omitted. |
| 13 | `docs/architecture/dapr-infrastructure-inventory.yaml` (`statestore-subscriber-proof.yaml` missing from AppHost component discrepancy/alias handoff notes) | low | patch | Verified: `src/Hexalith.EventStore.AppHost/DaprComponents/statestore-subscriber-proof.yaml` exists and should be explicitly enumerated in the 5.6/5.7 handoff notes. |
| 14 | `DaprInfrastructureBoundaryEvaluator.cs` (`ExtractExceptionPackages` overwrites duplicate package IDs without reporting violation) | medium | patch | Verified: `result[id] = ver;` silently overwrites duplicate IDs across `allowed_package`/`allowed_packages`, letting a matching duplicate mask a stale pin. |

## Design Notes

- **Inventory YAML structure (`docs/architecture/dapr-infrastructure-inventory.yaml`):**
  ```yaml
  schema_version: 1
  status: partial-unresolved
  builds_gitlink: e4c75d97deb0a22ea277dcffe4712f65ba62aad0
  bound_versions:
    dapr_runtime: '1.19.2'
    dapr_sdk: '1.19.1'
    dapr_cli: '1.19.1'
    aspire_apphost_sdk: '17.0.1'
  profiles: [development-apphost, production-postgresql-kafka-v1, qualification-kafka-phase-a, deferred-azure-keyvault, deferred-cosmos-servicebus-rabbitmq]
  evaluated_universe: { solution_projects: 64, total_csproj: 74, release_packages: 14, modes: [...] }
  operations: [ ... ]          # stable row_id, classification, owning_project, exact_paths, provenance, guarantees, dapr_api_or_component, profiles, disposition, owner, owner_story, qualification_evidence, review_removal_trigger
  actor_state_matrix: [ ... ]  # app_id, namespace_env, actor_types, component, physical_target, principal_ref, key_prefix, access_mode, paths, aliases_and_discrepancies, disposition, handoff_consumers: [4.16, 5.6, 5.7]
  analysis_limits: [ ... ]     # dynamic/reflection/native/external-package/config-generated-endpoints/runtime-egress/unobserved-branches
  ```
- **Repository-proven vs Platform / 3.21 boundary:**
  - *Proven by repository today:* closed 74-project / 14-release-package graph, linked/generated inputs, static Dapr/non-Dapr call-site & config inventory, actor reader/writer & alias matrix, AppHost-vs-`deploy/dapr/` discrepancies, and deterministic negative/positive guard behavior.
  - *Still requires Platform qualification:* concrete K8s/PostgreSQL/OpenBao/OIDC rendering, DBA-managed Path C1 trigger & DB role separation (5.6/5.7), real K8s crypto Secret custody (8.12/8.7), Azure Key Vault custody/live tests (8.6), live alias exclusion, actor-invocation per-type denial proof (AD-28/5.7), and coordinated restore drills (7.22).
  - *Still requires Story 3.21 + Platform 4.17 evidence:* `pubsub.kafka/v1` production disposition (Phase A passed `12/12` in run `46700491285`, but remains `unqualified` for production pending Phase B K8s `9/9` + `7/7` rehearsal vectors).
- **Consolidation choice:** Reuse `PackagingRepositoryPaths.cs` and mirror `DependencyModeEvaluationTests.cs`'s `dotnet msbuild -nologo -getProperty -getItem` JSON helper inside `DaprInfrastructureBoundaryEvaluator.cs` (rather than refactoring existing unrelated tests) to minimize blast radius on the existing packaging lane.

## Verification

**Baseline already executed (2026-12-06, revision `39f2053ddfbad43c75ff91c4c387600a43632de1`):**
- `dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Debug -v:minimal && ./tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net11.0/Hexalith.EventStore.Contracts.Tests -class Hexalith.EventStore.Contracts.Tests.Packaging.DependencyModeEvaluationTests` -- PASS (`Build succeeded: 0 Warnings, 0 Errors`; `Total: 25, Errors: 0, Failed: 0, Skipped: 0`, 6.193s).

**Executed after Step 4 `quick` review patches (2026-12-06, HEAD `6f47954c918c4987ef14696fab6a4a78871e7686`, Builds gitlink `e4c75d97deb0a22ea277dcffe4712f65ba62aad0`, 14/14 review findings patched and re-verified):**
- `dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Debug -v:minimal` -- **PASS** (`Build succeeded: 0 Warning(s), 0 Error(s)`, 0.76s).
- `./tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net11.0/Hexalith.EventStore.Contracts.Tests -class Hexalith.EventStore.Contracts.Tests.Packaging.DaprInfrastructureBoundaryTests` -- **PASS** (`Total: 39, Errors: 0, Failed: 0, Skipped: 0, Not Run: 0`, 4.922s).
- `./tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net11.0/Hexalith.EventStore.Contracts.Tests` -- **PASS** (`Total: 1814, Errors: 0, Failed: 0, Skipped: 2, Not Run: 0`, 299.052s; the 2 skipped tests are pre-existing `EVENTSTORE_PACKAGE_CONTRACT_DIR` packaged-contract tests when no built package directory env var is supplied).
- `bash scripts/check-committed-files.sh` -- **PASS** (exit 0; `check-committed-files: tracked files pass (9979 checked).`).

**Remaining non-3.17 blockers (intentionally outside Story 3.17 scope; keep `conformance_status: partial-unresolved`):**
- Story 7.11 / 3.18: `Testing.Integration` direct Redis stream reader (`TestEnvironmentStreamReader.cs`) and `Platform.IntegrationTests` direct Redis probe (`GatewayPersistenceTests.cs`).
- Stories 5.6 / 5.7 / 3.18 / 7.19: `Admin.Server` private actor-key/raw-HTTP fallbacks and shared `statestore` writes; AppHost vs `deploy/dapr/` parity, per-app `actorStateStore` separation, `configstore`, `eventstore-operations` wiring, and PostgreSQL DB role isolation.
- Story 4.16: Path C1 PostgreSQL write-once/`StateRevision` CAS trigger prevention, adversarial, failover, and barrier-removal proof.
- Story 3.21 Phase B & Platform 4.17: `pubsub.kafka/v1` Kubernetes 9/9 + 7/7 rehearsal vectors (Phase A 12/12 passed in run `46700491285`).
- Stories 8.6 / 8.7 / 8.8 / 7.22: deferred Azure Key Vault live conformance, Dapr/Kubernetes payload custody & Server activation, atomic 14-to-15 packaging, and coordinated restore drills.

**Hosted CI & acceptance (2026-12-14):**
- Merged to `main` via [PR #426](https://github.com/Hexalith/Hexalith.EventStore/pull/426) (`53fd020f1ce1820fe2a1812911c2f3cc3bfd9b25`, 2026-12-06). Its failing PR checks were caused by pre-existing `main` CI regressions resolved the next day in [PR #434](https://github.com/Hexalith/Hexalith.EventStore/pull/434) (`bb300db28`, 19/19 active checks green: [CI run 47914185684](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47914185684), [Integration Tests run 47914184257](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47914184257)), and `main` remained green at `d05f325e6` ([CI run 49104742669](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/49104742669)).
- Owner accepted PR `#434` / `d05f325e6` as superseding green hosted CI and closed Story 3.17 to `done` on 2026-12-14 (`conformance_status` intentionally remains `partial-unresolved` for the listed non-3.17 items).
