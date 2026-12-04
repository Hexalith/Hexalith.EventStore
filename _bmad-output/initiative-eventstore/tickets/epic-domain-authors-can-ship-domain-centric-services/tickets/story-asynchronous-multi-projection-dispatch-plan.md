---
ticket: 17
status: done
type: feature
v6_key: 1-17-asynchronous-multi-projection-dispatch
---

# Asynchronous Multi-Projection Dispatch

The v6 board recorded this state but had no matching build record. This placeholder does not certify implementation beyond that board state.


## Migrated epic acceptance criteria

**Given** a named projection handler performs persistence
**When** it handles a request
**Then** `IAsyncDomainProjectionHandler` is asynchronous and cancellation-aware, receives the stable dispatch identity, and may await read-model stores, write policy, or coordinated batches
**And** completion is reported only after required durable work finishes and production awaits use `ConfigureAwait(false)`.

**Given** named handlers and operational metadata are registered
**When** the route catalog is validated and published
**Then** handlers are uniquely keyed by canonical `(Domain, ProjectionType)`, multiple projection types may share a domain, duplicate pairs fail deterministically, and observable routes use ordinal order
**And** one immutable catalog snapshot binds exact routes, app ID, service version, capability, and fingerprint to persisted indexes and runtime dispatch.

**Given** normal delivery selects named persistence routes
**When** pre-persistence admission runs
**Then** each projection passes projection-scoped checkpoint drift and lifecycle admission before remote invocation
**And** the v2 request contains only admitted projection names, the stable event-derived dispatch ID, and the exact catalog fingerprint.

**Given** `/project/v2` dispatches one request to multiple handlers
**When** handler results are normalized
**Then** the version-2 response contains one bounded, ordinal outcome for every admitted route using the closed `Completed`, `AlreadyCompleted`, `Retryable`, `Indeterminate`, or `Failed` status
**And** unexpected non-cancellation exceptions become support-safe `Indeterminate` outcomes while request cancellation propagates without fabricated results.

**Given** one handler completes durably and a sibling fails or remains uncertain
**When** the server reconciles outcomes
**Then** only the successful projection may complete any required legacy actor write and advance its own checkpoint
**And** retryable, indeterminate, failed, missing, duplicate, unrequested, malformed, or transport-interrupted outcomes advance no checkpoint.

**Given** immediate-mode partial work remains incomplete
**When** the durable retry scheduler and hosted worker run
**Then** payload-free sharded work records reload history through the recorded head, verify its message identity, reuse the dispatch ID and catalog fingerprint, and converge completed siblings idempotently
**And** terminal or exhausted work remains bounded and operator-visible rather than being acknowledged as success.

**Given** legacy synchronous consumers or rebuilds remain
**When** the additive v2 contract ships
**Then** the v1 `/project` request/response and explicitly mapped compatibility paths remain unchanged
**And** named persistence handlers are not invoked from the legacy paged rebuild path until Story 1.19 supplies safe staging and replay semantics.

**Given** Story 1.17 validation runs
**When** Contracts, Client, DomainService, AppHost, Server, and live DAPR/Redis lanes execute
**Then** deterministic fan-out, compatibility, partial failure, retry recreation, persisted detail/index state, durable receipts, independent checkpoints, and idempotent convergence pass under warnings-as-errors
**And** runtime versions and post-test process cleanup are recorded.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R7 — FR7 in the approved v6 planning sources.
- R12 — FR36 in the approved v6 planning sources.
- R15 — NFR7 in the approved v6 planning sources.
- R17 — NFR12 in the approved v6 planning sources.
- R20 — NFR16 in the approved v6 planning sources.
