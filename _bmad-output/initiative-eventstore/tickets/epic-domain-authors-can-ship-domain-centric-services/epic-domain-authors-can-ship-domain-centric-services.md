---
type: epic
title: Domain Authors Can Ship Domain-Centric Services
parent: initiative-eventstore
covers:
- R1
- R2
- R3
- R4
- R5
- R6
- R7
- R8
- R9
- R10
- R33
- R36
- R39
- R43
- R44
- R45
- R49
- R51
- R52
- R53
sources:
- _bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md
- _bmad-output/initiative-eventstore/archive-v6/epics.md
status: done
---

# Domain Authors Can Ship Domain-Centric Services

## Description

Domain authors can build complete EventStore-backed services without recreating hosting, query, projection, persistence, cursor, telemetry, health, or Aspire infrastructure; existing consuming modules may remove equivalent local projection/query infrastructure only after owner-approved source/package parity.

## Outcome

Domain authors can build complete EventStore-backed services without recreating hosting, query, projection, persistence, cursor, telemetry, health, or Aspire infrastructure; existing consuming modules may remove equivalent local projection/query infrastructure only after owner-approved source/package parity.

## Requirements

R1 (parent R1 / FR1): Domain modules built on Hexalith.EventStore must be domain-centric, containing domain code such as aggregates, commands, events, projections, query handlers, validators, and contracts, while platform boilerplate is supplied by EventStore libraries.
R2 (parent R2 / FR2): The platform must provide a domain-service SDK with `AddEventStoreDomainService`, `UseEventStoreDomainService`, and `MapEventStoreDomainService` so a domain service host can be reduced to the canonical SDK host shape.
R3 (parent R3 / FR3): The domain-service SDK must expose the canonical DAPR-facing endpoints `/process`, `/replay-state`, `/query`, `/project`, and `/admin/operational-index-metadata`.
R4 (parent R4 / FR4): The platform must provide a domain query-handler seam using `IDomainQueryHandler`, discovery, dispatch, operational metadata reporting, gateway-side query-type capture, handler-aware routing to domain `/query` endpoints, and end-to-end `QueryResponseMetadata` propagation for freshness, projection version, ETag, served-at, degraded/warning state, and paging evidence, carrying an explicit query-response provenance classification (projection-backed, handler-computed, or unknown) that governs whether that evidence is projection-backed. Projection-backed responses must additionally preserve a lossless lifecycle representation or owner-approved mapping for `Current`, `Stale`, `Rebuilding`, `Degraded`, `Unavailable`, and `LocalOnly`; consumers must not infer lifecycle from ETags or claim projection-confirmed success without projection-backed provenance.
R5 (parent R5 / FR5): The platform must provide generic persisted read-model lifecycle and write contracts with ETag-aware reads/writes, coordinated read-model and sequence/checkpoint erasure, and detail/index batch writes, or an equivalent approved by the architecture owner and recorded in `architecture.md`. Batch behavior must define partial-failure recovery, idempotency, ordering, flush completion, optimistic concurrency, DAPR behavior, and deterministic in-memory testing semantics.
R6 (parent R6 / FR6): The platform must provide a reusable DataProtection-backed query cursor codec with scope validation, payload limits, tamper/key-rotation handling, and caller-supplied purpose isolation.
R7 (parent R7 / FR7): The platform must provide an asynchronous, cancellation-aware projection-handler seam supporting multiple named projections per domain and coordinated detail/index persistence, plus a generic domain-event subscription/consumer pipeline with deduplication and endpoint mapping. Projection delivery must tolerate duplicate and out-of-order events through the actual handler path, and full rebuilds must remain correct across paging boundaries.
R8 (parent R8 / FR8): The platform must provide Aspire, telemetry, and health-check extensions for domain modules, including `AddEventStoreDomainModule`, convention telemetry, and DAPR state-store health checks.
R9 (parent R9 / FR9): The Sample domain and Tenants domain must adopt platform SDK seams so duplicated request routers, projection actors, cursor codecs, state-store plumbing, telemetry, health checks, and per-domain Aspire wiring are removed or reduced to domain-specific logic.
R10 (parent R10 / FR10): The EventStore package set must include the domain-service and service-default packages as publishable packages, and release packaging must publish only the manifest-governed EventStore package set.
R11 (parent R33 / FR33): Cost and evolution remediation must introduce folded snapshots, reduce projection replay cost so that replaying an already-current projection performs zero event reads, add projection sequence guards, support event schema versioning and upcasting, and expose cancellation tokens on published processing, query and projection interfaces. Validate event metadata before staging a new write or applying a stored event. New writes require a ULID `MessageId`. Stored-event reads also accept a historical hyphenated GUID `MessageId`. Replaying a version-1 event with that identifier must preserve its identity and stored bytes. Both reads and writes enforce the AD-32 trace grammar for `CorrelationId` and `CausationId` and the declared rules for the remaining identity fields and sequence number.
R12 (parent R36 / FR36): Before a consuming module deletes local projection/query infrastructure, five independent outcomes must pass: EventStore source/package capability availability, deployed-runtime evidence validation, `release-available`, `production-promoted`, and per-consumer removal authorization. EventStore must produce an EventStore-owner-reviewed parity packet proving every required source/package capability through production paths and binding an exact runtime SHA. Story 3.15 must separately validate that deployed runtime through three packet-bound receipts. Release availability requires its own authenticated release-owner authority; production promotion requires a distinct authenticated deployment-owner authority for the same immutable subject and deployment profile. Evidence-candidate publication and evidence validation grant neither later authority. The consumer-removal manifest must enumerate every root-declared or Phase-4-referenced consumer, whether or not removal is proposed; a new consumer or removal proposal must register before code changes. Per-consumer removal requires an authenticated immutable consumer-owner receipt binding the consumer repository and commit, the applicable-mode matrix, the exact removal-subject digest, the role-registry identity, a `consumer-removal-authorized` outcome, issuance time, validity or expiry, and invalidation on any bound identity change or expiry. A manifest entry may be `N/A` only when no removal is proposed, a bound consumer diff proves no removal, and both the consumer owner and validator attest that fact; a removal proposal, missing entry, or unknown state never qualifies. The consumer's checked-out EventStore SHA and deployment profile must match the production-promoted authority. Missing or invalid consumer authority always prohibits removal even when platform capability, release, and promotion authority pass.
R13 (parent R39 / NFR2): Tenant isolation must be preserved across state keys, actor IDs, topics, admin queries, generated REST APIs, SignalR groups, and deployment configuration. Every tenant-scoped request and `eventstore:tenant` grant must resolve exactly one explicit tenant through the shared canonicalizer, which performs invariant lowercase case normalization before comparison and authorization, then validates the 1-64-character grammar `^[a-z0-9]([a-z0-9-]*[a-z0-9])?$`. Mixed-case input is accepted only when this normalization yields the same single grammar-valid and authorized tenant. Missing, duplicate, conflicting-after-normalization, grammar-invalid, unauthorized, and reserved `system` tenant values must be rejected before routing, state access, status lookup, or resource-existence disclosure. Whitespace or other characters are not trimmed or repaired. Tenant provisioning must reject the reserved name `system` after normalization. Platform-wide operations use a distinct authenticated platform-operation scope; they must not synthesize a tenant.
R14 (parent R43 / NFR6): Event delivery is at least once and unordered. Within its subscription, an external CloudEvents subscriber must deduplicate on the received `(source, id)` pair. The publisher sets `id` to the persisted event `MessageId`. The EventStore subscriber processor must deduplicate on that persisted `MessageId` within its subscription scope. Use `SequenceNumber` for ordering only where the addressed aggregate's domain semantics define it. Safety against duplicate and out-of-order delivery must be enforced and proven through the production projection dispatcher, handler, persistence, marker, and checkpoint path rather than only aggregate replay or transport-level tests.
R15 (parent R44 / NFR7): Event persistence and command processing must prevent silent data loss across five classes: (a) staged-state flush loss; (b) stale pipeline records; (c) append races; (d) committed-but-unpublished events; and (e) duplicate side effects across reservation, admission fencing, execution, recovery, expiry, compaction, restart, and concurrent hosts. A consumed idempotency key must never admit fresh execution when its replay result expires or its stored state becomes unreadable. A loss class is delivered only when an implemented guard or recovery prevents the loss within the supported operating envelope and production-path evidence proves that the guard or recovery prevents the loss. An out-of-scope declaration, deferral record, or test that merely observes the loss never satisfies NFR7 or SM11. The Story 4.11 current fence is an internal admission capability and must never be presented as class (c) provider-level append fencing or write-once storage.
R16 (parent R45 / NFR8): Snapshot and projection behavior must have a bounded cost model as streams grow. The snapshot specification at `_bmad-output/implementation-artifacts/spec-folded-snapshot.md` was re-attested by Jérôme Piquot (`jpiquot`), as `architecture_owner` and `eventstore_owner`, on 2026-10-08 after review patch P-D1 and the inventory refresh at inspected baseline `7d76df4981fb070c4d84d817bf6fc800f27d0adb`. That explicit approval binds normative SHA-256 `a4ca9686628b284fb74da931e8cfb1466e80de45fd3d4e89a3c62358a4498ca5` and `MaxSnapshotEnvelopeOverheadBytes` = **4096**, completes Story 6.1's specification gate, and authorizes Story 6.2 within the approved scope. Story 6.2 completed the folded-snapshot implementation. For projections, the owner approved `_bmad-output/implementation-artifacts/spec-projection-cost-sequence-guard.md` on 2026-10-15. Its W0–W6 workload and page-size bounds, pass conditions and validation commands govern Story 6.4. Story 6.4 is in progress. Runtime NFR8 acceptance requires current-candidate qualification and the applicable assurance controls. Snapshot and projection behavior must also avoid unnecessary full-stream replay when projections are already current, and must expose projection freshness/version evidence through platform query metadata when callers depend on lifecycle decisions; freshness/version evidence is authoritative only for query responses whose route provenance is projection-backed, and handler-computed or unknown-provenance responses must not be presented as authoritative lifecycle evidence. Paged rebuild output must equal canonical aggregate replay and must never overwrite a complete live model with page-only state.
R17 (parent R49 / NFR12): Backward compatibility is inventory-backed across all released public surfaces: .NET source and binary APIs and abstractions; generator attributes, diagnostics, generated source, OpenAPI, REST routes, status and metadata headers, and Problem Details codes; gateway and domain-service endpoints; event, command, query, and result envelopes and serialization formats; DAPR methods, topics, and CloudEvent wire contracts; and NuGet package identities, assets, dependencies, and target-framework compatibility. Additive changes require compatible baseline evidence; deprecations require a documented replacement and migration path; removals or incompatible source, binary, route, wire, serialization, or package changes require an approved breaking-change proposal and SemVer-major release. Release must fail unless API and wire baselines plus representative package-only consumers pass against the manifest-governed inventory. The SignalR signal-only contract, existing generic gateway APIs, and FR37 read formats remain protected members of this larger set rather than its boundary.
R18 (parent R51 / NFR14): Interactive UI hosts must not expose generated or hand-written per-message MVC command/query controllers; UI command/query flows consume client libraries.
R19 (parent R52 / NFR15): Admin must hide restore and import actions, including forms, file pickers and command-palette entries. Backup and compaction routes may show only read-only history or tracking with “Unavailable in this release.” For other deferred capabilities, hide actions without useful tracking context. Where tracking is visible, the action must be disabled or absent. On a retained deferred endpoint, authentication, tenant authorization and bounded request validation precede capability disclosure. Failures return their ordinary safe responses. Only a request that passes all three checks receives typed HTTP `501 Not Implemented` with the safe reason, message, correlation and tracking context. No deferred request invokes a downstream operation, admits a mutation audit, creates a job or changes state.
R20 (parent R53 / NFR16): Integration and higher-tier tests must assert persisted state-store/read-model/end-state evidence, not only HTTP status codes or mock call counts. Erasure, batch recovery, handler idempotency, and rebuild equivalence require persisted detail, index, marker, lifecycle, and checkpoint evidence through their production paths. Durable-admission evidence must inspect production-path state and prove restart survival, multi-host serialization, inclusive expiry boundaries, atomic tombstone compaction, leakage constraints, and zero downstream execution for replay, conflict, expired, corrupt, and unsafe legacy outcomes.

## Done when

- The mapped requirements and each executable story acceptance criterion in the source epic are satisfied under the existing verification and approval rules.

## References

- Parent — _bmad-output/initiative-eventstore/initiative-eventstore.md
- Accepted planning scope — _bmad-output/initiative-eventstore/archive-v6/epics.md, Epic 1

## Notes

- Retrospective: [epic-domain-authors-can-ship-domain-centric-services-retrospective.md](epic-domain-authors-can-ship-domain-centric-services-retrospective.md).
