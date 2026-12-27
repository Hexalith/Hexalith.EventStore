---
id: 17
type: story
title: "Inspect protected history before loss"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R3, R6, R9, R10, R12, R15, R17]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [16]
refined: false
hitl: false
risk: high
---

# Inspect protected history before loss

## Description

On the fenced store a writer proves protected persistence and the adopter can check complete history eligibility without modifying it.

**Owner** · Server persistence owner

**Contracts** · Live verification · InspectAsync, Occurrence, Field, Cut, limits

**Entry gate** · Require current 8.14 approval and predecessor readbacks. Stop on drift. Use only separately authorized synthetic qualification.

## Requirements

Epic 8 · R3, R6, R9, R10, R12, R15, R17

- **17.1** WHEN a serialized response arrives, EventPersister shall validate its exact schema and live byte round trip before staging any enrolled batch.
- **17.2** WHEN protecting a new occurrence, the writer shall retain the original application digest under ordinary v1 semantics.
- **17.3** WHEN InspectAsync runs, Server shall report eligibility from authoritative full source and reserved suffix capacity without side effects.
- **17.4** IF any position cannot be independently verified, THEN Server shall withhold eligibility.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 17a · EventPersisterTests and live actor | Submit typed and ISerializedEventPayload creation, independently retained identity and ordinary siblings before any request | Restart and compare protected bytes, exact carrier, metadata, source-v1, positions and digest. Require EventLogicalDigest.RequireMatching on authenticated originals, exact JSON round trip and no stored plaintext sentinel |
| 17b · Policy and identity | Toggle extra marker, unprotected selected value, unknown field, lossy serialization, ambiguous type, missing key version or expired identity grant | No staged batch. Enforce shared serializer and full, short, unique longest delimiter suffix resolution. Require a dedicated identity adapter with independent grants, expiry, custody and digest outside generic routing. Exercise json+identity-history-v1 with party-actor-history-v1 in the adopter fixture only. Never skip |
| 17c · InspectAsync twice | Read single incarnation, floor 1, contiguous sequence, unique IDs, stable head, ETag and revision around each pass. Vary anchor, metadata, trace, trim, legacy digest, source erasure and maximum suffix | EligibleForPreparation only with complete provenance and capacity. Otherwise Ineligible or Unavailable. No changed state or consumption grant. Historical ordinary reads unchanged |

Verify: Write a serialized mixed stream, restart, inspect and repeat with a missing digest. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Repeat qualification with a valid historical GUID on read and an invalid GUID on new write.
