---
id: 7
type: story
title: Accept production Dapr parity on the bound Path C1 profile
parent: epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries
covers: [R6, R8, R9, R15]
context:
  - _bmad-output/initiative-eventstore/sprint-change-proposal-2026-12-02-story-4-16-path-c1-enforcement.md
  - _bmad-output/initiative-eventstore/solution-design-platform-4-17-phase-b-admin-owner-queries.md
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
  - docs/architecture/dapr-infrastructure-exceptions.yaml
  - docs/architecture/dapr-infrastructure-inventory.yaml
after: [16, 17, 18]
refined: false
hitl: true
risk: high
---

# Accept production Dapr parity on the bound Path C1 profile

## Description

EventStore accepts production Dapr parity only when the approved declarations, Platform's rendered manifests, and the loaded sidecars agree on one bound Path C1 profile with invocation-only Admin. Platform rehearses the bound profile under separate execution authority, and EventStore verifies the application and persisted outcomes.

## Accepted baseline

- **5.5 — Application trust boundary.** The closeout establishes receiver-side channel authentication plus the route's independently verified workload assertion or human delegation where required. Caller attribution and ACLs grant no application authority. Projection notifications stay Direct-only. Keep the legacy callback's refusal and the subscription withdrawn without changing domain-event delivery. This story takes the ACL half of D-2 peer denial. Story 5.14 retains application route policies.
- **5.6 — Local component and sidecar parity.** The closeout on `b8f38535e` records 482 passing AppHost tests on Dapr 1.19.3. Its Admin operational-store binding describes the local baseline. The Phase B candidate keeps actor-only `statestore` for `eventstore`, non-actor `operational-statestore` for `eventstore` alone, and separate non-actor `tenants-statestore` for `tenants`. Logical actor reads stay with the owner.
- **5.16 and 5.17 — Closed candidate records.** Retain their contracts, tests, closeouts and 5.16's pre-decision synthetic render as historical evidence. Supply a successor contract for hosted Admin store, invocation, delivery and health bindings, with a field-level reconciliation to both records and the 3.17 inventory.

## Missing Platform inputs and evidence gates

| Owner | Required delivery before production acceptance |
| --- | --- |
| Platform + Lifecycle | Bind the approved Path C1 design to the exact SDK/runtime/component, proof encoding and validity window, verifier build, issuer custody, and restore semantics. Platform owns DBA safeguards, verifier, grants and execution. Lifecycle retains issuance. Reconcile AD-5/24/26/34, the exception register, the 3.17 inventory and the frozen 4.16 contract before qualification. The approval selects the design only. |
| Platform composition + workload owners | Reconcile the successor 5.16/5.17 contract in the shared model and render from exact owner-approved workload and package/image bytes. Record the disposition of every workload and exact app, caller, component, receiver, topic/route/DLQ, health and resiliency bindings. |
| Platform infrastructure + Security | Supply resolved PostgreSQL actor targets and value-free role/grant evidence, Kafka and declaration-derived subscriptions, mTLS and sidecar token posture, placements and scheduler bindings. Supply the approved provider-neutral AD-36 OIDC issuer and bootstrap binding, plus 7.6 OpenBao references and signing versus verification grants as applicable. Never supply credential values in the receipt. |
| Platform qualification + EventStore | Supply separately authorized Admin qualification, then a passing Platform 4.17 Phase B receipt and companion proof on the exact owner-selected 3.21 runtime and broker binding. Consume accepted 3.17 inventory rows and 3.18 package-only compatibility. |
| Platform restore + EventStore | Supply the migration order, guarded initialization, supported writer set, rollback limits, 7.22 restore consistency point or order, and fresh multi-host OQ8 results. EventStore supplies owning-actor logical readback and application assertions. |

These are evidence gates, not dependencies on final 3.21, 4.16 or 3.19 closure. The adopted AD-26 direction is not a qualified profile or promotion authority.

## Requirements

