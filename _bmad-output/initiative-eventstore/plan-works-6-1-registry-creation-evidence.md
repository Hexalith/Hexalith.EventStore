---
title: Qualify Registry-authorized child creation and trusted effect receipts
type: feature
ticket: ''
created: '2026-12-17'
status: built
baseline_revision: '4beaa06bdc61100adb855ae67490b1c6735fe4e6'
route: full
route_source: pinned
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - docs/guides/trusted-effects.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** Works E06-REQ-02, INV-1, INV-3, G1, AD-21, AD-26.

**Problem:** A trusted effect receipt miss currently dispatches to the child without current Registry authority. A tuple changed under an existing key is refused before it can record the G1 conflict.

**Approach:** Bind authenticated child Create to a fresh, committed tenant Registry fold on the target receipt-miss path. Keep exact replay receipt-first and give authenticated same-key conflicts a quarantine-only path. Qualify an exact candidate on the persisted SDK path and hand its source, packages, vectors and evidence to Platform.

## Boundaries & Constraints

**Always:** The tenant's serialized `work-tree/registry` stream supplies topology authority. A fresh Create needs a current `Creating` match on tenant, parent, child, reservation ID, fence and reserved-payload digest. Verify actual command bytes and the authorizing envelope. A receipt is private to the authenticated target partition.

**Scope:** EventStore SDK and candidate evidence. Works owns its Registry reducer and producer adoption. Platform owns routing, subscriber, workload policy, tenant depth/quota and hosted proof. Works Story 6.1 REPLAN follows passing owner evidence.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- | --- |
| E06-REQ-02 | Fresh create | Correct proof, purpose, source and six fields, current Creating | One child invocation and committed target event, metadata and receipt | Exact retry returns that receipt |
| E06-REQ-02 | Refused create | Wrong origin, missing proof, Reserved, Released, superseded, or any of six fields differs | No child invocation or target event | Stable denial |
| E06-REQ-02 | Unavailable evidence | Missing adapter, unreadable/gapped Registry or unavailable state store | No child invocation or target event | Fail closed and allow recovery of transient reads |
| G1 | Replays | Lost acknowledgement; Registry attaches; host and sidecar restart | Reuse stored success, refusal and no-op dispositions | Below retained floor refuses before execution |
| G1 | Conflicts | Authenticated key with changed tuple or digest | Persist target-scoped quarantine and preserve original receipt, events and metadata byte-for-byte | Conflict response. A different key with no scoped receipt cannot dispatch |

</frozen-after-approval>

## Code Map

