---
id: 25
type: story
title: "Recover pending and terminal routes"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R2, R3, R6, R10, R23, R24]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [24]
refined: false
hitl: true
risk: high
---

# Recover pending and terminal routes

## Description

Delivery owners recover incomplete named work across crashes without repeating completed effects.

**Owner** · Named projection delivery owner

**Contracts** · Recovery · WorkExtension, RecoverAsync, failures, verification.delivery

**Entry gate** · Require current 8.14 approval and predecessor readbacks. Stop on drift. Use only separately authorized synthetic qualification.

## Requirements

Epic 8 · R2, R3, R6, R10, R23, R24

- **25.1** WHILE routes remain unresolved, EventStore shall retain the activation until exact durable retry handoff or proven completion.
- **25.2** WHEN a transient failure occurs, the scheduler shall persist bounded retry state without dropping work at the attempt cap.
- **25.3** WHEN terminal work needs repair, the scoped owner shall reconcile the original dispatch under a higher fence.
- **25.4** IF an identity conflict persists, THEN the owner shall preserve the conflicting row unchanged.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 25a · Before scheduling | Fail history, return null events, lease miss, transport success alone or lost reply. Race replicas across expiry. Exercise timeout, gap, unavailable proof, busy lease, Retryable and Indeterminate | Read back work by H, ID, F(H), epoch, catalog, pending and terminal sets before handoff. No handoff on dispatch ownership or handler claim alone. Capped exponential delay, due, bounded reason, revision and attempt survive restart. Default saturation 8 still pending on activation 9 |
| 25b · Partial and indeterminate | Advance source while original H pending. Prove same incarnation extension, original reservation and contiguous receipts through K | Resume K+1 under same ID, no sibling replay. Finish H then report Stale and catch up separately. Changed reread stops effects. Reclaim stale lease only with a higher fence |
| 25c · Terminal-only after restart | Discover beyond ordinary pending scans. Repair dependency then invoke RecoverAsync with authenticated owner, expected revision, exact original evidence and model proofs | Read AlreadyProven or CAS Rearmed with same identity. Conflict or Unavailable retains work. Deny wrong owner, reset, forced success and generic dead-letter replay. No dependence on an unwired Operations sink |

Verify: Restart after the attempt cap and rearm a terminal route under scoped authority. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Crash after retry save but before outbox acknowledgement and prove single ownership on restart.
