---
id: 13
type: story
title: "Settle the verified replay scope"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R1, R2, R6, R9, R10, R12, R13]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [4, 5, 12, '1.14', '1.15', '1.16', '1.17', '1.18', '1.19', '4.1', '4.2', '4.3', '4.4', '6.3', 6.5b, '6.6']
refined: false
hitl: true
risk: high
---

# Settle the verified replay scope

## Description

Product and technical owners review both reproduced failures and define the permitted exception for the supplement authors.

**Owner** · EventStore product owner

**Contracts** · Scope and authority · production blockers · defaults, predecessors, acceptance

**Entry gate** · Baseline and scope review only. Record decisions separately. No implementation authorization.

## Requirements

Epic 8 · R1, R2, R6, R9, R10, R12, R13

- **13.1** WHEN owners select a baseline, Test shall reproduce F2 and F3 on that exact source before product changes.
- **13.2** WHEN both runs finish, Product shall record a detached disposition for every scope decision listed in the register.
- **13.3** IF either refusal differs, THEN Architecture shall withhold the proposed scope pending a new trace.
- **13.4** IF the proposed exception lacks explicit owner consent, THEN EventStore shall retain the existing stop rules.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 13a · Historical 7.6.0 refusal and current synthetic non-engine host | Evict actor before authenticated submit, force ordinary and active named delivery | Read stream at Start, no new command event, sequence-one KeyInvalidatedOrDeleted, null wire on ordinary path, unchanged checkpoints and handler effects. Record actual alternate branch outcomes |
| 13b · Decision review | Compare both file hashes, three predecessors and all affected owners with the reviewed source | Return scoped approval for supplement preparation only. Reject tag inspection, substituted routing, an incomplete scope or a stale digest |

Verify: Compare the two baseline failures and signed scope dispositions against the decision register. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Review the historical refusal fixture against the actual selected host, including mapped and guarded dispatch.
