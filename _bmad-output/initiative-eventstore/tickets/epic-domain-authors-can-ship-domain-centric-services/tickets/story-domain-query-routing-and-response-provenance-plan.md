---
ticket: 2
status: done
type: feature
v6_key: 1-2-domain-query-routing-and-response-provenance
---

# Story 1.2: Domain Query Handler Routing

> Historical execution artifact. The July 15 restructure reissues the active story as
> `1-2-domain-query-routing-and-response-provenance.md`; the completed implementation and
> review evidence in this file remains authoritative for the original routing slice.

Status: ready-for-dev

## Story

As a domain author,
I want domain queries to be implemented as plain query handlers and routed by the platform,
so that my domain can expose query behavior without hosting a custom projection/query actor.

## Correct-Course Reconciliation

This story is created after the approved 2026-07-05 query metadata sequencing correction. The active scope is not the older A7-only "handler dispatch" scope from the June 2 proposal. Story 1.2 now owns the platform metadata path required by downstream query/read-model/API work: `QueryResponseMetadata` propagation, gateway metadata merge rules, freshness-policy fail-closed behavior, and typed client metadata exposure.

Superseded scope is explicitly excluded from implementation:
- Do not defer query metadata propagation to deleted Story 7.6.
- Do not treat generated REST/UI metadata as production-backed until the real gateway path preserves it.
- Do not move Tenants adoption into this story; Tenants migration belongs to Story 1.6 and later Epic 2 proof work.
- Do not absorb Story 1.3 cursor/read-model work. This story must preserve existing `QueryPagingMetadata` when producers supply it and avoid claiming request paging echo as authoritative evidence.

Sources: `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-05-query-metadata-sequencing.md`, `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-05-query-metadata-propagation.md`, `_bmad-output/initiative-eventstore/archive-v6/epics.md`, `_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md`.

## Acceptance Criteria

1. Given a domain module registers one or more `IDomainQueryHandler` implementations, when `AddEventStoreDomainService()` runs, then handlers are discovered and registered by domain and query type, and duplicate or unsupported query routes fail predictably without manual switch-based dispatch.

2. Given the domain-service SDK exposes operational index metadata, when the gateway reads `/admin/operational-index-metadata`, then handler-served query types are advertised per domain, and the gateway persists or caches that metadata for routing decisions.

3. Given the gateway receives a query for a handler-served domain/query type, when `HandlerAwareQueryRouter` resolves the route, then it invokes the target domain service `/query` endpoint, and it falls back to the projection-actor router when no handler is declared.

4. Given a domain query handler or projection actor returns query metadata, when the result crosses `QueryResult`, `QueryRouterResult`, `SubmitQueryResult`, `SubmitQueryResponse`, and `EventStoreQueryResult`, then `QueryResponseMetadata` is preserved additively through each platform type, and the gateway no longer drops domain-produced freshness, projection version, paging, warning, or degraded-state metadata.

5. Given the gateway creates HTTP response metadata, when domain metadata and gateway metadata both exist, then metadata is merged by explicit rules: domain/projection evidence wins for freshness, projection version, paging, degraded state, and warnings; gateway ETag header value wins for the HTTP validator; gateway fills `ServedAt` only when absent; `IsNotModified` is set by the HTTP outcome.

6. Given freshness metadata is unavailable, when a query response is returned or `RequireFresh` / `MaxStaleness` is requested, then freshness is represented as unknown, not current, and freshness-dependent requests fail closed according to the existing `query_projection_stale` taxonomy instead of silently treating unknown freshness as current.

7. Given query routing is tested, when focused unit tests execute, then domain-side dispatch, operational metadata capture, handler-aware routing, fallback behavior, metadata propagation, gateway merge behavior, typed client metadata exposure, and backward-compatible projection-actor routing are verified.

## Tasks / Subtasks

- [ ] Preserve and harden domain-side handler discovery and dispatch. (AC: 1)
  - [ ] Keep `IDomainQueryHandler` in `src/Hexalith.EventStore.DomainService` as the domain author seam.
  - [ ] Add or verify duplicate handler behavior for same domain/query type. If duplicates are currently accepted by first-match behavior, make failure deterministic and covered by tests.
  - [ ] Keep `/query` mapped by `MapEventStoreDomainService()` and returning `QueryResult`.

- [ ] Preserve and test operational metadata capture. (AC: 2)
  - [ ] Keep `AdminOperationalIndexMetadata.DomainMetadata.QueryTypes` additive and backward compatible.
  - [ ] Keep gateway materialization of `admin:query-types:{domain}` through `AdminOperationalIndexHostedService`.
  - [ ] Add tests that prove multiple metadata sources merge query types without losing command/event/projection catalog data.

- [ ] Preserve and harden handler-aware routing. (AC: 3)
  - [ ] Keep `AddEventStoreDomainQueryRouting()` registered after server query-router registration so the `HandlerAwareQueryRouter` decorator wins.
  - [ ] Verify handler-based queries call `IDomainQueryInvoker` and non-handler queries delegate to the projection actor path unchanged.
  - [ ] Preserve cancellation propagation and fail-safe registry behavior: metadata read failures must route to the projection actor path, not create false handler support.

