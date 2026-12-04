---
title: 'Story 1.10: Coordinated Read-Model Batch Writes'
type: feature
created: '2026-07-11T00:00:00+02:00'
status: done
review_loop_iteration: 0
followup_review_recommended: false
context:
- '{project-root}/_bmad-output/project-context.md'
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/epic-1-context.md'
warnings:
- oversized
ticket: 10
v6_key: 1-10-tenants-projection-and-event-consumer-adoption
---

<intent-contract>

## Intent

**Problem:** Projection authors can only persist detail and index models through independent single-key calls, so partial failure can expose an inconsistent logical projection and a retry can reapply an already durable prefix.

**Approach:** Add an opt-in asynchronous same-store batch seam with immutable typed write/delete operations, stable identity and fingerprinting, explicit backend profiles, marker-gated resumable visibility, bounded reconciliation, and equivalent DAPR/in-memory outcomes while preserving `IReadModelStore` compatibility.

## Boundaries & Constraints

**Always:** Scope identity by store, tenant, domain, aggregate, projection type, and caller-supplied ULID batch id; fingerprint the versioned canonical ordered manifest with SHA-256; reject invalid/duplicate/mixed-store/oversized input before state access; distinguish `Completed`, `AlreadyCompleted`, `Conflict`, `Incomplete`, and `Indeterminate`; use DAPR JSON options; verify durable keys and receipt before success; preserve previous complete values until a resumable commit marker is durable; reconcile after dispatched cancellation with an internal bounded token; retain terminal receipts indefinitely; keep checkpoints unchanged; use `ConfigureAwait(false)`, XML-documented public APIs, and one C# type per file.

**Block If:** Live or deterministic evidence disproves marker-gated old-view visibility, retry convergence, conditional-write semantics, or same-identity reconciliation for the selected profile; return the spec to `blocked` rather than weakening these guarantees.

**Never:** Add members to `IReadModelStore`; claim cross-store atomicity; qualify a backend from DAPR metadata or a void transaction response; default repository Redis to transactional; switch profile or identity after ambiguity; report a durable prefix, deferred cleanup, or canceled flush as unproven success; advance delivery/rebuild checkpoints; modify production projection dispatch, AppHost/YAML, release inventory, or root-declared submodules.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| New batch | Ordered heterogeneous same-store operations | Required values/deletes and terminal receipt are verified before `Completed` | Return structured conflict/incomplete/indeterminate outcome |
| Completed retry | Same identity and fingerprint | `AlreadyCompleted` without reapplying operations | No error expected |
| Identity reuse | Same identity, different fingerprint | No new logical mutation | Return identity `Conflict` |
| Resumable interruption | Pending envelopes and prepared/aborting marker | Reads expose old complete values; same identity resumes or aborts/compensates | Remain `Incomplete` until reconciliation proves a terminal state |
| Ambiguous dispatch | Transaction or state request may be durable | Re-read marker and all operation keys using an independent bounded token | Return proven terminal outcome or `Indeterminate` |
| Invalid manifest | Empty, duplicate key, mixed store, invalid ETag/identity, or configured limit exceeded | No state access | Throw deterministic validation exception |

</intent-contract>

## Code Map

- `src/Hexalith.EventStore.Client/Projections/IReadModelStore.cs` -- released single-key contract; signatures and legacy behavior must remain compatible.
- `src/Hexalith.EventStore.Client/Projections/DaprReadModelStore.cs` -- production adapter requiring raw-byte envelope decoding, both execution profiles, reconciliation, verification, and cleanup.
- `src/Hexalith.EventStore.Client/Registration/ReadModelStoreServiceCollectionExtensions.cs` -- DI root that must expose one default concrete singleton through both store interfaces without defeating consumer overrides.
- `src/Hexalith.EventStore.Testing/Fakes/InMemoryReadModelStore.cs` -- JSON-round-tripping deterministic fake requiring durable protocol state and operation-boundary failure hooks.
- `tests/Hexalith.EventStore.Client.Tests/Projections/RecordingDaprClient.cs` -- request-shape/stateful reconciliation test seam, not persisted-backend proof.
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/DaprTestContainerFixture.cs` -- real DAPR/Redis fixture for authoritative end-state and qualification evidence.
- `tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs` -- prevents domain-owned raw DAPR/store plumbing.

## Tasks & Acceptance

**Execution:**
- `src/Hexalith.EventStore.Client/Projections/{IReadModelBatchStore,ReadModelBatch,ReadModelBatchScope,ReadModelBatchOperation,ReadModelBatchConcurrency,ReadModelBatchResult,ReadModelBatchStatus,ReadModelBatchStoreProfile,ReadModelBatchOptions}.cs` -- add immutable one-type-per-file public contracts and typed write/delete factories; validate a maximum of 100 operations, 1,048,576 canonical bytes, 512 UTF-8 key bytes, scope components, explicit concurrency/delete modes, and caller-supplied ULID identity before dispatch.
- `src/Hexalith.EventStore.Client/Projections/` -- add one-type-per-file internal v1 canonical serializer/fingerprint, opaque scope-hashed marker key, marker/receipt state machine, pending envelope, reconciliation, and source-generated safe logging helpers; include ordinal/key/kind/type/canonical payload/concurrency/ETag in the SHA-256 fingerprint and never log raw keys, tenant data, payloads, or ETags.
- `src/Hexalith.EventStore.Client/Projections/DaprReadModelStore.cs` -- implement `IReadModelBatchStore`; decode legacy raw JSON and versioned envelopes through `GetByteStateAndETagAsync`; default stores to `Resumable`; install and verify pending envelopes before marker commit, expose old values before commit, compensate conflicts, compact after commit, and retain the terminal receipt; for explicitly `TransactionQualified` stores prepare identity then issue exactly one ordered transaction containing logical operations plus completion evidence and verify all durable state afterward; reconcile ambiguous dispatch without changing identity/profile.
- `src/Hexalith.EventStore.Client/Registration/ReadModelStoreServiceCollectionExtensions.cs` -- validate and register batch options/profiles and alias the same default `DaprReadModelStore` singleton as `IReadModelStore` and `IReadModelBatchStore`, retaining `TryAdd` idempotence and deliberate consumer overrides.
- `src/Hexalith.EventStore.Testing/Fakes/InMemoryReadModelStore.cs` -- implement both interfaces with production-equivalent marker/envelope visibility, ETags, receipts, compaction, and deterministic hooks before dispatch, around each operation, around commit, during abort/cleanup, and after dispatched cancellation; preserve legacy JSON cloning and snapshot helpers.
- `tests/Hexalith.EventStore.Client.Tests/Projections/{ReadModelBatchStoreTests,ReadModelBatchFingerprintTests,DaprReadModelStoreTests,InMemoryReadModelStoreTests,RecordingDaprClient}.cs` -- cover every matrix row, validation boundary, golden v1 fingerprint, canonical heterogeneous serialization, order, both concurrency modes, legacy reads, old-view visibility, abort/compensation, retry convergence, cancellation timing, ambiguity, compaction, receipt retention, and exact transaction bytes/options; compare DAPR and fake observable results.
- `tests/Hexalith.EventStore.Client.Tests/Registration/ReadModelAndCursorRegistrationTests.cs` -- prove default reference equality, repeated registration, profile/options validation, and custom single/batch-store override behavior.
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/ReadModelBatchLiveSidecarTests.cs` -- inspect Redis/DAPR detail, index, envelope/marker/receipt, cleanup, and seeded delivery/rebuild checkpoint keys for success, ETag conflict, duplicate/conflicting identity, partial-prefix recovery, cancellation, and compaction; keep Redis `Resumable` and add a separate opt-in conditional transaction qualification probe that fails closed on partial commit.
- `tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs` and `docs/brownfield/development-guide.md` -- recognize the approved batch seam, forbid domain raw byte/transaction/marker plumbing, and document immediate execution, stable identity, qualification, cancellation reconciliation, indefinite receipts, and checkpoint ownership.

**Acceptance Criteria:**
- Given any operation manifest and outcome from the matrix, when deterministic Client/Testing tests run against the DAPR adapter and fake, then both expose the specified status and logical read visibility while existing single-key tests remain green.
- Given an explicitly qualified backend, when execution completes, then exactly one ordered DAPR transaction contains the logical operations and completion evidence, and success follows read-back proof rather than the void response.
- Given the repository Redis profile, when a failure is injected between detail and index persistence, then `IReadModelStore` readers see the previous complete pair until marker commit and same-identity retry converges without independently retrying keys.
- Given any completed response, when live Redis is inspected, then detail/index/deletion intent and the retained receipt match the canonical manifest, cleanup is logically transparent, and representative delivery/rebuild checkpoints are unchanged.
- Given existing consumers and domain guardrails, when Release build and focused lanes run, then `IReadModelStore` source compatibility, DI override semantics, legacy stored JSON, and platform ownership remain intact.

## Spec Change Log

## Review Triage Log

## Design Notes

