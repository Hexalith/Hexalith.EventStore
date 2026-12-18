---
title: Serve tenant stream activity through invocation-only Admin
type: feature
ticket: 18
created: '2026-12-18'
status: in-progress
baseline_revision: 'bf2b580c7bbd6160c5b1778e65257e6a02ecd98c'
route: full
route_source: auto
risk: high
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
context:
  - _bmad-output/initiative-eventstore/solution-design-platform-4-17-phase-b-admin-owner-queries.md
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
  - docs/architecture/candidates/eventstore-postgresql-state-stores.yaml
  - docs/architecture/candidates/eventstore-invocation-delivery-policies.yaml
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R6, R8, R9, R15

**Problem** — Admin currently needs state access to list active streams. Its sidecar must boot without database privileges.

**Approach** — Preserve GET `/api/v1/admin/streams/GetRecentlyActiveStreams`. EventStore owns the tenant page and a separate status-only readiness operation.

## Boundaries & Constraints

**Always** — AD-3, AD-9, AD-16, AD-27, AD-28 and AD-36 apply. Under default deny, grant only `eventstore-admin` → `eventstore` in `eventstore-review` / `eventstore-review.invalid` the two GETs below. Verify the app channel independently.

**Never** — No global reads, UI, actor calls, other adapters, producer changes or live qualification. Preserve 5.16/5.17. Drift replay belongs to 5.8 and hosted parity to 5.7. Phase B remains `BLOCKED_NOT_FOR_EXECUTION`.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|---|
| R6 | InvocationOnly | No state or DB | Activity and probes only | Either AdminServer key StateStoreName or EventStoreDaprHttpEndpoint present, even empty, fails startup |
| R8 | Both hosts | Trusted EventStore-audience AD-10 human bearer | Require ReadOnly or higher and `admin:streams:activity:read` | Invalid credentials 401, denied authority 403, zero downstream work |
| R9 | Explicit tenant | Mixed case, literal all, global Admin | Require one canonical tenant and matching grant even for globals | Missing, repeated, conflicting, malformed or system returns 400 |
| R6, R9 | GET /internal/admin/v1/streams/activity | tenantId, optional domain, count and continuationToken | Filter tenant, domain and resource before ordering, totals and paging. Recheck rows before serialization | Invalid or expired five-minute caller, authority, query, tenant or filter binding returns 400 before lookup |
| R6 | Verified window | ≤1,000 entries, 50 default, 100 max | Partial coverage, UTC observation, current through 5 min, stale with age through 24 h. Available selection may be empty | Missing, unreadable, future or older source and 2 s timeout return 503. Malformed or oversized upstream returns 502 |
| R15 | GET /internal/admin/v1/ready | Only AD-36 eventstore-admin assertion for eventstore, admin:ready, ≤120 s | Existing readiness status, zero probe keys | Missing, denied, unhealthy or 1 s timeout yields Admin 503. /alive stays local |

</frozen-after-approval>

## Code Map

- `src/Hexalith.EventStore.Admin.Server/Configuration/ServiceCollectionExtensions.cs` couples authorization to state services. Legacy activity defaults to 1,000.
- `src/Hexalith.EventStore/Commands/DaprStreamActivityTracker.cs` writes `StreamActivityIndexKeys.VerifiedRecent` in `CommandStatusOptions.StateStoreName`. Gateway links this tree.
- `src/Hexalith.EventStore.ServiceDefaults/Authentication/` supplies HumanClaimsNormalization, HumanAdminPolicyRequirement, JWT and workload policies. Endpoint inventory requires one scheme. Use DaprAppChannelTokenValidator separately.

## Tasks & Acceptance

**Execution**

- [ ] `src/Hexalith.EventStore.Admin.Abstractions/Models/Streams/` and `src/Hexalith.EventStore/Controllers/` — add page DTO and protected owner read. Apply local IRbacValidator per candidate. Deny unavailable resource decisions. Protect ordinal keyset and expiry with Client/Queries/QueryCursorCodec and QueryCursorScope.
- [ ] `src/Hexalith.EventStore.Admin.Server.Host/{Program.cs,appsettings.json}` — remove default binding. Select profile before Dapr, catalog and MVC registration. Map activity with a fixed local sidecar client, no redirects or retries. Select compatibility explicitly in `src/Hexalith.EventStore.Aspire/HexalithEventStoreExtensions.cs` and legacy factories.
- [ ] `src/Hexalith.EventStore/Extensions/ServiceCollectionExtensions.cs`, `src/Hexalith.EventStore.ServiceDefaults/{Authentication,Extensions.cs}` and Admin host — register constrained workload policy, capture existing ready results, fail closed on missing or stale observations and register ready-tagged Admin check.
- [ ] `tests/Hexalith.EventStore.{Admin.Server.Host,Server,ServiceDefaults}.Tests/` — exercise matrix, forged headers, conflicting credentials, direct owner denials, cursor replay and hostile rows. Create the review-only state removal and two-GET delta, then test invalid grants in `docs/architecture/candidates/eventstore-admin-activity.yaml`.
- [ ] `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/` — extend StreamActivityLiveSidecarTests coverage through both hosts with two seeded tenants and case-distinct streams. Compare stored bytes and effects across success, denial and outage.

**Acceptance Criteria**

- R8 — WHEN forwarding, Admin shall discard routing, scope override and Dapr control headers.
- R8 — WHEN returning activity, Admin shall enforce 128 KiB and no-store.
- R8 — IF a call fails, Admin shall return sanitized details with correlation ID.
- R8 — WHEN queried, neither app shall write, repair, refresh, admit, sign, audit or schedule jobs.
- R6 — WHEN verified, the builder shall deliver the state removal and invocation delta with evidence to 5.8 and 5.7.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

Use the latest verified producer UTC timestamp across the window for freshness. Preserve canonical identity, ordinal aggregate ID, sequence and activity UTC. Label counts as committed positions. Return unknown retained count, snapshot and lifecycle status. Share admission rules across hosts while validating independently.

## Verification

Run each affected project separately in a disposable Debug workspace with `run-with-temp`. Use `dotnet build "$project" -p:UseHexalithProjectReferences=true` then `dotnet "$assembly" -class "$class"` for focused checks. Require passing matrix, legacy Admin and AppHost parity tests, and persisted readback. Record exact commands and counts here. Closure requires green CI on the exact revision and maintainer approval.