- [ ] Add `QueryResponseMetadata` to every platform query result hop. (AC: 4)
  - [ ] Add an optional `Metadata` member to `QueryResult` as an additive `DataMember` without changing its pinned DataContract namespace.
  - [ ] Add optional metadata to `QueryRouterResult` and `SubmitQueryResult`.
  - [ ] Pass metadata through `QueryRouter`, `HandlerAwareQueryRouter`, `SubmitQueryHandler`, and `QueriesController`.
  - [ ] Preserve source compatibility by adding optional parameters/defaults where records are positional.

- [ ] Implement gateway metadata merge rules. (AC: 5, 6)
  - [ ] In `QueriesController`, merge producer metadata with gateway metadata instead of replacing it.
  - [ ] Treat producer metadata as authoritative for `IsStale`, `ProjectionVersion`, `Paging`, `IsDegraded`, and `WarningCodes`.
  - [ ] Use the selected strong ETag header value for `QueryResponseMetadata.ETag`; fill it only when the producer omitted ETag or when the HTTP validator must win.
  - [ ] Fill `ServedAt` only when absent; set `IsNotModified` from the HTTP outcome.
  - [ ] Do not infer `ProjectionVersion` from ETag unless a projection explicitly produced that value.
  - [ ] Do not treat request `Paging` echo as proof of total count, next cursor, or page completeness.
  - [ ] Keep missing freshness as `IsStale = null`; do not serialize false/current by default.
  - [ ] For explicit freshness policy, either enforce against authoritative metadata or fail closed with `query_projection_stale`; never return a current-looking response when freshness is unknown.

- [ ] Preserve typed client metadata exposure. (AC: 4, 5, 7)
  - [ ] Keep `EventStoreGatewayClient.NormalizeMetadata` additive: it may fill ETag and `IsNotModified`, but it must not overwrite producer freshness, projection version, paging, degraded state, or warning codes.
  - [ ] Verify both `SubmitQueryAsync` and `SubmitQueryAsync<T>` expose identical metadata.
  - [ ] Verify `304` returns metadata with `IsNotModified = true` and the normalized strong ETag.

- [ ] Add focused tests. (AC: 1-7)
  - [ ] Contracts tests: `QueryResult` DataContract round-trip with and without metadata; old-shape/missing metadata remains valid.
  - [ ] DomainService tests: duplicate handler detection or deterministic failure; `/query` metadata survives dispatcher results.
  - [ ] Query routing tests: handler path and projection path both preserve metadata.
  - [ ] Server pipeline tests: `SubmitQueryHandler` passes metadata through and preserves existing failure classification.
  - [ ] Controller tests: merge rules, unknown freshness, explicit freshness policy fail-closed, request paging not treated as authoritative evidence.
  - [ ] Client tests: untyped/typed metadata preservation and `304` metadata.

- [ ] Update documentation only where behavior becomes real. (AC: 4-6)
  - [ ] Update `docs/reference/query-api.md` Projection Evidence Metadata after implementation, replacing the current warning that rich freshness/projection evidence is not guaranteed end to end.
  - [ ] Keep docs support-safe: no cursor internals, ETag internals, raw metadata, or raw payload examples as operational guidance.

## Dev Notes

### Current State

Existing handler-routing foundation is already present:
- `src/Hexalith.EventStore.DomainService/IDomainQueryHandler.cs` defines the domain author seam.
- `src/Hexalith.EventStore.DomainService/DomainQueryDispatcher.cs` resolves the first matching handler by domain/query type and currently returns `QueryResult.Failure(...)` when none matches.
- `src/Hexalith.EventStore.DomainService/EventStoreDomainServiceExtensions.cs` discovers handlers and maps `POST /query`.
- `src/Hexalith.EventStore.DomainService/AdminOperationalIndexMetadata.cs` reports handler query types in operational metadata.
- `src/Hexalith.EventStore/Indexes/AdminOperationalIndexHostedService.cs` writes `admin:query-types:{domain}`.
- `src/Hexalith.EventStore/Queries/HandlerAwareQueryRouter.cs` decorates `IQueryRouter` and routes handler-supported queries through `IDomainQueryInvoker`.
- `src/Hexalith.EventStore/Program.cs` calls `builder.Services.AddEventStoreDomainQueryRouting()`.

