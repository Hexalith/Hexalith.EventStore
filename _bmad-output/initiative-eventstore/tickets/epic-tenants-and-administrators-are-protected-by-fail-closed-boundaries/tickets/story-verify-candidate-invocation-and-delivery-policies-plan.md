---
title: 'Verify candidate invocation and delivery policies'
type: feature
ticket: 17
created: '2026-12-08'
status: in-progress
baseline_revision: '0d0706f6328f504be1109eb79a16627e92975a70'
route: full
route_source: auto
risk: medium
review: ''
review_source: ''
lenses_ran: []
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

- [ ] `docs/architecture/candidates/eventstore-invocation-delivery-policies.yaml` — declare the scoped receiver policies, channel separation, Kafka producer role and explicit empty unresolved grants, workload health and invocation/broker-only resiliency. Use review-only identity values, never deployment credentials or environment interpolation.
- [ ] `tests/Hexalith.EventStore.Server.Tests/DaprComponents/CandidateInvocationDeliveryPolicyTests.cs` and focused test helpers/fixtures — validate the positive candidate against independently sourced expectations and exercise isolated invalid cases from the matrix. Use a separate, test-only complete Kafka vector for publisher, subscriber, callback and separate dead-letter authorization.
- [ ] `tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj` — copy only the 5.17 declaration and trusted comparison inputs for the focused test class. Leave the 5.16 entries unchanged.
- [ ] `docs/architecture/candidates/README.md` — document each evidence source, excluded identities, remaining owner inputs and the handoff to 5.8 and 5.7.

**Acceptance Criteria:**

- R6: WHEN Story 5.8 consumes the candidate, it shall find one non-deployable declaration and independently executable tests, with no hosted, loaded-sidecar, actor-type or broker-operation claim.
- R9: WHILE hosted topics, subscribers and dead-letter consumers remain unresolved, the candidate shall grant none of them, even though a separate synthetic test fixture proves their structural rules.
- R15: WHEN comparing resiliency with 5.6 and the archived 5.7 slice, validation shall cover the `eventstore` invocation target and `pubsub` inbound/outbound only, including the unbounded inbound retry policy.

## Implementation Notes

## Plan Change Log

## Review Triage Log

## Design Notes

The `tenants-api` POST command/query rules are exact in both the manifest and the local receiving ACL. Use only corroborated Tenants bootstrap and protected domain-service methods, not a port of broad local or legacy rules. An empty receiving policy for Admin Server represents the denial of unresolved Admin UI grants. No existing deployment file is a source of approval for a wildcard or example topic.

## Verification

- `run-with-temp bash -ec 'dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj -c Debug -m:1 -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/artifacts" && dotnet "$TMPDIR/artifacts/bin/Hexalith.EventStore.Server.Tests/debug/Hexalith.EventStore.Server.Tests.dll" -class Hexalith.EventStore.Server.Tests.DaprComponents.CandidateInvocationDeliveryPolicyTests -class Hexalith.EventStore.Server.Tests.DaprComponents.PostgresqlStateStoreTopologyTests'` — focused Debug tests and unchanged state-store regression pass.
- `git diff --check` and scoped local review including untracked files — no whitespace defects and no changes to 5.16, deployable configuration or deferred stories. Record exact observed commands and results.
