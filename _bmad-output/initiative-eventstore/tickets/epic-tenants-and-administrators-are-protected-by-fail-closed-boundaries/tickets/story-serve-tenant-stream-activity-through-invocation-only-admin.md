---
id: 18
type: story
title: Serve tenant stream activity through invocation-only Admin
parent: epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries
covers: [R6, R8, R9, R15]
context:
  - _bmad-output/initiative-eventstore/solution-design-platform-4-17-phase-b-admin-owner-queries.md
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
  - docs/architecture/candidates/eventstore-postgresql-state-stores.yaml
  - docs/architecture/candidates/eventstore-invocation-delivery-policies.yaml
after: [16, 17]
refined: false
hitl: false
risk: high
---

# Serve tenant stream activity through invocation-only Admin

## Description

An authorized human can read recent stream activity for one tenant through the existing Admin Server API while Admin boots and operates without a state store. EventStore owns the bounded activity read and supplies a separate readiness operation.

## Approved decisions

The requester approved the EventStore and Security recommendation for the 5.18 fixture. Phase B remains `BLOCKED_NOT_FOR_EXECUTION`.

- **EventStore** — Keep the existing Admin activity API and read the bounded index via `GET /internal/admin/v1/streams/activity` on `eventstore`. Return canonical stream identity, last observed sequence and UTC activity, and attributable event count, snapshot and stream status. Represent unknown values explicitly. Include the UTC observation, source status, age when stale, partial coverage and tenant-filtered paging metadata. For the fixture, verify 50 rows by default, 100 maximum, a 1,000-entry index cap, a 128 KiB response cap and a two-second invocation deadline. Use a trusted source observation to verify the proposed freshness limits of five minutes for current data and 24 hours for stale data. An available source can return an empty page. Missing or unreadable data and timeouts return `503`. A malformed owner response returns `502`.
- **Security** — Permit only the two literal GETs from `eventstore-admin` to `eventstore` under default deny in the `eventstore-review` namespace and `eventstore-review.invalid` trust domain for the fixture. Verify the AD-28 app channel independently at the receiver. For activity, prefer a trusted-issuer AD-10 bearer for the EventStore audience when the login flow supports it and Admin can independently authenticate the request. Otherwise use approved issuer-backed AD-29 delegation. Both apps require a verified human, Admin ReadOnly or higher, `admin:streams:activity:read` and authority for one explicit canonical tenant. Apply effective domain and resource restrictions before sorting, counting or paging. Recheck each row before serialization and bind the five-minute continuation to caller authority, query, tenant and filters. Strip inbound routing, scope-override and Dapr control headers. Return `Cache-Control: no-store` and sanitized errors with a correlation ID. Invalid input returns `400`, absent or invalid credentials return `401`, and denied authority returns `403`.
- **Readiness** — Probe `GET /internal/admin/v1/ready` with a one-second deadline and an AD-36 assertion for `eventstore-admin`, audience `eventstore`, operation `admin:ready` and a maximum 120-second lifetime. The owner returns status only from existing readiness observations and touches zero probe keys. A missing, denied, unhealthy or timed-out dependency makes Admin return `503`. `/alive` reports local liveness. Verify the tenant read independently.
- **7.23 prerequisite** — Start 5.18 after 7.23 delivers case-sensitive aggregate identity and attributable committed activity observations. The current producer can merge case-distinct streams and reset the reported sequence on eviction and re-entry. Use only a verified index generation. If a cold start is selected, report unavailable until the producer has populated that generation. The 1,000-entry window may provide partial coverage.

## Requirements

