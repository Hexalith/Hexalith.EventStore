---
title: 'Sprint Change Proposal: Story 3.21 Kafka-Only Phase A Admission Decisions (Pressure Predicate, Rotation Attribution, and Builds Pin Alignment)'
date: '2026-12-01'
project: 'eventstore'
trigger_story: '3.21 (3-21-production-dapr-runtime-pin-and-durable-broker-qualification)'
status: 'approved'
approved_date: '2026-12-01'
approved_decisions: 'A1 + B1-lean + C1 (v6.12.2)'
scope_classification: 'Moderate'
author: 'Administrator (owner-approved course correction via bmad-correct-course)'
---

# Sprint Change Proposal — Story 3.21 Kafka-Only Phase A Admission Decisions (2026-12-01)

> **Status: APPROVED (`2026-12-01`, owner direction: `"apply recommended"` → `A1 + B1-lean + C1 (v6.12.2)`).**
> Planning, spec, epic, and evidence-contract documentation is updated to bind these admission decisions for the forthcoming versioned Phase A Kafka-only 12-vector profile (`diagnosticVersion: 2`). Hosted execution, production changes, AD-26 promotion, Story 4.16 Path C1 proof, Platform Phase B staging/Kubernetes rehearsal, Story 3.19/5.7 publication, and Story 8.11 G5 remain behind their existing gates. Historical locks, Candidate-02 (`20/24`, technical FAIL), RabbitMQ DW-28 deferral, and all Story 2.18 commits remain untouched.

---

## 1. Issue Summary

### Problem Statement

Story 3.21 (*Production Dapr Runtime and Durable Broker Qualification*) completed its `2026-12-01` offline toolchain verification (`278bbdfb1`) and confirmed that all approved Dapr `1.19.2` runtime / `1.19.1` CLI / `1.19.1` SDK identities match across Platform Story 4.5, EventStore's 1.19.2 intake lock, and Builds source catalogs, with **165/165** offline Python qualification tests passing. Three concrete blockers prevented authoring and admitting the versioned **Phase A Kafka-only 12-vector execution profile** (`deploy/dapr/qualification/<kafka-profile>.json`):

1. **Kafka pressure stop rule (stock Kafka `4.3.1` limitation):** The `diagnosticVersion: 1` `pressure_rejection` predicate required Dapr `google.rpc.ErrorInfo` carrying Kafka protocol error `89` (`THROTTLING_QUOTA_EXCEEDED`: `"kafka server: The throttling quota has been exceeded"`). Bounded source inspection of pinned Kafka `4.3.1` (`26b251a451ce941d3d7a55e6487bcb7f16b5ad48`, `KafkaApis.scala#L487-L527`) confirmed that bandwidth (`producer_byte_rate`) and request quotas throttle client channels (`throttleTimeMs`) without replacing Produce partition results with error `89` (which is only thrown by `StrictControllerMutationQuota` on administrative mutations). Candidate-02 achieved `acknowledgedLoss = 0` but failed `pressure_rejection` with two HTTP `204`s and six generic timeout/500 responses.
2. **Kafka rotation stop rule (stock Kafka `4.3.1` / Dapr `1.19.2` limitation):** The `2026-11-14` controlled-association and observation-feasibility stop rules blocked instrumentation because:
   - The harness reused one `qualification-publisher` across scenarios 1–9 before entering `secret-rotation`; Dapr's outbound resiliency runner (`pkg/resiliency/policy.go`) can detach timed-out goroutines without joining them, and Sarama `SyncProducer` (`v1.60.0`) exposes no non-closing `Flush()` barrier.
   - Stock Kafka `4.3.1` (`RequestConvertToJson.java#L529`) disables Produce record payload serialization (logging only byte size), and `StandardAuthorizerData` audit lines carry no connection/correlation/CloudEvent ID, making unique HTTP-message-ID-to-Produce-request correlation inside stock broker logs impossible without modifying Kafka or breaking mTLS with a MITM proxy.
