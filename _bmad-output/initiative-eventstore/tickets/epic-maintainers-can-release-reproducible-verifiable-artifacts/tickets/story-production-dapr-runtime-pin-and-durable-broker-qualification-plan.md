---
title: Story 3.21 Production Dapr Runtime and Durable Broker Qualification
type: chore
created: '2026-10-20'
status: in-progress
baseline_commit: f6b545cd02632f662136d0b4b8e6952baa7afec3
route: dispatch
story_key: 3-21-production-dapr-runtime-pin-and-durable-broker-qualification
review_loop_iteration: 0
context:
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/epic-3-context.md'
ticket: 21
v6_key: 3-21-production-dapr-runtime-pin-and-durable-broker-qualification
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Kubernetes at `192.168.1.30` runs Dapr `1.18.1`, below AD-26's floor. Existing Redis evidence and broker templates do not establish a durable production profile.

**Approach:** Inventory the target read-only and retain immutable two-broker comparison evidence. Qualify an exact supported Kafka-only successor. EventStore owns backend-neutral Dapr requirements, reusable contract tests, application assertions and evaluation of Platform qualification results for the guarantee/failure handoff. Hexalith.Platform owns concrete infrastructure composition and lifecycle, provider/component configuration and execution of local/CI and disposable self-hosted Kubernetes qualification, including the later exact deployment/restore bundle; Hexalith.Builds owns catalog, CLI and runner pins. EventStore's own AppHost and broker fixture serve repository tests only. Only authenticated owner AD-26 ratification selects a runtime and broker; technical observations, Platform startup and passing capture tests convey no deployment authority.

## Boundaries & Constraints

**Always:** Target self-hosted Kubernetes. Preserve existing workspace changes and unrelated workloads. Use Dapr for application infrastructure access; credentials resolve through `secretKeyRef` and AD-24 OpenBao, with verified TLS and default-deny grants. Bind runtime, CLI, embedded components, placement, scheduler, broker, loaded component/subscription bytes, sources and binaries. Reject production runtime versions below `1.18.3` and mutable image references. Keep candidate results distinct from owner ratification and production-path proof. Runtime minor changes require broker requalification and Story 4.16 append/conflict-protection re-proof. Preserve the historical 24-vector comparison and its pass conditions. Require all 12 existing Kafka vectors and pass conditions for the Kafka-only successor. RabbitMQ requires separate qualification. Record packet integrity, observed scenario outcomes, candidate qualification, Platform composition/rehearsal and production authority as distinct results. Use an exclusively allocated local Docker daemon for new captures; every pre-existing unrelated container identity/specification remains in the preservation denominator. Platform composition tests consume its runner-owned descriptor and never start an EventStore-owned shared host. All cross-repository evidence binds exact revisions, tool/catalog and artifact identities, loaded configuration and accepted owner handoffs.

**Never:** Modify production cluster resources without separate explicit approval of an exact change bundle. Read production Secrets, enroll credentials, reuse isolated workloads as production, migrate state/consumers, or select the broker automatically. Azure/AWS are outside MVP. Do not change sealed `ci.yml`/`integration.yml`, shared Builds pins, Story 2.13 packets, or existing authority bytes. Do not claim Story 2.13 notification distribution, NFR5, G-APPEND, restore posture or production readiness from broker tests. No Git mutation or dependency refresh. Do not overwrite failed or historical packets, exclude disappearing containers from preservation, treat cancellation or timeout as proof of no effect, convert a rejected guarantee into PASS, or derive broker choice from pass counts. Do not fork Platform composition, edit Builds defaults from EventStore, or substitute the development runtime/catalog for the qualification lock. Preserve Story 2.13, sealed workflows and existing authority records.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Identity | Below-floor runtime, mutable image, wrong loaded component | Qualification guard FAIL | Identify exact field |
| Delivery | Subscriber crashes after receipt, before acknowledgement | Same CloudEvent ID redelivers; persisted end-state reconciles | No success from publish alone |
| Poison | Retry exhausts; quarantine unavailable | No source acknowledgement without durable capture | FAIL on loss or unknown capture |
| Isolation | Forbidden app/topic, absent secret or invalid TLS | Denied beside an allowed control | No direct-provider fallback |
| Authority | Missing AD-26 or publication record | Production eligibility FAIL | Retain technical results separately |

</frozen-after-approval>

## Approved Kafka-only successor — 2026-11-26

The owner approved qualifying Kafka alone and deferring RabbitMQ until separately
qualified. This decision supersedes the earlier two-broker requirement for the
next candidate. Candidate-02 remains technical FAIL at 20/24 across both brokers.
Its five historical guarantees remain open, selection is null and production
eligibility is FAIL.

Bind an explicit new Kafka-only profile to exact supported Kafka pressure and
rotation evidence inputs. All 12 Kafka vectors are required with the existing
predicates. The producer and independent verifier must refuse missing Kafka
vectors and additional brokers for that profile. Preserve the existing comparison
locks, producer/verifier behavior on historical inputs and sealed packets. The
prepared Dapr 1.19.2 comparison profile still refuses capture. The current Kafka
pressure fault cannot produce the required Produce error 89. Rotation still
requires completion of earlier work on the same live old publisher or an accepted
per-request discriminator and the authenticated principal and effective deny ACL
join. Exact profile admission, Platform's separate hosted-attempt approval,
staging/recovery proof and the qualification and approval gates under adopted AD-26 remain required.
[Broker evidence contract](../../../../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md)

## Approved Kafka-only Phase A Admission Decisions — 2026-12-01

Owner `"apply recommended"` approved [sprint-change-proposal-2026-12-01-story-3-21-kafka-phase-a-admission.md](../../../sprint-change-proposal-2026-12-01-story-3-21-kafka-phase-a-admission.md) (**`A1 + B1-lean + C1 (v6.12.2)`**) to resolve the three Phase A Kafka-only admission blockers without modifying historical `diagnosticVersion: 1` locks, sealed packets, Candidate-02 (`20/24` technical FAIL), RabbitMQ DW-28 deferral, hosted-execution gates, production gates, AD-26 promotion, Story 4.16 Path C1 proof, or Story 8.11 G5:

- **Pressure (`A1`, `diagnosticVersion: 2` Kafka-only profile only):** Replace the unreachable stock Kafka `4.3.1` error-89 byte-rate quota fault with dynamic topic `min.insync.replicas=2` on `qualification.backpressure` (`acks=-1` / `WaitForAll`, `replication.factor=1`). Require command-bound `kafka-configs.sh` apply, `--describe` effective, remove, and `--describe` restored receipts; Dapr `google.rpc.ErrorInfo` (`domain="dapr.io"`, `reason="DAPR_PUBSUB_PUBLISH_MESSAGE"`, `metadata.topic="qualification.backpressure"`, exact error `"kafka server: Messages are rejected since there are fewer in-sync replicas than required"`); non-vacuous `acknowledgedLoss == 0` across 2 pre-fault baseline + 2 post-fault recovery controls (`HTTP 204`) alongside 3 fault-window publishes (`0` persisted effects for rejected IDs); and the unchanged separate paused-broker `599` cancellation bound (`<= 10s`).
- **Rotation (`B1-lean`, `diagnosticVersion: 2` Kafka-only profile only):** Stop the prior-scenario publisher before `secret-rotation` and launch a dedicated live old-generation `daprd` publisher (`old_publisher`, gen-1 `User:CN=client`, public cert SHA-256 `F_old`, OpenBao KV v2 `version_old`). Require a pre-rotation positive control (`HTTP 204`, `elapsedSeconds < 2.5s` strictly below Dapr's `3s` outbound timeout so timeout-detached retries never fire, `preRotationEffects == 1`); rotate to gen-2 (`User:CN=rotated`, `F_new != F_old`, `version_new > version_old`, `new_publisher.pid != old_publisher.pid`, `newGenerationEffects == 1`); install/list `User:CN=client DENY` ACLs; verify `old_publisher.poll() is None` before and after the stale publish; require attributable Dapr `400–598` `ErrorInfo` (`"kafka server: The client is not authorized to access this topic"`), `0` stale receipts/effects over the `3s` window, and a stock broker `StandardAuthorizerData` `INFO` `DENY` audit match (`Principal = User:CN=client is Denied Operation = Write ... Topic:LITERAL:qualification.events ... Produce`) from the complete retained broker log (never `--tail 150`). Historical `2026-11-09` failure causality remains `unadjudicable on retained historical evidence`; cold-generation cert/PKI revocation is deferred to Phase B staging/Kubernetes rehearsal.
- **Builds pin alignment (`C1`):** Align EventStore, Platform, and `Hexalith.CiCd` on single tagged `Hexalith.Builds` **`v6.12.2`** (`9ebef3185051adc0dc0c0393e9c33998f048d712`, byte-identical tree to EventStore's current `6d560cb3` gitlink and Dapr `1.19.2`/`1.19.1`/`1.19.1` catalog), retain its authenticated `hexalith-package-publication.v1.json` (`d007b6dd…`, run `46589344222`, artifact `15459042264`) durably offline, and verify `Hexalith.Builds.Module.Cli` `6.12.2` (`archiveSha256` `2e02e6b4…`, `Tooling.dll` `4416c061…`, embedded catalog, and 6/6 `Dapr.*` `1.19.1` SDK hashes) before authoring `deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json`.

## AD-26 Adoption and Production Qualification — 2026-11-29

EventStore AD-26 is `[ADOPTED]` and establishes Kafka as the MVP durable broker
target. The required promotion evidence includes independently verified passes
for all 12 Kafka vectors, exact Dapr `1.19.2` runtime parity, Story 4.16
append/conflict-protection capability proof and Platform Story 4.17 staging and
Kubernetes rehearsal. The qualification CI results and the exact selected inputs
must be bound in a GitHub PR with explicit maintainer approval and merge, with
independent peer review once two or more human maintainers exist. This process
supersedes the earlier per-role AD-26 record requirements.

Historical runtime locks and their verifier remain bound to their original bytes.
Reconcile the broker verifier's non-authorizing refusal wording and matching test
when authoring the new versioned Kafka-only execution profile lock.

## Approved Story 4.16 Capability Handoff

Owner “approve and accept” (2026-11-01) accepts the [atomic conflict-protection scope](../../../sprint-change-proposal-2026-11-01-story-4-16-atomic-conflicting-writes.md). Define the module's required Dapr semantics and reusable test vectors, then evaluate Platform-supplied qualification of an exact supported SDK/runtime/component capable of mandatory actor revision comparison, create-once event identity and whole-batch rollback, with no same-identity raw/TTL/delete bypass and preserved authorized erasure. Platform owns concrete environment and provider/fault execution; EventStore owns the logical Dapr application assertions and rejection of an incapable profile. Include the accepted existing lifecycle-capability transport/HMAC-verifier custody extension in the exact capability/trust handoff; it is not already implemented. The inspected lock supplies no demonstrated mandatory primitive, and broker checks do not qualify it. Keep that gap unresolved until observed proof exists; a private runtime build or provider exception needs a separate decision. 4.16 retains the commit contract, actor integration and reused prevention tests. No candidate pin, frozen broker denominator, lifecycle status or production authority changes in this planning application.

## Code Map

- `../../tools/qualify-dapr-brokers.py`, `dapr_broker_probe.py`, and `dapr_qualification_tcp_proxy.py`: owned disposable hosts, Dapr-backed application effects, crash diagnostics and stable TLS transport across Docker Desktop restarts.
- `../../tools/dapr_broker_qualification.py` and `validate-dapr-broker-qualification.py`: retained-byte, loaded-identity, command/state cross-checks and non-authority guards.
- `../../deploy/dapr/qualification/`: immutable candidate lock, scoped components, exact subscription catalog and reproduction guide.
- `evidence/story-3-21/qualification-2026-10-20/` below this spec's directory: retained inspection, immutable candidate identities and rollout plan; not executed broker proof.
- `tests/Hexalith.EventStore.IntegrationTests/Fixtures/SignalRDaprDistribution{Fixture,Node}.cs`: existing two-host patterns are Redis-specific and hardcode local runtime/control-plane endpoints; preserve their behavior and add a separate qualification fixture.
- `deploy/dapr/pubsub-{kafka,rabbitmq}.yaml`: non-authorizing templates with unsuitable environment interpolation; author separate candidate files.
- `architecture.md` AD-5/8/24/26/31/34/36 and Story 3.21 in `planning-artifacts/epics.md`: controlling gates. Stories 3.17/3.19/5.7 own inventory/profile/component handoffs.

## Tasks & Acceptance

**Execution:**

**2026-10-23 evidence policy:** do not write under `evidence/`; record commands, pass/fail counts, commit SHA and CI run link in this story (architecture AD-12).

- [x] `tools/qualify-dapr-brokers.py` — orchestrate only owned disposable infrastructure, capture exact inputs/commands/times/exit codes and cleanup; reject production contexts/endpoints and missing requested scenarios.
- [x] `deploy/dapr/qualification/{runtime-lock.json,rabbitmq.yaml,kafka.yaml,subscriptions.yaml}` — bind retained immutable candidates, OpenBao references, explicit scopes, verified TLS, durable queues/topics and pre-enrolled exact topic catalogs. These are candidate inputs, never `production-profile.yaml`.
- [x] `tests/Hexalith.EventStore.IntegrationTests/Fixtures/DurableBrokerQualificationFixture.cs` and `ContractTests/DurableBrokerQualificationTests.cs` — exercise each candidate through real Dapr hosts: crash/redelivery, broker restart, durable quarantine and failed diversion, retention/expiry, stable IDs, scopes, TLS/secrets/rotation, cancellation/backpressure and missing bindings. Require persisted application readback and broker diagnostics as separate evidence.
- [x] `tools/validate-dapr-broker-qualification.py` and `tools/tests/test_dapr_broker_qualification.py` — validate identities, retained hashes, complete scenario outcomes and non-authority; mutation-prove below-floor/mutable pins, missing/false evidence and missing owner binding.
- [x] `.github/workflows/dapr-broker-qualification.yml` — add an independent, manually invoked non-promoting qualification lane, with immutable tool/image inputs and retained sanitized receipts.
- [ ] `deploy/dapr/qualification/` and owning producer/verifier — Retain the existing packets and profiles. After the Kafka pressure and rotation inputs are established, bind a versioned Kafka-only execution profile and verify that it enforces exactly the 12 Kafka vectors. Close the capture/preservation task only when the independent verifier accepts the complete executed capture and unrelated-resource preservation. Retain every rejected guarantee. Deliver proposed Story 3.17 rows, Story 5.9 drift and content-bound inputs to Platform's existing hosted qualification work. Platform owns the later exact production deployment/restore bundle. Accept Platform rehearsal receipts into Story 3.21 only when they bind the same qualified immutable runtime/component/broker inputs and the actual composed workload identity. After passing qualification CI and explicit maintainer PR approval and merge bind the exact candidate under adopted AD-26, retain accepted selected-component and runtime/profile-input handoff receipts for Stories 5.7/3.19.

**Acceptance Criteria:**

- Given the Kafka-only successor, when the isolated lane completes, then all 12 Kafka vectors have observed bounded results. Technical qualification requires all 12 to be independently verified PASS.
- Given a retained packet, when independently verified, then source/component/binary/OCI identities and scenario evidence reproduce without touching production or changing sealed workflows.
- Given read-only inspection and a proposed rollout, when compared with retained baselines, then unrelated workspace bytes and workload specifications remain unchanged; production changes still require exact-bundle approval.
- Given missing AD-26 adoption, passing qualification CI or explicit maintainer PR approval, when eligibility is checked, then it reports truthful FAIL and withholds qualified-input handoff, promotion and story completion.

- A complete, integrity-valid failed experiment may complete the separate ES-DIAG diagnostic slice. It never marks candidate qualification or Story 3.21 done. Missing observations, preservation failure or contradictory receipts fail even that capture milestone. Kafka pressure and rotation must meet their existing closure controls before Kafka qualifies. RabbitMQ pressure, rotation and missing bindings retain their original failures and separate qualification requirements.
- Platform's rehearsal binds server/node versions, chart/rendered manifests, admission and sidecar injection, mTLS/trust domains, DNS, native TLS, OpenBao generations and grants, topic catalog, durable storage restart, scheduler/placement and isolated restore. Applicable Dapr delivery/security/fault vectors run against the actual shared host with target deviations retained; local SQLite readback is not PostgreSQL actor proof.
- Story 3.21 stays in progress until adopted AD-26, qualified inputs with passing CI and explicit maintainer PR approval and merge, and accepted 5.7/3.19 input bindings are all verified. It does not wait for Story 3.19 to issue the downstream records that depend on it. Story 3.19 issuance and production execution remain separately blocked.

## Implementation Notes

The local Docker stage is implemented; it does not establish self-hosted Kubernetes or production-path proof. The C# entry point requires an independently verified, observed result for every vector. A rejected guarantee remains FAIL even if the evidence-capture test passes. Readiness failures and unrelated-container drift fail the full lane.

Twenty-five verifier tests pass. They include contradictory Dapr state readback, wrong loaded components/source identities, false security outcomes, rejected remote Docker endpoints with no cleanup mutation, and escaping input paths rejected before copying. Debug package-mode integration build passes with zero warnings/errors. The source-mode CS1704 blocker is retained separately without changing dependency pins.

Actual broker failures and preservation blockers are retained rather than repaired by changing the pinned runtime or weakening gates. Production selection, Kubernetes rehearsal, protected prior-release inputs, restore/envelope proof, PR and CI approval evidence and the exact production bundle remain outstanding. Story status stays `in-progress`.

EventStore's `.config/dotnet-tools.json` and `references/Hexalith.Builds` gitlink
are aligned on Builds `v6.12.2`. The [Kafka Phase A handoff](#kafka-phase-a-handoff-to-platform-417--2026-12-01)
records the current profile and outstanding hosted inputs. The dated toolchain
verification sections retain the earlier `6.8.5` restore and SDK hash results.

## Spec Change Log

- 2026-12-01: Added unlocked stdlib-only Phase B staging/Kubernetes rehearsal receipt verifier (`tools/dapr_phase_b_rehearsal.py`, `tools/validate-dapr-phase-b-rehearsal.py`, schema `hexalith.eventstore.dapr-phase-b-rehearsal-receipt.v1`, zero runtime dependency on `references/`) and CI-enrolled mutation tests (`tools/tests/test_dapr_phase_b_rehearsal.py` in `scripts/ci-product-checks.py`), refreshed post-Attempt-2 handoff docs (`deploy/dapr/qualification/README.md`, `docs/implementation/story-3-21-broker-remediation-evidence-contract.md`, `docs/implementation/story-3-21-kafka-bounded-investigation.md`) and Story 3.17/5.7/5.9/3.19 handoffs below, and marked the superseded Nov 26 sub-spec `spec-3-21-dapr-1-19-2-execution-profile.md` `superseded`. All 7 `runtime-lock*.json` files, `platform-candidate-02.json`, `public-identities/*`, all 61 `v2`-locked files, `tools/publication_authority.py`, `<frozen-after-approval>`, and Story 3.21 `in-progress` status remain unchanged.

- 2026-12-01: Reconciled Platform Hosted Attempt 2 ([Run 46700491285](https://github.com/Hexalith/Hexalith.Platform/actions/runs/46700491285), tag `qualification/kafka-phase-a/attempt-2-f61055a6` at Platform `f61055a6`, EventStore `d118c1f86b53b1bc723fcecb7107335b993f5951`, `runtime-lock-1.19.2-kafka-only-v2.json` SHA-256 `36c4c5b1…`, artifact `15515797311` ZIP SHA-256 `a493bb4c…`): **12/12 Kafka vectors independently verified PASS** (`failedScenarios: []`), integrity/technical/cleanup PASS, authority expected rejection (`0/0/1`), and byte-identical local replay from isolated `git archive`. Phase A technical gate satisfied; Story 3.21 remains `in-progress` pending Platform Phase B staging/Kubernetes rehearsal, adopted AD-26 PR/CI/maintainer merge, Story 4.16 Path C1 proof, Story 7.22 restore posture, and Story 5.7/3.19 handoffs.

- 2026-12-01: Reconciled Platform Hosted Attempt 1 ([Run 46678385439](https://github.com/Hexalith/Hexalith.Platform/actions/runs/46678385439), Platform `4ae73c1e`, EventStore `d8f53d92d`, `runtime-lock-1.19.2-kafka-only-v1.json` `b7d623c2…`): integrity/cleanup/authority `0/1/1`, technical **FAIL (10/12 PASS, 2/12 FAIL: `kafka/secret-rotation`, `kafka/cancellation-backpressure`)**. Applied owner-approved **Option A** in versioned successor `deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json` (`profileId: "kafka-only-1.19.2-v2"`, `diagnosticVersion: 3`, SHA-256 `36c4c5b157e7931cba494ad2bf9b36b4b5a2ef2210d495aa58c1a435959c4265`): upgraded Phase A Kafka fixture to a 2-broker KRaft disposable Docker cluster on an owned network (`broker-1` `broker,controller`, `broker-2` `broker`, `--replica-assignment 1:2` on `qualification.backpressure`) with follower stop/ISR shrink (`2 -> 1`) + `min.insync.replicas=2` to reach genuine stock Kafka `4.3.1` `NOT_ENOUGH_REPLICAS` (bypassing Kafka `4.3.1` `Partition.effectiveMinIsr` clamping on `RF=1`), and fixed `diagnosticVersion: 3` `StandardAuthorizerData` audit matching to exact `operation = WRITE` while keeping `v1` (`b7d623c2…`) and all historical locks byte-identical with displaced `v1` inputs archived under `public-identities/1.19.2-kafka-only-v1-inputs/`. Preserves `<frozen-after-approval>`, `## Tasks & Acceptance`, `status: in-progress`, Candidate-02 (`20/24` FAIL), RabbitMQ DW-28 deferral, and all hosted/production/AD-26/4.16/G5 gates.

- 2026-12-01: Owner approved [sprint-change-proposal-2026-12-01-story-3-21-kafka-phase-a-admission.md](../../../sprint-change-proposal-2026-12-01-story-3-21-kafka-phase-a-admission.md) (`A1 + B1-lean + C1 (v6.12.2)`) for the forthcoming versioned Phase A Kafka-only 12-vector profile (`diagnosticVersion: 2`): `min.insync.replicas=2` (`NOT_ENOUGH_REPLICAS`) pressure rejection with non-vacuous zero acknowledged loss and bounded cancellation/recovery; dedicated live `old_publisher` rotation with pre-rotation `< 2.5s` control, `poll()/pid`/cert/KV separation, attributable Dapr `400–598` denial, stock broker `StandardAuthorizerData` `INFO` `DENY` audit, zero stale effects, and Phase B cold-cert deferral; and single tagged `Hexalith.Builds` `v6.12.2` (`9ebef318`) alignment with durable offline `hexalith-package-publication.v1.json` retention. Preserves `<frozen-after-approval>`, `## Tasks & Acceptance`, all historical locks/packets, Candidate-02 (`20/24` FAIL), RabbitMQ DW-28 deferral, `in-progress` status, and all hosted/production/AD-26/4.16/G5 gates.

- 2026-11-12: Evaluated Platform's retained candidate-01 hosted attempt and exact source/input bindings. The attempt ended before job allocation, with 0/24 observed vectors and no packet, verifier, cleanup or artifact-delivery proof. Recorded proposed inventory/documentation handoffs and current locked-input drift without refreshing profiles or advancing the open parent task. The completed input-enabling slice is no longer the next build target.

- 2026-11-11: Implemented the bounded Platform input seam through a separate explicit profile and schema-3 packet, with the same independently supplied JSON required for verification. Both prior locks, all 24 vectors and all five rejected guarantees remain. Platform's dated dispositions reject the historical reauthentication/alternate-exchange suggestions: RabbitMQ pressure needs a released runtime with the upstream confirm fix, and missing binding separately needs mandatory/return handling. No infrastructure, CI, broker selection or parent completion is claimed.

- 2026-11-11: The owner selected “approve and stop” for the [Platform configuration input slice](../../../archive-v6/implementation/spec-3-21-platform-broker-configuration-input.md). Its status is now `ready-for-dev`; implementation has not started. Parent status and qualification results remain unchanged.

- 2026-11-11: The owner answered “yes” to reopening deferred broker remediation under Platform's ownership. Prepared the [Platform configuration input slice](../../../archive-v6/implementation/spec-3-21-platform-broker-configuration-input.md) as a draft addressing Platform's documented harness-input blocker. This authorizes reopening/planning, not approval of the new spec or live execution. Closed refresh results, frozen parent intent and parent lifecycle remain unchanged.

- 2026-11-09: Checked the DurableBrokerQualificationFixture/Tests task against hosted run [42532776864](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/42532776864) on `0a6725d51`: C# capture PASS (1/1), all 24 vectors observed and preservation PASS. Separate guarantee results remain RabbitMQ rotation FAIL, pressure FAIL and missing binding FAIL; Kafka rotation FAIL and pressure FAIL. Parent status remains `in-progress`.

- 2026-11-09: Marked ES-DIAG superseded by the closed 1.19.1 refresh slice. Pointed the follow-up and verification sections at the hosted 1.19.1 results and the deferred broker remediation. Frozen intent, tasks, acceptance criteria and `in-progress` status are unchanged.

- 2026-11-01: Applied the owner-approved Story 4.16 capability dependency and append/conflict-protection re-proof handoff; candidate pins, full broker matrix, historical observations and in-progress lifecycle remain unchanged.

- 2026-10-20: implemented the disposable local stage and tightened evidence checks against native receipts. Clarified that the C# capture test accepts observed rejected guarantees while the qualification validator and non-promoting workflow still fail them. Frozen intent and acceptance expectations are unchanged.
- 2026-10-20: user explicitly approved the [shared-host course correction](../../../sprint-change-proposal-2026-10-20.md); frozen intent and staged acceptance were renegotiated under [the exact-subject planning receipt](evidence/story-3-21-platform-host-reconciliation-2026-10-20/approval/approval.json). ES-DIAG intent is approved; its Story 9.1 implementation preflight remains required. No AD-26 ratification, broker selection or production authority is inferred.

- 2026-11-13: Reconciled Platform candidate-02's retained, independently verified 20/24 result and subsequent remediation intake. The November 12 pre-allocation failure and source-drift observations below are historical. Recorded the current four failed vectors, all five open historical guarantees and missing engineering/owner inputs without changing frozen intent, task completion, predicates, locks or either parent status.

- 2026-11-13: Continued offline assessment from published Platform `44756d1db8a38ac305cbb5247ae9cd52985b1d76` and EventStore `5f4db84502c7c54b316dd9429dccd12ae881e759`. Prepared the proposed remediation evidence contract: pressure-fault feasibility plus producer/verifier admission dependency, minimum principal/applied-ACL/publisher/readback join, supported RabbitMQ delivery and packet-custody decision. This accepts no implementation, execution, pins or guarantee closure. The reproducible audit now compares immutable evidence links with the published Git baseline, allowing the current intake to evolve without rewriting the published subject.

## Review Triage Log

- 2026-12-01 (blind-hunter #1), high, patch: `validate_configuration_packet` (`tools/dapr_platform_broker_configuration.py:512-514`) dropped `part == image` in `two_broker_kafka` mode, letting a rogue Kafka container with a different name/properties file bypass `kafka_launch_v3`.
- 2026-12-01 (blind-hunter #2), high, patch: `validate_configuration_packet` (`tools/dapr_platform_broker_configuration.py:489-497,537-540,564-565`) fails to bind `kafka/image-identity.json` `network.id` to the `docker network create` receipt, crashes with `TypeError` on null `network.id`, does not check flags on `network create`, and skips network ordering on blocked runs when `net_creates` is empty.
- 2026-12-01 (blind-hunter #3), high, patch: `start_broker`/`finish()` (`tools/qualify-dapr-brokers.py:484-486,1421-1457`) appends network after create without validating 64-hex ID, checks fallback network name against ID-only `network ls -q --no-trunc`, crashes on `Labels: null`, and omits a label-filtered network sweep before `inventory()`.
- 2026-12-01 (blind-hunter #4), medium, patch: `kafka_pressure_v2()` (`tools/qualify-dapr-brokers.py:1240-1273`) sets `follower_stopped = True` only after `docker stop` returns and runs `wait(isr_restored)` unconditionally in `finally`, risking skipped restart or masking an earlier exception.
- 2026-12-01 (blind-hunter #5), high, patch: `kafka_pressure_v2()` (`tools/qualify-dapr-brokers.py:331-336,1224-1252`) does not ensure `qualification.backpressure` has `Leader: 1` and full `Isr: 1,2` (via preferred-leader election if needed) after earlier `restart_broker()` scenarios before starting the fault window.
- 2026-12-01 (blind-hunter #6), medium, patch: `recover()` (`tools/qualify-dapr-brokers.py:341-345`) calls `refresh_forwarder("kafka-2", ...)` even when `docker start` on the follower returns non-zero.
- 2026-12-01 (blind-hunter #7), high, patch: `validate_scenario_diagnostics` and `_kafka_backpressure_partition_state` (`tools/dapr_broker_qualification.py:71-98,902-930,969-978`) skip follower binding if `kafka/image-identity.json` is absent, do not reject intervening `docker start <follower_cid>` during the fault window, and do not reject duplicate replica/ISR IDs or multiple partition lines.
- 2026-12-01 (blind-hunter #8), low, patch: `kafka_administration()` (`tools/dapr_platform_broker_configuration.py:320`) uses `len(argv) > 8` instead of `len(argv) >= 8`, rejecting zero-extra-arg `kafka-broker-api-versions.sh` receipts.
- 2026-12-01 (blind-hunter #9), medium, patch: `.github/workflows/dapr-broker-qualification.yml:14` still pins `runtime-lock-1.19.2-kafka-only-v1.json` instead of `runtime-lock-1.19.2-kafka-only-v2.json`.
- 2026-12-01 (blind-hunter #10), medium, patch: `tools/tests/test_dapr_kafka_only_qualification.py` lacks tests for `broker_ready()`, `certificates()`, `recover()`, `kafka_launch_v3()`, `kafka_cluster_settings()`, pre-stop `--describe` failure cleanup, `docker start` failure in `finally`, unowned network cleanup, and `v1` cross-version guards.
- 2026-12-01 (blind-hunter #11), low, patch: unused `KAFKA_B1_DENY_AUDIT_PATTERN` import in `tools/qualify-dapr-brokers.py:30` and stale `"v2"` wording in `diagnosticVersion: 3` errors in `tools/dapr_broker_qualification.py`; `tools/validate-dapr-broker-qualification.py:12` help text left untouched to avoid needlessly displacing an unmodified locked file.
- 2026-12-01 (blind-hunter #12), low, patch: `deploy/dapr/qualification/README.md:368-371` still marks the `v1` image check as pending hosted dispatch; spec-edit portion rejected per Step 4 review rules.
- 2026-12-01 (edge-case-hunter #1), high, patch: verified same root cause as blind-hunter #1 (`part == image` skipped under `two_broker_kafka` in `tools/dapr_platform_broker_configuration.py:512-514`).
- 2026-12-01 (edge-case-hunter #2), high, patch: verified same root cause as blind-hunter #2 (`network.id` unbound to `docker network create` output in `tools/dapr_platform_broker_configuration.py:537-540`).
- 2026-12-01 (edge-case-hunter #3), high, patch: verified same root cause as blind-hunter #3 (fallback network name checked against ID-only `network ls -q --no-trunc` in `tools/qualify-dapr-brokers.py:1436-1440`).
- 2026-12-01 (edge-case-hunter #4), medium, patch: verified same root cause as blind-hunter #3 (`Labels: null` raises `AttributeError` in `tools/qualify-dapr-brokers.py:1431`).
- 2026-12-01 (edge-case-hunter #5), high, patch: verified same root cause as blind-hunter #3 (`self.networks.append` after `docker network create` in `tools/qualify-dapr-brokers.py:483-486`).
- 2026-12-01 (edge-case-hunter #6), medium, patch: verified same root cause as blind-hunter #4 (`follower_stopped = True` after `docker stop` in `tools/qualify-dapr-brokers.py:1241-1243`).
- 2026-12-01 (edge-case-hunter #7), medium, patch: verified same root cause as blind-hunter #4 (`wait(isr_restored)` in `finally` masks `try` exception in `tools/qualify-dapr-brokers.py:1265-1272`).
- 2026-12-01 (edge-case-hunter #8), medium, patch: verified same root cause as blind-hunter #6 (`recover()` calls `refresh_forwarder` when `docker start` returns non-zero in `tools/qualify-dapr-brokers.py:341-344`).
- 2026-12-01 (edge-case-hunter #9), medium, patch: `_kafka_backpressure_partition_state` (`tools/dapr_broker_qualification.py:75-80`) uses `\b` after `qualification.backpressure` and `Replicas`, matching prefixed topic names (`qualification.backpressure.x`) or trailing non-digit tokens.
- 2026-12-01 (edge-case-hunter #10), medium, patch: `kafka_b1_deny_audit_pattern` (`tools/dapr_broker_qualification.py:34-36`) silently falls back to `v2` Title-Case regex on unknown `diagnosticVersion` instead of raising `ValueError`.
- 2026-12-01 (edge-case-hunter #11), medium, patch: `validate_scenario_diagnostics` (`tools/dapr_broker_qualification.py:912-921`) raises uncaught `AttributeError` on non-dict truthy `follower` in `kafka/image-identity.json` or `TypeError` on `argv: null` in stop receipt.
- 2026-12-01 (edge-case-hunter #12), medium, patch: `validate_configuration_packet` (`tools/dapr_platform_broker_configuration.py:397-398`) raises raw `TypeError` instead of structured `platformConfig.renderedInputs` `ValueError` on non-string `privateRoot`/`rawSha256`.
- 2026-12-01 (edge-case-hunter #13), medium, patch: `validate_configuration_packet` (`tools/dapr_platform_broker_configuration.py:542-544`) raises uncaught `AttributeError` on non-dict JSON in `kafka/image-identity.json`.
- 2026-12-01 (verification-gap #1), high, patch: pre-verified gap — `kafka_administration()` `kafka-1:<internal_port>` branch (`tools/dapr_platform_broker_configuration.py:311-327,458-462`) is untested under `validate_configuration_packet()`.
- 2026-12-01 (verification-gap #2), medium, patch: pre-verified gap — `--network-alias` admission in `container_options`/`child_docker` (`tools/dapr_runtime_qualification.py:388`) is untested.
- 2026-12-01 (verification-gap #3), medium, patch: pre-verified gap — `v3` `Run` lifecycle methods (`broker_ready`, `certificates`, `refresh_forwarder`, `recover`) are untested.
- 2026-12-01 (verification-gap #4), high, patch: pre-verified gap — `kafka_launch_v3` negative receipt checks and independent `kafka_cluster_settings` assertions are untested.
- 2026-12-01 (verification-gap #5), medium, patch: pre-verified gap — `.github/workflows/dapr-broker-qualification.yml` still targets `v1` instead of `v2` (same root cause as blind-hunter #9).
- 2026-12-01 (verification-gap #6), high, patch: pre-verified gap — `verify_builds_pin_alignment()` in `tools/tests/test_builds_pin_alignment.py` checks only `v1`, leaving `v2` unverified against `references/Hexalith.Builds`.
- 2026-12-01 (verification-gap other #1), high, patch: `tools/tests/test_dapr_kafka_only_qualification.py:242` unconditionally reads `references/Hexalith.Builds/Props/dapr-toolchain-sha256.json`, causing `FileNotFoundError` in `.github/workflows/dapr-broker-qualification.yml` where `submodules: false`.
- 2026-12-01 (verification-gap other #2), high, patch: verified same root cause as blind-hunter #1 (`part == image` skipped under `two_broker_kafka` in `tools/dapr_platform_broker_configuration.py:509-517`).

- 2026-11-26, medium, patched. Put adopted toolchain preflight before the dispatch decision and live readback on the separately allocated worker.
- 2026-11-26, medium, patched. Made an offline-verified, capture-enabled successor an explicit dispatch prerequisite.
- 2026-11-26, medium, patched. Identified the manifest change and the dependency readback needed if the owner also approves a gitlink advance.
- 2026-11-26, medium, patched. Marked the prior 6.8.4 package observation as lacking retained hashes and recorded the source-generated hash.
- 2026-11-26, low, patched. Recorded the generator command, nuspec hash, local feed configuration and assets readback method.

## Approved follow-up and current integrity limitation

**Current (2026-11-15):** Platform candidate-02 remains 20 PASS / 4 FAIL across all 24 vectors, with verified integrity and credited cleanup. The [completed dependency handoff](#completed-platform-dependency-handoff--2026-11-14) retains off-site packet custody and Kafka source stop decisions. RabbitMQ contributions are now open upstream PRs #4767 and #4768, recorded in the [submission reconciliation](#rabbitmq-upstream-submission-reconciliation--2026-11-15); supported delivery, admission and exact further execution remain open. The [original result reconciliation](#platform-result-reconciliation--2026-11-13) retains execution identities and outcomes. Technical qualification and production eligibility remain FAIL, selection null, five historical guarantees REJECTED/open and both parents in-progress. Dated preparation statements below remain historical. No diagnostic, inventory/profile handoff, AD-26 decision or further execution is accepted here.

**Accepted priority (2026-11-14):** The owner applied the [RabbitMQ Package A then B recommendation](../../../../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md#accepted-remediation-priority--2026-11-14). Kafka pressure/rotation retain their concrete stop and independent re-entry conditions. Use normal planning checkpoints for release checks; implementation/delivery, exact input admission and execution remain outstanding. This priority neither selects a broker nor changes the full comparison, predicates or parent outcomes.

**Historical (2026-11-12):** EventStore assessed Platform's [candidate-01 hosted report](../../../../../references/Hexalith.Platform/docs/implementation/story-4-17-broker-candidate-01-hosted.md) and retained receipts. Its single attempt ended as `startup_failure` before job allocation: zero jobs, zero artifacts and 0/24 observed vectors. This supplies an infrastructure-blocker assessment, with packet integrity, technical qualification, cleanup and artifact delivery still unproven. The [Platform configuration input slice](../../../archive-v6/implementation/spec-3-21-platform-broker-configuration-input.md) is done. Platform owns startup investigation and any separately accepted further execution; the consumed single-attempt scope does not authorize a retry. The exact-subject assessment and proposed handoffs below preserve all five historical rejected guarantees, the full 24-vector denominator, null broker selection, FAIL production eligibility and `in-progress` parent status.

**Enabling slice (2026-11-11):** The owner reopened deferred broker remediation under Platform's ownership. The approved [Platform configuration input slice](../../../archive-v6/implementation/spec-3-21-platform-broker-configuration-input.md) implemented an explicitly selected schema-3 harness input and independent verification without running infrastructure or CI. Platform's [2026-11-10 dispositions](../../../../../references/Hexalith.Platform/docs/implementation/story-4-17-local-broker-dispositions-2026-11-10.md) identified the harness's pinned configuration as the first dependency. Configuration provenance binds exact bytes and declared Platform revision/path without authenticating owner acceptance. The enabling implementation supplied no runner capability or execution acceptance.

**Prior closure (2026-11-09):** No EventStore build slice was open. The [Dapr 1.19.1 refresh slice](../../../archive-v6/implementation/spec-3-21-latest-stable-dapr-runtime-refresh.md) superseded [ES-DIAG](../../../archive-v6/implementation/spec-3-21-local-broker-failure-diagnosis.md) before ES-DIAG was implemented, and the owner closed the refresh slice on 2026-11-09. Hosted runs [42532773702](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/42532773702) and [42532776864](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/42532776864) on `0a6725d51bb17a9eae28a24a53f3636bab9d48d7` executed all 24 vectors. Capture, integrity, cleanup and unrelated-resource preservation passed. Kafka passed 10/12 and RabbitMQ 9/12. Five guarantees remain rejected: RabbitMQ rotation, pressure and missing binding, and Kafka rotation and pressure. No broker can be selected until each one is remediated or accepted as an owner exception. That remediation was an optional `deferred-work.md` item awaiting the owner go-ahead recorded above. At that review, the parent remained `in-progress` pending Platform's Kubernetes rehearsal, the Builds pin adoption, then-required AD-26 ratification and the Story 4.16 handoff. The November 29 adoption and qualification section governs current approval.

**Historical (2026-10-20, 1.18.7 packet):** ES-DIAG was the next bounded slice, covering exclusive local Docker execution, both credential rotations, RabbitMQ backpressure and absent bindings. The course-correction read-only packet recheck exits 1 with `FAIL: artifacts: unlisted or missing retained files`, before the preservation comparison: `packet/inputs/tools/__pycache__/dapr_broker_qualification.cpython-314.pyc` was already present at task start and remains untouched. Preserve this distinct failure and the reported Docker failure; prevent caches/output inside new closed packets without filtering inventory or resealing old bytes.

## Design Notes

RabbitMQ backlog durability and Kafka replay are separate claims. Production retention, capacity and restore objectives need owner records. Static source concerns require live fault tests.

## Platform result assessment — 2026-11-12

Historical assessment of the first, unallocated attempt. Its statements about the then-current startup and lock-drift blockers are superseded by the November 13 reconciliation; its original identities, observations and verification results remain unchanged.

Assessed the retained Platform checkout `add09b79e61b6e08469bc37f9ec12e82899531db` from EventStore source `9aba65a5f4c8735e666d96b397a06ca8d8d9a55d`. The [hosted report](../../../../../references/Hexalith.Platform/docs/implementation/story-4-17-broker-candidate-01-hosted.md), [execution status](../../../../../references/Hexalith.Platform/_bmad-output/implementation-artifacts/evidence/4-17/candidate-01-hosted/execution-status.json), [vector assessment](../../../../../references/Hexalith.Platform/_bmad-output/implementation-artifacts/evidence/4-17/candidate-01-hosted/vector-assessment.json) and [independent-verifier assessment](../../../../../references/Hexalith.Platform/_bmad-output/implementation-artifacts/evidence/4-17/candidate-01-hosted/independent-verifier-assessment.json) agree. This assessment reads existing receipts; it does not authenticate an owner handoff or establish execution from a source pin alone.

| Bound input | Exact identity |
| --- | --- |
| Platform run / attempt | [43097161643 / 1](https://github.com/Hexalith/Hexalith.Platform/actions/runs/43097161643), actual run head `94001fad925fdf7fa03a90b507b8f8e19074f9e3` |
| EventStore source selected by that Platform tree | `02a4d3b2c9fedd18ea2da4d754ab4b68f7e29213` |
| Explicit qualification profile | `deploy/dapr/qualification/runtime-lock-1.19.1-platform-config-v1.json`, SHA-256 `1c1da59176f78b9b60a87ba85b6076b8d215ff912840ecb52bdb7432497c587f`, 91 inputs |
| Original independent Platform configuration | `docs/implementation/story-4-17-broker-candidate-01.json`, SHA-256 `472bae6b4fc77448c96aa066c41469e689d50d0b98dcbea103333d06524208dc` |
| Configuration's declared provenance | Platform `6d422033b959c249c149a4cb3785704e9eebe03c`; unauthenticated declaration, distinct from actual run head |
| Platform workflow at actual run head | `.github/workflows/broker-candidate-qualification.yml`, SHA-256 `011a84ed42b60ad30bc0c7c6cfbf80481d9883f9fb00c184756b44f9bfec12b2` |
| Retained metadata manifest | SHA-256 `84af5f8c872acf1a5073af93b89d0f3566a161c93139c464fbb5af7c1af33176`; all 79 listed files match their size/hash commitments and complete inventory |

The actual Platform Git tree contains the stated original configuration bytes and EventStore gitlink. The immutable profile retains Dapr runtime/CLI 1.19.1, SDK/components 1.19.0, both digest-pinned brokers and all 24 vectors. These are input identities. No allocated runner observed binaries, tool/catalog adoption, worker custody, loaded components/subscriptions, composed workload, commands, persisted effects or provider diagnostics.

| Result dimension | Assessment |
| --- | --- |
| Retained metadata integrity | PASS for the complete metadata inventory and cross-receipt consistency; no broker packet exists |
| Hosted execution | `startup_failure` before job allocation; zero jobs and zero artifacts |
| Scenario observations | 0/24; each expected broker/scenario pair is present exactly once as `NOT_EXECUTED` with no observed result |
| Packet integrity / technical / authority verifier execution | All absent; actual argv and exits are null, so no verifier PASS or observed technical result is assigned |
| Cleanup / unrelated-resource preservation / artifact delivery | Unproven; no cleanup receipt, execution baseline or downloadable packet |
| Candidate qualification / production authority | Unqualified / FAIL; selected broker null |

GitHub's retained unexpected-error annotation supplies support request `4ed78a69-de10-11f1-8d56-5705d8f2f5ff`. Its cause is unconfirmed. A generic CLI hint about a possible workflow-file issue does not diagnose the failure. Platform's accepted attempt is consumed; startup investigation and a separate decision on further execution precede any new capture. This assessment closes no capture/preservation, Kubernetes rehearsal or owner-acceptance requirement.

### Proposed downstream handoffs

These rows are proposals for the owning stories, with the exact input subject above. No inventory/profile acceptance, owner exception or cross-repository delivery receipt is inferred.

| Owner / proposed row | Required guarantee and current disposition | Missing acceptance input |
| --- | --- | --- |
| Story 3.17 — `pubsub.rabbitmq/v1`, local candidate | Full 12-scenario Dapr-path matrix. Historical runtime-1.19.1 results remain 9 PASS / 3 FAIL: rotation, pressure and missing binding. Candidate-01 has 0/12 observations. Provider administration remains diagnostic/fault injection. | A complete independently verified executed packet with persisted Dapr readback, exact loaded inputs, worker custody and preservation; Platform acceptance of its exact execution subject |
| Story 3.17 — `pubsub.kafka/v1`, local candidate | Full 12-scenario Dapr-path matrix. Historical runtime-1.19.1 results remain 10 PASS / 2 FAIL: rotation and pressure. Candidate-01 has 0/12 observations. Timeouts and bounded non-observation do not establish absence. | The same packet/identity/preservation controls, with attributable authorization and exact publication reconciliation; no direct-provider application fallback |
| Story 5.9 — qualification reproduction guidance | The enabling slice is done; the current dependency is Platform's pre-job startup failure. Distinguish declared configuration provenance, actual source pins, absent execution and historical observed failures. Current-checkout qualification commands also reject the source drift recorded below. | Documentation aligned with the actual execution subject, non-authorizing examples and unchanged immutable lock identities |
| Platform Story 4.17 — candidate-01 | Retain the exact original JSON, explicit profile and EventStore source pin for startup investigation and any separately accepted further attempt. All four chosen tuning values remain experiments. | Accepted scope, supported exclusively allocated runner and a complete new packet; later Kubernetes rehearsal must bind the same qualified inputs and actual composed workload |
| Builds / Stories 4.16, 5.7 and 3.19 | Shared catalog/tool/runner adoption, mandatory actor conflict-protection and lifecycle-capability/HMAC custody proof, qualified selected-component and runtime/profile handoffs remain separate. | Builds adoption; observed supported-Dapr capability proof; passing exact-candidate qualification CI, explicit maintainer PR approval and merge under adopted AD-26, and accepted exact-subject 5.7/3.19 input bindings |

RabbitMQ pressure still requires a released runtime containing the upstream negative-confirm fix identified in Platform's dated dispositions; missing binding separately requires mandatory/return handling. No current upstream-release claim or new remedy is established here. Kafka principal/session, ACL timing and exact publication-to-offset causality remain unresolved. The five historical FAILs are neither replaced by `NOT_EXECUTED` nor converted into passes.

### Assessment verification and current source blocker

- Read-only SHA-256, size and complete-inventory checks passed for all 79 current Platform metadata files; all 24 expected vector identities, null verifier argv/exits, source/configuration/gitlink bindings and FAIL/null authority fields agree. The original archived manifest was also checked using its documented archive-first/parent fallback without changing historical bytes.
- `python3 -B -m unittest discover -s tools/tests -p test_dapr_broker_qualification.py` — 25 passed, zero failures, in the current EventStore checkout.
- `python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` — exit 1 in the current checkout. An audit rerun with `-v` retained `/tmp/story-3-21-current-validation-ywt2bozc/qualification-tests.log`: 156 test methods in 14.850 seconds, 96 passed and 60 unsuccessful; unittest reports 76 failure entries and 22 error entries including subtests. Of those unsuccessful methods, 46 have failures and 17 have errors, with three in both groups. The first rejection is `inputs..github/workflows/dapr-runtime-qualification.yml: source/component bytes drifted`; dependent controls cannot reach their intended assertions. A full hash comparison identifies three drifted inputs in the historical 1.19.1 lock: `.github/workflows/dapr-runtime-qualification.yml`, `tools/qualify-internal-actor-admission.py` and `tools/run-dapr-runtime-lane.py`. The explicit Platform lock also rejects `tools/tests/test_qualify_internal_actor_admission.py`. All 19 original-1.18.7 input commitments still resolve without drift. No profile or trusted historical bytes were refreshed to make these checks pass.
- Extracted EventStore `02a4d3b2c9fedd18ea2da4d754ab4b68f7e29213` with read-only `git archive` into `/tmp/story-3-21-pinned-validation-gdcf11pk/source`. Its Platform profile bytes exactly match the hash above. In that isolated exact source, `python3 -B -m unittest discover -v -s tools/tests -p 'test_dapr*qualification.py'` — 156 passed, zero failures/skips, in 43.570 seconds. Output is `/tmp/story-3-21-pinned-validation-gdcf11pk/qualification-tests.log`. This is offline pinned-source evidence, not success of the current checkout or a live broker capture.
- `git diff --check` — passed. Direct Git-object comparisons preserve frozen parent intent, the complete historical next-build prompt, both historical locks, the Platform lock, sealed `ci.yml`/`integration.yml` and `docs/ci.md`. All six new relative links/anchors resolve; only the two assessment/planning documents changed, with no gitlink mutation.

Metadata audit command (run from EventStore's root): `python3 -B /tmp/story-3-21-platform-assessment-f5w6cc57/verify_metadata.py` — exit 0. It verifies all 79 current and 52 original archived commitments, exact source/configuration/profile/workflow/gitlink identities, 24 `NOT_EXECUTED` vectors, absent packet/verifier/cleanup and FAIL/null authority. The stdlib-only read-only script and its `verification.log` remain in that system-temporary directory; no packet verifier was invoked against missing evidence.

No new CI run was dispatched. The linked Platform run is the retained failed attempt, not a new verification run. The uncompleted final task, frozen intent and `in-progress` status remain unchanged. Fresh execution remains blocked on Platform's startup investigation and accepted further scope/worker; this session has no owner-issued exclusive worker allocation. Kubernetes/restore, Builds adoption, Story 4.16 capability proof, AD-26 ratification and accepted selected input bindings remain outstanding. Historical packets, locks, sealed workflows and authority records remain untouched.

## Platform result reconciliation — 2026-11-13

Read the retained Platform [authoritative attempt assessment](https://github.com/Hexalith/Hexalith.Platform/blob/a71fee52cf03417e439e0b1141ccc64ae5cf3ad9/_bmad-output/implementation-artifacts/evidence/4-17/candidate-02-hosted-attempt-1/attempt-assessment.json), [vector assessment](https://github.com/Hexalith/Hexalith.Platform/blob/a71fee52cf03417e439e0b1141ccc64ae5cf3ad9/_bmad-output/implementation-artifacts/evidence/4-17/candidate-02-hosted-attempt-1/vector-assessment.json), [hosted report](https://github.com/Hexalith/Hexalith.Platform/blob/a71fee52cf03417e439e0b1141ccc64ae5cf3ad9/docs/implementation/story-4-17-broker-candidate-02-hosted-attempt-1.md) and [next-candidate intake](https://github.com/Hexalith/Hexalith.Platform/blob/a71fee52cf03417e439e0b1141ccc64ae5cf3ad9/docs/implementation/story-4-17-next-candidate-intake.md). These immutable links require no nested Platform submodule. This reconciliation checks the retained assessments and current source admission; it does not re-download or independently reverify the original broker packet. The hosted and local verifier results below are those recorded by Platform.

| Bound input | Exact identity |
| --- | --- |
| Executed run / attempt | [43386723091 / 1](https://github.com/Hexalith/Hexalith.Platform/actions/runs/43386723091); immutable tag `qualification/broker-candidate-02/attempt-1-4d66ff55` |
| Executed Platform / EventStore revisions | `4d66ff5584e4f62239551bb02311649334171a84` / `495dd24943031ec75e2822c6168ada3c8b9fdb82` |
| Original independent configuration | `docs/implementation/story-4-17-broker-candidate-02.json`, SHA-256 `b8601e3a6d4e8460d039573ca2f7e1728e52aa67e61fc0710d74cab5d072580b` |
| Explicit profile | `deploy/dapr/qualification/runtime-lock-1.19.1-platform-config-v1.json`; runtime/CLI 1.19.1, SDK/components 1.19.0; full both-broker/24-vector denominator |
| Artifact identity and custody limitation | ID `14018214306`, ZIP SHA-256 `a26b848840ca8061a00d8ea7598b52b6a91b5331822645c23bc527278e40949a`; bytes were not committed; recorded expiry `2026-12-13T07:40:43Z`. The links retain assessments, not the entire packet or independent off-site custody. |
| Documentation review baselines | Platform `a7f901ae79ed5fd7ad2f04f0779b21108a4cdee9`; EventStore `fd07d0ab33858818d836e43bf8c112c5d4827534`. Neither replaces the executed identities above. |

| Result dimension | Retained assessment |
| --- | --- |
| Capture and integrity | All 24 observed; producer exit 1; independent integrity exit 0 both hosted and locally, with identical verifier stdout |
| Technical qualification | FAIL, independent technical exit 1; 20 verified PASS / 4 verified FAIL |
| Current failed vectors | `kafka/cancellation-backpressure`, `rabbitmq/secret-rotation`, `rabbitmq/cancellation-backpressure`, `rabbitmq/missing-bindings` |
| Cleanup | Complete receipt and credited cleanup, following verified packet integrity |
| Production authority | Expected independent authority rejection, exit 1; production eligibility FAIL and selected broker null |
| Historical guarantees | All five remain REJECTED/open; candidate-02's verified Kafka rotation PASS is one observation awaiting historical-failure adjudication |

Kafka pressure now has acknowledgedLoss 0, but none of its two HTTP 204 and six HTTP 500 responses supplies the accepted attributable rejection. RabbitMQ durable-quarantine and retention-expiry pass with the candidate-02 defaults; its rotation (stale publish 599), pressure (three acknowledged IDs missing at the bound, no attributable rejection) and missing binding (unbound publish 204) still fail. Candidate-01 attempt 2 was diagnostic-only because its pinned verifier rejected the packet; it receives no qualification credit from candidate-02's later verified packet.

The next-candidate intake leaves three engineering dependencies:

1. **Kafka pressure — EventStore 3.21:** demonstrate a supported producer-pressure fault satisfying the unchanged `pressure_rejection` predicate through Dapr. The present `producer_byte_rate=1024` fault throttles rather than demonstrating the required Produce rejection; another configuration-only attempt has no demonstrated remedy. Timeouts remain uncertain and FAIL. Bring any proposed guarantee/predicate change to the owner separately.
2. **Kafka rotation — EventStore 3.21:** adjudicate the historical failure versus the one verified PASS. Existing receipt/source comparisons do not bind the stale request to its actual authenticated broker principal or prove applied authorizer state. Define the missing publisher/generation, principal, ACL-state, stale-publication and persisted-readback observations, retaining the positive new-generation control and missing cold-old-generation proof. The analysis supplies no accepted diagnostic plan, instrumentation or new run.
3. **RabbitMQ — EventStore/upstream, then Builds and Platform:** obtain supported publish-path fixes for NACK propagation through retry/cancellation, revoked-credential/reconnect errors, and mandatory publishing with correlated returns. A lower-level NACK backport alone demonstrates no end-to-end remedy. At this read-only check the latest [runtime 1.19.1](https://github.com/dapr/dapr/releases/tag/v1.19.1) and [components 1.19.0](https://github.com/dapr/components-contrib/releases/tag/v1.19.0) predate [backport #4748](https://github.com/dapr/components-contrib/pull/4748). Builds owns accepted runtime/tool alignment; Platform owns exact supported configuration and execution. No private build or exception is accepted.

The previous approved attempt is consumed. A successor needs its own accepted question/evidence plan, exact source/lock/configuration bindings, supported worker/tools and separate execution decision. Platform Kubernetes/shared-host and restore rehearsal, staging 4.14–4.16, Builds adoption, passing exact-candidate qualification CI and explicit maintainer PR approval and merge under adopted AD-26, Platform Story 4.9's profile inventory and accepted 5.7/3.19 input bindings remain outstanding. Frozen parent intent, tasks, acceptance criteria, all historical assessments and both in-progress parent statuses are preserved.

### Current proposed downstream handoffs

These rows replace the November 12 table only as current proposals; no inventory/profile acceptance or owner-delivery receipt is supplied.

| Owner / proposed row | Latest exact-subject observation | Missing acceptance input |
| --- | --- | --- |
| Story 3.17 — `pubsub.kafka/v1`, local/CI candidate | Candidate-02: 11/12 verified PASS; pressure FAIL with acknowledgedLoss 0 but no attributable rejection. Rotation PASS once; historical rotation and pressure guarantees remain REJECTED/open. | Feasible accepted pressure fault and rotation adjudication/evidence plan; qualified selected inputs and authenticated exact-subject inventory acceptance remain absent. |
| Story 3.17 — `pubsub.rabbitmq/v1`, local/CI candidate | Candidate-02: 9/12 verified PASS; rotation, pressure and missing binding FAIL. | Supported end-to-end publish-path fixes and full requalification; no remedy, exception or selected-component handoff is accepted. |
| Story 5.9 — qualification reproduction guidance | Record the consumed candidate-02 attempt, separate 20/24 technical FAIL versus verified integrity/credited cleanup, original configuration and execution identities, and current 94-input admission PASS. Startup/lock-drift statements from November 12 are historical. | Guidance using these immutable assessment/intake links, no claims of new packet verification, production authority, accepted diagnostic scope or a runnable successor. |

Platform Story 4.17's deferred-work ledger records the separate custody decision needed before the artifact's recorded expiry. The current assessment links are insufficient custody of the full packet required for later adjudication.

Current offline check: `tools/qualify-dapr-brokers.py`, `tools/validate-dapr-broker-qualification.py`, `tools/dapr_platform_broker_configuration.py` and `deploy/dapr/qualification/runtime-lock-1.19.1-platform-config-v1.json` are byte-identical to executed EventStore `495dd24943031ec75e2822c6168ada3c8b9fdb82`, and `validate_profile` accepts all 94 current locked inputs. This resolves the November 12 locked-input drift as a current admission blocker; it proves no new broker behavior or runtime capability.

Offline verification from the Platform workspace: `PYTHONDONTWRITEBYTECODE=1 PYTHONOPTIMIZE=2 python3 -B /tmp/platform417-owner-reconciliation-elxsnl8b/verify_reconciliation.py` — exit 0. This temporary stdlib-only audit checked all 94 locked inputs, nine protected source/profile/workflow hashes, four exact candidate-source comparisons, unchanged frozen intent/tasks/acceptance criteria, the 24-vector inventory and 20/4/five-historical counts, original configuration/run/verifier/cleanup/authority identities, both parent statuses/main branches and four immutable evidence links against their Git objects. The remote GitHub commit API also confirmed the linked Platform revision exists. This corrects documentation only; no new CI or broker run occurred and no behavioral test result is claimed.

Reproduce the offline checks below from the Platform workspace containing its root-declared EventStore checkout. No temporary script, saved snapshot, nested submodule, service or network access is required. The source identities must already exist in the local Git object stores. Failure to locate an identity stops verification; do not substitute current sources for it.

```bash
PYTHONOPTIMIZE=2 python3 -B - <<'PY'
from collections import Counter
from pathlib import Path
import hashlib, json, re, subprocess, sys
root = Path.cwd()
owner = root / "references/Hexalith.EventStore"
def check(ok, message):
    if not ok:
        raise SystemExit(message)
def blob(repo, revision, path):
    return subprocess.run(["git", "-c", "core.commitGraph=false", "show", revision + ":" + path],
                          cwd=repo, check=True, capture_output=True).stdout
sys.path.insert(0, str(owner / "tools"))
from dapr_broker_qualification import BROKERS, SCENARIOS, validate_profile
profile_path = "deploy/dapr/qualification/runtime-lock-1.19.1-platform-config-v1.json"
profile = json.loads((owner / profile_path).read_text())
validate_profile(profile, owner)
check(len(profile["inputs"]) == 94, "locked-input denominator differs")
baseline = "fd07d0ab33858818d836e43bf8c112c5d4827534"
candidate = "495dd24943031ec75e2822c6168ada3c8b9fdb82"
protected = ["tools/qualify-dapr-brokers.py", "tools/validate-dapr-broker-qualification.py",
             "tools/dapr_broker_qualification.py", "tools/dapr_platform_broker_configuration.py",
             "deploy/dapr/qualification/runtime-lock.json", "deploy/dapr/qualification/runtime-lock-1.19.1.json",
             profile_path, ".github/workflows/ci.yml", ".github/workflows/integration.yml"]
for path in protected:
    check((owner / path).read_bytes() == blob(owner, baseline, path), "protected bytes differ: " + path)
for path in [protected[0], protected[1], protected[3], profile_path]:
    check((owner / path).read_bytes() == blob(owner, candidate, path), "candidate source differs: " + path)
parent = "_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-production-dapr-runtime-pin-and-durable-broker-qualification-plan.md"
before = blob(owner, baseline, parent).decode()
after = (owner / parent).read_text()
for start, end in [("<frozen-after-approval", "</frozen-after-approval>"),
                   ("## Tasks & Acceptance", "## Implementation Notes")]:
    check(before[before.index(start):before.index(end)] == after[after.index(start):after.index(end)],
          "frozen intent/tasks/acceptance criteria differ")
base = root / "_bmad-output/implementation-artifacts/evidence/4-17/candidate-02-hosted-attempt-1"
a = json.loads((base / "attempt-assessment.json").read_text())
v = json.loads((base / "vector-assessment.json").read_text())
check(len(v["vectors"]) == 24 and {x["vector"] for x in v["vectors"]} ==
      {b + "/" + s for b in BROKERS for s in SCENARIOS}, "vector inventory differs")
check(Counter(x["verifierResult"] for x in v["vectors"]) == {"PASS": 20, "FAIL": 4} and
      all(x["verified"] is True for x in v["vectors"]) and
      sum(x["historicallyRejected"] for x in v["vectors"]) == 5, "vector outcomes differ")
failed = {"kafka/cancellation-backpressure", "rabbitmq/cancellation-backpressure",
          "rabbitmq/missing-bindings", "rabbitmq/secret-rotation"}
check({x["vector"] for x in v["vectors"] if x["verifierResult"] == "FAIL"} ==
      set(a["vectors"]["verifiedFailed"]) == failed and
      a["vectors"]["observed"] == v["counts"]["observed"] == 24 and
      a["vectors"]["verifiedPass"] == v["counts"]["verifiedPass"] == 20 and
      a["vectors"]["verifiedFail"] == v["counts"]["verifiedFail"] == 4, "assessment counts/failures differ")
check(a["runId"] == 43386723091 and a["runAttempt"] == 1 and
      a["identitiesObservedOnWorker"]["platform-revision"] == "4d66ff5584e4f62239551bb02311649334171a84" and
      a["identitiesObservedOnWorker"]["eventstore-revision"] == candidate, "run/source identities differ")
config_hash = hashlib.sha256((root / "docs/implementation/story-4-17-broker-candidate-02.json").read_bytes()).hexdigest()
check(config_hash == a["identitiesObservedOnWorker"]["configuration-sha256"] ==
      "b8601e3a6d4e8460d039573ca2f7e1728e52aa67e61fc0710d74cab5d072580b", "configuration differs")
check(a["verification"]["hosted"] == a["verification"]["local"] ==
      {"integrity": 0, "technical": 1, "authority": 1} and a["cleanup"]["credited"] is True and
      a["cleanup"]["receiptComplete"] is True and a["verification"]["integrityVerified"] is True and
      a["verification"]["hostedAndLocalStdoutIdentical"] is True and
      a["verification"]["technicalQualification"] == "FAIL" and
      a["unchanged"]["selectedBroker"] is None and a["unchanged"]["productionEligibility"] == "FAIL",
      "verification/cleanup/authority differs")
for repo, key in [(root, "4-17-select-and-qualify-the-durable-production-broker"),
                  (owner, "3-21-production-dapr-runtime-pin-and-durable-broker-qualification")]:
    check(re.search(r"^  " + re.escape(key) + r": in-progress$",
                    (repo / "_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml").read_text(), re.M),
          "parent status differs")
    branch = subprocess.run(["git", "-c", "core.commitGraph=false", "branch", "--show-current"],
                            cwd=repo, check=True, capture_output=True, text=True).stdout.strip()
    check(branch == "main", "branch differs")
links = re.findall(r"https://github.com/Hexalith/Hexalith.Platform/blob/([0-9a-f]{40})/([^\s)]+)", after)
check(len(links) == 4, "immutable file-link count differs")
for revision, path in links:
    check(blob(root, revision, path) == blob(root, "44756d1db8a38ac305cbb5247ae9cd52985b1d76", path),
          "linked published evidence differs: " + path)
print("PASS: 94 inputs; protected/candidate bytes; frozen requirements; 24 vectors, 20/4/five historical; identities; authority; statuses; immutable evidence links")
PY
```

Final reconciliation checks: the exact documented Bash block was extracted and executed with `bash -eu`, including inherited Python optimization; exit 0 with the PASS output above. Parsed sprint data is unchanged in both repositories; changed-line whitespace passes. Blind review produced five findings: denominator wording was clarified outside frozen intent, the audit was made reproducible, the profile-inventory prerequisite and current downstream proposals were added, and the pre-existing packet-custody decision was deferred to Platform before expiry. No new behavior or qualification was tested. Local commit-message preflight used the repository's pinned commitlint 21.2.4: `./node_modules/.bin/commitlint --edit /tmp/platform417-owner-reconciliation-elxsnl8b/eventstore-commit.txt --verbose` — exit 0, zero problems/warnings. No remote publication is authorized.

## Offline successor proposal — 2026-11-13

The proposed [owning evidence contract](../../../../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md)
extends the published reconciliation and intake. It records demonstrated source behavior,
unresolved dependencies and conditional acceptance criteria separately:

- Kafka's present bandwidth/request quotas do not supply the required Produce rejection.
  No supported alternative was identified. The verifier additionally requires the exact
  byte-rate-quota command, so any feasible replacement requires EventStore producer/evidence
  admission changes while preserving rejection semantics and all 24 vectors.
- Rotation adjudication needs the actual publisher/generation, broker-observed effective
  principal, installed **and applied** ACL state, stale request and persisted readback joined
  per capture. Stock audit logging is only a potential observation input; adequate request
  correlation remains to be established. Missing historical observations cannot be recreated
  by another passing run. Cold-generation denial remains a proposed diagnostic question.
- Current official Dapr/component releases still predate the NACK backport. Exact upstream
  branch inspection leaves retry/cancellation, reconnect error and mandatory/return delivery
  requirements open. No end-to-end supported RabbitMQ remedy is demonstrated.
- Platform must decide durable packet custody, retention, operator and independent verifier,
  and complete separately authorized preservation before candidate-02's recorded
  `2026-12-13T07:40:43Z` expiry. The two relied-on historical Kafka failure packets expire earlier,
  at `2026-12-08T23:05:01Z` and `2026-12-08T23:08:16Z`; their custody decisions cannot wait until
  December 13. Assessment links and temporary downloads are insufficient custody.

The owner's subsequent **“approve”** accepts the bounded offline feasibility/evidence scope,
minimum rotation criteria, RabbitMQ delivery requirements and per-archive preservation criteria;
the [owning contract](../../../../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md#owner-approval--2026-11-13)
records that decision and the subsequent bounded packet recheck. This owner approval supplies
no supported pressure mechanism, exact instrumentation admission, upstream delivery or Builds
adoption. Missing historical principal/applied-state observations leave causality unadjudicable
on the available evidence, with Kafka rotation still REJECTED/open. Platform still needs actual
custody terms/operator/verifier and a later exact execution subject; no transfer or run is admitted.
The separate EventStore sibling checkout's concurrent work is untouched; both owning checkouts
remain on main. All five historical guarantees remain **REJECTED/open**, technical qualification
**FAIL (20/24)**, broker selection **null**, production eligibility **FAIL**, and both parent
statuses **in-progress**. Frozen intent/tasks/acceptance, original packets and all pins are preserved.

## Applied recommendations — 2026-11-14

The owner's **“apply recommended”** direction produced a
[bounded Kafka work package](../../../../../docs/implementation/story-3-21-kafka-bounded-investigation.md)
and [two local RabbitMQ upstream drafts](../../../../../docs/implementation/story-3-21-rabbitmq-upstream-work-packages.md).
The Kafka source review supplies no supported rejecting Produce fault and stops replacement
implementation. Supported dynamic request/authorizer logger controls narrow the rotation candidate,
but process/socket, stale-ID/request and audit/request joins remain unresolved. No instrumentation
or causal remedy is claimed. RabbitMQ package A covers pressure/rotation publish-error propagation;
package B follows the unresolved mandatory/returns half of closed upstream issue #4697. Neither
draft was posted, and no supported complete delivery was identified in the fresh source check.

Platform also staged the four exact original archives locally, with independently checked
digests, 2,215 entry inventories and 2,059 internal artifact hashes. Original evidence labels
remain. Staged names share original cache inodes after disk-space recovery and are not independent
storage. The inspected handoffs identify no accepted off-site archive/allocation/access reference;
this is a scoped finding. Off-site custody is still open before the recorded December 8/13
deadlines, with a retention hold while guarantees remain open and later policy review.

The source producer/verifier, locks, runtime/tool pins and all 24 predicates/vectors are unchanged.
Both parent statuses stay in-progress, five historical guarantees REJECTED/open, technical
qualification FAIL (20/24), broker selection null and production eligibility FAIL. No infrastructure,
qualification, external issue, pin adoption or broker-selection action occurred.

## Completed Platform dependency handoff — 2026-11-14

The [owning handoff reconciliation](../../../../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md#completed-platform-handoff-reconciliation--2026-11-14)
consumes Platform's published receipts at `bad341e575ffc936ab8d36705e9bbd142f74604d`.
It supersedes the earlier pending-custody/unposted-issue statements as current tracking without
rewriting their dated preparation history or the immutable source work packages.

- Platform preserved all four original packets plus the inventory manifest off-site; its receipt
  records five accepted object versions and separate automated readback completed before each
  original expiry. Custody is complete with the retained validation/accountability limits and
  Administrator no-deletion hold. The manual custody review remains due by December 13, 2026
  (Europe/Paris); completed preservation grants no broker guarantee or general retention-service acceptance.
- The two prepared RabbitMQ requests are now actual public issues
  [#4764](https://github.com/dapr/components-contrib/issues/4764) and
  [#4765](https://github.com/dapr/components-contrib/issues/4765). Filing is complete; implementation,
  upstream acceptance and supported runtime delivery remain outstanding. Do not duplicate the filings.
- Kafka pressure retains its unidentified supported-mechanism dependency. The subsequent rotation
  feasibility and controlled-association decisions reach their source stop rules; logger settings
  and HTTP completion cannot supply the missing whole-publisher/request association witness.
  Historical cause stays unadjudicable and no instrumentation or logging-only repeat is ready.

Re-entry needs the concrete supported Kafka mechanism/witness or separately accepted alternative
design, or supported RabbitMQ fix delivery. EventStore owns assertions/input admission, Builds
owns alignment and Platform owns a separately accepted exact full-matrix execution proposal.
The qualification and approval gates under adopted AD-26, profile inventory, and the previously
recorded staging/shared-host/restore and 5.7/3.19 prerequisites remain. Both parents stay in-progress; five historical guarantees REJECTED/open,
technical FAIL (20/24), selection null and production eligibility FAIL. No run, source/profile/pin
change, custody operation or upstream mutation occurred in this documentation reconciliation.

## RabbitMQ upstream submission reconciliation — 2026-11-15

The [owning contract](../../../../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md#rabbitmq-package-b-submission-reconciliation--2026-11-15)
now records Package B's actual [PR #4768](https://github.com/dapr/components-contrib/pull/4768),
head `c6ba13793f181461afb3c74c9300f5876879861f`, tree
`50f8ef2d3d3a240595d6088917f9d51afe04ec3c` and sole parent Package A
`96c3259b7c12a476edd208848153d3cf72a8c4f0`. Both PRs remain OPEN/unmerged; B includes A,
which must be resolved before a separately checked and approved rebase. Official Dapr 1.19.1
still embeds components 1.19.0, so supported delivery and the EventStore/Builds/Platform
admission and execution gates remain open. This reconciles submission only; the final parent
task remains unchecked and status in-progress.

Offline checks at EventStore `fdb59895975e86a1e234325a01237f259cdbd53b`:

- `run-with-temp env PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p test_dapr_broker_qualification.py` — 25 passed.
- `run-with-temp env PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p test_dapr_platform_broker_qualification.py` — 32 passed.
- Read-only size/SHA-256 and Git-object checks — 17 proposal and 11 publication commitments,
  three immutable Platform files and receipt identity joins pass; current profile admits all
  94 locked inputs and retains all 24 vectors. This verifies inputs and documentation, not broker behavior.
- `git diff --check` and documentation checks pass: frozen intent/tasks/acceptance, frontmatter
  and sprint status are unchanged; all three new relative links/anchors resolve.

No CI was dispatched. Pins, predicates, source, historical packets and frozen requirements remain unchanged;
technical FAIL (20/24), five historical REJECTED/open guarantees, null selection and production FAIL remain.

## 1.19.2 Candidate Intake — 2026-11-25

The owner approved Dapr runtime/control plane `1.19.2`, embedded components-contrib `1.19.2`, CLI `1.19.1` and .NET SDK `1.19.1` for non-promoting intake under D5. **AC1 is unresolved.** The tuple is ineligible for protected-actor writes. Phase 4 readiness remains **Reject**. [D5 approval](../../../sprint-change-proposal-2026-11-25.md#71-approval-record) · [Story 4.16 capability recheck (P-1)](../../epic-operators-can-trust-command-and-event-integrity/tickets/story-append-write-once-conformance-through-enforced-envelope-plan.md#capability-recheck--1192-tuple-2026-11-25)

The 1.19.2 candidate lock records release archive checksums, image digests and the official Helm chart. Its production eligibility is `false` and selected broker is `null`. Its unsuffixed archive keys denote Linux amd64 and its `-arm64` keys denote Linux arm64. Separate profile admission is required before execution. [1.19.2 candidate lock](../../../../../deploy/dapr/qualification/runtime-lock-1.19.2.json)

**Platform acceptance.** The 23 November proposal approved preparing a versioned 1.19.2 hosted candidate. Platform's tracker marks Story 4.5 `done` for the owner-approved graph and passing isolated 1.19.2 Helm qualification (`a8a65dec91542830255ba2a650716b728e3b797295c1c3cd04b75d236aef8c3a`). Stories 4.9, 4.16 and 4.22 are `backlog`. Story 4.17 is `in-progress` and requires EventStore 3.21 admission and verified remediation before separate authorization of an exact 24-vector hosted broker attempt. The EventStore broker request is **pending Platform acceptance**. [Platform proposal](../../../../../references/Hexalith.Platform/_bmad-output/planning-artifacts/sprint-change-proposal-2026-11-23.md) · [Platform tracker](../../../../../references/Hexalith.Platform/_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml) · [Story 4.5 handoff](../../../../../references/Hexalith.Platform/_bmad-output/implementation-artifacts/spec-4-9-ratify-the-hosted-runtime-and-identity-event-contracts.md)

**Platform candidate request (pending Platform acceptance).** Bind the exact tuple and released fix provenance to a bounded Platform configuration. Requalify RabbitMQ pressure with the released NACK fix #4748 (`ac89e0966` in components-contrib `1.19.2`). Rerun RabbitMQ credential rotation, RabbitMQ missing binding, Kafka credential rotation and Kafka pressure when their prerequisites are met. RabbitMQ missing binding still waits on supported delivery of upstream PR #4767, which blocks the stacked mandatory-publish work. Keep the full 24-vector matrix and existing predicates. Retain the historical 1.19.1 packets. Platform owns Kubernetes rehearsal and restore. [NACK fix #4748](https://github.com/dapr/components-contrib/pull/4748) · [Publish-failure PR #4767](https://github.com/dapr/components-contrib/pull/4767) · [Mandatory-publish PR #4768](https://github.com/dapr/components-contrib/pull/4768)

**Builds dependency.** Hexalith.Builds owns the SDK and CLI pins. At intake, Builds `v6.8.3` `Props/Directory.Packages.props` selected .NET SDK packages `1.19.1`, CLI `1.19.1` and runtime `1.19.2`. This intake recorded version agreement in the embedded catalogs of released `Hexalith.Builds.Module.Cli` packages `6.6.2` (Platform proposal), `6.7.0` (then pinned in Platform), `6.8.3` and `6.8.4`. The 6.8.4 observation has no retained package or catalog hash in this intake. EventStore's tool manifest then pinned Builds `6.3.1`, whose released catalog selects SDK and CLI `1.19.1` with runtime `1.19.1`. [Offline readback and 6.8.5 adoption](#builds-adoption-and-toolchain-readback--2026-11-26) · [Published Builds tool](https://www.nuget.org/packages/Hexalith.Builds.Module.Cli/6.8.4)

## 1.19.2 execution-profile preparation — 2026-11-26

Platform 4.17 accepted the D5 handoff for preparation at
`4da1edf34b2e08ef4e7a383983be3bc151983029`. The Story 8.7 working-copy
prerequisite review supplies the downstream scope. EventStore prepared the exact
Dapr runtime/control plane and components-contrib `1.19.2`, CLI and .NET SDK
`1.19.1` comparison profile. **Hosted execution admission remains blocked.**
Story 3.21 and Story 8.7 remain in progress. [Platform 4.17 intake decision](https://github.com/Hexalith/Hexalith.Platform/blob/4da1edf34b2e08ef4e7a383983be3bc151983029/docs/implementation/story-4-17-next-candidate-intake.md#dapr-1192-candidate-intake--2026-11-26) · [Story 8.7 prerequisite review](../../epic-domains-can-opt-into-portable-payload-protection-post-mvp/tickets/story-server-persistence-and-snapshot-integration-plan.md#prerequisite-review--2026-11-26)

### Handoff to Platform 4.17

| Binding | Exact preparation identity |
| --- | --- |
| EventStore source | `6f0bb8eb433d483dd03b36557a6224e3990871f4`, based on `82c9d21dc26081a49e453c3c2cd792b3f6b1dbd2` |
| 1.19.2 intake lock SHA-256 | `c6d02b1f73a733a5bae6c23789ea99138579b3c7c797ff80dc738a72c0ec8d21` |
| Versioned execution profile SHA-256 | `e44e0cc3e67ad6a769d64bd19d325728eb8cf2e695d8f8a503111c0c41579d00` |
| Exact Platform comparison configuration SHA-256 | `b8601e3a6d4e8460d039573ca2f7e1728e52aa67e61fc0710d74cab5d072580b` |
| Effective component template SHA-256 | RabbitMQ `c5ffe100825ceb25fe10b1b1192dab2e150b9c88b2a3450f612168b4b95d90cf`, Kafka `e8e494157c2f9eaa84ca3bc383872bf1354fde9a7d301901a3069e40466565c6`, Subscription source `55981fed2d78738ae730a9a1845a5070b415e4fe46b2cc43534357b8306ac971` |

The versioned profile's 64 `inputs` bind every intake input, the retained lock,
the comparison configuration and the installer, capture tools, verifier, helpers
and executable test sources by SHA-256. The offline entry points are
`tools/install-dapr-qualification-tools.py --profile … --validate-only` and
`tools/qualify-dapr-brokers.py --profile … --platform-config … --validate-only`.
The latter measures profile, configuration and rendered component hashes. The
prepare-only profile refuses live capture before packet creation. Schema 3
verification requires the exact independent configuration and reuses the
candidate receipt, diagnostics, private-material and cleanup guards. Historical
profiles and predicates retain their exact bytes and interpretation. The current
profile binds the original 24-vector denominator and records production
eligibility `false` and broker selection `null`. [Intake lock](../../../../../deploy/dapr/qualification/runtime-lock-1.19.2.json) · [Execution profile and source inventory](../../../../../deploy/dapr/qualification/runtime-lock-1.19.2-platform-config-v1.json) · [Platform comparison input](../../../../../deploy/dapr/qualification/platform-candidate-02.json)

### Evidence required to resume

| Owner | Required evidence and resumption condition |
| --- | --- |
| RabbitMQ component maintainers and EventStore 3.21, pressure | The retained 1.19.2 release provenance shows [#4748](https://github.com/dapr/components-contrib/pull/4748) backport `ac89e0966ca5d9ff4dce4ae2ef0045c33e2660ee` in components-contrib `ab395ab88023febfb824de46d474c6d299e74fb1`. Dapr `66efc169ba72dca18ab73394c98381d68cda88f0` embeds that version. The backport makes the confirmation helper return an error on NACK. Resume pressure requalification when an official supported Dapr build embeds the [#4767](https://github.com/dapr/components-contrib/pull/4767) remedy and carries that error through public publish, retry, reconnect and cancellation. Require an effective exact-queue `reject-publish` / `max-length: 4` policy and a command-bound Dapr `ErrorInfo` on `qualification.backpressure` containing `did not receive confirmation of publishing`. Use the 5 s pressure timeout, separate paused-broker 599 cancellation within 10 s, and exact-ID recovery/readback within 10 s with zero acknowledged loss. Candidate-02 had three acknowledged IDs missing. |
| RabbitMQ component maintainers and EventStore 3.21, rotation and missing binding | The retained readbacks record both PRs open and unmerged, #4767 at `96c3259b7c12a476edd208848153d3cf72a8c4f0` and [#4768](https://github.com/dapr/components-contrib/pull/4768) at `c6ba13793f181461afb3c74c9300f5876879861f`, stacked on #4767. Resume when an official supported Dapr release embeds the reviewed publish-error/reconnect behavior and correlated mandatory returns, with exact embedded revision, binary and image provenance. Rotation needs the stale-generation Dapr denial `Exception (403)…ACCESS_REFUSED` through retry/reconnect. Missing binding needs physical absence before and after, one effect on the bound control, and a broker return correlated with the unbound publish before successful confirmation can be reported, with HTTP 400–598. Freeze the supported mandatory-publish setting and resulting bytes if the remedy requires it. Candidate-02 observed 599 for rotation and 204 for the unbound publish. [Work packages and retained submission](../../../../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md#rabbitmq-package-b-submission-reconciliation--2026-11-15) |
| EventStore 3.21 and Kafka maintainers, Produce pressure | Resume design when supported stock Kafka can return Produce error 89 (`THROTTLING_QUOTA_EXCEEDED`) for a publication to the existing `qualification.backpressure` topic. Bind the applied fault and command receipts to the exact broker, topic/partition and Produce request/response. The same Dapr publish command and message ID must carry `ErrorInfo` with `kafka server: The throttling quota has been exceeded`. Qualify the replacement fault receipt in the verifier, keep the 12 s pressure timeout, distinct paused-broker 599 within 10 s, and 10 s recovery/readback with exact IDs and zero acknowledged loss. Kafka 4.3.1 byte-rate throttling and administrative mutation quota do not supply this Produce rejection. Candidate-02 recorded zero acknowledged loss and no attributable rejection. Any predicate change requires a separate owner decision. [Kafka source investigation](../../../../../docs/implementation/story-3-21-kafka-bounded-investigation.md#pressure-bounded-review-completed-replacement-implementation-stopped) |
| EventStore 3.21 with Platform 4.17, Kafka rotation | Resume design when a supported witness on the **same live old publisher** proves completion of every earlier invocation, including Dapr timeout-detached retries, queued messages, retry batches and outstanding or uncertain broker requests, or when an independently accepted discriminator attributes each Produce request to its HTTP input despite overlapping work. Use the actual publisher lifetime, including any earlier recovery replacement. The comparison uses a 3 s Dapr outbound timeout, two retries spaced 200 ms apart, and Sarama 1.60.0 in the retained runtime module declaration. In the exclusive construction, admit only the stale input during the interval and enumerate its complete Produce request set across Dapr/Sarama retries, batches and reconnections. Bind the old process start/PID, endpoint, loaded public credential fingerprint and socket/forwarder mapping to the serving broker's authenticated principal, Produce connection/correlation IDs and serving deny ACL at decision time. Join the authorization and response to the exact stale ID, then reconcile persisted readback. Keep the 5 s stale timeout, attributable HTTP 400–598 with `kafka server: The client is not authorized to access this topic`, controlled restart, one new-generation effect and zero stale effects within 3 s. Sequential calls, later success, fixed waits, shared client ID, logger volume and readback alone leave earlier work or attribution unresolved. The cold old-generation control stays separate. Candidate-02's Kafka rotation PASS leaves the historical failure unadjudicated. [Controlled association](https://github.com/Hexalith/Hexalith.Platform/blob/4da1edf34b2e08ef4e7a383983be3bc151983029/docs/implementation/story-4-17-kafka-controlled-association.md) · [Rotation feasibility](https://github.com/Hexalith/Hexalith.Platform/blob/4da1edf34b2e08ef4e7a383983be3bc151983029/docs/implementation/story-4-17-kafka-rotation-observation-feasibility.md) |
| Hexalith.Builds with EventStore 3.21 and the CiCd pin owner | The requested EventStore 6.8.5 bump is applied to the working tree. Source catalog and SDK readback passed offline. Restore the released tool package and bind the pins and readbacks to the immutable execution revision. [Pin decision, offline observations and resumption conditions](#builds-adoption-and-toolchain-readback--2026-11-26) |
| EventStore 3.21, Platform 4.17 and the execution owner | Once supported fixes, Kafka witnesses and Builds readback are accepted, EventStore binds the final supported source, profile, inputs and hashes. Re-intake any changed tuple or configuration. Platform freezes an immutable clean dispatch revision, EventStore gitlink, workflow/actions, rendered inputs, guarded hosted allocation and evidence/cleanup receipts. The allocated worker supplies the actual CLI hash and version receipts and joins the launched image IDs to the locked child manifests. Resume with separate owner approval of one exact Kafka-only attempt covering all 12 Kafka vectors. The linked intake records the historical 24-vector comparison. A retry or rerun needs a new decision. [Platform attempt and approval requirements](https://github.com/Hexalith/Hexalith.Platform/blob/4da1edf34b2e08ef4e7a383983be3bc151983029/docs/implementation/story-4-17-next-candidate-intake.md#hosted-attempt-and-evidence-requirements) |
| Deployment and Platform custody owners, selection and production | Resume selection after full technical PASS, same-inventory 4.5/4.9/4.16/4.17/4.22 evidence, composed workload and target Kubernetes rehearsal, restore, passing exact-candidate qualification CI and explicit maintainer PR approval and merge under adopted AD-26, and accepted 5.7/3.19 bindings. Target custody also needs the approved workload and provisioner identities/RBAC, encrypted immutable versioned Secrets, backup/restore, rotation, retained-version reads and old-key retirement from 8.7. [8.7 target custody prerequisites](../../epic-domains-can-opt-into-portable-payload-protection-post-mvp/tickets/story-server-persistence-and-snapshot-integration-plan.md#prerequisite-review--2026-11-26) |
| EventStore 4.16 and the Architecture owner, protected writes | AC1 remains unresolved and protected-actor writes stay ineligible. Resume only after the mandatory append/write-once capability is owner-approved and reproved against the exact composed runtime and storage subject. [1.19.2 capability screen](../../epic-operators-can-trust-command-and-event-integrity/tickets/story-append-write-once-conformance-through-enforced-envelope-plan.md#capability-recheck--1192-tuple-2026-11-25) |
| EventStore 8.11 and approval owners, G5 | Resume G5 at the exact provider package or source revision after the Server, packaged-consumer, Parties parity and rollback packet is complete. EventStore, Security, Release, Operations, the Parties maintainer and Test/Vector review must authenticate approval of the same packet hash at least 24 hours after the last authored change. Parties 8.7 and DW-97 remain blocked/open. [Story 8.11 acceptance](../../../archive-v6/epics.md#story-811-g5-evidence-and-approval-closure) |

## Builds adoption and toolchain readback — 2026-11-26

### 6.8.5 adoption for Platform 4.17

The follow-up request to bump Builds to `6.8.5` was applied to both
EventStore's `.config/dotnet-tools.json` and its Builds submodule checkout at
`deccbc3bcf4ed687ecf4d556ebe356fe57148777` (`v6.8.5`). The combined change is
in the EventStore working tree. Platform's intake identifies 6.8.4, so bind the
6.8.5 exact EventStore inputs when Platform freezes its successor dispatch.
[EventStore tool manifest](../../../../../.config/dotnet-tools.json) · [Builds 6.8.5 source](https://github.com/Hexalith/Hexalith.Builds/tree/deccbc3bcf4ed687ecf4d556ebe356fe57148777)

| 6.8.5 check | Exact result |
| --- | --- |
| Source catalog | `Props/Directory.Packages.props` SHA-256 `77d8a4433beb9e986308a7aa1b15511028ef39dc0056580d3b7399ca61374d0b`. The generated catalog SHA-256 is `14b5c73d1a666966ceb1931255c9b8f5cf6c38995b0a9dee59490c8cb133fb39`. It selects Dapr runtime `1.19.2`, CLI and SDK `1.19.1`. Its selected archive checksums agree with the 1.19.2 profile. The retained chart, control-plane images and components-contrib `1.19.2` provenance still bind the same tuple. |
| Clean solution restore | Archived EventStore `ed66aef9516a3426a2a66e95c343be2a0d6284dd` with the bumped manifest and exact 6.8.5 source props. The Release restore produced 71 successful project asset files. All six Dapr SDK package IDs, versions, nupkg SHA-256 and NuGet content hashes match the [inventory below](#684-comparison-and-baseline-readback). The graph includes `Hexalith.Commons.UniqueIds` `3.0.4` and a separate transitive `2.13.0`, plus `Hexalith.Tenants.Contracts` and `Hexalith.Tenants.Server` `8.1.0`. |
| Released tool restore | `dotnet tool restore --tool-manifest .config/dotnet-tools.json --configfile "$TMPDIR/NuGet.Config"` exited `1` with “Version 6.8.5 of package hexalith.builds.module.cli is not found in NuGet feeds” against the retained local feed. Released nupkg and embedded catalog hashes remain open. |

### 6.8.4 comparison and baseline readback

The earlier Builds 6.8.4 source catalog at
`a6abb7908ec38dcb3fbd99d69e7ed29ae25794d2` matches the approved tuple. The
local approval record covers non-promoting D5 intake, and the Platform decision
covers preparation. The retained EventStore, Platform and CiCd records checked
for this handoff did not establish exact EventStore pin approval. The CiCd 6.8.4 render
`6057574ae95bb32094edea8da9f21ba75d2caf3b` covered other modules. The earlier
EventStore handoff `06f95262f9f5e8c696581aadaff206b869aa7b8b` pinned
`Hexalith.Builds.Module.Cli` `6.3.1` and Builds gitlink
`62876129eaa035e78bd0324419231f07d43a07b8` (`v6.8.3`). [D5 approval](../../../sprint-change-proposal-2026-11-25.md#71-approval-record) · [Platform intake](https://github.com/Hexalith/Hexalith.Platform/blob/4da1edf34b2e08ef4e7a383983be3bc151983029/docs/implementation/story-4-17-next-candidate-intake.md#dapr-1192-candidate-intake--2026-11-26) · [CiCd render](https://github.com/Hexalith/Hexalith.CiCd/commit/6057574ae95bb32094edea8da9f21ba75d2caf3b)

| Offline observation | Version and content identity |
| --- | --- |
| Builds 6.8.4 candidate source | `Props/Directory.Packages.props` SHA-256 `c46b4778a99a667387ea0b0059517141d9c43bf179c0b3651d9269fac993f094`. The pinned generator emitted runtime `1.19.2`, CLI `1.19.1` and SDK `1.19.1`. Generated catalog SHA-256 `729579888ce9ad5867bbb56468f25c52b2c107ffe0c8e4055df979f42897d908` is a source-derived identity. |
| Runtime and control-plane target | Dapr runtime and chart/app `1.19.2` at `66efc169ba72dca18ab73394c98381d68cda88f0`. The retained runtime `go.mod` selects components-contrib `v1.19.2`. Platform's release record binds it to `ab395ab88023febfb824de46d474c6d299e74fb1` and module checksum `h1:kYC84yK7I7ZiB/ibjBhHuAClsoJAHedqdxTqpKr4s5A=`. The chart and all six Dapr image indexes and Linux amd64 children agree with Platform 4.5. The Builds archive checksums for `daprd`, `dapr`, placement and scheduler agree with the profile. [Profile](../../../../../deploy/dapr/qualification/runtime-lock-1.19.2-platform-config-v1.json) · [Platform chart and image identities](https://github.com/Hexalith/Hexalith.Platform/blob/4da1edf34b2e08ef4e7a383983be3bc151983029/eng/helm-qualification/dapr-1.19.2.json) |
| Baseline tool package | The cached `Hexalith.Builds.Module.Cli` `6.3.1` nupkg SHA-256 is `4b1d581567d9dfa3a97c22fc537ad723beb5d54de9324dbf2b989254c0bfacc1`. Its embedded catalog SHA-256 is `0ff3a2ebff2055c9c8e40befe09548afe24067c6b79592b2ae24195fa818aa6b` and selects runtime, CLI and SDK `1.19.1`. |
| Local Linux amd64 executables | `/usr/local/bin/dapr --version` reported CLI `1.19.1`, with SHA-256 `b651f5fcfe0b261ca6b26058dde31927efc8e17b12267d6743bdbeddca09bafd` matching the profile. `~/.dapr/bin/daprd --version` reported `1.19.1`, SHA-256 `b1ece5da76674bf6e15126aeb019fa58e444b5b8edf4d0ac59e32df895ae8fd2`. The profile requires `1.19.2`, SHA-256 `96d2a0aeaafc8993ed41151e184e2b1c67dc03fc21c9ba561c92e34cb5696596`. |

A clean Release restore of EventStore handoff
`06f95262f9f5e8c696581aadaff206b869aa7b8b` with its existing Builds gitlink
produced 71 successful project asset files. The exact resolved Dapr SDK
inventory for that baseline follows. Each restored archive matched its local
feed bytes by SHA-256. The last column records the NuGet `sha512` field from
`project.assets.json` in Base64.

| Resolved package | Version | nupkg SHA-256 | NuGet assets SHA-512 |
| --- | --- | --- | --- |
| `Dapr.Actors` | `1.19.1` | `6f3937a833e0161055275192260c80e94b91f0b7c6dfb25d175b1e6f22ece346` | `/0KNi2ZW2WpDMudvK/9UUenJwYfgRR5VqBBsdpjNpgT2P2hH8p80zCFEsM7vCltpaNJ9hKP4382CNmq40rPhAQ==` |
| `Dapr.Actors.AspNetCore` | `1.19.1` | `4e14a8e466d6582d8517973be7f818af395ab23fe38e557fa55db4b2c0ce27da` | `Aw3FmhhfducbxHY/j7Kc1UAWX/ASKHXhe1c1P1XON3fu4CR4PcVsZivoT1gjQQIkhrEbUrU4DicBG1A8S1taPw==` |
| `Dapr.AspNetCore` | `1.19.1` | `0e9d0cf08c135607fb357bf4ecd6ad03e8a5631ec40a719a7203e7c6d88c8ce1` | `csjXmpcHZAy7dxgualJF8gOyg7E0Jq93R6s/wYdgN7crLhiegW/ieqZD7oNeZLnAcrJGzKtMh5C2ZTXXg48exw==` |
| `Dapr.Client` | `1.19.1` | `42fd221df9de3b680c95cc3bfd6a891c360301f15cef7b81ffa4d3a682f83837` | `BKlO8CdoNm8AnlHV03V46a99kKEy2yPM+g4fG0yyZLJda0vrzJER+eiGpSwePTGiYksTQr8Q7KEsdnJ+TKbLpQ==` |
| `Dapr.Common` (transitive) | `1.19.1` | `024e644ad8a5f677dec87665002d6af3d7c7bef3827a27f333bce1a94ee23a20` | `WUwB4KQH6PGRLD4JMsWnyQSFbgLIxCAX2Q9schp6zMJVP0TnofsRUGRbySNq93xOSHOmOhAKSsghkULc/BQ4Eg==` |
| `Dapr.Protos` (transitive) | `1.19.1` | `29a48e7ebb71ceb9692cfa8484c30670f02e4653404c89a460e1867e51f8c717` | `9k/o+DcnPKRSmBam3karEUQGn5Wrf8GL5ikYyOyCdT+bftqwQJPHTmI6QsnK+6AEeghLKFETrorNPt2L/xSv5w==` |

### Open gates for the 6.8.5 handoff

| Open gate and owner | Resumption condition |
| --- | --- |
| Immutable adoption revision — EventStore 3.21 and Platform 4.17 | Carry forward the approved 6.8.5 manifest and gitlink, then read both back from the clean EventStore revision selected for dispatch. Reconcile the final Platform toolchain pins against that revision. |
| Published 6.8.5 package and embedded catalog — Hexalith.Builds and EventStore 3.21 | Supply authenticated released nupkg bytes and provenance linking the package to the Builds revision. Restore the version pinned by EventStore, record package ID, version, source and content hashes, and hash the embedded `platform-version-catalog.json` from the restored assembly. Check its selections against the D5 tuple and the source result above. |
| Dapr toolchain preflight — EventStore 3.21 and Platform 4.17 execution owner | Before requesting dispatch approval, make the approved archives available offline and verify archive hashes and executable versions/SHA-256 for `dapr` and `daprd` from the exact subject. Bind the runtime binary's embedded contrib module and expected control-plane executable/image identities to the locked manifests. |
| Loaded toolchain — Platform 4.17 execution owner | After separately approved dispatch, read the actual CLI version and hash on the allocated worker and join the loaded runtime and control-plane executable/image identities to the locked Linux amd64 children before the vectors can earn qualification credit. |
| Dapr SDK graph on the execution revision — EventStore 3.21 with Hexalith.Builds | Repeat the successful clean restore on the immutable execution revision and bind the resolved `Dapr.*` IDs, versions and content hashes, including transitive `Dapr.Protos`, to that revision. |

**Hosted admission stays blocked.** Before requesting dispatch approval,
bind the Builds adoption and complete preflight readback, obtain supported RabbitMQ
delivery for pressure, rotation and missing binding, and satisfy both Kafka
witnesses (attributable Produce pressure rejection and stale-publisher rotation).
Then bind and verify a capture-enabled successor profile offline and obtain
separate approval of the frozen one-attempt dispatch. The allocated worker's
loaded toolchain readback is an execution guard. Candidate-02 remains
**technical FAIL with 20/24 vectors passed**. Broker selection, production
eligibility, target custody and G5 remain pending.

## Offline toolchain verification and revision reconciliation — 2026-12-01

Reconciled Story 3.21 against Platform `e1be7961807b90743f46f5cb88c44540e200e258`
and its latest approved Story 4.17 handoff:
[hosted admission recheck](../../../../../references/Hexalith.Platform/docs/implementation/story-4-17-next-candidate-intake.md#1192-hosted-admission-recheck--2026-11-26),
[Kafka-only successor](../../../../../references/Hexalith.Platform/docs/implementation/story-4-17-next-candidate-intake.md#kafka-only-successor--2026-11-26),
[AD-26 reconciliation](../../../../../references/Hexalith.Platform/docs/implementation/story-4-17-next-candidate-intake.md#pre-ratification-candidate-inputs-and-ad-26-reconciliation--2026-11-29)
and [Story 4.5 Dapr 1.19.2 candidate lock](../../../../../references/Hexalith.Platform/eng/helm-qualification/dapr-1.19.2.json).
This run is strictly offline; no hosted execution, production change, Git mutation,
dependency refresh or G5 action occurred. Uncommitted Story 2.18 workspace edits
were preserved untouched.

### Exact revision and Builds reconciliation

| Subject | Revision | `.config/dotnet-tools.json` CLI pin | `references/Hexalith.Builds` gitlink | Alignment |
| --- | --- | --- | --- | --- |
| EventStore 2026-11-26 Platform 4.17 recheck | `3575d76428187dd979cfa9d9d1e145c99709c156` | `6.8.5` (`1e1cc3759efa85ca78ed30b2dea2da9def15445c87e5967869ded2a53a7b091b`) | `deccbc3bcf4ed687ecf4d556ebe356fe57148777` (`v6.8.5`) | Aligned |
| EventStore pinned by Platform `HEAD` (`eng/current-tuple-source.json`) | `b100b81c756c257dd3b58fe21a465890323d1680` | `6.8.5` (`1e1cc3759efa85ca78ed30b2dea2da9def15445c87e5967869ded2a53a7b091b`) | `e66d782a769ac98afca6ee347171de2df1137198` (`v6.11.3`) | Manifest/gitlink mismatch |
| EventStore `HEAD` (clean commit; dirty tree has Story 2.18) | `d5392257b846d3a8dc34c661552c0d976efa526f` | `6.8.5` (`1e1cc3759efa85ca78ed30b2dea2da9def15445c87e5967869ded2a53a7b091b`) | `6d560cb3726c95ce3d2a574cb2bf692d8dda6223` (`v6.12.2-3-g6d560cb3`) | Manifest/gitlink mismatch; untagged Builds commit |
| Platform `HEAD` | `e1be7961807b90743f46f5cb88c44540e200e258` | `6.11.2` (`e653b1e9687a7ebd7c0493b933b1dc196b2fa8c71a1560c24c534fd369d90285`) | `f7e99f15ad917e8de527400058f05f4f963ded51` (`v6.11.2`) | Aligned in Platform; differs from EventStore |

All inspected Builds revisions (`v6.8.5`, `v6.11.2`, `v6.11.3`, `v6.12.1`,
`v6.12.2` and `6d560cb3`) select the exact approved Dapr toolchain tuple:
runtime `1.19.2`, CLI `1.19.1` and .NET SDK `1.19.1`, with matching Linux `amd64`
archive digests in `Props/dapr-toolchain-sha256.json`. No immutable Kafka-only
qualification EventStore revision exists yet.

### Offline verification results

| Check | Exact offline result | Status |
| --- | --- | --- |
| Builds `6.8.5` tool restore & embedded catalog | Isolated offline `dotnet tool restore` from local flat feed (`--no-http-cache --disable-parallel`) succeeded. `hexalith-module --version` = `6.8.5+deccbc3bcf4ed687ecf4d556ebe356fe57148777`; `.nuspec` repository `commit=deccbc3bcf4ed687ecf4d556ebe356fe57148777`. Restored `hexalith.builds.module.cli.6.8.5.nupkg` SHA-256 `a1cd19f0e1390011d20712a2731fbd1620db58bf203bf6d978188af2b04f06da` and `Hexalith.Builds.Tooling.dll` SHA-256 `421e3755833f5da5aa9cc2140d976f53f532e12c4b54977b53d57e0f93e01a77` match Platform 4.17's 2026-11-26 release readback. Embedded `platform-version-catalog.json` SHA-256 `14b5c73d1a666966ceb1931255c9b8f5cf6c38995b0a9dee59490c8cb133fb39` matches the source-generated `v6.8.5` catalog and selects runtime `1.19.2`, CLI `1.19.1` and SDK `1.19.1`. Cross-checked cached `6.11.2` (`53921869…` / `4daac74d…`) and `6.11.3` (`113bffe3…` / `313cf651…`) embedded catalogs (`dc7f2b5a06544999306282ffe1d366d87125b726b0415b2740ab45c39cd97ce9`) and `6.12.1` (`ccb45ac1…` / `b688740d…`, catalog `f1a584468fba80b3880277cd5aaeec60389ff989c66caf52ad76b6bb95dec03c`); all match their source-generated catalogs and select Dapr `1.19.2`/`1.19.1`/`1.19.1`. | PASS (package & catalog); offline release publication file missing (below) |
| Prepared 1.19.2 profile & Platform 4.5 parity | `runtime-lock-1.19.2-platform-config-v1.json` (`e44e0cc3e67ad6a769d64bd19d325728eb8cf2e695d8f8a503111c0c41579d00`) and `platform-candidate-02.json` (`b8601e3a6d4e8460d039573ca2f7e1728e52aa67e61fc0710d74cab5d072580b`, byte-identical to Platform's copy) passed installer and producer `--validate-only` across archived `3575d764`, `b100b81c`, `d5392257` and the working tree (64 locked inputs, 24 vectors, `captureAdmission: blocked`). Live capture exited `1` with `Dapr 1.19.2 capture admission is blocked` and created no packet. Runtime (`1.19.2`, `66efc169…`), `components-contrib` (`1.19.2`, `ab395ab8…`) and all six Dapr image index + Linux `amd64` digests match Platform `eng/helm-qualification/dapr-1.19.2.json`. All four Python qualification suites passed: **165/165**. | PASS (preparation lock; two-broker prepare-only) |
| Local Linux `amd64` Dapr binaries | `/usr/local/bin/dapr` reports `1.19.1`, SHA-256 `b651f5fcfe0b261ca6b26058dde31927efc8e17b12267d6743bdbeddca09bafd` (**MATCH**). `~/.dapr/bin/daprd` reports `1.19.1`, SHA-256 `b1ece5da76674bf6e15126aeb019fa58e444b5b8edf4d0ac59e32df895ae8fd2` (**MISMATCH** — profile requires `1.19.2`, SHA-256 `96d2a0aeaafc8993ed41151e184e2b1c67dc03fc21c9ba561c92e34cb5696596`). Neither official Linux `amd64` archive (`daprd_linux_amd64.tar.gz` `a5ab822a…`, `dapr_linux_amd64.tar.gz` `6e9a339d…`) is staged locally for offline extraction. | CLI PASS; `daprd` MISMATCH / archive missing |
| Resolved Dapr SDK package hashes | Clean offline Release `dotnet restore Hexalith.EventStore.slnx` (SDK `11.0.100`, empty `NUGET_PACKAGES`, flat local feed of 2,340 cached canonical `.nupkg`s) produced **72** `project.assets.json` files on both `b100b81c` (+ Builds `v6.11.3`) and `d5392257` (+ Builds `6d560cb3`). All six resolved `Dapr.*` packages (`Dapr.Actors`, `Dapr.Actors.AspNetCore`, `Dapr.AspNetCore`, `Dapr.Client`, transitive `Dapr.Common`, transitive `Dapr.Protos`) resolved at `1.19.1`, and every archive SHA-256 and `project.assets.json` `sha512` (independently verified with `NuGet.Packaging.PackageArchiveReader.GetContentHash`) matched the [retained 1.19.1 SDK inventory](#684-comparison-and-baseline-readback). | PASS (both revisions) |

### Missing inputs and owning teams

This table records the initial readback. The [Kafka Phase A handoff](#kafka-phase-a-handoff-to-platform-417--2026-12-01)
records the current inputs and remaining owners.

| Missing artifact / input | Owning team | Why required |
| --- | --- | --- |
| Offline-retained authenticated `hexalith-package-publication.v1.json` for the selected tagged Builds release (`v6.8.5` SHA-256 `58bad306…`, or the reconciled target release) plus aligned `.config/dotnet-tools.json` and `references/Hexalith.Builds` gitlink on one immutable EventStore qualification commit | **Hexalith.Builds** (release tag & publication provenance), **Hexalith.CiCd** (shared Builds pin sync), **EventStore 3.21** & **Platform 4.17** (frozen qualification revision alignment) | Local `/tmp/hexalith-package-publication.v1.json` (`d007b6dd…`) is for `v6.12.2` (`9ebef318…`), whose `.nupkg` is not cached offline; EventStore `b100b81c` mixes `6.8.5`/`v6.11.3`, EventStore `HEAD` mixes `6.8.5`/untagged `6d560cb3`, and Platform pins `v6.11.2`. |
| Offline-staged official Linux `amd64` Dapr archives (`daprd_linux_amd64.tar.gz` `v1.19.2` `a5ab822a…`, `dapr_linux_amd64.tar.gz` `v1.19.1` `6e9a339d…`) and verified `daprd` `1.19.2` binary (`96d2a0ae…`) | **Platform 4.17 execution owner / Hexalith.Builds** (archive staging & worker measurement) and **EventStore 3.21** (if offline archive-dir support is added to `tools/install-dapr-qualification-tools.py`) | Local `~/.dapr/bin/daprd` is still `1.19.1` (`b1ece5da…`) and the installer currently downloads only over HTTPS. |
| Supported Kafka Produce error 89 pressure fault, stale-publisher rotation attribution witness, and a versioned Kafka-only 12-vector execution profile (`deploy/dapr/qualification/<kafka-profile>.json`) + independent verifier | **EventStore 3.21** (Kafka pressure/rotation inputs & versioned Kafka-only profile/verifier) with **Platform 4.17** (hash-bound Kafka-only configuration JSON & frozen dispatch) | The current `runtime-lock-1.19.2-platform-config-v1.json` is two-broker prepare-only and refuses live capture; AD-26 Phase A requires an offline-verified 12-vector Kafka-only profile before requesting hosted dispatch approval. |

Hosted execution, Kubernetes/staging rehearsal, production changes, Story 4.16
capability proof, AD-26 PR/CI/maintainer promotion and Story 8.11 G5 approval
retain all existing gates. Candidate-02 remains **20/24 PASS, technical FAIL**,
broker selection `null`, production eligibility `FAIL`, and Story 3.21
`in-progress`.

## Kafka Phase A handoff to Platform 4.17 — 2026-12-01

EventStore's Kafka-only profile and verifier are ready for offline intake. The
profile was introduced at `bc2028c139bb639c1f79c96de63a55ab961928f7` and is
present with Builds `v6.12.2` at EventStore revision
`3002da876a4c57d9f5a81aadf99042a7f5fe9af7`. The lock SHA-256 is
`b7d623c28462732159b685663f61c5a815858a41ad0f0201c17be34f15fa7ab0`.
It binds 61 inputs and 12 Kafka vectors with `diagnosticVersion: 2` and
the approved A1 and B1-lean predicates. Platform's Story 4.5 lock at
`e1be7961807b90743f46f5cb88c44540e200e258` matches the EventStore lock's Dapr
runtime source, embedded component revision, Helm chart hash and all six Dapr
image indexes and Linux `amd64` child digests. [Kafka-only profile](../../../../../deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json) · [Platform Helm lock](../../../../../references/Hexalith.Platform/eng/helm-qualification/dapr-1.19.2.json)

| Owner | Pending input or decision |
| --- | --- |
| Platform 4.17 | The Platform working-tree workflow and schema-1 Kafka configuration now target this `diagnosticVersion: 2` profile. The configuration SHA-256 is `f715a06e23a79d43f6819bf65d11a68703a03ea0ca75befcb9b99573d32b7fca`. The guard requires the Platform EventStore gitlink to match the workflow's EventStore `d8f53d92d44596fe1648b54817a291f51ccb5826` pin, where the profile and Builds `v6.12.2` are committed. The Platform baseline still has EventStore `b100b81c756c257dd3b58fe21a465890323d1680` and Builds `f7e99f15ad917e8de527400058f05f4f963ded51`. Platform must align those inputs and freeze the dispatch revision. |
| Platform 4.17 / Builds | Stage and measure the locked Dapr Linux `amd64` archives and binaries on the allocated worker. Static inspection of the pinned Kafka image identifies `/opt/kafka/logs/kafka-authorizer.log` and its hourly segments as the audit source for the approved launch command. The run must capture the actual denial log from the loaded broker. |
| Hexalith.CiCd | Align `builds-version` to `v6.12.2`. The inspected revision `1a324ddd652828e6878066e93f8dae174370e51c` still declares `v6.12.1`. |
| Execution owner | The conversation user approved proceeding with one Kafka-only attempt using Dapr `1.19.2`. The approval awaits binding to Platform's committed dispatch revision with exclusive worker custody. The Phase A packet needs independent verification of all 12 vectors and unrelated-resource preservation. |

EventStore's [manual workflow](../../../../../.github/workflows/dapr-broker-qualification.yml)
validates the 1.19.2 Phase A profile offline. The Platform manual workflow owns
the live attempt. The archived prior manual workflow retains the bytes used by
both historical 1.19.1 locks. The separately governed nightly compatibility
fixtures retain their documented runtime matrix.

**Proposed Story 3.17 inventory row.** `pubsub.kafka/v1` on the Dapr
`1.19.2` / Kafka `4.3.1` Phase A candidate requires durable delivery and
quarantine, isolated topic and secret access, attributable rejection and
rotation, and persisted exact-ID recovery. The disposition is **unqualified**
pending independently verified Phase A evidence and Platform rehearsal.
EventStore 3.21 evaluates application assertions and Platform 4.17 owns
execution. Re-evaluate the row when the loaded tuple or configuration changes.

**Proposed Story 5.9 documentation update.** Use the [qualification guide](../../../../../deploy/dapr/qualification/README.md#kafka-only-phase-a-profile-runtime-lock-1192-kafka-only-v1json)
for offline Phase A input validation and the approved pressure and rotation
predicates. Keep the 24-vector comparison and its 20/24 technical FAIL as
historical results. Describe the Kafka-only hosted run as pending and defer
cold-certificate revocation proof to Phase B.

## Kafka Phase A Hosted Attempt 1 Reconciliation & Option A (v2) — 2026-12-01

Platform `4ae73c1e315e958f9e01c393ec947542d668ffb6` executed the single approved
Hosted Attempt 1 ([Run 46678385439](https://github.com/Hexalith/Hexalith.Platform/actions/runs/46678385439),
tag `qualification/kafka-phase-a/attempt-1-78dbcb81`, dispatch commit
`78dbcb81ab2643e3d2a3a7006744029eabcefc8b`, EventStore
`d8f53d92d44596fe1648b54817a291f51ccb5826`, profile
`runtime-lock-1.19.2-kafka-only-v1.json` SHA-256 `b7d623c2…`, config
`story-4-17-kafka-phase-a.json` SHA-256 `f715a06e…`, artifact
`15504377499` ZIP SHA-256 `957c934e…`). The single approved attempt is consumed:

- **Integrity, cleanup & authority (`0/1/1`):** Integrity **PASS** (exit `0`,
  independently reproduced locally with identical stdout SHA-256 `d3271ceb…`);
  cleanup **COMPLETE & CREDITED** (`ownedResourcesRemaining: []`,
  `privateMaterialRemoved: true`, `unrelatedContainersUnchanged: true`);
  authority **EXPECTED REJECTION** (exit `1`, `productionEligibility: FAIL`,
  `selectedBroker: null`).
- **Technical qualification:** **FAIL — 10/12 PASS, 2/12 FAIL**
  (`kafka/secret-rotation`, `kafka/cancellation-backpressure`).
  - **Root cause 1 (`kafka/secret-rotation`):** Live `old_publisher` (PID
    `24298`, port `50129`) passed pre-rotation (`HTTP 204`, `0.0115s < 2.5s`,
    `1` effect), new-generation control passed (`HTTP 204`, `1` effect), stale
    publish returned `HTTP 500` in `0.408s` with exact `google.rpc.ErrorInfo`,
    `staleEffects: 0`, and `/opt/kafka/logs/kafka-authorizer.log` captured 3
    complete untruncated `StandardAuthorizerData` `DENY` lines. Primary source
    `apache/kafka@26b251a451ce941d3d7a55e6487bcb7f16b5ad48`
    (`StandardAuthorizerData.java:261`) emits lowercase `operation = WRITE`
    (confirmed verbatim in Attempt 1's log); `v1`'s `KAFKA_B1_DENY_AUDIT_PATTERN`
    matched Title-Case `Operation = Write`, setting `brokerAuditDenyMatched: false`.
  - **Root cause 2 (`kafka/cancellation-backpressure`):** `min.insync.replicas=2`
    was applied and verified active (`DYNAMIC_TOPIC_CONFIG:min.insync.replicas=2`),
    yet all 3 fault publishes returned `HTTP 204` (`acknowledgedLoss: 0`,
    paused-broker cancellation passed in `1.00s`). Primary source inspection
    disproved Platform's `acks=all` hypothesis: Dapr `components-contrib@ab395ab88023febfb824de46d474c6d299e74fb1`
    (`common/component/kafka/metadata.go:93,275-276,497-499`, `producer.go:64`,
    `clients.go:65`) already defaults to `sarama.WaitForAll` (`acks=-1`).
    Instead, Apache Kafka `4.3.1` (`26b251a451ce941d3d7a55e6487bcb7f16b5ad48`,
    `core/src/main/scala/kafka/cluster/Partition.scala:241-248,1230-1238`)
    enforces `effectiveMinIsr(leaderLog) = leaderLog.config.minInSyncReplicas.min(remoteReplicasMap.size + 1)`,
    which clamps `effectiveMinIsr` to `1` on any `replication.factor=1`
    single-broker topic (`1 < 1` is always `false`), making `NOT_ENOUGH_REPLICAS`
    mathematically unreachable on single-broker `RF=1`.

**Owner-approved Option A (`runtime-lock-1.19.2-kafka-only-v2.json`, `diagnosticVersion: 3`):**
The owner approved Option A to preserve the exact `A1` `NOT_ENOUGH_REPLICAS`
predicate unchanged and fix `operation = WRITE` in a new versioned lock while
keeping executed `v1` (`b7d623c2…`) and all historical locks byte-identical
(displaced `v1` inputs archived under
`deploy/dapr/qualification/public-identities/1.19.2-kafka-only-v1-inputs/`):

- **Profile:** [runtime-lock-1.19.2-kafka-only-v2.json](../../../../../deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json)
  (`profileId: "kafka-only-1.19.2-v2"`, `brokers: ["kafka"]`, `diagnosticVersion: 3`,
  61 locked inputs, SHA-256 `36c4c5b157e7931cba494ad2bf9b36b4b5a2ef2210d495aa58c1a435959c4265`),
  binding the exact same Dapr `1.19.2` runtime/components, `1.19.1` CLI/SDK,
  `apache/kafka:4.3.1`, and OpenBao `2.6.2` Linux `amd64` children.
- **2-broker KRaft fixture (`diagnosticVersion: 3`):** Owned disposable Docker
  network (`<run_id>-kafka-net`, mTLS SAN `DNS:localhost,DNS:kafka-1,DNS:kafka-2,IP:127.0.0.1`)
  running `broker-1` (`broker,controller`, `kafka-1`) and `broker-2` (`broker`,
  `kafka-2`), with `qualification.backpressure` created via `--replica-assignment 1:2`
  (`RF=2`, preferred leader `1`) and all other bound topics pinned to `--replica-assignment 1`
  (`RF=1` on `broker-1`), full rendered/sanitized properties for both nodes,
  dual host TCP forwarders, and verified container + owned network cleanup
  before `workspace-after.json`.
- **A1 pressure (`diagnosticVersion: 3`):** Applies `min.insync.replicas=2` +
  `--describe --all`, stops follower `broker-2` (`docker stop`), waits for
  `kafka-topics.sh --describe` `ReplicationFactor: 2` / `Replicas: 1,2` /
  `Isr: 1` (`effectiveMinIsr = min(2, 2) = 2 > 1`), runs 3 fault publishes
  requiring exact `"kafka server: Messages are rejected since there are fewer in-sync replicas than required"`,
  restarts follower + removes `min.insync.replicas` + verifies `--describe --all`
  restored + verifies `Isr: 1,2` recovered in `try/finally`, preserving 2 pre +
  2 post `204` controls (`acknowledgedLoss == 0`), `rejectedPersistedEffects == 0`,
  and paused-broker `599` cancellation (`<= 10s`).
- **B1-lean rotation (`diagnosticVersion: 3`):** Matches exact Apache Kafka
  `4.3.1` `StandardAuthorizerData` format (`operation = WRITE`) while preserving
  `v1`'s `diagnosticVersion: 2` (`Operation = Write`) replay semantics untouched.
- **Remaining external gates:** Phase B staging/Kubernetes rehearsal binding the
  same immutable Dapr `1.19.2` / Kafka `4.3.1` / Builds `v6.12.2` inputs,
  adopted AD-26 PR/CI/maintainer merge, Story 4.16 Path C1 proof, Story 7.22
  restore posture, and accepted Story 5.7/3.19 handoff bindings. Story 3.21
  remains `in-progress`, selected broker `null`, production eligibility `FAIL`,
  Candidate-02 `20/24` FAIL, and RabbitMQ deferred (DW-28).

## Kafka Phase A Hosted Attempt 2 Result (12/12 PASS) — 2026-12-01

Platform executed the owner-authorized Hosted Attempt 2 ([Run 46700491285](https://github.com/Hexalith/Hexalith.Platform/actions/runs/46700491285),
job `142832335572`, `5m11s`, `conclusion: success`, tag
`qualification/kafka-phase-a/attempt-2-f61055a6` at Platform
`f61055a69cdbfa49bd6653d873256c7b22de1bca`, EventStore
`d118c1f86b53b1bc723fcecb7107335b993f5951`, profile
`runtime-lock-1.19.2-kafka-only-v2.json` SHA-256 `36c4c5b1…`, config
`f715a06e…`, workflow `e52c6829…`, artifact `15515797311` `852,755` B ZIP
SHA-256 `a493bb4c1b1363b4ce6d1ca6fc200552ebb6ace656584db5fc9c822b9e6d29f8`):

- **Integrity, technical, cleanup & authority (`0/0/1`):** Integrity **PASS**
  (exit `0`, stdout SHA-256 `e618bbfc…`), Technical **PASS — 12/12** (exit `0`,
  `failedScenarios: []`, stdout SHA-256 `e618bbfc…`), Cleanup **COMPLETE &
  CREDITED** (`ownedResourcesRemaining: []`, `privateMaterialRemoved: true`,
  `unrelatedContainersUnchanged: true`), Authority **EXPECTED REJECTION**
  (exit `1`, stdout SHA-256 `a03a64c6…`, `productionEligibility: FAIL`,
  `selectedBroker: null`).
- **Independent local replay:** Isolated `git archive` of EventStore
  `d118c1f86b53b1bc723fcecb7107335b993f5951` + Platform `f61055a6` config
  reproduced exits `0/0/1` with byte-identical stdout SHA-256s and empty stderr.
- **Closed Attempt 1 failures:**
  - `kafka/cancellation-backpressure` **PASS**: `2` pre + `2` post `HTTP 204`
    (`acknowledgedLoss: 0`), `3/3` fault publishes rejected `HTTP 500` with
    exact `NOT_ENOUGH_REPLICAS` (`rejectedPersistedEffects: 0`,
    `negativeConfirmRejected: true`), all 8 `pressureFaultObservation` receipts
    verified (follower stop, ISR `2 -> 1`, follower restart, ISR `1 -> 1,2`),
    and paused-broker `599` cancellation in `1.002s <= 10s`.
  - `kafka/secret-rotation` **PASS**: pre-rotation `204`/`1` effect, new-gen
    `204`/`1` effect, stale publish `500`/`0` effects, `oldGenerationDenied: true`,
    `brokerAuditDenyMatched: true` (`authorizer-log-file`, `operation = WRITE`).
  - All 10 other Kafka vectors (`app-topic-scopes`, `broker-restart`,
    `crash-redelivery`, `durable-quarantine`, `failed-diversion`,
    `missing-bindings`, `missing-secret`, `retention-expiry`,
    `stable-id-deduplication`, `tls-negative`) **PASS**.
- **Phase A technical gate satisfied; non-authorizing boundary preserved:**
  Ready for Platform Phase B staging/Kubernetes rehearsal binding the same
  immutable inputs; Story 3.21 remains `in-progress` pending Phase B rehearsal,
  adopted AD-26 PR/CI/maintainer merge, Story 4.16 Path C1 proof, Story 7.22
  restore posture, and Story 5.7/3.19 handoffs.

## Phase B Rehearsal Intake & Refreshed Handoffs — 2026-12-01

EventStore now supplies an unlocked stdlib-only offline verifier for incoming
Platform Story 4.17 Phase B staging/Kubernetes rehearsal receipts
(`hexalith.eventstore.dapr-phase-b-rehearsal-receipt.v1`), keeping all 7 Phase A
`runtime-lock*.json` files, `platform-candidate-02.json`, `public-identities/*`,
and all 61 `v2`-locked files byte-identical with zero runtime dependency on
`references/` submodules:

- **Intake library & CLI:** [tools/dapr_phase_b_rehearsal.py](../../../../../tools/dapr_phase_b_rehearsal.py)
  and [tools/validate-dapr-phase-b-rehearsal.py](../../../../../tools/validate-dapr-phase-b-rehearsal.py)
  bind Attempt 2 (`Run 46700491285`, job `142832335572`, Platform
  `f61055a69cdbfa49bd6653d873256c7b22de1bca`, EventStore
  `d118c1f86b53b1bc723fcecb7107335b993f5951`, config `f715a06e…`, artifact
  `15515797311` ZIP SHA-256 `a493bb4c…`, stdout SHA-256s `e618bbfc…` /
  `a03a64c6…`), Story 4.5 (`eng/helm-qualification/dapr-1.19.2.json` SHA-256
  `4d245c228e0cab47e5f0df22bd1746daa83a0c8c79dbe802345dc26565981087`, Helm record
  `a8a65dec91542830255ba2a650716b728e3b797295c1c3cd04b75d236aef8c3a`), Story 4.16
  Path C1 (`postgresql-append-write-once-trigger`, `state.postgresql/v1`), and
  Builds `v6.12.2` (`9ebef3185051adc0dc0c0393e9c33998f048d712`), while loading
  `runtime-lock-1.19.2-kafka-only-v2.json` and Builds `v6.12.2` publication
  digests plus Dapr `1.19.2` / CLI & SDK `1.19.1` / Kafka `4.3.1` chart and
  immutable `@sha256:` image digests dynamically from EventStore's tracked files.
- **Enforcement & authority boundary:** Enforces `ProductionProfileV2`'s OpenBao
  floor (`>= 2.7.1`, or `2.6.x >= 2.6.4`), rejects SQLite actor readback and
  non-Kafka brokers, requires all 9 Kubernetes checks and all 7 Phase B vectors
  (including `cold-cert-revocation` with distinct certificates, `oldCertRejected == true`,
  and `staleEffects == 0`), rejects duplicate keys, depth `> 32`, symlinks,
  unknown keys, and private-key/secret leaks with zero secret echo (exit `2`),
  and keeps `--require-production-authority` truthful `FAIL` (exit `1`,
  `selectedBroker: null`, `productionEligibility: "FAIL"`).
- **CI enrollment & sub-spec cleanup:** [tools/tests/test_dapr_phase_b_rehearsal.py](../../../../../tools/tests/test_dapr_phase_b_rehearsal.py)
  is enrolled in `scripts/ci-product-checks.py` offline discovery. The superseded
  Nov 26 preparation sub-spec [spec-3-21-dapr-1-19-2-execution-profile.md](../../../archive-v6/implementation/spec-3-21-dapr-1-19-2-execution-profile.md)
  is marked `status: superseded` (`superseded_on: 2026-12-01`) with its
  `<frozen-after-approval>` block preserved intact.

### Refreshed post-Attempt-2 downstream handoffs

| Downstream story | Refreshed post-Attempt-2 handoff state | Remaining gate before acceptance |
| --- | --- | --- |
| **Story 3.17** (Dapr boundary inventory) | `pubsub.kafka/v1` on Dapr `1.19.2` / CLI & SDK `1.19.1` / Kafka `4.3.1` has Phase A **12/12 PASS** via Attempt 2 (`Run 46700491285`, `v2` lock `36c4c5b1…`); Phase B offline intake gate is ready. RabbitMQ remains deferred under DW-28. | Remains **unqualified for production** until Platform Story 4.17 Phase B staging/Kubernetes rehearsal receipt verifies `9/9` K8s checks + `7/7` Phase B vectors (`cold-cert-revocation` included), Story 4.16 Path C1 proof, Story 7.22 restore posture, and adopted AD-26 PR/CI/maintainer merge. |
| **Story 5.7** (component & DB role isolation) | Phase B intake rejects SQLite actor readback and enforces `state.postgresql/v1`, OpenBao `>= 2.7.1` (`2.6.x >= 2.6.4`), `openBaoGrantsAndGenerations`, `topicCatalogAndDlq`, and `declarationDerivedSubscriptions` on the same Dapr `1.19.2` / Kafka `4.3.1` pins. | Selected-component and DB-role isolation handoff stays pending executed Phase B Kubernetes rehearsal receipt PASS, Story 4.16 Path C1 trigger/role proof, and adopted AD-26 promotion. |
| **Story 5.9** (qualification reproduction guidance) | Updated [qualification guide](../../../../../deploy/dapr/qualification/README.md#phase-b-stagingkubernetes-rehearsal-intake-validate-dapr-phase-b-rehearsalpy), [evidence contract](../../../../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md), and [Kafka investigation](../../../../../docs/implementation/story-3-21-kafka-bounded-investigation.md) record Attempt 2 `12/12 PASS` on `v2` and document the Phase B intake CLI while preserving historical Candidate-02 (`20/24` FAIL) and Attempt 1 (`10/12` FAIL) records. | Update with executed Phase B rehearsal run ID and receipt digest once Platform 4.17 runs Phase B; never treat local Docker Phase A or unpromoted Phase B receipts as production authority. |
| **Story 3.19** (publication authority & canonical profile) | Phase B intake verifier is strictly non-authorizing (`--require-production-authority` always exits `1` with `productionEligibility: "FAIL"` and `selectedBroker: null`), and `tools/publication_authority.py` retains `STORY_3_21_QUALIFICATION_VERIFIER_UNAVAILABLE` untouched. | Publication-authority issuance stays blocked until Phase B rehearsal, Story 4.16 Path C1, Story 7.22 restore, adopted AD-26, Builds `ReleaseEvidenceCodec`, and exact-subject PR/CI/maintainer approvals close. |

## Verification

### Phase B rehearsal intake & post-Attempt-2 handoff (offline) — 2026-12-01

- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_dapr_phase_b_rehearsal.py'` — **10/10 PASS** (covering valid receipt default/`--allow-failures`/`--require-production-authority`/`python3 -P` exits `0/0/1/0`, OpenBao floor boundaries `2.6.4`/`2.7.1` + `host:port` registry + fractional-second timestamps + verified Story 4.16, `submodules: false` isolated root & CLI execution without `references/`, all 9 K8s check & 7 Phase B vector failures including `cold-cert-revocation` `staleEffects`/`oldCertRejected` and combined failures, 46 pin/boundary/image-digest-reuse/text/namespace mutations exiting `2` in all modes with zero `PASS`, duplicate keys/depth `> 32`/symlinks/tampered `--profile`/NUL-byte paths/file-type boundaries/unknown keys/missing checks or vectors/NaN, 17 secret/private-key/JWT/token/secret-key-name hygiene cases with zero secret echo, behavioral `scripts/ci-product-checks.py` `offline()` unittest discovery check, and exact SHA-256 immutability of all 7 `runtime-lock*.json` files, `platform-candidate-02.json`, Builds `v6.12.2` publication manifest, all 61 `v2`-locked inputs, and `publication_authority.py`).
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` — **177/177 PASS** unchanged.
- `python3 -B tools/install-dapr-qualification-tools.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json --validate-only` — exit `0` (`profileSha256: 36c4c5b157e7931cba494ad2bf9b36b4b5a2ef2210d495aa58c1a435959c4265`).
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_builds_pin_alignment.py'` — **11/13 PASS, 2 FAIL (pre-existing baseline gitlink drift)**: the 11 disposable-clone tests pass; the 2 real-repo checks fail solely because baseline `HEAD` (`dd44399d8`) pins `references/Hexalith.Builds` at `a22f775d9a96b6cf5e4f065bf8ed24106577ba99` instead of `v6.12.2` (`9ebef3185051adc0dc0c0393e9c33998f048d712`). Neither `references/Hexalith.Builds` nor read-only `test_builds_pin_alignment.py` was modified.
- `bash scripts/check-committed-files.sh && git diff --check` — exit `0` (`10971` tracked files pass); additionally verified all 4 newly added untracked files sit outside `evidence/` and well below `1,048,576` B (`_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-21-phase-b-rehearsal-intake-and-handoff.md`: `17,587` B, `tools/dapr_phase_b_rehearsal.py`: `47,513` B, `tools/validate-dapr-phase-b-rehearsal.py`: `1,611` B, `tools/tests/test_dapr_phase_b_rehearsal.py`: `44,439` B).

### Kafka Phase A Hosted Attempt 2 (Run 46700491285, 12/12 PASS) — 2026-12-01

- Hosted run: [Run 46700491285](https://github.com/Hexalith/Hexalith.Platform/actions/runs/46700491285) (job `142832335572`, `5m11s`, `conclusion: success`), EventStore `d118c1f86b53b1bc723fcecb7107335b993f5951`, Platform `f61055a69cdbfa49bd6653d873256c7b22de1bca` (`qualification/kafka-phase-a/attempt-2-f61055a6`), artifact `platform-kafka-phase-a-46700491285-1` (ID `15515797311`, `852,755` B, `338` entries, ZIP SHA-256 `a493bb4c1b1363b4ce6d1ca6fc200552ebb6ace656584db5fc9c822b9e6d29f8` matching GitHub provider digest).
- Independent local replay via isolated `git archive` of `d118c1f86b53b1bc723fcecb7107335b993f5951` + `f61055a6` config:
  - `validate-dapr-broker-qualification.py <packet> --platform-config <cfg> --allow-failures` — exit `0`, stdout SHA-256 `e618bbfc7071fb917f28dc34ac2e004ac8ad4571c2e8d4114766ee894799c2de` (exact match, empty stderr).
  - `validate-dapr-broker-qualification.py <packet> --platform-config <cfg>` — exit `0`, **12/12 PASS** (`failedScenarios: []`), stdout SHA-256 `e618bbfc7071fb917f28dc34ac2e004ac8ad4571c2e8d4114766ee894799c2de` (exact match, empty stderr).
  - `validate-dapr-broker-qualification.py <packet> --platform-config <cfg> --require-production-authority` — exit `1` (expected refusal), stdout SHA-256 `a03a64c636f11983070c15c80f8e47c6ca725f5559cdd659b3ab41b389801163` (exact match, empty stderr).

### Kafka-only Phase A v2 (Option A, `diagnosticVersion: 3`, offline) — 2026-12-01

- Authored `deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json`
  (`profileId: "kafka-only-1.19.2-v2"`, `diagnosticVersion: 3`, 61 locked inputs,
  SHA-256 `36c4c5b157e7931cba494ad2bf9b36b4b5a2ef2210d495aa58c1a435959c4265`) and
  archived all 7 displaced `v1` inputs under
  `deploy/dapr/qualification/public-identities/1.19.2-kafka-only-v1-inputs/` with
  `archive.json`.
- Offline verification (zero live Docker, Kubernetes, CI, or Git mutations):
  - `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` — **177/177 PASS** (including **18/18** in `test_dapr_kafka_only_qualification.py` covering `v2` CLI `--validate-only`, mocked 2-broker `start_broker`/`broker_ready`/`certificates`/`refresh_forwarder`/`recover`/A1-v3/B1-lean-v3/`finish` network cleanup, `child_docker` `--network-alias`, synthetic 12-vector packets for both `v2` and archived `v1` replay across both audit sources, and resealed mutations for `operation = WRITE`, `kafka_administration` `kafka-1:<internal_port>`, `kafka_launch_v3` & rogue Kafka containers, follower stop/start/intervening start/ISR shrink/recovery, leaked owned network, and cross-version downgrade/upgrade guards).
  - `test_dapr_platform_broker_configuration.py` (**32/32**), `test_dapr_broker_execution_profile.py` (**6/6**), `test_builds_pin_alignment.py` (**13/13** + `--verify-repo .` exit `0`, validating both `v1` and `v2` locks against Builds `v6.12.2`), `test_qualify_internal_actor_admission.py` (**11/11**), `test_route_catalog_ci_tools.py` (**7/7**) — all **PASS** (**246/246** total Python tests).
  - `tools/install-dapr-qualification-tools.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json --validate-only` and `tools/qualify-dapr-brokers.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json --brokers kafka --platform-config references/Hexalith.Platform/docs/implementation/story-4-17-kafka-phase-a.json --validate-only` — exit `0` (`vectors: 12`, `brokers: ["kafka"]`, `diagnosticVersion: 3`, `lockedInputs: 61`, rendered Kafka component SHA-256 `e8e49415…`).
  - `dotnet build tests/Hexalith.EventStore.IntegrationTests/Hexalith.EventStore.IntegrationTests.csproj --configuration Debug --no-restore -m:1` — **0 warnings, 0 errors**; `DurableBrokerConfigurationInputTests` — **21/21 PASS**.
  - Verified byte-identity of all 6 prior locks (`runtime-lock.json`, `runtime-lock-1.19.1.json`, `runtime-lock-1.19.1-platform-config-v1.json`, `runtime-lock-1.19.2.json`, `runtime-lock-1.19.2-platform-config-v1.json`, `runtime-lock-1.19.2-kafka-only-v1.json`), `platform-candidate-02.json`, `<frozen-after-approval>`, `check-committed-files.sh`, `check-doc-versions.sh`, `actionlint`, and `git diff --check`.

### Kafka Phase A handoff readback — 2026-12-01

- `run-with-temp python3 -B tools/install-dapr-qualification-tools.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json --validate-only` — exit 0, profile SHA-256 matches the handoff above.
- `python3 -B tools/qualify-dapr-brokers.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json --brokers kafka --platform-config "$TMPDIR/kafka-phase-a-fixture.json" --validate-only` under `run-with-temp` — exit 0, 61 locked inputs, 12 vectors, `diagnosticVersion: 2`. The synthetic schema-1 fixture used retry interval `200` and rebalance delay `100`, and the CLI reported `authentication: unverified-declaration`.
- `run-with-temp python3 -B tools/tests/test_builds_pin_alignment.py --verify-repo .` — exit 0.
- Local binary readback used the Kafka-only lock with `tools/install-dapr-qualification-tools.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json --destination "$TMPDIR/dapr-tools"` under `run-with-temp`. The installer verified both official Linux `amd64` archive hashes and extracted binary hashes. The verified pair is staged under `~/.local/share/hexalith/qualification/dapr-kafka-only-1.19.2/`. With `QUALIFICATION_DAPRD` set to its `runtime/daprd` and its `cli/` first on `PATH`, `daprd --version` reported `1.19.2` and `dapr version --runtime-path` against a disposable root linked to the staged runtime reported CLI `1.19.1` and runtime `1.19.2`. Platform still owns measurement on the allocated worker.
- Kafka image audit readback used `skopeo copy --preserve-digests docker://docker.io/apache/kafka@sha256:ccd1314e47ec76909e01f86308b4dcf2064f19f7c89759234322314b0e319e26 "dir:$TMPDIR/kafka"` under `run-with-temp` followed by offline archive inspection. The manifest matched the [retained Linux `amd64` manifest](../../../../../deploy/dapr/qualification/public-identities/1.19.2/apache-kafka-4.3.1-amd64.manifest.json), and the OCI config and all 12 layers matched their digest and size commitments. The qualification launch selects `/opt/kafka/config/log4j2.yaml` (SHA-256 `2208e2922f173e490b726ccd80b0b0e120068115abe9527338ff5861f704b989`) and defaults `kafka.logs.dir` to `/opt/kafka/logs`. The `INFO` logger `kafka.authorizer.logger` has additivity disabled and uses `AuthorizerAppender` for `kafka-authorizer.log` and its hourly segments. This closes the offline image configuration check. A live audit record is pending.
- Workflow migration checks used `actionlint -no-color` on both broker workflow files, with no findings, and `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'`, with 174/174 passing. Producer `--validate-only` with the exact Platform Kafka configuration reported 61 inputs and 12 vectors on the 1.19.2 profile. The Platform admission program passed on a Git archive of EventStore `d8f53d92d44596fe1648b54817a291f51ccb5826` and rejected both a changed profile hash and a changed configuration hash.
- The hosted packet and qualification CI run are pending. Candidate-02 remains technical FAIL at 20/24. Story 3.21 remains `in-progress`, selected broker `null` and production eligibility `FAIL`.

### Historical Dapr 1.19.1 input recovery

- At EventStore base `3002da876a4c57d9f5a81aadf99042a7f5fe9af7`, both Dapr 1.19.1
  locks rejected `DevelopmentRouteCatalogTransport.cs` with
  `source/component bytes drifted`. Restored the exact [archived transport source](../../../../../deploy/dapr/qualification/public-identities/1.19.1-platform-config-v1-inputs/src/Hexalith.EventStore.Aspire/DevelopmentRouteCatalogTransport.cs)
  from the archive's declared revision `82c9d21dc26081a49e453c3c2cd792b3f6b1dbd2`.
  Its SHA-256 `1c5381b918a83984fe2adfbba6599fa34885e8f09466a69722f18444792f0495`
  matches both lock entries. The existing resolver now validates all 75 inputs in
  the 1.19.1 lock and all 96 in the 1.19.1 Platform lock. The development transport
  continues to use the DW-714 source. The locks, archive manifests and verifier
  retain their committed bytes.
- Ran `run-with-temp env PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p PATTERN`
  for `test_dapr*qualification.py` (174/174), `test_dapr_platform_broker_configuration.py`
  (32/32), `test_dapr_broker_execution_profile.py` (6/6), `test_builds_pin_alignment.py`
  (13/13), `test_qualify_internal_actor_admission.py` (11/11) and
  `test_route_catalog_ci_tools.py` (7/7). All 243 invocations passed.
- `bash scripts/check-committed-files.sh`, `bash scripts/check-doc-versions.sh`
  and `git diff --check` all exited 0.

### EventStore Hexalith.Builds v6.12.2 pin alignment (C1) — 2026-12-01

- Retained authenticated `Hexalith.Builds` `v6.12.2` publication manifest at `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json` (50,575 B, SHA-256 `d007b6dd2cdfa6885ab45642bb1eb9cb8252cd1f374604b04d1c841ef5d27dac`, `version: "6.12.2"`, `sha: "9ebef3185051adc0dc0c0393e9c33998f048d712"`, `artifactRun: 46589344222`, `artifactId: 15459042264`, `artifactDigest: "sha256:870318053c1a8c5c2dbdf548cfb131b222fd22b056ace7f7b4cb37cb13818cd2"`, `Hexalith.Builds.Module.Cli` `archiveSha256: "2e02e6b483701c9f4ad31d721f81b10ef4f763d207a0b3351f6cc85e7eed13c9"`, `tools/net11.0/any/Hexalith.Builds.Tooling.dll: "4416c0612a1026850391821b440e14561c371720858663cda66b06ddc7533397"`). This resolves EventStore's portion of row 1 in the [2026-12-01 missing-inputs table](#missing-inputs-and-owning-teams) (offline-retained publication provenance plus aligned `.config/dotnet-tools.json` and `references/Hexalith.Builds` gitlink); Platform 4.17 and `Hexalith.CiCd` `v6.12.2` alignment remain separate cross-repo handoffs.
- Aligned `.config/dotnet-tools.json` (`hexalith.builds.module.cli` `6.8.5` → `6.12.2`, preserving `defaultdocumentation.console` `1.2.6` and `hexalith.eventstore.admin.cli` `5.3.0`) and `references/Hexalith.Builds` gitlink (`6d560cb3726c95ce3d2a574cb2bf692d8dda6223` → tagged `v6.12.2` / `9ebef3185051adc0dc0c0393e9c33998f048d712`, identical tree `ff6e7b1b14bd52563be1cb30fff99c88585fd9c8`, clean status, zero nested submodule updates).
- One-time hash-verified fetch & CLI/catalog parity:
  - Downloaded `hexalith.builds.module.cli.6.12.2.nupkg` (43,681,968 B) once from `api.nuget.org` and verified exact `archiveSha256` (`2e02e6b483701c9f4ad31d721f81b10ef4f763d207a0b3351f6cc85e7eed13c9`), `Hexalith.Builds.Tooling.dll` (`4416c0612a1026850391821b440e14561c371720858663cda66b06ddc7533397`), and all 330/330 manifest file entries before extracting or restoring; populated `~/.nuget/packages/hexalith.builds.module.cli/6.12.2/` strictly offline from the verified archive.
  - Isolated offline `dotnet tool restore` (`DOTNET_CLI_HOME="$WORK/iso-home" NUGET_PACKAGES="$WORK/iso-packages" dotnet tool restore --tool-manifest .config/dotnet-tools.json --configfile "$WORK/iso-tool.config" --no-http-cache --disable-parallel`) restored all three tools; `dotnet tool run hexalith-module -- --version` returned `6.12.2+9ebef3185051adc0dc0c0393e9c33998f048d712`; `.nuspec` repository commit matched `9ebef3185051adc0dc0c0393e9c33998f048d712`.
  - Extracted embedded `Hexalith.Builds.Tooling.Manifest.platform-version-catalog.json` (SHA-256 `f1a584468fba80b3880277cd5aaeec60389ff989c66caf52ad76b6bb95dec03c`) and verified byte-for-byte parity against `pwsh -NoLogo -NoProfile -File references/Hexalith.Builds/Tools/write-platform-version-catalog.ps1 -CatalogPath references/Hexalith.Builds/Props/Directory.Packages.props -OutputPath "$WORK/source-catalog.json" -NuspecPath "$HOME/.nuget/packages/hexalith.eventstore.aspire/5.8.0/hexalith.eventstore.aspire.nuspec" -Configuration Release -TargetFramework net11.0` (`daprRuntimeVersion: "1.19.2"`, `daprCliVersion: "1.19.1"`, `daprSdkVersion: "1.19.1"`, `Props/Directory.Packages.props` SHA-256 `47296e84b32f372c1a11e2153b4983f4888b81d5be968383f1d2879956b6f310`, `Props/dapr-toolchain-sha256.json` SHA-256 `e1acfa8244a1d184fe151837c8192c4840c9831ceb06e42b5d61d29025ea03d4`).
- Isolated offline Release restore:
  - Clean `dotnet restore Hexalith.EventStore.slnx --configfile "$WORK/NuGet.Config" --no-http-cache -p:Configuration=Release -m:1` (SDK `11.0.100`, empty `NUGET_PACKAGES`, flat local feed of 2,391 cached canonical `.nupkg` symlinks, aligned `.config/dotnet-tools.json` + `v6.12.2` `references/Hexalith.Builds`) produced **72** `project.assets.json` files with zero errors; all **6/6** resolved `Dapr.*` `1.19.1` packages (`Dapr.Actors`, `Dapr.Actors.AspNetCore`, `Dapr.AspNetCore`, `Dapr.Client`, `Dapr.Common`, `Dapr.Protos`) matched the [retained 1.19.1 SDK inventory](#684-comparison-and-baseline-readback) archive SHA-256, `project.assets.json` `sha512`, and `NuGet.Packaging.PackageArchiveReader.GetContentHash` SHA-512 values 100%.
- Added `tools/tests/test_builds_pin_alignment.py` (enrolled in `scripts/ci-product-checks.py` offline discovery) covering positive alignment and fail-closed tamper regressions across `.config/dotnet-tools.json`, `references/Hexalith.Builds`, `Props/dapr-toolchain-sha256.json`, `Props/Directory.Packages.props`, `deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json`, and the retained `v6.12.2` publication manifest.
- Verification commands and results:
  - `bash scripts/check-committed-files.sh && bash scripts/check-doc-versions.sh` — exit `0` (`10958` tracked files pass; `1.19.1, 4 rows verified`); additionally verified both new untracked files (`deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json` and `tools/tests/test_builds_pin_alignment.py`) via `bash scripts/check-committed-files.sh --staged` in a disposable Git repository (`staged files pass (2 checked)`).
  - `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_builds_pin_alignment.py'` — **13/13 PASS**; `python3 -B tools/tests/test_builds_pin_alignment.py --verify-repo .` — exit `0`.
  - `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_dapr_broker_qualification.py'` — **25/25 PASS**.
  - `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_dapr_broker_execution_profile.py'` — **6/6 PASS**.
  - `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_check_committed_files.py'` — **19/19 PASS**.
  - `python3 -B tools/install-dapr-qualification-tools.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json --validate-only` — exit `0` (`profileSha256: b7d623c28462732159b685663f61c5a815858a41ad0f0201c17be34f15fa7ab0`).
  - `cfg=$(mktemp --suffix=.json); printf '{"schemaVersion":1,"platformRevision":"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb","platformPath":"docs/implementation/story-4-17-kafka-phase-a.json","kafka":{"consumeRetryIntervalMilliseconds":200,"group.initial.rebalance.delay.ms":100}}\n' > "$cfg" && python3 -B tools/qualify-dapr-brokers.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json --platform-config "$cfg" --validate-only; rm -f "$cfg"` — exit `0` (`lockedInputs: 61`, `vectors: 12`, `brokers: ["kafka"]`, `diagnosticVersion: 2`); without `--platform-config`, fails closed as designed (`required together`).
  - `dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj -c Debug --no-restore -m:1` (`0 Warning(s), 0 Error(s)`) and `./tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net11.0/Hexalith.EventStore.Contracts.Tests -class Hexalith.EventStore.Contracts.Tests.Packaging.PackageOwnershipGovernanceTests` — **10/10 PASS**.
  - **Pre-existing baseline blocker (unrelated to C1):** Suites that validate the historical `1.19.1` locks (`runtime-lock-1.19.1.json`, `runtime-lock-1.19.1-platform-config-v1.json`) against the live working tree (`test_dapr_kafka_only_qualification.py`: 13/15 pass, 2 errors on historical 1.19.1 lock subtests; `test_dapr_runtime_qualification.py`: 37 failures / 11 errors; `test_dapr_platform_broker_configuration.py` & `test_dapr_platform_broker_qualification.py`: 57 failures / 12 errors each) fail strictly with `ValueError: inputs.src/Hexalith.EventStore.Aspire/DevelopmentRouteCatalogTransport.cs: source/component bytes drifted` because pre-baseline commit `a613898ec` (`fix(aspire): reserve distinct development transport ports (DW-714)`) updated `DevelopmentRouteCatalogTransport.cs` (`1c5381b918a83984fe2adfbba6599fa34885e8f09466a69722f18444792f0495` → `e7a8c17f7e57303ae273c82149195db9af8cbbac9a256a6a9aa410e52cc6167e`) without archiving the displaced pre-DW-714 copy under `deploy/dapr/qualification/public-identities/1.19.1-original-inputs/`. Preserved existing `public-identities/*` archives and all six `runtime-lock*.json` files byte-identical per C1 boundaries; separate follow-up is required to archive the displaced pre-DW-714 `DevelopmentRouteCatalogTransport.cs`.
- Preserved gates: Story 3.21 remains `in-progress`, Candidate-02 remains `20/24` technical FAIL, RabbitMQ remains deferred under DW-28, and production eligibility remains `FAIL`; all six `deploy/dapr/qualification/runtime-lock*.json` files, `platform-candidate-02.json`, existing `public-identities/*`, `.github/workflows/{ci,integration}.yml`, and `Directory.Packages.props` remain byte-identical.

### 2026-12-01 offline toolchain verification

- Checked revisions, tool manifests and Builds gitlinks across EventStore
  `3575d76428187dd979cfa9d9d1e145c99709c156`,
  `b100b81c756c257dd3b58fe21a465890323d1680`,
  `d5392257b846d3a8dc34c661552c0d976efa526f` and Platform
  `e1be7961807b90743f46f5cb88c44540e200e258`.
- Isolated offline Builds `6.8.5` tool restore and catalog inspection:
  `DOTNET_CLI_HOME="$TMPDIR/home" NUGET_PACKAGES="$TMPDIR/packages" dotnet tool restore --tool-manifest "$TMPDIR/work/.config/dotnet-tools.json" --configfile "$TMPDIR/NuGet.Config" --no-http-cache --disable-parallel`
  and `dotnet tool run hexalith-module -- --version` →
  `6.8.5+deccbc3bcf4ed687ecf4d556ebe356fe57148777`; embedded
  `Hexalith.Builds.Tooling.Manifest.platform-version-catalog.json` SHA-256
  `14b5c73d1a666966ceb1931255c9b8f5cf6c38995b0a9dee59490c8cb133fb39` matched
  `pwsh -NoLogo -NoProfile -File Tools/write-platform-version-catalog.ps1` on
  Builds `deccbc3b` (and cross-checked `v6.11.2`, `v6.11.3`, `v6.12.1`,
  `v6.12.2` and `6d560cb3`).
- Profile validation and capture refusal across archived `3575d764`, `b100b81c`,
  `d5392257` and the working tree:
  `python3 -B tools/install-dapr-qualification-tools.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-platform-config-v1.json --validate-only` (exit `0`),
  `python3 -B tools/qualify-dapr-brokers.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-platform-config-v1.json --platform-config deploy/dapr/qualification/platform-candidate-02.json --validate-only` (exit `0`),
  live capture refusal check (exit `1`, no packet created), and parity comparison
  against `references/Hexalith.Platform/eng/helm-qualification/dapr-1.19.2.json`
  and `references/Hexalith.Builds/Props/dapr-toolchain-sha256.json`.
- Offline Python test suites (`PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p <suite>`):
  `test_dapr_broker_execution_profile.py` (6/6),
  `test_dapr_broker_qualification.py` (25/25),
  `test_dapr_platform_broker_configuration.py` (32/32),
  `test_dapr_runtime_qualification.py` (102/102) — **165/165 PASS**.
- Local binary measurement: `/usr/local/bin/dapr --version` (`1.19.1`, SHA-256
  `b651f5fc…`, matches lock) and `~/.dapr/bin/daprd --version` (`1.19.1`,
  SHA-256 `b1ece5da…`, mismatches required `1.19.2` `96d2a0ae…`).
- Clean offline Release restore on archived `b100b81c` (+ Builds `v6.11.3`) and
  `d5392257` (+ Builds `6d560cb3`):
  `NUGET_PACKAGES="$pkgs" dotnet restore Hexalith.EventStore.slnx --configfile "$TMPDIR/NuGet.Config" --no-http-cache -p:Configuration=Release -m:1 -v quiet`
  → 72 `project.assets.json` files each; all six `Dapr.*` `1.19.1` archive
  SHA-256 and `NuGet.Packaging.PackageArchiveReader.GetContentHash` SHA-512
  values matched 100%.

### Builds catalogs and SDK readback

- With network access isolated, ran the command below from the exact Builds
  revision's source inputs. The cached `Hexalith.EventStore.Aspire/5.6.0`
  nuspec SHA-256 is `5eec33282640c623510ce6e8ccced390b694100b3acae58f957892e907479520`.
  All three catalog selections matched D5. Compared the retained chart, Dapr
  manifests and module declaration with Platform 4.5 and the Builds archive
  checksum table. The installer and producer `--validate-only` commands below
  passed on the handoff, with 64 locked inputs, 24 vectors and blocked capture.
- Archived the EventStore handoff and its Builds props. Populated a flat local
  feed from the global package cache under `$TMPDIR`, naming each archive
  `<package-id>.<version>.nupkg` and preferring the canonical archive over
  aliases. For the disposable `NuGet.Config`, replaced the repository
  config's NuGet.org URL with that feed. Set `NUGET_PACKAGES` to an empty
  directory under `$TMPDIR` and ran
  `dotnet restore Hexalith.EventStore.slnx --configfile "$TMPDIR/NuGet.Config" --no-http-cache -p:Configuration=Release -m:1`
  with SDK `11.0.100`. NuGet auditing remained enabled and the flat feed
  supplied no vulnerability database. Read the solved
  `Dapr.*` entries from `targets` and their `libraries` paths and
  `sha512` fields in every `project.assets.json`. Recomputed each archive
  SHA-256 and used the SDK's NuGet `PackageArchiveReader.GetContentHash` to
  confirm all six asset hashes. The baseline restore and readback passed offline.
- Repeated the same catalog generation from Builds `deccbc3bcf4ed687ecf4d556ebe356fe57148777`.
  Repeated the solution restore from an archive of EventStore
  `ed66aef9516a3426a2a66e95c343be2a0d6284dd` with the 6.8.5 manifest and
  source props, a fresh package directory and the local feed. All 71 project
  assets restored, and the six Dapr SDK identities and hashes matched the
  baseline. The released CLI package restore remains blocked as recorded above.

```bash
nuspec="$HOME/.nuget/packages/hexalith.eventstore.aspire/5.6.0/hexalith.eventstore.aspire.nuspec"
pwsh -NoLogo -NoProfile -File Tools/write-platform-version-catalog.ps1 \
  -CatalogPath Props/Directory.Packages.props -OutputPath "$TMPDIR/catalog.json" \
  -NuspecPath "$nuspec" -Configuration Release -TargetFramework net11.0
```

### 1.19.2 Kafka-only Phase A profile and verifier (`diagnosticVersion: 2`, offline)

- Authored capture-enabled `deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json` (`profileId: "kafka-only-1.19.2-v1"`, `brokers: ["kafka"]`, `diagnosticVersion: 2`, 61 locked inputs, SHA-256 `b7d623c28462732159b685663f61c5a815858a41ad0f0201c17be34f15fa7ab0`) binding Dapr `1.19.2` runtime/components, `1.19.1` CLI/SDK, `apache/kafka:4.3.1`, and OpenBao `2.6.2` Linux `amd64` children from `runtime-lock-1.19.2.json`, requiring an unpinned schema-1 Kafka-only `--platform-config` (rejecting `"rabbitmq"` keys) and exact 12 Kafka vectors (`--brokers kafka`).
- Archived displaced pre-edit `1.19.2-platform-config-v1` inputs under `deploy/dapr/qualification/public-identities/1.19.2-platform-config-v1-inputs/`; all five historical locks, `platform-candidate-02.json`, and existing `public-identities/` archives remain byte-identical.
- Implemented `diagnosticVersion: 2` Kafka `A1` (`min.insync.replicas=2` / `NOT_ENOUGH_REPLICAS`, `--describe --all`, 2 pre + 2 post `204` controls, 3 fault publishes, monotonic offset progression, paused-broker `599` `<= 10s` with `docker pause`/`unpause` receipts) and `B1-lean` (dedicated live `old_publisher`, `< 2.5s` `204` control, distinct PID/port/cert-SHA256/KV-version with OpenBao write receipt, `User:CN=client DENY` + `User:CN=rotated ALLOW` ACL list, `old_publisher.poll() is None`, untruncated broker authorizer audit delta via exact `/opt/kafka/logs/kafka-authorizer.log*` capture or full `docker logs` without `--tail 150`, anchored stock `StandardAuthorizerData` `INFO` `DENY` match, zero private-key leaks) across producer, verifier, installer, and C# caller/tests, plus reconciled `--require-production-authority` wording to adopted-AD-26 PR/CI/maintainer governance while keeping production eligibility `FAIL`.
- Offline verification (zero live Docker, Kubernetes, CI, or network calls):
  - `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` — **174/174 passed** (including **15/15** in `test_dapr_kafka_only_qualification.py` covering offline CLI `--validate-only`, mocked-producer A1/B1-lean/missing-bindings/prepare/start_broker/main, synthetic 12-vector packets for both audit sources, and resealed mutation/downgrade controls).
  - `test_dapr_broker_execution_profile.py` (6/6), `test_dapr_platform_broker_configuration.py` (32/32), `test_qualify_internal_actor_admission.py` (11/11), and `test_route_catalog_ci_tools.py` (7/7) — all **PASS**.
  - Installer and producer `--validate-only` on `runtime-lock-1.19.2-kafka-only-v1.json` — exit `0` (`vectors: 12`, `brokers: ["kafka"]`, `diagnosticVersion: 2`, `lockedInputs: 61`).
  - `dotnet build tests/Hexalith.EventStore.IntegrationTests/Hexalith.EventStore.IntegrationTests.csproj --configuration Debug --no-restore -m:1` — **0 warnings, 0 errors**; `DurableBrokerConfigurationInputTests` — **17/17 passed**.
  - `git diff --check` and byte-equality checks on all 5 historical locks, `platform-candidate-02.json`, and all 11 archived `1.19.2-platform-config-v1` inputs — zero drift.
- Pending before hosted dispatch: confirm offline on the pinned `apache/kafka:4.3.1` container image whether `StandardAuthorizerData` writes to `/opt/kafka/logs/kafka-authorizer.log` or container stdout, and obtain separate explicit single-attempt hosted dispatch approval. Story 3.21 remains `in-progress`, Candidate-02 remains `20/24` technical FAIL, RabbitMQ remains deferred under DW-28, and production eligibility remains `FAIL`.

### 1.19.2 execution-profile preparation

Run from the exact EventStore source revision in the handoff.

```bash
profile=deploy/dapr/qualification/runtime-lock-1.19.2-platform-config-v1.json
python3 -B tools/install-dapr-qualification-tools.py --profile "$profile" --validate-only
python3 -B tools/qualify-dapr-brokers.py --profile "$profile" --validate-only \
  --platform-config deploy/dapr/qualification/platform-candidate-02.json
```

- Verified the complete input inventory and unchanged matrix, evaluation, diagnostic,
  denial and pressure predicates against the source baseline. The installer verifies both
  archive and extracted-executable hashes in offline fixtures. Actual tool installation
  and worker readback are pending. The preparation profile rejects capture before
  packet output, and both synthetic schema-3 controls exercise the independent verifier.
- The exact source archive passed 197 Dapr Python test invocations, including the
  historical Platform discovery alias, 11 internal actor admission tests and seven
  route-catalog tooling tests. An offline .NET harness compiled the C# fixture and passed
  11 forwarding, pairing, refusal and fresh-directory checks.
- Replayed the locally retained candidate-02 ZIP, SHA-256
  `a26b848840ca8061a00d8ea7598b52b6a91b5331822645c23bc527278e40949a`, against
  EventStore archive `495dd24943031ec75e2822c6168ada3c8b9fdb82` and the configuration
  read from Platform dispatch `4d66ff5584e4f62239551bb02311649334171a84`.
  Integrity, technical and authority exits reproduced `0/1/1` with byte-identical
  stdout and empty stderr. The closed matrix remains **20/24 PASS, technical FAIL**,
  with five historical guarantees still open.
- This pass used offline validation, synthetic controls and historical packet replay.
  Hosted execution remains blocked and requires separate approval.

### 1.19.2 candidate intake

- Peeled the three upstream release tags and checked that the runtime's `go.mod` embeds components-contrib `1.19.2` and that the release contains `ac89e0966`. Downloaded Linux amd64 and arm64 archives for `daprd`, `dapr`, placement, scheduler and Sentry in a fresh `run-with-temp` workspace. All ten SHA-256 values matched the official release checksum files and GitHub asset metadata. [Runtime release](https://github.com/dapr/dapr/releases/tag/v1.19.2) · [CLI release](https://github.com/dapr/cli/releases/tag/v1.19.1)
- Matched the official Helm archive to the published index and read its chart version, app version and Dapr image defaults. Used `skopeo inspect --raw` on all nine image tags and confirmed the nine index digests and all 18 Linux amd64/arm64 manifest hashes by digest. The lock binds the retained public identity files. [Official chart](https://dapr.github.io/helm-charts/dapr-1.19.2.tgz)
- Ran the five Python suites discovered with `rg -l 'runtime-lock' tools tests src`. `test_dapr_broker_qualification` (25), `test_dapr_runtime_qualification` (102), `test_dapr_platform_broker_configuration` (32), `test_qualify_internal_actor_admission` (11) and `test_route_catalog_ci_tools` (7) passed. The existing validator still admits all three historical locks as inputs. Both the broker CLI and runtime admission guard rejected the new tuple with `runtime: changed candidates require requalification` before execution. The broker CLI created no packet.
- Built the three .NET test projects in Debug package mode. `DurableBrokerConfigurationInputTests` passed 6/6. The explicit `DurableBrokerQualificationTests` entry point refused the 1.19.2 intake and produced no packet. `prepare-route-catalog-tools.py` prepared the historical pins, and `RouteCatalogDevelopmentSidecarTests` and `RouteCatalogHostedLiveTests` passed 20/20 under `/var/tmp`. `PayloadProtectionKubernetesCryptoLiveTests` passed 14/14 in an owned kind cluster using the historical 1.19.1 lock.
- Verified all 42 locked input hashes, the frozen Story 3.21 text, the `in-progress` status and the new local links. `git diff --check` passed. The three historical locks, sealed lane definitions and sprint tracker were byte-identical after the checks.

### Historical broker verification

The latest retained independently verified broker-guarantee result is Platform candidate-02, reconciled above on 2026-11-13: 20/24 PASS, technical qualification FAIL, five historical guarantees open. The closed [refresh slice](../../../archive-v6/implementation/spec-3-21-latest-stable-dapr-runtime-refresh.md) records the earlier 19/24 result. The November 12 assessment preserves its unexecuted attempt and then-current source blocker as history. The rest of this section is historical 2026-10-20 1.18.7 evidence. Its linked report was removed by the 2026-10-23 evidence-storage simplification.

Historical results and exact receipts: [retained qualification report](evidence/story-3-21/verification-2026-10-20/report.md). Verifier tests: 25 passed. Debug package-mode build, workflow lint and whitespace checks pass. The latest explicit C# live test executes all 24 vectors but fails preservation because unrelated containers disappear during the run. Four vectors remain rejected/unresolved: both credential rotations, RabbitMQ pressure and RabbitMQ missing bindings. The live-test and final evidence tasks stay unchecked; no formal review or completion is claimed.

- `python3 -m unittest discover -s tools/tests -p test_dapr_broker_qualification.py` — positive packet and mutation cases pass.
- `python3 tools/qualify-dapr-brokers.py --profile deploy/dapr/qualification/runtime-lock.json --brokers rabbitmq,kafka --output /tmp/story-3-21-qualification` — owned local execution only, complete receipts and cleanup.
- `python3 tools/validate-dapr-broker-qualification.py /tmp/story-3-21-qualification --require-production-authority` — expected FAIL until real owner records exist.
- `git diff --check` and retained workspace/workload comparison — no introduced whitespace faults or unrelated changes.


## Migrated epic acceptance criteria

**Given** the owner-approved Story 4.16 atomic conflict-protection scope
**When** runtime/component inputs are handed off for protected actor writes
**Then** the exact SDK/runtime/component capability supports mandatory revision comparison, create-once event identity, whole-batch rollback and authorized-erasure enforcement across applicable raw APIs, or is explicitly unresolved and ineligible for that mode
**And** the current candidate lock and broker-test results do not establish this missing capability; supported-Dapr delivery is a blocking dependency and selecting a private runtime build needs a separate owner decision. 4.16 retains actor integration/tests; this story retains runtime input qualification.

**Given** a candidate runtime of at least `1.18.3` and its independently compatible CLI
**When** runtime, CLI, embedded component, placement, scheduler and catalog/tool pins in CI, AppHosts and profile inputs are inventoried
**Then** exact immutable identities and loaded configuration bind the live qualification evidence
**And** below-floor or mutable production inputs fail; guide drift goes to Story 5.9. The owner-approved 2026-11-25 candidate target is Dapr runtime/control-plane `1.19.2`, CLI `1.19.1`, embedded components-contrib `1.19.2` and .NET SDK `1.19.1`. The 1.19.1 target, its lock and its broker results remain historical comparison inputs, not current conformance. The earlier Dapr `1.18.7` / CLI `1.18.2` / components `1.18.6` and RabbitMQ/Kafka observations remain historical comparison, not new-runtime conformance or production selection.

**Given** the owner-approved `pubsub.kafka/v1` successor scope
**When** the complete 12-scenario Kafka matrix executes in exclusively allocated disposable infrastructure
**Then** redelivery after subscriber failure, durable delivery/quarantine and failed diversion, retention/expiry, stable CloudEvent `id == MessageId` and deduplication, scopes, TLS, secrets/rotation, cancellation/backpressure and missing bindings have independently verified command-bound Dapr persisted readback and separate broker diagnostics
**And** technical qualification requires all 12 Kafka vectors to pass against the versioned Kafka-only (`diagnosticVersion: 2`) predicates approved on `2026-12-01` (`sprint-change-proposal-2026-12-01-story-3-21-kafka-phase-a-admission.md`), including command-bound `min.insync.replicas=2` (`NOT_ENOUGH_REPLICAS`) attributable pressure rejection with non-vacuous zero acknowledged loss and bounded cancellation/recovery (`A1`), and dedicated-lifetime live old-publisher rotation with pre-rotation `< 2.5s` control, process/generation continuity, attributable `400–598` denial, stock broker `StandardAuthorizerData` `INFO` `DENY` audit witness, zero stale effects, and positive new-generation control (`B1-lean`; cold-cert revocation deferred to Phase B), aligned on tagged `Hexalith.Builds` `v6.12.2` (`C1`). Historical `diagnosticVersion: 1` locks and predicates remain unchanged. RabbitMQ is deferred pending separate qualification. Candidate-02 retains its 24-vector denominator and technical FAIL. Timeout/cancellation never establishes no effect. Preserve historical packets and all unrelated-container baseline identities/specifications. Disappearance, mutation, unlisted packet artifacts, missing observations, extra brokers or contradictory receipts fail capture integrity. Azure/AWS qualification is outside this slice.

**Given** an integrity-valid capture containing rejected guarantees
**When** the separately approved ES-DIAG slice is evaluated
**Then** a complete executed diagnostic capture may finish that slice while candidate qualification stays FAIL
**And** no capture-test pass, historical pass or `--allow-failures` result selects a broker or completes the parent story.

**Given** Platform's actual shared composition and the same qualified immutable candidate inputs
**When** Platform Story 4.17 executes its owned staging and disposable Kubernetes rehearsal
**Then** it binds server/node identity, rendered manifests/chart, admission/injection, mTLS/trust domains, DNS, native TLS/OpenBao grants and generations, exact topics/DLQ, storage restart, scheduler/placement and isolated restore, with applicable delivery/security/fault vectors and all target deviations retained
**And** local Docker/SQLite results and Platform startup alone never establish target-path or production proof.

**Given** adopted AD-26, a passing qualification CI result for all 12 Kafka vectors on the exact Dapr 1.19.2 candidate, the Story 4.16 capability proof and a passing Platform Story 4.17 rehearsal
**When** the PR and release review records explicit maintainer approval and retains the selected-component and exact runtime/profile-input handoff receipts
**Then** Story 5.7 receives the selected component for production parity and Story 3.19 receives the exact runtime/profile inputs
**And** later runtime minor changes require broker requalification and Story 4.16 append/conflict-protection re-proof.

**Given** any missing AD-26 adoption, qualification, rehearsal, PR approval or accepted input binding
**When** completion/eligibility is evaluated
**Then** Story 3.21 remains in progress and production eligibility is truthful FAIL
**And** completion never waits for already-issued Story 3.19 records, which consume these upstream inputs; their issuance and all production actions retain their separate gates.

**Approved runtime refresh (2026-11-08):** [Course correction P3](../../../sprint-change-proposal-2026-11-08.md#p3--story-321-latest-stable-dapr-refresh) assigns the following bounded refresh; this extends the in-progress story without completing it. The native stock 1.19.1 subtle APIs returned 501, so the optional payload backend is qualified by 8.12 using supported streaming APIs. No crypto or append capability follows from a version number.

**Given** the owner-selected 1.19.1 release targets
**When** active locks, tool declarations, images, charts and fixtures are refreshed
**Then** exact source commits, release checksums, Linux amd64/arm64 image and chart identities match the downloaded artifacts, all active owners are inventoried, and previous evidence retains its original identities
**And** Builds owns shared tool/runtime pins, the .NET SDK remains at current latest stable 1.19.0, and no unrelated dependency/gitlink or Platform cluster update is included.

**Given** a runtime minor upgrade
**When** acceptance runs
**Then** affected broker, routing/app-token/access-control, actor persistence/reminder, scheduler/placement, snapshot/restore and compatibility lanes execute on the new subject
**And** a pin change or old green result passes none of those guarantees; Story 4.16 retains its required append/conflict-protection re-proof.

**Given** sealed OQ8 and original-runtime lanes
**When** current CI inputs are refreshed
**Then** their historical subjects remain intact until their exact planned reseal; a separately bound qualification lane may exercise the latest runtime independently
**And** results are not relabelled as sealed-lane equivalence or production eligibility.

**Historical reconciliation (2026-10-20):** In progress. The retained report has four rejected/unresolved broker checks and a failed latest Docker preservation capture; the current read-only verifier stops earlier on pre-existing unlisted bytecode. No broker is selected. The user approved the [shared-host course correction](../../../sprint-change-proposal-2026-10-20.md) and [ES-DIAG intent](../../../archive-v6/implementation/spec-3-21-local-broker-failure-diagnosis.md); current-subject corrective authorization remains a build preflight. Builds/CI development pins remain runtime `1.18.2` / CLI `1.18.0`; no protected inputs were changed.

## Prior builds


### spec-3-21-latest-stable-dapr-runtime-refresh.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-21-latest-stable-dapr-runtime-refresh.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Downstream cryptography work needs November's approved runtime refresh qualified.

**Approach:** Qualify runtime/control-plane/CLI 1.19.1 with embedded components 1.19.0 through explicit selection; retain SDK 1.19.0. Parent 3.21 stays in progress.

## Boundaries & Constraints

**Always:** Preserve original lock/defaults and effective sealed subjects. Use Dapr, persisted readback and all 24 broker vectors; keep RabbitMQ 4.3.6-management/Kafka 4.3.1. Before mutation, bind exclusive disposable-worker ownership, a local socket and daemon identity. Preserve every unrelated specification; clean only owned IDs. Separate integrity, rejected guarantees and eligibility. Preserve history. Record tests/CI here, raw output externally; Story 9.1 machinery is superseded.

**Never:** Edit sealed `ci.yml`, `integration.yml`, `docs/ci.md`, original PF-02/Azure subjects, submodules, shared catalogs or dependencies. No production mutation, shared AppHost, Git mutation, publication, broker selection, crypto implementation or weakened guarantees. Builds/Platform remain handoffs; no 4.16 capability follows.

## I/O & Edge-Case Matrix

| Input/state | Required result | Failure handling |
| --- | --- | --- |
| Candidate selected | Matching source/release/binary/chart/OCI identities | Reject mismatch before launch |
| Legacy caller or retained packet | Original identity/default and interpretation | Never repin or relabel old proof |
| Shared/remote/conflicting/changed daemon | No resource mutation | Environment blocker; no rejected-endpoint cleanup |
| Startup failure/cancellation | Owned cleanup; complete baseline comparison | Changed/missing sentinel fails |
| Rejected or unexecuted broker vector | Distinct technical failure/blocker | Capture success never converts it to PASS |

</frozen-after-approval>

## Code Map

- `deploy/dapr/qualification/runtime-lock.json`: indirect sealed dependency; retain historical hashes.
- `tools/dapr_broker_qualification.py`: tuple/path are hardcoded in `validate_profile`/`validate_packet`; preserve observation checks.

## Tasks & Acceptance

**Execution:**
- [x] `deploy/dapr/qualification/runtime-lock-1.19.1.json`, versioned `public-identities/` — verify official source commits, release/archive/binary checksums, chart version/appVersion and amd64/arm64 OCI child digests; bind current sources.
- [x] `tools/{dapr_broker_qualification,qualify-dapr-brokers,validate-dapr-broker-qualification}.py` — support explicit profiles/approved tuples, exclusive-worker preflight, pinned endpoint/daemon and ID-based cleanup.
- [x] `tools/tests/test_dapr_broker_qualification.py`, new `test_dapr_runtime_qualification.py` — test identity/chart/architecture corruption, legacy packets, endpoint conflicts, missing exclusivity, daemon changes and startup/cancellation/sentinel failures beside positive controls. Retain catalog CI tests.
- [x] `src/Hexalith.EventStore.Aspire/DevelopmentRouteCatalogRuntimeProfile.cs`, transport/options and profile tests — add matched selection; retain constructors/defaults/constants.
- [x] `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/RouteCatalogDevelopment{Sidecar,Sentry}.cs`, `Integration/RouteCatalogHostedLiveTests.Transport*.cs`, `Fixtures/DaprTestContainerFixture.cs`, IntegrationTests' `Fixtures/DurableBrokerQualificationFixture.cs`, PublishedCompatibility.Tests' `QualificationRuntime.cs`, and `tools/qualify-internal-actor-admission.py` — bind explicitly selected binaries/control images; retain original invocations.
- [x] `.github/workflows/dapr-broker-qualification.yml`, new `dapr-runtime-qualification.yml` — use exclusive disposable jobs, isolated tools and suppressed bytecode; run the affected classes below with separate outcomes.
- [x] `deploy/dapr/qualification/README.md`, this spec — document selection/outcomes and owners: Builds catalogs/tools, Platform rehearsal, independent sharding/PF-02/Azure subjects and pending 4.16 proof.

**Acceptance Criteria:**
- Given original consumers, when candidate support is installed, then locks/defaults/sealed subjects remain unchanged and compatibility passes.
- Given accepted infrastructure, when qualification runs, then all broker and affected routing/token/ACL, actor/reminder, scheduler/placement, snapshot/restart/restore and compatibility checks execute on observed new identities.
- Given a failed/skipped/blocked selected check, when results are recorded, then refresh qualification remains incomplete; production eligibility stays FAIL and selected broker null.

### Review correction requirements (implementation pass 2)

These requirements refine the non-frozen implementation tasks; the approved intent and acceptance remain unchanged.

- `tools/dapr_runtime_qualification.py`: merge any supplied command environment exactly once, then remove conflicting Docker selectors. The real `Run.container` path must have a synthetic positive test, including `env=None` and supplied broker credentials. Preserve the accepted socket/daemon and exclusive allocation checks.
- `tools/dapr_broker_qualification.py`: restrict the candidate to schema 2; require both observed placement/scheduler identities for executed candidate qualification. Bind worker, socket, endpoint and daemon custody to actual command observations and every Docker operation. Compare candidate execution sources with the independently trusted owning checkout, not only two packet-controlled copies. Add resealed downgrade, omitted identity, unrelated custody and retained-lock-plus-both-source substitution tests. Preserve original schema 1 packet interpretation.
- `tools/qualify-dapr-runtime.py`, `tools/qualification-docker.py` and focused tests: admit the loaded candidate tuple before output/infrastructure creation, rather than trusting a filename. Own the xUnit process group and terminate/reap descendants on success, failure, timeout and interruption. Track child-created Docker resources through the pinned adapter by immutable identities and verified ownership; safely clean every owned child resource or record unresolved ownership/cleanup failure. Never report complete cleanup while child processes/resources remain. Test a real synthetic grandchild and fake child-owned Docker resources without using the shared daemon.
- `tools/qualify-dapr-brokers.py`: attempt independent owned-ID cleanup after a per-container failure while custody remains valid. Stop mutation if custody changes; retain every unresolved identity. Test continuation after one removal failure and the full preservation denominator.
- `tools/qualify-internal-actor-admission.py`, `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Actors/ActorCallbackAdmissionProcessTests.cs` and `.github/workflows/dapr-runtime-qualification.yml`: explicitly execute the selected admission/process-replacement regression, forwarding the selected profile/worker and asserting observed runtime/control-image identities. Give this lane its own disposable worker/lease ownership; do not deadlock a nested claimant against the runtime wrapper's held allocation. Retain legacy invocations. Hash unrelated inspection output before any receipt persistence so unrelated credentials never enter retained commands. Add an executed synthetic credential-retention check for selected baseline inspection.
- `.github/workflows/dapr-runtime-qualification.yml`: make the exact historical EventStore tags/source and Builds commit required by `ConsumerMaterializer` available without nested submodule updates. Retain bounded, sanitized compatibility source/process/restore/cleanup witnesses in the uploaded runtime artifact, excluding private credentials and bulky materialized consumer/package trees. Test the new orchestration and witness-selection helpers.

Local re-derivation aid: the superseded implementation's own code is preserved at `/tmp/story-3-21-preservation-pass2-f2fmsdgz` with `manifest.json`. Its known-good pieces may be reused under the KEEP instructions below; it contains the reviewed defects and is not qualification proof. The live implementation code was restored to the initial HEAD before this pass. Versioned public identities, the original lock, documentation and prior verification history were preserved.

### Review correction requirements (implementation pass 3)

- Preserve every pass-2 correction and passing control. In `ExclusiveDocker.run`, apply the owning runner's credential redaction to both normalized and executed receipt arguments; do not overwrite sanitized argv with raw arguments. Test the RabbitMQ add-user credential path. In xUnit diagnostic sanitization, trust only the exact generated `diagnostic-sha256:` plus 64 lowercase hex digits; arbitrary diagnostic strings with that prefix are untrusted.
- Bind the entire candidate input inventory, including the executed probe/proxy and helper sources, to the trusted owning checkout/profile. Reject a resealed retained lock that substitutes helpers or drops inventory. Bind each complete before/after inventory to its own exact command observations, including empty inventories and each resource kind; deleting baseline entries must fail. For executed placement/scheduler observations, retain command references for image extraction, measured executable hash and native launch, rather than accepting approved placeholders alone. Preserve integrity-valid blocked startup observations and original schema 1 compatibility.
- `tools/run-dapr-runtime-lane.py`, the broker/admission owners and focused controls: direct xUnit lanes need parent-side Docker reconciliation after timeout/cancellation, in addition to native descendant cleanup. Durably record exact resource intents/IDs and ownership before/after each create; retain the complete initial inventory before mutation. Bind the parent to the same accepted worker/socket/daemon before child launch, release its lease for the child owner, then reacquire and revalidate custody for independent cleanup after the child exits or is killed. Clean only independently verified owned identities; unresolved creation or changed custody must produce explicit incomplete cleanup. Compare the full initial inventory even when child shutdown was interrupted. Convert actual SIGTERM into controlled cancellation, retain the final result, and do not depend on three seconds being enough for child Docker cleanup. A passing direct lane requires successful child outcomes, process cleanup, Docker cleanup and preservation. Test actual SIGTERM plus a synthetic child resource owner whose cleanup outlasts the supervisor grace; no shared Docker is needed.
- `tools/dapr_runtime_qualification.py`, `tools/qualification-docker.py`: normalize `docker container create/run` aliases before journaling. Implicit named, anonymous, image-declared and `--mount`/equals-form volume creation must either be tracked with demonstrated creation ownership and safely reconciled, or be rejected before the resource-creating command. Never report complete cleanup with an unjournaled volume. Selected fixtures must still have a supported path. Add fake-engine controls for aliases, implicit volumes and exact identity-preserving cleanup.
- Serialize sanitized compatibility witness bytes exactly once, enforce limits against those exact bytes, and write them unchanged. Record separate original commitments and actual retained hashes/sizes; verify the retained manifest against actual files.
- Add execution tests for the installed child adapter with a fake Docker executable and temporary socket: allocation replacement/content changes, socket replacement, daemon changes, and positive commands. Exercise both runtime and direct-lane result entry points with empty, skipped, failed and passing synthetic xUnit reports; require truthful exit codes and retained outcomes.

## Implementation Notes

Implementation checkboxes record delivered code and input validation, not live
qualification or parent-story completion. Status remains `in-progress`.

- Added the explicit approved 1.19.1/1.19.1/1.19.0 profile, verified official
  latest-stable runtime/CLI and SDK 1.19.0 indexes, source tags/commits, release
  checksums/executables, chart and both architecture-specific OCI children.
  Placement/scheduler/Sentry amd64 executable hashes were independently computed
  from their retained child manifests and verified layer bytes without Docker.
- Original `runtime-lock.json` bytes and all 19 of its input hashes are preserved.
  Versioned historical input copies resolve original checkout consumers; schema 1
  packets retain their original paths/interpretation. Schema 2 separately binds
  current capture sources, preventing current tools from masquerading as old proof.
- New captures require an exclusive worker allocation and hold its file lock;
  pin the local socket and daemon; reject conflicts/identity changes; track exact
  container IDs; and compare all baseline container/network/volume specifications
  even after startup/cancellation failure. Selected .NET child Docker commands use
  the same identity-checking adapter. Rejected infrastructure receives no cleanup
  mutation. Unresolved owned custody fails integrity and retains private material.
- Optional immutable C# profiles preserve existing constructors, deconstruction,
  constants and defaults. Explicit fixture selection binds native binaries and
  control images; PublishedCompatibility's default remains its original 1.18.4.
- Independent manual CI jobs install isolated tools, suppress bytecode, build
  package/Release projects and run built xUnit classes (brokers `-explicit only`).
  Selected live skips/empty execution fail. Broker capture, integrity, guarantees
  and production eligibility remain separate outcomes. CI materializes existing
  root submodules at their gitlinks for package-catalog access; no nested/remote
  updates, catalog edits or dependency changes are introduced.


## Spec Change Log

- 2026-11-08, review loop 2: A second review exposed implicit child volume ownership and direct-lane parent reconciliation gaps in the non-frozen orchestration contract. Clarified durable child resource intent/identity receipts, independent parent cleanup and complete preservation after cancellation, supported/rejected volume creation forms, plus the demonstrated receipt/source/inventory/diagnostic corrections above. Restored only this run's live code before re-derivation. **KEEP:** all prior KEEP constraints, verified public identities and protected bytes; all pass-2 environment/custody/schema/source and selected-admission fixes; escaped-descendant/subreaper handling and child resource journal; exact compatibility history preparation and bounded sanitized witness projection; 76 packet/runtime, 11 admission, 6 catalog and 23 C# controls; four clean Debug/source builds; truthful blocked captures and separate qualification/authority results. The parent independently reran all 116 focused tests and lint successfully; C# 23/23 completed with zero skips in 80.858 seconds. Earlier results remain historical, not proof for unverified pass-3 edits.

- 2026-11-08, review loop 1: Review found missing descendant/resource ownership and selected admission execution/witness handling in the non-frozen implementation tasks. Clarified those contracts and the demonstrated environment, packet-validation and cleanup corrections above, avoiding accepted-worker startup failure, false technical PASS, orphaned children and retained unrelated credentials. Restored only this run's live code before re-derivation; no pre-existing user changes were reverted. **KEEP:** preserve verified official runtime/CLI/control-plane/chart identities, SDK and broker versions, all 19 exact historical inputs, unchanged original lock/defaults/constructors/sealed subjects, explicit selection and non-promoting lanes, complete 24-vector denominator, truthful blockers, the passing deterministic controls and documented owner handoffs. Preserve the frozen intent and earlier verification as history; rerun changed checks before recording new results.

## Review Triage Log

Local broker follow-up review (2026-11-08): all three required layers completed;
verification-gap reported no findings and independently passed 116 tests. Each
finding below was checked against the actual producer/validator and existing
triage; none repeats a previously resolved claim at the same location.

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| F-B1 | high | patch | Run.command stores raw inventory inspection output before Run.inventory hashes it; interrupted or malformed inspection can seal unrelated environment credentials. Transform inspection output before receipt persistence. |
| F-B2 | high | patch | owned_docker_operation validates the journal ID but invokes the original supplied name; a replacement name can redirect the mutation. Execute verified immutable container/network IDs. |
| F-B3 | high | patch | The runtime wrapper does not constrain child temporary directories; forced fixture termination can leave transport credentials outside its reconciled private tree. Place child temporary roots inside parent-owned private custody. |
| F-B4 | high | patch | Run.finish ignores SIGTERM only; a real SIGINT aborts reconciliation before cleanup.json and may retain credentials/resources. Suppress repeated cancellation throughout cleanup. |
| F-B5 | medium | patch | Candidate cleanup validation accepts an explicitly false privateMaterialRemoved field while returning technical PASS. Require completed private cleanup in candidate receipts. |
| F-B6 | medium | patch | A newly created extraction container can appear in the command-bound final inventory while an empty ownedResourcesRemaining claim is accepted. Cross-check successful creation IDs against final observed resources. |
| F-B7 | medium | patch | Selected control-plane binaries and launch ports are measured but sidecar endpoint flags are not cross-checked; the positive fixture omits sidecar launches entirely. Bind selected sidecar endpoints to measured control launches. |
| F-B8 | medium | patch | Any HTTP 4xx/5xx pressure response currently establishes negativeConfirmRejected, including an unrelated generic failure. Require attributable pressure/rejected-confirm evidence for selected diagnostics; timeout remains uncertain. |
| F-B9 | medium | patch | boundedSeconds is trusted despite a contradictory 60-second cancellation publication receipt. Cross-check the actual cancellation execution window and reject invalid bounds. |
| F-B10 | medium | patch | Kafka native pressure receipts accept empty earliest/latest output as complete snapshots. Parse expected topic/partition offsets and explicitly retain unavailable group state. |
| F-E1 | high | patch | Independent synthetic reproduction confirms F-B4: SIGINT exits standalone cleanup with code -2, private material remaining and no cleanup receipt. Same root cause as F-B4. |
| F-E2 | medium | patch | ExclusiveDocker.capture strips DOCKER_CONFIG when resolving context, rejecting an otherwise valid lease selected through a custom config. Preserve non-selector Docker configuration while removing endpoint overrides. |

All surviving findings use existing private custody, command observations and
selected-candidate contracts; no intent change or public surface is required.
F-B4/F-E1 share one correction. Frozen intent, historical interpretation and
explicitly unresolved live qualification remain unchanged.


| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| R3-B1 | high | patch | Runtime Redis is created without an explicit pull although local image inspection is now required; selected admission also lacks image preparation. Fresh worker launch is blocked. |
| R3-B2 | high | patch | RouteCatalogDevelopmentRedis supplies no mount for the pinned Redis image data volume, so the selected adapter rejects this existing caller. Provide supported selected-only storage. |
| R3-B3 | medium | patch | Pending network cleanup compares an unresolved name to an ID inventory after inspect failure, permitting false absence. Use exact name reconciliation. |
| R3-B4 | high | patch | The installed adapter forwards non-creation rm without journal ownership checks; the supplied fake-tool reproduction deletes a pre-existing unrelated container. |
| R3-B5 | medium | patch | Container option parsing accepts -l while reserved-label rejection scans only --label, allowing creation with overridden ownership before post-create refusal. |
| R3-B6 | medium | patch | Run loads args.profile but retains ROOT/canonical-profile, so an admitted variant can execute with different recorded lock bytes. Bind actual loaded bytes or reject unsupported variation. |
| R3-B7 | medium | patch | Runtime cleanup starts before Run.finish suppresses SIGTERM; its active handler raises KeyboardInterrupt, which Exception handlers do not catch. Repeated termination can bypass reconciliation/results. |
| R3-B8 | medium | patch | Volume inspection precedes create while --pull=always remains accepted, so mutable replacement can invalidate the inspected volume configuration. Bind the inspected image or reject pulling creation. |
| R3-B9 | high | patch | XML sanitizer hashes text/tail only and leaves name/custom attribute diagnostic values untouched; supplied synthetic credentials remain in attributes. |
| R3-B10 | high | patch | Adapter scans application/container payload arguments for global -c/endpoint selectors, rejecting ordinary /bin/sh -c commands. Restrict transport-option parsing to the global prefix. |
| R3-E1 | high | patch | Same cold-worker missing image preparation as R3-B1. |
| R3-E2 | high | patch | Same installed-adapter unowned mutation path as R3-B4. |
| R3-E3 | medium | patch | Private directory registration is lazy until the first create; a killed child can leave a directory while parent owners=[] reports complete. Register private custody at initialization. |
| R3-V1 | medium | patch | Pre-verified regression gap: C# materialization has no modified-byte, resealed-unapproved-hash or mismatched-version rejection controls; valid live paths cannot detect removal of that guard. |

Third-review root groups: R3-B1/R3-E1 (image preparation), R3-B4/R3-E2 (owned-target mutation). All findings have local corrections using existing custody/source/result contracts; no public API or intent changes are required. Re-engage the pass-3 implementer for minimal patches and focused controls.

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| R2-B1 | high | patch | run overwrites sanitized argv with raw arguments; the reachable RabbitMQ add_user call supplies the disposable password, leaking it to command receipts. |
| R2-B2 | medium | patch | Trusted comparison covers only three modules; the executed probe/proxy remain packet-controlled after lock resealing. Bind the complete trusted input inventory. |
| R2-B3 | medium | patch | Snapshot-to-receipt binding is subset-only; empty retained snapshots trivially satisfy it despite nonempty observed inventories. Require complete corresponding inventories. |
| R2-B4 | medium | patch | Approved control-plane strings are not tied to extraction/hash/native-launch receipts; source inspection confirms those command references are absent. |
| R2-B5 | high | patch | The direct lane installs no SIGTERM handler; default termination bypasses its try/finally while children use separate sessions. |
| R2-B6 | medium | patch | Namespaced container create/run reach the adapter but bypass the helper creation parser and ownership journal. |
| R2-B7 | medium | bad_spec | The child ownership contract does not account for implicit named/image/alternate-syntax volumes; container-only cleanup can report complete while those volumes remain. Clarify supported or rejected creation forms. |
| R2-B8 | low | patch | Witness cap checks compact serialization while write_json writes indented bytes, so recorded and actual retained sizes diverge. Serialize once. |
| R2-B9 | low | patch | The manifest commits original private bytes and omits a digest of the sanitized retained bytes; add explicit retained commitments. |
| R2-B10 | high | patch | Diagnostic strings beginning with the marker bypass sanitization without validating a digest; supplied synthetic private text survives unchanged. |
| R2-E1 | medium | patch | Same namespaced creation/journal bypass as R2-B6, reproduced by the reviewer with a fake engine. |
| R2-E2 | medium | bad_spec | Same unjournaled implicit volume ownership gap as R2-B7; fake container removal leaves the volume while complete is true. |
| R2-E3 | medium | bad_spec | Direct broker/admission Docker owners are inside the process tree killed after a three-second grace, with no independent parent Docker reconciliation. Refine the non-frozen parent/child lifecycle contract. |
| R2-V1 | medium | patch | Pre-verified regression gap: helper tests bypass the installed adapter allocation/socket/daemon checks. Add subprocess adapter controls. |
| R2-V2 | medium | patch | Pre-verified regression gap: neither result entry point is tested with empty/skipped/failed/passing reports. Add synthetic adjudication controls. |

Loopback roots: R2-B7/R2-E2 (implicit volume custody) and R2-E3 (direct-lane independent cleanup). All other corrections are carried into pass-3 implementation requirements. No frozen-intent ambiguity was found.

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| B1 | high | patch | Container startup always forwards env and raw supplies it again; a direct synthetic call reproduced TypeError before launch. |
| B2 | high | patch | ConsumerMaterializer requires tagged root source and SelectedBuilds Git objects; default shallow checkout does not supply them. |
| B3 | high | patch | A candidate fixture downgraded to schema 1 passes with missing custody and incomplete cleanup; reproduced locally. |
| B4 | medium | bad_spec | The xUnit command uses subprocess.run without process-group or child-resource ownership; owner.finish only knows parent-owned entries. Non-frozen orchestration tasks need this lifecycle contract. |
| B5 | medium | patch | The entire owned-container removal loop shares one try; one removal exception skips remaining safe owned IDs. |
| B6 | high | patch | Replacing candidate custody with unrelated endpoint/daemon values still returns technical PASS in the synthetic fixture. |
| B7 | high | patch | The executed candidate positive fixture omits controlPlane and still passes; both observed identities are currently optional. |
| B8 | medium | patch | Substituting both retained capture copies and the retained lock hash passes; reproduced independently. Current-source binding needs the trusted checkout. |
| B9 | medium | patch | Compatibility scratch defaults outside QUALIFICATION_OUTPUT, so the workflow upload omits its detailed witnesses. |
| B10 | high | patch | Admission checks only args.profile.name; an original lock renamed to the candidate name can reach original preparation while advertising candidate selection. |
| B11 | medium | bad_spec | The selected actor-admission branch has no selected C# caller or CI class. Refine non-frozen execution tasks and provide separate worker ownership. |
| E1 | high | patch | Same demonstrated duplicate-env startup failure as B1. |
| E2 | high | patch | Same reproduced schema downgrade as B3. |
| E3 | high | patch | Same demonstrated optional control-plane identities as B7. |
| E4 | medium | bad_spec | Same xUnit descendant lifecycle gap as B4; direct process timeout cannot establish descendant cleanup. |
| E5 | high | patch | Claim pass reproduced the same accepted-infrastructure startup failure as B1; not an additional root cause. |
| V1 | medium | bad_spec | Pre-verified regression gap: nine Python controls and the C# caller use legacy setup; candidate CI excludes the admission process test. Group with B11; the missing ownership/execution contract needs non-frozen task clarification. |
| V2 | high | patch | Selected shared_specs calls run(inspect), which persists raw Config.Env stdout before hashing. The supplied synthetic secret-retention demonstration follows the persisted command path. |

Grouped loopback roots: B4/E4 (descendant custody) and B11/V1 (selected admission execution). Lower patch entries are retained above as re-derivation correction requirements; they were not patched into the superseded code. No frozen-intent ambiguity was found.

## Design Notes

No intent gaps or irreversible actions. Changes span tooling, fixtures, workflows and an optional public profile.

## Verification

- `python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'`; original catalog tests; changed-workflow `actionlint`; `git diff --check`.
- Build individual .NET projects in Debug/source mode locally, Release/packages in CI. Run built xUnit assemblies using `-class`; brokers require `-explicit only`. Record blockers.
- Reuse broker qualification; Server live route catalog/native actor, actor concurrency/tenant isolation, reminder recovery, snapshot reload; and PublishedCompatibility security/restore classes. Bind observed candidate identities; require zero selected live skips.
- Run candidate producer and independent validator separately with `--allow-failures`, normally, and `--require-production-authority`.

Baseline: `python3 -B -m unittest discover -s tools/tests -p test_dapr_broker_qualification.py`: 25/25 passed at the baseline SHA. Docker Desktop is shared; no accepted worker. No resources created or CI run. Candidate unqualified.

### Implementation validation — 2026-11-08

Working HEAD: `b437879df2339692d177774d1f076936da6ebd62`; original spec baseline remains unchanged. No commit,
branch, push, publication, cluster/shared-AppHost start or Docker resource mutation
was performed. CI has not been dispatched, so there is no CI run link yet.

| Command / check | Result |
| --- | --- |
| `python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` | 57/57 PASS, including original 25 packet controls, candidate identities/packets and exclusive-worker/startup/cancellation/sentinel failures |
| `python3 -B -m unittest discover -s tools/tests -p test_route_catalog_ci_tools.py` | 6/6 PASS; sealed catalog CI controls retained |
| `python3 -B -m unittest discover -s tools/tests -p test_qualify_internal_actor_admission.py` | 9/9 PASS, including actual owned-process signal/owner-loss cleanup |
| `dotnet build tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Hexalith.EventStore.Server.LiveSidecar.Tests.csproj -c Debug -p:UseHexalithProjectReferences=true -p:UseNuGetDeps=false -m:1` | PASS, 0 warnings/errors |
| Same Debug/source build for `tests/Hexalith.EventStore.AppHost.Tests/Hexalith.EventStore.AppHost.Tests.csproj` | PASS, 0 warnings/errors |
| Same Debug/source build for `tests/Hexalith.EventStore.PublishedCompatibility.Tests/Hexalith.EventStore.PublishedCompatibility.Tests.csproj` | PASS, 0 warnings/errors |
| Same Debug/source build for `tests/Hexalith.EventStore.IntegrationTests/Hexalith.EventStore.IntegrationTests.csproj` (final incremental run adds `--no-restore`) | PASS, 0 warnings/errors |
| `dotnet tests/Hexalith.EventStore.AppHost.Tests/bin/Debug/net10.0/Hexalith.EventStore.AppHost.Tests.dll -class '*DevelopmentRouteCatalogRuntimeProfileTests' -class '*DevelopmentRouteCatalogAspireTests'` | 23/23 PASS, 0 skipped/not-run |
| `actionlint .github/workflows/dapr-broker-qualification.yml .github/workflows/dapr-runtime-qualification.yml` | PASS |
| `git diff --check` | PASS |
| SHA-256/byte comparison with HEAD of original lock, `ci.yml`, `integration.yml`, `docs/ci.md`; all 19 historical input hashes | PASS, original lock remains `326a24228313b4f76428f3091bfa449ba00c6a37fc4bdca55fb78409ab433238` |

The first LiveSidecar build used `--no-restore` and failed with CS1704 because
existing assets mixed Tenants source and package assemblies. Re-running the exact
Debug/source command above with restore passed; no build gate was weakened.
Initial implementation-only CA1416/CA1822 diagnostics were fixed before the passing
builds. An importlib-based actor-admission test exposed a helper import-path issue;
it was fixed and its nine controls pass.

Candidate producer command (exit 1):

```bash
QUALIFICATION_DAPRD=/tmp/eventstore-dapr1191-tools/runtime/daprd PATH=/tmp/eventstore-dapr1191-tools/cli:$PATH python3 -B tools/qualify-dapr-brokers.py --profile deploy/dapr/qualification/runtime-lock-1.19.1.json --output /tmp/story-3-21-candidate-blocked-20261108-verified
```

All 24 vectors recorded `infrastructure-blocker`: **exclusive disposable-worker
allocation is required before mutation**. Only Docker context/daemon-ID reads ran;
no container/image/volume/network mutation or rejected-endpoint cleanup ran.
Private temporary material was removed, owned resources remaining were empty.

Independent commands against `/tmp/story-3-21-candidate-blocked-20261108-verified`:

- `python3 -B tools/validate-dapr-broker-qualification.py /tmp/story-3-21-candidate-blocked-20261108-verified --allow-failures`: exit 0, integrity PASS; technical qualification FAIL, all 24 blocked vectors retained.
- Same validator without flags: exit 1, technical qualification FAIL.
- Same validator with `--require-production-authority`: exit 1, production eligibility FAIL; authenticated AD-26 Architecture/Platform records, Story 3.19 profile/publication binding, Kubernetes rehearsal/restore and Story 4.16 proof remain absent.

Raw output and the packet stay under `/tmp/story-3-21-*`; no run output is committed.
The live broker guarantees, selected routing/security/actor/reminder/scheduler/
placement/snapshot/restart/restore/compatibility classes and CI executions remain
**unexecuted or blocked**, not passed by these deterministic checks. Builds shared
catalog/tool adoption and Platform composed Kubernetes rehearsal/restore remain
owner handoffs. Independent sharding/PF-02/Azure subjects and Story 4.16 re-proof
remain pending. Parent 3.21 stays in progress; candidate qualification remains
incomplete; production eligibility is FAIL and selected broker is null.

Selected runtime-wrapper admission was also exercised without allocation (exit 1):

```bash
QUALIFICATION_DAPRD=/tmp/eventstore-dapr1191-tools/runtime/daprd PATH=/tmp/eventstore-dapr1191-tools/cli:$PATH python3 -B tools/qualify-dapr-runtime.py --profile deploy/dapr/qualification/runtime-lock-1.19.1.json --output /tmp/story-3-21-runtime-blocked-20261108 --assembly tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll --class '*RouteCatalogHostedLiveTests' --class '*ActorConcurrencyConflictTests' --class '*ActorTenantIsolationTests' --class '*ReminderRecoveryLiveSidecarTests' --class '*FoldedSnapshotReloadLiveSidecarTests'
```

`regression-results.json` records the same missing-exclusive-worker blocker, zero
executed classes, technical qualification FAIL and production eligibility FAIL.
Cleanup completed; only read-only Docker admission commands ran. Regression
receipts are distinct from the complete broker packet and never masquerade as it.


### Implementation pass 2 validation — 2026-11-08

Re-derived the preserved implementation and corrected the review-loop defects.
The execution checkboxes above record delivered code/input validation only.
The frozen intent, original baseline, previous verification and `in-progress`
status are preserved. Working HEAD remains
`b437879df2339692d177774d1f076936da6ebd62`; no Git mutation, publication,
production/shared-AppHost start, submodule/catalog/dependency update or shared
Docker resource mutation was performed. CI has not been dispatched.

- Docker command environments merge once, including explicit `env=None` and
  broker credentials, before conflicting selectors are removed. Accepted worker
  allocation contents/inode, socket identity and daemon are rechecked. Candidate
  packets require schema 2, both placement/scheduler observations for executed
  results, command-bound custody and execution-source comparison with the
  independently trusted owning checkout. Original schema 1 interpretation stays
  intact.
- Cleanup attempts every independently owned container after a removal failure;
  custody loss stops further mutation and retains each unresolved ID. The xUnit
  wrapper owns a process group, uses Linux subreaper and process start identities
  to track escaped sessions, and terminates/reaps descendants on every exit path.
  The pinned child Docker adapter journals resource creation and verifies immutable
  container/network IDs and volume creation/owner commitments before cleanup.
  Unresolved child processes/resources fail cleanup and retain private custody.
- The admission process-replacement C# test forwards selected profile/worker,
  asserts observed runtime/control-image identities and checks replacement-sidecar
  observations. Its CI lane owns a separate disposable worker and allocation,
  avoiding nested lock claims. Unrelated baseline inspection is hashed before any
  receipt persistence, covering containers, networks and volumes.
- Compatibility orchestration supplies the three historical EventStore tags,
  selected source and exact Builds commit without nested updates. Private scratch
  remains outside the uploaded artifact; bounded source/process/restore/cleanup
  witnesses are projected into `compatibility-witnesses/`, with diagnostic strings
  committed by hash and private/materialized consumer/package trees excluded.

| Command / check | New result |
| --- | --- |
| `python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` | 76/76 PASS, including legacy packet controls; resealed downgrade/source/custody/identity corruption; real container environment forwarding; independent cleanup; inherited/escaped real grandchildren on success/failure/timeout/interruption; fake child Docker resources; orchestration/witness projection |
| `python3 -B -m unittest discover -s tools/tests -p test_qualify_internal_actor_admission.py` | 11/11 PASS, including executed selected baseline credential-retention and renamed-original-profile rejection controls |
| `python3 -B -m unittest discover -s tools/tests -p test_route_catalog_ci_tools.py` | 6/6 PASS |
| `dotnet build tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Hexalith.EventStore.Server.LiveSidecar.Tests.csproj -c Debug -p:UseHexalithProjectReferences=true -p:UseNuGetDeps=false -m:1` | PASS, zero warnings/errors |
| Same Debug/source build for AppHost.Tests, PublishedCompatibility.Tests and IntegrationTests individually | PASS, zero warnings/errors in each |
| `dotnet tests/Hexalith.EventStore.AppHost.Tests/bin/Debug/net10.0/Hexalith.EventStore.AppHost.Tests.dll -class '*DevelopmentRouteCatalogRuntimeProfileTests' -class '*DevelopmentRouteCatalogAspireTests'` | 23/23 PASS, zero skipped/not-run |
| `actionlint .github/workflows/dapr-broker-qualification.yml .github/workflows/dapr-runtime-qualification.yml` | PASS |
| `git diff --check`; original lock/sealed-input byte comparisons; all 19 historical input hashes | PASS; original lock SHA-256 remains `326a24228313b4f76428f3091bfa449ba00c6a37fc4bdca55fb78409ab433238` |

Final pass-2 blocker captures are under
`/tmp/story-3-21-pass2-final-blocked-9idbugo2/` (raw output remains external).
Using `QUALIFICATION_DAPRD=/tmp/eventstore-dapr1191-tools/runtime/daprd` and
`PATH=/tmp/eventstore-dapr1191-tools/cli:$PATH`, with no worker allocation:

```bash
python3 -B tools/qualify-dapr-brokers.py --profile deploy/dapr/qualification/runtime-lock-1.19.1.json --output /tmp/story-3-21-pass2-final-blocked-9idbugo2/broker
python3 -B tools/validate-dapr-broker-qualification.py /tmp/story-3-21-pass2-final-blocked-9idbugo2/broker --allow-failures
python3 -B tools/validate-dapr-broker-qualification.py /tmp/story-3-21-pass2-final-blocked-9idbugo2/broker
python3 -B tools/validate-dapr-broker-qualification.py /tmp/story-3-21-pass2-final-blocked-9idbugo2/broker --require-production-authority
python3 -B tools/qualify-dapr-runtime.py --profile deploy/dapr/qualification/runtime-lock-1.19.1.json --output /tmp/story-3-21-pass2-final-blocked-9idbugo2/runtime --assembly tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll --class '*RouteCatalogHostedLiveTests'
python3 -B tools/qualify-internal-actor-admission.py --profile deploy/dapr/qualification/runtime-lock-1.19.1.json --evidence /tmp/story-3-21-pass2-final-blocked-9idbugo2/admission
```

The producer exits 1 and records all 24 vectors as infrastructure blockers:
`exclusive disposable-worker allocation is required before mutation`. Independent
validator exits are respectively 0, 1 and 1: integrity PASS, technical qualification
FAIL and production eligibility FAIL. Runtime and selected admission exit 1 with
zero executed selected checks and successful private/owned cleanup. Captured
Docker commands are exclusively context/daemon reads; no rejected endpoint receives
cleanup mutation. These deterministic controls and blocked captures establish no
live runtime/broker guarantee.

The selected broker, routing/security, admission/process replacement, actors,
reminders, scheduler/placement, snapshots and compatibility/restore lanes still
need execution on an accepted disposable worker, with zero selected live skips.
The new CI jobs have not run. Builds catalog/tool adoption, Platform composed
Kubernetes rehearsal/restore, independent sharding/PF-02/Azure subjects and Story
4.16 runtime-minor proof remain pending. Candidate qualification is incomplete;
production eligibility stays FAIL, selected broker stays null, and parent 3.21
stays in progress.

### Parent verification and matrix audit — implementation pass 2

The parent reran 76/76 packet/runtime tests, 11/11 admission tests, 6/6 catalog tests, actionlint for both manual workflows and `git diff --check`; all passed. The real descendant lifecycle and three child-resource controls were also independently exercised before the full pass. Matrix coverage is present in executed identity corruption/positive controls (candidate identities), original packet/profile controls (legacy behavior), worker custody controls (endpoint/exclusivity/daemon changes), startup/cancellation/process/resource preservation controls (owned cleanup), and rejected/blocked packet plus real preflight refusals (truthful incomplete qualification). The selected live checks remain blocked by unavailable exclusive infrastructure, as recorded above.

### Implementation pass 3 validation — 2026-11-08

Preserved the complete pass-2 implementation and corrected all pass-3 requirements.
Execution checkboxes record delivered code/input validation only. The frozen intent,
original baseline and earlier verification remain unchanged. Working HEAD remains
`b437879df2339692d177774d1f076936da6ebd62`. No Git mutation, publication,
production/shared-AppHost start, dependency/catalog/submodule update or shared
Docker resource mutation was performed. CI has not been dispatched; there is no
new CI run link. The candidate lock binds 73 current inputs and has SHA-256
`dc4a35f482e9ff9f75c87156f5aca22f262e545292fe2878866b6f72575f9466`.

- Both normalized and executed Docker arguments retain the owning runner's
  credential redaction, including RabbitMQ `add_user`. Candidate input and tool
  inventories are compared completely with the trusted owning checkout/profile.
  Independent before/after inventory chains cover every resource kind and empty
  lists; deleting entries or reusing earlier observations fails. Executed control
  identities bind image creation/extraction, measured executable and native launch.
  Original schema 1 packets still validate with POSIX `fcntl` unavailable.
- Direct xUnit lanes bind the initial worker/socket/daemon and full baseline,
  release the lease for the child, then reclaim/revalidate the same custody before
  independent cleanup. Atomic, fsynced child journals retain absence checks,
  creation intents, ownership tokens, IDs and private-directory identities. SIGTERM
  enters controlled cancellation. A real synthetic child whose cleanup sleeps
  15 seconds is killed after the native grace; the parent still reconciles its
  exact Docker identity and private directory and preserves every baseline resource.
  Changed custody or unresolved ownership explicitly fails cleanup.
- The installed adapter normalizes namespaced create/run, admits explicit binds,
  tmpfs and independently measured journal-owned volumes, and rejects implicit or
  uncovered image volumes before creation. Internal owners explicitly use tmpfs
  for unused image scratch paths. Unsupported global/bulk commands cannot bypass
  the journal. Actual subprocess controls cover allocation replacement/content,
  socket replacement, daemon changes and positive identity-preserving cleanup.
- Compatibility witnesses are serialized once; limits, retained hashes and sizes
  describe those exact written bytes and the manifest is verified against files.
  Only exact generated diagnostic digests are trusted. Both result entry points
  reject empty/skipped/failed reports, accept passing synthetic reports only after
  successful cleanup, and replace interrupted XML containing synthetic private text
  with digest-only failed-report witnesses.

| Command / check | Pass-3 result |
| --- | --- |
| `python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` | 93/93 PASS; independent parent rerun 93/93 PASS in 14.264 seconds |
| `python3 -B -m unittest discover -s tools/tests -p test_qualify_internal_actor_admission.py` | 11/11 PASS; independent parent rerun PASS |
| `python3 -B -m unittest discover -s tools/tests -p test_route_catalog_ci_tools.py` | 6/6 PASS; independent parent rerun PASS |
| `actionlint .github/workflows/dapr-broker-qualification.yml .github/workflows/dapr-runtime-qualification.yml` | PASS; independent parent rerun PASS |
| `git diff --check` | PASS; independent parent rerun PASS |
| Parent frozen-block/protected-subject/historical-input/submodule audit | PASS; original lock, `ci.yml`, `integration.yml`, `docs/ci.md`, all 19 historical hashes and existing gitlinks preserved |
| Parent comparison of the 13 restored C# files with pass-2 preservation | Exact byte matches; four clean Debug/source builds and 23/23 zero-skip AppHost tests above remain retained evidence, not newly rerun C# checks |

The parent executed this correctly quoted missing-allocation capture (exit 1):

```bash
env -u QUALIFICATION_EXCLUSIVE_WORKER QUALIFICATION_DAPRD=/tmp/eventstore-dapr1191-tools/runtime/daprd PATH="/tmp/eventstore-dapr1191-tools/cli:$PATH" python3 -B tools/qualify-dapr-brokers.py --profile deploy/dapr/qualification/runtime-lock-1.19.1.json --output /tmp/story-3-21-parent-pass3-blocked-20261108
```

All 24 vectors record `exclusive disposable-worker allocation is required before
mutation`. Independent validator commands against that directory return 0 with
`--allow-failures` (integrity PASS, technical qualification FAIL), 1 without flags,
and 1 with `--require-production-authority`. Captured Docker commands are only
context inspection and pinned daemon-ID reads. Cleanup is complete, no owned
resources remain and private material is removed. The parent's initial unquoted
PATH attempt exited 127 in `env` before producer startup; the quoted command above
is the actual qualification capture.

Selected runtime and admission commands were also run with the same isolated
tool environment and no worker allocation:

```bash
python3 -B tools/qualify-dapr-runtime.py --profile deploy/dapr/qualification/runtime-lock-1.19.1.json --output /tmp/story-3-21-pass3-blocked-qszm2sjm/runtime --assembly tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll --class '*RouteCatalogHostedLiveTests'
python3 -B tools/qualify-internal-actor-admission.py --profile deploy/dapr/qualification/runtime-lock-1.19.1.json --evidence /tmp/story-3-21-pass3-blocked-qszm2sjm/admission
```

Both exit 1 for the same missing-allocation blocker, execute zero selected checks
and retain successful private/owned cleanup. Runtime results retain technical and
production FAIL with selected broker null; admission retains qualification false
and cleanup true. These captures establish no live guarantee.

Raw output stays under the two `/tmp/story-3-21-*` paths above. All selected live
broker, routing/security, admission/process replacement, actor/reminder,
scheduler/placement, snapshot/restart/restore and compatibility checks still need
an accepted disposable worker and zero selected live skips. CI remains unexecuted.
Builds catalog/tool adoption, Platform composed Kubernetes rehearsal/restore,
independent sharding/PF-02/Azure subjects and Story 4.16 runtime-minor proof remain
owner handoffs. Candidate qualification remains incomplete; production eligibility
stays FAIL, selected broker stays null and parent Story 3.21 stays in progress.

### R3 follow-up corrections and final verification — 2026-11-08

The following implementation corrections supersede the earlier pass-3 code/hash
subject while preserving its verification as history. The frozen intent, original
baseline and parent story remain unchanged and `in-progress`.

| Patch | Resolution | Focused evidence |
| --- | --- | --- |
| R3-1: cold selected image cache | Runtime Redis and every selected admission image are explicitly pulled by immutable reference before inspection/creation; legacy admission keeps its original image invocation. The executed cold-cache control also exposed and fixed missing admission custody-command receipts. | Actual fake-engine cold-cache admission preparation; cold-cache runtime entry-point controls |
| R3-2: selected Redis fixture storage | Selected route-catalog Redis adds explicit `/data` tmpfs, retaining its ephemeral behavior and original unselected arguments. | LiveSidecar Debug/source build; supported tmpfs adapter controls |
| R3-3: unresolved network name | Pending networks without an ID reconcile against exact network names; failed inventories remain unresolved. | Pending-network inspection-failure control |
| R3-4: unrelated mutation targets | Installed-adapter mutations require an exact measured journal identity and verified ownership; unsupported mutations are rejected. | Installed-adapter owned mutation and unrelated rm/stop/exec/copy controls |
| R3-5: short ownership labels | Reserved ownership labels are checked through normalized `--label`/`-l` options, including equals forms, before creation. | Short-option ownership override controls |
| R3-6: executed/retained profile mismatch | The runner retains the exact loaded profile bytes at the canonical retained path, including admitted topic/OpenBao variants; original packet interpretation is preserved. | Candidate and legacy variant byte-retention controls |
| R3-7: repeated cleanup cancellation | The entire runtime cleanup block suppresses repeated SIGTERM/SIGINT before witness retention or reconciliation begins. | Real repeated SIGTERM during cleanup retains final failed qualification and successful cleanup |
| R3-8: invalidating image pull | Mutable-image `--pull=always` is rejected before inspection/creation can be invalidated. | Mutable always-pull control |
| R3-9: XML attributes | Closed result values and bounded numeric measurements remain readable; identity attributes become commitments and custom diagnostic attributes are discarded. | Synthetic-secret parameter/custom-attribute control with valid-result adjudication |
| R3-10: command payload flags | Docker global selectors are parsed only before the command; shell payload `-c` is accepted. | Installed create/exec shell-payload controls |
| R3-11: pre-create private custody | Broker/admission owners register private-directory identity during initialization; interrupted children without registration remain explicitly unresolved. | Actual SIGTERM before the first Docker create reconciles the registered private directory |
| R3-12: selected binary rejection | The materialization path has a focused internal source/version seam and rejects modified bytes, a self-resealed unapproved hash and a mismatched receipt version before copying the rejected executable. | New `QualificationSelectedRuntimeTests`: 3/3 PASS, zero skipped/not-run |
| R3-13: candidate source binding | Only candidate input hashes were refreshed, adding the changed Redis fixture and new materialization-test source; original/protected subjects remain intact. | All 75 candidate inputs and original-input preservation audits PASS |

Implementation-side focused Python selection passed **34/34** controls. The two
affected projects built successfully with zero warnings/errors using:

```bash
dotnet build tests/Hexalith.EventStore.PublishedCompatibility.Tests/Hexalith.EventStore.PublishedCompatibility.Tests.csproj -c Debug -p:UseHexalithProjectReferences=true -p:UseNuGetDeps=false -m:1 --no-restore
dotnet build tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Hexalith.EventStore.Server.LiveSidecar.Tests.csproj -c Debug -p:UseHexalithProjectReferences=true -p:UseNuGetDeps=false -m:1 --no-restore
dotnet tests/Hexalith.EventStore.PublishedCompatibility.Tests/bin/Debug/net10.0/Hexalith.EventStore.PublishedCompatibility.Tests.dll -class '*QualificationSelectedRuntimeTests'
```

The last command passed 3/3 tests with zero skips. Broader verification was left to
the parent, which independently reported these final results:

| Command / check | Final result |
| --- | --- |
| `python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` | 103/103 PASS in 20.393 seconds |
| `python3 -B -m unittest discover -s tools/tests -p test_qualify_internal_actor_admission.py` | 11/11 PASS |
| `python3 -B -m unittest discover -s tools/tests -p test_route_catalog_ci_tools.py` | 6/6 PASS |
| Built `QualificationSelectedRuntimeTests` command above | 3/3 PASS, zero skips |
| `actionlint .github/workflows/dapr-broker-qualification.yml .github/workflows/dapr-runtime-qualification.yml`; `git diff --check` | PASS |
| Frozen intent, original lock/`ci.yml`/`integration.yml`/`docs/ci.md`, all 19 historical hashes and existing gitlinks | PASS, preserved |
| All 75 candidate inputs, including the changed fixture and new C# test source | PASS; candidate lock SHA-256 `997af6c192dc74fdcb1d7ed95fc79fb87844e8587558711f241799e0fc7429ea` |

The parent ran a fresh producer with the isolated verified tools, no exclusive
allocation and output `/tmp/story-3-21-parent-final-blocked-20261108`. It exited 1;
all 24 vectors retain the missing-exclusive-allocation infrastructure blocker.
Independent validator exits are 0 with `--allow-failures` (integrity PASS,
technical qualification FAIL), 1 without flags and 1 with
`--require-production-authority`. Only Docker context/info reads were executed;
cleanup completed, no owned resources remain and private material was removed.

No exclusive worker has been verified; the owner does not know whether one is
available. Selected live qualification and CI remain incomplete, with no new CI
run link or live guarantee. The unchanged Builds/Platform, Kubernetes/restore,
independent sharding/PF-02/Azure and Story 4.16 handoffs remain pending. Production
eligibility remains FAIL, selected broker remains null and Story 3.21 remains
`in-progress`. No source/workflow/hash change followed the final verification.

### Parent matrix audit — implementation pass 3 before R3 patches (historical)

All matrix rows have executed passing controls: official identity/architecture/chart corruptions and approved positive controls; original schema/profile/import compatibility; endpoint/allocation/daemon/socket refusal and installed-adapter subprocess controls; startup, actual SIGTERM, inherited/escaped descendant, independent Docker/private cleanup and complete inventory preservation controls; and empty/skipped/failed/partial-report plus all-24-vector blocker controls. The parent reran 93/93 packet/runtime, 11/11 admission, 6/6 catalog tests and both-workflow lint/whitespace checks successfully. All 13 C# change files exactly match the pass-2 sources already built in four Debug/source projects and tested at 23/23 with zero skips. These deterministic controls and truthful refused captures do not establish live candidate qualification.

### Final parent disposition after R3 patches

The final parent execution passed 103 packet/runtime, 11 admission, 6 catalog and 3 C# materialization tests; the unchanged AppHost/profile code retains the earlier independent 23/23 result (146 focused tests across the final verified sources). PublishedCompatibility and LiveSidecar Debug/source builds were refreshed successfully after the C# patches; the earlier AppHost and IntegrationTests builds remain unchanged evidence. Both workflow lint and final whitespace/preservation/input-hash checks pass. Every third-review finding has a recorded local resolution; no findings were deferred. The final code diff is retained locally at `/tmp/story-3-21-build-final.diff`.

The older parent audit immediately above predates the R3 patches; its 93-test and 13-file equality statements are historical and are superseded by the final R3 verification table and this disposition. No live matrix was executed on accepted infrastructure. The spec and parent sprint row stay `in-progress`; the generic workflow done/review transition and commit are not applied because the approved story still requires live qualification and forbids Git mutations. No commit, push, publication, production action or CI dispatch was performed.

### Current-HEAD verification and allocation inspection — 2026-11-08

At HEAD `07f5ef132deb17d45d7209357f8ac89ef39bc557`, the existing implementation
already contains the specified R3 corrections. No implementation, workflow or lock
change was needed. This append preserves the frozen intent and earlier evidence.
Exact commands, exit codes, fresh logs and blocked packets are retained externally
under `/tmp/story-3-21-current-head-verification-ncjqjuwq/` (`verification.json`
and `commands.json`). CI was not dispatched; no new CI run link exists.

| Command / check | Current result |
| --- | --- |
| `python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` | 103/103 PASS in 20.576 seconds |
| `python3 -B -m unittest discover -s tools/tests -p test_qualify_internal_actor_admission.py` | 11/11 PASS |
| `python3 -B -m unittest discover -s tools/tests -p test_route_catalog_ci_tools.py` | 6/6 PASS |
| `dotnet build tests/Hexalith.EventStore.AppHost.Tests/Hexalith.EventStore.AppHost.Tests.csproj -c Debug -p:UseHexalithProjectReferences=true -p:UseNuGetDeps=false -m:1 --no-restore` | PASS, zero warnings/errors |
| `dotnet tests/Hexalith.EventStore.AppHost.Tests/bin/Debug/net10.0/Hexalith.EventStore.AppHost.Tests.dll -class '*DevelopmentRouteCatalogRuntimeProfileTests' -class '*DevelopmentRouteCatalogAspireTests'` | 23/23 PASS, zero skipped/not-run, 80.898 seconds |
| `dotnet tests/Hexalith.EventStore.PublishedCompatibility.Tests/bin/Debug/net10.0/Hexalith.EventStore.PublishedCompatibility.Tests.dll -class '*QualificationSelectedRuntimeTests'` | 3/3 PASS, zero skipped/not-run |
| `actionlint .github/workflows/dapr-broker-qualification.yml .github/workflows/dapr-runtime-qualification.yml`; `git diff --check` | PASS |
| Original/candidate input audit; protected-subject comparison with frozen `f14d56ea917dd33a552742226d6d7ee65f5e1236` | All 19 original and 75 candidate hashes match; original lock, `ci.yml`, `integration.yml` and `docs/ci.md` unchanged |

Read-only inspection found `QUALIFICATION_EXCLUSIVE_WORKER` unset,
`/tmp/qualification-worker.json` absent, no configured qualification/Docker selector
variables and no GitHub-hosted runner environment. Docker context `default`
resolves to canonical local socket `unix:///run/docker.sock`, daemon
`afcd365d-1578-410b-af0b-98550207ef1c`. These observations do not establish exclusive
worker ownership; no allocation document was created and no shared resource was
mutated. The isolated runtime and CLI executable hashes match the candidate lock.

With `QUALIFICATION_EXCLUSIVE_WORKER` unset,
`QUALIFICATION_DAPRD=/tmp/eventstore-dapr1191-tools/runtime/daprd` and
`PATH="/tmp/eventstore-dapr1191-tools/cli:$PATH"`, fresh commands were:

```bash
python3 -B tools/qualify-dapr-brokers.py --profile deploy/dapr/qualification/runtime-lock-1.19.1.json --output /tmp/story-3-21-current-head-verification-ncjqjuwq/broker
python3 -B tools/qualify-dapr-runtime.py --profile deploy/dapr/qualification/runtime-lock-1.19.1.json --output /tmp/story-3-21-current-head-verification-ncjqjuwq/runtime --assembly tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll --class '*RouteCatalogHostedLiveTests'
python3 -B tools/qualify-internal-actor-admission.py --profile deploy/dapr/qualification/runtime-lock-1.19.1.json --evidence /tmp/story-3-21-current-head-verification-ncjqjuwq/admission
```

All three exit 1 for `exclusive disposable-worker allocation is required before
mutation`. The producer retains all 24 blocked vectors; runtime/admission execute
zero selected checks. Independent broker validation exits 0 with
`--allow-failures` (integrity PASS, technical qualification FAIL), 1 without flags
and 1 with `--require-production-authority`. Broker/runtime Docker receipts contain
only context inspection and pinned daemon-ID reads. All three cleanup results pass;
no owned resources remain and private material is removed.

Accepted exclusive-worker execution and CI remain the acceptance gap. Existing
Builds/Platform, Kubernetes rehearsal/restore, independent sharding/PF-02/Azure and
Story 4.16 handoffs remain pending. Candidate qualification stays incomplete,
production eligibility stays FAIL, selected broker stays null and Story 3.21 stays
`in-progress`. Only this verification record changed; no Git mutation, publication,
production/shared-AppHost start, dependency/catalog/submodule update or shared
Docker resource mutation was performed.

### GitHub-hosted qualification and local setup corrections — 2026-11-08

The user authorized the existing qualification workflows. Both ran against
`e967e4b8209c429f796d2708f4188f9f44d299eb` on exclusive GitHub-hosted Ubuntu
workers, which generated their allocation files and bound their local Docker
socket/daemon identities. This supersedes the missing-worker blocker for these
CI executions; the shared local environment remains unallocated.

```bash
gh workflow run dapr-broker-qualification.yml --repo Hexalith/Hexalith.EventStore --ref main -f profile=1.19.1
gh workflow run dapr-runtime-qualification.yml --repo Hexalith/Hexalith.EventStore --ref main
```

| CI run / lane | Observed result |
| --- | --- |
| [Broker qualification](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/42518713706) | Workflow FAIL. Preliminary controls 103/103 PASS; all 24 broker vectors blocked during OpenBao startup. Producer-directory integrity PASS; technical qualification FAIL and production eligibility FAIL. |
| [Runtime qualification](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/42518724040): actor admission | Live selected test 1/1 PASS, zero skipped/not-run. Process/Docker cleanup and complete initial-inventory preservation PASS. |
| Same runtime run: durable broker fixture | Selected C# capture test 0/1, zero skipped/not-run; OpenBao startup blocks all broker observations. Independent parent process/Docker cleanup and preservation PASS. |
| Same runtime run: routing/actors/snapshots and compatibility/security/restore | Both FAIL during OpenBao setup; zero selected classes execute. Cleanup and preservation PASS. |
| All four runtime jobs | Preliminary controls 103 packet/runtime + 11 admission + 6 catalog PASS per job. Each package/Release project build passes with zero warnings/errors. |

The pinned OpenBao image runs as `openbao`. The adapter covers its unused image
volumes with root-owned tmpfs; its entrypoint then exits with
`chown: /openbao/logs: Operation not permitted`. Port inspection consequently
fails. All owned resources and private material were removed, and every reported
baseline specification was preserved. The downloaded broker artifact also omits
its two manifest-bound `inputs/.github/workflows/` files: independent validation
with `--allow-failures` exits 1 with `missing retained file:
inputs/.github/workflows/dapr-broker-qualification.yml`. Passing validation in the
producer directory does not establish integrity of that incomplete upload.

Local corrections use the pinned image's supported `SKIP_CHOWN=1` while retaining
its default nonroot user, entrypoint, tmpfs and existing `/data` bind. Both uploads
include hidden files within their existing sanitized `QUALIFICATION_OUTPUT` scope.
Two regression controls execute the ownership-gate failure beside successful
initialization/owned cleanup, and transport a packet through the configured
hidden-file selection before independent validation and missing-file rejection.
Only the four changed candidate input hashes were refreshed; original subjects
and all other lock fields are preserved.

- `python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'`: **105/105 PASS**, 23.111 seconds.
- `actionlint .github/workflows/dapr-broker-qualification.yml .github/workflows/dapr-runtime-qualification.yml` and `git diff --check`: PASS.
- All 19 historical and 75 candidate input hashes match; protected inputs match the frozen baseline. Candidate lock SHA-256: `7e8ce8383dfd942b185b8faa0b53e6d197c557492f3b143858e18ef40a29135b`.

Raw CI logs/downloads remain outside the repository at
`/tmp/story-3-21-ci-20261108-f35zYG/`. The local corrections have not run in CI;
publication requires overriding the frozen Git-mutation prohibition. No commit,
push, production/shared-AppHost action or shared Docker mutation was performed.
Qualification remains incomplete, production eligibility FAIL, selected broker
null and Story 3.21 `in-progress`.

The user subsequently authorized committing/pushing these local setup corrections
and rerunning both qualification workflows. This scoped Git/CI authorization does
not authorize production changes, broker selection or story completion.

### Pushed setup fixes and completed hosted reruns — 2026-11-08

The approved fixes were committed and pushed as
`af9735b2e6fbcfc868051eee8d88ce40110cfefc`. Both commands above were rerun after
`main` advanced to `cab8363c2b6e2c0588efc8ca9c2e09fab0006841`, which includes the
fixes; that latter SHA is the actual tested source. The candidate lock remains
`7e8ce8383dfd942b185b8faa0b53e6d197c557492f3b143858e18ef40a29135b`.

| Completed CI run / lane | Observed result |
| --- | --- |
| [Standalone broker qualification](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/42519692881) | Capture/integrity PASS; Kafka 12/12 and RabbitMQ 9/12, **21/24** scenarios PASS. Technical qualification FAIL for RabbitMQ rotation, cancellation/backpressure and missing bindings. |
| [Runtime qualification](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/42519695111): routing/actors/snapshots | PASS: routing/security 8, actor concurrency 3, tenant isolation 2, reminder recovery 1, snapshot reload 1; **15/15**, zero skipped/not-run. |
| Same runtime run: actor admission | PASS: **1/1** live process-replacement test, zero skipped/not-run; selected runtime and placement/scheduler identities observed. |
| Same runtime run: compatibility/security/restore | PASS: **2/2**, zero skipped/not-run. Downloaded bounded compatibility witnesses pass independent retained-byte/inventory validation. |
| Same runtime run: durable broker fixture | C# capture **1/1 PASS**, zero skipped/not-run. Its independent broker packet has Kafka 10/12 and RabbitMQ 9/12, **19/24** scenarios PASS. Technical qualification FAIL also includes Kafka rotation and cancellation/backpressure, so the lane and overall runtime workflow FAIL. |
| Preliminary checks | Standalone 105/105 packet/runtime controls PASS; each runtime job passes 105 packet/runtime + 11 admission + 6 catalog controls. All four package/Release builds PASS. |

Every completed lane reports successful owned process/resource cleanup, private
material removal and complete initial-inventory preservation. Both downloaded
broker packets now retain their hidden inputs and independently validate with:

```bash
python3 -B tools/validate-dapr-broker-qualification.py /tmp/story-3-21-ci-20261108-f35zYG/rerun/broker-artifacts/story-3-21-sanitized-non-authorizing-receipts --allow-failures
python3 -B tools/validate-dapr-broker-qualification.py /tmp/story-3-21-ci-20261108-f35zYG/rerun/runtime-broker/packet --allow-failures
```

Both exit 0 for integrity while retaining technical qualification FAIL. The
standalone validator without flags and with `--require-production-authority`
each exits 1. Capture acceptance never converts these failures into qualification.

The retained failures require further diagnosis and owner action:

- RabbitMQ rotation: new credentials work, but the stale connection times out
  with synthetic status 599; affirmative denial remains unproven.
- RabbitMQ pressure: eight publishes return 204, but four acknowledged IDs are
  absent from final readback. The test policy incorrectly targets
  `^qualification[.].*backpressure.*`, which does not match the actual
  `qualification-consumer-qualification.backpressure` queue. Correct and measure
  effective policy before requalification. The pinned component also logs failed
  negative confirmations before returning `nil`; this is an additional source
  concern, not proof of the rejected-confirm path in this capture.
- RabbitMQ missing bindings: the configured missing-binding publish returns
  204. The pinned component uses `mandatory=false`; physical binding absence was
  not independently measured, so retain that diagnostic gap and the FAIL.
- Kafka rotation differs between runs: standalone returns an explicit 500
  authorization denial with no stale effect, while the C# fixture returns 204
  and its stale message later persists once despite successful deny-ACL commands.
- Kafka pressure differs too: the fixture's two acknowledged IDs remain absent
  through final readback, while its six HTTP-500 IDs and canceled ID eventually
  persist. Standalone retains both acknowledged IDs. Effective principal/ACL,
  acknowledgment and message-to-offset/consumer-commit histories need exact-ID
  reconciliation; timeout or HTTP 500 never establishes absence.

Raw rerun output remains under `/tmp/story-3-21-ci-20261108-f35zYG/rerun/` and in
the linked CI artifacts. Historical failures remain unchanged. The shared local
daemon was not mutated. Broker qualification is incomplete; no broker is selected,
production eligibility remains FAIL, and Story 3.21 remains `in-progress`.

### Local broker diagnostic follow-up — 2026-11-08

At HEAD `7e71da06f7eab737b92217c6e941fed47bad49f1`, corrected the selected
RabbitMQ pressure policy to the exact
`qualification-consumer-qualification.backpressure` queue. A new capture requires
the queue's measured effective reject-publish/max-length policy before pressure.
Selected missing-binding checks now measure physical RabbitMQ bindings or Kafka
topics before and after publication, beside a known positive control. They no
longer set physical absence unconditionally.

Versioned selected rotation diagnostics bind administrative user/ACL readback and
revocation commands to the stale publication. Only an attributable typed broker
authorization response can establish denial; generic HTTP 500 and timeout remain
failures. Rotation and pressure reconcile every exact publication ID, including
rejected and canceled requests, against the same retained bounded Dapr readback.
Kafka pressure also retains command-bound native offset/consumer-commit snapshots
before publication, after publication and after the readback window. The independent
validator recomputes these observations and rejects omitted, substituted or reordered
diagnostics. Original schema-1 interpretation and default runtime selection remain
unchanged; the corrected policy and new diagnostic requirements apply to the
explicitly selected candidate.

| Local command / check | Result |
| --- | --- |
| `python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` | **116/116 PASS**, 23.307 seconds; includes real producer scenario/readback/record execution for all three changed scenarios on both fake brokers, ineffective-policy refusal, and resealed diagnostic-corruption controls |
| `python3 -B -m unittest discover -s tools/tests -p test_qualify_internal_actor_admission.py` | **11/11 PASS** |
| `python3 -B -m unittest discover -s tools/tests -p test_route_catalog_ci_tools.py` | **6/6 PASS** |
| `actionlint .github/workflows/dapr-broker-qualification.yml .github/workflows/dapr-runtime-qualification.yml`; `git diff --check` | PASS |
| Original/candidate source and protected-subject audit | All **19 historical / 75 candidate** hashes match; original lock, sealed files, frozen intent and gitlinks preserved. Only the five changed candidate input hashes were refreshed; all other candidate lock fields remain unchanged. Candidate lock SHA-256: `f5248675a6aa73dab5ba3ebefd1708a28eb3d1d4b7e4f28858fa743d6994fadf`. |

With the isolated verified tools and `QUALIFICATION_EXCLUSIVE_WORKER` unset, the
fresh candidate producer at `/tmp/story-3-21-broker-followup-o2xe_2qy/blocked`
exits 1 and retains all 24 infrastructure-blocked vectors. Independent validation
exits 0 with `--allow-failures`, 1 without flags and 1 with
`--require-production-authority`: integrity PASS, technical qualification FAIL,
production eligibility FAIL. Cleanup completes with no owned resources remaining;
only Docker context/daemon identity reads execute. Commands and raw local output
remain outside the repository under `/tmp/story-3-21-broker-followup-o2xe_2qy/`.
No C# source changed, so this slice did not rerun unchanged C# builds/tests.

These changes have not run on an accepted live worker or in hosted CI. The prior
21/24 standalone and 19/24 fixture results remain historical failures on their
original subjects. Remaining rotation gaps include a cold stale-credential sidecar
and actual Kafka authenticated-principal/session evidence; administrative ACL/user
snapshots alone do not prove these. Native aggregate offsets/commits do not yet map
every exact ID to its broker offset. Delayed effects, RabbitMQ negative-confirm
behavior and missing-binding rejection still need fresh live diagnosis; a bounded
missing effect never proves absence. Builds/Platform, Kubernetes/restore,
independent sharding/PF-02/Azure and Story 4.16 handoffs remain pending. No remote
operation, Git mutation, publication, shared-AppHost start or shared Docker mutation
was performed. Qualification remains incomplete, selected broker null, production
eligibility FAIL and Story 3.21 `in-progress`.


### Final parent verification after follow-up review — 2026-11-08

All three review layers completed. Every F-B1–F-B10/F-E1–F-E2 finding above
was resolved locally; F-B4/F-E1 share one correction. Nothing was deferred.
The parent read the corrective diff and independently checked the patched
producer, validator, custody helper, wrapper and new regression controls.

- Inspection output and error text are transformed before receipt persistence,
  including failed, malformed and interrupted inventory capture. Container/network
  mutations use verified immutable IDs. `DOCKER_CONFIG` is preserved when resolving
  context, while endpoint overrides remain removed.
- Child temporary directories live inside parent private custody. Repeated
  SIGINT/SIGTERM cannot interrupt broker cleanup. Candidate verification rejects
  private material remaining, created containers in the final inventory, missing
  sidecar launches and control endpoints that differ from measured native launches.
- Selected pressure proof requires attributable typed broker rejection; a generic
  error or `context deadline exceeded` remains uncertain. Cancellation bounds are
  checked against monotonic and UTC publication measurements. Kafka snapshots
  require valid partition-0 offsets and explicitly record unavailable group state.
  The exact Kafka error string was checked against the pinned
  [Sarama v1.60.0 primary source](https://github.com/IBM/sarama/blob/v1.60.0/errors.go#L435-L436).

The final parent commands and results at unchanged HEAD
`7e71da06f7eab737b92217c6e941fed47bad49f1` are:

| Command / audit | Final result |
| --- | --- |
| `python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` | **128/128 PASS**, 29.742 seconds; zero skipped |
| `python3 -B -m unittest discover -s tools/tests -p test_qualify_internal_actor_admission.py` | **11/11 PASS** |
| `python3 -B -m unittest discover -s tools/tests -p test_route_catalog_ci_tools.py` | **6/6 PASS** |
| `actionlint .github/workflows/dapr-broker-qualification.yml .github/workflows/dapr-runtime-qualification.yml`; `git diff --check` | PASS |
| Hash/protected-subject audit | All **19 historical / 75 candidate** inputs match. Original lock, frozen intent, sealed files, gitlinks and non-input candidate fields remain unchanged. Seven changed candidate input hashes were refreshed. |

Candidate lock SHA-256 is
`23fd18e0303e38eaf3b7eeeafe0dd8954fa669d4def69a85f0f1864e17d7d5c9`.
Parent logs/audits are external at `/tmp/story-3-21-parent-review-oohwua0a/`;
implementation-side targeted review tests passed 87/87 and are retained under
`/tmp/story-3-21-broker-followup-o2xe_2qy/review-fixes/`.

Matrix audit: the executed suite covers approved/corrupt candidate identities;
original locks/schema/default interpretation; worker/context/endpoint/socket/daemon
custody; startup, actual repeated cancellation, escaped descendants, private
cleanup, immutable mutation targets and full sentinel preservation; and blocked,
rejected, empty/skipped/failed/passing result adjudication. New controls also exercise
the producer scenario/readback/record path for all three changed scenarios on both
fake brokers. These are deterministic controls, never live broker proof. C# sources
are unchanged, so earlier C# build/live receipts remain historical and were not rerun.

With the isolated verified tools and `QUALIFICATION_EXCLUSIVE_WORKER` unset:

```bash
python3 -B tools/qualify-dapr-brokers.py --profile deploy/dapr/qualification/runtime-lock-1.19.1.json --output /tmp/story-3-21-parent-review-oohwua0a/final-blocked
python3 -B tools/validate-dapr-broker-qualification.py /tmp/story-3-21-parent-review-oohwua0a/final-blocked --allow-failures
python3 -B tools/validate-dapr-broker-qualification.py /tmp/story-3-21-parent-review-oohwua0a/final-blocked
python3 -B tools/validate-dapr-broker-qualification.py /tmp/story-3-21-parent-review-oohwua0a/final-blocked --require-production-authority
```

Exit codes are respectively **1, 0, 1, 1**. All 24 vectors retain the missing
exclusive-worker blocker. Integrity passes; technical qualification and production
eligibility fail. Only context/daemon reads execute; cleanup is complete, no owned
resources remain, private material is removed and unrelated specifications are
preserved. No new CI run exists for the final source/lock.

The earlier live failures and remaining cold-old-generation, authenticated
principal/session, exact-ID-to-offset, Platform/Builds/Kubernetes/restore and
Story 4.16 gaps remain open. The approved constraints forbid Git mutations and
shared-worker execution, so the generic done/commit transition is not applied.
The spec and parent sprint row remain `in-progress`, selected broker stays null,
and production eligibility stays FAIL. The concrete local fixes are ready for a
separately authorized commit/push and fresh hosted qualification. No Git mutation,
CI dispatch, publication, shared-AppHost start or shared Docker resource
mutation was performed in this run.


### Authorization for the reviewed follow-up commit and hosted rerun

The user explicitly authorized committing/pushing the reviewed local diagnostic
fixes and rerunning both existing qualification workflows (`yes`). This overrides
the Git/remote-operation prohibition only for those concrete changes and runs.
It grants no broker selection, production change, new publication authority,
Platform/Builds change or story-completion claim. The candidate lock remains
`23fd18e0303e38eaf3b7eeeafe0dd8954fa669d4def69a85f0f1864e17d7d5c9`.


### Approved hosted diagnostic reruns — 2026-11-09

The reviewed follow-up was committed, validated with pinned commitlint 21.2.4,
and pushed as `0a6725d51bb17a9eae28a24a53f3636bab9d48d7`. Both authorized
qualification workflows ran against that exact source on exclusive GitHub-hosted
workers. Candidate lock SHA-256 remained
`23fd18e0303e38eaf3b7eeeafe0dd8954fa669d4def69a85f0f1864e17d7d5c9`.

```bash
gh workflow run dapr-broker-qualification.yml --repo Hexalith/Hexalith.EventStore --ref main -f profile=1.19.1
gh workflow run dapr-runtime-qualification.yml --repo Hexalith/Hexalith.EventStore --ref main
```

| Completed CI run / lane | Observed result |
| --- | --- |
| [Standalone broker qualification](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/42532773702) | Capture/integrity PASS, Kafka 10/12 and RabbitMQ 9/12: **19/24** vectors PASS. Workflow and technical qualification FAIL on the five rejected guarantees. |
| [Runtime qualification](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/42532776864): routing/actors/snapshots | **15/15 PASS**: routing/security 8, actor concurrency 3, tenant isolation 2, reminder recovery 1, snapshot reload 1; zero skipped/not-run. |
| Same runtime run: actor admission/process replacement | **1/1 PASS**, zero skipped/not-run. Independent parent process/Docker cleanup, complete preservation and private cleanup PASS. |
| Same runtime run: compatibility/security/restore | **2/2 PASS**, zero skipped/not-run. Downloaded compatibility witnesses independently verify all retained bytes/inventory: 965 files, 1,774,492 bytes. |
| Same runtime run: durable broker fixture | C# capture **1/1 PASS**, zero skipped/not-run. Its independent broker packet also has Kafka 10/12 and RabbitMQ 9/12: **19/24**. The lane and overall runtime workflow remain FAIL on technical broker qualification. |
| Preliminary checks / builds | Standalone 128/128 packet/runtime controls PASS. Each runtime job passes 128 packet/runtime + 11 admission + 6 catalog controls; all four package/Release builds PASS with zero warnings/errors. |

Every completed lane retains successful owned process/resource cleanup, private
material removal and complete unrelated-resource preservation. Both downloaded
broker packets independently validate using the current owning checkout:

```bash
python3 -B tools/validate-dapr-broker-qualification.py /tmp/story-3-21-approved-hosted-ya90jqp1/broker-artifact --allow-failures
python3 -B tools/validate-dapr-broker-qualification.py /tmp/story-3-21-approved-hosted-ya90jqp1/runtime-broker-artifact/packet --allow-failures
```

Both integrity commands exit 0. Each validator without flags exits 1 for technical
qualification; each `--require-production-authority` invocation exits 1 for
production eligibility. Complete observed capture never converts rejected
technical guarantees into PASS.

Both runs reproduce the same five failed vectors:

- RabbitMQ rotation: new-generation control works; the stale request returns 599
  with no observed effect in the bounded readback. Timeout remains unknown, not
  attributable denial. Cold old-generation restart remains unproved.
- RabbitMQ pressure: the exact queue's effective reject-publish/max-length-4 policy
  is measured. All eight requests return 204; three exact acknowledged IDs remain
  absent at the readback bound in each run. Standalone native Dapr logs contain
  three failed publisher confirmations, matching the retained source concern that
  publishSync logs failed confirmation but returns nil. Canceled requests later
  persist once. These observations establish the rejected bounded guarantee,
  not universal proof of permanent loss.
- RabbitMQ missing binding: physical absence is independently measured before and
  after publication beside the bound positive control. The unbound publication
  still returns 204; the rejection guarantee fails.
- Kafka rotation: the old session returns 204 and its exact stale ID persists once
  despite administrative deny-ACL state. Actual principal/session and cold
  old-generation evidence remain outstanding.
- Kafka pressure: each run has two acknowledged IDs absent at the retained bound.
  Generic deadline errors do not establish broker rejection; several failed HTTP
  requests and the canceled request later persist. Native offset/group snapshots
  and exact-ID Dapr reconciliation are retained; exact ID-to-offset causality
  remains unproved.

Raw logs, downloaded artifacts and independent validator results remain outside
Git under `/tmp/story-3-21-approved-hosted-ya90jqp1/`; `verified-hosted-summary.json`
binds the observed results. Historical packets remain unchanged. No shared local
Docker mutation, production change, broker selection, publication or cross-repo
update occurred. Story 3.21 and its sprint row remain `in-progress`, selected
broker stays null and production eligibility remains FAIL. Remaining runtime
remedies/owner decisions and Platform/Builds, Kubernetes/restore, cold-credential,
principal/session, exact-offset and Story 4.16 handoffs are not closed by these runs.

### Owner closure of the refresh slice — 2026-11-09

The owner chose to close this refresh slice instead of starting another
implementation or requalification pass. Every task was already complete, and no
code changed after the hosted runs on `0a6725d51bb17a9eae28a24a53f3636bab9d48d7`;
`034c3b0f9801047d7122819e6883c5b459e273b3` adds only this spec's verification text.

Acceptance against the hosted runs above:

- Original consumers: locks, defaults and sealed subjects are unchanged, and
  compatibility/security/restore passes 2/2.
- New identities: every selected lane executed on observed 1.19.1 identities.
  Routing/actors/snapshots passed 15/15, admission 1/1 and compatibility 2/2.
  The broker matrix ran all 24 vectors (Kafka 10/12, RabbitMQ 9/12).
- Failed checks: the five rejected guarantees are recorded as explicit
  observations, as the epic allows. They are RabbitMQ rotation, pressure and
  missing binding, and Kafka rotation and pressure. **Broker qualification for
  1.19.1 is therefore incomplete.** Selected broker stays null and production
  eligibility stays FAIL.

This closes the 1.19.1 refresh slice only. The parent Story 3.21 sprint row
stays `in-progress`. It still waits on Platform's Kubernetes rehearsal, the
Builds pin adoption, AD-26 ratification and the Story 4.16 handoff. Broker
remediation is routed to `deferred-work.md` as an optional follow-up. No new CI
dispatch, push, production change or shared Docker mutation was performed.

### spec-3-21-local-broker-failure-diagnosis.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-21-local-broker-failure-diagnosis.md

# Story 3.21 follow-up: local evidence and preservation

> **Superseded 2026-11-09 — do not resume.** This slice was never implemented.
> Its status was `intent-approved-awaiting-corrective-authorization`.
> The [Dapr 1.19.1 refresh slice](../../../archive-v6/implementation/spec-3-21-latest-stable-dapr-runtime-refresh.md)
> covered its goal. That slice ran all 24 broker vectors on exclusive hosted
> workers, and cleanup and unrelated-resource preservation passed. The runs were
> [42532773702](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/42532773702)
> and [42532776864](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/42532776864)
> on `0a6725d51bb17a9eae28a24a53f3636bab9d48d7`. The owner closed that slice on
> 2026-11-09. The five rejected guarantees it records are tracked in
> `deferred-work.md` as optional broker remediation. The text below is
> historical.

This is a separately bounded follow-up slice, approved through the
[course correction](../../../sprint-change-proposal-2026-10-20.md).
It does not supersede the parent specification or amend its frozen intent
before named-owner approval of the exact text. Approval of this specification
must be recorded separately from Story 9.1 authorization, AD-26 ratification,
broker selection and production authority. The inspected baseline is dirty;
its commit alone never identifies the uncommitted qualification inputs.

<frozen-after-approval reason="human-owned intent; draft until exact owner approval">

## Intent

**Problem:** The retained local Story 3.21 comparison has four rejected or
unresolved broker checks. Its latest capture also fails preservation because
two unrelated transient containers disappeared. EventStore must provide honest,
reproducible component evidence to the Platform-owned shared-host rehearsal.

**Approach:** Preserve the existing evidence, run new experiments only on an
exclusively allocated disposable local Docker worker, diagnose all four checks
and capture the complete 24-vector comparison. Verify capture integrity
independently of technical qualification. Deliver bounded failure/remedy
handoffs to EventStore Story 3.17, Platform and Builds, without choosing a broker
or claiming the parent story done.

## Boundaries and constraints

**Always:** Read the current parent specification and proposal, compare their
input hashes, and validate the Story 9.1 current-subject corrective authorization
with its exact scope before gate-closing implementation. Preserve user changes,
all historical qualification packets and existing authority records. Use the
retained exact candidate lock: Dapr `1.18.7`, CLI `1.18.2`, embedded
components-contrib `1.18.6`, RabbitMQ `4.3.6-management`, Kafka `4.3.1`, plus
the existing immutable binaries/images/components. Retain all 12 scenarios per
broker and their independent Dapr persisted application readbacks. Label broker
administration as fault injection or diagnostics. Keep secrets ephemeral,
redacted and outside retained artifacts; application access remains Dapr-only.
Keep verifier outputs and generated interpreter caches outside closed packet
trees, including when invoking a retained verifier; use bytecode suppression
or an external cache location for new executions. Never remove a pre-existing
unlisted file from an old packet or ignore it to make integrity pass.

Use one explicit local Unix-socket Docker endpoint for the entire run. Bind its
effective endpoint and daemon identity, including command environment/context,
before the first mutation. A local socket may point to a shared engine; local
transport alone proves no exclusivity. Require an exclusively allocated
disposable worker/VM and run ownership, or fail before creating resources.
Preserve every pre-existing unrelated container/specification in the existing
before/after comparison, even on that isolated worker. Verify cleanup only for
owned IDs and run labels, including cancellation and partial startup.

**Never:** Touch the production Kubernetes context/API, shared Dapr resources,
production Secrets, workloads, PVCs, traffic or consumers. Start or modify
Platform composition, add a second shared AppHost, change Builds pins/tooling,
update dependencies or gitlinks, publish, perform Git mutations or send external
messages. Do not edit sealed `ci.yml`, `integration.yml`, `docs/ci.md`, OQ8
verifiers/authority, Story 2.13 packets or the parent frozen block in this slice.
Do not allow remote Docker endpoints, filter preservation failures, claim a
whole-workspace freeze, relax scenario predicates, use `--allow-failures` as a
qualification pass, select a broker or make a production-readiness claim.

## I/O and failure matrix

| Input / scenario | Required bounded observation | Disposition |
| --- | --- | --- |
| Wrong/remote/changed daemon, unavailable exclusive worker | Reject before mutation; no cleanup command on an unaccepted endpoint | Environment blocked, no capture pass |
| Unrelated sentinel unchanged | Complete baseline and command-bound specification hashes match after owned cleanup | Preservation PASS |
| Unrelated container removed or specification changed | Independent verifier rejects, including when producer claims preservation passed | Preservation FAIL; packet retained |
| Extra cache/log/output in a closed packet | Exact artifact-inventory check rejects it | Integrity FAIL; preserve old packet, prevent pollution in a fresh run |
| RabbitMQ rotation | Publish/overlap/acknowledge/controlled restart/revoke receipts; old-session and cold-old-generation denial, new-generation one-effect success | Timeout `599` remains unknown; no false denial |
| Kafka rotation | Actual authenticated principal and ACL/session diagnostics; same old/new controls | Old-generation `204` remains rejected/unresolved |
| RabbitMQ pressure | Executed queue overflow/negative-confirm fault, every HTTP/ID receipt and drain/restart readback | Any acknowledged ID unreconciled within the declared bound fails; bound never implies universal loss proof |
| Caller cancellation | Bounded caller termination, subsequent same-ID Dapr reconciliation | Neither timeout nor cancellation establishes no effect or permits a fresh effect |
| RabbitMQ absent binding | Independently demonstrated absent binding beside successful bound control | Unbound `204` fails existing guarantee; no queue-acceptance inference from confirms |
| Runtime cannot supply guarantee | Pinned-source/native reproduction plus owner/upstream remedy proposal | Candidate remains FAIL; no provider fallback or automatic version move |
| All observations captured, candidate still rejected | Complete integrity-valid packet and honest nonzero technical/authority results | ES-DIAG may finish; parent 3.21 stays in progress |

## Acceptance criteria

1. **AC1 — Preservation:** A new full capture on the accepted exclusive local
   worker passes the unchanged unrelated-container preservation denominator and
   owned-resource cleanup. Endpoint/daemon changes, remote targets, partial
   startup, cancellation and sentinel deletion/specification mutations have
   meaningful positive/negative controls; rejected endpoint preflight performs
   no mutation. A lock alone on the shared development daemon is insufficient.
2. **AC2 — Rotation:** Both brokers retain old-session and cold-old-generation
   controls after revocation, correlated with Dapr/component and broker identity
   diagnostics, alongside the fresh-generation success/readback. Startup-only
   credentials use controlled reinitialization; acknowledge all intended
   consumers before revoke. Denial PASS requires explicit attributable rejection
   and persisted readback. A timeout or unrelated server error is not denial.
3. **AC3 — RabbitMQ publication:** Both backpressure/negative-confirm and
   missing-binding checks retain an allowed control, native fault/binding
   diagnostics, exact publication receipts and bounded per-ID Dapr readback.
   Distinguish pending, observed loss within the bound and unknown outcomes.
   Preserve current guarantee predicates. A runtime defect is a truthful rejected
   result with a reproduction and proposed remedy, not a reason to weaken them.
4. **AC4 — Complete independent evidence:** All 24 required observations execute
   and bind retained source/component/subscription, runtime/CLI/control-plane,
   OCI, command, loaded-metadata and state identities. Missing, contradictory,
   blocked or unexecuted vectors fail the capture milestone. An integrity-valid
   rejected vector may satisfy diagnostic capture but never candidate
   qualification. Capture, technical qualification and production-authority
   outputs and exits remain distinguishable.
   Unlisted bytecode/log files remain integrity failures; suppress generated
   cache/output in new packets instead of weakening the exact inventory.
5. **AC5 — Handoff and lifecycle:** New dated evidence links each original failed
   vector to its new observation, root-cause finding or explicit uncertainty,
   owner and next action. Proposed Story 3.17 rows bind profile, operation,
   guarantee, exact versions and evidence/disposition; they are not accepted
   inventory. Platform receives composition/rehearsal requirements; Builds
   receives any catalog/CLI/runner or runtime-remedy proposal. Parent 3.21 remains
   in progress, selected broker stays null and production eligibility stays
   FAIL. Only this diagnostic slice may be completed after its own review and
   gates; no story-done label supplies high-risk authority.

</frozen-after-approval>

## Code map and allowed implementation scope

- `tools/qualify-dapr-brokers.py`: preflight, exact owned lifecycle, rotation and
  failure probes, sanitized command/native evidence.
- `tools/dapr_broker_probe.py`, `tools/dapr_qualification_tcp_proxy.py`: only
  required evidence/reconciliation corrections; no application provider client.
- `tools/dapr_broker_qualification.py`, `tools/validate-dapr-broker-qualification.py`,
  `tools/tests/test_dapr_broker_qualification.py`: independent checks and meaningful
  adverse fixtures; preserve fail-closed existing predicates.
- `tests/Hexalith.EventStore.IntegrationTests/Fixtures/DurableBrokerQualificationFixture.cs`
  and `ContractTests/DurableBrokerQualificationTests.cs`: non-exported repository
  capture fixture only, without becoming Platform orchestration.
- `deploy/dapr/qualification/`: candidate-only diagnostics/documentation; any
  changed input byte receives a new retained lock/source snapshot. Keep the
  runtime/broker candidate identities unchanged. Never refresh old packet locks.
- `.github/workflows/dapr-broker-qualification.yml`: only if needed to provide
  exclusive disposable execution; it remains manual and non-promoting, with
  sanitized evidence and truthful failed results. No sealed workflow edits.
- New evidence under a fresh Story 3.21 run directory; no replacement of
  `qualification-2026-10-20`, `implementation-2026-10-20` or
  `verification-2026-10-20`, including rejected and historical subruns.

The authorization record must enumerate the actual allowed paths and mutation
classes. This list is a proposed scope, not an authority record. Broader runner
capabilities belong to Builds; Platform descriptor integration and Kubernetes
or Helm work are later slices in their owning repository.

## Tasks

- [ ] Verify approved intent, actual input identities and valid Story 9.1
  authorization. Stop with the exact missing/invalid record or validator result
  if gate-closing work is unauthorized; never author owner approval yourself.
- [ ] Establish endpoint-bound exclusive local execution and preserve the full
  unrelated-resource gate; add only meaningful lifecycle/preservation controls.
- [ ] Diagnose/reproduce both broker rotation checks and both RabbitMQ
  publication checks, retaining explicit failure/unknown dispositions as needed.
- [ ] Run the existing verifier/mutation suite and the explicit real C# capture
  against all 24 scenarios on the exclusive worker. Capture original outputs
  before any remedy; use a new directory for every changed source/lock.
- [ ] Retain exact source, command, time, exit, state and preservation receipts;
  deliver proposed inventory/remedy/Platform handoffs and the parent-status
  statement. Review this slice under its own acceptance, not as parent closure.

## Verification plan

Use the narrow existing Python verifier suite first:

```bash
python3 -m unittest discover -s tools/tests -p test_dapr_broker_qualification.py
```

Build the integration project under the repository's dependency-mode policy and
run its built xUnit assembly with
`-class "*DurableBrokerQualificationTests" -explicit only`, using the newly
accepted exclusive worker. Bind the exact command and configuration; do not
present the retained package-mode Debug build as source-mode success. Existing
source-mode CS1704 remains a separate blocker unless resolved in independently
authorized dependency work. Follow the repository fallback validation ladder.

For each new packet, retain separate exact invocations/results of:

```bash
python3 tools/validate-dapr-broker-qualification.py <fresh-packet> --allow-failures
python3 tools/validate-dapr-broker-qualification.py <fresh-packet>
python3 tools/validate-dapr-broker-qualification.py <fresh-packet> --require-production-authority
```

The first validates evidence integrity while reporting rejected scenarios; it
must fail preservation/contradictions. The second must fail any rejected
guarantee. The third must report production FAIL. Never mark all three as a
single green gate. Retain workflow lint if that workflow changes and narrow
whitespace/preservation checks. No production or new Kubernetes execution is
needed to complete this diagnostic slice.

## Parent and cross-repository handoff

This slice unblocks diagnosis and preparation only. Builds catalog/tool
alignment, EventStore 5.7/7.6 contracts, Platform-owned disposable Kubernetes
rehearsal, owner AD-26 selection, Story 4.16/7.22 proof and Story 3.19 issue
gates remain ordered in the proposal. The future Platform composition uses
owner declarations and runner descriptors, not this local fixture's lifecycle.
An unavailable guarantee returns to the owning runtime/component or
Architecture; no selection or deployment follows automatically.

## Approval and execution record

Proposal and exact ES-DIAG frozen intent were explicitly approved by the
conversation user on 2026-10-20 (`approve`), bound by the
[planning/intent receipt](evidence/story-3-21-platform-host-reconciliation-2026-10-20/approval/approval.json).
The approved frozen block is byte-for-byte unchanged. Parent planning intent
was amended through the approved course correction, outside this build slice.
The user subsequently authorized ES-DIAG implementation (`I authorize`). This
is retained in the [implementation authorization request](evidence/story-3-21-platform-host-reconciliation-2026-10-20/implementation-authorization/request.json).
Repository preflight was attempted and remains blocked: `python3 -B tools/validate-corrective-work-authorization.py --evaluate-registry` exited 1 with
`missing-authority`: `live corrective-work authorization registry is absent`.
The [exact preflight receipt](evidence/story-3-21-platform-host-reconciliation-2026-10-20/implementation-authorization/preflight.json)
records that the registry is absent from the current committed baseline and
the approved PRD bytes differ from that baseline. Your authorization remains
recorded; a valid baseline-bound registry and authenticated owner receipts are
required by the existing validator before runtime implementation. No identity,
registry, receipt or passing result was fabricated.
Implementation: not started. Parent status: in progress.

The prior report's 25 verifier tests, build/lint passes and failed full capture
are historical observations, not verification of the approved follow-up or new runtime
execution. The planning validation record is linked from the proposal.
The course-correction recheck currently fails earlier on a pre-existing
unlisted `inputs/tools/__pycache__/dapr_broker_qualification.cpython-314.pyc`
in the retained latest packet. Preserve it and this distinct failure; the
planning task neither removed it nor regenerated that packet's inventory.

### spec-3-21-platform-broker-configuration-input.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-21-platform-broker-configuration-input.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Platform cannot test broker configuration remedies because EventStore's qualification lock binds the harness and component bytes. Platform's November 10 dispositions identify this input restriction as the first dependency; five guarantees remain rejected.

**Approach:** Extend the existing harness with an explicitly selected, bounded Platform configuration input and independent verification. Platform supplies configuration and owns execution; EventStore retains its assertions. This enables remediation experiments without promising fixes or copying the harness.

## Boundaries & Constraints

**Always:** Retain both historical locks, defaults and packet interpretations. Keep runtime/CLI 1.19.1, SDK/components 1.19.0 and existing immutable broker identities. Preserve all 24 vectors, predicates, publication counts, observation bounds, oldest replay, TLS, grants, scopes, durability, confirms, pressure controls, worker custody and full preservation/cleanup checks. Bind exact configuration bytes, declared Platform revision/path, current sources and sanitized effective inputs. Provenance is content verification, not authenticated owner acceptance.

**Never:** Accept arbitrary YAML, commands, paths to executable content, credentials, endpoints or unlisted settings. Change production, dependencies, shared catalogs, sealed workflows, existing authority or historical packets. Introduce a copied harness or descriptor schema. Run infrastructure or CI in this slice, select a broker, grant exceptions or close parent 3.21. Platform execution still requires its accepted scope and runner support.

## I/O & Edge-Case Matrix

| Input / state | Required behavior | Failure handling |
| --- | --- | --- |
| Explicit valid configuration | New profile/schema; all 24 vectors retained | Separate capture, technical and authority results |
| Unknown/duplicate key, invalid type/range, escaping file or forbidden setting | Reject before output creation or resource mutation | Identify field without private values |
| Missing/substituted configuration, sources or effective inputs | Independent verification rejects | Resealing cannot repair mismatch |
| Historical caller/packet or schema downgrade | Preserve historical behavior; reject relabelled new capture | No silent profile selection |
| Rejected guarantee, timeout or missing effect | Retain FAIL/uncertainty | No inferred absence, exception or production PASS |

</frozen-after-approval>

## Code Map

- `tools/qualify-dapr-brokers.py`: reuse `Run.components`, `kafka_config`, lifecycle and scenario execution.
- `tools/dapr_broker_qualification.py`: `validate_profile`, `validate_packet` and unchanged scenario evaluators.
- `tools/dapr_runtime_qualification.py`: `profile_path`, `source_input`; existing trusted historical-input archive pattern.
- `tests/Hexalith.EventStore.IntegrationTests/Fixtures/DurableBrokerQualificationFixture.cs`: existing explicit C# entry point.

## Tasks & Acceptance

**Execution:**
- [x] `deploy/dapr/qualification/public-identities/1.19.1-original-inputs/` — preserve affected pinned source bytes from `c94e6fffaf2d689c94bb288f151a65e10a2fea82` before editing; retain their trusted identity for historical verification.
- [x] `tools/dapr_platform_broker_configuration.py` — add strict schema-1 parsing and configuration provenance/content checks. Permit only RabbitMQ `reconnectWaitSeconds` in `{1,2,3}`, outbound timeout milliseconds in `{250,500,1000,2000,3000}`, Kafka `consumeRetryInterval` milliseconds in `{100,200,500,1000}` and broker `group.initial.rebalance.delay.ms` in `{0,100,500,1000}`. Missing tuning fields retain defaults. These bounds define experiments, not proven remedies.
- [x] `deploy/dapr/qualification/runtime-lock-1.19.1-platform-config-v1.json` — add an explicit profile identity with unchanged runtime/broker identities and a complete current source inventory; preserve both prior lock files.
- [x] `tools/{qualify-dapr-brokers,dapr_broker_qualification,dapr_runtime_qualification}.py` — add `--platform-config` and explicit profile dispatch; retain schema-3 configuration bytes, provenance, rendered-input commitments and execution receipts. Verify effective inputs against requested settings plus only established lab substitutions/scenario mutations. Preserve historical schema-1/2 verification and reject downgrade or mixed identities.
- [x] `tests/Hexalith.EventStore.IntegrationTests/Fixtures/DurableBrokerQualificationFixture.cs` — forward optional configuration only with the new profile; retain original invocation and matrix behavior.
- [x] `tools/tests/test_dapr_platform_broker_configuration.py`, existing qualification tests — exercise actual producer configuration application beside positive, rejection, substitution, downgrade and historical controls, without Docker. Retain custody/preservation regressions and prove schema-3 FAIL adjudication for rejected guarantees.
- [x] `deploy/dapr/qualification/README.md`, parent spec and `deferred-work.md` — document exact input syntax, provenance limits and Platform execution handoff. Preserve all five rejected guarantees, including RabbitMQ's separate upstream requirements; correct stale mitigation suggestions by reference to Platform's dated dispositions.

**Acceptance Criteria:**
- Given a Platform configuration and the new explicit profile, when admitted and rendered, then only permitted settings differ and every scenario and security invariant remains enforced.
- Given a new capture, when independently verified, then configuration/source/effective-input substitution fails even after artifact hashes are recomputed.
- Given existing callers and retained packets, when the harness or verifier runs, then their original profile interpretation and trusted source checks remain effective.
- Given this enabling slice completes, when parent eligibility is evaluated, then 3.21 stays in progress, no broker is selected and live qualification remains unproven.

## Implementation Notes

- 2026-11-11: Implemented the approved bounded input through the existing producer and verifier. Platform input provenance is an unverified declaration bound to exact supplied bytes; schema-3 verification requires the separate original JSON. Historical locks and packet interpretations remain. No infrastructure or CI was run; Platform execution still requires accepted scope and runner support.

## Spec Change Log

- 2026-11-13: Corrected two defects shown by Platform candidate-01 attempt 2 (run 43333995506) and restored the drifted lock input inventory; see the corrections section below. Intent, acceptance criteria, pass rules and the five rejected guarantees are unchanged.
- 2026-11-11: Added the explicit platform-config-v1 profile, bounded JSON, schema-3 effective-input and execution receipts, trusted historical-input archive, C# forwarding/controls and Platform handoff documentation. No frozen intent, historical lock, sealed workflow, dependency pin, shared catalog or gitlink changed.

## Review Triage Log

| ID | Verdict | Evidence and route |
| --- | --- | --- |
| B1 | medium | Kafka raw measurement and sanitized properties are separate supplied observations; the producer regenerates sanitized properties rather than deriving them from the written file. Bind sanitization to the measured raw file and retain private-value redaction. Patch. |
| B2 | high | Replacing every schema-3 sidecar executable with `/bin/false` leaves the resealed synthetic packet accepted. Bind launches to the measured Dapr executable. Patch. |
| B3 | high | Appending `--resources-path=/untrusted` leaves the resealed packet accepted because only separate-form flags are counted. Reject additional supported-flag forms. Patch. |
| B4 | high | An app-ID launch retaining control-plane flags but omitting resources/config is skipped by configuration verification and accepted. Require complete bindings for every identified sidecar launch. Patch. |
| B5 | high | Substituting `busybox:latest` for Kafka's digest-pinned launch image is accepted after resealing. Validate the immutable image in the execution binding. Patch. |
| B6 | high | Replacing the Kafka command with an echo of the expected substring is accepted. Require the actual supported startup command and properties path. Patch. |
| B7 | high | A matching Kafka launch with exit code 1 still satisfies execution coverage. Require successful container creation and its observed container identity. Patch. |
| B8 | medium | Passing the packet's own retained configuration as the independent input succeeds. Reject paths inside the packet and aliases to retained configuration. Patch. |
| B9 | high | Restoring historical profile inputs, deleting Platform files and relabelling render receipts permits a tuned capture to pass as schema 2. Reject Platform effective inputs and tuned component bytes under historical interpretations. Patch. |
| B10 | medium | Historical verification checks the new current tool inventory even when a complete original tool set is present, coupling historical packets to unrelated current Platform source drift. Admit complete historical tools before current-tool checks. Patch. |
| E1 | medium | The edge-case reproduction independently confirms B8: the retained packet copy satisfies the supposed separate-input boundary. Same root cause; patch. |
| E2 | high | The edge-case reproduction independently confirms B6: an echoed marker can accompany a different effective properties path. Same startup-matching root cause; patch. |
| E3 | high | The claims pass confirms the effective-input substitution claim fails through B6's weak Kafka startup matcher. Same root cause; patch. |
| V1 | medium | The verification layer found 128 tests and zero Platform controls under the established qualification discovery pattern; the explicit filename finds 18. Make the suite discoverable without sealed-workflow changes. Patch. |
| V2 | medium | All 18 controls passed when requested 500ms was monkeypatched to render 250ms. Assert literal rendered durations independently for every permitted timeout and retain inbound-policy controls. Patch. |

All 15 findings above were addressed through eight shared patch roots. The final
28-control suite covers actual-file Kafka sanitization, measured Dapr identity,
strict sidecar/Kafka execution, independent-input aliases, stripped downgrades,
historical-tool independence, established discovery and literal timeout values.
No review finding was deferred. The intent and acceptance criteria are unchanged.

## Design Notes

The owner's November 11 “yes” reopens remediation planning. This first slice removes the input blocker identified by Platform. It does not reopen the closed refresh or superseded ES-DIAG. Platform's unpublished descriptor-v2 design and current Redis-only composition supply no durable-broker execution capability.

## Verification

- `python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'`
- `python3 -B -m unittest discover -s tools/tests -p test_dapr_platform_broker_configuration.py`
- Build the changed IntegrationTests project in Debug/source mode; run its narrow non-live controls. Retain exact dependency blockers and focused fallback evidence. Do not run the explicit live broker class here.
- `git diff --check`; confirm historical locks, frozen parent intent, sealed files and gitlinks are unchanged. Record commands, counts and source revision here; run output stays outside Git.

### Implementation validation — 2026-11-11

Source baseline: `5907a64eb91bbbbf74c38b7c8b2d71264d7fd49c`; implementation was uncommitted at the initial validation. The initial implementation profile bound 90 current inputs; the final reviewed profile binds 91. Historical affected bytes
are archived from `c94e6fffaf2d689c94bb288f151a65e10a2fea82`. Two pre-existing
test-input pin mismatches required their already-pinned historical bytes from
`0a6725d51bb17a9eae28a24a53f3636bab9d48d7` and
`07f5ef132deb17d45d7209357f8ac89ef39bc557`; the archive manifest distinguishes
those from the c94e6fff snapshots. Both historical lock files remain byte-identical.

- `python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'`
  — 128 passed, including historical schema-1/2, custody, preservation and cleanup
  regressions. Repeated after the final source edits as recorded below.
- `python3 -B -m unittest discover -s tools/tests -p test_dapr_platform_broker_configuration.py`
  — 18 controls cover actual producer application/defaults, strict input rejection
  before output, substitution/resealing, downgrade/mixed identities, all 24 vectors,
  the five rejected guarantees as schema-3 FAIL, and separate authority.
- `dotnet build tests/Hexalith.EventStore.IntegrationTests/Hexalith.EventStore.IntegrationTests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -p:UseNuGetDeps=false --no-restore -m:1`
  — blocked by pre-existing CS1704 in `Hexalith.Tenants.Contracts`: source
  `Hexalith.EventStore.Contracts` 4.2.0 and package 4.1.0 have the same simple name.
- `dotnet build tests/Hexalith.EventStore.IntegrationTests/Hexalith.EventStore.IntegrationTests.csproj --configuration Debug -p:UseHexalithProjectReferences=false -p:UseNuGetDeps=true --no-restore -m:1`
  — fallback blocked by CS0234, missing `Hexalith.Commons` in the existing restored
  Contracts assets. No dependency pins or project configuration were changed.
- `dotnet build tests/Hexalith.EventStore.IntegrationTests/Hexalith.EventStore.IntegrationTests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -p:UseNuGetDeps=false -p:BuildProjectReferences=false --no-restore -m:1`
  — focused source-mode build against existing dependency outputs succeeded, zero
  errors; retained pre-existing MSB3277 xUnit assert 4.0.2/4.0.3 assembly warning.
- `dotnet tests/Hexalith.EventStore.IntegrationTests/bin/Debug/net10.0/Hexalith.EventStore.IntegrationTests.dll -class '*DurableBrokerConfigurationInputTests'`
  — 6 passed, zero failed/skipped. The explicit live broker class was not run.
- `git diff --check` — passed. Direct byte comparisons against the baseline
  confirm both historical locks, `ci.yml`, `integration.yml` and frozen parent
  intent are unchanged; `git diff --raw` confirms no gitlink changes. Run output
  remains outside Git. No CI execution or new live qualification is claimed.

All enabling tasks are implemented. Story 3.21 remains `in-progress`, selected
broker remains null, production eligibility remains FAIL, and all five rejected
guarantees remain unresolved pending Platform's accepted execution and the
separate upstream/owner dependencies in its 2026-11-10 dispositions.


### Final review and acceptance validation — 2026-11-11

- `python3 -B -m unittest discover -v -s tools/tests -p 'test_dapr*qualification.py'`
  — 156 passed, zero failed/skipped in 40.869 seconds: 128 historical controls
  plus all 28 Platform controls through the discovery wrapper. The separate
  `test_dapr_platform_broker_configuration.py` invocation passed 28/28 after fixes.
- `dotnet build tests/Hexalith.EventStore.IntegrationTests/Hexalith.EventStore.IntegrationTests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -p:UseNuGetDeps=false -p:BuildProjectReferences=false --no-restore -m:1`
  — passed, zero errors and one existing MSB3277 xUnit assembly warning. The full
  dependency-graph blockers recorded above remain; no dependency refresh occurred.
- `dotnet tests/Hexalith.EventStore.IntegrationTests/bin/Debug/net10.0/Hexalith.EventStore.IntegrationTests.dll -class '*DurableBrokerConfigurationInputTests'`
  — 6 passed, zero failed/skipped/not run.
- `git diff --check` and direct Git-object/source SHA-256 comparisons — passed.
  The final profile verifies 91 inputs; all nine archived files match their exact
  recorded Git objects. Both historical locks, both frozen intent blocks, sealed
  workflows and gitlinks remain unchanged.

Every matrix row has executed, passing coverage in the final Python output:

| Matrix row | Executed controls |
| --- | --- |
| Valid explicit configuration, full matrix and separate authority | `testActualProducerAppliesOnlyPermittedTuningsAndPreservesDefaults`, `testPositiveSchema3PacketKeepsAll24VectorsAndSeparateAuthority` |
| Invalid, duplicate, escaping or forbidden input before output | `testUnknownDuplicateForbiddenTypesRangesAndProvenanceAreRejectedWithoutValues`, `testAdmissionRejectsEscapingAndExecutableInputsBeforeOutput` |
| Missing/substituted configuration, sources or effective inputs | `testMissingOrSubstitutedIndependentConfigurationCannotBeResealed`, `testSubstitutedProvenanceSourcesEffectiveInputsAndExecutionAreRejected`, `testIndependentConfigurationCannotComeFromPacketOrSameFileAlias` |
| Historical interpretation and downgrade rejection | `testNewProfileAndBothHistoricalLocksRetainImmutableIdentities`, `testFullStrippingRelabelingCannotAdmitTunedSchema3AsHistorical`, historical schema-1/2 suites |
| Rejected guarantee, timeout or missing effect remains FAIL | `testObservedRejectedGuaranteesStayFailAndCannotBeCountedAsPassingCapture`, historical cancellation/pressure reconciliation controls |

The approved enabling slice is complete. The parent sprint key remains
`in-progress` rather than advancing to review: its frozen intent and this slice
explicitly preserve the open parent gates. The parent's no-Git-mutation constraint
kept the completed build uncommitted. The owner subsequently requested a local
commit on 2026-11-11, authorizing recording these reviewed changes without
advancing any parent gate. The validation baseline is
`5907a64eb91bbbbf74c38b7c8b2d71264d7fd49c`; no CI run/link or new live qualification
exists for this slice. Platform execution still requires accepted scope and runner
support. All five rejected guarantees, null broker selection and FAIL production
eligibility remain.


### Candidate-01 attempt-2 corrections — 2026-11-13

Platform retained the attempt-2 packet (artifact `platform-broker-candidate-01-43333995506-1`,
SHA-256 `906c0d943e7a0ee8393bb83b96c4c917477fe18820afe37fe6ba7274afe7aeb7`) and diagnosed it
offline in its
[packet diagnosis](../../../../../references/Hexalith.Platform/docs/implementation/story-4-17-broker-candidate-01-packet-diagnosis.md).
Branch `fix/3-21-candidate-01-verifier-and-pressure-retention` from `bb9e2b51fc8a609181077eba2ae900bcbe40745a`
makes only these changes:

- **Lock inventory.** `d5589b53f` and `15c8ccd52` drifted four platform-config-v1 inputs and three
  historical 1.19.1 inputs, so `validate_profile` rejected both and the discovery suite failed
  (96 OK, 76 failures, 22 errors at `bb9e2b51f`). Their exact historical bytes are archived from
  `af9735b2e6fbcfc868051eee8d88ce40110cfefc` and `07f5ef132deb17d45d7209357f8ac89ef39bc557`.
  The platform-config-v1 lock now binds 94 current inputs. Both historical lock files are unchanged.
- **Verifier.** The execution check read the producer's `docker exec <kafka> kafka-topics.sh
  --config retention.ms=60000` receipts as daprd launches. `--config` is now exempt only inside
  the producer's exact Kafka admin grammar in the measured Kafka container. `--app-id` and
  `--resources-path` still identify a sidecar there; all other receipts keep full identification.
- **Harness.** The pressure topic's 60 s fixture retention deleted both acknowledged Kafka records
  4.5 s before the consumer restarted. `qualification.backpressure` is now created with
  `retention.ms=-1`; other topics, the fault, bounds and pass rule are unchanged.

Validation from the branch root:

- `python3 -B -m unittest discover -v -s tools/tests -p 'test_dapr*qualification.py'` — 160 passed.
- `python3 -B -m unittest discover -v -s tools/tests -p test_dapr_platform_broker_configuration.py` — 32 passed.
- `python3 -B -m unittest discover -v -s tools/tests -p test_qualify_internal_actor_admission.py` — 11 passed.
- Scratch-copy mutations (the pinned rule, skipping every `docker exec`, an exemption without the
  container binding, and the 60 s pressure retention) each fail the new controls.
- `git diff --check` — passed. No C#, workflow, historical lock or gitlink changed, so no .NET build ran.

No infrastructure, CI or live qualification ran. A fixed verifier cannot re-verify the 02a4d3b2
packet, so these corrections need a new Platform candidate and an owner-authorized attempt.
Story 3.21 stays `in-progress`; all five rejected guarantees, null broker selection and FAIL
production eligibility remain.

### spec-3-21-kafka-only-phase-a-profile-and-verifier.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-21-kafka-only-phase-a-profile-and-verifier.md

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
- [x] `deploy/dapr/qualification/README.md` & `_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-production-dapr-runtime-pin-and-durable-broker-qualification-plan.md` -- document invocation/predicates, note pending offline `apache/kafka:4.3.1` image audit-log check, and record offline verification -- keeps handoff truthful.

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

### spec-3-21-builds-v6-12-2-pin-alignment.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-21-builds-v6-12-2-pin-alignment.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** EventStore `.config/dotnet-tools.json` pins `Hexalith.Builds.Module.Cli` `6.8.5`, `references/Hexalith.Builds` points to untagged `6d560cb3`, and `v6.12.2`'s authenticated `hexalith-package-publication.v1.json` sits ephemerally in `/tmp` without an offline-verified `6.12.2` CLI archive.

**Approach:** Execute approved Story 3.21 `C1` alignment in EventStore: commit `v6.12.2`'s `hexalith-package-publication.v1.json` at `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json`, align `.config/dotnet-tools.json` (`6.8.5` → `6.12.2`) and `references/Hexalith.Builds` (`6d560cb3` → tagged `v6.12.2` / `9ebef3185051adc0dc0c0393e9c33998f048d712`), perform a one-time hash-verified fetch of `Hexalith.Builds.Module.Cli` `6.12.2` `.nupkg` from `api.nuget.org` into local cache/offline feed to prove CLI/catalog parity and isolated offline Release `dotnet restore`, and record exact verification evidence in Story 3.21.

## Boundaries & Constraints

**Always:** Retain `hexalith-package-publication.v1.json` at `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json` (Decision 1A). Fetch `hexalith.builds.module.cli.6.12.2.nupkg` once from `api.nuget.org` and verify its `archiveSha256` before extracting or restoring, then run all restore/catalog checks strictly offline against local cache/flat feed (Decision 2A). Keep all six `deploy/dapr/qualification/runtime-lock*.json` files, `platform-candidate-02.json`, and existing `public-identities/*` archives byte-identical. Confirm identical Git tree (`ff6e7b1b14bd52563be1cb30fff99c88585fd9c8`) when checking out `v6.12.2`, with zero nested submodule updates. Pass `scripts/check-committed-files.sh` (no `evidence/`, <= 1 MiB). Verify 6/6 `Dapr.*` `1.19.1` SHA-256 and `PackageArchiveReader.GetContentHash` SHA-512 across all Release `project.assets.json` files. Keep Story 3.21 `in-progress`, Candidate-02 `20/24` FAIL, RabbitMQ DW-28 deferral, and production eligibility `FAIL` unchanged.

**Never:** Edit `references/Hexalith.Platform`, `references/Hexalith.CiCd`, or any other submodule; run Docker, Kubernetes, or hosted CI dispatch; touch sealed `.github/workflows/{ci,integration}.yml`, `Directory.Packages.props`, or unrelated `.config/dotnet-tools.json` tools; commit `.nupkg` binaries or `evidence/`; or weaken NuGet audits/tests.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Publication retention | `/tmp/hexalith-package-publication.v1.json` (50,575 B) | Committed at `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json`; SHA-256 `d007b6dd…`, `version: "6.12.2"`, `sha: "9ebef318…"` | FAIL on missing file, hash drift, or `check-committed-files.sh` violation |
| Pin alignment | `.config/dotnet-tools.json` + `references/Hexalith.Builds` | CLI `6.12.2` + gitlink `9ebef318…` (tree `ff6e7b1b…`); other tools unchanged | FAIL on pin/gitlink mismatch, dirty submodule, or tree drift |
| CLI & catalog proof | Verified `Hexalith.Builds.Module.Cli` `6.12.2` `.nupkg` vs `v6.12.2` source | `archiveSha256` (`2e02e6b4…`), `Tooling.dll` (`4416c061…`), `--version` (`6.12.2+9ebef318…`), and embedded catalog match source (`1.19.2`/`1.19.1`/`1.19.1`) | FAIL before restore on any archive, DLL, version, or catalog mismatch |
| Offline Release restore | Empty `NUGET_PACKAGES` + flat local feed + `Hexalith.EventStore.slnx` | Clean Release restore; 6/6 `Dapr.*` `1.19.1` SHA-256 and SHA-512 match baseline | FAIL if any project fails or any `Dapr.*` hash diverges |
| Tamper guard | Pin-alignment verifier tests on valid vs mutated inputs | Valid repo state passes; mutated version, commit SHA, or digest fails closed | Non-zero exit naming exact mismatched field |

</frozen-after-approval>

## Code Map

- `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json` (new) — retained copy of `/tmp/hexalith-package-publication.v1.json` (SHA-256 `d007b6dd2cdfa6885ab45642bb1eb9cb8252cd1f374604b04d1c841ef5d27dac`, run `46589344222`, artifact `15459042264`, `archiveSha256` `2e02e6b483701c9f4ad31d721f81b10ef4f763d207a0b3351f6cc85e7eed13c9`, `Tooling.dll` `4416c0612a1026850391821b440e14561c371720858663cda66b06ddc7533397`).
- `.config/dotnet-tools.json` (L19–22) — bump `hexalith.builds.module.cli` `6.8.5` → `6.12.2`; preserve other two tools.
- `references/Hexalith.Builds` — gitlink `6d560cb3726c95ce3d2a574cb2bf692d8dda6223` → `9ebef3185051adc0dc0c0393e9c33998f048d712` (`v6.12.2`, tree `ff6e7b1b14bd52563be1cb30fff99c88585fd9c8`); provides `Tools/write-platform-version-catalog.ps1` and `Props/dapr-toolchain-sha256.json`.
- `scripts/check-committed-files.sh`, `scripts/check-doc-versions.sh`, `tests/Hexalith.EventStore.Contracts.Tests/Packaging/PackageOwnershipGovernanceTests.cs` — existing guards; run unchanged.
- `tools/tests/test_builds_pin_alignment.py` (new) — offline alignment + tamper regression tests.
- `_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-production-dapr-runtime-pin-and-durable-broker-qualification-plan.md` — append `C1` verification record; keep `in-progress`.
- Immutable: all six `runtime-lock*.json`, `platform-candidate-02.json`, existing `public-identities/*`, `.github/workflows/{ci,integration}.yml`, `Directory.Packages.props`.

## Tasks & Acceptance

**Execution:**
- [x] `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json` -- copy `/tmp/hexalith-package-publication.v1.json` and verify exact SHA-256, `version: "6.12.2"`, and `sha: "9ebef318…"` -- durably retains authenticated Builds `v6.12.2` provenance.
- [x] `.config/dotnet-tools.json` & `references/Hexalith.Builds` -- set `hexalith.builds.module.cli` to `6.12.2` and checkout `v6.12.2` (`9ebef318…`), confirming tree `ff6e7b1b…` -- resolves EventStore manifest/gitlink drift.
- [x] Local NuGet cache (`~/.nuget/packages/hexalith.builds.module.cli/6.12.2/`) & temp offline feed -- download `hexalith.builds.module.cli.6.12.2.nupkg` once from `api.nuget.org`, assert exact `archiveSha256` and `Tooling.dll` SHA-256 before restore, populate local cache, run isolated offline `dotnet tool restore` (`hexalith-module --version` = `6.12.2+9ebef318…`), and compare embedded `platform-version-catalog.json` against `v6.12.2` `Tools/write-platform-version-catalog.ps1` (`1.19.2`/`1.19.1`/`1.19.1`) -- proves CLI/source parity.
- [x] Isolated offline Release restore -- run clean `dotnet restore Hexalith.EventStore.slnx --no-http-cache -p:Configuration=Release -m:1` against empty `NUGET_PACKAGES` + flat local feed and audit 6/6 `Dapr.*` `1.19.1` SHA-256 and `PackageArchiveReader.GetContentHash` SHA-512 across all `project.assets.json` files -- proves zero SDK drift.
- [x] `tools/tests/test_builds_pin_alignment.py` -- add positive and tamper tests covering `.config/dotnet-tools.json`, `references/Hexalith.Builds`, `Props/dapr-toolchain-sha256.json`, and the retained `v6.12.2` publication manifest -- enforces fail-closed alignment.
- [x] `_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-production-dapr-runtime-pin-and-durable-broker-qualification-plan.md` -- record exact `C1` hashes, commands, and pass counts while keeping Story 3.21 `in-progress` -- preserves truthful handoff.

**Acceptance Criteria:**
- Given aligned EventStore pins (`6.12.2` / `v6.12.2`) and the retained `v6.12.2` publication manifest, when `check-committed-files.sh`, `check-doc-versions.sh`, `PackageOwnershipGovernanceTests`, and the Python qualification + pin-alignment suites run, then all pass and all six `runtime-lock*.json` files remain byte-identical.
- Given isolated offline `dotnet tool restore` and Release `dotnet restore Hexalith.EventStore.slnx`, when `hexalith-module`, embedded catalog, and every `project.assets.json` are audited, then `6.12.2+9ebef318…`, catalog SHA-256, and 6/6 `Dapr.*` `1.19.1` hashes match exactly.
- Given Story 3.21 gates, when inspected after completion, then Story 3.21 stays `in-progress`, Candidate-02 stays `20/24` FAIL, RabbitMQ stays deferred (DW-28), and production eligibility stays `FAIL`.

## Implementation Notes

- Retained `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json` (50,575 B, SHA-256 `d007b6dd2cdfa6885ab45642bb1eb9cb8252cd1f374604b04d1c841ef5d27dac`).
- Updated `.config/dotnet-tools.json` (`hexalith.builds.module.cli` `6.8.5` → `6.12.2`) and checked out `v6.12.2` (`9ebef3185051adc0dc0c0393e9c33998f048d712`, tree `ff6e7b1b14bd52563be1cb30fff99c88585fd9c8`) in `references/Hexalith.Builds` with zero nested submodule updates.
- Verified `hexalith.builds.module.cli.6.12.2.nupkg` (`archiveSha256` `2e02e6b4…`, `Hexalith.Builds.Tooling.dll` `4416c061…`, 330/330 manifest files), populated `~/.nuget/packages/hexalith.builds.module.cli/6.12.2/`, verified isolated offline `dotnet tool restore` (`hexalith-module --version` = `6.12.2+9ebef3185051adc0dc0c0393e9c33998f048d712`), and confirmed embedded-vs-source `platform-version-catalog.json` byte-for-byte parity (SHA-256 `f1a584468fba80b3880277cd5aaeec60389ff989c66caf52ad76b6bb95dec03c`; Dapr `1.19.2`/`1.19.1`/`1.19.1`).
- Isolated offline Release `dotnet restore Hexalith.EventStore.slnx` produced 72 `project.assets.json` files with 6/6 `Dapr.*` `1.19.1` SHA-256 and `PackageArchiveReader.GetContentHash` SHA-512 exact matches.
- Added `tools/tests/test_builds_pin_alignment.py` (13/13 PASS; enrolled in `scripts/ci-product-checks.py` offline discovery) and recorded exact `C1` verification in Story 3.21.
- Pre-existing baseline blocker observed on `HEAD` (`5fe25baa6`): commit `a613898ec` (`DW-714`) modified `src/Hexalith.EventStore.Aspire/DevelopmentRouteCatalogTransport.cs` (`1c5381b9…` → `e7a8c17f…`) without archiving the displaced pre-DW-714 file in `deploy/dapr/qualification/public-identities/1.19.1-original-inputs/`, causing historical `1.19.1`-lock tests in `test_dapr_kafka_only_qualification.py` (2/15), `test_dapr_runtime_qualification.py`, `test_dapr_platform_broker_configuration.py`, and `test_dapr_platform_broker_qualification.py` to fail with `ValueError: inputs.src/Hexalith.EventStore.Aspire/DevelopmentRouteCatalogTransport.cs: source/component bytes drifted`. Existing `public-identities/*` archives were left untouched per C1 boundaries.

## Spec Change Log

## Review Triage Log

Review pass 1: all three independent review layers (`edge-case-hunter`, `blind-hunter`, `verification-gap`) completed before triage. No `intent_gap` or `bad_spec` entries; 1 finding rejected as `false` (`EH9`), 2 findings grouped into 1 pre-existing `defer` entry (`EH12`/`BH12`), and 27 findings grouped into 11 `patch` items sent to the implementation subagent.

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| EH1: `test_builds_pin_alignment.py:184-230` non-dict `dotnet-tools.json` | high | patch | Verified: `if isinstance(tools_data, dict):` has no `else`, so valid non-object JSON (`[]`, `null`) skips all checks and passes. |
| EH2: `test_builds_pin_alignment.py:292-335` non-dict `dapr-toolchain-sha256.json` | high | patch | Verified: `if isinstance(toolchain_data, dict):` has no `else`, so valid non-object JSON skips all toolchain and lock checks and passes. |
| EH3: `test_builds_pin_alignment.py:311-334` missing Kafka lock file | high | patch | Verified: `if lock_path.is_file():` has no `else`, so deleting `runtime-lock-1.19.2-kafka-only-v1.json` silently skips the cross-check and passes. |
| EH4: `test_builds_pin_alignment.py:313-322` malformed/non-dict Kafka lock | medium | patch | Verified: `json.loads(lock_path.read_text(...))` lacks `try/except` and dict guards on `lock_data`/`runtime`/`archives`, raising unhandled exceptions instead of returning errors. |
| EH5: `test_builds_pin_alignment.py:340` invalid UTF-8 in `Directory.Packages.props` | medium | patch | Verified: `props_path.read_text(encoding="utf-8")` has no `UnicodeDecodeError` handling and crashes instead of returning a fail-closed error. |
| EH6: `test_builds_pin_alignment.py:225-230` `rollForward: 0` passes `!= False` | low | patch | Verified: `EXPECTED_OTHER_TOOLS` compares with `!=`, where Python treats `0 == False`, unlike the strict `is not False` check on `hexalith.builds.module.cli`. |
| EH7: `test_builds_pin_alignment.py:184-187` missing `version`/`isRoot` check | medium | patch | Verified: `.config/dotnet-tools.json` validation does not assert top-level `"version": 1` (int) or `"isRoot": true`, allowing parent-manifest traversal. |
| EH8: `test_builds_pin_alignment.py:264-274` unqualified tag ref `v6.12.2` | medium | patch | Verified: `git rev-parse v6.12.2^{commit}` resolves a branch named `v6.12.2`; must use `--verify refs/tags/v6.12.2^{commit}`. |
| EH9: `test_builds_pin_alignment.py:236-280` superproject `ls-files --stage` gitlink | false | reject | Refuted: in CI/clean checkouts `git submodule update --init` checks out the committed gitlink into `references/Hexalith.Builds`, so `HEAD` inside the submodule catches a stale committed gitlink; enforcing index `ls-files --stage` inside unit tests breaks pre-staging local development and no-`git-add` review runs. |
| EH10: `test_builds_pin_alignment.py:349-367` only `Dapr.Client` checked | medium | patch | Verified: `Props/Directory.Packages.props` defines 8 `Dapr.*` `1.19.1` `PackageVersion` entries; checking only `Dapr.Client` misses skew in the other 7 packages. |
| EH11: `test_builds_pin_alignment.py:553-560` tamper `git commit` GPG/hooks fragility | medium | patch | Verified: `git commit --quiet -m "test: tamper"` omits `--no-gpg-sign --no-verify` and fails on hosts with global signing or hooks. |
| EH12: `spec-3-21-builds-v6-12-2-pin-alignment.md:62` claim check (4 suites fail on DW-714) | high | defer | Verified pre-existing defect: commit `a613898ec` (`DW-714`) before baseline `5fe25baa6` modified `DevelopmentRouteCatalogTransport.cs` without archiving the displaced copy under `1.19.1-original-inputs/`; C1 boundaries forbid modifying existing `public-identities/*`, so deferred to `deferred-work.md`. |
| EH13: `test_builds_pin_alignment.py:184-335` claim check (non-object JSON / missing lock) | high | patch | Verified: same root causes as EH1, EH2, and EH3. |
| BH1: `test_builds_pin_alignment.py:178-184,286-292,116-121` non-dict JSON fail-open | high | patch | Verified: same root cause as EH1/EH2 (`pub_data` also gets explicit non-dict guard). |
| BH2: `test_builds_pin_alignment.py:311-334` missing/malformed lock & runtime version check | high | patch | Verified: same root cause as EH3/EH4; also check `runtime.version`/`runtime.cliVersion`/`sdk.version` on `runtime-lock-1.19.2-kafka-only-v1.json`. |
| BH3: `test_builds_pin_alignment.py:232-281,421-429` missing `--show-toplevel` & nested submodule check | medium | patch | Verified for `--show-toplevel == builds_dir.resolve()` and nested `submodule status` missing from `verify_builds_pin_alignment` (and `--verify-repo`); superproject index `ls-files --stage` part refuted per EH9. |
| BH4: `test_builds_pin_alignment.py:336-367` regex XML parsing & partial `Dapr.*` check | medium | patch | Verified: `re.search` matches XML comments and duplicate overrides, and misses 7 of 8 `Dapr.*` entries; switch to `xml.etree.ElementTree` with `UnicodeDecodeError`/`ParseError` handling. |
| BH5: `test_builds_pin_alignment.py:265` unqualified tag ref | medium | patch | Verified: same root cause as EH8. |
| BH6: `test_builds_pin_alignment.py:184-230` `version`/`isRoot`, extra tool keys, `0 == False` | medium | patch | Verified: same root causes as EH6/EH7 plus missing exact-key check on tool entries. |
| BH7: `test_builds_pin_alignment.py:121-172` & Story 3.21 L670 `artifactDigest`/duplicate/`files` count | low | patch | Verified: `artifactDigest`, single-match package check, and 330-entry `files` count are omitted in verifier/Story 3.21 (file SHA-256 guards bytes, trivial to assert explicitly). |
| BH8: `test_builds_pin_alignment.py:71-72,88-93` dead `_sha256_file` and unused kwargs | low | patch | Verified: `_sha256_file`, `check_git_tree`, and `check_git_tag` are unused dead code; trivial deletion. |
| BH9: `test_builds_pin_alignment.py:405-609` missing tamper tests | medium | patch | Verified: missing tests for same-tree untagged commit, branch-spoofed/missing tag, lock mutations/deletion, `placement`/`scheduler`, non-dict JSON, XML-commented/other `Dapr.*` props, and invalid `dotnet-tools.json` fields. |
| BH10: `scripts/ci-product-checks.py` missing CI wiring for `test_builds_pin_alignment.py` | high | patch | Verified: `test_builds_pin_alignment.py` is not invoked by any CI check; wiring into `scripts/ci-product-checks.py` offline tuple keeps sealed workflows untouched. |
| BH11: Story 3.21 L680 `check-committed-files.sh` didn't inspect untracked new files | medium | patch | Verified: default `check-committed-files.sh` checks `git ls-files --stage` only; verify both new files via `check-committed-files.sh --staged` in a disposable clone and record accurately without mutating repo index. |
| BH12: `spec-3-21-builds-v6-12-2-pin-alignment.md:5,62,73,75` unmet AC1 / no DW item | high | defer | Spec-edit ask rejected per step-04 rule; underlying pre-existing DW-714 drift deferred to `deferred-work.md` (same root cause as EH12). |
| BH13: Story 3.21 L656,670-689 truncated hashes, placeholder arg, missing link/note | low | patch | Verified: C1 verification section truncates 4 SHA-256s, uses placeholder `--platform-config <schema-1-kafka-only>`, omits baseline link and EventStore row-1 resolution note; trivial cleanup. |
| VG1: `scripts/ci-product-checks.py:71-77` `test_builds_pin_alignment.py` unexecuted in CI | high | patch | Pre-verified: same root cause as BH10; wire `"test_builds_pin_alignment.py"` into `scripts/ci-product-checks.py:71-77`. |
| VG2: `test_builds_pin_alignment.py:311-334` Kafka-lock cross-check unpinned by tamper tests | high | patch | Pre-verified: deleting lines 311-334 leaves all 14 tests passing; add lock mutation & missing-lock tamper tests. |
| VGO1: `test_builds_pin_alignment.py:178-184,286-292` non-dict JSON fail-open | high | patch | Verified: same root cause as EH1/EH2/BH1. |
| VGO2: `test_builds_pin_alignment.py:311-334` missing/malformed Kafka lock fail-open/crash | high | patch | Verified: same root cause as EH3/EH4/BH2. |

## Verification

**Commands (final post-review-patch verification):**
- `bash scripts/check-committed-files.sh && bash scripts/check-doc-versions.sh` -- PASS (`10958` tracked files pass; `1.19.1, 4 rows verified`; disposable-repo `check-committed-files.sh --staged` passed on both new files: `50,575` B publication manifest and `test_builds_pin_alignment.py`).
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_builds_pin_alignment.py' -v` -- PASS (**13/13**); `python3 -B tools/tests/test_builds_pin_alignment.py --verify-repo .` -- exit `0`.
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_managed_product_fixtures.py'` -- PASS (**15/15**); `test_dapr_broker_qualification.py` (**25/25**), `test_dapr_broker_execution_profile.py` (**6/6**), `test_check_committed_files.py` (**19/19**).
- `python3 -B tools/install-dapr-qualification-tools.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json --validate-only` & `qualify-dapr-brokers.py --validate-only` (with inline Kafka-only schema-1 `--platform-config`) -- exit `0` (`lockedInputs: 61`, `vectors: 12`, `brokers: ["kafka"]`, `diagnosticVersion: 2`).
- `dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj -c Debug --no-restore -m:1` (`0 warnings, 0 errors`) & `PackageOwnershipGovernanceTests` -- PASS (**10/10**).
- Isolated offline `dotnet tool restore` (`hexalith-module --version` = `6.12.2+9ebef3185051adc0dc0c0393e9c33998f048d712`), embedded-vs-source `platform-version-catalog.json` parity (SHA-256 `f1a584468fba80b3880277cd5aaeec60389ff989c66caf52ad76b6bb95dec03c`; `1.19.2`/`1.19.1`/`1.19.1`), and isolated offline Release `dotnet restore Hexalith.EventStore.slnx` (**72** `project.assets.json`, **6/6** `Dapr.*` `1.19.1` SHA-256 & `PackageArchiveReader.GetContentHash` SHA-512 exact match) -- PASS.
- `git diff --check` + byte-equality check on all six `runtime-lock*.json`, `platform-candidate-02.json`, existing `public-identities/*`, `.github/workflows/{ci,integration}.yml`, and `Directory.Packages.props` -- zero drift; Story 3.21 stays `in-progress` in `sprint-status.yaml` and Story 3.21 spec.
- Pre-existing baseline failure on `HEAD` (`5fe25baa6`, unrelated to C1): historical `1.19.1` lock tests in `test_dapr_kafka_only_qualification.py` (2/15 errors) and the three other `1.19.1`-lock suites fail on pre-baseline commit `a613898ec` (`DW-714`) `DevelopmentRouteCatalogTransport.cs` drift; deferred to `deferred-work.md`.

### spec-3-21-dapr-1-19-2-execution-profile.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-21-dapr-1-19-2-execution-profile.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Bind the owner-approved Dapr runtime/control-plane and components-contrib 1.19.2, CLI and .NET SDK 1.19.1 to a versioned EventStore profile and the exact Platform comparison configuration. Verify the installer, producer and independent verifier offline, preserving the historical profiles, packets and 24-vector predicates. Keep live capture blocked pending supported remediation, Kafka witnesses, Builds adoption and separate hosted approval. Record the exact handoff and gate owners in Story 3.21. Candidate-02 remains technical FAIL at 20/24. Selection, production eligibility, target custody and G5 remain pending.

</frozen-after-approval>

## Implementation Notes

The explicit profile uses the existing schema-3 packet format and the original
24-vector contract. It locks the comparison configuration by bytes and uses the
Linux amd64 image children for this lane. Historical locks stay byte-identical.
Their exact displaced inputs are retained under
`deploy/dapr/qualification/public-identities/1.19.1-platform-config-v1-inputs/`.
Historical hosted packets retain their own verifier revision.

The installer and producer expose `--validate-only`. The live producer refuses
this preparation profile before output creation. The verifier accepts truthful
negative fixture evidence for integrity and independently checks technical
qualification and authority. The C# caller requires a fresh evidence directory
and surfaces capture refusal before attempting packet verification.

[Story 3.21 records the Platform handoff and remaining gates](story-production-dapr-runtime-pin-and-durable-broker-qualification-plan.md#1192-execution-profile-preparation--2026-11-26).

The independent review surfaced historical source, matrix and cleanup controls.
Candidate-02 replays at its original source SHA with all three expected exits
and transcript hashes. The versioned verifier refuses additional broker keys
and contradictory cleanup error inventories. Offline controls cover both tool
archives and extracted hashes, blocked capture and the executed-receipt checks
using synthetic data. Actual loaded CLI and container image receipt binding
remain part of the separate toolchain and hosted preflight evidence.

### spec-3-21-phase-b-rehearsal-intake-and-handoff.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-21-phase-b-rehearsal-intake-and-handoff.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 3.21 Phase A Hosted Attempt 2 (`Run 46700491285`) passed 12/12 Kafka vectors, yet EventStore has no offline verifier for incoming Platform Story 4.17 Phase B staging/Kubernetes rehearsal receipts, and pre-Attempt-2 handoff docs and a superseded Nov 26 sub-spec still report Phase A as pending or `in-progress`.

**Approach:** Add an unlocked stdlib-only Phase B rehearsal receipt verifier CLI (`hexalith.eventstore.dapr-phase-b-rehearsal-receipt.v1`) with CI-enrolled mutation tests, refresh Story 3.21's post-Attempt-2 handoff docs, and mark `spec-3-21-dapr-1-19-2-execution-profile.md` `superseded`.

## Boundaries & Constraints

**Always:** Keep all 7 `deploy/dapr/qualification/runtime-lock*.json` files, `platform-candidate-02.json`, `public-identities/*`, and all 61 files hash-locked in `runtime-lock-1.19.2-kafka-only-v2.json` byte-identical. Put new code/tests strictly in new unlocked files with zero runtime dependency on `references/` submodules (`submodules: false` CI safe). Bind Attempt 2 (`Run 46700491285`), Story 4.5 (`dapr-1.19.2.json` SHA-256 `4d245c228e0cab47e5f0df22bd1746daa83a0c8c79dbe802345dc26565981087`, Helm record `a8a65dec…`), and Builds `v6.12.2` constants verbatim from the Code Map sources, and load `v2` lock/Builds publication digests plus Dapr `1.19.2` / CLI & SDK `1.19.1` / Kafka `4.3.1` chart and image digests dynamically from EventStore's tracked files. Enforce `ProductionProfileV2`'s OpenBao floor (`>= 2.7.1`, or `2.6.x >= 2.6.4`), reject SQLite actor readback and non-Kafka brokers, require 9 Kubernetes checks and 7 Phase B vectors (including `cold-cert-revocation`), and keep `--require-production-authority` truthful `FAIL` (exit `1`, `selectedBroker: null`, `productionEligibility: "FAIL"`). Keep existing `<frozen-after-approval>` blocks intact, Story 3.21 `in-progress`, and `scripts/check-committed-files.sh` passing.

**Never:** Modify any hash-locked `tools/dapr_*.py`, `tools/qualify-*.py`, `tools/validate-dapr-broker-qualification.py`, `tools/tests/test_dapr*qualification.py`, or `DurableBroker*.cs`. Run live Docker, Kubernetes, CI, or network calls. Weaken `tools/publication_authority.py`, alter `src/` contracts, claim Phase B execution or AD-26 promotion, or write under `evidence/`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Valid Phase B receipt | Closed v1 JSON binding Attempt 2, exact `v2`/Builds/4.5/4.16 pins, OpenBao `>= 2.6.4`/`>= 2.7.1`, non-SQLite actor backend, 9/9 K8s checks `PASS`, 7/7 Phase B vectors `PASS` (distinct `cold-cert-revocation` certs, `staleEffects == 0`), `selectedBroker: null`, `productionEligible: false` | `--allow-failures` and default exit `0` (`integrity: "PASS"`, `technicalQualification: "PASS"`, `productionEligibility: "FAIL"`); `--require-production-authority` exits `1` | Canonical JSON on stdout; empty stderr |
| Integrity-valid failed rehearsal | Schema- and pin-valid receipt with any K8s check or Phase B vector `FAIL` (or `cold-cert-revocation` `staleEffects > 0` / `oldCertRejected != true`) | `--allow-failures` exits `0` (`integrity: "PASS"`, `technicalQualification: "FAIL"`, failed names listed); default and `--require-production-authority` exit `1` | Report all failed checks/vectors verbatim |
| Pin or boundary violation | Tampered Attempt 2/lock/Builds/4.5 digest, mutable `:tag` image, Dapr `< 1.18.3`, OpenBao `2.6.2`, `broker != "kafka"`, `actorStateBackend == "sqlite"`, `selectedBroker != null`, or `productionEligible: true` | Exit `2` in all modes naming offending field path | Fail closed; never emit PASS |
| Malformed or unsafe input | Duplicate JSON keys, depth `> 32`, unknown key, missing check/vector, symlinked path, or private key / `secretValue` / `password` / `token` | Exit `2` naming structural/hygiene violation with zero secret echo | Reject before technical evaluation |
| Phase A lock immutability | All 7 locks and 61 `v2`-locked files after changes | `v2` `--validate-only`, `test_dapr*qualification.py`, and `test_builds_pin_alignment.py` pass unchanged | Fail on any locked hash drift |

</frozen-after-approval>

## Code Map

- `deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json` — read-only Phase A `v2` lock (`36c4c5b1…`, 61 locked inputs). Do NOT edit.
- `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json` — read-only Builds `v6.12.2` manifest (`d007b6dd…`).
- `tools/publication_authority.py` (L41–45, L62–150) — mirror stdlib duplicate-key/depth/symlink/SHA/timestamp idioms; keep `STORY_3_21_QUALIFICATION_VERIFIER_UNAVAILABLE` untouched.
- `src/Hexalith.EventStore.Contracts/Deployment/ProductionProfileValidator.cs` (L501–502) — read-only reference for OpenBao floor (`>= 2.7.1`, or `2.6.x >= 2.6.4`).
- `scripts/ci-product-checks.py` (L71–77) — unlocked CI Python test list; enroll `test_dapr_phase_b_rehearsal.py`.
- `deploy/dapr/qualification/README.md` (L368–415) — unlocked guide; record Attempt 2 `12/12 PASS` and Phase B intake CLI.
- `docs/implementation/story-3-21-broker-remediation-evidence-contract.md` (L3–17) & `story-3-21-kafka-bounded-investigation.md` (L3–11) — add Attempt 2 `12/12 PASS` + `v2` (`operation = WRITE`) + Phase B cold-cert status banner above preserved history.
- `_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-production-dapr-runtime-pin-and-durable-broker-qualification-plan.md` (L533, L556, L725, L730–749, L832–881) — authoritative full Attempt 2 and Story 4.5 64-hex hashes; append post-Attempt-2 Phase B intake and refreshed 3.17/5.7/5.9/3.19 handoff notes preserving `<frozen-after-approval>`.
- `tools/tests/test_builds_pin_alignment.py` (L18–27) — authoritative Builds `v6.12.2` commit/publication constants. Read-only.
- `_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-21-dapr-1-19-2-execution-profile.md` (L1–9) — set frontmatter `status: 'superseded'` (`superseded_by` / `superseded_on`), preserving `<frozen-after-approval>`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/dapr_phase_b_rehearsal.py` — implement stdlib-only `hexalith.eventstore.dapr-phase-b-rehearsal-receipt.v1` loader and `validate_rehearsal_receipt()` binding Attempt 2, `v2` lock/Builds/4.5/4.16 pins, OpenBao floor, 9 K8s checks (`admissionAndSidecarInjection`, `mtlsAndTrustDomain`, `dnsAndNativeTls`, `openBaoGrantsAndGenerations`, `topicCatalogAndDlq`, `durableStorageRestart`, `schedulerAndPlacement`, `isolatedRestore`, `declarationDerivedSubscriptions`), 7 Phase B vectors (`cold-cert-revocation`, `at-least-once-delivery`, `message-identity`, `deduplication`, `dead-letter-capture`, `delivery-retention`, `backlog-recovery`), secret-leak rejection, and truthful authority refusal — enables offline verification of incoming Platform Phase B receipts without touching locked Phase A tools.
- [x] `tools/validate-dapr-phase-b-rehearsal.py` — add thin CLI (`<receipt.json> [--profile <v2-lock>] [--allow-failures] [--require-production-authority]`) returning exit `0`/`1`/`2` and canonical JSON — gives Platform 4.17 and CI a deterministic intake gate.
- [x] `tools/tests/test_dapr_phase_b_rehearsal.py` and `scripts/ci-product-checks.py` — unit/CLI/mutation tests covering every I/O matrix row and lock immutability; enroll test file in `scripts/ci-product-checks.py` — guards regressions in product CI.
- [x] `deploy/dapr/qualification/README.md`, `docs/implementation/story-3-21-broker-remediation-evidence-contract.md`, and `docs/implementation/story-3-21-kafka-bounded-investigation.md` — record Attempt 2 `12/12 PASS` and Phase B intake CLI/contract above preserved history — eliminates stale pre-Attempt-2 status wording.
- [x] `_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-production-dapr-runtime-pin-and-durable-broker-qualification-plan.md` and `_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-21-dapr-1-19-2-execution-profile.md` — append dated post-Attempt-2 Phase B intake + refreshed 3.17/5.7/5.9/3.19 handoff notes and verification commands to parent spec (keeping `status: in-progress`); mark Nov 26 sub-spec `status: superseded` — keeps BMAD tracking and downstream handoffs current.

**Acceptance Criteria:**
- Given product CI's Python test runner, when `test_dapr_phase_b_rehearsal.py` is enrolled in `scripts/ci-product-checks.py`, then it runs offline with stdlib only and zero live Docker/Kubernetes/network calls.
- Given Story 3.21 tracking and `scripts/check-committed-files.sh`, when checked after implementation, then parent Story 3.21 remains `in-progress`, `spec-3-21-dapr-1-19-2-execution-profile.md` is `superseded`, no `<frozen-after-approval>` block is altered, and `check-committed-files.sh` exits `0`.

## Implementation Notes

- Added unlocked stdlib-only verifier [dapr_phase_b_rehearsal.py](../../../../../tools/dapr_phase_b_rehearsal.py), CLI [validate-dapr-phase-b-rehearsal.py](../../../../../tools/validate-dapr-phase-b-rehearsal.py), and 9-test mutation suite [test_dapr_phase_b_rehearsal.py](../../../../../tools/tests/test_dapr_phase_b_rehearsal.py) enrolled in [ci-product-checks.py](../../../../../scripts/ci-product-checks.py).
- Refreshed Attempt 2 `12/12 PASS` & Phase B intake banners/handoffs in [README.md](../../../../../deploy/dapr/qualification/README.md), [story-3-21-broker-remediation-evidence-contract.md](../../../../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md), [story-3-21-kafka-bounded-investigation.md](../../../../../docs/implementation/story-3-21-kafka-bounded-investigation.md), and [spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md](story-production-dapr-runtime-pin-and-durable-broker-qualification-plan.md), and marked [spec-3-21-dapr-1-19-2-execution-profile.md](../../../archive-v6/implementation/spec-3-21-dapr-1-19-2-execution-profile.md) `superseded`.
- Baseline note: `test_builds_pin_alignment.py` reports 11/13 PASS and 2 pre-existing failures on `HEAD` (`dd44399d8`) because `references/Hexalith.Builds` is pinned at `a22f775d9a96b6cf5e4f065bf8ed24106577ba99` instead of `v6.12.2` (`9ebef3185051adc0dc0c0393e9c33998f048d712`); neither the submodule nor `test_builds_pin_alignment.py` was modified.

## Spec Change Log

## Review Triage Log

| ID | Layer | Verdict | Route | Evidence |
| --- | --- | --- | --- | --- |
| VG-1 | verification-gap | medium | patch | Pre-verified gap: `runtime.images.*` lock-digest comparison (`tools/dapr_phase_b_rehearsal.py:848-852`) has no failure test because existing mutations fail `@sha256:` syntax earlier. |
| VG-2 | verification-gap | medium | patch | Pre-verified gap: `ALLOWED_ACTOR_STATE_BACKENDS` check (`L687-691`) is unreached because both tests contain `"sqlite"`. |
| VG-3 | verification-gap | medium | patch | Pre-verified gap: `story416.triggerDigest` validation under `appendProtectionStatus == "verified"` (`L946-947`) has no failure test. |
| VG-4 | verification-gap | medium | patch | Pre-verified gap: value-level `hvs.`, `ghp_`, `github_pat_`, and inline credential regexes in `SECRET_VALUE_PATTERNS` (`L223-226`) are unverified because `token-key` fails on key name first. |
| VG-5 | verification-gap | medium | patch | Pre-verified gap: `scripts/ci-product-checks.py:73` enrollment is checked only by source substring match rather than executing `offline()` with mocked runners. |
| VG-6 | verification-gap | high | patch | Verified at `L354-360, 383-384, 436-440`: forbidden/secret-bearing JSON keys echo verbatim in `field`/`error` and bypass `SECRET_VALUE_PATTERNS`. |
| BH-1 | blind-hunter | high | patch | Verified at `load_trusted_pins()` (`L504-569`): custom `--profile` is not verified against tracked `DEFAULT_PROFILE_RELPATH` SHA-256 or internal runtime/chart/manifest consistency, allowing forged profile+receipt to exit `0`. |
| BH-2 | blind-hunter | high | patch | Verified at `L332-340, 352-367, 383-384, 436-440`: `_check_depth()`, `scan_secret_hygiene()`, `unique_pairs()`, and `_require_closed_dict()` echo unredacted secret-bearing keys on stdout. |
| BH-3 | blind-hunter | medium | patch | Verified at `L220-228`: `SECRET_VALUE_PATTERNS` misses `hvr.`, empty-username URI `://:pass@`, JWTs, and inline `client_secret`/`vault_token`/`passphrase` assignments. |
| BH-4 | blind-hunter | medium | patch | Verified against `v2` lock `openbao.reference` (`2.6.2`) and `L693-700`: `rehearsal.openBao.image` is not prevented from reusing Phase A's vulnerable `2.6.2` OpenBao digest or Dapr/Kafka/workload digests. |
| BH-5 | blind-hunter | medium | patch | Verified at `L205`: `IMMUTABLE_IMAGE_RE` rejects valid `host:port/repo@sha256:...` staging registries and accepts malformed `..@sha256:...` paths. |
| BH-6 | blind-hunter | medium | patch | Verified at `L449-457, 491-501`: `_require_text` accepts whitespace-only and C1/bidi control chars, `rehearsal.namespace` is not checked as RFC 1123 DNS label, and `capturedAt` rejects fractional UTC seconds. |
| BH-7 | blind-hunter | medium | patch | Verified at `deploy/dapr/qualification/README.md:426-454`: prose omits exact closed schema key names needed by Platform Story 4.17 producers. |
| BH-8 | blind-hunter | false | reject | Checked `L1013-1061`: `--require-production-authority` still emits `technicalQualification: "FAIL"`, `failedChecks`, and `failedVectors` verbatim; distinct exit-2 vs exit-0/1 shapes match the spec I/O matrix. |
| BH-9 | blind-hunter | medium | patch | Verified at `L291-329`: NUL byte in path raises unhandled `ValueError`, and `os.open` lacks `O_NONBLOCK` for FIFO TOCTOU (`..` and symlink-ancestor checks remain intentional defense-in-depth). |
| BH-10 | blind-hunter | medium | patch | Verified at `tools/validate-dapr-phase-b-rehearsal.py:10`: CLI crashes with `ModuleNotFoundError` under `python3 -P` / `PYTHONSAFEPATH=1` (argparse stderr usage errors match repo CLI convention). |
| BH-11 | blind-hunter | low | patch | Verified at `L570-603`: `load_trusted_pins()` computes `pub_sha256` without pinning it to `d007b6dd...` or asserting `artifactRun`/`artifactId`. |
| BH-12 | blind-hunter | medium | patch | Verified at `test_dapr_phase_b_rehearsal.py:529-555`: test checks 61 `v2` inputs but not the 7 `runtime-lock*.json` files themselves, `platform-candidate-02.json`, or `builds-v6.12.2` manifest, and asserts brittle `len == 7`. |
| BH-13 | blind-hunter | medium | patch | Verified in `test_dapr_phase_b_rehearsal.py`: missing CLI `submodules: false` execution, tampered `--profile`, and file/type boundary tests (empty, UTF-8, directory, missing, top-level array, invalid `staleEffects`/`oldCertRejected`). |
| BH-14 | blind-hunter | low | patch | Self-spec verification edit rejected per review rule; verified parent spec `check-committed-files.sh` only checks tracked entries so the 4 new untracked files need explicit verification logged in parent spec. |
| EC-1 | edge-case-hunter | high | patch | Verified at `L352-367`: secret/forbidden key name echoes verbatim in `field`/`error` (same root cause as VG-6/BH-2). |
| EC-2 | edge-case-hunter | high | patch | Verified at `L379-386`: duplicate JSON key matching secret token leaks verbatim in stdout error (same root cause as VG-6/BH-2). |
| EC-3 | edge-case-hunter | high | patch | Verified at `L332-340`: depth `> 32` error runs before secret scan and echoes unredacted keys (same root cause as VG-6/BH-2). |
| EC-4 | edge-case-hunter | medium | patch | Verified at `L304-307`: NUL byte in path raises unhandled `ValueError` instead of exit `2` JSON (same root cause as BH-9). |
| EC-5 | edge-case-hunter | medium | patch | Verified at `L303-316`: missing `O_NONBLOCK` allows FIFO TOCTOU hang before `fstat` (same root cause as BH-9). |
| EC-6 | edge-case-hunter | medium | patch | Verified at `L449-457`: whitespace-only `clusterId` or `namespace` passes `_require_text` (same root cause as BH-6). |
| EC-7 | edge-case-hunter | medium | patch | Verified at `L205`: `host:port/` fails while `..@sha256:...` passes `IMMUTABLE_IMAGE_RE` (same root cause as BH-5). |
| EC-8 | edge-case-hunter | high | patch | Verified at `L510-538`: forged `--profile` or `runtime.version < runtime.minimum` bypasses `v2` lock binding (same root cause as BH-1). |
| EC-9 | edge-case-hunter | medium | patch | Verified at `tools/validate-dapr-phase-b-rehearsal.py:10`: `python3 -P`/`-I`/`PYTHONSAFEPATH=1` crashes with `ModuleNotFoundError` (same root cause as BH-10). |

## Verification

**Executed (2026-12-01, post-review patches):**
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest -v tools/tests/test_dapr_phase_b_rehearsal.py` — **10/10 PASS** (exit `0`).
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` — **177/177 PASS** unchanged (exit `0`).
- `python3 -B tools/install-dapr-qualification-tools.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json --validate-only` — **PASS** (exit `0`, `profileSha256: 36c4c5b157e7931cba494ad2bf9b36b4b5a2ef2210d495aa58c1a435959c4265`).
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_builds_pin_alignment.py'` — **11/13 PASS, 2 FAIL (pre-existing baseline `HEAD` `dd44399d8` pins `references/Hexalith.Builds` at `a22f775d`, untouched by this slice)**.
- `bash scripts/check-committed-files.sh && git diff --check` — **PASS** (exit `0`; verified `--staged` across all 4 newly added files before commit).

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R10 — FR32 in the approved v6 planning sources.
- R11 — FR34 in the approved v6 planning sources.
- R15 — NFR6 in the approved v6 planning sources.
- R22 — NFR17 in the approved v6 planning sources.
