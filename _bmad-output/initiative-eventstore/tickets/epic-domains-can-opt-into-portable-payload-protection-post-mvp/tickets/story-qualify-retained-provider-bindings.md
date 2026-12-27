---
id: 15
type: story
title: "Qualify retained provider bindings"
parent: epic-domains-can-opt-into-portable-payload-protection-post-mvp
covers: [R2, R3, R4, R5, R9, R11, R15]
context: [_bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-decisions.md, _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/verified-replay-coverage.md]
after: [14, '5.5', '5.12', '5.13', '3.17']
refined: false
hitl: true
risk: high
---

# Qualify retained provider bindings

## Description

Using the approved packet, host owners demonstrate that each enrolled domain resolves its own provider and private controls across the actual fleet.

**Owner** · Server and Platform host owners

**Contracts** · Registration · AddVerifiedReplayV1, Scope, Binding, controlAuth, evidenceAccess

**Entry gate** · Require current 8.14 approval and predecessor readbacks. Stop on drift. Require the 5.14 endpoint classification, fallback denial and actor-context decisions for these operations before binding. Test the invocation boundary with no business effects here. Stories 8.17–8.19 prove the respective success paths.

## Requirements

Epic 8 · R2, R3, R4, R5, R9, R11, R15

- **15.1** WHEN explicitly enrolled after AddEventStoreServer with engine registration omitted, Server shall replace only the untouched default with one immutable canonical-domain selector.
- **15.2** IF descriptors conflict or an override appears, THEN Server shall fail startup.
- **15.3** WHEN qualifying a binding, Server shall authenticate exact version and signed manifest agreement across all participants.
- **15.4** IF the caller lacks the exact scoped control grant, THEN Server shall refuse before lookup.

## Invariants & Boundaries

Keep the [decision register](../verified-replay-decisions.md) binding at every checkpoint. No deployed opt-in or shared-engine activation. Preserve source, tenant isolation and ordinary unreadability.

## Verification

| Case and boundary | Stimulus | Required observation |
| --- | --- | --- |
| 15a · Startup and capability exchange | Boot Builds seed and selected Platform composition with two domains and tenants. Compare writer, readers, publisher, worker, domain app and every route | Read back one signed policy, provider, authority set, transition bounds, catalog, mapping and SDK pin per domain. Explicit ordinary routing outside enrollment. Omit both for existing no-op |
| 15b · Conflict matrix | Cycle, wrapper over sealed engine, late registration, duplicate, no-op binding, explicit engine Disabled with selector, mismatched custody or app, missing route, legacy fan-out, unqualified cache or snapshots | Reject startup or enrollment before state changes. No fallback, shared-engine activation, automatic key creation or custody write privilege. Keep TryReplayEventPayloadAsync and PrepareEventForDistributionAsync defaults intact |
| 15c · Dapr invocation | POST /internal/verified-replay/v1/{operation} for inspect, prepare, read-preparation and revoke with only tenant, domain, aggregateType, aggregateId, keyPurpose, workflow and version. Require expected preparation hash on revoke alone | Verify independent operation inventory and AD-36 scope, signed actor context for inspect and read-preparation, exact durable request admission for prepare, retry and revoke with current nonzero execution fence. Reject injected facts, wrong operation and ambiguous tenant before state. Return only bounded outcomes and authorized references |

Verify: Boot two tenants and providers through each composition and verify the binding receipts and denied calls. Apply the [common evidence rules](../verified-replay-coverage.md) to every case.

## References

- parent — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
- proposed architecture — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/arch-epic-post-shred-replay.md (AD-37)
- contract — _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/arch-epic-post-shred-replay/contract.yaml (1.0.0)

## Notes

- High risk from loss of integrity or disclosure after irreversible destruction. Additional check — Reverse registration order in a package-only host with a pre-registered processor.
- Unknown: Where is the current owner approval packet with both supplements and independent verification?
