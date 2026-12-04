---
ticket: 4
status: done
type: feature
v6_key: 1-4-deterministic-read-model-testing-fake
---

# Deterministic Read-Model Testing Fake

The v6 board recorded this state but had no matching build record. This placeholder does not certify implementation beyond that board state.


## Migrated epic acceptance criteria

**Given** a test uses the platform in-memory read-model store
**When** entries are saved, read, replaced, or deleted
**Then** first-write and ETag behavior match the production store contract
**And** values cross a JSON serialization boundary rather than sharing mutable object references.

**Given** a test configures a conflict or partial failure
**When** the named read-model operation and attempt execute
**Then** the failure occurs deterministically at that boundary and retry behavior is reproducible
**And** unrelated keys, operations, and attempts remain unaffected.

**Given** fake and production contract scenarios are compared
**When** success, concurrency conflict, retry exhaustion, cancellation, and deletion are exercised
**Then** their public outcomes agree wherever the shared contract applies
**And** fake-only proof is explicitly distinguished from persisted-path or live DAPR evidence.

**Given** Story 1.4 validation runs
**When** `dotnet test tests/Hexalith.EventStore.Testing.Tests/ --configuration Release` and the focused in-memory store tests in `tests/Hexalith.EventStore.Client.Tests/` execute
**Then** deterministic storage, cloning, ETag, and fault-injection tests pass under warnings-as-errors.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R5 — FR5 in the approved v6 planning sources.
- R12 — FR36 in the approved v6 planning sources.
- R20 — NFR16 in the approved v6 planning sources.