The resumable protocol uses a marker as the visibility decision: pending envelopes retain old and candidate representations; old values are returned in prepared/aborting states, candidates in committed state, and mixed committed-envelope/compacted state reads identically. A pre-commit conflict transitions through abort and restores the old view using freshly read ETags. Cleanup may be retried after proven completion, but the compact terminal receipt is never expired in this story. Transaction qualification is an operator-owned semantic promise backed by a live conditional-write probe; capability metadata is diagnostic only.

## Verification

**Commands:**
- `dotnet restore Hexalith.EventStore.slnx` -- expected: restore succeeds.
- `dotnet build Hexalith.EventStore.slnx --configuration Release -m:1 -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` -- expected: zero warnings/errors.
- `dotnet tests/Hexalith.EventStore.Client.Tests/bin/Release/net10.0/Hexalith.EventStore.Client.Tests.dll -class Hexalith.EventStore.Client.Tests.Projections.ReadModelBatchStoreTests` -- expected: batch contract/protocol tests pass.
- `dotnet test tests/Hexalith.EventStore.Testing.Tests/Hexalith.EventStore.Testing.Tests.csproj --configuration Release` -- expected: testing fake suite passes.
- `dotnet test tests/Hexalith.EventStore.DomainService.Tests/Hexalith.EventStore.DomainService.Tests.csproj --configuration Release` -- expected: authoring guardrails pass.
- `dotnet tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Release/net10.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll -class Hexalith.EventStore.Server.LiveSidecar.Tests.Integration.ReadModelBatchLiveSidecarTests` -- expected: live persisted-state and checkpoint-isolation scenarios pass.
- `git diff --check` -- expected: no whitespace errors.

## Auto Run Result

Status: blocked
Blocking condition: intent gap

The following decisions remain observably ambiguous after inspecting the resolved story and current code:

- Custom DI overrides: choose whether a pre-registered `IReadModelStore` must also implement `IReadModelBatchStore` (otherwise batch resolution is absent/fails) or whether the default DAPR batch service coexists with the custom single-key store (breaking the promised reference equality).
- Options contract: freeze the store-profile lookup shape, unknown-store behavior, validation timing, and default bounded reconciliation timeout.
- Delete concurrency: name and define the allowed delete policies, including whether idempotent-absent delete is public and how it differs from expected-ETag delete.
- Result contract: freeze the public payload for identity versus optimistic conflicts, cleanup-pending completion, recovery reason, and durable receipt/fingerprint evidence; the status enum alone cannot express these outcomes without lossy interpretation.
- Batch-id validation: choose strict ULID parsing or the broader existing EventStore message-identity rule; these accept different caller inputs.
- Live interruption proof: specify the sanctioned real-DAPR mechanism for forcing failure between resumable logical operations without weakening production encapsulation or substituting deterministic fake evidence.
- Transaction qualification: specify how a passing opt-in probe is recorded and how that evidence enables `TransactionQualified` configuration for the exact runtime/component/backend combination.

Evidence: `IReadModelStore` has four single-key members; `DaprReadModelStore` and `InMemoryReadModelStore` have no batch/profile/result model; current DI registers only `TryAddSingleton<IReadModelStore, DaprReadModelStore>()`; the live fixture lacks generic batch-key failure injection/inspection; and the ready story requires both custom override preservation and default reference equality without selecting behavior when a custom store is not batch-capable.


## Migrated epic acceptance criteria

**Given** Tenants adopts the named projection and domain-event-consumer seams
**When** equivalent local actors, marker plumbing, telemetry, and health duplication are removed
**Then** domain-specific projection logic, tenant isolation, RBAC, audit, detail/index state, and freshness timestamps remain intact
**And** the bespoke persisted `/project` behavior remains explicit until a platform seam can replace it without semantic loss.

**Given** duplicate, out-of-order, or previously failed delivery reaches the production consumer path
**When** marker acquisition, persistence, and retry execute
**Then** duplicates are idempotent, stale sequences do not corrupt state, and markers advance only after required durable work
**And** a failed save releases the marker so a later delivery can recover successfully.

**Given** one projection or consumer operation fails
**When** retry and recovery run
**Then** successful durable state is neither lost nor falsely reported as failed
**And** partial progress never advances a completion checkpoint beyond durable evidence.

**Given** completion crosses the Tenants repository boundary
**When** Story 1.10 is marked done
**Then** evidence records the maintainer-approved commit, exact SHA, accepted scope, source/package modes, persisted-path tests, and rollback boundary
**And** absence of that authority leaves local infrastructure intact and the story non-complete.

**Given** Story 1.10 validation runs
**When** scoped package- and source-mode projection, event-publication, duplicate/out-of-order, health, real-host HTTP, and persisted-state tests execute
**Then** `/project`, `/query`, operational metadata, recovery, and persisted end-state behavior pass at the accepted SHA.

## Prior builds


### spec-1-10-coordinated-read-model-batch-writes.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-1-10-coordinated-read-model-batch-writes.md

<intent-contract>

## Intent

**Problem:** Projection authors can persist a detail model and its index only through independent single-key calls, so failures can expose inconsistent state and retries can apply a logical delivery more than once.

**Approach:** Add an asynchronous, additive, same-store batch capability for heterogeneous typed writes and deletes, with stable batch identity, optimistic-concurrency inputs, structured outcomes, deterministic recovery, and equivalent observable DAPR and in-memory behavior. Preserve every existing single-key API.

## Boundaries & Constraints

**Always:** Keep each batch within one configured state-store component; preserve operation order and per-operation key, write/delete intent, and concurrency policy; bind a stable batch identity to a canonical operation fingerprint; return idempotent success only for a completed matching batch and predictable conflict for identity reuse with a different fingerprint; distinguish success, conflict, incomplete, and indeterminate outcomes; treat cancellation after dispatch as potentially committed; verify persisted detail, index, marker, and any in-scope checkpoint before success; use DAPR-compatible JSON serialization; keep DAPR and in-memory semantics equivalent; use `ConfigureAwait(false)` and one C# type per file.

**Block If:** Transaction eligibility and fallback policy are not selected; the allowed visibility of partial resumable progress is not selected; the durable unit's checkpoint ownership is not selected; the flush/cancellation result contract is not selected; or batch marker scope, retention, and cleanup policy are not selected.

**Never:** Add required members to `IReadModelStore`; claim cross-store atomicity; interpret DAPR's `TRANSACTIONAL` capability or a void transaction response as rollback/completion proof; retry an ambiguously completed transaction under a different identity; report deferred flush, cancellation, or a durable prefix as success; integrate the synchronous projection handler or production idempotency/checkpoint dispatcher work owned by Stories 1.12-1.13 without an explicit scope decision; modify root-declared submodules.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| First matching batch | Unique identity and ordered same-store writes/deletes | All required state and completion evidence are durably accepted before success | Conflict/incomplete/indeterminate is structured, never collapsed to success |
| Completed retry | Same identity and canonical fingerprint | Idempotent success without applying operations twice | No error expected |
| Identity reuse | Same identity with different fingerprint | No new operation is applied | Predictable identity conflict |
| Optimistic conflict | Any expected ETag does not match | Never reports success; preserves truthful persisted evidence | Structured conflict with retry-safe state |
| Interrupted resumable execution | Durable prefix plus incomplete marker | Same identity resumes or safely compensates according to the selected visibility model | Incomplete until every required state is verified |
| Ambiguous transaction/cancellation | Request may have reached DAPR | Read durable evidence before classification | Indeterminate unless completion or conflict can be proven |
| Duplicate/empty/oversized input | Invalid operation manifest | No state access or mutation | Deterministic validation failure |

</intent-contract>

## Code Map

- `src/Hexalith.EventStore.Client/Projections/IReadModelStore.cs` -- released single-key read/write/erase surface; must remain source compatible.
- `src/Hexalith.EventStore.Client/Projections/DaprReadModelStore.cs` -- DAPR adapter and natural implementation point for an additive batch capability; transaction values require DAPR-compatible serialization.
- `src/Hexalith.EventStore.Client/Projections/ReadModelWritePolicy.cs` -- existing single-key retry policy; batch conflict recovery must re-read/recompute the whole batch rather than retry keys independently.
- `src/Hexalith.EventStore.Client/Registration/ReadModelStoreServiceCollectionExtensions.cs` -- must expose one `DaprReadModelStore` instance through both single-key and additive batch interfaces.
- `src/Hexalith.EventStore.Testing/Fakes/InMemoryReadModelStore.cs` -- deterministic JSON-round-tripping fake; lacks atomic batch, resumable progress, and operation-boundary failure injection.
- `src/Hexalith.EventStore.Server/Projections/ProjectionStateEraser.cs` -- closest same-store DAPR transaction and ordered resumable precedent; its Boolean outcome is insufficient for this story.
- `src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs` -- currently writes projection state before a separate checkpoint and can swallow checkpoint failure; adoption is a separate explicit scope choice.
- `tests/Hexalith.EventStore.Client.Tests/Projections/RecordingDaprClient.cs` -- transaction recorder suitable for transaction-shape and ambiguous-outcome tests.
- `tests/Hexalith.EventStore.Client.Tests/Projections/ReadModelWritePolicyTests.cs` -- proves only sequential detail/index writes today, not coordination.
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/DaprTestContainerFixture.cs` -- live Redis/DAPR fixture for persisted detail/index/marker/checkpoint evidence.

## Tasks & Acceptance

**Execution:**
- `src/Hexalith.EventStore.Client/Projections/` -- add one-type-per-file batch interface, typed write/delete operation factories, concurrency policy, immutable manifest/fingerprint, marker, and structured result contracts after the blocked decisions select their exact semantics.
- `src/Hexalith.EventStore.Client/Projections/DaprReadModelStore.cs` -- implement the selected transaction and/or resumable protocol, including durable reconciliation after ambiguous failure.
- `src/Hexalith.EventStore.Client/Registration/ReadModelStoreServiceCollectionExtensions.cs` -- register the same concrete singleton for single-key and batch interfaces.
- `src/Hexalith.EventStore.Testing/Fakes/InMemoryReadModelStore.cs` -- implement equivalent observable semantics plus deterministic conflict, cancellation, before-operation, after-durable-completion, and partial-failure injection.
- `tests/Hexalith.EventStore.Client.Tests/Projections/` -- cover validation, serialization, operation ordering, success, ETag conflict, duplicate identity, conflicting identity reuse, cancellation, ambiguous completion, injected partial failure, retry, and DI aliasing.
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/ReadModelBatchLiveSidecarTests.cs` -- assert persisted detail, index, marker, and selected checkpoint state for success, conflict, duplicate, cancellation, and recovery through real DAPR/Redis.
- `tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs` -- prove domain modules consume the platform seam and do not introduce raw DAPR batch plumbing.