Current metadata gap:
- `src/Hexalith.EventStore.Contracts/Queries/QueryResponseMetadata.cs` already contains ETag, not-modified, stale, degraded, projection version, served-at, paging, and warning-code fields.
- `src/Hexalith.EventStore.Contracts/Queries/QueryResult.cs` does not carry `QueryResponseMetadata`, so domain/projection metadata cannot cross the DAPR actor/domain-service boundary today.
- `src/Hexalith.EventStore.Server/Queries/QueryRouterResult.cs` and `src/Hexalith.EventStore.Server/Pipeline/Queries/SubmitQuery.cs` do not carry metadata.
- `src/Hexalith.EventStore/Controllers/QueriesController.cs` currently synthesizes metadata from ETag/current time/request paging and can drop producer evidence.
- `src/Hexalith.EventStore.Client/Gateway/EventStoreGatewayClient.cs` already exposes metadata on `EventStoreQueryResult` and typed results; it must preserve richer metadata, not replace it.

Existing freshness behavior:
- `src/Hexalith.EventStore/Validation/SubmitQueryRequestValidator.cs` currently rejects explicit freshness policy fields as reserved and uses `QueryProblemReasonCodes.ProjectionStale`.
- `docs/reference/query-api.md` documents `query_projection_stale` as the fail-closed taxonomy and states rich freshness/projection evidence is not yet guaranteed end to end. Update it only after this story makes that true.

### Architecture Compliance

- Follow Architecture AD-14: query evidence crosses the gateway as `QueryResponseMetadata`, not payload-specific fields.
- Preserve AD-3: the EventStore gateway remains the command/query policy boundary.
- Preserve AD-2: domain modules remain domain-centric; do not add domain-specific routing switches or actors for this story.
- Preserve AD-12: tests that claim high-risk evidence must inspect state/read-model/end-state where applicable. This story is mostly Tier 1 unit coverage; any integration claim must go beyond status-code smoke tests.
- Do not modify submodule files for this story.

### Files Expected To Change

Likely updates:
- `src/Hexalith.EventStore.Contracts/Queries/QueryResult.cs`
- `src/Hexalith.EventStore.Server/Queries/QueryRouterResult.cs`
- `src/Hexalith.EventStore.Server/Queries/QueryRouter.cs`
- `src/Hexalith.EventStore.Server/Pipeline/Queries/SubmitQuery.cs`
- `src/Hexalith.EventStore.Server/Pipeline/SubmitQueryHandler.cs`
- `src/Hexalith.EventStore/Queries/HandlerAwareQueryRouter.cs`
- `src/Hexalith.EventStore/Controllers/QueriesController.cs`
- `src/Hexalith.EventStore.Client/Gateway/EventStoreGatewayClient.cs`
- `docs/reference/query-api.md`

Likely tests:
- `tests/Hexalith.EventStore.Contracts.Tests/Queries/ProjectionAdapterContractTests.cs`
- `tests/Hexalith.EventStore.DomainService.Tests/EventStoreDomainServiceExtensionsTests.cs`
- `tests/Hexalith.EventStore.QueryRouting.Tests/HandlerAwareQueryRouterTests.cs`
- `tests/Hexalith.EventStore.Server.Tests/Pipeline/Queries/SubmitQueryTests.cs`
- `tests/Hexalith.EventStore.Server.Tests/Pipeline/Queries/SubmitQueryHandlerTests.cs`
- `tests/Hexalith.EventStore.Server.Tests/Controllers/QueriesControllerTests.cs`
- `tests/Hexalith.EventStore.Client.Tests/Gateway/EventStoreGatewayClientTests.cs`

### Patterns To Preserve

- C# files stay single-type where new types are added.
- Use file-scoped namespaces, Allman braces, nullable-safe boundary validation, and `ConfigureAwait(false)` on awaited calls.
- Use Shouldly assertions and NSubstitute in tests; do not add raw `Assert.*` in new tests.
- Use `Hexalith.EventStore.slnx` for restore/build only. Run test projects individually.
- Do not add package versions to `.csproj`; versions are centralized in `Directory.Packages.props` and imported Hexalith build props.
- Query IDs/correlation IDs remain ULIDs or non-whitespace aggregate IDs per existing rules; never introduce `Guid.TryParse` validation for EventStore identifiers.

### Version And External Documentation Notes

Repo-pinned versions win. Current local package pins include .NET SDK `10.0.302`, Aspire `13.4.6`, Dapr client/ASP.NET/actors `1.18.4`, MediatR `14.2.0`, FluentValidation `12.1.1`, xUnit v3 `3.2.2`, Shouldly `4.3.0`, and NSubstitute `6.0.0-rc.1`.

External docs checked on 2026-07-06:
- Microsoft `DataContractSerializer` .NET 10 docs: adding metadata to `QueryResult` must remain additive and preserve old serialized shapes. https://learn.microsoft.com/en-us/dotnet/api/system.runtime.serialization.datacontractserializer?view=net-10.0
- Microsoft ASP.NET Core response header docs: ETag remains an HTTP response header owned by the gateway. https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.http.headers.responseheaders?view=aspnetcore-10.0
- Dapr .NET client service invocation docs: current `DaprClient.CreateInvokeMethodRequest` plus `HttpClient` service-invocation pattern remains valid. https://docs.dapr.io/developing-applications/sdks/dotnet/dotnet-client/
- Dapr service invocation docs: invoked services are addressed by application ID and method path; keep `/query` as the domain-service method. https://docs.dapr.io/developing-applications/building-blocks/service-invocation/howto-invoke-discover-services/

