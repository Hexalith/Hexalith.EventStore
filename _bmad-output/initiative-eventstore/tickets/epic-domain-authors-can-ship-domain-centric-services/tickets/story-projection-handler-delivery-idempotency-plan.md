---
ticket: 18
status: done
type: feature
v6_key: 1-18-projection-handler-delivery-idempotency
---

# Projection-Handler Delivery Idempotency

The v6 board recorded this state but had no matching build record. This placeholder does not certify implementation beyond that board state.


## Migrated epic acceptance criteria

**Given** a named projection delivery is admitted
**When** its identity is validated and persisted
**Then** delivery state is scoped by tenant, domain, aggregate, and projection type, duplicate identity uses the persisted EventStore `MessageId`, and sequences must be positive, strictly increasing, and contiguous within that aggregate stream
**And** sequence is never interpreted as global order or substituted for a missing message identity.

**Given** the same completed or active delivery appears again
**When** admission examines the versioned delivery row
**Then** a completed exact identity is an idempotent no-op, an active exact identity is coalesced/deferred, and no handler or batch is invoked twice
**And** a reclaimed expired reservation uses a higher fencing token and the same dispatch identity so an older attempt cannot finalize newer work.

**Given** a lower sequence, future gap, or conflicting sequence/message/content arrives
**When** retained receipt and prefix-fingerprint evidence is evaluated
**Then** an exact retained duplicate is ignored safely, a gap stays retryable without checkpoint advancement, and identity/content conflict fails without handler, read-model, marker, retry, or checkpoint mutation
**And** malformed or reversed event arrays are not sorted into apparent validity.

**Given** a handler requires coordinated detail and index persistence
**When** delivery completes or resumes after ambiguity
**Then** only proven `Completed` or `AlreadyCompleted` durable work may atomically replace the reservation, advance the contiguous sequence/checkpoint, and add bounded completion evidence
**And** crash, cancellation, conflict, or lost response reuses the same stable batch/dispatch identity and converges without reapplying logical writes.

**Given** retained completion history exceeds its configured bound
**When** deterministic compaction runs
**Then** the latest receipts, first-retained sequence, and cumulative prefix fingerprint preserve the proof horizon
**And** an old delivery outside provable evidence enters the authenticated reconciliation/rebuild-required path instead of being silently applied.

**Given** existing sequence-only rows must enter writer protocol version 2
**When** operators perform the maintenance cutover
**Then** old writers are quiesced, state is backed up, authoritative history is used for reconciliation, and readiness activates only after the durable protocol marker is committed
**And** mixed writers, downgrade overwrite, missing identity, or schema regression fail closed rather than inventing delivery receipts.

**Given** tenant-scoped reconciliation or lifecycle erasure is requested
**When** authorization and mutation execute
**Then** exact tenant/scope authority and attributable operator evidence are established before persisted access
**And** per-scope reconciliation state is included in erasure ordering while the store-global writer-protocol marker remains protected control-plane state.

**Given** Story 1.18 validation runs
**When** in-order, completed duplicate, active duplicate, reverse trigger, gap then missing event, partial failure retry, identity/content conflict, cutover, downgrade, and reconciliation scenarios traverse production orchestration, `/project/v2`, handlers, batch store, and Redis
**Then** persisted detail, index, batch receipt, delivery row, lifecycle, retry work, and checkpoint state match the single in-order baseline
**And** Release and complete live-sidecar lanes pass with no new warnings, errors, or leaked processes.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R7 — FR7 in the approved v6 planning sources.
- R12 — FR36 in the approved v6 planning sources.
- R14 — NFR6 in the approved v6 planning sources.
- R15 — NFR7 in the approved v6 planning sources.
- R20 — NFR16 in the approved v6 planning sources.
