---
id: 23
type: story
title: "Reconcile named history across key loss"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R6, R9, R10, R14, R22]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [22]
refined: false
hitl: false
risk: high
---

# Reconcile named history across key loss

## Description

Projection workers reconcile the committed cut against both fingerprint histories before real dispatch.

**Owner** · Projection history owner

**Contracts** · F3 history · Bridge, DeliveryExtension, verification.comparison and current, limits

**Entry gate** · Require current 8.14 approval and predecessor readbacks. Stop on drift. Use only separately authorized synthetic qualification.

## Requirements

Epic 8 · R6, R9, R10, R14, R22

- **23.1** WHEN a named route is genuinely current, the coordinator shall return AlreadyCurrent with zero event reads, writes or effects.
- **23.2** WHEN the epoch changes, the coordinator shall require verified full-prefix reconciliation before any dispatch branch.
- **23.3** IF either chain conflicts, THEN the coordinator shall preserve the original delivery evidence.
- **23.4** IF a gap exists, THEN the scheduler shall retain the unresolved suffix.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 23a · Current versus changed | Check marker, two stable source samples, actual Idle, selected model, extension, C=H, catalog, bridge, epoch and current watermark. Test empty and same-head change H=C=B | Inspect the 8.14 cost counters for current versus changed epoch. Current has no handler call. Empty remains Unknown. Unavailable proof withholds Current. Changed epoch verifies barrier and bridge without reapplying a batch or marking stale output current |
| 23b · Three history paths | Exercise ProjectionSourceGuardHistoryReader including overlap, EventStoreProjectionDeliveryHistoryReader and ProjectionDeliveryRetryWorker recovery with v1 and position-sensitive v2 independent of endpoint | Rebuild F(1..H), exact cut at B and safe vectors. Use ProjectionDeliveryIdempotencyCoordinator and ProjectionDeliveryReconciler with exact row extension equality. Compare original live hashes through B plus ordinary suffix at C to every retained overlap, floor and all CompletedMessageIdDigests. Compare parallel actual safe chain through C. Preserve inherited codec bytes and tags |
| 23c · Fault matrix | B=C=3,H=4 then C>B. Mutate one byte, identity, order, version, carrier, digest, position, attribution, timestamp offset, lineage, catalog, generation or proof at a time. Exercise horizon and one beyond | delivery_identity_conflict leaves original row, retry, markers and checkpoints intact. delivery_gap blocks later effects. Require retained exact prefix and ID or authenticated full reconciliation for lower heads. No manufactured guard authority |

Verify: Compare both codecs over the same protected cut and inject a changed overlap on each reader. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Change only a v1-omitted global position and require the source proof to fail.
