---
ticket: 8
status: done
type: feature
v6_key: 1-8-sample-domain-centric-adoption
---

# EventStore Projection/Query SDK Owner Proof Packet

- EventStore commit SHA: `f31777ae8dd3902f65a27777a04ee49d790a6e8f`
- Owner approval source:
  - status: pending proof-result review
  - PR: not recorded for this local owner-proof packet
  - reviewer: pending
  - approval date: pending
  - story authorization: Administrator approved creation and implementation of Story 1.8 on 2026-07-10
  - authorization source: `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-10.md`

## Inspected SDK Source Surfaces

- `src/Hexalith.EventStore.DomainService/IDomainProjectionHandler.cs`
- `src/Hexalith.EventStore.DomainService/IDomainQueryHandler.cs`
- `src/Hexalith.EventStore.Client/Projections/IReadModelStore.cs`
- `src/Hexalith.EventStore.Client/Projections/ReadModelWritePolicy.cs`
- `src/Hexalith.EventStore.Client/Queries/IQueryCursorCodec.cs`
- `src/Hexalith.EventStore.Client/Queries/QueryCursorScope.cs`
- `src/Hexalith.EventStore.DomainService/EventStoreDomainServiceExtensions.cs`
- `src/Hexalith.EventStore.DomainService/DomainQueryDispatcher.cs`
- `src/Hexalith.EventStore.DomainService/DomainProjectionDispatcher.cs`
- `src/Hexalith.EventStore.Client/Registration/ReadModelStoreServiceCollectionExtensions.cs`
- `src/Hexalith.EventStore.Client/Registration/QueryCursorCodecServiceCollectionExtensions.cs`

## Evidence by Requirement

### Intended EventStore pin

- classification: already available
- source paths:
  - `_bmad-output/initiative-eventstore/archive-v6/implementation/1-8-projection-query-sdk-owner-parity-proof.md`
- test paths:
  - not applicable; this is repository identity evidence
- validation command:
  - `git rev-parse HEAD`
- result:
  - PASS: Story execution started at `f31777ae8dd3902f65a27777a04ee49d790a6e8f`, the EventStore runtime commit intended for consuming modules.
  - The later proof-only documentation commit does not change the intended runtime pin; consuming repositories must compare their checked-out `references/Hexalith.EventStore` SHA to this value before migration.

### G3 read-model erasure hooks

- classification: blocked
- source paths:
  - `src/Hexalith.EventStore.Client/Projections/IReadModelStore.cs`
  - `src/Hexalith.EventStore.Client/Projections/DaprReadModelStore.cs`
  - `src/Hexalith.EventStore.Testing/Fakes/InMemoryReadModelStore.cs`
- test paths:
  - `tests/Hexalith.EventStore.Client.Tests/Projections/InMemoryReadModelStoreTests.cs`
  - `tests/Hexalith.EventStore.Client.Tests/Projections/DaprReadModelStoreTests.cs`
- validation command:
  - `dotnet test tests/Hexalith.EventStore.Client.Tests/`
  - `dotnet test tests/Hexalith.EventStore.Testing.Tests/`
- result:
  - PASS: `Hexalith.EventStore.Client.Tests` passed 535/535.
  - PASS: `Hexalith.EventStore.Testing.Tests` passed 144/144.
  - Missing API: `IReadModelStore` exposes `GetAsync`, `SaveAsync`, and `TrySaveAsync` only. There is no public delete/erase operation, no DAPR implementation, and no in-memory fake/test coverage for read-model erasure.
  - Missing lifecycle behavior: erasure must also remove the companion sequence/checkpoint state. Leaving a stale high-water mark can cause valid events for a recreated aggregate with the same identifier to be discarded. No generic API or test proves coordinated read-model and checkpoint erasure.

### G10 index batching or approved equivalent

- classification: blocked
- source paths:
  - `src/Hexalith.EventStore.Client/Projections/IReadModelStore.cs`
  - `src/Hexalith.EventStore.Client/Projections/ReadModelWritePolicy.cs`
  - `src/Hexalith.EventStore.Testing/Fakes/InMemoryReadModelStore.cs`
- test paths:
  - `tests/Hexalith.EventStore.Client.Tests/Projections/ReadModelWritePolicyTests.cs`
