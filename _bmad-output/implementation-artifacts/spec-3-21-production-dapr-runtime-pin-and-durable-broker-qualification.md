---
title: 'Story 3.21 Production Dapr Runtime and Durable Broker Qualification'
type: 'chore'
created: '2026-10-20'
status: 'in-progress'
baseline_commit: 'f6b545cd02632f662136d0b4b8e6952baa7afec3'
route: 'dispatch'
story_key: '3-21-production-dapr-runtime-pin-and-durable-broker-qualification'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-3-context.md'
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
[Broker evidence contract](../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md)

## Approved Kafka-only Phase A Admission Decisions — 2026-12-01

Owner `"apply recommended"` approved [sprint-change-proposal-2026-12-01-story-3-21-kafka-phase-a-admission.md](../planning-artifacts/sprint-change-proposal-2026-12-01-story-3-21-kafka-phase-a-admission.md) (**`A1 + B1-lean + C1 (v6.12.2)`**) to resolve the three Phase A Kafka-only admission blockers without modifying historical `diagnosticVersion: 1` locks, sealed packets, Candidate-02 (`20/24` technical FAIL), RabbitMQ DW-28 deferral, hosted-execution gates, production gates, AD-26 promotion, Story 4.16 Path C1 proof, or Story 8.11 G5:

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

Owner “approve and accept” (2026-11-01) accepts the [atomic conflict-protection scope](../planning-artifacts/sprint-change-proposal-2026-11-01-story-4-16-atomic-conflicting-writes.md). Define the module's required Dapr semantics and reusable test vectors, then evaluate Platform-supplied qualification of an exact supported SDK/runtime/component capable of mandatory actor revision comparison, create-once event identity and whole-batch rollback, with no same-identity raw/TTL/delete bypass and preserved authorized erasure. Platform owns concrete environment and provider/fault execution; EventStore owns the logical Dapr application assertions and rejection of an incapable profile. Include the accepted existing lifecycle-capability transport/HMAC-verifier custody extension in the exact capability/trust handoff; it is not already implemented. The inspected lock supplies no demonstrated mandatory primitive, and broker checks do not qualify it. Keep that gap unresolved until observed proof exists; a private runtime build or provider exception needs a separate decision. 4.16 retains the commit contract, actor integration and reused prevention tests. No candidate pin, frozen broker denominator, lifecycle status or production authority changes in this planning application.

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