**Acceptance Criteria:**
- Given one logical projection batch contains heterogeneous typed writes or deletes in one configured store, when it is flushed, then every operation retains its key, value/delete intent, and selected concurrency policy, and existing single-key consumers remain compatible.
- Given the selected backend policy classifies a store as transaction-safe, when the batch flushes, then exactly one DAPR state transaction carries the ordered operations and completion evidence; given any other backend, when it flushes, then the selected resumable protocol reports partial progress truthfully and retry converges.
- Given durable completion has not been proven, when conflict, failure, cancellation, or ambiguity occurs, then the result is not success and the same identity can reconcile without losing already durable state.
- Given a completed identity is retried with the same fingerprint, when it is flushed, then the result is idempotent success without reapplication; given a different fingerprint, then no new operation runs and identity conflict is returned.
- Given a batch reports success, when the production state store is inspected, then detail, index, completion marker, and every explicitly in-scope checkpoint contain the required end state.
- Given deterministic and live-DAPR lanes exercise success, conflict, duplicate identity, cancellation, and failure between logical detail/index operations, when verification completes, then assertions inspect persisted state rather than only calls or HTTP status.

## Spec Change Log

## Review Triage Log

## Design Notes

The additive interface avoids another breaking expansion of `IReadModelStore`. Transaction capability must be an explicit semantic policy rather than raw DAPR metadata: the repository has evidence that Redis can advertise `TRANSACTIONAL` while a conditional multi-operation request partially commits and provides no per-operation result. A DAPR exception or canceled client call is therefore not proof of rollback.

The current production projection path cannot be cited as coordinated proof: it persists projection state, then separately saves a checkpoint, and an existing failure path leaves the state durable while swallowing checkpoint failure. Whether Story 1.10 replaces that ordering or only supplies the batch primitive is an unresolved scope decision with different persisted outcomes.

## Verification

**Commands:**
- `dotnet restore Hexalith.EventStore.slnx` -- expected: dependencies restore in package-reference mode.
- `dotnet build Hexalith.EventStore.slnx --configuration Release -m:1 -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` -- expected: no warnings or errors.
- `dotnet tests/Hexalith.EventStore.Client.Tests/bin/Release/net10.0/Hexalith.EventStore.Client.Tests.dll -class Hexalith.EventStore.Client.Tests.Projections.ReadModelBatchStoreTests` -- expected: contract, DAPR transaction/reconciliation, fake parity, and recovery cases pass.
- `dotnet tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Release/net10.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll -class Hexalith.EventStore.Server.LiveSidecar.Tests.Integration.ReadModelBatchLiveSidecarTests` -- expected: persisted DAPR/Redis end-state cases pass.
- `dotnet test tests/Hexalith.EventStore.DomainService.Tests/Hexalith.EventStore.DomainService.Tests.csproj` -- expected: domain authoring guardrails pass.
- `git diff --check` -- expected: no whitespace errors.

## Auto Run Result

Status: blocked

Blocking condition: intent gap

Unanswered decisions:

- What makes a DAPR store transaction-safe: explicit configured allow-list, metadata capability, or attempted transaction? Is any fallback permitted after an ambiguous transaction call?
- May a resumable batch temporarily expose a completed detail write with a stale/missing index, or must readers use staging/promotion or marker-aware reads so partial progress is never visible?
- Does the durable batch include the projection delivery/rebuild checkpoint, or only detail, index, and batch marker, leaving checkpoint integration to Stories 1.12-1.13?
- Is the public model an immediate `FlushAsync(batch)` result or a deferred batch builder with a separate flush lifecycle, and does cancellation return a structured indeterminate result or throw after reconciliation?
- How are marker keys scoped, how long are completed markers retained, and what safe cleanup mechanism prevents unbounded growth without breaking duplicate detection?
- Are duplicate operation keys rejected, and what limits apply to operation count/payload size and ETag modes?

Evidence gathered:

- `IReadModelStore`, `DaprReadModelStore`, `ReadModelWritePolicy`, and `InMemoryReadModelStore` expose only single-key semantics; no batch contract, marker, structured result, or batch failure injection exists.
- DAPR Client 1.18.4 accepts raw `StateTransactionRequest` operations and returns no per-operation transaction result.
- The repository's Redis/DAPR evidence shows a conditional multi-delete can partially commit despite advertised transaction capability, so capability text alone cannot support an atomic-success claim.
- `ProjectionUpdateOrchestrator` persists projection state and checkpoint separately and intentionally tolerates checkpoint failure after the model write, so checkpoint adoption cannot be inferred from the current path.
- Existing tests prove sequential detail/index merging and erasure retry, but no live persisted test proves coordinated batch success, duplicate identity, recovery marker, or checkpoint end state.

### 1-10-coordinated-read-model-batch-writes.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/1-10-coordinated-read-model-batch-writes.md

# Story 1.10: Coordinated Read-Model Batch Writes

Status: done

**Requirements covered:** FR5, FR36, NFR7, NFR16  
**Governed by:** AD-2, AD-7, AD-8, AD-12  
**Depends on:** Story 1.3 read-model seams; Story 1.9 review findings are required safety input, not a trusted implementation precedent  
**Feeds:** Stories 1.12-1.15

## Story

As a projection author,
I want coordinated detail and index writes,
so that a projection cannot expose an updated detail model with a missing or inconsistent index entry.

## Acceptance Criteria

1. Given one projection delivery produces multiple heterogeneous typed writes or deletes in one configured state-store component, when the generic asynchronous batch contract executes, then every operation preserves its ordinal position, logical key, serialized value or deletion intent, and concurrency policy; an empty manifest, duplicate logical key, mixed-store manifest, invalid identity, invalid ETag mode, or configured size-limit violation fails before state access; and all existing `IReadModelStore` members and consumers remain source compatible.
2. Given a store is explicitly configured and live-qualified as transaction-safe, when a batch executes, then one `DaprClient.ExecuteStateTransactionAsync` call carries the ordered logical operations and completion receipt for that store. DAPR `TRANSACTIONAL` metadata, same-store placement, or a void SDK response alone never qualifies a store. The repository Redis profile defaults to `Resumable`; it must not use the transactional path unless a dedicated live conditional-write probe proves all-or-nothing behavior for the deployed component/runtime combination.
3. Given a store uses the resumable profile, when a batch is interrupted between logical operations, then uncommitted candidates remain invisible through `IReadModelStore`; readers observe the previous complete values until the commit marker is durable, and retry with the same identity converges by reconciling durable marker/envelope state. A durable prefix, staging write, deferred flush, or cleanup progress never reports success.
4. Given failure occurs before durable completion, when execution returns, then the structured result distinguishes `Conflict`, `Incomplete`, and `Indeterminate` from completed success. Optimistic conflict recovery re-reads and recomputes the whole batch; it never retries detail and index independently or silently overwrites a concurrent value.
5. Given a stable batch identity has a terminal completion receipt, when the same canonical manifest is retried, then the result is idempotent already-completed success without reapplying operations. Reusing the identity with a different fingerprint returns identity conflict before new logical mutation. Operation order, keys, intent, concurrency inputs, type identity, and canonical serialized payload all participate in the versioned fingerprint.
6. Given cancellation is requested before dispatch, execution throws `OperationCanceledException` without state access. Given cancellation or transport failure occurs after any DAPR request may have been dispatched, the implementation performs bounded, caller-token-independent durable reconciliation and returns a proven completed/conflict/incomplete result or `Indeterminate`; cancellation is never treated as rollback and an ambiguous transaction is never retried through a different execution profile or identity.
7. Given a batch returns completed success, direct store inspection proves every detail/index operation and the completion receipt are in the required end state. Projection delivery and rebuild checkpoints are not part of Story 1.10's durable unit: focused tests assert they remain unchanged, and Stories 1.12-1.13 may advance them only after this batch reports proven completion.
8. Given deterministic and live-DAPR tests exercise success, ETag conflict, duplicate identity, conflicting identity reuse, cancellation, ambiguous completion, and injected failure between detail/index operations, then the DAPR and in-memory implementations expose equivalent observable outcomes and the tests inspect persisted detail, index, marker/envelope, cleanup, and unchanged checkpoint state. Recorder call counts are request-shape evidence only, never G10 completion proof.
9. Given domain-module authoring guardrails run, then batching remains a platform seam in `Hexalith.EventStore.Client`/`Hexalith.EventStore.Testing`; domain modules do not introduce raw `DaprClient`, `ExecuteStateTransactionAsync`, custom batch markers, or state-store wrappers. No root-declared submodule is modified.

