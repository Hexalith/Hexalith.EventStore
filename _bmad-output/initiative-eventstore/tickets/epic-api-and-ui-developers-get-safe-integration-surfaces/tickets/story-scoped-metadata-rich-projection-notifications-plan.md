---
status: done
baseline_revision: 404201a9363c1b80121ecbf5e72ca4fb71f6ac79
baseline_commit: 58761c5039c94d81b8d1e576fe77e8a77201bf23
review_loop_iteration: 2
historical_story_id: '2.8'
platform_scope_adopted_by: 1-2-domain-query-routing-and-response-provenance.md
consumer_scope_reissued_as: 2-11-query-provenance-consumption-in-generated-rest-and-tenants.md
ticket: 8
type: feature
v6_key: 2-8-scoped-metadata-rich-projection-notifications
---

# Story 2.8: Query Response Provenance Contract And Route-Aware Gateway ETag

> Historical execution artifact. The completed EventStore platform contract is now part
> of Story 1.2. The remaining generated REST/Tenants consumer boundary is Story 2.11.

<!-- Note: Validation is optional. Run validate-create-story for quality check before dev-story. -->

## Story

As a consumer of platform query metadata,
I want every query response to declare explicit route provenance and the gateway to stop attaching projection ETags to handler-computed responses,
so that generated REST and UI code never present a gateway ETag or fabricated version as projection-backed current/stale evidence.

## Acceptance Criteria

1. **Additive provenance contract.** Query metadata exposes exactly three route classifications: `Unknown`, `ProjectionBacked`, and `HandlerComputed`. `Unknown` is the zero/default value, omitted legacy wire data deserializes as `Unknown`, and the existing public positional constructor/factory/deconstruction signatures remain binary- and source-compatible. The producing route, not a producer claim or `ProjectionType` inference in a consumer, is authoritative.
2. **Handler route is never projection evidence.** A successful response selected by `HandlerAwareQueryRouter` has `ProjectionType == null` and provenance `HandlerComputed`, even if the domain producer supplied a projection type or claimed `ProjectionBacked`. The gateway does not fetch, attach, or expose a projection-actor ETag, `ProjectionVersion`, or `IsStale` by falling back to `request.Domain` or `request.ProjectionType`; unrelated producer evidence (served-at, degraded state, warning codes, and authoritative paging) remains intact.
3. **Projection route carries genuine evidence.** A successful response selected by the projection-actor router has provenance `ProjectionBacked`. When its metadata originates from a persisted `IReadModelFreshness` read, genuine `ProjectionVersion` and `IsStale` values traverse `QueryResult.Metadata -> QueryRouterResult.Metadata -> SubmitQueryResult.Metadata -> SubmitQueryResponse.Metadata -> EventStoreQueryResult.Metadata`. A gateway/self-routing ETag remains an opaque cache validator and is never copied or interpreted as projection version, freshness, or projection-confirmed success.
4. **Conditional requests and freshness are provenance-safe.** A matching self-routing `If-None-Match` value cannot return `304` before the selected route is known. Handler-computed or unknown routes execute and return no projection validator even when the request carries a matching projection ETag. Legitimate projection-backed strong-ETag/`304` behavior remains supported after route selection. `RequireFresh`/`MaxStaleness` fails closed with the existing `query_projection_stale` taxonomy unless provenance is `ProjectionBacked` and the required producer evidence is authoritative.
5. **Consumers fail safe.** The raw gateway, typed/untyped .NET client, generated REST controllers, and UI-facing metadata can distinguish provenance. JSON and the stable `X-Hexalith-Query-Provenance` header use the canonical names `Unknown`, `ProjectionBacked`, and `HandlerComputed` on `200` and bodyless `304` responses; missing or invalid provenance is `Unknown`. Generated REST emits `X-Hexalith-Projection-Version` and `X-Hexalith-Is-Stale` only for `ProjectionBacked`; `HandlerComputed` and `Unknown` render/behave as unknown and never claim projection-confirmed success. Existing ETag, served-at, degraded, warnings, and paging bounds remain intact.
6. **Real-path evidence.** Focused compatibility/branch tests and a Tier 2/3 gateway-path proof cover: (a) a live handler route with no projection ETag/version/stale headers, including a matching incoming self-routing ETag; (b) a projection route backed by persisted read-model state with genuine freshness/version evidence; (c) projection-backed strong ETag and `304`; and (d) missing legacy provenance defaulting to `Unknown`. Manually constructing metadata in a mock is not sufficient evidence for the persisted-path cases.
7. **Correct-Course boundary and green gates.** No file under `references/Hexalith.Tenants` is modified. The Tenants `ProjectionVersion := ETag` producer cleanup remains Story 4.7 and does not block EventStore enforcement; affected handler routes are neutralized as `HandlerComputed`/`Unknown`. Deferred D6 persisted-age work, deleted Story 7.6, unrelated FR34 operations work, package upgrades, and topology changes remain out of scope. Release build and all focused per-project tests pass under warnings-as-errors.

## Tasks / Subtasks

