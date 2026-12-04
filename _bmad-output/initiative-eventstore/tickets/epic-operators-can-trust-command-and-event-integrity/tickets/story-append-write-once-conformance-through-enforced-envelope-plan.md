---
title: 4.16 Append write-once conformance through atomic conflict protection
type: feature
created: '2026-12-01'
status: in-progress
route: dispatch
story_key: 4-16-append-write-once-conformance-through-enforced-envelope
review_loop_iteration: 0
baseline_commit: 9bea88401c01caa5a0e8a6c84b656eba7a187356
planning_baseline: 9bea88401c01caa5a0e8a6c84b656eba7a187356
context:
- '{project-root}/_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md'
- '{project-root}/_bmad-output/initiative-eventstore/sprint-change-proposal-2026-11-29-readiness-decisions.md'
- '{project-root}/docs/architecture/dapr-infrastructure-exceptions.yaml'
ticket: 16
v6_key: 4-16-append-write-once-conformance-through-enforced-envelope
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem.** Story 4.5 observed a durable event overwrite. NFR7 class (c) requires committed event identities and their coupled state to survive conflicting writes and placement failover.

**Outcome.** On the MVP PostgreSQL write profile, an overlapping actor-state batch either commits once or fails atomically. Persisted events are write-once, stale batches cannot advance state, and governed erasure remains resumable.

**Owner-approved Path C1.** `AggregateActor` remains the sole append coordinator and advances `AggregateMetadata.StateRevision` through standard `IActorStateManager`. Platform owns the PostgreSQL trigger that enforces immutability, revision CAS and the `sourceErasurePending` delete gate. Stories 5.6/5.7 supply the per-app component and DB role isolation under the AD-34 exception `postgresql-append-write-once-trigger`. The finalized spine adopts this contract and retires the upstream Dapr 1.20 RC dependency and proposed in-`daprd` HMAC erasure verifier. [Owner decision](../../../sprint-change-proposal-2026-11-29-readiness-decisions.md) · [Finalized spine](../../../architecture-eventstore/architecture-eventstore.md) · [AD-34 exception register](../../../../../docs/architecture/dapr-infrastructure-exceptions.yaml)

## Boundaries & Constraints

- **Always.** Preserve AD-5 admission and actor-side lifecycle authorization. Stage protected writes in one Dapr actor-state transaction. EventStore owns the application assertions. Platform owns the concrete profile, trigger, host/process controls and fault execution. Use fresh owning-actor readback and independently remove each tested barrier on the disposable profile beside a passing lawful control.
- **Threat boundary.** Include a raw Dapr API caller using the hosting application's sidecar identity or API token. Keep lifecycle issuance keys and provisioning credentials with their existing holders.
- **Scope.** The registered exception applies to the MVP PostgreSQL write profile. Standard upstream Dapr and the existing actor boundary are mandatory. Application SQL, provider drivers and credentials, Dapr forks, a separate write or policy service, cross-component transactions and new activation fencing are out of scope. Future write stores require equivalent store-level guarantees and separate admission.
- **Final proof.** Consume the 3.17 inventory, the 3.21 runtime/broker qualification, 3.18 compatibility, 5.6/5.7 isolation and migration, 7.6 secret custody and 7.22 restore evidence. Require Platform rehearsal and the exact canonical AD-26 profile owned by 3.19, plus standard PR, green CI and maintainer approval. Candidate work supplies feasibility evidence only.

## I/O & Edge-Case Matrix

| Scenario | Input / state | Expected behavior |
| --- | --- | --- |
| Candidate | Disposable PostgreSQL profile, exact loaded identities and lawful controls | Produce bounded feasibility evidence through the owning actor. |
| Conflicting writer | Same-identity request with an omitted, stale or current ETag | Reject event replacement at the storage boundary. Prove exclusion for other writers and aliases outside that boundary. |
| Placement failover | Old and successor activations read the same durable revision | Exactly one overlapping batch wins. The stale batch leaves no partial writes. |
| Removed barrier | One protection is disabled in isolation | Its paired prevention oracle detects loss of that protection while lawful traffic succeeds. |
| Authorized erasure | Valid lifecycle request advances protected progress and deletes bounded batches | The trigger permits deletion only during governed pending erasure. Stale revision, forged progress, TTL and post-erasure recreation fail the proof. |
| Unknown outcome | Acknowledgement is interrupted or readback is unavailable | Reconcile the exact original batch through fresh Dapr readback and fail closed on ambiguity. |
| Final proof | Qualified profile, delivered isolation and exact production-path evidence | All applicable criteria pass on one bound deployment. An absent prerequisite leaves G-APPEND blocked. |

## Approved Execution Decisions (2026-12-01)

1. **Split & Scope (1A):** This run delivers EventStore's Path C1 runtime implementation, deterministic unit/fault tests (`Hexalith.EventStore.Server.Tests`), and a disposable Docker PostgreSQL + Dapr `state.postgresql` v1 candidate-feasibility suite (`Hexalith.EventStore.Server.LiveSidecar.Tests`, installing a test-only reference AD-5 trigger inside the test fixture; zero SQL in `src/`) proving AC1–AC4, AC6–AC7, and AC10 barrier-removal falsification via fresh owning-actor readback. Platform trigger/role delivery (`5.6`/`5.7`/AC8), two-host placement failover (AC5), upgrade/restore rehearsal (`3.18`/`7.22`/AC9), and canonical AD-26 `G-APPEND` closure (`3.17`/`3.19`/`3.21`/`7.6`/AC11) are deferred to `deferred-work.md`; `G-APPEND` remains `FAIL/BLOCKED` and Story 4.16 remains candidate-feasibility only until those close.
2. **Trigger Conflict Contract (2B):** Classify `SaveStateAsync` exceptions as retryable `ConcurrencyConflictException` only for `InvalidOperationException` (existing in-memory fakes) or PostgreSQL `SQLSTATE 40001` (`serialization_failure`) anywhere in the exception chain. Permanent contract violations (non-null `expiredate`/TTL, post-erasure inserts, unauthorized deletes, regressing `CurrentSequence`) and transport/auth failures use non-`40001` errors and fail closed without conflict retry. Document `ERRCODE = '40001'` for retryable conflicts in the AD-5 trigger contract.
3. **Revision Scope (3A):** Advance `AggregateMetadata.StateRevision` by `+1` in the same `SaveStateAsync` batch on every protected save: event appends, metadata-only saves (`BootstrapSourceProofAsync`, `CaptureCompleteCommandSourceAsync`), manual snapshots (`CreateManualSnapshotAsync`, which also rejects when `SourceErasurePending` is true), the `SourceErasurePending = true` mark (including on resume), and each bounded 64-event erasure delete batch while `:metadata` exists. Final erasure completion removes `:metadata` and persists `effect_erasure_progress` (`Completed = true`) as the post-erasure fence.

</frozen-after-approval>

## Code Map

**Runtime (`src/Hexalith.EventStore.Server/`) — Modify:**
- `Events/AggregateMetadata.cs` (`L12-46`) — Add init-only `public long StateRevision { get; init; }` (defaults to `0` for legacy JSON; serializes as `"stateRevision"`). Preserve 3-param `[JsonConstructor]`, 4-param constructor, 3-param `Deconstruct`.
- `Events/IEventPersister.cs` & `Events/EventPersister.cs` (`L36-136, L270-285`) — Accept expected loaded `AggregateMetadata?` (overload preserving existing callers), validate `StateRevision >= 0` and match against loaded metadata, stage `StateRevision = checked(loadedRevision + 1)`.
- `Events/EventStreamReader.cs` (`L209-227`) & `Events/DaprLogicalEventReader.cs` (`L423-437`) — Include `StateRevision` and `SourceErasurePending` in `RequireUnchangedMetadataAsync` / `RequireStableMetadataAsync`.
- `Actors/AggregateActor.SourceProofBootstrap.cs` (`L28, L94-128`) & `Actors/AggregateActor.CommandSource.cs` (`L13-76`) — Validate `StateRevision >= 0`; advance `StateRevision` by `+1` on metadata-only saves (`0 -> 1` on empty stream); clear cache on failure in `CommandSource`; return updated `AggregateMetadata` to `AggregateActor`.
- `Actors/AggregateActor.cs`:
  - `L1308-1441` — Validate `streamHead.StateRevision >= 0`, sync `streamHead` after `CaptureCompleteCommandSourceAsync`, pass `streamHead` into `EventPersister`.
  - `L1780-1895` — Extract helper classifying `InvalidOperationException` or `SQLSTATE 40001` as `ConcurrencyConflictException`; keep `RetryAfterPersistenceConflict` without renumbering stale batches.
  - `L6109-6217` (`InspectEventBatchSaveFailureAsync`) — Verify `AggregateMetadata` (`CurrentSequence`, `StateRevision`) on committed branch; treat `pipeline == processingPipeline && !index.Contains(messageId) && (!attemptToken.HasValue || attemptToken != expectedAttemptToken)` as uncommitted so a concurrent winner's witness token does not cause false ambiguity.
  - `L2445-2553` (`EraseTrustedEffectEvidenceAsync`) — Validate `StateRevision >= 0`, advance `StateRevision + 1` on Save 2 (`SourceErasurePending = true`, incl. resume) and every Save 3 bounded delete batch; set `_stateCacheUnsafe = true` / clear cache on save failure; keep Save 4 `:metadata` removal + `effect_erasure_progress.Completed = true`.
  - `L2595-2865` (`CreateManualSnapshotAsync`) — Reject when `durableMetadata.Value.SourceErasurePending` is true; validate `StateRevision >= 0`; stage `metadata with { StateRevision = checked(metadata.StateRevision + 1) }` in the same `SaveStateAsync` batch.