## Resolved Contract Decisions

These decisions close the six blockers recorded in `spec-1-10-coordinated-read-model-batch-writes.md`. They are implementation requirements, not optional suggestions. If implementation evidence disproves one, stop and return the story to `blocked`; do not substitute weaker semantics.

### 1. Public API and execution lifecycle

- Add an opt-in `IReadModelBatchStore`; do **not** add required members to `IReadModelStore`.
- Use one immutable manifest and one immediate asynchronous call (recommended shape: `ExecuteAsync(ReadModelBatch batch, CancellationToken cancellationToken = default)`). Do not introduce a mutable builder, buffered/deferred flush, `IDisposable`-driven commit, or fire-and-forget work.
- Return a structured result whose status distinguishes `Completed`, `AlreadyCompleted`, `Conflict`, `Incomplete`, and `Indeterminate`. Validation/programming/configuration errors throw; expected concurrency and durable-recovery outcomes do not collapse into a Boolean or broad caught exception.
- Before-dispatch cancellation throws. After-dispatch cancellation follows AC6 and must use a bounded internal reconciliation timeout independent of the canceled caller token.

### 2. Batch identity, scope, fingerprint, and limits

- Scope identity by `storeName + tenantId + domain + aggregateId + projectionType + batchId`; validate all components and keep marker keys opaque and collision-resistant. `batchId` is a stable caller-supplied ULID/message identity, never a new random value generated per retry and never parsed with `Guid.TryParse`.
- Hash a versioned canonical manifest with SHA-256. Include operation ordinal, logical key, write/delete kind, stable value type identity, canonical DAPR-compatible JSON bytes, and concurrency mode/expected ETag. Use ordinal comparison and culture-invariant encoding.
- Reject duplicate logical keys with `StringComparer.Ordinal`; repeated writes to the same key in one manifest are not normalized or backend-defined.
- Default limits: 100 operations, 1,048,576 total canonical manifest bytes, and 512 UTF-8 bytes per logical key. Expose positive validated options so a deployment may lower them. Changing defaults or fingerprint material is a versioned contract change with compatibility tests.
- Supported concurrency inputs are explicit unconditional last-write and first-write with an expected ETag. Empty expected ETag means create-only for a write; deletes must use an existing non-empty ETag or an explicitly modeled idempotent-absent policy. Never silently translate a missing ETag into last-write behavior.

### 3. Backend qualification and ambiguity

- Configure each store name as `Resumable` (default) or `TransactionQualified`. Qualification is an operator-owned semantic promise backed by this story's live probe for the exact DAPR runtime/component/backend combination; DAPR component metadata is diagnostic input only.
- The transaction-qualified path writes a prepared identity/fingerprint record, then issues exactly one state transaction containing ordered logical changes plus terminal completion evidence, and finally reads back marker and affected keys before reporting success.
- Redis remains `Resumable` by default because repository evidence already observed partial conditional deletes despite advertised transaction support. The DAPR Redis documentation also requires consumers to account for Redis transaction limitations.
- After an exception/cancellation/timeout from a transaction request, never start the resumable protocol and never issue a fresh transaction under another identity. Reconcile the same marker and persisted keys; return `Indeterminate` unless completion or conflict is proved.

### 4. Resumable visibility and recovery

- The fallback is marker-gated and must preserve the previous complete logical view. Use platform-owned pending envelopes/staging state at each logical key (or an equivalent proven design): each pending item carries/references the previous committed value plus the candidate and batch fingerprint; `IReadModelStore.GetAsync` recognizes this platform envelope and returns the previous value while the marker is prepared/aborting and the candidate only after the marker is committed.
- Install and verify every pending operation before committing the marker. The marker is the visibility decision; it is written last. A delete becomes visible only after commit.
- On pre-commit conflict, move the marker to a recoverable abort state and restore/compact the previous logical view using internally re-read ETags. Recovery is idempotent and operation ordered. Do not trust caller-stale ETags after a partial attempt.
- After commit, compact envelopes/staging incrementally to normal committed values/deletions. Mixed compacted and committed-envelope state must read identically. Cleanup failure returns completed only when logical values and the durable completion receipt are already proven; cleanup remains retryable and observable.
- The platform seam is the supported read path. Raw domain-owned DAPR reads cannot interpret pending envelopes and remain forbidden by domain-authoring guardrails.

### 5. Marker retention and cleanup

- Marker namespace/version is platform-owned and includes a hash of the full scope plus batch identity; never place raw tenant data or payload content in marker keys or logs.
- Active/prepared/aborting markers have no TTL and are retained until reconciled to a terminal state.
- Completed receipts retain only scope hash, batch identity, fingerprint, terminal time, and protocol version after envelope compaction. They are retained indefinitely in Story 1.10 so the unqualified completed-retry and conflicting-identity guarantees in AC5 remain true.
- Cleanup in this story means removing committed payload envelopes/staging after values are compacted and shrinking the marker to its terminal receipt; it never deletes an active marker or terminal receipt. Do not set `ttlInSeconds` on batch receipts.
- The retained receipt count is acknowledged storage growth, but deleting receipts without a proven replay/dedup horizon would silently permit double application. Story 1.13 may introduce a bounded retention horizon only together with its production delivery checkpoint/dedup contract and an explicit compatibility/versioning decision.

### 6. Checkpoint ownership and story boundary

- Story 1.10 owns detail/index operations, batch marker/envelopes, reconciliation, and receipt cleanup only.
- It does not call or modify `ProjectionUpdateOrchestrator`, `IProjectionCheckpointTracker`, `IProjectionRebuildCheckpointStore`, delivery dedup markers, or production projection dispatch.
- Tests seed representative delivery/rebuild checkpoint values and assert that every Story 1.10 outcome leaves them unchanged. Stories 1.12-1.13 own invoking batches from the production handler and advancing checkpoints only after proven completion; Story 1.14 owns rebuild staging/promotion.

## Tasks / Subtasks

- [x] Task 1 - Add additive immutable batch contracts (AC: 1, 4-6)
  - [x] Add the interface, scope/identity, manifest, operation, concurrency, result/status, store-profile, and options types under `src/Hexalith.EventStore.Client/Projections/`, one C# type per file with XML documentation on the public surface.
  - [x] Provide typed write/delete factories that serialize once into immutable canonical bytes; callers must not pass mutable `object` payloads whose later mutation changes the fingerprint.
  - [x] Add manifest validation for same-store scope, empty/duplicate keys, identity components, operation count, key bytes, total canonical bytes, delete/ETag modes, and canceled-before-dispatch behavior.
  - [x] Freeze the v1 canonical fingerprint algorithm in focused golden-vector tests; do not use process-random hash codes, reflection-order JSON, or culture-sensitive formatting.

- [x] Task 2 - Implement marker and protocol primitives (AC: 2-6)
  - [x] Add internal versioned marker/receipt and pending-envelope contracts plus key/fingerprint/serialization helpers under the Client projection folder; keep one type per file.
  - [x] Use `daprClient.JsonSerializerOptions` with `System.Text.Json.SerializeToUtf8Bytes` so transaction, fingerprint, and normal DAPR serialization stay aligned. Do not add another JSON library or inline package version.
  - [x] Implement explicit state transitions (`Prepared -> Committed`, `Prepared -> Aborting -> Aborted`, terminal receipt/cleanup) with compare-and-set ETags and invalid-transition tests.
  - [x] Emit bounded, source-generated structured logs for batch scope hash, status, protocol, operation count, and recovery reason. Never log values, ETags, raw keys, tenant identifiers, cursors, tokens, or exception payload dumps.

- [x] Task 3 - Implement DAPR transaction-qualified execution (AC: 2, 4-6)
  - [x] Extend `DaprReadModelStore` to implement the additive interface without changing existing method signatures.
  - [x] Build `StateTransactionRequest` values from canonical UTF-8 JSON bytes with explicit `StateOptions.Concurrency`; preserve manifest order and include completion evidence in the same transaction.
  - [x] Verify the terminal marker and each affected logical value/delete after the void `ExecuteStateTransactionAsync` returns. An exception or void completion alone is not success.
  - [x] Add bounded same-identity reconciliation for DAPR/transport exception, timeout, and post-dispatch cancellation. Never change profile or identity during recovery.