- validation command:
  - `dotnet test tests/Hexalith.EventStore.Client.Tests/`
- result:
  - PASS: `Hexalith.EventStore.Client.Tests` passed 535/535.
  - Existing support is partial: multi-key/index read models can address distinct state keys through optimistic `ReadModelWritePolicy.UpdateAsync`, `ApplyEventsAsync`, and `MergeAsync` operations.
  - Missing behavior or approval: `ReadModelWritePolicyTests.AggregateAndIndexWrites_UpdateSeparateKeysAndMergeIndexAfterConflict` performs two sequential single-key writes. It does not prove batching, flush behavior, transactional consistency, or recovery from a failure between detail and index writes, and no owner approval accepts that weaker behavior as the G10 equivalent.
  - G10 remains blocked until EventStore provides a generic batch capability or records an explicit approved-equivalent contract with partial-failure, idempotency, and flush semantics plus focused tests.

### G6 freshness mapping

- classification: blocked
- source paths:
  - `src/Hexalith.EventStore.Client/Projections/ReadModelFreshnessState.cs`
  - `src/Hexalith.EventStore.Client/Projections/ReadModelFreshness.cs`
  - `src/Hexalith.EventStore.Client/Projections/ReadModelFreshnessExtensions.cs`
  - `src/Hexalith.EventStore.Contracts/Queries/QueryResponseMetadata.cs`
  - `src/Hexalith.EventStore.Contracts/Queries/QueryWarningCodes.cs`
  - `src/Hexalith.EventStore.Contracts/Queries/QueryProblemReasonCodes.cs`
- test paths:
  - `tests/Hexalith.EventStore.Client.Tests/Projections/ReadModelFreshnessTests.cs`
  - `tests/Hexalith.EventStore.Client.Tests/Gateway/EventStoreGatewayClientTests.cs`
  - `tests/Hexalith.EventStore.Server.Tests/Queries/QueryRouterTests.cs`
- validation command:
  - `dotnet test tests/Hexalith.EventStore.Client.Tests/`
  - `dotnet test tests/Hexalith.EventStore.Server.Tests/`
