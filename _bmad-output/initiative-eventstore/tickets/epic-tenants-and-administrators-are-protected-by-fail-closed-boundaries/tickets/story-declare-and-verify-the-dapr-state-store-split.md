---
id: 16
type: story
title: Declare and verify the Dapr state-store split
parent: epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries
covers: [R6, R9, R15]
context:
  - module/hexalith.module-manifest.v2.json
  - deploy/dapr/statestore-postgresql.yaml
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
after: [5, 6]
refined: true
hitl: false
risk: medium
---

# Declare and verify the Dapr state-store split

## Description

EventStore supplies a value-free candidate contract for actor and non-actor state-store bindings. Structural tests verify exact scopes without a rendered production profile.

## Requirements

- **R6 — Actor store.** WHEN validation parses the candidate, it shall require `state.postgresql/v1` actor-enabled `statestore` scoped to `eventstore` alone.
- **R6 — Operational store.** WHEN validation parses the candidate, it shall require non-actor `operational-statestore` for exactly the declared EventStore and Admin logical consumers.
- **R9 — Tenants store.** WHEN validation parses the candidate, it shall require a separate non-actor state binding scoped only to `tenants`.
- **R9 — Invocation-only workloads.** IF an invocation-only workload has a state-store binding, THEN validation shall reject the candidate.
- **R6 — Exact bindings.** IF a component identity, actor flag, key prefix, or app scope differs from the declared contract, THEN validation shall reject the candidate.
- **R6 — Binding cardinality.** IF a required binding is missing or duplicated, THEN validation shall reject the candidate.
- **R15 — State resiliency.** IF a state-store resiliency target is missing or orphaned, THEN validation shall reject the candidate.
- **R15 — Diagnostics.** WHEN validation rejects a candidate, it shall report the resource and field without exposing secret values.

## Invariants & Boundaries

- Do not copy Redis provider settings or development-only scopes into the PostgreSQL target.
- The candidate declaration is not deployable. Do not partially rewrite deployable templates. Distinguish legacy examples from acceptance evidence.
- Own only state-store resiliency fixtures. Leave invocation and broker fixtures to 5.17.
- Keep runtime behavior, application credentials, Platform rendering, physical roles, and the Path C1 verifier out of this slice. Story 5.7 consumes the candidate contract.

## Verification

| Case | Input | Expected result | Check |
| --- | --- | --- | --- |
| Valid topology | Candidate with the 5.6 logical split | Exact state bindings and state resiliency targets | Structured YAML test |
| Expanded access | Admin on the actor store, a development-only grant, or state on an invocation-only workload | Rejected at the affected scope | Independent negative fixtures |
| Binding drift | Missing or duplicate scope, wrong component or actor flag, wrong key prefix, or orphaned target | Rejected with the resource and field | Independent negative fixtures |

Verify: Build the Server test project in Debug and run the focused xUnit v3 class. Retain the exact commands and results as candidate-only evidence.

## References

- parent — [Fail-closed boundaries epic](../epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries.md#requirements)
- local topology — [Story 5.6 AppHost parity plan](story-apphost-component-loading-and-sidecar-argument-parity-plan.md#implementation-notes)
- accepted scope — [Story 5.7 criteria](../../../archive-v6/epics.md#story-57-production-dapr-component-and-acl-parity)
- decision — [December 5 Path C1 amendment](../../../sprint-change-proposal-2026-12-02-story-4-16-path-c1-enforcement.md)