- 2026-12-05: Recorded the blocked non-promoting Phase B Kubernetes rehearsal approval-request contract and cross-owner missing-input ledger (`approvalGranted: false`, `BLOCKED_NOT_FOR_EXECUTION`) starting from verified Phase A Attempt 2 (`Run 46700491285`, `v2` lock `36c4c5b1…`, Dapr `1.19.2`, CLI/SDK `1.19.1`, Kafka `4.3.1`, Builds `v6.12.2`, Platform 4.5 lock `4d245c22…` / record `a8a65dec…`). Owner `approve` accepted the pre-execution scope and gate criteria only; live execution remains blocked pending Story 4.28/4.14/4.15/Platform 4.16, frozen commits/images, reconciled Builds `v6.12.2` vs `v6.13.x` pins, declaration-derived Kafka+DLQ subscriptions (reconciling EventStore `360ee10fe`'s removal of `*.*.projection-changed`), and Platform's Phase B receipt producer. Preserves `<frozen-after-approval>`, `## Tasks & Acceptance`, `status: in-progress`, `selectedBroker: null`, `productionEligibility: FAIL`, and all locked Phase A inputs unchanged.

- 2026-12-01: Added unlocked stdlib-only Phase B staging/Kubernetes rehearsal receipt verifier (`tools/dapr_phase_b_rehearsal.py`, `tools/validate-dapr-phase-b-rehearsal.py`, schema `hexalith.eventstore.dapr-phase-b-rehearsal-receipt.v1`, zero runtime dependency on `references/`) and CI-enrolled mutation tests (`tools/tests/test_dapr_phase_b_rehearsal.py` in `scripts/ci-product-checks.py`), refreshed post-Attempt-2 handoff docs (`deploy/dapr/qualification/README.md`, `docs/implementation/story-3-21-broker-remediation-evidence-contract.md`, `docs/implementation/story-3-21-kafka-bounded-investigation.md`) and Story 3.17/5.7/5.9/3.19 handoffs below, and marked the superseded Nov 26 sub-spec `spec-3-21-dapr-1-19-2-execution-profile.md` `superseded`. All 7 `runtime-lock*.json` files, `platform-candidate-02.json`, `public-identities/*`, all 61 `v2`-locked files, `tools/publication_authority.py`, `<frozen-after-approval>`, and Story 3.21 `in-progress` status remain unchanged.

- 2026-12-01: Reconciled Platform Hosted Attempt 2 ([Run 46700491285](https://github.com/Hexalith/Hexalith.Platform/actions/runs/46700491285), tag `qualification/kafka-phase-a/attempt-2-f61055a6` at Platform `f61055a6`, EventStore `d118c1f86b53b1bc723fcecb7107335b993f5951`, `runtime-lock-1.19.2-kafka-only-v2.json` SHA-256 `36c4c5b1…`, artifact `15515797311` ZIP SHA-256 `a493bb4c…`): **12/12 Kafka vectors independently verified PASS** (`failedScenarios: []`), integrity/technical/cleanup PASS, authority expected rejection (`0/0/1`), and byte-identical local replay from isolated `git archive`. Phase A technical gate satisfied; Story 3.21 remains `in-progress` pending Platform Phase B staging/Kubernetes rehearsal, adopted AD-26 PR/CI/maintainer merge, Story 4.16 Path C1 proof, Story 7.22 restore posture, and Story 5.7/3.19 handoffs.

- 2026-12-01: Reconciled Platform Hosted Attempt 1 ([Run 46678385439](https://github.com/Hexalith/Hexalith.Platform/actions/runs/46678385439), Platform `4ae73c1e`, EventStore `d8f53d92d`, `runtime-lock-1.19.2-kafka-only-v1.json` `b7d623c2…`): integrity/cleanup/authority `0/1/1`, technical **FAIL (10/12 PASS, 2/12 FAIL: `kafka/secret-rotation`, `kafka/cancellation-backpressure`)**. Applied owner-approved **Option A** in versioned successor `deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json` (`profileId: "kafka-only-1.19.2-v2"`, `diagnosticVersion: 3`, SHA-256 `36c4c5b157e7931cba494ad2bf9b36b4b5a2ef2210d495aa58c1a435959c4265`): upgraded Phase A Kafka fixture to a 2-broker KRaft disposable Docker cluster on an owned network (`broker-1` `broker,controller`, `broker-2` `broker`, `--replica-assignment 1:2` on `qualification.backpressure`) with follower stop/ISR shrink (`2 -> 1`) + `min.insync.replicas=2` to reach genuine stock Kafka `4.3.1` `NOT_ENOUGH_REPLICAS` (bypassing Kafka `4.3.1` `Partition.effectiveMinIsr` clamping on `RF=1`), and fixed `diagnosticVersion: 3` `StandardAuthorizerData` audit matching to exact `operation = WRITE` while keeping `v1` (`b7d623c2…`) and all historical locks byte-identical with displaced `v1` inputs archived under `public-identities/1.19.2-kafka-only-v1-inputs/`. Preserves `<frozen-after-approval>`, `## Tasks & Acceptance`, `status: in-progress`, Candidate-02 (`20/24` FAIL), RabbitMQ DW-28 deferral, and all hosted/production/AD-26/4.16/G5 gates.

- 2026-12-01: Owner approved [sprint-change-proposal-2026-12-01-story-3-21-kafka-phase-a-admission.md](../planning-artifacts/sprint-change-proposal-2026-12-01-story-3-21-kafka-phase-a-admission.md) (`A1 + B1-lean + C1 (v6.12.2)`) for the forthcoming versioned Phase A Kafka-only 12-vector profile (`diagnosticVersion: 2`): `min.insync.replicas=2` (`NOT_ENOUGH_REPLICAS`) pressure rejection with non-vacuous zero acknowledged loss and bounded cancellation/recovery; dedicated live `old_publisher` rotation with pre-rotation `< 2.5s` control, `poll()/pid`/cert/KV separation, attributable Dapr `400–598` denial, stock broker `StandardAuthorizerData` `INFO` `DENY` audit, zero stale effects, and Phase B cold-cert deferral; and single tagged `Hexalith.Builds` `v6.12.2` (`9ebef318`) alignment with durable offline `hexalith-package-publication.v1.json` retention. Preserves `<frozen-after-approval>`, `## Tasks & Acceptance`, all historical locks/packets, Candidate-02 (`20/24` FAIL), RabbitMQ DW-28 deferral, `in-progress` status, and all hosted/production/AD-26/4.16/G5 gates.

- 2026-11-12: Evaluated Platform's retained candidate-01 hosted attempt and exact source/input bindings. The attempt ended before job allocation, with 0/24 observed vectors and no packet, verifier, cleanup or artifact-delivery proof. Recorded proposed inventory/documentation handoffs and current locked-input drift without refreshing profiles or advancing the open parent task. The completed input-enabling slice is no longer the next build target.

- 2026-11-11: Implemented the bounded Platform input seam through a separate explicit profile and schema-3 packet, with the same independently supplied JSON required for verification. Both prior locks, all 24 vectors and all five rejected guarantees remain. Platform's dated dispositions reject the historical reauthentication/alternate-exchange suggestions: RabbitMQ pressure needs a released runtime with the upstream confirm fix, and missing binding separately needs mandatory/return handling. No infrastructure, CI, broker selection or parent completion is claimed.

- 2026-11-11: The owner selected “approve and stop” for the [Platform configuration input slice](spec-3-21-platform-broker-configuration-input.md). Its status is now `ready-for-dev`; implementation has not started. Parent status and qualification results remain unchanged.

- 2026-11-11: The owner answered “yes” to reopening deferred broker remediation under Platform's ownership. Prepared the [Platform configuration input slice](spec-3-21-platform-broker-configuration-input.md) as a draft addressing Platform's documented harness-input blocker. This authorizes reopening/planning, not approval of the new spec or live execution. Closed refresh results, frozen parent intent and parent lifecycle remain unchanged.

- 2026-11-09: Checked the DurableBrokerQualificationFixture/Tests task against hosted run [42532776864](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/42532776864) on `0a6725d51`: C# capture PASS (1/1), all 24 vectors observed and preservation PASS. Separate guarantee results remain RabbitMQ rotation FAIL, pressure FAIL and missing binding FAIL; Kafka rotation FAIL and pressure FAIL. Parent status remains `in-progress`.

- 2026-11-09: Marked ES-DIAG superseded by the closed 1.19.1 refresh slice. Pointed the follow-up and verification sections at the hosted 1.19.1 results and the deferred broker remediation. Frozen intent, tasks, acceptance criteria and `in-progress` status are unchanged.

- 2026-11-01: Applied the owner-approved Story 4.16 capability dependency and append/conflict-protection re-proof handoff; candidate pins, full broker matrix, historical observations and in-progress lifecycle remain unchanged.

- 2026-10-20: implemented the disposable local stage and tightened evidence checks against native receipts. Clarified that the C# capture test accepts observed rejected guarantees while the qualification validator and non-promoting workflow still fail them. Frozen intent and acceptance expectations are unchanged.
- 2026-10-20: user explicitly approved the [shared-host course correction](../planning-artifacts/sprint-change-proposal-2026-10-20.md); frozen intent and staged acceptance were renegotiated under [the exact-subject planning receipt](evidence/story-3-21-platform-host-reconciliation-2026-10-20/approval/approval.json). ES-DIAG intent is approved; its Story 9.1 implementation preflight remains required. No AD-26 ratification, broker selection or production authority is inferred.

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

**Accepted priority (2026-11-14):** The owner applied the [RabbitMQ Package A then B recommendation](../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md#accepted-remediation-priority--2026-11-14). Kafka pressure/rotation retain their concrete stop and independent re-entry conditions. Use normal planning checkpoints for release checks; implementation/delivery, exact input admission and execution remain outstanding. This priority neither selects a broker nor changes the full comparison, predicates or parent outcomes.

**Historical (2026-11-12):** EventStore assessed Platform's [candidate-01 hosted report](../../references/Hexalith.Platform/docs/implementation/story-4-17-broker-candidate-01-hosted.md) and retained receipts. Its single attempt ended as `startup_failure` before job allocation: zero jobs, zero artifacts and 0/24 observed vectors. This supplies an infrastructure-blocker assessment, with packet integrity, technical qualification, cleanup and artifact delivery still unproven. The [Platform configuration input slice](spec-3-21-platform-broker-configuration-input.md) is done. Platform owns startup investigation and any separately accepted further execution; the consumed single-attempt scope does not authorize a retry. The exact-subject assessment and proposed handoffs below preserve all five historical rejected guarantees, the full 24-vector denominator, null broker selection, FAIL production eligibility and `in-progress` parent status.

**Enabling slice (2026-11-11):** The owner reopened deferred broker remediation under Platform's ownership. The approved [Platform configuration input slice](spec-3-21-platform-broker-configuration-input.md) implemented an explicitly selected schema-3 harness input and independent verification without running infrastructure or CI. Platform's [2026-11-10 dispositions](../../references/Hexalith.Platform/docs/implementation/story-4-17-local-broker-dispositions-2026-11-10.md) identified the harness's pinned configuration as the first dependency. Configuration provenance binds exact bytes and declared Platform revision/path without authenticating owner acceptance. The enabling implementation supplied no runner capability or execution acceptance.

**Prior closure (2026-11-09):** No EventStore build slice was open. The [Dapr 1.19.1 refresh slice](spec-3-21-latest-stable-dapr-runtime-refresh.md) superseded [ES-DIAG](spec-3-21-local-broker-failure-diagnosis.md) before ES-DIAG was implemented, and the owner closed the refresh slice on 2026-11-09. Hosted runs [42532773702](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/42532773702) and [42532776864](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/42532776864) on `0a6725d51bb17a9eae28a24a53f3636bab9d48d7` executed all 24 vectors. Capture, integrity, cleanup and unrelated-resource preservation passed. Kafka passed 10/12 and RabbitMQ 9/12. Five guarantees remain rejected: RabbitMQ rotation, pressure and missing binding, and Kafka rotation and pressure. No broker can be selected until each one is remediated or accepted as an owner exception. That remediation was an optional `deferred-work.md` item awaiting the owner go-ahead recorded above. At that review, the parent remained `in-progress` pending Platform's Kubernetes rehearsal, the Builds pin adoption, then-required AD-26 ratification and the Story 4.16 handoff. The November 29 adoption and qualification section governs current approval.

**Historical (2026-10-20, 1.18.7 packet):** ES-DIAG was the next bounded slice, covering exclusive local Docker execution, both credential rotations, RabbitMQ backpressure and absent bindings. The course-correction read-only packet recheck exits 1 with `FAIL: artifacts: unlisted or missing retained files`, before the preservation comparison: `packet/inputs/tools/__pycache__/dapr_broker_qualification.cpython-314.pyc` was already present at task start and remains untouched. Preserve this distinct failure and the reported Docker failure; prevent caches/output inside new closed packets without filtering inventory or resealing old bytes.

## Design Notes

RabbitMQ backlog durability and Kafka replay are separate claims. Production retention, capacity and restore objectives need owner records. Static source concerns require live fault tests.

## Platform result assessment — 2026-11-12

Historical assessment of the first, unallocated attempt. Its statements about the then-current startup and lock-drift blockers are superseded by the November 13 reconciliation; its original identities, observations and verification results remain unchanged.

Assessed the retained Platform checkout `add09b79e61b6e08469bc37f9ec12e82899531db` from EventStore source `9aba65a5f4c8735e666d96b397a06ca8d8d9a55d`. The [hosted report](../../references/Hexalith.Platform/docs/implementation/story-4-17-broker-candidate-01-hosted.md), [execution status](../../references/Hexalith.Platform/_bmad-output/implementation-artifacts/evidence/4-17/candidate-01-hosted/execution-status.json), [vector assessment](../../references/Hexalith.Platform/_bmad-output/implementation-artifacts/evidence/4-17/candidate-01-hosted/vector-assessment.json) and [independent-verifier assessment](../../references/Hexalith.Platform/_bmad-output/implementation-artifacts/evidence/4-17/candidate-01-hosted/independent-verifier-assessment.json) agree. This assessment reads existing receipts; it does not authenticate an owner handoff or establish execution from a source pin alone.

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
parent = "_bmad-output/implementation-artifacts/spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md"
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
                    (repo / "_bmad-output/implementation-artifacts/sprint-status.yaml").read_text(), re.M),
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

The proposed [owning evidence contract](../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md)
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
the [owning contract](../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md#owner-approval--2026-11-13)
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
[bounded Kafka work package](../../docs/implementation/story-3-21-kafka-bounded-investigation.md)
and [two local RabbitMQ upstream drafts](../../docs/implementation/story-3-21-rabbitmq-upstream-work-packages.md).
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

The [owning handoff reconciliation](../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md#completed-platform-handoff-reconciliation--2026-11-14)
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

The [owning contract](../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md#rabbitmq-package-b-submission-reconciliation--2026-11-15)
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

The owner approved Dapr runtime/control plane `1.19.2`, embedded components-contrib `1.19.2`, CLI `1.19.1` and .NET SDK `1.19.1` for non-promoting intake under D5. **AC1 is unresolved.** The tuple is ineligible for protected-actor writes. Phase 4 readiness remains **Reject**. [D5 approval](../planning-artifacts/sprint-change-proposal-2026-11-25.md#71-approval-record) · [Story 4.16 capability recheck (P-1)](spec-4-16-append-write-once-conformance-through-enforced-envelope.md#capability-recheck--1192-tuple-2026-11-25)

The 1.19.2 candidate lock records release archive checksums, image digests and the official Helm chart. Its production eligibility is `false` and selected broker is `null`. Its unsuffixed archive keys denote Linux amd64 and its `-arm64` keys denote Linux arm64. Separate profile admission is required before execution. [1.19.2 candidate lock](../../deploy/dapr/qualification/runtime-lock-1.19.2.json)

**Platform acceptance.** The 23 November proposal approved preparing a versioned 1.19.2 hosted candidate. Platform's tracker marks Story 4.5 `done` for the owner-approved graph and passing isolated 1.19.2 Helm qualification (`a8a65dec91542830255ba2a650716b728e3b797295c1c3cd04b75d236aef8c3a`). Stories 4.9, 4.16 and 4.22 are `backlog`. Story 4.17 is `in-progress` and requires EventStore 3.21 admission and verified remediation before separate authorization of an exact 24-vector hosted broker attempt. The EventStore broker request is **pending Platform acceptance**. [Platform proposal](../../references/Hexalith.Platform/_bmad-output/planning-artifacts/sprint-change-proposal-2026-11-23.md) · [Platform tracker](../../references/Hexalith.Platform/_bmad-output/implementation-artifacts/sprint-status.yaml) · [Story 4.5 handoff](../../references/Hexalith.Platform/_bmad-output/implementation-artifacts/spec-4-9-ratify-the-hosted-runtime-and-identity-event-contracts.md)

**Platform candidate request (pending Platform acceptance).** Bind the exact tuple and released fix provenance to a bounded Platform configuration. Requalify RabbitMQ pressure with the released NACK fix #4748 (`ac89e0966` in components-contrib `1.19.2`). Rerun RabbitMQ credential rotation, RabbitMQ missing binding, Kafka credential rotation and Kafka pressure when their prerequisites are met. RabbitMQ missing binding still waits on supported delivery of upstream PR #4767, which blocks the stacked mandatory-publish work. Keep the full 24-vector matrix and existing predicates. Retain the historical 1.19.1 packets. Platform owns Kubernetes rehearsal and restore. [NACK fix #4748](https://github.com/dapr/components-contrib/pull/4748) · [Publish-failure PR #4767](https://github.com/dapr/components-contrib/pull/4767) · [Mandatory-publish PR #4768](https://github.com/dapr/components-contrib/pull/4768)

**Builds dependency.** Hexalith.Builds owns the SDK and CLI pins. At intake, Builds `v6.8.3` `Props/Directory.Packages.props` selected .NET SDK packages `1.19.1`, CLI `1.19.1` and runtime `1.19.2`. This intake recorded version agreement in the embedded catalogs of released `Hexalith.Builds.Module.Cli` packages `6.6.2` (Platform proposal), `6.7.0` (then pinned in Platform), `6.8.3` and `6.8.4`. The 6.8.4 observation has no retained package or catalog hash in this intake. EventStore's tool manifest then pinned Builds `6.3.1`, whose released catalog selects SDK and CLI `1.19.1` with runtime `1.19.1`. [Offline readback and 6.8.5 adoption](#builds-adoption-and-toolchain-readback--2026-11-26) · [Published Builds tool](https://www.nuget.org/packages/Hexalith.Builds.Module.Cli/6.8.4)

## 1.19.2 execution-profile preparation — 2026-11-26

Platform 4.17 accepted the D5 handoff for preparation at
`4da1edf34b2e08ef4e7a383983be3bc151983029`. The Story 8.7 working-copy
prerequisite review supplies the downstream scope. EventStore prepared the exact
Dapr runtime/control plane and components-contrib `1.19.2`, CLI and .NET SDK
`1.19.1` comparison profile. **Hosted execution admission remains blocked.**
Story 3.21 and Story 8.7 remain in progress. [Platform 4.17 intake decision](https://github.com/Hexalith/Hexalith.Platform/blob/4da1edf34b2e08ef4e7a383983be3bc151983029/docs/implementation/story-4-17-next-candidate-intake.md#dapr-1192-candidate-intake--2026-11-26) · [Story 8.7 prerequisite review](spec-8-7-server-persistence-and-snapshot-integration.md#prerequisite-review--2026-11-26)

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
eligibility `false` and broker selection `null`. [Intake lock](../../deploy/dapr/qualification/runtime-lock-1.19.2.json) · [Execution profile and source inventory](../../deploy/dapr/qualification/runtime-lock-1.19.2-platform-config-v1.json) · [Platform comparison input](../../deploy/dapr/qualification/platform-candidate-02.json)

### Evidence required to resume

| Owner | Required evidence and resumption condition |
| --- | --- |
| RabbitMQ component maintainers and EventStore 3.21, pressure | The retained 1.19.2 release provenance shows [#4748](https://github.com/dapr/components-contrib/pull/4748) backport `ac89e0966ca5d9ff4dce4ae2ef0045c33e2660ee` in components-contrib `ab395ab88023febfb824de46d474c6d299e74fb1`. Dapr `66efc169ba72dca18ab73394c98381d68cda88f0` embeds that version. The backport makes the confirmation helper return an error on NACK. Resume pressure requalification when an official supported Dapr build embeds the [#4767](https://github.com/dapr/components-contrib/pull/4767) remedy and carries that error through public publish, retry, reconnect and cancellation. Require an effective exact-queue `reject-publish` / `max-length: 4` policy and a command-bound Dapr `ErrorInfo` on `qualification.backpressure` containing `did not receive confirmation of publishing`. Use the 5 s pressure timeout, separate paused-broker 599 cancellation within 10 s, and exact-ID recovery/readback within 10 s with zero acknowledged loss. Candidate-02 had three acknowledged IDs missing. |
| RabbitMQ component maintainers and EventStore 3.21, rotation and missing binding | The retained readbacks record both PRs open and unmerged, #4767 at `96c3259b7c12a476edd208848153d3cf72a8c4f0` and [#4768](https://github.com/dapr/components-contrib/pull/4768) at `c6ba13793f181461afb3c74c9300f5876879861f`, stacked on #4767. Resume when an official supported Dapr release embeds the reviewed publish-error/reconnect behavior and correlated mandatory returns, with exact embedded revision, binary and image provenance. Rotation needs the stale-generation Dapr denial `Exception (403)…ACCESS_REFUSED` through retry/reconnect. Missing binding needs physical absence before and after, one effect on the bound control, and a broker return correlated with the unbound publish before successful confirmation can be reported, with HTTP 400–598. Freeze the supported mandatory-publish setting and resulting bytes if the remedy requires it. Candidate-02 observed 599 for rotation and 204 for the unbound publish. [Work packages and retained submission](../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md#rabbitmq-package-b-submission-reconciliation--2026-11-15) |
| EventStore 3.21 and Kafka maintainers, Produce pressure | Resume design when supported stock Kafka can return Produce error 89 (`THROTTLING_QUOTA_EXCEEDED`) for a publication to the existing `qualification.backpressure` topic. Bind the applied fault and command receipts to the exact broker, topic/partition and Produce request/response. The same Dapr publish command and message ID must carry `ErrorInfo` with `kafka server: The throttling quota has been exceeded`. Qualify the replacement fault receipt in the verifier, keep the 12 s pressure timeout, distinct paused-broker 599 within 10 s, and 10 s recovery/readback with exact IDs and zero acknowledged loss. Kafka 4.3.1 byte-rate throttling and administrative mutation quota do not supply this Produce rejection. Candidate-02 recorded zero acknowledged loss and no attributable rejection. Any predicate change requires a separate owner decision. [Kafka source investigation](../../docs/implementation/story-3-21-kafka-bounded-investigation.md#pressure-bounded-review-completed-replacement-implementation-stopped) |
| EventStore 3.21 with Platform 4.17, Kafka rotation | Resume design when a supported witness on the **same live old publisher** proves completion of every earlier invocation, including Dapr timeout-detached retries, queued messages, retry batches and outstanding or uncertain broker requests, or when an independently accepted discriminator attributes each Produce request to its HTTP input despite overlapping work. Use the actual publisher lifetime, including any earlier recovery replacement. The comparison uses a 3 s Dapr outbound timeout, two retries spaced 200 ms apart, and Sarama 1.60.0 in the retained runtime module declaration. In the exclusive construction, admit only the stale input during the interval and enumerate its complete Produce request set across Dapr/Sarama retries, batches and reconnections. Bind the old process start/PID, endpoint, loaded public credential fingerprint and socket/forwarder mapping to the serving broker's authenticated principal, Produce connection/correlation IDs and serving deny ACL at decision time. Join the authorization and response to the exact stale ID, then reconcile persisted readback. Keep the 5 s stale timeout, attributable HTTP 400–598 with `kafka server: The client is not authorized to access this topic`, controlled restart, one new-generation effect and zero stale effects within 3 s. Sequential calls, later success, fixed waits, shared client ID, logger volume and readback alone leave earlier work or attribution unresolved. The cold old-generation control stays separate. Candidate-02's Kafka rotation PASS leaves the historical failure unadjudicated. [Controlled association](https://github.com/Hexalith/Hexalith.Platform/blob/4da1edf34b2e08ef4e7a383983be3bc151983029/docs/implementation/story-4-17-kafka-controlled-association.md) · [Rotation feasibility](https://github.com/Hexalith/Hexalith.Platform/blob/4da1edf34b2e08ef4e7a383983be3bc151983029/docs/implementation/story-4-17-kafka-rotation-observation-feasibility.md) |
| Hexalith.Builds with EventStore 3.21 and the CiCd pin owner | The requested EventStore 6.8.5 bump is applied to the working tree. Source catalog and SDK readback passed offline. Restore the released tool package and bind the pins and readbacks to the immutable execution revision. [Pin decision, offline observations and resumption conditions](#builds-adoption-and-toolchain-readback--2026-11-26) |
| EventStore 3.21, Platform 4.17 and the execution owner | Once supported fixes, Kafka witnesses and Builds readback are accepted, EventStore binds the final supported source, profile, inputs and hashes. Re-intake any changed tuple or configuration. Platform freezes an immutable clean dispatch revision, EventStore gitlink, workflow/actions, rendered inputs, guarded hosted allocation and evidence/cleanup receipts. The allocated worker supplies the actual CLI hash and version receipts and joins the launched image IDs to the locked child manifests. Resume with separate owner approval of one exact Kafka-only attempt covering all 12 Kafka vectors. The linked intake records the historical 24-vector comparison. A retry or rerun needs a new decision. [Platform attempt and approval requirements](https://github.com/Hexalith/Hexalith.Platform/blob/4da1edf34b2e08ef4e7a383983be3bc151983029/docs/implementation/story-4-17-next-candidate-intake.md#hosted-attempt-and-evidence-requirements) |
| Deployment and Platform custody owners, selection and production | Resume selection after full technical PASS, same-inventory 4.5/4.9/4.16/4.17/4.22 evidence, composed workload and target Kubernetes rehearsal, restore, passing exact-candidate qualification CI and explicit maintainer PR approval and merge under adopted AD-26, and accepted 5.7/3.19 bindings. Target custody also needs the approved workload and provisioner identities/RBAC, encrypted immutable versioned Secrets, backup/restore, rotation, retained-version reads and old-key retirement from 8.7. [8.7 target custody prerequisites](spec-8-7-server-persistence-and-snapshot-integration.md#prerequisite-review--2026-11-26) |
| EventStore 4.16 and the Architecture owner, protected writes | AC1 remains unresolved and protected-actor writes stay ineligible. Resume only after the mandatory append/write-once capability is owner-approved and reproved against the exact composed runtime and storage subject. [1.19.2 capability screen](spec-4-16-append-write-once-conformance-through-enforced-envelope.md#capability-recheck--1192-tuple-2026-11-25) |
| EventStore 8.11 and approval owners, G5 | Resume G5 at the exact provider package or source revision after the Server, packaged-consumer, Parties parity and rollback packet is complete. EventStore, Security, Release, Operations, the Parties maintainer and Test/Vector review must authenticate approval of the same packet hash at least 24 hours after the last authored change. Parties 8.7 and DW-97 remain blocked/open. [Story 8.11 acceptance](../planning-artifacts/epics.md#story-811-g5-evidence-and-approval-closure) |

## Builds adoption and toolchain readback — 2026-11-26

### 6.8.5 adoption for Platform 4.17

The follow-up request to bump Builds to `6.8.5` was applied to both
EventStore's `.config/dotnet-tools.json` and its Builds submodule checkout at
`deccbc3bcf4ed687ecf4d556ebe356fe57148777` (`v6.8.5`). The combined change is
in the EventStore working tree. Platform's intake identifies 6.8.4, so bind the
6.8.5 exact EventStore inputs when Platform freezes its successor dispatch.
[EventStore tool manifest](../../.config/dotnet-tools.json) · [Builds 6.8.5 source](https://github.com/Hexalith/Hexalith.Builds/tree/deccbc3bcf4ed687ecf4d556ebe356fe57148777)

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
`62876129eaa035e78bd0324419231f07d43a07b8` (`v6.8.3`). [D5 approval](../planning-artifacts/sprint-change-proposal-2026-11-25.md#71-approval-record) · [Platform intake](https://github.com/Hexalith/Hexalith.Platform/blob/4da1edf34b2e08ef4e7a383983be3bc151983029/docs/implementation/story-4-17-next-candidate-intake.md#dapr-1192-candidate-intake--2026-11-26) · [CiCd render](https://github.com/Hexalith/Hexalith.CiCd/commit/6057574ae95bb32094edea8da9f21ba75d2caf3b)

| Offline observation | Version and content identity |
| --- | --- |
| Builds 6.8.4 candidate source | `Props/Directory.Packages.props` SHA-256 `c46b4778a99a667387ea0b0059517141d9c43bf179c0b3651d9269fac993f094`. The pinned generator emitted runtime `1.19.2`, CLI `1.19.1` and SDK `1.19.1`. Generated catalog SHA-256 `729579888ce9ad5867bbb56468f25c52b2c107ffe0c8e4055df979f42897d908` is a source-derived identity. |
| Runtime and control-plane target | Dapr runtime and chart/app `1.19.2` at `66efc169ba72dca18ab73394c98381d68cda88f0`. The retained runtime `go.mod` selects components-contrib `v1.19.2`. Platform's release record binds it to `ab395ab88023febfb824de46d474c6d299e74fb1` and module checksum `h1:kYC84yK7I7ZiB/ibjBhHuAClsoJAHedqdxTqpKr4s5A=`. The chart and all six Dapr image indexes and Linux amd64 children agree with Platform 4.5. The Builds archive checksums for `daprd`, `dapr`, placement and scheduler agree with the profile. [Profile](../../deploy/dapr/qualification/runtime-lock-1.19.2-platform-config-v1.json) · [Platform chart and image identities](https://github.com/Hexalith/Hexalith.Platform/blob/4da1edf34b2e08ef4e7a383983be3bc151983029/eng/helm-qualification/dapr-1.19.2.json) |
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
[hosted admission recheck](../../references/Hexalith.Platform/docs/implementation/story-4-17-next-candidate-intake.md#1192-hosted-admission-recheck--2026-11-26),
[Kafka-only successor](../../references/Hexalith.Platform/docs/implementation/story-4-17-next-candidate-intake.md#kafka-only-successor--2026-11-26),
[AD-26 reconciliation](../../references/Hexalith.Platform/docs/implementation/story-4-17-next-candidate-intake.md#pre-ratification-candidate-inputs-and-ad-26-reconciliation--2026-11-29)
and [Story 4.5 Dapr 1.19.2 candidate lock](../../references/Hexalith.Platform/eng/helm-qualification/dapr-1.19.2.json).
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
image indexes and Linux `amd64` child digests. [Kafka-only profile](../../deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json) · [Platform Helm lock](../../references/Hexalith.Platform/eng/helm-qualification/dapr-1.19.2.json)

| Owner | Pending input or decision |
| --- | --- |
| Platform 4.17 | The Platform working-tree workflow and schema-1 Kafka configuration now target this `diagnosticVersion: 2` profile. The configuration SHA-256 is `f715a06e23a79d43f6819bf65d11a68703a03ea0ca75befcb9b99573d32b7fca`. The guard requires the Platform EventStore gitlink to match the workflow's EventStore `d8f53d92d44596fe1648b54817a291f51ccb5826` pin, where the profile and Builds `v6.12.2` are committed. The Platform baseline still has EventStore `b100b81c756c257dd3b58fe21a465890323d1680` and Builds `f7e99f15ad917e8de527400058f05f4f963ded51`. Platform must align those inputs and freeze the dispatch revision. |
| Platform 4.17 / Builds | Stage and measure the locked Dapr Linux `amd64` archives and binaries on the allocated worker. Static inspection of the pinned Kafka image identifies `/opt/kafka/logs/kafka-authorizer.log` and its hourly segments as the audit source for the approved launch command. The run must capture the actual denial log from the loaded broker. |
| Hexalith.CiCd | Align `builds-version` to `v6.12.2`. The inspected revision `1a324ddd652828e6878066e93f8dae174370e51c` still declares `v6.12.1`. |
| Execution owner | The conversation user approved proceeding with one Kafka-only attempt using Dapr `1.19.2`. The approval awaits binding to Platform's committed dispatch revision with exclusive worker custody. The Phase A packet needs independent verification of all 12 vectors and unrelated-resource preservation. |

EventStore's [manual workflow](../../.github/workflows/dapr-broker-qualification.yml)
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

**Proposed Story 5.9 documentation update.** Use the [qualification guide](../../deploy/dapr/qualification/README.md#kafka-only-phase-a-profile-runtime-lock-1192-kafka-only-v1json)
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

- **Profile:** [runtime-lock-1.19.2-kafka-only-v2.json](../../deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json)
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

## Phase B Non-Promoting Approval Request & Missing-Input Ledger — 2026-12-05

**Disposition:** `BLOCKED_NOT_FOR_EXECUTION` (`approvalGranted: false`, `productionEligible: false`, `selectedBroker: null`, Story 3.21 and Platform Story 4.17 remain `in-progress`). On 2026-12-05 the owner's `approve` accepted the pre-execution Phase B scope, binding checklist, missing-input ownership ledger, and EventStore 3.21 `v1` intake contract only; it supplies no operational facts, resolved prerequisites, or live dispatch authorization.

### Bound immutable baseline (verified)

- **Phase A Attempt 2:** Run `46700491285`, job `142832335572`, tag `qualification/kafka-phase-a/attempt-2-f61055a6`, Platform `f61055a69cdbfa49bd6653d873256c7b22de1bca`, EventStore `d118c1f86b53b1bc723fcecb7107335b993f5951`, lock `deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json` (SHA-256 `36c4c5b157e7931cba494ad2bf9b36b4b5a2ef2210d495aa58c1a435959c4265`, `diagnosticVersion: 3`), Platform config `f715a06e23a79d43f6819bf65d11a68703a03ea0ca75befcb9b99573d32b7fca`, artifact `15515797311` (`platform-kafka-phase-a-46700491285-1`, ZIP SHA-256 `a493bb4c1b1363b4ce6d1ca6fc200552ebb6ace656584db5fc9c822b9e6d29f8`), technical stdout `e618bbfc7071fb917f28dc34ac2e004ac8ad4571c2e8d4114766ee894799c2de`, authority stdout `a03a64c636f11983070c15c80f8e47c6ca725f5559cdd659b3ab41b389801163`, `12/12 PASS` (`0/0/1`).
- **Runtime, chart, images & Builds `v6.12.2`:** Dapr runtime & embedded `components-contrib` `1.19.2` (`66efc169…` / `ab395ab8…`), Dapr CLI & .NET SDK `1.19.1` (`e6263a6e…` / `70499eb5…`), Kafka `4.3.1` (`26b251a4…`), Dapr Helm chart `1.19.2` (`3c0e68d61dccf6dc30bf153cb7bd47b50dbe5f8cb889ec2d72b2ec38fa725efa`), all 7 OCI index image digests pinned in `runtime-lock-1.19.2-kafka-only-v2.json` (`daprd` `7839fbb6…`, `operator` `3f4ea473…`, `injector` `ebdd4e6f…`, `sentry` `3d93c1bf…`, `placement` `3c687e95…`, `scheduler` `e6f73192…`, `kafka` `77e3df90…`) matching Story 4.5's `linux/amd64` child digests, Builds `v6.12.2` (`9ebef3185051adc0dc0c0393e9c33998f048d712`, publication manifest `d007b6dd2cdfa6885ab45642bb1eb9cb8252cd1f374604b04d1c841ef5d27dac`, artifact `sha256:870318053c1a8c5c2dbdf548cfb131b222fd22b056ace7f7b4cb37cb13818cd2`, CLI archive `2e02e6b483701c9f4ad31d721f81b10ef4f763d207a0b3351f6cc85e7eed13c9`).
- **Platform Story 4.5 lock & record:** `eng/helm-qualification/dapr-1.19.2.json` (SHA-256 `4d245c228e0cab47e5f0df22bd1746daa83a0c8c79dbe802345dc26565981087`) and `qualification.json` (SHA-256 `a8a65dec91542830255ba2a650716b728e3b797295c1c3cd04b75d236aef8c3a`; Helm `4.2.0` qualified on `kindest/node:v1.35.0`, `inMemoryStorage: true`, `controlPlaneTrustDomain: "cluster.local"`, `builds.version: "6.6.2"` — staging deltas require Platform Story 4.16 qualification on Kubernetes `v1.36.7`).
- **Recorded target cluster (pre-foundation):** kubeadm `node1` (`https://192.168.1.30:6443`, `kube-system` UID `b5860674-1d1e-4a3b-b413-e1bb3b9a4557`, Kubernetes `v1.36.7`, Story 4.1 Hop 2 & Story 4.27 accepted); planned namespaces `hexalith-staging` and `hexalith-staging-data` do not exist yet.

### Missing inputs blocking live Phase B approval (by owner)

| Owner | Blocking missing inputs & drift |
| --- | --- |
| **Administrator (Operations)** | Complete Story 4.28 (formal signed discovery, placement reservation & kubelet disk/inode eviction guard, Rancher Community `2.15.3+` AC10 gate, install/MFA/no-local-sign-in, named native cert, 4-object legacy cleanup, generic import, isolated restore); resolve 35 Story 4.14 foundation inputs and apply/verify `hexalith-staging` + `hexalith-staging-data`; resolve Story 4.15 custody/store inputs (43 total nulls); supply fresh (`<= 15m`) CA/UID target binding, `rehearsal.clusterId`, RFC-1123 `rehearsal.namespace`, and single-attempt authorization. |
| **Platform Maintainer (4.5 / 4.12 / 4.15 / 4.16 / 4.17 / Composition)** | Implement and accept Platform Story 4.16 staging Dapr envelope (staging trust domain != `cluster.local`, deny-by-default `Configuration`, `HotReload: false`, scoped `WorkflowAccessPolicy`, persistent Scheduler storage, policy-only & HTTPEndpoint-only sidecar restarts) and Helm `4.2.0`-on-`v1.36.7` proof; pin OpenBao `>= 2.7.1` (or `2.6.x >= 2.6.4`) immutable `@sha256:` image (distinct from Phase A `2.6.2` `11fd73a2…`) and `deploy/dapr/openbao-secret-contract.yaml`; pin staging `state.postgresql/v1` and `pubsub.kafka/v1` components/images; build and pin immutable `rehearsal.composedWorkloadImage` (`@sha256:`); regenerate declaration-derived Kafka subscriptions with explicit DLQ policies (reconciling EventStore `360ee10fe`'s removal of `*.*.projection-changed`, where `module/hexalith.module-manifest.v2.json` drifted `8bff132b…` → `5e9af6a0…`, while Platform `reference-graph.json` `4a1441cd…` still renders stale `*.*.projection-changed` with `deadLetter: null`); implement and test the Phase B rehearsal runner and `v1` receipt producer. |
| **EventStore Maintainer (3.21 / 4.16)** | Freeze a clean `rehearsal.eventStoreCommit` (resolving dirty working tree and Builds pin alignment with `tools/dapr_phase_b_rehearsal.py`); confirm `story416.appendProtectionStatus` (`"pending-separate-proof"` with `triggerDigest: null` for non-promoting Phase B rehearsal, or `"verified"` with 64-hex `triggerDigest` once 2026-12-05 Path C1 AC3/AC7 enforcement proof completes). |
| **Network Owner** | Qualified Calico + NodeLocal DNS datapath under default deny; native TLS SAN/CA delivery (`caCert` vs `caPem`) and complete staging data-service TLS port/selector inventory. |
| **Backup & Key-Custody Owner** | Physical snapshot-domain separation between ordinary OpenBao and tenant-key store; off-node encrypted backup class, independent recovery authority, erasure-lineage policy, and fenced `isolatedRestore` procedure. |
| **Hexalith.Builds / Hexalith.CiCd Owner** | Reconcile Builds pin divergence (`v6.12.2` locked by Attempt 2 & `dapr_phase_b_rehearsal.py` vs `v6.6.2` in Story 4.5 vs `v6.13.0`/`v6.13.1-39` in EventStore vs `v6.13.1` in Platform `eng/builds-tuple.json`), or certify a frozen `v6.12.2` rehearsal build closure. |

### Required Phase B v1 receipt & offline intake verification

Once all missing inputs above are bound in a single non-promoting authorization, the rehearsal must emit a closed secret-free `hexalith.eventstore.dapr-phase-b-rehearsal-receipt.v1` JSON covering all **9 Kubernetes checks** (`admissionAndSidecarInjection`, `mtlsAndTrustDomain`, `dnsAndNativeTls`, `openBaoGrantsAndGenerations`, `topicCatalogAndDlq`, `durableStorageRestart`, `schedulerAndPlacement`, `isolatedRestore`, `declarationDerivedSubscriptions`) and all **7 Phase B vectors** (`cold-cert-revocation` with distinct `oldCertSha256`/`newCertSha256`, `oldCertRejected == true`, and `staleEffects == 0`, plus `at-least-once-delivery`, `message-identity`, `deduplication`, `dead-letter-capture`, `delivery-retention`, `backlog-recovery`), and pass offline EventStore 3.21 intake via `tools/validate-dapr-phase-b-rehearsal.py` (`--allow-failures` exit `0`, default exit `0`, `--require-production-authority` truthful exit `1` with `productionEligibility: "FAIL"` and `selectedBroker: null`).

## Phase B Rehearsal Intake & Refreshed Handoffs — 2026-12-01

EventStore now supplies an unlocked stdlib-only offline verifier for incoming
Platform Story 4.17 Phase B staging/Kubernetes rehearsal receipts
(`hexalith.eventstore.dapr-phase-b-rehearsal-receipt.v1`), keeping all 7 Phase A
`runtime-lock*.json` files, `platform-candidate-02.json`, `public-identities/*`,
and all 61 `v2`-locked files byte-identical with zero runtime dependency on
`references/` submodules:

- **Intake library & CLI:** [tools/dapr_phase_b_rehearsal.py](../../tools/dapr_phase_b_rehearsal.py)
  and [tools/validate-dapr-phase-b-rehearsal.py](../../tools/validate-dapr-phase-b-rehearsal.py)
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
- **CI enrollment & sub-spec cleanup:** [tools/tests/test_dapr_phase_b_rehearsal.py](../../tools/tests/test_dapr_phase_b_rehearsal.py)
  is enrolled in `scripts/ci-product-checks.py` offline discovery. The superseded
  Nov 26 preparation sub-spec [spec-3-21-dapr-1-19-2-execution-profile.md](spec-3-21-dapr-1-19-2-execution-profile.md)
  is marked `status: superseded` (`superseded_on: 2026-12-01`) with its
  `<frozen-after-approval>` block preserved intact.

### Refreshed post-Attempt-2 downstream handoffs

| Downstream story | Refreshed post-Attempt-2 handoff state | Remaining gate before acceptance |
| --- | --- | --- |
| **Story 3.17** (Dapr boundary inventory) | `pubsub.kafka/v1` on Dapr `1.19.2` / CLI & SDK `1.19.1` / Kafka `4.3.1` has Phase A **12/12 PASS** via Attempt 2 (`Run 46700491285`, `v2` lock `36c4c5b1…`); Phase B offline intake gate is ready. RabbitMQ remains deferred under DW-28. | Remains **unqualified for production** until Platform Story 4.17 Phase B staging/Kubernetes rehearsal receipt verifies `9/9` K8s checks + `7/7` Phase B vectors (`cold-cert-revocation` included), Story 4.16 Path C1 proof, Story 7.22 restore posture, and adopted AD-26 PR/CI/maintainer merge. |
| **Story 5.7** (component & DB role isolation) | Phase B intake rejects SQLite actor readback and enforces `state.postgresql/v1`, OpenBao `>= 2.7.1` (`2.6.x >= 2.6.4`), `openBaoGrantsAndGenerations`, `topicCatalogAndDlq`, and `declarationDerivedSubscriptions` on the same Dapr `1.19.2` / Kafka `4.3.1` pins. | Selected-component and DB-role isolation handoff stays pending executed Phase B Kubernetes rehearsal receipt PASS, Story 4.16 Path C1 trigger/role proof, and adopted AD-26 promotion. |
| **Story 5.9** (qualification reproduction guidance) | Updated [qualification guide](../../deploy/dapr/qualification/README.md#phase-b-stagingkubernetes-rehearsal-intake-validate-dapr-phase-b-rehearsalpy), [evidence contract](../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md), and [Kafka investigation](../../docs/implementation/story-3-21-kafka-bounded-investigation.md) record Attempt 2 `12/12 PASS` on `v2` and document the Phase B intake CLI while preserving historical Candidate-02 (`20/24` FAIL) and Attempt 1 (`10/12` FAIL) records. | Update with executed Phase B rehearsal run ID and receipt digest once Platform 4.17 runs Phase B; never treat local Docker Phase A or unpromoted Phase B receipts as production authority. |
| **Story 3.19** (publication authority & canonical profile) | Phase B intake verifier is strictly non-authorizing (`--require-production-authority` always exits `1` with `productionEligibility: "FAIL"` and `selectedBroker: null`), and `tools/publication_authority.py` retains `STORY_3_21_QUALIFICATION_VERIFIER_UNAVAILABLE` untouched. | Publication-authority issuance stays blocked until Phase B rehearsal, Story 4.16 Path C1, Story 7.22 restore, adopted AD-26, Builds `ReleaseEvidenceCodec`, and exact-subject PR/CI/maintainer approvals close. |

## Verification

### Phase B rehearsal intake & post-Attempt-2 handoff (offline) — 2026-12-01

- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_dapr_phase_b_rehearsal.py'` — **10/10 PASS** (covering valid receipt default/`--allow-failures`/`--require-production-authority`/`python3 -P` exits `0/0/1/0`, OpenBao floor boundaries `2.6.4`/`2.7.1` + `host:port` registry + fractional-second timestamps + verified Story 4.16, `submodules: false` isolated root & CLI execution without `references/`, all 9 K8s check & 7 Phase B vector failures including `cold-cert-revocation` `staleEffects`/`oldCertRejected` and combined failures, 46 pin/boundary/image-digest-reuse/text/namespace mutations exiting `2` in all modes with zero `PASS`, duplicate keys/depth `> 32`/symlinks/tampered `--profile`/NUL-byte paths/file-type boundaries/unknown keys/missing checks or vectors/NaN, 17 secret/private-key/JWT/token/secret-key-name hygiene cases with zero secret echo, behavioral `scripts/ci-product-checks.py` `offline()` unittest discovery check, and exact SHA-256 immutability of all 7 `runtime-lock*.json` files, `platform-candidate-02.json`, Builds `v6.12.2` publication manifest, all 61 `v2`-locked inputs, and `publication_authority.py`).
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` — **177/177 PASS** unchanged.
- `python3 -B tools/install-dapr-qualification-tools.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json --validate-only` — exit `0` (`profileSha256: 36c4c5b157e7931cba494ad2bf9b36b4b5a2ef2210d495aa58c1a435959c4265`).
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_builds_pin_alignment.py'` — **11/13 PASS, 2 FAIL (pre-existing baseline gitlink drift)**: the 11 disposable-clone tests pass; the 2 real-repo checks fail solely because baseline `HEAD` (`dd44399d8`) pins `references/Hexalith.Builds` at `a22f775d9a96b6cf5e4f065bf8ed24106577ba99` instead of `v6.12.2` (`9ebef3185051adc0dc0c0393e9c33998f048d712`). Neither `references/Hexalith.Builds` nor read-only `test_builds_pin_alignment.py` was modified.
- `bash scripts/check-committed-files.sh && git diff --check` — exit `0` (`10971` tracked files pass); additionally verified all 4 newly added untracked files sit outside `evidence/` and well below `1,048,576` B (`_bmad-output/implementation-artifacts/spec-3-21-phase-b-rehearsal-intake-and-handoff.md`: `17,587` B, `tools/dapr_phase_b_rehearsal.py`: `47,513` B, `tools/validate-dapr-phase-b-rehearsal.py`: `1,611` B, `tools/tests/test_dapr_phase_b_rehearsal.py`: `44,439` B).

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
- Kafka image audit readback used `skopeo copy --preserve-digests docker://docker.io/apache/kafka@sha256:ccd1314e47ec76909e01f86308b4dcf2064f19f7c89759234322314b0e319e26 "dir:$TMPDIR/kafka"` under `run-with-temp` followed by offline archive inspection. The manifest matched the [retained Linux `amd64` manifest](../../deploy/dapr/qualification/public-identities/1.19.2/apache-kafka-4.3.1-amd64.manifest.json), and the OCI config and all 12 layers matched their digest and size commitments. The qualification launch selects `/opt/kafka/config/log4j2.yaml` (SHA-256 `2208e2922f173e490b726ccd80b0b0e120068115abe9527338ff5861f704b989`) and defaults `kafka.logs.dir` to `/opt/kafka/logs`. The `INFO` logger `kafka.authorizer.logger` has additivity disabled and uses `AuthorizerAppender` for `kafka-authorizer.log` and its hourly segments. This closes the offline image configuration check. A live audit record is pending.
- Workflow migration checks used `actionlint -no-color` on both broker workflow files, with no findings, and `run-with-temp python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'`, with 174/174 passing. Producer `--validate-only` with the exact Platform Kafka configuration reported 61 inputs and 12 vectors on the 1.19.2 profile. The Platform admission program passed on a Git archive of EventStore `d8f53d92d44596fe1648b54817a291f51ccb5826` and rejected both a changed profile hash and a changed configuration hash.
- The hosted packet and qualification CI run are pending. Candidate-02 remains technical FAIL at 20/24. Story 3.21 remains `in-progress`, selected broker `null` and production eligibility `FAIL`.

### Historical Dapr 1.19.1 input recovery

- At EventStore base `3002da876a4c57d9f5a81aadf99042a7f5fe9af7`, both Dapr 1.19.1
  locks rejected `DevelopmentRouteCatalogTransport.cs` with
  `source/component bytes drifted`. Restored the exact [archived transport source](../../deploy/dapr/qualification/public-identities/1.19.1-platform-config-v1-inputs/src/Hexalith.EventStore.Aspire/DevelopmentRouteCatalogTransport.cs)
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

The latest retained independently verified broker-guarantee result is Platform candidate-02, reconciled above on 2026-11-13: 20/24 PASS, technical qualification FAIL, five historical guarantees open. The closed [refresh slice](spec-3-21-latest-stable-dapr-runtime-refresh.md) records the earlier 19/24 result. The November 12 assessment preserves its unexecuted attempt and then-current source blocker as history. The rest of this section is historical 2026-10-20 1.18.7 evidence. Its linked report was removed by the 2026-10-23 evidence-storage simplification.

Historical results and exact receipts: [retained qualification report](evidence/story-3-21/verification-2026-10-20/report.md). Verifier tests: 25 passed. Debug package-mode build, workflow lint and whitespace checks pass. The latest explicit C# live test executes all 24 vectors but fails preservation because unrelated containers disappear during the run. Four vectors remain rejected/unresolved: both credential rotations, RabbitMQ pressure and RabbitMQ missing bindings. The live-test and final evidence tasks stay unchecked; no formal review or completion is claimed.

- `python3 -m unittest discover -s tools/tests -p test_dapr_broker_qualification.py` — positive packet and mutation cases pass.
- `python3 tools/qualify-dapr-brokers.py --profile deploy/dapr/qualification/runtime-lock.json --brokers rabbitmq,kafka --output /tmp/story-3-21-qualification` — owned local execution only, complete receipts and cleanup.
- `python3 tools/validate-dapr-broker-qualification.py /tmp/story-3-21-qualification --require-production-authority` — expected FAIL until real owner records exist.
- `git diff --check` and retained workspace/workload comparison — no introduced whitespace faults or unrelated changes.
