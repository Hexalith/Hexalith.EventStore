# Story 3.21 — offline remediation assessment and proposed evidence contract

**Post-Attempt-2 Phase A PASS & Phase B intake (2026-12-01):** Platform Hosted Attempt 2
([Run 46700491285](https://github.com/Hexalith/Hexalith.Platform/actions/runs/46700491285),
`runtime-lock-1.19.2-kafka-only-v2.json` SHA-256 `36c4c5b1…`, `diagnosticVersion: 3`,
2-broker KRaft `RF=2` `NOT_ENOUGH_REPLICAS` + exact stock Kafka `4.3.1`
`StandardAuthorizerData` `operation = WRITE` audit match) **passed 12/12 Kafka vectors**
(`failedScenarios: []`, integrity/technical/authority `0/0/1`, byte-identical independent
local replay). EventStore now provides the offline Phase B rehearsal receipt verifier
([tools/validate-dapr-phase-b-rehearsal.py](../../tools/validate-dapr-phase-b-rehearsal.py),
schema `hexalith.eventstore.dapr-phase-b-rehearsal-receipt.v1`) for incoming Platform
Story 4.17 staging/Kubernetes receipts, enforcing Attempt 2, `v2` lock, Builds `v6.12.2`,
Story 4.5, Story 4.16 Path C1, OpenBao `>= 2.7.1` (`2.6.x >= 2.6.4`), non-SQLite
PostgreSQL actor state, 9 Kubernetes checks, and 7 Phase B vectors including
`cold-cert-revocation` (distinct certs, `oldCertRejected == true`, `staleEffects == 0`).
Historical `diagnosticVersion: 1` locks, Attempt 1 (`10/12` FAIL on `v1`), Candidate-02
(`20/24` technical FAIL), RabbitMQ DW-28 deferral, Story 3.21 `in-progress`,
`selectedBroker: null`, and `productionEligibility: FAIL` remain unchanged.

**Phase A Kafka-only admission decisions (2026-12-01):** Owner `"apply recommended"` approved
[sprint-change-proposal-2026-12-01-story-3-21-kafka-phase-a-admission.md](../../_bmad-output/planning-artifacts/sprint-change-proposal-2026-12-01-story-3-21-kafka-phase-a-admission.md)
(**`A1 + B1-lean + C1 (v6.12.2)`**), superseding the error-89 pressure stop rule and the
broker-log-HTTP-ID rotation stop rule **only** for the forthcoming versioned `diagnosticVersion: 2`
Kafka-only 12-vector profile: (`A1`) dynamic topic `min.insync.replicas=2` (`NOT_ENOUGH_REPLICAS`,
exact Dapr `ErrorInfo`: `"kafka server: Messages are rejected since there are fewer in-sync replicas than required"`)
with non-vacuous zero acknowledged loss (2 pre-fault + 2 post-fault controls alongside 3 fault-window
publishes) and unchanged `<= 10s` paused-broker cancellation; (`B1-lean`) dedicated live `old_publisher`
with `< 2.5s` pre-rotation control, `poll()`/`pid`/cert-SHA256/OpenBao-KV separation, attributable
Dapr `400–598` denial, complete retained broker `StandardAuthorizerData` `INFO` `DENY` audit witness,
`0` stale effects over `3s`, and Phase B deferral of cold-cert revocation; and (`C1`) single tagged
`Hexalith.Builds` `v6.12.2` (`9ebef318`) alignment with durable offline `hexalith-package-publication.v1.json`
retention. Historical `diagnosticVersion: 1` locks/packets, Nov 9 historical unadjudicability,
Candidate-02 (`20/24` technical FAIL), RabbitMQ DW-28 deferral, and all hosted/production/AD-26/4.16/G5
gates remain unchanged.

**Current scope (2026-11-26):** The owner approved a Kafka-only successor with
all 12 Kafka vectors and their existing predicates. RabbitMQ work is deferred
until separate qualification. The two-broker planning below records the original
comparison and remediation work. [Approved successor scope](../../_bmad-output/implementation-artifacts/spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md#approved-kafka-only-successor--2026-11-26)

**Prior handoff (2026-11-14):** the [completed Platform handoff reconciliation](#completed-platform-handoff-reconciliation--2026-11-14)
below supersedes the earlier pending-custody/unposted-issue statements. Those dated preparation
statuses remain historical; the approved acceptance criteria remain binding. No successor is admitted.

**RabbitMQ remediation order:** [Package A, then Package B](#accepted-remediation-priority--2026-11-14),
with Kafka stop conditions and independent re-entry retained. The subsequent
[Package A code contribution](#rabbitmq-package-a-code-contribution-submitted--2026-11-14)
and [Package B submission reconciliation](#rabbitmq-package-b-submission-reconciliation--2026-11-15)
record open upstream PRs #4767 and #4768; no supported release is admitted.

2026-11-13. **Owner approved the offline investigation, evidence criteria and delivery requirements;
exact implementation inputs remain conditional and execution is not admitted.**
Platform 4.17 and EventStore 3.21 remain **in-progress**. Candidate-02 remains technical
**FAIL (20/24)**, all five historical guarantees **REJECTED/open**, selected broker **null**,
and production eligibility **FAIL**. Its independently verified integrity and credited cleanup
remain separate results. No new remedy has been demonstrated by this assessment.

The [parent reconciliation](../../_bmad-output/implementation-artifacts/spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md#platform-result-reconciliation--2026-11-13)
and published [Platform intake](https://github.com/Hexalith/Hexalith.Platform/blob/44756d1db8a38ac305cbb5247ae9cd52985b1d76/docs/implementation/story-4-17-next-candidate-intake.md)
govern the observations. Review baselines are Platform
`44756d1db8a38ac305cbb5247ae9cd52985b1d76` and EventStore
`5f4db84502c7c54b316dd9429dccd12ae881e759`, both observed on local and remote main.
They do not replace the executed candidate-02 identities in the parent reconciliation.

## Kafka pressure: unresolved supported mechanism, then an evidence-contract change

The unchanged [`pressure_rejection`](../../tools/dapr_broker_qualification.py) accepts HTTP
400–598 only when Dapr's `google.rpc.ErrorInfo` has domain `dapr.io`, reason
`DAPR_PUBSUB_PUBLISH_MESSAGE`, topic `qualification.backpressure`, and exact error
`kafka server: The throttling quota has been exceeded`. Generic 500s and timeouts do not pass.

The Kafka 4.3.1 [tag object](https://api.github.com/repos/apache/kafka/git/tags/a07059eb9b5bac1bfdbb1e74313f2fae4ca20fd9)
resolves to `26b251a451ce941d3d7a55e6487bcb7f16b5ad48`. Its
[Produce quota branches](https://github.com/apache/kafka/blob/26b251a451ce941d3d7a55e6487bcb7f16b5ad48/core/src/main/scala/kafka/server/KafkaApis.scala#L487-L527)
throttle the channel for bandwidth/request quota excess while preserving partition results.
The inspected [strict controller quota](https://github.com/apache/kafka/blob/26b251a451ce941d3d7a55e6487bcb7f16b5ad48/server/src/main/java/org/apache/kafka/server/quota/StrictControllerMutationQuota.java#L55-L64)
can throw error 89 for administrative mutations, including
[topic creation](https://github.com/apache/kafka/blob/26b251a451ce941d3d7a55e6487bcb7f16b5ad48/core/src/main/scala/kafka/server/ControllerApis.scala#L362-L387).
That is not rejection of the real Dapr Produce request to the predeclared pressure topic.

**Demonstrated source behavior:** the current byte-rate fault cannot produce the required
quota rejection through that Produce path. Candidate-02 fixed acknowledged loss to zero,
but still supplied no accepted rejection. **Unresolved dependency:** no supported alternative
Produce-pressure mechanism reaching this exact Dapr error was identified in the inspected
sources. This bounded finding does not establish impossibility for every future implementation.
Request quotas, administrative quota failures, size limits, consumer tuning and deadlines are
not demonstrated substitutes.

There is a second, independent admission dependency. `validate_observations` in
[`tools/dapr_broker_qualification.py`](../../tools/dapr_broker_qualification.py) requires a
successful `docker exec` receipt containing `producer_byte_rate=1024` and client `qualification`.
The [producer](../../tools/qualify-dapr-brokers.py) applies/removes that fault, while the
[Platform input schema](../../tools/dapr_platform_broker_configuration.py) admits only consume
retry and group-rebalance tuning for Kafka. A configuration-only successor cannot replace it.

**Proposed work, in order:** EventStore identifies an exact supported rejection mechanism and
source path first. Only if feasible, specify producer application/removal and independent
receipt verification for the replacement fault, preserving `pressure_rejection`, all pass rules
and the full 24-vector matrix. Any future changed harness/profile needs new exact source/input
identities and preserves the old locks and failed packets. No implementation or repinning occurs here.

**Proposed acceptance:** Given an exact supported tuple and real Dapr publication, when the
command-bound producer-pressure fault is applied, then native broker evidence and the correlated
HTTP receipt prove the exact accepted rejection on `qualification.backpressure`. Given the same
capture, when the separate one-second cancellation request runs against the paused broker, then
its synthetic 599 and independently checked elapsed/wall-clock bound at most ten seconds prove
the existing cancellation condition; that request is not the attributable pressure rejection.
Retain the producer's pressure-publish request timeouts (Kafka twelve seconds, RabbitMQ five),
ten-second recovery/readback window after consumer restart, and verifier timing consistency checks.
All acknowledged IDs must have persisted effects at that bound, retention preserves the
observation, uncertain IDs remain separately reconciled, and removal/recovery is evidenced.
Until that mechanism exists, retain the engineering dependency and FAIL; do not advertise a
remedy or ask Platform to retry the present fault. A predicate change would be a separate owner
decision outside this proposal.

## Kafka rotation: minimum evidence to adjudicate causality

The two historical captures persisted a stale ID after the deny ACL; candidate-02 returned an
attributable authorization denial and had no stale effect within its bound. Candidate-01's
apparent PASS remains diagnostic-only because integrity was rejected. The published intake
retains command indexes, times, hashes and readback counts. Identical logical ACL lists and
unchanged rotation code do not establish the authorizer state or identity at each Produce.
Longer historical deny-to-request intervals contradict the simple claim that the later PASS
merely waited longer; they do not exclude a propagation fault.

Minimum evidence is a joined record for **each** historical failure and the verified PASS:

| Evidence | Required binding and adjudication use |
| --- | --- |
| Packet and worker | Original run/attempt, exact ZIP/entry inventory, producer/verifier/configuration/runtime/image identities, command indexes and timestamp basis; retain candidate-01's invalid-integrity label. |
| Actual publisher | Old and new process identities (worker, PID/start, endpoint, argv and loaded component/configuration hashes), startup/restart receipts and credential-generation fingerprints. Both publishers use the same app ID, so app ID alone cannot distinguish them. Do not retain private keys or secret values. |
| Effective principal | Broker-observed authenticated principal of the **actual stale Produce connection**, its listener/security protocol, client/request and connection identifiers, and certificate subject/fingerprint mapped to the loaded old generation. `User:CN=client` in the revoke command or certificate file is an expectation, not this observation. Retain rotated-principal evidence as the positive control. |
| Installed ACL state | Successful add-deny command receipts and exact list before/after, principal/host/operation/resource-pattern/permission, wildcard/prefix matches, superuser/default-allow/principal-mapping configuration and relevant broker/controller identity. Include the old allows and rotated allows. An administrative list alone proves no applied state for a separate request. |
| Applied authorization | On the serving broker, bind the actual Produce authorization decision and matching rule/state to the installed deny and stale connection/request. Retain metadata-application ordering or an equivalent supported state witness where needed to distinguish installed from applied. A fixed sleep or matching ACL-list hash is insufficient. |
| HTTP publication and persistence | Exact message ID/payload hash, old endpoint, request/response/ErrorInfo and time bounds, retries, native acceptance/error and offsets if available; persisted Dapr receipt/effect readback for old and new IDs with observation bounds. Historical stale effect 1 remains failure; bounded absence is not permanent absence. New-generation effect must remain exactly 1. |

Kafka's pinned [authorization loop](https://github.com/apache/kafka/blob/26b251a451ce941d3d7a55e6487bcb7f16b5ad48/metadata/src/main/java/org/apache/kafka/metadata/authorizer/StandardAuthorizer.java#L139-L159)
uses the current authorizer data for each action. Its
[stock audit message](https://github.com/apache/kafka/blob/26b251a451ce941d3d7a55e6487bcb7f16b5ad48/metadata/src/main/java/org/apache/kafka/metadata/authorizer/StandardAuthorizerData.java#L225-L309)
can show principal, operation, resource, request type and matching rule. **Proposed observation,
not delivered instrumentation:** combine supported audit/request/connection evidence to establish
the join above. The audit text alone has no publication ID, connection/correlation ID or metadata
offset; prove adequate correlation and sanitization before claiming the evidence contract is
implementable. No custom authorizer or private runtime is proposed.

There is also an admission dependency: the current Platform parser admits only two Kafka tuning
fields, and independent effective-input verification reconstructs exact broker properties and
startup grammar. First determine whether existing supported logs can establish the join. Any
new logging configuration, launch flags or capture paths need an explicit EventStore producer,
profile/configuration admission and independent verification plan as applicable; ad hoc logger
settings would drift the accepted inputs. This instrumentation contract must be reviewed before
implementation, even if the underlying logging feature is supported.

The discriminating questions are: did the old request use the expected old principal; did it
reach the intended broker/topic through the recorded old publisher; and had that broker applied
the matching deny before authorizing it? Principal mismatch, publisher misbinding and ACL
application timing remain **hypotheses**. The existing mTLS model provides no demonstrated SASL
reauthentication remedy.

**Proposed acceptance:** Given the original captures, when EventStore performs the joined audit,
then each causal conclusion cites the observations that support it; missing principal/applied-state
evidence yields an explicit historically unadjudicable result. A future instrumented diagnostic
can test hypotheses but cannot manufacture missing historical observations. Given a separately
approved diagnostic, when the old session is evaluated, then the unchanged attributable-denial
rule, controlled restart, exactly one new effect and **zero stale effects within the existing
three-second observation window** are each independently evidenced; retain the five-second
stale HTTP request timeout. Cold old-generation denial is an additional diagnostic question still unproved; its
separately specified broker-refusal or startup-failure observation cannot substitute for the
existing old-session HTTP predicate. No repeat count
or additional execution is authorized by this contract; a lone PASS does not close the history.

### Approved offline follow-through: retained-packet recheck

Following the owner's approval, the three original cached ZIPs were checked again against the
published SHA-256 commitments. All matched. The scan covered retained non-source JSON/log/text
outputs under each packet root, excluding copied inputs and execution-tool source:

| Capture | Command receipts | Text files scanned | Stale HTTP status | New effects |
| --- | --- | --- | --- | --- |
| Historical standalone | 1113 | 105 | 204 | 1 |
| Historical fixture | 1105 | 105 | 204 | 1 |
| Candidate-02 | 1113 | 108 | 500, attributable authorization denial | 1 |

None of those scanned files contained `Principal =`, `StandardAuthorizerData`, `correlationId=`
or `connectionId=`. This is a bounded marker search, not proof that every possible encoding of
identity is absent. It supplies no joined publisher/principal/applied-ACL witness and cannot
resolve the historical cause. Under the approved evidence criteria the cause remains
**unadjudicable on the available evidence**, the verified PASS remains one capture, and the
historical guarantee remains **REJECTED/open**. No infrastructure or new verifier packet ran.

## RabbitMQ: supported publish-path delivery and proposed acceptance

Read-only upstream verification on 2026-11-13 found the following exact identities:

| Delivery | Verified identity / implication |
| --- | --- |
| Latest [Dapr v1.19.1](https://github.com/dapr/dapr/releases/tag/v1.19.1), published October 31 | `cfb5ee090dda7cfc26145c7703605d831350aa2a`; its [go.mod](https://github.com/dapr/dapr/blob/cfb5ee090dda7cfc26145c7703605d831350aa2a/go.mod) embeds components-contrib v1.19.0. |
| Latest [components v1.19.0](https://github.com/dapr/components-contrib/releases/tag/v1.19.0), published October 22 | `1d331c389f11baaa1d664022b6b6c2f59811ce11`; [released RabbitMQ source](https://github.com/dapr/components-contrib/blob/1d331c389f11baaa1d664022b6b6c2f59811ce11/pubsub/rabbitmq/rabbitmq.go#L282-L334) logs failed confirmation and returns nil. |
| NACK source fix / backport | [`78808be217cc4aea768acbedd0161ab9db04a0b4`](https://github.com/dapr/components-contrib/commit/78808be217cc4aea768acbedd0161ab9db04a0b4), October 30; [#4748](https://github.com/dapr/components-contrib/pull/4748) merged November 6 as `ac89e0966ca5d9ff4dce4ae2ef0045c33e2660ee`. Neither latest release supplies it. |
| Current main / release-1.19 | [`440b15349565bb15f7a88636477864e5a9f8cc72`](https://github.com/dapr/components-contrib/blob/440b15349565bb15f7a88636477864e5a9f8cc72/pubsub/rabbitmq/rabbitmq.go#L282-L345) / [`46cf4f95b0c84ecb4014b6f79103a1b1ca9c5fbc`](https://github.com/dapr/components-contrib/blob/46cf4f95b0c84ecb4014b6f79103a1b1ca9c5fbc/pubsub/rabbitmq/rabbitmq.go#L282-L345). Both contain the NACK fix; both still retry, return nil when cancellation interrupts retry waits, discard reconnect errors, wait for confirmation without a context and publish with `mandatory=false`. No return handler was found in the inspected component file. |

| Failed vector | Required supported fix and proposed acceptance |
| --- | --- |
| Pressure | Propagate broker NACK through confirmation, retries and cancellation/deadlines to the caller, preserving a broker-attributable error. Given measured effective reject-publish/max-length-4 state on the exact queue, when pressure is applied, then the unchanged predicate receives the exact error `did not receive confirmation of publishing`, cancellation stays bounded and acknowledged loss is zero in persisted readback. The source-only `publishSync` fix alone is insufficient. |
| Rotation | Preserve and surface revoked-credential/reconnect `Exception (403)…ACCESS_REFUSED` through the complete publish path. Given the old publisher after revocation, when it publishes, then the unchanged Dapr denial predicate passes, controlled restart and new-generation effect 1 remain proved, and stale readback is bounded. Retain the cold-generation question. Discarded errors/cancellation success are demonstrated code paths; identifying which caused the historical 599 remains a hypothesis. |
| Missing binding | Supply supported mandatory publishing **and correlated return handling completed before success**, with confirm/return ordering and concurrent requests handled. Given a bound positive control and measured binding absence before/after, when the unbound ID is published, then HTTP 400–598, allowed effect 1 and bindingAbsent satisfy the unchanged rule, with ID-based persisted readback. NACK handling alone and alternate routing do not prove this rejection. |

The pressure cancellation/readback criteria above also govern RabbitMQ: a distinct paused-broker
request must return synthetic 599 with measured bound at most ten seconds; the pressure request
must supply its own broker-attributable rejection. Rotation additionally retains the five-second
stale HTTP timeout and zero stale effects in the three-second observation window. These proposed
acceptance statements restate existing conditions; they introduce no longer windows or relaxed errors.

RabbitMQ documents [reject-publish NACKs](https://www.rabbitmq.com/docs/maxlength) and
[mandatory returns before positive confirms for unroutable messages](https://www.rabbitmq.com/docs/confirms).
These semantics explain the required paths; they do not demonstrate a Dapr remedy.

**Delivery gate:** EventStore must identify an official supported Dapr release embedding the
necessary component changes, verify exact runtime/component/binary/image identities and admit
the full lock independently. Builds then owns accepted catalog/CLI/runner alignment; Platform
owns a separately accepted exact configuration and full-matrix execution. A merged component
commit, isolated unit test or passing native AMQP client cannot establish the real Dapr path.
No supported complete delivery was identified; runtime pins remain unchanged.

## Scope submitted for owner decision

1. **EventStore 3.21:** accept the bounded pressure feasibility investigation and evidence-contract
   scope. If no supported rejecting Produce path can be identified, retain the dependency and FAIL;
   no configuration-only remedy is available to implement under the current predicate.
2. **EventStore 3.21 / Platform 4.17:** accept the minimum rotation join and decide whether missing
   historical observations make causality unadjudicable. Decide the exact supported instrumentation
   and cold-generation diagnostic scope before implementation; execution needs its own later decision.
3. **EventStore / upstream / Builds:** accept the three RabbitMQ delivery requirements and their
   end-to-end acceptance criteria; identify a supported released tuple before proposing pin adoption.
4. **Platform 4.17 custody owner:** select destination, retention/access rules, named transfer operator
   and independent verifier in time for historical packet preservation before
   **2026-12-08T23:05:01Z** / **2026-12-08T23:08:16Z**, and candidate-02 before
   **2026-12-13T07:40:43Z**. Artifact `14018214306` needs preservation
   of the exact sanitized ZIP and full inventory, not just assessment links. The Platform intake owns
   that decision and transfer acceptance. No transfer or custody acceptance occurs here.

The workstreams are independent. A supported-input diagnostic may investigate an accepted bounded
question while predicting unresolved vectors as FAIL; it need not wait for all remediation.
Unresolved remedies block qualification claims, and unsupported inputs block execution admission.
Once the relevant question, evidence dependencies and implementation scope are accepted, Platform can prepare exact source,
lock/configuration hashes, worker/tools, hypotheses, predicted failures, independent verifier calls
and cleanup/preservation requirements for a separate execution decision. All 24 vectors remain;
diagnostic capture may truthfully fail. AD-26, Story 4.9 inventory, staging 4.14–4.16 and exact
shared-host/restore proof remain separate prerequisites. No candidate, broker or execution is selected.

## Owner approval — 2026-11-13

The owner's **“approve”** following the completed assessment accepts the bounded pressure
investigation and conditional contract scope, minimum rotation evidence criteria, RabbitMQ
delivery requirements and per-archive custody acceptance criteria. These are accepted requirements
for the offline work; they do not establish a supported pressure fault, implementable correlation
instrumentation, upstream acceptance/delivery or Builds adoption. Conditional changes still need
those concrete technical inputs. No guarantee, predicate, runtime pin or parent status changes.

The missing historical principal/applied-state observations leave causality unadjudicable under
the approved criteria. Further offline source/evidence work may narrow the hypotheses. A future
diagnostic still needs its exact supported observation/capture/admission subject and separate
execution decision; a repeat PASS cannot fill missing historical observations.

Platform's custody destination, retention/access/deletion terms, named operator and independent
verifier have not been supplied. An information request is pending; no transfer is admitted or
performed without those concrete inputs. Preserve the December 8 historical and December 13
candidate-02 deadlines above. Production eligibility remains FAIL and broker selection null.

## Application of recommendations — 2026-11-14

The owner then directed **“apply recommended”**. The concrete
[Kafka bounded investigation](story-3-21-kafka-bounded-investigation.md) and
[two RabbitMQ upstream work packages](story-3-21-rabbitmq-upstream-work-packages.md) apply that
scope. Pressure source review stops without an identified supported rejecting mechanism. Rotation
now has a precise supported logging candidate and source change map, with three required joins
still unresolved; it is not represented as delivered instrumentation. RabbitMQ drafts preserve
the real upstream issue history and unchanged acceptance predicates; no issue has been posted.

Platform locally staged all four original ZIPs with one full checksum/inventory manifest.
Independent local verification passed for 2,215 archive entries and 2,059 packet artifact hashes;
candidate-01 remains diagnostic-only. Local staged ZIP names now share inodes with the original
cache after disk-space recovery; they are not independent storage. No accepted off-site
destination/allocation/access reference was identified in the inspected handoffs, so transfer
and off-site acceptance remain open. Retention holds while guarantees remain open, followed by
policy review; no new service is provisioned.

No producer, verifier, profile, runtime pin, 24-vector inventory or qualification predicate changed.
Both parent stories remain in-progress, all five historical guarantees REJECTED/open, technical
qualification FAIL (20/24), selection null and production eligibility FAIL.

## Completed Platform handoff reconciliation — 2026-11-14

Platform's published reconciliation source is
[`bad341e575ffc936ab8d36705e9bbd142f74604d`](https://github.com/Hexalith/Hexalith.Platform/commit/bad341e575ffc936ab8d36705e9bbd142f74604d).
The following reads its retained outcomes; this local EventStore update does not replay operations,
reverify a remote archive or admit implementation/execution. The preceding dated records describe
what was known at preparation time. The original candidate-02 execution identities and evidence
authority remain unchanged.

### Packet custody completed

The immutable [custody receipt](https://github.com/Hexalith/Hexalith.Platform/blob/bad341e575ffc936ab8d36705e9bbd142f74604d/docs/implementation/story-4-17-custody/receipt.json)
records accepted preservation of all four original sanitized ZIPs and the unchanged inventory
manifest: five exact object versions under Scaleway `hexalith-recovery-points`, `fr-par`, prefix
`evidence/4-17/20261114t010116z-5574db84/`. Completion was
`2026-11-14T01:14:47.503827Z`, before every archive's GitHub expiry. Independent automated
download/readback matched all five file digests, 2,215 archive entries and 2,059 packet artifact
hashes, with the original schemas and authority labels. Candidate-01 remains diagnostic-only
with its original integrity rejection; storage verification does not upgrade that label.

The [preservation record](https://github.com/Hexalith/Hexalith.Platform/blob/bad341e575ffc936ab8d36705e9bbd142f74604d/docs/implementation/story-4-17-packet-custody-preparation-2026-11-14.md#off-site-custody-completed--2026-11-14)
and [post-review checks](https://github.com/Hexalith/Hexalith.Platform/blob/bad341e575ffc936ab8d36705e9bbd142f74604d/docs/implementation/story-4-17-custody/post-review-checks.json)
retain protection and validation limits. Verification used separate agent execution on a shared
host, not an independent human or security boundary. The recorded thirty-day COMPLIANCE minimum
is not permission to delete afterward; the Administrator holds deletion until the guarantees
close, then reviews applicable policy. The existing
[Administrator checkpoint](https://github.com/Hexalith/Hexalith.Platform/blob/bad341e575ffc936ab8d36705e9bbd142f74604d/docs/implementation/story-4-17-custody/post-review-verification.md#administrator-checkpoint-and-deletion-review)
requires manual read-only review by **December 13, 2026 (Europe/Paris)**, before the first
enforced minimum ends at `2026-12-14T01:08:47.313Z`; record a dated follow-up, preserve denied
probes and distinguish current-ACL inference from version-bound proof. No schedule or automatic
control change is created. Completed preservation resolves the destination/transfer dependency,
not this continuing custody obligation or general Story 4.13 acceptance; it grants no broker qualification.

### RabbitMQ dependency requests submitted

The immutable [approved plan](https://github.com/Hexalith/Hexalith.Platform/blob/bad341e575ffc936ab8d36705e9bbd142f74604d/docs/implementation/story-4-17-upstream/plan.json)
and [submission receipts](https://github.com/Hexalith/Hexalith.Platform/blob/bad341e575ffc936ab8d36705e9bbd142f74604d/docs/implementation/story-4-17-upstream/receipts.json)
bind the actual two submissions and exact approved title/body commitments:

| Dependency request | Actual issue | Created (UTC) |
| --- | --- | --- |
| A: preserve publish errors through cancellation and reconnect | [dapr/components-contrib #4764](https://github.com/dapr/components-contrib/issues/4764) | 2026-11-14T03:22:27Z |
| B: opt-in mandatory publishing and correlated returns | [dapr/components-contrib #4765](https://github.com/dapr/components-contrib/issues/4765) | 2026-11-14T03:22:57Z |

Submission establishes no upstream acceptance, implementation or supported delivery.
Do not file the prepared requests again. Preserve the original local
[RabbitMQ work package](story-3-21-rabbitmq-upstream-work-packages.md) at EventStore
`51dd68b86a690ffe9e11c565dccec49b2d401a94`, SHA-256
`8f34e21a085fb7d63d8c63b7a8a3fe88a6897b6127224523d2d728229e563bbd`;
its unexecuted recipes and then-unposted status remain historical submission inputs.

### Kafka stop decisions and next re-entry

The pressure stop rule in the unchanged [Kafka work package](story-3-21-kafka-bounded-investigation.md)
still applies: no supported Produce-pressure mechanism yielding the unchanged accepted rejection
was identified. Do not implement or tune a replacement fault without that concrete dependency.

Platform's subsequent [rotation feasibility decision](https://github.com/Hexalith/Hexalith.Platform/blob/bad341e575ffc936ab8d36705e9bbd142f74604d/docs/implementation/story-4-17-kafka-rotation-observation-feasibility.md)
and [controlled-association decision](https://github.com/Hexalith/Hexalith.Platform/blob/bad341e575ffc936ab8d36705e9bbd142f74604d/docs/implementation/story-4-17-kafka-controlled-association.md)
reach the source-path stop criterion. Supported logger controls alone establish no complete join.
No supported nonclosing witness was established for completion of all prior Dapr invocations and
their Produce attempts on the same live old publisher. A later success, sentinel, readback or
calculated wait cannot certify the required empty-other-work invariant. Historical causality
remains unadjudicable; these source conclusions are not a measured cause of the historical failure.

Reopening rotation requires a concrete supported completion/discrimination witness or a separately
accepted alternative correlation design. Publisher/socket/principal association, serving applied
ACL/audit evidence and the separate cold-old-generation control remain unresolved. A logging-only
repeat is not ready and the existing live-session predicate remains unchanged.

Kafka may re-enter independently when its missing supported pressure mechanism or accepted
observation/design is concrete. EventStore must still admit the exact producer/verifier/profile/
configuration inputs before an execution proposal; RabbitMQ delivery does not gate that work.

For RabbitMQ, re-entry requires implementation plus an official supported Dapr release embedding
the required fixes. EventStore 3.21 owns assertions and exact supported runtime/component/lock
admission after that delivery; Builds then owns catalog/CLI/runner alignment. Platform
still needs a separately accepted exact source/configuration/worker/tool execution proposal,
independent verification and all 24 vectors. A bounded diagnostic may predict failures, but
this reconciliation admits none. AD-26, Story 4.9 profile inventory, accepted 5.7/3.19 bindings,
staging 4.14–4.16 and shared-host/restore prerequisites remain open.

Both parents remain **in-progress**, all five historical guarantees **REJECTED/open**, technical
qualification **FAIL (20/24)**, selected broker **null**, production eligibility **FAIL**.

## Accepted remediation priority — 2026-11-14

The owner's **“apply recommended”** accepts the detailed tradeoff recommendation as
engineering priority. EventStore coordinates the existing supported-delivery dependency:

1. **Package A / [#4764](https://github.com/dapr/components-contrib/issues/4764) first:**
   preserve broker NACK and revoked-credential errors through the public Publish path,
   confirmations, retries and reconnects. Cancellation must return non-success within
   existing bounds; include lock acquisition, exchange declaration and connection waits.
   Keep the original attributable errors, uncertain in-flight effects and persisted-readback
   controls. A helper-only NACK fix does not establish the complete remedy.
2. **Package B / [#4765](https://github.com/dapr/components-contrib/issues/4765) next:**
   opt-in mandatory publishing with the existing proposed confirms compatibility rule,
   actual attempt/channel return correlation and return/confirmation ordering before
   success. Preserve concurrency, duplicate-ID, reconnect, cancellation and bounded-state
   controls plus routed positive and physically unbound negative controls through Dapr.

These are the existing requirements in the retained work packages, not new implementations
or upstream acceptance. Preserve the original package and issue-body commitments. A focused
upstream contribution can accelerate delivery if later concretely scoped; none is started
or communicated by this local priority decision. No private runtime is adopted.

**Kafka pressure:** retain the source stop condition until a supported actual Produce-pressure
rejection mechanism satisfies the unchanged predicate. More quota tuning, administrative
errors, message-size failures and timeouts are not demonstrated substitutes. If Kafka is
strategically required, resolve its pressure-contract question before further speculative
implementation; an owner contract decision would be separate and is not supplied here.

**Kafka rotation:** retain the completion/discrimination stop rule. A future small source-backed
design must establish HTTP/request-retry association, actual publisher/authenticated principal
and serving applied-ACL/audit joins using supported observations before instrumentation.
Logging volume, sentinels or waits do not close those gaps. Preserve the separate cold-generation
control, live-session predicate and historically unadjudicable cause. A concrete Kafka input may
re-enter independently of RabbitMQ delivery under its own EventStore admission/design decision.

The EventStore 3.21 maintainer owns manual read-only checks of the existing issues and official
releases when the [existing reopened broker item](../../_bmad-output/implementation-artifacts/deferred-work.md)
(source_spec `spec-3-21-latest-stable-dapr-runtime-refresh.md`) is discussed in normal sprint
planning. Record material changes in that item and this contract with the observation date,
issue/release URL, exact release/source identities and remaining gates. If nothing changes,
retain the waiting disposition; do not add a repetitive reconciliation. Add no monitoring
service, scheduled automation or automatic qualification retry.
For RabbitMQ, re-entry requires an official supported Dapr release embedding the required fixes,
not only a source merge, issue closure, partial package or native-client result. EventStore
verifies and admits exact runtime/component/source/binary/image/lock identities; Builds owns
catalog/CLI/runner alignment; Platform prepares the separately accepted exact full-matrix
source/configuration/worker/tool execution proposal with independent verification and cleanup.

The existing complete 24-vector comparison and predicates remain. RabbitMQ-first is an effort
priority, not selection or a claim that its remediation would make the aggregate pass. Preserve
the five historical REJECTED/open guarantees, technical FAIL (20/24), selection null, production
eligibility FAIL and both in-progress parents. AD-26/profile, staging and shared-host/restore
prerequisites, completed packet custody and its December 13 Administrator checkpoint remain.
This local decision supplies no release, input adoption, runtime change or new qualification.

## RabbitMQ Package A code contribution submitted — 2026-11-14

After the owner approved the exact prepared code and texts with “do”, Platform forked
`dapr/components-contrib` to `jpiquot/components-contrib`, pushed the tested branch
`fix/rabbitmq-publish-errors-4764`, and opened
[PR #4767](https://github.com/dapr/components-contrib/pull/4767). The PR was observed
**OPEN**, with one DCO-signed commit `96c3259b7c12a476edd208848153d3cf72a8c4f0`,
base `440b15349565bb15f7a88636477864e5a9f8cc72` and tree
`055ab8a8a908eacb09828847232c94ed1c74b07f`. Exact UTF-8 title/body, commit message,
head, tree and parent readbacks matched the approved package.

The local Platform submission receipt at
`docs/implementation/story-4-17-upstream/package-a-pr-2026-11-14/submission-receipt.json`
retains stage-by-stage writes, fresh account observations and upstream preflights before
the first write and PR creation. Main remained at the approved base and #4766 remained
OPEN at its reviewed head. The local Platform package README in the same directory
retains all 14 component/static checks, 89 procedure assertions, the unchanged reviewed
contribution plus logging/lint delta, and source/text identities. All disposable jobs
finished and were removed.

This partially addresses #4764. Integration, certification and conformance suites, real
broker recovery/redelivery, Dapr runtime mapping and Package B/#4765 are not delivered
by this PR. Its shared-transport cancellation consequence and SDK observation limits
remain disclosed. Earlier statements that no code contribution started describe the
prior priority/preparation stages; this section records the subsequent approved submission.

Submission is not upstream acceptance, merge or supported-runtime delivery. The gate remains
an **official supported Dapr release embedding the required fixes**, then EventStore exact
runtime/component/source/binary/image/lock admission, Builds alignment and a separately
accepted Platform full-matrix proposal. Both parent stories remain **in-progress**;
technical qualification **FAIL (20/24)**, five historical guarantees **REJECTED/open**,
selection **null** and production eligibility **FAIL** are unchanged. Kafka re-entry,
packet custody and the December 13 Administrator review remain unchanged. Platform and
EventStore have not been pushed as part of this submission.

## RabbitMQ Package B local contribution prepared — 2026-11-14

Package A [PR #4767](https://github.com/dapr/components-contrib/pull/4767) remained OPEN, with
all six upstream workflows awaiting maintainer approval and no reviews or comments as of
2026-11-14T11:54Z. Under the owner's **"Adopt all"**, Platform prepared Package B for
[#4765](https://github.com/dapr/components-contrib/issues/4765) as a local-only contribution
stacked on Package A head `96c3259b7c12a476edd208848153d3cf72a8c4f0`. An unroutable return is
terminal (FailedPrecondition, no retry), and `publishMandatory` without `publisherConfirm` fails
`Init`.

The local Platform package at
`docs/implementation/story-4-17-upstream/package-b-local-2026-11-14/` retains `contribution.patch`
(SHA-256 `7d55faea09b30fe31228566601e72e04b2158bc64a65d9d45fb086c16a31e392`). It changes only
seven `pubsub/rabbitmq` files. The patch binds each `basic.return` to the attempt that observes
its own ACK on the same channel generation, with bounded state and no use of application message
IDs. A generation with an unresolved mandatory attempt is never published on again; the forced
reconnect resets the connection it shares with subscriptions, which reconnect and receive
redeliveries. The default is unchanged. The package also retains source and toolchain identities, check receipts, negative
controls, a coverage map and an unexecuted broker/Dapr proposal.

Fresh disposable jobs fetched the official base by SHA and Package A's head from its retained
bundle; a read-only `ls-remote` found `refs/pull/4767/head` still at `96c3259b`. The jobs
applied the patch unchanged to a local test commit. All 15 required receipts pass: Package A's
14-check set rebased to `96c3259b`, plus `make check-component-metadata`. Lint reports
`0 issues.` The full unit suite passed 73/232 (floor 62/196) and the focused race run 330/1000
(floor 230/720). Eighteen negative controls were detected, and every I/O-matrix row maps to
passing tests. Review round 1 ran three independent layers and applied 15 test, wording and
record fixes; its only production edit folds the unroutable check into the existing terminal
condition.

This prepares the Package B source and unit-level tests locally only; its integration test is
compile-only and the broker/Dapr recipe is unexecuted. It is not submission,
upstream acceptance, Dapr HTTP mapping or supported-runtime delivery. Nothing was pushed, forked,
opened, commented on or labeled, and no broker, Dapr runtime, conformance/certification suite or
qualification ran. A later separately approved slice submits it after Package A or as a stacked
PR. The gate remains an **official supported Dapr release embedding the required fixes**. EventStore
exact runtime/component/source/binary/image/lock admission, Builds alignment and a separately
accepted Platform full-matrix proposal follow. Both parent stories remain **in-progress**;
technical qualification **FAIL (20/24)**, five historical guarantees **REJECTED/open**, selection
**null** and production eligibility **FAIL** are unchanged. Kafka stop rules, packet custody and
the December 13 Administrator review remain unchanged. EventStore records this as a local commit
only.

## RabbitMQ Package B submission reconciliation — 2026-11-15

Read-only reconciliation of Platform's [published submission record](https://github.com/Hexalith/Hexalith.Platform/blob/f6f85032598865b9123f16364448bfd02c0ff5b0/docs/implementation/story-4-17-upstream/package-b-submission-2026-11-14/SUBMISSION.md)
and GitHub confirms that the owner-approved Package B was submitted on November 14 as
[PR #4768](https://github.com/dapr/components-contrib/pull/4768), currently OPEN, unmerged and
non-draft. Its head is `c6ba13793f181461afb3c74c9300f5876879861f`, reviewed tree
`50f8ef2d3d3a240595d6088917f9d51afe04ec3c`, and sole parent Package A
`96c3259b7c12a476edd208848153d3cf72a8c4f0`. Both PRs target base
`440b15349565bb15f7a88636477864e5a9f8cc72`; [#4767](https://github.com/dapr/components-contrib/pull/4767)
remains OPEN and unmerged at that unchanged head. B's upstream comparison includes A+B:
two commits, eight files, 2786 additions and 72 deletions. Review A first; dependency resolution
and any rebase require a newly checked exact diff and approval before a branch update.

The retained [submission receipt](https://github.com/Hexalith/Hexalith.Platform/blob/f6f85032598865b9123f16364448bfd02c0ff5b0/docs/implementation/story-4-17-upstream/package-b-submission-2026-11-14/publication/submission-receipt.json)
and [PR readback](https://github.com/Hexalith/Hexalith.Platform/blob/f6f85032598865b9123f16364448bfd02c0ff5b0/docs/implementation/story-4-17-upstream/package-b-submission-2026-11-14/publication/pr-readback.json)
match their published Git objects. All 17 original proposal artifact commitments and 11 publication
artifact commitments pass size/SHA-256 checks; fresh GitHub readback agrees on the exact PR body,
title, source identities and comparison scope. The prior local-only section remains preparation
history. No component tests, broker or Dapr runtime ran in this reconciliation.

Latest official releases remain [Dapr v1.19.1](https://github.com/dapr/dapr/releases/tag/v1.19.1)
and [components v1.19.0](https://github.com/dapr/components-contrib/releases/tag/v1.19.0);
the runtime's [immutable go.mod](https://github.com/dapr/dapr/blob/cfb5ee090dda7cfc26145c7703605d831350aa2a/go.mod)
still embeds v1.19.0. Submission supplies no supported delivery. EventStore exact admission,
Builds alignment and a separately accepted Platform full-matrix proposal remain required after
official supported delivery. The 24-vector comparison, pins, Kafka stop rules, custody and
December 13 review stay unchanged. Both parents remain **in-progress**, five historical guarantees
**REJECTED/open**, technical **FAIL (20/24)**, selection **null** and production eligibility **FAIL**.
