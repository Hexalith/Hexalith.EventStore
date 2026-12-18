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

- 2026-12-18 — Applied both review decisions and all 12 patches. The invocation-only page now uses `sourceAgeUpperBound` in place of `watermarkUtc` and `sourceAge`. The two hosts must adopt this response together. The compatibility API, producer and the two candidate GET grants are unchanged.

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

Keep the latest verified producer UTC timestamp internal to the owner. It determines source status, including for empty selections. The age bound is five minutes for current data. For stale data use the age since the start of the source UTC hour, capped at 24 hours. This discloses coarse source freshness and status transitions. Exact activity times appear only on authorized rows. Preserve canonical identity, ordinal aggregate ID, sequence and activity UTC. Label counts as committed positions. Return unknown retained count, snapshot and lifecycle status. Share admission rules across hosts while validating independently.

## Verification

### Maintainer review requested

[Commit 4eea72479d8f2a6dc01e16691d20e817ced8960b](https://github.com/Hexalith/Hexalith.EventStore/commit/4eea72479d8f2a6dc01e16691d20e817ced8960b) passed [CI run 50390787625](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/50390787625) on main. The six Debug builds and selections below, including the additional rate-limit classes listed under verification of the 18 corrections, reproduced 1,547 passes, 13 existing skips and zero failures. In a clean clone of that commit, `python3 references/Hexalith.Builds/check.py` passed 21 projects with 21,944 passes, 60 skips and zero failures. The Release build had zero warnings and errors. The documentation check flagged the existing root README length. Maintainer approval is pending. Phase B remains `BLOCKED_NOT_FOR_EXECUTION`.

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

## Code Review

### 2026-12-18

**Code review complete.** 2 `decision-needed`, 12 `patch`, 0 `defer`, 12 rejected.

**Keep Story 5.18 open.** Reviewed `4f9ac872f..8a21b04da` (8 commits, 43 files) at `8a21b04da9ce15d344888b042569e4bcc0d9301f`. Locations below refer to that revision. The four independent reviews covered intent, implementation, edge cases and verification.

- [x] [Review][Decision] **High** — Source watermark exposes hidden activity. The owner copies the newest row time before filtering and returns it even when no row is authorized. The plan selects a window-wide clock, so the owner must resolve whether exact hidden event times may be disclosed under tenant isolation. [src/Hexalith.EventStore/Controllers/AdminActivityController.cs:157-162, src/Hexalith.EventStore/Controllers/AdminActivityController.cs:157-180]
  1. Report independent, scope-safe generation metadata and keep the raw maximum private.
  2. Obtain explicit owner approval for the exact global event time as tenant-visible provenance.
  - **Recommendation** — Prefer independent generation metadata. An empty tenant selection should not identify the exact time of another tenant’s last commit.
- [x] [Review][Decision] **Medium** — Unsupported authorization can report ready. A gateway configured with either supported actor validator can serve a fresh healthy observation but every authorized activity read is guaranteed to return 503. The existing gateway checks do not cover that configuration. [src/Hexalith.EventStore/Controllers/AdminReadyController.cs:26]
  1. Fail the Admin readiness check for actor-only validation configuration without probing actors.
  2. Define readiness as gateway infrastructure only and explicitly report unsupported configurations in the handoff.
  - **Recommendation** — Prefer an Admin-specific configuration check because the activity route is permanently unavailable with these validators.
- [x] [Review][Patch] **High** — Observe protected effects through the unavailable read and recovery. The final counter sample precedes shutdown. Cover writes to other keys, repairs, refreshes, admissions, signing, audits and jobs in both hosts, including attempts that fail. [tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/StreamActivityLiveSidecarTests.cs:152-162]
- [x] [Review][Patch] **Medium** — Bound index parsing before allocating the entire list. Stop on entry 1,001 and return 503 for invalid state. [src/Hexalith.EventStore/Controllers/AdminActivityController.cs:134-137]
- [x] [Review][Patch] **Medium** — Map invalid upstream HTTP framing and premature response termination to sanitized 502 responses. Keep connection failures and deadlines at 503. [src/Hexalith.EventStore.Admin.Server.Host/ActivityInvocation.cs:121-124]
- [x] [Review][Patch] **Medium** — Authenticate readiness with the dedicated scheme before rate limiting and recognize its verified workload partition. With an empty DaprInternal allowlist the current probe shares anonymous quotas and can receive 429. [src/Hexalith.EventStore/Extensions/ServiceCollectionExtensions.cs:104-105]
- [x] [Review][Patch] **Medium** — Reject impossible base64url continuation lengths upstream with 502 before returning an unusable page. [src/Hexalith.EventStore.Admin.Server.Host/ActivityInvocation.cs:138-141]
- [x] [Review][Patch] **Medium** — Test valid JSON padded to exactly 128 KiB and one byte over. The current whitespace case also fails parsing without the buffer cap. [tests/Hexalith.EventStore.Admin.Server.Host.Tests/InvocationOnlyTests.cs:143-144]
- [x] [Review][Patch] **Medium** — Test the production transport against a loopback redirect with Location and assert zero follow-up requests. The current substitute bypasses SocketsHttpHandler. [tests/Hexalith.EventStore.Admin.Server.Host.Tests/InvocationOnlyTests.cs:141]
- [x] [Review][Patch] **Medium** — Follow a count=1 continuation through both hosts. Check case-distinct rows, scoped totals and the final null cursor. [tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Integration/StreamActivityLiveSidecarTests.cs:119-149]
- [x] [Review][Patch] **Medium** — Verify newest-first ordering across pages with unequal timestamps and IDs whose ordinal order conflicts with recency. [tests/Hexalith.EventStore.Server.Tests/Controllers/AdminActivityTests.cs:71-80]
- [x] [Review][Patch] **Medium** — Verify a successor cursor expires at the original five-minute boundary without another state read. [tests/Hexalith.EventStore.Server.Tests/Controllers/AdminActivityTests.cs:89-96]
- [x] [Review][Patch] **Medium** — Record an unhealthy observation while the previous healthy result is still fresh and verify immediate 503 without another probe. [tests/Hexalith.EventStore.Server.Tests/Controllers/AdminActivityTests.cs:281-291]
- [x] [Review][Patch] **Low** — Reject trailing null characters in the count input before integer parsing and forwarding. [src/Hexalith.EventStore.ServiceDefaults/Authentication/AdminActivityRequest.cs:59-60]

#### Corrections on the working tree

- **Freshness decision** — Keep the exact maximum private. The producer has no separate generation clock. Use the conservative bound in [Design Notes](#design-notes) and reject inconsistent pages at Admin. The owner still evaluates the five-minute and 24-hour limits at full precision.
- **Readiness decision** — Return 503 for Admin readiness if either validator needs actors, even after a healthy gateway observation. Authenticate the dedicated workload before rate limiting. An anonymous caller cannot consume the verified workload quota. Local liveness and gateway readiness remain independent.
- **Parsing and transport** — Limit parsing of the Dapr buffer to 1,024,002 bytes and 1,000 entries before resource checks. The Dapr client still receives the initial buffer. Validate count and cursor syntax at admission and validate returned cursors before forwarding. Invalid HTTP framing and truncated responses return sanitized 502 errors. Connection failures and deadlines return 503.
- **Regression coverage** — Test genuine redirects over loopback, valid JSON at 128 KiB and one byte over, paging by recency, original cursor expiry, immediate unhealthy observations and two-host traversal with count 1. Observe protected calls through an outage and recovery. The in-process bridge holds app clocks steady to isolate periodic projection scans. Transport deadlines and live Dapr use wall time. Compare persisted bytes through a separate fixture client.

#### Verification after corrections

Used the [Debug commands](#local-verification-on-2026-12-18) and the same project references with the working changes on `5cf3bf0a8`. All six builds finished without warnings or errors. The isolated Aspire fixture started and stopped successfully with `DOTNET_PROCESSOR_COUNT=1`. Admin was waiting for dependencies when inspected. The readiness checks below use the two-host bridge.

| Selection | Passed | Existing skips |
| --- | ---: | ---: |
| Admin.Server.Host | 152 | 0 |
| Admin.Server | 872 | 13 |
| ServiceDefaults | 204 | 0 |
| Server, default full assembly | 10,085 | 25 |
| Live activity and persisted readback | 5 | 0 |
| AppHost sidecar argument parity | 3 | 0 |

**11,321 passed, 38 existing skips, zero failures.** The default Server run left one explicit routing benchmark unrun. The nine focused Server classes passed 265 cases, including `EventStoreRateLimitPartitionTests` and `EventStoreWorkloadRateLimitTests` in addition to the seven classes above. These cases are counted once in the full assembly totals.

In the initial Git archive, `verify_project Server` reported two failures because the compiled revision was empty and `git ls-files` exited 128. Rebuilding with the matching local clone metadata and repeating the entire assembly passed both checks and the deletion test from CI run 3008. `git diff --check` passed.

The verified index was byte-identical after authorized paging, both tenant denials and recovery. The owner attempted one strong read during the outage, returned 503 and read the same index successfully after restart. Call observers recorded no protected operations during activity requests. Only the two Admin readiness probes requested workload assertions. Native counters cover the interval before shutdown.

Keep the story open pending green CI on the closure revision and maintainer approval. Hosted policy and database isolation remain with 5.7 and rendered drift replay with 5.8. Phase B remains `BLOCKED_NOT_FOR_EXECUTION`.

#### Evidence at the reviewed revision

- Repeated the six Debug project builds and the selections under [Verification](#verification) in a disposable copy with the target's pinned project references. The seven Server classes ran together. In total, 1,477 passed, 13 existing Admin.Server cases skipped and none failed. All five live-sidecar tests passed.
- Both hosts require a verified human, the role, the exact operation grant and a matching explicit tenant, including for global administrators. The owner checks the channel independently and filters candidates before sorting, counting and paging. The cursor binds the user, authority, selection and expiry. The remaining disclosure decision concerns the source timestamp and age.
- InvocationOnly rejects both legacy settings and refuses sends without a configured local port and API token. The readiness GET carries its own workload assertion and consults a cached observation, while liveness stays local. The bridge supplies channel credentials and primes readiness with a replacement health check. Actual receiver grants, continuous readiness sampling and database isolation remain hosted evidence for 5.7. The two-GET review delta is input to 5.8. Phase B remains `BLOCKED_NOT_FOR_EXECUTION`.
- Dapr returned identical verified-index bytes for authorized selections, Admin denial, direct owner denial and recovery after the outage. The native attempt sample covers selected actor and state operations before shutdown only.
- [CI run 3008, Stage 3 unit tests](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/50325113678/job/155237859349) exited with code 2. The unchanged deletion test timed out waiting for traversal at [tests/Hexalith.EventStore.Server.Tests/Security/DeletionConsumptionActorTests.cs:641]. The local Debug command `dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.Tests.dll -method Hexalith.EventStore.Server.Tests.Security.DeletionConsumptionActorTests.SuspendedPhysicalReceiptCaptureRetainsReservationAndAllowsTenantProgress` passed all five cases separately. Green CI on the closure revision and maintainer approval remain outstanding.

#### Rejected

- `false` — Unavailable RBAC decisions look like denials. Neither shipped local validator can return TenantUnavailable from the resource check. The actor validator is refused at line 63. Keep this as a future validator contract consideration.
- `false` — Final authorization omits resource policy. The shipped local validator evaluates immutable normalized claims and the immutable row already passed it. Actor decisions are excluded. There is no changing aggregate policy in this profile.
- `false` — Readiness needs an external sampler. The story requires 503 without a fresh observation. It forbids initiating probes through Admin. A running sampler belongs to the hosted topology check under 5.7.
- `false` — Degraded health is treated differently. The plan explicitly marks degraded observations unavailable. The stricter local decision is intentional.
- `false` — Observation time assumes synchronized hosts. The plan explicitly rejects future observations. A tolerance here would change the approved freshness rule.
- `false` — Aspire also selects compatibility for publish. The approved plan explicitly selects compatibility in the existing Aspire fixture. No hosted publication or topology migration is authorized in 5.18.
- `false` — Future not-before is subject to skew. The shared contract allows one minute of skew and the plan requires a maximum lifetime of 120 seconds. That duration is enforced independently. No stricter nbf policy is specified.
- `false` — Independent replica key rings reject continuations. The scoped fixture is a single owner and has no replica routing. Shared cursor keys are a hosted parity concern, not proof of a failure on this fixture.
- `false` — Resource unavailability silently reduces the total. The shipped claims validator cannot produce TenantUnavailable. The other registration is refused before lookup.
- `false` — Invocation-only exists separately from Aspire. The plan deliberately separates the retained Aspire fixture from the new host profile. The story pins the route and introduces a page contract.
- `false` — Receiver enforcement is a declaration. The story assigns loaded grant and database parity to 5.7 and rendered drift replay to 5.8. The review delta matches the scoped handoff and does not claim deployment.
- `false` — Readiness is manually primed. Manual priming tests the required absence and freshness behavior. The fixture is not tasked with running an external periodic monitor.

### 2026-12-18

**Code review complete.** 1 `decision-needed`, 17 `patch`, 0 `defer`, 10 rejected.

**Keep Story 5.18 open.** This second review covered the 44 story files on `5cf3bf0a8` including the working-tree corrections. Four reviewers assessed intent, implementation, edge cases and verification. The plan status and earlier review remain unchanged.

The focused Debug runs passed 53 Admin host, 13 readiness assertion and 37 owner and declaration tests, plus the two-host live Dapr readback test. All 104 passed with zero skips. The readback used the in-process bridge, live Redis and Dapr. Separate disposable checks reproduced the conflicting sequence, tenant quota, throttling, media type and readiness body results below. Loaded grants and database isolation remain with 5.7, drift replay with 5.8. Phase B remains `BLOCKED_NOT_FOR_EXECUTION`.

- [x] [Review][Patch] **Medium** — The requester chose to preserve 429 with sanitized details and a bounded `Retry-After`. Admin returned 502 and lost a 60-second retry interval when the owner returned 429. [src/Hexalith.EventStore.Admin.Server.Host/ActivityInvocation.cs:93-100]
- [x] [Review][Patch] **High** — Reject duplicate persisted properties before materializing a stream. The owner returned 200 and committed position 7 for a row with conflicting sequence values 1 and 7. Fail the read with 503. [src/Hexalith.EventStore/Controllers/AdminActivityController.cs:139-162]
- [x] [Review][Patch] **Medium** — Charge the authorized selection to its canonical tenant and use the same tenant in rejection diagnostics. With one permit per tenant, a read for B returned 200 and the first read for A returned 429 because the limiter used the first sorted grant. [src/Hexalith.EventStore/Extensions/ServiceCollectionExtensions.cs:276-283]
- [x] [Review][Patch] **Medium** — Isolate verified readiness from human subjects and general workloads in the limiter cache keys. The string used for the workload can also be a human subject, causing unrelated requests to consume readiness capacity. [src/Hexalith.EventStore/Extensions/EventStoreRateLimitPartition.cs:99-104]
- [x] [Review][Patch] **Medium** — Compare the JSON media type case-insensitively. A valid page labeled `Application/Json` returned 502. [src/Hexalith.EventStore.Admin.Server.Host/ActivityInvocation.cs:103-106]
- [x] [Review][Patch] **Medium** — Move readiness assertions outside the transport callback and verify timeout cancellation. The health check catches assertion exceptions, so a failed assertion can satisfy a negative case. [tests/Hexalith.EventStore.Admin.Server.Host.Tests/InvocationOnlyTests.cs:256-279]
- [x] [Review][Patch] **Medium** — Exercise framed and streaming GET bodies at the public Admin endpoint and assert 400 with zero sends. Existing tests exercise only the receiver. [tests/Hexalith.EventStore.Admin.Server.Host.Tests/InvocationOnlyTests.cs:44-119]
- [x] [Review][Patch] **Medium** — Order concurrent readiness captures so a delayed healthy sample cannot overwrite a later unhealthy observation. Cover overlapping captures with a controlled clock. [src/Hexalith.EventStore.ServiceDefaults/OwnerReadinessObservation.cs:11-15]
- [x] [Review][Patch] **Medium** — Use the literal `admin:streams:activity:read` in two-host fixtures and verify `query:read` alone is denied before lookup. Current credentials follow the implementation constant. [tests/Hexalith.EventStore.Admin.Server.Host.Tests/InvocationOnlyTests.cs:372, tests/Hexalith.EventStore.Server.Tests/TestUtilities/ActivityOwnerFactory.cs:61-65]
- [x] [Review][Patch] **Medium** — Traverse two authorized domains with identical timestamps and aggregate IDs at count 1. Check ordinal domain order, scoped totals and the final null cursor. [tests/Hexalith.EventStore.Server.Tests/Controllers/AdminActivityTests.cs:75-87]
- [x] [Review][Patch] **Medium** — Exercise the registered readiness scheme with the wrong caller and a 121-second assertion, even with permissive configuration. Check 401 and unchanged probe and read counts. [tests/Hexalith.EventStore.ServiceDefaults.Tests/Authentication/AdminReadyAssertionTests.cs:14-41, tests/Hexalith.EventStore.Server.Tests/Controllers/AdminActivityTests.cs:369-394]
- [x] [Review][Patch] **Medium** — Boot the host with an explicit `InvocationOnly` setting as well as the default. Check the service graph and successful activity route. [tests/Hexalith.EventStore.Admin.Server.Host.Tests/InvocationOnlyTests.cs:340-354]
- [x] [Review][Patch] **Medium** — Test owner 400, 401 and 403 through Admin. Verify one send, preserved status, sanitized details, correlation ID and no-store. [tests/Hexalith.EventStore.Admin.Server.Host.Tests/InvocationOnlyTests.cs:122-169]
- [x] [Review][Patch] **Medium** — Stall a direct owner state read under a longer test deadline. Verify 503 at the two-second limit and zero resource decisions. [tests/Hexalith.EventStore.Server.Tests/Controllers/AdminActivityTests.cs:45-50]
- [x] [Review][Patch] **Medium** — Keep the owner readiness response body empty on rate-limit rejection. The verified 429 included `tenantId`, `consumerId`, `correlationId` and `instance` before the controller ran. [src/Hexalith.EventStore/Extensions/ServiceCollectionExtensions.cs:389-418]
- [x] [Review][Patch] **Low** — Document that totals reflect each live observation. A stream updated ahead of a continuation can require restarting the traversal. [src/Hexalith.EventStore/Controllers/AdminActivityController.cs:224-232]
- [x] [Review][Patch] **Low** — Document the new default profile, explicit tenant, 50/100 page limits, `StreamActivityPage` response and compatibility setting for existing `PagedResult<StreamSummary>` clients. [docs/architecture/candidates/README.md:95-115]
- [x] [Review][Patch] **Low** — Require ASCII digits before parsing the configured sidecar port so a numeric string with a trailing NUL fails closed. [src/Hexalith.EventStore.ServiceDefaults/Authentication/AdminInvocationHandler.cs:25-27]

#### Verification of the 18 corrections

The requester chose sanitized 429 responses and approved all 18 patches. The findings above describe the pre-fix working tree and use its line numbers. Admin now emits a single retry delay in seconds for valid owner delays or dates within 24 hours, following the REST generator’s delay limit. Invalid or excessive values are omitted. Conflicting stored fields now produce 503 before resource decisions. Rate limiting uses the selected tenant and isolates verified readiness. Readiness rejections are bodyless and late healthy observations cannot supersede newer failures.

The isolated AppHost started, reported resources and stopped before the changes. After the changes, all six Debug builds in a disposable workspace succeeded with zero warnings and errors. Using the [verification commands](#local-verification-on-2026-12-18) with performance tests enabled, **1,547 passed, 13 existing skips, zero failures**. Admin.Server.Host passed 168, ServiceDefaults 205, Server 294, live activity 5, Admin.Server 872 and AppHost parity 3. The Server selection added `ActorCallbackRateLimitPartitionTests`, `EventStoreRateLimitPartitionTests`, `ActorCallbackRateLimitPipelineTests`, `CustomHostActorCallbackRateLimitTests`, `EventStoreWorkloadRateLimitTests` and `RateLimitingOptionsTests` to the seven classes above. The live test verified identical stored bytes after paging, denials and outage recovery. `git diff --check` passed. Closure still requires green CI on the exact revision and maintainer approval.

#### Rejected

- `false` — Missing subject. HumanClaimsNormalization.CaptureAsync fails authentication if Subject is null at lines 136–140.
- `low` — Profile changes invalidate continuations. A new display name could force a restart during the five-minute lifetime. Narrowing which signed claims affect a cursor adds a second authority contract for a rare inconvenience.
- `false` — Local validator detection. Only claims and concrete actor validators are registered in the shipped hosts. Neither an unrecognized remote validator nor a decorator is configured.
- `false` — Deadline check precedes reserialization. The approved two seconds bound the service invocation. Local reserialization after receiving and validating the body is outside that invocation.
- `false` — Very short cursor accepted. The contract treats this token as opaque base64url. There is no minimum length or protection format in the Admin contract. The owner alone unprotects before lookup.
- `false` — Loaded receiver rules. The approved scope stops at application verification and the review-only delta. Stories 5.8 and 5.7 explicitly own drift and loaded-policy evidence.
- `false` — AppHost uses compatibility. The approved plan explicitly selects compatibility in Aspire. The invocation fixture is a separate host configuration.
- `false` — Cached readiness primed manually. The readiness contract consumes existing observations only. The test deliberately controls the cached result. Hosted sampling is outside this review.
- `false` — Scope of age signal. The recorded freshness decision accepts the coarse index-wide signal. The change withholds exact unselected event times and tests the within-hour behavior.
- `false` — Scope override handling. The decision requires 400 for conflicting explicit scopes. Rejection prevents forwarding and meets the stated rule.