### Previous Story Intelligence

Story 1.1 (`_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-canonical-domain-service-sdk-host-plan.md`) completed the canonical DomainService SDK host contract and review patches. Carry forward:
- Keep `AddEventStoreDomainService()` / `UseEventStoreDomainService()` as the canonical host shape.
- Preserve SDK route-table tests and method-aware `/project` preservation behavior.
- Do not reintroduce Sample DAPR or host boilerplate.
- Continue using guardrail tests for domain-module authoring instead of broad implementation rewrites.

Recent commits:
- `385954ee feat(domain-service): add canonical SDK host` introduced the 1.1 host hardening and tests.
- `a897fb21 feat: Implement Correct-Course Story Rewrite Gate and Domain-Owned Contracts Library Guidance` is the process change that makes this story rewrite mandatory.
- `b1f09312 Update submodule references and add sprint change proposal for query metadata sequencing` is the source of this story's expanded metadata scope.

## Project Structure Notes

This is platform code in EventStore-owned projects. Do not edit `references/Hexalith.Tenants` or other submodules in this story. Do not create new `*.AppHost`, `*.Aspire`, or `*.ServiceDefaults` projects. Do not move generated REST metadata work from Story 2.2 into this story; if docs mention generated headers, keep it to the platform metadata contract this story makes available.

No UI implementation is in scope. The UX impact is indirect: downstream UIs must treat missing freshness as unknown and must not display cursor/ETag internals. This story supplies the metadata path those UIs will consume later.

## Testing Requirements

Recommended validation commands:

```bash
dotnet build Hexalith.EventStore.slnx --configuration Release
dotnet test tests/Hexalith.EventStore.Contracts.Tests/
dotnet test tests/Hexalith.EventStore.Client.Tests/
dotnet test tests/Hexalith.EventStore.DomainService.Tests/
dotnet test tests/Hexalith.EventStore.QueryRouting.Tests/
dotnet test tests/Hexalith.EventStore.Server.Tests/
```

`tests/Hexalith.EventStore.Server.Tests/` is known to have a pre-existing CA2007 warnings-as-errors build issue in the baseline. If it still blocks execution, document the exact failure and run all other focused test projects above. Do not use solution-level `dotnet test`.

## References

- `_bmad-output/initiative-eventstore/archive-v6/epics.md` - Epic 1, Story 1.2 active acceptance criteria.
- `_bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md` - FR4 domain query-handler seam and metadata propagation.
- `_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md` - AD-14 query evidence metadata flow and merge rules.
- `_bmad-output/initiative-eventstore/ux.md` - projection-confirmed/support-safe downstream state.
- `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-05-query-metadata-propagation.md`
- `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-05-query-metadata-sequencing.md`
- `_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-canonical-domain-service-sdk-host-plan.md`
- `docs/reference/query-api.md`
- `docs/operations/query-operational-evidence.md`
- `src/Hexalith.EventStore.Contracts/Queries/QueryResponseMetadata.cs`
- `src/Hexalith.EventStore.Contracts/Queries/QueryResult.cs`
- `src/Hexalith.EventStore/Controllers/QueriesController.cs`
- `src/Hexalith.EventStore.Client/Gateway/EventStoreGatewayClient.cs`

## Open Questions

None blocking. The implementation can choose whether explicit freshness policy is enforced after query execution when authoritative metadata exists or rejected before execution until enough metadata producers exist. In either case, the result must fail closed with `query_projection_stale` and must not represent unknown freshness as current.

## Dev Agent Record

### Agent Model Used

TBD by dev agent.

### Debug Log References

### Completion Notes List

### File List

## Completion Note

Ultimate context engine analysis completed - comprehensive developer guide created.


## Migrated epic acceptance criteria

**Given** a domain service contains one or more `IDomainQueryHandler` implementations
**When** its SDK host starts
**Then** handlers are discovered and registered by domain and query type
**And** duplicate routes fail deterministically rather than selecting the first match.

**Given** handler routes have been discovered
**When** operational index metadata is advertised and materialized by the gateway
**Then** every supported query type is included without losing command, event, aggregate, or projection metadata
**And** unavailable or invalid handler metadata causes safe fallback rather than unsafe handler routing.

**Given** a submitted query matches an advertised handler route
**When** `HandlerAwareQueryRouter` selects the execution path
**Then** it invokes the domain handler through `/query` and stamps the response `HandlerComputed`
**And** unsupported queries continue through the projection-actor route and are stamped `ProjectionBacked`.

**Given** query metadata crosses the platform
**When** it passes through `QueryResult`, `QueryRouterResult`, `SubmitQueryResult`, `SubmitQueryResponse`, and `EventStoreQueryResult`
**Then** provenance, freshness, projection version, paging, degraded state, warnings, ETag, served-at, and not-modified evidence are propagated additively
**And** existing public constructors, factories, deconstruction, DataContract payloads, and legacy payloads remain compatible.

