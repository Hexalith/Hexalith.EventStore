---
title: Serve tenant stream activity through invocation-only Admin
type: feature
ticket: 18
created: '2026-12-18'
status: built
baseline_revision: 'bf2b580c7bbd6160c5b1778e65257e6a02ecd98c'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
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

- [x] `src/Hexalith.EventStore.Admin.Abstractions/Models/Streams/` and `src/Hexalith.EventStore/Controllers/` — add page DTO and protected owner read. Apply local IRbacValidator per candidate. Deny unavailable resource decisions. Protect ordinal keyset and expiry with Client/Queries/QueryCursorCodec and QueryCursorScope.
- [x] `src/Hexalith.EventStore.Admin.Server.Host/{Program.cs,appsettings.json}` — remove default binding. Select profile before Dapr, catalog and MVC registration. Map activity with a fixed local sidecar client, no redirects or retries. Select compatibility explicitly in `src/Hexalith.EventStore.Aspire/HexalithEventStoreExtensions.cs` and legacy factories.
- [x] `src/Hexalith.EventStore/Extensions/ServiceCollectionExtensions.cs`, `src/Hexalith.EventStore.ServiceDefaults/{Authentication,Extensions.cs}` and Admin host — register constrained workload policy, capture existing ready results, fail closed on missing or stale observations and register ready-tagged Admin check.
- [x] `tests/Hexalith.EventStore.{Admin.Server.Host,Server,ServiceDefaults}.Tests/` — exercise matrix, forged headers, conflicting credentials, direct owner denials, cursor replay and hostile rows. Create the review-only state removal and two-GET delta, then test invalid grants in `docs/architecture/candidates/eventstore-admin-activity.yaml`.
- [x] `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/` — extend StreamActivityLiveSidecarTests coverage through both hosts with two seeded tenants and case-distinct streams. Compare stored bytes and effects across success, denial and outage.

**Acceptance Criteria**

- R8 — WHEN forwarding, Admin shall discard routing, scope override and Dapr control headers.
- R8 — WHEN returning activity, Admin shall enforce 128 KiB and no-store.
- R8 — IF a call fails, Admin shall return sanitized details with correlation ID.
- R8 — WHEN queried, neither app shall write, repair, refresh, admit, sign, audit or schedule jobs.
- R6 — WHEN verified, the builder shall deliver the state removal and invocation delta with evidence to 5.8 and 5.7.

## Implementation Notes

`AdminServer:Profile` defaults to `InvocationOnly`. Local AppHost and legacy factories explicitly select `Compatibility`. Invocation uses the injected local HTTP port and API token, a fixed EventStore target and fresh request headers. Both hosts require the validated `hexalith-eventstore` human audience, the role, the exact permission and a matching tenant grant. The gateway checks the independent app channel and refuses actor-based RBAC on this path. The protected ordinal cursor expires five minutes after the first page.

The receiver retains only the status and time of its most recent local `/ready` execution. A successful observation expires after 30 seconds. An absent, degraded or unhealthy result is unavailable. Admin sends a separate assertion for `admin:ready` and never runs a state probe.

### Review handoff

The [review delta](../../../../../docs/architecture/candidates/eventstore-admin-activity.yaml) removes Admin state access and adds the two literal GETs under default deny. [5.8](story-runtime-topology-drift-tests-plan.md) owns drift replay against that delta. [5.7](story-accept-production-dapr-parity-on-the-bound-path-c1-profile-plan.md) owns hosted parity, including actual receiver grants, restart and database-session evidence. The local readback below uses both real application hosts, an in-process app-channel bridge and a live Dapr Redis store. The bridge exercised readiness before and after a healthy observation, then read tenant-a and literal all separately. The verified window was byte-identical after the authorized read, the rejected other-tenant read and a stopped-sidecar failure. There were no observed actor calls or state mutations during the read and denial. No deployed grants changed. Phase B remains `BLOCKED_NOT_FOR_EXECUTION`.

## Plan Change Log

## Review Triage Log

Quick review identified two high and five medium findings. All seven have local corrections with no public contract change. No low, false or uncertain findings.

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| Tenant admission | High | Patch | The gateway selects tenant and RBAC validators independently. Checking only ActorRbacValidator allows a lookup under actor-backed tenant policy. |
| Sidecar configuration and header ownership | High | Patch | CreateClient accepts port 3500 without configuration and omits the token. The host sets control headers itself despite AD-18. |
| Channel health | Medium | Patch | IsConfigured ignores the Admin readiness caller when the DaprInternal allowlist is empty. The production host test reproduces this case. |
| GET bodies | Medium | Patch | Framing headers alone miss HTTP/2 body availability. Readiness also lacks a transfer-encoding guard. |
| Continuation size | Medium | Patch | The raw subject duplicates the hashed claims. A valid 512-character identifier consisting of ampersands expands beyond the 4,096-character cursor limit after escaping and protection. |
| Timeout status | Medium | Patch | The upstream status switch maps HTTP 408 to its default 502 response. |
| Persisted evidence | Medium | Patch | GetGenericStateJsonAsync reads Redis directly. The previous effect counters stopped before outage and the tenant denial terminated at Admin. AD-12 requires owner-boundary readback. |

