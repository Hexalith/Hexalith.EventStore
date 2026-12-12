---
id: 17
type: story
title: Verify candidate invocation and delivery policies
parent: epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries
covers: [R6, R8, R9, R15]
context:
  - deploy/dapr/accesscontrol.yaml
  - deploy/dapr/accesscontrol.eventstore-admin.yaml
  - deploy/dapr/pubsub-kafka.yaml
  - deploy/dapr/resiliency.yaml
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
after: [5, 6]
refined: true
hitl: false
risk: medium
---

# Verify candidate invocation and delivery policies

## Description

EventStore supplies candidate authorization and health contracts for declared callers and delivery routes. Unresolved owner inputs cannot create grants.

## Requirements

- **R8 — Receiving policy.** WHEN validation parses a candidate invocation policy, it shall require default deny at both receiver and caller-policy levels.
- **R8 — Exact invocation.** WHEN validation evaluates a grant, it shall match the declared receiver, caller, trust domain, namespace, operation path, and verb.
- **R8 — Channel-only routes.** IF a service-invocation grant reaches a subscription callback, framework configuration, subscription discovery, or actor route, THEN validation shall reject it.
- **R9 — Delivery scopes.** WHEN validation evaluates a delivery declaration, it shall match each named publisher and subscriber to its component, topic, and route.
- **R9 — Dead-letter scope.** WHEN validation evaluates dead-letter delivery, it shall require a separately defined authorization scope.
- **R9 — Missing input.** IF a grant depends on an unresolved input, example topic, development-only grant, wildcard, or default-open omission, THEN validation shall reject it.
- **R15 — App health.** WHEN validation evaluates declared workload health, it shall require the bound `/alive` contract without adding anonymous operational routes.
- **R15 — Invocation and broker resiliency.** IF a declared application or broker target has a missing, duplicate, or unused policy binding, THEN validation shall reject it.
- **R6 — Topology drift.** WHEN validation rejects a candidate, it shall report the affected resource and field without exposing secret values.

## Invariants & Boundaries

- Use only approved caller and operation declarations. Keep unresolved Admin UI grants denied. Exercise the positive exact operation and denied peer, path, and verb cases independently.
- Do not modify application route policies (5.14), the state-store contract (5.16), or deployment credentials and OpenBao custody (7.6).
- Own only invocation and broker resiliency fixtures. Do not edit shared deployable configuration in this candidate slice.
- Candidate service-invocation ACL checks do not prove AD-28 per-actor-type enforcement or replace application credentials. Platform supplies the resolved profile and live evidence for 5.7.

## Verification

| Case | Input | Expected result | Check |
| --- | --- | --- | --- |
| Approved path | Known receiver, caller, verb and route | Exact match under default deny | Structured policy test |
| Invocation drift | Wrong caller, scope, path or verb, or a grant covering a channel-only route | Rejected | Independent negative fixtures |
| Delivery and health drift | Unscoped delivery, missing DLQ authorization, unresolved topic, or unknown health or resiliency binding | Rejected with the resource and field | Independent negative fixtures |

Verify: Run focused deterministic candidate-policy tests. Give the candidate contract and its evidence limits to 5.8 and 5.7.

## References

- parent — [Fail-closed boundaries epic](../epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries.md#requirements)
- accepted scope — [Story 5.7 criteria](../../../archive-v6/epics.md#story-57-production-dapr-component-and-acl-parity)
- architecture — [AD-28 App Channel](../../../architecture-eventstore/architecture-eventstore.md#ad-28---dapr-app-endpoints-authenticate-the-app-channel-adopted)
