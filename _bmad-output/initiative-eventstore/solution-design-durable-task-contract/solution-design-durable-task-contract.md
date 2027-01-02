---
title: "Solution Design: Post-7f5f4b8b Additive Durable Task Contract in Hexalith.EventStore"
template: solution-design
version: 1.0.0
category: decisions
status: final
created: "2027-01-02"
updated: "2027-01-02"
sources:
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
  - _bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md
  - docs/architecture/g1-durable-task-scope-decision.md
  - docs/architecture/candidates/eventstore-postgresql-state-stores.yaml
  - docs/architecture/production-profile-v2.md
  - deploy/dapr/statestore-postgresql.yaml
  - tools/release-packages.json
  - references/Hexalith.Platform/eng/durable-task-qualification/probe_state_store.py
  - src/Hexalith.EventStore.Client/Projections/IReadModelBatchStore.cs
  - src/Hexalith.EventStore.Client/Projections/DaprReadModelStore.cs
  - src/Hexalith.EventStore.Client/Projections/ReadModelBatchOptions.cs
  - src/Hexalith.EventStore.Client/Projections/ReadModelBatchValidation.cs
  - src/Hexalith.EventStore.Client/Projections/ReadModelBatchProtocol.cs
  - src/Hexalith.EventStore.Contracts/Authorization/EventStoreOperationIdentifiers.cs
  - src/Hexalith.EventStore.ServiceDefaults/Authentication/EventStoreWorkloadOperations.cs
  - src/Hexalith.EventStore.ServiceDefaults/Authentication/WorkloadJwtBearerEvents.cs
  - src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskAdmission.cs
  - src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskExecution.cs
  - src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskRecovery.cs
  - src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskStepCommitStore.cs
  - src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskStreamHeadKeys.cs
  - src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskTargetVerificationExtensions.cs
  - src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskWorkerIdentity.cs
  - src/Hexalith.EventStore.DomainService/DurableTasks/IDurableTaskStepCommitStore.cs
  - src/Hexalith.EventStore.Server/Actors/AggregateActor.DurableTasks.cs
  - src/Hexalith.EventStore.Server/Actors/DurableTaskAdmissionStepFenceVerifier.cs
  - src/Hexalith.EventStore.Server/Actors/IDurableTaskStepFenceVerifier.cs
  - src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs
  - src/Hexalith.EventStore.Testing/Fakes/FakeAggregateActor.cs
  - tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/DurableTaskPostgresqlLiveSidecarTests.cs
---

# Solution Design: Post-7f5f4b8b Additive Durable Task Contract in Hexalith.EventStore

## Table of Contents

