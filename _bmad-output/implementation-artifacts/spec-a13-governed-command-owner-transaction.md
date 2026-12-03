---
title: 'Commit Governed Commands and Audit at the EventStore Owner'
type: 'feature'
created: '2026-12-03'
status: 'in-progress'
baseline_commit: '6e2a5d7d58376b16e53928497c42666bbafdf023'
route: 'dispatch'
review_loop_iteration: 0
context:
  - 'docs/concepts/command-lifecycle.md'
  - 'docs/concepts/architecture-overview.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** EventStore persists ordinary command events before finalizing idempotency. ChatBot needs one owner commit for the mutation, exact lifetime result, and canonical audit. Its operation key is tenant- and command-contract-scoped, not aggregate-scoped.

**Approach:** Add an opt-in governed command owner path through EventStore's signed bound workload transport and owner-authorized command gateway. Make one conditional transaction cover the stream append, protected lifetime operation identity and outcome, applicable evidence, and aggregate-scoped audit chain. Prove the path first on a fresh isolated store, then bind explicitly qualified ChatBot commands to the exact candidate.

## Boundaries & Constraints

**Always:** Enforce current authority at ingress, owner commit and replay disclosure. Bind tenant, actor/type, operation, target, normalized input and declared revision or accepted equivalent owner guard. Retain the original origin, correlation and metadata. Origin is provenance, not replay equivalence. The owner derives UTC, audit sequence, predecessor digest, and exact outcome. Stream event count, backend revision and domain concurrency revision are distinct. Protect evidence and receipt for the governed record's lifetime. Keep publication, audit projections and status downstream of the authoritative transaction.

**Never:** Use an ordinary command path, public caller marker, delegated trusted-effect flow, cache/checkpoint, or separate audit write as substitute. No raw actor writes, dual-write migration, deployment, dependency pins, CiCd changes, nested submodules, or implied owner/Security approval. Unqualified commands still refuse before creating authoritative state.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|
| First write | Current enrolled operation and exact evidence | One fenced commit of everything, then eligible for publication | Otherwise refuse safely |
| Concurrent writers | Same key across different streams, same revision, or stale predecessor | Only one winner for the contested identity or predecessor | Typed conflict, no second append |
| Replay | Same intent after lost acknowledgement, restart or ordinary receipt expiry | Original outcome, read-only and currently authorized | No disclosure for unauthorized reads, no blind retry |
| Failure | Missing evidence, unsupported path, or transaction fault | No partial receipt, audit, append or publication | Refuse or reconcile the exact unknown outcome |

</frozen-after-approval>

## Code Map

- `src/Hexalith.EventStore/{Controllers/CommandsController.cs,Pipeline/OwnerCommandRefusalBehavior.cs}` authenticate/authorize and refuse before handler dispatch. `src/Hexalith.EventStore.Server/Pipeline/SubmitCommandHandler.cs` handles separate ordinary admission and advisory writes. Preserve defaults for other domains.
- `src/Hexalith.EventStore.Server/Actors/AggregateActor.cs` saves event batches before publication and later terminal state. `Events/EventPersister.cs` stages events. Reuse envelope/protection and publication logic without the split commit. SDK admission currently returns appendable rejection events, not no-write owner refusals.
- `src/Hexalith.EventStore.Server/Security/DaprGuardedStateTransaction.cs` demonstrates qualified same-tenant CAS plus receipt, without claiming support for existing actor streams. `Commands/IdempotencyKeyProtector.cs` demonstrates protected tenant/key derivation. The separate admission directory and retention window cannot serve as the governed receipt.

## Tasks & Acceptance

**Execution:**

- [ ] `src/Hexalith.EventStore.Contracts/Commands/`, gateway controller and handler above — bind exact operation and evidence into authenticated workload submit and read-only receipt lookup. Deny missing, stale or mismatched bindings and invalid domain outcomes without fallback.
- [ ] `src/Hexalith.EventStore.Server/{Actors,Events,Security}/` — use a qualified tenant-partition transaction backend to commit the operation index/receipt and stream tail together, including first-write and revision comparison. Integrate authoritative stream reads, publication recovery, and read-only receipt replay with that same backend. Cover receipt/audit storage in owner protection, retention and authorized erasure. Refuse an unqualified topology or writer cohort.
- [ ] `tests/Hexalith.EventStore.Server.Tests/Actors/` and `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/{Commands,Events}/` — assert stored end state across provider contention, cross-target reuse, component failures, lost acknowledgement, restart, and duplicate/predecessor conflicts. Use existing PostgreSQL C1 qualification and Redis refusal tests as references. Run ordinary-path refusal and replay regressions.

**Acceptance Criteria:**

- Given an authorized enrolled command and qualified backend, when the owner commits or receives an exact replay, then the stream, audit and lifetime receipt agree and there is no second effect.
- Given an alternate ingress, missing authority, or a stale owner fence, when submission or receipt lookup occurs, then there is no authoritative write or unauthorized disclosure.

## Implementation Notes