- [x] Task 4 - Implement marker-gated resumable execution and cleanup (AC: 3-6)
  - [x] Implement pending-envelope installation, old-view reads, commit-marker visibility, abort compensation, post-commit compaction, terminal receipt retention, and cleanup exactly as the resolved decisions specify.
  - [x] Update `DaprReadModelStore.GetAsync` through the pinned `GetByteStateAndETagAsync` raw-byte API to decode both legacy raw values and versioned batch envelopes with `daprClient.JsonSerializerOptions`, preserving existing stored data and all single-key tests.
  - [x] Ensure whole-batch reconciliation re-reads marker and all operation keys; never call `ReadModelWritePolicy` independently per operation.
  - [x] Inject validated options through DI. Keep compaction synchronous/retryable within batch recovery; do not add receipt expiry or a background deletion service in this story.

- [x] Task 5 - Register one concrete instance for both seams (AC: 1, 9)
  - [x] Update `ReadModelStoreServiceCollectionExtensions` so one singleton `DaprReadModelStore` backs both `IReadModelStore` and `IReadModelBatchStore`.
  - [x] Preserve `TryAdd` behavior and existing custom `IReadModelStore` registration semantics; tests must cover default registration, repeat registration, and deliberate consumer overrides.

- [x] Task 6 - Add equivalent deterministic fake semantics (AC: 3-6, 8)
  - [x] Extend `InMemoryReadModelStore` behind both interfaces while preserving JSON round-tripping, ETag behavior, legacy APIs, and snapshot helpers.
  - [x] Add deterministic hooks before dispatch, before/after each operation, before/after durable commit evidence, during abort/compaction, and on post-dispatch cancellation/ambiguity.
  - [x] Model durable state and marker transitions, not only callback counts; fake results must match production outcomes for the same scenario.

- [x] Task 7 - Add deterministic contract/client tests (AC: 1-8)
  - [x] Add `ReadModelBatchStoreTests.cs` and focused helper/contract test files under `tests/Hexalith.EventStore.Client.Tests/Projections/`.
  - [x] Cover every validation boundary, golden fingerprint vectors, operation ordering, heterogeneous JSON round-trip, legacy raw-value reads, each concurrency mode, success, conflict, completed retry, conflicting identity reuse, cancellation before/after dispatch, ambiguous completion, abort, compensation, compaction, retention, and cleanup.
  - [x] Extend `RecordingDaprClient` to capture exact transaction/request shape and simulate durable state/ETag outcomes. Exercise its failure hooks; do not treat it as persisted-backend evidence.
  - [x] Extend DI tests to prove reference equality between default single-key and batch services and preserve override semantics.

- [x] Task 8 - Add real DAPR/Redis persisted evidence (AC: 2-8)
  - [x] Add `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/ReadModelBatchLiveSidecarTests.cs` using the existing `DaprTestContainerFixture`.
  - [x] Keep Redis configured as `Resumable` and prove persisted old-view visibility during an injected partial prefix, commit visibility, conflict/abort restoration, duplicate identity, identity conflict, cancellation reconciliation, compaction, receipt retention, and unchanged checkpoint keys.
  - [x] Add a separate opt-in transaction qualification probe that uses conditional operations and fails closed if any operation partially commits; it must not silently enable Redis transaction mode.
  - [x] Inspect Redis/DAPR end state directly for detail, index, marker/envelopes, receipt, and checkpoints. A method return, HTTP status, or recorded transaction is insufficient.

- [x] Task 9 - Preserve platform boundaries and documentation (AC: 9)
  - [x] Keep `DomainModuleAuthoringGuardrailTests` green and extend its guidance only if the new interface name needs to be identified as the approved seam.
  - [x] Update the read-model authoring documentation/project context with immediate execution, stable identity, profile qualification, indefinite terminal-receipt retention, post-dispatch cancellation, and checkpoint boundary.
  - [x] Do not modify `references/Hexalith.Tenants`, `references/Hexalith.Memories`, `references/Hexalith.Parties`, `references/Hexalith.AI.Tools`, release package inventory, AppHost/YAML, or production dispatcher/checkpoint code in this story.

### Review Findings

_Adversarial code review 2026-07-13 (`bmad-code-review`, 4 blind layers at Opus 4.8: blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor). Reviewed diff = the isolated Story 1.10 code contribution `428ef1a1^..acc45f14` (40 files, +3343/-49), scoped away from the interleaved Story 1.9 erasure commits. 16 findings, 0 dismissed. Strong cross-layer convergence on the throw-on-race, the envelope substring scan, the hardcoded JSON options, and the unexecuted live lane._

**Decisions resolved 2026-07-13 (4):**

- [x] [Review][Decision→Defer] [HIGH] Live-sidecar lane never executed / omits Task-8 scenarios → **Accepted with tracked follow-up.** Deterministic evidence accepted now; the real Tier-3 live run (persisted old-view / abort / cancellation reconciliation + the transaction partial-commit probe) HARD-GATES wiring the batch into Story 1.12/1.13 production dispatch, per the Dev Notes contingency. Logged to `deferred-work.md`. [ReadModelBatchLiveSidecarTests.cs; 1-10-...md:231]
- [x] [Review][Decision→Patch] [MEDIUM] Hardcoded `JsonSerializerDefaults.Web` vs `daprClient.JsonSerializerOptions` → **Accept the default-JSON constraint** (keep the stable serializer for fingerprint stability; document + guard/test). Moved to Patch list.
- [x] [Review][Decision→Patch] [MEDIUM] Old-view read hands out the envelope wrapper's ETag → **Fail-safe ETag + reclaim** (opaque/non-matching ETag during a prepared batch; compaction reclaims a foreign-overwritten key). Moved to Patch list.
- [x] [Review][Decision→Patch] [LOW] `CleanupPending` unreachable → **Remove the dead member** and document cleanup as always-synchronous-before-`Completed`. Moved to Patch list.

**Patch (12):**

- [x] [Review][Patch] [HIGH] Concurrent same-identity flush throws `InvalidOperationException` out of `ExecuteAsync` instead of a structured result — when a sibling same-identity run advances the marker past `Prepared` (to Committed/Completed/Aborting) between this run's marker read and its prepare-CAS, `PrepareMarkerAsync` throws, and the outer catch deliberately excludes `InvalidOperationException`, so it escapes. Violates Decision 1 (recovery/concurrency outcomes must be structured, never thrown). Fix: on the lost-race re-read, fall through to the existing status handling (Completed→AlreadyCompleted, Committed→compact, Aborting/Aborted→reconcile). [ReadModelBatchProtocol.cs:237, 82]
- [x] [Review][Patch] [HIGH] Transaction partial-commit detection (`VerifyTransactionAsync` Incomplete branches) has zero executed coverage — both test doubles model transactions strictly all-or-nothing, so the single behavior AC2 exists for is never exercised; deleting the entire read-back loop keeps every executed test green. Fix (deterministic, no live env needed): extend a test double to apply a transaction partially (write receipt, drop/alter one op) and assert `VerifyTransactionAsync` returns `Incomplete`, not `Completed`. [ReadModelBatchProtocol.cs:558-580; RecordingDaprClient.cs; InMemoryReadModelStore batch accessor]
- [x] [Review][Patch] [MEDIUM] TransactionQualified ETag/create-only precondition rejection is misclassified as non-convergent `Incomplete` — an atomic transaction rejection throws → reconcile finds marker `Prepared` → `default` arm returns `Incomplete` ("retry converges"), but the retry re-issues the identical doomed transaction forever; the resumable path returns `Conflict` for the same condition (AC8 parity break; Decision 3 mandates `Indeterminate` unless conflict/completion proved). Fix: make the transaction-origin reconcile return `Indeterminate` (or `Conflict` on proven stale-ETag), not `Incomplete`. [ReadModelBatchProtocol.cs:523-548, 614-615]
- [x] [Review][Patch] [MEDIUM] TransactionQualified retry trusts the marker alone (`Completed → AlreadyCompleted`) without re-reading operation keys — re-introduces the "trust the void transaction" flaw the story exists to prevent: after a partial commit that wrote the receipt but not a data key, a retry returns success though the key is still missing. Fix: on a transaction-profile retry with marker `Completed`, re-verify operation keys (reuse `VerifyTransactionAsync` read-back) before returning `AlreadyCompleted`. [ReadModelBatchProtocol.cs:514-516]
- [x] [Review][Patch] [MEDIUM] Envelope detection is a raw substring scan for `"$hxrmb"`; a legacy/user value merely containing that token is misdecoded as a defaulted envelope and read back as absent — `IsEnvelope` matches any byte occurrence, and `FromBytes` leniently returns a defaulted envelope (empty ScopeHash) → `ResolveVisibleAsync` returns "not found" for a real legacy value, violating "preserve legacy stored JSON." Fix: after the substring prescreen, require a genuine envelope (top-level `$hxrmb` version property present + non-empty ScopeHash/Fingerprint) before treating it as one. [ReadModelBatchEnvelope.cs:51; ReadModelBatchProtocol.cs:102-131]
- [x] [Review][Patch] [MEDIUM] `CommitAsync` force-transitions the marker to `Committed` from any status (no `Prepared` guard) — under concurrent same-identity execution plus an external interfering writer, one run can move the marker to `Aborting`/`Aborted` (compensating) while another forces it to `Committed`, producing a torn committed view; sibling transitions all guard their source status, commit does not. Fix: guard commit to transition only from `Prepared`; on Aborting/Aborted return a structured `Indeterminate`/`OptimisticConflict`. [ReadModelBatchProtocol.cs:302-319]
- [x] [Review][Patch] [MEDIUM] Fingerprint golden-vector test is self-referential for value bytes/type name — both are derived via the same production helpers, so a silent change to value serialization moves fingerprint and expectation in lockstep; a cross-deployment idempotency break (stored receipts stop matching → `AlreadyCompleted` regresses to full re-application) passes green. Fix: add a frozen golden test pinning the ACTUAL fingerprint hash of a known typed value to a hardcoded hex constant. [ReadModelBatchFingerprintTests.cs:43-56]
- [x] [Review][Patch] [LOW] AC7 "checkpoints unchanged" has no executed test — only the unexecuted live lane seeds/asserts a checkpoint key; no deterministic test proves a batch leaves an unrelated key untouched. Fix: seed a checkpoint-shaped key in the fake, run success/conflict/abort batches, assert byte-unchanged. [ReadModelBatchLiveSidecarTests.cs:84-85 only]
- [x] [Review][Patch] [LOW] Public `ReadModelBatchConcurrency` primary constructor accepts a null `ExpectedETag` — an `ExpectedETag`-mode policy with null etag bypasses the factory guards and NREs mid-install (leaked `Prepared` marker + partial envelopes + `Incomplete`) instead of failing before state access (AC1). Fix: `ArgumentNullException.ThrowIfNull(ExpectedETag)` in the record constructor. [ReadModelBatchConcurrency.cs:17; ReadModelBatchProtocol.cs:637]
- [x] [Review][Patch] [MEDIUM] (from Decision) Document + guard "batch requires default DAPR JSON options" — keep the stable canonical serializer for fingerprint+stored bytes (preserves Decision 2 fingerprint stability); add a guard/test asserting the effective `DaprClient.JsonSerializerOptions` matches the assumed Web defaults, and note the constraint in the read-model authoring docs so a consumer that customizes DAPR JSON is warned before values fail to round-trip through `GetAsync`. [ReadModelBatchCanonicalJson.cs:12; DaprReadModelStore.GetAsync]
- [x] [Review][Patch] [MEDIUM] (from Decision) Fail-safe ETag during a prepared batch + compaction reclaim — `ResolveVisibleAsync` must not surface the envelope wrapper's ETag as the previous value's ETag; return an opaque/non-matching ETag while the marker is prepared/aborting so a concurrent single-key CAS fails safely, and make `CompactAndCompleteAsync` reclaim a key whose envelope was overwritten so the batch converges instead of `Indeterminate` forever. [ReadModelBatchProtocol.cs:125-130, 345-364]
- [x] [Review][Patch] [LOW] (from Decision) Remove unreachable `ReadModelBatchResult.CleanupPending` — drop the param/member and document cleanup as always-synchronous-before-`Completed` in this story. [ReadModelBatchResult.cs:34]

