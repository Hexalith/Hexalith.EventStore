---
id: 7
type: story
title: Accept production Dapr parity on the bound Path C1 profile
parent: epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries
covers: [R6, R8, R9, R15]
context:
  - _bmad-output/initiative-eventstore/sprint-change-proposal-2026-12-02-story-4-16-path-c1-enforcement.md
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
  - docs/architecture/dapr-infrastructure-exceptions.yaml
  - docs/architecture/dapr-infrastructure-inventory.yaml
after: [16, 17]
refined: false
hitl: true
risk: high
---

# Accept production Dapr parity on the bound Path C1 profile

## Description

EventStore accepts production Dapr parity only when the approved declarations, Platform's rendered manifests, and the loaded sidecars agree on one bound Path C1 profile. Platform and Lifecycle must agree on Path C1 enforcement before Platform operators rehearse it. EventStore verifies the application and persisted outcomes.

## Accepted baseline

- **5.5 — Application trust boundary.** The closeout establishes receiver-side channel authentication plus the route's independently verified workload assertion or human delegation where required. Caller attribution and ACLs grant no application authority. Projection notifications stay Direct-only. Keep the legacy callback's refusal and the subscription withdrawn without changing domain-event delivery. This story takes the ACL half of D-2 peer denial. Story 5.14 retains application route policies.
- **5.6 — Local component and sidecar parity.** The closeout on `b8f38535e` records 482 passing AppHost tests, including sidecar argument and loaded-component checks on Dapr 1.19.3. Carry forward actor-only `statestore` for EventStore, separate non-actor `operational-statestore` for EventStore and Admin, separate Tenants state, no state for invocation-only workloads, and logical reads through the owning actor. This proves repository AppHost behavior, not shared Platform rendering or PostgreSQL isolation. Do not copy Redis settings into production.

## Missing Platform inputs and evidence gates

| Owner | Required delivery before production acceptance |
| --- | --- |
| Platform + Lifecycle | Joint Dapr-compliant design for December 5 AC3 atomic append/revision and AC7 independently authorized erasure. Settle proof transport, scope, replay, expiry/renewal, custody and restore. Platform owns DBA safeguards, verifier, grants and execution. Lifecycle retains issuance. No verifier or profile was approved on December 5. Reconcile AD-5/24/26/34, the exception register, the 3.17 inventory and the frozen 4.16 contract only after agreement. |
| Platform composition + workload owners | Adopt the 5.6 operational-store, resiliency, empty-resource and Tenants bindings in the shared model. The checked-out Platform binding and EventStore declaration do not show the split-store adoption. Supply the complete rendered workload inventory with app ID, receiver, trust domain, namespace, environment, component use, caller/operation, topic/route/DLQ, health and named owner. Explicitly include or exclude Admin UI, domain services, adapters, operators/subscribers and local-only resources with rationale. An unresolved Admin UI grant stays denied. |
| Platform infrastructure + Security | Supply resolved PostgreSQL actor targets and value-free role/grant evidence, Kafka and declaration-derived subscriptions, mTLS and sidecar token posture, placements and scheduler bindings. Supply the approved provider-neutral AD-36 OIDC issuer and bootstrap binding, plus 7.6 OpenBao references and signing versus verification grants as applicable. Never supply credential values in the receipt. |
| Platform qualification + EventStore | Supply Platform 4.17's passing Phase B Kubernetes receipt, run-owned endpoints, rendered digests and loaded identities on the exact owner-selected 3.21 runtime and broker binding. The checked-in Platform attempt manifest is blocked, not a result. Phase A Kafka success and the 5.6 local Dapr 1.19.3 run do not establish this binding. Consume accepted 3.17 inventory rows, 3.18 package-only compatibility and the 5.16/5.17 candidate contracts. |
| Platform restore + EventStore | Supply the migration order, guarded initialization, supported writer set, rollback limits, 7.22 restore consistency point or order, and fresh multi-host OQ8 results. EventStore supplies owning-actor logical readback and application assertions. |

These are evidence gates, not dependencies on final 3.21, 4.16 or 3.19 closure. The adopted AD-26 direction is not a qualified profile or promotion authority.

## Requirements