- [x] **Task 1 - Add the backward-compatible provenance contract** (AC: 1, 5)
  - [x] Add `src/Hexalith.EventStore.Contracts/Queries/QueryResponseProvenance.cs` as the sole type in the file. Define explicit stable values with `Unknown = 0`, plus `ProjectionBacked` and `HandlerComputed`; use `DataContract`/`EnumMember` and a dedicated converter that writes only the exact AC5 names and reads missing, null, numeric, case-variant, or unrecognized values as `Unknown` without throwing or elevating provenance. The stock `JsonStringEnumConverter<QueryResponseProvenance>` is insufficient because it accepts numeric/case-variant input and throws on unknown strings.
  - [x] Update `QueryResponseMetadata.cs` with a non-positional `[DataMember]` `Provenance` init property defaulting to `Unknown`. **Do not append a primary-constructor parameter:** Story 1.2 already showed that changing positional record constructors breaks compiled consumers and requires compatibility overload repair.
  - [x] Pin old/new DataContract and JSON behavior in Contracts tests: old payload without provenance -> `Unknown`; all values round-trip; the existing `QueryResponseMetadata` constructor signature remains present; warning-code defensive copying remains unchanged.

- [x] **Task 2 - Make route selection authoritative** (AC: 1-3)
  - [x] Update `HandlerAwareQueryRouter` so every successful handler branch returns `ProjectionType: null` and metadata stamped `HandlerComputed`, overriding any producer provenance while preserving payload, paging, degraded state, warnings, served-at, cancellation, and existing safe failures.
  - [x] Update `QueryRouter` so successful projection-actor branches stamp `ProjectionBacked`, overriding missing/producer provenance while preserving producer metadata and all existing DAPR cancellation/not-found/error classification.
  - [x] Keep `QueryResult`, `QueryRouterResult`, `SubmitQueryResult`, `SubmitQueryResponse`, `SubmitQueryHandler`, and `EventStoreQueryResult` as pass-through carriers unless a test proves a real propagation defect. Do not duplicate provenance fields on every wrapper.

- [x] **Task 3 - Make gateway ETag and freshness behavior route-aware** (AC: 2-5)
  - [x] Refactor `QueriesController` so a conditional match is evaluated only after authoritative route provenance exists. Prefer route-first evaluation over duplicating handler-registry decision logic in the controller.
  - [x] Fetch/compare a projection-actor ETag only for `ProjectionBacked`. Remove the post-route `result.ProjectionType -> request.ProjectionType -> request.Domain` fallback for `HandlerComputed`/`Unknown`; do not call `IETagService` for those routes.
  - [x] Sanitize non-projection routes before policy evaluation/serialization: `ETag = null`, `IsNotModified = null`, `ProjectionVersion = null`, and `IsStale = null`, with no projection-derived HTTP/body ETag; preserve `IsDegraded`, warning codes, paging, and served-at. Never map `ETag` to `ProjectionVersion`.
  - [x] Preserve bounded/mixed/malformed `If-None-Match` handling, its existing decode/miss telemetry, policy/payload cache-safety rules, authorization-before-lookup, tenant/RBAC behavior, ETag-service fail-open behavior, cancellation propagation, and the existing freshness ProblemDetails taxonomy. Undecodable/legacy validators remain cache misses rather than being compared as raw ETags. Set success ETag headers only after freshness enforcement.
  - [x] Emit `X-Hexalith-Query-Provenance` for successful gateway `200` and `304` responses. Missing or unrecognized input must never elevate to `ProjectionBacked`.

- [x] **Task 4 - Enforce provenance in clients and generated REST** (AC: 5)
  - [x] Update `EventStoreGatewayClient` to normalize provenance from the response body/header and preserve it identically in typed and untyped results. For `HandlerComputed` or `Unknown`, clear ETag, `IsNotModified`, `ProjectionVersion`, and `IsStale` while preserving unrelated metadata. A bodyless `304` reads the provenance header and is accepted only for `ProjectionBacked` with a non-wildcard strong ETag; missing, invalid, duplicate, or contradictory provenance fails closed as a gateway error rather than exposing an unsafe not-modified result. On `200`, missing, invalid, duplicate, or contradictory body/header provenance normalizes to `Unknown` and clears projection evidence. Preserve weak-ETag rejection and HTTP ETag precedence as validator-only behavior for projection-backed responses.
  - [x] Update `RestApiControllerEmitter` so generated query actions forward `X-Hexalith-Query-Provenance`, emit ETag/projection-version/stale headers, and return `304` only when metadata is `ProjectionBacked`. A `HandlerComputed` or `Unknown` result that contradictorily carries ETag/`IsNotModified` is sanitized or rejected fail-closed. Preserve bounded strong ETags, paging/degraded/warning headers, support-safe ProblemDetails, gateway-only delegation, and generated code `ConfigureAwait(false)`.
  - [x] Update generated source assertions, compiled generated-controller runtime tests, and Sample API host tests. Existing positive projection-header fixtures must opt into `ProjectionBacked`; add `HandlerComputed` and `Unknown` omission cases.

