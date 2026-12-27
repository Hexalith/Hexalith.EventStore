---
id: 19
type: story
title: "Recover destruction under custody fences"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R2, R3, R6, R10, R11, R12, R18]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [18]
refined: false
hitl: true
risk: high
---

# Recover destruction under custody fences

## Description

Independent custody and adopter owners demonstrate one winning decision on the prepared cut and recovery after evidence loss.

**Owner** · Custody, adopter and Server verification owners

**Contracts** · Destruction authority · ReadPreparationAsync, RevokeAsync, VerifyAsync, Certificate, CustodyReceipt, Challenge

**Entry gate** · Require current 8.14 approval and predecessor readbacks. Stop on drift. Use only separately authorized synthetic qualification.

## Requirements

Epic 8 · R2, R3, R6, R10, R11, R12, R18

- **19.1** WHEN custody arbitrates the original nonce, custody shall select exactly one consumed or revoked result by generation and epoch.
- **19.2** IF consumption remains uncertain, THEN the actor shall quarantine at the highest known fence.
- **19.3** WHEN the independent facts match, Server shall permit the first verified command without a subsequent deletion event.
- **19.4** IF evidence is incomplete or contradicted, THEN Server shall withhold every verified context.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 19a · CAS race across restart | Race authorized consume against revoke immediately before, at and after expiry. Lose each reply | Return only phase and authorized opaque preparation and custody operation references through signed read-preparation. Independently compare scope, cut and nonce in restricted owner state. Require the same CAS record for consumption or revocation. Expiry requires revalidation. Only authenticated revoked readback permits CAS release before consumption. Consumed never returns to Live |
| 19b · Deletion and crash | Stop after one controlled synthetic deletion before certificate save. Reconstruct only from original signed positive inventory, durable matching Completed receipt after timely consume and fresh independent absence | Reuse same operation and Verified certificate. Empty retry links original nonempty verified proof. No second delete or new preparation. Unprovable case stays frozen with work. Inject uncertainty from every phase. Retain the highest fence and monotonic watermark. Quarantined exits only to proven Verified or proven never-consumed revoked Live |
| 19c · Independent verifier | Check separate current issuers, exact scope and purpose, complete version sets, all-copy receipts, monotonic external watermark, matching generation, nonce and replica invalidations | Observe Verified only with no remaining copies including derived keys, replicas, escrow, exports, backups and DR. Deny self-attestation, flags, Started alone, max-only audit, revocation, online absence alone, recreation or stale cache. Recheck under non-recreation fence on every attempt, admission, effect and finalization |

Verify: Race consume and revoke, interrupt certificate persistence and verify one deletion or none after restart. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Restore an old application backup after deletion and challenge the independent watermark.