- [Executive summary](#executive-summary) — decision headline, recommended base and commit disposition, sign-off ask
- [Problem and constraints](#problem-and-constraints) — post-`7f5f4b8b` vs `v8.0.0` (`2ecaf16c`) proof gaps (`PG-1`–`PG-7`), non-goals, inherited `AD-n` and `NFR` bounds
- [Options considered](#options-considered) — steelmanned trade-off matrix across status quo, additive contract, SemVer-major rewrite, and `7f5f4b8b`/`59f14fba9` lineage
- [Proposed solution](#proposed-solution) — component trust-boundary architecture, `PG-1`–`PG-6` contracts, `PG-7` SDK/Platform/Projects boundaries, and additive surface inventory
- [Integration and data flows](#integration-and-data-flows) — end-to-end sequence diagram, happy/failure/retry contracts, and consistency guarantees
- [Operational and security posture](#operational-and-security-posture) — workload authentication, zero-disclosure privacy, clock-skew fencing, and persisted evidence gates
- [Rollout and risks](#rollout-and-risks) — EventStore Owner authorization block, base-commit and commit-disposition rulings, acceptance/pending-decision matrix, rollout/rollback, and risks
- [Cost and effort](#cost-and-effort) — build/review effort, infrastructure footprint, and cross-team dependencies
- [Open questions](#open-questions) — unresolved owner decisions and needed-by milestones

## Executive summary

Hexalith.EventStore `v8.0.0` (`2ecaf16c`) introduced bounded private workflow intent, lease-expiry enforcement, and O(1) step-keyed commit primitives on `DurableTaskAdmission`, `DurableTaskExecution`, `DurableTaskStepCommitStore`, and `AggregateActor`. No Durable Task files changed between `2ecaf16c` and either `7f5f4b8b` (`fix: identity`) or `origin/main` (`fa079aeaa`). Downstream qualification against multi-target workflows and retained `state.postgresql/v1` storage identified seven concrete proof gaps (`PG-1` through `PG-7`) that `v8.0.0` does not close: private-intent-free single-candidate target verification, authenticated worker-to-lease binding under compare-and-set (CAS), atomic expected-stream-version guarded new admission preserving authorized retries, strict `TransactionQualified` enforcement with zero private recovery-manifest copies, guarded step-2 receipt persistence, explicit `IDurableTaskStepFenceVerifier` dependency-injection (DI) registration for `AggregateActor`, and explicit SDK vs. Platform (`state.postgresql/v1`) vs. Projects (`Setup`) ownership boundaries.

**Adopted design (`2027-01-02`):** Adopt Option 1 — the strictly additive Durable Task contract modeled in candidate commit `228b531b0` on top of **`origin/main` (`fa079aeaa`)**, retaining full binary, source, and wire compatibility with the `v8.0.0` (`2ecaf16c`) public-surface baseline and the existing 14-package release inventory ([release-packages.json](../../../tools/release-packages.json)). Every new capability is opt-in and fails closed when misused: legacy `v8.0.0` unbound callers continue functioning unchanged while worker-bound leases, strict `TransactionQualified` operations, and private target verification refuse downgrade or fallback.

**Why this beats the alternatives:** Keeping `v8.0.0` unchanged forces Projects and Platform to duplicate fencing and target-verification logic outside EventStore's CAS boundary, violating [AD-2 — Domain Modules Stay Domain-Centric](../architecture-eventstore/architecture-eventstore.md#ad-2---domain-modules-stay-domain-centric-adopted). A SemVer-major rewrite (`v9.0.0`) or direct PostgreSQL SQL inside EventStore violates [AD-1 — DAPR-Backed Hexagonal Event Sourcing](../architecture-eventstore/architecture-eventstore.md#ad-1---dapr-backed-hexagonal-event-sourcing-adopted) and [AD-11 — Release Is Manifest-Governed](../architecture-eventstore/architecture-eventstore.md#ad-11---release-is-manifest-governed-adopted) without closing any additional gap. Branching from `7f5f4b8b` violates the Hexalith.CiCd rule forbidding bases that predate delivered CI/CD policy (`b3caa95ae`) and drops `v8.2.1`/`v8.2.2` identity-binding fixes; adopting local `main` commit `59f14fba9` would reintroduce ten verified security and correctness defects across nine source files already remediated in `228b531b0`.

**Key trade-offs and anti-over-engineering boundaries accepted (`2027-01-02`):**
- **No cross-component ACID transactions:** Guarded admission, guarded step-2 receipt persistence, and strict `DurableTaskStepCommitStore` transactions stay scoped to a single isolated `TransactionQualified` Dapr state component ([AD-7](../architecture-eventstore/architecture-eventstore.md#ad-7---read-models-and-cursors-use-platform-seams-adopted), [AD-34](../architecture-eventstore/architecture-eventstore.md#ad-34---infrastructure-operations-are-dapr-qualified-adopted)); they do not span `AggregateActor`'s separate `statestore`. Lookup-first + fencing remains the cross-boundary protocol because external downstream owners require it anyway.
- **No `FakeAggregateActor` verifier duplication (`DEC-4`):** `AggregateActor` continues to fail closed unless the host explicitly opts into `AddDurableTaskStepFenceVerifier()` (composed hosts with read access to the isolated Durable Task store) or `AddDurableTaskStepFenceVerifier<TVerifier>()` (separate `eventstore` hosts using a remote verifier). `FakeAggregateActor` stays expiry/version-only; worker-bound actor fencing is tested directly against `AggregateActor` + `InMemoryStateManager`.
- **No `ProductionProfileV3` schema expansion:** Local `DurableTaskPostgresqlLiveSidecarTests` qualifies SDK mechanics against a disposable `state.postgresql/v1` container, whereas Platform keeps `deploy/dapr/production-profile.yaml` (`ProductionProfileV2`) limited to the `state.postgresql/v1` component, physical target, OpenBao secret, and OIDC issuer, and places `leaseDuration`, `ClockSkewSafetyMargin`, and `dependencyFailureBudget` in Platform's Durable Task host runtime configuration.

**Cost and risk headline:** Candidate commit `228b531b0` already implements the EventStore SDK changes and unit/live-sidecar tests (31 product files + 2 testing-library files + 18 test files), so EventStore work consists of branch isolation, API compatibility verification, and CI gate closure `[ASSUMPTION: ~1–2 engineer-days for EventStore PR isolation and CI verification, excluding Platform hosted qualification and Projects Setup integration]`. EventStore adds zero new NuGet packages, zero new Dapr exceptions, and zero schema migrations.

**Authorization status (`2027-01-02`):** EventStore Owner approved Option 1 in the [EventStore Owner Authorization Block](#eventstore-owner-authorization-block): `DEC-1` (`origin/main` `fa079aeaa` as sole product base), `DEC-2` product disposition (drop `59f14fba9`, isolate `228b531b0` onto a PR branch off `fa079aeaa` without `3073cae11`), and `DEC-4` (keep `FakeAggregateActor` expiry/version-only). Execution and qualification gates `DEC-3` (EventStore CI + `v8.0.0` compatibility), `DEC-5` (Platform hosted `state.postgresql/v1` + OIDC), `DEC-6` (Projects `Setup` adoption), and final disposition of BMAD tooling commits (`10ecb5c02`, `3073cae11`) remain tracked below. Per [AD-11](../architecture-eventstore/architecture-eventstore.md#ad-11---release-is-manifest-governed-adopted) and [AD-12](../architecture-eventstore/architecture-eventstore.md#ad-12---high-risk-verification-requires-persisted-evidence-adopted), design approval authorizes Phase 1 PR preparation only and is not delivery or release evidence.

## Problem and constraints

### Technical driver and verified baseline lineage

Commit `2ecaf16c` (`tag: v8.0.0`, `2026-12-26`) established the `v8.0.0` Durable Task public surface: bounded `DurableTaskPrivateIntent`, exclusive lease-expiry checks (`ExpiresAt > now`), O(1) `{taskId}/step/{number}` expected-version commits in `DurableTaskStepCommitStore`, and `IAggregateActor.SubmitDurableTaskStepAsync` / `LookupDurableTaskStepAsync` with `IDurableTaskStepFenceVerifier`. Git history confirms that zero files under `src/Hexalith.EventStore.DomainService/DurableTasks/` or `src/Hexalith.EventStore.Server/Actors/AggregateActor.DurableTasks.cs` changed across the 39 commits from `2ecaf16c` to `7f5f4b8b` (`fix: identity`, `2026-12-31`) or the 9 commits from `7f5f4b8b` to `origin/main` (`fa079aeaa`, `2027-01-01`).

Between `7f5f4b8b` and `origin/main` (`fa079aeaa`), `main` absorbed nine non-Durable-Task commits:
- `7790b3606` (`tag: v8.2.1`) and `9507b4168`: current-binding checks across `AggregateActor`, `CoordinatedCommandActor`, `CurrentBindingGuard`, admission, and replay.
- `1109e69be`: gateway error HTTP status and retry-hint preservation in `Hexalith.EventStore.Client`.
- `0c789325b`: Path C1 PostgreSQL trigger and benchmark dataset stream-metadata advancement.
- `e593fc157`, `8661a6bb0` (`tag: v8.2.2`), and `fa079aeaa`: `Hexalith.Tenants` source pin alignment on catalog `8.3.0`.
- `b3caa95ae`: delivered Hexalith.CiCd policy commit (`f64f13f4e76b166fb82c92cc1c6f68651be5259e`) updating `.github/hexalith-ci.json`, `.github/workflows/*.yml`, and `references/Hexalith.Builds`.
- `d803a1f5c`: root submodule sync.

### Verified proof gaps in scope (`PG-1` through `PG-7`)

This Solution Design covers **only** the seven verified post-`7f5f4b8b` (vs. `v8.0.0` / `2ecaf16c`) proof gaps:

| ID | Proof Gap | Verified Gap in `v8.0.0` (`2ecaf16c`) / `7f5f4b8b` |
| --- | --- | --- |
| **PG-1** | **Opt-in private single-target verification** | Existing `POST /internal/durable-tasks/v1/steps/lookup` (`DurableTaskStepLookupExtensions`) returns `DurableTaskStepLookupResult` including `PrivateIntent` and `RequestSha256`, derives a single deterministic target from public task metadata, and cannot answer single-candidate membership queries against private workflow intent without disclosing private intent over the wire. |
| **PG-2** | **Authenticated worker-to-lease association under CAS** | `DurableTaskExecution.TryAcquireAsync` generates a ULID `Owner` string but binds no authenticated worker identity (`WorkerId`) into the admission CAS row; a second worker possessing or replaying `Owner` + `Fence` is indistinguishable from the legitimate lease holder, and `DurableTaskRecovery` cannot fail closed against worker-bound leases. |
| **PG-3** | **Atomic expected-stream-version guarded new admission** | `DurableTaskAdmission.AdmitAsync` reserves the task-ID index and saves the admission row in two separate non-transactional writes with no atomic expected-stream-version guard, no `StaleStreamVersion` outcome, and no opaque non-bearer `DelegationProvenance` field preserved across authorized retries after stream advancement. |
| **PG-4** | **Strict `TransactionQualified` enforcement & zero private manifests** | `IReadModelBatchStore` exposes no `GetStoreProfile(storeName)` inspection method; `DurableTaskStepCommitStore` cannot reject non-atomic stores (`Resumable` or plain `IReadModelStore`), falls back to multi-key non-atomic writes, and enables `RetainManifestForRecovery` / `DiscoverableRecovery` in ways that copy `DurableTaskAdmissionState` (including `PrivateIntent`) into recovery-manifest keys. |
| **PG-5** | **Guarded step-2 receipt persistence** | `DurableTaskExecution.RunStepAsync` persists step receipts via single-key CAS on the admission row only; a post-commit confirmation step (step 2) cannot atomically condition receipt persistence on an unchanged aggregate stream head (`expectedStreamHead`), cannot transition to `NeedsAttention` (preserving step 1) when the head advances concurrently, and must still reject stale fences/expired leases while letting a replacement worker finalize an already-persisted checkpoint-2 receipt. |
| **PG-6** | **`IDurableTaskStepFenceVerifier` DI registration for `AggregateActor`** | `AggregateActor.SubmitDurableTaskStepAsync` resolves `IDurableTaskStepFenceVerifier` from `IServiceProvider` and fails closed when absent, yet `Hexalith.EventStore.Server` exposes no DI registration extension (`AddDurableTaskStepFenceVerifier`) and `DurableTaskStepSubmissionRequest` / `IDurableTaskStepFenceVerifier` carry no worker-binding (`LeaseOwner`, `WorkerId`) verification overload. |
| **PG-7** | **Exact SDK limits vs. Platform and Projects boundaries** | No single authoritative contract states EventStore's exact numeric/structural SDK bounds alongside Platform's retained `state.postgresql/v1` provider/runtime ownership and Projects' `Setup` domain ownership. |

### Explicit non-goals

1. **No repository mutations during RFC authoring:** This design modifies zero product code, zero dependency/submodule pins, zero story or ticket states, zero deployed routes or catalogs, and zero git branches or commits.
2. **No scheduler, discovery queue, or public task HTTP routes:** EventStore provides no background worker scheduler, no durable work-queue discovery, and no public admission/status/cancellation HTTP routes (all remain host/Platform/Projects responsibilities per [G-1 Durable Task scope decision](../../../docs/architecture/g1-durable-task-scope-decision.md)).
3. **No cross-component transactions:** EventStore never spans a single Dapr transaction across `AggregateActor`'s `statestore` and a separate Durable Task operational store, pub/sub, or external owner APIs ([AD-7](../architecture-eventstore/architecture-eventstore.md#ad-7---read-models-and-cursors-use-platform-seams-adopted), [AD-34](../architecture-eventstore/architecture-eventstore.md#ad-34---infrastructure-operations-are-dapr-qualified-adopted)).
4. **No breaking `v8.0.0` public-surface or package-inventory changes:** EventStore keeps the release package count at 14 ([release-packages.json](../../../tools/release-packages.json)) and keeps all `v8.0.0` (`2ecaf16c`) constructor, method, actor-method, and wire-envelope contracts backward-compatible ([NFR12](../prd-eventstore/prd-eventstore.md#7-cross-cutting-non-functional-requirements), [AD-11](../architecture-eventstore/architecture-eventstore.md#ad-11---release-is-manifest-governed-adopted)).
5. **No production promotion or qualification claim:** Adopting this Solution Design authorizes scoped EventStore implementation/PR governance only; it does not advance `deploy/dapr/production-profile.yaml`, `production-promoted`, or Projects `Setup` acceptance.

### Inherited constraints and binding invariants

| Handle & ID | Source | Binding Constraint on This Design |
| --- | --- | --- |
| DAPR infrastructure boundary (`AD-1`, `AD-34`) | [architecture-eventstore.md](../architecture-eventstore/architecture-eventstore.md#ad-1---dapr-backed-hexagonal-event-sourcing-adopted) | Product code uses Dapr state/actor abstractions (`IReadModelStore`, `IReadModelBatchStore`, `IActorStateManager`); zero database drivers, provider SQL, or provider credentials enter EventStore runtime packages. |
| Domain-centric modules (`AD-2`) | [architecture-eventstore.md](../architecture-eventstore/architecture-eventstore.md#ad-2---domain-modules-stay-domain-centric-adopted) | Reusable Durable Task primitives live in `Hexalith.EventStore.*`; `Hexalith.Projects` keeps `Setup` workflow semantics, private-intent schemas, and local membership callbacks only. |
| Fenced aggregate mutation (`AD-5`, `AD-25`) | [architecture-eventstore.md](../architecture-eventstore/architecture-eventstore.md#ad-5---admission-precedes-aggregateactor-owned-durable-event-mutation-adopted) | `AggregateActor` stays the sole event-append coordinator; stale, expired, or unbound fences fail closed before domain invocation or `StateManager.SaveStateAsync()`. |
| Single-component read-model transactions (`AD-7`, `FR5`) | [architecture-eventstore.md](../architecture-eventstore/architecture-eventstore.md#ad-7---read-models-and-cursors-use-platform-seams-adopted) | `TransactionQualified` batches execute inside one Dapr state component and prove completion by read-back; EventStore forbids `Resumable` fallback wherever a caller requests strict atomicity. |
| Topology and provider ownership (`AD-9`, `AD-26`) | [architecture-eventstore.md](../architecture-eventstore/architecture-eventstore.md#ad-9---apphost-and-dapr-yaml-change-together-adopted) | EventStore owns backend-neutral Dapr capability requirements and contract assertions; Platform owns concrete `state.postgresql/v1` component composition, credentials, and hosted qualification. |
| Fail-closed HTTP & workload auth (`AD-10`, `AD-27`, `AD-28`, `AD-36`, `NFR1`, `NFR2`, `NFR3`, `NFR17`) | [architecture-eventstore.md](../architecture-eventstore/architecture-eventstore.md#ad-36---internal-callers-prove-workload-identity-with-scoped-assertions-adopted), [prd-eventstore.md](../prd-eventstore/prd-eventstore.md#7-cross-cutting-non-functional-requirements) | Internal endpoints enforce `APP_API_TOKEN` channel auth (`AD-28`) plus a scoped workload JWT assertion (`AD-36`) validated under `JwtBearerAuthenticationContract` (`AD-10`, `NFR3` 60s JWT skew and algorithm allowlist) with canonical tenant binding (`AD-27`, `NFR2`); EventStore excludes sensitive payloads from responses, logs, and telemetry. |
| Compatibility & persisted evidence (`AD-11`, `AD-12`, `NFR7`, `NFR12`) | [architecture-eventstore.md](../architecture-eventstore/architecture-eventstore.md#ad-11---release-is-manifest-governed-adopted), [prd-eventstore.md](../prd-eventstore/prd-eventstore.md#7-cross-cutting-non-functional-requirements) | Every public surface remains additive against `v8.0.0` (`2ecaf16c`); readiness proof requires persisted-state and live-sidecar assertions, not mocks alone. |
| Hexalith.CiCd branch base policy | `AGENTS.md` (`hexalith-cicd`) | Every product branch starts from current `origin/main` (`fa079aeaa`) after `b3caa95ae`; Hexalith.CiCd forbids reusing a base that predates delivered CI/CD changes. |

## Options considered

This RFC evaluates four realistic architectural and lineage options, including retaining the `v8.0.0` status quo.

| Option | Strengths | Costs & Risks | AD / NFR Fit |
| --- | --- | --- | --- |
| **Option 0 — Status quo (keep `v8.0.0` / `2ecaf16c` unchanged)** | Zero EventStore code churn, zero compatibility risk, immediate package availability on `v8.2.2`. | Leaves all seven proof gaps open: verifiers must either read raw `PrivateIntent` via `/steps/lookup` (violating zero-disclosure) or bypass EventStore; workers cannot bind authenticated identities under lease CAS; Projects cannot guard new admissions or step-2 receipts against stream head races atomically; `DurableTaskStepCommitStore` silently allows non-atomic fallback and recovery-manifest copies of private intent; hosts lack DI registration for `IDurableTaskStepFenceVerifier`. Pushes duplicated persistence plumbing into Projects and Platform. | **Fails** `AD-2`, `AD-10`, `AD-34`, `NFR1`, `NFR7`. |
| **Option 1 — Additive post-`7f5f4b8b` contract on `origin/main` (`fa079aeaa`) via `228b531b0` (Recommended)** | Closes all seven gaps (`PG-1`–`PG-7`) within EventStore's existing CAS and `ReadModelBatch` primitives. Strictly additive against `v8.0.0` (`2ecaf16c`) with fail-closed default interface methods (DIMs) and zero breaking changes to the 14-package inventory. Bases directly on `origin/main` (`fa079aeaa`), preserving `b3caa95ae` CI/CD policy and `v8.2.1`/`v8.2.2` identity fixes while dropping all ten defects found in `59f14fba9`. Verified by focused unit tests and live dual-sidecar `state.postgresql/v1` restart tests. | Adds two optional `DataMember` properties on `DurableTaskStepSubmissionRequest`, one `EventStoreOperationIdentifiers` constant, one opt-in internal endpoint, and additive overloads across `DomainService`/`Server`/`Client`. Requires cherry-picking `228b531b0` onto `origin/main` without `3073cae11` (BMAD tooling) and still requires Platform hosted `state.postgresql/v1` qualification before production promotion. | **Passes** `AD-1`, `AD-2`, `AD-5`, `AD-7`, `AD-9`–`AD-12`, `AD-25`–`AD-28`, `AD-34`, `AD-36`, `NFR1`–`NFR3`, `NFR7`, `NFR12`. |
| **Option 2 — SemVer-major `v9.0.0` rewrite (drop unbound `v8.0.0` APIs or unify into `AggregateActor` / direct SQL)** | Eliminates legacy unbound `v8.0.0` overloads and `Resumable` compatibility branches in one sweep; direct SQL could theoretically join actor and task tables in one DB transaction. | Forces an unscheduled SemVer-major release breaking `v8.0.0` consumers (`NFR12`); coupling Durable Task state into `AggregateActor`'s `statestore` violates `AD-5` per-app actor-state isolation (`statestore` is scoped exclusively to `eventstore`), and any direct SQL in EventStore C# violates `AD-1` and `AD-34`. | **Fails** `AD-1`, `AD-5`, `AD-11`, `AD-34`, `NFR12`. |
| **Option 3 — Base directly on `7f5f4b8b` or adopt unrefined local `main` commit `59f14fba9`** | Basing on `7f5f4b8b` isolates the diff from the nine post-`7f5f4b8b` commits; `59f14fba9` sits on local `main`. | Basing on `7f5f4b8b` directly violates Hexalith.CiCd's branch-base rule (`b3caa95ae` is missing), omits `v8.2.1`/`v8.2.2` identity-binding security fixes (`7790b3606`, `9507b4168`), and reverts the `Tenants 8.3.0` pin (`fa079aeaa`). Adopting `59f14fba9` ships **ten verified security and correctness defects across nine source files** (clock-source split in `CommitStepReceiptGuardedAsync`, `DurableTaskRecovery` failing to clear/reject `WorkerId`, missing `RequireTransactionQualified` guards in `AppendNonTaskEventsAsync`, missing `int.MaxValue` timer clamp and lease-loss OCE translation in `ExecuteGuardedBatchAsync`, pre-auth JSON binding and duplicate JWT claim acceptance via `FindFirst` in `DurableTaskTargetVerificationExtensions`, silent worker-binding downgrade on `IDurableTaskStepCommitStore` and `IDurableTaskStepFenceVerifier` DIMs, `leaseOwner == null` acceptance on worker-bound executions in `DurableTaskAdmissionStepFenceVerifier`, `AggregateActor` bypassing custom 12-param verifiers when `LeaseOwner`/`WorkerId` are null, and missing `DaprReadModelStoreDecorator.GetStoreProfile` override) plus local BMAD commit `10ecb5c02`. | **Fails** `AD-10`, `AD-11`, `NFR1`, `NFR7`, and Hexalith.CiCd branch policy. |

**Why Option 1 wins:** Option 1 is the only path that closes all seven verified proof gaps without breaking `v8.0.0`, violating `AD-1`/`AD-5`/`AD-34`, regressing post-`7f5f4b8b` security fixes, or shipping the ten defects verified in `59f14fba9`.

### Mechanism-level trade-offs and over-engineering avoided (Option 1)

| Option / Mechanism | How It Works | Deliberate Pragmatic Boundary (Over-Engineering Avoided) |
| --- | --- | --- |
| **Option 0 (Status quo)** | Leaves `v8.0.0` (`2ecaf16c`) untouched; pushes target checks, worker identity, and head guards into Platform/Projects wrappers outside EventStore's CAS. | Cannot make EventStore's internal `admissionKey + indexKey + headKey` or step-2 receipt writes atomic without violating `AD-2`, and forces `/steps/lookup` to disclose `PrivateIntent`. |
| **Option 1 — `PG-1` Target verify** | Opt-in `POST /internal/durable-tasks/v1/steps/verify-target` reuses `AddEventStoreWorkloadScheme`, verifies all auth/lease/worker/deadline guards first, then calls a local in-process `VerifyTargetAsync` delegate with `PrivateIntent` in trusted host memory and returns a narrow 13-field `200` or empty `404` (`no-store`). | Avoids a target query DSL, synced target read model, or remote verification callback protocol. |
| **Option 1 — `PG-2` Worker CAS** | Adds one nullable `WorkerId` field to `DurableTaskExecutionState` and binds `(Owner, WorkerId, Fence + 1, ExpiresAt)` in the existing single-row admission CAS; legacy DIMs and `DurableTaskRecovery` fail closed. | Avoids a separate lease-registry table, distributed lock service, or cryptographic lease tokens. |
| **Option 1 — `PG-3` & `PG-5` Stream-head guards** | Reuses `ReadModelBatch` in one `TransactionQualified` component: 3 keys (`admissionKey`, `indexKey`, `headKey`) for new admission (checking existing committed task first so retries survive head advance) and 2 keys (`admissionKey`, `headKey`) for new step-2 receipts (moving to `NeedsAttention` on head advance while keeping step-1 events intact). | Avoids two-phase sagas, advisory DB locks, event-stream compensation/rollback, and cross-component ACID transactions spanning `statestore`. |
| **Option 1 — `PG-4` Strict `TransactionQualified`** | Adds `IReadModelBatchStore.GetStoreProfile(storeName)` and enforces `RequireTransactionQualified` before writes; disables `DiscoverableRecovery`/`RetainManifestForRecovery` under `TransactionQualified` so `ReadModelBatchProtocol` writes only a `<= 16 KiB` content-free marker and zero `OriginalManifest` copies. | Avoids building a second batch engine or a per-manifest field-encryption layer. |
| **Option 1 — `PG-6` Actor verifier DI** | Adds opt-in `AddDurableTaskStepFenceVerifier()` (composed hosts) and `<TVerifier>()` (separate `eventstore` hosts) plus a fail-closed 12-param DIM on `IDurableTaskStepFenceVerifier`. Keeps `FakeAggregateActor` expiry/version-only (`DEC-4`). | Avoids mounting domain state inside default `eventstore` server startup (`AD-5`), breaking `IAggregateActor`, or duplicating `AggregateActor` fencing inside `FakeAggregateActor`. |
| **Option 1 — `PG-7` Provider & envelope split** | Keeps `deploy/dapr/production-profile.yaml` (`ProductionProfileV2`) strictly to component, physical target, OpenBao secret, and OIDC issuer; places `leaseDuration`, `ClockSkewSafetyMargin`, and `dependencyFailureBudget` in Platform's Durable Task host runtime config. | Avoids inventing a `ProductionProfileV3` schema solely for Durable Task runtime knobs. |
| **Option 2 (SemVer-major `v9.0.0`)** | Removes unbound `v8.0.0` overloads and `Resumable` paths, or unifies task and actor storage via `statestore` / direct SQL. | Breaks `v8.0.0` consumers (`NFR12`) and violates `AD-1`/`AD-5`/`AD-34` while still needing lookup-first recovery for external downstream owners (e.g., Folders). |
| **Option 3 (`7f5f4b8b` or `59f14fba9`)** | Branches from `7f5f4b8b` (9 commits behind `origin/main`) or pushes local `main` (`10ecb5c02` + `59f14fba9`). | Violates Hexalith.CiCd branch policy (`b3caa95ae`), drops `v8.2.1`/`v8.2.2` security fixes, or ships 10 verified defects across 9 source files. |

## Proposed solution

### Component and trust-boundary architecture

```mermaid
flowchart TB
    subgraph ProjectsHost["Projects Setup Host (Domain Module — AD-2)"]
        SetupIngress["Setup Admission & Orchestration<br/>(IDurableTaskAdmissionAuthorizer, Setup intent schema)"]
        VerifyCallback["Trusted Local Host Callback<br/>(VerifyTargetAsync — in-memory only, zero recursive calls)"]
        WorkerHost["Authenticated Worker Host<br/>(DurableTaskWorkerIdentity.FromAuthenticatedPrincipal)"]
    end

    subgraph PlatformBoundary["Platform-Owned Runtime & Verifier (AD-9, AD-26, AD-36)"]
        OIDC["Production OIDC Authority<br/>(RFC 9396 workload assertions)"]
        Verifier["Platform Delegation Verifier<br/>(Calls /internal/durable-tasks/v1/steps/verify-target)"]
        PgRetained[("Retained state.postgresql/v1<br/>Isolated Durable Task component<br/>(TransactionQualified, keyPrefix=none)")]
        ActorPg[("Separate Actor statestore<br/>state.postgresql/v1<br/>(eventstore-only scope — AD-5)")]
    end

    subgraph EventStoreSDK["Hexalith.EventStore SDK (Owner-Neutral, Additive v8.0.0+)"]
        TargetEp["POST /internal/durable-tasks/v1/steps/verify-target<br/>(AD-28 APP_API_TOKEN + AD-36 X-Hexalith-Workload-Assertion)<br/>Returns narrow 200 OK or empty 404 + no-store"]
        Admission["DurableTaskAdmission<br/>(Guarded AdmitAsync, VerifyPendingStepTargetAsync,<br/>CommitStepReceiptGuardedAsync)"]
        Execution["DurableTaskExecution<br/>(Worker-bound TryAcquireAsync, RunStepAsync,<br/>CompleteAsync)"]
        CommitStore["DurableTaskStepCommitStore<br/>(Strict TransactionQualified, ClockSkewSafetyMargin,<br/>RequireRunningStatus, zero private manifests)"]
        BatchStore["DaprReadModelStore / IReadModelBatchStore<br/>(GetStoreProfile -> TransactionQualified)"]
    end

    subgraph EventStoreServer["Hexalith.EventStore.Server (Actor Host)"]
        FenceDI["AddDurableTaskStepFenceVerifier() (composed host)<br/>or AddDurableTaskStepFenceVerifier&lt;TVerifier&gt;() (separate host)"]
        FenceVerifier["IDurableTaskStepFenceVerifier<br/>(DurableTaskAdmissionStepFenceVerifier or remote verifier)"]
        Actor["AggregateActor.SubmitDurableTaskStepAsync<br/>(Fails closed without verifier; commits events + receipt)"]
    end

    SetupIngress -->|"AdmitAsync(options: PrivateIntent,<br/>DelegationProvenance, ExpectedStreamVersion)"| Admission
    WorkerHost -->|"TryAcquireAsync(taskId, DurableTaskWorkerIdentity)"| Execution
    WorkerHost -->|"RunIrreversibleStepAsync / RunStepAsync(expectedStreamHead)"| Execution
    WorkerHost -->|"SubmitStepAsync / RecordRejectionAsync (WorkerId)"| CommitStore
    WorkerHost -->|"SubmitDurableTaskStepAsync (LeaseOwner, WorkerId)"| Actor

    OIDC -->|"Signed workload JWT<br/>(eventstore:durable-task-target-verify)"| Verifier
    Verifier -->|"Single candidate (TargetDomain, TargetId, Action, Phase)"| TargetEp
    TargetEp -->|"VerifyPendingStepTargetAsync"| Admission
    Admission -->|"In-process DurableTaskTargetVerificationContext<br/>(PrivateIntent stays in trusted host memory)"| VerifyCallback

    Execution --> Admission
    Admission --> BatchStore
    CommitStore --> BatchStore
    BatchStore -->|"Single-component Dapr state transaction<br/>(zero recovery manifests)"| PgRetained

    FenceDI -.->|"Registers"| FenceVerifier
    Actor -->|"VerifyAsync(12-param)"| FenceVerifier
    FenceVerifier -->|"Strong read (composed) or authenticated lookup (remote)"| Admission
    Actor -->|"IActorStateManager.SaveStateAsync()"| ActorPg
```

### PG-1 — Opt-in owner-neutral single-candidate target verification

**Surface & registration (`Hexalith.EventStore.Contracts`, `ServiceDefaults`, `DomainService`):**
- Operation constant: `EventStoreOperationIdentifiers.DurableTaskTargetVerify = "eventstore:durable-task-target-verify"` (forwarded via `EventStoreWorkloadOperations.DurableTaskTargetVerify`).
- Route constant: `DurableTaskTargetVerificationExtensions.TargetVerifyPath = "/internal/durable-tasks/v1/steps/verify-target"`.
- Config section: `DurableTaskTargetVerificationExtensions.WorkloadSection = "Authentication:DurableTaskTargetVerification"`; authentication scheme `"EventStoreDurableTaskTargetVerification"`.
- Host opt-in: `services.AddDurableTaskTargetVerification()` registers the workload scheme (enforcing `AD-28` `APP_API_TOKEN` + `AD-36` workload JWT) and operation policy; `endpoints.MapDurableTaskTargetVerification(params DurableTaskTargetVerificationGrant[] grants)` maps the POST endpoint keyed by exact `(CallerWorkload, AdmissionOperation, StepNumber, TargetDomain)` tuples with non-negative `ClockSkewSafetyMargin`.
- **Wire request contract:** Callers send `dapr-api-token` (`APP_API_TOKEN`) and `X-Hexalith-Workload-Assertion` (never `Authorization`, which `WorkloadJwtBearerEvents` rejects with `CredentialConflict`), `Content-Type: application/json`, and a `DurableTaskTargetVerificationRequest` JSON body containing 11 required properties (`TaskId`, `StepKey`, `AdmissionOperation`, `RequestSha256`, `TenantId`, `OriginalActorId`, `TargetDomain`, `TargetId`, `Fence`, `LeaseOwner`, `WorkerId`) plus 2 optional properties (`Action`, `Phase`).

**Strict evaluation order & fail-closed guarantees (`DurableTaskTargetVerificationExtensions`, `DurableTaskAdmission.VerifyPendingStepTargetAsync`):**
1. The handler sets `Cache-Control: no-store` immediately before authentication, body parsing, or evaluation so every `200 OK` and `404 NotFound` handler response is non-cacheable.
2. The handler authenticates under the dedicated workload scheme BEFORE parsing JSON, requiring exact `eventstore:durable-task-target-verify` operation claim, a single non-empty `eventstore:workload` claim (`TryReadSingleClaim`, canonicalized by `WorkloadAssertionEvaluator`), a single non-empty `eventstore:bound-tenant` claim (`TryReadSingleClaim`, canonicalized by `WorkloadAssertionEvaluator`), and a JSON content type (`HasJsonContentType()`). Any malformed JSON or missing/mismatched claim returns an empty HTTP `404` (never HTTP `400` or an error oracle).
3. The handler verifies `request.TenantId == bound-tenant`, parses canonical `{taskId}/step/{number}`, and looks up the exact `(workload, AdmissionOperation, stepNumber, TargetDomain)` grant.
4. `DurableTaskAdmission.VerifyPendingStepTargetAsync` verifies ALL EventStore guards BEFORE invoking `isMemberAsync`:
   - Valid non-empty fields, canonical `WorkerId` (`<= 256` chars trimmed), `Fence > 0`, canonical 64-char lowercase hex `RequestSha256`.
   - Committed admission exists via index (`ResolveCommittedStateAsync`), `PreparedStep == null` (refuses legacy `DurableTaskRecovery` rows), exact `TenantId`, `OriginalActorId`, `AdmissionOperation`, and constant-time `CryptographicOperations.FixedTimeEquals` on `RequestSha256`.
   - Active pending step: `Status == DurableTaskStatus.Running` (strictly refuses `WaitingForDependency`, `NeedsAttention`, `Pending`, `Cancelled`, `Succeeded`, `Rejected`, `Failed`), `EffectPending == true`, and `Checkpoint == stepNumber - 1`.
   - Exact worker-bound lease: `execution.Fence == request.Fence`, `execution.Owner == request.LeaseOwner`, `execution.WorkerId != null` (refuses unbound legacy `v8.0.0` leases), `execution.WorkerId == request.WorkerId`, and `IsWithinExclusiveDeadline(expiresAt, clockSkewSafetyMargin, now)` (`expiresAt > now` AND `expiresAt - now > clockSkewSafetyMargin`).
5. Only after every guard passes does EventStore invoke `isMemberAsync(DurableTaskTargetVerificationContext, ct)` in trusted host memory with `PrivateIntent`, `DelegationProvenance`, `Progress`, and verified single-candidate fields (`TargetDomain`, `TargetId`, optional `Action`, optional `Phase`).
6. After `isMemberAsync` returns `true`, EventStore rechecks `IsWithinExclusiveDeadline` against `_time.GetUtcNow()` to catch lease expiry during callback execution.
7. **Zero private-intent serialization (success and refusal):** `DurableTaskTargetVerificationResult` contains ONLY `Matched` plus (when matched) `TenantId`, `OriginalActorId`, `AdmissionOperation`, `TaskId`, `StepNumber`, `StepKey`, `Fence`, `LeaseExpiresAt`, `TargetDomain`, `TargetId`, `Action`, and `Phase`. `DurableTaskTargetVerificationResult` structurally omits `PrivateIntent`, `DelegationProvenance`, `LeaseOwner`, `RequestSha256`, `Receipts`, and failure-reason strings. On every refusal, the endpoint returns `Results.NotFound()` with an empty body (`DurableTaskTargetVerificationResult.NotMatched` in-process). `PrintMembers` overrides on `DurableTaskTargetVerificationContext`, `DurableTaskTargetVerificationRequest`, `DurableTaskGuardedAdmissionOptions`, `DurableTaskDelegationProvenance`, `DurableTaskPrivateIntent`, `DurableTaskWorkerSnapshot`, and `DurableTaskAdmissionState` replace `PrivateIntent` and `DelegationProvenance` with `Has*` booleans (`DurableTaskTargetVerificationContext` and `DurableTaskTargetVerificationRequest` also redact `LeaseOwner`; `DurableTaskTargetVerificationRequest` also redacts `RequestSha256`; `DurableTaskGuardedAdmissionOptions` also redacts `ConfirmationToken`). Because `DurableTaskAdmissionState`, `DurableTaskTargetVerificationContext`, and `DurableTaskWorkerSnapshot` still format nested `Task` (`RequestSha256`) and `DurableTaskLease`/`DurableTaskStepSubmissionRequest` carry no `PrintMembers` override, hosts must never log raw admission-state, lease, or submission records.

### PG-2 — Authenticated worker-to-lease association under CAS

**Types & CAS binding (`DurableTaskWorkerIdentity`, `DurableTaskExecution`, `DurableTaskExecutionState`, `DurableTaskLease`, `DurableTaskRecovery`):**
- `DurableTaskWorkerIdentity` enforces canonical worker identity creation exclusively through:
  - `CreateVerified(string workerId)` (non-empty, trimmed, `<= 256` chars), or
  - `FromAuthenticatedPrincipal(ClaimsPrincipal principal, string? instanceClaimType = null)` (requires `principal.Identity.IsAuthenticated == true`, exactly one canonical `eventstore:workload` claim, optional single canonical instance claim formatted as `{workload}:{instance}`, total length `<= 256`).
- `DurableTaskExecution.TryAcquireAsync(CommittedDurableTaskAdmission task, DurableTaskWorkerIdentity worker, ct)` and `TryAcquireAsync(string taskId, DurableTaskWorkerIdentity worker, ct)` generate a fresh ULID `Owner` and atomically persist `{ Owner, WorkerId = worker.WorkerId, ExpiresAt = now + leaseDuration, Fence = current.Fence + 1, Status = Running }` inside the single admission-row ETag CAS (`UpdateExecutionAsync`).
- **A/B independent, C refused, stale worker refused:**
  - **Worker A** acquires `(Owner_A, WorkerId = "worker-a", Fence = 1)` and executes steps independently. While `ExpiresAt > now`, **Worker B** receives `null` from `TryAcquireAsync`, and passing a spoofed lease (`leaseA with { WorkerId = "worker-b" }` or `WorkerId = null`) to `DurableTaskExecution` throws `InvalidOperationException`.
  - `DurableTaskAdmission.WorkerMatches` refuses **Worker C** (foreign/unauthorized worker or caller omitting `WorkerId`) fail-closed across `DurableTaskExecution.UpdateOwnedAsync`, `DurableTaskAdmission.IsStepExecutionActiveAsync`, `DurableTaskStepCommitStore.SubmitStepAsync`/`RecordRejectionAsync`, `DurableTaskAdmission.VerifyPendingStepTargetAsync`, and `DurableTaskAdmissionStepFenceVerifier.VerifyAsync`.
  - After `ExpiresAt <= now`, **Worker B** acquires independently under CAS with a distinct `(Owner_B, WorkerId = "worker-b", Fence = 2)`. **Stale Worker A** (fence 1) is permanently refused across all execution, commit, target-verification, and actor paths.
- **Release cleanup & legacy isolation:** Every lease-releasing transition (`CompleteAsync`, `CancelAsync`, `RequireAttentionAsync`, `RejectAsync`, dependency budget exhaustion) clears `Owner = null`, `WorkerId = null`, and `ExpiresAt = null`, validated by `DurableTaskExecutionState.IsConsistent`. Legacy `DurableTaskRecovery` sets `WorkerId = null` on claim and requires `execution.WorkerId is null && lease.WorkerId is null` in `Owns(...)`, preventing legacy recovery code from mutating worker-bound leases.
- **Fail-closed default interface methods (DIMs):** `IDurableTaskStepCommitStore.RecordRejectionAsync(..., string workerId, ...)` throws `NotSupportedException` by default (never silently downgrading to unbound rejection).

### PG-3 — Atomic expected-stream-version guarded new admission preserving authorized retries

**Types & outcome (`DurableTaskDelegationProvenance`, `DurableTaskExpectedStreamVersion`, `DurableTaskGuardedAdmissionOptions`, `DurableTaskAdmissionOutcome.StaleStreamVersion`):**
- `DurableTaskDelegationProvenance(string Payload, int MaxBytes)` validates `MaxBytes > 0`, non-whitespace payload, UTF-8 byte count `<= MaxBytes`, and rejects any payload whose `TrimStart()` begins with `"Bearer "` (case-insensitive) to prevent raw bearer-token persistence.
- `DurableTaskGuardedAdmissionOptions` combines optional `PrivateIntent`, `DelegationProvenance`, `ExpectedStreamVersion`, `ConfirmationToken`, and `MaxCombinedPrivateBytes` (enforcing combined UTF-8 byte length across both private fields before any storage I/O).
- **Pre-storage fail-closed validation:** `DurableTaskAdmission.AdmitAsync(scope, requestSha256, options, ct)` validates scope, SHA-256 digest, options, tenant match (`ExpectedStreamVersion.Target.TenantId == scope.TenantId`), and `DurableTaskStreamHeadKeys.RequireTransactionQualified(_store, _storeName)` (when `ExpectedStreamVersion` is set) before touching storage.
- **Retry preservation:** Inside the admission loop, EventStore reauthorizes the caller and checks `entry.Value?.Task` BEFORE evaluating `ExpectedStreamVersion`:
  - Existing task with matching `RequestSha256` -> returns `(Admitted, original)` even when the aggregate stream head has since advanced past `ExpectedStreamVersion`, without overwriting original `PrivateIntent` or `DelegationProvenance`.
  - Existing task with differing `RequestSha256` -> returns `Conflict`.
  - Denied authorization -> returns `Denied`; missing/invalid required confirmation -> returns `RenewConfirmation`.
- **Atomic 3-key new admission (`TransactionQualified` only):** Reads `headKey = durable-task-stream-head-v1-{sha256([tenant, domain, aggregateId])}`. If `(headEntry.Value?.Version ?? 0) != ExpectedVersion`, returns `StaleStreamVersion` with zero writes. Otherwise executes one `ReadModelBatch` (`DiscoverableRecovery = false`, `RetainManifestForRecovery = false`) containing:
  1. `admissionKey` (`CreateOnly` or `Match(entry.ETag)` when consuming confirmation), storing `Task`, `PrivateIntent`, and `DelegationProvenance`;
  2. `IndexKey(candidateTaskId)` (`CreateOnly`);
  3. `headKey` (`CreateOnly` with `EmptyHead` when `Version == 0`, or `Match(headEntry.ETag)` when `Version > 0`).
- **Race reconciliation:** If a competing writer advances the stream head before commit (both at `Version == 0` via `CreateOnly` collision and at `Version > 0` via ETag mismatch), the database rolls back all three keys atomically and `AdmitAsync` returns `StaleStreamVersion` with zero persisted admission or index rows. On `Incomplete`/`Indeterminate`, `AdmitAsync` reads back `admissionKey` for exact `candidateTaskId` before throwing `IOException`.
- **Companion non-task write tolerance:** Because guarded admission touches `headKey` at an unchanged version, `DurableTaskStepCommitStore.AppendNonTaskEventsAsync` retries up to `MaxNonTaskHeadContentionRetries` (8) on `ReadModelBatchStatus.Conflict` when re-read `Version == expectedVersion`.

### PG-4 — Strict `TransactionQualified` enforcement rejecting non-atomic fallback and private recovery-manifest copies

**Store profile exposure (`IReadModelBatchStore`, `DaprReadModelStore`, `InMemoryReadModelStore`, `DaprReadModelStoreDecorator`):**
- `IReadModelBatchStore.GetStoreProfile(string storeName)` defaults to `ReadModelBatchStoreProfile.Resumable` for backward compatibility with external `v8.0.0` implementations.
- `DaprReadModelStore`, `InMemoryReadModelStore`, and `DaprReadModelStoreDecorator` override `GetStoreProfile(storeName)` to return `_options.GetProfile(storeName)` (never silently downgrading decorated stores to `Resumable`).
- `DurableTaskStreamHeadKeys.RequireTransactionQualified(store, storeName)` throws `InvalidOperationException` whenever `store` does not implement `IReadModelBatchStore` or `GetStoreProfile(storeName) != ReadModelBatchStoreProfile.TransactionQualified`.

**Strict enforcement & zero private recovery-manifest copies (`DurableTaskStepCommitOptions`, `DurableTaskStepCommitStore`):**
- New constructor overload `DurableTaskStepCommitStore(store, storeName, admission, timeProvider, DurableTaskStepCommitOptions options)` validates `options` (`RequireTransactionQualified`, `ClockSkewSafetyMargin >= 0`, `RequireRunningStatus`) and fails fast at construction via `RequireTransactionQualified` when `RequireTransactionQualified == true`.
- Every write path (`SubmitStepAsync`, `RecordRejectionAsync`, and `AppendNonTaskEventsAsync`) re-checks `RequireTransactionQualified` before executing batch or non-batch writes; non-atomic `Resumable` and `TryCommitWithoutBatchStoreAsync` fallbacks are unreachable when `RequireTransactionQualified == true`.
- **Zero private recovery-manifest copies:** In `DurableTaskStepCommitStore`, `bool recoverable = !isTransactionQualified && _store is IReadModelRecoveryScopeStore;`. Under `TransactionQualified`, `DiscoverableRecovery = false`, `RetainManifestForRecovery = false`, and `RecoveryRequestDigest = null` across `AdmitAsync`, `CommitStepReceiptGuardedAsync`, `SubmitStepAsync`, `RecordRejectionAsync`, and `AppendNonTaskEventsAsync`. In [ReadModelBatchProtocol.cs](../../../src/Hexalith.EventStore.Client/Projections/ReadModelBatchProtocol.cs), `PrepareMarkerAsync` sets `OriginalManifest = null` whenever `OwnerSelection`, `OwnerSelections`, and `RetainManifestForRecovery` are unset/false — writing only a content-free marker (`ScopeHash`, `BatchId`, `Fingerprint`, `Status`, and operation `{Ordinal, Key, IsDelete}` metadata). `PrivateIntent` and `DelegationProvenance` persist ONLY in the single canonical `admissionKey` row.
- **Lease-deadline & skew enforcement:** `ReadActiveAdmissionAsync` checks `IsWithinExclusiveDeadline(expiresAt, _options.ClockSkewSafetyMargin, now)` and `_options.RequireRunningStatus`. `ExecuteGuardedBatchAsync` links a `CancellationTokenSource` using `remaining = (expiresAt - now) - ClockSkewSafetyMargin` (clamped to `TimeSpan.FromMilliseconds(int.MaxValue)` to avoid `Timer` overflow) and translates lease-deadline `OperationCanceledException` into `InvalidOperationException("The Durable Task lease is no longer active.")`.
- **Legacy `Resumable` rejection-batch recovery:** When `RequireTransactionQualified == false`, `RecoverExpiredBatchAsync` now retires both `durable-task-step-commit-v1` and `durable-task-step-reject-v1` expired scopes.

### PG-5 — Guarded step-2 receipt persistence against changed head, stale fence, or expired lease

**Overload & guard (`DurableTaskExecution.RunStepAsync`, `DurableTaskAdmission.CommitStepReceiptGuardedAsync`):**
- `DurableTaskExecution.RunStepAsync(DurableTaskLease lease, int number, IDurableTaskEffect effect, DurableTaskExpectedStreamVersion expectedStreamHead, CancellationToken)` validates `expectedStreamHead`, enforces same-tenant matching (`expectedStreamHead.Target.TenantId == lease.Task.Scope.TenantId`), and enforces `RequireTransactionQualified` before starting the step.
- **Already-stored checkpoint recovery:** If `started.Progress.Checkpoint >= number` (for example, Worker A persisted checkpoint-2 receipt under valid fence 1 and crashed before `CompleteAsync(Succeeded)`), `RunAsync` returns the stored receipt immediately without re-invoking `effect` or re-guarding `expectedStreamHead`. A replacement worker (Worker B on fence 2) recovers receipt 2 and finalizes `CompleteAsync(leaseB, DurableTaskStatus.Succeeded)` even if the aggregate stream later advanced.
- **Atomic 2-key new receipt persistence:** `CommitStepReceiptGuardedAsync` uses `DurableTaskExecution`'s clock (`_time`, eliminating `59f14fba9`'s clock-source split), checks `lease.ExpiresAt > now`, reads `admissionKey`, and verifies exact `Task`, `Owner`, `Fence`, `WorkerMatches`, `PreparedStep == null`, `Status == Running`, `EffectPending == true`, `Checkpoint == number - 1`, and `current.ExpiresAt > now`. Any lease/fence/worker/expiry mismatch throws `InvalidOperationException("The Durable Task lease was lost.")` without mutating another worker's active lease.
- `CommitStepReceiptGuardedAsync` reads `headKey`; if `(headEntry.Value?.Version ?? 0) != expectedStreamHead.ExpectedVersion`, it returns `(StreamHeadChanged: true, null)`. Otherwise `CommitStepReceiptGuardedAsync` rechecks `expiresAt > clock.GetUtcNow()` and executes ONE `TransactionQualified` 2-key `ReadModelBatch` (`DiscoverableRecovery = false`, `RetainManifestForRecovery = false`):
  1. `admissionKey` (`Match(entry.ETag)`) appending `receipt`, setting `EffectPending = false`, `Status = Running`, `Attempts = 0`;
  2. `headKey` (`CreateOnly` or `Match(headEntry.ETag)` at `expectedStreamHead.ExpectedVersion`).
- **Changed-head handling:** When `StreamHeadChanged` is true (either pre-check or concurrent stream advance winning the ETag race), `DurableTaskExecution.AttemptAsync` calls `RequireAttentionAsync`, moving the task to `NeedsAttention`, releasing the lease (`Owner = null`, `WorkerId = null`, `ExpiresAt = null`), keeping step-1 events and receipt intact, never marking the task `Rejected`, and returning `null`.
- **Separate completion transition:** Persisting receipt 2 leaves the task `Running` at `Checkpoint = 2` with `EffectPending = false`; terminal `Succeeded` remains a separate lease-fenced `CompleteAsync(lease, DurableTaskStatus.Succeeded)` CAS.

### PG-6 — `IDurableTaskStepFenceVerifier` DI registration for `AggregateActor`

**DI extensions (`Hexalith.EventStore.Server.Configuration.ServiceCollectionExtensions`):**
- `services.AddDurableTaskStepFenceVerifier()` registers `DurableTaskAdmissionStepFenceVerifier` via `TryAddSingleton<IDurableTaskStepFenceVerifier, DurableTaskAdmissionStepFenceVerifier>()` (the opting-in host registers its authoritative `DurableTaskAdmission`).
- `services.AddDurableTaskStepFenceVerifier<TVerifier>()` registers a custom `TVerifier : class, IDurableTaskStepFenceVerifier` via `TryAddSingleton`.
- **Multi-app vs. composed-host wiring boundary:** Default EventStore server startup (`AddEventStoreServer` / `src/Hexalith.EventStore/Program.cs`) intentionally does NOT auto-register a verifier because the EventStore server host does not own a domain's `DurableTaskAdmission` store/authorizer; `AggregateActor.SubmitDurableTaskStepAsync` continues to fail closed (`InvalidOperationException("Durable task step fence verifier is unavailable.")`) unless a host opts in. Single or composed hosts that have read access to the isolated Durable Task state component call `AddDurableTaskStepFenceVerifier()`. Separate `eventstore` actor hosts preserve `AD-5` per-app state-component isolation by registering a custom remote verifier via `AddDurableTaskStepFenceVerifier<TVerifier>()` that verifies fences against the task-owning host over an authenticated internal endpoint rather than mounting the domain's state component inside `eventstore`.

**Worker-bound actor submission & fail-closed DIM (`DurableTaskStepSubmissionRequest`, `IDurableTaskStepFenceVerifier`, `DurableTaskAdmissionStepFenceVerifier`, `AggregateActor.DurableTasks`):**
- `DurableTaskStepSubmissionRequest` adds optional `[DataMember(EmitDefaultValue = false)]` / `[JsonIgnore(WhenWritingNull)]` properties `LeaseOwner` and `WorkerId` (wire-compatible with `v8.0.0` `DataContractSerializer` and JSON).
- `IDurableTaskStepFenceVerifier` adds the 12-parameter `VerifyAsync(..., string? leaseOwner, string? workerId, DateTimeOffset now, CancellationToken)` default interface method. Its DIM delegates to the 10-parameter `v8.0.0` overload ONLY when `leaseOwner is null && workerId is null`, and otherwise returns `new DurableTaskStepFenceVerificationResult(Accepted: false, RefusalReason: "worker_binding_verification_unsupported")` so legacy custom verifiers never silently bypass worker-binding checks.
- `AggregateActor.VerifyDurableTaskFenceAsync` invokes the 12-parameter overload unconditionally first (ensuring custom 12-param verifiers are never bypassed when `LeaseOwner` and `WorkerId` are null) and falls back to the 10-parameter overload only when `result is null && request.LeaseOwner is null && request.WorkerId is null`.
- `DurableTaskAdmissionStepFenceVerifier` validates `WorkerMatches(execution.WorkerId, workerId)`, requires `execution.Owner == leaseOwner` whenever `workerBound || leaseOwner is not null`, enforces strict `Status == Running` for worker-bound leases (preserving `IsLeased` for legacy unbound `v8.0.0` leases), and verifies `TenantId`, `RequestSha256`, `Checkpoint == stepNumber - 1`, `EffectPending == true`, `Fence`, and `ExpiresAt > now`.

### PG-7 — Exact SDK limits vs. Platform (`state.postgresql/v1`) and Projects (`Setup`) boundaries

#### Exact EventStore SDK limits (code-verified)

| Limit / Contract Surface | Exact Value / Rule | Defining File |
| --- | --- | --- |
| `DurableTaskScope` components (`TenantId`, `ActorId`, `Operation`, `IdempotencyKey`) | Non-whitespace, `<= 256` chars each | [DurableTaskAdmission.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskAdmission.cs) |
| `DurableTaskAggregateTarget` components (`TenantId`, `Domain`, `AggregateId`) | Non-whitespace, `<= 256` chars each | [DurableTaskAggregateTarget.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskAggregateTarget.cs) |
| `DurableTaskWorkerIdentity.WorkerId` | Non-whitespace, trimmed, `<= 256` chars (`{workload}` or `{workload}:{instance}`) | [DurableTaskWorkerIdentity.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskWorkerIdentity.cs) |
| Digests (`RequestSha256`, confirmation token/binding) | Exact 64-char lowercase ASCII hex SHA-256 | [DurableTaskAdmission.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskAdmission.cs) |
| Confirmation artifact lifetime | `15 minutes` (`TimeSpan.FromMinutes(15)`) | [DurableTaskAdmission.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskAdmission.cs) |
| `PrivateIntent.MaxBytes` / `DelegationProvenance.MaxBytes` / `MaxCombinedPrivateBytes` | Caller-supplied positive UTF-8 byte limits; `DelegationProvenance` rejects `"Bearer "` prefix (case-insensitive after `TrimStart()`); bounded overall by batch manifest ceiling below | [DurableTaskPrivateIntent.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskPrivateIntent.cs), [DurableTaskDelegationProvenance.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskDelegationProvenance.cs), [DurableTaskGuardedAdmissionOptions.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskGuardedAdmissionOptions.cs) |
| `ReadModelBatchOptions` ceilings | `DefaultMaxOperations = 100`, `DefaultMaxCanonicalManifestBytes = 1_048_576` (1 MiB), `DefaultMaxKeyByteLength = 512` UTF-8 bytes, `ReconciliationTimeout = 30s`, control marker record `<= 16_384` bytes (16 KiB) | [ReadModelBatchOptions.cs](../../../src/Hexalith.EventStore.Client/Projections/ReadModelBatchOptions.cs), [ReadModelBatchValidation.cs](../../../src/Hexalith.EventStore.Client/Projections/ReadModelBatchValidation.cs), [ReadModelBatchProtocol.cs](../../../src/Hexalith.EventStore.Client/Projections/ReadModelBatchProtocol.cs) |
| CAS retry budgets | `DurableTaskAdmission.MaxWrites = 8`, `DurableTaskRecovery.MaxWrites = 8`, `DurableTaskStepCommitStore.MaxGlobalPositionRetries = 16`, `MaxRecoveryRetireRetries = 16`, `MaxNonTaskHeadContentionRetries = 8` | [DurableTaskAdmission.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskAdmission.cs), [DurableTaskRecovery.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskRecovery.cs), [DurableTaskStepCommitStore.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskStepCommitStore.cs) |
| Guarded-batch lease-deadline timer clamp | `TimeSpan.FromMilliseconds(int.MaxValue)` (~24.85 days) | [DurableTaskStepCommitStore.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskStepCommitStore.cs) |
| Transaction boundary & operation count | Single isolated `TransactionQualified` Dapr state component per batch (`AdmitAsync`: 3 batch ops; `SubmitStepAsync`: `3 + N` batch ops, capping `N <= 97` events under `DefaultMaxOperations = 100`; `RecordRejectionAsync`: 2 batch ops; `CommitStepReceiptGuardedAsync`: 2 batch ops; `AppendNonTaskEventsAsync`: `1 + N` batch ops). `ReadModelBatchProtocol` appends `+1` content-free `ReadModelBatchMarker` write inside the physical Dapr `ExecuteStateTransactionAsync` call. | [DurableTaskAdmission.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskAdmission.cs), [DurableTaskStepCommitStore.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskStepCommitStore.cs), [ReadModelBatchProtocol.cs](../../../src/Hexalith.EventStore.Client/Projections/ReadModelBatchProtocol.cs) |
| Target verification cardinality & latency boundary | Exactly 1 candidate `(TargetDomain, TargetId, Action?, Phase?)` per HTTP call; local in-memory callback only (zero recursive owner RPCs) | [DurableTaskTargetVerificationExtensions.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskTargetVerificationExtensions.cs), [DurableTaskTargetVerificationContext.cs](../../../src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskTargetVerificationContext.cs) |

#### Ownership boundary matrix: EventStore SDK vs. Platform vs. Projects

| Capability Area | EventStore SDK Owns | Platform Owns (`state.postgresql/v1` & Runtime) | Projects Owns (`Setup` Domain) |
| --- | --- | --- | --- |
| **Persistence & provider** | Backend-neutral Dapr `IReadModelStore` / `IReadModelBatchStore` contracts, `GetStoreProfile`, `RequireTransactionQualified`, O(1) key layout, `AggregateActor` `IActorStateManager` boundary, and disposable-container SDK contract test (`DurableTaskPostgresqlLiveSidecarTests`). | Provisioning and operating a dedicated retained `state.postgresql/v1` Dapr component (`tableName`, `metadataTableName`, `keyPrefix: none`, TLS, OpenBao `secretKeyRef`) isolated from `AggregateActor`'s `statestore` (following the split-component pattern of [eventstore-postgresql-state-stores.yaml](../../../docs/architecture/candidates/eventstore-postgresql-state-stores.yaml), which currently enumerates only `statestore`, `operational-statestore`, and `tenants-statestore`), PostgreSQL DBA/runtime/admin role isolation (`AD-5`), backup/restore/retention, hosted qualification runner (`probe_state_store.py` migration from `state.redis/v1` to `state.postgresql/v1`), and binding the component/physical target/OpenBao secret/OIDC issuer into `deploy/dapr/production-profile.yaml` (`ProductionProfileV2`). | Selecting the configured store component name injected into `DurableTaskAdmission` / `DurableTaskStepCommitStore` and never issuing direct DB/Dapr state calls (`AD-2`). |
| **Security & identity** | `JwtBearerAuthenticationContract` (`AD-10`), `eventstore:durable-task-target-verify` / `eventstore:durable-task-step-lookup` operation identifiers, `DurableTaskWorkerIdentity.FromAuthenticatedPrincipal`, single-claim enforcement, and zero-disclosure HTTP `404` / `no-store` endpoint behavior. | Provisioning the production OIDC workload-assertion authority supporting RFC 9396 `authorization_details` (`AD-36`), issuing scoped verifier/worker credentials, OpenBao secret custody (`AD-24`), Dapr mTLS/ACL scoping, and Platform's delegation-issuer runtime that calls `/internal/durable-tasks/v1/steps/verify-target`. | Implementing `IDurableTaskAdmissionAuthorizer` for Setup's interactive/human authority and confirmation binding, supplying authenticated worker principals when acquiring leases, and re-evaluating original-actor current authority in downstream owners (e.g., Folders). |
| **Workflow & target semantics** | Owner-neutral lifecycle state machine, lease CAS, expected-version head guard, guarded step-2 receipt CAS, and invoking the host-supplied `VerifyTargetAsync` callback in trusted memory. | Durable Task host runtime configuration for operating-envelope parameters (`leaseDuration`, `ClockSkewSafetyMargin`, `dependencyFailureBudget`, NTP/clock-skew SLA), scheduler/deployment topology, and multi-replica failover/rollback rehearsals. | `Setup` operation names/versions (e.g., `projects.update-setup@1`), request canonicalization and `RequestSha256` computation, idempotency-key policy, `PrivateIntent` and non-bearer `DelegationProvenance` schemas and byte ceilings, local `VerifyTargetAsync` membership rules per `(TargetDomain, Action, Phase)`, step-1/step-2 orchestration, public HTTP/UI status/cancellation routes, and `NeedsAttention` operator reconciliation. |

### Verified additive public-surface inventory vs. `v8.0.0` (`2ecaf16c`)

| Package | Additive Surface in Candidate `228b531b0` | Breaking Changes vs. `v8.0.0` (`2ecaf16c`) |
| --- | --- | --- |
| `Hexalith.EventStore.Contracts` | `EventStoreOperationIdentifiers.DurableTaskTargetVerify` constant | None |
| `Hexalith.EventStore.ServiceDefaults` | `EventStoreWorkloadOperations.DurableTaskTargetVerify` constant | None |
| `Hexalith.EventStore.Client` | `IReadModelBatchStore.GetStoreProfile(string)` (with `Resumable` DIM); override on `DaprReadModelStore` | None |
| `Hexalith.EventStore.DomainService` | `DurableTaskWorkerIdentity`, `DurableTaskDelegationProvenance`, `DurableTaskExpectedStreamVersion`, `DurableTaskGuardedAdmissionOptions`, `DurableTaskStepCommitOptions`, `DurableTaskTargetVerification{Context,Extensions,Grant,Request,Result}`, `DurableTaskAdmissionOutcome.StaleStreamVersion`, optional `WorkerId`/`DelegationProvenance` init properties, additive overloads on `DurableTaskAdmission`, `DurableTaskExecution`, `DurableTaskStepCommitStore`, and `IDurableTaskStepCommitStore` (fail-closed DIMs) | None |
| `Hexalith.EventStore.Server` | `ServiceCollectionExtensions.AddDurableTaskStepFenceVerifier()` / `<TVerifier>()`, optional `DataMember` `LeaseOwner`/`WorkerId` on `DurableTaskStepSubmissionRequest`, 12-param `IDurableTaskStepFenceVerifier.VerifyAsync` (fail-closed DIM), worker-bound checks in `DurableTaskAdmissionStepFenceVerifier` and `AggregateActor` | None |
| `Hexalith.EventStore.Testing` / `Testing.Integration` | `GetStoreProfile` overrides on `InMemoryReadModelStore` and `DaprReadModelStoreDecorator` | None |

## Integration and data flows

### End-to-end lifecycle, failure, and recovery sequence

```mermaid
sequenceDiagram
    autonumber
    participant Setup as Projects Setup Host
    participant WorkerA as Worker A (Authenticated)
    participant WorkerB as Worker B (Authenticated)
    participant Verifier as Platform Verifier
    participant SDK as EventStore DurableTask SDK
    participant CB as Trusted Local Callback
    participant PG as state.postgresql/v1 (TransactionQualified)

    Note over Setup,PG: Phase 1 — Atomic expected-version guarded admission (PG-3)
    Setup->>SDK: AdmitAsync(scope, sha256, {PrivateIntent, Provenance, ExpectedVersion=v})
    SDK->>PG: Read admissionKey + headKey
    SDK->>PG: Single Transaction (admissionKey + indexKey + headKey@v) [zero manifests]
    alt Head stayed at v
        PG-->>SDK: Committed (read-back verified)
        SDK-->>Setup: Admitted(taskId) [omits PrivateIntent & Provenance]
    else Competing write advanced head to v+1
        PG-->>SDK: Conflict (all 3 keys rolled back)
        SDK-->>Setup: StaleStreamVersion [0 task/index/private rows persisted]
    end

    Note over WorkerA,PG: Phase 2 — Worker-bound CAS lease & private single-target verification (PG-1, PG-2)
    WorkerA->>SDK: TryAcquireAsync(taskId, WorkerIdentity("worker-a"))
    SDK->>PG: CAS admissionKey (Owner=ULID_A, WorkerId="worker-a", Fence=1, Running)
    SDK-->>WorkerA: LeaseA(Owner=ULID_A, WorkerId="worker-a", Fence=1, ExpiresAt)

    Verifier->>SDK: POST /internal/durable-tasks/v1/steps/verify-target (Target A, Fence 1, ULID_A, worker-a)
    Note over SDK: Authenticate APP_API_TOKEN + X-Hexalith-Workload-Assertion, single claims, JSON, tenant, grant (AD-10)
    SDK->>PG: Strong read admissionKey
    Note over SDK: Verify Running, pending step 1, FixedTimeEquals digest, Owner, WorkerId, deadline-skew
    SDK->>CB: VerifyTargetAsync(Context{PrivateIntent, Target A}) [in-process only]
    CB-->>SDK: true
    Note over SDK: Re-check deadline-skew
    SDK-->>Verifier: 200 OK (Cache-Control: no-store) {Matched:true, TargetId:"A"} [zero private fields]

    Verifier->>SDK: POST .../verify-target (Foreign Target C or wrong WorkerId/Fence)
    SDK-->>Verifier: 404 NotFound (empty body, Cache-Control: no-store) [callback skipped on guard failure]

    Note over WorkerA,PG: Phase 3 — Fenced step-1 commit, lost reply, PostgreSQL restart & Worker B takeover (PG-2, PG-4)
    WorkerA->>SDK: RunIrreversibleStepAsync(LeaseA, step=1) -> SubmitStepAsync(WorkerId="worker-a", expected=v)
    SDK->>PG: Single Transaction (admissionKey@ETag + outcomeKey + event@(v+1) + headKey@(v+1))
    PG-->>SDK: Committed (reply lost to Worker A before checkpoint 1 recorded)
    Note over PG: Sidecar A stops; PostgreSQL container restarts on retained volume; lease expires
    WorkerA--xSDK: Stale retry after expiry (even before takeover) -> InvalidOperationException

    WorkerB->>SDK: TakeOverWithBatchRecoveryAsync(taskId, WorkerIdentity("worker-b"))
    SDK->>PG: CAS admissionKey (Owner=ULID_B, WorkerId="worker-b", Fence=2, Running)
    WorkerB->>SDK: RunIrreversibleStepAsync(LeaseB, step=1) -> LookupStepAsync
    PG-->>SDK: Committed(v+1, receipt1)
    Note over WorkerB: Zero duplicate ExecuteAsync; records checkpoint=1

    Note over WorkerB,PG: Phase 4 — Guarded step-2 receipt & separate completion (PG-5)
    WorkerB->>SDK: RunStepAsync(LeaseB, step=2, expectedStreamHead=v+1)
    SDK->>PG: Single Transaction (admissionKey@ETag + receipt2 + headKey@(v+1))
    alt Head stayed at v+1
        PG-->>SDK: Committed (Status=Running, Checkpoint=2, EffectPending=false)
        WorkerB->>SDK: CompleteAsync(LeaseB, Succeeded)
        SDK->>PG: CAS admissionKey (Status=Succeeded, Owner=null, WorkerId=null, ExpiresAt=null)
    else Concurrent writer advanced head to v+2
        PG-->>SDK: Conflict (transaction rolled back; step-1 events & receipt preserved)
        SDK->>PG: CAS admissionKey (Status=NeedsAttention, Owner=null, WorkerId=null, ExpiresAt=null)
        SDK-->>WorkerB: null (caller reads NeedsAttention; never Rejected)
    end
```

### Failure, retry, and consistency matrix

| Scenario | Enforcing Component | Observed Outcome | Persisted State Invariant |
| --- | --- | --- | --- |
| Authorized retry of already-committed admission after head advances (`v -> v+1`) | `DurableTaskAdmission.AdmitCoreAsync` | Returns `(Admitted, original)` | Original `TaskId`, `PrivateIntent`, and `DelegationProvenance` remain immutable; `AdmitCoreAsync` never overwrites them with retry options. |
| Guarded admission races concurrent stream write at `v = 0` or `v > 0` | `DurableTaskAdmission` + `TransactionQualified` batch | Returns `StaleStreamVersion` (`Task = null`) | Zero `admissionKey`, `indexKey`, or private payload rows remain in PostgreSQL. |
| Non-task `AppendNonTaskEventsAsync` hits unchanged-version `headKey` ETag bump from concurrent guarded admission | `DurableTaskStepCommitStore.AppendNonTaskEventsAsync` | Retries up to 8 times while `Version == expectedVersion`, then succeeds | Stream advances atomically without false conflict failure. |
| Worker B or C replays Worker A's `Owner` + `Fence` on execution, commit store, target verify, or `AggregateActor` | `DurableTaskExecution`, `DurableTaskStepCommitStore`, `DurableTaskAdmission`, `DurableTaskAdmissionStepFenceVerifier` | Throws `InvalidOperationException` (or empty `404` on `/verify-target`) | Zero state mutation; `AggregateActor` does not invoke the domain service and does not mark the step `Rejected`. |
| Lease expires before replacement takeover (or within `ClockSkewSafetyMargin`) | `IsWithinExclusiveDeadline` + lease-deadline `CancellationTokenSource` | EventStore rejects the call immediately (`InvalidOperationException` / empty `404`) | `ExecuteGuardedBatchAsync` translates deadline cancellation into `InvalidOperationException` without writing a second effect. |
| Caller configures a `Resumable` or plain `IReadModelStore` for guarded admission, guarded step-2, or `RequireTransactionQualified = true` | `DurableTaskStreamHeadKeys.RequireTransactionQualified` | Throws `InvalidOperationException` before any write | Zero writes, zero fallback to multi-key non-atomic code, zero private recovery manifests. |
| Step-2 confirmation succeeds after head advanced (`v+1 -> v+2`) | `CommitStepReceiptGuardedAsync` + `DurableTaskExecution.AttemptAsync` | Returns `null`; transitions task to `NeedsAttention` | Step-1 events and receipt remain intact; `CommitStepReceiptGuardedAsync` does not persist receipt 2; `RequireAttentionAsync` clears `Owner`/`WorkerId`/`ExpiresAt` and never marks the task `Rejected`. |
| Worker A persists step-2 receipt under valid fence 1, crashes before `CompleteAsync`, and head later advances | `DurableTaskExecution.RunAsync` + `CompleteAsync` | Replacement Worker B recovers stored checkpoint-2 receipt without re-running step 2 and completes `Succeeded` | `DurableTaskExecution.RunAsync` preserves checkpoint-2 receipt across takeover; stale Worker A fence 1 throws on `CompleteAsync`. |
| `AggregateActor` executes with no registered `IDurableTaskStepFenceVerifier` | `AggregateActor.SubmitDurableTaskStepAsync` | Throws `InvalidOperationException("Durable task step fence verifier is unavailable.")` | Fails closed before existing-receipt lookup, stream read, or domain invocation. |
| Legacy 10-param custom `IDurableTaskStepFenceVerifier` receives worker-bound `AggregateActor` submission | `IDurableTaskStepFenceVerifier` 12-param DIM + `AggregateActor.VerifyDurableTaskFenceAsync` | DIM returns `RefusalReason: "worker_binding_verification_unsupported"`; `AggregateActor` throws `InvalidOperationException("The Durable Task lease or fence is no longer active.")` | Fails closed after existing-receipt lookup and before stream read or domain invocation. |

## Operational and security posture

### Authentication and authorization boundaries

- **Target verification endpoint (`POST /internal/durable-tasks/v1/steps/verify-target`):**
  - Requires `AD-28` Dapr app-channel authentication (`APP_API_TOKEN`) and a scoped `AD-36` workload JWT in `X-Hexalith-Workload-Assertion` (`Authorization` is forbidden and rejected as `CredentialConflict`) validated through `JwtBearerAuthenticationContract` (`AD-10`, `NFR3`) configured under `Authentication:DurableTaskTargetVerification`.
  - Requires exact operation `eventstore:durable-task-target-verify`, a single non-empty `eventstore:workload` claim, and a single non-empty `eventstore:bound-tenant` claim equal to `request.TenantId` (`AD-27`, `NFR2`).
  - Missing channel token or workload assertion returns HTTP `401`; wrong workload operation returns HTTP `403`; unreachable OIDC verifier authority returns HTTP `503` (`VerifierUnavailable`); every grant, tenant, JSON, content-type, lease, worker, fence, deadline, or callback refusal returns an empty HTTP `404` with `Cache-Control: no-store`.
  - Note on `eventstore:bound-domain`: unlike `/steps/lookup`, `/steps/verify-target` binds the target domain via the host-registered `(CallerWorkload, AdmissionOperation, StepNumber, TargetDomain)` grant map rather than requiring an `eventstore:bound-domain` claim on the verifier token. Hosts registering multi-domain verifiers must rely on exact grant registration per `(CallerWorkload, AdmissionOperation, StepNumber, TargetDomain)`.
- **Worker identity trust boundary (`PG-2`):** EventStore never trusts a raw client-supplied lease owner string as worker identity. Hosts must construct `DurableTaskWorkerIdentity` from an authenticated workload principal (`FromAuthenticatedPrincipal`) or host-verified credential (`CreateVerified`).
- **Actor execution boundary (`PG-6`):** `AggregateActor.SubmitDurableTaskStepAsync` enforces governed-stream writer refusal, state-cache barrier, payload-protection completion recovery, tenant-erasure closure check (`TrustedEffectErasureProgress`), pre-domain and pre-save double fence verification, and `ISharedProjectionSourceWriteFence` where enrolled.

### Data classification, privacy, and zero-disclosure guarantees

- **Secret & sensitive data storage:** `PrivateIntent` and non-bearer `DelegationProvenance` exist ONLY inside the single canonical `durable-task-admission-v1-{hash}` row in the isolated Durable Task state store. `DurableTaskDelegationProvenance.Validate()` rejects raw `"Bearer "` prefixes.
- **Zero secondary copies under `TransactionQualified`:** Setting `DiscoverableRecovery = false` and `RetainManifestForRecovery = false` prevents `ReadModelBatchProtocol` from writing `OriginalManifest` (inline or `ManifestKey`) copies of `DurableTaskAdmissionState`. Live PostgreSQL row scans in [DurableTaskPostgresqlLiveSidecarTests.cs](../../../tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/DurableTaskPostgresqlLiveSidecarTests.cs) assert `CountRowsContainingAsync(PrivateSentinel) == 1` and `CountRowsContainingAsync(ProvenanceSentinel) == 1` (solely in `admissionKey`).
- **Zero wire disclosure and scoped `ToString()` redaction:** `DurableTaskTargetVerificationResult`, `DurableTaskAdmissionResult`, `DurableTaskSnapshot`, and HTTP `404` refusals carry no private fields. `PrintMembers` overrides redact `PrivateIntent` and `DelegationProvenance` across all seven private-bearing records (`DurableTaskPrivateIntent`, `DurableTaskDelegationProvenance`, `DurableTaskGuardedAdmissionOptions`, `DurableTaskAdmissionState`, `DurableTaskWorkerSnapshot`, `DurableTaskTargetVerificationContext`, `DurableTaskTargetVerificationRequest`), redact `LeaseOwner` on `DurableTaskTargetVerificationContext` and `DurableTaskTargetVerificationRequest`, redact `RequestSha256` on `DurableTaskTargetVerificationRequest`, and redact `ConfirmationToken` on `DurableTaskGuardedAdmissionOptions`. Because `DurableTaskAdmissionState`, `DurableTaskTargetVerificationContext`, and `DurableTaskWorkerSnapshot` still format nested `Task` (`RequestSha256`), and `DurableTaskLease`, `DurableTaskExecutionState`, `DurableTaskStepCommitRequest`, and `DurableTaskStepSubmissionRequest` carry no `PrintMembers` override, host logging must never serialize raw lease, execution-state, or step-request objects.

### Clock skew, failure isolation, and observability

- **Clock-skew safety:** Hosts configure `ClockSkewSafetyMargin` on `DurableTaskTargetVerificationGrant` and `DurableTaskStepCommitOptions` matching Platform's NTP/clock-skew SLA; this margin governs Durable Task lease-expiry checks independently of `NFR3`'s fixed 60-second JWT clock skew. Both verification and batch execution enforce strict exclusive deadlines (`expiresAt - now > ClockSkewSafetyMargin`), and `DurableTaskStepCommitStore` cancels in-flight batches at the remaining deadline.
- **Failure isolation:** Local target callbacks (`VerifyTargetAsync`) execute strictly in host memory with zero recursive owner RPCs so a slow or failing downstream owner cannot deadlock verification or exhaust threads. Unresolved step-2 head changes transition to `NeedsAttention` without poisoning committed step-1 events.
- **Telemetry & persisted verification (`AD-12`):** `ReadModelBatchLog` emits bounded scope-hash/profile/outcome logs (zero tenant IDs as metric labels, zero private payload text). EventStore verifies `PG-1`–`PG-6` and the EventStore SDK limits of `PG-7` via deterministic unit/host suites (`DurableTaskTargetVerificationTests`, `DurableTaskWorkerBindingTests`, `DurableTaskGuardedAdmissionTests`, `DurableTaskGuardedReceiptAndStrictCommitTests`, `AggregateActorDurableTaskStepTests`, `DaprReadModelStoreTests`, `DaprReadModelStoreDecoratorTests`) plus live dual-sidecar retained-volume PostgreSQL proof (`DurableTaskPostgresqlLiveSidecarTests` against pinned `postgres@sha256:a02db8cac496f15b094798a38254f14d6e00741f709360e5e00bb6668ea31636` and `state.postgresql/v1`).

## Rollout and risks

### EventStore Owner Authorization Block

> **Governance notice:** Design rulings recorded below (`DEC-1`, `DEC-2` product slice, `DEC-4`) were approved by the EventStore Owner on `2027-01-02` and authorize Phase 1 PR isolation and CI verification only; this RFC performs no code edit, branch mutation, merge, pin update, or route change on its own, and design approval never substitutes for `DEC-3`/`DEC-5`/`DEC-6` persisted verification evidence (`AD-11`, `AD-12`). Read-only git inspection on `2027-01-02` verified all git states below.

#### 1. Approved base commit decision (`7f5f4b8b` vs. `origin/main` `fa079aeaa`)

| Candidate Base | Exact Commit SHA | Verified Lineage & Policy Facts | Recommendation |
| --- | --- | --- | --- |
| **`origin/main` (`fa079aeaa`)** | `fa079aeaa3ec1e6957a778d3978a39f19c8ddb33` | Current remote `main` tip. Ancestor includes `v8.0.0` (`2ecaf16c`), `7f5f4b8b`, `v8.2.1` (`7790b3606`), `v8.2.2` (`8661a6bb0`), current-binding fixes (`9507b4168`), gateway retry hints (`1109e69be`), Hexalith.CiCd delivered policy (`b3caa95ae`), and `Tenants 8.3.0` pin (`fa079aeaa`). Exact parent of `228b531b0`. Zero Durable Task drift between `2ecaf16c` and `fa079aeaa`. | **APPROVED (`2027-01-02`)** — complies with Hexalith.CiCd branch policy and preserves all security fixes. |
| **`7f5f4b8b`** | `7f5f4b8bba32abc8aa92a060e3b0afdb8591edea` | Historical identity checkpoint (`fix: identity`, 9 commits behind `origin/main`). Predates delivered Hexalith.CiCd commit `b3caa95ae` (prohibited as a new product branch base under `AGENTS.md`), omits `v8.2.1`/`v8.2.2` security fixes, and reverts the `Tenants 8.3.0` pin. | **Retain as historical reference floor only**; do not branch product PRs from `7f5f4b8b`. |

- **DEC-1 Owner Ruling (`Approved`, `2027-01-02`):** `[x] Approve origin/main (fa079aeaa) as sole product base (Recommended)` · `[ ] Exception: approve 7f5f4b8b (requires Hexalith.CiCd waiver)` · `[ ] Reject RFC (retain v8.0.0 status quo)`

#### 2. Disposition of local and feature-branch commits (`59f14fba9`, `228b531b0`, and BMAD tooling commits `10ecb5c02`, `3073cae11`)

| Commit | Exact SHA | Verified Git Reachability (2027-01-02) | Technical Audit Verdict | Approved / Target Disposition |
| --- | --- | --- | --- | --- |
| **`59f14fba9`** | `59f14fba996546b06c2f10d90158a4e9c146ba65` | **Strictly local-only** on `main` (child of local-only `10ecb5c02` `build(skills): update bmad skills and lockfile`, ahead of `origin/main` `fa079aeaa` by 2 commits; absent from all remotes). | **Superseded & defective.** Contains **10 verified security and correctness defects across 9 source files**, all remediated in `228b531b0`: (1) `DurableTaskAdmission.CommitStepReceiptGuardedAsync` clock-source split (`_time` instead of `DurableTaskExecution`'s clock); (2) `DurableTaskRecovery` failing to clear `WorkerId` on claim and failing to reject worker-bound leases in `Owns`; (3) `DurableTaskStepCommitStore.AppendNonTaskEventsAsync` missing `RequireTransactionQualified` guards on batch and non-batch paths; (4) `DurableTaskStepCommitStore.ExecuteGuardedBatchAsync` missing `int.MaxValue`-ms timer clamp and lease-deadline `OperationCanceledException` translation; (5) `DurableTaskTargetVerificationExtensions` binding JSON body before auth, skipping `HasJsonContentType()`, and accepting duplicate workload/tenant claims via `FindFirst`; (6) `IDurableTaskStepCommitStore` worker-bound `RecordRejectionAsync` DIM silently downgrading instead of throwing `NotSupportedException`; (7) `IDurableTaskStepFenceVerifier` 12-param DIM silently downgrading instead of returning `worker_binding_verification_unsupported`; (8) `DurableTaskAdmissionStepFenceVerifier` permitting `leaseOwner == null` on worker-bound executions; (9) `AggregateActor.VerifyDurableTaskFenceAsync` bypassing custom 12-param verifiers when `LeaseOwner`/`WorkerId` are null; (10) `DaprReadModelStoreDecorator` missing `GetStoreProfile` override. | **DROP / SUPERSEDE (`Approved 2027-01-02`).** Never push `59f14fba9` to `origin/main`. After approved PR merge, reset local `main` to `origin/main` (no branch action taken by this RFC). |
| **`228b531b0`** | `228b531b044d9551f7e3a966de1ecc085a87b9a3` | **Unmerged on `origin/main`**, **already pushed** on `origin/feat/durable-task-guarded-persistence` as parent of unrelated tooling commit `3073cae11` (`build(bmad): update TEA to 5.0.0 and sync skill scripts`). Parent is directly `fa079aeaa` (`origin/main`). | **Verified candidate implementation slice** covering `PG-1`–`PG-6` and the EventStore SDK limits of `PG-7` directly on top of `fa079aeaa` with all 10 defects from `59f14fba9` remediated. Currently bundled under unrelated BMAD tooling commit `3073cae11` on `feat/durable-task-guarded-persistence`. | **ADOPT AS PRODUCT PR CANDIDATE (ISOLATED; `Approved 2027-01-02`).** Create/open the product PR targeting `origin/main` (`fa079aeaa`) containing `228b531b0` ONLY (separating out `3073cae11`), gated on `python3 references/Hexalith.Builds/check.py`, NFR12 compatibility verification against `v8.0.0` (`2ecaf16c`), and green unit + live PostgreSQL CI (`DEC-3`). |
| **`10ecb5c02` / `3073cae11`** | `10ecb5c02029280e21af19c3679d55075cfa804b` / `3073cae11a42e276c147d1eb2966faf9fcf9b2e4` | `10ecb5c02` is local-only on `main`; `3073cae11` is pushed on `origin/feat/durable-task-guarded-persistence` above `228b531b0`. | Unrelated BMAD skill/lockfile updates mixed onto the same branches. | **SEPARATE FROM PRODUCT PR (`Approved 2027-01-02`).** Keep out of the Durable Task PR; chore-PR vs. discard disposition confirmed before resetting local/feature branches (`Q-5`). |

- **DEC-2 Owner Ruling (`Approved` for product commits, `2027-01-02`):**
  - Product commits: `[x] Drop 59f14fba9 and isolate 228b531b0 onto fa079aeaa (Recommended)` · `[ ] Request revisions to 228b531b0 before PR` · `[ ] Reject RFC (retain v8.0.0 status quo)`
  - BMAD tooling commits (`10ecb5c02` / `3073cae11`): `[ ] Split into separate chore PR` · `[ ] Discard during branch reset` *(excluded from product PR; non-blocking for creating the isolated PR branch off `fa079aeaa`)*
- **DEC-4 Owner Ruling (`Approved`, `2027-01-02`):** `[x] Keep FakeAggregateActor expiry/version-only; prove worker-bound fencing via AggregateActor + InMemoryStateManager (Recommended)` · `[ ] Add optional IDurableTaskStepFenceVerifier hook to FakeAggregateActor`
- **EventStore Owner Sign-Off:** `Owner: EventStore Owner (approved in session)` · `Date: 2027-01-02`

#### 3. Acceptance and pending-decision matrix

| Phase | ID | Decision / Gate | Scope | Accountable Owner | Current State | Required Prerequisite / Evidence | Status |
| --- | --- | --- | --- | --- | --- | --- | --- |
| **Pre-PR** | **DEC-1** | Base commit selection (`fa079aeaa` vs. `7f5f4b8b`) | Product branch base | EventStore Owner | `origin/main` (`fa079aeaa`) selected (`2027-01-02`); `7f5f4b8b` retained as reference floor only | Recorded in Owner Authorization Block | **Approved** |
| **Pre-PR** | **DEC-2** | Commit disposition (`59f14fba9` drop, `228b531b0` isolate, `10ecb5c02`/`3073cae11` excluded from product PR) | Git history hygiene & defect removal | EventStore Owner | `59f14fba9` dropped (10 defects across 9 files); `228b531b0` approved for isolated PR off `fa079aeaa`; `10ecb5c02`/`3073cae11` excluded from product PR (`Q-5` chore-PR vs. discard deferred to branch reset) | Recorded in Owner Authorization Block | **Approved (product slice)** |
| **Pre-Release** | **DEC-3** | NFR12 public-surface compatibility & CI gate | `v8.0.0` (`2ecaf16c`) vs. `228b531b0` across 14 packages | EventStore Owner | Additive design verified by inspection; CI not yet run on isolated PR | Green `python3 references/Hexalith.Builds/check.py`, `tools/verify-release-api-compatibility.py`, unit suites, and `DurableTaskPostgresqlLiveSidecarTests` | **Pending** |
| **Pre-Release** | **DEC-4** | `FakeAggregateActor` worker-binding parity decision | `Hexalith.EventStore.Testing` test double | EventStore Owner | Confirmed expiry/version-only (`2027-01-02`); worker-bound actor fencing tested directly against `AggregateActor` + `InMemoryStateManager` | Revisit only if downstream Projects unit tests hit a concrete bottleneck | **Approved** |
| **Downstream** | **DEC-5** | Retained `state.postgresql/v1` provider, runtime envelope & OIDC qualification | Platform hosted environment, `deploy/dapr/production-profile.yaml` (`ProductionProfileV2`), and Durable Task host config | Platform Owner + EventStore Owner | EventStore local container test exists; Platform `probe_state_store.py` still targets `state.redis/v1` | Migrate Platform qualification to `state.postgresql/v1`; bind component/target/OpenBao secret/OIDC issuer in `production-profile.yaml`; bind `leaseDuration`/`ClockSkewSafetyMargin`/`dependencyFailureBudget` in Platform Durable Task host config (no `ProductionProfileV3`); qualify rollback/forward recovery | **Pending** |
| **Downstream** | **DEC-6** | `Setup` domain adoption & downstream owner re-auth | `Hexalith.Projects` + downstream owners (e.g., Folders) | Projects Owner + Folders Owner + Architects | Out of EventStore repository scope; G-1 acceptance remains open | Pin released EventStore package version, supply `Setup` `PrivateIntent` schema + `VerifyTargetAsync` callback, qualify end-to-end Setup + Folders recovery | **Pending** |

### Phased rollout, backward compatibility, and rollback

1. **Phase 1 — Owner authorization & isolated EventStore PR:** Obtain Owner sign-off on `DEC-1` and `DEC-2`, isolate `228b531b0` from `3073cae11` onto a branch off `origin/main` (`fa079aeaa`), run `python3 references/Hexalith.Builds/check.py`, API compatibility checks against `v8.0.0`, focused Durable Task/Server tests, and `DurableTaskPostgresqlLiveSidecarTests`, then merge via standard GitHub PR (`AD-11`, `AD-12`).
2. **Phase 2 — Release package availability:** Publish the next additive minor `8.x` package cohort through the central nightly Hexalith.CiCd release pipeline without altering the 14-package inventory.
3. **Phase 3 — Platform & Projects qualification (`DEC-5`, `DEC-6`):** Platform qualifies retained `state.postgresql/v1` and OIDC delegation verification; Projects pins the released EventStore package and adopts opt-in guarded admission, worker-bound leases, target verification, guarded step-2 receipts, and `AddDurableTaskStepFenceVerifier()` / `<TVerifier>()`.
4. **Backward compatibility:** All `v8.0.0` (`2ecaf16c`) callers continue operating without code changes. Unbound leases, `Resumable` default `IReadModelBatchStore` profiles, legacy `DurableTaskStepCommitStore` 4-param constructors, and 10-param `IDurableTaskStepFenceVerifier` implementations retain exact `v8.0.0` behavior unless a caller opts into worker-bound or `TransactionQualified` strict APIs.
5. **Rollback trigger and mechanism:** Because the EventStore slice is purely additive and opt-in (zero deployed routes or default host registrations altered), rollback before consumer adoption is a standard revert PR or pin reversion to `v8.2.2`. After consumer adoption on a retained `state.postgresql/v1` store, `v8.0.0` readers ignore unknown `WorkerId` and `DelegationProvenance` JSON properties, so operators must drain and fence active worker-bound leases before downgrading (per [G-1 Durable Task scope decision](../../../docs/architecture/g1-durable-task-scope-decision.md)) to prevent a `v8.0.0` worker from bypassing worker-binding enforcement on a live row.

### Top technical risks and mitigations

| Risk | Likelihood / Impact | Mitigation |
| --- | --- | --- |
| **R-1: Unintended inclusion of `59f14fba9` or `3073cae11` in release branch** | Medium / High | Enforce `DEC-2`: cherry-pick/isolate `228b531b0` onto `origin/main` (`fa079aeaa`), verify `git log origin/main..HEAD` shows only the product commit, and retire local `main` ahead commits after merge. |
| **R-2: Consumer test relies on `FakeAggregateActor` for worker-bound fence enforcement** | Medium / Medium | Document explicitly that `FakeAggregateActor` checks expiry/version only and does not run `IDurableTaskStepFenceVerifier`; require `AggregateActor` integration tests for worker-bound actor proof (`DEC-4`). |
| **R-3: Pre-handler `401`/`403`/`503` middleware responses omitting `Cache-Control: no-store`** | Low / Low | `DurableTaskTargetVerificationExtensions` sets `Cache-Control: no-store` inside `VerifyAsync` (covering all `200` and `404` responses). `WorkloadJwtBearerEvents` and `UseEventStoreHttpHostSecurity()` do not set `Cache-Control: no-store` on middleware `401`/`403`/`503` challenges, though those responses emit empty bodies with zero private data; hosts requiring explicit `no-store` on middleware auth failures must add response-header middleware (or add `CacheControl = "no-store"` in `WorkloadJwtBearerEvents` as a follow-up). |
| **R-4: Treating local `DurableTaskPostgresqlLiveSidecarTests` as Platform production qualification** | Medium / High | Enforce `AD-9` and `AD-26`: label `DurableTaskPostgresqlLiveSidecarTests` strictly as EventStore SDK contract proof; keep `DEC-5` open until Platform qualifies hosted `state.postgresql/v1`, DB role isolation, OIDC authority, and retained-store rollback. |
| **R-5: `AppendNonTaskEventsAsync` contention under concurrent guarded admissions exceeding 8 head-key CAS retries** | Low / Medium | `AppendNonTaskEventsAsync` retries up to 8 times on unchanged-version `headKey` ETag conflicts; Platform measures contention rates during hosted load qualification. |

### Sign-off owners

| Approver | Area | Status |
| --- | --- | --- |
| EventStore Owner | Base commit (`DEC-1`), commit disposition (`DEC-2` product slice), additive SDK contract (`PG-1`–`PG-6`), `FakeAggregateActor` scope (`DEC-4`) | **Approved (`2027-01-02`)** |
| EventStore Owner | `v8.0.0` compatibility & CI evidence gate (`DEC-3`) and BMAD tooling commit cleanup (`Q-5`) | **Pending** |
| Platform Owner | Retained `state.postgresql/v1` provider, host runtime envelope (`leaseDuration`, `ClockSkewSafetyMargin`, `dependencyFailureBudget`), OIDC workload authority, and hosted qualification (`PG-7`, `DEC-5`) | **Pending** |
| Projects Owner (with Folders Owner) | `Setup` intent/provenance schema, `VerifyTargetAsync` callback, worker-host adoption, and downstream owner current-authority verification (`PG-7`, `DEC-6`) | **Pending** |
| Test Architect (`bmad-tea`) | Persisted-state and live-sidecar verification completeness (`AD-12`) across EventStore and Platform evidence | **Pending** |

## Cost and effort

| Workstream | Effort / Cost Driver | Owner | Estimate / Status |
| --- | --- | --- | --- |
| **EventStore SDK implementation & unit/live tests** | 31 product files + 2 testing-library files + 18 test files (focused and PostgreSQL live-sidecar suites) | EventStore | Candidate code already authored in `228b531b0` |
| **EventStore PR isolation, compatibility & CI closure** | Isolate `228b531b0` from `3073cae11`, run `check.py`, API compatibility vs. `v8.0.0`, and full CI + live-sidecar gates | EventStore | 1–2 engineer-days after Owner approval (see Standing assumptions below) |
| **Platform retained `state.postgresql/v1` & OIDC qualification** | Migrate `probe_state_store.py` from `state.redis/v1` to `state.postgresql/v1`, configure isolated component + DB roles + OIDC verifier client, rehearse rollback/recovery | Platform | 3–5 engineer-days; dedicated PostgreSQL table/database capacity within existing cluster (see Standing assumptions below) |
| **Projects `Setup` adoption & Folders integration** | Pin released EventStore minor package, implement Setup `PrivateIntent` schema, `VerifyTargetAsync` callback, worker-bound lease host, and end-to-end tests | Projects + Folders | 3–5 engineer-days after EventStore package release and Platform qualification (see Standing assumptions below) |
| **Ongoing infrastructure / metered dependencies** | Zero new metered third-party APIs, zero LLM/probabilistic components, zero new EventStore NuGet packages; EventStore bounds incremental storage to O(1) rows per task plus one `<= 16 KiB` content-free `ReadModelBatchMarker` per transaction in the isolated `state.postgresql/v1` store, scaling linearly with retained task count | Platform | Incremental PostgreSQL storage/IOPS within existing Platform cluster capacity (see Standing assumptions below) |

### Standing assumptions

The effort and capacity estimates above remain unconfirmed planning estimates (not individually verified by Platform or Projects teams):

- **EventStore PR & CI closure (`Executive summary`, `Cost and effort`):** `[ASSUMPTION: 1–2 engineer-days for EventStore PR isolation, API compatibility check, and CI verification, excluding Platform hosted qualification and Projects Setup integration.]`
- **Platform qualification (`Cost and effort`, `DEC-5`):** `[ASSUMPTION: 3–5 engineer-days; requires dedicated PostgreSQL table/database capacity provisioned within existing Platform PostgreSQL cluster.]`
- **Projects `Setup` adoption (`Cost and effort`, `DEC-6`):** `[ASSUMPTION: 3–5 engineer-days after EventStore package release and Platform qualification.]`
- **PostgreSQL storage/IOPS capacity (`Cost and effort`):** `[ASSUMPTION: Incremental PostgreSQL storage/IOPS stays within existing Platform cluster capacity; Platform owns retention/compaction TTL policy.]`

## Open questions

*Note: Former `Q-1` (`FakeAggregateActor` verifier hook) resolved on `2027-01-02` via `DEC-4` — `FakeAggregateActor` stays expiry/version-only and worker-bound actor fencing is tested directly against `AggregateActor` + `InMemoryStateManager`.*

1. **Q-2 — Platform `state.postgresql/v1` retention and marker compaction:** What retention window and cleanup job will Platform apply to terminal `durable-task-admission-v1-*`, `durable-task-id-v1-*`, and content-free `ReadModelBatchMarker` rows in the isolated Durable Task PostgreSQL table? **Owner:** Platform Owner. **Needed by:** `DEC-5` hosted qualification sign-off.
2. **Q-3 — Durable Task host runtime operating envelope:** What exact values for `leaseDuration`, `ClockSkewSafetyMargin`, and `dependencyFailureBudget` will Platform configure in the Durable Task host runtime configuration (distinct from `ProductionProfileV2`'s closed `deploy/dapr/production-profile.yaml` schema, which holds only the `state.postgresql/v1` component, physical target, OpenBao secret, and OIDC issuer)? **Owner:** Platform Owner with EventStore Owner. **Needed by:** `DEC-5` hosted qualification sign-off.
3. **Q-4 — Projects `Setup` concrete `PrivateIntent` / `DelegationProvenance` byte ceilings:** What exact `MaxBytes` and `MaxCombinedPrivateBytes` ceilings (below EventStore's `1_048_576`-byte canonical batch manifest ceiling) will Projects enforce for `Setup`? **Owner:** Projects Owner. **Needed by:** `DEC-6` Projects adoption PR.
4. **Q-5 — Disposition of local/remote BMAD tooling commits (`10ecb5c02`, `3073cae11`; tracked in `DEC-2`):** Will the EventStore Owner submit the BMAD skill updates (`10ecb5c02` on local `main`, `3073cae11` on `origin/feat/durable-task-guarded-persistence`) on a separate chore PR or discard them when resetting branches? (Excluded from the Durable Task product PR; non-blocking for creating the isolated PR branch off `fa079aeaa`.) **Owner:** EventStore Owner. **Needed by:** Before resetting local `main` and `feat/durable-task-guarded-persistence`.
