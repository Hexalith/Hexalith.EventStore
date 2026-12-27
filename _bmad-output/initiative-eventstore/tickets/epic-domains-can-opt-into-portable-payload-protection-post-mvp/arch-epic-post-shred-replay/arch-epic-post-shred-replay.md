---
title: "Protected replay after key destruction"
template: arch-epic
label: Epic Technical Design
version: 1.1.0
category: delivery
status: draft
decision: proposed
approval: required
created: "2026-12-27"
updated: "2026-12-27"
source_revision: 325fb4e6dba1d92926cfd4097066538d12db225e
contract_version: "1.0.0"
companions: [contract.yaml]
sources:
  - ../parties/_bmad-output/initiative-parties/handoff-eventstore-post-shred-replay.md
  - ../parties/_bmad-output/backlog/story-implement-erasure-requested-worker-seam.md
  - ../parties/_bmad-output/backlog/story-implement-erasure-requested-worker-seam-result.md
  - _bmad-output/initiative-eventstore/initiative-eventstore.md
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
  - _bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md
  - _bmad-output/implementation-artifacts/spec-projection-cost-sequence-guard.md
  - _bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md
  - _bmad-output/initiative-eventstore/deferred-work.md
  - _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/epic-domains-can-opt-into-portable-payload-protection-post-mvp.md
  - _bmad-output/initiative-eventstore/tickets/epic-domains-can-opt-into-portable-payload-protection-post-mvp/tickets/tickets.toml
  - _bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/tickets.toml
  - _bmad-output/initiative-eventstore/tickets/epic-operators-can-trust-command-and-event-integrity/tickets/tickets.toml
  - _bmad-output/initiative-eventstore/tickets/epic-long-lived-streams-remain-efficient-and-evolvable/tickets/tickets.toml
  - src/Hexalith.EventStore.Server
  - src/Hexalith.EventStore.DomainService
  - src/Hexalith.EventStore.Contracts
  - src/Hexalith.EventStore.Client
  - tests/Hexalith.EventStore.Server.Tests
---

# Protected replay after key destruction

**Decision proposed for Epic 8 · Contract [1.0.0](contract.yaml) · Approval pending.**
Qualify a bounded, non-engine v1 stream while its keys still work. At a committed business fence, EventStore verifies the original bytes and records a signed commitment to the exact stored history and the only permitted field substitutions. After independent destruction verification, use that commitment for **both** cold command replay (F2) and named projection delivery (F3). Ship them together or withhold the capability.

**Hold.** Keep `Parties:Erasure:PostShredDeliveryQualified=false` everywhere deployed. Keep protection on and folded snapshots off. The separate `Enabled` switch defaults to true. False pauses processing while monitoring continues. Do not interrupt monitoring or otherwise eligible post-deletion cleanup. Only a separately controlled synthetic qualification may exercise destruction. This design grants no implementation approval, operational key action, engine activation, migration, deployment, release, G5 or consumer acceptance.

## Table of Contents

