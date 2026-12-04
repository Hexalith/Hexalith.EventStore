---
title: 'Pin EXT-PROTECTION-1 owner qualification admission'
type: 'bugfix'
created: '2026-12-03'
status: 'in-review'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The EventStore owner verifier can accept an incomplete or ambiguous commitment, invoke Live with arguments other than the approved command, and parse different profile or plan bytes than it hashes. Irreversible-erasure fallback can accept an authority binding for a different occurrence or key reference.

**Approach:** Require one complete protection commitment and the exact supported Live command before installed work. Validate and parse the same captured plan and profile bytes. Match erased replay against the original persisted event or snapshot occurrence and key reference before using the erasure witness. Keep exact-original recovery separate from qualification and leave the installed contract, plan, and MVP custody deferral unchanged.

</frozen-after-approval>

## Implementation Notes

- Check the exact repository roots rather than allowing Git to resolve a parent's checkout. Ignore commented and fenced sample register rows.
- Reject mismatched installation census identity before enrollment. Runtime binding of that census to the loaded producer still belongs to Platform.
- Capture and validate replay recovery originals once before comparing the independent inventory and forwarding lookups.
- Keep the authorized legacy opaque snapshot path unchanged.

## Review Triage Log

- Register provenance — external. The register is an owner-accepted input, not a document the standalone verifier can authenticate. Platform joint admission binds the exact accepted register hash to its independent current signed proof.
- Paired Git roots — fixed. A nested directory cannot cause Git to reuse one checkout as both owners.
- Loaded runtime versus census — Platform follow-up. The verifier rejects a mismatching census before effects. The installed Platform role must independently correlate that census to its current producer, not rely on the later observations.
- Original recovery reads — fixed. The same parsed originals are used in both inventory validation and lookup.
- Snapshot descriptor — compatibility boundary. Platform's `ErasureRootLoop6SnapshotTests` explicitly covers the historical optional descriptor, including after permanent custody loss. Rejecting every null descriptor locally would break that supported path. Distinguishing an authenticated legacy absence from an unavailable current descriptor needs an explicit cross-repository result from the source adapter.
- Inactive Markdown — fixed. Fenced or commented rows cannot act as the accepted record. The literal command has one documented quoting form.
