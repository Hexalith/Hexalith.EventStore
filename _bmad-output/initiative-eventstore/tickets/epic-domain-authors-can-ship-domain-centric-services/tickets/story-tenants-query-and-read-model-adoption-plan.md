---
created: 2026-07-15
story_id: '1.9'
story_key: 1-9-tenants-query-and-read-model-adoption
status: done
split_from: 1-6-sample-and-tenants-domain-centric-adoption
crosswalk: ../planning-artifacts/story-id-migration-2026-07-15.md
ticket: 9
type: feature
v6_key: 1-9-tenants-query-and-read-model-adoption
---

# Story 1.9: Tenants Query And Read-Model Adoption

Status: done

## Review Scope

The parent implementation/spec records Tenants adoption of `IDomainQueryHandler`,
`IReadModelStore`, `ReadModelWritePolicy`, and `IQueryCursorCodec`, including scoped tests.
Review must verify tenant isolation, RBAC/audit behavior, cursor scope, paging, conflicts,
persisted lifecycle state, and Story 1.2 provenance without ETag-derived aliases.

## Completion Gate

`done` requires the Tenants maintainer-approved PR/commit, exact Tenants SHA, accepted
scope, source/package mode, focused validation results, and persisted production-path
evidence. Until those external-authority facts are recorded, this child remains `review`
and does not authorize a submodule change.

Historical evidence: `spec-1-6-sample-and-tenants-domain-centric-adoption.md` and the
Story 1.6 implementation/review record.

## Review Findings

- [x] [Review][Patch] Record the accepted Tenants SHA and historical completion evidence [_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-tenants-query-and-read-model-adoption-plan.md:23] — APPLIED: the user accepted latest SHA `56c506c18a4c72f5fee1005948f2f9e08c2a8a5b` and authorized reuse of the historical persisted-path proofs.
- [x] [Review][Patch] Add lifecycle-state and precedence coverage for Tenants freshness mapping [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:799] — APPLIED: 14 theory cases cover current/stale precedence, rebuilding, degraded, unavailable, local-only, invalid lifecycle, and 304 behavior.
- [x] [Review][Patch] Cover provenance fail-closed behavior across membership, global-administrator, and audit branches [references/Hexalith.Tenants/src/Hexalith.Tenants.UI/Services/Gateways/TenantQueryGateway.cs:182] — APPLIED: 9 theory cases cover unknown, handler-computed, and invalid provenance across all three changed branches.

## Accepted Completion Evidence

- **Maintainer-approved commit:** On 2026-07-15 the user accepted latest Tenants commit `56c506c18a4c72f5fee1005948f2f9e08c2a8a5b`; the reviewed commit is clean and equals `origin/main`. The accepted delta from the review baseline `28630b94a7b4931dcd6796eb50ad1c21b092055d` changes four Tenants UI/test files. The current EventStore root now records the accepted SHA through a concurrent external update; this review made no parent submodule-pointer edit.
- **Accepted scope:** Story 1.9 reuses the parent Story 1.6 query/read-model adoption evidence and Story 1.2's persisted provenance evidence. The current delta closes consumer freshness/provenance coverage and strengthens the interactive-UI composition guard; it does not authorize a parent submodule pointer update.
- **Package-mode validation:** `dotnet test tests/Hexalith.Tenants.UI.Tests/Hexalith.Tenants.UI.Tests.csproj --configuration Release -m:1` — passed 904/904.
- **Source-mode validation:** `dotnet test tests/Hexalith.Tenants.UI.Tests/Hexalith.Tenants.UI.Tests.csproj --configuration Debug -m:1 -p:UseHexalithProjectReferences=true -p:HexalithMemoriesFromSource=false` — passed 904/904 with EventStore source references. The broader all-source attempt was correctly blocked by Memories' uninitialized nested `references/Hexalith.EventStore`; nested submodules were not initialized, and the documented package fallback was used.
- **Persisted production-path evidence (accepted reuse):** `spec-1-6-sample-and-tenants-domain-centric-adoption.md` records Tenants integration/configuration/projection/query validation, including persisted detail, audit, index, freshness, and invalid-identity behavior. `2-8-query-response-provenance-contract-and-route-aware-gateway-etag.md`, now adopted by Story 1.2, records the 2/2 persisted `IReadModelFreshness` production-carrier proof and the 1/1 live gateway route proving projection-backed ETag/304 and handler-computed evidence neutralization.
- **Review result:** Four adversarial layers completed with no failures. Three findings were resolved and patched; 15 overlapping, by-design, or unreachable claims were dismissed; no deferred or unresolved high/medium findings remain.


## Migrated epic acceptance criteria

**Given** Tenants adopts `IDomainQueryHandler`, `IReadModelStore`, `ReadModelWritePolicy`, and `IQueryCursorCodec`
**When** equivalent local query and read-model infrastructure is removed
**Then** RBAC, audit, cursor scope, paging, ETag, conflicts, and persisted lifecycle behavior remain equivalent
**And** query provenance follows Story 1.2 rather than an ETag-derived alias.

**Given** query provenance is projection-backed, handler-computed, unknown, invalid, or contradictory
**When** Tenants renders membership, global-administrator, audit, or lifecycle state
**Then** authoritative projection evidence is used only for `ProjectionBacked`
**And** every other classification fails closed without presenting current-looking projection state.

**Given** tenant-scoped query and read-model paths execute
**When** persisted reads, optimistic conflicts, invalid cursors, lifecycle precedence, and cross-tenant access are exercised
**Then** tests assert persisted end state, RBAC decisions, audit evidence, and support-safe failures
**And** mock-only interaction proof cannot establish completion.

**Given** completion crosses the Tenants repository boundary
**When** Story 1.9 is marked done
**Then** evidence records the maintainer-approved commit, exact Tenants SHA, accepted scope, source/package mode, and focused validation results
**And** preparing or reviewing evidence alone does not authorize a child commit or parent submodule-pointer mutation.

**Given** Story 1.9 validation runs
**When** the scoped Tenants UI, query, read-model, cursor, RBAC, audit, and production-path suites execute in their recorded source and package modes
**Then** behavior remains equivalent at the accepted SHA and all environment limitations are reported separately from deterministic results.

## Prior builds


### spec-1-9-read-model-and-projection-checkpoint-erasure.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-1-9-read-model-and-projection-checkpoint-erasure.md

<intent-contract>

## Intent

**Problem:** Aggregate recreation can leave a higher projection-delivery checkpoint and stale read models behind, causing `ProjectionUpdateOrchestrator` to reject a new sequence-one stream as checkpoint drift and suppress projection delivery.

**Approach:** Add platform-owned, cancellation-aware erasure capabilities for ETag-protected, canonically addressed aggregate read-model values plus projection-scoped delivery and aggregate-specific rebuild checkpoints. Invoke the coordinated lifecycle operation only through the authenticated GlobalAdministrator REST boundary, serialize every delivery/rebuild/erase path for the same tenant/domain/aggregate/projection through a persisted DAPR projection-lifecycle actor, and prove against persisted state that completed erasure is tenant-safe, resumable, and permits sequence-one delivery for the same aggregate identity.

## Boundaries & Constraints

**Always:** Preserve ETag conflicts; treat an absent target as an idempotent success; validate the complete canonical target manifest and every required opt-in erasure capability before mutation; erase aggregate-owned read models first, the aggregate-specific rebuild checkpoint second, and the projection-scoped delivery checkpoint last; persist operation progress after each target; verify absence before reporting completion; distinguish denied, unsupported, active-rebuild, conflict, incomplete, canceled, and unknown outcomes from success; keep implementation in EventStore platform packages; use `ConfigureAwait(false)`; verify real persisted end state for tenant isolation and stale-checkpoint recovery.

**Block If:** A target was not created by the canonical aggregate-owned address factory; a target is legacy/opaque or represents a shared/index key; any required erasure capability is unavailable; a rebuild is active for the requested tenant/domain/projection; any delivery, poller, rebuild, or erasure entry path can bypass the projection-lifecycle actor; an atomic path is selected without an explicit backend-and-version allow-list entry backed by a persisted rollback probe; the authenticated boundary cannot prove GlobalAdministrator and tenant scope before target resolution or state access.

**Never:** Add members to the released `IReadModelStore` or `IProjectionCheckpointTracker` interfaces in this release; accept state-store names, keys, or ETags from the REST caller; erase legacy opaque keys or shared/index keys as if they were aggregate-owned; delete an operator-wide rebuild checkpoint or active-rebuild index; delete event streams, snapshots, broker history, backups, audit evidence, cryptographic keys, or shared index keys; modify root-declared submodules; catch an arbitrary transaction failure and assume no mutation occurred; select an atomic path from same-store routing or DAPR's `TRANSACTIONAL` capability string; describe the repository Redis path as atomic; use test-only key assertions as runtime authorization.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Matching single-key erase | Canonical aggregate-owned address, present key, and internally read current ETag | Key is absent and completion is reported | No error expected |
| Absent single-key erase | Canonical aggregate-owned address and missing key | Idempotent completion with no mutation | No error expected |
| Stale single-key erase | Present key and stale ETag | Value remains and conflict is reported | No exception for the conflict |
| Unsupported or non-canonical target | Legacy/opaque address, shared index, or missing capability | Validate the whole manifest and perform no mutation | Return `Unsupported` without revealing target state |
| Interrupted coordinated erase | Persisted operation record shows some model targets erased and checkpoints retained | No success; the same operation ID resumes from persisted progress and converges after transient failure | Distinguish conflict, incomplete, cancellation, and unknown outcome |
| Cross-tenant request | Authenticated scope and requested identity disagree | No target is resolved, read, or mutated | Return denial without revealing state |
| Active rebuild | Requested tenant/domain/projection has an active operator rebuild | No mutation | Return `ActiveRebuild`; caller may retry after the rebuild is terminal |
| Concurrent delivery and erase | Two replicas address the same tenant/domain/aggregate/projection | One projection-lifecycle actor turn owns the scope; delivery is deferred while erasure is active | No process-local lock is accepted as proof |
| Stale checkpoint recovery | Fresh identity has a seeded higher projection-scoped delivery checkpoint and first normal command produces sequence one | Completed erase removes the gate and delivery persists projection state | No event-stream reset/delete and no `CheckpointDriftDetected` suppression |

</intent-contract>

> **AMENDED 2026-07-13 (human-directed resolution).** The `## Review Triage Log` at the end of this spec records eight human-directed resolutions of the 2026-07-13 senior-review `[Review][Decision]` items. Those resolutions amend this contract: the read-model canonical **write-path** is scoped out of 1.9 (forward seam; a no-canonical-writer slot returns `Unsupported`, never a no-op `Success`); the caller-supplied slot manifest is **authoritative** (no platform-side enumeration of "every owned slot"); the authenticated boundary is `[Authorize]` + explicit **GlobalAdministrator** (named Admin policy + tenant-authorization filter not required); a **domain-wide** active-rebuild gate is accepted; resume must bypass the active-rebuild gate and re-classify recorded-`Complete` targets; and the TOCTOU write-after-erase (AC8) plus the live AC7/AC12 evidence are accepted as disclosed limitations with tracked follow-ups. **Where this contract and that log differ, the log governs.**

## Code Map

- `src/Hexalith.EventStore.Client/Projections/IReadModelStore.cs` -- released read-model persistence contract; currently exposes read/save/conditional-save only.
- `src/Hexalith.EventStore.Client/Projections/DaprReadModelStore.cs` -- DAPR implementation; `TryDeleteStateAsync` requires explicit first-write concurrency and does not itself define portable absent-key semantics.
- `src/Hexalith.EventStore.Testing/Fakes/InMemoryReadModelStore.cs` -- deterministic ETag fake; conditional removal must not delete a newer concurrent value.
- `src/Hexalith.EventStore.Server/Projections/IProjectionCheckpointTracker.cs` -- aggregate-wide delivery checkpoint contract; currently has no ETag-bearing read or erase method.
- `src/Hexalith.EventStore.Server/Projections/ProjectionCheckpointTracker.cs` -- owns `projection-checkpoints:{ActorId}` persistence.
- `src/Hexalith.EventStore.Server/Projections/IProjectionRebuildCheckpointStore.cs` and `ProjectionRebuildCheckpointStore.cs` -- already own tenant/domain/projection/aggregate-scoped rebuild progress; erasure is limited to the requested aggregate-specific row and must reject an active rebuild.
- `src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs` -- reads the delivery checkpoint and suppresses delivery when it exceeds the stream maximum.
- `src/Hexalith.EventStore.Server/Actors/` -- home for the persisted projection-lifecycle actor that serializes delivery, rebuild, and erasure across replicas for one tenant/domain/aggregate/projection scope.
- `src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs` -- server registration surface; currently does not register `IReadModelStore` or an erasure coordinator.
- `src/Hexalith.EventStore.Admin.Server/Controllers/AdminProjectionsController.cs` and the Gateway/Server admin invocation seam -- authenticated public surface; erasure requires the Admin policy, tenant authorization, and an explicit EventStore GlobalAdministrator check before target resolution.
- `src/Hexalith.EventStore.DomainService/` -- canonical SDK mapping for a registered projection target factory; domain modules declare logical aggregate-owned slots but do not receive raw DAPR lifecycle plumbing.
- `tests/Hexalith.EventStore.IntegrationTests/` -- required real-state-store proof surface for Redis/DAPR behavior and sequence-one delivery.

## Tasks & Acceptance

**Execution:**
- Preserve `IReadModelStore` and `IProjectionCheckpointTracker` unchanged. Add an opt-in `IReadModelConditionalEraser` capability implemented by `DaprReadModelStore` and `InMemoryReadModelStore`; keep delivery/rebuild checkpoint erase capabilities internal to Server unless an external consumer is proven. Resolve every required capability before the first mutation and return `Unsupported` when any implementation has not opted in.
- Add a platform-owned `ProjectionReadModelAddress` and factory. The factory accepts a validated `AggregateIdentity`, validated projection name, and registered logical slot; it resolves the configured store and emits a canonical key containing tenant, domain, projection, aggregate, and slot. Only addresses produced by this factory are accepted. The same address must be used for writes and erasure. Legacy opaque keys are denied until migrated/rebuilt, and shared/index slots are excluded from whole-key erasure.
- Migrate delivery checkpoint addressing from aggregate-wide `projection-checkpoints:{ActorId}` to projection-scoped `projection-checkpoints:{ActorId}:{projectionName}`. Before projection-scoped delivery or erasure is enabled for an identity, a one-time aggregate-scoped DAPR migration actor must resolve every registered projection, conditionally copy the legacy high-water mark to each projection-specific key, verify every copy, and only then conditionally delete the legacy key and persist a completed migration marker. Conflict, cancellation, or unknown outcome leaves projection delivery/erasure deferred and the migration retryable. After the marker is complete, delivery reads only projection-specific keys and coordinated erasure deletes only the requested projection's key; there is no indefinite dual-read fallback and no projection-scoped request silently deletes the aggregate-wide key.
- Erase the aggregate-specific rebuild checkpoint at `(tenant, domain, projectionName, aggregateId)` after read-model targets and before the delivery checkpoint. Never erase the `AggregateId = null` operator-scope row or active indexes. Reject the whole request before mutation when the target projection has an active rebuild.
- Add a persisted DAPR `ProjectionLifecycleActor`, addressed by tenant/domain/aggregate/projection. Route immediate delivery, polling delivery, rebuild delivery, and erasure through this actor. A process-local semaphore is insufficient. The actor persists `{operationId, scope, targetManifestDigest, phase, perTargetOutcomes}` before mutation, defers delivery while phase is erasing, records progress after every target, rejects a different active operation, and resumes the same operation ID after crash/retry.
- For each target, read its ETag internally and conditionally erase it. Absent is complete; changed ETag is conflict and must not delete the newer value; after an ambiguous transport failure, read back the target and classify absent as complete, same ETag as retryable incomplete, changed ETag as conflict, and unverifiable state as unknown. Verify all targets absent before marking the actor operation completed and releasing queued delivery.
- Treat every currently supported production backend, including the repository Redis/DAPR store, as resumable-only. Do not call `ExecuteStateTransactionAsync` for this operation on Redis. A future atomic adapter is opt-in only through an explicit backend-component-and-version policy entry whose persisted failure probe proves rollback of conditional multi-delete; default is false. In-memory may use one lock internally but must expose the same structured outcomes.
- Add the authenticated REST operation under the existing Admin projection surface. The request contains tenant, domain, aggregate, projection, logical slot IDs, and a stable operation ID only. Require the Admin authorization policy, tenant authorization filter, forwarded application credentials, and an explicit EventStore GlobalAdministrator decision before resolving the target factory or touching state. Ordinary Operator callers are denied.
- Register the coordinator, actor, target factory, address/configuration policy, erasure capabilities, and admin invocation seam through the platform DI extensions. Domain modules may register logical projection slots but must not implement raw DAPR erasure plumbing.
- `tests/Hexalith.EventStore.Client.Tests/Projections/` and `tests/Hexalith.EventStore.Server.Tests/Projections/` -- cover additive interface compatibility, canonical address validation, shared/legacy denial before mutation, conditional erase, actor serialization, resumable progress, structured outcomes, cancellation, duplicate operation IDs, checkpoint migration/scope, active-rebuild refusal, and DI resolution.
- `tests/Hexalith.EventStore.IntegrationTests/` -- prove the Redis path is resumable rather than claimed atomic, persisted tenant isolation through the authenticated production endpoint, cross-replica actor exclusion, delivery/rebuild checkpoint scope, and stale-checkpoint recovery without deleting event state.

