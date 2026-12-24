---
id: 1
type: story
title: "Authorize a workload retry after a retained no-op"
context:
  - "_bmad-output/initiative-eventstore/tickets/epic-operators-can-trust-command-and-event-integrity/epic-operators-can-trust-command-and-event-integrity.md"
  - "_bmad-output/initiative-eventstore/tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-resume-and-idempotency-integrity-plan.md"
  - "docs/architecture/oq8/oq8-idempotency-design.md"
after: []
refined: false
hitl: false
risk: high
---

# Authorize a workload retry after a retained no-op

## Description

The EventStore command runtime and workload SDK need a versioned way to authorize one further attempt for the same logical command when a trusted receiver proves that temporary unavailability prevented any effect. Timesheets Story 3.12 (DW-195) needs this guarantee for external contributor confirmation.

## Requirements

- **REQ-01 — Evidence.** WHEN a trusted receiver proves that temporary loss of the authority service prevented any effect, EventStore shall retain a versioned retry disposition bound to the exact decision.
- **REQ-02 — Resolution.** WHEN an authorized workload resolves a retained decision, the SDK shall distinguish an eligible no-op, final refusal, committed effect and indeterminate outcome.
- **REQ-03 — Authority.** IF fresh workload or resource authorization fails, THEN EventStore shall refuse access before disclosing the retained outcome.
- **REQ-04 — Identity.** IF the tenant, verified actor, domain, aggregate, command type, logical request or canonical intent differs, THEN EventStore shall refuse a successor.
- **REQ-05 — Admission.** WHEN an authorized workload explicitly retries an eligible decision, EventStore shall atomically admit one successor linked to the immutable predecessor.
- **REQ-06 — Uncertainty.** IF proof of retry eligibility or absence of effects is incomplete or contradictory, THEN EventStore shall withhold new execution.
- **REQ-07 — Recovery.** WHEN matching requests race or resume across a crash, EventStore shall resolve them to the same successor.
- **REQ-08 — Replay.** WHEN an authorized caller resubmits an ordinary duplicate, EventStore shall preserve the original terminal result.
- **REQ-09 — Readback.** WHEN a successor commits, EventStore shall expose the verified lineage needed to match the exact owner event to the original request.
- **REQ-10 — Deadline.** IF observation reaches the original deadline without proof, THEN the SDK shall report an indeterminate outcome.
- **REQ-11 — Cancellation.** WHEN the caller cancels observation, the SDK shall propagate cancellation.
- **REQ-12 — Finality.** IF the prior decision is a final denial or proves a committed effect, THEN EventStore shall reject any request for a successor.

## Invariants & Boundaries

Keep the existing workload submission path compatible. The platform owns execution identity. Never reopen a consumed key, overwrite a denial, or require callers to generate attempt IDs, erase status or wait for expiry. Preserve pre-commit infrastructure retries, publication recovery and separate keyed admission rules. Timesheets owns fresh business checks and HTTP responses.

## Verification

| Case | Input | Observable result |
| --- | --- | --- |
| REQ-01, REQ-02, REQ-05, REQ-09 | Record an entry. Make the authority service unavailable at the receiver after preflight. Retain explicit transient evidence. Restore authority and retry through the workload SDK. | The original decision proves zero effects. One fresh decision commits one confirmation with verifiable lineage. |
| REQ-02, REQ-06, REQ-08, REQ-12 | Repeat with an unclassified legacy no-op, definitive denial, rejection, missing or corrupt evidence, stale proof, expired identity or a caller-supplied retry flag. | No successor or additional domain call. Distinguish verified refusal from uncertainty. Legacy zero counts alone confer no eligibility. |
| REQ-02, REQ-06, REQ-08, REQ-12 | Supply a timeout, pending publication, `PublishFailed`, ambiguous commit or known success. Remove advisory status only. | No new execution. Reconcile uncertain effects, recover publication or replay proven success through the existing paths. |
| REQ-03, REQ-04 | Revoke access or change one identity field, contributor, source system, external request ID or target. | No protected detail, execution or change to either tenant's state. |
| REQ-05, REQ-07, REQ-09 | Race two hosts, restart after admission, lose the commit reply and repeat. | Inspect persisted receipts and owner history. One successor, one event ID, unchanged predecessor, no duplicate publication caused by re-execution. |
| REQ-06, REQ-10, REQ-11 | Return contradictory lineage after a lost reply. Run to deadline, then repeat with caller cancellation. | No success or speculative dispatch. Observation ends at the original deadline or propagates cancellation. |