- result:
  - PASS: `Hexalith.EventStore.Client.Tests` passed 535/535.
  - PASS: `Hexalith.EventStore.Server.Tests` passed 2268/2293 with 25 skipped.
  - Existing support is partial: `ReadModelFreshnessState` models `Unknown`, `Current`, `Aging`, and `Stale`; `QueryResponseMetadata` carries `IsStale`, `IsDegraded`, warning codes, projection version, ETag, and served time. There is no EventStore-owned mapping that preserves all Parties states `Current`, `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, and `LocalOnly` with current `ProjectionFreshnessMetadata` semantics.

### Duplicate and out-of-order replay

- classification: blocked
- source paths:
  - `src/Hexalith.EventStore.Client/Aggregates/AggregateReplayer.cs`
  - `src/Hexalith.EventStore.Server/Actors/AggregateActor.cs`
  - `src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs`
  - `src/Hexalith.EventStore.DomainService/DomainProjectionDispatcher.cs`
- test paths:
  - `tests/Hexalith.EventStore.Client.Tests/Aggregates/AggregateReplayerTests.cs`
  - `tests/Hexalith.EventStore.Server.Tests/Actors/AggregateActorGetEventsTests.cs`
  - `tests/Hexalith.EventStore.Server.Tests/Projections/ProjectionUpdateOrchestratorTests.cs`
- validation command:
  - `dotnet test tests/Hexalith.EventStore.Client.Tests/`
  - `dotnet test tests/Hexalith.EventStore.Server.Tests/`
- result:
  - PASS: `Hexalith.EventStore.Client.Tests` passed 535/535.
  - PASS: `Hexalith.EventStore.Server.Tests` passed 2268/2293 with 25 skipped.
  - Existing support is partial: `AggregateActor.GetEventsAsync(0)` reconstructs the canonical stream in sequence order, and `ProjectionUpdateOrchestratorTests.UpdateProjectionAsync_RepeatTriggersOnSameAggregate_ProducesIdenticalProjectionState` proves repeated full-replay triggers produce identical state.
  - The cited `AggregateReplayer` tests cover a separate aggregate-reconstruction path; duplicate sequence numbers fail explicitly there, while Parties requires projection delivery to be an idempotent no-op with no caller exception.
  - Missing proof: no focused test drives duplicate and out-of-order delivery through the `ProjectionUpdateOrchestrator` to `IDomainProjectionHandler` path and verifies final state equals one in-order delivery. The dispatcher forwards `ProjectionRequest.Events` unchanged, so the required projection-path behavior is not established.

### Full rebuild verification

- classification: blocked
- source paths:
  - `src/Hexalith.EventStore.Server/Projections/IProjectionRebuildOrchestrator.cs`
  - `src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs`
  - `src/Hexalith.EventStore.Server/DomainServices/IAggregateStateReconstructor.cs`
  - `src/Hexalith.EventStore.Server/DomainServices/DaprAggregateStateReconstructor.cs`
- test paths:
  - `tests/Hexalith.EventStore.Server.Tests/Projections/ProjectionUpdateOrchestratorTests.cs`
  - `tests/Hexalith.EventStore.Server.Tests/DomainServices/DaprAggregateStateReconstructorTests.cs`
  - `tests/Hexalith.EventStore.Client.Tests/Aggregates/AggregateReplayerTests.cs`
- validation command:
  - `dotnet test tests/Hexalith.EventStore.Client.Tests/`
  - `dotnet test tests/Hexalith.EventStore.Server.Tests/`
- result:
  - PASS: `Hexalith.EventStore.Client.Tests` passed 535/535.
  - PASS: `Hexalith.EventStore.Server.Tests` passed 2268/2293 with 25 skipped.
  - Existing support is partial: projection rebuild orchestration and aggregate replay are covered separately.
  - Concrete blocker: rebuild delivery reads at most 256 events from the current per-aggregate checkpoint and sends only that page to `IDomainProjectionHandler`, whose contract requires the aggregate's complete event sequence. Each page response then overwrites the projection actor state. For streams longer than one page, a later page can therefore replace the projection with page-only state instead of a full rebuild.
  - Missing verification: no EventStore proof path or test compares rebuilt detail and index read models against canonical aggregate replay before a consuming module deletes its local rebuild/rollback path.

### Cursor scope compatibility

- classification: already available
- source paths:
  - `src/Hexalith.EventStore.Client/Queries/IQueryCursorCodec.cs`
  - `src/Hexalith.EventStore.Client/Queries/QueryCursorCodec.cs`
  - `src/Hexalith.EventStore.Client/Queries/QueryCursorScope.cs`
  - `src/Hexalith.EventStore.Client/Registration/QueryCursorCodecServiceCollectionExtensions.cs`
  - `src/Hexalith.EventStore.DomainService/EventStoreDataProtectionServiceCollectionExtensions.cs`
  - `src/Hexalith.EventStore.DomainService/DaprXmlRepository.cs`
- test paths:
  - `tests/Hexalith.EventStore.Client.Tests/Queries/QueryCursorCodecTests.cs`
  - `tests/Hexalith.EventStore.Client.Tests/Queries/QueryCursorScopeTests.cs`
  - `tests/Hexalith.EventStore.Client.Tests/Registration/ReadModelAndCursorRegistrationTests.cs`
  - `tests/Hexalith.EventStore.DomainService.Tests/EventStoreDataProtectionTests.cs`
- validation command:
  - `dotnet test tests/Hexalith.EventStore.Client.Tests/`
  - `dotnet test tests/Hexalith.EventStore.DomainService.Tests/`
- result:
  - PASS: `Hexalith.EventStore.Client.Tests` passed 535/535.
  - PASS: `Hexalith.EventStore.DomainService.Tests` passed 85/85.
  - Evidence covers opaque protected cursors, query type binding, scope binding, tamper rejection, unrelated or lost key-ring rejection, purpose isolation, size limits, registration, DataProtection key persistence, and collision-safe `QueryCursorScope` escaping.
  - Normal Data Protection key rotation retains older keys and should preserve outstanding cursors; the unrelated ephemeral-provider test models key loss or replacement, not routine rotation.

## Additional Blocking SDK Constraints

### Projection handler persistence seam

- classification: blocked
- source paths:
  - `src/Hexalith.EventStore.DomainService/IDomainProjectionHandler.cs`
  - `src/Hexalith.EventStore.Client/Projections/IReadModelStore.cs`
  - `src/Hexalith.EventStore.Client/Projections/ReadModelWritePolicy.cs`
- result:
  - `IDomainProjectionHandler.Project` is synchronous, while all `IReadModelStore` and `ReadModelWritePolicy` persistence operations are asynchronous.
  - The current handler contract cannot safely await the detail/index persistence path required by Parties. A generic asynchronous projection seam or a platform-owned persistence handoff is required.

### Multiple projection handlers for one domain

- classification: blocked
- source paths:
  - `src/Hexalith.EventStore.DomainService/DomainProjectionHandlerRouteValidator.cs`
  - `src/Hexalith.EventStore.DomainService/DomainProjectionDispatcher.cs`
  - `src/Hexalith.EventStore.Contracts/Projections/ProjectionResponse.cs`
- result:
  - Projection handlers are routed only by `Domain`, duplicate domain registrations are rejected, and one request returns one `ProjectionResponse`.
  - Parties requires both detail and cross-aggregate index projection handlers for the `party` domain. The current route and response shape cannot express that fan-out without a generic composite or multi-projection contract.

## Additional Validation

- `dotnet build Hexalith.EventStore.slnx --configuration Release` -> PASS, 0 warnings, 0 errors.
- `git diff --check` -> PASS.

## Rollback Note

No production SDK code was changed by this proof packet. Consuming modules must keep their local projection/query actors, rebuild services, freshness adapters, erasure handling, and rollback paths until a later EventStore owner proof packet records every required item as available and the consuming repository verifies its checked-out EventStore pin matches the approved SHA.

## Known Limitations

- `IReadModelStore` lacks public read-model delete/erase operations and coordinated companion checkpoint erasure.
- Existing read-model writes are sequential single-key operations; G10 batching or an explicitly approved equivalent remains absent.
- EventStore does not yet expose an owner-approved mapping for all Parties freshness states: `Current`, `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, and `LocalOnly`.
- Duplicate/out-of-order idempotency is not proven through the projection handler path.
- Paged rebuild delivery conflicts with the stateless full-replay handler contract and can overwrite state with a partial page.
- Projection rebuild output is not verified against aggregate replay before consumer rollback deletion.
- The synchronous projection handler cannot use the asynchronous read-model persistence seam safely.
- Domain-only projection routing and a single response cannot produce both Parties detail and index projections.

