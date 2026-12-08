---
title: Path C1 commit and erasure enforcement for Story 5.7
template: solution-design
version: 1.0.0
status: draft
created: '2026-12-08'
sources:
  - _bmad-output/initiative-eventstore/sprint-change-proposal-2026-12-02-story-4-16-path-c1-enforcement.md
  - _bmad-output/initiative-eventstore/tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-accept-production-dapr-parity-on-the-bound-path-c1-profile.md
  - https://docs.dapr.io/reference/api/actors_api/#actor-state-transactions
  - https://www.postgresql.org/docs/18/sql-createtrigger.html
---

# Path C1 commit and erasure enforcement for Story 5.7

## Table of Contents

- [Executive summary](#executive-summary)
- [Problem and constraints](#problem-and-constraints)
- [Options considered](#options-considered)
- [Proposed solution](#proposed-solution)
- [Integration and data flows](#integration-and-data-flows)
- [Operational and security posture](#operational-and-security-posture)
- [Rollout and risks](#rollout-and-risks)
- [Cost and effort](#cost-and-effort)
- [Open questions](#open-questions)

## Executive summary

**Recommend one Dapr actor transaction with two PostgreSQL commit checks.** First, a DBA-owned deferred constraint checks that every new event belongs to the exact head advance and one-step revision advance committed in that transaction. Second, every erasure step carries a one-use, Lifecycle-signed proof in the same actor-state save as its effects. PostgreSQL verifies with a public key and commits consumption with the effects. The proof never becomes readable committed actor state.

The requested decision is approval of this **design for qualification** by the owner acting for both Platform and Lifecycle. That approval would settle the design question in [Story 5.7 — Production Dapr parity](tickets/epic-tenants-and-administrators-are-protected-by-fail-closed-boundaries/tickets/story-accept-production-dapr-parity-on-the-bound-path-c1-profile.md). It would not select deployment pins, establish Dapr conformance, authorize deployment or migration, or turn `G-APPEND` green.

## Problem and constraints

The current candidate checks revision changes when metadata is written. It does not show that every event insert is coupled to that change. The existing Lifecycle capability authorizes actor entry, but writable progress and `sourceErasurePending` are not independent authority at storage. Keep the application check. Add a storage barrier that holds even when a write did not come through the authorized actor method. [December 5 approved requirements](sprint-change-proposal-2026-12-02-story-4-16-path-c1-enforcement.md) · [4.16 candidate findings](tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-append-write-once-conformance-through-enforced-envelope-plan.md#2026-12-02--group-1-follow-up)

Respect AD-5 (owning actor), AD-12 (persisted evidence), AD-24 (custody), AD-26 (qualified profile) and AD-34 (bounded PostgreSQL exception). EventStore uses the ordinary Dapr actor API and never gets provider credentials. Keep per-app physical targets, DML-only runtime access and read-only Admin access. No Dapr fork, application SQL path, new write/policy service, cross-component transaction, or changes to Story 5.4. [Architecture spine](architecture-eventstore/architecture-eventstore.md#invariants-and-rules)

## Options considered

| Option | Strength | Cost or limitation | Disposition |
| --- | --- | --- | --- |
| Same-transaction signed proof and deferred PostgreSQL checks | One actor save, independent issuer, no signing key or network request in the database | Adds a bounded verify-only database extension. Dapr carrier, issuer isolation and error propagation need qualification. | **Recommend for review.** |
| Pre-issued grant in a protected PostgreSQL ledger | Avoids an in-database signature verifier. The effect transaction could consume a prior grant locally. | Needs an independently scoped existing Lifecycle writer and a second ingestion path. The current Lifecycle and aggregate actors share host registration. An app-scoped state component on that host is not an issuer boundary. | Do not select without a proven isolated issuance path and a separate architecture decision. |
| Retain revision checks and the pending/progress guard | No new runtime or custody work | Leaves both December 5 gaps open. Pending progress is not proof of issuance. | Keep the profile unsupported for protected writes if the proposed path cannot qualify. |

## Proposed solution

| Boundary | Responsibility |
| --- | --- |
| Existing Lifecycle authority | Approve the exact next durable transition under existing lifecycle policy. Sign a dedicated, versioned storage proof. Keep issuance authority independent of the Dapr actor-store role. |
| EventStore owning actor | Keep actor-side authorization. Stage the proof with normal progress state and stage the corresponding changes through `IActorStateManager`. Submit one save per bounded erasure step. |
| Stock `daprd` / `state.postgresql` v1 | Transport normal actor upserts and deletes in one actor transaction. Use no custom Dapr header, transaction metadata extension, or second state component for the proof. |
| Platform-owned PostgreSQL guard | Track actual row changes and the durable predecessor in protected, transaction-local evidence. Enforce both checks before commit. Own the completion fence, consumption records and verifier. |

**AC3 — Atomic append and revision.** Group actual row changes by the resolved physical actor target and stream, not by an application batch label. Serialize validation for the stream against the durable predecessor, including the absent-head case. A first protected metadata save commits revision `1`. Each later protected save advances the predecessor by exactly one revision. For append, the set of newly inserted event sequences exactly equals the contiguous interval from the prior head to the new head. For a metadata-only save, the head does not advance. Event replacement, event TTL, missing or extra inserts, and unrelated or multiple metadata replacements do not qualify. Collect facts across statements, then validate at the deferred constraint, regardless of component operation order. A failure rolls back events, metadata, witnesses and coupled state. [Dapr actor transactions](https://docs.dapr.io/reference/api/actors_api/#actor-state-transactions) · [PostgreSQL constraint-trigger timing](https://www.postgresql.org/docs/18/sql-createtrigger.html)

**AC7 — Independent erasure authority.** Use a dedicated proposed Ed25519 signing key for the Lifecycle storage proof. Platform packages a narrow PostgreSQL verify-only function using OpenSSL's Ed25519 verification primitive. The function takes bounded canonical bytes, a signature and the pinned public key. It performs no signing, external calls or policy lookup. Do not treat stock `pgcrypto` as a detached-signature verifier. PostgreSQL obtains approved public keys and revocation state from a DBA-managed catalog. Dapr and the actor-store role receive no signing access. [OpenSSL Ed25519](https://docs.openssl.org/3.5/man7/EVP_SIGNATURE-ED25519/) · [PostgreSQL `pgcrypto` capabilities](https://www.postgresql.org/docs/18/pgcrypto.html)

## Integration and data flows

```mermaid
sequenceDiagram
    participant L as Lifecycle authority
    participant A as EventStore owning actor
    participant D as Stock Dapr sidecar
    participant P as PostgreSQL guard
    L->>A: Proof for one approved transition
    A->>D: One actor save with proof and effects
    D->>P: One PostgreSQL transaction
    P->>P: Verify scope against actual writes and consume proof
    P-->>D: Commit sanitized progress or roll back all changes
    D-->>A: Save outcome
    Note over A,P: On ambiguous acknowledgement, reconcile via fresh owning-actor readback
```

1. **Issue.** Lifecycle obtains verified current progress through the owning-actor boundary and approves one transition. Bind the proof to an immutable profile identity, restore epoch, canonical stream, inventory digest, erasure session, exact action, predecessor revision or explicit absence, cursor, exact bounded delete set or its digest, stable step ID, issuance ID, key generation and validity interval. Preserve actor-side approval and projection-fence semantics. Coordinate issuance and effects in separate actor turns. The aggregate must not request renewal from a Lifecycle turn already waiting on that aggregate. A valid storage proof is not an AD-28 actor invocation credential.
2. **Carry.** Use a write-only proof field on the erasure progress value in the ordinary actor upsert. Include that upsert in each relevant save. The guard verifies the input and removes the proof before storing the row, leaving only a non-authorizing receipt. Events and ordinary metadata keep their format. The actor never uses a cached proof as durable state. Qualify lossless transport to the guard, read shape, cache reconciliation and redaction on the exact selected SDK, runtime and component.
3. **Check and consume.** Compare verified claims with the actual same-transaction effects and protected predecessor. Only effective changes count as evidence. Initialization of authoritative progress, entry to pending, each bounded deletion/progress step and completion each need proof. A pending flag grants nothing. Finalize once per stream per database transaction even if several row triggers fire. Record one consumption per stable step, even when Lifecycle renews the proof with a different issuance ID. Commit consumption, progress and effects together. Completion retains an immutable fence against recreation.
4. **Resume.** After timeout, cancellation or an ambiguous acknowledgement, clear staged cache and perform fresh owning-actor readback. A verified committed receipt permits a no-effect replay result. An unavailable or inconclusive read blocks further effects. A proved uncommitted step may be retried if still authorized. Only Lifecycle can renew an expired proof against the current verified revision and cursor.

## Operational and security posture

- **Role boundary.** Platform keeps fixed-schema guard functions and evidence under a dedicated database owner. The actor-store role cannot alter safeguards, call privileged bookkeeping directly, write consumption entries, or exercise issuer rights. Revoke public execute privileges on privileged helpers and restrict their search path. Do not assume component bootstrap can run with DML-only grants until Platform proves startup and restart against pre-provisioned tables. [PostgreSQL function privilege guidance](https://www.postgresql.org/docs/18/sql-createfunction.html#SQL-CREATEFUNCTION-SECURITY)
- **Issuer custody.** Bind the Lifecycle-only signing identity and verifier-only public-key generations through Story 7.6. The current application capability uses a shared HMAC whose verifier can also compute a MAC. Do not reuse it as the storage proof. Show that the exact co-hosted or composed path does not expose signing through the EventStore sidecar's generic APIs. If existing Lifecycle custody cannot isolate issuance, the candidate fails. [Current actor capability](../../src/Hexalith.EventStore.Server/Commands/TrustedEffectErasureCapability.cs) · [Actor registrations](../../src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs)
- **Failure contract.** Preserve `40001` for otherwise admissible write-once and revision conflicts. Missing append coupling, missing or invalid proof, expired or out-of-scope authorization and TTL are permanent refusals. Require the exact Dapr path to preserve distinguishable outcomes and fail closed on unknown results. Evidence and diagnostics contain bounded reason codes and non-sensitive receipts, never proof bodies, signatures, actor payloads or signing material.
- **Restore.** Bind protected revisions, consumption state, erasure completion fences and actor state to one PostgreSQL consistency point. Align operational state and scheduler state with Story 7.22. A rollback to a point older than a known completion cannot reopen traffic until the completion fence is reconciled. Use a new protected restore epoch before reopening writes so pre-restore proofs cannot authorize restored progress. Reissue only from verified current state. Never downgrade to an unguarded writer.

## Rollout and risks

No rollout is authorized by this draft. After design approval and separately authorized qualification, first bind the platform image, schema/guard/extension digests, roles, keys and selected Dapr identities. Rehearse on the owner-selected profile before Story 5.7 acceptance. Reconcile AD-5/24/26/34, the exception register, the 3.17 inventory and the frozen 4.16 contract only after design selection, with no claim of qualification until proof passes.

| Check | Evidence required |
| --- | --- |
| AC3/AC4 — Coupling | Initial, existing-stream, multi-event and metadata-only controls succeed. Stale, unpaired and mismatched saves do not partially commit. Exercise overlapping writers in both commit orders and vary component operation order. |
| AC7 — Authority and replay | Verify exact-scope controls for every step and denial without independent authority, including during pending. Confirm restart and lost-ack reconciliation. Confirm no proof exposure, no duplicate effect, and no recreation after completion. |
| AC10 — Independent barriers | In a separately authorized disposable rehearsal, existing falsification obligations and both new barrier checks independently distinguish protected outcomes from the corresponding missing barrier. Lawful controls still pass. |
| 5.7/7.22 — Bound production evidence | Check DML-only and read-only grants, guarded initialization on existing history, migration and restore order, key generation changes and fresh multi-host `oq8-postgresql-v1`. Verify logical state through owning actors, not only provider logs or HTTP status. |

Design sign-off is pending with the user acting for Platform and Lifecycle. Platform and Security must then attest to the bound verifier and custody. EventStore owns application assertions and the final handoff to 4.16. Stories 5.16 and 5.17 and the Phase B rehearsal remain separate gates.

## Cost and effort

The principal cost is owning a verify-only PostgreSQL extension across image upgrades, plus restore and signing-key operations. The append hot path adds transaction bookkeeping and a per-stream serialization point, not cryptographic verification. Measure commit latency and contention against the existing Path C1 benchmark. Use the existing gate if one applies to the bound profile, rather than inventing a budget here.

## Open questions

- **Owner approval:** Approve this design for qualification, or reject it and leave protected writes unsupported on the current profile.
- **Platform + Security, before candidate admission:** Select and attest the actual PostgreSQL/OpenSSL build, supported extension packaging, exact Dapr/component tuple and Lifecycle-only signing identity. A failure to bind any of these is a failed candidate, not an alternate authority path.
- **Lifecycle + EventStore, before implementation freeze:** Confirm canonical encoding and interoperable test vectors, proof window and rotation overlap, and which progress fields carry the proof-free receipt without breaking package-only readers.