- `src/Hexalith.EventStore.Server/Actors/AggregateActor.cs` authenticates and reads target receipts before processing. Guard both SDK invoker branches at the final invocation seam and reuse terminal denial handling.
- `src/Hexalith.EventStore.Server/Actors/CoordinatedCommandActor.cs` shows how to read committed events from the aggregate actor and verify readable bytes with the SDK. Registry state is folded from a serialized source read using an owner adapter. The SDK binds the source and implements the exact comparison.
- `src/Hexalith.EventStore.Server/Commands/TrustedEffectAdmissionPolicy.cs`, `TrustedEffectGatewayProof.cs`, `TrustedEffectRouter.cs` and gateway `Authentication/JwtTrustedEffectDelegationVerifier.cs` authenticate the tuple, key, digest and retained source. Keep lifecycle admission and completion outside target turns.
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/DaprTestContainerFixture.cs` restarts the actual host and sidecar over the same Redis and exposes raw committed state.

## Tasks & Acceptance

**Execution:**

- [x] `src/Hexalith.EventStore.Server/Commands/` and `Actors/AggregateActor.cs` in the same project — add the required committed Registry evidence policy for trusted `work/CreateWorkItem` and its effect family. Fold readable stream evidence, compare exact creation fields and source occurrence, and deny missing or stale authority immediately before invoker calls.
- [x] `src/Hexalith.EventStore.Server/Commands/TrustedEffectAdmissionPolicy.cs`, `TrustedEffectRouter.cs`, `src/Hexalith.EventStore/Authentication/JwtTrustedEffectDelegationVerifier.cs`, `src/Hexalith.EventStore/Controllers/TrustedEffectsController.cs` and the target actor — authenticate explicit alternative receipt-key authority and reuse the collision writer. Return gateway conflict after quarantine and lifecycle completion. Preserve canonical requests, retention and proof checks.
- [x] `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Events/TrustedEffectPersistenceTests.cs` and focused Server and Contracts tests — exercise the matrix using production admission and real actor state. Compare committed bytes and verify no child invocation on negative paths.
- [ ] `docs/guides/trusted-effects.md` — document the adapter, purpose, source, ordinals and causation, versioned tuple/semantic/payload vectors, and Platform composition inputs. Record exact package/source identity and passing proof in the owner handoff.

**Acceptance Criteria:**

- WHEN a child Create reaches the domain invoker on a receipt miss, the target actor shall have validated the six fields against committed current Registry evidence in that turn.
- IF an authenticated effect uses a different tuple or digest under an existing scoped key, THEN EventStore shall persist quarantine without replacing the receipt or modifying the stream.
- WHEN the exact admitted effect is replayed above the retained floor, EventStore shall return its previous disposition after attachment and restart.

## Implementation Notes

- Added the SDK guard at the final invocation seam and used the command discriminator resolver shared by the Works routing catalog. The child actor authenticates both submitted IDs before looking up the addressed receipt. Alternate key attempts cannot dispatch.
- The Registry adapter supplies the six fields and current authorizing envelope sequence from committed events. The SDK compares them with the submitted command fields and authenticated source occurrence. Unavailable evidence returns a retryable result with no receipt.
- Focused verification passed 31 Contracts, 120 Server and 3 LiveSidecar tests. The live Dapr 1.19.3 and Redis matrix uses a synthetic Works adapter and attested workload principal with real JWT delegation, SDK controller, router, HMAC, actor, receipt and stream state. Its committed state evidence verifies the original receipt, event and metadata and confirms one child invocation and two conflicts.

- The Release package-manifest preflight produced and validated all 14 packages. The exact candidate archives will be stamped after the review and commit.

- Review fixes passed 79 focused Server, 9 DomainService and 3 pinned live-sidecar tests. The live record now proves independent quarantine for semantic, payload and tuple changes, response-loss replay and unchanged alternate lookup inventory.

## Plan Change Log

## Review Triage Log

Quick review. High 4, medium 3, low 1, false 1, maybe-false 0.

| Verdict | Route | Evidence |
| --- | --- | --- |
| Medium | Defer | Whole-stream reads fail closed at the existing complete-array bound. Works assigns long-history and snapshot qualification to 6.2–6.3. Record the bound in the owner handoff. |
| High | Patch | A signed alternate address could be ignored on canonical ingress. Enforce the claim whenever present. |
| High | Patch | Child Create verifies the exact command digest, but its receipt compared only semantic intent. Persist and compare the exact digest for that command. |
| High | Patch | Alternate lookup called the same retention registration as executable effects, expanding the erasure inventory on missing receipts. Verify retained evidence without registering an effect that cannot execute. |
| Medium | Patch | Retention checks precede the Registry policy and can already refuse the source. Scope retryable 503 documentation to the latter check. |
| High | Patch | Direct SDK submitters can return non-receipt outcomes. Guard the runner and reminder coordinator so neither advances on them. |
| Low | Patch | MVC client-error mapping can render a generic HTTP 409 body. Document the status and nondisclosure contract. |
| Medium | Patch | Explicitly discard the initial acknowledgements, preserve a Released-only case and demonstrate refusal when an authorizing occurrence exists in an ended synthetic history. Compare each conflict independently. |
| False | Reject | Packaging and handoff are post-review work, tracked as pending and verified against the final commit. |

## Design Notes

Read the committed Registry in the child turn after the source write returns. The normal Registry protocol allows only attachment from Creating and requires matching committed child evidence. Repair and quarantine interleavings belong in joint protocol review. The SDK adapter binds the Works wire shape and folds source events. Missing, invalid or unsupported source evidence denies dispatch. For a noncanonical key, keep the canonical tuple in the existing delegation claims and require an additional signed claim for the addressed key. Only an existing receipt in the same authenticated target can be quarantined through that path.

## Verification

- Build the Contracts, Server and LiveSidecar test projects individually under `run-with-temp`. Run the focused contract/Server classes and the LiveSidecar trusted-effect matrix against Dapr 1.19.3 and Redis. Save TRX and committed-state assertions under `.artifacts/works-6-1/`.
- Build and verify the tracked Release package manifest with `scripts/pack-release-packages.py` and `tools/validate-release-packages.py`. Preserve exact revision, archives, checksums and command logs for Platform. A local candidate package requires official producer provenance before it can satisfy canonical hosted parity.