## Final Decision

`still blocked`

The consuming Parties matrix row must remain `needs-additive-api`; no consuming story is authorized to mark the EventStore projection/query SDK prerequisite `available` from this packet.


## Migrated epic acceptance criteria

**Given** the Sample domain adopts the canonical host, projection, query, and event-consumer seams
**When** its source and project graph are inspected
**Then** it contains domain behavior, contracts, and intentional demonstration code only
**And** hand-written request routing, operational metadata, ServiceDefaults, Aspire, state-store, cursor, telemetry, health, and direct DAPR plumbing are absent.

**Given** Sample command processing executes
**When** the `counter` domain receives a supported command through SDK discovery
**Then** the domain aggregate handles the command without a parallel legacy `IDomainProcessor`
**And** unknown-command behavior remains owned by the aggregate and SDK contract.

**Given** the Sample UI issues commands and queries
**When** its host boundaries are scanned
**Then** it consumes typed EventStore client seams
**And** it contains no generated or hand-written per-message MVC command or query controllers.

**Given** the isolated Sample module is composed through Aspire
**When** topology and health settings are inspected
**Then** it receives canonical sidecar and liveness behavior without shared state-store or pub/sub access
**And** intentional fault-injection behavior remains explicit and isolated from the normal reference path.

**Given** Story 1.8 validation runs
**When** focused Sample, DomainService, and AppHost tests plus the Release build execute
**Then** aggregate dispatch, query, projection, health, topology, and structural guardrails pass under warnings-as-errors.

## Prior builds


### 1-8-projection-query-sdk-owner-parity-proof.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/1-8-projection-query-sdk-owner-parity-proof.md

# Story 1.8: Projection/Query SDK Owner Parity Proof

