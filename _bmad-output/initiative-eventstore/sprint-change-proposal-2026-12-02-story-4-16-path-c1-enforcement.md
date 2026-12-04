---
title: 'Story 4.16 Path C1 append and erasure enforcement'
status: draft
date: '2026-12-02'
story: 4-16-append-write-once-conformance-through-enforced-envelope
decisions: [AD-5, AD-34]
---

# Story 4.16 Path C1 enforcement amendment

**Decision requested.** Keep the approved threat boundary and require Platform to enforce two distinct guarantees at PostgreSQL commit. An append must be inseparable from its revision advance, and erasure must be authorized independently of caller-writable actor state. Approval would adopt these requirements, not select a verifier implementation or qualify a profile.

The current candidate checks revision CAS when metadata is written but does not bind every event insert to that transition. The erasure guard trusts progress writable under the same Dapr identity that it is meant to constrain. Per-app DB roles keep that identity from altering the trigger or reaching another application's store, but they do not distinguish authorized erasure from other mutations by the same identity. [Story 4.16 verification](tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-append-write-once-conformance-through-enforced-envelope-plan.md#2026-12-02--group-1-follow-up) · [Approved Path C1](sprint-change-proposal-2026-11-29-readiness-decisions.md#capability-path-supersession--path-c1-selected-2026-11-29)

## Proposed AD-5 rule

- **AC3 — Atomic append and revision.** For each aggregate stream, PostgreSQL accepts new event rows only when the same transaction advances its metadata by exactly one revision from the durable predecessor. When metadata is absent, its first committed revision is `1`. The event rows newly committed in that transaction must account for exactly the contiguous sequence range covered by the head advance. Neither an existing revision nor a metadata write for another stream is evidence. A protected metadata-only save still advances the revision by one and leaves the head unchanged. Validate the whole batch independently of Dapr's row order. A violation must roll back the entire batch, including any coupled state.
- **AC7 — Independently authorized erasure.** Retain actor-side lifecycle authorization and make the storage check mandatory as well. The pending flag and progress rows record state, not authority. The store accepts initialization of authoritative progress, entry to pending, each bounded deletion/progress step, and completion only with proof from the existing Lifecycle authority that the Dapr runtime role cannot mint, alter, or substitute. Bind the proof to the profile, exact stream and inventory, erasure session, action, and applicable revision, cursor and delete scope. Existing pending status is not a standing grant. Check and consume the authority for each bounded transition atomically with its effects. Permit safe resumption from verified durable progress, and recognize an already committed step without performing it again. Keep the completion fence immutable and reject post-erasure recreation.
- **Failure contract.** Preserve `40001` for retryable write-once and revision conflicts on otherwise admissible writes. Missing append coupling, missing or invalid authority, out-of-scope erasure, TTL, and other permanent contract violations are non-retryable. Ambiguous acknowledgements still require fresh owning-actor readback before another effect is attempted.

## Proposed AD-34 exception amendment

Keep `postgresql-append-write-once-trigger` scoped to the MVP PostgreSQL profile and extend its registered purpose to commit-time append/revision coupling and storage-verified erasure authorization. Platform owns the DBA-managed checks, protected bookkeeping, verifier, deployment, and fault execution. Lifecycle retains issuance authority. EventStore retains Dapr actor mutation orchestration, application assertions, and reconciliation. The Dapr runtime role cannot write or disable the verifier, mint grants, rewrite consumption records, or acquire issuer credentials. The read-only Admin boundary is unchanged.

**Implementation direction for Platform review.** Evaluate a deferred PostgreSQL constraint check over protected transaction evidence so operation order cannot determine acceptance. For erasure, prefer having the existing Lifecycle authority produce a narrowly scoped proof that a Platform-owned verifier can validate without possessing issuance credentials. Pin down the proof transport, replay handling, expiry and renewal, custody, and restore semantics before adopting an implementation. No reusable proof may be exposed through caller-readable actor state or diagnostics. If the exact supported Dapr path cannot carry this authority without weakening the boundary, the profile remains unsupported for protected writes. This does not revive the in-`daprd` HMAC verifier or authorize a Dapr fork, an application SQL path, new provider credentials in EventStore, a separate write/policy service, or cross-component transactions. [PostgreSQL constraint-trigger timing](https://www.postgresql.org/docs/18/sql-createtrigger.html) · [Dapr actor-state transactions](https://docs.dapr.io/reference/api/actors_api/#actor-state-transactions)

## Evidence and adoption

| Criterion | Required evidence on the same bound profile |
| --- | --- |
| AC3 / AC4 | Lawful initial, existing-stream, multi-event, and metadata-only saves pass. Unpaired, mismatched, and stale appends fail without partial writes. Overlapping batches in both commit orders leave only the lawful winner. |
| AC7 | Lawful bounded erasure resumes across restart and ambiguous acknowledgement. Unapproved transitions are rejected even while legitimate erasure is pending. Rejected writes leave events, metadata and progress unchanged. Completion continues to block recreation. |
| AC10 | Independently remove the new coupling and authorization barriers on the disposable profile. Each paired prevention assertion must detect the missing barrier while its lawful control still passes. Retain the existing falsification obligations. |

Platform binds the exact Dapr SDK/runtime/component, PostgreSQL image and schema, enforcement/verifier bytes, role grants, and non-secret custody identities. EventStore verifies outcomes through fresh owning-actor readback. After owner approval and Platform/Lifecycle agreement, reconcile the adopted spine, the exception register, Story 3.17 inventory, and Story 4.16's frozen contract. Reconcile AD-24/7.6 custody and bind the resulting profile under AD-26. Candidate evidence is not promotion evidence. Story 4.16 remains `in-progress` and `G-APPEND` remains `FAIL/BLOCKED` pending AC3/AC7 and all existing Platform, rehearsal, exact-commit CI, and maintainer approval requirements. [Adopted architecture](architecture-eventstore/architecture-eventstore.md) · [Exception register](../../docs/architecture/dapr-infrastructure-exceptions.yaml#L157) · [Deferred Platform proof](../implementation-artifacts/deferred-work.md#story-416--deferred-platform-proof)