**Tests — Reuse & Extend:**
- `tests/Hexalith.EventStore.Server.Tests/Events/AggregateMetadataTests.cs` & `Events/EventPersisterTests.cs`
- `tests/Hexalith.EventStore.Server.Tests/Actors/FaultInjectingActorStateManager.cs`, `AggregateActorDomainResultTests.cs`, `CommandRecoveryIntegrityTests.cs`, `AggregateActorCommandSourceTests.cs`, `AggregateActorManualSnapshotTests.cs`, `TrustedEffectJointOffboardingTests.cs`
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/Oq8PostgresqlFixture.cs`, `Fixtures/AppendDurabilityRaceControl.cs`, `Actors/AppendDurabilityRaceLiveSidecarTests.cs`, `Actors/AggregateActorIntegrationTests.cs`, `tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/OwnedPostgresContainer.cs`

**Do NOT Change:**
- Zero application SQL, DB drivers, or DB credentials in `src/`.
- Do not change `AggregateMetadata` 3-param `[JsonConstructor]`, 4-param constructor, 3-param `Deconstruct`, `SourceProofCodec` hashes, `AggregateIdentity` key formats, `Admin.Server`, or global-position/admission/pub-sub boundaries.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.EventStore.Server/Events/AggregateMetadata.cs` -- Add `public long StateRevision { get; init; }` -- Carries monotonic revision in camelCase JSON (`stateRevision`) while deserializing legacy JSON as `0`.
- [x] `src/Hexalith.EventStore.Server/Events/IEventPersister.cs` & `EventPersister.cs` -- Bind persistence to originally loaded `AggregateMetadata?`, reject negative/drifted revision, and write `StateRevision = checked(loadedRevision + 1)` -- Prevents stale actors from attaching a fresh revision to stale state.
- [x] `src/Hexalith.EventStore.Server/Events/EventStreamReader.cs` & `DaprLogicalEventReader.cs` -- Compare `StateRevision` and `SourceErasurePending` in metadata stability checks -- Detects concurrent metadata changes during rehydration and logical reads.
- [x] `src/Hexalith.EventStore.Server/Actors/AggregateActor.SourceProofBootstrap.cs` & `AggregateActor.CommandSource.cs` -- Advance `StateRevision + 1` on metadata-only saves, clear cache on failure, and return committed metadata -- Satisfies metadata-only CAS and intra-turn revision sync.
- [x] `src/Hexalith.EventStore.Server/Actors/AggregateActor.cs` -- Pass `streamHead` to `EventPersister`; classify `SQLSTATE 40001` (plus `InvalidOperationException`) as `ConcurrencyConflictException`; extend `InspectEventBatchSaveFailureAsync` with `AggregateMetadata` check and concurrent-winner witness handling; advance `StateRevision + 1` in `CreateManualSnapshotAsync` (with `SourceErasurePending` guard) and across `EraseTrustedEffectEvidenceAsync` saves (with fail-closed cache clearing) -- Enforces Path C1 commit, conflict retry, unknown-outcome, and erasure contracts through `IActorStateManager`.
- [x] `tests/Hexalith.EventStore.Server.Tests/` -- Add unit and `FaultInjectingActorStateManager` tests covering `StateRevision` JSON round-trip/legacy `0 -> 1`, monotonic `+1`, stale/negative rejection, `SQLSTATE 40001` retry vs. non-`40001` immediate failure, lost-ack vs. concurrent-winner witness vs. ambiguity, metadata-only saves, manual snapshot revision + erasure guard, and resumable erasure revision progression -- Deterministically verifies all EventStore application invariants.
- [x] `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/` -- Add a disposable Docker PostgreSQL + Dapr `state.postgresql` v1 candidate-feasibility suite (test-only reference AD-5 PL/pgSQL trigger inside the fixture, raising `ERRCODE = '40001'` on retryable conflicts and non-`40001` on TTL/post-erasure/unauthorized-delete/regressing-sequence) proving AC1–AC4, AC6–AC7, and AC10 barrier-removal falsification via fresh owning-actor readback -- Validates real `daprd` + PostgreSQL wire behavior, atomic `Multi` rollback, and trigger contract end-to-end.

**Acceptance Criteria (Narrowed Candidate-Feasibility Scope):**
- **AC1 Lawful operations:** Given an intact disposable Path C1 PostgreSQL profile, when lawful appends, zero-event/metadata-only saves, manual/auto snapshots, publication/recovery, and actor restart run, then existing behavior is preserved and every protected save advances `StateRevision` by `+1` confirmed by fresh owning-actor readback.
- **AC2 Existing event:** Given committed event `N`, when a same-identity raw Dapr request attempts replacement with omitted, stale, or current ETag, then the trigger rejects it and fresh owning-actor readback retains original identity and bytes.
- **AC3 Raw-first race:** Given an actor suspended after its read (including empty stream), when a raw or competing writer races in both commit orders (including omitted revision advance), then unguarded contenders fail, at most one guarded batch wins, and the stale batch leaves no overwrite.
- **AC4 Atomic rollback:** Given a multi-operation batch with a late event collision, or a metadata-only save with missing/invalid/stale `StateRevision` or regressing `CurrentSequence`, when `SaveStateAsync` runs, then the full Dapr `Multi` batch rolls back leaving no partial event, metadata, snapshot, checkpoint, publication entry, receipt, or witness.
- **AC6 Unknown outcome:** Given a lost commit acknowledgement or unavailable readback, when `InspectEventBatchSaveFailureAsync` reconciles via fresh readback, then an exact committed batch recovers once (with expected `CurrentSequence` + `StateRevision`) and ambiguity fails closed with no blind reappend or duplicate publication.
- **AC7 Erasure:** Given valid resumable erasure vs. raw delete, forged/cleared `sourceErasurePending`, TTL (`expiredate`), delete/reinsert, post-erasure recreation, or a suspended pre-erasure writer, when executed, then only authorized bounded deletes succeed, `StateRevision` advances across erasure saves, `effect_erasure_progress.Completed` blocks recreation, and stale writers fail.
- **AC10 Falsification:** Given the disposable profile with each trigger barrier (write-once, `StateRevision` CAS, TTL, erasure gate) disabled independently one at a time, then its paired prevention oracle fails for the intended cause while lawful controls pass.
- **Gate status:** Passing this slice proves EventStore Path C1 implementation and disposable candidate feasibility only; `G-APPEND` remains `FAIL/BLOCKED` until deferred Platform/5.6/5.7/AC5/AC8/AC9/AC11 items close.

### Review Findings

#### Group 1 — Runtime `src/` + Docs/Specs (2026-12-02)

