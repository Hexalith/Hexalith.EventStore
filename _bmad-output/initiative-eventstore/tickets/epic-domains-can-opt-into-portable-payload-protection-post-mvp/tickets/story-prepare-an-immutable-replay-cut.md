---
id: 18
type: story
title: "Prepare an immutable replay cut"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R6, R10, R12, R14, R17, R18]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [17]
refined: false
hitl: false
risk: high
---

# Prepare an immutable replay cut

## Description

Eligible streams acquire a reversible freeze and a signed commitment to both route histories before custody may consume it.

**Owner** · Aggregate actor and projection owners

**Contracts** · Prepare and freeze · PrepareAsync, Preparation, Bridge, state.transitions

**Entry gate** · Require current 8.14 approval and predecessor readbacks. Stop on drift. Use only separately authorized synthetic qualification.

## Requirements

Epic 8 · R6, R10, R12, R14, R17, R18

- **18.1** WHEN committed Start and terminal Begin success match, the actor shall freeze the exact scope at B under durable request admission.
- **18.2** WHEN all barriers hold, the actor shall sign one immutable preparation covering every occurrence and route.
- **18.3** IF any owner cannot confirm convergence, THEN the actor shall withhold the preparation reference.
- **18.4** WHEN an exact prepare repeats, the actor shall return the same committed root after fresh readback.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 18a · Before consuming | Require server-resolved committed Start, matching workflow and terminal status. Block mutation, rotation, recreation and old dispatch across replicas. Require custody, model, visibility, cache and search barriers. Inject outstanding publication, lease, reservation, effect, retry, batch, rebuild or incomplete route | Read Freezing, no usable root or deletion. Require proof of abort before release. Preserve business Start |
| 18b · Live verification | Re-read all events, authenticate every original, require at least one protected field, full positive custody inventory including unused versions and two write-free dry folds | Read back exact RFC 6901 paths and ordered per-field versions and wrapper hashes, original digest, Matched, E(i), F(B) and both predicted output commitments. Reject any non-nullable mapping that cannot fold |
| 18c · Route bridge and crash | For each actual codec compute live and predicted safe vectors from ComputeInitial, ComputeEvent and Extend. Require C=B with matched Idle, generation, model, batch, floor, every retained receipt, complete ID set and no ambiguous manifest | Bind row revision, epoch, catalog and both roots. Commit actor-private workflow/epoch chunks via one frozen root save with expected cut. Ignore orphan chunks after crash. Bind nonce and expiry only after matched custody and barrier receipts. Prove the single phase pointer under competing preparations. Use the 8.14 commitment oracle for predicted bytes, without private delivery. Return PreparedReference only on matched readback. Changed cut conflicts |

Verify: Read back the immutable root, both route bridges and suppression fences across an interrupted preparation. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Swap two live receipts with the same final sequence and check that preparation fails.