**Given** the selected route is `HandlerComputed` or `Unknown`
**When** the gateway normalizes the response
**Then** it exposes no projection ETag, projection version, stale state, or projection-confirmed freshness
**And** it preserves unrelated authoritative evidence such as served-at, paging, degraded state, and warning codes.

**Given** the selected route is `ProjectionBacked`
**When** genuine persisted read-model evidence is returned
**Then** projection version and freshness traverse the complete production query path unchanged
**And** the HTTP ETag remains an opaque representation validator rather than being interpreted as projection version or lifecycle evidence.

**Given** a conditional request or explicit freshness policy
**When** route provenance is not authoritatively `ProjectionBacked`
**Then** the gateway does not return a projection-derived `304` or validator
**And** `RequireFresh` or `MaxStaleness` fails closed using `query_projection_stale` unless the required authoritative evidence is available.

**Given** raw and typed .NET gateway clients receive query responses
**When** provenance is present, missing, invalid, duplicated, or contradictory
**Then** canonical provenance is preserved when trustworthy and otherwise normalized to `Unknown`
**And** projection-looking evidence is removed whenever provenance cannot support it.

**Given** Story 1.2 validation runs
**When** the Release build, focused contract, client, domain-service, query-routing, server tests, and persisted-path gateway proof execute
**Then** routing, fallback, compatibility, provenance, freshness, and conditional-request behavior pass under warnings-as-errors
**And** the real-path proof covers handler execution, persisted projection evidence, strong ETag/`304`, and legacy provenance defaulting to `Unknown`.

## Prior builds


### spec-1-2-domain-query-handler-routing.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-1-2-domain-query-handler-routing.md

<intent-contract>

## Intent

**Problem:** Domain query handlers can already be discovered and routed, but duplicate handler routes are silently first-match and producer query metadata is dropped before it reaches gateway clients. This blocks downstream freshness, projection-version, paging, degraded-state, and warning evidence from being trusted.

**Approach:** Harden the existing handler route table and operational metadata path, then add `QueryResponseMetadata` as an additive hop through domain/projection `QueryResult`, router results, pipeline results, gateway response merge rules, and typed client exposure.

## Boundaries & Constraints

**Always:** Preserve `IDomainQueryHandler` as the author seam; keep `/query` on `MapEventStoreDomainService()`; keep `HandlerAwareQueryRouter` as a decorator over the projection actor route; preserve DataContract namespace/source compatibility with optional members; treat missing freshness as unknown; use `.slnx` only for restore/build and run tests by project.

**Block If:** Metadata propagation requires changing existing public query payload shapes in a non-additive way, changing DAPR actor method names, modifying submodule files, or deciding a new freshness taxonomy outside `query_projection_stale`.

**Never:** Do not move Story 1.3 read-model/cursor work into this story; do not implement generated REST/UI metadata behavior; do not route Tenants reads or migrate Tenants; do not infer projection version from ETag; do not treat request paging echo as authoritative page evidence.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|---------------|----------------------------|----------------|
| Handler route | Domain service has one handler for `(domain, queryType)` | `/query` and gateway handler routing invoke that handler and preserve its payload, projection type, and metadata | No error expected |
| Duplicate handler route | Two handlers claim same domain/query type | Startup/dispatch fails deterministically with a clear duplicate-route error instead of first-match behavior | Build/test failure proves duplicate is rejected |
| Unsupported route | No handler metadata exists or registry read fails | Gateway delegates to projection actor route unchanged | Registry failure is fail-safe, not handler support |
| Producer metadata | Handler or projection actor returns metadata | `QueryResult` -> `QueryRouterResult` -> `SubmitQueryResult` -> `SubmitQueryResponse` -> client preserves metadata additively | Malformed/missing payload behavior remains unchanged |
| Gateway merge | Producer and gateway metadata both exist | Producer wins for freshness, projection version, paging, degraded state, warnings; gateway strong ETag wins HTTP validator; gateway fills `ServedAt` only if absent; HTTP outcome sets `IsNotModified` | Unknown freshness stays `null`; explicit freshness policy fails closed |

</intent-contract>

## Code Map

