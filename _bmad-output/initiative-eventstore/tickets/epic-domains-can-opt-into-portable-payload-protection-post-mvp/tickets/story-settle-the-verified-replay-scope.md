---
id: 13
type: story
title: "Settle the verified replay scope"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R1, R2, R6, R9, R10, R12, R13]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [4, 5, 12, '1.14', '1.15', '1.16', '1.17', '1.18', '1.19', '4.1', '4.2', '4.3', '4.4', '6.3', 6.5b, '6.6']
refined: false
hitl: true
risk: high
---

# Settle the verified replay scope

## Description

The EventStore product owner brings the cold command refusal (F2) and named projection refusal (F3) to one scope review for [Parties Story #9](../../../../../../parties/_bmad-output/backlog/story-implement-erasure-requested-worker-seam.md). Test must reproduce both on the same selected baseline. Named owners decide whether to prepare the two supplements in [8.14](story-approve-replay-supplements-and-independent-vectors.md). This story grants no implementation authority.

**Review state · 2026-12-27.** Prerequisites checked. Baseline selection, isolated fixture authorization, both runs, independent review and all new owner decisions remain outstanding. AD-37 is proposed. Parties #9 remains blocked.

## Requirements

- **13.1 · R1, R9, R13** WHEN owners select a baseline, Test shall bind both runs to one reproducible source, package, host and fixture manifest before product changes.
- **13.2 · R2, R12** IF the live control cannot prove protected persistence under the intended authority, THEN Test shall stop before key loss.
- **13.3 · R6, R10, R12** WHEN the first bound command reaches a cold actor after synthetic key loss, Test shall record the first refusal or unexpected outcome for each production reader.
- **13.4 · R6, R10, R12** WHEN Test requests delivery after synthetic key loss, Test shall trace the first stopping point or actual effect for each ordinary and named path.
- **13.5 · R13** IF a path is unexercised or differs from the recorded refusal, THEN Architecture shall withhold scope pending a new trace and owner review.
- **13.6 · R13** WHEN both traces are available, Product shall collect a signed, detached scope disposition from each responsible owner for every scope item below.
- **13.7 · R13** IF a decision is missing, unsigned, refused, incomplete, conflicting or stale, THEN EventStore shall retain the existing stop rules pending fresh evidence and consent.
- **13.8 · R13** IF a bound input or authority changes, THEN EventStore shall suspend dependent work until the affected owners renew their decisions.
- **13.9 · R13** WHEN every scope disposition is affirmative and current, Product shall limit the handoff to supplement preparation in 8.14.

## Invariants & Boundaries

Keep `Parties:Erasure:PostShredDeliveryQualified=false` in every deployment, protection on and folded snapshots off. Leave the separate `Enabled` switch unchanged (default true). Preserve monitoring, eligible post-deletion cleanup and readiness. Only a separately authorized isolated synthetic fixture may exercise destruction. Parties retains policy, keys, certificate, cleanup and models. EventStore has no custody write or destroy authority.

Preserve authentication, tenant isolation, original bytes, digests, positions, source proofs, independent identity history, ordinary typed unreadability and sealed v2 guards. No engine activation, migration, public route, production grant, rollout, release, G5, full-erasure claim or consumer acceptance. Neither path ships alone.

## Verification

### Check the baseline before running

- All 16 declared predecessors were done in the [initiative](../../tickets.toml) at EventStore `85db07080e29cb22b97965fd8706e7fd4163a446`. They cover 8.4–5 and 8.12 protection, 1.14–19 SDK delivery, 4.1–4 integrity, 6.3 cost and 6.5b/6.6 evolution. Apply the [inherited limits](../verified-replay-decisions.md#inherited-work-and-collision-boundaries) even on done rows.
- Recomputed both complete UTF-8/LF file hashes, the three normative regions pinned in contract 1.0.0 and the effective authority via the 8.5 lifecycle amendment and 8.12 revision 5. All match [Evidence to bind](../verified-replay-decisions.md#evidence-to-bind). Revision 5 covers only the owner-controlled Kubernetes test cluster. Repeat at selection and every handoff. Preserve frozen bytes, fixtures and signatures.
- The inspected revision differs from the proposal source and reinspection, including Admin changes and Contracts friend access. Server replay sources match the proposal revision. Parties `6ab8ae75d79afec3f6d4c4c3f2d8c84813748c79` also differs from the historical fixture. Its checkout differs from recorded Builds, Platform and Tenants gitlinks. The checked-out Builds catalog defaults to 7.7.0 versus 8.0.0 at the recorded Builds revision. Neither establishes loaded versions. Reconcile with owners before running. No pin changes or local overrides.
- Bind exact revisions and scoped diffs, package versions, assembly hashes and provenance, Builds seed, Platform host/extension selection, Dapr profile, SDK, active route catalog, provider and custody identities, fixture digests, authorization and commands. Keep the candidate separate. Record unavailable bindings as blockers.

### Reproduce the baseline refusals

The [historical receipt](../../../../../../parties/_bmad-output/backlog/story-implement-erasure-requested-worker-seam-result.md#exact-eventstore-blocker) covers Parties `902bf76e` with EventStore 7.6.0 (`7642e92e54ded6f5337a0ab8f86929b34c1ce515`). Its `AssertColdReadBlockerAsync` probe checks a test actor and creation batch only. Use the [Server test anchors](../verified-replay-coverage.md#regression-rows) for component checks before live runs. Exclude substituted routing, redaction, projection input, direct domain calls, tag inspection and topology health as proof.

| Case | Authorized stimulus on the unmodified package-only host | Required observation |
| --- | --- | --- |
| 13a.1 · Live control | Use separate synthetic scopes. Persist serialized protected creation at sequence one with a non-engine `json+pdenc-v1` / `parties-aes-gcm-json-fields` provider, separate identity history and ordinary siblings. Restart. Submit `EraseParty`, respect grace, then submit `BeginPartyErasure`. | Read back ciphertext, carrier, original digest, source, live readability and matching writer, cold reader and projector custody. Confirm no plaintext sentinel, committed `PartyErasureStarted` and Begin `Completed`. Confirm live delivery through Start for both routes. Reject no-op, domain-only, split, mixed or unverifiable protection before loss. |
| 13a.2 · F2 | Evict actor and provider caches. Submit `MarkPartyEncryptionKeyDeleted` with no prior deletion event. Use independent cold scopes with distinct command ULIDs for unpinned and matching caller-pin runs. | Trace the actor check before `EffectiveEvents` and the logical reader’s own provider and digest checks. A pin supplies no callable upcasters. Expect `ProtectedDataUnreadableException` at sequence 1 with `KeyInvalidatedOrDeleted`. Record the actual first stop, including digest, pin or `ErasedReplayMismatch` failures. No domain execution, new event, false completion or publication. Read back Start as head and retained work after restart. |
| 13a.3 · F3 | Independently exercise ordinary distribution and the active `party-detail` and `party-index` catalog after synthetic loss. Request authorized redelivery of the committed prefix from sequence one under its original identity. Preserve live checkpoints. | Expect sequence 1 `KeyInvalidatedOrDeleted`, null ordinary events and return before dispatch. Trace guard and mapped branches that can run first, coordinator ownership and actual `/project/v2` reachability. Record any `history_unavailable` translation. Read both routes’ receipts, lifecycle, leases and pending or terminal work across restart. Expect no handler effects, model change, checkpoint advance or false success. |
| 13b · Decision review | Deny wrong tenant or workload. Compare ordinary, nonparticipant and sealed controls. In review copies, change one digest, remove a signature or omit an owner. | Denial precedes lookup. Existing behavior holds. A stale or incomplete packet cannot advance. |

Verify: Repeat the live control for each scope. Before either F2 or F3, require the separate synthetic authorization, committed Start and successful Begin. After synthetic key loss, confirm a scoped durable `Verified` certificate and independently verified absence for every relevant key version before probing. Never repeat deletion to check the outcome.

Use the real gateway and Dapr actor. Send `POST /api/v1/commands/bound/workload` and poll `GET /api/v1/commands/status/workload/{tenant}/{messageId}` with unbound `eventstore:command-submit` and `eventstore:command-status` assertions respectively and matching `BoundWorkloadCommandProof` signatures. Compare status to owner readbacks. Never infer noncommit from a missing reply or destruction from unreadability.

For F3, confirm a sequence-one read on the active path. Rebuild evidence alone cannot stand in for delivery. An already-current or tail-only result leaves reproduction open. Never manufacture the suffix blocked by F2. Apply the [common evidence rules](../verified-replay-coverage.md#common-evidence-rules) to each case. Record exact commands, run identity, executed/pass/fail/skip counts (no skipped acceptance cases), before/fault/restart/final readbacks, unchanged neighbors, privacy checks and teardown. Keep sensitive evidence restricted. Report only bounded codes, counts and sequence numbers in diagnostics.

### Decisions awaiting owners

All rows are pending. Apply the full [blocking decisions](../verified-replay-decisions.md#blocking-decisions) to each. In 8.13 record the permitted scope or refusal. Reserve normative approval and independent vector verification for 8.14.

| Responsible owners | Required disposition |
| --- | --- |
| Product, EventStore, Architecture | Paired post-MVP scope, AD-37 index, retained custody, FR37/NFR19, AD-13/19/20/23/30 and separate erasure facets. Explicitly reconcile AC1. Contract lists persistence only. Keep all 20 cells plus cold and refusal controls from the proposal. |
| Architect, Security Reviewer, EventStore, Release, Operations, Parties maintainer, Test Architect and independent vector reviewer | Protection supplement covering omitted-engine selection and the authenticated F2/F3-only exception to the read stop including V119. Renew OD-01 API/risk, OD-02 threats/vectors, OD-03 custody, OD-04 packaging, OD-05 adopter/rollback and OD-06 independent compatibility/traceability. Preserve V001–V138, binary unprotect and v1 integrity. |
| Epic 6, Architecture, Test, SDK, projection, model and evolution owners | FR33-C4/NFR8 successor for writer 3, schema and row equality, full replay versus tail, dual receipts, private pre-upcast admission, epoch invalidation, read suppression, promotion, recovery, workloads, commands and thresholds. Retain writer 2 and W0–W6 elsewhere. |
| Security, Platform, Gateway, Lifecycle and Operations | AD-24/26/28/33/34/36 caller and operation inventory, trust, fallback denial, fences, revocation, independent all-copy custody, replica invalidation and restore watermark. |
| Actor, publication, persistence, Platform and projection owners | Atomic obligations versus scheduling, crash discovery, conditional writes, old-writer exclusion and compatible purge. Bind 4.16 Path C1 feasibility and 6.4 cost evidence before storage changes. Coordinate exact revisions with 8.7. |
| Parties, SDK and model owners | Schema, field mapping, protected origin, bounded suffix, transitions, independent identity custody, Processing retention, search hashes, worklist repair, generation barriers and safe release. |

Require versioned decisions for manifest/capability exchange, signed resource and challenge lookup, canonical evidence references, barrier receipts, cross-replica nonce use, trusted time and refresh, recovery and purge. Resolve the current metadata budget and changed epoch at equal head, checkpoint and Start with suppressed reads. Refuse overflow. Negotiate additive changes. Changed signed semantics or field order require a new major and replan.

Each signed decision must be separate from the proposal and bind the owner’s name, role, authority, UTC, exact scope and source, normative hashes, evidence and fixture digests, disposition, residual risk and permitted next action. Record independent review separately. Historical signatures cannot transfer. Require both approved supplements, independently reproduced positive and negative vectors and explicit implementation scope in 8.14 before 8.15 or any dependent implementation.

Preserve the [joint qualification and separate release and consumer gates](../verified-replay-coverage.md#release-and-consumer-handoff), including EventStore qualification on one candidate, Release approval, Builds catalog and seed verification, CiCd delivery, Platform qualification of the isolated route and Parties adoption. Production grants remain separate. Parties still owes live two-party REQ-12, regression and privacy evidence, fresh independent high-depth review and explicit owner acceptance.

## References

- Parent — [Epic 8](../epic-domains-can-opt-into-portable-payload-protection-post-mvp.md#requirements), R1, R2, R6, R9, R10, R12, R13
- Proposed architecture — [AD-37 v1.1.0](../arch-epic-post-shred-replay/arch-epic-post-shred-replay.md#codebase-grounding), production blockers and owner gates
- Contract — [Private v1.0.0](../arch-epic-post-shred-replay/contract.yaml), defaults, verification, limits and acceptance
- Consumer — [Parties handoff](../../../../../../parties/_bmad-output/initiative-parties/handoff-eventstore-post-shred-replay.md#reproduce-the-two-refusals), baseline and six acceptance criteria

## Notes

- High risk because a false positive could authorize irreversible loss or expose protected data. Additional check — independently compare the historical fixture with each actual host and confirm which branch read the protected prefix.
