---
id: 28
type: story
title: "Qualify both paths for the release owners"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R1, R6, R7, R8, R9, R10, R12, R13, R14, R26, R27]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [27, '3.18']
refined: false
hitl: true
risk: high
---

# Qualify both paths for the release owners

## Description

Test and release owners evaluate cold replay and named delivery together on one isolated package candidate and return the evidence to each owner.

**Owner** · Test and Release owners

**Contracts** · Qualification matrix and release handoff · acceptance and limits

**Entry gate** · Require current 8.14 approval and predecessor readbacks. Stop on drift. Use only separately authorized synthetic qualification. Require resolved 4.16 enforcement evidence for the tested profile, the current 6.4 comparison runs, 5.14 scoped trust proof and the test host owner receipts. Keep production parity and deployment approvals separate.

## Requirements

Epic 8 · R1, R6, R7, R8, R9, R10, R12, R13, R14, R26, R27

- **28.1** WHEN the isolated package host runs, Test shall execute every matrix cell against one exact candidate with zero skipped acceptance cases.
- **28.2** WHEN assessing cost, Test shall record the approved measurements separately for current and changed representations.
- **28.3** IF either path lacks durable proof, THEN Release shall withhold the combined capability.
- **28.4** WHEN results are assembled, Release shall identify the exact candidate and remaining owner actions separately from published artifacts.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 28a · Joint run | Repeat baseline then all AC and regression rows on real authenticated routing with synthetic provider and both actual named handlers | Compare original source through all three cold commits and both checkpoints after restart. Require all positive and negative outcomes, five independent loss proofs, denial inventory and persisted evidence in every high-tier test |
| 28b · Release rehearsal | Run full product regression, exact-source governed CI, source/binary and wire baselines and clean package-only consumers against the manifest | Bind API, serialization, routes, generated surfaces, SignalR, Dapr and package inventory to exact hashes and provenance. Reject missing artifacts, source fallback, mixed versions or a breaking change without separate major approval |
| 28c · Owner return | Assemble the matrix return packet and validate adoption prerequisites | Mark unpublished candidate explicitly. Require maintainer review before any separate release process. No deployment, publication, consumer closure or G5 authorization |

Verify: Replay every acceptance row on the same packages and reject a missing negative or durable readback. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Remove one sibling readback from a green candidate and require rejection of the whole packet.
