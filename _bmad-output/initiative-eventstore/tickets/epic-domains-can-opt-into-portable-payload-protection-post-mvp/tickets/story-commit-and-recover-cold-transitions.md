---
id: 22
type: story
title: "Commit and recover cold transitions"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R6, R9, R10, R20, R21]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [21]
refined: false
hitl: false
risk: high
---

# Commit and recover cold transitions

## Description

Cold folds produce a single durable transition with recoverable publication and projection work.

**Owner** · Actor and publication owners

**Contracts** · F2 commit and recovery · Cut, WorkExtension, verification.delivery

**Entry gate** · Require current 8.14 approval and predecessor readbacks. Stop on drift. Use only separately authorized synthetic qualification.

## Requirements

Epic 8 · R6, R9, R10, R20, R21

- **22.1** WHEN a permitted transition commits, the actor shall atomically save the event, metadata, idempotency, pipeline, unpublished range and durable projection obligation.
- **22.2** IF commit is ambiguous, THEN the owner shall reconcile the exact batch from fresh durable state before retry.
- **22.3** WHEN a winner repeats, the actor shall reproduce all eight stored result fields.
- **22.4** WHILE publication remains outstanding, the publisher shall retain recoverable work across expiry.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 22a · Before and after save | Exercise registered append, rejection and no-op. Fail before save or race expected revision. Drop acknowledgement after save | No leaked staging, false success, metadata drift or early publication on noncommit. Fresh ULID only after proved noncommit under admission rules. Exactly one independently publishable event per accepted transition with scoped Completed after recovery |
| 22b · Repeated command | Compare tenant before state, MessageId, normalized CausationId and command type on resume. Replay winner and conflicting identity after TTL and compaction | Compare Accepted, ErrorMessage, CorrelationId, EventCount, ResultPayload, BackpressureExceeded, BackpressurePendingCount and BackpressureThreshold. Conflict returns command_identity_conflict 409 without Retry-After. Consumed keys never execute again |
| 22c · EventsStored and activation | Interrupt index drain and scheduler handoff. Preserve pre-router write-ahead and discoverable actor obligation through restart | Recover via known index/reminder without scanning or publishing on activation. EventPublisher resumes original range with event MessageId as CloudEvent ID. Never infer noncommit from publication failure. No erased-prefix republish. Prove terminal success or configured exhaustion (default eight) with one dead letter and balanced cleanup. Failed sink retains work. Keep projection retry independent |

Verify: Interrupt both sides of the save and compare scoped status, original stream and recoverable work after restart. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Clear the old activation revision concurrently with actor save and kill the host before gateway restoration.