Verify: Submit one eligible workload request twice through the gateway against retained actor state. Check ordinary replay with status present and absent. Then request a successor twice and compare the returned lineage with the single persisted event. Supply runnable package-only and source tests, the released version, source revision and documented retry and legacy behavior.

## References

- Consumer — [Timesheets confirmation retry and acceptance matrix](https://github.com/Hexalith/Hexalith.Timesheets/blob/7c3a36ed821fc6a493447cf4c6663ac3774bfc14/_bmad-output/initiative-timesheets/tickets/epic-external-contributor-confirmation/tickets/story-retry-confirmation-after-a-retained-terminal-decision.md#verification)
- Compatibility — [Command integrity requirements R2, R4, R9 and R11](../initiative-eventstore/tickets/epic-operators-can-trust-command-and-event-integrity/epic-operators-can-trust-command-and-event-integrity.md#requirements) and [ordinary duplicate guarantees, Story 4.2 AC3](../initiative-eventstore/tickets/epic-operators-can-trust-command-and-event-integrity/tickets/story-resume-and-idempotency-integrity-plan.md#acceptance-criteria)
- Keyed admission — [OQ8 state machine](../../docs/architecture/oq8/oq8-idempotency-design.md#admission-state-machine)

## Notes

- Decision: 2026-12-24. Keep this additive contract separate from ordinary replay. The 7.5.1 workload path, Timesheets source pin `cb6cbff5` and upstream source at `17e7a970` offer no supported successor for a retained no-op.
- Reproduced on 7.5.1 and `cb6cbff5`. In the Timesheets confirmation fixture, allow preflight and return `UnavailableSiblingAuthority` at the receiver. Restore authority and repeat the same request. Restart with retained actor state and empty status, then retry again. All three responses are 403. The terminal receipt still says accepted with zero events. The owner retains only the original recording.
- High risk. A mistaken admission could bypass a final denial or duplicate a committed effect. Compare sanitized diagnostics across tenant boundaries as an extra check.

### Local implementation candidate

The [v1 workload contract](../../src/Hexalith.EventStore.Contracts/Commands/WorkloadRetry.cs) reserves a no-effect signal for authenticated domain receivers. Only a temporary authority failure before dispatch qualifies. Call `WorkloadRetry.AuthorityUnavailable()` for an exact retry. A receiver may name one top-level UTC audit field when the server assigns that instant per attempt. All business fields remain bound to the receipt.

The [aggregate actor](../../src/Hexalith.EventStore.Server/Actors/AggregateActor.WorkloadRetry.cs) owns the successor ID. It stores the reservation with the original terminal record and consumes it atomically with the successor receipt. A missing successor receipt cannot reopen a consumed reservation. The actor withholds a fresh decision if the owner stream has advanced. A normal duplicate remains a zero-event result. The `retained-v1` advisory can identify a replay after loss of status. No client flag or status grants execution authority. The [SDK](../../src/Hexalith.EventStore.Client/Gateway/WorkloadRetryExtensions.cs) requests the successor through the workload gateway using the original logical ID. Supply the original operation's cancellation token, including its deadline. Use the returned execution ID for status and the original ID for correlation and event causation.

The gateway calls a separate actor method so an older deployment cannot execute the request as an ordinary submit. Older receipts stay closed. A second temporary refusal on the successor ends the chain. Retain the release gate until a published package, the corresponding pinned source and the cross-repository tests are verified together.

### Verification on 2026-12-24

The focused EventStore runs passed 226 server tests and 35 client tests. The Timesheets confirmation fixture passed 19 cases with local source and again with six locally packed EventStore libraries from a disposable feed (`7.5.2-dw195.2`). These runs include a race after status loss, restart, refusal and lost reply. The gateway controller, actor routing and SDK were tested separately from the in-process consumer fixture. No package was published.
