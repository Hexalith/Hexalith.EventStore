---
title: 'Story 3.21 Kafka-Only Phase A Profile and Verifier (A1 + B1-lean, diagnosticVersion: 2)'
type: 'feature'
created: '2026-12-01'
status: 'done'
baseline_commit: '27ff317a2ce80c0c22e6c67d9fea26dff24297ce'
route: 'dispatch'
story_key: '3-21-production-dapr-runtime-pin-and-durable-broker-qualification'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-3-context.md'
  - '{project-root}/_bmad-output/planning-artifacts/sprint-change-proposal-2026-12-01-story-3-21-kafka-phase-a-admission.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** `runtime-lock-1.19.2-platform-config-v1.json` is two-broker prepare-only (`captureAdmission: "blocked"`), and `diagnosticVersion: 1` Kafka predicates require stock-unreachable error `89` and uncorrelatable wire-log joins.

**Approach:** Author `deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json` (12 Kafka vectors) and implement `diagnosticVersion: 2` pressure (`A1`: `min.insync.replicas=2` / `NOT_ENOUGH_REPLICAS`) and rotation (`B1-lean`: dedicated live `old_publisher` + untruncated `StandardAuthorizerData` `INFO` `DENY` audit) across producer, verifier, installer, and C# caller, verified strictly offline.

## Boundaries & Constraints

**Always:** Keep all five historical locks, `platform-candidate-02.json`, and existing `public-identities/` archives byte-identical. Archive displaced pre-edit bytes for `1.19.2-platform-config-v1` under `public-identities/1.19.2-platform-config-v1-inputs/` first. Make `runtime-lock-1.19.2-kafka-only-v1.json` capture-enabled (no `captureAdmission: "blocked"`, while running zero live infrastructure in this offline slice), require an unpinned Kafka-only `--platform-config` (schema-3 packet rejecting any `"rabbitmq"` key), and enforce exact 12 Kafka vectors, rejecting missing vectors or extra brokers. Bind Dapr `1.19.2` runtime/components, `1.19.1` CLI/SDK, `apache/kafka:4.3.1`, and OpenBao `2.6.2` Linux `amd64` children from `runtime-lock-1.19.2.json`. Reconcile verifier AD-26 non-authorizing refusal wording to adopted-AD-26 PR/CI/maintainer governance while keeping production eligibility `FAIL`. Preserve the 5 uncommitted Story 2.18 files untouched.

**Never:** Run live Docker, Kubernetes, CI, or network downloads. Touch `.config/dotnet-tools.json`, `references/Hexalith.Builds`, sealed workflows, Candidate-02 (`20/24` FAIL), RabbitMQ DW-28 deferral, or Story 3.21 `in-progress` status. Emit private keys, truncate broker logs (`--tail 150`), or claim wire CloudEvent-ID correlation or Phase B cold-cert revocation.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Behavior | Error Handling |
| --- | --- | --- | --- |
| Kafka-only matrix | `runtime-lock-1.19.2-kafka-only-v1.json` + Kafka-only `--platform-config` + 12 Kafka vectors | Capture-enabled schema-3 lock; accepts `kafka` only; `--validate-only` exits `0` | Reject missing `--platform-config`, `"rabbitmq"` key, missing Kafka vector, or extra broker |
| A1 pressure (`v2`) | `min.insync.replicas=2` apply/`--describe`/3 fault publishes/remove/`--describe`, 2 pre + 2 post controls, paused-broker `599` `<= 10s` | Exact Dapr `ErrorInfo` (`NOT_ENOUGH_REPLICAS`), `acknowledgedCount >= 4`, `acknowledgedLoss == 0`, `rejectedPersistedEffects == 0` | FAIL on wrong error, order, `< 4` acks, persisted rejected ID, or missing `--describe` |
| B1-lean rotation (`v2`) | Fresh `old_publisher`, `< 2.5s` `204` control, rotated `new_publisher`, `DENY` ACL + list, `old_publisher.poll() is None`, stale publish, untruncated audit delta | Dapr `400–598` `ErrorInfo`, stock `StandardAuthorizerData` `INFO` `DENY` match, `staleEffects == 0`, `newGenerationEffects == 1` | FAIL on reused PID/port/cert/KV, `elapsed >= 2.5s`, dead `old_publisher`, truncated/missing log, missing `DENY`, or key leak |
| Historical locks | Schema 1/2/3 `diagnosticVersion: 1` locks & packets | Existing 24-vector predicates and archived inputs pass | Reject v2 under v1 locks and v1 under Kafka-only lock |
| Authority check | `--require-production-authority` | Truthful `FAIL` citing missing adopted-AD-26 PR/CI/maintainer promotion, 4.16, 7.22, Phase B rehearsal, and 3.19 binding | Never issue authority or select a broker |