- **R6 — Workload inventory.** WHEN Platform resolves the topology, it shall assign each workload and environment exclusion one owner and rationale.
- **R6 — Component parity.** WHEN Platform renders the profile, each sidecar's loaded component and configuration bindings shall match the approved topology.
- **R9 — Actor-state scope.** WHEN Platform provisions actor state, each actor-enabled component shall resolve to one exclusive physical target for its approved app, namespace and environment.
- **R9 — Role isolation.** IF a principal lacks the declared role for an actor target, THEN PostgreSQL shall deny the attempted operation.
- **R8 — Receiving policy.** WHEN a sidecar evaluates service invocation, it shall allow only the approved caller and exact operation under default deny.
- **R8 — Channel-only routes.** IF a peer uses service invocation for a channel-only route, THEN the receiving policy shall deny the request.
- **R8 — Application credentials.** IF invocation lacks its route's required application credential, THEN the receiver shall deny it before protected work.
- **R8 — Actor context.** WHILE accepted runtime evidence lacks per-actor-type denial, protected actor methods shall require an allow-listed asymmetric AD-28 execution context.
- **R9 — Broker delivery.** WHEN Kafka processes delivery, the profile shall enforce each declared publisher, subscriber, tenant/topic and route binding.
- **R9 — Dead letters.** WHEN dead-letter delivery occurs, the profile shall enforce separately declared authorization.
- **R15 — Resiliency.** WHEN validation compares loaded bindings, it shall require the approved resiliency policies for every declared target.
- **R15 — Health.** WHEN a bound sidecar probes `/alive`, the host shall respond without expanding anonymous operational access.
- **R6 — Guarded initialization.** WHEN Platform migrates existing history, the storage guard shall initialize protected revisions atomically while preserving event bytes and identities.
- **R6 — Writer compatibility.** IF an old or mixed writer lacks the required guard, THEN the profile shall prevent it from committing.
- **R6 — Restore.** WHEN Platform rehearses restore, the profile shall recover actor, operational and scheduler state at the required consistency boundary.
- **R6 — Unresolved or unsafe topology.** IF a binding is missing, unresolved or default-open, THEN parity validation shall reject the profile.
- **R6 — Change control.** WHEN a topology binding changes, the owning teams shall update all affected declarations, tests and operator documentation in the same retained slice.

## Invariants & Boundaries

- AD-5 (owning actor and physical isolation), AD-9 (declaration/render/runtime agreement), AD-10/28/36 (fail-closed authentication), AD-12 (persisted evidence), AD-24 (custody), AD-26/34 (bound qualified profile).
- The MVP profile is PostgreSQL and Kafka on self-managed Kubernetes. RabbitMQ is deferred. Redis and test subscribers are local/test only. Other templates are not production proof.
- No actor state through generic readers or direct application SQL. No provider credentials in application processes. No cross-component atomicity assumption. Missing parity evidence is unknown or degraded, never reported healthy in Admin. Do not expose policy internals or tenant/topic inventories there.
- No new wildcard, multi-verb or default-open grant. A bounded non-channel exception would require explicit architecture approval and denied-operation regression evidence. No exception may cover a channel-only route or actor method.
- Story 5.8 closes combined drift and 7.6 closes secret retrieval/custody. Do not reopen 5.4. This refinement authorizes no provisioning, rehearsal, deployment, migration, traffic or promotion.

## Verification

| Case / trace | Input and comparison | Required observable result |
| --- | --- | --- |
| Profile and evidence intake — R6/R15 | Compare the 5.16/5.17 contracts, shared model, structured YAML and Platform's loaded identities from the same run. Validate the Platform 4.17 Phase B receipt against the selected lock. | Exact workload, app ID, receiver, namespace, environment, component/configuration, runtime image and scope agreement. Reject stale, missing, duplicate, extra, unresolved or mismatched bindings. Record source, resource and field without leaking secrets. |
| State and roles — R6/R9 | Compare component names, types/versions, actor flags, approved key prefixes, scopes, secret-reference ownership and resolved `host`, `port`, `database`, `tableName` and dedicated `metadataTableName`. Observe a lawful writer and isolated app, namespace and environment controls. | No physical alias or invocation-only state binding. Lawful writer persists through its owner. Isolated principals cannot mutate it. The runtime is DML-only and cannot change DBA safeguards or erasure authority. Admin's database role is read-only and logical actor reads use the owning boundary. |
| Service invocation and actor boundary — R8/R9 | Compare trust domain, namespace, caller, receiver, operation path, verb and action. Exercise an approved operation and representative wrong caller, path, verb, tenant and missing-credential cases. Check peer denial for subscriptions, `/dapr/subscribe`, `/dapr/config` and actor routes in production and AppHost policies. | Approved calls reach only their declared operation. Denials produce zero protected effects. Record exact-profile per-actor-type results under 3.17. Until runtime receiver denial is proven independently of ACLs/network policy, verify accepted and rejected asymmetric contexts using 7.6 custody. |
| Broker and dead letters — R8/R9 | Compare component scopes, publishing/subscription scopes, declarative subscription, exact tenant/topic, route and DLQ to loaded sidecars. Use allowed and unapproved publisher/subscriber, cross-tenant and DLQ cases. | Only named operations deliver to the bound route. Denied cases produce no delivery or state effects. DLQ grants are independent. Example topics and omitted default-open scopes fail. The retired projection subscription remains absent, stale delivery has no freshness effects, and Direct still works. |
| Health and resiliency — R6/R15 | Compare enabled app-health/path, loaded retry/timeout/breaker targets and placement/scheduler bindings with the model. Check missing, orphaned, duplicate, misspelled and unused entries. | Declared sidecars use the intended targets and `/alive`. Unintended bindings fail. Anonymous probes expose no operational data, and protected paths remain protected. |
| Upgrade, rollback and restore — R6/R9 | Rehearse the 5.6 reader/default migration on existing history. Compare before/after owning-actor reads, writer readiness, restore order and the supported rollback boundary. | Guarded initialization preserves bytes/identities and never treats history as empty. Unguarded writers cannot commit or return by downgrade. Restored revisions, erasure completion, read models/checkpoints, other operational state and scheduler state agree. Fresh multi-host `oq8-postgresql-v1` and logical reads pass. |
| Path C1 handoff — R6/R9 | Retain same-profile lawful and rejected AC3/AC7 observations, including restart/resume, and the approved independent AC10 falsification results. Bind them to exact SDK/runtime/component, PostgreSQL image/schema, enforcement and verifier digests, role grants and value-free custody identities. | Fresh owning-actor readback proves no partial write or unauthorized erasure. Each independent control detects its missing barrier while the lawful case still passes. The receipt feeds final 4.16 proof without substituting for it. |

