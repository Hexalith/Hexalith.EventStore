---
title: 'Story 5.6: AppHost Component Loading And Sidecar-Argument Parity'
type: feature
ticket: 6
created: '2026-12-07'
status: done
baseline_revision: fed92e29fbacd817e7665c9648876ec72ef2a847
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran:
- quick
review_loop_iteration: 0
context:
- docs/architecture/dapr-infrastructure-inventory.yaml
- docs/architecture/dapr-platform-compatibility-classification.json
- _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
- _bmad-output/initiative-eventstore/sprint-change-proposal-2026-10-20.md
- _bmad-output/initiative-eventstore/sprint-change-proposal-2026-11-29-readiness-decisions.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R6, R9, R15

**Problem:** The EventStore AppHost omits tracked `pubsub.yaml` (falling back to an unscoped generated/ambient Redis pub/sub), omits `resiliency.yaml` from sidecar resource paths, exposes the full `DaprComponents/` directory when the optional test subscriber is enabled, omits isolated empty `ResourcesPaths` on service-invocation-only sidecars (allowing ambient `~/.dapr/components` discovery), lacks canonical path and placement/scheduler endpoint validation, and shares `eventstore`'s `actorStateStore: true` `statestore` component across non-actor operational/read-model readers, `eventstore-admin` (including private actor-key and raw snapshot probes), and `tenants`.

**Approach:** Enforce canonical tracked-YAML path resolution, isolated per-component/resiliency/empty staging directories, and validated placement/scheduler/sidecar CLI argument parity across every AppHost resource; isolate `statestore` (`actorStateStore: "true"`) exclusively to `eventstore` (Redis DB `0`), move shared non-actor operational/read-model/Admin state to `operational-statestore` (`actorStateStore: "false"`, Redis DB `1`, scoped to `[eventstore, eventstore-admin]`), move `tenants` to `tenants-statestore` (`actorStateStore: "false"`, Redis DB `2`, scoped to `[tenants]`) via a minimal additive config seam in `references/Hexalith.Tenants`, and establish `{appId}-statestore` for non-`eventstore` actor/module stores while keeping C# SDK option defaults at `"statestore"` for additive compatibility; authorize a v7 SemVer-major breaking-change proposal (`BCP-2026-0506`) for `ac4-admin-actor-lookup` and retire `ComposeActorStateKey` plus raw `:snapshot` generic state probes in `Admin.Server` (returning `LookupUnavailable` when owner binding is absent); keep `references/Hexalith.Platform` untouched with a documented handoff; and prove modeled and live `/v1.0/metadata` parity. Path C1 guard-mode / PostgreSQL DB-role / mixed-writer readiness enforcement remains owned by Stories 4.16 and 5.7 once the `2026-12-05` Path C1 hold lifts.

## Boundaries & Constraints

**Always:**
- R6: Every intended tracked DAPR YAML (`statestore.yaml`, `operational-statestore.yaml`, `statestore-tenants.yaml`, `pubsub.yaml`, `resiliency.yaml`, per-app `accesscontrol*.yaml`, dev-only `statestore-subscriber-proof.yaml`) resolves to one explicit canonical path inside the approved AppHost `DaprComponents` tree, is existence- and readability-validated, and is mounted into owning sidecars via isolated directories with zero generated, copied, or ambient `~/.dapr/components` fallbacks or duplicates.
- R6 / R9 / AD-5: `statestore` (`actorStateStore: "true"`, Redis DB `0`) is scoped exclusively to `eventstore`; non-actor operational/read-model/Admin state uses `operational-statestore` (`actorStateStore: "false"`, `keyPrefix: "none"`, Redis DB `1`, scoped to `[eventstore, eventstore-admin]`); `tenants` uses `tenants-statestore` (`actorStateStore: "false"`, `keyPrefix: "none"`, Redis DB `2`, scoped to `[tenants]`) and receives neither `statestore` nor `pubsub`; non-`eventstore` actor/module stores follow `{appId}-statestore`.
- R6 / R9: Keep existing C# SDK option defaults (`CommandStatusOptions`, `ProjectionOptions`, `AdminServerOptions`, `DomainService` options) and `DaprActorInstanceState` record signatures/defaults intact for Story 3.18 compatibility; bind separated store names explicitly via Aspire/AppHost/host configuration.
- R6 / R9: Service-invocation-only sidecars (`eventstore-admin-ui`, `sample`, `sample-blazor-ui`, `sample-api`, `tenants-api`) mount an isolated empty `--resources-path` and zero state-store or pub/sub components.
- R6 / AD-16: `/alive` is used for DAPR app-health checks strictly under Story 5.3's explicit anonymous/support-safe contract.
- R9: Register approved v7 proposal `BCP-2026-0506` (`target_major: 7`, `affected_surface_ids: ["ac4-admin-actor-lookup"]`), transition `ac4-admin-actor-lookup` to `migrated-approved`, and remove `ComposeActorStateKey` generic `GetStateAsync` plus raw `:snapshot` generic state probes; absent owner binding, denial, or timeout yields `LookupUnavailable` (never `NotFound` or empty `Available`) while preserving tenant/role auth, snapshot redaction (`FailureClass=SnapshotReadUnavailable`), cancellation, and 5s bounded timeouts.
- R6 / R15: Fix `pubsub.yaml` Redis host/password placeholders to literal `"localhost:6379"` / `""` while preserving `enableDeadLetter: "true"`, no `deadLetterTopic`, `publishingScopes`, `subscriptionScopes`, authorized scopes, and dev-only `eventstore-test-subscriber` annotations; mount `resiliency.yaml` into owning sidecars.
- R6: Fail fast with exact resource, option, expected canonical path/component, and bounded reason on missing, duplicated, outside-tree, unreadable, generated-fallback, malformed, or conflicting paths/endpoints.