## Story

As an EventStore platform owner,
I want reviewed proof that the projection/query SDK can replace a non-trivial domain's local projection/query mechanics,
so that consuming modules can delete local rollback code only after EventStore owner evidence proves parity.

## Acceptance Criteria

1. Given the proof story starts, when repository context is loaded, then the current EventStore commit SHA intended for consuming modules is recorded.
2. Given the SDK proof is prepared, when source surfaces are inspected, then `IDomainProjectionHandler`, `IDomainQueryHandler`, `IReadModelStore`, `ReadModelWritePolicy`, `IQueryCursorCodec`, `QueryCursorScope`, and domain-service projection/query registration APIs are cited by source path.
3. Given Parties Story 8.6 AC1 lists required proof items, when each item is evaluated, then G3 read-model erasure hooks, G10 index batching or approved equivalent, G6 freshness mapping, duplicate/out-of-order replay behavior, full rebuild verification, cursor scope compatibility, and the intended EventStore pin are each classified as `already available`, `additive API/test added`, or `blocked`.
4. Given any required proof item is not satisfied, when the proof packet is produced, then the final decision is `still blocked`, the missing API or behavior is named precisely, and no consuming story is authorized to mark the projection/query SDK row `available`.
5. Given additive code is needed, when implementation changes are made, then they remain generic EventStore SDK capabilities and do not add Parties-specific domain logic to EventStore.
6. Given a required proof item is satisfied, when validation evidence is recorded, then source paths, test paths, validation commands, and validation results are cited for that item.
7. Given every required item is satisfied, when the proof packet is finalized, then it records owner approval source, rollback note, known limitations, EventStore commit SHA, and final decision `available`.
8. Given the owner proof is available, when a consuming repo records it in its prerequisite matrix, then the consuming repo must still verify its checked-out EventStore pin matches the approved SHA before source migration or local rollback deletion starts.

## Required Proof Items

- G3 read-model erasure hooks.
- G10 index batching or approved SDK equivalent.
- G6 freshness mapping for `Current`, `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, and `LocalOnly`.
- Duplicate and out-of-order replay behavior.
- Full rebuild verification against aggregate replay.
- Cursor scope compatibility through `IQueryCursorCodec` and `QueryCursorScope`.
- Current EventStore commit SHA intended for consuming modules.

## Tasks

- [x] Record repository and proof context.
  - [x] Run `git rev-parse HEAD`.
  - [x] Read the EventStore project instructions and this story before source inspection.
  - [x] Preserve root-declared submodule discipline; do not run recursive submodule commands.
- [x] Inspect the SDK surfaces and classify each required proof item.
  - [x] Inspect projection/query handler seams and domain-service endpoint registration.
  - [x] Inspect read-model store, write policy, DAPR implementation, and in-memory testing fake.
  - [x] Inspect cursor codec/scope implementation and tests.
  - [x] Inspect projection update, rebuild, duplicate, out-of-order, and freshness-related tests.
- [x] Add or identify evidence.
  - [x] If already available, cite source paths, test paths, and validation commands.
  - [x] If additive code is required, implement only generic EventStore SDK capability and add focused tests.
  - [x] If blocked, stop and name the missing API or behavior precisely.
- [x] Produce the proof packet at `_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-sample-domain-centric-adoption-plan.md`.
  - [x] Include EventStore commit SHA.
  - [x] Include owner approval source.
  - [x] Include evidence by required proof item.
  - [x] Include rollback note and known limitations.
  - [x] Set final decision to `available` only when every item is satisfied; otherwise set `still blocked`.

### Review Findings

- [x] [Review][Patch] Classify the intended EventStore pin as a required proof item [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-sample-domain-centric-adoption-plan.md:28]
- [x] [Review][Patch] Reclassify G10 because sequential single-key writes do not prove batching or an approved equivalent [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-sample-domain-centric-adoption-plan.md:60]
- [x] [Review][Patch] Reclassify duplicate/out-of-order replay because the cited evidence does not prove projection-path idempotency [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-sample-domain-centric-adoption-plan.md:99]
- [x] [Review][Patch] Name the paged rebuild overwrite defect as a concrete full-rebuild blocker [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-sample-domain-centric-adoption-plan.md:121]
- [x] [Review][Patch] Record that the synchronous projection handler cannot call the asynchronous read-model persistence seam [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-sample-domain-centric-adoption-plan.md:169]
- [x] [Review][Patch] Record that domain-only routing and a single response cannot express both Parties projection handlers [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-sample-domain-centric-adoption-plan.md:180]
- [x] [Review][Patch] Expand the G3 blocker to include companion sequence/checkpoint erasure [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-sample-domain-centric-adoption-plan.md:41]
- [x] [Review][Patch] Mark proof-result owner approval as pending instead of reusing proposal authorization [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-sample-domain-centric-adoption-plan.md:4]
- [x] [Review][Patch] Correct the cursor evidence because unrelated key rings model key loss, not normal key rotation [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-sample-domain-centric-adoption-plan.md:144]

## Proof Packet Template

```markdown
# EventStore Projection/Query SDK Owner Proof Packet

