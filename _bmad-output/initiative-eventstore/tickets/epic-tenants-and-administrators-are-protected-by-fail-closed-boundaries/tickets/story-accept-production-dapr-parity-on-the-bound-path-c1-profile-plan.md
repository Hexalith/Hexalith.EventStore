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

- `docs/architecture/candidates/eventstore-postgresql-state-stores.yaml` and `docs/architecture/candidates/eventstore-invocation-delivery-policies.yaml` hold the accepted 5.16/5.17 declarations. 5.5 supplies the application boundary and 5.6 supplies local AppHost bindings.
- `tools/validate-dapr-phase-b-rehearsal.py` validates Platform 4.17 receipt structure and technical results against the historical Phase A v2 lock. Compare its pins to the owner-selected lock before using it.
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Actors/AppendWriteOncePathC1PostgresqlLiveSidecarTests.cs` and `IdempotencyAdmissionOq8PostgresqlTests.cs` supply existing application assertions. `tests/Hexalith.EventStore.AppHost.Tests/TopologyDrift/` supplies 5.8 comparison and evidence patterns.

## Tasks & Acceptance

- [ ] Reconcile the architecture spine, exception register and 3.17 inventory listed in `context`, along with the frozen 4.16 plan, with the bound design after the owning teams agree.
- [ ] Use the approved successor 5.16/5.17 reconciliation and 3.18 package-only contract to compare Platform's shared model, rendered topology and same-attempt sidecar observations. Preserve the closed records and historical render. Update affected declarations, tests and operator documentation together for any approved binding change.
- [ ] Collect the separately authorized Admin qualification, scoped owner-read evidence and cold/restart/runtime observations listed in the [5.7 handoff](story-accept-production-dapr-parity-on-the-bound-path-c1-profile.md#platform-417-phase-b-handoff). Bind the Admin companion evidence without adding receipt keys.
- [ ] Validate the signed-off 4.17 receipt with `tools/validate-dapr-phase-b-rehearsal.py`. Require the selected 3.21 lock, run-owned endpoints, rendered digests, loaded identities and passing Kubernetes and broker vectors.
- [ ] Use the existing Path C1 and OQ8 test seams for application verification and retain owning-actor results from the authorized bound rehearsal. Bind DB safeguards, custody, migration, supported writers and restore to the same profile.
- [ ] Record one receipt with immutable identities, observations, outcomes and exclusions. Cross-check the 4.16, 3.19 and 5.8 handoffs. Record exact-commit CI and maintainer acceptance before closure.

## Open Questions

Planning is blocked on owner deliverables. Resume the draft when the inputs below are available for inspection.

- **Platform + Lifecycle + Security** must supply the exact SDK/runtime/component, PostgreSQL image/schema, guard and verifier digests, proof encoding/vectors/validity, issuer isolation, grants, OpenBao and OIDC bindings, and restore semantics. The approved design leaves these choices open.
- **EventStore, Security, Composition and the named workload/custody owners** must supply the exact decisions and approvals listed in the [5.7 handoff](story-accept-production-dapr-parity-on-the-bound-path-c1-profile.md#decisions-still-required).
- **Cluster Administrator and authorized Platform owner** must sign off on the same frozen attempt payload and scope before rehearsal. In the successor draft, Phase B remains `BLOCKED_NOT_FOR_EXECUTION` and both decision references are unset. [Phase B approval package](https://github.com/Hexalith/Hexalith.Platform/blob/a7158869bb3e56b907000b5395cb644df4453a05/docs/implementation/story-4-17-phase-b-approval-package.md#owner-decisions-and-signature-order)
- **Platform qualification and restore** must supply the passing 4.17 Phase B receipt, AC3/AC7/AC10 observations, guarded migration and passing 7.22 isolated restore evidence. Match the rehearsal and restore to the signed attempt and the same approved profile digest. Link the separately authorized AC10 controls to that profile. The restore record must identify the approved isolated target, backup consistency point, completion-fence reconciliation and new restore epoch. [Same-profile rehearsal and restore requirements](https://github.com/Hexalith/Hexalith.Platform/blob/a7158869bb3e56b907000b5395cb644df4453a05/docs/implementation/story-4-17-phase-b-approval-package.md#same-profile-rehearsal-restore-and-evidence)

## Implementation Notes

## Plan Change Log

- 2026-12-16 — Aligned the draft with Platform's December 15 composition selection and the 5.7 owner evidence gates.

## Review Triage Log

## Verification

Planning inspection on EventStore `4185df4de65c048508501268cdf72fc3368fc698` and Platform gitlink `b96d43b0ae1690e60dd00cb14214ff9964e27a69` found accepted candidate plans for 5.16/5.17 and a 5.8 record that reports hosted parity as `Unproven`.

- `run-with-temp python3 -B -m unittest discover -s tools/tests -p test_dapr_phase_b_rehearsal.py` passed 10 tests.
- `python3 -B tools/validate-dapr-phase-b-rehearsal.py references/Hexalith.Platform/docs/implementation/story-4-17-phase-b-attempt-manifest.draft.json` exited 2. It rejected the draft's `documentType` under the closed receipt schema and reported `integrity: FAIL` and `technicalQualification: UNEVALUATED`.

The same-profile runtime, persisted verification and exact-commit approval gates are pending. `G-APPEND` remains `FAIL/BLOCKED`.

On 2026-12-15, the same offline unit-test command passed 10 tests on EventStore `a427b0a5af56e9c3f930edf0c000ead43ed33596`. The same draft-input command exited 2 with `documentType: unknown key is forbidden in closed schema`, `integrity: FAIL` and `technicalQualification: UNEVALUATED`. The draft at Platform `aff39bef5ae5c3834bb93f4ffe0eddccc6457bae` has SHA-256 `bc6994fe8a2a2936d730a4e2ec79f724a9debedc2347405ff58a2a09e1bb83e5`. It provides no passing rehearsal or restore result.
