---
title: '4.16 Append write-once conformance through atomic conflict protection'
type: 'feature'
created: '2026-12-01'
status: 'in-progress'
route: 'dispatch'
story_key: '4-16-append-write-once-conformance-through-enforced-envelope'
review_loop_iteration: 0
baseline_commit: '9bea88401c01caa5a0e8a6c84b656eba7a187356'
planning_baseline: '9bea88401c01caa5a0e8a6c84b656eba7a187356'
context:
  - '{project-root}/_bmad-output/planning-artifacts/architecture.md'
  - '{project-root}/_bmad-output/planning-artifacts/sprint-change-proposal-2026-11-29-readiness-decisions.md'
  - '{project-root}/docs/architecture/dapr-infrastructure-exceptions.yaml'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem.** Story 4.5 observed a durable event overwrite. NFR7 class (c) requires committed event identities and their coupled state to survive conflicting writes and placement failover.

**Outcome.** On the MVP PostgreSQL write profile, an overlapping actor-state batch either commits once or fails atomically. Persisted events are write-once, stale batches cannot advance state, and governed erasure remains resumable.

**Owner-approved Path C1.** `AggregateActor` remains the sole append coordinator and advances `AggregateMetadata.StateRevision` through standard `IActorStateManager`. Platform owns the PostgreSQL trigger that enforces immutability, revision CAS and the `sourceErasurePending` delete gate. Stories 5.6/5.7 supply the per-app component and DB role isolation under the AD-34 exception `postgresql-append-write-once-trigger`. The finalized spine adopts this contract and retires the upstream Dapr 1.20 RC dependency and proposed in-`daprd` HMAC erasure verifier. [Owner decision](../planning-artifacts/sprint-change-proposal-2026-11-29-readiness-decisions.md) · [Finalized spine](../planning-artifacts/architecture.md) · [AD-34 exception register](../../docs/architecture/dapr-infrastructure-exceptions.yaml)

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
- [x] [Review][Patch] Document the four load-bearing Path C1 PL/pgSQL trigger invariants (`40001` CAS checked before `P0001` `currentSequence` regression; `BEFORE INSERT` skipping existing rows on `INSERT ... ON CONFLICT DO UPDATE`; mid-erasure `:events:*` insert & post-erasure `UPDATE` fences; immutable `currentSequence` during erasure & immutable completed `effect_erasure_progress`) in AD-5 and AD-34 (`medium`, `blind-hunter`) [`_bmad-output/planning-artifacts/architecture.md:175`, `docs/architecture/dapr-infrastructure-exceptions.yaml:182-193`]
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

Pre-Path-C1 Dapr 1.18/1.19 screens and upstream issue `dapr/dapr#11244` were superseded on 2026-11-29 by Path C1 ([sprint-change-proposal-2026-11-29-readiness-decisions.md](../planning-artifacts/sprint-change-proposal-2026-11-29-readiness-decisions.md); prior logs preserved in git history before `9bea88401c01caa5a0e8a6c84b656eba7a187356`).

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

**Acceptance remains open even though the runner is green.** The [live fixture](../../tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Actors/AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs) proves rejection of a stale writer after erasure, but its forced-erasure scenario also confirms that the reference trigger accepts fabricated erasure progress from a raw caller in the approved threat boundary. AC7 is unmet until the owner approves an independently enforceable distinction between authorized erasure and raw state mutation. AC3 tests a metadata write with an omitted revision but does not prove rejection of an event insert with no metadata operation. These candidate gaps are separate from the [deferred Platform prerequisites](deferred-work.md#story-416--deferred-platform-proof). Story 4.16 remains `in-progress` and `G-APPEND` remains `FAIL/BLOCKED`.