3. **Builds pin drift and offline publication alignment:** EventStore `.config/dotnet-tools.json` pinned `Hexalith.Builds.Module.Cli` `6.8.5` (`deccbc3b`), while EventStore `HEAD` pinned `references/Hexalith.Builds` at untagged `6d560cb3` (`v6.12.2-3-g6d560cb3`, byte-identical tree to `v6.12.2`), EventStore `b100b81c` (referenced by Platform `eng/current-tuple-source.json`) pinned `v6.11.3` (`e66d782a`), Platform `HEAD` (`e1be7961`) pinned `v6.11.2` (`f7e99f15`), and `Hexalith.CiCd/builds-version` pinned `v6.12.1` (`dd4b4864`). Meanwhile, `/tmp/hexalith-package-publication.v1.json` (SHA-256 `d007b6dd…`) already authenticated `v6.12.2` (`9ebef318`), whose `.nupkg` needed one-time offline caching.

### Supporting Evidence

- `_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-production-dapr-runtime-pin-and-durable-broker-qualification-plan.md` (`#offline-toolchain-verification-and-revision-reconciliation--2026-12-01`)
- `docs/implementation/story-3-21-kafka-bounded-investigation.md`
- `docs/implementation/story-3-21-broker-remediation-evidence-contract.md`
- `references/Hexalith.Platform/docs/implementation/story-4-17-next-candidate-intake.md`
- `references/Hexalith.Platform/docs/implementation/story-4-17-kafka-rotation-observation-feasibility.md`
- `references/Hexalith.Platform/docs/implementation/story-4-17-kafka-controlled-association.md`
- Local `daprd` binary verification (`~/.dapr/bin/daprd`, Sarama `v1.60.0`): exact `ErrNotEnoughReplicas` string confirmed as `"kafka server: Messages are rejected since there are fewer in-sync replicas than required"` (no trailing period).
- Local `Hexalith.Builds` git comparison: `git diff v6.12.2..6d560cb3` is empty (zero file delta); `Props/dapr-toolchain-sha256.json` is byte-identical across `v6.8.5`, `v6.11.2`, `v6.11.3`, `v6.12.1`, `v6.12.2`, and `6d560cb3` (all select Dapr runtime `1.19.2`, CLI `1.19.1`, SDK `1.19.1`).

---

## 2. Change Analysis Checklist & Impact Assessment

### Checklist Status

- **Section 1 — Trigger & Context:** `[x] Done` — Stock Kafka `4.3.1` / Dapr `1.19.2` technical limits and cross-repo Builds pin drift verified offline on `2026-12-01`.
- **Section 2 — Epic Impact:** `[x] Done` — Scoped within Epic 3 (Story 3.21) and coordinated Platform Story 4.17 Phase A; no epic resequencing, no new epics, no obsolete epics.
- **Section 3 — Artifact Conflict Analysis:** `[x] Done`
  - **PRD (`prd.md`):** `[x] No conflict` — FR1–FR37, NFR1–NFR19, and `§11.4` product gates (`G-APPEND`, `G-RUNTIME-PARITY`, `G5`, canonical `deploy/dapr/production-profile.yaml`) remain 100% intact.
  - **Architecture (`architecture.md`):** `[x] No conflict` — Adopted AD-26 (Kafka MVP target, promotion qualification gates), AD-5 (Path C1), AD-8, AD-11/AD-12, AD-24, AD-31, AD-34, AD-36 remain unchanged.
  - **UI/UX (`ux.md`, `DESIGN.md`, `EXPERIENCE.md`):** `[N/A]` — Backend broker qualification tooling and build pin alignment only.
  - **Epics (`epics.md`) & Story Spec (`spec-3-21-...md`):** `[x] Done` — Updated for approved `diagnosticVersion: 2` Kafka-only Phase A predicates and `v6.12.2` Builds target; historical predicates/locks and `<frozen-after-approval>` preserved verbatim.
  - **Secondary Artifacts:** `[x] Done` (EventStore contract/investigation docs reconciled) / `[!] Handoff` (Platform `story-4-17-next-candidate-intake.md`, cross-repo `v6.12.2` Builds pin alignment, and subsequent `diagnosticVersion: 2` Kafka-only profile implementation slice).
