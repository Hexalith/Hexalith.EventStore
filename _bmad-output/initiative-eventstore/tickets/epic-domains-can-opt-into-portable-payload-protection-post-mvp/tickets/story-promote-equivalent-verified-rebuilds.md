---
id: 26
type: story
title: "Promote equivalent verified rebuilds"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R6, R9, R10, R14, R24, R25]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [25]
refined: false
hitl: false
risk: high
---

# Promote equivalent verified rebuilds

## Description

A rebuild from zero can recover or select one complete generation across routes without changing delivery history.

**Owner** · Projection rebuild and model owners

**Contracts** · Cold rebuild · GenerationSuccessor, transport.mode, verification.delivery

**Entry gate** · Require current 8.14 approval and predecessor readbacks. Stop on drift. Use only separately authorized synthetic qualification.

## Requirements

Epic 8 · R6, R9, R10, R14, R24, R25

- **26.1** WHEN an authorized rebuild starts, the owner shall stage complete replay privately under all-route fences.
- **26.2** IF any shared or route proof is missing, THEN the owner shall retain the previous complete selection behind the barrier.
- **26.3** WHEN every readback matches, the owner shall select one signed generation successor by CAS.
- **26.4** WHEN promotion acknowledgement is lost, the owner shall recover by reading the same rebuild identity.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 26a · Cold zero replay | Freeze H. Bind stage purpose named-projection, both rebuild ID and target generation, all routes and existing rebuild authority. Run different page sizes and retained horizons | Compare `AggregateReplayer.Replay<TState>` and single ordered delivery with full staged Detail, Processing, Index, Search, shared ownership and freshness. No key, worklist or live page effects. Reject stage fields in normal command or delivery |
| 26b · Crashes | Stop after one route, before marker CAS and after promotion before acknowledgement. Change head, catalog, old selection or target. Race a sibling write during complete tenant inventory proof | Resume or abort private staging. Read one selected marker on every reader, route and freshness receipts and shared inventory. Never expose a partial page. Verify freshness before independent rebuild checkpoint. Delivery history unchanged |
| 26c · Visibility | Fail search or cache readback after promotion, then restore | Only model-owner CAS with every affected model safe at same epoch releases suppression. Last complete generation survives. Bind prior selection, original bridge and unchanged cut to the signed successor. Read back the new generation’s own view root without fabricated completion. Deliver the next ordinary suffix to the selected generation. Preserve prior receipts, tombstones, sequence guards and every neighbor |

Verify: Interrupt staging and promotion and compare selected models and independent checkpoints with ordered delivery. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Race an ordinary cleanup against promotion of a shared index containing another aggregate.
