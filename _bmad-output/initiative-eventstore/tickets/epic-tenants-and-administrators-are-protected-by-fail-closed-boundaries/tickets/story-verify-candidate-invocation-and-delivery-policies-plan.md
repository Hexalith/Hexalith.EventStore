---
title: 'Verify candidate invocation and delivery policies'
type: feature
ticket: 17
created: '2026-12-08'
status: done
baseline_revision: '0d0706f6328f504be1109eb79a16627e92975a70'
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - deploy/dapr/accesscontrol.yaml
  - deploy/dapr/accesscontrol.eventstore-admin.yaml
  - deploy/dapr/pubsub-kafka.yaml
  - deploy/dapr/resiliency.yaml
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R6, R8, R9, R15.

**Problem:** The local ACLs and legacy Kafka examples contain broad or unresolved inputs that cannot establish candidate parity. Story 5.17 needs deterministic evidence for the policy contract before any hosted rendering or runtime acceptance.

**Approach:** Add a non-Dapr logical declaration and focused structural tests. Bind exact, corroborated relationships to the accepted trust boundary and AppHost model. Exercise the positive delivery shape with isolated synthetic inputs, separate from the grant-free unresolved Kafka topics in the repository candidate.

## Boundaries & Constraints

**Always:** Default deny at both ACL levels. Exact tuple matching grants no application-layer credentials or actor-method authority. Unresolved Admin UI and broker owner inputs confer no permissions. Diagnostics identify the resource and field without echoing input values.

**Never:** Change the Story 5.16 state-store contract, 5.14 application route policies, 7.6 custody, AppHost or deployable configuration. Do not start 5.7, select a Path C1 verifier, deploy a candidate, commit, push or open a PR. Stop after local review.

## I/O & Edge-Case Matrix

| ID | Input / State | Expected behavior | Error handling |
|---|---|---|---|
| R8 | Approved receiver, caller, namespace, trust domain, path and one HTTP verb | Exact policy match | Wrong peer, path, verb or scope independently denied |
| R8 | Callback, framework configuration, discovery or actor route presented as invocation | No grant | Reject exact or broad grant on the operation field |
| R9 | Named publisher and named subscriber of an exact Kafka topic and callback | Match component membership, publish and subscribe scope, and callback route | Reject missing, crossed, duplicate, example, development or unresolved grant |
| R9 | Producer dead-letter publication or dead-letter consumption | Separate scope authorizes the exact dead-letter topic and role without inheriting a live topic grant | Reject omitted or mixed scope |
| R15 | Bound EventStore, Admin Server and Tenants app-health probes | Enabled, exact `/alive` and no new anonymous operational route | Reject missing, duplicate or wrong binding |
| R15 | Invocation and broker policy targets | Exactly the referenced app and inbound/outbound broker policy bindings | Reject missing, swapped, duplicate, orphaned or unused targets and policies |
| R6 | Invalid or potentially secret-bearing declaration | Resource and field diagnostic | No untrusted value or parser exception text |

</frozen-after-approval>

## Code Map

- `module/hexalith.module-manifest.v2.json` declares the gateway's exact Tenants API command/query rules and `pubsub` binding. The integration topic is a logical name, not a resolved runtime topic.
- `src/Hexalith.EventStore.AppHost/DaprComponents/accesscontrol*.yaml` and `tests/Hexalith.EventStore.AppHost.Tests/Configuration/AppHostSidecarArgumentParityTests.cs` identify receiver bindings and `/alive`. Local wildcard and development grants are not authority.
- `src/Hexalith.EventStore.Contracts/Routing/RouteCatalogTechnicalHttpPolicy.cs` and AD-28 identify channels. Accepted 5.5 and current caller/route code constrain Tenants bootstrap and protected domain-service calls.
- `src/Hexalith.EventStore.Server/Events/EventPublisher.cs`, `DeadLetterPublisher.cs` and `docs/architecture/dapr-infrastructure-inventory.yaml` identify producer ownership and distinct drain dead-letter publication. Kafka template subscriber variables and example topics are unresolved.
- `src/Hexalith.EventStore.AppHost/DaprComponents/resiliency.yaml` and `deploy/dapr/resiliency.yaml` share reference names, with different tuning. Use approved deploy policy definitions for the candidate and compare references to both without touching either source.
- `tests/Hexalith.EventStore.Server.Tests/DaprComponents/DaprYamlTestHelper.cs` provides strict single-document parsing with bounded YAML diagnostics. Reuse it without changing Story 5.16.