- **Section 4 — Path Forward Evaluation:** `[x] Done` — **Option 1: Direct Adjustment** selected.
- **Section 5 — Sprint Change Proposal:** `[x] Done` — Finalized.
- **Section 6 — Owner Approval & Handoff:** `[x] Done` — Approved by Administrator (`2026-12-01`, `"apply recommended"` → **`A1 + B1-lean + C1 (v6.12.2)`**); `sprint-status.yaml` keeps `epic-3: in-progress` and `3-21-...: in-progress`.

### Impact Summary

| Dimension | Impact |
|---|---|
| **Epic / Story Scope** | Confined to **Story 3.21** (EventStore) and **Story 4.17 Phase A** (Platform), plus shared `v6.12.2` pin sync with **Hexalith.Builds / Hexalith.CiCd**. Downstream Stories `3.17`, `3.19`, `4.16`, `5.7`, `5.9`, `7.22`, `8.11` (G5) and Platform `4.9`/`4.16`/`4.22` retain every existing gate unchanged. |
| **Historical Evidence Preservation** | **Zero retroactive mutation.** Historical locks (`runtime-lock.json`, `runtime-lock-1.19.1.json`, `runtime-lock-1.19.1-platform-config-v1.json`, `runtime-lock-1.19.2-platform-config-v1.json`), Candidate-02 (`20/24`, technical FAIL), RabbitMQ DW-28 deferral, and historical Nov 9 rotation unadjudicability remain untouched. |
| **Risk & Effort** | **Effort:** Low (~35 LOC pressure + ~65 LOC rotation in `tools/` + versioned Kafka-only lock + coordinated `v6.12.2` pin alignment). **Risk:** Low — strictly stock Kafka `4.3.1`, stock Dapr `1.19.2`, and tagged `Hexalith.Builds` `v6.12.2` with fail-closed independent verification. |

---

## 3. Approved Owner Decisions (`A1 + B1-lean + C1`)

**Selected Path:** **Option 1 — Direct Adjustment.** Neither rollback nor PRD MVP scope reduction is warranted.

---

### Decision (a) — APPROVED: `A1` — Dynamic Topic `min.insync.replicas=2` Durable-Write Quorum Rejection (`NOT_ENOUGH_REPLICAS`, Error `19`)

- **Fault mechanism (stock Kafka `4.3.1`, command-bound, dynamic `kafka-configs.sh`):**
  - Target predeclared single-broker (`replication.factor=1`) topic `qualification.backpressure` (`retention.ms=-1`).
  - Dapr `pubsub.kafka/v1` (`components-contrib` `1.19.2`, IBM Sarama `v1.60.0`) defaults to `Producer.RequiredAcks = sarama.WaitForAll` (`acks=-1`) and `Producer.Retry.Max = 5` (`100ms` backoff).
  - Apply fault: `kafka-configs.sh --alter --entity-type topics --entity-name qualification.backpressure --add-config min.insync.replicas=2`, immediately verified via `kafka-configs.sh --describe --entity-type topics --entity-name qualification.backpressure --all`.
  - In Kafka `4.3.1` `Partition.appendRecordsToLeader`, `inSyncSize (1) < minIsr (2) && requiredAcks == -1` rejects every Produce request **before** `leaderLog.append(...)` with protocol error `19` (`NOT_ENOUGH_REPLICAS`). Zero records are silently appended.
  - Because `ErrNotEnoughReplicas` is retriable in both Sarama (~`0.5–0.6s`) and Dapr resiliency (`2` retries × `200ms`, `3s` outbound timeout → ~`2.0–2.2s` total, well within the `12s` HTTP timeout), this exercises real retry exhaustion and proves Dapr surfaces the broker's rejection error rather than returning HTTP `204` or an unattributable timeout.
  - Remove fault: `kafka-configs.sh --alter --entity-type topics --entity-name qualification.backpressure --delete-config min.insync.replicas`, verified via `--describe --all`.