- **R6 — Explicit profile.** WHEN invocation-only mode starts, Admin shall load only the dependencies declared for that mode.
- **R6 — Legacy configuration.** IF invocation-only mode receives either legacy state or raw sidecar setting, THEN Admin shall reject startup.
- **R6 — Finite operation.** WHEN Admin requests tenant activity, it shall invoke only the declared activity GET through its configured local sidecar.
- **R8 — Human admission.** WHEN Admin receives an activity request, it shall require a verified human with Admin ReadOnly authority or higher.
- **R8 — Receiver admission.** WHEN EventStore receives an activity invocation, it shall independently verify the app channel, delegated human credential and operation permission before lookup.
- **R8 — Sidecar grant.** WHEN its sidecar receives an Admin invocation, EventStore shall admit only the declared caller identity, literal path and GET under default deny.
- **R8 — Forged headers.** IF inbound routing, scope override or Dapr control headers are present, THEN Admin shall discard them before forwarding.
- **R9 — Explicit tenant.** WHEN either application admits an activity request, it shall authorize exactly one explicit canonical tenant before lookup.
- **R9 — Owner filtering.** WHEN EventStore queries the activity index, it shall apply authorized tenant, domain and resource restrictions before sorting, counting or paging.
- **R9 — Row ownership.** IF an activity row fails the authorized scope check, THEN EventStore shall withhold it before serialization.
- **R9 — Cursor scope.** IF a continuation is supplied, THEN EventStore shall validate it against caller authority, query, tenant and filters before reading.
- **R6 — Bounded activity.** WHEN EventStore reads the activity index, it shall enforce the approved page limits and the 1,000-entry index bound.
- **R6 — Provenance.** WHEN EventStore returns activity, it shall report UTC observation time, source status and bounded coverage.
- **R6 — Honest empty result.** IF the source is missing or unreadable, THEN EventStore shall report unavailability.
- **R6 — Stale result.** IF the source is stale, THEN EventStore shall report any approved prior observation with its age.
- **R8 — Protected response.** WHEN Admin returns activity, it shall disable shared caching of the result.
- **R8 — Safe failure.** IF invocation fails, THEN Admin shall return the approved sanitized failure and correlation ID.
- **R8 — No query side effects.** WHEN either application processes the query, it shall perform zero protected writes or job effects.
- **R15 — Liveness.** WHEN probed on `/alive`, Admin shall return support-safe local process liveness independently of owner availability.
- **R15 — Readiness.** WHEN Admin checks readiness, it shall invoke the declared readiness GET with an operation-bound AD-36 workload assertion.
- **R15 — Unhealthy dependency.** IF the declared readiness dependency is missing, denied, unhealthy or times out, THEN Admin shall report HTTP 503.
- **R6 — Candidate handoff.** WHEN slice verification passes, the builder shall deliver the successor declaration delta and test evidence to 5.8 and 5.7.

## Invariants & Boundaries

- AD-3 owner reads, AD-9 declared/rendered/loaded parity, AD-16 support-safe probes, AD-27 canonical tenant, AD-28 independent channel authentication and AD-36 workload identity.
- Existing Admin entry point `GET /api/v1/admin/streams/GetRecentlyActiveStreams`. The two proposed receiver operations are literal `GET /internal/admin/v1/streams/activity` and `GET /internal/admin/v1/ready` on `eventstore`. Their exact caller and credential policy is subject to the owner decision below. Interactive calls use the approved receiver-audience AD-10 bearer or AD-29 delegation. The readiness call uses workload identity alone, returns status only and touches no probe key.
- Invocation-only mode forbids `AdminServer:StateStoreName`, including implicit defaults, and `AdminServer:EventStoreDaprHttpEndpoint`. The profile omits state clients and bindings, DB grants and credentials, Admin state probes and resiliency targets, raw actor reads, local collectors and mutation services. Existing local compatibility requires explicit selection outside this profile.
- Tenant scope only, including for global administrators. A tenant named `all` is ordinary and never selects the legacy global scope. Platform-wide activity, other query surfaces, UI changes, actor methods, Tenants and Operations adapters, live qualification and Phase B execution are outside this ticket.
- Reuse the existing owner activity index. Return the approved stream identity, last observed sequence and activity UTC, attributable count/snapshot/status fields, source observation and bounded page metadata. Label partial coverage and unknown values. Keep canonical aggregate identity intact and leave producer correction to 7.23.

