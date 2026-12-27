---
type: epic
title: Long-Lived Streams Remain Efficient and Evolvable
parent: initiative-eventstore
covers:
- R33
- R43
- R44
- R45
- R49
- R53
- R55
- R56
sources:
- _bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md
- _bmad-output/initiative-eventstore/archive-v6/epics.md
status: in-progress
---

# Long-Lived Streams Remain Efficient and Evolvable

## Description

Platform users can operate long-lived streams with bounded snapshot and projection cost, sequence-safe projection updates, event schema versioning/upcasting, validated event metadata, and cancellation-aware processing seams.

## Outcome

Platform users can operate long-lived streams with bounded snapshot and projection cost, sequence-safe projection updates, event schema versioning/upcasting, validated event metadata, and cancellation-aware processing seams.

## Requirements

R1 (parent R33 / FR33): Cost and evolution remediation must introduce folded snapshots, reduce projection replay cost so that replaying an already-current projection performs zero event reads, add projection sequence guards, support event schema versioning and upcasting, and expose cancellation tokens on published processing, query and projection interfaces. Validate event metadata before staging a new write or applying a stored event. New writes require a ULID `MessageId`. Stored-event reads also accept a historical hyphenated GUID `MessageId`. Replaying a version-1 event with that identifier must preserve its identity and stored bytes. Both reads and writes enforce the AD-32 trace grammar for `CorrelationId` and `CausationId` and the declared rules for the remaining identity fields and sequence number.
R2 (parent R43 / NFR6): Event delivery is at least once and unordered. Within its subscription, an external CloudEvents subscriber must deduplicate on the received `(source, id)` pair. The publisher sets `id` to the persisted event `MessageId`. The EventStore subscriber processor must deduplicate on that persisted `MessageId` within its subscription scope. Use `SequenceNumber` for ordering only where the addressed aggregate's domain semantics define it. Safety against duplicate and out-of-order delivery must be enforced and proven through the production projection dispatcher, handler, persistence, marker, and checkpoint path rather than only aggregate replay or transport-level tests.
R3 (parent R44 / NFR7): Event persistence and command processing must prevent silent data loss across five classes: (a) staged-state flush loss; (b) stale pipeline records; (c) append races; (d) committed-but-unpublished events; and (e) duplicate side effects across reservation, admission fencing, execution, recovery, expiry, compaction, restart, and concurrent hosts. A consumed idempotency key must never admit fresh execution when its replay result expires or its stored state becomes unreadable. A loss class is delivered only when an implemented guard or recovery prevents the loss within the supported operating envelope and production-path evidence proves that the guard or recovery prevents the loss. An out-of-scope declaration, deferral record, or test that merely observes the loss never satisfies NFR7 or SM11. The Story 4.11 current fence is an internal admission capability and must never be presented as class (c) provider-level append fencing or write-once storage.
R4 (parent R45 / NFR8): Snapshot and projection behavior must have a bounded cost model as streams grow. The snapshot specification at `_bmad-output/implementation-artifacts/spec-folded-snapshot.md` was re-attested by Jérôme Piquot (`jpiquot`), as `architecture_owner` and `eventstore_owner`, on 2026-10-08 after review patch P-D1 and the inventory refresh at inspected baseline `7d76df4981fb070c4d84d817bf6fc800f27d0adb`. That explicit approval binds normative SHA-256 `a4ca9686628b284fb74da931e8cfb1466e80de45fd3d4e89a3c62358a4498ca5` and `MaxSnapshotEnvelopeOverheadBytes` = **4096**, completes Story 6.1's specification gate, and authorizes Story 6.2 within the approved scope. Story 6.2 completed the folded-snapshot implementation. For projections, the owner approved `_bmad-output/implementation-artifacts/spec-projection-cost-sequence-guard.md` on 2026-10-15. Its W0–W6 workload and page-size bounds, pass conditions and validation commands govern Story 6.4. Story 6.4 is in progress. Runtime NFR8 acceptance requires current-candidate qualification and the applicable assurance controls. Snapshot and projection behavior must also avoid unnecessary full-stream replay when projections are already current, and must expose projection freshness/version evidence through platform query metadata when callers depend on lifecycle decisions; freshness/version evidence is authoritative only for query responses whose route provenance is projection-backed, and handler-computed or unknown-provenance responses must not be presented as authoritative lifecycle evidence. Paged rebuild output must equal canonical aggregate replay and must never overwrite a complete live model with page-only state.
R5 (parent R49 / NFR12): Backward compatibility is inventory-backed across all released public surfaces: .NET source and binary APIs and abstractions; generator attributes, diagnostics, generated source, OpenAPI, REST routes, status and metadata headers, and Problem Details codes; gateway and domain-service endpoints; event, command, query, and result envelopes and serialization formats; DAPR methods, topics, and CloudEvent wire contracts; and NuGet package identities, assets, dependencies, and target-framework compatibility. Additive changes require compatible baseline evidence; deprecations require a documented replacement and migration path; removals or incompatible source, binary, route, wire, serialization, or package changes require an approved breaking-change proposal and SemVer-major release. Release must fail unless API and wire baselines plus representative package-only consumers pass against the manifest-governed inventory. The SignalR signal-only contract, existing generic gateway APIs, and FR37 read formats remain protected members of this larger set rather than its boundary.
R6 (parent R53 / NFR16): Integration and higher-tier tests must assert persisted state-store/read-model/end-state evidence, not only HTTP status codes or mock call counts. Erasure, batch recovery, handler idempotency, and rebuild equivalence require persisted detail, index, marker, lifecycle, and checkpoint evidence through their production paths. Durable-admission evidence must inspect production-path state and prove restart survival, multi-host serialization, inclusive expiry boundaries, atomic tombstone compaction, leakage constraints, and zero downstream execution for replay, conflict, expired, corrupt, and unsafe legacy outcomes.
R7 (parent R55 / NFR18): Native AOT and IL trimming remain outside the release targets while runtime conventions depend on reflection. Release packages must document that limit. Story 6.7 owns the published [posture reference](../../docs/reference/aot-and-trimming-posture.md) and the guard against incompatible package claims. OR6 and G-NFR18 closed `2026-11-29` (`single-maintainer-attested` at SHA-256 `99395b0a…`).
R8 (parent R56 / NFR19): Payload protection must fail closed and preserve byte-stable, versioned cryptographic semantics. Deleted, missing, denied, unavailable, malformed, tampered, and opaque states must remain bounded typed outcomes. Key material must be zeroed as soon as it is no longer needed and before its buffer leaves the scope that decrypted or derived it, proven by a test that inspects the buffer after disposal; caches must be invalidated on lifecycle changes; development-only backends must not start as production proof; and rollout, historical reads, downgrade, and rollback after writing the newest format must be integration-tested.

## Done when

- The mapped requirements and each executable story acceptance criterion in the source epic are satisfied under the existing verification and approval rules.

## References

- Parent — _bmad-output/initiative-eventstore/initiative-eventstore.md
- Accepted planning scope — _bmad-output/initiative-eventstore/archive-v6/epics.md, Epic 6

## Notes

- Retrospective: [epic-long-lived-streams-remain-efficient-and-evolvable-retrospective.md](epic-long-lived-streams-remain-efficient-and-evolvable-retrospective.md).
- Decision: 2026-12-27 — Restore the missing 1.19 rebuild evidence prerequisite in the 6.4 queue to match its migrated preflight. Keep its plan, writer 2 and W0–W6 intact. [Epic 8](../epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md) owns the proposed verified replay exception and any new cost proof.