- **R6 — Workload inventory.** WHEN Platform resolves the topology, it shall assign each workload and environment exclusion one owner and rationale.
- **R6 — Component parity.** WHEN Platform renders the profile, each sidecar's loaded component and configuration bindings shall match the approved topology.
- **R9 — Actor-state scope.** WHEN Platform provisions actor state, each actor-enabled component shall resolve to one exclusive physical target for its approved app, namespace and environment.
- **R9 — Role isolation.** IF a principal lacks the declared role for an actor target, THEN PostgreSQL shall deny the attempted operation.
- **R6 — Admin state isolation.** WHILE hosted Admin runs, its application and sidecar shall load zero state bindings.
- **R9 — Admin database isolation.** WHILE hosted Admin runs, its application and sidecar shall have zero database credentials, database principals or database sessions.
- **R8 — Owner queries.** WHEN hosted Admin reads protected data, it shall use the declared literal owner route through its local sidecar.
- **R9 — Tenant and platform admission.** WHEN an owner receives a protected read, it shall authorize the explicit tenant or named platform scope before lookup.
- **R8 — Interactive identity.** WHEN Admin invokes an interactive read, it shall convey the receiver-audience human credential over the independently authenticated app channel.
- **R8 — Read-only behavior.** WHEN hosted Admin handles an allowed or denied query, the query shall produce zero protected writes or job effects.
- **R8 — Source provenance.** WHEN an owner returns results, it shall disclose bounded source status and observation time under the approved field contract.
- **R15 — Workload readiness.** WHEN Admin checks owner readiness, it shall use the separate operation-bound AD-36 workload assertion.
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
| Profile and evidence intake — R6/R15 | Compare the reconciled successor contracts, shared model, structured renders and Platform's loaded identities from the same run. Validate the Phase B receipt against the selected lock. | Exact workload, app ID, receiver, namespace, environment, component/configuration, runtime image and scope agreement. Reject stale, missing, duplicate, extra, unresolved or mismatched bindings. Record source, resource and field without leaking secrets. |
| State and roles — R6/R9 | Compare component names, types/versions, actor flags, prefixes, scopes, secret-reference ownership and physical targets, including dedicated metadata tables. Observe cold boot, fresh pod plus sidecar, and steady-state access. | Admin and its sidecar have zero state scopes, bindings, legacy settings or fallbacks, database credentials, roles or sessions. Admin cannot reach PostgreSQL or protected sidecars directly. No Admin DDL, DML, lock initialization or inherited writer path. Lawful owner writes persist on disjoint approved targets with DML-only runtime grants and logical actor readback. |
| Admin queries and custody — R8/R9 | Exercise all approved required query rows with seeded records, attributable owner reads, wrong scopes, invalid credentials and unavailable or stale sources. Check configured retention through an approved scheduled occurrence. | Results match seeded records and approved fields, bounds and source status. Denials and reads produce zero protected persisted changes, job, audit, recovery or crypto effects. An admitted UI polls Admin Server through its authorized human session. Required coverage gaps hold acceptance pending explicit owner disposition. |
| Service invocation and actor boundary — R8/R9 | Compare trust domain, namespace, caller, receiver, operation path, verb and action. Exercise an approved operation and representative wrong caller, path, verb, tenant and missing-credential cases. Check peer denial for subscriptions, `/dapr/subscribe`, `/dapr/config` and actor routes in production and AppHost policies. | Approved calls reach only their declared operation. Denials produce zero protected effects. Record exact-profile per-actor-type results under 3.17. Until runtime receiver denial is proven independently of ACLs/network policy, verify accepted and rejected asymmetric contexts using 7.6 custody. |
| Broker and dead letters — R8/R9 | Compare component scopes, publishing/subscription scopes, declarative subscription, exact tenant/topic, route and DLQ to loaded sidecars. Use allowed and unapproved publisher/subscriber, cross-tenant and DLQ cases. | Only named operations deliver to the bound route. Denied cases produce no delivery or state effects. DLQ grants are independent. Example topics and omitted default-open scopes fail. The retired projection subscription remains absent, stale delivery has no freshness effects, and Direct still works. |
| Health and resiliency — R6/R15 | Compare loaded app-health, retry/timeout/breaker and placement/scheduler targets. With HotReload off, repeat readback and readiness after separate policy-only and HTTPEndpoint-only updates and fresh consumers. | `/alive` remains local and support-safe. Readiness fails on missing, denied or unhealthy mandatory bindings. The first authenticated tenant read is independently verified. Admin has no state probe or state resiliency target. |
| Upgrade, rollback and restore — R6/R9 | Rehearse the 5.6 reader/default migration on existing history. Compare before/after owning-actor reads, writer readiness, restore order and the supported rollback boundary. | Guarded initialization preserves bytes/identities and never treats history as empty. Unguarded writers cannot commit or return by downgrade. Restored revisions, erasure completion, read models/checkpoints, other operational state and scheduler state agree. Fresh multi-host `oq8-postgresql-v1` and logical reads pass. |
| Path C1 handoff — R6/R9 | Retain same-profile lawful and rejected AC3/AC7 observations, including restart/resume, and the approved independent AC10 falsification results. Bind them to exact SDK/runtime/component, PostgreSQL image/schema, enforcement and verifier digests, role grants and value-free custody identities. | Fresh owning-actor readback proves no partial write or unauthorized erasure. Each independent control detects its missing barrier while the lawful case still passes. The receipt feeds final 4.16 proof without substituting for it. |