## Verification

| Case / trace | Input or condition | Expected observation |
| --- | --- | --- |
| Tenant read — R6/R8/R9 | Seed two tenants including literal `all`. Request each tenant separately with an authorized receiver-audience human credential and bounded filters. | Each page, count and continuation is scoped to its tenant. Mixed-case authorized tenant normalizes. Attributable owner reads match persisted seeded data. |
| Scope and credentials — R8/R9 | Exercise no credential, wrong audience/app channel/role/tenant, missing/duplicate/conflicting/malformed/reserved tenant, role alone, invalid cursor or an out-of-scope returned row. | Invalid inputs return 400, invalid credentials return 401 and denied roles or scopes return 403 under the approved contract. Request denials do zero downstream work. Serialization withholds rows that fail ownership. |
| Finite route — R6/R8 | Supply routing/control headers and assert the emitted caller, path and verb. Check an undeclared method or route against the receiver policy. | Only the configured literal GET is invoked. No caller-supplied route or credential is applied. Denied operations have zero persisted effects. |
| Index evidence — R6 | Compare an available empty selection, stale generation, truncation, missing index, malformed result, timeout and unknown snapshot/count. | Empty success occurs only for available data. Stale data carries its age. Partial coverage is explicit. Unavailable or timed-out source returns 503 and malformed upstream response returns 502. Available fields are bounded and protected responses are non-shared. |
| Startup and probes — R6/R15 | Boot without DB/state access, repeat with each forbidden setting, and deny the owner readiness call. With owner readiness restored, deny a tenant read separately. | Normal startup has no state access or probe. Forbidden settings fail startup. Owner failure makes readiness return 503 while local `/alive` remains healthy. Readiness uses workload identity alone. Ready status grants no tenant authority. |
| Persisted effects — R6/R8 | Compare before and after stored activity and protected effects for lawful, denied and unavailable reads. | The owner reads the seeded index. Reads cause zero mutation, repair, refresh, admission, signing, audit write or job scheduling. |

Verify: Start the invocation-only Admin fixture with only the declared invocation dependencies. Check readiness separately, then read one seeded tenant through the existing Admin API and compare the page and before/after persisted state. Deliver a successor declaration delta and test evidence to 5.8 for drift replay and to 5.7 for hosted coverage. The closed 5.16/5.17 records remain historical inputs.

## References

- parent — [Fail-closed boundaries epic](../epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries.md#requirements)
- design — [Admin owner queries](../../../solution-design-platform-4-17-phase-b-admin-owner-queries.md#caller-tenant-and-response-rules), [Stream activity](../../../solution-design-platform-4-17-phase-b-admin-owner-queries.md#stream-command-and-catalog-reads), [Readiness](../../../solution-design-platform-4-17-phase-b-admin-owner-queries.md#health-without-a-state-binding)
- architecture — [Tenant and app boundaries](../../../architecture-eventstore/architecture-eventstore.md#ad-27---tenant-identity-has-one-canonical-boundary-contract-adopted), [Activity producer boundary](../../../architecture-eventstore/architecture-eventstore.md#ad-29---admin-mutations-preserve-human-and-service-attribution-adopted)
- handoff — [5.7 production parity](story-accept-production-dapr-parity-on-the-bound-path-c1-profile.md#platform-417-phase-b-handoff)

## Notes

- The [7.23 producer handoff](../../epic-operators-can-diagnose-recover-and-administer-honestly/tickets/story-preserve-stream-identity-and-committed-activity-counts-plan.md#518-handoff) satisfied the approved prerequisite before [5.18 acceptance](story-serve-tenant-stream-activity-through-invocation-only-admin-plan.md#acceptance-and-closure-2026-12-18) on 2026-12-18.
- Risk is high because incorrect routing or authorization can expose cross-tenant activity or restore privileged state access.
- High-risk cross-check: Exercise owner app authorization directly with an otherwise permitted sidecar caller and a denied human scope. Verify zero owner lookup before comparing persisted effects.