</frozen-after-approval>

## Code Map

- `deploy/dapr/qualification/public-identities/1.19.2-platform-config-v1-inputs/` — new pre-edit snapshot for displaced `1.19.2-platform-config-v1` inputs (`1.19.1-platform-config-v1-inputs/` pattern).
- `deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json` — new lock (`profileId: "kafka-only-1.19.2-v1"`, `brokers: ["kafka"]`, `diagnosticVersion: 2`, Kafka + Dapr + OpenBao images).
- `tools/dapr_runtime_qualification.py` (L10–106) — register `KAFKA_ONLY_1192_PROFILE`/`ID` and `PLATFORM_1192_INPUTS`; update `profile_path`, `image_reference`, `control_binary_sha`, `load_profile`, `capture_tools`, `source_input`.
- `tools/dapr_platform_broker_configuration.py` (L16–395) — scope `parse_configuration`, `expected_components`, and `validate_configuration_packet` by allowed brokers (reject `"rabbitmq"` on Kafka-only).
- `tools/install-dapr-qualification-tools.py` (L14–59) — accept `KAFKA_ONLY_1192_ID` archive URLs.
- `tools/qualify-dapr-brokers.py` (L55–95, L328–331, L441–493, L560–650, L787–883, L1043–1098) — profile-scoped `--brokers`, `diagnosticVersion: 2` Kafka `A1` and `B1-lean` (dedicated `old_publisher`, `< 2.5s` control, `poll()`/PID/port/cert-SHA256/KV-version, untruncated `/opt/kafka/logs/kafka-authorizer.log` + rotated segments or full stdout delta).
- `tools/dapr_broker_qualification.py` (L13–88, L125–235, L267–484, L626–803) — Kafka-only 12-vector lock/packet validation, `diagnosticVersion: 2` `A1`/`B1-lean` fail-closed predicates, v1 preservation, L799–800 AD-26 refusal wording.
- `tests/Hexalith.EventStore.IntegrationTests/Fixtures/DurableBrokerQualificationFixture.cs` (L21–73) & `ContractTests/DurableBrokerConfigurationInputTests.cs` (L8–46) — add Kafka-only profile pairing (`--brokers kafka`).
- `tools/tests/test_dapr_kafka_only_qualification.py` (new) & `tools/tests/test_dapr_*.py` — offline unit, mocked-producer, synthetic-packet, and mutation suites.
- Immutable: `runtime-lock*.json` (all 5 existing locks), `platform-candidate-02.json`, existing `public-identities/*`.

## Tasks & Acceptance

**Execution:**
- [x] `deploy/dapr/qualification/public-identities/1.19.2-platform-config-v1-inputs/` -- snapshot exact pre-edit bytes of modified `1.19.2-platform-config-v1` inputs -- preserves immutable lock verification.
- [x] `tools/dapr_runtime_qualification.py` & `tools/install-dapr-qualification-tools.py` -- register `KAFKA_ONLY_1192_PROFILE`/`ID`, wire `PLATFORM_1192_INPUTS` in `source_input`, parameterize `capture_tools`, and support installer `--validate-only` -- adds explicit dispatch without breaking historical locks.
- [x] `tools/dapr_platform_broker_configuration.py` -- broker-scope parsing, rendering, and schema-3 packet verification so Kafka-only rejects `"rabbitmq"` -- preserves two-broker behavior while isolating Kafka-only.
- [x] `tools/qualify-dapr-brokers.py` -- enforce profile-scoped `--brokers` and implement `diagnosticVersion: 2` Kafka `A1` pressure and `B1-lean` rotation with untruncated broker authorizer log delta -- implements approved Phase A producer behavior.
- [x] `tools/dapr_broker_qualification.py` -- validate Kafka-only lock/12-vector packet, implement fail-closed `diagnosticVersion: 2` `A1`/`B1-lean` predicates and downgrade guards, and reconcile L799–800 AD-26 refusal wording -- provides independent adjudication.
- [x] `tests/Hexalith.EventStore.IntegrationTests/Fixtures/DurableBrokerQualificationFixture.cs` & `ContractTests/DurableBrokerConfigurationInputTests.cs` -- wire `runtime-lock-1.19.2-kafka-only-v1.json` (`--brokers kafka`) and pairing tests -- keeps C# caller aligned.
- [x] `deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json` -- author the versioned Kafka-only lock with exact final SHA-256 input hashes -- locks the Phase A profile.
- [x] `tools/tests/test_dapr_kafka_only_qualification.py` & `tools/tests/test_dapr_*.py` -- cover every I/O Matrix row with positive, mocked-producer, and resealed mutation controls under `test_dapr*qualification.py` -- proves fail-closed behavior offline.
- [x] `deploy/dapr/qualification/README.md` & `_bmad-output/implementation-artifacts/spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md` -- document invocation/predicates, note pending offline `apache/kafka:4.3.1` image audit-log check, and record offline verification -- keeps handoff truthful.