- EventStore commit SHA:
- Owner approval source:
  - PR:
  - reviewer:
  - approval date:

## Evidence by Requirement

### Intended EventStore pin
- classification:
- source paths:
- test paths:
- validation command:
- result:

### G3 read-model erasure hooks
- classification:
- source paths:
- test paths:
- validation command:
- result:

### G10 index batching or approved equivalent
- classification:
- source paths:
- test paths:
- validation command:
- result:

### G6 freshness mapping
- classification:
- source paths:
- test paths:
- validation command:
- result:

### Duplicate and out-of-order replay
- classification:
- source paths:
- test paths:
- validation command:
- result:

### Full rebuild verification
- classification:
- source paths:
- test paths:
- validation command:
- result:

### Cursor scope compatibility
- classification:
- source paths:
- test paths:
- validation command:
- result:

## Rollback Note

## Known Limitations

## Final Decision

`available` or `still blocked`
```

## Dev Notes

This story exists because checked-out EventStore source files alone are not enough to unblock Parties Story 8.6 AC1. The consuming matrix row may become `available` only after the owner proof packet exists, every AC1 proof item is covered, and the consuming repo verifies the checked-out `references/Hexalith.EventStore` pin matches the approved EventStore SHA.

Initial correct-course inspection found these likely gaps or classifications to verify:

- `IReadModelStore` exposes `GetAsync`, `SaveAsync`, and `TrySaveAsync`; no public delete/erase hook was identified.
- `ReadModelWritePolicy` supports optimistic retry, `ApplyEventsAsync`, and `MergeAsync`, including multi-key aggregate/index write patterns in tests; no explicit public batch API was identified.
- `ReadModelFreshnessState` covers `Unknown`, `Current`, `Aging`, and `Stale`; it does not directly model all Parties states `Current`, `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, and `LocalOnly`.
- `QueryCursorCodecTests` and `QueryCursorScopeTests` strongly cover cursor opacity, wrong scope, wrong query type, tamper/key rotation, size limit, and purpose isolation.

Do not add Parties-specific domain logic to EventStore. If a proof item needs a domain adapter, either prove the adapter as consumer-owned or mark the owner proof `still blocked` with the exact missing EventStore API.

## Validation

Run focused validation first, then the broadest practical EventStore validation lane:

```bash
dotnet test tests/Hexalith.EventStore.Client.Tests/
dotnet test tests/Hexalith.EventStore.Testing.Tests/
dotnet test tests/Hexalith.EventStore.DomainService.Tests/
dotnet test tests/Hexalith.EventStore.Server.Tests/
dotnet build Hexalith.EventStore.slnx --configuration Release
git diff --check
```

If a broad lane is environment-blocked, record the exact blocker separately from the focused evidence that ran.

## References

- `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-10.md`
- `_bmad-output/initiative-eventstore/archive-v6/epics.md`
- `_bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md`
- `_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md`
- `src/Hexalith.EventStore.DomainService/IDomainProjectionHandler.cs`
- `src/Hexalith.EventStore.DomainService/IDomainQueryHandler.cs`
- `src/Hexalith.EventStore.Client/Projections/IReadModelStore.cs`
- `src/Hexalith.EventStore.Client/Projections/ReadModelWritePolicy.cs`
- `src/Hexalith.EventStore.Client/Queries/IQueryCursorCodec.cs`
- `src/Hexalith.EventStore.Client/Queries/QueryCursorScope.cs`
- `../parties/_bmad-output/implementation-artifacts/8-6-ac1-llm-instructions.md`
- `../parties/_bmad-output/implementation-artifacts/8-6-projection-and-query-sdk-migration.md`
- `../parties/_bmad-output/implementation-artifacts/story-8-3-platform-api-prerequisite-matrix.md`

