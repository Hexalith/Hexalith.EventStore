# Epic 4 Context: Operators Can Trust Command and Event Integrity

<!-- Compiled from planning artifacts. Edit freely. Regenerate with compile-epic-context if planning docs change. -->

## Goal

Make command and event processing trustworthy under retries, concurrency, replay, expiry, crashes, failover, and partial failure. Stable identity, durable tenant-scoped admission, deterministic replay, recoverable publication, honest provenance, and atomic append protection must prevent silent loss and duplicate side effects, while keeping observed failures, historical bounded packets, and approved planning specs separate from production-proven prevention and deployment authority.

## Stories

- Story 4.1: Event Identity And Duplicate Result Fidelity
- Story 4.2: Resume And Idempotency Integrity
- Story 4.3: Deterministic Replay Dispatch And Serialization
- Story 4.4: Committed Event Publication Recovery
- Story 4.5: Append Durability Race Evidence
- Story 4.6: Global Position Sharding Spec Renegotiation
- Story 4.7: Tenants Query Provenance Follow-Up
- Story 4.8: Durable Admission Evidence Ledger
- Story 4.9: Trusted Admission Contract And Protected Identity
- Story 4.10: Digest Directory Rotation And Key Retirement
- Story 4.11: Admission State Machine And Current-Fence Enforcement
- Story 4.12: Expiry Compaction And Tombstone Retention
- Story 4.13: Legacy Admission Migration And Fail-Closed Reconciliation
- Story 4.14: OQ8 Multi-Host Production Evidence
- Story 4.15: OQ8 Platform Closure And Handoff
- Story 4.16: Append Write-Once Conformance Through Atomic Conflict Protection
- Story 4.17: OQ8 Governing-Design Authority Import

## Requirements & Constraints

- **Identity & duplicates:** Aggregate sequences stay gapless. Global positions are unique, non-zero, monotonic batch ranges that may leave gaps on failed commits and do not promise commit order. Persisted event `MessageId` (ULID-safe; `Guid.TryParse` forbidden) is the stable CloudEvent `id`; duplicate replies preserve all eight original result fields.
- **Resume & tenant boundary:** Pipeline resume requires ordinal matching on `(MessageId, normalized CausationId, CommandType)`; correlation IDs are diagnostic metadata only. Canonical tenant validation precedes all state, status, idempotency, archive, index, or drain access and discloses no cross-tenant existence. Transient pre-commit failures stay retryable; consumed, unavailable, corrupt, ambiguous, or unsafe legacy state never becomes a fresh miss.
- **Trusted admission & privacy:** Admission runs after authentication, current authorization, and canonical validation using only a server-trusted, versioned canonical-intent descriptor and fixed retention class—callers cannot control descriptor, digest, actor, fence, or expiry authority. Raw keys, canonical intent, digests, verification tags, fences, protected results, and secrets never enter identifiers, envelopes, telemetry, errors, or evidence.
- **Replay & publication recovery:** Apply-method resolution is deterministic, boundary-safe, and ambiguity-failing via one shared case-insensitive serialization path (`EventStorePayloadSerialization`). Committed-but-unpublished events are indexed in the same commit batch and recovered without resubmission, preserving stable `MessageId`s through completion or durable dead-letter capture.
- **Delivery & silent-loss prevention:** Pub/sub delivery is at-least-once and unordered; subscribers deduplicate on `(source, id)` / persisted `MessageId`, and sequence order applies only within its documented domain scope. Five silent-loss classes require production-proven prevention: staged-state loss, stale pipelines, append races, unpublished commits, and duplicate side effects. Observing loss or deferring a guard never satisfies prevention or MVP completion.
- **Verification & governance:** Proof is repository tests plus CI recorded in the owning story spec (commands, counts, commit SHA, CI link), closing via standard GitHub PRs, required exact-SHA green CI, and maintainer approval (peer review once ≥2 maintainers exist). Evidence folders are ignored scratch; never recreate removed committed packets, manifests, or retired Phase 4 seal machinery.

## Technical Decisions