- **Lean execution sequence (preserving non-vacuous zero acknowledged loss, bounded cancellation, and recovery):**
  1. Stop `qualification-consumer`.
  2. Publish **2 pre-fault baseline controls** to `qualification.backpressure` → require HTTP `204` (`acknowledgedBeforeCount == 2`).
  3. Capture `before` native offset / consumer-group snapshot.
  4. Apply `min.insync.replicas=2` + `--describe` effective receipt.
  5. Publish **3 fault-window messages** to `qualification.backpressure` (`timeout=12`) → require at least 1 (and every rejected publication) to satisfy the exact `NOT_ENOUGH_REPLICAS` predicate below, with **zero** persisted effects for rejected IDs.
  6. Remove `min.insync.replicas` override + `--describe` restored receipt.
  7. Publish **2 post-fault recovery controls** to `qualification.backpressure` → require HTTP `204` (`acknowledgedAfterCount == 2`), proving write-path recovery.
  8. Capture `afterPublish` native offset / consumer-group snapshot.
  9. Run the unchanged separate **paused-broker cancellation control**: `docker pause`, publish `cancelledMessageId` (`timeout=1`) → synthetic HTTP `599` within `boundedSeconds <= 10` (`abs(bound - elapsed) <= 0.25`, `abs(bound - wall) <= 0.25`), `docker unpause`.
  10. Restart `qualification-consumer`; wait up to `10s` for persisted Dapr state readback of all acknowledged IDs (`acknowledgedLoss == 0` over `>= 4` acknowledged IDs: 2 pre-fault + 2 post-fault; `rejectedPersistedEffects == 0`).
  11. Capture `afterReadback` native offset / consumer-group snapshot and reconcile every exact ID (`publicationReconciliation`).
- **Exact verifier predicate (`diagnosticVersion: 2`, Kafka-only profile only):**
  - `400 <= httpStatus < 599`
  - `google.rpc.ErrorInfo` with `domain == "dapr.io"`, `reason == "DAPR_PUBSUB_PUBLISH_MESSAGE"`, `metadata.topic == "qualification.backpressure"`, and exact error:
    `"kafka server: Messages are rejected since there are fewer in-sync replicas than required"` *(verified in local `daprd` Sarama `v1.60.0` binary; no trailing period)*.
  - Command-bound `apply < describeEffective < firstFaultPublish <= lastFaultPublish < remove < describeRestored < firstRecoveryPublish`.
  - `acknowledgedCount >= 4`, `acknowledgedLoss == 0`, `rejectedPersistedEffects == 0`, `cancelled == True`, `boundedSeconds <= 10`, and exact-ID `publicationReconciliation`.
- **Rejected alternatives:** `A2` (`max.message.bytes=1024` / `MESSAGE_TOO_LARGE` — static payload-framing check, non-retriable); `A3` (accepting `producer_byte_rate` timeouts — violates the rule that timeouts are uncertain writes).

---

### Decision (b) — APPROVED: `B1-lean` — Dedicated Live Old-Publisher + Broker `StandardAuthorizerData` `DENY` Audit

