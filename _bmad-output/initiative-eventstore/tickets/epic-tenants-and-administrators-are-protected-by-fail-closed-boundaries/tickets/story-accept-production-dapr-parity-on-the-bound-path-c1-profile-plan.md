---
title: "Accept production Dapr parity on the bound Path C1 profile"
type: feature
ticket: 7
created: '2026-12-14'
status: draft
route: full
route_source: auto
risk: high
context:
  - _bmad-output/initiative-eventstore/sprint-change-proposal-2026-12-02-story-4-16-path-c1-enforcement.md
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
  - docs/architecture/dapr-infrastructure-exceptions.yaml
  - docs/architecture/dapr-infrastructure-inventory.yaml
  - _bmad-output/initiative-eventstore/solution-design-story-5-7-path-c1.md
  - _bmad-output/initiative-eventstore/solution-design-platform-4-17-phase-b-admin-owner-queries.md
blocked_at: "2026-12-26"
blocked_reason: "External owner-decision hold: Platform 4.17 Phase B draft (87c190e1) remains BLOCKED_NOT_FOR_EXECUTION, PlatformPhaseBState.cs still grants Admin state access, Platform Stage 1 (4.14/4.34) is held, and all six owner-decision blocks in Story 5.7 remain open."
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R6, R8, R9, R15

Accept production parity when one receipt binds approved declarations, Platform-rendered manifests, loaded sidecars, and fresh persisted outcomes to the same Path C1 profile. A wrong binding can expose another tenant or leave existing history unprotected.

## Boundaries & Constraints

- **Always** apply AD-5, AD-9, AD-10, AD-12, AD-24, AD-26, AD-28, AD-34 and AD-36. Use PostgreSQL and Kafka on self-managed Kubernetes. Keep logical reads through the owning actor and keep provider credentials out of application processes. Record only value-free identities and bounded diagnostics. Admin reports unresolved parity as unknown or degraded.
- **Never** expand channel-only routes into invocation grants, revive the retired projection callback or subscription, or add wildcard or default-open grants. Stories 5.8, 5.9, 5.14, 7.6 and 7.22 retain their assigned drift, operator, route-policy, custody and restore work. Platform owns qualified infrastructure and separately authorized execution. Lifecycle owns issuance. Story 5.7 supplies evidence to 4.16 and 3.19 under their separate closure and publication gates.

## I/O & Edge-Case Matrix

| Trace | Trigger | Required observation |
|---|---|---|
| R6, R15 | WHEN Platform resolves topology | Every workload and environment exclusion has an owner and rationale. Exact workload, app ID, receiver, namespace, environment, runtime image, scopes, components and configuration agree across declared, rendered and loaded inputs. Missing, stale, duplicate, extra, unresolved or default-open bindings fail with source, resource and field. |
| R6, R9 | WHEN Platform provisions actor targets | Each actor store has exclusive resolved host, port, database, table and dedicated metadata table for its app, namespace and environment. Approved prefixes, scopes and secret references agree. Invocation-only workloads receive no state. |
| R6, R9 | WHEN Platform verifies state roles | Lawful DML persists through the owner. Unauthorized principals cannot mutate it. The runtime cannot change safeguards or exercise erasure authority. Admin and its sidecar have zero state bindings, database credentials, roles or sessions at cold start, after fresh-pod replacement and at runtime. |
| R6, R8, R9, R15 | WHEN owners verify invocation-only Admin | Match approved caller, route, credentials, tenant and field contracts. Verify readiness and the first protected read separately. Retain bounded source provenance and show zero protected write or job effects. |
| R8 | WHEN the receiver evaluates service invocation | Only the exact approved caller, receiver, trust domain, namespace, path, verb and action pass. Wrong caller, path, verb, tenant or missing route credentials produce zero protected effects. Peer invocation to subscriptions, `/dapr/subscribe`, `/dapr/config` and actor routes is denied. Protected actor methods require allow-listed asymmetric AD-28 context until independent per-actor-type denial is proved. |
| R8, R9 | WHEN Kafka delivers live or dead-letter events | Only declared publisher, subscriber, tenant/topic and route bindings deliver. Dead-letter authorization is independent. Denied delivery has zero effects. The retired projection subscription stays absent and stale delivery has no freshness effect. Direct works. |
| R6, R15 | WHEN sidecars load health and resiliency | Loaded retry, timeout and breaker targets match the declaration, including placement and scheduler bindings. Orphaned, misspelled or unused bindings fail. `/alive` answers without revealing operational data or expanding anonymous access. |
| R6, R9 | WHEN Platform initializes existing history or restores | Guarded initialization preserves bytes and identities atomically. Unguarded and mixed writers cannot commit or return by downgrade. Actor revisions, erasure completion, operational state and scheduler state recover at the 7.22 boundary. Fresh multi-host OQ8 and logical reads pass. |
| R6, R9 | WHEN Platform supplies AC3, AC7 and AC10 observations | Lawful append and erasure, including restart/resume, persist through the owning actor. Refusals leave no partial writes or unauthorized erasure. Each independent control detects its missing barrier while the lawful case passes. |