**Never:**
- Do not modify `deploy/dapr/*` production templates or claim production YAML/ACL/DB-role closure (Story 5.7).
- Do not claim combined AppHost-vs-production cross-surface drift closure (Story 5.8).
- Do not implement Story 4.16 Path C1 trigger SQL, `AggregateActor` conflict-retry, or speculative Redis guard-mode flags; do not modify OpenBao custody (Story 7.6) or `Testing.Integration` direct-Redis removal (Story 7.11).
- Do not edit `references/Hexalith.Platform` (Platform handoff only).
- Do not relax deny-by-default scopes, component isolation, ACLs, `RouteCatalogTopologyGuard.RefuseUnqualifiedActivation`, Story 5.5 auth/channel-token guards, or probe policy.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|---|
| R6 | Canonical local component loading | Default AppHost run/publish build | `statestore`, `operational-statestore`, `tenants-statestore` (run mode), `pubsub`, `resiliency`, and per-app ACLs resolve to canonical tracked paths in isolated dirs; zero generated or `~/.dapr/components` fallback | Fail fast with resource, option, canonical path, and bounded reason |
| R6 | Invalid YAML path or component mismatch | Missing file, `..`/symlink escape outside `DaprComponents`, unreadable file, duplicate component, or wrong `metadata.name` | AppHost / Aspire validation rejects before emitting topology | Throw with exact resource, option, expected canonical path/component, and bounded reason |
| R6 | Service-invocation-only sidecar isolation | `eventstore-admin-ui`, `sample`, `sample-blazor-ui`, `sample-api`, `tenants-api` | Effective `dapr run` CLI args pass isolated empty `--resources-path` and zero state/pubsub refs | Fail test if `--resources-path` is omitted or any YAML sits in mounted dirs |
| R6 | Optional test-subscriber isolation | `EnablePubSubTestSubscriber=true` in Development | `eventstore-test-subscriber` mounts only isolated `subscriber-proof-state` + `pubsub` + `resiliency` (never broad `DaprComponents/`) | Fail if sibling YAMLs (`statestore.yaml`, `subscription-sample-counter.yaml`) appear |
| R6 | Placement/scheduler endpoint modes | Containerized (`6050`/`6060`), native (`50005`/`50006`), explicit config, absent default, malformed URI/port, conflicting runtime modes | Actor-capable sidecars get identical validated addresses; non-actor sidecars gain no actor/component access | Throw with option name, value, and bounded reason on malformed or conflicting input |
| R6 / R15 | Tracked `pubsub.yaml` & `resiliency.yaml` live probe | Live `daprd` started with staged AppHost dirs | `/v1.0/metadata` reports exact component IDs/types (`statestore`, `operational-statestore`, `pubsub`), literal Redis host, preserved scopes/dead-letter, and loaded resiliency | Fail probe on missing/duplicate/unexpected component or Redis connection error |
| R9 | Admin actor lookup without owner binding | `EventStoreDaprHttpEndpoint` unset or blank | Returns `LookupStatus=LookupUnavailable` with zero generic `GetStateAsync` actor-key calls | Never `NotFound` or empty `Available`; preserves 5s timeout, cancellation, and redaction |
| R9 | Admin consistency snapshot check | `StreamSummary.HasSnapshot == true` | Does not call generic `GetStateAsync` on `{tenant}:{domain}:{id}:snapshot` | Uses supported `StreamSummary` evidence without broadening state-store grants |
| R9 | Tenants read-model store binding | `EventStore:Projections:ReadModelStateStoreName=tenants-statestore` vs unset | Uses `tenants-statestore` when configured; falls back to `"statestore"` when unset | Rejects whitespace-only override cleanly |

