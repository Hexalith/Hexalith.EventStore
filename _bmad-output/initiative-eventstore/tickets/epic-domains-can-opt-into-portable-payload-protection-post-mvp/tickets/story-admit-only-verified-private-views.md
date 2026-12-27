---
id: 20
type: story
title: "Admit only verified private views"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R2, R3, R6, R9, R10, R12, R19]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [19]
refined: false
hitl: false
risk: high
---

# Admit only verified private views

## Description

Current independent evidence permits only two purpose-bound views of the original bytes at authenticated SDK boundaries.

**Owner** · Server and DomainService owners

**Contracts** · Verified views · BuildViewAsync, AdmitAsync, Admission, encoding, transport

**Entry gate** · Require current 8.14 approval and predecessor readbacks. Stop on drift. Use only separately authorized synthetic qualification.

## Requirements

Epic 8 · R2, R3, R6, R9, R10, R12, R19

- **20.1** WHEN full source and evidence match, Server shall derive owned bytes only from the committed occurrences.
- **20.2** WHEN private delivery arrives, DomainService shall validate the complete authenticated request before deserialization or upcast.
- **20.3** IF the envelope or purpose differs, THEN DomainService shall reject the entire batch before handler entry.
- **20.4** WHEN an owned view leaves scope, the owner shall clear its sensitive buffers before release.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 20a · Byte oracle | Rebuild the complete chain from stored bytes against F(B) and the frozen F(H) before emitting any view. Verify ordinary siblings and suffix normally, match attested digests literally, recompute masks and hash both outputs independently using contract framing | Match exact path, key version and stored wrapper token hash. Replace only exact approved wrapper tokens with UTF-8 null. Preserve all remaining bytes, array positions, lineage and original storage. Reject overlapping paths, aliases, non-NFC, ambiguous indices, case changes, duplicate members and output drift. Never hash a substitute as original |
| 20b · SDK admission | At /process and /project/v2 check exactly one X-Hexalith-Verified-Replay-V1, unpadded base64url framed Admission dot signature, exact uncompressed body hash, pinned key, caller, audience, request, mode, routes and current fence | Require fresh operation-specific authority independent of the public proof and recheck actor or owner fence equality on write. Reject wrong purpose, public extensions, unsolicited or stripped proof, duplicate header, over 8192 bytes and reused nonce. Challenge and Admission each require single use, trusted issuedAt ≤ now < expiresAt and lifetime ≤30 seconds. Refresh only unchanged facts |
| 20c · Mapping | Send command json with original carrier or named affected json-redacted and ordinary lifecycle json. Alter protected origin, inject native or sealed status, unknown type, drop, null or empty object | Validate typed complete history before first effect. Use detached known v1 validation for named evolution, then restore exact handler bytes. Refuse lossy conversion, invented authority or second unprotect. Inspect buffers after success, failure and cancellation |

Verify: Change one signed input on each route and check that no handler or write runs. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Replay the same fresh nonce concurrently against separate SDK replicas.
