---
ticket: 15
status: done
type: feature
v6_key: 7-15-gdpr-aggregate-erasure-backlog
---

# GDPR Aggregate Erasure Backlog

The v6 board recorded this state but had no matching build record. This placeholder does not certify implementation beyond that board state.


## Migrated epic acceptance criteria

**Given** the GDPR-1 artifact is reviewed
**When** scope completeness is validated
**Then** it separately inventories write-model streams/events, metadata, snapshots, projection detail/index/checkpoints, brokered events and dead letters, backups/restores, caches/search exports, logs/telemetry, audit records, encryption keys, and replicas or derived copies
**And** each category states whether the future question is erase, tombstone, redact, retain, crypto-shred, rebuild, or explicitly unresolved rather than using one generic deletion promise.

**Given** legal and product authority is not encoded in this repository
**When** retention, legal hold, data-subject verification, jurisdiction, audit retention, backup expiry, and proof-of-erasure decisions are recorded
**Then** the artifact names the required decision owner, question, prerequisite, evidence, and approval gate for each unresolved policy
**And** it does not invent a retention period, claim legal compliance, or allow repository-story approval to substitute for legal/product authorization.

**Given** EventStore history is append-only
**When** future tombstone and crypto-shred alternatives are compared
**Then** the artifact defines aggregate identity/scope, tenant isolation, key hierarchy and blast radius, replay/query behavior, snapshot/read-model regeneration, duplicate/idempotent request behavior, failure recovery, and what remains observable after each alternative
**And** it forbids rewriting event history, cross-tenant discovery, or treating deletion of a projection row, encryption key, current snapshot, or broker message as complete aggregate erasure.

**Given** backups, downstream publications, and audit evidence may outlive online state
**When** lifecycle and verification requirements are specified
**Then** the artifact identifies restore-time re-erasure/tombstone rules, retention/expiry interactions, downstream owner boundaries, immutable audit minimization, reconciliation states, and evidence sufficient to prove completed, partial, blocked, failed, or not-applicable disposition
**And** a successful API response, UI message, primary-store absence, or key-deletion request alone cannot prove end-to-end erasure.

**Given** a future implementation is proposed
**When** its readiness gate is evaluated
**Then** it requires an approved dedicated specification and story set covering identity/authorization, legal policy, state matrix, concurrency/idempotency, crash recovery, provider portability, migration/rollback, security/privacy threat analysis, and persisted high-tier tests
**And** this backlog artifact, Story 1.14 completion, Story 7.15 completion, or an Admin placeholder grants no authority to implement or expose runtime erasure.

**Given** Story 7.15 planning completion is asserted
**When** `_bmad-output/initiative-eventstore/backlog/gdpr-1-aggregate-erasure.md`, its metadata, source-story link, and sprint ledger are checked independently
**Then** scope, non-goals, dependencies, risks, decision owners/gates, validation expectations, and the explicit no-runtime-authority statement are present and internally consistent, with `source_story: 7.15`
**And** artifact and ledger statuses no longer contradict one another, all referenced paths/requirements resolve, and no code, UI action, data deletion, secret rotation, deployment, or external approval is performed by this planning story.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R4 — FR35 in the approved v6 planning sources.
