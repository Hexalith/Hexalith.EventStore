---
title: 1.6 Sample And Tenants Domain-Centric Adoption Follow-Up
type: bugfix
created: '2026-07-07T07:31:00+02:00'
status: done
baseline_revision: 63f8acf00aa007135e0ad418cdb7d9fc0f084dd6
final_revision: 3998e4222e90342925d2fded0fd09362bfa1429e
review_loop_iteration: 0
followup_review_recommended: false
context:
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/epic-1-context.md'
- '{project-root}/_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-protected-query-cursor-codec-plan.md'
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/spec-1-6-sample-and-tenants-domain-centric-adoption.md'
warnings: []
ticket: 6
v6_key: 1-6-projection-and-domain-event-consumer-seams
---

<intent-contract>

## Intent

**Problem:** Story 1.6 makes Tenants a real shared domain module with a `ready`-tagged DAPR state-store health check, but the public EventStore Aspire domain-module extension still points the DAPR sidecar app-health probe at `/ready`. Because that readiness check can depend on the same sidecar, a transient sidecar or store failure can feed back into DAPR traffic eligibility and stall service invocation or pub/sub delivery.

**Approach:** Keep DAPR app health enabled, but change the public `AddEventStoreDomainModule(...)` default app-health path from `/ready` to `/alive`. Leave `/ready` as the operator/readiness endpoint, keep Tenants' state-store readiness behavior unchanged, and prove lower-level callers can still explicitly opt into another app-health path.

## Boundaries & Constraints

**Always:** Preserve the SDK health endpoints `/health`, `/alive`, and `/ready`; keep `AddEventStoreDomainModule(...)` enabling DAPR app health by default; keep shared and isolated DAPR component behavior unchanged; keep Tenants' `AddEventStoreDomainStateStoreHealthCheck(..., tags: ["ready"])` semantics intact; use `Hexalith.EventStore.slnx` only for build/restore and per-project tests.

**Block If:** The fix requires changing DAPR access-control policy, adding health endpoint authorization decisions, removing Tenants readiness checks, disabling DAPR app health globally, or changing the lower-level `AspireDaprDomainModuleOptions` public contract.

**Never:** Do not edit the Tenants submodule for this fix; do not make `/ready` a liveness endpoint; do not remove `/ready` from ServiceDefaults; do not grant isolated Sample modules shared state-store or pub/sub references.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|---------------|----------------------------|----------------|
| Shared module default | AppHost calls `AddEventStoreDomainModule(eventStore, "tenants")` | DAPR app health remains enabled and probes `/alive`; shared state-store/pub/sub references remain present | Existing shared-mode validation still rejects missing shared components |
| Isolated module default | AppHost calls `AddEventStoreDomainModule(..., isolatedDaprResourcesPath: path)` | DAPR app health remains enabled and probes `/alive`; no shared components are referenced | Existing isolated resource-path handling remains unchanged |
| Explicit lower-level override | Caller uses `AddAspireDaprDomainModule` with `AppHealthCheckPath = "/ready"` or another path | The sidecar options preserve the caller-supplied path | Invalid options continue to fail through existing validation |

</intent-contract>

## Code Map