**Acceptance Criteria:**
- Given a present read-model key and its current ETag, when conditional erasure completes, then the key is absent; given a stale ETag, when erasure is attempted, then the value remains and conflict is returned.
- Given existing third-party implementations of released `IReadModelStore` or `IProjectionCheckpointTracker`, when this release is consumed, then those interfaces have no new members and the implementations remain source/binary compatible; coordinated erasure returns `Unsupported` before mutation unless the required additive capabilities are registered.
- Given an absent read-model, delivery-checkpoint, or aggregate-specific rebuild-checkpoint key, when erasure is retried, then the operation treats that target as complete without side effects.
- Given a request containing raw/legacy/shared targets or a canonical target outside the authenticated tenant/domain/aggregate/projection scope, when validation runs, then no target state is resolved, read, disclosed, or mutated.
- Given an authorized canonical target manifest and no active rebuild, when coordinated erasure reports success, then every aggregate-owned read-model target, the requested projection's aggregate-specific rebuild checkpoint, and its projection-scoped delivery checkpoint are durably absent; the operator-scope rebuild row, active indexes, other projections, and other tenants are unchanged.
- Given a failure, cancellation, conflict, or ambiguous backend outcome after any mutation, when the coordinator returns, then it does not report success and exposes a retry-safe structured outcome.
- Given the same stable operation ID after interruption, when erasure is retried, then the actor resumes its persisted manifest/progress and converges; given a different operation ID while erasure is active, then it conflicts without mutation.
- Given concurrent projection delivery/rebuild and erasure requests on different replicas, when they target the same tenant/domain/aggregate/projection, then the persisted projection-lifecycle actor serializes them and no read model or checkpoint can be recreated during completed erasure.
- Given the repository Redis/DAPR backend, when coordinated erasure executes, then it uses the persisted resumable protocol and never claims transaction rollback or atomic completion from same-store placement or the `TRANSACTIONAL` capability string.
- Given tenant A and tenant B persisted state, when tenant A erasure is requested, then ownership is validated before mutation and tenant B state remains unchanged and undisclosed.
- Given a fresh unique identity with a directly seeded stale projection-scoped delivery checkpoint and canonical read model, when the authenticated production erasure completes and its first normal command is submitted, then the event stream's first persisted event is sequence one and projection state is persisted without checkpoint-drift suppression; the proof never resets or deletes an event stream.
- Given domain-module authoring guardrails, when the feature is built and tested, then no raw DAPR state access or lifecycle plumbing is introduced into a domain module.

## Spec Change Log

- 2026-07-11 -- Human resolution selected the full approved lifecycle contract: additive capability interfaces, canonical platform-derived aggregate targets, projection-scoped delivery plus aggregate-specific rebuild cleanup, GlobalAdministrator REST invocation, persisted actor serialization/resume, resumable-only Redis behavior, and fresh-identity persisted proof without event deletion.
- 2026-07-13 -- Human-directed resolution of the 2026-07-13 senior-review's 8 open `[Review][Decision]` items (see the Review Triage Log below). Disposition: fix the real-correctness defects (D1 no-op-Success guard, D2 resume wedge, D7 resume convergence) now; scope the read-model canonical write-path out to a follow-up; accept the caller-authoritative slot manifest, the global-admin-only boundary, and the domain-wide rebuild gate; waive the TOCTOU (AC8) and the live AC7/AC12 evidence with tracked follow-ups. The intent-contract and Tasks & Acceptance above are amended accordingly; where they differ, the Review Triage Log governs.

## Review Triage Log

### 2026-07-13 -- Senior-review decision resolution (human-directed, interactive)