</frozen-after-approval>

## Code Map

- `src/Hexalith.EventStore.AppHost/Program.cs` -- Canonical `ResolveDaprConfigPath`, `DaprResourceDirectory` wiring, `AddHexalithEventStore` call (L110–157), `tenants`/`tenants-api` (L204–251), `sample`/`sample-blazor-ui`/`sample-api` (L257–303), `eventstore-test-subscriber` (L444–465). Keep Story 5.5 auth and `RouteCatalogTopologyGuard` intact.
- `src/Hexalith.EventStore.AppHost/DaprResourceDirectory.cs` -- Extend staging beyond `statestore`+`empty` to isolate `operational-statestore`, `tenants-statestore`, `pubsub`, `resiliency`, and `subscriber-proof-state` in dedicated subdirectories.
- `src/Hexalith.EventStore.AppHost/DaprComponents/statestore.yaml` -- Scope strictly to `[eventstore]`, add `redisDB: "0"`.
- `src/Hexalith.EventStore.AppHost/DaprComponents/operational-statestore.yaml` (new) -- `actorStateStore: "false"`, `keyPrefix: "none"`, `redisDB: "1"`, scoped to `[eventstore, eventstore-admin]`.
- `src/Hexalith.EventStore.AppHost/DaprComponents/statestore-tenants.yaml` (new) -- `metadata.name: tenants-statestore`, `actorStateStore: "false"`, `keyPrefix: "none"`, `redisDB: "2"`, scoped to `[tenants]`.
- `src/Hexalith.EventStore.AppHost/DaprComponents/pubsub.yaml` -- Replace uninterpolated `{env:REDIS_HOST|127.0.0.1:6379}` / `{env:REDIS_PASSWORD}` (L98–101) with literal `"localhost:6379"` / `""`; keep all scoping/dead-letter metadata unchanged.
- `src/Hexalith.EventStore.AppHost/DaprComponents/resiliency.yaml` -- Add `operational-statestore` component target mirroring `statestore`.
- `src/Hexalith.EventStore.Aspire/HexalithEventStoreExtensions.cs` -- Additive overload/optional parameters for `operationalStateStoreComponentPath`, `operationalStateStoreComponentName`, `resiliencyResourcesPath`, `emptyResourcesPath` (for `eventstore-admin-ui`), and `/alive` app-health on `eventstore`/`eventstore-admin`. Keep existing public overloads binary/source compatible.
- `src/Hexalith.EventStore.Aspire/AspireDaprLocalServiceEndpoints.cs` -- Add host:port validation and mixed containerized/native runtime conflict detection (L9–84).
- `src/Hexalith.EventStore.Aspire/HexalithEventStoreDomainModuleExtensions.cs` -- Support isolated non-actor state store component binding for domain modules (e.g. `tenants` referencing only `tenants-statestore`, zero `statestore`/`pubsub`).
- `src/Hexalith.EventStore/Program.cs` & `HealthChecks/HealthCheckBuilderExtensions.cs` -- Ensure `DaprStateStoreHealthCheck` probes configured `CommandStatusOptions.StateStoreName` (operational store) rather than hardcoded `"statestore"` when overridden, without breaking existing signatures.
- `src/Hexalith.EventStore.Admin.Server/Services/DaprInfrastructureQueryService.cs` (L500–705) & `DaprConsistencyCommandService.cs` (L772–865) -- Remove `ComposeActorStateKey` fallback (return `LookupUnavailable` when `EventStoreDaprHttpEndpoint` is unset) and remove generic `:snapshot` `GetStateAsync` probe.
- `module/hexalith.module-manifest.v2.json` -- Add additive `EventStore:OperationalStateStoreComponentPath` and `EventStore:ResiliencyConfigPath` extension inputs while keeping `runtime.dapr` compatible with current Platform until Platform handoff lands.
- `docs/architecture/breaking-change-proposals/registry.json`, `docs/architecture/dapr-platform-compatibility-classification.json`, `docs/architecture/dapr-infrastructure-inventory.yaml`, `tools/tests/test_public_surface_compatibility.py` -- Register `BCP-2026-0506` (`target_major: 7`), mark `ac4-admin-actor-lookup` as `migrated-approved`, evaluate live repo at `7.0.0`, and reconcile Story 3.17 inventory rows resolved by 5.6.
- `references/Hexalith.Tenants/src/Hexalith.Tenants/` (`Program.cs`, `Projections/TenantProjectionHandler.cs`, `Projections/GlobalAdministratorProjectionHandler.cs`, `Queries/Handlers/TenantQueryHandlerBase.cs`) -- Minimal additive config seam reading `EventStore:Projections:ReadModelStateStoreName` (default `"statestore"`).
- `tests/Hexalith.EventStore.AppHost.Tests/`, `tests/Hexalith.EventStore.Admin.Server.Tests/`, `tests/Hexalith.EventStore.Server.Tests/DaprComponents/DaprComponentValidationTests.cs` -- Full model, CLI argument parity, endpoint/path negative tests, Admin `LookupUnavailable` tests, updated `DaprComponentValidationTests`, and focused local `daprd` `/v1.0/metadata` probe test.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.EventStore.AppHost/DaprComponents/` (`statestore.yaml`, `operational-statestore.yaml`, `statestore-tenants.yaml`, `pubsub.yaml`, `resiliency.yaml`) -- Scope `statestore.yaml` to `[eventstore]` (Redis DB `0`), add `operational-statestore.yaml` (`actorStateStore: "false"`, `keyPrefix: "none"`, Redis DB `1`, `[eventstore, eventstore-admin]`) and `statestore-tenants.yaml` (`tenants-statestore`, `actorStateStore: "false"`, `keyPrefix: "none"`, Redis DB `2`, `[tenants]`), fix `pubsub.yaml` literal Redis host/password while preserving scopes/dead-letter, and add `operational-statestore` target to `resiliency.yaml` -- Establishes AD-5 isolated local components and live-loadable `pubsub.yaml`.
- [x] `src/Hexalith.EventStore.Aspire/AspireDaprLocalServiceEndpoints.cs`, `HexalithEventStoreExtensions.cs`, `HexalithEventStoreDomainModuleExtensions.cs`, & `src/Hexalith.EventStore/HealthChecks/HealthCheckBuilderExtensions.cs` -- Add host:port format & mixed-mode conflict validation on placement/scheduler resolution; add additive operational-store, resiliency-path, `/alive` app-health, and admin-UI empty-resources-path wiring in `AddHexalithEventStore`; allow domain modules to mount an isolated per-module non-actor state store without sharing `statestore`/`pubsub`; align `AddEventStoreDaprHealthChecks` to honor configured operational state store -- Enforces Aspire hosting parity and preserves Story 3.18 binary/source compatibility.
- [x] `src/Hexalith.EventStore.AppHost/DaprResourceDirectory.cs` & `Program.cs` -- Anchor `ResolveDaprConfigPath` to the AppHost `DaprComponents` tree with canonical existence/readability/traversal/duplicate fail-fast errors; stage each component and `resiliency.yaml` in isolated subdirectories; wire `pubSubComponentPath`, `operationalStateStoreComponentPath`, `resiliency`, `tenants-statestore`, isolated `subscriber-proof-state`, and `EmptyResourcesPath` on every service-invocation-only sidecar (`eventstore-admin-ui`, `sample`, `sample-blazor-ui`, `sample-api`, `tenants-api`) -- Eliminates generated/ambient fallbacks and broad `DaprComponents/` exposure.
- [x] `references/Hexalith.Tenants/src/Hexalith.Tenants/` (`Program.cs`, `TenantProjectionHandler.cs`, `GlobalAdministratorProjectionHandler.cs`, `TenantQueryHandlerBase.cs`, plus Tenants tests) -- Read projection/query state store name from `EventStore:Projections:ReadModelStateStoreName` (default `"statestore"`) instead of hardcoded constant -- Lets `tenants` run cleanly on `tenants-statestore` without touching `eventstore`'s `statestore`.
- [x] `src/Hexalith.EventStore.Admin.Server/Services/DaprInfrastructureQueryService.cs` & `DaprConsistencyCommandService.cs` + `docs/architecture/breaking-change-proposals/registry.json`, `docs/architecture/dapr-platform-compatibility-classification.json`, `docs/architecture/dapr-infrastructure-inventory.yaml`, `module/hexalith.module-manifest.v2.json`, & `tools/tests/test_public_surface_compatibility.py` -- Register `BCP-2026-0506` (`target_major: 7`), mark `ac4-admin-actor-lookup` as `migrated-approved`, retire `ComposeActorStateKey` generic `GetStateAsync` (yielding `LookupUnavailable`) and raw `:snapshot` generic probe, update manifest inputs and Story 3.17 inventory rows -- Closes `unresolved-admin-private-actor-key-fallback` under Story 3.18 governance.
- [x] `tests/Hexalith.EventStore.AppHost.Tests/`, `tests/Hexalith.EventStore.Admin.Server.Tests/`, & `tests/Hexalith.EventStore.Server.Tests/` -- Add unit/model tests for all I/O matrix cases (canonical path negatives, placement/scheduler modes & conflicts, full `BeforeStartEvent`/`CommandLineArgsCallbackAnnotation` sidecar CLI argument parity across every resource, empty resources dirs, Admin `LookupUnavailable` & snapshot checks), update `DaprComponentValidationTests` / `TenantsApiLaunchSettingsTests`, and add a focused local `daprd` startup + `/v1.0/metadata` probe test -- Proves modeled and runtime parity.

**Acceptance Criteria:**
- R6: WHEN the EventStore AppHost builds in run or publish mode, every tracked DAPR component, resiliency, and ACL YAML resolves to one canonical validated path in isolated directories with zero generated or ambient fallbacks.
- R6 / R9: WHEN sidecar annotations and effective `dapr run` CLI arguments are inspected for `eventstore`, `eventstore-admin`, `eventstore-admin-ui`, `sample`, `sample-blazor-ui`, `sample-api`, `tenants`, `tenants-api`, and optional `eventstore-test-subscriber`, app ID, ports, ACL config, placement/scheduler addresses, `/alive` app-health, component refs, and resiliency paths match the resource contract and service-invocation-only resources mount zero components.
- R6 / R9: WHEN `statestore`, `operational-statestore`, and `tenants-statestore` bindings are inspected, `statestore` (`actorStateStore: "true"`) is scoped solely to `eventstore` on Redis DB `0`, non-actor operational/read-model/Admin state uses `operational-statestore` (Redis DB `1`), and `tenants` uses `tenants-statestore` (Redis DB `2`) with zero access to `statestore` or `pubsub`.
- R9: WHEN Admin actor inspection runs without `EventStoreDaprHttpEndpoint` or consistency checks a stream with a snapshot, zero generic `GetStateAsync` calls touch private actor or snapshot keys, and absent/denied/timed-out ownership yields `LookupUnavailable` (never `NotFound` or empty `Available`).
- R6 / R15: WHEN a focused local sidecar probe starts `daprd` with the staged AppHost directories, `/v1.0/metadata` reports exact modeled component identities/types and `pubsub.yaml` preserves dead-letter and scoping posture.

## Implementation Notes

- **Canonical path & staging isolation:** Added `DaprComponentPathResolver` (anchored strictly to `src/Hexalith.EventStore.AppHost/DaprComponents`, rejecting traversal, symlink escape, missing/unreadable files with exact resource, option, canonical path, and reason) and extended `DaprResourceDirectory` to stage each component (`statestore`, `operational-statestore`, `pubsub`, `tenants-statestore`, `subscriber-proof-state`), `resiliency.yaml`, and an empty directory (`EmptyResourcesPath`) in isolated subdirectories with YAML `kind`/`metadata.name`/duplicate checks.
- **AD-5 separated stores & sidecar parity:** Scoped `statestore.yaml` (`actorStateStore: "true"`, Redis DB `0`) solely to `[eventstore]`, added `operational-statestore.yaml` (`actorStateStore: "false"`, `keyPrefix: "none"`, Redis DB `1`, `[eventstore, eventstore-admin]`) and `statestore-tenants.yaml` (`tenants-statestore`, `actorStateStore: "false"`, `keyPrefix: "none"`, Redis DB `2`, `[tenants]`), pinned literal `"localhost:6379"` / `""` in `pubsub.yaml` (preserving dead-letter and scopes), added `operational-statestore` target in `resiliency.yaml`, wired `/alive` app-health on `eventstore`/`eventstore-admin`, mounted `EmptyResourcesPath` on `eventstore-admin-ui`/`sample`/`sample-blazor-ui`/`sample-api`/`tenants-api`, and isolated `eventstore-test-subscriber` to `subscriber-proof-state` + `pubsub` + `resiliency`.
- **Aspire & Tenants additive seams:** Preserved all 3 legacy `AddHexalithEventStore` overloads, C# SDK defaults (`"statestore"`), and `DaprActorInstanceState` record signatures; added an additive 4th `AddHexalithEventStore` overload, additive `HexalithEventStoreResources.OperationalStateStore`, additive `AddEventStoreDomainModule` dedicated-state-store overload, `AspireDaprLocalServiceEndpoints` host:port + mixed-runtime conflict validation, `AddEventStoreDaprHealthChecks` binding to `CommandStatusOptions.StateStoreName`, and `TenantReadModelStorageOptions` (`EventStore:Projections:ReadModelStateStoreName`, default `"statestore"`) in `references/Hexalith.Tenants`.
- **Admin private-actor-key retirement & Story 3.18 governance:** Retired `ComposeActorStateKey` generic `GetStateAsync` fallback in `DaprInfrastructureQueryService` (returning `LookupUnavailable` when `EventStoreDaprHttpEndpoint` is unset/blank while preserving timeout, cancellation, and `SnapshotReadUnavailable` redaction) and raw `:snapshot` generic probe in `DaprConsistencyCommandService`; registered `BCP-2026-0506` (`target_major: 7`, `ac4-admin-actor-lookup` = `migrated-approved`, `approval_pr_url`: PR `#438`); reconciled `dapr-infrastructure-inventory.yaml` and `module/hexalith.module-manifest.v2.json`.
- **Platform handoff (`references/Hexalith.Platform` intentionally untouched):**
  1. `PlatformDaprBindings.cs`: adopt the additive `AddHexalithEventStore` overload passing `operationalStateStoreComponentPath` / `resiliencyResourcesPath` / `emptyResourcesPath` (or bind `EventStore:OperationalStateStoreComponentPath` and `EventStore:ResiliencyConfigPath` extension inputs declared in `module/hexalith.module-manifest.v2.json`), and bind Tenants via the dedicated `tenants-statestore` overload (`EventStore__Projections__ReadModelStateStoreName=tenants-statestore`, `EventStore__DataProtection__StateStoreName=tenants-statestore`).
  2. `Declarations/eventstore.json`: declare `operational-statestore` (scoped to `[eventstore, eventstore-admin]`) and `tenants-statestore` (scoped to `[tenants]`) alongside `statestore` (scoped exclusively to `[eventstore]`), reflecting `{appId}-statestore` for non-`eventstore` modules.
  3. `DaprComponents/reference/`: add reference `operational-statestore.yaml` (`actorStateStore: "false"`, `keyPrefix: "none"`, DB `1`) and `statestore-tenants.yaml` (`tenants-statestore`, `actorStateStore: "false"`, `keyPrefix: "none"`, DB `2`), narrow `statestore.yaml` scopes to `[eventstore]`, pin literal Redis host/password in local reference `pubsub.yaml`, and add `operational-statestore` target in reference `resiliency.yaml`.
