---
id: 24
type: story
title: "Complete named delivery by durable effects"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R6, R9, R10, R12, R22, R23]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [23]
refined: false
hitl: false
risk: high
---

# Complete named delivery by durable effects

## Description

Reconciled history reaches every requested handler through the real SDK and only proved effects advance a route.

**Owner** · Named coordinator and model owners

**Contracts** · F3 dispatch · transport.projection, DeliveryExtension, verification.delivery

**Entry gate** · Require current 8.14 approval and predecessor readbacks. Stop on drift. Use only separately authorized synthetic qualification.

## Requirements

Epic 8 · R6, R9, R10, R12, R22, R23

- **24.1** WHEN a verified route needs delivery, the coordinator shall send the full admitted history to the exact pending named subset.
- **24.2** WHEN each route responds, the coordinator shall require proof of every primary and secondary effect.
- **24.3** IF the response set is malformed, THEN the coordinator shall withhold advancement of the affected batch.
- **24.4** WHEN completion proof holds, the owner shall advance both roots and the contiguous route checkpoint in one fenced CAS.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 24a · Wire and dispatch | Trace ProjectionUpdateOrchestrator through ProjectionEventWireBuilder, NamedProjectionDispatchCoordinator and DomainProjectionDispatcher on /project/v2. Exercise guard, mapped and ordinary selection | Ordinal named subset, head MessageId, immutable catalog and full 1..H verified before any branch. No sequence-only, tail, native-only, mapped bypass or legacy fan-out. Prefix is fold context only. For B=C=3,H=4 preserve the three old receipts, advancing both chains with event four only after all route effects. Prove actual selected plan |
| 24b · Two handlers | Complete one, fail sibling after model CAS before secondary reconciliation. Return missing, duplicate, malformed and unrequested outcomes | Persist only proved Completed or AlreadyCompleted under same reservation. Require model, batch, shared index, search, cache and worklist receipts. Active duplicate coalesces. Exact completed duplicate adds zero effects. Changed manifest conflicts. Failed sibling stays pending |
| 24c · Finalization | Recheck source, watermark, lease, epoch, immutable manifest and selected model at reservation, application and finalization. Crash after IdleBindingPending | Keep C and reservation until owned lease release, actual Idle L1 and L2=L1 within model proof. Resume same fence without handler calls. CAS then reread row and L3. Only matching lifecycle revision yields Current. Competitor defers or invalidates exact fence |

Verify: Fault one sibling after model save and inspect both delivery rows and all secondary effects. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Invalidate the persisted Idle revision between the second read and completion readback.