- `src/Hexalith.EventStore.Aspire/HexalithEventStoreDomainModuleExtensions.cs` -- public Aspire domain-module facade that owns the default DAPR app-health path.
- `src/Hexalith.EventStore.Aspire/AspireDaprDomainModuleAspireExtensions.cs` -- lower-level option mapper that must preserve explicit `AppHealthCheckPath` values.
- `src/Hexalith.EventStore.Aspire/AspireDaprDomainModuleOptions.cs` -- public option contract to leave additive and unchanged.
- `src/Hexalith.EventStore.ServiceDefaults/Extensions.cs` -- canonical `/alive` and `/ready` health endpoint mapping; expected to remain unchanged.
- `references/Hexalith.Tenants/src/Hexalith.Tenants/Program.cs` -- evidence that Tenants uses a `ready`-tagged state-store check; do not edit.
- `tests/Hexalith.EventStore.AppHost.Tests/Configuration/DomainModuleAspireExtensionTests.cs` -- focused AppHost-safe coverage for shared, isolated, and explicit app-health path behavior.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.EventStore.Aspire/HexalithEventStoreDomainModuleExtensions.cs` -- change the public domain-module default `AppHealthCheckPath` from `/ready` to `/alive` and update nearby comments/XML docs if they imply readiness gating -- avoids coupling DAPR traffic eligibility to sidecar-dependent readiness.
- [x] `tests/Hexalith.EventStore.AppHost.Tests/Configuration/DomainModuleAspireExtensionTests.cs` -- update shared and isolated default expectations to `/alive` while preserving component-reference assertions -- proves the public facade default is liveness-only.
- [x] `tests/Hexalith.EventStore.AppHost.Tests/Configuration/DomainModuleAspireExtensionTests.cs` -- add lower-level `AddAspireDaprDomainModule` coverage proving an explicit `/ready` path is still passed through -- preserves the advanced override behavior without changing public options.
- [x] `_bmad-output/implementation-artifacts/deferred-work.md` -- mark or remove the exact Story 1.5 deferred `/ready` DAPR app-health feedback-loop item after tests pass -- keeps the deferred-work ledger aligned with the implemented fix.

**Acceptance Criteria:**
- Given a shared domain module is added through the public EventStore Aspire extension, when the sidecar options are inspected, then app health is enabled at `/alive` and shared DAPR components are still referenced.
- Given an isolated Sample-style domain module is added through the public EventStore Aspire extension, when the sidecar options are inspected, then app health is enabled at `/alive` and no shared DAPR components are referenced.
- Given a caller uses the lower-level DAPR domain-module extension with an explicit app-health path, when the sidecar options are inspected, then that explicit path is preserved.
- Given Tenants keeps its `ready`-tagged state-store health check, when the public AppHost extension wires its sidecar, then the DAPR app-health probe no longer calls the sidecar-dependent `/ready` endpoint.

## Spec Change Log

## Review Triage Log

### 2026-07-07 — Review pass
- intent_gap: 0
- bad_spec: 0
- patch: 6: (high 0, medium 0, low 6)
- defer: 1: (high 0, medium 1, low 0)
- reject: 7: (high 0, medium 0, low 7)
- addressed_findings:
  - `[low]` `[patch]` New spec code map still described the Aspire facade as hard-coding `/ready`; updated the wording to describe ownership of the default app-health path after the implementation.
  - `[low]` `[patch]` Removing the old deferred `/ready` feedback-loop entry lost the remaining anonymous-access concern; added a narrower deferred-work entry for the future explicit anonymous health-endpoint contract while leaving the resolved readiness feedback loop removed.
  - `[low]` `[patch]` The new `/alive` default was a bare literal with no local rationale; introduced a named constant and a comment explaining why DAPR app health targets liveness rather than readiness.
  - `[low]` `[patch]` AppHost tests used the last sidecar annotation and could hide duplicate sidecar wiring; changed the helper to require exactly one DAPR sidecar annotation.
  - `[low]` `[patch]` Lower-level explicit app-health path coverage only used `/ready`; converted it to a theory covering `/ready` and an arbitrary custom path.
  - `[low]` `[patch]` Lower-level explicit app-health path coverage did not preserve shared component assertions; added the shared component reference assertion.
- deferred_findings:
  - `[medium]` Health endpoints currently allow anonymous calls under today's auth setup, but they do not declare explicit `AllowAnonymous()` metadata; a future global fallback authorization policy could block DAPR app-health probes. Recorded in `deferred-work.md` because this spec explicitly blocks new health authorization-policy decisions.

## Design Notes

`/alive` is the safer DAPR app-health default because DAPR app health controls whether the sidecar sends traffic to the app. `/ready` remains valuable for operators and orchestrators that intentionally want dependency-aware readiness, but using it as the sidecar's own app-health target can turn a sidecar dependency failure into a self-reinforcing traffic gate.

## Verification

**Commands:**
- `dotnet test tests/Hexalith.EventStore.AppHost.Tests/` -- passed: 42/42.
- `dotnet test tests/Hexalith.EventStore.DomainService.Tests/` -- passed: 68/68.
- `dotnet test tests/Hexalith.EventStore.Server.Tests/ --filter FullyQualifiedName~ReadinessEndpointTests` -- passed: 12/12.
- `dotnet build Hexalith.EventStore.slnx --configuration Release` -- passed: 0 warnings, 0 errors.
- `git diff --check` -- passed: no whitespace errors.

## Auto Run Result

Status: done

Summary:
- Changed the public EventStore Aspire domain-module default DAPR app-health path from `/ready` to `/alive`, keeping app health enabled while avoiding sidecar-dependent readiness feedback loops.
- Preserved lower-level `AddAspireDaprDomainModule` explicit path behavior and hardened tests for shared/isolated sidecar wiring.
- Removed the resolved `/ready` feedback-loop deferred item and kept the separate anonymous-health-endpoint policy risk tracked for a focused future decision.

Files changed:
- `src/Hexalith.EventStore.Aspire/HexalithEventStoreDomainModuleExtensions.cs` -- defaulted domain-module DAPR app health to the named `/alive` path with local rationale.
- `tests/Hexalith.EventStore.AppHost.Tests/Configuration/DomainModuleAspireExtensionTests.cs` -- updated public default expectations, added explicit path coverage, asserted shared references, and required exactly one sidecar annotation.
- `_bmad-output/implementation-artifacts/deferred-work.md` -- replaced the resolved readiness feedback-loop deferred item with the remaining anonymous-access contract risk.
- `_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-projection-and-domain-event-consumer-seams-plan.md` -- captured the follow-up spec, review triage, verification, and completion result.

Review findings breakdown:
- Patches applied: 6 low-severity review findings.
- Items deferred: 1 medium-severity finding, recorded in `deferred-work.md`.
- Items rejected: 7 low-severity findings outside this story's bounded Aspire-default scope or already covered by existing health endpoint tests.
- Follow-up review recommended: false.

Verification performed:
- `dotnet test tests/Hexalith.EventStore.AppHost.Tests/` -- passed: 42/42.
- `dotnet test tests/Hexalith.EventStore.DomainService.Tests/` -- passed: 68/68.
- `dotnet test tests/Hexalith.EventStore.Server.Tests/ --filter FullyQualifiedName~ReadinessEndpointTests` -- passed: 12/12.
- `dotnet build Hexalith.EventStore.slnx --configuration Release` -- passed: 0 warnings, 0 errors.
- `git diff --check` -- passed.

Residual risks:
- Health endpoints currently work anonymously under today's authorization setup, but there is no explicit `AllowAnonymous()` contract if a future global fallback policy is introduced. This remains deferred because the spec explicitly blocked new health authorization-policy decisions.


## Migrated epic acceptance criteria

**Given** a domain implements `IDomainProjectionHandler`
**When** the SDK maps `/project`
**Then** projection requests are dispatched to the matching handler
**And** the SDK yields when the application already owns an exact POST-capable `/project` route.

**Given** a domain consumes events from EventStore pub/sub
**When** it registers platform domain-event handlers and maps the domain-event endpoint
**Then** the platform supplies the event envelope, consumer context, handler dispatch, marker-based deduplication, and endpoint mapping
**And** domain code supplies only handler logic and domain-specific options.

**Given** payload aggregate identity validation is configured
**When** an event reaches a consumer
**Then** the configured payload aggregate identity is validated before domain side effects
**And** invalid or duplicate deliveries are classified consistently with at-least-once delivery semantics.

**Given** projection and subscription seam tests execute
**When** dispatch, custom-route yielding, registration, deduplication, cancellation, and endpoint mapping are exercised
**Then** observable behavior matches the public SDK contract
**And** dependency guardrails prove the Client assembly remains independent of ASP.NET hosting packages.

## Prior builds


### spec-1-6-sample-and-tenants-domain-centric-adoption.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-1-6-sample-and-tenants-domain-centric-adoption.md

<intent-contract>

## Intent

**Problem:** The Sample and Tenants references have adopted many Epic 1 seams, but Sample still carries a legacy hand-written `IDomainProcessor`, and root Tenants source-mode routing does not register the `tenants` domain with the EventStore gateway. Tenants also still has transitional host wiring that must be narrowed without losing RBAC, audit, read-model, cursor, projection, health, or bootstrap behavior.

**Approach:** Remove the Sample legacy processor path, make Tenants source-mode routing complete in the root EventStore configuration, and refactor Tenants host registration to consume the DomainService SDK for discovery/query/telemetry/default endpoint ownership while preserving Tenants-specific read-model/cursor/data-protection/bootstrap and the current bespoke persisted `/project` route.

## Boundaries & Constraints

**Always:** Preserve Sample's normal two-call SDK host shape; preserve Tenants query/read-model/cursor semantics and generated external `Hexalith.Tenants.Api`; keep Tenants' custom async persisted `/project` path until the platform has an async multi-read-model projection seam; use root `.slnx` only for build/restore and per-project tests; add `ConfigureAwait(false)` on awaits.

**Block If:** The implementation requires deleting or relocating `Hexalith.Tenants.AppHost`/`Hexalith.Tenants.Aspire`, changing Tenants UI/API topology ownership, or replacing Tenants' persisted projection behavior with the current synchronous stateless `IDomainProjectionHandler`.

**Never:** Do not reintroduce Sample/Tenants-owned ServiceDefaults, projection actors, cursor codecs, state-store wrappers, telemetry sources/meters, generated controllers in interactive UI hosts, or EventStore server/actor hosting inside a domain service.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|---------------|----------------------------|----------------|
| Sample command dispatch | Sample `counter` command routed through DomainService SDK discovery | `CounterAggregate` handles the command; no `CounterProcessor` type or legacy manual deserialization path remains | Unknown command behavior remains aggregate/SDK-owned |
| Root Tenants routing | EventStore root configuration in source-mode/local development | `system|tenants|v1` and `system|global-administrators|v1` both route to app id `tenants` and method `process` | Missing route fails a focused configuration test |
| Tenants query metadata | Tenants SDK host starts with discovered query handlers | `/admin/operational-index-metadata` reports all Tenants handler-served query types and `/query` routes through `IDomainQueryHandler` | Duplicate handler routes fail at host startup |
| Tenants projection persistence | Tenants receives `/project` for `tenants` or `global-administrators` | Existing read-model, audit, index, `ProjectedAt`, and optimistic-concurrency behavior is preserved through `IReadModelStore` | Unsupported/invalid projection domain keeps support-safe 400 behavior |

</intent-contract>

## Code Map

- `samples/Hexalith.EventStore.Sample/Counter/CounterProcessor.cs` -- legacy hand-written processor to remove.
- `tests/Hexalith.EventStore.Sample.Tests/Counter/CounterProcessorTests.cs` -- legacy processor tests to delete or replace with aggregate/SDK coverage.
- `tests/Hexalith.EventStore.Sample.Tests/Registration/FluentApiRegistrationIntegrationTests.cs` -- remove the backward-compatibility assertion for `AddEventStoreClient<CounterProcessor>` and keep aggregate discovery assertions.
- `tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs` -- extend guardrails so Sample cannot carry non-aggregate domain processors or normal-mode host plumbing.
- `src/Hexalith.EventStore/appsettings.json` and `src/Hexalith.EventStore/appsettings.Development.json` -- add the missing `system|tenants|v1` domain-service registration.
- `tests/Hexalith.EventStore.AppHost.Tests/Configuration/EventStoreDomainServiceConfigurationTests.cs` -- add focused root configuration tests for Sample and Tenants domain-service registrations without using the known-problem Server.Tests lane.
- `references/Hexalith.Tenants/src/Hexalith.Tenants/Program.cs` -- replace manual SDK-owned discovery/query/telemetry/default endpoint registration with `AddEventStoreDomainService(...)` / `UseEventStoreDomainService()` while keeping Tenants-specific state-store health, read-model store, cursor codec, data protection, bootstrap, auth needs, and bespoke `/project`.
- `references/Hexalith.Tenants/src/Hexalith.Tenants.Server/Hexalith.Tenants.Server.csproj` -- remove unused direct DAPR actor package references.
- `references/Hexalith.Tenants/tests/Hexalith.Tenants.Server.Tests/Configuration/EventPublicationConfigurationTests.cs` -- update host-shape/configuration assertions to match the SDK-owned route and retained `/project` exception.

## Tasks & Acceptance

**Execution:**
- [x] `samples/Hexalith.EventStore.Sample/Counter/CounterProcessor.cs` -- delete the legacy manual `IDomainProcessor` implementation -- the reference Sample should prove aggregate convention discovery, not a parallel processor path.
- [x] `tests/Hexalith.EventStore.Sample.Tests/Counter/CounterProcessorTests.cs` and `tests/Hexalith.EventStore.Sample.Tests/Registration/FluentApiRegistrationIntegrationTests.cs` -- remove legacy processor expectations and keep aggregate/SDK dispatch coverage -- prevents tests from preserving removed boilerplate.
- [x] `tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs` -- add Sample guardrails for no legacy non-aggregate processors and no normal-mode endpoint/service-default/DAPR/controller plumbing, while keeping the documented opt-in malformed `/project` fault exception -- locks the minimal reference shape.
- [x] `src/Hexalith.EventStore/appsettings.json`, `src/Hexalith.EventStore/appsettings.Development.json`, and `tests/Hexalith.EventStore.AppHost.Tests/Configuration/EventStoreDomainServiceConfigurationTests.cs` -- add and prove the root `system|tenants|v1` route alongside `system|global-administrators|v1` -- makes root Tenants adoption runnable in source mode.
- [x] `references/Hexalith.Tenants/src/Hexalith.Tenants/Program.cs` -- consume `AddEventStoreDomainService(typeof(TenantAggregate).Assembly, typeof(GetTenantQueryHandler).Assembly)` and `UseEventStoreDomainService()` for SDK-owned discovery/query/telemetry/default endpoints, removing duplicate manual query handler registration and direct `MapEventStoreDomainService()` -- narrows the Tenants host to domain-specific composition plus the known projection exception.
- [x] `references/Hexalith.Tenants/src/Hexalith.Tenants.Server/Hexalith.Tenants.Server.csproj` -- remove unused `Dapr.Actors` and `Dapr.Actors.AspNetCore` references -- keeps actor hosting dependencies out of domain code.
- [x] `references/Hexalith.Tenants/tests/Hexalith.Tenants.Server.Tests/Configuration/EventPublicationConfigurationTests.cs` and existing Tenants projection/query tests -- update assertions so SDK-owned query/metadata routes are expected, bespoke persisted `/project` remains explicitly documented, and read-model/audit/index end-state tests still exercise production handlers -- preserves non-trivial semantics.

**Acceptance Criteria:**
- Given the Sample domain is inspected, when guardrail tests run, then no legacy hand-written processor, DAPR package, normal-mode route mapping, ServiceDefaults, or operational metadata wiring remains in the Sample domain project.
- Given EventStore root configuration is loaded, when domain-service registrations are inspected, then both Tenants domains route to app id `tenants` with method `process`.
- Given the Tenants host builds services, when SDK discovery runs, then Tenants query handlers are registered through DomainService discovery and operational metadata reports their query types.
- Given Tenants projection tests run, when tenant and global-administrator projection requests are processed, then persisted detail, audit, index, freshness timestamp, and invalid-identity behavior match the pre-refactor contract.

## Spec Change Log

- 2026-07-06 -- Implemented Sample legacy processor removal, root Tenants domain-service config, Tenants SDK host refactor, review-found health response preservation, and focused validation.

## Review Triage Log

- [patched] HIGH -- Review found Tenants' development health response would expose health-check `Data` after endpoint ownership moved under `UseEventStoreDomainService()`. Added `EventStoreServiceDefaultsOptions.DevelopmentHealthResponseWriter`, configured Tenants to use the support-safe writer, and verified `HealthEndpointsTests` health filter passes.
- [patched] MEDIUM -- Review found the extra partial type-load scanner could hide a broken required handler. Reverted DomainService discovery back to strict `Assembly.GetTypes()` and removed the partial-load test/file.
- [patched] MEDIUM -- Review found root config tests only parsed JSON text. Reworked them to bind `DomainServiceOptions` and resolve Sample/Tenants routes through `DomainServiceResolver`.
- [patched] MEDIUM -- Review found Tenants SDK query coverage stopped at DI/metadata. Extended the Tenants configuration test to dispatch a `list-tenants` query through `DomainQueryDispatcher`, the same dispatcher used by the SDK `/query` endpoint.
- [patched] LOW -- Review found the new legacy-processor guardrail missed fully qualified `IDomainProcessor` names and only scanned Sample. Extended it to all initialized domain-module roots and fully qualified direct processor declarations.
- [deferred] MEDIUM -- Review noted the mixed Tenants/EventStore source-package graph still needs explicit `-p:Version=3.41.0` for Tenants tests. This is a pre-existing verification/reproducibility constraint outside the Sample/Tenants domain-centric adoption code path; verification records the required property and serial execution to avoid shared-output races.

## Design Notes

Tenants' current projection path is intentionally not converted to `IDomainProjectionHandler`: that platform seam is synchronous and stateless, while Tenants writes multiple persisted read models with optimistic concurrency. This story records the exception and removes surrounding duplicated SDK plumbing; a future platform seam can retire the bespoke `/project` route.

## Verification

**Commands:**
- `dotnet test tests/Hexalith.EventStore.Sample.Tests/ --configuration Release --no-restore -m:1` -- passed: 82/82.
- `dotnet test tests/Hexalith.EventStore.DomainService.Tests/ --configuration Release --no-restore` -- passed: 68/68.
- `dotnet test tests/Hexalith.EventStore.AppHost.Tests/ --configuration Release` -- passed: 40/40.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.IntegrationTests/ --configuration Release --filter "FullyQualifiedName~Health" -p:HexalithEventStoreFromSource=true -p:HexalithCommonsFromSource=false -p:HexalithMemoriesFromSource=false -p:HexalithFrontComposerFromSource=false -p:Version=3.41.0 -m:1` -- passed: 5/5.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.Server.Tests/ --configuration Release --filter "FullyQualifiedName~EventPublicationConfigurationTests" -p:HexalithEventStoreFromSource=true -p:HexalithCommonsFromSource=false -p:HexalithMemoriesFromSource=false -p:HexalithFrontComposerFromSource=false -m:1` -- passed: 23/23.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.Server.Tests/ --configuration Release --filter "FullyQualifiedName~Configuration|FullyQualifiedName~Projection|FullyQualifiedName~Query" -p:HexalithEventStoreFromSource=true -p:HexalithCommonsFromSource=false -p:HexalithMemoriesFromSource=false -p:HexalithFrontComposerFromSource=false -p:Version=3.41.0 -m:1` -- passed: 503/503. Without the explicit `Version=3.41.0`, the mixed Tenants/EventStore source-package graph builds `Hexalith.EventStore.Gateway` as `3.31.0.0` while tests request `3.41.0.0`.
- `dotnet test references/Hexalith.Tenants/tests/Hexalith.Tenants.Client.Tests/ --configuration Release -p:HexalithEventStoreFromSource=true -p:HexalithCommonsFromSource=false -p:HexalithMemoriesFromSource=false -p:HexalithFrontComposerFromSource=false -p:Version=3.41.0 -m:1` -- passed: 48/48.
- `dotnet build Hexalith.EventStore.slnx --configuration Release --no-restore -m:1` -- passed: 0 warnings, 0 errors.
- `git diff --check && git -C references/Hexalith.Tenants diff --check` -- passed.

**Notes:**
- A parallel verification attempt caused the known Tenants version mismatch while another test build wrote shared root outputs, and one concurrent Sample run was interrupted after its test host stopped producing output. The affected suites were rerun serially and passed.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R7 — FR7 in the approved v6 planning sources.
- R14 — NFR6 in the approved v6 planning sources.