- Added separate signed governed submit and read-only receipt actions. The gateway holds the exact catalog route lease and validates the workload assertion, action, actor and tenant bindings, freshness, and evidence. The owner rechecks phase authority and has no ordinary fallback. Configured domains are also refused before ordinary handler dispatch and at legacy actor write entrances. The owned SDK transport does not retry an unknown governed request.
- The disposable PostgreSQL candidate uses a preprovisioned tenant fence, expected ETags, a protected tenant/contract operation locator, an authoritative stream head, sealed event/receipt/evidence/audit records, and a durable publication queue. Authoritative actor reads and publication recover from those records. Authorized aggregate erasure checks retention/hold policy and deletes the sealed live records while preserving consumed-key tombstones. No runtime seeding, default enrollment, dependency pin change, or ChatBot binding was added.
- Remaining qualification covers the independently reviewed raw-writer perimeter and exclusive deployment cohort, ownership and revocation of the durable fence, retained protection-key custody and backup erasure, and production limits. The disposable profile uses one publisher and caps per-aggregate history at 128 commits/8 MiB. No production, Security, Platform, or ChatBot cutover approval is implied.
- The 2026-12-03 unchanged ChatBot main run belongs to the coordinating lane, not this worktree. It passed four SDK byte-identity checks and the direct-owner refusal probe, then encountered Memories register-tenant HTTP 503. Leave that gate and all tracked dependency pins unchanged.

## Spec Change Log

## Review Triage Log

## Design Notes

Reuse the guarded-state CAS pattern, not its unrelated deletion authority. Put the protected operation index and all affected stream/audit/outbox cells in the same tenant transaction. Do not treat raw Dapr actor-state Redis as CAS: the existing 4.5 result demonstrates a missing conflict signal. The candidate must prove a supported provider and exclusively authorized write path, with no legacy or raw writer to the opted-in stream.

## Verification

- `run-with-temp dotnet build <affected-project> -c Release -p:UseHexalithProjectReferences=false -m:1` — no warnings/errors. Run individual Server and LiveSidecar hosts with no skips.
- Validate a disposable candidate package and matching owner host before ChatBot cutover. Retain both unchanged ChatBot positive gates and its fail-closed tests. No production enablement or tracked dependency change in this owner step.

### Local candidate evidence

- Baseline is `6e2a5d7d58376b16e53928497c42666bbafdf023`. The 50 changed source/test paths and their concatenated content hashes have manifest SHA-256 `7daff7a5aa03dbd95fd9dcc615cf7116bb0650302e481e6b0de7576215cbb441`. Release builds used `run-with-temp dotnet build <project> -c Release -p:UseHexalithProjectReferences=false -m:1`. The Server and LiveSidecar project builds completed with zero warnings and errors.
- Ran the built Server host directly with `-class '*GovernedCommandIsolationTests' -class '*EventStoreAuthorizationRegistrationTests' -class '*IdempotencyAdmissionActorTests' -class '*NativeDispatchDiagnosticsTests' -class '*LegacyTechnicalInvocationCompatibilityTests' -class '*DevelopmentGatewayAdminMetadataTests'`. All 77 passed with no skips, including unknown HTTP outcome without automatic resend and catalog cases rerun from unchanged output. Log SHA-256 `8943c508a4fa8ee8d75b9fb5f1053c5c95756699142c0ba9886a56b652cc8566`.
- Packed seven disposable `5.8.0-a13.3` packages with `dotnet pack --no-build -c Release -p:UseHexalithProjectReferences=false` from the exact local candidate build. A clean separate `PackageReference` probe restored and ran, and all seven packaged DLLs matched the exercised owner host byte-for-byte. The matching LiveSidecar host ran `-class '*GovernedCommandOwnerLiveTests' -class '*GovernedCommandGatewayLiveTests' -class '*OwnerCommandRefusalLiveSidecarTests'`. All 12 passed with no skips. Log SHA-256 `7f81d0b25508c436d5eddf73ddd423446bd3291b814f82c26a60988906e1d832`.
- Candidate package SHA-256: Gateway `5848e545fe7a7979f9354815ed871b4df0b188aad3e11fefa5f67d55a4682a1b`, Server `e0eced5a82544bc0da24b2dfb579968c13a1aff3ea127342483204de49ca0a3b`. This was a disposable local feed, not a published or externally approved release.
- The first full Server host was not green. It ran 8,921 cases with 135 failures and 25 pre-existing skips, including stale loaded/on-disk SDK mismatches during overlapping rebuild, a published Tenants package fixture identity mismatch, and the tracked-fixture secret scan. The same secret scan also failed against an exact clean disposable baseline checkout with the same 16 path/line reports. The scanner, fixture, runtime lock, and audit gates were not changed.
- The initial full LiveSidecar run without the locked catalog tools was superseded and stopped after runtime-lock failures. The full retry used `tools/prepare-route-catalog-tools.py` and the lock-verified Dapr runtime/CLI. It was stopped gracefully at a 12-minute overall bound while the unrelated 10,000-event named-projection recovery case was active. xUnit reported 165 cases, four existing process-only skips, and one actor `context canceled` failure after the stop. No failures were reported before cancellation. The pinned run is incomplete, not a green full-suite gate. Its processes and temporary workspace were removed. Log SHA-256 `395064812c9e14d33f602f6c25b337a0f938fd75ff484bfef6a10b1ed02d2a5a`.