- [x] [Review][Patch] Refresh `TrustedEffectErasureProgress.LastSequence` (and `LastGlobalPosition`) on resumed erasure when `!sourceMetadata.SourceErasurePending` so events committed between Save 1 and a conflicted Save 2 are not permanently orphaned (`high`, `blind-hunter`) [`src/Hexalith.EventStore.Server/Actors/AggregateActor.cs:2481-2532`]
- [x] [Review][Patch] Route exhausted `CaptureCompleteCommandSourceAsync` `ConcurrencyConflictException` to `CompleteConcurrencyConflictAsync` instead of `HandleInfrastructureFailureAsync`, and wrap retry `ClearCacheAsync` with `Log.PersistenceConflictRetry` and `TryDiscardFailedBatchAsync`/`CreateRemediationExceptionAsync` matching Step 5 (`high`, `blind-hunter+edge-case-hunter+verification-gap+acceptance-auditor`) [`src/Hexalith.EventStore.Server/Actors/AggregateActor.cs:1435-1449`]
- [x] [Review][Patch] In `CaptureCompleteCommandSourceAsync`, fail closed instead of throwing `ConcurrencyConflictException` when `ClearCacheAsync` fails (`!cleared`), preserve original stack trace via `ExceptionDispatchInfo` on readback catch, check cancellation before calling `SaveStateAsync()`, and guard `StateRevision == long.MaxValue` (`high`, `blind-hunter+edge-case-hunter`) [`src/Hexalith.EventStore.Server/Actors/AggregateActor.CommandSource.cs:51-117`]
- [x] [Review][Patch] Reset `_stateCacheUnsafe = false` immediately after `StateManager.ClearCacheAsync()` succeeds in `BootstrapSourceProofAsync`'s catch handler (before rethrowing on conflict) and guard `StateRevision == long.MaxValue` (`high`, `blind-hunter+edge-case-hunter+acceptance-auditor`) [`src/Hexalith.EventStore.Server/Actors/AggregateActor.SourceProofBootstrap.cs:29,116-125`]
- [x] [Review][Patch] Migrate the three remaining `SaveStateAsync` failure classifiers in `AggregateActor` from raw `ex is InvalidOperationException` to `IsRetryablePersistenceConflict(ex)` (`medium`, `blind-hunter`) [`src/Hexalith.EventStore.Server/Actors/AggregateActor.cs:2093,5094,7030`]
- [x] [Review][Patch] Traverse the full exception graph in `IsRetryablePersistenceConflict` without short-circuiting on `"SQLSTATE 40001"` so `ObjectDisposedException` and non-retryable `SQLSTATE` take precedence, and enforce a boundary check after `40001` (`medium`, `blind-hunter+edge-case-hunter`) [`src/Hexalith.EventStore.Server/Actors/AggregateActor.cs:6213-6248`]
- [x] [Review][Patch] Restrict `IsRetryablePersistenceConflict`'s legacy fallback from `exception is InvalidOperationException` to `exception.GetType() == typeof(InvalidOperationException) && exception.InnerException is null` so wrapped transport/auth/serialization errors fail closed (`medium`, `edge-case-hunter`) [`src/Hexalith.EventStore.Server/Actors/AggregateActor.cs:6248`]
- [x] [Review][Patch] Reject `before.HasValue && before.Value.StateRevision < 0` in `DaprLogicalEventReader.ReadCoreAsync` matching `ReadPageCoreAsync` (`medium`, `blind-hunter+edge-case-hunter`) [`src/Hexalith.EventStore.Server/Events/DaprLogicalEventReader.cs:56-69`]
- [x] [Review][Patch] Reject `streamHead.Value.SourceErasurePending` at Step 3 inside `RetryAfterPersistenceConflict:` so a retrying command cannot invoke the domain service or accept a `NoOp` during active erasure (`medium`, `blind-hunter`) [`src/Hexalith.EventStore.Server/Actors/AggregateActor.cs:1344-1353`]
- [x] [Review][Patch] Document the four load-bearing Path C1 PL/pgSQL trigger invariants (`40001` CAS checked before `P0001` `currentSequence` regression; `BEFORE INSERT` skipping existing rows on `INSERT ... ON CONFLICT DO UPDATE`; mid-erasure `:events:*` insert & post-erasure `UPDATE` fences; immutable `currentSequence` during erasure & immutable completed `effect_erasure_progress`) in AD-5 and AD-34 (`medium`, `blind-hunter`) [`_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md:175`, `docs/architecture/dapr-infrastructure-exceptions.yaml:182-193`]
- [x] [Review][Patch] Clean up `_bmad-output/implementation-artifacts/deferred-work.md`: remove the two already-delivered Story 4.16 items (`L7136-7142`) and four verbatim `source_spec: none` duplicates (`L7144-7158`), and place the four remaining open Story 4.16 items under a Story 4.16 heading with `status: open` (`medium`, `blind-hunter+acceptance-auditor`) [`_bmad-output/implementation-artifacts/deferred-work.md:7120-7158`]
- [x] [Review][Patch] Add test verifying `DaprLogicalEventReader.ReadPageCoreAsync` rejects negative `StateRevision` before reading events (`medium`, `verification-gap`) [`src/Hexalith.EventStore.Server/Events/DaprLogicalEventReader.cs:326`]
- [x] [Review][Patch] Add test verifying `AggregateActor.ReadMeasuredSourceRangeAsync` (`ReadMeasuredEventsBoundedRangeAsync` and `ReadEventsBoundedRangeAsync`) rejects negative `StateRevision` with `"source_conflict"` (`medium`, `verification-gap`) [`src/Hexalith.EventStore.Server/Actors/AggregateActor.SourceProof.cs:163,175`]
- [x] [Review][Patch] Add tests verifying `CaptureCompleteCommandSourceAsync` fails closed on non-`40001` (`P0001`) pre-commit errors and retries on `40001` when durable metadata differs from `captured` (`medium`, `verification-gap`) [`src/Hexalith.EventStore.Server/Actors/AggregateActor.CommandSource.cs:93,104-115`]
- [x] [Review][Patch] Add test verifying resumed `EraseTrustedEffectEvidenceAsync` clears a poisoned `_stateCacheUnsafe` flag so `InspectSourceProofAsync()` succeeds afterward (`medium`, `verification-gap`) [`src/Hexalith.EventStore.Server/Actors/AggregateActor.cs:2408-2409`]
- [x] [Review][Patch] Add tests verifying `CreateManualSnapshotAsync` rejects `CurrentSequence` mismatch (with matching `StateRevision`) in both post-save readback and lost-ack reconciliation (`medium`, `verification-gap`) [`src/Hexalith.EventStore.Server/Actors/AggregateActor.cs:2865,2907`]

#### Rejected

- `blind-hunter` — `InspectEventBatchSaveFailureAsync` / `CreateManualSnapshotAsync` cancellation forwarding and `SourceErasurePending` readback checks (`low`): under Path C1, `StateRevision` + `CurrentSequence` + witness/snapshot already uniquely confirm the exact batch (erasure advances `StateRevision`), `ManualSnapshotOutcome` has no `ConcurrencyConflict` value, and adding cancellation plumbing through `ReadPublicationIndexAsync` changes cancellation-to-remediation semantics for negligible everyday benefit.
- `blind-hunter` — `BenchmarkDatasetBuilder` `JsonSerializerDefaults.Web` read-back casing, `Erased`/`SourceErasurePending` checks, and `CleanupAggregateAsync` (`low`): `JsonSerializerDefaults.Web` intentionally matches Dapr's own `ActorRuntimeOptions` serializer (camelCase wire output is unit-tested), and `ExecuteFreshActorPhaseAsync`/`CleanupAggregateAsync` are pre-existing untouched methods in a fresh-identity disposable benchmark helper.
- `blind-hunter` — Story 4.16 spec frontmatter (`status: 'done'`, `created`, `<frozen-after-approval>`) and `epic-4-context.md:57` wording: findings whose fix edits the spec under review are rejected by review policy (`sprint-status.yaml` intentionally remains `review`), and `epic-4-context.md:57` is `low` cosmetic staleness in a compiled context cache whose Technical Decisions section already describes Path C1.
- `acceptance-auditor` — Stale trigger handoff prose in `spec-4-16` `## Design Notes` (`L154`): verified stale against `PathC1PostgresqlTriggerSql.cs`, but rejected by review policy because its fix edits the spec under review (the normative Platform contract in `architecture.md` and `dapr-infrastructure-exceptions.yaml` is tracked as a patch above).

## Implementation Notes

Pre-Path-C1 Dapr 1.18/1.19 screens and upstream issue `dapr/dapr#11244` were superseded on 2026-11-29 by Path C1 ([sprint-change-proposal-2026-11-29-readiness-decisions.md](../../../sprint-change-proposal-2026-11-29-readiness-decisions.md); prior logs preserved in git history before `9bea88401c01caa5a0e8a6c84b656eba7a187356`).

## Spec Change Log