Verify: Accept only a single traceable receipt with the source and rendered digests, selected pins, loaded observations, check outcomes and exclusions. Static matches, skipped lanes, self-reported passes or evidence from a different profile cannot close the story.

## Handoffs

- Story 4.16 consumes 5.7 isolation, guarded migration and OQ8 rehearsal for final append and erasure proof.
- Story 3.19 consumes the resolved topology for the canonical AD-26 profile and publication authority. Exact-commit CI and maintainer approval remain distinct from that evidence.
- Story 5.8 consumes the bound runtime observations for observed-runtime drift closure. Story 5.9 consumes both for the final operator walkthrough.

## References

- parent — [Fail-closed boundaries epic](../epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries.md#requirements)
- accepted scope — [Story 5.7 criteria](../../../archive-v6/epics.md#story-57-production-dapr-component-and-acl-parity)
- closeout — [5.5 application trust boundary](story-internal-and-domain-service-trust-boundary-plan.md#hosted-ci-and-integration-tests-closure-verification--2026-12-06), [5.6 local parity and Platform handoff](story-apphost-component-loading-and-sidecar-argument-parity-plan.md#implementation-notes)
- candidate contracts — [5.16 state-store split](story-declare-and-verify-the-dapr-state-store-split.md), [5.17 invocation and delivery policies](story-verify-candidate-invocation-and-delivery-policies.md)
- architecture — [AD-26 production profile](../../../architecture-eventstore/architecture-eventstore.md#ad-26---production-runs-only-on-a-proven-fail-closed-profile-adopted)
- qualification — [3.21 runtime and broker handoff](../../epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-production-dapr-runtime-pin-and-durable-broker-qualification-plan.md), [Phase B receipt contract](../../../../../deploy/dapr/qualification/README.md), [Platform Phase B draft](../../../../../references/Hexalith.Platform/docs/implementation/story-4-17-phase-b-attempt-manifest.draft.json)
- decision — [December 5 Path C1 amendment](../../../sprint-change-proposal-2026-12-02-story-4-16-path-c1-enforcement.md#evidence-and-adoption)
- deferred proof — [Story 4.16 Platform proof](../../../deferred-work.md#story-416--deferred-platform-proof)

## Notes

- Unknown: Which supported Dapr design do Platform and Lifecycle jointly accept for storage-enforced append coupling and independently authorized erasure?
- Decision: 2026-12-08 — The user confirmed they own both Platform and Lifecycle and agree. The selected Dapr design or decision record was not supplied, so this records joint owner agreement without selecting a verifier, proof transport, or profile.
- To clear the design blocker, record a dated Platform and Lifecycle decision with the approving owners and the supported Dapr path. Platform must confirm how AC3 rejects an uncoupled append at commit. Lifecycle must confirm how AC7 proves authority independently of actor-writable state. Record the verifier boundary, proof transport and scope, replay/expiry/renewal, custody, and restore semantics. If the supported Dapr path cannot meet either guarantee, record it as unsupported and keep the blocker. Design agreement does not close the candidate, rehearsal, or production evidence gates.
- High risk because a wrong binding can grant cross-tenant access or leave existing history unprotected.
- High-risk cross-check: Independently compare the immutable identities in the 5.7 receipt with those in the 4.16, 3.19 and 5.8 handoffs. A matching component name alone proves nothing about physical isolation.
- `G-APPEND` remains `FAIL/BLOCKED`. Do not claim production promotion or authorize migration or traffic from this ticket.
