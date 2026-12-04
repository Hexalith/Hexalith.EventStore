---
created: 2026-07-15
story_id: '1.19'
story_key: 1-19-correct-paged-rebuild-and-replay-equivalence
status: done
supersedes: 1-14-correct-paged-rebuild-and-replay-equivalence.md
crosswalk: ../planning-artifacts/story-id-migration-2026-07-15.md
ticket: 19
type: feature
v6_key: 1-19-correct-paged-rebuild-and-replay-equivalence
---

# Story 1.19: Correct Paged Rebuild And Replay Equivalence

Status: done

## Reissue Decision

This is the active review identity for historical Story 1.14. Its implementation, task
history, test evidence, and review findings remain in
`1-14-correct-paged-rebuild-and-replay-equivalence.md`; renumbering does not reset or
duplicate development work.

## Acceptance Boundary

- Rebuild handlers use explicit full-replay or incremental semantics; a page is never
  presented as a complete stream.
- Operation-scoped staging preserves the last complete live model until durable promotion.
- Bounded pages neither skip, duplicate, nor reorder events and match canonical replay at
  the same position.
- Cancel, failure, and resume keep live state intact and report only durable progress.
- Every normalized projection target produced by Story 1.17 completes before promotion;
  idempotency/checkpoint behavior follows Stories 1.15-1.18.
- Review evidence must include multi-page, multi-projection, failure/resume, and persisted
  read-back equivalence—not aggregate-only or mock-only proof.

Next action: complete the existing review under this identity and record its disposition;
do not rerun implementation solely because of the migration.

## Review Findings

- [x] [Review][Patch] Make legacy delivery lifecycle leases recoverable after a crash by using durable identity and bounded reclamation [src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs:288]
- [x] [Review][Patch] Retain named-delivery recovery work until every lifecycle lease is durably released [src/Hexalith.EventStore.Server/Projections/NamedProjectionDispatchCoordinator.cs:532]
- [x] [Review][Patch] Centralize terminal rebuild cleanup so cancel, fail, and success paths cannot strand `Rebuilding` lifecycles [src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs:463]
- [x] [Review][Patch] Persist each operation's frozen aggregate target before reading, staging, or promoting its prefix [src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs:841]
- [x] [Review][Patch] Acquire every required named-projection lifecycle fence before freezing and reading the replay prefix [src/Hexalith.EventStore.Server/Projections/NamedProjectionDispatchCoordinator.cs:74]
- [x] [Review][Patch] Revalidate durable operator ownership after named rebuild dispatch and atomically fence promotion against cancel or preemption [src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs:1065]
- [x] [Review][Patch] Reconcile or discard staged legacy candidates on every terminal, cancellation, crash-recovery, and new-operation path [src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs:1054]
- [x] [Review][Patch] Put named read models, legacy actor state, freshness/ETag state, and checkpoints behind one marker-gated visibility boundary [src/Hexalith.EventStore.DomainService/DomainProjectionDispatcher.cs:208]
- [x] [Review][Patch] Read back and verify every promoted output and persisted freshness version before advancing rebuild checkpoints [src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs:1130]
- [x] [Review][Patch] Enforce the byte safety ceiling incrementally before a complete page is materialized and decrypted [src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs:1234]
- [x] [Review][Patch] Exercise the real DAPR rebuild-write gateway in the live-sidecar production-path equivalence test [tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/NamedProjectionDispatchLiveSidecarTests.cs:578]
- [x] [Review][Patch] Verify terminal named-rebuild failure discards the candidate, preserves the route reason, fails the checkpoint, and releases all lifecycles [tests/Hexalith.EventStore.Server.Tests/Projections/ProjectionUpdateOrchestratorTests.cs:667]
- [x] [Review][Patch] Verify lifecycle coherence when a query actor returns a projection type different from the routed alias [tests/Hexalith.EventStore.Server.Tests/Queries/QueryRouterTests.cs:662]
- [x] [Review][Defer] Define the pre-existing query-visibility policy for `Erasing` and unknown lifecycle phases [src/Hexalith.EventStore.Server/Queries/QueryRouter.cs:248] — deferred, pre-existing; already tracked in `deferred-work.md`

## Review Completion

Disposition: approved after patching all 13 in-scope findings. The pre-existing query-visibility
policy remains explicitly deferred in `deferred-work.md`.

Validation on 2026-07-16:

- Client tests: 673 passed.
- Domain service tests: 143 passed.
- Server tests: 2,620 passed, 25 skipped, 0 failed.
- Post-patch lifecycle tests: 22 passed; named coordinator tests: 16 passed.
- Real DAPR/Redis paged-rebuild equivalence test: 1 passed.
- Release solution build: succeeded with 0 warnings and 0 errors.


## Migrated epic acceptance criteria

**Given** a projection handler participates in rebuild
**When** its contract is inspected
**Then** it declares full-replay or incremental semantics, a full-replay handler receives the complete required prefix, and an incremental handler receives prior staged state plus a contiguous page
**And** no page is ever represented as the complete stream.

**Given** a paged rebuild begins
**When** its target and required projection routes are admitted
**Then** the operation durably freezes the initial stream head, acquires every required lifecycle fence, and holds actor, detail, index, freshness, and checkpoint candidates outside the live view
**And** the last complete live model remains visible until promotion succeeds.

**Given** the frozen stream contains multiple pages
**When** the orchestrator reads through the configured boundary
**Then** pages start at sequence one, remain ordered, contiguous, duplicate-free, and bounded by the frozen head or `toPosition`
**And** incremental count and serialized-byte ceilings fail with `rebuild_prefix_safety_limit_exceeded` before an oversized complete prefix is materialized.

**Given** all legacy and named projection candidates are prepared
**When** durable promotion executes
**Then** one marker-gated visibility boundary publishes coordinated named read models, legacy actor state, freshness/version state, and rebuild checkpoints only after every required route completes
**And** each promoted output and persisted freshness version is read back before checkpoint advancement or success is reported.

**Given** cancellation, preemption, crash, handler failure, malformed result, storage failure, or later-page read failure occurs
**When** terminalization or resume runs
**Then** live state remains intact, staged candidates are reconciled or discarded, lifecycle leases are released or recoverably retained, and progress resumes from a durable safe boundary
**And** page-read progress is never reported as projection completion.

**Given** lifecycle-aware queries execute during rebuild
**When** authoritative persisted lifecycle is observed
**Then** projection-backed results report `Rebuilding` until durable promotion and transition only through a version-coherent completion state
**And** unavailable lifecycle evidence fails closed without leaking stale current/fresh metadata.

**Given** replay-equivalence evidence is produced
**When** streams larger than two pages plus empty, exact-boundary, bounded-position, cancellation, failure, and resume cases pass through the production orchestrator, rebuild endpoint, batch store, and persisted backend
**Then** actor, detail, index, freshness versions, lifecycle, and rebuild checkpoints are semantically equal to canonical replay through the same position
**And** mock calls, status codes, or aggregate-only replay do not satisfy the proof.

**Given** later Stories 6.3 and 6.4 optimize projection cost
**When** they replace complete-prefix reconstruction or paging mechanics
**Then** they preserve this duplicate, gap, staging, promotion, lifecycle, and replay-equivalence baseline
**And** correctness limits and failure modes remain explicit.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R7 — FR7 in the approved v6 planning sources.
- R11 — FR33 in the approved v6 planning sources.
- R12 — FR36 in the approved v6 planning sources.
- R15 — NFR7 in the approved v6 planning sources.
- R16 — NFR8 in the approved v6 planning sources.
- R20 — NFR16 in the approved v6 planning sources.