- `src/Hexalith.EventStore.DomainService/EventStoreDomainServiceExtensions.cs` -- query handler discovery and deterministic duplicate-route validation.
- `src/Hexalith.EventStore.DomainService/DomainQueryDispatcher.cs` -- `/query` runtime dispatch and metadata-preserving handler result path.
- `src/Hexalith.EventStore.DomainService/AdminOperationalIndexMetadata.cs` -- handler-served query type advertisement.
- `src/Hexalith.EventStore/Indexes/AdminOperationalIndexHostedService.cs` -- gateway materialization and merge of `admin:query-types:{domain}`.
- `src/Hexalith.EventStore/Queries/DaprDomainQueryHandlerRegistry.cs` -- fail-safe query type lookup cache for handler-aware routing.
- `src/Hexalith.EventStore.Contracts/Queries/QueryResult.cs` -- additive DataContract metadata member for actor/domain-service boundaries.
- `src/Hexalith.EventStore.Server/Queries/QueryRouterResult.cs` and `src/Hexalith.EventStore.Server/Pipeline/Queries/SubmitQuery.cs` -- internal metadata hops.
- `src/Hexalith.EventStore.Server/Queries/QueryRouter.cs`, `src/Hexalith.EventStore/Queries/HandlerAwareQueryRouter.cs`, and `src/Hexalith.EventStore.Server/Pipeline/SubmitQueryHandler.cs` -- actor, handler, and MediatR propagation.
- `src/Hexalith.EventStore/Controllers/QueriesController.cs` -- gateway metadata merge and freshness fail-closed policy.
- `src/Hexalith.EventStore.Client/Gateway/EventStoreGatewayClient.cs` -- additive normalization and typed/untyped metadata parity.
- `src/Hexalith.EventStore.Server/Actors/CachingProjectionActor.cs` -- audit cache-hit behavior so metadata is not lost or made misleading.
- `docs/reference/query-api.md` -- replace outdated warning only after the end-to-end metadata path is real.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.EventStore.DomainService/EventStoreDomainServiceExtensions.cs` and `src/Hexalith.EventStore.DomainService/DomainQueryDispatcher.cs` -- reject duplicate `(Domain, QueryType)` handler routes deterministically while keeping unsupported queries as `QueryResult.Failure`.
- [x] `src/Hexalith.EventStore.DomainService/AdminOperationalIndexMetadata.cs`, `src/Hexalith.EventStore/Indexes/AdminOperationalIndexHostedService.cs`, and `src/Hexalith.EventStore/Queries/DaprDomainQueryHandlerRegistry.cs` -- preserve query-type advertisement, merged catalog data, state-key materialization, cache behavior, and fail-safe fallback.
- [x] `src/Hexalith.EventStore.Contracts/Queries/QueryResult.cs` -- add optional `QueryResponseMetadata? Metadata` as an additive `DataMember`; update factory methods without breaking existing positional callers.
- [x] `src/Hexalith.EventStore.Server/Queries/QueryRouterResult.cs`, `src/Hexalith.EventStore.Server/Pipeline/Queries/SubmitQuery.cs`, `src/Hexalith.EventStore.Server/Queries/QueryRouter.cs`, `src/Hexalith.EventStore/Queries/HandlerAwareQueryRouter.cs`, and `src/Hexalith.EventStore.Server/Pipeline/SubmitQueryHandler.cs` -- propagate metadata through projection-actor and handler-aware routes.
- [x] `src/Hexalith.EventStore/Controllers/QueriesController.cs` -- merge producer and gateway metadata by AD-14 rules, leave unknown freshness as `null`, fail closed for explicit freshness policy when freshness is unknown/stale, and avoid inventing authoritative paging evidence from request inputs.
- [x] `src/Hexalith.EventStore.Client/Gateway/EventStoreGatewayClient.cs` -- keep normalization additive and prove typed/untyped query results expose the same metadata, including `304` not-modified metadata.
- [x] `docs/reference/query-api.md` -- document the implemented evidence contract and keep cursor, ETag, and raw metadata internals support-safe.
- [x] `tests/Hexalith.EventStore.Contracts.Tests/`, `tests/Hexalith.EventStore.DomainService.Tests/`, `tests/Hexalith.EventStore.QueryRouting.Tests/`, `tests/Hexalith.EventStore.Server.Tests/`, and `tests/Hexalith.EventStore.Client.Tests/` -- add focused coverage for the matrix and acceptance criteria.

**Acceptance Criteria:**
- Given discovered domain query handlers, when the SDK host starts, then handler routes are registered by domain/query type and duplicate routes fail predictably.
- Given operational metadata from one or more domain services, when gateway indexes are materialized, then handler query types merge without losing command, event, aggregate, or projection catalog data.
- Given a handler-supported query, when routed by the gateway, then `IDomainQueryInvoker` is used and non-handler queries still use the projection actor route.
- Given handler or projection results include metadata, when results cross every platform query hop, then freshness, projection version, paging, degraded state, warnings, ETag, served-at, and not-modified fields are preserved or merged by explicit rules.
- Given freshness evidence is missing and freshness is requested, when the gateway responds, then it fails closed with `query_projection_stale` instead of returning current-looking metadata.

## Spec Change Log

## Review Triage Log

### 2026-07-06 — Review pass
- intent_gap: 0
- bad_spec: 0
- patch: 11: (high 1, medium 8, low 2)
- defer: 1: (high 0, medium 1, low 0)
- reject: 0
- addressed_findings:
  - `[high]` `[patch]` Appended metadata parameters removed old binary signatures on query result contracts; added compatibility constructors/factory overloads and reflection tests for `QueryResult`, `QueryRouterResult`, and `SubmitQueryResult`.
  - `[medium]` `[patch]` `MaxStaleness` could pass with `IsStale=false` and no age check; enforcement now requires producer `ServedAt` within the requested window and fails closed otherwise.
  - `[medium]` `[patch]` Projection cache hits could reuse old `IsStale=false`/`ServedAt` evidence; cache hits now preserve stable metadata while clearing time-sensitive freshness evidence.
  - `[medium]` `[patch]` Freshness failures could inherit a success ETag header; the controller now enforces freshness before assigning the 200-response ETag header.
  - `[medium]` `[patch]` Client metadata ETag precedence contradicted docs; `EventStoreGatewayClient` now lets the HTTP strong ETag override body metadata and tests assert that behavior.
  - `[medium]` `[patch]` Failure metadata on `QueryResult.Failure` was dropped by router failure paths; projection and handler-aware routers now propagate failure metadata into `QueryRouterResult`.
  - `[medium]` `[patch]` Query-type matching was case-sensitive in `DaprDomainQueryHandlerRegistry` but case-insensitive in dispatch; registry lookup and cached sets now use ordinal-ignore-case semantics.
  - `[medium]` `[patch]` Duplicate query handlers were not rejected during SDK host setup; endpoint mapping now validates registered handler routes before routes are added.
  - `[low]` `[patch]` Duplicate handler detection used a synthetic separator key; shared validation now compares domain/query pairs directly without separator-collision risk.
  - `[low]` `[patch]` Query API docs still assigned projection freshness checks to a future story; the stale sentence was updated to reflect implemented gateway freshness enforcement.
  - `[medium]` `[patch]` Validator still rejected meaningful freshness policies before controller enforcement; it now allows freshness requests and only rejects negative `MaxStaleness`.

### 2026-07-06 — Review pass (follow-up)
- intent_gap: 0
- bad_spec: 0
- patch: 1: (high 0, medium 1, low 0)
- defer: 0
- reject: 16
- addressed_findings:
  - `[medium]` `[patch]` `EnforceFreshnessPolicy` subtracted a caller-controlled `MaxStaleness` from the served-at timestamp (`servedAt.Subtract(maxStaleness)`); a very large `MaxStaleness` (e.g. `TimeSpan.MaxValue`) with a fresh producer `ServedAt` underflowed `DateTimeOffset.MinValue` and threw an unhandled `ArgumentOutOfRangeException` (HTTP 500 instead of a clean freshness outcome). Now compares the age as a bounded `TimeSpan` difference (`servedAt - producerServedAt <= maxStaleness`) — algebraically identical for valid inputs, overflow-safe for any `MaxStaleness` — and added a `TimeSpan.MaxValue` regression test in `QueriesControllerTests`.
- reject rationale (notable): request-paging-echo removal, validation no longer blanket-rejecting freshness, cache-hit clearing of time-sensitive `IsStale`/`ServedAt`, and `MaxStaleness == 0` failing closed are all intent-contract-mandated behavior; the "missing `[DataMember(Order)]`" finding is a false premise (0 of 36 `DataMember`s in the Contracts project use `Order` — appending order would be inconsistent with the repo convention); router metadata dropped on missing/malformed-payload paths and the client ETag/`IsNotModified` divergences have no consumer-visible effect (`SubmitQueryHandler` throws without router-failure metadata; the gateway always sets `IsNotModified=false` on 200); the domain-key casing gap is unreachable because the request validator forces lowercase domains.

## Design Notes

Existing handler routing is the foundation. Treat this as hardening and metadata propagation, not a new routing architecture. Add optional record parameters at the end of existing positional contracts where possible, and keep `QueryResponseMetadata` as the single evidence carrier.

## Verification

**Commands:**
- `dotnet build Hexalith.EventStore.slnx --configuration Release` -- expected: succeeds with warnings as errors.
- `dotnet test tests/Hexalith.EventStore.Contracts.Tests/` -- expected: query contract/DataContract tests pass.
- `dotnet test tests/Hexalith.EventStore.Client.Tests/` -- expected: client metadata tests pass.
- `dotnet test tests/Hexalith.EventStore.DomainService.Tests/` -- expected: handler discovery/dispatch/metadata tests pass.
- `dotnet test tests/Hexalith.EventStore.QueryRouting.Tests/` -- expected: handler-aware routing tests pass.
- `dotnet test tests/Hexalith.EventStore.Server.Tests/` -- expected: focused server tests pass, or document the known pre-existing CA2007 blocker exactly.

## Auto Run Result

Status: `done`

Summary:
- Implemented deterministic duplicate domain/query handler route validation at SDK endpoint mapping, admin metadata generation, and runtime dispatch.
- Propagated optional `QueryResponseMetadata` through domain/projection results, router results, MediatR query results, gateway response metadata, and gateway client normalization.
- Enforced explicit freshness policies fail-closed, including `MaxStaleness` age checks, while keeping unknown freshness as `null` when no policy is requested.
- Added compatibility overloads for existing public query result signatures and focused tests for metadata propagation, ETag precedence, failure metadata, cache-hit freshness normalization, and route validation.
- Updated query API documentation and logged one deferred route-provenance gap in `_bmad-output/implementation-artifacts/deferred-work.md`.

Review Findings:
- Patched 11 review findings: 1 high, 8 medium, 2 low.
- Deferred 1 medium finding: handler-backed query routes need an explicit provenance contract before gateway projection ETag fallback can be made route-aware.

Verification:
- `dotnet test tests/Hexalith.EventStore.Contracts.Tests/` -- passed.
- `dotnet test tests/Hexalith.EventStore.QueryRouting.Tests/` -- passed.
- `dotnet test tests/Hexalith.EventStore.DomainService.Tests/` -- passed.
- `dotnet test tests/Hexalith.EventStore.Client.Tests/` -- passed.
- `dotnet test tests/Hexalith.EventStore.Server.Tests/` -- passed.
- `dotnet build Hexalith.EventStore.slnx --configuration Release` -- passed with 0 warnings and 0 errors.
- `git diff --check` -- passed.

Residual Risks:
- Handler-backed query responses still need route provenance so the gateway can decide whether projection ETags are valid for that response path.
- Follow-up review is recommended because review rework touched public query contract compatibility, freshness enforcement, and startup route validation.

### Follow-up review pass — 2026-07-06

Ran an independent adversarial + edge-case review of the story diff (baseline `2289f3fd`..HEAD). Triage: 1 medium patch, 0 intent_gap, 0 bad_spec, 0 defer, 16 reject.

- Patched: `EnforceFreshnessPolicy` could throw an unhandled `ArgumentOutOfRangeException` (HTTP 500) when a caller supplied a very large `MaxStaleness` (up to `TimeSpan.MaxValue`) alongside a fresh producer `ServedAt`, because it subtracted the `TimeSpan` from the served-at timestamp and underflowed `DateTimeOffset.MinValue`. Now compares the age as a bounded `TimeSpan` difference (`servedAt - producerServedAt <= maxStaleness`), which is algebraically identical for valid inputs and overflow-safe for any `MaxStaleness`. Added a `TimeSpan.MaxValue` regression test.
- Files changed this pass: `src/Hexalith.EventStore/Controllers/QueriesController.cs` (freshness age comparison hardened) and `tests/Hexalith.EventStore.Server.Tests/Controllers/QueriesControllerTests.cs` (regression test).
- Rejected findings were either intent-contract-mandated behavior (paging-echo removal, freshness fail-closed on unknown/zero staleness, cache-hit clearing of time-sensitive freshness), a false premise (`DataMember(Order)` is used nowhere in the Contracts project — 0 of 36 members), or had no consumer-visible effect (router-failure metadata is discarded by `SubmitQueryHandler`; the domain-key casing gap is unreachable because the request validator forces lowercase domains).
- Verification: `dotnet build Hexalith.EventStore.slnx -c Release` → 0 warnings / 0 errors; `Server.Tests` 2244 passed / 25 skipped, `Contracts.Tests` 562, `Client.Tests` 489, `DomainService.Tests` 47, `QueryRouting.Tests` 5 — all green.
- No further follow-up review recommended: the single fix is localized and semantically preserving with a regression test.

### 1-2-domain-query-routing-and-response-provenance.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/1-2-domain-query-routing-and-response-provenance.md

# Story 1.2: Domain Query Routing And Response Provenance

Status: done

## Reissue Decision

The July 15 approved restructure merges the completed domain-query routing work with the
completed EventStore-owned query-provenance enforcement formerly tracked as Story 2.8.
The historical files above retain the implementation, test commands, reviews, and exact
runtime evidence. This reissue changes planning ownership only; it does not reopen them.

## Preserved Acceptance Boundary

- Domain query handlers are discovered, advertised through operational metadata, invoked
  through `/query`, and fall back to the projection route when no handler is registered.
- The selected route stamps exactly `ProjectionBacked`, `HandlerComputed`, or `Unknown`;
  consumers never infer provenance from ETag, projection type, payload, or HTTP success.
- Handler-computed and unknown routes expose no projection ETag/version/staleness evidence.
  Projection-backed routes may carry only genuine persisted projection evidence.
- `QueryResponseMetadata` remains additive and compatible through the router, handler,
  gateway, and typed client; freshness-dependent requests fail closed when evidence is
  unavailable.
- Focused routing/compatibility tests plus real gateway-path persisted-state evidence are
  required. The completed parent artifacts record these proofs and their reviews.

## Current Boundary

Generated REST and Tenants consumer rendering is Story 2.11. Tenants producer cleanup is
Story 4.7. Neither may weaken or duplicate this completed platform contract.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R4 — FR4 in the approved v6 planning sources.
- R12 — FR36 in the approved v6 planning sources.
- R16 — NFR8 in the approved v6 planning sources.
- R20 — NFR16 in the approved v6 planning sources.