- [x] **Task 5 - Prove compatibility and real behavior** (AC: 1-6)
  - [x] Extend `ProjectionAdapterContractTests`, `SubmitQueryResponseTests`, `HandlerAwareQueryRouterTests`, `QueryRouterTests`, `SubmitQueryHandlerTests`, `QueriesControllerTests`, `EventStoreGatewayClientTests`, generator tests, and Sample generated-host tests only where their existing assertions are affected.
  - [x] Add the regression that currently escapes: a handler-supported request carrying a matching, decodable self-routing `If-None-Match` must reach the handler, must not call `IETagService`, must not return `304`, and must expose no projection ETag/version/stale evidence.
  - [x] Add `tests/Hexalith.EventStore.IntegrationTests/ContractTests/QueryResponseProvenanceE2ETests.cs` (or the existing contract-test equivalent) for real-path proof. Reuse the live Tenants `list-tenants` handler through EventStore's raw `/api/v1/queries` gateway route without editing the submodule; the generated `GET /api/tenants` surface remains proven by compiled generated-controller runtime tests because the current `tenants-api` Aspire resource has no discoverable HTTP endpoint. Establish a genuinely matching current self-routing validator before the live handler request by first obtaining the strong `counter:tenant-a` validator, then submitting `list-tenants` with tenant `tenant-a`, request `projectionType: counter`, and an empty/cache-eligible payload. That exact scope must have returned pre-route `304` in the old implementation; prove the new implementation reaches the handler, returns `200`, and neutralizes projection-looking metadata. Do not use a validator from a different projection/tenant key, and do not use a payload that the cache-safety guard would skip. Reuse the persisted Sample projection round-trip for projection provenance/strong ETag/`304`; assert the raw bodyless `304` carries `X-Hexalith-Query-Provenance: ProjectionBacked` and is accepted through `EventStoreGatewayClient`.
  - [x] For genuine `IReadModelFreshness` version/stale traversal, use a test-owned persisted read-model fixture and read the value back through `IReadModelStore`, then drive the value through production `QueryRouter`, `SubmitQueryHandler`, `QueriesController` HTTP serialization, and `EventStoreGatewayClient`. A test-owned actor/proxy adapter may source the already-persisted metadata, but tests must not manually construct the carrier wrappers being proved. The Tier 2/3 acceptance proof must inspect persisted read-model/state evidence and assert the exact version/stale values at the client surface. Do **not** add fabricated freshness/version fields to `ProjectionState` or `EventReplayProjectionActor`; that would pull the separately deferred D6 design into this story.

- [x] **Task 6 - Reconcile documentation and run gates** (AC: 5-7)
  - [x] Update `docs/reference/query-api.md` to document `metadata.provenance`, `X-Hexalith-Query-Provenance`, projection-only freshness/version claims, and route-aware conditional requests. Replace the incorrect wording that an ETag is the projection version; it is an opaque validator for the selected representation.
  - [x] Confirm no `references/Hexalith.Tenants` diff and no unrelated root submodule-pointer change. **⚠️ Correction (code review 2026-07-13):** `references/Hexalith.Tenants` is clean, but a `references/Hexalith.FrontComposer` pointer bump (`daa667f8 → 8af6e141`) did ride into the `status: review` commit `59b7b9a8`; accepted as benign concurrent auto-dev-loop contamination (decision 1, keep pointer). Reconcile stale provenance ownership in `_bmad-output/implementation-artifacts/deferred-work.md` and `_bmad-output/initiative-eventstore/backlog/rest-generator-hardening.md`: EventStore platform enforcement is Story 2.8; only the Tenants producer follow-up remains Story 4.7. Do not pull either ledger's unrelated deferred items into implementation.
  - [x] Run `dotnet build Hexalith.EventStore.slnx --configuration Release`.
  - [x] Run per project: `Contracts.Tests`, `QueryRouting.Tests`, `Server.Tests`, `Client.Tests`, `RestApi.Generators.Tests`, and `Sample.Tests`.
  - [x] Run the focused Tier 2/3 provenance lane using the repository's existing IntegrationTests prerequisites; record the exact command, persisted evidence, and any environment blocker separately from deterministic green lanes.

## Dev Notes

### Correct-Course Reconciliation

- The approved 2026-07-09 readiness correction supersedes the 2026-07-07 placement that assigned EventStore enforcement to Story 4.7. **Active scope is Story 2.8 for EventStore; Story 4.7 is Tenants-only follow-up.** No active task in this file depends on Tenants maintainer approval.
- Story 2.8 is a Phase 4 readiness blocker for new generated API/UI current/stale claims. It adds provenance on top of the already delivered AD-14 metadata pipe; it does not recreate the pipe or resurrect deleted Story 7.6.
- D6 persisted read-model-age/freshness work remains deferred. This story classifies and safely carries genuine evidence when present; it must not invent evidence to make a test green.
- FR34 coverage is limited to provenance/evidence integrity and higher-tier proof. Dead letters, admin operations, deployment, and broad CI recovery remain in their owning stories.

### Architecture Compliance

- **AD-3:** gateway remains the query policy boundary. Generated hosts and UI code do not bypass it.
- **AD-14:** keep `QueryResponseMetadata` as the single evidence carrier and preserve producer-authoritative paging/degraded/warning fields, gateway HTTP-validator authority, served-at fill-only-when-absent, and unknown freshness.
- **AD-15:** the selected route stamps provenance. Consumers never infer it from ETag, projection type, request domain, payload fields, or a producer's self-assertion.
- **AD-12/NFR16:** mock-only metadata proves branches, not persisted-path acceptance. Tier 2/3 evidence must inspect the actual gateway response and persisted state/read model.
- ETags and cursors remain opaque and support-safe. Do not display, parse for business meaning, or log raw values. Existing self-routing ETag decoding is only cache routing and must occur after the response path is known to be projection-backed.
- No new NuGet dependency or package-version change is required. Use the repository pins: .NET SDK `10.0.302`, DAPR .NET SDK `1.18.4`, xUnit v3 `3.2.2`, Shouldly `4.3.0`, and NSubstitute `6.0.0-rc.1`.

