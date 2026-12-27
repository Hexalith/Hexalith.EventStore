---
id: 16
type: story
title: "Fence verified replay storage"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R6, R9, R10, R12, R16]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [15, '4.11']
refined: false
hitl: true
risk: high
---

# Fence verified replay storage

## Description

Platform and persistence owners qualify conditional saves and downgrade refusal on an isolated store for the bound hosts.

**Owner** · Persistence and Platform owners

**Contracts** · Compatibility and rollback · state.protocol, limits, DeliveryExtension, WorkExtension

**Entry gate** · Require current 8.14 approval and predecessor readbacks. Stop on drift. Use only separately authorized synthetic qualification.

## Requirements

Epic 8 · R6, R9, R10, R12, R16

- **16.1** WHEN an isolated cutover rehearsal begins, Platform shall fence every incompatible reader and writer before selecting the new protocol.
- **16.2** WHEN accessing delivery state, the owner shall require the global marker and matching scope binding on every access.
- **16.3** WHEN an actor saves protected changes, the store shall enforce the approved revision increment.
- **16.4** IF the selected profile cannot protect new records, THEN Platform shall deny enrollment.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 16a · Precondition | Require 4.16 owner-approved C1 enforcement for the new keys and freeze transitions, a pinned 6.4 writer 2 baseline and the 8.14 approved successor interfaces plus maintenance authorization for isolated rehearsal | Inventory stores and fleet, quiesce writers, verify backup readback, compatible readers first. Refuse mixed old actors including those ignoring new keys |
| 16b · Dapr owner saves | Exercise global schema 1 writer 2 baseline, then global schema 2 writer 3 and enrolled row schema 3 with exact activation | Read marker, epoch, original row fields and extensions after restart. Untouched scopes retain ordinary or guarded semantics. Missing proof stays missing |
| 16c · Competing replicas | Inject stale revision, raw sidecar rewrite, fabricated erasure progress and insert without metadata on isolated qualification profile | No unauthorized durable mutation. Valid actor change increments StateRevision by exactly one in the same save. Profile loss never sets SourceErasurePending or erases source. Verify phase, chunk, root, source and work fences with contract fixtures. Recheck real transitions in 8.18–8.25 without cross-store atomicity |

Verify: Try an obsolete writer after cutover and inspect marker, source, phase and revision before and after restart. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Restore an obsolete marker under an otherwise current scoped row and retry from another host.