Verify: Accept only a single traceable receipt with the source and rendered digests, selected pins, loaded observations, check outcomes and exclusions. Static matches, skipped lanes, self-reported passes or evidence from a different profile cannot close the story.

## Handoffs

- Platform 4.17 consumes the [EventStore handoff below](#platform-417-phase-b-handoff). Story 5.18 supplies the first tenant activity implementation slice. Coverage approval requires disposition and proof for all required capabilities.
- Story 4.16 consumes 5.7 isolation, guarded migration and OQ8 rehearsal for final append and erasure proof.
- Story 3.19 consumes the resolved topology for the canonical AD-26 profile and publication authority. Exact-commit CI and maintainer approval remain distinct from that evidence.
- Story 5.8 consumes the bound runtime observations for observed-runtime drift closure. Story 5.9 consumes both for the final operator walkthrough.

## Platform 4.17 Phase B handoff

**`BLOCKED_NOT_FOR_EXECUTION`.** Platform selected the composition direction on December 15. The [successor attempt draft](https://github.com/Hexalith/Hexalith.Platform/blob/a7158869bb3e56b907000b5395cb644df4453a05/docs/implementation/story-4-17-phase-b-owner-query-attempt-manifest.draft.json) already specifies `operationalScopes: ["eventstore"]`. Composition fills the remaining references only after owner review and sufficient evidence.

- Bind `adminOwnerQueryPlanning.approvedDecisionRef`, `approvedDeclarationAndCallerPolicyRef`, `approvedWorkloadRef` and `approvedQualificationEvidenceIndexRef`. Bind `eventStore57Bindings.ownerContractReconciliationRef` and `stateStoreSplit.candidateContractRef` to the approved successor 5.16/5.17 reconciliation. Supply `completeHostedInventoryRef`, `renderedComponentsAndResiliencyRef`, `physicalTargetsAndRoleGrantsRef`, `invocationDeliveryAndHealthPolicyRef` and `loadedSidecarReadbackPlanRef`.
- Bind `sameProfileEvidencePlan.applicationAndPersistedAssertionsRef` and `companionEvidenceFormatAndCustodyRef`. Retain accountable owner, dated disposition, immutable locator and SHA-256 for each decision and artifact. Capture separate cold-start, fresh-pod and runtime results for Admin, with declaration/configuration/policy digests, pod and sidecar identities, principals, observed owner reads and persisted outcomes. Keep this evidence in the [hash-linked companion index](https://github.com/Hexalith/Hexalith.Platform/blob/a7158869bb3e56b907000b5395cb644df4453a05/docs/implementation/story-4-17-phase-b-admin-evidence-index.draft.md), with distinct qualification and rehearsal attempt identities. Preserve the closed EventStore 3.21 Phase B v1 receipt keys.
- Carry forward Phase A `kafka-only-1.19.2-v2` (run `46700491285`, 12/12) and the approved 4.5 provenance and candidate pins for stock Dapr/embedded components 1.19.2, CLI/SDK 1.19.1, Kafka 4.3.1 and Builds v6.12.2. Bind live 4.14 foundation and 4.15 secrets acceptances, the exact 4.16 staging envelope, independently authorized Admin qualification, and reviewed Path C1 guard, Lifecycle custody and restore plans before the execution request.
- The Cluster Administrator and authorized Platform owner must approve the same frozen attempt payload SHA-256 and scope in the external approval record. The requested scope is one manual Kafka-only, non-promoting rehearsal. Broker selection, staging admission, production promotion and EventStore parity retain separate gates.
- Review inputs are the [December 15 Platform approval package](https://github.com/Hexalith/Hexalith.Platform/blob/a7158869bb3e56b907000b5395cb644df4453a05/docs/implementation/story-4-17-phase-b-approval-package.md) (SHA-256 `c9f4c462d31c9f293302441856f3c71e588bd5e3fd15f00233dcda244fe5db0e`), its successor attempt draft (SHA-256 `87c190e181f84b9727cd1d600c5ecd8ecee9167434e0b9780f22a9ff9422d4c0`), and the [EventStore design](../../../solution-design-platform-4-17-phase-b-admin-owner-queries.md) (SHA-256 `5f05134084e37ee9374f95b30f00b2a7d8591efc18dc21c0f703d9fee8d29153`).

### Decisions still required

| Accountable owner | Exact decision needed |
| --- | --- |
| EventStore and Security | Story 5.18 closed on 2026-12-18 for the tenant activity and readiness fixture slice (`4eea72479` / PR #460). Still required for hosted acceptance: approve the full hosted literal route/verb and field inventory beyond the two 5.18 operations, role and permission floors, tenant/platform and consistency-detail scope, allowed protected fields, paging/size/deadline limits, freshness thresholds, hosted interactive delegation and machine readiness credential bindings, and qualified AD-28 actor methods. Keep aggregate inspection unavailable pending qualification. |
| EventStore, Tenants, Operations and Composition | Approve each workload's inclusion or exclusion and exact declaration. Bind the three Tenants reads and the two independent Operations DLQ reads under their respective owner policies. Resolve Tenants API invocation-only command-status use and the retained Tenants domain declaration. Decide whether Admin UI is mandatory and approve human login, ingress and polling if admitted. Approve sandbox disablement and explicit dispositions for all other unsupported capabilities. |
| EventStore, Operations, Recovery, Lifecycle and Platform DBA | Approve owner producers and principals, migration or retirement of legacy records, retention and pruning. Decide on 60-second health samples with seven-day retention, 30-day consistency results and the daily bounded DBA sweep with `cleanupInterval: "0"`. Bind authoritative backup, restore-admission and crypto-status sources or explicitly approve reduced coverage. Approve the coupled 7.22 restore point, epoch and fence handling with the recovery custody owners. |
| Platform Composition, Platform 4.16, Security, DBA and Cluster Administrator | Approve exact declarations, physical targets, writer and maintenance grants, value-free OpenBao references, loaded network/receiver policies, disabled HotReload, restart sequence and evidence custody. Name the authority and exact scope for live qualification. |
| Lifecycle, EventStore, Security and Platform DBA | Approve the bound proof encoding and validity, issuer isolation, verify-only guard and PostgreSQL/OpenSSL/extension builds, rotation/revocation, supported writers and rollback with the required Path C1 evidence. |
| Cluster Administrator and authorized Platform owner | Separately approve the exact frozen Phase B attempt, window, principals, target, effects and cleanup against the same payload SHA-256 and scope. |

## References

- parent — [Fail-closed boundaries epic](../epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries.md#requirements)
- accepted scope — [Story 5.7 criteria](../../../archive-v6/epics.md#story-57-production-dapr-component-and-acl-parity)
- closeout — [5.5 application trust boundary](story-internal-and-domain-service-trust-boundary-plan.md#hosted-ci-and-integration-tests-closure-verification--2026-12-06), [5.6 local parity and Platform handoff](story-apphost-component-loading-and-sidecar-argument-parity-plan.md#implementation-notes)
- candidate contracts — [5.16 state-store split](story-declare-and-verify-the-dapr-state-store-split.md), [5.17 invocation and delivery policies](story-verify-candidate-invocation-and-delivery-policies.md)
- architecture — [AD-26 production profile](../../../architecture-eventstore/architecture-eventstore.md#ad-26---production-runs-only-on-a-proven-fail-closed-profile-adopted)
- qualification — [3.21 runtime and broker handoff](../../epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-production-dapr-runtime-pin-and-durable-broker-qualification-plan.md), [Phase B receipt contract](../../../../../deploy/dapr/qualification/README.md), [December 15 Platform approval package](https://github.com/Hexalith/Hexalith.Platform/blob/a7158869bb3e56b907000b5395cb644df4453a05/docs/implementation/story-4-17-phase-b-approval-package.md)
- design — [Admin owner queries and evidence proposal](../../../solution-design-platform-4-17-phase-b-admin-owner-queries.md)
- decision — [December 5 Path C1 amendment](../../../sprint-change-proposal-2026-12-02-story-4-16-path-c1-enforcement.md#evidence-and-adoption)
- approved design — [December 8 Path C1 design for qualification](../../../solution-design-story-5-7-path-c1.md#executive-summary)
- deferred proof — [Story 4.16 Platform proof](../../../deferred-work.md#story-416--deferred-platform-proof)

## Notes

- Decision: 2026-12-08 — The owner acting for Platform and Lifecycle approved the Path C1 design for qualification. AC3 uses a deferred PostgreSQL commit check. AC7 uses one-use Lifecycle-signed proofs carried in the same actor transaction with a verify-only database guard. This clears design selection only. If the bound implementation cannot meet either guarantee, protected writes remain unsupported.
- Decision: 2026-12-15 — Platform selected invocation-only Admin with EventStore-owned queries for the Phase B composition slice, with zero Admin database or state-component access. The exact owner contracts, declarations, workload and qualification attestations remain pending. [Decision record](https://github.com/Hexalith/Hexalith.Platform/blob/a7158869bb3e56b907000b5395cb644df4453a05/docs/implementation/story-4-17-phase-b-approval-package.md)
- High risk because a wrong binding can grant cross-tenant access or leave existing history unprotected.
- High-risk cross-check: Independently compare the immutable identities in the 5.7 receipt with those in the 4.16, 3.19 and 5.8 handoffs. A matching component name alone proves nothing about physical isolation.
- Decision: 2026-12-26 — Formally held on the board (`status: draft`, `refined: false`, blocked on external owner decisions) after verifying `references/Hexalith.Platform` at `a286ea84`: the December 15 approval package (`c9f4c462...`) and successor attempt draft (`87c190e1...`) remain unchanged and `BLOCKED_NOT_FOR_EXECUTION` (`executionAuthorized: false`), `PlatformPhaseBState.cs` still scopes `operational-state` to Admin with `AdminServer:StateStoreName`, and Platform Stage 1 (`Story 4.14` staging foundation / `Story 4.34` Keycloak inventory) remains held. Story 5.7's EARS requirements and verification contract are complete; re-enter refinement to approve `refined: true` once Platform, Lifecycle, Security, DBA, and Cluster Administrator settle the six decision blocks above.
- `G-APPEND` remains `FAIL/BLOCKED`. Do not claim production promotion or authorize migration or traffic from this ticket.