- **Verification note:** Solution TFM is `net11.0` (`Directory.Build.props`), so test binaries run from `bin/Release/net11.0/*.dll`. Local live `daprd` (`1.19.3`) `/v1.0/metadata` probe passed against staged AppHost directories, verifying exact component identities/types and `"Loading Resiliency configuration: resiliency"` on owning sidecars vs zero components/resiliency on `EmptyResourcesPath`.

## Plan Change Log

## Review Triage Log

### Pass 1 (`quick`) — 2026-12-07

Verdict counts: `high: 1`, `medium: 5`, `low: 5`, `false: 0`, `maybe-false: 0`.

| # | Finding | Verdict | Route | Evidence |
|---|---|---|---|---|
| 1 | `DaprComponentPathResolver.cs:134-140,161-184` intermediate-directory symlink confinement bypass | `medium` | `patch` | Verified: `File.ResolveLinkTarget`/`Directory.ResolveLinkTarget` only resolve the final path segment, so `DaprComponents/link-to-outside/sub/evil.yaml` or relative symlinks inside symlinked subdirs bypass `IsPathWithinRoot`. Fix by canonicalizing every path segment from root down. |
| 2 | `HexalithEventStoreExtensions.cs` & `AspireDaprDomainModuleAspireExtensions.cs` discard normalized placement/scheduler endpoints | `medium` | `patch` | Verified: `ValidateConfiguredEndpoints` returns `void`, leaving padded `" localhost:6050 "` or `""` unnormalized in `DaprSidecarOptions`. Fix by returning normalized `(string?, string?)` from internal helper and forwarding them. |
| 3 | `HexalithEventStoreExtensions.cs` whitespace-only optional paths silently treated as `null`, `resiliencyConfigPath` unvalidated, fallback Redis stores missing `redisDB` | `medium` | `patch` | Verified: `string.IsNullOrWhiteSpace` drops `"   "` on optional paths (re-enabling ambient/generated fallbacks), `resiliencyConfigPath` skips existence/readability checks, and generated fallback `stateStore`/`operationalStateStore` omit `redisDB` `"0"`/`"1"`. Fix in `HexalithEventStoreExtensions.cs`. |
| 4 | `HexalithEventStoreDomainModuleExtensions.cs:118-170` allows `OperationalStateStore` and skips `daprConfigPath`/`resiliencyResourcesPath` validation | `medium` | `patch` | Verified: dedicated-store overload only checks `StateStore` and `PubSub`, not `OperationalStateStore`, and passes `daprConfigPath`/`resiliencyResourcesPath` unvalidated. Reject `OperationalStateStore` and reuse shared file/resiliency validators. |
| 5 | `statestore-subscriber-proof.yaml` collides with `statestore.yaml` on Redis DB `0` and omits `actorStateStore: "false"` (plus `PrivateAuthenticationInfrastructure.cs:118` mapping for `tenants-statestore`) | `high` | `patch` | Verified: `statestore-subscriber-proof.yaml` omits `redisDB` (defaults to DB `0`, colliding with `statestore.yaml`) and omits `actorStateStore: "false"`. Pin `redisDB: "3"` and `actorStateStore: "false"`, and add `"tenants-statestore" => "statestore-tenants"` mapping in `PrivateAuthenticationInfrastructure.cs:118`. |
| 6 | `registry.json:6-17` `BCP-2026-0506` placeholder `approval_pr_url` (`#436`) | `low` | rejected (pre-PR note) | Verified: `public_surface_compatibility.py:2556-2561` requires a syntactically valid GitHub PR URL regex when `status == "approved"`, while local `bmad-build` forbids remote PR creation. Cannot be replaced until PR is opened; explicitly surfaced in Implementation Notes and Step 5 summary. |
| 7 | `references/Hexalith.Tenants/src/Hexalith.Tenants/Program.cs:49-51` `AddSingleton(Options.Create(...))` bypasses DI options pipeline | `medium` | `patch` | Verified: concrete `IOptions<T>` singleton prevents `Configure<TenantReadModelStorageOptions>` overrides in tests. Replace with `AddOptions<TenantReadModelStorageOptions>().Configure(...)`. |
| 8 | Unused `StateStoreName` const in `TenantProjectionHandler.cs:29` and unused `using System.Text.Json;` in `DaprConsistencyCommandService.cs:4` | `low` | `patch` | Verified by grep: zero remaining references in either file. Direct 1-line deletions. |
| 9 | Missing XML docs on `ValidateConfiguredEndpoints`, `GlobalAdministratorProjectionHandler`, and `TenantProjectionHandler` constructors | `low` | `patch` | Verified against `hexalith-llm-instructions.md:177`. Direct XML doc additions. |
| 10 | Nested `private enum LocalRuntimeMode` in `AspireDaprLocalServiceEndpoints.cs` and `private sealed class KeyRoutingHandler` in `DaprActorQueryServiceTests.cs` | `low` | `patch` | Verified against `hexalith-llm-instructions.md:26-28` single-type-per-file rule. Move each type into its own dedicated file. |
| 11 | `using` directives placed inside `namespace` in 4 new `AppHost.Tests` files | `low` | `patch` | Verified against `.editorconfig:79` (`csharp_using_directive_placement = outside_namespace:warning`). Move `using` directives above `namespace` in all 4 files. |