## Tasks & Acceptance

**Execution:**

- [x] `docs/architecture/candidates/eventstore-invocation-delivery-policies.yaml` — declare the scoped receiver policies, channel separation, Kafka producer role and explicit empty unresolved grants, workload health and invocation/broker-only resiliency. Use review-only identity values, never deployment credentials or environment interpolation.
- [x] `tests/Hexalith.EventStore.Server.Tests/DaprComponents/CandidateInvocationDeliveryPolicyTests.cs` and focused test helpers/fixtures — validate the positive candidate against independently sourced expectations and exercise isolated invalid cases from the matrix. Use a separate, test-only complete Kafka vector for publisher, subscriber, callback and separate dead-letter authorization.
- [x] `tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj` — copy only the 5.17 declaration and trusted comparison inputs for the focused test class. Leave the 5.16 entries unchanged.
- [x] `docs/architecture/candidates/README.md` — document each evidence source, excluded identities, remaining owner inputs and the handoff to 5.8 and 5.7.

**Acceptance Criteria:**

- R6: WHEN Story 5.8 consumes the candidate, it shall find one non-deployable declaration and independently executable tests, with no hosted, loaded-sidecar, actor-type or broker-operation claim.
- R9: WHILE hosted topics, subscribers and dead-letter consumers remain unresolved, the candidate shall grant none of them, even though a separate synthetic test fixture proves their structural rules.
- R15: WHEN comparing resiliency with 5.6 and the archived 5.7 slice, validation shall cover the `eventstore` invocation target and `pubsub` inbound/outbound only, including the unbounded inbound retry policy.

## Implementation Notes

- The candidate uses a closed shape and review-only identity coordinates. EventStore's Kafka producer role has no topic grant. A separately parsed synthetic fixture is the only positive delivery vector. App health does not add an anonymous route, and the invocation matcher grants only transport eligibility.
- For the local review, commit `1da67bf4b02a8247264abceff9168beffe32e40f` landed externally after the captured baseline. Its three 5.7 design and planning changes and the pre-existing Builds checkout difference are not Story 5.17 work. The working change set relative to that commit is scoped to the four tasks above and this plan.

## Plan Change Log

## Review Triage Log

### Quick local review

Verdicts: 0 high, 3 medium, 2 low, 0 false, 0 maybe-false.

| Finding | Verdict | Route | Evidence |
|---|---|---|---|
| Tenants API gateway readiness tuple missing | medium | patch | The default Tenants API health client uses Dapr and calls `GET /ready`. The current AppHost supplies no direct endpoint override, and the legacy deploy ACL lists the exact operation. |
| Tenants bootstrap self-readiness tuple missing | medium | patch | Both bootstrap branches wait for `TenantBootstrapAppReadiness` to complete the exact `GET /alive` self-invocation before submitting. That call is not the receiving sidecar's app-health check. |
| Health source drift needs the existing AppHost model test | low | patch | The Server test validates the declared binding and recognized probe, but cannot observe AppHost options. Record the emitted-args class as the other half of the focused verification and run it without adding source-text coupling. |
| AppHost policy names can be present without definitions | medium | patch | The comparison was reading the names only. A null retry or timeout leaves the target reference present but provides no policy definition. |
| Internal constants lack XML documentation | low | patch | Five constants are internal and newly declared, so the baseline requires XML documentation. |

All five findings are resolved. The candidate now includes only the two corroborated probe tuples in addition to the prior exact grants. Tests vary the probe caller, path and verb independently and reject missing or malformed source policy definitions. The README distinguishes declared health from modeled AppHost health. No findings were deferred.

## Design Notes

The `tenants-api` POST command/query rules are exact in both the manifest and the local receiving ACL. Use only corroborated Tenants bootstrap and protected domain-service methods, not a port of broad local or legacy rules. An empty receiving policy for Admin Server represents the denial of unresolved Admin UI grants. No existing deployment file is a source of approval for a wildcard or example topic.

## Verification

- `run-with-temp bash -ec 'dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj -c Debug -m:1 -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/artifacts" && dotnet "$TMPDIR/artifacts/bin/Hexalith.EventStore.Server.Tests/debug/Hexalith.EventStore.Server.Tests.dll" -class Hexalith.EventStore.Server.Tests.DaprComponents.CandidateInvocationDeliveryPolicyTests -class Hexalith.EventStore.Server.Tests.DaprComponents.PostgresqlStateStoreTopologyTests'` — focused Debug tests and unchanged state-store regression pass.
- The layout-corrected `run-with-temp` AppHost command below — focused Debug model class corroborates enabled `/alive` and the existing sidecar bindings independently.
- `git diff --check` and scoped local review including untracked files — no whitespace defects and no changes to 5.16, deployable configuration or deferred stories. Record exact observed commands and results.