- [Scope and authority](#context-and-inherited-spine)
- [Production blockers](#codebase-grounding)
- [Registration, evidence and trusted views](#story-seam-contracts)
- [Integrity, compatibility and rollback](#data-schema-and-migrations)
- [Cold replay, delivery and recovery](#component-and-state-flows)
- [Decision and qualification matrix](#invariants-and-decisions)
- [Amendments and owner gates](#spine-impact-and-deferred)

## Context and inherited spine

Read the [Parties handoff](../../../../../../parties/_bmad-output/initiative-parties/handoff-eventstore-post-shred-replay.md) with [blocked Story #9](../../../../../../parties/_bmad-output/backlog/story-implement-erasure-requested-worker-seam.md). This is an additive bridge for the retained provider. Parties owns legal policy, cancellation, key operations, certificate, cleanup report, aggregate and models. EventStore owns admission, immutable history, trusted replay, dispatch and recovery. No business types, store keys or event-name tests enter EventStore.

The [Epic 8 ticket](../epic-domains-can-opt-into-portable-payload-protection-post-mvp.md), [initiative](../../../initiative-eventstore.md), [PRD `8, 10–11](../../../prd-eventstore/prd-eventstore.md) and [adopted spine](../../../architecture-eventstore/architecture-eventstore.md) govern. The live ticket tree takes precedence over archived numbering. This proposal adds scope to the epic and leaves its shared-engine outcome open.

| Epic obligations | Inherited decisions and test boundary |
| --- | --- |
| R1/R12 · optional protection and fail-closed data (R37/FR37, R56/NFR19) | AD-1–2 Dapr and business ownership, AD-23 optional engine, AD-24 secrets, AD-30 erasure facets, AD-34 qualified operations. Typed unreadability remains the default. |
| R2–5/R11 · trust and custody (R38–41, R54) | AD-3 gateway, AD-9 topology, AD-10/16 denial and probes, AD-18 channel headers, AD-26–29 profile, tenant, channel and attribution, AD-32–33 diagnostics and catalog, AD-36 workload. Test each host. |
| R6/R10 · no lost work and persisted proof (R44, R53) | AD-5–8 actor, identity and read models, AD-12–13 evidence and cost, AD-19–20 asynchronous delivery and rebuild, AD-25 admission, AD-31 recovery ownership. |
| R7–9 · package and compatibility (R46, R48–49) | AD-11 manifest release and AD-22 consumer parity. No removal or change to generic API, broker or signal-only notifications. |

## Codebase grounding

Static inspection at the revision in frontmatter. The [consumer receipt](../../../../../../parties/_bmad-output/backlog/story-implement-erasure-requested-worker-seam-result.md) reports sequence 1 `KeyInvalidatedOrDeleted` on 7.6.0 and no dispatch. Later tag inspection and the fixture with substitute routing/redaction do not prove live convergence. Reproduce both failures on the selected SHA before implementation. No runtime result is claimed here.

| Boundary | What runs today and what must change |
| --- | --- |
| Server composition | [AddEventStoreServer](../../../../../src/Hexalith.EventStore.Server/Configuration/ServiceCollectionExtensions.cs) uses `TryAddSingleton` with the no-op. [Provider defaults](../../../../../src/Hexalith.EventStore.Contracts/Security/IEventPayloadProtectionService.cs) delegate replay/distribution to unprotect. [Startup validation](../../../../../src/Hexalith.EventStore.PayloadProtection/PayloadProtectionStartupValidator.cs) requires the concrete no-op when the engine is explicitly disabled and blocks activation. Neither a domain registration nor a provider flag qualifies the server. |
| Append | [EventPersister](../../../../../src/Hexalith.EventStore.Server/Events/EventPersister.cs) hashes serialized application bytes before protection. Only the concrete interaction path gets occurrence-aware protection and substitutes the sealed v2 representation for hashing. [EventLogicalDigest](../../../../../src/Hexalith.EventStore.Server/Events/EventLogicalDigest.cs) permits absent historical v1 digests. It cannot verify rewritten JSON. [SourceProofCodec](../../../../../src/Hexalith.EventStore.Server/Events/SourceProofCodec.cs) hashes the actual envelope but a hash alone establishes no destruction authority. |
| F2 | [AggregateActor](../../../../../src/Hexalith.EventStore.Server/Actors/AggregateActor.cs) calls `EnsureEventsReadableForDomainAsync` even when it later selects `EffectiveEvents`. Ordinary providers get unprotect. Non-engine erased results trip `ErasedReplayMismatch`. [Production reader](../../../../../src/Hexalith.EventStore.Server/Events/DaprProductionLogicalEventReader.cs) delegates to [logical pages](../../../../../src/Hexalith.EventStore.Server/Events/DaprLogicalEventReader.cs), with their own digest and provider checks. A caller pin supplies no callable upcasters. |
| F3 | [Orchestrator](../../../../../src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs) can select source guard or mapped dispatch before the ordinary [wire builder](../../../../../src/Hexalith.EventStore.Server/Projections/ProjectionEventWireBuilder.cs). Ordinary unreadability yields null events and an early return. The [named coordinator](../../../../../src/Hexalith.EventStore.Server/Projections/NamedProjectionDispatchCoordinator.cs) can report ownership before success. [Native capture](../../../../../src/Hexalith.EventStore.Server/Projections/NamedProjectionDispatchCoordinator.NativeSource.cs) excludes protected events. |
| SDK | [DomainProjectionDispatcher](../../../../../src/Hexalith.EventStore.DomainService/DomainProjectionDispatcher.cs) can reject known non-json events at upcast. [Native admission](../../../../../src/Hexalith.EventStore.DomainService/DomainProjectionNativeSourceAdmission.cs) cannot establish that a derived DTO is original. [Fingerprinting](../../../../../src/Hexalith.EventStore.Server/Projections/ProjectionDeliveryFingerprint.cs) binds payload and format even in v1. The endpoint version does not select the fingerprint version. |

## Story seam contracts

The [machine-readable contract](contract.yaml) fixes the proposed ports, field order, state and refusal rules. All symbols introduced here are proposed. A consumer needs the exact contract, mapping, evidence authority, catalog and protocol versions. Fail closed on any mismatch.

### Register and qualify before loss

1. In the actual server composition, call the proposed `AddVerifiedReplayV1` after `AddEventStoreServer`. Omit shared-engine registration. Replace only the untouched default with one immutable domain selector. Reject ambiguous descriptors, wrappers claiming engine authority, late overrides, duplicate bindings and dependency cycles at startup. Keep ordinary providers explicitly routed outside enrolled domains and preserve the no-op default when omitted. Never fall back inside a binding. The selector must never wrap the sealed engine.
2. Resolve a signed policy manifest and one provider per canonical domain. Resolve custody, evidence and signing authority by exact scope. Pin the same identities and revisions in the writer, readers, publisher, projection workers and domain SDK. Use separate verification credentials. Require an authenticated capability exchange with the actual domain app/version and **every** named route. Reject legacy fan-out, unqualified caches, snapshots, handlers or mixed binaries for this capability. Prove with a second domain and tenant that resolution cannot bleed. A healthy Development catalog is insufficient.
3. At append, exercise the actual serialized domain response (including `ISerializedEventPayload`). Validate exact known type, schema, version and JSON bytes. Compare the manifest's complete protected path set with structurally valid wrappers, positive key versions and exact metadata. Authenticate and round-trip live to the same application bytes and format. Refuse an unprotected selected value, hidden extra marker, unknown field, lossy serialization or plaintext sentinel before staging. Persist the original envelope, digest and source proof normally. New protected writes to enrolled streams must satisfy these checks even before a request exists.
4. The adopter calls `InspectAsync` for read-only eligibility, then `PrepareAsync` after the committed start fence and successful Begin status. Use the private owner port in the contract. Re-read all persisted occurrences under an actor-owned freeze. Require complete live authenticated decryption, original digest checks, untrimmed source, full version inventory, signed route acceptance, contiguous completed checkpoints through the fence and no unsettled publication, reservation, batch, rebuild, retry, effect or old lease. Prove both mappings by dry fold without writes. Check capacity for all remaining transitions. A failed check means **do not delete**.
5. Freeze mutation, rotation, recreation and old dispatch across replicas. Require authoritative acknowledgements from custody and both model owners, including read suppression of stale data. Publish the immutable preparation only after matched readback. The custody owner must atomically consume its single-use, exact-generation fence before its own operation. Expiry before consume requires revalidation. Unknown consumption keeps the freeze until authoritative reconciliation. EventStore exposes no destroy operation.

### Destruction authority

The adopter supplies a durable certificate and signed evidence references. A separate EventStore verifier reads the committed fence, original preparation and certificate from authoritative sources. It verifies issuer, purpose, scope, revision, signature, current trust and complete occurrence coverage. It independently challenges a separately authorized custody reader for irreversible deletion receipts, all-version absence, latest generation and no subsequent create/rotate/restore. Require an independent monotonic deletion watermark outside restorable application state. Require effective cache invalidation or a proven no-cache topology. A provider cannot sign its own eligibility or supply both attestations.

For the first post-loss command, the committed start plus the scoped durable `Verified` certificate, live absence and the matching evidence above suffice. Requiring the next event would deadlock. Later committed destruction can corroborate that same record. Never substitute request, start, projection status, flags, lookup failure, revocation, provider boolean, empty inventory or a typed unreadable reason. An empty retry certificate qualifies only by reference to the original durable positive, non-empty version set and proven completed destruction with fresh absence. The [current key service](../../../../../../parties/src/Hexalith.Parties.Security/PartyKeyManagementService.cs) can record a maximum version and destruction-started. That alone cannot supply this proof. A crash after deletion requires authoritative completion readback before reconstructing evidence. If unavailable, quarantine and retain work. Never issue another deletion to find out.

Recheck the watermark and current custody generation before each replay attempt, admission, effect and finalization. Use an enforced non-recreation fence during each operation. Reject expired, revoked, stale, conflicting or unavailable proof, even if a local key still decrypts. A proof refresh can extend freshness only for the same immutable facts.

### Two consumers of one verified source

| Path | Representation and admission |
| --- | --- |
| Command | Send an owned copy of the complete ordered v1 application history as strict `json`, with the original protected-origin carrier in extensions. Preserve type, sequence, identity and all lineage. A signed, request-bound private admission distinguishes a derived event from ordinary JSON. The SDK validates it before entering the opted-in mapping, supplies typed nulls only at committed paths and prevents double unprotect. Reject unknown or unrepresentable types before deletion. |
| Named projection | Carry the exact predicted field-null object as `json-redacted` only for affected events. Keep independently readable fields, ordinary lifecycle JSON and the original projection event identity. Validate the entire signed request before normal evolution. The enrolled SDK can validate a detached known v1 JSON copy, then deliver the committed format and exact bytes to the handler. Refuse lossy transformations, unknown/drop branches, empty substitutes, forged redaction and missing proofs. |
| All other uses | No admission for ordinary stream readers, external queries of protected payloads, admin, export, subscribers, broker, manual snapshot replay or unrelated projections. Keep typed outcomes, original publication checks and [sealed distribution guard](../../../../../src/Hexalith.EventStore.Server/Events/SealedPayloadDistributionGuard.cs). Never mint native source authority, sealed status or general readability from a replay view. |

**Consumer mapping only.** [PartyDomainProcessor](../../../../../../parties/src/Hexalith.Parties/Domain/PartyDomainProcessor.cs) rejects incoming `json-redacted` and requires unprotected application JSON after processing. Add a verified mapping before the second unprotect, preserving `HasProtectedProfile` provenance for Begin in the [adapter](../../../../../../parties/src/Hexalith.Parties.Security/EventStorePartyPayloadProtectionAdapter.cs). Prove typed folding retains lifecycle and write guards without profile reconstruction. [PartySdkProjectionFold](../../../../../../parties/src/Hexalith.Parties.Projections/Handlers/PartySdkProjectionFold.cs) must resolve and apply every required type, including field-null creation. A drop or default object fails qualification. Keep `json+identity-history-v1` with its own `party-actor-history-v1` adapter, grants, expiry and custody checks before generic routing. If policy cannot supply an independently authorized, digest-valid occurrence, refuse the stream. Never skip a position.

## Data schema and migrations

### Prove the original once and the stored bytes every time

Let **B** be the frozen last sequence including Start, **H** the admitted head and **C** a route's completed sequence. Require retained floor 1, one incarnation, no source erasure and unique persisted message IDs. Check the actor-owned revision, ETag and head on both sides of each pass. Use the existing source-v1 seed, event hash `E(i)` and cumulative chain `F(i)`. Require equality with the actor proof at H and the independently signed cut at B. A later head must extend that exact cut. Verify every suffix event ordinarily. Require stable global positions, allowing allocation gaps. Fail closed on missing source anchors, truncation or changed effective lineage.

**Before loss**, require `EventLogicalDigest.RequireMatching` on authenticated original application bytes for every protected occurrence. Bind its original digest, format, live verification result and exact `E(i)` in the signed preparation. The source hash includes every stored payload byte, carrier extension, contract and version presence, scope, aggregate type, sequence, global position, event type, message, correlation, causation, actor attribution, timestamp with offset and service version. Bind the independent policy version and ordered field-to-key inventory separately. Recompute the field mask from the verified stored structure. Commit hashes of the exact resulting command and projection bytes and formats. Keep no readable payload, decrypted hash preimage or raw key in the evidence.

**After loss**, verify the signed preparation, evidence, address and rebuilt stored chain first. Match each original digest literally to its attested value. Validate the mask against the committed occurrence set, replace only whole approved encrypted field values with JSON null, and verify both output commitments. Ordinary readable siblings still undergo their own checks. No fresh decryption claim is possible for destroyed bytes. The new proof preserves the earlier application verification by authenticating its exact input record. Never bypass a failed digest check, clear the digest, feed replacement bytes to it, compare JSON semantically or trust a surviving cache. A change to either representation fails independently.

| New logical record and owner | Persistence and concurrency |
| --- | --- |
| Preparation and phase · aggregate actor | Actor-private immutable records keyed by workflow, epoch and chunk ordinal. Commit a root pointer with the freeze in an owning actor save, using the expected head and revision. Unreferenced chunks have no authority. A monotonic phase pointer selects a single root. Read back before returning. |
| Destruction record · adopter and custody | Adopter retains original certificate, full inventory and workflow. Custody retains generation tombstone and durable operation completion independently of actor backups. EventStore retains only signed, scoped facts and references. No cross-store atomic commit assumption. |
| Bridge and delivery · EventStore projection owner | Key by stream incarnation, exact catalog, named route, model generation and epoch. Store immutable bridge under the signed root. Use a compare-and-swap (CAS) delivery row with original chain, bridge reference, view chain, verified-through sequence and effect receipts. Persist route work by existing head/ID/catalog identity plus epoch. |
| Visibility · adopter via SDK | Persist a read barrier and generation bound to workflow and model scope. Withhold affected profile, cache, index and search visibility until safe model readback. A failure retains the barrier and last complete generation. The barrier itself never advances lifecycle. |

Use owner-scoped Dapr state, conditional writes and existing protected key derivation. No scan of actor storage or direct database access. Persist actor-only changes under the approved revision rules. Store references and hashes as restricted state. Preserve verification keys through rotation. Retain the proof chain as long as any stream, delivery, restore or replay needs it. On governed purge include scoped evidence in erasure ordering, keep the irreversible watermark and global protocol marker, and deny further dependent replay if evidence disappears. Unreferenced staging may be reclaimed only after proving no active reader, reservation or root. No ad hoc TTL on denial evidence.

### Compatibility and rollback

| Input or phase | Required behavior |
| --- | --- |
| Omitted, ordinary or legacy | Preserve existing readable data, historical digest-less v1, custom formats, snapshot and historical `json-redacted` compatibility under their original policies. None establishes eligibility. Reject opaque, ambiguous, malformed, missing-metadata, unbound, trimmed, partly plaintext or previously lost history at preflight. Existing v1 can qualify only with complete authenticated provenance, live verification and all new proofs before loss. No backfill from absence. |
| Other protected formats | Keep sealed `json+pdenc-v2`, its exact engine type, ciphertext digest, AAD, metadata and byte equality unchanged. Refuse mixed engine/profile scopes for this contract. Preserve ordinary identity and unprotected lifecycle events under their own policy. Never reinterpret v1 as v2. |
| Before activation | Inventory old hosts, writable stores, routes and packages. Require quiesced writers, backup and readback, compatible readers first, negative old-reader tests, and an independently approved maintenance cutover. The [global marker](../../../../../src/Hexalith.EventStore.Server/Projections/ProjectionDeliveryWriterProtocol.cs) is currently schema 1 / writer 2. Require the proposed writer 3 and scoped schema 3 for new state, plus a fleet startup and access fence for old actors that ignore new keys. Preserve untouched row semantics. |
| Failure before consumption | Stop new qualifications. After authoritative proof of non-consumption, revoke the preparation by CAS, drain work and release only the technical freeze under owner control. Preserve the committed business fence. Old binaries are eligible only on proven untouched state before protocol cutover. |
| Unknown consumption or later | Fail closed, retain barriers, proofs, retries and epochs. Roll forward or use an explicitly tested compatible prior build that understands every committed marker and proof. Disable new opt-ins independently of recovery. Never downgrade a marker, restore keys, reset checkpoints or restore stale plaintext. On restore compare the external watermark before serving traffic, invalidate caches and requalify every binding. |

## Component and state flows

~~~mermaid
sequenceDiagram
    participant A as Adopter
    participant S as EventStore actor
    participant K as Independent custody
    participant P as Named routes
    A->>S: Commit Start and inspect status
    S->>P: Publish and complete live prefix through B
    A->>S: Prepare exact scope and workflow
    S->>K: Verify live inventory and freeze generation
    S->>P: Fence writers and verify live receipts
    S-->>A: Read-back-proven preparation
    A->>K: Owner action under consumed fence
    A->>A: Persist verified certificate
    A->>S: Bound lifecycle command through gateway
    S->>K: Verify deletion and current absence
    alt Missing or conflicting evidence
        S-->>A: Refuse and retain work
    else Valid full history
        S->>S: Fold via domain and commit once
        S-->>A: Scoped command status
        S->>P: Deliver verified prefix and suffix
        P-->>S: Independent durable outcomes
        S->>S: Retain unresolved routes and retry
    end
~~~

### F2 · cold command

1. Keep `POST /api/v1/commands/bound/workload` and `GET /api/v1/commands/status/workload/{tenant}/{messageId}`. Require the correct **unbound** workload assertion for `eventstore:command-submit` or `eventstore:command-status` plus the distinct [BoundWorkloadCommandProof](../../../../../src/Hexalith.EventStore.Client/Gateway/BoundWorkloadCommandProof.cs) signature for command/principal or scoped lookup. Enforce channel, audience, issuer, lifetime, caller/domain catalog and tenant canonicalization before lookup. Reject human bearer on this tenant route. No trust in proof forwarded by the application payload.
2. Gateway and router preserve server-verified origin in authenticated internal context through admission and recovery. The actor rechecks exact tenant, actor, caller, allowed command and workflow. No public extension or ambient boolean grants replay. Issue fresh downstream operation-specific authority. Bind the exact `/process` body or named `/project/v2` body and destination. Fail before binding untrusted DTOs. Keep existing actor caller proof, workload and SDK guards.
3. Rehydrate from sequence one without a snapshot. Carry one verified, disposable history through both the legacy actor check and the pinned production logical reader. Keep stored envelopes separate. Prevalidate pages before exposing the first event. Bind `EffectiveEvents` one-for-one to source, registry, sequence and committed view. Reject mismatches, extra hops, stale pins or any fallback to unverified effective data. Keep complete-source attestation, snapshot generation and admin/manual replay on their original rails. An incompatible required mode disqualifies the binding.
4. Invoke the real domain once per admitted execution. Enforce domain state and ordinary write guards. Restrict results to the registered transition, rejection or no-op. New events must be independently publishable without destroyed keys. Under the original admission and expected revision, save append, metadata, idempotency, pipeline, unpublished range and durable projection activation together. On precommit failure discard all staged state. On ambiguity read back the exact batch from a fresh owner before any retry.
5. Poll scoped status. Only a proven non-commit permits a fresh command ULID under the existing admission rules. Never bypass a consumed idempotency key. A committed result retains all eight duplicate fields. Recover publication from the original persisted range with stable event IDs through [EventPublisher](../../../../../src/Hexalith.EventStore.Server/Events/EventPublisher.cs). Do not re-execute, republish an erased prefix or infer a failed append from a lost acknowledgement. Keep publication exhaustion and its terminal/dead-letter rules separate from projection retries.

### F3 · reconcile two representations without resetting either chain

Use one verified full-prefix admission before any guarded, mapped, ordinary, retry or rebuild branch can claim success. Capture the actual route plan and catalog. Require negotiated named full replay. Disable current, tail, mapped-only and legacy shortcuts for this scope. Route all pages through the same bounded builder and the real named coordinator. Keep the existing guard's source, lifecycle, reservation and ownership checks. Never attach a native proof to transformed bytes. If a route requires native-only proof, it cannot enroll until its owner approves equivalent separate admission.

1. **At B with keys live**, for each route r take its actual fingerprint codec k, v1 or position-sensitive v2. For every i through B compute `Lᵢ = ComputeEvent(liveDTOᵢ,k)` and `Vᵢ = ComputeEvent(predictedSafeDTOᵢ,k)`. Use unchanged `ComputeInitial(scope,r,k)` and `Extend` for each chain. Compare live prefixes to the completed row, every retained receipt, first-retained floor, all `CompletedMessageIdDigests`, model and batch receipts, actual Idle binding and checkpoint. Require C=B with no ambiguous in-flight manifest. Bind these facts, both ordered vectors, route, catalog, generation, epoch, source `F(B)` and exact row revision into the signed preparation. Position and omitted v1 fields remain bound by `E(i)`.
2. **At H after loss**, independently rebuild `F(1..H)` from the actor and rederive the exact view. Require equality with every committed safe hash through B and the signed bridge. Recompute the historical comparison chain from verified `Lᵢ` through B and actual ordinarily verified suffix hashes beyond B. Compare that chain at C, all retained overlaps, IDs, head, horizon and source. Compute the parallel view chain from actual verified DTOs throughout. Never accept an arbitrary payload just because its ID or source hash matches. Never recalculate old receipts over the safe view.
3. **Dispatch** the full validated `1..H` to each pending route. A completed prefix supplies fold context only. For example, with B=C=3 and H=4, validate the safe first three against the bridge, preserve the original three receipts and advance both chains with event four only after durable effects. With H=C=B, verify the bridge and read barrier without declaring a new transition, reapplying a batch or marking stale output current. Reject conflicting duplicates before any state change. A gap stays pending. For a lower head prove the exact prefix and its ID under the retained horizon or require authenticated full reconciliation.
4. **Complete** under the same reservation after verifying source, current evidence, epoch, selected model receipt, actual persisted lifecycle revision and immutable manifest again. Persist both roots and the new route receipt with the contiguous checkpoint by CAS. Reclaim stale leases with a higher fence and identical dispatch ID. Reject a changed manifest under an existing batch ID. An active duplicate coalesces. An exact completed duplicate has zero new effects. Never let a successful sibling acknowledge another route.
5. **Cold rebuild from zero** uses the same full source, bridge and verified event identities. Stage privately in a fresh generation under a frozen head and all-route fences. Validate ordered pages and shared model ownership. Promote only after all route markers and readbacks agree. Verify freshness before checkpoint completion. Preserve existing receipts, sequence guards and tombstones. A genuinely new generation has its own view root and readback, never fabricated historical completion. Keep the old complete model hidden where required. Failure resumes or aborts private staging. It cannot replace live data with a page.

Apply the same rules in [guard history](../../../../../src/Hexalith.EventStore.Server/Projections/ProjectionSourceGuardHistoryReader.cs), [overlap replay](../../../../../src/Hexalith.EventStore.Server/Projections/ProjectionSourceGuardHistoryReader.Replay.cs), [ordinary history](../../../../../src/Hexalith.EventStore.Server/Projections/EventStoreProjectionDeliveryHistoryReader.cs), [admission and completion](../../../../../src/Hexalith.EventStore.Server/Projections/ProjectionDeliveryIdempotencyCoordinator.cs), [reconciliation](../../../../../src/Hexalith.EventStore.Server/Projections/ProjectionDeliveryReconciler.cs) and [retry recovery](../../../../../src/Hexalith.EventStore.Server/Projections/ProjectionDeliveryRetryWorker.ReplayRecovery.cs). Ordinary v1 hydration cannot reconstruct guarded authority. Check proof before any dispatch, on each application reread and at finalization.

### Recovery and privacy

The committed activation outbox owns work even if history fails before scheduling. Hand off only to a read-back-proven retry item covering the exact head, epoch, catalog and pending routes, or to proven completion. Missing wire events, dispatch ownership, transport success and handler claims alone never drain work. Keep cancellation as cancellation. Release owned resources in bounded cleanup and preserve unresolved work.

| Condition | Disposition |
| --- | --- |
| Timeout, gap, unavailable proof, `Retryable` or busy lease | Withhold effects for the failed admission. Persist bounded reason, due time, attempt and revision. [Retry worker](../../../../../src/Hexalith.EventStore.Server/Projections/ProjectionDeliveryRetryWorker.cs) uses configured capped exponential delay. Attempt saturates at 8 by default. Activation nine must still see pending work. |
| Lost reply, partial success or `Indeterminate` | Prove dispatch and model/batch receipts under the same identity. Recover a proven committed sibling without another application. Retry only unresolved work. A malformed, missing, duplicate or unrequested outcome cannot advance the affected batch. |
| Terminal failure, exhausted recovery or inaccessible terminal-only row | EventStore's named projection delivery owner retains a discoverable fenced record beyond ordinary pending scans. After repair, authenticated scoped reconciliation checks the original head, catalog, evidence and durable model proofs. CAS rearm the same work with higher fence or finalize proven effects. Preserve identity conflicts unchanged until authoritative resolution. No forced success, reset, generic dead-letter replay or dependency on an unwired Operations sink. |

Only bounded stage/reason/outcome codes, counts and sequence numbers may reach diagnostics. Audit every hop including sidecar access logs, URLs, automatic spans, baggage, health, metrics labels, exceptions, status errors, retry diagnostics and dead letters. Current raw scope logs in the orchestrator and publisher and tenant-tagged [adopter key metrics](../../../../../../parties/src/Hexalith.Parties.Security/PartyKeyManagementService.cs) need remediation or proven safe suppression at source. Keep routable state and attributable security audit separately restricted. Never emit raw IDs, reversible labels, evidence, hashes, credentials, payloads, key material, provider text or exception objects. Propagate cancellation between events and across every port. Zero owned plaintext, key and temporary serialization buffers on success, failure and cancellation before release or pool return. Prove disposal by inspection. Never mutate the stored array.