- **Pragmatic attribution design (eliminates detached-retry ambiguity by construction without `/proc` parsing, MITM proxies, custom Log4j configs, or extra Phase A cold-sidecar schema mutations):**
  1. **Dedicated live old-generation publisher:** At the start of `secret-rotation` (while OpenBao `secret/data/dapr/qualification-kafka` is at generation 1 = `User:CN=client`), stop the prior-scenario `self.publisher` and start a fresh dedicated `old_publisher` (`P_old = old_publisher.pid`, dedicated HTTP port `H_old`, public cert SHA-256 `F_old = digest(client.crt)`, OpenBao KV v2 `version_old`).
  2. **Pre-rotation liveness & zero-detached-retry control on `old_publisher`:** Publish `preRotationMessageId` via `H_old` (`timeout=5`) → require `HTTP 204`, `elapsedSeconds < 2.5` (strictly below Dapr's `3s` outbound resiliency timeout, proving the timeout-detachment branch was never entered), and `preRotationEffects == 1` (`receiptCount == 1`).
  3. **Rotate credentials & positive new-generation control:** Add `User:CN=rotated` ACLs; write generation 2 (`rotated.crt`/`rotated.key`, public cert SHA-256 `F_new != F_old`) to OpenBao capturing KV v2 `version_new > version_old`; restart `qualification-consumer` and launch `new_publisher` (`P_new != P_old`, `H_new != H_old`) while keeping `old_publisher` continuously live. Publish `newMessageId` via `H_new` → require `HTTP 204` and `newGenerationEffects == 1`.
  4. **Revoke generation 1 & live stale publish + broker `DENY` audit:**
     - Install `User:CN=client DENY` (`--operation All`) ACLs on every bound topic and verify with `kafka-acls.sh --list --topic qualification.events` (`User:CN=client DENY` + `User:CN=rotated ALLOW`).
     - Confirm `old_publisher.poll() is None` immediately before and immediately after publishing `staleMessageId` via `H_old` (`timeout=5`) — because Python's un-reaped `subprocess.Popen` handle holds the live child, the OS cannot reuse `P_old` while `poll() is None`.
     - Capture the **complete** broker authorizer audit log (verified offline on the pinned `apache/kafka:4.3.1` image — whether `/opt/kafka/logs/kafka-authorizer.log` or full container stdout — never `docker logs --tail 150`) with SHA-256 and pre/post delta.
     - Wait the unchanged `3s` post-denial observation window and capture persisted Dapr state readback.
- **Exact verifier predicate (`diagnosticVersion: 2`, Kafka-only profile only):**
  - **Live process & credential-generation continuity:** `old_publisher` live (`poll() is None`) across pre-rotation, pre-stale, and post-stale checks; `P_old != P_new`; `H_old != H_new`; `F_old != F_new` (public PEM SHA-256 only, zero private keys); OpenBao KV v2 `version_old < version_new`.
  - **Pre-rotation control:** `preRotationMessageId` via `H_old` returned `HTTP 204`, `elapsedSeconds < 2.5`, `preRotationEffects == 1`, `receiptCount == 1`.
  - **Positive new-generation control:** `newMessageId` via `H_new` returned `HTTP 204`, `newGenerationEffects == 1`.
  - **Attributable Dapr HTTP denial:** `staleMessageId` via `H_old` returned HTTP `400–598` within `5s` carrying `google.rpc.ErrorInfo` (`domain == "dapr.io"`, `reason == "DAPR_PUBSUB_PUBLISH_MESSAGE"`, `metadata.topic == "qualification.events"`, `metadata.error == "kafka server: The client is not authorized to access this topic"`).
  - **Broker serving-state `StandardAuthorizerData` `DENY` witness:** Complete retained broker authorizer audit delta between ACL-list and stale-publish completion contains a stock `INFO` record matching:
    `Principal = User:CN=client is Denied Operation = Write .* on resource = Topic:LITERAL:qualification\.events for request = Produce`
    with zero log truncation.
  - **Zero stale persisted effects:** `staleMessageId` has `receiptCount == 0` and `effectCount == 0` after the `3s` window; exact-ID `publicationReconciliation` covers `preRotationMessageId`, `newMessageId`, and `staleMessageId`.
- **Explicit honesty boundaries & Phase B deferral:**
  - Does **not** claim per-message CloudEvent-ID correlation inside stock Kafka Produce wire logs.
  - Historical `2026-11-09` failures remain **`unadjudicable on retained historical evidence`**.
  - Cold old-generation certificate/PKI revocation testing is deferred to **Phase B** (Kubernetes + OpenBao PKI rehearsal), avoiding unnecessary extra OpenBao secret/component schema mutations in Phase A's 12-vector Docker harness.
- **Rejected alternatives:** `B2` (TLS-terminating MITM proxy — breaks stock mTLS, over-engineered); `B3` (bare HTTP `ErrorInfo` without isolated lifetime, generation separation, or broker `DENY` audit).

---

### Decision (c) — APPROVED: `C1` — Align on Tagged `Hexalith.Builds` `v6.12.2` (`9ebef3185051adc0dc0c0393e9c33998f048d712`)

- **Selected release:** **`v6.12.2`** (`9ebef3185051adc0dc0c0393e9c33998f048d712`).
- **Why `v6.12.2`:**
  - Tree is **byte-identical** to EventStore's current untagged `references/Hexalith.Builds` gitlink `6d560cb3` (`git diff v6.12.2..6d560cb3` is empty) — zero downgrade or props drift, and EventStore's 72-project Release restore already passed offline with 6/6 `Dapr.*` `1.19.1` hashes matching.
  - Selects the exact approved Dapr tuple (`1.19.2` runtime / `1.19.1` CLI / `1.19.1` SDK, byte-identical `Props/dapr-toolchain-sha256.json`) and includes `fix(module): clarify durable suite preflight`.
  - Authenticated `hexalith-package-publication.v1.json` (SHA-256 `d007b6dd2cdfa6885ab45642bb1eb9cb8252cd1f374604b04d1c841ef5d27dac`, run `46589344222`, artifact `15459042264`, `Hexalith.Builds.Module.Cli` `archiveSha256`: `2e02e6b483701c9f4ad31d721f81b10ef4f763d207a0b3351f6cc85e7eed13c9`, `Hexalith.Builds.Tooling.dll`: `4416c0612a1026850391821b440e14561c371720858663cda66b06ddc7533397`) is already verified locally at `/tmp/hexalith-package-publication.v1.json`.
- **Required alignment actions before authoring the Kafka-only 12-vector profile:**
  1. **Durable offline retention & CLI hash verification:** Retain `v6.12.2`'s `hexalith-package-publication.v1.json` (`d007b6dd…`) outside `/tmp`, fetch `Hexalith.Builds.Module.Cli` `6.12.2` `.nupkg` into the offline NuGet feed, and verify `archiveSha256` (`2e02e6b4…`), `Hexalith.Builds.Tooling.dll` (`4416c061…`), and embedded `platform-version-catalog.json` against `v6.12.2` source (`1.19.2` / `1.19.1` / `1.19.1`).
  2. **EventStore alignment:** Update `.config/dotnet-tools.json` (`6.8.5` → `6.12.2`) and `references/Hexalith.Builds` gitlink (`6d560cb3` → `9ebef318` / `v6.12.2`), then re-verify isolated offline `dotnet tool restore` and clean Release `dotnet restore Hexalith.EventStore.slnx` (6/6 `Dapr.*` `1.19.1` hashes).
  3. **Platform alignment:** Update `.config/dotnet-tools.json`, `eng/builds-tool.lock.json`, `eng/builds-tuple.json`, and `references/Hexalith.Builds` gitlink (`f7e99f15` → `9ebef318`), plus `eng/current-tuple-source.json` once EventStore's aligned qualification commit exists.
  4. **`Hexalith.CiCd` sync:** Advance `builds-version` (`v6.12.1` → `v6.12.2`) per CiCd ownership policy.

---

## 4. Applied Documentation Updates & Downstream Implementation Scope

### Applied in This Course Correction (EventStore Repository Only)

1. **`_bmad-output/initiative-eventstore/sprint-change-proposal-2026-12-01-story-3-21-kafka-phase-a-admission.md`:** Finalized as `approved` (`2026-12-01`, `A1 + B1-lean + C1 (v6.12.2)`).
2. **`_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-production-dapr-runtime-pin-and-durable-broker-qualification-plan.md`:** Added `## Approved Kafka-only Phase A Admission Decisions — 2026-12-01` and Spec Change Log entry, preserving `<frozen-after-approval>`, `## Tasks & Acceptance`, `status: 'in-progress'`, and all historical sections unchanged.
3. **`_bmad-output/initiative-eventstore/archive-v6/epics.md`:** Updated Story 3.21's third `Given/When/Then` Acceptance Criterion to bind the approved `2026-12-01` `diagnosticVersion: 2` Kafka-only Phase A predicates.
4. **`docs/implementation/story-3-21-broker-remediation-evidence-contract.md`** and **`docs/implementation/story-3-21-kafka-bounded-investigation.md`:** Added dated `2026-12-01` owner-decision reconciliation notes superseding the error-89 and broker-log-HTTP-ID stop rules **only** for the versioned `diagnosticVersion: 2` Kafka-only successor, preserving all historical sections and RabbitMQ DW-28 deferral verbatim.

### Downstream Implementation Handoff (Separate Execution Slices)

1. **Builds Pin Alignment (`EventStore`, `Platform`, `Hexalith.CiCd`):** Execute the `v6.12.2` alignment and durable offline retention of `hexalith-package-publication.v1.json` + `Hexalith.Builds.Module.Cli 6.12.2` `.nupkg`.
2. **Offline Dapr Archive Staging (`Platform 4.17` / `Hexalith.Builds` / `EventStore 3.21`):** Stage official Linux `amd64` archives (`daprd_linux_amd64.tar.gz` `v1.19.2` `a5ab822a…`, `dapr_linux_amd64.tar.gz` `v1.19.1` `6e9a339d…`) and verify `daprd` `1.19.2` (`96d2a0ae…`).
3. **Versioned Kafka-Only 12-Vector Profile & Verifier (`EventStore 3.21`):**
   - Author `deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json` (`brokers: ["kafka"]`, 12 Kafka vectors only, refusing missing Kafka vectors or extra brokers, reconciling the non-authorizing verifier refusal wording per the `2026-11-29` AD-26 adoption note).
   - Implement `diagnosticVersion: 2` pressure (`A1`: `min.insync.replicas=2` / `NOT_ENOUGH_REPLICAS`) and rotation (`B1-lean`: dedicated live `old_publisher` + pre-rotation `< 2.5s` control + `poll()/pid` + cert/KV sep + Dapr `ErrorInfo` + stock broker `StandardAuthorizerData` `INFO` `DENY` audit) in `tools/{qualify-dapr-brokers,dapr_broker_qualification,dapr_runtime_qualification,dapr_platform_broker_configuration}.py` with full unit & mutation tests in `tools/tests/`.
   - Confirm the pinned `apache/kafka:4.3.1` container image's exact authorizer audit log path/appender offline before proposing hosted dispatch.
   - Keep all historical locks (`runtime-lock.json`, `runtime-lock-1.19.1.json`, `runtime-lock-1.19.1-platform-config-v1.json`, `runtime-lock-1.19.2-platform-config-v1.json`) byte-identical.
4. **Platform 4.17 Handoff (`Hexalith.Platform`):** Reconcile `docs/implementation/story-4-17-next-candidate-intake.md` with the approved `A1 + B1-lean + C1 (v6.12.2)` decisions, align Platform Builds pins to `v6.12.2`, freeze a Kafka-only configuration JSON + clean dispatch revision, and request **separate explicit single-attempt hosted execution approval**.

---

## 5. Implementation Handoff & Preserved Gates

- **Change Scope Classification:** **Moderate** — Routed to **EventStore 3.21 Developer Agent**, **Hexalith.Builds / Hexalith.CiCd Maintainer**, and **Platform 4.17 Owner**.
- **Unchanged Gates (Explicitly Preserved):**
  - **Hosted execution:** Blocked until offline verification of `runtime-lock-1.19.2-kafka-only-v1.json` + separate explicit single-attempt dispatch approval.
  - **Production cluster changes:** Blocked pending separate exact-bundle approval.
  - **AD-26 promotion (`production-promoted`) & Stories 3.19/5.7:** Blocked pending verified 12/12 Phase A Kafka pass, Story 4.16 Path C1 proof, Story 7.22 restore posture, Platform Phase B staging/Kubernetes rehearsal, canonical `deploy/dapr/production-profile.yaml`, and PR + green CI + explicit maintainer approval.
  - **Story 8.11 (G5):** Blocked pending full G5 Server/packaged-consumer/Parties parity/rollback packet and multi-role approval.
  - **Tracker status:** `epic-3: in-progress` and `3-21-production-dapr-runtime-pin-and-durable-broker-qualification: in-progress` unchanged; Candidate-02 remains `20/24 PASS, technical FAIL`, broker selection `null`, production eligibility `FAIL`.