- 2026-11-29: Adopted the finalized Path C1 contract for frozen intent and AC1–AC11. Retained draft/backlog and G-APPEND FAIL/BLOCKED pending production-path proof.
- 2026-11-01: Completed the bounded released-capability screen with a source-based NO-GO and upstream dependency/unblock handoff. Retained the approved contract, draft/backlog lifecycle, existing observations and 5.6/5.7 ownership; changed no dependency or runtime inputs.
- 2026-11-01: Owner “approve and accept” renegotiated the frozen envelope-only intent, accepted the supported-Dapr dependency and existing erasure transport/HMAC custody extension, and adopted AC1–AC11. The display title changes; story key/path, draft/backlog lifecycle, historical verification and 5.6/5.7 ownership remain unchanged.

## Review Triage Log

| ID | Layer | Verdict | Route | Evidence |
| --- | --- | --- | --- | --- |
| BH-1 | blind-hunter | high | patch | Verified at `AggregateActor.cs:2497-2518`: when `sourceErasureRoutes.Length == 0`, Save 2 stages `effect_erasure_progress` and `:metadata` together in hash-ordered `ActorStateManager`; trigger `BEFORE UPDATE` can read `NULL` for `effect_erasure_progress` and reject lawful erasure with `P0001`. |
| BH-2 | blind-hunter | medium | patch | Verified at `PathC1PostgresqlTriggerSql.cs:92-98,131-162,230`: `BEFORE INSERT` omits `sourceErasurePending` check on `:events:*`, `BEFORE UPDATE` omits `completed = true` check on surviving keys and completed `effect_erasure_progress` fields, and `:metadata` update allows changing `currentSequence` while erasing. |
| BH-3 | blind-hunter | medium | patch | Verified at `PathC1PostgresqlTriggerSql.cs:77-127`: `INSERT ... ON CONFLICT DO UPDATE` runs `BEFORE INSERT` before `BEFORE UPDATE` (causing `stateRevision = 0` on existing row to raise `P0001` instead of `40001`), new insert allows `stateRevision > 1` and skips `currentSequence >= 0` / integer regex, and key patterns are unanchored. |
| BH-4 | blind-hunter | medium | patch | Verified at `AggregateActor.cs:6167-6170`: `exception is InvalidOperationException` matches `ObjectDisposedException` and any `InvalidOperationException` wrapping a non-`40001` `SQLSTATE`. |
| BH-5 | blind-hunter | medium | patch | Verified at `AggregateActor.cs:2841-2846,2875-2887`: `CreateManualSnapshotAsync` post-save readback and lost-ack catch verify `SnapshotKey` but never verify `identity.MetadataKey` (`StateRevision == updatedMetadata.StateRevision`). |
| BH-6 | blind-hunter | medium | patch | Verified at `AggregateActor.cs:2182`, `AggregateActor.SourceProof.cs:74`, `DaprLogicalEventReader.cs:326`: read and source-proof paths validate `CurrentSequence < 0` but not `StateRevision < 0`. |
| BH-7 | blind-hunter | medium | patch | Verified at `AggregateActor.CommandSource.cs:60-77` and `AggregateActor.cs:1413,1435`: metadata-only `SaveStateAsync` failure in `CaptureCompleteCommandSourceAsync` has no durable readback check and routes `SQLSTATE 40001` to `HandleInfrastructureFailureAsync` instead of bounded conflict retry. |
| BH-8 | blind-hunter | low | reject | Verified at `IEventPersister.cs:40-48` and `AggregateActor.cs:1633`: default interface method preserves compatibility for mocks/implementers while `EventPersister` overrides it directly; removing DIM or changing `EventPersistResult` adds API churn for negligible everyday risk. |
| BH-9 | blind-hunter | high | patch | Verified at `AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs:568-576,646-654`: `ShouldBeFalse()` inside `try { ... } catch (Exception)` swallows `ShouldAssertException`, silently masking failures. |
| BH-10 | blind-hunter | medium | patch | Verified at `AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs:168-194`: `currentETag` is never asserted non-null/non-empty before sub-case (c), and generic `/v1.0/state/statestore` + `/transaction` alias probes are absent. |
| BH-11 | blind-hunter | medium | patch / defer | Verified: unit tests lack `CurrentSequence`-mismatch and unavailable-readback branches in `InspectEventBatchSaveFailureAsync` (`patch`); live AC6 uses idempotent replay rather than a wire-level ack-loss proxy (`defer` live wire-proxy to Platform fault controls, accurately label live test). |
| BH-12 | blind-hunter | medium | patch | Verified in `AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs`: AC2/AC3/AC4/AC10 omit host+sidecar restart before fresh owning-actor readback; AC3 lacks non-empty stream and concurrent actor-first race; AC4 lacks `1 -> 3` and `40001`/`P0001` checks; AC7 lacks invalid/replayed erasure + mid-erasure reinsert; AC10 lacks `currentSequence` regression falsification. |
| BH-13 | blind-hunter | medium | patch | Verified: Decision 2B requires documenting `ERRCODE = '40001'` in the AD-5 trigger contract (`architecture.md` and `dapr-infrastructure-exceptions.yaml` not yet updated -> `patch`). Spec-status/metadata sub-claims (`in-review` vs `in-progress`, `created`, `## Verification`) rejected as expected Step 4/5 workflow state or spec-edit findings. |
| BH-14 | blind-hunter | medium / low | defer / patch | Verified: `BenchmarkDatasetBuilder.cs` writes `StateRevision = 0` (pre-existing untouched file -> `defer`); `StopHostAndSidecarAsync` `try/finally` around `_testHost.StopAsync`/`DisposeAsync` (`patch`). Remaining fixture style notes match existing `DaprTestContainerFixture` conventions (`low` rejected). |
| EC-1 | edge-case-hunter | high | patch | Verified at `PathC1PostgresqlTriggerSql.cs:199-211`: checking `new_seq < old_seq` (`P0001`) before `new_rev <> old_rev + 1` (`40001`) misclassifies a stale actor losing a race to a multi-event winner as non-retryable `P0001`. |
| EC-2 | edge-case-hunter | high | patch | Verified at `AggregateActor.cs:2497-2518`: shares root cause with `BH-1` (Save 2 key order when `sourceErasureRoutes.Length == 0`). |
| EC-3 | edge-case-hunter | medium | patch | Verified at `PathC1PostgresqlTriggerSql.cs:92-98`: shares root cause with `BH-2` (mid-erasure `:events:*` re-insert allowed while `sourceErasurePending = true`). |
| EC-4 | edge-case-hunter | medium | patch | Verified at `PathC1PostgresqlTriggerSql.cs:131-156`: shares root cause with `BH-2` (ETag `UPDATE` bypasses `BEFORE INSERT` post-erasure fence). |
| EC-5 | edge-case-hunter | medium | patch | Verified at `PathC1PostgresqlTriggerSql.cs:77-235`: shares root cause with `BH-3` (unanchored `LIKE` and `split_part` truncation on keys with extra `||`). |
| EC-6 | edge-case-hunter | medium | patch | Verified at `PathC1PostgresqlTriggerSql.cs:107-117`: shares root cause with `BH-3` (negative/missing `currentSequence` on insert and fractional `stateRevision` throwing `22P02`). |
| EC-7 | edge-case-hunter | medium | patch | Verified at `AggregateActor.cs:2840-2888`: shares root cause with `BH-5` (`CreateManualSnapshotAsync` readback/lost-ack omit `StateRevision`). |
| EC-8 | edge-case-hunter | low | patch | Verified at `AggregateActor.cs:2652-2836`: validating `CurrentSequence <= 0 || StateRevision is < 0 or long.MaxValue` before `SourceErasurePending` and lease acquisition is a direct 2-line correction. |
| EC-9 | edge-case-hunter | medium | patch | Verified at `AggregateActor.cs:6167-6170`: shares root cause with `BH-4` (`ObjectDisposedException` inherits from `InvalidOperationException`). |
| EC-10 | edge-case-hunter | medium | patch | Verified at `DaprLogicalEventReader.cs:323-332`: shares root cause with `BH-6` (missing `before.Value.StateRevision < 0` check in `ReadPageCoreAsync`). |
| EC-11 | edge-case-hunter | high | patch | Verified at `AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs:568-576`: shares root cause with `BH-9` (`ShouldBeFalse()` inside `try/catch`). |
| EC-12 | edge-case-hunter | high | patch | Verified at `AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs:646-654`: shares root cause with `BH-9` (`ShouldBeFalse()` inside `try/catch`). |
| EC-13 | edge-case-hunter | low | patch | Verified at `PathC1PostgresqlLiveFixture.cs:765-766,862`: `WaitForExitAsync(cts.Token)` timeout leaves `docker`/`psql` process running; direct 3-line kill-on-cancel correction. |
| EC-14 | edge-case-hunter | medium | defer | Verified at `AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs:396-417`: shares root cause with `BH-11`/`VG-4` (live wire-level lost-ack fault proxy deferred to Platform fault controls; unit tests cover `InspectEventBatchSaveFailureAsync`). |
| EC-15 | edge-case-hunter | high | patch | Verified at `AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs:197-200`: AC2/AC3 read back via warm actor proxy without `RestartHostAndSidecarAsync`, allowing warm in-memory cache to mask PostgreSQL state. |
| EC-16 | edge-case-hunter | medium | patch | Verified at `AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs:58-150`: AC1 does not exercise `EventPublisher` failure + publication recovery under the Path C1 PostgreSQL trigger. |
| VG-1 | verification-gap | medium | patch | Pre-verified: `AggregateActor.ProcessCommandAsync` `expectedMetadata` binding to `EventPersister` unverified at the actor boundary without `ICompleteCommandSourceAuthority`. |
| VG-2 | verification-gap | medium | patch | Pre-verified: `CompareCompleteCommandSourceAsync` `StateRevision`-only drift check unverified on `DomainResult.NoOp()` and eventful paths. |
| VG-3 | verification-gap | medium | patch | Pre-verified: `CaptureCompleteCommandSourceAsync` local failure `ClearCacheAsync` masked by outer handlers in existing `IOException` test. |
| VG-4 | verification-gap | medium | defer | Pre-verified (disposition `defer`): live PostgreSQL AC6 exercises idempotent replay rather than a wire-level lost-ack fault proxy for `InspectEventBatchSaveFailureAsync`. |
| VG-5 | verification-gap | medium | patch | Pre-verified: `InspectEventBatchSaveFailureAsync` `CurrentSequence` check unverified independently of witness token and `StateRevision`. |
| VG-6 | verification-gap | medium | patch | Pre-verified: `SaveErasureStateAsync` failure-path cache invalidation unverified on the same actor activation. |
| VG-7 | verification-gap | low | patch | Pre-verified: `EventStreamReader.RehydrateAsync` negative `StateRevision` guard unverified directly. |
| VG-O1 | verification-gap | high | patch | Verified at `AggregateActor.cs:2397,6209-6230` and `AggregateActor.SourceProof.cs:45`: `SaveErasureStateAsync` sets `_stateCacheUnsafe = true` and never resets it to `false` when `ClearCacheAsync()` succeeds or on resumed erasure, permanently breaking `InspectSourceProofAsync` on the same activation. |
| VG-O2 | verification-gap | high | patch | Verified at `AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs:568-576,646-654`: shares root cause with `BH-9`/`EC-11`/`EC-12`. |