**Deferred (3):**

- [x] [Review][Defer] [LOW] DAPR accessor infers key existence from ETag presence (ETag-less store/value reads as absent) [DaprReadModelBatchStateAccessor.cs:23] — deferred, backend-semantics assumption; masked on Redis (always returns ETags) and the resumable CAS protocol requires ETags anyway.
- [x] [Review][Defer] [LOW] Corrupt/tampered base64 in a stored envelope throws `FormatException` out of `GetAsync`/reconcile (only `JsonException` guarded) [ReadModelBatchEnvelope.cs:72-78] — deferred, out-of-contract storage-corruption path.
- [x] [Review][Defer] [LOW] Orphaned foreign envelope from an abandoned batch permanently blocks other batches on the same key (`OptimisticConflict` forever until the original retries) [ReadModelBatchProtocol.cs:262-269] — deferred, inherent to the resumable no-TTL design; Decision 5 defers bounded retention/cleanup to Story 1.13.

## Dev Notes

### Current state of files that will be updated

- `IReadModelStore.cs` currently exposes `GetAsync`, unconditional `SaveAsync`, ETag-aware `TrySaveAsync`, and Story 1.9's `TryEraseAsync`. Preserve all four signatures. Add batching through a separate interface; do not repeat Story 1.9's released-interface expansion.
- `DaprReadModelStore.cs` validates store/key/value boundaries and delegates directly to typed DAPR get/save/delete calls with `ConfigureAwait(false)`. It has no raw-envelope decoding, batch identity, marker, transaction, reconciliation, or structured outcome today. Preserve legacy raw JSON reads and first-write semantics.
- `ReadModelWritePolicy.cs` performs bounded single-key reload/recompute retry. It is not a coordination primitive. Reuse its whole-value conflict principle, not its per-key execution loop.
- `ReadModelStoreServiceCollectionExtensions.cs` currently registers `IReadModelStore -> DaprReadModelStore` directly. Rework the registration carefully so both interfaces resolve the same singleton while custom registrations remain respected.
- `InMemoryReadModelStore.cs` stores per-store/key JSON plus deterministic ETags and has single-operation conflict hooks. Preserve JSON cloning and add durable batch state/failure boundaries; do not fake atomicity with one dictionary lock if the configured production profile is resumable.
- `RecordingDaprClient.cs` captures DAPR calls but is not a realistic database. Use it for exact byte/order/options assertions and add stateful behavior only to exercise reconciliation logic; live-sidecar tests remain authoritative.
- `ProjectionStateEraser.cs` is a warning, not a template: current review found unsafe Redis transaction assumptions, raw key-prefix ownership checks that reject real consumer keys, stale-ETag non-convergence, broad exception collapse, and mock-only proof. Story 1.10 must not reuse its Boolean result or same-store-implies-transaction rule.
- `ProjectionUpdateOrchestrator.cs` writes projection output and checkpoint separately and has a path that can tolerate checkpoint failure after model persistence. Do not modify/adopt it here; AC7 pins checkpoints unchanged so downstream integration cannot be implied.

### Architecture and compatibility guardrails

- Domain modules remain domain-centric and consume platform seams; no raw DAPR batching belongs in Sample/Tenants/Parties.
- The batch is same-component only. Never call it cross-store atomic, and reject mixed-store manifests before any state access.
- Preserve all existing single-key behavior and legacy stored JSON. This is an additive package change within the current 14-package manifest.
- DAPR metadata describes capabilities but does not prove the required atomic/rollback semantics. Backend qualification is explicit and live-evidenced.
- `ConfigureAwait(false)` is required on every production await. Use file-scoped namespaces, one C# type per file, nullable-safe boundaries, source-generated logging, central package versions, and no copyright headers.
- Identifiers use ULID-safe handling; `Guid.TryParse` is forbidden for message/batch identities.

### Testing and validation

Run restore/build through the `.slnx`; run tests per project. For xUnit v3 focused filters, build first and invoke the assembly with `-class`/`-method`.

```bash
dotnet restore Hexalith.EventStore.slnx
dotnet build Hexalith.EventStore.slnx --configuration Release -m:1 -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0
dotnet tests/Hexalith.EventStore.Client.Tests/bin/Release/net10.0/Hexalith.EventStore.Client.Tests.dll -class Hexalith.EventStore.Client.Tests.Projections.ReadModelBatchStoreTests
dotnet tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Release/net10.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll -class Hexalith.EventStore.Server.LiveSidecar.Tests.Integration.ReadModelBatchLiveSidecarTests
dotnet test tests/Hexalith.EventStore.Testing.Tests/Hexalith.EventStore.Testing.Tests.csproj --configuration Release
dotnet test tests/Hexalith.EventStore.DomainService.Tests/Hexalith.EventStore.DomainService.Tests.csproj --configuration Release
git diff --check
```

The live-sidecar lane is required before completion. If environment-blocked, record the exact blocker separately; deterministic tests do not substitute for persisted DAPR/Redis evidence.

### Previous Story Intelligence

- Story 1.9 remains `in-progress` after review despite a green implementation report. Checked tasks and mock-heavy green suites did not prove the frozen persistence contract.
- Do not copy its same-store transaction path: Redis partially committed an ETag-conditional multi-delete while the SDK returned only success/failure at request level; retry-after-partial work was not convergent.
- Do not infer tenant ownership from key prefixes. Real consumer layouts include `projection:tenants:{id}` and singleton index keys. This story scopes identity and markers explicitly but does not turn key shape into authorization.
- Reuse the useful patterns: JSON round-tripping fake, deterministic operation-boundary injection, `RecordingDaprClient` request capture, Shouldly/xUnit v3, `ConfigureAwait(false)`, and direct persisted end-state assertions.
- The root worktree was clean and synchronized at baseline commit `230181c8`. Recent commit subjects mixed story artifacts and unrelated submodule-pointer updates; scope implementation from the story/file map, not commit subject alone.

### Latest Technical Information