## Dev Agent Record

### Agent Model Used

GPT-5 Codex

### Implementation Plan

- Load EventStore owner context, current sprint tracking, and Parties AC1 gate artifacts before source inspection.
- Inspect the projection/query SDK seams and focused tests, classifying each required proof item as already available, additive API/test added, or blocked.
- Prefer proof-only evidence unless a generic EventStore SDK change is clearly justified; do not add Parties-specific logic.
- Produce a proof packet with source paths, test paths, validation commands, rollback note, known limitations, and a final decision.

### Debug Log References

- 2026-07-10T14:03:47+02:00 - Ran `git rev-parse HEAD`; EventStore SHA recorded as `f31777ae8dd3902f65a27777a04ee49d790a6e8f`.
- 2026-07-10T14:03:47+02:00 - Marked sprint status for `1-8-projection-query-sdk-owner-parity-proof` from `ready-for-dev` to `in-progress`.
- 2026-07-10T14:03:47+02:00 - Loaded EventStore instructions, project context files, Git instructions, sprint status, story file, and Parties AC1 gate artifacts.
- 2026-07-10T14:03:47+02:00 - Inspected SDK source surfaces for projection/query handlers, read-model store/write policy, cursor codec/scope, registration APIs, freshness metadata, replay, and rebuild orchestration.
- 2026-07-10T14:03:47+02:00 - Ran focused validation and Release build; all executed lanes passed.
- 2026-07-10T14:03:47+02:00 - Produced `_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-sample-domain-centric-adoption-plan.md` with final decision `still blocked`.
- 2026-07-10T15:41:22+02:00 - Applied code-review corrections: reclassified unsupported G10 and replay claims, recorded additional projection-seam blockers, made rebuild paging risk explicit, and corrected approval, pin, erasure, and cursor evidence.

### Completion Notes

- Recorded the intended EventStore consuming SHA: `f31777ae8dd3902f65a27777a04ee49d790a6e8f`.
- Cited all required SDK source surfaces, including `IDomainProjectionHandler`, `IDomainQueryHandler`, `IReadModelStore`, `ReadModelWritePolicy`, `IQueryCursorCodec`, `QueryCursorScope`, and domain-service registration/dispatch APIs.
- Classified the intended EventStore pin and cursor scope compatibility as already available. G3 read-model erasure, G10 batching/equivalent, G6 freshness mapping, duplicate/out-of-order projection replay, and full rebuild verification remain blocked.
- Recorded additional blocking constraints: the synchronous projection handler cannot safely use the asynchronous read-model store, domain-only routing cannot register both Parties projection handlers, and paged rebuild delivery can overwrite full-replay state with a partial page.
- No additive SDK code was implemented; all identified blockers are named precisely per AC4, and the proof packet explicitly does not authorize consuming repos to mark the prerequisite row `available`.

### File List

**Added**
- `_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-sample-domain-centric-adoption-plan.md`

**Modified**
- `_bmad-output/initiative-eventstore/archive-v6/implementation/1-8-projection-query-sdk-owner-parity-proof.md`
- `_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml`

## Change Log

| Date | Version | Description | Author |
| --- | --- | --- | --- |
| 2026-07-10 | 0.1 | Produced the EventStore projection/query SDK owner proof packet and recorded final decision `still blocked` because G3 erasure hooks, G6 full freshness mapping, and full rebuild verification against aggregate replay are not fully satisfied. | GPT-5 Codex |
| 2026-07-10 | 0.2 | Applied adversarial review corrections and expanded the `still blocked` decision with unsupported G10/replay classifications and concrete projection-seam limitations. | GPT-5 Codex |

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R9 — FR9 in the approved v6 planning sources.
- R18 — NFR14 in the approved v6 planning sources.