## Design Notes

- **Reference PL/pgSQL trigger contract (test-only in `LiveSidecar.Tests`; handoff template for Platform):** On Dapr's `state` table: (a) `BEFORE UPDATE` on `%||:events:%` raises `ERRCODE = '40001'` (write-once); (b) `BEFORE INSERT` rejects non-null `expiredate` (`P0001`), rejects inserts when the same actor's `||effect_erasure_progress` row has `completed = true` (`P0001`), and rejects `:metadata` insert with `stateRevision < 1` (`P0001`); (c) `BEFORE UPDATE` on `%||:metadata` requires `NEW.stateRevision = COALESCE(OLD.stateRevision, 0) + 1` (else `ERRCODE = '40001'`) and `NEW.currentSequence >= OLD.currentSequence` (else `P0001`), and rejects clearing `sourceErasurePending` once `true` (`P0001`); (d) `BEFORE DELETE` on `%||:events:%` requires the actor's `:metadata` row to have `sourceErasurePending = true` (else `P0001`), and on `||effect_erasure_progress` rejects deleting or clearing `completed = true` (`P0001`).
- **Exception inspection helper:** Walk `ex` and nested `InnerException` (and `AggregateException.InnerExceptions`) looking for `SQLSTATE 40001` (matching `pgx` format `(SQLSTATE 40001)`). Keep `ex is InvalidOperationException` for existing in-memory unit tests.

## Verification

**Executed (2026-12-01, post-review patched tree on baseline `9bea88401c01caa5a0e8a6c84b656eba7a187356`):**
- `dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` — PASS (0 warnings, 0 errors, 2.06s).
- `dotnet exec tests/Hexalith.EventStore.Server.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.Tests.dll -class ...` (11 focused classes: `AggregateMetadataTests`, `EventPersisterTests`, `DaprLogicalEventReaderTests`, `AppendWriteOncePathC1Tests`, `AggregateActorGetEventsTests`, `AggregateActorCommandSourceTests`, `AggregateActorManualSnapshotTests`, `TrustedEffectJointOffboardingTests`, `AggregateActorDomainResultTests`, `AggregateActorInfrastructureFailureTests`, `CommandRecoveryIntegrityTests`) — PASS (**507/507 passed**, 0 errors, 0 failed, 0 skipped, 33.36s).
- `dotnet build tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Hexalith.EventStore.Server.LiveSidecar.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` — PASS (0 warnings, 0 errors, 1.71s).
- `dotnet exec tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll -class Hexalith.EventStore.Server.LiveSidecar.Tests.Actors.AppendWriteOncePathC1PostgresqlLiveSidecarTests` — PASS (**10/10 passed**, 0 errors, 0 failed, 0 skipped, 33.21s) against live Docker PostgreSQL + `daprd 1.19.1` (`state.postgresql` v1); `docker ps -a --filter label=hexalith.pathc1.owner` empty.
- `dotnet build Hexalith.EventStore.slnx --configuration Release -m:1` — PASS (0 warnings, 0 errors, 24.51s).
- `git diff --check` — PASS (exit 0).
- **CI run:** Pending PR push and GitHub Actions CI (`G-APPEND` remains `FAIL/BLOCKED` until deferred Platform/5.6/5.7/AC5/AC8/AC9/AC11 items close).

### 2026-12-02 — Group 1 follow-up

All 16 recorded patches are applied. AC4's live late-collision case now also checks that the publication index is unchanged and no effect receipt survives. The worktree was tested on HEAD `9766b7801e2dddf8736ce240fb084fb15e5cf5ae`; these follow-up changes do not yet have a commit, PR, or CI run.

- Pre-change AppHost baseline — `aspire run --detach --non-interactive --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj`, `timeout 55s aspire wait eventstore --non-interactive --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj` and `aspire describe --non-interactive --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj` confirmed EventStore healthy. The AppHost was stopped before implementation.
- `run-with-temp dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -p:UseSharedCompilation=false -m:1` — PASS (0 warnings, 0 errors).
- Focused unit run below — PASS (520 passed, 0 errors, 0 failed, 0 skipped).
- `run-with-temp dotnet build tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Hexalith.EventStore.Server.LiveSidecar.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` — PASS (0 warnings, 0 errors).
- `run-with-temp dotnet exec tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll -class Hexalith.EventStore.Server.LiveSidecar.Tests.Actors.AppendWriteOncePathC1PostgresqlLiveSidecarTests` — PASS (13 passed, 0 errors, 0 failed, 0 skipped) with PostgreSQL and `daprd 1.19.1`. No test-owned containers remained (`docker ps -a --filter label=hexalith.pathc1.owner --format '{{.ID}}'`).
- `git diff --check` — PASS.

```bash
run-with-temp dotnet exec tests/Hexalith.EventStore.Server.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.Tests.dll \
  -class Hexalith.EventStore.Server.Tests.Events.AggregateMetadataTests \
  -class Hexalith.EventStore.Server.Tests.Events.EventPersisterTests \
  -class Hexalith.EventStore.Server.Tests.Events.DaprLogicalEventReaderTests \
  -class Hexalith.EventStore.Server.Tests.Actors.AppendWriteOncePathC1Tests \
  -class Hexalith.EventStore.Server.Tests.Actors.AggregateActorGetEventsTests \
  -class Hexalith.EventStore.Server.Tests.Actors.AggregateActorCommandSourceTests \
  -class Hexalith.EventStore.Server.Tests.Actors.AggregateActorManualSnapshotTests \
  -class Hexalith.EventStore.Server.Tests.Actors.TrustedEffectJointOffboardingTests \
  -class Hexalith.EventStore.Server.Tests.Actors.AggregateActorDomainResultTests \
  -class Hexalith.EventStore.Server.Tests.Actors.AggregateActorInfrastructureFailureTests \
  -class Hexalith.EventStore.Server.Tests.Actors.CommandRecoveryIntegrityTests
```