### Existing Files Being Modified

| File | Current state | Story change | Preserve |
| --- | --- | --- | --- |
| `src/Hexalith.EventStore.Contracts/Queries/QueryResponseMetadata.cs` | Positional DataContract record; no provenance; custom defensive `WarningCodes` property. | Add non-positional default-safe provenance. | Existing constructor ABI, DataMember compatibility, warning copy semantics. |
| `src/Hexalith.EventStore/Queries/HandlerAwareQueryRouter.cs` | Documentation says handler routes leave `ProjectionType` null, but success forwards producer `ProjectionType` and metadata unchanged. | Force null and stamp `HandlerComputed`. | Decorator fallback, payload/error/cancellation behavior. |
| `src/Hexalith.EventStore.Server/Queries/QueryRouter.cs` | Projection actor route forwards producer metadata without route classification. | Stamp `ProjectionBacked`. | DAPR actor ID/type routing, exception taxonomy, cancellation. |
| `src/Hexalith.EventStore/Controllers/QueriesController.cs` | Can return pre-route `304`; post-route ETag lookup falls back to request/domain; merge trusts stale/version without provenance. | Route-first conditional validation, projection-only ETag/freshness, provenance header. | Auth-before-lookup, bounds, fail-open ETag service, ProblemDetails, paging rules. |
| `src/Hexalith.EventStore.Client/Gateway/EventStoreGatewayClient.cs` | Preserves body metadata; bodyless `304` synthesizes ETag-only metadata. | Normalize provenance header/body with default `Unknown`. | Typed/untyped parity, validator precedence, transport/error mapping. |
| `src/Hexalith.EventStore.RestApi.Generators/RestApiControllerEmitter.cs` | Emits projection-version/stale whenever present. | Gate those headers and forward provenance. | All other generated header bounds, safe errors, compilation contract. |
| `docs/reference/query-api.md` | Calls ETag a projection version and has no provenance contract. | Document AD-15 behavior and header. | Existing auth, paging, support-safety, SignalR-as-hint guidance. |

`QueryResult.cs`, `QueryRouterResult.cs`, `SubmitQuery.cs`, `SubmitQueryHandler.cs`, `SubmitQueryResponse.cs`, and `EventStoreQueryResult.cs` already pass `QueryResponseMetadata`; tests should prove the new member crosses them without unnecessary DTO reshaping.

### Conditional-Request Trap

The existing controller decodes `If-None-Match`, asks `IETagService`, and can return `304` before `mediator.Send`. That optimization predates handler-aware routing. Removing only the later request/domain fallback leaves the bug exploitable by a valid projection ETag on a handler query. Route first, then evaluate the validator for `ProjectionBacked`; a `304` is valid only for the selected representation. Preserve the existing protections for policy inputs, unsafe payloads, mixed projection types, malformed validators, and excessive tag lists.

### Testing Requirements

- Use xUnit v3 + Shouldly; NSubstitute only for deterministic branch isolation. Methods are PascalCase. Run test projects individually, never solution-level `dotnet test`.
- Contract tests must protect both source and binary compatibility. Adding provenance as a primary-constructor parameter is a regression even if source callers compile after restore.
- Router tests must prove route ownership overrides producer claims: handler producer claiming `ProjectionBacked` still becomes `HandlerComputed`; projection producer with missing/incorrect provenance becomes `ProjectionBacked`.
- Controller tests must distinguish `ETag` (opaque validator), `ProjectionVersion` (producer evidence), and `IsStale` (freshness evidence). Never use the same string/value as proof of equivalence.
- Generator tests need source-output assertions **and** executed compiled-controller behavior. Positive version/stale fixtures explicitly use `ProjectionBacked`; handler/unknown fixtures retain unrelated headers but omit projection evidence.
- Tier 3 tests may require Docker, Aspire, DAPR placement, and scheduler. Follow `scripts/generated-api-smoke-preflight.sh` before accepting a live-topology blocker and assert persisted/read-model end state, not only HTTP status.

Current assertions that must be reconciled rather than copied:

| Test file / area | Current assumption | Required Story 2.8 assertion |
| --- | --- | --- |
| `HandlerAwareQueryRouterTests.cs` | Handler result retains producer projection type and exact metadata identity. | Projection type is null; route overwrites provenance to `HandlerComputed` while preserving unrelated metadata. |
| `QueryRouterTests.cs` | Projection metadata passes through with no route label. | Actual actor route overwrites provenance to `ProjectionBacked` and preserves genuine fields. |
| `QueriesControllerTests.cs` | Several cases expect pre-router `304` or request/domain ETag fallback. | No pre-route handler short-circuit; no handler/unknown ETag-service call; projection-only `304`; freshness requires projection provenance. |
| `EventStoreGatewayClientTests.cs` | Bodyless `304` synthesizes ETag-only metadata. | Provenance header survives `304`; missing/invalid header defaults to `Unknown`; typed/untyped parity remains. |
| Generator and Sample generated-host tests | Positive stale/version fixtures omit route provenance. | Positive fixtures explicitly use `ProjectionBacked`; handler/unknown suppress stale/version while forwarding safe unrelated headers. |
| Contracts tests | No enum/default compatibility surface. | Exact enum values/names, legacy missing-member `Unknown`, JSON/DataContract round trips, unchanged constructor signature. |

### Previous Story And Git Intelligence