**Acceptance Criteria:**
- Given `runtime-lock-1.19.2-kafka-only-v1.json`, when installer and producer `--validate-only` run offline, then both exit `0` for 12 Kafka vectors and reject missing vectors or extra brokers.
- Given valid and mutated `diagnosticVersion: 2` packets (mocked-producer and synthetic), when verified, then valid `A1`+`B1-lean` packets pass while every resealed predicate/log/downgrade mutation fails.
- Given all five historical locks and existing suites, when re-verified after edits, then every historical lock stays byte-identical and all existing Python and C# non-live tests pass.
- Given `--require-production-authority`, when run on any packet, then it exits non-zero with reconciled adopted-AD-26 refusal wording and grants no authority.

## Implementation Notes

- Archived exact pre-edit bytes for all 11 displaced files (`README.md`, 3 C# files, 5 Python tools, 2 Python test files) under `deploy/dapr/qualification/public-identities/1.19.2-platform-config-v1-inputs/` with `archive.json` so all five historical locks continue to verify without mutation.
- Authored `deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json` (SHA-256 `b7d623c28462732159b685663f61c5a815858a41ad0f0201c17be34f15fa7ab0`, 61 inputs, capture-enabled, `profileId: "kafka-only-1.19.2-v1"`, `brokers: ["kafka"]`, `diagnosticVersion: 2`, Linux `amd64` children from `runtime-lock-1.19.2.json`).
- Implemented broker-scoped configuration validation (rejecting `"rabbitmq"` keys on Kafka-only), `diagnosticVersion: 2` `A1` pressure (`min.insync.replicas=2` / `NOT_ENOUGH_REPLICAS`) and `B1-lean` rotation (dedicated live `old_publisher`, `< 2.5s` `204` control, PID/port/cert-SHA256/KV-version isolation, untruncated `/opt/kafka/logs/kafka-authorizer.log*` or full `docker logs` delta matching `StandardAuthorizerData` `INFO` `DENY`), cross-version downgrade/upgrade guards, and reconciled adopted-AD-26 refusal wording.
- Pending offline check before hosted dispatch: verify on the pinned `apache/kafka:4.3.1` image whether `StandardAuthorizerData` logs to `/opt/kafka/logs/kafka-authorizer.log` or container stdout (both capture paths are implemented and verified offline).

## Spec Change Log

## Review Triage Log

Review pass 1: all three independent review layers (`blind-hunter`, `edge-case-hunter`, `verification-gap`) completed before triage. No `intent_gap`, `bad_spec`, or `defer` entries. Two findings rejected as `false` (`BH15`, `EH11`); 31 findings grouped into 14 `patch` items and sent to the implementation subagent.

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| BH1: `DurableBrokerQualificationTests.cs:26-28` hardcoded brokers | high | patch | Verified: `BothCandidates_AllFaultScenarios_RetainVerifiedOutcomes` loops `new[] { "rabbitmq", "kafka" }` and throws `KeyNotFoundException` on Kafka-only packets. |
| BH2: `dapr_broker_qualification.py:700-702,812-815` readback ordering | high | patch | Verified: neither v2 `secret-rotation` nor v2 `cancellation-backpressure` checks that `readback["commandReceipt"]` occurred after `after_idx` / `cancel_index` (and `afterReadback`). |
| BH3: `dapr_broker_qualification.py:572-636` unbound B1-lean witnesses | medium | patch | Verified: `publisher_ports` includes failed/mutated sidecars and lacks timing separation; `pre_cmd`/`new_cmd` omit `qualification.events` topic check; `kvVersionReceipt` lacks preceding OpenBao `POST` check; `oldPublisherPid`/`newPublisherPid` lack `daprd` process receipt binding. |
| BH4: `qualify-dapr-brokers.py:649-663,1025-1034` authorizer log capture modes | high | patch | Verified: `source_hint="authorizer-log-file"` silently falls back to `container-stdout`; `sh -ec` aborts on empty `ls` making `exit 44` dead code; `ls -1tr` misorders same-second rotated segments; no brief flush settle retry; non-monotonic delta silently becomes `""`. |
| BH5: `dapr_broker_qualification.py:26-28,670-682` permissive audit command & unanchored regex | medium | patch | Verified: `authorizer-log-file` allows arbitrary `docker exec` commands/mismatched before/after `argv`, and `KAFKA_B1_DENY_AUDIT_PATTERN` does not anchor `] INFO Principal =` and `(kafka.authorizer.logger)`. |
| BH6: `dapr_broker_qualification.py:33-43` `kafka_min_isr_restored` false positive | medium | patch | Verified: `DEFAULT_CONFIG:min.insync.replicas=1` in `synonyms={...}` false-matches even when effective `min.insync.replicas=3`; neither helper checks topic header or line-start anchor. |
| BH7: `dapr_broker_qualification.py:333-344,755-816` missing A1 checks | medium | patch | Verified for missing `docker pause`/`unpause` receipt checks, missing cross-phase offset progression (`before >= 2`, `afterPublish >= before + 2`, `afterReadback >= afterPublish`), and unanchored topic substring; `cancelledEffects` is intentionally excluded per uncertain-599 design. |
| BH8: `dapr_broker_qualification.py:312-345,354-357,433-498` missing `diagnosticVersion` & bool coercion | medium | patch | Verified: omitting `diagnosticVersion` on v2 `cancellation-backpressure` raises unhandled `KeyError: 'quotaReceipt'`, and `bool` values pass `== 0`/`== 1` checks on `diagnosticVersion` and v2 counters. |
| BH9: `dapr_broker_qualification.py:500-510,552-555` private-key leak gaps | medium | patch | Verified: `_has_forbidden_key_name` misses `private_key`/`client_key`/`private-key`/`rotatedKey`; PEM scan skips `input`, `executedArgv`, `readback`, and `diagnostic`. |
| BH10: `qualify-dapr-brokers.py:1015-1017,1112-1122` producer cleanup & unguarded wait | medium | patch | Verified: `--describe --all` runs outside `try...finally` leaving `min.insync.replicas=2` set on error; `self.wait(count(event_id)==1)` is unguarded when `new_status != 204`. |
| BH11: `dapr_broker_qualification.py:1038-1049` Kafka-only RabbitMQ check misses `inputs/` | medium | patch | Verified: extra `inputs/*rabbitmq*` files in a resealed Kafka-only packet bypass the `rabbitmq/` prefix check. |
| BH12: `dapr_broker_qualification.py:648-658` revocation topic & duplicate receipts | medium | patch | Verified: `revocations` neither requires `qualification.events` nor rejects duplicate receipt indices. |
| BH13: `deploy/dapr/qualification/README.md:134` config schema version | low | patch | Verified: line 134 calls `--platform-config` JSON "schema 3" instead of schema 1 (which produces a schema-3 packet); trivial 1-line correction. |
| BH14: `tools/tests/test_dapr_kafka_only_qualification.py` missing negative tests | medium | patch | Verified: missing resealed mutation tests for `container-stdout`, mismatched audit sources, non-monotonic log, `truncated: true`, `wireCloudEventCorrelationClaimed: true`, B1-lean reordering, `boundedSeconds > 10`, omitted `diagnosticVersion`, and `execution-tools/` tampering. |
| BH15: `spec-2-18-...md` in diff | false | reject | Refuted: pre-existing uncommitted Story 2.18 edit from outside this build that our frozen constraints explicitly require preserving untouched; never modified by this workflow. |
| VG1: `qualify-dapr-brokers.py:971` `missing-bindings` v2 untested | medium | patch | Pre-verified: reverting L971 to `diagnosticVersion=1` leaves all tests passing. |
| VG2: `qualify-dapr-brokers.py:103-104,361,1355-1373` capture lifecycle broker scoping untested | medium | patch | Pre-verified: reverting provenance/prepare/main broker scoping leaves all tests passing. |
| VG3: `qualify-dapr-brokers.py:461-462` `start_broker` OpenBao KV v2 version capture untested | medium | patch | Pre-verified: breaking `broker_secret_version` leaves all tests passing. |
| VG4: `dapr_broker_qualification.py:622-636,654-658,687-688,700-702` B1-lean verifier predicates untested | medium | patch | Pre-verified: weakening port/sidecar binding, ACL allow check, monotonic append, or B1-lean ordering leaves all tests passing. |
| VG5: `DurableBrokerQualificationTests.cs:26-28` hardcoded brokers | high | patch | Verified: same root cause as BH1. |
| EH1: `qualify-dapr-brokers.py:649-663` audit source fallback | high | patch | Verified: same root cause as BH4. |
| EH2: `qualify-dapr-brokers.py:1029` silent empty delta on non-monotonic log | medium | patch | Verified: same root cause as BH4. |
| EH3: `qualify-dapr-brokers.py:1112-1122` `--describe` outside `try...finally` | medium | patch | Verified: same root cause as BH10. |
| EH4: `qualify-dapr-brokers.py:653-655` `sh -ec` failure on non-regular/missing file | medium | patch | Verified: same root cause as BH4. |
| EH5: `dapr_broker_qualification.py:33-42` `kafka_min_isr_restored` synonym false match | medium | patch | Verified: same root cause as BH6. |
| EH6: `dapr_broker_qualification.py:673-682` permissive `authorizer-log-file` argv | medium | patch | Verified: same root cause as BH5. |
| EH7: `dapr_broker_qualification.py:681` uncaught `IndexError` on 2-elem `target` | low | patch | Verified: `target[2]` lacks `len(target) >= 3 and target[:2] == ["docker", "exec"]` check; trivial 1-line guard. |
| EH8: `dapr_broker_qualification.py:614-683` uncaught `AttributeError` on malformed observation/output | low | patch | Verified: `denialObservation` non-dict and audit `output` non-string raise `AttributeError` instead of `ValueError`; trivial `isinstance` guards. |
| EH9: `dapr_broker_qualification.py:500-510` private-key leak gaps | medium | patch | Verified: same root cause as BH9. |
| EH10: `dapr_broker_qualification.py:356-475` boolean-as-int coercion | medium | patch | Verified: same root cause as BH8. |
| EH11: `dapr_broker_qualification.py:322` `preRotationReceiptCount == 1` | false | reject | Refuted: owner-approved `2026-12-01` Sprint Change Proposal (lines 112 & 121) explicitly requires `receiptCount == 1` for the `< 2.5s` pre-rotation control; relaxing to `>= 1` weakens the approved predicate. |
| EH12: `dapr_broker_qualification.py:615-625` off-topic pre/new publish | medium | patch | Verified: same root cause as BH3. |
| EH13: `DurableBrokerQualificationTests.cs:26-28` hardcoded brokers (claim check) | high | patch | Verified: same root cause as BH1/VG5. |

## Verification

**Commands (final post-review-patch verification):**
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` -- PASS (174 tests, 0 failures/errors/skips, including 15/15 in `test_dapr_kafka_only_qualification.py`).
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p test_dapr_broker_execution_profile.py` (6/6 PASS) and `test_dapr_platform_broker_configuration.py` (32/32 PASS), plus `test_qualify_internal_actor_admission.py` (11/11 PASS) and `test_route_catalog_ci_tools.py` (7/7 PASS).
- Installer and producer `--validate-only` on `runtime-lock-1.19.2-kafka-only-v1.json` -- exit `0` (`profileSha256: b7d623c28462732159b685663f61c5a815858a41ad0f0201c17be34f15fa7ab0`, `vectors: 12`, `brokers: ["kafka"]`, `diagnosticVersion: 2`, `lockedInputs: 61`).
- `dotnet build tests/Hexalith.EventStore.IntegrationTests/Hexalith.EventStore.IntegrationTests.csproj --configuration Debug --no-restore -m:1` (0 warnings, 0 errors) and `dotnet tests/Hexalith.EventStore.IntegrationTests/bin/Debug/net11.0/Hexalith.EventStore.IntegrationTests.dll -class "*DurableBrokerConfigurationInputTests"` -- PASS (17/17).
- `git diff --check` plus byte-equality check on the five historical locks, `platform-candidate-02.json`, and all 11 archived `1.19.2-platform-config-v1` inputs -- zero drift; `.config/dotnet-tools.json`, `references/Hexalith.Builds`, sealed workflows, and Story 3.21 `in-progress` status untouched.