**Acceptance remains open even though the runner is green.** The [live fixture](../../../../../tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Actors/AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs) proves rejection of a stale writer after erasure, but its forced-erasure scenario also confirms that the reference trigger accepts fabricated erasure progress from a raw caller in the approved threat boundary. AC7 is unmet until the owner approves an independently enforceable distinction between authorized erasure and raw state mutation. AC3 tests a metadata write with an omitted revision but does not prove rejection of an event insert with no metadata operation. These candidate gaps are separate from the [deferred Platform prerequisites](../../../../implementation-artifacts/deferred-work.md#story-416--deferred-platform-proof). Story 4.16 remains `in-progress` and `G-APPEND` remains `FAIL/BLOCKED`.


## Migrated epic acceptance criteria

All prevention oracles use fresh logical reads through the owning Dapr actor boundary after clearing cache or restarting the reader. Compare exact event identity and content, metadata, snapshot sequence, pipeline, publication/recovery ownership and the existing witness as applicable. A mock, HTTP status or physical-store snapshot alone cannot pass these criteria. Execute the same logical Dapr contract suite on each explicitly supported Platform profile and bind its loaded identities; a pass on one profile supplies no result for another profile or arbitrary Dapr backends.

| AC | Given / when | Required result and reuse |
| --- | --- | --- |
| AC1 Lawful operations | Protected mode; lawful append, zero-event command, snapshot, publication/recovery and restart | All retain their established behavior and atomic state. Reuse `AggregateActorIntegrationTests` and `Events/SnapshotIntegrationTests` in LiveSidecar.Tests; existing Server.Tests failure/recovery lanes provide focused regressions. |
| AC2 Existing event | Actor has committed event N; same-identity/token raw transaction attempts replacement, including current/stale/omitted ETags and caller flags | Every replacement fails; original bytes/identity remain. Exercise both exposed actor transports and any generic-state/bulk/transaction alias that can reach the target; if no alias is reachable, prove that denial with a separate lawful generic-state control. Extend the existing append-race test infrastructure. |
| AC3 Raw-first race | Suspend actor after its source-state read; raw contender attempts the overlapping write; release actor | An unguarded contender is refused, or a correctly guarded first commit is retained and the stale actor batch is rejected. No acknowledged durable event disappears. Reuse `AppendDurabilityRaceControl`, `AppendDurabilityRaceSession` and the existing classifier's synchronization checks. Test both commit orders and a new empty stream. Never overwrite to make the lawful actor win. |
| AC4 Atomic rollback | Multi-event batch; a later event identity already exists or revision is stale; earlier operations have been attempted | No new event, metadata advance, snapshot/checkpoint, publication entry, receipt or witness from the losing batch persists. Exercise a collision late in the operation order. Reuse the actor fixture plus `AggregateActorInfrastructureFailureTests` patterns; fresh logical end-state through the owning Dapr actor boundary on the Platform-supplied qualification profile is mandatory; backend diagnostics cannot satisfy this oracle. |
| AC5 Failover overlap | Two independent hosts; suspend old writer after its read; placement disconnect/rebalance permits successor commit; resume old writer while its Dapr persistence path to the backing store remains usable | Old revision cannot commit; successor event and coupled state survive. Repeat reversed ordering: exactly one overlapping batch wins, with no overwrite. Reuse the existing race gates and independent-host controls supplied by Platform. Platform owns bounded partition/resume fault execution; module tests use logical actor readback. Attribute rejection to the mandatory revision check; a transport, startup or backing-store outage cannot satisfy this oracle. Killing the old process alone does not prove stale-writer rejection. |
| AC6 Unknown outcome | Commit succeeds but acknowledgement is lost; or cancellation/readback is unavailable | Exact original committed batch is recovered once; ambiguous/unavailable results fail closed. No blind reappend, fabricated conflict success or duplicate publication/effect. Reuse the existing commit-witness/pipeline/publication inspection and infrastructure-failure fixtures, adding a live acknowledgement-loss case. |
| AC7 Erasure | Valid existing lifecycle request versus invalid/expired/cross-aggregate/replayed authority, raw DELETE, delete+insert and TTL | Governed erasure remains resumable and reads back absent event bodies. Invalid/raw destructive calls fail. A stale pre-erasure append cannot recreate the erased history. Reuse existing trusted-effect lifecycle/erasure assertions against the Platform-supplied profile through the owning Dapr actor boundary; the DataContract serialization test alone supplies no enforcement proof. Do not expand this into the full AD-30/GDPR workflow. |
| AC8 Isolation | Other app principal, alternate component target, same app ID in another namespace/environment | All cannot mutate the actor target beside a lawful control, under delivered 5.6/5.7 bindings. Keep those prerequisites and their OQ8 regression mandatory. |
| AC9 Upgrade/restore | Existing history without revision state, two initializing writers, old runtime/SDK writer, mixed guard configuration, restore and rollback | Existing event bytes remain; initialization is atomic; unsupported/mixed writers fail readiness or writes. Restore revisions and erasure state consistently. Package-only consumer/read/snapshot behavior passes 3.18; migration/rollback observations stay owned by 5.6/5.7/7.22. |
| AC10 Falsification | Remove the mandatory check or create-once rule on a disposable candidate; repeat its exact adversary | The corresponding prevention test fails while the intact lawful control passes. Separately removing revision CAS must expose stale metadata-only commits; removing create-once must expose replacement even with a fresh revision. A startup failure proves neither. Platform executes separately authorized disposable mutation/fault setup under the existing conventions; EventStore supplies the corresponding Dapr assertions. No production bypass switch is shipped, and this criterion selects no private runtime build or provider exception. |
| AC11 Final gate | Exact qualified SDK/runtime/component, complete writer inventory, delivered prerequisites and ratified canonical profile | Every applicable prevention/erasure/failover/compatibility test passes on the production path with existing AD-12/9.2 assurance. Unknown capability, unavailable lane or an unguarded writer keeps G-APPEND FAIL/BLOCKED. Runtime-minor or bound-input changes require re-proof. |

**Current reconciliation (2026-11-09):** Backlog, with approved scope and amended planning only. The coarse API-group policy is rejected; this does not prove every possible envelope impossible. Mandatory Dapr conflict capability, erasure enforcement, prerequisite delivery and final conformance remain undelivered. Keep the existing story key/path and lifecycle values. Historical 4.5 observations and 4.9–4.15 authority boundaries are unchanged; deleted evidence machinery stays deleted. The approved delivery intake is recorded outside frozen intent; Platform acceptance and execution remain pending.

**Current reconciliation (2026-11-25):** Backlog. Dapr runtime 1.19.2, components-contrib 1.19.2 and .NET SDK 1.19.1 make optional ETag and `first-write` checks consistent, but the actor path still has no mandatory revision or create-once condition ([4.16 recheck](story-append-write-once-conformance-through-enforced-envelope-plan.md#capability-recheck--1192-tuple-2026-11-25)). Platform's PLAT-ES416-QH Q2 R4 design awaits receipts R-P1, R-B1 and R-E1. On 2026-11-25 the owner selected capability path A, a supported upstream Dapr release, with the first Dapr 1.20 release candidate as its review trigger, and deferred R-E1 until a candidate exists ([proposal](../../../sprint-change-proposal-2026-11-25.md)). G-APPEND remains FAIL/BLOCKED.

**Current reconciliation (2026-11-29):** Backlog (**Path C1 architecture amendment complete**). Per [sprint-change-proposal-2026-11-29-readiness-decisions.md](../../../sprint-change-proposal-2026-11-29-readiness-decisions.md), the owner superseded 2026-11-25 Decision D1 (Path A / Dapr 1.20 RC wait; upstream issue `dapr/dapr#11244` stays open as future reference only) and selected **Path C1 (PostgreSQL storage-level immutability trigger + `StateRevision` CAS + 5.6/5.7 DB role isolation under an AD-34 PostgreSQL profile exception)**, retiring the in-`daprd` HMAC verifier requirement. On `2026-11-29`, `bmad-architecture` finalized the amendments to `AD-5`, `AD-24`, `AD-26`, `AD-34`, and `docs/architecture/dapr-infrastructure-exceptions.yaml` (`postgresql-append-write-once-trigger`). Next step: update `spec-4-16` frozen intent and `AC1–AC11` via `/bmad-spec` for Path C1 implementation. `G-APPEND` remains `FAIL/BLOCKED`.

## Prior builds


### spec-4-16-path-c1-wire-fault-proxy-and-benchmark-alignment.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-16-path-c1-wire-fault-proxy-and-benchmark-alignment.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 4.16's live PostgreSQL suite (`44ad97a19`) covers AC6 only via idempotent replay rather than a real `daprd`-to-PostgreSQL post-commit lost acknowledgement, leaving `AggregateActor.InspectEventBatchSaveFailureAsync` unproven on the live wire path. Separately, `BenchmarkDatasetBuilder` writes PascalCase `AggregateMetadata` with `StateRevision = 0`, which the Path C1 PostgreSQL trigger rejects (`P0001`).

**Approach:** Route `PathC1PostgresqlLiveFixture` through an in-process PostgreSQL v3 loopback TCP fault proxy to prove AC6 post-commit lost-ack recovery and unavailable-readback fail-closed behavior over real `daprd` + PostgreSQL, and update `BenchmarkDatasetBuilder` to emit and validate camelCase `AggregateMetadata` with `StateRevision = 1`.

## Boundaries & Constraints

**Always:** Keep zero application SQL, DB drivers, or credentials in `src/`. Put each new C# type in its own `.cs` file. Keep the TCP proxy transparent when disarmed and reset/disarm it in `ResetTestState()` and `finally` blocks. Verify live PostgreSQL tests with fresh post-restart owning-actor readback. Keep `sprint-status.yaml` at `review` and `G-APPEND` `FAIL/BLOCKED`.

**Never:** Modify `AggregateActor.cs` or `AggregateMetadata.cs` signatures/defaults unless a verified defect is uncovered and escalated. Never weaken `PathC1PostgresqlTriggerSql.cs` or add Dapr resiliency retries. Never set `StateRevision = aggregate.Events.Count` (initial Path C1 insert requires `1`). Never claim AC5/AC8/AC9/AC11 or `G-APPEND` closure.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|
| Disarmed proxy | Normal Path C1 tests | Transparent PG v3 TCP relay; all 10 existing tests pass | N/A |
| Lost commit ack, healthy readback | Armed for `targetActorId`; PG commits `Multi` batch (`:events:` + `event_batch_commit_witness`), returns `'C' "COMMIT\0"`; proxy drops `'C'`/`'Z'`, RST-closes socket, disarms | `InspectEventBatchSaveFailureAsync` verifies pipeline, witness, publication index, and `AggregateMetadata` (`CurrentSequence = 1`, `StateRevision = 1`); actor publishes once, clears witness, returns `Accepted = true` (domain invoker called once) | Transport error recovered once via fresh Dapr readback |
| Lost commit ack, unavailable readback | Armed to drop `COMMIT` ack and subsequent reads for `targetActorId` | `InspectEventBatchSaveFailureAsync` cannot confirm state and fails closed without domain re-invocation or duplicate publication; after disarm, fresh readback confirms single event (`StateRevision = 1`) | Fails closed without accepting or reappending |
| Benchmark seeding | `BenchmarkDatasetBuilder.SeedAsync` (multi-event + snapshot) | Emits camelCase JSON (`"stateRevision":1`, `"currentSequence":N`), passes Path C1 trigger; subsequent `AggregateActor` command advances `StateRevision` `1 -> 2` | Read-back throws `InvalidOperationException` if `StateRevision != 1` |

## Approved Scope Decision

- **AC5 two-host failover harness excluded (Option A):** This spec covers only the live AC6 PostgreSQL v3 wire-level lost-ack + unavailable-readback fault proxy and `BenchmarkDatasetBuilder` Path C1 camelCase `StateRevision = 1` alignment. Two-host AC5 failover-overlap remains deferred in `deferred-work.md`.

</frozen-after-approval>

## Code Map

- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/PathC1PostgresqlWireFaultProxy.cs` *(new)* -- Loopback PG v3 `TcpListener` proxy (`127.0.0.1:{proxyPort}` -> `{pgHostPort}`) with transparent relay, one-shot `COMMIT`-ack RST drop scoped to `targetActorId`, optional post-fault readback drop, atomic disarm, and fault counters.
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/PathC1PostgresqlLiveFixture.cs` (`L101-124, L671-713, L738-783`) -- Start proxy after `StartPostgresAsync`, point `statestore.yaml` to `port={proxyPort}` (`sslmode=disable`), expose proxy, reset in `ResetTestState()`, dispose in `DisposeAsync()`.
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Actors/AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs` (`L559-587`) -- Keep replay test; add AC6 wire lost-ack recovery, AC6 wire lost-ack + unavailable-readback fail-closed, and live Path C1 `BenchmarkDatasetBuilder` seed + append tests.
- `src/Hexalith.EventStore.Testing.Integration/Benchmarking/BenchmarkDatasetBuilder.cs` (`L28, L849-854, L971-974, L1016`) -- Use `new(JsonSerializerDefaults.Web)`, set `{ StateRevision = 1 }` in write and preflight sizing, validate `metadata.StateRevision == 1` on read-back.
- `tests/Hexalith.EventStore.Testing.Integration.Tests/Benchmarking/RecordingActorStateHttpMessageHandler.cs` (`L61`) & `BenchmarkDatasetBuilderTests.cs` (`L246-247`) -- Align to `JsonSerializerOptions.Web`, assert camelCase `"stateRevision":1`, add read-back mismatch test.
- **Do NOT change:** `AggregateActor.cs` (`L1780-1914, L6192-6394`), `AggregateMetadata.cs`, `PathC1PostgresqlTriggerSql.cs`.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.EventStore.Testing.Integration/Benchmarking/BenchmarkDatasetBuilder.cs` -- Switch `_actorStateJsonOptions` to `new(JsonSerializerDefaults.Web)`, set `StateRevision = 1` in `WriteAggregateAsync` and `ValidateAndOrderDefinition`, and check `metadata.StateRevision != 1` in `ValidatePersistedAggregateAsync` -- Aligns benchmark seeding with Dapr `ActorRuntimeOptions` camelCase and the Path C1 trigger.
- [x] `tests/Hexalith.EventStore.Testing.Integration.Tests/Benchmarking/RecordingActorStateHttpMessageHandler.cs` & `BenchmarkDatasetBuilderTests.cs` -- Use `JsonSerializerOptions.Web`, assert camelCase `"stateRevision":1` in persisted metadata JSON, and test read-back rejection when `StateRevision != 1` -- Verifies unit behavior and prevents regression.
- [x] `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/PathC1PostgresqlWireFaultProxy.cs` -- Implement PG v3 loopback TCP proxy with transparent relay, one-shot `COMMIT`-ack drop scoped to `targetActorId` (`:events:` + `||event_batch_commit_witness`), and optional readback-drop mode -- Injects deterministic post-commit wire loss without modifying runtime code.
- [x] `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/PathC1PostgresqlLiveFixture.cs` -- Route `statestore.yaml` through the proxy, expose it to tests, and guarantee reset/disposal -- Keeps existing Path C1 tests isolated and unaffected.
- [x] `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Actors/AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs` -- Add AC6 wire lost-ack recovery, AC6 wire lost-ack + unavailable-readback fail-closed, and live Path C1 `BenchmarkDatasetBuilder` seed + append tests with fresh post-restart readback -- Proves both deferred items end-to-end against real `daprd` + PostgreSQL.

**Acceptance Criteria:**
- Given the Path C1 fixture routed through the disarmed proxy, when all 10 existing Path C1 live tests run, then all pass with zero fault injections.
- Given the proxy armed for `targetActorId` `COMMIT`-ack drop, when `ProcessCommandAsync` commits to PostgreSQL and the proxy resets before `CommandComplete`, then `InspectEventBatchSaveFailureAsync` recovers via fresh `daprd` readback (`Accepted = true`, domain invoker count `1`, publish count `1`, witness removed, post-restart `CurrentSequence = 1` and `StateRevision = 1`).
- Given the proxy armed for `COMMIT`-ack drop plus readback drop on `targetActorId`, when `ProcessCommandAsync` runs, then the actor fails closed without re-invoking domain logic or duplicating publication, and post-disarm readback confirms the single committed event (`StateRevision = 1`).
- Given `BenchmarkDatasetBuilder.SeedAsync` targeting live Path C1 PostgreSQL, when seeding a multi-event stream with snapshot and then sending a command via `AggregateActor`, then seeding passes the trigger with `"stateRevision":1` and the next append advances `StateRevision` to `2` on fresh post-restart readback.

## Implementation Notes

- Switched `BenchmarkDatasetBuilder._actorStateJsonOptions` to `new(JsonSerializerDefaults.Web)` so seeded `AggregateMetadata`, `EventEnvelope`, and `SnapshotRecord` payloads match Dapr `ActorRuntimeOptions` camelCase JSON and satisfy the Path C1 PostgreSQL trigger (`stateRevision = 1`, `currentSequence = N`).
- Implemented `PathC1PostgresqlWireFaultProxy` as a standalone single-type PG v3 loopback TCP proxy routed into `PathC1PostgresqlLiveFixture`, using Dapr `||` composite-key delimiters (`||{actorId}||`, `||{actorId}||{actorId}:events:`, `||{actorId}||event_batch_commit_witness`), synchronized `Start()`/`DisposeAsync()`, TCS-gated connection tracking, and best-effort teardown isolation.
- Zero runtime edits were needed in `AggregateActor.cs`, `AggregateMetadata.cs`, or `PathC1PostgresqlTriggerSql.cs`; `AggregateActor.InspectEventBatchSaveFailureAsync` recovered the wire-dropped `COMMIT` acknowledgement cleanly on healthy readback and threw `ActorStateRemediationException` fail-closed on unavailable readback.
- Kept `sprint-status.yaml` at `review` and `G-APPEND` `FAIL/BLOCKED` per the frozen Story 4.16 contract.

## Spec Change Log

## Review Triage Log

| ID | Layer | Verdict | Route | Evidence |
|---|---|---|---|---|
| BH-1 | blind-hunter | low | reject | Step 1.4 Split explicitly requires appending deferred goals without editing or deduplicating existing `deferred-work.md` entries. |
| BH-2 | blind-hunter | false | reject | Rejected per review rule: findings whose fix edits this build's spec are rejected (triage/verification logs are populated in Steps 4–5). |
| BH-3 | blind-hunter | low | reject | `epic-4-context.md` is a Step 1.A.3 compiled cache from planning artifacts; updating `epics.md` is out of scope. |
| BH-4 | blind-hunter | medium | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:100-113,262-265`: `_activeConnections[connectionId]` is assigned after `Task.Run`, leaking fast-exiting tasks, and `Start()` is unsynchronized against concurrent `Start()`/`DisposeAsync()`. |
| BH-5 | blind-hunter | medium | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:130-132` and `PathC1PostgresqlTriggerSql.cs:87`: omitting Dapr `||` composite-key delimiters risks substring collisions across actor IDs. (Dropping all target-actor traffic in `ModeDroppingReadbacks` is intentional; `pgx` does not pipeline across `BEGIN`/`COMMIT`.) |
| BH-6 | blind-hunter | low | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:611-632`: `'E'` ErrorResponse to `SSLRequest`/`GSSENCRequest` loops after 1 byte and desyncs; `CancelRequest` closes without half-close `Shutdown(Send)`. Direct 2-line fix. |
| BH-7 | blind-hunter | low | reject | `PathC1PostgresqlWireFaultProxy` is a test-only live-sidecar fixture helper exercised by all 13 live PostgreSQL tests; adding a separate mock-TCP unit suite exceeds a direct correction. |
| BH-8 | blind-hunter | medium | patch | Verified at `PathC1PostgresqlLiveFixture.cs:149-171`: `_wireFaultProxy.DisposeAsync()` inside `finally` is unprotected, so an exception would skip `StopPostgresAsync()` and leak the Docker container and env vars. |
| BH-9 | blind-hunter | medium | patch | Verified at `AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs:602-710`: unavailable-readback test uses bare `Should.ThrowAsync<Exception>` and omits `CancellationToken` on `Task.Delay(200)` and witness/dead-letter checks; healthy-readback test omits command `MessageId` match, replay check, and `1 -> 2` continuation. |
| BH-10 | blind-hunter | low | patch | Verified at `AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs`: 8 of the 10 existing Path C1 tests (`AC2`, `AC3`, `AC4`, `AC7`, `AC10`) omit `_fixture.WireFaultProxy.TotalFaultsInjected.ShouldBe(0)`. |
| BH-11 | blind-hunter | low | patch | Verified at `BenchmarkDatasetBuilderTests.cs:61-68` and `AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs:718-801`: camelCase JSON assertions cover metadata only (not events/snapshots) and live benchmark test omits seeded envelope identity and snapshot+tail rehydration checks. |
| BH-12 | blind-hunter | low | reject | Pre-existing untouched `CleanupAsync` method; governed erasure is outside benchmark helper scope (Path C1 benchmark runs use disposable DB teardown). |
| EC-1 | edge-case-hunter | medium | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:262-265`: shares root cause with `BH-4` (`_activeConnections` assignment race). |
| EC-2 | edge-case-hunter | medium | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:268-276`: `CreateLinkedTokenSource(shutdownToken)` runs outside `try/finally`, so `DisposeAsync` disposing `_shutdownCts` can fault a queued task and leak `_activeConnections`. |
| EC-3 | edge-case-hunter | medium | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:100-113`: shares root cause with `BH-4` (unsynchronized `Start()` vs `DisposeAsync()`). |
| EC-4 | edge-case-hunter | medium | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:130-132`: shares root cause with `BH-5` (undelimited actor-ID matching without `||`). |
| EC-5 | edge-case-hunter | low | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:611-625`: shares root cause with `BH-6` (`'E'` ErrorResponse startup desync). |
| EC-6 | edge-case-hunter | low | patch | Verified at `PathC1PostgresqlWireFaultProxy.cs:252-260`: `catch (SocketException)` in `AcceptLoopAsync` loops without backoff delay. Direct 1-line fix. |
| EC-7 | edge-case-hunter | medium | patch | Verified at `PathC1PostgresqlLiveFixture.cs:149-155`: shares root cause with `BH-8` (unprotected `_wireFaultProxy.DisposeAsync()` in `finally`). |

## Design Notes

- **PG v3 wire framing:** Client sends an untagged `StartupMessage` (`[int32 BE len][payload]`); subsequent frontend/backend frames are `[1-byte tag][int32 BE len][len-4 payload]`. Tracking `"{actorId}:events:"` and `"{actorId}||event_batch_commit_witness"` across frontend `'Q'`/`'P'`/`'B'` frames (cleared on `ReadyForQuery` after `COMMIT`/`ROLLBACK`) handles both simple and `pgx` v5 extended query protocol. Intercepting backend `'C'` (`"COMMIT\0"`) guarantees PostgreSQL committed before `LingerOption(true, 0)` RST.
- **Readback-unavailable mode:** After injecting the `COMMIT`-ack drop, any subsequent frontend frame matching `targetActorId` on any connection triggers an immediate RST until disarmed, driving `InspectEventBatchSaveFailureAsync` into a real transport failure.

## Verification

**Executed (2026-12-01, post-review patched tree on baseline `44ad97a1955be5d99a41229da462b86bd7d8341f`):**
- `dotnet build tests/Hexalith.EventStore.Testing.Integration.Tests/Hexalith.EventStore.Testing.Integration.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` — PASS (0 warnings, 0 errors, 2.45s).
- `dotnet exec tests/Hexalith.EventStore.Testing.Integration.Tests/bin/Debug/net11.0/Hexalith.EventStore.Testing.Integration.Tests.dll -class Hexalith.EventStore.Testing.Integration.Tests.Benchmarking.BenchmarkDatasetBuilderTests` — PASS (**12/12 passed**, 0 errors, 0 failed, 0 skipped, 0.224s).
- `dotnet build tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Hexalith.EventStore.Server.LiveSidecar.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1` — PASS (0 warnings, 0 errors, 4.56s).
- `dotnet exec tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll -class Hexalith.EventStore.Server.LiveSidecar.Tests.Actors.AppendWriteOncePathC1PostgresqlLiveSidecarTests` — PASS (**13/13 passed**, 0 errors, 0 failed, 0 skipped, 42.401s) against live Docker PostgreSQL + `daprd`; `docker ps -a --filter label=hexalith.pathc1.owner` empty (0 leaked containers).
- `dotnet build Hexalith.EventStore.slnx --configuration Release -m:1` — PASS (0 warnings, 0 errors, 7.73s).
- `git diff --check` — PASS (exit 0).
- **CI run:** Pending PR push and GitHub Actions CI (`sprint-status.yaml` remains `review` and `G-APPEND` remains `FAIL/BLOCKED` until deferred Platform/5.6/5.7/AC5/AC8/AC9/AC11 items close).

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R9 — NFR7 in the approved v6 planning sources.
