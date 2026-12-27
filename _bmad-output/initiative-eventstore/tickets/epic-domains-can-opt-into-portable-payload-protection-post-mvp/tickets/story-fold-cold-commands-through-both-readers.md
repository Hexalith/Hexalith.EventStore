---
id: 21
type: story
title: "Fold cold commands through both readers"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R2, R3, R6, R9, R10, R12, R20]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [20]
refined: false
hitl: false
risk: high
---

# Fold cold commands through both readers

## Description

An authorized command folds the verified view on a cold actor through either production reader while external reads remain protected.

**Owner** · Gateway, actor and SDK owners

**Contracts** · F2 cold command · Admission, transport.command, verification.source

**Entry gate** · Require current 8.14 approval and predecessor readbacks. Stop on drift. Use only separately authorized synthetic qualification.

## Requirements

Epic 8 · R2, R3, R6, R9, R10, R12, R20

- **21.1** WHEN a workload submits or polls, Gateway shall verify the distinct operation and principal bindings before state access.
- **21.2** WHEN the actor receives authenticated origin, the actor shall admit one complete disposable history from sequence one.
- **21.3** IF any page or effective event conflicts, THEN the actor shall refuse before exposing the first event.
- **21.4** WHEN the opted-in domain receives the admitted command, the domain shall fold the typed history once under existing write guards.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 21a · Gateway and router | POST /api/v1/commands/bound/workload and GET /api/v1/commands/status/workload/{tenant}/{messageId} with unbound eventstore:command-submit or eventstore:command-status assertion plus matching BoundWorkloadCommandProof | Verify issuer, audience, channel, lifetime, caller/domain catalog and canonical tenant through admission and recovery. Reject bearer, crossed signatures, ambiguous grants, wrong actor/workflow or unauthorized command before lookup or disclosure |
| 21b · AggregateActorTests and DaprLogicalEventReaderTests | Evict actor and provider caches. Compare EnsureEventsReadableForDomainAsync unpinned with DaprProductionLogicalEventReader → DaprLogicalEventReader pinned pages at 256 and 257 | No snapshot. A pin supplies no callable upcasters. No unverified effective fallback on either actor replay branch. Match every EffectiveEvents entry one-to-one to registry, sequence, source and view. Read unchanged original history. Reject stale or missing required pin, extra hop, altered last page, partial proof or fallback |
| 21c · Real /process | Fresh command admission with MessageId, empty routes and no staging identifiers. Strict json, metadata 1, no contract or payload stamp | Preserve carrier and protected-origin guard. One domain invocation per admitted execution, typed nulls only, no profile recovery. Reject ordinary writes and unregistered transitions. Keep manual and snapshot replay separate |

Verify: Evict both caches and compare complete domain inputs with and without a registry pin. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Substitute an effective event with a matching sequence but different lineage on the last page.