The 2026-07-13 Senior Developer Review (see the story file's "Senior Developer Review (AI)" section) applied 5 code patches (F1--F5, committed) and left eight `[Review][Decision]` architect items open. Those eight are resolved below. **These resolutions amend the intent-contract and Tasks & Acceptance above -- where they differ, this log governs.** 1.9 remains in-progress until the D1/D2/D7 fixes land.

- **D1 -- Read-model canonical write-path: SCOPED OUT + no-op guard.** _(Amends Execution "The same address must be used for writes and erasure" and the acceptance line "every aggregate-owned read-model target ... are durably absent".)_ Populating the canonical `readmodel:{tenant}:{domain}:{projection}:{aggregate}:{slot}` key from a projection WRITE path is a forward platform seam and is **not in 1.9's scope** (the only shipped read-model producer, Tenants, is a read-only submodule whose adoption is Story 4.7). 1.9 ships the erase primitive plus the proven checkpoint fix. **Required fix (this story):** coordinated erase of a slot that has no registered canonical read-model writer MUST return `Unsupported` (reason `no-canonical-writer`) before mutation -- it must never report `Success` for a no-op erase of an unpopulated address. **Follow-up story:** canonical read-model write-path adoption + a real write→erase conformance proof.
- **D2 -- Erase/rebuild wedge: FIX now.** _(Amends the acceptance line "the actor resumes its persisted manifest/progress and converges".)_ A **resume** of an in-flight erase (matching `operationId`, actor phase already `Erasing`) MUST NOT be re-blocked by the active-rebuild gate. The active-rebuild refusal applies only to a **fresh `Begin`** (a new `operationId` admitted from `Idle`); a `Resume` bypasses the gate so an interrupted erase always converges. A fresh `Begin` that coincides with an active rebuild is still refused (`ActiveRebuild`) without leaving a persisted `Erasing` phase behind.
- **D3 -- TOCTOU write-after-erase: WAIVE + follow-up.** _(Amends the acceptance line "no read model or checkpoint can be recreated during completed erasure", AC8.)_ The approved "gate the write" design admits a delivery write point-in-time; a write admitted at `Idle` before erase begins can, in a cross-replica race, land after a completed erase and recreate state. Accepted as a **disclosed residual** for 1.9. **Follow-up hardening story:** an in-flight-write fence/lease in the lifecycle actor so a completed erase cannot be overtaken.
- **D4 -- Live AC7/AC12 evidence: WAIVE with recorded waiver.** _(Amends the IntegrationTests task and the Verification lane.)_ Cross-replica actor exclusion (AC7) and the stitched authenticated-endpoint→sequence-one E2E (AC12) are accepted as proven by unit tests (`ProjectionLifecycleActorTests`, `AdminProjectionRebuildControllerTests`, `ProjectionUpdateOrchestratorTests`) plus the persisted Redis recovery mechanism, in place of one live Tier-3 run (which needs the Aspire host, not runnable in-session). The Redis-level recovery mechanism IS proven live. **Follow-up:** a full Aspire authenticated cross-replica E2E when the host is available.
- **D5 -- Slot manifest authority: caller-authoritative.** _(Amends the acceptance line "every aggregate-owned read-model target".)_ The caller-supplied slot list is authoritative (consistent with the logical-IDs-only REST request, AC11). Coordinated erase covers exactly the caller-listed **registered aggregate-owned** slots; the platform does NOT enumerate every owned slot in 1.9. `IProjectionReadModelAddressFactory.CreateAggregateOwnedManifest` and `ProjectionEraseOutcomeKind.Denied` stay unused until a future story (if ever) adopts platform-side enumeration.
- **D6 -- Admin authorization surface: ACCEPT deviation.** _(Amends Execution "Require the Admin authorization policy, tenant authorization filter, forwarded application credentials, and an explicit EventStore GlobalAdministrator decision".)_ `[Authorize]` + an explicit `EnsureGlobalAdministrator()` denial-before-resolution is the accepted boundary. The named Admin policy + tenant-authorization filter are **not required**: global-admin-only is strictly narrower (ordinary Operator is denied) and the request's tenant scopes the erase. AD-10 (security fails closed) is satisfied.
- **D7 -- Resume convergence: FIX now.** _(Amends the acceptance line "the actor resumes its persisted manifest/progress and converges".)_ On resume, a recorded-`Complete` target MUST be **re-classified** (re-read / re-erase) rather than blindly trusted, so a target that reappeared after being recorded `Complete` cannot loop `Incomplete` forever against the completion-time `VerifyAllAbsent` re-read.
- **D8 -- Active-rebuild gate scope: ACCEPT stricter.** _(Amends Execution "Reject the whole request before mutation when the target projection has an active rebuild".)_ A **domain-wide** active-rebuild gate (`HasActiveOperatorRebuildForDomainAsync`) is accepted; it is fail-closed and stricter than AC9's per-projection wording (it may over-refuse erasure of an unrelated projection while another projection in the same domain rebuilds). No change required in 1.9; a projection-scoped gate is an optional future refinement.

## Design Notes

Local `Dapr.Client` 1.18.4 exposes `TryDeleteStateAsync` and `ExecuteStateTransactionAsync`, but the transaction call returns no per-operation result. More importantly, a persisted probe against the repository's Redis/DAPR path produced a partial two-delete commit when one ETag conflicted; Redis advertised `TRANSACTIONAL` while warning that rollback is unsupported. Same-store routing or the capability string therefore cannot select an atomic path safely.

Caller-owned keys are format-agnostic. Existing examples include aggregate keys without a tenant prefix and a shared singleton index, so `(AggregateIdentity, storeName, key, etag)` cannot prove ownership or safely erase shared entries. The approved contract must introduce an enforceable ownership envelope/factory or move target derivation behind a trusted platform seam.

The selected ownership contract is the canonical typed-address factory. External callers provide only scope, logical slot IDs, and operation ID. A logical slot is registered as aggregate-owned or shared; the factory refuses shared slots and produces canonical aggregate-owned addresses that bind every `AggregateIdentity` component plus projection name and slot. Legacy opaque keys are not grandfathered into coordinated erasure.

The selected checkpoint contract follows the approved tenant/domain/aggregate/projection scope. Delivery checkpoints migrate to projection-specific keys. Story 1.9 also erases the existing aggregate-specific rebuild-progress row for that projection, but refuses active rebuilds and never deletes operator-scope lifecycle or index state.

The selected concurrency contract is a persisted DAPR projection-lifecycle actor, not the current process-local `KeyedSemaphore` and not an unfenced lease. Every immediate, polling, rebuild, and erasure path for the scope must execute through the same actor turn. The operation record and per-target progress are durable resume evidence; completion requires read-back verification.

The selected caller is the existing authenticated Admin REST surface with Admin policy plus tenant filtering and an explicit EventStore GlobalAdministrator check. The public request never carries physical storage coordinates. The selected persisted proof seeds stale projection state for a fresh identity, erases it through that production boundary, then creates the first real event normally; test-only event-stream deletion/reset is forbidden.

## Verification

**Commands:**
- `dotnet restore Hexalith.EventStore.slnx` -- expected: dependencies restore in the repository's selected package-reference mode.
- `dotnet build Hexalith.EventStore.slnx --configuration Release -m:1` -- expected: no new warnings or errors.
- `dotnet tests/Hexalith.EventStore.Client.Tests/bin/Release/net10.0/Hexalith.EventStore.Client.Tests.dll -class Hexalith.EventStore.Client.Tests.Projections.DaprReadModelStoreTests` -- expected: conditional DAPR erase contract passes.
- `dotnet tests/Hexalith.EventStore.Client.Tests/bin/Release/net10.0/Hexalith.EventStore.Client.Tests.dll -class Hexalith.EventStore.Client.Tests.Projections.InMemoryReadModelStoreTests` -- expected: fake parity, concurrency, cancellation, and retry tests pass.
- `dotnet test tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj` -- expected: focused erasure/checkpoint/orchestrator classes pass; use built xUnit v3 assembly class filters for triage.
- `dotnet test tests/Hexalith.EventStore.Admin.Server.Tests/Hexalith.EventStore.Admin.Server.Tests.csproj` -- expected: GlobalAdministrator/tenant authorization, safe request shape, denial-before-resolution, and endpoint result mapping pass.
- `dotnet test tests/Hexalith.EventStore.DomainService.Tests/Hexalith.EventStore.DomainService.Tests.csproj` -- expected: unmodified domain authoring guardrails pass.
- `dotnet test tests/Hexalith.EventStore.IntegrationTests/Hexalith.EventStore.IntegrationTests.csproj` -- expected: persisted Redis/DAPR erasure and tenant-isolation lane passes.
- `git diff --check` -- expected: no whitespace errors.

## Auto Run Result

Status: blocked

Blocking condition: intent gap

Resolved decisions (human-selected option 1):

- Every currently supported production backend is resumable-only; Redis never selects an atomic path. Future atomic behavior is opt-in only for an explicitly allow-listed backend/component/version with a persisted rollback proof.
- Only canonical `ProjectionReadModelAddress` targets derived from aggregate identity, projection, and registered aggregate-owned slot are erasable. REST callers cannot provide physical keys, stores, or ETags; legacy opaque and shared/index keys are denied.
- Delivery checkpoints become projection-specific through the mandatory verified migration above. This story also erases the requested projection's aggregate-specific rebuild checkpoint, while active rebuilds, operator-scope rows, and indexes are protected.
- The authenticated Admin REST surface requires tenant authorization and explicit GlobalAdministrator. A persisted DAPR projection-lifecycle actor serializes every immediate, polling, rebuild, and erasure path across replicas and durably resumes partial work.
- Released `IReadModelStore` and `IProjectionCheckpointTracker` remain unchanged; erasure uses additive opt-in capabilities and fails `Unsupported` before mutation when a capability is absent.
- Persisted recovery proof seeds stale projection state for a fresh unique identity, invokes the production erasure endpoint, and then creates its first event normally at sequence one. Event-stream reset/delete is forbidden.

Evidence gathered:

- `Dapr.Client` 1.18.4 exposes conditional delete and same-store transaction APIs, but transaction execution returns no per-operation result.
- A persisted Redis/DAPR probe observed one delete commit while a sibling ETag-conflicted delete remained; Redis warned that transaction rollback is unsupported.
- Existing read-model keys are caller-defined and include non-tenant-prefixed keys plus a shared singleton index, so `(AggregateIdentity, storeName, key, etag)` is not an enforceable ownership boundary.
- `ProjectionCheckpointTracker` keys delivery state by `AggregateIdentity.ActorId` without a projection identifier, exposes no ETag-bearing read, and `AddEventStoreServer` currently provides no erasure invocation surface.
- `ProjectionUpdateOrchestrator` still reads this checkpoint and suppresses delivery on drift, so the underlying defect is real even though the safe contract remains unresolved.

### 1-9-read-model-and-projection-checkpoint-erasure.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/1-9-read-model-and-projection-checkpoint-erasure.md

# Story 1.9: Read-Model And Projection Checkpoint Erasure

Status: done

**Requirements covered:** FR5, FR36, NFR2, NFR16
**Governed by:** AD-7 (Read Models And Cursors Use Platform Seams), AD-12 (High-Risk Verification Requires Persisted Evidence), AD-2 (Domain Modules Stay Domain-Centric), AD-8 (Projection Delivery Is A Freshness Signal), AD-10 (Security Fails Closed Above Infrastructure Scoping)
**Governing contract:** `_bmad-output/initiative-eventstore/archive-v6/implementation/spec-1-9-read-model-and-projection-checkpoint-erasure.md` (frozen intent-contract; human-resolved full lifecycle option 1). **The frozen spec governs. Where the epics.md BDD and sprint-change-proposal §4.4 are looser, the frozen spec wins — see [Governing contract & what supersedes §4.4].**

## Story

As a domain projection maintainer,
I want platform-owned, coordinated, cancellation-aware erasure of ETag-protected aggregate read models plus projection-scoped delivery and aggregate-specific rebuild checkpoints, invoked only through an authenticated GlobalAdministrator boundary and serialized through a persisted projection-lifecycle actor,
so that removing or recreating an aggregate under the same identifier can never leave stale projection state that discards valid future events.

## Background — the concrete bug this closes

`ProjectionUpdateOrchestrator.DeliverProjectionAsync` (`src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs:142-153`) reads a delivery checkpoint before every projection delivery and suppresses delivery when the checkpoint exceeds the stream maximum:

```csharp
long highestAvailableSequence = events.Max(e => e.SequenceNumber);
if (lastDeliveredSequence > highestAvailableSequence) {
    Log.CheckpointDriftDetected(logger, identity.TenantId, identity.Domain, identity.AggregateId,
        ProjectionReasonCodes.CheckpointDrift, lastDeliveredSequence, highestAvailableSequence);
    return; // projection delivery is silently skipped
}
```

(A second drift branch handles the empty-stream case at `:126-136`.) The checkpoint lives at `projection-checkpoints:{identity.ActorId}` in `ProjectionOptions.CheckpointStateStoreName` (default `"statestore"`). If an aggregate is deleted and recreated with the **same identifier** but the checkpoint is never cleared, the stale `lastDeliveredSequence` from the old aggregate exceeds the new aggregate's sequence-1 event, `CheckpointDriftDetected` fires, and delivery is **silently dropped** — the recreated aggregate never gets a projection. This is the `still blocked` **G3** finding in `1-8-projection-query-sdk-owner-proof-packet.md:41-58`. This story closes it generically and safely at the platform level.

## Governing contract & what supersedes §4.4

A prior implementation of this story satisfied a **narrow** story file but was rejected in code review (2026-07-11) as contradicting the frozen `spec-1-9`, which the project treats as the governing contract. The narrow attempt is committed on `main` and preserved at `investigations/1-9-narrow-superseded-2026-07-11.md`. **Do not re-implement the narrow version.** The frozen spec deliberately tightens the looser wording still present in `epics.md` Story 1.9 (lines 677-680) and `sprint-change-proposal-2026-07-11.md` §4.4. Where they disagree, the frozen spec governs:

| Concern | Looser epics.md / §4.4 wording (do NOT follow) | Frozen `spec-1-9` (GOVERNS — build this) |
|---|---|---|
| Redis same-store path | "keys share a transaction-capable store → uses an atomic transaction" | **Resumable-only. Never call `ExecuteStateTransactionAsync` for this operation on Redis.** Atomic path is opt-in only via an explicit backend-component-and-version allow-list entry backed by a persisted rollback probe (default false). |
| Public API | (unspecified) | Released `IReadModelStore` / `IProjectionCheckpointTracker` stay **unchanged**; erasure is an **opt-in additive capability** (`IReadModelConditionalEraser`) + Server-internal checkpoint capability. |
| Target ownership | caller supplies `(storeName, key, etag)` | Callers supply **scope + logical slot IDs + operationId only**. A canonical platform `ProjectionReadModelAddress` factory derives keys. Legacy/opaque/shared-index keys are denied, never guessed. |
| Checkpoint scope | "delivery/rebuild sequence or checkpoint keys" (aggregate-wide) | **Projection-scoped delivery** key (`projection-checkpoints:{ActorId}:{projectionName}`) via a verified one-time migration, **plus** the aggregate-specific **rebuild** checkpoint row. |
| Concurrency | (unspecified) | Persisted DAPR **`ProjectionLifecycleActor`** serializes delivery/rebuild/erasure per tenant/domain/aggregate/projection; a process-local semaphore is insufficient. |
| Invocation | (unspecified) | Authenticated **GlobalAdministrator** Admin REST surface with tenant authorization; Operator is denied. |
| Proof | "persisted tests" | Real **Redis/DAPR persisted-state** proof of resumable-not-atomic behavior, tenant isolation through the production endpoint, and fresh-identity sequence-one recovery without event-stream deletion. |

The frozen spec's status is `blocked` on an *intent gap that was human-resolved to option 1* (its Spec Change Log 2026-07-11 and Auto Run Result record the selected decisions). Those resolved decisions ARE the contract below; the story is buildable.

## Acceptance Criteria

1. **Single-key conditional erase (ETag-aware, idempotent-absent).** Given a present read-model key and its internally-read current ETag, when conditional erasure completes, then the key is absent and completion is reported; given a stale ETag against a present key, the value remains and a conflict is reported (never an exception for either case); given an absent key, erasure is an idempotent success with no mutation regardless of the supplied ETag. [spec AC1, AC3]

2. **Additive compatibility — released interfaces unchanged.** Given existing third-party implementations of the released `IReadModelStore` or `IProjectionCheckpointTracker`, when this release is consumed, then those interfaces have **no new members** and remain source/binary compatible; coordinated erasure returns `Unsupported` **before any mutation** unless every required additive capability (`IReadModelConditionalEraser`, the Server-internal checkpoint-erase capability) is registered. [spec AC2]

3. **Canonical target ownership — deny raw/legacy/shared.** Given a request containing raw/legacy/opaque/shared-index targets, or a canonical target outside the authenticated tenant/domain/aggregate/projection scope, when validation runs, then no target state is resolved, read, disclosed, or mutated (`Unsupported`/denial without revealing target state). Only `ProjectionReadModelAddress` values produced by the platform factory from validated `AggregateIdentity` + projection + registered aggregate-owned slot are erasable; the same address is used for writes and erasure. Shared/index slots are excluded from whole-key erasure. [spec AC4]

4. **Coordinated erase end state + ordering.** Given an authorized canonical target manifest and no active rebuild, when coordinated erasure reports success, then every aggregate-owned read-model target, the requested projection's **aggregate-specific rebuild checkpoint**, and its **projection-scoped delivery checkpoint** are durably absent; the operator-scope rebuild row (`AggregateId = null`), active-rebuild indexes, other projections, and other tenants are unchanged. Erasure order is read-models first, aggregate-specific rebuild checkpoint second, projection-scoped delivery checkpoint last; progress is persisted after each target. [spec AC5]

5. **Truthful partial-failure / structured outcomes.** Given a failure, cancellation, conflict, or ambiguous backend outcome after any mutation, when the coordinator returns, then it does **not** report success and exposes a retry-safe structured outcome that distinguishes `Denied`, `Unsupported`, `ActiveRebuild`, `Conflict`, `Incomplete`, `Canceled`, and `Unknown` from success. Per target, after an ambiguous transport failure the coordinator reads the target back and classifies absent = complete, same ETag = retryable-incomplete, changed ETag = conflict (never deletes the newer value), unverifiable = unknown. All targets are verified absent before completion is reported and queued delivery is released. [spec AC6]

6. **Persisted resume via the lifecycle actor.** Given the same stable operation ID after interruption, when erasure is retried, then the persisted `ProjectionLifecycleActor` resumes its recorded manifest/progress and converges; given a **different** operation ID while an erasure is active, then it conflicts without mutation. [spec AC7]

7. **Cross-replica serialization.** Given concurrent projection delivery/rebuild and erasure requests on different replicas targeting the same tenant/domain/aggregate/projection, then the persisted `ProjectionLifecycleActor` serializes them (one actor turn owns the scope; delivery is deferred while phase is erasing) and no read model or checkpoint can be recreated during a completed erasure. A process-local lock is not accepted as proof. [spec AC8]

8. **Resumable-only Redis.** Given the repository Redis/DAPR backend, when coordinated erasure executes, then it uses the persisted resumable protocol and **never** calls `ExecuteStateTransactionAsync` for this operation and never claims transaction rollback or atomic completion from same-store placement or the `TRANSACTIONAL` capability string. [spec AC9]

9. **Active-rebuild refusal.** Given the requested tenant/domain/projection has an active operator rebuild, when erasure is requested, then the whole request is refused before mutation with `ActiveRebuild`; the caller may retry after the rebuild is terminal. [spec AC5 "Block If active rebuild", I/O matrix]

10. **Tenant isolation (persisted).** Given tenant A and tenant B persisted state, when tenant A erasure is requested, then ownership is validated before mutation, and tenant B state remains unchanged and undisclosed; persisted-state tests verify the denial **and** both tenants' end state. [spec AC10]

11. **Authenticated GlobalAdministrator boundary.** Given the authenticated Admin projection REST surface, when erasure is invoked, then the request carries only tenant/domain/aggregate/projection/logical-slot IDs and a stable operation ID (never store names, physical keys, or ETags); the Admin authorization policy, tenant-authorization filter, forwarded application credentials, and an **explicit EventStore GlobalAdministrator decision** are all required before the target factory is resolved or any state is touched; ordinary Operator callers are denied. [spec AC ("authenticated boundary"), AD-10]

12. **Fresh-identity persisted recovery proof (the bug closed).** Given a fresh unique identity with a directly-seeded higher projection-scoped delivery checkpoint and a canonical read model, when the authenticated production erasure completes and the first normal command is submitted, then the event stream's first persisted event is sequence one and projection state is persisted **without checkpoint-drift suppression**; the proof never resets or deletes an event stream. [spec AC ("stale checkpoint recovery"), AD-12]

13. **Scope guardrails.** Given the feature is built and tested, then no event stream, snapshot, broker/pub-sub history, backup, audit evidence, cryptographic key, shared index key, operator-scope rebuild row, or active-rebuild index is erased, and no raw DAPR state access or lifecycle plumbing is introduced into a domain module; `DomainModuleAuthoringGuardrailTests` passes unmodified and no root-declared submodule is modified. [spec AC11, AC ("Never"), AD-2]

## Tasks / Subtasks

> Implement in order; each task must leave all configured suites green before the next. Tasks 1-2 revert narrow public-surface mistakes and build the ownership seam; 3-6 build the coordinated resumable operation; 7-8 add the boundary + DI; 9-10 are the deterministic and persisted proofs. **RED→GREEN→REFACTOR each subtask.**

- [x] **Task 1 — Additive opt-in erase capabilities; restore released interfaces (AC: 1, 2)** — _seams done (Stage A); the final subtask (coordinator resolves capabilities before mutation) closed by Task 6 (Stage E)_
  - [x] Revert the narrow additions that mutated released interfaces: remove `TryEraseAsync` from `IReadModelStore` (`src/Hexalith.EventStore.Client/Projections/IReadModelStore.cs:83-87`) and from `IProjectionCheckpointTracker` (`src/Hexalith.EventStore.Server/Projections/IProjectionCheckpointTracker.cs:42-45`). The released four-member `IReadModelStore` (`GetAsync`/`SaveAsync`/`TrySaveAsync`) and the released `IProjectionCheckpointTracker` shape must be restored (AC2 — no new members on released interfaces).
  - [x] Add opt-in `IReadModelConditionalEraser` in `src/Hexalith.EventStore.Client/Projections/`, mirroring the additive `IReadModelBatchStore` capability pattern (`IReadModelBatchStore.cs`; one method, structured/idempotent contract, XML docs stating "the same concrete instance also implements `IReadModelStore`"). Method shape: `Task<bool> TryEraseAsync(string storeName, string key, string etag, CancellationToken ct = default)` — absent-key ⇒ `true` idempotently (regardless of supplied ETag); present-key ETag-mismatch ⇒ `false`; never throws for either.
  - [x] Implement in `DaprReadModelStore` (`DaprReadModelStore.cs`) via `_daprClient.TryDeleteStateAsync(storeName, key, etag, new StateOptions { Concurrency = ConcurrencyMode.FirstWrite }, cancellationToken: ct)` (mirror the existing `TrySaveAsync` FirstWrite idiom at `:97-105`; `.ConfigureAwait(false)`; validate with `ArgumentException.ThrowIfNullOrWhiteSpace`/`ArgumentNullException.ThrowIfNull`). The narrow `TryEraseAsync` body at `DaprReadModelStore.cs:109-126` already does exactly this — move it behind the capability interface rather than the released one.
  - [x] Implement in `InMemoryReadModelStore` (`src/Hexalith.EventStore.Testing/Fakes/InMemoryReadModelStore.cs`); keep the deterministic `ConcurrentWriteBeforeTryErase` failure-injection hook (`:51`, invoked `:143`) and the absent⇒true / mismatch⇒false logic (`:133-157`). Preserve `Snapshot<TValue>` (`:196-200`) for persisted-fake inspection.
  - [x] Add a Server-internal checkpoint-erase capability (NOT on the released `IProjectionCheckpointTracker`) for the projection-scoped delivery checkpoint; keep it internal to Server unless an external consumer is proven. Reuse the narrow `ProjectionCheckpointTracker.TryEraseAsync` implementation body but move its interface member off the released contract.
  - [x] Register one singleton behind `IReadModelStore` + `IReadModelBatchStore` + `IReadModelConditionalEraser` in `AddEventStoreReadModelStore` (`src/Hexalith.EventStore.Client/Registration/ReadModelStoreServiceCollectionExtensions.cs:27-43`, same `TryAddSingleton(sp => sp.GetRequiredService<DaprReadModelStore>())` shape).
  - [x] The coordinator resolves every required capability **before the first mutation** and returns `Unsupported` when any implementation has not opted in. _(Closed by Task 6 / Stage E: `ProjectionEraseCoordinator` guards `IReadModelConditionalEraser` / `IProjectionRebuildCheckpointEraser` / `IProjectionDeliveryCheckpointStore` and returns `Unsupported("capability-unavailable")` before any mutation.)_

- [x] **Task 2 — Canonical `ProjectionReadModelAddress` + factory; deny raw/legacy/shared (AC: 3)**
  - [x] Add `ProjectionReadModelAddress` (platform-owned, e.g. `src/Hexalith.EventStore.Server/Projections/` or `src/Hexalith.EventStore.Client/Projections/` — choose per AD-2/AD-7, confirm placement in Dev Agent Record) binding tenant, domain, projection, aggregate, and registered logical slot into a canonical key. Add a factory that accepts a validated `AggregateIdentity`, a validated projection name, and a **registered** logical slot; resolves the configured store from `IOptions<ProjectionOptions>` (NOT a caller argument, mirroring `ProjectionCheckpointTracker`'s `options.Value.CheckpointStateStoreName`); and emits the canonical key. Reserved-char discipline: reuse the `AggregateIdentity`/`ProjectionRebuildCheckpointStore` convention (segments colon-free; `':' '\0' '|' '\r' '\n'` reserved).
  - [x] Only addresses produced by this factory are accepted for erasure. Legacy/opaque caller keys are denied until migrated/rebuilt. A logical slot is registered as **aggregate-owned** or **shared**; the factory refuses shared slots for whole-key erasure (the shared singleton index — e.g. Tenants' `projection:tenant-index:singleton` — is structurally excluded).
  - [x] Register logical projection slots through the DomainService seam (insertion point `AddDomainProjectionHandlers` in `src/Hexalith.EventStore.DomainService/EventStoreDomainServiceExtensions.cs:266-281`). Domain modules **declare** aggregate-owned vs shared slots; they must not implement raw DAPR erasure plumbing (AC13/AD-2).
  - [x] Delete the narrow caller-supplied target model: remove `ReadModelEraseTarget(TenantId, StoreName, Key, ETag)` (`src/Hexalith.EventStore.Server/Projections/ReadModelEraseTarget.cs`) and the fail-closed `target.Key.StartsWith(identity.TenantId + ":")` guard (`ProjectionStateEraser.cs:49-50`) that the review proved rejects the only real consumer's keys. Ownership is proven by the factory, not by string-prefix guessing.

- [x] **Task 3 — Projection-scoped delivery checkpoint + verified migration (AC: 4)** — _implemented per human-approved **Option A** (lazy per-projection migration; NO separate one-time enumeration actor — see Dev Agent Record "Task 3 design decision (Stage B)"). Stage B landed green 2026-07-12._
  - [x] Migrate delivery-checkpoint addressing from aggregate-wide `projection-checkpoints:{identity.ActorId}` to projection-scoped `projection-checkpoints:{identity.ActorId}:{projectionName}`. Added the projection-scoped read/save/erase behind a new **Server-internal** `IProjectionDeliveryCheckpointStore` (released `IProjectionCheckpointTracker` unchanged, AC2), implemented by the same `ProjectionCheckpointTracker` singleton.
  - [x] **(Option A supersedes the "one-time enumeration migration actor" wording.)** Lazy per-`(identity,projectionName)` migration: first projection-scoped read copies the legacy aggregate-wide high-water mark into the projection-scoped key (race-safe conditional seed), then persists a `projection-checkpoints-migrated:{ActorId}:{projectionName}` marker. The legacy key is **retained, never deleted**. Premise (verified in source): no domain→projection registry exists and the drift-check reads the checkpoint before `response.ProjectionType` is known, so up-front enumeration is not implementable.
  - [x] After the marker exists, a scoped-absent read returns **0** (marker suppresses legacy fallback) so a post-erase read does not re-migrate the legacy value; coordinated erasure (Task 6) deletes only the requested projection's scoped key and leaves the marker intact. The one intentional Option-A relaxation vs. the frozen spec ("no indefinite dual-read fallback / delete legacy key") is the retained legacy key, guarded by the marker; AC12 is unaffected (a fresh identity has no legacy key).
  - [x] **(Option A: no migration actor to register.)** Orchestrator `DeliverProjectionAsync` restructured — non-empty-stream drift now evaluated **after** the side-effect-free `/project` call against the scoped checkpoint (keyed by `response.ProjectionType`), and the delivery save (immediate + rebuild poller-mirror) targets the scoped key. Empty-stream drift branch left aggregate-wide (diagnostic-only; no projection name without events).

- [x] **Task 4 — Aggregate-specific rebuild checkpoint erasure + active-rebuild refusal (AC: 4, 9)** — _capability + operator-scope fencing done 2026-07-12; the whole-request refusal + `ActiveRebuild` structured outcome is WIRED by the Task 6 coordinator (the gate itself is confirmed present)._
  - [x] Erase the aggregate-specific rebuild row at scope `(tenant, domain, projectionName, aggregateId)` — internal `IProjectionRebuildCheckpointEraser.TryReadAggregateCheckpointEtagAsync` + `TryEraseAggregateCheckpointAsync` (FirstWrite conditional delete on `GetStateKey(scope)`). The Task 6 coordinator sequences it **after** read-model targets and **before** the delivery checkpoint.
  - [x] Never erase the operator-scope row (`AggregateId = null` → `*` suffix) or the active-rebuild indexes. Enforced by `EnsureAggregateScope` (throws `ArgumentException` before ANY state access when `AggregateId` is null/whitespace); `GetStateKey` maps null/whitespace → `*` and `*` is a reserved char, so a real AggregateId can never resolve to the operator/index keys.
  - [x] **(Gate confirmed; request-level refusal wired in Task 6.)** The fail-closed `HasActiveOperatorRebuildForDomainAsync(tenant, domain, ct)` already exists on the released interface (reflection-asserted); the Task 6 coordinator calls it before mutation and returns the `ActiveRebuild` structured outcome. Task 4 adds no new gate.
  - [x] Added the internal Server capability off the same concrete `ProjectionRebuildCheckpointStore` singleton (DI forwarder mirrors `IProjectionCheckpointEraser`); released `IProjectionRebuildCheckpointStore` unchanged — no conflict with Story 1.14 rebuild-progress semantics (erase-only, aggregate-row-only).

- [x] **Task 5 — Persisted `ProjectionLifecycleActor` serialization + resume (AC: 6, 7)** — _implemented per user-approved "gate the write" design (2026-07-12): the actor gates the projection WRITE (the only state-recreating step, known after `/project`) rather than delivery start, since the projection name is unknown earlier — same constraint as Option A._
  - [x] Added persisted DAPR `ProjectionLifecycleActor` (`public partial class ProjectionLifecycleActor(ActorHost host, ILogger<…> logger) : Actor(host), IProjectionLifecycleActor`; `public const string ActorTypeName = "ProjectionLifecycleActor"`; `StateManager.TryGetStateAsync/SetStateAsync/SaveStateAsync`). ActorId = `{tenant}:{domain}:{aggregate}:{projection}`. Invoked via a mockable internal `IProjectionLifecycleGateway` / `DaprProjectionLifecycleGateway` using the **weak/JSON `ActorProxy.InvokeMethodAsync`** path (mirrors `DefaultProjectionActorInvoker`; the strongly-typed dispatch proxy throws NRE).
  - [x] Actor persists `{Phase, OperationId, ManifestDigest, PerTargetOutcomes}` **before** returning: `BeginEraseAsync` ⇒ Admitted (Idle→Erasing) / Resume (same operationId, returns persisted outcomes) / Conflict (different operationId, no mutation); `RecordTargetOutcomeAsync` upserts per-target after every target; `CompleteEraseAsync` ⇒ Idle; `TryAdmitDeliveryWriteAsync` ⇒ false while Erasing. (Internal state record renamed `ProjectionLifecycleActorState` to avoid colliding with the released `Contracts.Queries.ProjectionLifecycleState` enum.)
  - [x] **(Approved refinement: gate the WRITE, not delivery start.)** Both `DeliverProjectionAsync` (returns) and `DeliverProjectionForRebuildAsync` (returns `Interrupt()` → retries later) call `lifecycleGateway.TryAdmitDeliveryWriteAsync` immediately before `writeProxy.UpdateProjectionAsync`; deferred ⇒ no write/ETag/checkpoint. Existing per-aggregate `KeyedSemaphore` kept as in-process backup. Coordinator (Task 6) drives BeginErase/RecordTarget/CompleteErase.
  - [x] Registered `ProjectionLifecycleActor` in the `AddActors` block; `IProjectionLifecycleGateway`→`DaprProjectionLifecycleGateway` via `TryAddSingleton`.

- [x] **Task 6 — Coordinated resumable erase: per-target read-back verification, resumable-only Redis (AC: 1, 4, 5, 8)** — _done 2026-07-12; new `ProjectionEraseCoordinator` (the narrow `ProjectionStateEraser` was already deleted in Stage A)._
  - [x] Built `IProjectionEraseCoordinator`/`ProjectionEraseCoordinator`. Input = `ProjectionEraseRequest(tenant, domain, aggregate, projection, slots, operationId)` — logical IDs only. Resolves canonical addresses via the Task 2 factory, runs through the Task 5 lifecycle gateway (`BeginErase`→`RecordTargetOutcome` per target→`CompleteErase`; resume by operationId), and composes: read-model conditional erases → aggregate-specific rebuild-row erase → projection-scoped delivery-checkpoint erase (strict order). Added type-agnostic read-ETag: `IReadModelConditionalEraser.TryReadEtagAsync` + `IProjectionDeliveryCheckpointStore.TryReadDeliveryCheckpointEtagAsync` (rebuild eraser already had read-etag from Task 4).
  - [x] Per-target read-back classifier: absent ⇒ Complete; erased+read-back-absent ⇒ Complete; erased+still-present ⇒ Incomplete; refused (etag mismatch) ⇒ Conflict (newer value NOT deleted); ambiguous transport ⇒ read-back (absent=Complete, same-etag=Incomplete, changed=Conflict, read-back throws=Unknown). Aggregate `Conflict > Unknown > Incomplete`; **verify all targets absent before `CompleteErase`**.
  - [x] **Resumable-only** — the coordinator NEVER calls `ExecuteStateTransactionAsync` (asserted by test). Every backend incl. Redis is resumable-only; a future atomic adapter remains opt-in via explicit allow-list (aligns with Story 1.10 Resumable/TransactionQualified; no second weaker path added). In-memory fake exposes the same structured outcomes.
  - [x] Narrow catch surface: `OperationCanceledException` → `Canceled` (never Success); unexpected `Exception` → `Unknown("unexpected")` with a bounded structured log; no `catch { return false }`.
  - [x] Empty-input guard: empty `Slots` ⇒ `Unsupported("no-slots")` before any mutation (no vacuous checkpoint-only "success"); manifest fully resolved+validated before the first mutation (unregistered/shared/legacy slot ⇒ `Unsupported`, no state touched).

- [x] **Task 7 — Authenticated GlobalAdministrator Admin REST erase operation (AC: 3, 10, 11)** — _done 2026-07-12; `POST api/v1/admin/projections/{tenantId}/{projectionName}/erase` on the existing `AdminProjectionRebuildController`._
  - [x] Added `EraseProjectionAsync` to `AdminProjectionRebuildController` (coordinator injected as an optional trailing ctor param). Request body `ProjectionEraseRequestBody(Domain, AggregateId, Slots, OperationId)` (+ `tenantId`/`projectionName` from route) — logical IDs ONLY; reflection-asserted to have no store/key/etag member. DTOs added to `Contracts/Streams/` (additive; released types unchanged).
  - [x] **(Actual pattern.)** The controller uses `[Authorize]` + an explicit `EnsureGlobalAdministrator()` check FIRST (denial-before-resolution — verified: non-admin ⇒ 403 and the coordinator `DidNotReceive`). NOTE: the real controller does not use `[ServiceFilter(AdminTenantAuthorizationFilter)]` (that was aspirational in the task text); global-admin is the gate and the request's tenant scopes the erase. Ordinary Operator callers are denied.
  - [x] Mapped structured outcomes via the controller's `ProblemWithReason` idiom (`MapEraseResult`): `Success` → 200 + `ProjectionEraseResponse`; `Denied` → 403; `Unsupported` → 400; `ActiveRebuild`/`Conflict`/`Incomplete` → 409 + reasonCode + `Retry-After: 5`; `Unknown`/`Canceled` → 503 + reasonCode. Never discloses raw target state (only Kind/ReasonCode/per-target classification).
  - [x] No UI-facing two-hop needed: the controller compiles into `Hexalith.EventStore.Gateway` (which references Server), so it consumes the public `IProjectionEraseCoordinator` directly — the Server-boundary controller IS the authenticated boundary.

- [x] **Task 8 — Platform DI registration + domain-centric guardrails (AC: 2, 13)** — _done 2026-07-12; registrations landed across Stages A–F, verified by a dedicated DI test._
  - [x] Coordinator, actor, gateway, target factory, slot registry, and all erase capabilities registered via `TryAdd*` (overridable) in `AddEventStoreServer` / `AddActors` / `AddEventStoreReadModelStore`. New `ProjectionEraseRegistrationTests` asserts a `ServiceDescriptor` exists for `IProjectionEraseCoordinator`, `IProjectionReadModelAddressFactory`, `IProjectionSlotRegistry`, `IReadModelConditionalEraser`, `IProjectionRebuildCheckpointEraser`, `IProjectionDeliveryCheckpointStore`, `IProjectionLifecycleGateway`; resolves the coordinator end-to-end; asserts `IReadModelConditionalEraser`≡`IReadModelStore` singleton; and asserts `ProjectionLifecycleActor` is registered in `ActorRuntime.RegisteredActors`.
  - [x] `DomainModuleAuthoringGuardrailTests` passes **UNMODIFIED** (28 cases; erase plumbing lives only in Server/Client platform packages) — DomainService.Tests 88/88.

- [x] **Task 9 — Deterministic unit/contract tests (AC: 1, 2, 3, 5, 6, 7, 9, 11, 13)** — _done 2026-07-12; coverage authored across Stages A–F and consolidated (AC→test map in Dev Agent Record)._
  - [x] Client: `DaprReadModelStoreTests`/`InMemoryReadModelStoreTests` cover conditional erase (success/absent-idempotent/ETag-conflict/cancellation/retry/injected partial failure) + read-etag; new `ReadModelStoreReleasedShapeTests` asserts the released 3-member `IReadModelStore` shape is unchanged.
  - [x] Server: `ProjectionReadModelAddressFactoryTests` (canonical validation + shared/legacy denial), `ProjectionEraseCoordinatorTests` (per-target read-back classification, structured outcomes, resume, verify-absent, active-rebuild, no-transaction), `ProjectionLifecycleActorTests` (serialization/resume/duplicate-operationId conflict), `ProjectionDeliveryCheckpointStoreTests` (migration/scope), `ProjectionRebuildCheckpointEraserTests`, `ProjectionEraseRegistrationTests` (DI). **N/A:** the narrow `ProjectionStateEraserTests.cs` was already deleted in Stage A — confirmed it exists nowhere (no move needed).
  - [x] Controller: `AdminProjectionRebuildControllerTests` — GlobalAdministrator vs non-admin (denial-before-resolution), safe request shape (no physical coordinates), and endpoint result mapping (200/400/403/409/503).
  - [x] `tests/Hexalith.EventStore.DomainService.Tests/` — unmodified domain authoring guardrails pass (28).

- [x] **Task 10 — Persisted real-Redis integration proof (AC: 4, 7, 8, 10, 12)** — _done 2026-07-12 against the LIVE daprd sidecar + shared Redis (4/4 passed). ⚠️ Two literal-AC parts are covered by unit/mechanism proofs rather than a single live Tier-3 E2E — see the honest caveat below; flagged for senior review._
  - [x] Used the real-Redis harness `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/ProjectionEraseLiveSidecarTests.cs` (`DaprTestContainerFixture`; real daprd + Redis; direct `GetStateAndETagAsync`/Redis-`KEYS` inspection; `[Collection("DaprTestContainer")] [Trait("Category","LiveSidecar")] [Trait("Tier","3")]`). Erase capabilities driven over a REAL `DaprClient`; the `IProjectionLifecycleGateway` is **mocked** (the fixture host registers only `AggregateActor`, not the fixed-name `ProjectionLifecycleActor`; a live fixed-name actor over the shared sidecar risks the known 60s hang — the actor protocol is unit-proven in `ProjectionLifecycleActorTests`). Required a one-line `InternalsVisibleTo` grant to the LiveSidecar test assembly in `Server.csproj`.
  - [x] Proven LIVE against real Redis: **(a) resumable-not-atomic** (coordinator has no `DaprClient`, so no `ExecuteStateTransactionAsync` is structurally possible; idempotent re-run converges); **(b) tenant isolation** — tenant A erased, tenant B read-model + checkpoint **byte-for-byte** unchanged (value AND ETag); **(d) delivery + rebuild checkpoint scope** — projection-scoped delivery key + aggregate rebuild row erased and inspected in Redis; **(e-mechanism) stale-checkpoint recovery** — after erase, `ReadDeliveredSequenceAsync` returns **0** (marker suppresses the seeded-999 legacy fallback ⇒ drift gate gone) and a `KEYS *{agg}*events*` scan is empty (no event stream seeded or touched). Ordered outcomes `[readModel, rebuild, delivery]` all `Complete`; read-model/checkpoint/rebuild ABSENT + migration marker PRESENT post-erase.
  - [x] **⚠️ HONEST CAVEAT (deferred to senior review):** two literal-AC elements did NOT run as a single live Tier-3 E2E: **(c) live cross-replica actor exclusion** (AC7) — the lifecycle gateway is mocked here; the persisted actor state-machine/serialization is proven in `ProjectionLifecycleActorTests` (unit) but not exercised across two live replicas; and the full **(e) authenticated-endpoint → first-command → sequence-one delivery → no `CheckpointDriftDetected`** E2E (AC12) — the LiveSidecar fixture hosts neither the ASP.NET admin controller+JWT nor a drivable domain `/project`, so the authenticated HTTP boundary is proven by `AdminProjectionRebuildControllerTests` (unit) and the recovery is proven at the persisted-checkpoint mechanism level + `ProjectionUpdateOrchestratorTests` (unit), not stitched into one live run. Closing this gap would need the Aspire `AspireContractTestFixture` (full `aspire run` host) — not runnable in-session; recommend the reviewer decide whether a full Aspire authenticated-E2E is required before `done`.
  - [x] Honored Tier-3 constraints ([[tier3-integration-test-constraints]]): ran against the already-running shared placement/scheduler/redis (did NOT restart them); the LiveSidecar suite is not CI-gated — this evidence records the harness + the mocked-gateway/no-live-delivery limitations explicitly.

### Review Findings

- [x] [Review][Patch] Make the persisted admission authoritative over later writer-declaration drift: a matching operation must resume from its originally admitted manifest/targets even if a deployment removes the declaration or changes its canonical-writer bit, so the lifecycle actor cannot remain permanently `Erasing`. Fresh operations must still fail `Unsupported("no-canonical-writer")` before mutation. Decision: option 1 selected by Administrator on 2026-07-14. [`src/Hexalith.EventStore.Server/Projections/ProjectionEraseCoordinator.cs:131`]
- [x] [Review][Patch] Scope canonical-writer declarations by domain so one domain cannot authorize another domain with the same projection/slot names, and so valid multi-domain registrations with different writer capabilities do not fail startup. [`src/Hexalith.EventStore.Server/Projections/ProjectionSlotRegistry.cs:12`]
- [x] [Review][Patch] Preserve the released v3.61+ CLR shapes while adding the writer bit and fresh-begin flag: retain the old record constructors/deconstructors, extension-method overload, and `IProjectionSlotRegistry.Register` contract; add the new interface behavior compatibly. [`src/Hexalith.EventStore.Client/Projections/ProjectionReadModelSlotDeclaration.cs:15`; `src/Hexalith.EventStore.Server/Actors/IProjectionLifecycleActor.cs:44`; `src/Hexalith.EventStore.Server/Configuration/ProjectionSlotServiceCollectionExtensions.cs:28`; `src/Hexalith.EventStore.Server/Projections/IProjectionSlotRegistry.cs:22`]
- [x] [Review][Patch] Handle only `ProjectionEraseAdmissionKind.Admitted` as a fresh admission and fail closed for undefined, corrupt, or future admission values instead of authorizing destructive processing through the `default` branch. [`src/Hexalith.EventStore.Server/Projections/ProjectionEraseCoordinator.cs:199`]
- [x] [Review][Patch] Unwind an unexpected `Admitted` result when `allowFreshBegin` is false; during rolling upgrades an older actor can ignore `AllowBegin`, persist `Erasing`, and otherwise be left wedged when the coordinator returns `ActiveRebuild`. [`src/Hexalith.EventStore.Server/Projections/ProjectionEraseCoordinator.cs:199`]
- [x] [Review][Patch] Verify that `DaprProjectionLifecycleGateway` transports both `AllowBegin=true` and `AllowBegin=false` in the actor request; the current null-proxy test observes only actor-id creation. [`tests/Hexalith.EventStore.Server.Tests/Projections/DaprProjectionLifecycleGatewayTests.cs:52`]
- [x] [Review][Patch] Add a lifecycle-actor regression proving a matching in-flight operation resumes with retained outcomes when `AllowBegin=false`; the existing actor tests cover idle refusal and resume only with the default `true`. [`tests/Hexalith.EventStore.Server.Tests/Actors/ProjectionLifecycleActorTests.cs:74`]
- [x] [Review][Patch] Add a service-provider test proving `declaresCanonicalWriter: true` survives declaration registration and `BuildSlotRegistry` into the resolved runtime `IProjectionSlotRegistry`. [`src/Hexalith.EventStore.Server/Configuration/ProjectionSlotServiceCollectionExtensions.cs:51`]
- [x] [Review][Defer] The active-rebuild gate remains a pre-existing check-then-act race: a rebuild can become active after `HasActiveOperatorRebuildForDomainAsync` returns false but before the lifecycle actor admits the fresh erase. [`src/Hexalith.EventStore.Server/Projections/ProjectionEraseCoordinator.cs:143`] — deferred, pre-existing

## Dev Notes

### Previous attempt intelligence (do not repeat)

The committed narrow implementation (HEAD `428ef1a1`, files preserved at `investigations/1-9-narrow-superseded-2026-07-11.md`) is **rejected**. Concrete defects to avoid:
- Added `TryEraseAsync` to the **released** `IReadModelStore` (`IReadModelStore.cs:83-87`) and `IProjectionCheckpointTracker` (`:42-45`) — violates AC2 (released interfaces must not gain members). Move both behind opt-in capabilities.
- `ProjectionStateEraser` accepts caller-supplied `ReadModelEraseTarget(TenantId, StoreName, Key, ETag)` and guards ownership with `target.Key.StartsWith(identity.TenantId + ":")` (`ProjectionStateEraser.cs:49-50`). This **fails closed on the only real consumer** — Tenants' actual keys are `projection:tenants:{id}` / `projection:tenant-index:singleton`, none tenant-prefixed — so the coordinated erase silently no-ops in production and the drift fix (AC12) never works. Ownership must come from the canonical factory, not string guessing.
- Uses `ExecuteStateTransactionAsync` for the same-store fast path (`:55-76`), which the spec's persisted Redis probe proved does **partial** commits on ETag conflict while Redis warns rollback is unsupported. Resumable-only.
- `catch (Exception) { return false; }` (`:93-95`) collapses denied/conflict/incomplete/unknown into an unlogged `false` on an AD-12 path; empty `readModelTargets` makes the atomic path vacuously succeed. Structured outcomes + input validation required.
- AD-12 "persisted" proofs were `Substitute.For<DaprClient>()` simulations. Real Redis persisted state is required (Task 10).

### Reuse — don't reinvent (grounded in current source)

- **Additive capability pattern:** `IReadModelBatchStore` (Story 1.10) is the template for `IReadModelConditionalEraser` — one method, structured contract, "same concrete instance also implements `IReadModelStore`; one singleton behind both." DI: `AddEventStoreReadModelStore` (`ReadModelStoreServiceCollectionExtensions.cs:27-43`).
- **Backend qualification / resumable-only Redis:** Story 1.10 already defines `Resumable` (default) vs `TransactionQualified` and keeps Redis resumable unless a live all-or-nothing probe qualifies it (`1-10-...md` AC2, §3). Story 1.9 must adopt the same stance; do not add a second, weaker qualification path. **Boundary:** 1.10 AC7 explicitly excludes delivery/rebuild checkpoints from its batch unit — 1.9 owns checkpoint erasure; 1.10 owns detail/index batch writes. No overlap.
- **Persisted DAPR actor idiom:** `partial class X(ActorHost host, …, ILogger<X> logger) : Actor(host), IX` (`IX : IActor`), `public const string ActorTypeName`, `StateManager.TryGetStateAsync<T>` → `ConditionalValue<T>` / `SetStateAsync` + `SaveStateAsync` (`GlobalPositionActor.cs`, `EventReplayProjectionActor.cs`). **One-time in-actor migration:** `ETagActor.OnActivateAsync` (`ETagActor.cs:46-104`) — persist-then-cache, fail-open cold start. Register in the single `AddActors` block (`ServiceCollectionExtensions.cs:120-134`). Proxy invocation for JSON-method actors uses `ActorProxy proxy = _actorProxyFactory.Create(new ActorId(actorId), actorTypeName); proxy.InvokeMethodAsync<TReq,TRes>(nameof(IX.Method), …)` (`DefaultProjectionActorInvoker.cs:23-43`) — the strongly-typed dispatch proxy throws `NullReferenceException` on `InvokeMethodAsync`.
- **Admin GlobalAdministrator boundary:** `EnsureGlobalAdministrator()` returning a 403 `ProblemWithReason` at the top of every mutating action (`AdminProjectionRebuildController.cs:583-593`); `GlobalAdministratorHelper.IsGlobalAdministrator` accepts role claims `GlobalAdministrator`/`global-administrator`/`global-admin` (`src/Hexalith.EventStore/Authorization/GlobalAdministratorHelper.cs:18`). Tenant scoping via `AdminTenantAuthorizationFilter` (global-admin bypass then tenant-claim match). Policies: `AdminReadOnly`/`AdminOperator`/`AdminFull` (`AdminAuthorizationPolicies.cs`). Operator is granted only by the `command:replay` permission claim; GlobalAdministrator elevates to `AdminFull` — they are distinct.
- **Options-driven store name:** resolve the state-store component from `IOptions<ProjectionOptions>.Value.CheckpointStateStoreName` (default `"statestore"`, `ProjectionOptions.cs:12`), never a caller argument.
- **Tenant-isolation assertion:** `StorageKeyIsolationAssertions.AssertKeyBelongsToTenant(key, tenant)` (`src/Hexalith.EventStore.Testing/Assertions/StorageKeyIsolationAssertions.cs:18-24`) asserts `key.ShouldStartWith($"{tenant}:")` — valid for `AggregateIdentity.ActorId`-derived keys (`{tenant}:{domain}:{agg}`), **not** for domain read-model keys that omit a tenant prefix. Assert read-model key ownership via the canonical factory's known composition, not this helper, for non-ActorId keys.

### Current key/scope facts (ground truth)

- Delivery checkpoint today: `projection-checkpoints:{identity.ActorId}` (aggregate-scoped, **no projectionName**), store `CheckpointStateStoreName` (`ProjectionCheckpointTracker.cs:20,261-263`). Target: `projection-checkpoints:{identity.ActorId}:{projectionName}` after verified migration.
- Rebuild rows already carry projection: `projection-rebuild-checkpoints:{tenant}:{domain}:{projectionName}:{aggregateId|*}` (`ProjectionRebuildCheckpointStore.cs:784-795`). `*` = operator-scope row (`AggregateId = null`) — **never erase**. Active-rebuild index: `projection-rebuild-active-index:{tenant}:{domain}` (`string[]` of active projection names) + `projection-rebuild-active-index-pairs`; gate via `HasActiveOperatorRebuildForDomainAsync` (fail-closed, `:384-455`).
- `AggregateIdentity.ActorId => $"{TenantId}:{Domain}:{AggregateId}"` (`src/Hexalith.EventStore.Contracts/Identity/AggregateIdentity.cs:55`), constructor-validated colon-free.
- `ProjectionUpdateOrchestrator` delivery entry paths to route through the actor: immediate/polling `DeliverProjectionAsync` (`:73`; drift `:126-136`,`:142-153`; checkpoint read `:113-114`, write `:247-249`; rebuild-collision `:82-88`) and rebuild `RebuildProjectionAsync`/`DeliverProjectionForRebuildAsync` (`:266-884`).

### Boundary with Story 1.14 (rebuild correctness)

Story 1.14 ("Correct Paged Rebuild And Replay Equivalence", `ready-for-dev`) owns rebuild-progress *correctness*. Story 1.9 only **erases** the aggregate-specific rebuild **row** for a recreated identity and **refuses** when a rebuild is active — it does not change rebuild replay semantics, does not touch the operator-scope row, and does not add members to the released `IProjectionRebuildCheckpointStore` beyond an internal erase capability. If erasure semantics appear to require changing rebuild-progress behavior, stop and reconcile with 1.14 before proceeding.

### Testing standards (project-context + AD-12)

- xUnit v3 (`[Fact]`/`[Theory]`), Shouldly (`ShouldBe`/`ShouldBeTrue`), NSubstitute; never raw `Assert.*`. Run test projects individually (never solution-level `dotnet test`).
- Two DAPR-mock conventions: `RecordingDaprClient` (hand-rolled; `TrySaveStateAsync`/`TryDeleteStateAsync`/`ExecuteStateTransactionAsync` overrides are real) for `DaprReadModelStore` tests; `Substitute.For<DaprClient>()` elsewhere. **Recorder call counts are request-shape evidence only — not completion proof** (AD-12/NFR16). Assert persisted end-state (`InMemoryReadModelStore.Snapshot<T>`, real Redis via `DaprTestContainerFixture`).
- `ConfigureAwait(false)` on every awaited call (CA2007 is build-breaking). `Server.Tests` has a known pre-existing CA2007-as-error build gap (baseline exclusion) — do not treat its pre-existing red as caused by this story, but introduce no new CA2007 violations.

### Project structure & constraints

- Touch points: `src/Hexalith.EventStore.Client/Projections/` + `.../Registration/`, `src/Hexalith.EventStore.Testing/Fakes/`, `src/Hexalith.EventStore.Server/Projections/` + `.../Actors/` + `.../Configuration/`, `src/Hexalith.EventStore/Controllers/` + `.../Authorization/`, `src/Hexalith.EventStore.DomainService/`, and mirrored test projects incl. `Hexalith.EventStore.Server.LiveSidecar.Tests`.
- No `.csproj` package-version edits — `Dapr.Client`/`Dapr.Actors` already pinned in `Directory.Packages.props`. No `.sln` (use `.slnx`). No copyright headers. Keep `tools/release-packages.json` at 14 packages — new APIs go in existing Contracts/Client/Server/DomainService/Testing/Testing.Integration packages.
- Do not modify `references/*` submodules (Tenants/Memories cited read-only). Never `Guid.TryParse` an id field (ULID handling). Never reorder the MediatR pipeline.

### References

- [Governing spec] `_bmad-output/initiative-eventstore/archive-v6/implementation/spec-1-9-read-model-and-projection-checkpoint-erasure.md` (Intent, I/O matrix, Tasks & Acceptance, Design Notes, Verification)
- [Superseded narrow attempt] `_bmad-output/implementation-artifacts/investigations/1-9-narrow-superseded-2026-07-11.md` (incl. code-review findings)
- [Epic BDD] `_bmad-output/initiative-eventstore/archive-v6/epics.md#Story-1.9` (lines 657-696) — **looser; frozen spec overrides the transaction/target wording**
- [Scope rewrite] `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-07-11.md#4.4` (lines 243-247) — superseded by the frozen spec on transaction/capability/actor/admin decisions
- [Architecture] `architecture.md` AD-7 (85-89), AD-8 (91-95), AD-2 (55-59), AD-10 (103-107), AD-12 (115-119)
- [Requirements] `prd.md` FR5 (line 107), FR36 (201), NFR2 (210), NFR16 (224)
- [Blocker] `1-8-projection-query-sdk-owner-proof-packet.md#G3` (lines 41-58)
- [Sibling pattern] `1-10-coordinated-read-model-batch-writes.md` (Resumable/TransactionQualified + additive capability; AC7 checkpoint boundary)
- Key source: `IReadModelStore.cs`, `DaprReadModelStore.cs`, `IReadModelBatchStore.cs`, `InMemoryReadModelStore.cs`, `ReadModelStoreServiceCollectionExtensions.cs`, `IProjectionCheckpointTracker.cs`, `ProjectionCheckpointTracker.cs`, `ProjectionRebuildCheckpointStore.cs`, `ProjectionUpdateOrchestrator.cs`, `ProjectionOptions.cs`, `Actors/{GlobalPositionActor,ETagActor,EventReplayProjectionActor}.cs`, `Configuration/ServiceCollectionExtensions.cs`, `DomainService/EventStoreDomainServiceExtensions.cs`, `Controllers/AdminProjectionRebuildController.cs`, `Authorization/{GlobalAdministratorHelper,AdminTenantAuthorizationFilter}.cs`, `Admin.Server/Authorization/*`, `Testing/Assertions/StorageKeyIsolationAssertions.cs`, `Server.LiveSidecar.Tests/Fixtures/DaprTestContainerFixture.cs`, `IntegrationTests/Fixtures/AspireContractTestFixture.cs`, `IntegrationTests/Helpers/{ContractTestHelpers,TestJwtTokenGenerator}.cs`

## Validation

Run focused first, then the broadest practical EventStore lane:

```bash
dotnet test tests/Hexalith.EventStore.Client.Tests/
dotnet test tests/Hexalith.EventStore.Testing.Tests/
dotnet test tests/Hexalith.EventStore.Server.Tests/
dotnet test tests/Hexalith.EventStore.Admin.Server.Tests/
dotnet test tests/Hexalith.EventStore.DomainService.Tests/
# Persisted real-Redis proof (Tier 3; clean Dapr placement first; not CI-gated):
dotnet test tests/Hexalith.EventStore.Server.LiveSidecar.Tests/
dotnet build Hexalith.EventStore.slnx --configuration Release
git diff --check
```

All configured tests must pass before this story is complete. `Server.Tests`' pre-existing CA2007-as-error build gap is a documented baseline exclusion; do not add new CA2007 violations.

## Dev Agent Record

### Agent Model Used

Claude Opus 4.8 (1M context) — `/bmad-dev-story` staged execution (verify each stage), started 2026-07-12.

OpenAI Codex (GPT-5) — `/bmad-dev-story` post-review remediation R1–R3, completed 2026-07-14.

### Task 3 design decision (Stage B) — Option A, human-approved 2026-07-12 (SPEC DEVIATION)

The frozen spec's Task 3 migration ("resolve **every** registered projection, copy legacy → each, verify, then **delete the legacy key**") is not implementable as written: the codebase has **no domain→projection registry** (`DomainServiceRegistration` carries only domain; `ProjectionSlotRegistry` is keyed by projection name, not domain-indexed; only the active-rebuild index holds a live `domain→projectionName[]`, for in-flight rebuilds only), and the drift-check checkpoint read happens **before** the projection name is known (`response.ProjectionType` returns from `/project` afterward). User selected **Option A**:

- Delivery checkpoint keyed by **`response.ProjectionType`** → `projection-checkpoints:{ActorId}:{projectionName}`.
- Drift check moved **after** the `/project` call so it suppresses the projection **write** (the `/project` compute is side-effect-free), since the projection name isn't known before then.
- **Lazy per-projection migration** on first projection-scoped access (copy legacy aggregate-wide high-water mark → this projection's key, guarded by a per-`(identity,projection)` migrated marker so post-erasure reads do not fall back to the retained legacy value).
- **Legacy aggregate-wide key is RETAINED** (never auto-deleted) — completeness is unprovable without enumeration.
- **Spec delta:** relaxes the frozen spec's "enumerate all + delete legacy key" and "no indefinite dual-read fallback"; a dedicated one-time enumeration migration actor is replaced by lazy per-projection migration. The fresh-identity drift proof (AC12) is unaffected (a fresh identity has no legacy key; erasing the projection-scoped key alone removes the gate).
- **AC2 refinement:** the released `IProjectionCheckpointTracker` must keep its exact 4-member shape (Read/Save/Track/Enumerate — no changed or added members, per AC2). Therefore the projection-scoped delivery read/write/erase go through a **new Server-internal** interface on the concrete `ProjectionCheckpointTracker` (extending the internal `IProjectionCheckpointEraser` capability), consumed by the orchestrator. The released interface's aggregate-wide Read/Save are left intact (legacy/observability). The orchestrator switches its delivery-checkpoint dependency to the internal projection-scoped API.

### Stage B build sequence (big-bang; no intermediate green)

Internal projection-scoped delivery API + concrete impl (lazy migration + per-`(identity,projection)` migrated marker) → orchestrator restructure (drift after `/project`, keyed by `response.ProjectionType`; both delivery + rebuild save sites pass the projection name) → update the ~40 orchestrator/poller test mock+fake call sites to the internal projection-scoped API → new migration/scope tests → build+test. The tracker's own unit tests (`ProjectionCheckpointTrackerTests`) stay on the released aggregate-wide members and are largely untouched.

### Placement decisions (per Task 2 / AD-2 / AD-7)

- **`ProjectionReadModelAddress` + `IProjectionReadModelAddressFactory` + `ProjectionSlotRegistry` → Server** (`src/Hexalith.EventStore.Server/Projections/`). The factory resolves the read-model store from `IOptions<ProjectionOptions>` (Server config) and the coordinated eraser (Server) consumes it. The address record has an **internal** constructor so only the factory can mint erasable addresses (forgery resistance for AC3).
- **Slot-declaration types → Client** (`ProjectionReadModelSlotKind`, `ProjectionReadModelSlotDeclaration`, `IDeclaresProjectionReadModelSlots` in `src/Hexalith.EventStore.Client/Projections/`). `Hexalith.EventStore.DomainService` references **Client, not Server**, so the domain-facing declaration contract must live in Client. Declarations are registered as DI singletons (`ProjectionReadModelSlotDeclaration`); the Server `ProjectionSlotRegistry` absorbs all of them when resolved (`ProjectionSlotServiceCollectionExtensions.BuildSlotRegistry`) — order- and package-boundary-independent.
- **Read-model store name** resolved from a new additive `ProjectionOptions.ReadModelStateStoreName` (default `statestore`), not conflated with `CheckpointStateStoreName`.
- Canonical key form: `readmodel:{tenant}:{domain}:{projection}:{aggregate}:{slot}`, all segments reserved-char-free (`ProjectionKeySegments`).

### Debug Log References

- 2026-07-14 Post-review remediation (R1–R3):
  - **R1 RED:** coordinator/registry tests did not compile because the canonical-writer declaration API was absent. **GREEN:** added the declaration bit through Client registration, Server registry, and DomainService-facing DI; writerless registered slots now return `Unsupported("no-canonical-writer")` before lifecycle/state mutation. Focused regression and complete Server suite green.
  - **R2 RED:** coordinator/actor/gateway tests did not compile without `AllowBegin`, `BeginNotAllowed`, and the gateway admission parameter. **GREEN:** the lifecycle actor now atomically refuses a fresh begin when the rebuild gate is closed while still resuming a matching in-flight operation; 45 focused coordinator/actor/gateway tests passed.
  - **R3 RED:** both resume tests failed because recorded-`Complete` targets were skipped (no durable re-record; recreated target surfaced `Incomplete`). **GREEN:** resumed targets are re-read/reclassified and recreated targets are conditionally erased; 22 coordinator tests passed.
  - Final validation: Client **663/663**, Testing **150/150**, Admin Server **717 passed + 18 intentional skips / 0 failed**, DomainService **113/113**, Server **2447 passed + 25 intentional skips / 0 failed** (2472 total), LiveSidecar **34/34** including Story 1.9 Tier-3 **4/4**; `Hexalith.EventStore.slnx` Release build **0 warnings / 0 errors**; `git diff --check` clean.

- 2026-07-12 Stage A (Task 1+2 seams + revert narrow coordinator):
  - Removed `TryEraseAsync` from released `IReadModelStore` / `IProjectionCheckpointTracker`; moved erase behind opt-in `IReadModelConditionalEraser` (Client) and internal `IProjectionCheckpointEraser` (Server); deleted narrow `ProjectionStateEraser` / `IProjectionStateEraser` / `ReadModelEraseTarget` and their DI + tests.
  - Added canonical `ProjectionReadModelAddress` + factory + slot registry + DomainService slot-declaration discovery.
  - GREEN: Server.Tests **2328 passed / 0 failed / 25 skipped** (164s); Client.Tests 633/633 (incl. new erase tests 5+13); Testing.Tests 144/144; DomainService.Tests 88/88 (guardrails unmodified); new `ProjectionReadModelAddressFactoryTests` 10/10. Release build of Server/Testing/DomainService clean (TreatWarningsAsErrors).
  - Environment note: a concurrent agent ("fix-live-sidecar-CI") committed unrelated batch-protocol changes to the tree mid-stage (HEAD 67b462de → acc45f14); none of this story's files were absorbed (verified). Work continued on the shared tree per user direction.
- 2026-07-12 Stage B (Task 3 — projection-scoped delivery checkpoint, Option A):
  - New Server-internal `IProjectionDeliveryCheckpointStore` (Read/Save/Erase, each `(AggregateIdentity, string projectionName, …)`) implemented by the same `ProjectionCheckpointTracker` singleton and registered off it in DI (mirrors the Stage A `IProjectionCheckpointEraser` cast). Released `IProjectionCheckpointTracker` public shape unchanged (AC2 — verified by a reflection test).
  - Projection-scoped key `projection-checkpoints:{ActorId}:{projectionName}`; migration marker `projection-checkpoints-migrated:{ActorId}:{projectionName}` (record `ProjectionCheckpointMigrationMarker(bool Migrated)`, presence-signals-migrated). `ReadDeliveredSequenceAsync`: scoped-present ⇒ value; scoped-absent + marker-present ⇒ **0** (no legacy fallback); scoped-absent + marker-absent ⇒ lazy-migrate legacy high-water mark (race-safe conditional seed, legacy key never deleted) then write marker. `SaveDeliveredSequenceAsync` mirrors the aggregate-wide ETag-retry/monotonic-max loop and refreshes the marker; `TryEraseAsync` FirstWrite-deletes the scoped key and leaves the marker intact.
  - `ProjectionUpdateOrchestrator`: non-empty drift moved after `/project` (keyed by `response.ProjectionType`, scoped read); delivery save (immediate + rebuild poller-mirror) targets the scoped key via `deliveryCheckpointStore is not null ? … : legacy` fallback (null-passing tests stay on the aggregate-wide path). Empty-stream drift branch unchanged (diagnostic-only).
  - **Spec-vs-reality resolution:** a `public` orchestrator class cannot take an `internal`-typed ctor param (CS0051). Since the new capability must stay internal (mirrors `IProjectionCheckpointEraser`), `ProjectionUpdateOrchestrator` was made `internal`. Verified safe: it is referenced ONLY inside `Hexalith.EventStore.Server` + its IVT test project (repo-wide grep), is DI-registered solely via its public interfaces (`IProjectionUpdateOrchestrator`/`IProjectionPollerDeliveryGateway`/`IProjectionRebuildOrchestrator`), and there is no `PublicAPI.*.txt` surface — so no external consumer or API baseline is affected; the public contract (the interfaces) is unchanged.
  - GREEN: Server.Tests **2350 passed / 0 failed / 25 skipped**; Client.Tests 637/637; DomainService.Tests 88/88; full `Hexalith.EventStore.slnx` Release build exit 0 (0 warn/0 err); `git diff --check` clean. New tests: 8 delivery-checkpoint-store (key composition, lazy migration, post-erase-returns-0, independent-per-projection, released-shape-unchanged) + 2 orchestrator scoped-drift-after-`/project` + 1 adjusted drift test.
- 2026-07-12 Stage C (Task 4 — aggregate-specific rebuild-row erase capability):
  - New Server-internal `IProjectionRebuildCheckpointEraser` (`TryReadAggregateCheckpointEtagAsync` → `(Present, Etag)`; `TryEraseAggregateCheckpointAsync(scope, etag)` → FirstWrite conditional delete, absent⇒true, mismatch⇒false) implemented on the concrete `ProjectionRebuildCheckpointStore` and forwarded off its DI singleton. Released `IProjectionRebuildCheckpointStore` (6 members) unchanged (reflection-asserted).
  - `EnsureAggregateScope` fails closed (`ArgumentException`, no state access) when `AggregateId` is null/whitespace. Confirmed `GetStateKey` suffix = `IsNullOrWhiteSpace(AggregateId) ? "*" : AggregateId`; `*` ∈ reserved chars ⇒ a real AggregateId can never resolve to the operator-scope `*` row or the `projection-rebuild-active-index:*` / `-pairs` index keys. State-store name from `options.Value.CheckpointStateStoreName` (same as `ReadAsync`/`SaveAsync`). `.ConfigureAwait(false)` throughout.
  - GREEN: Server.Tests **2360 passed / 0 failed / 25 skipped** (+10 new); slnx Release build exit 0; `git diff --check` clean. New tests: present-etag delete, absent-idempotent, stale-etag no-delete, aggregate-key targeting (`DidNotReceive` on `*`/index keys), read-etag present/absent, operator-scope `ArgumentException` + no-state-access (both methods), released-shape-unchanged, and gate-already-present assertion.
- 2026-07-12 Stage D (Task 5 — persisted `ProjectionLifecycleActor` + write-gate, approved "gate the write"):
  - New public `IProjectionLifecycleActor`/`ProjectionLifecycleActor` (ActorTypeName `"ProjectionLifecycleActor"`, single state key `"projection-lifecycle"`, log EventIds 5051–5055) + DTOs; internal `IProjectionLifecycleGateway`/`DaprProjectionLifecycleGateway` (weak `ActorProxy.InvokeMethodAsync`, actorId `{t}:{d}:{a}:{projection}`, reserved-char validation via `ProjectionKeySegments.Validate`). Orchestrator gets an optional `IProjectionLifecycleGateway? lifecycleGateway` (last param); both delivery paths gate the write; new reason code `ProjectionReasonCodes.DeliveryDeferredForErase`, orchestrator log EventId 1146.
  - Name-collision fix: the persisted state record was renamed `ProjectionLifecycleActorState` (the released `Contracts.Queries.ProjectionLifecycleState` enum is in scope in `Server.Actors`); internal, DAPR serializes by property, no wire/contract impact.
  - **Concurrent-loop absorption event:** while this stage's agent was mid-write, the parallel doc-loop committed `d0abf9e0 "feat(docs): …"` with a broad `git add`, absorbing this stage's PRODUCTION files (actor/gateway/orchestrator/DI/reason-codes) into ITS commit — capturing a **pre-rename, non-building snapshot** of `ProjectionLifecycleActor.cs`. The completing delta (the `…ActorState` rename that restores the build, the second DI registration line, and all Task-5 test files, which were NOT absorbed) is committed separately on top to restore green. Submodule pointer bumps (`references/Hexalith.FrontComposer`, `references/Hexalith.Memories`) in that commit are the loop's, left untouched.
  - GREEN (working tree re-verified after absorption): Server.Tests **2384 passed / 0 failed / 25 skipped** (+24: 10 actor + 12 gateway + 2 orchestrator); Server Release build exit 0; slnx Release build exit 0; `git diff --check` clean.
- 2026-07-12 Stage E (Task 6 — coordinated resumable eraser; also closes Task 1's last subtask):
  - Added type-agnostic read-ETag: `IReadModelConditionalEraser.TryReadEtagAsync(storeName,key)` (DaprReadModelStore mirrors GetAsync's marker-gated visibility read so the etag matches what `TryEraseAsync` deletes; InMemory parity) and `IProjectionDeliveryCheckpointStore.TryReadDeliveryCheckpointEtagAsync(identity,projectionName)` (raw scoped-key read, NO lazy migration). Both are new-in-this-story interfaces (additive OK); released `IReadModelStore` untouched.
  - `ProjectionEraseCoordinator` (internal sealed): validate→capability-guard→identity→manifest-resolve→active-rebuild-gate (fail-closed)→`BeginErase`(digest)→per-target classify+`RecordTargetOutcome`→aggregate→verify-absent→`CompleteErase`. `manifestDigest` = lowercase-hex SHA-256 of ordinally-sorted target keys (deterministic). Capabilities nullable-injected but guarded → `Unsupported("capability-unavailable")` before mutation. Cancellation consistently wrapped as `Canceled`. DI `TryAddSingleton`.
  - GREEN: Client.Tests **643** (+6 read-etag), Testing.Tests **150**, Server.Tests **2399** (+15 coordinator); Server + slnx Release builds exit 0; `git diff --check` clean. Coordinator tests assert: happy-path order + Complete/Success, empty-slots/unregistered/shared ⇒ Unsupported (no mutation), active-rebuild ⇒ ActiveRebuild, BeginErase-Conflict ⇒ Conflict, etag-mismatch ⇒ Conflict (newer kept), ambiguous→read-back (Complete/Incomplete/Conflict), resume skips Complete targets, verify-present ⇒ Incomplete, cancellation ⇒ Canceled, and NO `ExecuteStateTransactionAsync` ever invoked.
- 2026-07-12 Stage F (Task 7 — authenticated GlobalAdministrator Admin REST erase):
  - `POST api/v1/admin/projections/{tenantId}/{projectionName}/erase` (`EraseProjectionAsync` on `AdminProjectionRebuildController`, which compiles into `Hexalith.EventStore.Gateway`). Coordinator injected as optional trailing ctor param. `EnsureGlobalAdministrator()` runs FIRST (denial-before-resolution); `IProjectionEraseCoordinator` null ⇒ 503; missing/blank body/slots ⇒ 400. Body `ProjectionEraseRequestBody(Domain, AggregateId, Slots, OperationId)` + route tenant/projection → `ProjectionEraseRequest`. `MapEraseResult`: Success→200, Denied→403, Unsupported→400, ActiveRebuild/Conflict/Incomplete→409 + `Retry-After: 5`, Unknown/Canceled→503. New `Log.EraseCompleted` (EventId 1196) logs only target count. DTOs in `Contracts/Streams/` (additive). Note: the controller uses `EnsureGlobalAdministrator()` + `[Authorize]`, NOT `AdminTenantAuthorizationFilter` (task text was aspirational).
  - GREEN: `Hexalith.EventStore` Release build exit 0; controller tests (`AdminProjectionRebuildControllerTests`) **30 passed / 0 failed** (14 new erase + 16 existing; filtered to the class to avoid the project's Tier-3 Dapr-placement hang — NOT a solution-level run); slnx Release build exit 0; `git diff --check` clean. New tests: GlobalAdmin Success→200 + coordinator called; non-admin→403 + `DidNotReceive`; Unsupported→400; ActiveRebuild/Conflict/Incomplete→409 + `Retry-After`; Unknown/Canceled→503; missing/blank body→400 (no coordinator call); logical-IDs-only pass-through; reflection: body has no store/key/etag member.
- 2026-07-12 Stage G (Tasks 8+9 — DI/guardrail + unit-test consolidation):
  - Verified the full erase DI graph (registrations already landed Stages A–F). Added `ProjectionEraseRegistrationTests` (ServiceDescriptor presence for all 7 erase services; end-to-end coordinator resolution; `IReadModelConditionalEraser`≡`IReadModelStore` singleton; `ProjectionLifecycleActor` in `ActorRuntime.RegisteredActors`). Filled the one unit-tier gap: `ReadModelStoreReleasedShapeTests` (released `IReadModelStore` = exactly 3 members `GetAsync`/`SaveAsync`/`TrySaveAsync`; erase/read-etag live only on `IReadModelConditionalEraser`). The `IProjectionCheckpointTracker`/`IProjectionRebuildCheckpointStore` shape guards already existed.
  - `DomainModuleAuthoringGuardrailTests` passes UNMODIFIED (28 cases). No `ProjectionStateEraserTests.cs` exists anywhere (Stage-A deletion confirmed; the "move" subtask is moot).
  - GREEN (full suites): Client.Tests **645** (+2), Testing.Tests **150**, Server.Tests **2423 / 0 failed / 25 skipped** (+10 DI; this is the full Server suite incl. Task 7's controller tests), DomainService.Tests **88**; slnx Release build exit 0; `git diff --check` clean.
- 2026-07-12 Stage H (Task 10 — real-Redis Tier-3 persisted proof):
  - `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/ProjectionEraseLiveSidecarTests.cs` (4 tests) ran against the LIVE `daprd` sidecar + shared Redis (containers already up; not restarted). Erase capabilities driven over a real `DaprClient`; `IProjectionLifecycleGateway` mocked (fixture host registers only `AggregateActor`; fixed-name `ProjectionLifecycleActor` over the shared sidecar risks the known 60s hang — protocol unit-proven separately). Added one `InternalsVisibleTo Include="Hexalith.EventStore.Server.LiveSidecar.Tests"` line to `Server.csproj` (mirrors the existing `Server.Tests` grant; behavior-neutral, no runtime/released change) so the internal coordinator/gateway are reachable.
  - Tests: (1) `CoordinatedErase_PersistsAbsentTargetsAndRetainsMigrationMarker_ResumableNotAtomic` — ordered `[readModel,rebuild,delivery]` Complete; read-model/checkpoint/rebuild ABSENT + marker PRESENT in real Redis. (2) `StaleCheckpointRecovery_ReadReturnsZeroFromMarker_WithoutTouchingEventStream` — post-erase `ReadDeliveredSequenceAsync`=0 (marker suppresses seeded-999), no `*events*` key seeded/touched (AC12 mechanism). (3) `CoordinatedErase_TenantIsolation_LeavesOtherTenantByteForByteUnchanged` — tenant B value+ETag unchanged (AC10). (4) `CoordinatedErase_IdempotentRerun_ConvergesToCompleteWithRedisUnchanged` — resume convergence.
  - **Honest limitation (flagged for review):** live cross-replica actor exclusion (AC7) and the full authenticated-endpoint→seq-one-delivery→no-drift E2E (AC12) did NOT run as one live Tier-3 test (harness hosts neither the fixed-name actor nor the admin HTTP/JWT nor a drivable `/project`); those are covered by `ProjectionLifecycleActorTests` + `AdminProjectionRebuildControllerTests` + `ProjectionUpdateOrchestratorTests` (unit) + the persisted recovery mechanism. A full Aspire authenticated-E2E would need `AspireContractTestFixture` (`aspire run`), not runnable in-session.
  - Convention note: `.ConfigureAwait(false)` is intentionally OMITTED in these `[Fact]` bodies — CA2007 is `NoWarn` in test projects and `ConfigureAwait(false)` inside a test method trips xUnit1030 (error under TWAE); the repo's LiveSidecar tests follow this convention.
  - GREEN: LiveSidecar filtered run **4 passed / 0 failed**; LiveSidecar Release build exit 0; slnx Release build exit 0; `git diff --check` clean.

### Completion Notes List

- **Post-review R1 DONE** — Canonical-writer ownership is explicit in slot declarations/registry. A registered slot without that declaration fails closed as `Unsupported("no-canonical-writer")` before lifecycle or state mutation.
- **Post-review R2 DONE** — Active-rebuild admission is now fresh-begin-only: an idle lifecycle actor refuses the begin without persisting `Erasing`, while a matching in-flight erase resumes and converges even if a rebuild became active later.
- **Post-review R3 DONE** — Resume no longer trusts stale per-target `Complete` outcomes; every target is reclassified against current state, so a recreated target is erased or reports its current conflict/incomplete result.
- **Post-review validation DONE** — All configured unit and live-sidecar lanes pass, the Release solution build is clean, and all three requested review remediations are resolved. Story is ready for independent review.

- **Stage A DONE** — Task 1 seams (6/7 subtasks; the coordinator-side "resolve capabilities before mutation" is Stage E) and Task 2 (complete). Released interfaces restored to their pre-narrow shape (AC2); erasure is opt-in additive. Canonical ownership seam in place (AC3 factory-side denial of shared/legacy/unregistered targets).
- **Stage B DONE (Task 3)** — Projection-scoped delivery checkpoint via human-approved Option A (lazy per-projection migration, no separate actor). New internal `IProjectionDeliveryCheckpointStore`; orchestrator drift moved after `/project`; scoped delivery save. Released `IProjectionCheckpointTracker` unchanged (AC2). All configured suites green (Server 2350, Client 637, DomainService 88). Enables the AC12 fresh-identity drift fix once Tasks 6–7 wire the erase through the boundary.
- **Stage C DONE (Task 4)** — Internal `IProjectionRebuildCheckpointEraser` (aggregate-row conditional erase + read-etag) with fail-closed operator-scope/index protection. Released `IProjectionRebuildCheckpointStore` unchanged; active-rebuild gate `HasActiveOperatorRebuildForDomainAsync` confirmed present for the Task 6 coordinator to enforce request-level `ActiveRebuild` refusal. Server.Tests 2360 green.
- **Stage D DONE (Task 5)** — Persisted `ProjectionLifecycleActor` (Idle/Erasing state machine: Admitted/Resume/Conflict + per-target outcomes + Complete) with mockable `IProjectionLifecycleGateway`; orchestrator gates the projection write in both delivery paths per the approved "gate the write" design. Server.Tests 2384 green. Delivery-vs-erase cross-replica serialization (AC6/AC7) is now in place for the Task 6 coordinator to drive.
- **Stage E DONE (Task 6, + Task 1 final subtask)** — `ProjectionEraseCoordinator` ties Tasks 2–5 + read-model eraser: validate-before-mutation, capability guard (`Unsupported`), active-rebuild fail-closed refusal, lifecycle begin/record/complete with resume, per-target ETag read-back classification, verify-absent before Complete, resumable-only (no transactions), full structured outcomes. Added read-ETag to the read-model + delivery-checkpoint capabilities. Client 643 / Testing 150 / Server 2399 green.
- **Stage F DONE (Task 7)** — Authenticated GlobalAdministrator `POST .../erase` endpoint (denial-before-resolution; logical-IDs-only request; structured outcome→HTTP mapping). Controller tests 30 green.
- **Stage G DONE (Tasks 8+9)** — Full erase DI graph verified (`ProjectionEraseRegistrationTests`); released-`IReadModelStore` shape guard added; `DomainModuleAuthoringGuardrailTests` unmodified (28); AC→test coverage map recorded. Client 645 / Testing 150 / Server 2423 / DomainService 88 green.
- **Stage H DONE (Task 10)** — Real-Redis Tier-3 persisted proof: 4 LiveSidecar tests passed against the live daprd + Redis (persisted erase end-state + marker, AC12 recovery-returns-0, byte-for-byte tenant isolation, idempotent resume). Lifecycle gateway mocked + full authenticated/live-delivery E2E deferred to senior review (documented). **All 10 tasks complete.**

### File List

_Post-review remediation (R1–R3):_
- `src/Hexalith.EventStore.Client/Projections/ProjectionReadModelSlotDeclaration.cs` (explicit canonical-writer declaration bit)
- `src/Hexalith.EventStore.Server/Actors/IProjectionLifecycleActor.cs` (fresh-begin admission request/result contract)
- `src/Hexalith.EventStore.Server/Actors/ProjectionLifecycleActor.cs` (atomic fresh-begin refusal with resume precedence)
- `src/Hexalith.EventStore.Server/Configuration/ProjectionSlotServiceCollectionExtensions.cs` (propagate writer declaration)
- `src/Hexalith.EventStore.Server/Projections/DaprProjectionLifecycleGateway.cs` (propagate fresh-begin permission)
- `src/Hexalith.EventStore.Server/Projections/IProjectionLifecycleGateway.cs` (fresh-begin permission seam)
- `src/Hexalith.EventStore.Server/Projections/IProjectionSlotRegistry.cs` (writer declaration registration/query contract)
- `src/Hexalith.EventStore.Server/Projections/ProjectionEraseCoordinator.cs` (writer guard, begin/resume gate semantics, resumed-target reclassification)
- `src/Hexalith.EventStore.Server/Projections/ProjectionSlotRegistry.cs` (store and validate writer declarations)
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/ProjectionEraseLiveSidecarTests.cs` (declare canonical writers in Tier-3 fixtures)
- `tests/Hexalith.EventStore.Server.Tests/Actors/ProjectionLifecycleActorTests.cs` (idle refusal remains Idle)
- `tests/Hexalith.EventStore.Server.Tests/Projections/DaprProjectionLifecycleGatewayTests.cs` (fresh-begin permission propagation)
- `tests/Hexalith.EventStore.Server.Tests/Projections/ProjectionEraseCoordinatorTests.cs` (R1–R3 regressions)
- `tests/Hexalith.EventStore.Server.Tests/Projections/ProjectionReadModelAddressFactoryTests.cs` (writer declaration registry/DI behavior)

_Stage H (Task 10):_
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/ProjectionEraseLiveSidecarTests.cs` (new — 4 real-Redis Tier-3 tests)
- `src/Hexalith.EventStore.Server/Hexalith.EventStore.Server.csproj` (one-line `InternalsVisibleTo` grant to the LiveSidecar test assembly — behavior-neutral)

_Stage G (Tasks 8+9):_
- `tests/Hexalith.EventStore.Server.Tests/Configuration/ProjectionEraseRegistrationTests.cs` (new — DI graph + actor registration)
- `tests/Hexalith.EventStore.Client.Tests/Projections/ReadModelStoreReleasedShapeTests.cs` (new — released `IReadModelStore` shape guard)

_Stage F (Task 7):_
- `src/Hexalith.EventStore.Contracts/Streams/ProjectionEraseRequestBody.cs` (new — logical-IDs-only request body)
- `src/Hexalith.EventStore.Contracts/Streams/ProjectionEraseResponse.cs` (new)
- `src/Hexalith.EventStore.Contracts/Streams/ProjectionEraseTargetOutcomeDto.cs` (new)
- `src/Hexalith.EventStore/Controllers/AdminProjectionRebuildController.cs` (add `EraseProjectionAsync` + `MapEraseResult` + coordinator ctor param + log 1196)
- `tests/Hexalith.EventStore.Server.Tests/Controllers/AdminProjectionRebuildControllerTests.cs` (+14 erase tests)

_Stage E (Task 6):_
- `src/Hexalith.EventStore.Client/Projections/IReadModelConditionalEraser.cs` (+`TryReadEtagAsync`)
- `src/Hexalith.EventStore.Client/Projections/DaprReadModelStore.cs` (read-etag impl)
- `src/Hexalith.EventStore.Testing/Fakes/InMemoryReadModelStore.cs` (read-etag parity)
- `src/Hexalith.EventStore.Server/Projections/IProjectionDeliveryCheckpointStore.cs` (+`TryReadDeliveryCheckpointEtagAsync`)
- `src/Hexalith.EventStore.Server/Projections/ProjectionCheckpointTracker.cs` (read-etag impl, no lazy migration)
- `src/Hexalith.EventStore.Server/Projections/IProjectionEraseCoordinator.cs` (new — public coordinator contract + DTOs + outcome enum)
- `src/Hexalith.EventStore.Server/Projections/ProjectionEraseCoordinator.cs` (new — internal sealed)
- `src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs` (register coordinator)
- `tests/Hexalith.EventStore.Client.Tests/Projections/DaprReadModelStoreTests.cs` / `InMemoryReadModelStoreTests.cs` (+6 read-etag tests)
- `tests/Hexalith.EventStore.Server.Tests/Projections/ProjectionEraseCoordinatorTests.cs` (new — 15 tests)

_Stage D (Task 5):_
- `src/Hexalith.EventStore.Server/Actors/IProjectionLifecycleActor.cs` (new — public actor contract + DTOs)
- `src/Hexalith.EventStore.Server/Actors/ProjectionLifecycleActor.cs` (new — persisted state machine)
- `src/Hexalith.EventStore.Server/Projections/IProjectionLifecycleGateway.cs` (new — internal seam)
- `src/Hexalith.EventStore.Server/Projections/DaprProjectionLifecycleGateway.cs` (new — weak-proxy invocation)
- `src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs` (write-gate in both delivery paths; `lifecycleGateway` param; log 1146)
- `src/Hexalith.EventStore.Server/Projections/ProjectionReasonCodes.cs` (added `DeliveryDeferredForErase`)
- `src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs` (register actor + gateway)
- `tests/Hexalith.EventStore.Server.Tests/Actors/ProjectionLifecycleActorTests.cs` (new — 10 tests)
- `tests/Hexalith.EventStore.Server.Tests/Projections/DaprProjectionLifecycleGatewayTests.cs` (new — 12 tests)
- `tests/Hexalith.EventStore.Server.Tests/Projections/ProjectionUpdateOrchestratorTests.cs` (2 write-gate tests)
- _Note: actor/gateway/orchestrator/DI/reason-code production files were absorbed (pre-rename snapshot) into concurrent-loop commit `d0abf9e0`; the rename/build-fix + DI completion + all test files land in the follow-up Task-5 commit._

_Stage C (Task 4):_
- `src/Hexalith.EventStore.Server/Projections/IProjectionRebuildCheckpointEraser.cs` (new — internal aggregate-row conditional eraser)
- `src/Hexalith.EventStore.Server/Projections/ProjectionRebuildCheckpointStore.cs` (implements it; `EnsureAggregateScope` operator-scope guard)
- `src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs` (register `IProjectionRebuildCheckpointEraser` off the store singleton)
- `tests/Hexalith.EventStore.Server.Tests/Projections/ProjectionRebuildCheckpointEraserTests.cs` (new — 10 tests)

_Stage B (Task 3):_
- `src/Hexalith.EventStore.Server/Projections/IProjectionDeliveryCheckpointStore.cs` (new — internal projection-scoped delivery Read/Save/Erase)
- `src/Hexalith.EventStore.Server/Projections/ProjectionCheckpointTracker.cs` (implements it; lazy migration + `projection-checkpoints-migrated:` marker; legacy key retained)
- `src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs` (drift-after-`/project`, scoped delivery save; class made `internal`)
- `src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs` (register `IProjectionDeliveryCheckpointStore` off the tracker singleton)
- `tests/Hexalith.EventStore.Server.Tests/Projections/ProjectionDeliveryCheckpointStoreTests.cs` (new)
- `tests/Hexalith.EventStore.Server.Tests/Projections/ProjectionUpdateOrchestratorTests.cs` (scoped-drift-after-`/project` tests)

_Stage A:_
- `src/Hexalith.EventStore.Client/Projections/IReadModelStore.cs` (reverted — removed `TryEraseAsync`)
- `src/Hexalith.EventStore.Client/Projections/IReadModelConditionalEraser.cs` (new)
- `src/Hexalith.EventStore.Client/Projections/DaprReadModelStore.cs` (implements new capability)
- `src/Hexalith.EventStore.Client/Projections/ProjectionReadModelSlotKind.cs` (new)
- `src/Hexalith.EventStore.Client/Projections/ProjectionReadModelSlotDeclaration.cs` (new)
- `src/Hexalith.EventStore.Client/Registration/ReadModelStoreServiceCollectionExtensions.cs` (register `IReadModelConditionalEraser`)
- `src/Hexalith.EventStore.Testing/Fakes/InMemoryReadModelStore.cs` (implements new capability)
- `src/Hexalith.EventStore.Server/Projections/IProjectionCheckpointTracker.cs` (reverted — removed `TryEraseAsync`)
- `src/Hexalith.EventStore.Server/Projections/IProjectionCheckpointEraser.cs` (new, internal)
- `src/Hexalith.EventStore.Server/Projections/ProjectionCheckpointTracker.cs` (implements internal eraser)
- `src/Hexalith.EventStore.Server/Projections/ProjectionKeySegments.cs` (new)
- `src/Hexalith.EventStore.Server/Projections/ProjectionReadModelAddress.cs` (new)
- `src/Hexalith.EventStore.Server/Projections/ProjectionReadModelAddressException.cs` (new)
- `src/Hexalith.EventStore.Server/Projections/IProjectionReadModelAddressFactory.cs` (new)
- `src/Hexalith.EventStore.Server/Projections/ProjectionReadModelAddressFactory.cs` (new)
- `src/Hexalith.EventStore.Server/Projections/IProjectionSlotRegistry.cs` (new)
- `src/Hexalith.EventStore.Server/Projections/ProjectionSlotRegistry.cs` (new)
- `src/Hexalith.EventStore.Server/Configuration/ProjectionOptions.cs` (added `ReadModelStateStoreName`)
- `src/Hexalith.EventStore.Server/Configuration/ProjectionSlotServiceCollectionExtensions.cs` (new)
- `src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs` (DI: remove narrow eraser; add registry/factory/checkpoint-eraser)
- `src/Hexalith.EventStore.DomainService/EventStoreDomainServiceExtensions.cs` (slot-declaration discovery seam)
- `src/Hexalith.EventStore.Server/Projections/ProjectionStateEraser.cs` (deleted — narrow)
- `src/Hexalith.EventStore.Server/Projections/IProjectionStateEraser.cs` (deleted — narrow)
- `src/Hexalith.EventStore.Server/Projections/ReadModelEraseTarget.cs` (deleted — narrow)
- `tests/Hexalith.EventStore.Server.Tests/Projections/ProjectionReadModelAddressFactoryTests.cs` (new)
- `tests/Hexalith.EventStore.Client.Tests/Projections/ProjectionStateEraserTests.cs` (deleted — narrow)
- `tests/Hexalith.EventStore.Server.Tests/Projections/ProjectionUpdateOrchestratorTests.cs` (removed narrow recreation-proof test)
- `tests/Hexalith.EventStore.Server.Tests/Security/StorageKeyIsolationTests.cs` (removed narrow forged-tenant erase test)
- `tests/Hexalith.EventStore.Server.Tests/Projections/ProjectionPollerServiceTests.cs` / `Dw1PollerCorruptionAtddTests.cs` (removed dangling fake `TryEraseAsync`)

## Change Log

- 2026-07-14: Code review actions complete — all 8 approved patches applied: authoritative persisted resume across declaration drift, domain-scoped writer declarations, released CLR/API compatibility, fail-closed unknown admissions, mixed-version fresh-begin unwind, Dapr 1.18.4 wire verification, actor resume regression, and DI writer propagation. Server.Tests 2461 passed / 25 skipped; LiveSidecar test project build clean; `git diff --check` clean. One pre-existing active-rebuild check/act race remains explicitly deferred. Status `review` → `done`.
- 2026-07-14: Addressed code review findings — 3 items resolved (R1/D1 canonical-writer no-op guard, R2/D2 fresh-begin-only rebuild gate with resumable convergence, R3/D7 resumed-target reclassification). All configured unit/live-sidecar suites green; Release solution build and `git diff --check` clean. Status `in-progress` → `review`.
- 2026-07-13: Decision resolution (human-directed via `bmad-loop-resolve`) — the 8 open `[Review][Decision]` items dispositioned: **fix D1 (no-op-`Success` guard) / D2 (resume bypasses active-rebuild gate) / D7 (re-classify recorded-`Complete` on resume) now** (remediation R1–R3); **accept D3 (TOCTOU/AC8), D4 (live AC7/AC12 evidence), D5 (caller-authoritative slots), D6 (global-admin-only), D8 (domain-wide rebuild gate)** with follow-ups FU1–FU3. Frozen `spec-1-9` amended (banner + Review Triage Log + Spec Change Log). Status remains `in-progress` until R1–R3 land green.
- 2026-07-13: Senior Developer Review (AI) — Changes Requested. Applied 5 code patches (F1 short-circuit on failed erase target; F2 honor actor `RecordTargetOutcomeAsync`/`CompleteEraseAsync` results → `Unknown` not false `Success`; F3 resume manifest-digest check → `Conflict`; F4 erase ensures the migration marker; F5 outer-catch `Unknown` test). 176 related unit tests green (39 directly-affected + 137 related), Release build clean, `git diff --check` clean. 8 architect `[Review][Decision]` items recorded as open action items (human decision: patch-now/log-decisions). Status review → in-progress.
- 2026-07-12: Stage H (Task 10) — real-Redis Tier-3 persisted proof (`ProjectionEraseLiveSidecarTests`, 4/4 passed against the live daprd + shared Redis): persisted erase end-state + retained migration marker, AC12 stale-checkpoint recovery (post-erase read returns 0, no event stream touched), byte-for-byte tenant isolation, idempotent resume convergence. Lifecycle gateway mocked (harness limitation); added a one-line `InternalsVisibleTo` to Server.csproj. Live cross-replica (AC7) + full authenticated-endpoint/seq-one-delivery E2E (AC12) deferred to senior review (covered by unit + mechanism proofs; would need the Aspire host). All 10 tasks complete.
- 2026-07-12: Stage G (Tasks 8+9) — verified the full erase DI graph (`ProjectionEraseRegistrationTests`: 7 service descriptors + coordinator resolution + `ProjectionLifecycleActor` registered); added released-`IReadModelStore` shape guard; confirmed `DomainModuleAuthoringGuardrailTests` unmodified (28). Suites: Client 645, Testing 150, Server 2423/0/25, DomainService 88; Release build clean.
- 2026-07-12: Stage F (Task 7) — authenticated GlobalAdministrator `POST api/v1/admin/projections/{tenantId}/{projectionName}/erase` on `AdminProjectionRebuildController`; denial-before-resolution (`EnsureGlobalAdministrator` first), logical-IDs-only request body (no store/key/etag), structured outcome→HTTP mapping (200/400/403/409+Retry-After/503). New `Contracts/Streams` DTOs (additive). Controller tests 30/0; Release builds clean.
- 2026-07-12: Stage E (Task 6, closes Task 1) — `ProjectionEraseCoordinator` (validate-before-mutation, capability guard→Unsupported, active-rebuild fail-closed, lifecycle begin/record/complete + resume, per-target ETag read-back classification, verify-absent-before-Complete, resumable-only/no-transactions, structured `Success|Denied|Unsupported|ActiveRebuild|Conflict|Incomplete|Canceled|Unknown`). Added type-agnostic read-ETag to `IReadModelConditionalEraser` + `IProjectionDeliveryCheckpointStore`. Client 643, Testing 150, Server 2399; Release builds clean.
- 2026-07-12: Stage D (Task 5) — persisted `ProjectionLifecycleActor` (Idle/Erasing state machine, per-target outcomes, resume-by-operationId, reject-different-operation) + internal `IProjectionLifecycleGateway` (weak `ActorProxy` invocation); orchestrator gates the projection write in both delivery paths per the user-approved "gate the write, post-/project" design; internal state record renamed `ProjectionLifecycleActorState` (released-enum collision). Server.Tests 2384/0/25, slnx Release build clean. NOTE: production files were absorbed by concurrent doc-loop commit `d0abf9e0` as a non-building pre-rename snapshot; this stage's follow-up commit restores the build (rename) + adds tests + completes DI.
- 2026-07-12: Stage C (Task 4) — internal `IProjectionRebuildCheckpointEraser` for the aggregate-specific rebuild row (FirstWrite conditional delete + read-etag), fail-closed operator-scope/index protection via `EnsureAggregateScope`. Released `IProjectionRebuildCheckpointStore` unchanged; active-rebuild gate confirmed present for the Task 6 coordinator. Server.Tests 2360/0/25, slnx Release build clean.
- 2026-07-12: Stage B (Task 3) — projection-scoped delivery checkpoint via human-approved Option A (lazy per-projection migration + retained legacy key + `projection-checkpoints-migrated:` marker; no enumeration actor). New internal `IProjectionDeliveryCheckpointStore`; orchestrator drift moved after the side-effect-free `/project` call and delivery save re-keyed to `projection-checkpoints:{ActorId}:{projectionName}`. `ProjectionUpdateOrchestrator` made `internal` (verified no external consumer / no public-API baseline). Released `IProjectionCheckpointTracker` unchanged (AC2). Suites green: Server.Tests 2350/0/25, Client 637, DomainService 88, slnx Release build clean.
- 2026-07-12: Stage A — reverted the narrow released-interface mutations; introduced opt-in `IReadModelConditionalEraser` + internal `IProjectionCheckpointEraser`; deleted narrow `ProjectionStateEraser`/`ReadModelEraseTarget`; added canonical `ProjectionReadModelAddress` factory + slot registry + DomainService slot-declaration seam. All configured suites green (Server.Tests 2328, Client 633, Testing 144, DomainService 88).
- 2026-07-12: Story rebuilt from the frozen `spec-1-9` full lifecycle contract (supersedes the narrow committed attempt archived at `investigations/1-9-narrow-superseded-2026-07-11.md`). Renders resumable-only Redis, additive opt-in capabilities, canonical `ProjectionReadModelAddress` factory, projection-scoped delivery + aggregate-specific rebuild checkpoint erasure with verified migration, persisted `ProjectionLifecycleActor`, GlobalAdministrator Admin REST surface, and real-Redis persisted proof.
- 2026-07-13: Senior Developer Review (AI) completed — outcome **Changes Requested**. 4-layer adversarial review (blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor) over the scoped `67b462de..HEAD` diff; findings verified against source. See the Senior Developer Review (AI) section.

## Senior Developer Review (AI)

- **Reviewer:** Jérôme (via Claude Opus 4.8, `bmad-code-review` 4-layer adversarial + source-verified triage)
- **Date:** 2026-07-13
- **Scope:** scoped `67b462de..HEAD` diff of Story 1.9 File List (clean, 1.9-only; `IReadModelBatchStore` pre-existed the baseline so read-model-store files show no 1.10 contamination). Production 40 files / +2,236−228; tests 17 files.
- **Outcome:** **Changes Requested.** The story is buildable and the core G3 fix (projection-scoped delivery-checkpoint erasure → stale-checkpoint recovery) works and is proven against real Redis. But the review found real logic defects (short-circuit, discarded completion result, resume digest, migration-marker durability) plus architect-level decisions (read-model write-path, concurrency TOCTOU/AC8, cross-replica AC7 & authenticated AC12 live evidence). Not Approve; not Blocked.

### Strengths (verified — not to be re-litigated)

- Resumable-only upheld: the coordinator holds no `DaprClient`; `ExecuteStateTransactionAsync` is deleted (AC8/AC9 structural).
- Released `IReadModelStore` / `IProjectionCheckpointTracker` / `IProjectionRebuildCheckpointStore` shapes restored and reflection-guarded (AC2).
- Operator-scope rebuild row + active-rebuild index fenced by `EnsureAggregateScope`; `*` is reserved and the `AggregateIdentity` regex rejects `*`, so the operator/index-key collision is **unreachable** (edge-case hunter's suspected `*` collision excluded as a non-finding).
- Real-Redis persisted proofs for checkpoint/rebuild-row erase end-state and byte-for-byte tenant isolation (AC4/AC10 end-state, AC8-resumable) are solid.
- Canonical address forgery-resistance (internal ctor, factory-only minting), reserved-char validation, shared/legacy slot denial (AC3 factory side).

### Review Findings

> **RESOLVED 2026-07-13 (human-directed via `bmad-loop-resolve`).** All 8 `[Review][Decision]` items below are dispositioned in the "Decision resolution" block after "Patches applied" (and authoritatively in the frozen `spec-1-9` Review Triage Log). D1/D2/D7 are fixes still to land (see remediation R1–R3); D3/D4/D5/D6/D8 are accepted. The bullets below are kept as the verbatim review record.

- [x] [Review][Decision] Read-model erase targets a key namespace no projection WRITE path populates — Canonical `readmodel:{tenant}:{domain}:{projection}:{aggregate}:{slot}` exists only in `ProjectionReadModelAddressFactory` and is consumed only by `ProjectionEraseCoordinator.cs:115` (grep-confirmed). No shipped projection writes there (e.g. Tenants writes `projection:tenants:{id}`), so read-model erase reads an absent key ⇒ `Complete` ⇒ reports `Success` while touching nothing real; the LiveSidecar proof is circular (it seeds the canonical key itself). AC3 "same address for writes and erasure" is XML-doc-only, not wired write-side; `CreateAggregateOwnedManifest` is dead. DECISION: is a canonical write-path / real write→erase conformance test in scope for 1.9, or an explicitly tracked follow-up — and should `Success` be reported when no conforming writer exists?
- [x] [Review][Decision] Erase/rebuild mutual deadlock; a failed erase leaves the scope wedged — active-rebuild gate (`ProjectionEraseCoordinator.cs:129-146`) runs BEFORE `BeginEraseAsync` (:160). A failed/interrupted erase leaves phase `Erasing` (by design, for resume). If an operator rebuild for the SAME projection becomes active, its delivery is deferred (`ProjectionUpdateOrchestrator.cs:859-870` → `Interrupt()`), leaving the operator row `Running`, and the erase resume returns `ActiveRebuild` before it can complete ⇒ phase never clears (permanent wedge; manual recovery only). Even without a rebuild, a failed erase defers all delivery for the scope until the admin re-runs the same operationId to completion. DECISION: gate/resume ordering, a phase lease/timeout, or accept-with-runbook.
- [x] [Review][Decision] TOCTOU: an admitted delivery write can recreate erased state after a completed erase (AC8) — orchestrator admits (`ProjectionUpdateOrchestrator.cs:253-256`) then writes (:279) + saves checkpoint (:292); the actor's `TryAdmitDeliveryWriteAsync` (`ProjectionLifecycleActor.cs:96-99`) is point-in-time with no in-flight-write tracking. Cross-replica: admit@Idle → full erase completes → the delayed write lands → recreates read model/checkpoint after `Success`. Contradicts AC8; this is the known limitation of the approved "gate the write" design and the unproven AC7/AC8 live seam. DECISION: accept as disclosed limitation with a follow-up hardening story, or redesign (write fence/lease).
- [x] [Review][Decision] AC7 cross-replica + AC12 authenticated-endpoint live evidence deferred — the only live suite mocks `IProjectionLifecycleGateway` and never registers the fixed-name `ProjectionLifecycleActor`; `DaprProjectionLifecycleGatewayTests` only asserts an NRE. So the persisted actor primitive (the story's headline concurrency guarantee — "a process-local lock is not accepted as proof") never runs end-to-end, and the AC12 authenticated→sequence-one E2E is decomposed (the Redis-level recovery MECHANISM is genuinely proven). Matches the story's own honest caveat. DECISION (central): accept the disclosed unit+mechanism substitution with a recorded waiver, or require one live cross-replica actor test + a stitched authenticated E2E (needs the Aspire host) before `done`.
- [x] [Review][Decision] Erase erases only caller-listed slots, not every aggregate-owned slot (AC4) — `ProjectionEraseCoordinator.cs:114-116` iterates `request.Slots` only; the registry-driven `CreateAggregateOwnedManifest` is never used. An under-specified request leaves sibling read models and reports `Success`. DECISION: is the caller authoritative for the slot list (AC11), or should the platform enumerate all owned slots (AC4 "every aggregate-owned")?
- [x] [Review][Decision] AC11 tenant-authorization filter + named Admin policy omitted — the controller uses `[Authorize]` + `EnsureGlobalAdministrator()` only (`AdminProjectionRebuildController.cs`); frozen AC11 lists Admin policy + tenant-authorization filter + forwarded creds + explicit global-admin ALL required. Disclosed as "aspirational"; global-admin-only is stricter (Operator denied, tested via denial-before-resolution + coordinator `DidNotReceive`). DECISION: record deliberate acceptance of the disclosed deviation, or add the filter/named policy.
- [x] [Review][Decision] Resume non-convergence if a `Complete` target reappears — `ProcessTargetAsync` skips recorded-`Complete` targets without re-reading (`ProjectionEraseCoordinator.cs:309-313`), while `VerifyAllAbsentAsync` re-reads live state (:368-397) ⇒ a reappeared target loops on `Incomplete` forever. Coupled to the deadlock/TOCTOU/marker items. DECISION: re-classify/re-erase recorded-`Complete` targets on resume vs. the current skip.
- [x] [Review][Decision] Active-rebuild gate is domain-wide, not projection-scoped (AC9) — `HasActiveOperatorRebuildForDomainAsync(tenant, domain)` (`ProjectionEraseCoordinator.cs:131`) over-blocks erasure of an unrelated projection while another projection in the domain rebuilds. Fail-closed/safe but stricter than AC9's per-projection wording (also feeds the deadlock item). DECISION: projection-scoped gate, or accept the stricter behavior.
- [x] [Review][Patch] No short-circuit on a failed target defeats "checkpoint-last" safety [src/Hexalith.EventStore.Server/Projections/ProjectionEraseCoordinator.cs:181] — the target loop (:181-217) erases read-models → rebuild row → delivery checkpoint UNCONDITIONALLY; aggregation happens only after (:221-234). A read-model `Conflict`/`Incomplete` still erases the rebuild row + delivery checkpoint (checkpoint then reads 0 via the marker) while the read model remains present ⇒ next delivery re-projects from sequence 0. Fix: stop erasing subsequent targets once one classifies non-`Complete` (never erase the delivery checkpoint after an earlier failure). Existing test `EraseAsync_ReadModelConditionalEraseReturnsFalse...` masks this by making rebuild+delivery absent.
- [x] [Review][Patch] `CompleteEraseAsync`/`RecordTargetOutcomeAsync` return value discarded → false `Success` while stuck `Erasing` [src/Hexalith.EventStore.Server/Projections/ProjectionEraseCoordinator.cs:252] — `_ = await CompleteEraseAsync(...)` (:252) and `_ = await RecordTargetOutcomeAsync(...)` (:316) drop the bool; a `false` complete (cross-replica operationId race) still returns `Success` (:256) while the actor remains `Erasing` ⇒ delivery deferred indefinitely. Fix: on `CompleteEraseAsync` false, return `Unknown`/`Incomplete` (resumable), not `Success`.
- [x] [Review][Patch] `ManifestDigest` ignored on resume [src/Hexalith.EventStore.Server/Actors/ProjectionLifecycleActor.cs:29] — the `Erasing` branch (:28-40) matches `OperationId` only; the persisted `ManifestDigest` (:45) is never compared, so the same operationId with a different `Slots` set is accepted as `Resume` and the coordinator drives the new targets. Fix: compare `request.ManifestDigest` vs `state.ManifestDigest` on resume; mismatch ⇒ `Conflict`.
- [x] [Review][Patch] Erase does not guarantee the migration marker → stale-checkpoint drift can re-arm [src/Hexalith.EventStore.Server/Projections/ProjectionCheckpointTracker.cs:234] — `ReadDeliveredSequenceAsync` seeds the scoped key (:212) then `MarkMigratedAsync` (:234); if the marker write fails post-seed, a later erase (deletes the scoped key, never writes the marker) lets the next read re-migrate the legacy value ⇒ `CheckpointDriftDetected` returns and sequence-one delivery is dropped (re-opens G3) for a recreated identity that had a legacy checkpoint. Fix: have the erase (delivery-checkpoint path) write the migration marker idempotently so a post-erase read returns 0 regardless of prior marker state.
- [x] [Review][Patch] Cheap verification gaps [tests] — (a) no test binds the erase key (`request.ProjectionName`) to the delivery-read key (`response.ProjectionType`): add a contract test asserting the single `GetProjectionScopedStateKey` helper is used by both so a name divergence cannot silently reopen G3; (b) the coordinator outer `catch → Unknown("unexpected")` (`ProjectionEraseCoordinator.cs:263-268`) is untested — add a gateway-throws test; (c) mixed multi-target precedence (`Conflict`+`Unknown`) is untested.
- [x] [Review][Defer] Retained legacy aggregate-wide checkpoint feeds the empty-stream drift branch [src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs:129] — deferred, consequence of the human-approved Option A retained-legacy-key: an erased/recreated identity with a retained legacy checkpoint that later reads an empty stream logs spurious `CheckpointDriftDetected` (diagnostic noise only; no mutation, no suppressed delivery).
- [x] [Review][Defer] `ProjectionUpdateOrchestrator` narrowed `public`→`internal` and dead erase surface [src/Hexalith.EventStore.Server/Projections/ProjectionEraseCoordinator.cs] — deferred, disclosed/justified: the class narrowing is verified to have no external consumer (DI via interfaces, no PublicAPI baseline); `IProjectionReadModelAddressFactory.CreateAggregateOwnedManifest` and `ProjectionEraseOutcomeKind.Denied` are currently unused (would be used if the slot-completeness decision adopts manifest-based erasure).

#### Patches applied (2026-07-13)

All 5 `[Review][Patch]` items above were applied and verified (176 related unit tests green: the 3 directly-affected classes 39/39 + 137 related, 0 failed; Release build clean, 0 warnings under TreatWarningsAsErrors; `git diff --check` clean):

- **F1** short-circuit — `ProjectionEraseCoordinator.EraseAsync` now processes targets in strict order and stops at the first non-`Complete` outcome (via a new ordered `EraseTarget` list), so a read-model/rebuild failure never erases a later target (esp. the delivery checkpoint). New test `EraseAsync_ReadModelFailsWhileLaterTargetsPresent_ShortCircuitsBeforeErasingCheckpoint`.
- **F2** actor result handling — `ProcessTargetAsync` now returns `Unknown` when `RecordTargetOutcomeAsync` is rejected; `EraseAsync` returns `Unknown("complete-unconfirmed")` when `CompleteEraseAsync` returns false instead of a false `Success`. New tests `EraseAsync_RecordTargetOutcomeRejected_...`, `EraseAsync_CompleteEraseRejected_ReturnsUnknownNotSuccess`.
- **F3** resume digest — `ProjectionLifecycleActor.BeginEraseAsync` refuses a same-operationId resume whose `ManifestDigest` differs (→ `Conflict`), with new log 5056. New test `BeginEraseAsync_SameOperationDifferentManifest_ConflictsWithoutResume`.
- **F4** marker durability — the projection-scoped delivery `TryEraseAsync` now ensures the migration marker on a successful erase (not on a refused newer-value erase), closing the drift re-arm window. Updated `TryEraseAsync_DeletesScopedKeyWithFirstWriteAndEnsuresMarker` + new `TryEraseAsync_RefusedByNewerEtag_DoesNotWriteMarker`.
- **F5** verification — added `EraseAsync_LifecycleGatewayThrowsUnexpectedly_ReturnsUnknownWithoutComplete` (outer-catch `Unknown`). Note: the short-circuit (F1) subsumes the mixed multi-target precedence gap (at most one non-`Complete` outcome now surfaces). The AC12 key-agreement guard (`request.ProjectionName` == `response.ProjectionType`) remains a cross-component concern folded into Decision D1/D7.

#### Decision resolution (2026-07-13, human-directed via `bmad-loop-resolve`)

The 8 `[Review][Decision]` items are **resolved** (interactive human decision; the frozen `spec-1-9` Review Triage Log is the authoritative contract amendment). Disposition: **fix the real-correctness defects (D1/D2/D7) now; accept the rest with tracked follow-ups.** Status stays `in-progress` until the three fixes land.

**Fix in this story — post-review remediation (RED→GREEN, one dev pass):**

- [x] **R1 (D1) — No-op-`Success` guard.** Coordinated erase of a slot with no registered canonical read-model writer must return `Unsupported` (reason `no-canonical-writer`) **before** mutation, never a no-op `Success`. Add a "declares a canonical writer" bit to the slot declaration/registry (`ProjectionReadModelSlotDeclaration` / `IProjectionSlotRegistry`) and gate the coordinator's manifest resolution (`ProjectionEraseCoordinator.cs:112-125`) on it. Test: erase of a registered-but-writerless slot ⇒ `Unsupported("no-canonical-writer")`, no state touched. _(The read-model canonical WRITE-path adoption itself is out of scope → follow-up FU1.)_
- [x] **R2 (D2) — Resume bypasses the active-rebuild gate.** The active-rebuild gate must apply only to a fresh `Begin`, not to a `Resume`. Learn the admission (Begin vs Resume) before applying the gate so a resume of an in-flight `operationId` (phase `Erasing`) converges even if a same-domain rebuild became active after `Begin`; a fresh `Begin` under an active rebuild still returns `ActiveRebuild` with no persisted `Erasing` phase. Touch points: `ProjectionEraseCoordinator.cs:127-162`. Tests: (a) interrupted erase + rebuild-now ⇒ resume completes; (b) fresh Begin + active rebuild ⇒ `ActiveRebuild`, actor stays `Idle`.
- [x] **R3 (D7) — Re-classify recorded-`Complete` targets on resume.** `ProcessTargetAsync` (`ProjectionEraseCoordinator.cs:319-323`) must re-read/re-classify a resumed target instead of short-circuiting to `Complete`, so a target recreated after being recorded `Complete` re-erases (or surfaces `Conflict`/`Incomplete`) and cannot loop forever against the `VerifyAllAbsentAsync` re-read (`:386-397`). Test: resume where a previously-`Complete` read-model key was recreated ⇒ re-erased ⇒ converges (or `Conflict` if newer), never an infinite `Incomplete`.

**Accepted with follow-ups (no 1.9 code change):**

- **D3 → FU2** TOCTOU write-after-erase (AC8): accepted disclosed residual; follow-up = in-flight-write fence/lease in the lifecycle actor.
- **D4 → FU3** Live AC7 cross-replica + AC12 authenticated E2E: accepted unit+mechanism substitution + recorded waiver; follow-up = full Aspire authenticated cross-replica E2E when the host is available.
- **D5** Caller-authoritative slot manifest: accepted as-is (matches AC11 logical-IDs-only request); `spec-1-9` AC reworded to "every caller-listed registered aggregate-owned slot".
- **D6** Global-admin-only boundary: accepted deviation; `spec-1-9` AC11 amended (named policy + tenant-filter not required; global-admin is stricter).
- **D8** Domain-wide active-rebuild gate: accepted as fail-closed/stricter than AC9; projection-scoped gate is an optional future refinement.

**Follow-up stories to spin (backlog):** FU1 — canonical read-model write-path adoption + write→erase conformance proof (relates to Tenants Story 4.7); FU2 — lifecycle-actor write fence/lease (D3); FU3 — Aspire authenticated cross-replica live E2E (D4).

R1–R3 landed green on 2026-07-14 (all configured suites + the Tier-3 LiveSidecar lane); 1.9 is complete against the amended contract and ready for review.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R4 — FR4 in the approved v6 planning sources.
- R5 — FR5 in the approved v6 planning sources.
- R6 — FR6 in the approved v6 planning sources.
- R9 — FR9 in the approved v6 planning sources.
- R12 — FR36 in the approved v6 planning sources.
- R13 — NFR2 in the approved v6 planning sources.
- R16 — NFR8 in the approved v6 planning sources.
- R20 — NFR16 in the approved v6 planning sources.
