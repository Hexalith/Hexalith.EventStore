---
id: 14
type: story
title: "Approve replay supplements and independent vectors"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R1, R2, R6, R9, R10, R12, R13, R14]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [13]
refined: false
hitl: true
risk: high
---

# Approve replay supplements and independent vectors

## Description

Named owners decide both supplements against the agreed scope and independent reviewer fixtures. Only a complete approval packet can unlock the retained provider work.

**Owner** · Architecture and independent Test reviewer

**Contracts** · Spine impact · records, encoding, verification, state, limits, failures

**Entry gate** · Require 8.13 scope decisions. Produce detached evidence only.

## Requirements

Epic 8 · R1, R2, R6, R9, R10, R12, R13, R14

- **14.1** WHEN scope is agreed, Architecture shall issue the two detached normative supplements or successors in the register.
- **14.2** WHEN fixture inputs are frozen, an independent reviewer shall reproduce every expected byte and disposition without the implementation under test.
- **14.3** WHEN evaluating readiness, Test shall bind approved cost measurements and commands to those exact bytes.
- **14.4** IF a required decision or vector fails, THEN EventStore shall deny all dependent implementation.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 14a · Independent oracle | Encode all 14 ordered records including nested preambles, absent and present options, non-ASCII, set ordering, exact null spans, both view hashes, six signature purposes, E/F and both fingerprint chains | Check strict UTF-8 length frames, fixed hashes, big-endian integers, exact nesting and pinned RSA PKCS#1 SHA-256 purpose keys. Compare framed bytes, signature verification, refusal codes and durable state transitions to separately authored fixtures. Preserve inherited codec tags and V001–V138 |
| 14b · Negative corpus and failure mapping | Vary one field, encoding, key purpose, nonce, role, time edge, mask, retained overlap, crash point, epoch or limit per case | Reject duplicates, unknowns, invalid lengths and stale authority before effects. Link expected state and counters to each vector |
| 14c · Detached review | Remove one OD or substitute one fixture after signing | Recomputed digests invalidate the packet. Only complete current decisions with independent review and explicit implementation scope permit 8.15 |

Verify: Recompute every approval digest and replay both accepted and rejected vectors with the independent oracle. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Have a second reviewer reproduce the vector manifest without product serializers.