- Story 2.7 is the nearest prior Epic 2 story but is only `ready-for-dev` and has no implementation record. It is transport-header work with no code dependency here; do not assume its handler or host migrations exist.
- Story 1.2 is the real foundation. Its review required compatibility overloads after positional record changes, kept unknown freshness fail-closed, cleared time-sensitive cache metadata, and ensured HTTP ETag precedence does not imply projection version. Reuse those decisions.
- Story 2.6 reinforces additive public Client changes, implementation + DI seam tests, and generated source/runtime/compiled-host proof.
- The five newest commits are tooling/status/submodule-pointer work and provide no target implementation pattern. Relevant implementation history is the Story 1.2 metadata propagation and Story 2.2 generated metadata/header work; keep the new diff narrow around those seams.

### Latest Technical Notes

- RFC 9110 defines `If-None-Match` against the selected representation; therefore a projection validator cannot authorize a pre-routing `304` for a handler-computed representation.
- Microsoft Data Contract versioning guidance treats additive optional data members as compatible and missing members as their default; `Unknown = 0` is the required safe legacy default. Enum members used by DataContract serialization must be explicit and stable.
- System.Text.Json serializes enums numerically by default; use the story's dedicated fail-safe converter so canonical output and invalid-input-to-`Unknown` behavior do not depend on ambient serializer configuration differing across DAPR, ASP.NET, and client paths.

### Project Structure Notes

- New public contract type: `src/Hexalith.EventStore.Contracts/Queries/QueryResponseProvenance.cs`; one C# type per file and XML documentation on all public/internal members.
- Keep route policy in the existing routers/controller. Do not create a second query router or a parallel metadata DTO.
- Do not modify `references/Hexalith.Tenants/**`, `ProjectionState`, `EventReplayProjectionActor`, AppHost/DAPR YAML, `Directory.Packages.props`, or `tools/release-packages.json` for this story.
- No UI component change is required unless an existing EventStore-owned component currently renders freshness. The public metadata/client contract and generated REST guard establish the safe `Unknown` behavior for UI consumers; future UI stories consume it.

### References