## Design Notes

- **Isolate every YAML via `DaprResourceDirectory`:** CommunityToolkit Aspire DAPR passes `Path.GetDirectoryName(LocalPath)` as `--resources-path` to `dapr run`, and omits `--resources-path` entirely when a sidecar has neither component refs nor `ResourcesPaths` (causing ambient `~/.dapr/components` discovery). Staging each component and `resiliency.yaml` in its own subdirectory and setting `ResourcesPaths = [EmptyResourcesPath]` on every service-invocation-only sidecar eliminates sibling leakage and ambient fallback.
- **Additive Aspire API & C# defaults:** Preserve all existing `AddHexalithEventStore` overload signatures and C# option default strings (`"statestore"`) so `ApiCompat` and single-store package consumers stay green; pass `operational-statestore` via additive overload/optional parameters and host config.
- **Platform handoff (no edits to `references/Hexalith.Platform`):** Record exact Platform handoff in Implementation Notes for adopting `operational-statestore` / `tenants-statestore` in `PlatformDaprBindings.cs`, `Declarations/eventstore.json`, and `DaprComponents/reference/`.

## Verification

**Closed on `main`:** `b8f38535eb145a1bb0650d78f294f644af209892` (Story 5.6 PR `#438` `99b6dd243`, live-probe/BCP PR `#439` `a6bfafde4`, `references/Hexalith.Tenants` `8977fbda0111f0211ee5528db01cb145a802f536`, worker-skip fix `0dfbe82f8`, published-compat SDK env fix PR `#440` `c5426a189`, and CI optimization/1.19.3 admission closure `e4dca296c`..`b8f38535e`).