Before the local review fixes, the focused command above exited 0 on the implementation and independent rerun. Debug build succeeded with 0 warnings and 0 errors. xUnit v3 ran 121 tests (88 Story 5.17 and 33 unchanged Story 5.16), with 0 errors, failures, skips or not run. The matrix audit mapped rows to `InvocationMatchesOnlyTheExactTuple`, `ChannelRoutesCannotBecomeInvocationOperations`, `SyntheticDeliveryBindsLiveAndDeadLetterRolesSeparately` and its negative tests, `CandidateFailsClosedOnPolicyDrift`, `ResiliencyMustBindOnlyTheExactInvocationAndBrokerPolicies`, and the bounded-diagnostic tests. All ran in the focused class.

The supplemental 5.6 AppHost model class initially failed only the optional subscriber case (2 passed, 1 failed, 0 skipped, exit 1), because the test looks for a repository source tree five levels above its assembly. The default topology method passed independently (1 passed, 0 failed or skipped, exit 0).

```bash
run-with-temp bash -ec 'dotnet build tests/Hexalith.EventStore.AppHost.Tests/Hexalith.EventStore.AppHost.Tests.csproj -c Debug -m:1 -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/artifacts" && dotnet "$TMPDIR/artifacts/bin/Hexalith.EventStore.AppHost.Tests/debug/Hexalith.EventStore.AppHost.Tests.dll" -class Hexalith.EventStore.AppHost.Tests.Configuration.AppHostSidecarArgumentParityTests'
run-with-temp bash -ec 'dotnet build tests/Hexalith.EventStore.AppHost.Tests/Hexalith.EventStore.AppHost.Tests.csproj -c Debug -m:1 -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/artifacts" && dotnet "$TMPDIR/artifacts/bin/Hexalith.EventStore.AppHost.Tests/debug/Hexalith.EventStore.AppHost.Tests.dll" -method Hexalith.EventStore.AppHost.Tests.Configuration.AppHostSidecarArgumentParityTests.RunMode_DefaultTopology_EmitsExactSidecarCliArgumentsAndIsolatedDirectories'
```

With the expected layout supplied inside the disposable workspace, the whole class passed (3 passed, 0 errors, failures, skips or not run, exit 0). All three supplemental Debug builds had 0 warnings and 0 errors. These are model tests, not live sidecar, broker or production observations.

```bash
run-with-temp bash -ec 'ln -s "$PWD/src" "$TMPDIR/src"
 dotnet build tests/Hexalith.EventStore.AppHost.Tests/Hexalith.EventStore.AppHost.Tests.csproj -c Debug -m:1 -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/workspace/artifacts" && dotnet "$TMPDIR/workspace/artifacts/bin/Hexalith.EventStore.AppHost.Tests/debug/Hexalith.EventStore.AppHost.Tests.dll" -class Hexalith.EventStore.AppHost.Tests.Configuration.AppHostSidecarArgumentParityTests'
```

Final post-review rerun used the Server command and the layout-corrected AppHost command above, in that order. Both Debug builds succeeded with 0 warnings and 0 errors. Server had 132 passed (99 Story 5.17 plus 33 unchanged Story 5.16), and AppHost had 3 passed. Both runs had 0 errors, failures, skips or not run, and the combined command exited 0. `git diff --check`, the untracked-file whitespace check, and the scoped comparison to HEAD passed. No Story 5.16 contract, source, deployable configuration, manifest, or Story 5.7 files were edited by this implementation. No commit, push or PR was created. This is local structural and model evidence only.

### Acceptance & closure (2026-12-14)

- Committed in `cef276b8f` and merged to `main` via `d21541551` (2026-12-12).
- Verified on `main` at `d05f325e690e2a597da658d3c2d6955ee2e1b131` alongside Story 5.16 (`9fd66c6a2`) with green [CI run 49104742669](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/49104742669) and green [Release run 49131289415](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/49131289415).
- Owner accepted and closed Story 5.17 to `done` on 2026-12-14 (candidate-only structural and model scope; drift tests remain in Story 5.8 and production acceptance in Story 5.7).