- **Admission & fencing:** Admission actors partition by managed tenant, digest-key version, and domain-separated HMAC-SHA-256 of the opaque key plus a collision verification tag. The state machine serializes reservation, recovery, reconciliation, terminal replay, and monotonic positive fence issuance. Only the current non-zero fence authorizes `AggregateActor` mutation or finalization; `UnknownProviderOutcome` allows read-only reconciliation only and never grants fresh authority. Transitional symmetric digest-ring signing for actor/fenced contexts will move to dedicated OpenBao asymmetric keypairs so verifiers cannot mint contexts.
- **Rotation, expiry & migration:** Digest-key rotation uses a tenant directory with an idempotent prepare → copy → target-ack → source-redirect → directory-flip → activate protocol; retirement is refused while any live record, tombstone, alias, migration, lifecycle, or legal-hold reference exists. Retention starts at finalization (86,400 s non-commit; 7 years commit) using monotonic effective time, inclusive expiry (`now >= expiresAt`), and durable reminders. Compaction atomically replaces replay payload and live intent with a minimal fence-free tombstone kept for tenant lifetime plus 400 days after deletion entry (paused on legal hold); all expired reuse returns indistinguishable non-retryable HTTP `409` `idempotency_key_expired` (no `Retry-After`) before semantic comparison or downstream work. Legacy migration requires a closed immutable inventory, preserves the irreversible source-redirect boundary, and fails closed on ambiguity.
- **Append write-once conformance (Path C1):** Internal fences and optional ETags do not prove physical write-once storage. On the MVP PostgreSQL profile, **Path C1** supersedes the Dapr 1.20 wait and retires the in-`daprd` HMAC erasure verifier: `AggregateActor` remains the sole `IActorStateManager`-owned append coordinator (zero application SQL, DB drivers, credentials, or runtime forks) and increments monotonic `long StateRevision` in `AggregateMetadata` by `+1` per save. A Platform-owned DBA/migration-role PostgreSQL PL/pgSQL trigger on Dapr's `state` table enforces `BEFORE UPDATE` rejection on `:events:*` (aborting the entire Dapr `Multi` batch), `BEFORE INSERT` rejection of non-null `expiredate` and post-erasure inserts, `BEFORE UPDATE` `NEW.stateRevision = OLD.stateRevision + 1` and non-regressing `currentSequence` on `:metadata`, and `BEFORE DELETE` on `:events:*` only when `sourceErasurePending = true`. Raising `ERRCODE = '40001'` solely for retryable write-once/`StateRevision` conflicts and `P0001` for permanent contract violations lets `AggregateActor` retry only retryable conflicts and fail closed otherwise. PostgreSQL role isolation (`eventstore` DML-only, `eventstore-admin` read-only) and per-app isolated `actorStateStore: true` components with exclusive physical targets and single-app/namespace credentials are mandatory; non-PostgreSQL stores need equivalent enforcement, and Dapr runtime minor or schema changes require re-proof.
- **Global ordering & sharding:** The frozen single global-position allocator remains the sole runtime authority. Planning-only v2 sharding spec renegotiation is complete; empirical provider qualification and sharded runtime implementation are deferred post-MVP. Historical positions stay immutable and shard-local values are not globally comparable.
- **Production-path proof & OQ8 design availability:** High-risk tests read fresh logical persisted end-state through the owning Dapr actor/state boundary (direct backend reads are diagnostics only; mocks and HTTP codes never suffice) and separate environment blockers from product failures. Multi-host OQ8 proof requires ≥2 independent EventStore OS processes and sidecars sharing PostgreSQL actor state (`oq8-postgresql-v1`) with production resiliency. EventStore owns backend-neutral contracts and Dapr-path assertions; Platform owns infrastructure composition, PostgreSQL trigger/roles, Kubernetes rehearsal, restore, and run-owned identities; repository AppHosts stay test fixtures. OQ8 design availability is verified offline against the locally retained immutable v1.0.0 design and MIT notice (`docs/architecture/oq8/`) via fixed validator pins and `oq8-governing-design.yml`, closing availability only without granting runtime conformance, release, deployment, or Folders closure authority.

## UX & Interaction Patterns

- Distinguish accepted, recovering, terminal, and projection-confirmed outcomes; cached duplicates and command acceptance never imply projection-confirmed success.
- Keep retry and recovery identity-preserving; `idempotency_key_expired` (refresh-and-new-key guidance, no `Retry-After`) and unknown, corrupt, or ambiguous states never trigger blind automatic retries.
- Only projection-backed provenance supports authoritative lifecycle/version claims; other routes render `Unknown`, ETags stay opaque validators, and shard-local ordering is never labeled globally comparable.
- Exclude raw keys, canonical intent, digests, verification tags, fences, protected results, raw source keys, and secrets from all diagnostics, errors, and views.

## Cross-Story Dependencies

- Stable identity (4.1) and exact resume (4.2) precede publication recovery (4.4); append-race observation (4.5) is observational only and grants no implementation authority.
- Durable admission follows `4.9 → 4.10 → 4.11 → 4.12 → 4.13 → 4.14 → 4.15` (Story 4.8 is a non-executable historical ledger). Story 4.15 gives bounded source-only EventStore closure; Story 4.17 checks offline design availability per candidate; Folders retains final closure.
- Story 4.16 Path C1 conformance requires updating its spec for Path C1 and depends on boundary/writer inventory and runtime qualification (Epic 3), per-app actor-state isolation, PostgreSQL role separation, and reader/data migration (Epic 5), secret custody and restore posture (Epic 7), Platform trigger and failover/falsification rehearsal, and canonical production-profile qualification.
- Story 4.7 Tenants provenance follow-up relies on EventStore routing/consumer seams (Epics 1–2) and separate Tenants-maintainer authority; EventStore completion grants no external-repository mutation authority.