**Green Hosted CI (`main`):**
- Run: `https://github.com/Hexalith/Hexalith.EventStore/actions/runs/48071821532` (`ci / Build and tests`, `success`, `34m46s`, commit `b8f38535eb145a1bb0650d78f294f644af209892`)
- Stages: Stage 1 guard owned CI/CD content (`success`), Stage 2 restore and Release build (`success`), Stage 3 unit tests (`success`), After unit tests hook (`success`), Stage 4 integration tests (`success`), After integration tests hook (`success`).

**Observed Verification Commands & Pass/Fail Counts:**
- `NUGET_PACKAGES=$(mktemp -d) python3 references/Hexalith.Builds/check.py` (local pre-push gate on `b8f38535e`, `exit 0`, `10m11s`): guard policy passed, Release `Hexalith.EventStore.CI.slnx` build succeeded, all Stage 3 unit test suites passed (`0 failed`).
- Hosted CI Stage 3 unit tests (`b8f38535e`, `dotnet test --configuration Release -p:UseHexalithProjectReferences=false`):
  - `Hexalith.EventStore.Admin.Server.Tests`: `859` passed, `0` failed, `13` skipped (`34.2s`)
  - `Hexalith.EventStore.Server.Tests`: `9030` passed, `0` failed, `26` skipped (`3m59s`)
  - `Hexalith.EventStore.Contracts.Tests`: `1814` passed, `0` failed, `2` skipped (`2m57s`)
  - `Hexalith.EventStore.Client.Tests`: `2578` passed, `0` failed, `2` skipped (`36.2s`)
  - `Hexalith.EventStore.DomainService.Tests`: `1634` passed, `0` failed, `9` skipped (`2m00s`)
  - `Hexalith.EventStore.Admin.UI.Tests`: `1143` passed, `0` failed, `0` skipped (`17.2s`)
  - Remaining 15 unit test assemblies (`Admin.Abstractions`, `Admin.Cli`, `Admin.Mcp`, `Admin.Server.Host`, `LoadTests`, `Operations`, `PayloadProtection.AzureKeyVault`, `ProviderVerification`, `QueryRouting`, `RestApi.Generators`, `Sample` x2, `ServiceDefaults`, `SignalR`, `Testing`): `3017` passed, `0` failed, `8` skipped.
