---
id: 27
type: story
title: "Prove isolation and rollback across hosts"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R2, R3, R4, R5, R6, R9, R10, R11, R12, R16, R26]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [26]
refined: false
hitl: true
risk: high
---

# Prove isolation and rollback across hosts

## Description

Security and operations owners challenge every verified path through restore and mixed fleets before joint qualification.

**Owner** · Security and Operations owners

**Contracts** · Privacy and rollback · failures, defaults, state, limits

**Entry gate** · Require current 8.14 approval and predecessor readbacks. Stop on drift. Use only separately authorized synthetic qualification.

## Requirements

Epic 8 · R2, R3, R4, R5, R6, R9, R10, R11, R12, R16, R26

- **27.1** WHEN callers lack either authorized purpose, all hosts shall preserve ordinary typed protected-read behavior.
- **27.2** WHEN any operation emits diagnostics, the host shall expose only bounded codes, counts and sequence numbers.
- **27.3** WHEN cancellation arrives, every participant shall propagate cancellation without starting later handlers.
- **27.4** IF compatibility or restore checks fail, THEN Operations shall keep the affected state fenced.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 27a · Two domains and replicas | Run the matrix refusal corpus on every hop including external stream, query, export, admin, manual replay, subscriber, broker and unrelated projection | No cross-host fallback, protected disclosure or unsafe state. Ordinary valid publication and SealedPayloadDistributionGuard intact. Prove anonymous, forged-flag and cross-scope denial on every protected surface |
| 27b · Cancellation and leaks | Cancel between events, calls, commits and finalization. Seed positive and failure runs including retries and dead letters | OperationCanceledException remains cancellation. One independent cleanup token ≤30 seconds for readback, fence completion and cleanup only. Inspect cleared temporary, plaintext and key buffers before pool return and retained original bytes. Scan all matrix sinks |
| 27c · Abort and restore | Before consume require authenticated revoked readback, CAS invalidation and drain. After unknown or consumed restore stale application backup on second host | Release only technical freeze before loss. Old binaries only on proved untouched pre-cutover state. Otherwise retain barriers, epochs and retries. Compare external watermark, invalidate caches and requalify before traffic. Disable opt-ins independently. Roll forward or tested fully compatible prior build only. Never lower markers, reset checkpoints or restore keys or stale plaintext |
| 27d · Evidence lifetime | Rotate signing keys, lose required proof, then rehearse authorized purge with active staging readers | Preserve verification keys through rotation. Retain scoped evidence while needed by stream, delivery, restore or replay. Purge in governed order without TTL, preserving watermark and global marker. Deny replay if proof disappears. Reclaim orphan staging only after excluding readers, reservations and roots |

Verify: Collect denial coverage and leak scans across two hosts and verify restored evidence and stale-writer refusal. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Force repeated provider denials until circuit breakers open while collecting sidecar and automatic telemetry.