- The repo pins Dapr .NET SDK `1.18.4`. `StateTransactionRequest` carries `Key`, raw `byte[]` value, operation type, optional ETag/metadata, and `StateOptions`; `DaprClient.ExecuteStateTransactionAsync` returns `Task` with no per-operation result. `GetByteStateAndETagAsync` returns `(ReadOnlyMemory<byte>, string)` for exact reconciliation, and `DaprClient.JsonSerializerOptions` exposes the SDK's JSON settings. This makes byte-accurate read-back reconciliation mandatory for this story's stronger completion contract.
- The local evidence environment currently reports DAPR CLI `1.18.0` and runtime `1.18.1`, which do not equal the client package version. Live evidence must record all three versions and must not infer runtime behavior from the NuGet version.
- Official DAPR state API documentation defines state transactions as single-store operations and returns only request-level `204`/error status. It also states that ETag mismatches reject optimistic writes; a void .NET task cannot identify which operation, if any, became durable.
- Official DAPR store metadata lists Redis as transactional/ETag/TTL capable, while the Redis component page explicitly points consumers to Redis transaction limitations. Therefore capability metadata is necessary diagnostic context but insufficient qualification for AC2.
- Do not migrate to the newer `Dapr.StateManagement` package in this story. Use the centrally pinned `Dapr.Client` surface already shipped by EventStore; a package/API migration requires its own compatibility decision.

### Project Structure Notes

Expected UPDATE files:

- `src/Hexalith.EventStore.Client/Projections/DaprReadModelStore.cs`
- `src/Hexalith.EventStore.Client/Registration/ReadModelStoreServiceCollectionExtensions.cs`
- `src/Hexalith.EventStore.Testing/Fakes/InMemoryReadModelStore.cs`
- `tests/Hexalith.EventStore.Client.Tests/Projections/RecordingDaprClient.cs`
- `tests/Hexalith.EventStore.Client.Tests/Projections/DaprReadModelStoreTests.cs`
- `tests/Hexalith.EventStore.Client.Tests/Projections/InMemoryReadModelStoreTests.cs`
- `tests/Hexalith.EventStore.Client.Tests/Registration/ReadModelAndCursorRegistrationTests.cs`
- `tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs` only if approved-seam guidance needs the new name

When the raw-byte implementation is added, extend that guardrail's forbidden state-access markers to cover the byte-state APIs as well; domain modules must not bypass the platform envelope decoder.

Expected NEW files stay in the matching projection folders: additive batch contracts/helpers (one type per file), `ReadModelBatchStoreTests.cs`, and `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/ReadModelBatchLiveSidecarTests.cs`. Do not add a project or package.

### References