### Corrections verified locally

Both hosts reject requests with bodies. The gateway now checks the local tenant validator and refuses actor-based authorization before state access. The cursor binds the subject through the authority digest. Admin uses an internal ServiceDefaults handler that requires both `DAPR_HTTP_PORT` and `DAPR_API_TOKEN`, replaces headers and issues only the readiness assertion. HTTP 408 maps to 503. Gateway readiness requires `APP_API_TOKEN` even with no other internal callers. The live test compares bytes retrieved through Dapr after each selection, direct owner denial and sidecar restart.

## Design Notes

Use the latest verified producer UTC timestamp across the window for freshness. Preserve canonical identity, ordinal aggregate ID, sequence and activity UTC. Label counts as committed positions. Return unknown retained count, snapshot and lifecycle status. Share admission rules across hosts while validating independently.

## Verification

Run each affected project separately in a disposable Debug workspace with `run-with-temp`. Use `dotnet build "$project" -p:UseHexalithProjectReferences=true` then `dotnet "$assembly" -class "$class"` for focused checks. Require passing matrix, legacy Admin and AppHost parity tests, and persisted readback. Record exact commands and counts here. Closure requires green CI on the exact revision and maintainer approval.

### Local verification on 2026-12-18

Ran the following commands in a disposable `run-with-temp bash` workspace with source references and Debug output. Each affected project built separately. Before and after the change, `aspire start --isolated --non-interactive` started the local AppHost, `aspire describe --non-interactive` showed Admin waiting for dependencies and `aspire stop --non-interactive` stopped the fixture. The tests below verify behavior independently. Hosted qualification, exact-revision CI and maintainer approval remain outstanding.

```bash
export UseHexalithProjectReferences=true MinVerVersionOverride=1.0.0 DOTNET_PROCESSOR_COUNT=6
export HEXALITH_EVENTSTORE_RUN_PERFORMANCE_TESTS=1
build_project() {
    project=tests/Hexalith.EventStore.$1.Tests
    dotnet build "$project" -m:1 -p:UseHexalithProjectReferences=true
}
verify_project() {
    assembly=tests/Hexalith.EventStore.$1.Tests/bin/Debug/net11.0/Hexalith.EventStore.$1.Tests.dll
    shift
    dotnet "$assembly" "$@"
}
build_project Admin.Server.Host
verify_project Admin.Server.Host
build_project Admin.Server
verify_project Admin.Server
build_project ServiceDefaults
verify_project ServiceDefaults
build_project Server
verify_project Server -class Hexalith.EventStore.Server.Tests.Security.AdminActivityReviewTests -class Hexalith.EventStore.Server.Tests.Controllers.AdminActivityTests -class Hexalith.EventStore.Server.Tests.HttpHostSecurityTests
verify_project Server -class Hexalith.EventStore.Server.Tests.HealthChecks.AppChannelTokenReadinessHostTests -class Hexalith.EventStore.Server.Tests.Authentication.DaprInternalAuthenticationHandlerTests
verify_project Server -class Hexalith.EventStore.Server.Tests.DaprComponents.PostgresqlStateStoreTopologyTests -class Hexalith.EventStore.Server.Tests.DaprComponents.CandidateInvocationDeliveryPolicyTests
build_project Server.LiveSidecar
verify_project Server.LiveSidecar -class Hexalith.EventStore.Server.LiveSidecar.Tests.Integration.StreamActivityLiveSidecarTests
build_project AppHost
verify_project AppHost -class Hexalith.EventStore.AppHost.Tests.Configuration.AppHostSidecarArgumentParityTests
```

| Check | Passed | Failed | Skipped |
| --- | ---: | ---: | ---: |
| Admin.Server.Host | 142 | 0 | 0 |
| Admin.Server | 872 | 0 | 13 existing DW2 cases |
| ServiceDefaults | 204 | 0 | 0 |
| Server owner, review delta and HTTP inventory | 44 | 0 | 0 |
| Server channel readiness and internal authentication | 72 | 0 | 0 |
| Server 5.16 and 5.17 candidate regressions | 135 | 0 | 0 |
| Live activity and persisted readback | 5 | 0 | 0 |
| AppHost parity | 3 | 0 | 0 |