- Hosted CI After unit tests hook (`scripts/ci-product-checks.py offline`, `--fail-skips on`):
  - `Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests` (`AzureIdentityAuthoritySchemaTests`): `15` passed, `0` failed, `0` skipped
  - `Hexalith.EventStore.PayloadProtection.Tests`: `1258` passed + `1` globalization-invariant passed, `0` failed, `0` skipped
  - Package pack, NuGet contract validation, consumer package-reference validation, and Python unit suites: passed (`exit 0`).
- Hosted CI Stage 4 integration tests (`b8f38535e`):
  - `Hexalith.EventStore.AppHost.Tests`: `482` passed, `0` failed, `0` skipped (`2m18s`) — includes all canonical path/endpoint negative tests, sidecar CLI argument parity, and live `daprd` `/v1.0/metadata` probe.
  - `Hexalith.EventStore.Testing.Integration.Tests`: `72` passed, `0` failed, `0` skipped (`5.3s`).
- Hosted CI After integration tests hook (`scripts/ci-product-checks.py integration`, `--fail-skips on`, Dapr `1.19.3`):
  - `Hexalith.EventStore.Server.LiveSidecar.Tests`: `359` passed, `0` failed (`15` explicit-not-run, `4m17s`)
  - `Hexalith.EventStore.IntegrationTests` (`AssemblyParallelizationTests`): `1` passed, `0` failed, `0` skipped (`3.6s`)
  - `Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests`: `63` lifecycle passed (`15` explicit-not-run) + `15` KubernetesCrypto explicit passed, `0` failed.
- `python3 -B -m unittest discover -s tools/tests -p "test_public_surface_compatibility.py"` (local on `b8f38535e`): `13` passed, `0` failed (`14.8s`) — Story 3.18 compatibility gate passes at `7.0.0` with `BCP-2026-0506` / `ac4-admin-actor-lookup` = `migrated-approved`.
- `dotnet test --project tests/Hexalith.EventStore.PublishedCompatibility.Tests/Hexalith.EventStore.PublishedCompatibility.Tests.csproj --no-build --no-restore --configuration Release -p:UseHexalithProjectReferences=false --fail-skips on` (focused PR `#440` verification): `OwnershipRegressionTests.ChildProcessesScrubInheritedMsBuildSdkOverridesAsync` (`1/1` passed) and `PublishedManifestBoundaryTests.RegisteredProductionHopRetainsCausalPackageAndSourceRefusalsAsync` (`1/1` passed, `0` failed, `0` skipped).