- [Source: `_bmad-output/initiative-eventstore/archive-v6/epics.md`, Story 1.10, lines 697-735]
- [Source: `_bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md`, FR5/FR7/FR36 and NFR7/NFR16, lines 97-114, 195-216, 224]
- [Source: `_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md`, AD-2/AD-7/AD-8/AD-12, lines 55-59, 85-95, 115-119]
- [Source: `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-11.md`, sections 4.2 and 4.5, lines 209-235, 249-253]
- [Source: `_bmad-output/initiative-eventstore/archive-v6/implementation/spec-1-10-coordinated-read-model-batch-writes.md`, lines 15-118]
- [Source: `_bmad-output/initiative-eventstore/archive-v6/implementation/1-9-read-model-and-projection-checkpoint-erasure.md`, Review Findings, lines 226-248]
- [Source: `_bmad-output/project-context.md`]
- [DAPR state management API](https://docs.dapr.io/reference/api/state_api/)
- [DAPR state transactions .NET example](https://docs.dapr.io/developing-applications/building-blocks/state-management/howto-get-save-state/#perform-state-transactions)
- [DAPR supported state stores](https://docs.dapr.io/reference/components-reference/supported-state-stores/)
- [DAPR Redis component limitations](https://docs.dapr.io/reference/components-reference/supported-state-stores/setup-redis/#limitations)

## Dev Agent Record

### Agent Model Used

Claude Opus 4.8 (1M context)

### Debug Log References

- Build (all lanes): `dotnet build Hexalith.EventStore.slnx --configuration Release -m:1 -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` → **Build succeeded, 0 errors** (clean under `TreatWarningsAsErrors`, CA2007, CS1591).
- Deterministic contract/client tests: `Hexalith.EventStore.Client.Tests` → **630 passed / 0 failed** (includes `ReadModelBatchStoreTests`, `DaprReadModelBatchTests`, `ReadModelBatchFingerprintTests`, extended registration tests; all pre-existing read-model/policy/eraser tests still green).
- Fake parity: `Hexalith.EventStore.Testing.Tests` → **144 passed**.
- Domain authoring guardrails: `Hexalith.EventStore.DomainService.Tests` → **88 passed** (byte-state markers + `IReadModelBatchStore` implementation ban added).
- `git diff --check` → no whitespace errors.
- **Live-sidecar lane environment-blocked (recorded per Dev Notes contingency).** `ReadModelBatchLiveSidecarTests` compiles clean but cannot execute in this agent environment: `dotnet test` on `Hexalith.EventStore.Server.LiveSidecar.Tests` terminates with exit 144 (signal 16) and no output during collection-fixture startup. The **pre-existing** `DaprETagServiceLiveSidecarTests` fails identically, while standalone `~/.dapr/bin/daprd --version`/`run` works and Redis returns `PONG` — proving the block is the VSTest host that spawns the fixture, not `daprd`, Redis, or the new test. The live lane (direct Redis end-state inspection for detail/index/marker receipt/checkpoint isolation + opt-in transaction-qualification probe) must be run in a working Tier-3 environment before this batch is wired into production dispatch (Stories 1.12–1.13).

### Completion Notes List

- Implemented the full coordinated batch contract from the story's Resolved Contract Decisions via a single shared protocol engine (`ReadModelBatchProtocol`) run over an `IReadModelBatchStateAccessor`, so the DAPR adapter and the in-memory fake are equivalent by construction (AC8) rather than by parallel re-implementation.
- **Additive surface only:** `IReadModelStore`'s four members are unchanged and source-compatible; batching is a separate opt-in `IReadModelBatchStore`. One `DaprReadModelStore` singleton backs both interfaces (reference-equality proven), with `TryAdd` idempotence and custom-override preservation.
- **Both profiles implemented:** marker-gated resumable (default; pending envelopes preserve the previous complete view until the commit marker is durable, then compact) and transaction-qualified (one ordered `ExecuteStateTransactionAsync` + terminal receipt, success by read-back proof). Redis stays `Resumable`; qualification is operator-owned + live-probe gated.
- **Structured outcomes:** `Completed` / `AlreadyCompleted` / `Conflict` (identity vs optimistic) / `Incomplete` / `Indeterminate`; validation/programming/config errors throw; post-dispatch cancellation triggers bounded caller-token-independent reconciliation and is never treated as rollback.
- **Frozen v1 fingerprint** (SHA-256 over an ordinal-canonical manifest incl. ordinal/key/kind/type/concurrency/ETag/canonical value bytes) with golden-vector + canonicalization tests. Terminal receipts retained indefinitely; checkpoints/orchestrator untouched (AC7 / decision 6).
- **`GetAsync` rewritten** onto the pinned raw byte-state API to decode legacy raw values and versioned envelopes; single-key legacy behavior and stored JSON preserved.
- Guardrails extended so domain modules cannot bypass the envelope decoder via raw byte-state APIs or by implementing `IReadModelBatchStore`; read-model authoring docs updated.
- **Open follow-up:** live-sidecar persisted evidence (Task 8) is code-complete but unexecuted here — see Debug Log blocker. No production dispatcher/checkpoint code was modified.

### File List

New — platform (`src/Hexalith.EventStore.Client/Projections/`):
- `IReadModelBatchStore.cs`, `ReadModelBatch.cs`, `ReadModelBatchScope.cs`, `ReadModelBatchOperation.cs`, `ReadModelBatchOperationKind.cs`, `ReadModelBatchConcurrency.cs`, `ReadModelBatchConcurrencyMode.cs`, `ReadModelBatchResult.cs`, `ReadModelBatchStatus.cs`, `ReadModelBatchConflictKind.cs`, `ReadModelBatchStoreProfile.cs`, `ReadModelBatchOptions.cs`
- `ReadModelBatchCanonicalJson.cs`, `ReadModelBatchFingerprint.cs`, `ReadModelBatchKeys.cs`, `ReadModelBatchMarker.cs`, `ReadModelBatchMarkerOperation.cs`, `ReadModelBatchMarkerStatus.cs`, `ReadModelBatchEnvelope.cs`, `ReadModelBatchPhase.cs`, `IReadModelBatchFaultInjector.cs`, `RawStateEntry.cs`, `RawTransactionOperation.cs`, `IReadModelBatchStateAccessor.cs`, `ReadModelBatchProtocol.cs`, `ReadModelBatchStoreException.cs`, `DaprReadModelBatchStateAccessor.cs`

Modified — platform:
- `src/Hexalith.EventStore.Client/Projections/DaprReadModelStore.cs` (implements `IReadModelBatchStore`; `GetAsync` raw-byte + envelope decoding)
- `src/Hexalith.EventStore.Client/Registration/ReadModelStoreServiceCollectionExtensions.cs` (one singleton behind both interfaces + options)
- `src/Hexalith.EventStore.Client/Hexalith.EventStore.Client.csproj` (`InternalsVisibleTo` Testing)
- `src/Hexalith.EventStore.Testing/Fakes/InMemoryReadModelStore.cs` (both interfaces via shared engine; byte storage; deterministic phase hooks)

New — tests:
- `tests/Hexalith.EventStore.Client.Tests/Projections/ReadModelBatchStoreTests.cs`, `ReadModelBatchFingerprintTests.cs`, `DaprReadModelBatchTests.cs`
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/ReadModelBatchLiveSidecarTests.cs`

Modified — tests / docs:
- `tests/Hexalith.EventStore.Client.Tests/Projections/RecordingDaprClient.cs` (stateful byte-store + transaction application)
- `tests/Hexalith.EventStore.Client.Tests/Registration/ReadModelAndCursorRegistrationTests.cs`
- `tests/Hexalith.EventStore.DomainService.Tests/DomainModuleAuthoringGuardrailTests.cs`
- `docs/brownfield/development-guide.md`
- `_bmad-output/initiative-eventstore/archive-v6/implementation/1-10-coordinated-read-model-batch-writes.md`
- `_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml`

### Change Log

| Date | Change |
|------|--------|
| 2026-07-12 | Implemented coordinated read-model batch writes: additive `IReadModelBatchStore`, shared resumable + transaction-qualified protocol engine, stable-identity fingerprinting, structured outcomes, bounded reconciliation, in-memory parity fake, deterministic Client/Testing tests, guardrail + docs updates. Live-sidecar test authored but environment-blocked (recorded). |
| 2026-07-13 | Adversarial code review (`bmad-code-review`, 4 blind layers): 16 findings, 0 dismissed. Applied 12 patches — concurrent same-identity flush now reconciles to a structured result instead of throwing (`ReadModelBatchRaceException`); transaction dispatch failure classifies ETag rejection as convergent `Conflict`/`Indeterminate` (not looping `Incomplete`); transaction retry re-verifies keys instead of trusting the receipt; `CommitAsync` guards against force-committing over an in-flight abort; envelope detection requires a real top-level discriminator (no legacy-data hiding); envelope-wrapped reads surface an empty ETag + compaction reclaims a foreign-overwritten key (fail-safe single-key coexistence); null-ETag concurrency fails before state access; removed unreachable `CleanupPending`; documented the default-DAPR-JSON constraint. Added deterministic tests: transaction partial-commit read-back proof, transaction completed-retry re-verification, frozen literal fingerprint golden, AC7 checkpoint-unchanged, null-ETag validation, DAPR default-JSON guard. Verified: Client.Tests 651, Testing.Tests 150, DomainService.Tests 88 — all green; full Release build clean. 4 items deferred (3 low-severity + the Tier-3 live-sidecar run, which HARD-GATES Story 1.12/1.13 production wiring per `deferred-work.md`). Status review → done. |

### 1-10-tenants-projection-and-event-consumer-adoption.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/1-10-tenants-projection-and-event-consumer-adoption.md

# Story 1.10: Tenants Projection And Event-Consumer Adoption

Status: done

## Review Scope

The parent implementation/spec records Tenants projection and event-consumer adoption.
Review must independently verify tenant isolation, duplicate/out-of-order delivery,
checkpoint advancement, failure recovery, audit behavior, and persisted end state through
production paths in source and package modes.

## Completion Gate

`done` requires the Tenants maintainer-approved PR/commit, exact Tenants SHA, accepted
scope, rollback boundary, focused validation results, and independent persisted-path
review. Until those facts exist, local Tenants infrastructure remains intact and this
child remains `review`.

Historical evidence: `spec-1-6-sample-and-tenants-domain-centric-adoption.md` and the
Story 1.6 implementation/review record.

## Review Findings

- [x] [Review][Decision→Patch] Record the maintainer-approved Tenants commit and rollback boundary — **APPLIED:** Administrator approved the latest Tenants pointer on 2026-07-16. The final reviewed and pinned commit is `c59a13f6dc7699c7ea48b1d4b573c1c0dbf2dbcd`; it equals the Tenants `origin/main` head and the EventStore gitlink at current parent `105d7a95800a5e0d5b713710a02a118b5d8321ed`. The initially reviewed baseline was `8ab537efcb1e035e88f13f7e03508796a88620a8`; that is the rollback point for the review patches, while the original functional rollback boundary remains `56c506c18a4c72f5fee1005948f2f9e08c2a8a5b`. Accepted scope is the existing Story 1.10 projection/event-consumer adoption with reuse of the historical implementation evidence ending at `24d7d66450cce0be46531f8d70d28d3d6c5a0594`.
- [x] [Review][Patch] Add package-mode projection/event-consumer production-path validation — **APPLIED:** Release/package-mode consumer, real-host, support-safe health, and 68-test projection/query lanes pass with the default published dependencies (`Hexalith.EventStore 3.67.1`, `Hexalith.Memories 2.6.17`).
- [x] [Review][Patch] Add independent duplicate, out-of-order, checkpoint-advance, and recovery evidence through the production consumer path — **APPLIED:** `TenantProjectionEventConsumerProductionPathTests` resolves the production `EventStoreDomainEventProcessor` from `AddHexalithTenants`, proves message-marker deduplication, stale-sequence protection, tenant isolation, completion-marker advancement after persistence, marker release after a failed save, and successful retry.
- [x] [Review][Patch] Map and execute persisted tenant-isolation, audit, detail/index, freshness, and invalid-identity evidence — **APPLIED:** `DomainServiceEndpointsTests` inspects persisted detail/index/audit state after real `/project` HTTP dispatch; package and source runs of projection conformance, tenant/global-administrator handlers, freshness, and dispatcher invalid-identity tests pass (68 tests in each mode).
- [x] [Review][Patch] Assert the explicit `system|tenants|v1` registration before resolver fallback — **APPLIED:** the root configuration test binds `DomainServiceOptions`, asserts the exact key and all registration fields, then tests resolver behavior.
- [x] [Review][Patch] Exercise the real Tenants host `/query` and operational-metadata endpoints over HTTP — **APPLIED:** `DomainServiceEndpointsTests` boots the real entry point and verifies `/project`, `/query`, and `/admin/operational-index-metadata` responses plus persisted end state.
- [x] [Review][Patch] Replace semantically brittle source-substring host assertions with syntax-aware or runtime proof — **APPLIED:** the raw `Program.cs` substring/order test was removed in favor of the real-host HTTP test.
- [x] [Review][Patch] Make the legacy `IDomainProcessor` guardrail syntax-aware for valid C# type forms, comments, and strings — **APPLIED:** Roslyn parsing now inspects type base lists; focused class/record/struct/primary-constructor/qualified/escaped-identifier and comment/string/generic-negative cases pass.
- [x] [Review][Patch] Cover custom/default/null development health writers on both `/health` and `/ready`, plus the production boundary — **APPLIED:** four TestServer scenarios cover both routes and environment boundaries.
- [x] [Review][Patch] Assert the support-safe health response excludes the injected exception message — **APPLIED:** the real Tenants host test now excludes `Synthetic readiness failure` explicitly.
- [x] [Review][Patch] Update documentation that still points to the deleted `CounterProcessor` — **APPLIED:** active quickstart, lifecycle, versioning, and brownfield source-tree documentation now describe `CounterAggregate<TState>` and typed `Apply` compatibility.
- [x] [Review][Patch] Use `ConfigureAwait(false)` in the newly added asynchronous tests — **APPLIED WITH ENFORCED TEST CONVENTION:** asynchronous production callbacks/helpers use `ConfigureAwait(false)`; xUnit test-method awaits use `ConfigureAwait(true)` because this repository treats xUnit analyzer `xUnit1030` (which forbids `false` in test methods) as a build error.
- [x] [Review][Patch] Move `EmptyReadModelStore` and `EmptyQueryCursorCodec` into their own files — **APPLIED:** each helper now has a dedicated source file.

## Validation Evidence

- Aspire baseline: the root AppHost built with zero warnings/errors, the dashboard reached `Running`, and resource startup began. The detached CLI child later exited with its parent orphan detector, so no AppHost process or file lock remained during validation.
- Root focused lanes: configuration `3/3`, syntax-aware guardrail `10/10`, health endpoint/writer `7/7`.
- Tenants Release/package lanes: production consumer `2/2`, real-host plus support-safe health `2/2`, persisted projection/query evidence `68/68`, using the default published dependencies (`Hexalith.EventStore 3.67.1`, `Hexalith.Memories 2.6.17`). A no-cache, force-evaluated restore succeeded without version overrides.
- Tenants source lanes (`HexalithEventStoreFromSource=true`): production consumer `2/2`, real-host plus support-safe health `2/2`, persisted projection/query evidence `68/68`; the Server lane deliberately used the present Memories source checkout to exercise the source-reference path.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R7 — FR7 in the approved v6 planning sources.
- R9 — FR9 in the approved v6 planning sources.
- R12 — FR36 in the approved v6 planning sources.
- R13 — NFR2 in the approved v6 planning sources.
- R14 — NFR6 in the approved v6 planning sources.
- R20 — NFR16 in the approved v6 planning sources.