- [Source: `_bmad-output/initiative-eventstore/archive-v6/epics.md` - Query Response Provenance Gate and Story 2.8]
- [Source: `_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md` - AD-12, AD-14, AD-15]
- [Source: `_bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md` - FR4, FR12, FR15, FR34, NFR8, NFR16]
- [Source: `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-09-implementation-readiness-corrections.md` - Proposals A-C and Mandatory Story Rewrite Gate]
- [Source: `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-07-route-provenance-contract.md` - historical defect evidence; Story 4.7 ownership superseded]
- [Source: `_bmad-output/initiative-eventstore/archive-v6/implementation/spec-1-2-domain-query-handler-routing.md` - compatibility/review learnings and deferred provenance gap]
- [Source: `_bmad-output/implementation-artifacts/epic-2-retro-2026-07-07.md` - Action 7 and generated-protocol test lessons]
- [Source: `_bmad-output/initiative-eventstore/ux-eventstore-2026-07-05/EXPERIENCE.md` - AD-15 freshness behavior]
- [Source: `docs/reference/query-api.md` - current metadata/ETag behavior to reconcile]
- [RFC 9110: HTTP Semantics](https://www.rfc-editor.org/rfc/rfc9110.html)
- [Microsoft: Data Contract Versioning](https://learn.microsoft.com/en-us/dotnet/framework/wcf/feature-details/data-contract-versioning)
- [Microsoft: Enumeration Types in Data Contracts](https://learn.microsoft.com/en-us/dotnet/framework/wcf/feature-details/enumeration-types-in-data-contracts)
- [Microsoft: Customize System.Text.Json properties and enum values](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/customize-properties)

## Spec Change Log

### 2026-07-11 — Review repair pass 1

- Triggering findings: contradictory non-projection ETag/freshness evidence survived in the .NET client and generated REST; the prescribed stock enum converter could elevate or throw on invalid JSON; and the persistence/live tests manually assembled carriers or depended on a Tenants API resource with no discoverable HTTP endpoint.
- Amended: Task 1 now requires fail-safe canonical provenance JSON; Task 4 explicitly sanitizes contradictory client/generated results and rejects non-projection `304`; Task 5 now names a feasible EventStore-owned raw handler route and a production-seam persisted-metadata proof that cannot manually construct the wrappers under test.
- Known-bad state avoided: treating gateway/controller correctness as sufficient while downstream consumers retain contradictory evidence, and claiming real-path acceptance from hand-assembled DTOs or an unreachable generated host.
- KEEP: additive non-positional metadata ABI; authoritative handler/projection router stamping; route-first controller behavior; projection-only ETag lookup and freshness enforcement; preservation of served-at/degraded/warnings/paging; generated provenance header; no Tenants submodule or topology edits; Release and focused green gates.

### 2026-07-11 — Review repair pass 2

- Triggering finding: the live handler regression used a `counter:tenant-a` validator against `tenant-index:system` and a cache-ineligible two-property payload, so it could pass without exercising the pre-route `304` defect.
- Amended: Task 5 now fixes the live request to the exact `counter:tenant-a` ETag scope, requires an empty/cache-eligible `list-tenants` payload, and requires raw `304` provenance plus official-client traversal. Tasks 3-4 additionally make the already-required fail-safe boundaries explicit for non-projection `IsNotModified`, legacy validator decoding, contradictory `200` provenance, and wildcard `304` validators. Task 6 excludes unrelated root submodule-pointer changes.
- Known-bad state avoided: accepting a live `200` whose ETag lookup key could not match or whose payload forced the old controller to skip its pre-route conditional check.
- KEEP: dedicated fail-safe provenance converter; additive non-positional ABI; authoritative route stamping; route-first controller; projection-only ETag/freshness evidence; typed/untyped and generated REST fail-closed behavior; production-carrier persisted traversal; raw EventStore handler route plus compiled generated-controller proof; no Tenants/topology/package changes; all prior review-pass-1 KEEP constraints.

## Review Triage Log

### 2026-07-11 — Review pass 1

- intent_gap: 0
- bad_spec: 3: (high 3, medium 0, low 0)
- patch: 3: (high 1, medium 1, low 1)
- defer: 2: (high 1, medium 1, low 0)
- reject: 4: (high 0, medium 1, low 3)
- addressed_findings:
  - `[high]` `[bad_spec]` Made typed/untyped client and generated REST fail closed for contradictory non-projection ETag, freshness, and `304` evidence while preserving unrelated metadata.
  - `[high]` `[bad_spec]` Replaced the stock enum-converter instruction with canonical output and invalid-input-to-`Unknown` semantics.
  - `[high]` `[bad_spec]` Replaced hand-assembled persistence proof and unreachable Tenants API dependency with production-seam persisted traversal and EventStore raw-route live handler evidence.

### 2026-07-11 — Review pass 2

- intent_gap: 0
- bad_spec: 1: (high 1, medium 0, low 0)
- patch: 9: (high 3, medium 4, low 2)
- defer: 2: (high 1, medium 1, low 0)
- reject: 4: (high 0, medium 1, low 3)
- addressed_findings:
  - `[high]` `[bad_spec]` Bound the live matching-validator proof to the same `counter:tenant-a` ETag actor scope and a cache-eligible handler payload, then required raw `304` provenance and official-client traversal to survive re-derivation.

## Dev Agent Record

### Agent Model Used

GPT-5 Codex

### Debug Log References

- 2026-07-13: Reconciled the pre-existing Task 1 implementation at baseline `58761c50`; verified the dedicated fail-safe converter, additive metadata member, constructor ABI, DataContract/JSON defaults, and warning defensive copy. `Contracts.Tests` Release: 694/694 passed.
- 2026-07-13: Verified authoritative handler/projection router stamping and unchanged metadata carriers. `QueryRouting.Tests` Release: 6/6 passed; `Server.Tests` Release: 2,429 passed, 25 skipped, 0 failed.
- 2026-07-13: Verified route-first conditional evaluation, projection-only ETag lookup/304, non-projection evidence sanitization, provenance/lifecycle headers, and fail-closed freshness policy. Focused `QueriesControllerTests`: 64/64 passed.
- 2026-07-13: Verified strict .NET client provenance normalization, typed/untyped parity, safe 304 handling, and generated REST projection-only metadata/status behavior. Release gates: `Client.Tests` 651/651, `RestApi.Generators.Tests` 124/124, `Sample.Tests` 117/117.
- 2026-07-13: Verified the persisted `IReadModelFreshness` path by writing and reading the test-owned read model through `IReadModelStore`, then traversing production router, handler, HTTP, and client surfaces. Focused `QueryResponseProvenancePersistenceTests`: 2/2 passed; IntegrationTests Release build: 0 warnings, 0 errors.
- 2026-07-13: Ran the live Tier 3 route in source-debug mode (`dotnet build tests/Hexalith.EventStore.IntegrationTests/Hexalith.EventStore.IntegrationTests.csproj -c Debug -p:UseHexalithProjectReferences=true`, then `dotnet tests .../bin/Debug/net10.0/Hexalith.EventStore.IntegrationTests.dll -class Hexalith.EventStore.IntegrationTests.ContractTests.QueryResponseProvenanceE2ETests -reporter quiet -noAutoReporters -longRunning 60`). The initial package-mode lane correctly had no `tenants` resource; the source lane exposed and repaired shared-client reuse in the acceptance test. Final live lane: 1/1 passed, proving projection strong ETag/304 through raw and official-client paths and handler-computed `list-tenants` returning 200 without projection evidence.
- 2026-07-13: Reconciled query API documentation and deferred-work ownership; confirmed no Tenants submodule diff. (Code-review 2026-07-13 correction: a `references/Hexalith.FrontComposer` root submodule-pointer bump did ride into commit `59b7b9a8` — this claim was inaccurate for FrontComposer; accepted as benign concurrent-loop contamination, Tenants remains clean.) Final Release solution build: 0 warnings, 0 errors. Final per-project gates: Contracts 694/694, QueryRouting 6/6, Server 2,429 passed plus 25 intentional skips, Client 651/651, RestApi.Generators 124/124, Sample generated-host 117/117. Re-ran the focused persisted Tier 2 proof successfully after the final build.

### Completion Notes List

- Reconciled the complete Story 2.8 implementation already present at the baseline against every task and acceptance criterion; no production-code gap remained.
- Repaired the live acceptance proof to give `EventStoreGatewayClient` its own fresh Aspire `HttpClient`, avoiding mutation of an already-used shared client while preserving raw-route and official-client coverage.
- Verified persisted freshness/version traversal, live handler/projection route behavior, documentation and deferred-work ownership, and every required Release gate with no Tenants or unrelated submodule change.

### File List

- `_bmad-output/initiative-eventstore/tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-scoped-metadata-rich-projection-notifications-plan.md`
- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml`
- `_bmad-output/initiative-eventstore/backlog/rest-generator-hardening.md`
- `docs/reference/query-api.md`
- `src/Hexalith.EventStore.Client/Gateway/EventStoreGatewayClient.cs`
- `src/Hexalith.EventStore.Contracts/Queries/QueryResponseMetadata.cs`
- `src/Hexalith.EventStore.Contracts/Queries/QueryResponseProvenance.cs`
- `src/Hexalith.EventStore.Contracts/Queries/QueryResponseProvenanceJsonConverter.cs`
- `src/Hexalith.EventStore.RestApi.Generators/RestApiControllerEmitter.cs`
- `src/Hexalith.EventStore.Server/Queries/QueryRouter.cs`
- `src/Hexalith.EventStore/Controllers/QueriesController.cs`
- `src/Hexalith.EventStore/Queries/HandlerAwareQueryRouter.cs`
- `tests/Hexalith.EventStore.Client.Tests/Gateway/EventStoreGatewayClientTests.cs`
- `tests/Hexalith.EventStore.Contracts.Tests/Queries/ProjectionAdapterContractTests.cs`
- `tests/Hexalith.EventStore.Contracts.Tests/Queries/SubmitQueryResponseTests.cs`
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/QueryResponseProvenanceE2ETests.cs`
- `tests/Hexalith.EventStore.QueryRouting.Tests/HandlerAwareQueryRouterTests.cs`
- `tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiControllerGenerationTests.cs`
- `tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiGeneratedControllerErrorSemanticsTests.cs`
- `tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiGeneratedControllerRuntimeTests.cs`
- `tests/Hexalith.EventStore.Sample.Tests/SampleApi/SampleApiHostMiddlewareTests.cs`
- `tests/Hexalith.EventStore.Server.Tests/Controllers/QueriesControllerTests.cs`
- `tests/Hexalith.EventStore.Server.Tests/Integration/PersistedFreshnessReadModel.cs`
- `tests/Hexalith.EventStore.Server.Tests/Integration/QueryResponseProvenancePersistenceTests.cs`
- `tests/Hexalith.EventStore.Server.Tests/Pipeline/Queries/SubmitQueryHandlerTests.cs`
- `tests/Hexalith.EventStore.Server.Tests/Queries/QueryRouterTests.cs`

### Change Log

- 2026-07-13: Completed implementation reconciliation, repaired the live gateway acceptance test's HTTP-client isolation, verified Tier 2/3 evidence and all Release gates, and moved the story to review.

## Review Findings — 2026-07-13 (bmad-code-review)

_Adversarial review (Blind Hunter, Edge Case Hunter, Verification Gap, Acceptance Auditor) of the net Story 2.8 provenance implementation (commits `f8b616f8` + `59b7b9a8`), triaged against live source. **No high-severity correctness defect found** — the core invariants (authoritative route stamping, three-layer projection-evidence sanitization, fail-safe enum converter, unchanged positional constructor, 304-only-after-route-known) were verified. AC1–AC6 satisfied; AC7 partial (submodule-pointer boundary). 1 decision, 1 patch, 6 deferred, 8 dismissed._

### Decision Needed

- [x] [Review][Decision] Unrelated `references/Hexalith.FrontComposer` submodule-pointer bump (`daa667f8 → 8af6e141`) rode into the story's `fix(provenance): …status to review` commit `59b7b9a8` — contradicts the Task 6 subtask "no unrelated root submodule-pointer change" (marked `[x]`) and the Debug Log claim "confirmed no … root submodule-pointer diff". `references/Hexalith.Tenants` is verified clean. **RESOLVED 2026-07-13:** accepted as benign concurrent auto-dev-loop contamination; pointer kept, Task 6 subtask + Debug Log record corrected. [acceptance-auditor]

### Patch

- [x] [Review][Patch] Add a CI (Tier-2) assertion that `QueriesController`'s `304` response carries `X-Hexalith-Query-Provenance: ProjectionBacked` [src/Hexalith.EventStore/Controllers/QueriesController.cs:127] — header is set before the 304 return, but every `Server.Tests` 304 test asserted only status/ETag; only the ungated Tier-3 E2E covered it, so a regression dropping the header from the hand-written controller's 304 path shipped undetected and turned every projection 304 into a gateway 502. **APPLIED 2026-07-13:** added the `ProjectionBacked` header assertion to `Submit_IfNoneMatchMatches_Returns304` and `Submit_IfNoneMatchMatchesWithEntityIdentityPayload_Returns304` (`QueriesControllerTests.cs`); focused run 2/2 green, Release build clean. [verification-gap]

### Deferred

- [x] [Review][Defer] Body-ETag fallback can surface a non-gateway validator on a `ProjectionBacked` route with no gateway ETag [src/Hexalith.EventStore/Controllers/QueriesController.cs:210] — `ETag: gatewayETag ?? producerMetadata?.ETag` (server) and `ETag = eTag ?? normalized.ETag` (client:343); low reachability (platform projection actor never sets `metadata.ETag`; cannot drive a false 304 since that needs the gateway `currentETag`) — deferred, hardening [edge-case-hunter]
- [x] [Review][Defer] Real-path handler-vs-projection route→provenance proof runs in no CI workflow [tests/Hexalith.EventStore.IntegrationTests/ContractTests/QueryResponseProvenanceE2ETests.cs] — only the Tier-3 E2E exercises real routing (gated out of CI, run manually in source-debug); Tier-2 test injects the route result — deferred, pre-existing (tracked by Epic 3 Story 3.1) [verification-gap+blind-hunter+acceptance-auditor]
- [x] [Review][Defer] Single-source the canonical provenance-name formatter [src/Hexalith.EventStore/Controllers/QueriesController.cs:127] — controller emits header via `Provenance.ToString()` while client/generator use an explicit canonical switch; safe only because provenance is normalized before that line — deferred, latent divergence [blind-hunter+acceptance-auditor]
- [x] [Review][Defer] Duplicated projection-evidence sanitization across two assemblies [src/Hexalith.EventStore.Client/Gateway/EventStoreGatewayClient.cs:341] — server `NormalizeProducerMetadata` and client `NormalizeMetadata` independently null `{ETag, IsNotModified, IsStale, ProjectionVersion}`; a new evidence field must be cleared in both or a leak/asymmetry appears — deferred, maintainability [blind-hunter]
- [x] [Review][Defer] Minor test-hardening: converter `Write` out-of-range branch and `EnforceFreshnessPolicy` non-projection→400 branch lack direct assertions [src/Hexalith.EventStore.Contracts/Queries/QueryResponseProvenanceJsonConverter.cs:47] — both fail-safe downstream — deferred, low reachability [verification-gap]
- [x] [Review][Defer] Weak-ETag rejection is not route-aware [src/Hexalith.EventStore.Client/Gateway/EventStoreGatewayClient.cs:404] — `GetETag` throws on a weak ETag on any 200 before provenance is known, even though a non-projection route discards it; server never emits weak ETags (robustness-vs-proxy only) — deferred, robustness [edge-case-hunter]

### Dismissed (by-design / noise) — 8

- Handler-computed query + `RequireFresh`/`MaxStaleness` now returns `400 query_projection_stale` — spec-mandated fail-closed (AC4). [blind-hunter]
- Projection response downgrades to `Unknown` (disables caching) if the provenance header is stripped/duplicated by a proxy — spec-compliant fail-safe (AC5: missing/invalid → `Unknown`). [blind-hunter]
- Redundant `currentETag is not null` guard (QueriesController:137); two distinct 502 detail strings in the generated controller; converter swallows invalid provenance without telemetry; conditional-request debug signal changed by the Gate-1 removal — cosmetic/by-design. [blind-hunter]
- `deferred-work.md` / `rest-generator-hardening.md` reconciliation not evidenced in the story commit window — documentation completeness only. [acceptance-auditor]
- Warnings-as-errors not independently re-run in this review; Dev Agent Record documents Release 0/0 + green per-project gates. [acceptance-auditor]


## Migrated epic acceptance criteria

**Given** an existing signal-only projection-notification producer or consumer
**When** the additive detail path is introduced
**Then** `ProjectionChanged(projectionType, tenantId)`, `JoinGroup`, `LeaveGroup`, topic `{tenantId}.{projectionType}.projection-changed`, and group `{projectionType}:{tenantId}` remain compatible
**And** existing constructor, deconstruction, JSON-binding, and interface-implementation call sites continue to build or fail explicitly rather than silently losing detail.

**Given** a producer supplies projection type, tenant ID, optional group scope, and metadata
**When** direct or DAPR pub/sub notification transport runs
**Then** the ETag is regenerated before broadcast and a scoped detail reaches only the matching `{projectionType}:{tenantId}:{groupScope}` group
**And** a tenant-wide group does not receive scoped-only detail.

**Given** scope or metadata is null, malformed, separator-bearing, overlong, oversized, or explicitly empty
**When** producer, receiver, hub, runtime-proof, or broadcaster validation executes
**Then** aligned configured limits either reject invalid inbound data or deterministically bound producer/broadcast metadata according to the documented path
**And** empty detail intent is preserved, shared metadata is immutable, and metadata values are never logged above Debug.

**Given** a reusable SignalR client subscribes to scoped detail
**When** join, leave, callback, mismatch, reconnect, or failed-join behavior occurs
**Then** tenant authorization precedes membership changes, invalid joins consume no quota, mismatched scopes do not invoke callbacks, and reconnect rejoins the immutable scoped identity
**And** callback consumers receive isolated read-only metadata snapshots.

**Given** actor ETag regeneration or notification broadcast fails
**When** the projection-notification endpoint handles the request
**Then** actor failure returns non-success without broadcasting, while a post-regeneration broadcast failure follows the documented fail-open notification policy
**And** neither path represents the notification as command or projection completion.

**Given** focused and live validation runs
**When** contract, client, SignalR, server, validation, controller, direct/pubsub DAPR, and Redis-backplane lanes execute
**Then** scoped delivery, legacy compatibility, authorization denial, metadata bounds, cross-instance fan-out, and reconnect behavior pass under warnings-as-errors
**And** the live proof uses the packaged reusable SignalR client against the real hub/backplane path.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R7 — FR16 in the approved v6 planning sources.
- R15 — NFR1 in the approved v6 planning sources.
- R18 — NFR6 in the approved v6 planning sources.
- R21 — NFR12 in the approved v6 planning sources.
- R24 — NFR15 in the approved v6 planning sources.
- R25 — NFR16 in the approved v6 planning sources.
