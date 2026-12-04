---
type: epic
title: Operators Can Trust Command and Event Integrity
parent: initiative-eventstore
covers:
- R15
- R24
- R25
- R26
- R27
- R28
- R29
- R43
- R44
- R45
- R53
sources:
- _bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md
- _bmad-output/initiative-eventstore/archive-v6/epics.md
status: in-progress
---

# Operators Can Trust Command and Event Integrity

## Description

Operators can rely on stable event identity, durable idempotency admission, deterministic replay, crash recovery, and evidence-driven append behavior under concurrency and failure.

## Outcome

Operators can rely on stable event identity, durable idempotency admission, deterministic replay, crash recovery, and evidence-driven append behavior under concurrency and failure.

## Requirements

R1 (parent R15 / FR15): The Tenants proof must move generated Tenants controllers to an external Tenants API host, while Tenants UI consumes client libraries and no longer hosts hand-written per-message controllers; any Tenants freshness, projection-version, ETag, or paging evidence shown by generated APIs or UI must come from the platform query metadata path. Platform-wide Tenants operations must use a distinct authenticated platform-operation scope and must not invent or route through a synthetic `system` tenant.
R2 (parent R24 / FR23): Persisted events must receive non-zero, actor-allocated global positions; CloudEvent IDs must use the event `MessageId`; duplicate command replies must preserve the original command result fields.
R3 (parent R25 / FR24): The global-position allocation strategy must be renegotiated toward sharding per tenant or domain, and the frozen global-ordering spec must be updated before implementation.
R4 (parent R26 / FR27): Pipeline and idempotency correctness remediation must use exact command identity for resume; provide an EventStore-owned, tenant-scoped durable admission contract accepting only a trusted, versioned canonical-intent descriptor and fixed retention tier; reject live conflicting intent and return non-retryable `idempotency_key_expired` for any expired-key reuse before aggregate, domain, or external execution; separate replay-result retention from metadata-only consumed-key evidence; and never convert consumed, unavailable, corrupt, or unsafe legacy state into a fresh miss. Command status/archive identity, transient retryability, and tenant-before-state validation remain required.
R5 (parent R27 / FR29): Replay and dispatch remediation must make event apply-method resolution boundary-safe and ambiguity-detecting, and must use one shared `JsonSerializerOptions` path for command, rehydrate, project, and pub/sub payload serialization.
R6 (parent R28 / FR30): Crash recovery remediation must detect events committed but not published and complete their publication, drain them, or recover them without requiring resubmission with the same correlation ID.
R7 (parent R29 / FR31): Append durability remediation must start with a live-sidecar two-writer race test and DAPR conflict-exception spike before choosing an optimistic-concurrency fencing design.
R8 (parent R43 / NFR6): Event delivery is at least once and unordered. Within its subscription, an external CloudEvents subscriber must deduplicate on the received `(source, id)` pair. The publisher sets `id` to the persisted event `MessageId`. The EventStore subscriber processor must deduplicate on that persisted `MessageId` within its subscription scope. Use `SequenceNumber` for ordering only where the addressed aggregate's domain semantics define it. Safety against duplicate and out-of-order delivery must be enforced and proven through the production projection dispatcher, handler, persistence, marker, and checkpoint path rather than only aggregate replay or transport-level tests.
R9 (parent R44 / NFR7): Event persistence and command processing must prevent silent data loss across five classes: (a) staged-state flush loss; (b) stale pipeline records; (c) append races; (d) committed-but-unpublished events; and (e) duplicate side effects across reservation, admission fencing, execution, recovery, expiry, compaction, restart, and concurrent hosts. A consumed idempotency key must never admit fresh execution when its replay result expires or its stored state becomes unreadable. A loss class is delivered only when an implemented guard or recovery prevents the loss within the supported operating envelope and production-path evidence proves that the guard or recovery prevents the loss. An out-of-scope declaration, deferral record, or test that merely observes the loss never satisfies NFR7 or SM11. The Story 4.11 current fence is an internal admission capability and must never be presented as class (c) provider-level append fencing or write-once storage.
R10 (parent R45 / NFR8): Snapshot and projection behavior must have a bounded cost model as streams grow. The snapshot specification at `_bmad-output/implementation-artifacts/spec-folded-snapshot.md` was re-attested by Jérôme Piquot (`jpiquot`), as `architecture_owner` and `eventstore_owner`, on 2026-10-08 after review patch P-D1 and the inventory refresh at inspected baseline `7d76df4981fb070c4d84d817bf6fc800f27d0adb`. That explicit approval binds normative SHA-256 `a4ca9686628b284fb74da931e8cfb1466e80de45fd3d4e89a3c62358a4498ca5` and `MaxSnapshotEnvelopeOverheadBytes` = **4096**, completes Story 6.1's specification gate, and authorizes Story 6.2 within the approved scope. Story 6.2 completed the folded-snapshot implementation. For projections, the owner approved `_bmad-output/implementation-artifacts/spec-projection-cost-sequence-guard.md` on 2026-10-15. Its W0–W6 workload and page-size bounds, pass conditions and validation commands govern Story 6.4. Story 6.4 is in progress. Runtime NFR8 acceptance requires current-candidate qualification and the applicable assurance controls. Snapshot and projection behavior must also avoid unnecessary full-stream replay when projections are already current, and must expose projection freshness/version evidence through platform query metadata when callers depend on lifecycle decisions; freshness/version evidence is authoritative only for query responses whose route provenance is projection-backed, and handler-computed or unknown-provenance responses must not be presented as authoritative lifecycle evidence. Paged rebuild output must equal canonical aggregate replay and must never overwrite a complete live model with page-only state.
R11 (parent R53 / NFR16): Integration and higher-tier tests must assert persisted state-store/read-model/end-state evidence, not only HTTP status codes or mock call counts. Erasure, batch recovery, handler idempotency, and rebuild equivalence require persisted detail, index, marker, lifecycle, and checkpoint evidence through their production paths. Durable-admission evidence must inspect production-path state and prove restart survival, multi-host serialization, inclusive expiry boundaries, atomic tombstone compaction, leakage constraints, and zero downstream execution for replay, conflict, expired, corrupt, and unsafe legacy outcomes.

## Done when

- The mapped requirements and each executable story acceptance criterion in the source epic are satisfied under the existing verification and approval rules.

## References

- Parent — _bmad-output/initiative-eventstore/initiative-eventstore.md
- Accepted planning scope — _bmad-output/initiative-eventstore/archive-v6/epics.md, Epic 4

## Notes

- Story 4.8 is non-executable. Its unchanged historical record is in `archive-v6/implementation/`; executable scope remains in 4.9–4.15.