</frozen-after-approval>

## Code Map

- `docs/architecture/candidates/` holds the closed 5.16 state and 5.17 policy declarations. Preserve them, their fixtures and Platform's synthetic render. The 5.18 `eventstore-admin-activity.yaml` delta covers only activity and readiness. Its review namespace and trust domain cannot identify a hosted deployment.
- `references/Hexalith.Platform/src/Hexalith.Platform.Composition/PlatformPhaseBState.cs` still scopes the operational store to Admin and sets `AdminServer:StateStoreName`. Platform owns that correction. Compare its successor against `module/hexalith.module-manifest.v2.json` and the approved workloads.
- `tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/` supplies `ProjectPlatformDescriptor`, `TopologyDriftComparer.Compare` and `BuildAndSanitize`. Keep 5.8's existing candidate projection separate from observed runtime.
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/` supplies the application assertions below. The local bridge, disposable trigger and primed readiness provide no hosted proof.

## Tasks & Acceptance

- [ ] Reconcile the architecture and exception register in `context` with the [4.16 contract](../../epic-operators-can-trust-command-and-event-integrity/tickets/story-append-write-once-conformance-through-enforced-envelope-plan.md). In `docs/architecture/dapr-infrastructure-inventory.yaml`, resolve the stale shared-store description under `rt-domainservice-reminder-actor`, the Admin fallback and `oob-admin-*` entries against the approved bindings.
- [ ] Add the hosted successor and field-level reconciliation in `docs/architecture/candidates/`. Record owner, rationale and exact scopes for each workload or exclusion. Update declarations, tests and operator guidance together. Verify package-only compatibility using the 3.18 checks including `scripts/validate-consumer-package-references.py`.
- [ ] In `tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/`, compare approved declarations, Platform model, structured renders and loaded observations. Test each matrix mismatch independently, including restored Admin state access, merged scopes, undeclared peer grants, missing DLQ authorization and stale identities.
- [ ] Reuse `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/StreamActivityLiveSidecarTests.cs` for persisted readback. Verify all admitted reads and denials against seeded records through cold start, fresh pods and runtime, including scheduled retention and separate policy and HTTPEndpoint restarts. Bind independent qualification and rehearsal attempts in the [Admin companion index](https://github.com/Hexalith/Hexalith.Platform/blob/13a2e41f96b3c6f400eb741b8b83d4ccfbff7ab8/docs/implementation/story-4-17-phase-b-admin-evidence-index.draft.md).
- [ ] After authorization, use `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Actors/AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs` and `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Actors/IdempotencyAdmissionOq8PostgresqlTests.cs` assertions on Platform's run-owned endpoints. Require fresh owning-actor reads for append, erasure, restart, mixed writers, migration, multi-host failover and isolated restore. Bind independent AC10 controls separately.
- [ ] Run the manifest-pinned `tools/validate-dapr-phase-b-rehearsal.py` against the real closed v1 receipt. Require 9/9 Kubernetes checks and 7/7 broker vectors. Independently match evidence bytes, loaded identities and exclusions to the signed profile across 4.16, 3.19 and 5.8. Record exact-commit CI and maintainer acceptance here before closure.

**R6, R8, R9, R15** — IF a required observation is skipped, unverified or from another profile, THEN acceptance shall remain withheld even when the receipt passes structural validation.

## Open Questions

1. **Profile.** Which immutable Platform, Lifecycle and Security record binds the runtime, PostgreSQL and verifier builds, schema and guard digests, proof encoding, validity, vectors, issuer isolation, grants, OpenBao, OIDC and restore rules? Supply the approved record or keep qualification on hold.
2. **Hosted contract.** Which [owner decisions](story-accept-production-dapr-parity-on-the-bound-path-c1-profile.md#decisions-still-required) approve the workload inventory, Admin routes, fields, credentials, retention and exclusions? Supply dated, attributable decisions or return unresolved coverage to its owners. The two 5.18 operations alone cannot establish full coverage.
3. **Execution.** Where are the accepted Platform 4.14 foundation, 4.15 secrets, 4.16 envelope, separate Admin qualification and both owners' decisions on the same frozen attempt hash and scope? Supply the records or retain `BLOCKED_NOT_FOR_EXECUTION`.
4. **Acceptance.** Where are the matching 4.17 receipt and companion evidence for loaded policies, AC3/7/10, migration, fresh OQ8 and 7.22 restore? Supply the immutable index with the isolated target, consistency point, completion fences and new epoch or keep parity unproven.

## Implementation Notes

## Plan Change Log

- 2026-12-16 — Aligned the draft with Platform's December 15 composition selection and the 5.7 owner evidence gates.

## Review Triage Log

## Verification

2026-12-18 planning check at EventStore `5cf3bf0a8c55a6ea1e9f37ca30603f4448d15125` with local 5.18 edits and Platform `13a2e41f96b3c6f400eb741b8b83d4ccfbff7ab8`. [Stage 1 remains held](https://github.com/Hexalith/Hexalith.Platform/blob/13a2e41f96b3c6f400eb741b8b83d4ccfbff7ab8/_bmad-output/initiative-platform/tickets/epic-publish-retained-releases-and-run-the-isolated-staging-environment/staging-sequence.md#story-414-archive-qualification). The [successor draft](https://github.com/Hexalith/Hexalith.Platform/blob/13a2e41f96b3c6f400eb741b8b83d4ccfbff7ab8/docs/implementation/story-4-17-phase-b-owner-query-attempt-manifest.draft.json) matches the [ticket digest](story-accept-production-dapr-parity-on-the-bound-path-c1-profile.md#platform-417-phase-b-handoff). Its four Admin approvals and both attempt decisions remain unset.

- `run-with-temp python3 -B -m unittest discover -s tools/tests -p test_dapr_phase_b_rehearsal.py` passed 10 tests with zero failures.
- `run-with-temp python3 -B tools/validate-dapr-phase-b-rehearsal.py references/Hexalith.Platform/docs/implementation/story-4-17-phase-b-owner-query-attempt-manifest.draft.json` exited 2 as expected. The closed receipt schema rejects `adminOwnerQueryPlanning`. Integrity failed and technical qualification was unevaluated.
- The lock, Builds publication and CLI match the draft. The local `tools/dapr_phase_b_rehearsal.py` differs. Both source hashes match at the pinned verifier revision `9bea88401c01caa5a0e8a6c84b656eba7a187356`. Its isolated run also rejected the draft with exit 2. Use those pinned bytes for intake unless owners approve a replacement.

Hosted parity remains unproven. `G-APPEND` remains `FAIL/BLOCKED`. No live execution, CI or maintainer acceptance is claimed.
