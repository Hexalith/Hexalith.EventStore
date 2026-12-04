---
title: 'Story 6.5c: Publication, Subscription, and Rollout Candidate'
type: feature
created: '2026-09-27'
status: done
baseline_commit: e29b44a2d185b01ddafe534672153308285b4444
route: dispatch
review_loop_iteration: 3
context:
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/epic-6-context.md'
ticket: 5c
v6_key: 6-5c-publication-subscription-and-rollout-spec
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 6.5 needs a reconciled publication, subscriber-effect and rollout contract; historical timestamp wording can produce divergent delivery digests.

**Approach:** Extend the 6.5c candidate with source-grounded contracts, vectors and `BH37-9` disposition for AD-13 integration.

## Boundaries & Constraints

**Always:** Preserve history, MessageId, offsets and public compatibility. Pin retries; require durable results for every addressed route before physical acknowledgement. Separate implemented behavior, proposals and unexecuted evidence.

**Never:** Edit runtime/tests, 6.5a/6.5b, historical notes, signed fixtures or the normative artifact/`UNAPPROVED` receipt; authorize 6.6; silently acknowledge poison or unavailable evidence. Epic 8 remains optional.

**Decision (owner, 2026-09-29, after review pass 15):** Review routing follows the Story 6.5a bar. Fix now only acceptance-breaking findings: an ungrounded rule, a boundary with a non-deterministic outcome, or overstated verification. Defer other refinements to Story 6.5 integration. For pass 15, define the destination-ID derivation and the publication-retention capacity, repair the integrity and mutation evidence, and correct every model/prose contradiction. Defer held-delivery redelivery exhaustion (BH15-11) and held-command discoverability (BH15-13). One focused loop follows; its review applies the same bar, then the story closes.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Retry | Same MessageId; restart or key rotation | Same pinned authenticated publication | Changed bytes conflict; missing trust holds |
| Multiple routes | One route succeeds, another fails | One effect per route; acknowledge complete set | Retry unfinished route without rerunning completed effect |
| Legacy handoff | Queued JSON or old marker | Source-verified binary pin and durable handoff | No inferred route completion |
| Poison | Malformed/oversized carrier or failed capture | Bounded capture and proven retention | Retry or proven quarantine; no false acknowledgement |
| Rollout/time | Mixed fleet; equal instants with different offsets | Capability-fenced admission; distinct timestamp bytes | Unsupported rollback holds; no UTC normalization |

</frozen-after-approval>

## Code Map

Artifact paths below are under `_bmad-output/implementation-artifacts/`:

- `spec-event-versioning-upcasting.md` §§4, 7–11: reuse codecs, pins, numeric bounds, membership/effect and rollout rules; §12 stays unapproved.
- `story-6-5-review-triage.md` BH37-9 and `story-6-5-design-notes.md` Loop-7/Loop-9: record supersession in the candidate, leaving historical text intact.
- `spec-6-5a-event-contract-writer-and-migration-evidence.md` A3–A8: save evidence, budgets, first-response pins and complete publication observations; resolve terminal public `PublishFailed` proof.
- `spec-6-5b-verified-read-replay-and-projection.md` B2/B6/B8 and its ten-item integration handoff: source/effective separation, capabilities, quotas and compatibility.

Runtime anchors, to inspect without editing:

- `src/Hexalith.EventStore.Server/Events/EventPublisher.cs` and `src/Hexalith.EventStore.Server/Actors/AggregateActor.cs`: range recovery preserves identity but rebuilds bytes.
- `src/Hexalith.EventStore.Client/Subscriptions/`: processor and DAPR marker store share completion across CLR handlers; acquisition does not persist a lease.
- `src/Hexalith.EventStore.DomainService/EventStoreDomainEventsEndpointExtensions.cs`: DTO ingress acknowledges skipped/invalid outcomes.
- `src/Hexalith.EventStore.Operations/Endpoints/DeadLetterOperationsEndpointExtensions.cs` and `src/Hexalith.EventStore.Operations/Actors/DeadLetterDrainActor.cs`: bounded capture, retention and unsafe acknowledgement inventory; AD-31 readiness remains unproven.

Pass-15 focused-loop anchors (pre-edit line numbers in the candidate; locate by text):

- Destination ID: 6.5a A8 "Complete publication observations" defines `destinationId` only as the pinned component/topic/configuration; the open 6.5a BH6-1 ledger entry asks for its derivation. Draft §7 outbox routing intent (`spec-event-versioning-upcasting.md` ~:333) and candidate C1 outbox tag `12` hold the pinned configuration. Consumers: C2 parent-member row/head, C5 terminal/policy/pre-send rows, and the accepted-delivery log/index keys (C3 `accepted-delivery-log:`/`accepted-delivery-index:`; model `accepted_log_key`/`accepted_index_key`).
- Capacity: `PublicationPinCapacityHold` (C1, one occurrence) and C6 item 8 "Storage ceilings"; reuse 6.5b B6's per-operation/deployment ceiling pattern rather than inventing a new quota style.
- C1 transport bounds paragraph (attestation, header pair, Structured JSON); the Structured decoder and `broker_header_image` in the model; the handoff `Retryable=false` sentence in "Integration handoff and review disposition".
- Model families cited by pass-15 EC rows, and candidate §Verification (positive command, 37-mutation harness, integrity script).

## Tasks & Acceptance

All content tasks edit `_bmad-output/initiative-eventstore/archive-v6/implementation/spec-6-5c-publication-subscription-and-rollout.md`:

- [x] Inventory outbox, transport, subscribers, markers, effects, dead letters, deployment and operator evidence with source/test links.
- [x] Specify exact codecs/pins, membership/leases, route receipts, duplicate recovery, complete-route acknowledgement and legacy handoff. Resolve A8's public terminal `PublishFailed` mapping without treating retryable attempt failure as terminal or changing first-response pins.
- [x] Specify bounded capture/readback, typed holds, rollout/provider gates, key/pin retention, rollback, package compatibility and safe diagnostics. Cover all ten 6.5b handoff items and cancellation boundaries.
- [x] Accept `BH37-9` as a historical wording conflict: retain §4 `T` and §7 CloudEvent `O(T)`; explicitly supersede UTC-only wording. Add byte-level equal-instant/different-offset delivery-digest vectors without altering existing literals.
- [x] Add executable codec/state-model checks for each matrix row and future provider/crash vectors; map claims to evidence and independently review.

**Pass-15 focused loop (owner routing bar; all edits in the candidate):**

- [x] C2/C3/C5: define one canonical `destinationId` derivation from the pinned component, topic and destination configuration: exact codec, bounds and known-answer vectors. Use it in every `destinationId` field and in the accepted-delivery log/index keys, and record that it resolves the 6.5a BH6-1 ledger item (BH15-9a).
- [x] C1/C6: give `PublicationPinCapacityHold` exact per-tenant and deployment ceilings covering global pins, legacy side records and retained objects. Charge them before send or attach, and hold with a typed outcome when full. Add them to C6 item 8 (BH15-12).
- [x] C1/C2 and handoff:
  - one consistent Binary attestation bound (EC15-1);
  - Structured carriers reject, or exactly match, any `ce-*` header (EC15-4);
  - header values reject CR, LF and NUL (EC15-5);
  - replace the unenforceable `Retryable=false` client-fence sentence (BH15-10).
- [x] Embedded model: correct each contradiction in pass-15 rows EC15-2/3/6–15/18–24/26/27, with a positive and a negative vector for each.
- [x] Candidate §Verification (VG15-1/BH15-7/BH15-8):
  - Integrity script: compare against `baseline_commit`, pin the SHA-256 of the approved frozen block, name the owner/automation paths in the range explicitly, and stop on the first failure.
  - Mutation harness: require exactly one occurrence of each target and the expected exception inside the owning family.
  - Family labels: make them unique and list every expected line.
  - Add a mutation for each new guard.

**Acceptance Criteria:**

- Given sources and BH37-9, when reviewed, then contracts have exact fields, bounds, outcomes and evidence anchors.
- Given retries, partial effects, poison or incompatible peers, when vectors run, then identity, route effects and acknowledgements have deterministic outcomes.
- Given 6.5a/6.5b integration, when handed off, then replacements/disposition are explicit while AD-13 remains unapproved and 6.6 unauthorized.
- Given the pass-15 focused loop, when the candidate's verification runs on a clean, committed tree, then:
  - the integrity script passes against `baseline_commit` with the pinned frozen digest;
  - every model family and every mutation passes, each mutation dying in its owning family;
  - the destination-ID and capacity rules each have a known-answer vector.

### Review Findings

Review pass 17, 2026-09-29, owner-requested after the pass-16 closure: scoped to the unreviewed pass-16 patch round `788c62f2..72c5814c` (candidate, `deferred-work.md`, sprint row; 742-line diff), all four layers, under the frozen 6.5a routing bar. At `72c5814c` both candidate §Verification blocks exit 0 (42 families; 120 mutations each rejected in its owning family; integrity success line) and `scripts/check-deferred-work.py` exits 0. Line numbers refer to the candidate unless another file is named.

- [x] [Review][Patch] Pre-pin `PublicationPinCapacityHold` contradicts 6.5a A8 [`:63`] — **Owner decision 2026-09-29 (option 1):** keep the exact charge at the pin CAS; before the first publication pin exists, A8 creates no revision zero, so the POST reply and status inspection return A8's existing `CommandOutcomeHold` (6.5a `:197`, V24), not a pending member or `EventsStored`; the handoff and C6 item 8 state that the tenant and deployment levels are discovered after commit, superseding 6.5a `:213` for those two levels only, and accept no admission backpressure from them. Finding: B1 charges levels two/three only at the post-commit pin CAS and says "the A8 member stays pending, public status is the nonterminal `EventsStored`" (`:63`). A8 requires every `ExpectedEntries` entry to carry `exactPublicationPinHash` and each pin to be prepared before the observation (6.5a `:207`/`:209`), so no pending row or revision zero exists without a pin; "missing any required witness/first pin holds `AppendPreparationHold`/`CommandOutcomeHold`" (6.5a `:197`, V24 `:340`), and "revision zero must never first discover after commit that its complete outcome is unrepresentable" (6.5a `:213`). One implementation projects `EventsStored`, another `CommandOutcomeHold`. The hold also has no stated `Retryable`/`RecoveryReasonCode`/`DrainAttemptCount` projection or resume trigger, and command admission gets no tenant/deployment backpressure. Neither the handoff (`:3359`) nor C6 item 8 declares any A8 supersession. Sources: acceptance-auditor+blind-hunter+edge-case-hunter (AA1, BH4, EC10, EC15). Refuted sub-claims: the hold cannot reach `PublishFailed` (terminality needs a class-02 rejection or class-03 nonadmissibility proof, and no send occurs), and the charge is atomic with the CAS, so there is no crash window.
- [x] [Review][Patch] Accepted-delivery keys trust the caller's component/topic [`:1337`] — `accepted_scope_fields` recomputes `destination_id(scope[2], scope[3], *intent)`, and `accepted_intent` carries only tags `12`/`0e`. Probe: scope `pubsub.orders`/`events` with its own derived ID yields distinct valid log and index keys, the state P8 was meant to remove. Carry tags `0a`/`0b` in the intent, compare `scope[2:4]`, add a vector and a mutation. Sources: blind-hunter+edge-case-hunter+acceptance-auditor (BH1, EC1, AA3).
- [x] [Review][Patch] "Every guard this loop added now has a killing vector" is false [`:583`] — single-condition removals survive with all 42 families passing: `not closure_proved` (the `no early capacity refund` mutation removes both halves; only `deletion_readback=False` is exercised), `decoded < 1` (`:434`), the C06 `not nonce`, `not broker_fence` and `not members` separately (`:2347`), the arity-3 branch of `len(intent) not in (2, 3)` (reference-form accepted keys are never built), and the `trust_key_id` type check. At least five of these are new since `801f3e52`, more than the three unnamed "pre-empted" conditions. Add killing vectors (including reference-form key equality) and split the combined mutations. Sources: acceptance-auditor+verification-gap (AA4, VG2, VG3).
- [x] [Review][Patch] B1's pin-CAS charge point has no model coverage [`:563`] — `Pin.create` never charges or reads a `PublicationRetention` counter. Restoring an admission reservation, or charging after `by_id.setdefault`, leaves all 42 families and 120 mutations passing, so AC "the capacity rule has a known-answer vector" covers the ceilings but not B1's charge point. Add a composed C01d/C02e vector (full counter → typed hold, no pin, send holds, counters unchanged; success charges exact length plus `o`) and a mutation. Its expected public outcome follows the Decision above. Source: verification-gap (VG1).
- [x] [Review][Patch] P1 names only the XML doc among shipped surfaces defining `Retryable=false` as terminal [`:3359`] — `docs/operations/drain-failure-reason-codes.md:27` also defines `false` as "terminal", and its `recoveryReasonCode` table lacks `publication_retry_exhausted_hold`. The Story 6.6 gate is recorded only in the candidate. Name both surfaces and the reason-code table in the handoff and the C6 compatibility row. Source: blind-hunter (BH5).
- [x] [Review][Patch] Stale admission wording after B1 [`:63`] — "recovery reconciles the counters before new admissions" can be read as gating command admission, although nothing is charged at admission any more. Use "before the next pin CAS, side-record write or attach". Sources: blind-hunter+acceptance-auditor (BH3, AA5). Refuted parts: level one's "already reserves each eventful command's worst-case pins" is grounded, since 6.5a `:213` reserves "pin … evidence needed by that vector" in the operation quota; B6's no-fence hold applies by import. The tombstone-source charge point is rejected as a rare path needing new design.
- [x] [Review][Patch] P2's conversion change list omits optional Binary `ce-subject`/`ce-time` [`:51`] — "the Binary-only `ce-*` core and `ce-hyevattestation` headers" does not cover optional headers that the Structured image must also omit (every `ce-*` is `DeliveryPinConflict` there). A narrow reading holds every conversion of an event with subject or time. Name all Binary `ce-*` headers. Source: edge-case-hunter (EC9).
- [x] [Review][Patch] Integrity-script labels attribute this story's own edits to other owners [`:3825`] — `72c5814c` appended D1–D19 and set the sprint row to `review`, but the comments read "owner: pass-15 routing ledger entries" and "automation: 95fb1eff status flip". The `Hexalith.AI.Tools` range comment `3902ee0e..788c62f2` excludes its only bump. Relabel the comments; behavior is unchanged. Sources: blind-hunter+edge-case-hunter+acceptance-auditor (BH10, EC18, AA7).
- [x] [Review][Patch] Resolved ledger entries still `open` [`deferred-work.md:5005`] — the 6.5a BH6-1 destination-ID item (resolved by C1's canonical `destinationId`) and EC15-17/25 (`:5037`; P10 now raises a typed `Hold` for an absent proof and bounds scope/head with `f_b32`, verified) remain `status: open`. Sources: blind-hunter+acceptance-auditor (BH12, AA8).
- [x] [Review][Patch] D17 misstates the shipped first-failure writer [`deferred-work.md:5120`] — it says `AggregateActor.cs:1721` writes `Retryable=true`; the code writes `retryable: drainReminderArmed || recoveryEntryTracked`, which can be `false`. Source: edge-case-hunter (EC20).
- [x] [Review][Defer] `EventsStored` plus `Retryable=false` is a declared public-contract break [`:3359`] — deferred: pre-existing design (cycle 2); P1 only disclosed it. The frozen "Always: preserve public compatibility" and the epic's "approved migration/breaking-change path" are satisfiable only at AD-13 approval or the Story 6.6 gate. Source: acceptance-auditor (AA2).
- [x] [Review][Defer] Destination-ID recomputation is modelled only in C03e [`:2187`] — deferred: model coverage gap. C08d/C02b/C02e and the C5 plan accept display names, and the C08d fixture uses an impossible 1,024-byte destination; the prose rule is deterministic. Sources: verification-gap+blind-hunter (VG4, BH7; BH7's plan-time contradiction claim is refuted, because the owner derives from the values it will write and a mismatch conflicts under the stated rule).
- [x] [Review][Defer] A capability change of `o` makes every later attach of an existing shared owner conflict [`:574`] — deferred: pre-existing (amount compares with the current `o`); a rare administrative trigger, adjacent to D3. Source: edge-case-hunter (EC11).
- [x] [Review][Defer] Destination-configuration hash mismatch "holds" in prose but raises `Conflict` in the model [`:49`] — deferred: pre-existing sentence (already in `788c62f2`, reviewed by pass 16). Source: blind-hunter (BH6).

**Rejected (pass 17):**
- BH2/EC16/AA6 first-charge account keeps shared objects — low: deterministic, explicitly stated (P4) and bounded by the deployment ceiling; per-account attach accounting is new design (adjacent to D1).
- BH8 attestation bounds — false: 1..6,123 is a pre-parse length bound (short attestations fail decode); the 1,024-byte identifier cap is cited at `:135` ("A8's 1,024-byte encoded-value bound"); `trust_key_id` is exercised directly by the `attestation key-ID bound` vector.
- BH9 mutations killed by stray exceptions — false for `typed capacity hold` and `charged account kept` (each dies at its own new vector); `accepted member blocks new attempt` dies at an older C02e vector for the same rule, and its new vector also kills it — low.
- BH11 story record not updated — false: `-2` `:102`/`:155` record the patch round and the owner's B1 decision; the sprint row is synced by this review's closure step.
- BH13/EC12 terminal-proposal tenant unchecked — low: the tenant is authenticated upstream, so an empty tenant is unreachable; EC15-25 covered scope/head only.
- VG-O1 `:289` "1,024-byte … destinationId" — false: 1,024 is the verifier's U upper bound; 71 ≤ 1,024 and the sizing stays conservative.
- EC2 `accepted_scope_fields(None)` raises `TypeError` — low: the intent comes from authenticated readback; the failure is loud.
- EC3 Unknown attempt after acceptance is recorded — low: pre-existing; it records a send that happened, and resolving it later conflicts.
- EC4 `refresh` inserts an unregistered alias — low: pre-existing model guard (D13 sweep).
- EC5 `attestation_bytes` above 6,123 bytes — false: identifiers above 1,024 bytes are outside A8's U bound.
- EC6 key-ID bound scope — low: the sentence's subject is the purpose-02 delivery key ID; no purpose-02 keys ship today.
- EC7 reference-variant plan-time derivation — low: a mismatch conflicts deterministically under the stated rule.
- EC8 reverse conversion undefined — false: only Binary-to-Structured is authorized; C2 `:81` is direction-agnostic, and any other direction holds.
- EC13/EC14 non-bytes receipt and `bool` as `int` — low: pre-existing, unreachable typed inputs.
- EC17 "a new gitlink bump makes it fail" — false: qualified by "outside `STORY | OWNER_AUTOMATION`".
- EC19 D13's 156/371 count — false: it cites the VG16-O2 measurement, and its action does not depend on the count.

Review pass 19, 2026-09-29, owner-requested `/bmad-code-review 6.5c` after the pass-18 closure. Scope was the owner-selected `59ac4a8e..17ccbed5` (809-line diff), which holds the pass-17 round (already reviewed by pass 18) plus the unreviewed pass-18 patches P1–P4 and closure records. All four layers ran, under the frozen 6.5a routing bar. At `17ccbed5`, both candidate §Verification blocks, extracted by fence line numbers, exit 0: 42 families, 158 mutations each rejected in its owning family, integrity success line. `scripts/check-deferred-work.py` exits 0, and the Acceptance Auditor repeated both blocks on a clean clone. The parent reproduced every survivor below by single-line mutation (42 families, exit 0). Line numbers refer to the candidate unless another file is named.

- [x] [Review][Patch] A8 partial-set vector tests only a missing last member [`:869`] — `a8_first_outcome` has one multi-member vector, `('held', 'still-missing')`. Narrowing the quantifier to `expected_members[-1:]` survives. Revision zero could then form from the last pin while an earlier member's pin CAS is capacity-held, contradicting C1 `:63` and 6.5a A8 `:207`/`:209`. Add `('still-missing', 'held')` → `CommandOutcomeHold` and a last-member-only mutation. Sources: verification-gap+blind-hunter (VG19-1, BH19-5).
- [x] [Review][Patch] The pin-CAS charge's size, kind and owner namespace are unobserved [`:737`] — every C02e capacity pin is 1,645 bytes (`offset(60)` has the length of `plain`). A constant `1645` charge survives, and so does a `pin_size` returning `1645`, so the pass-18 claim that the second pin grows the counter "by its own size plus `o`" is unverified. Charging the pin as `'RetainedObject'`, dropping the `b'pin:'` owner namespace or replacing it with `b'object:'` also survive, although C1 `:58` makes kind part of the shared-owner identity. Fix: add a pin of a different literal size with its exact charge, assert the held pin's `owners` row `(b'tenant-capacity', 'GlobalPin', 1645 + MIB)`, and add constant-size, kind and owner-namespace mutations. Sources: blind-hunter+edge-case-hunter+acceptance-auditor+verification-gap (BH19-4, BH19-6, EC19-6, AA19-6, VG19-O2a).
- [x] [Review][Patch] The public-compatibility list omits the `CommandStatusRecord` class summary [`:3451`] — the handoff and C6 `:339` call `EventsStored` plus `Retryable=false` a public-contract change on two shipped surfaces. `CommandStatusRecord.cs:4-5` is a third: "Non-terminal states have null values for terminal-specific fields". Shipped writers set `Retryable`/`RecoveryReasonCode` only on `PublishFailed` and `Rejected` (`AggregateActor.cs:1725`, `:2707`, `:2756`, `:2914`, `:3501`, `:4422`), and the nonterminal `PublicationRetryExhaustedHold` fills both. Story 6.6's gate would pass while that summary still contradicts the record. Name it as a third surface in the handoff and C6. Source: blind-hunter (BH19-16).
- [x] [Review][Patch] Integrity-script labels omit `17ccbed5`'s ledger and sprint-row edits [`:4034`] — the `deferred-work.md` comment stops at "pass-17 resolutions" and omits the pass-18 D1/D2 entries and the D17 evidence correction. The `sprint-status.yaml` comment credits the final `review` flip to the "pass-17 patch round", but it landed in `17ccbed5`. The §Verification prose says each path is "labelled with its commits". Relabel (comments only). Sources: acceptance-auditor+blind-hunter (AA19-5, BH19-11).
- [x] [Review][Patch] Pass-18 defers are filed under the pass-17 heading [`deferred-work.md:5149`] — D1/D2 (pass 18) sit under `## Deferred from: … (2026-09-29, pass 17, owner routing bar)`. Add a pass-18 heading before them. Source: blind-hunter (BH19-9).
- [x] [Review][Defer] The global MessageId pin has no canonical record encoding for its capacity charge [`:58`] — deferred: pre-existing since the pass-15/16 capacity rule, and the pass-18 note already says the model's size is "not a canonical pin codec". Only the pin's components have canonical bytes (`ExactCanonicalPinDigest` covers body and attestation). Implementations may therefore count the pin record's own fields differently and hold at different points. Story 6.5 integration must define the pin record encoding or the exact charged components. Source: blind-hunter (BH19-12).
- [x] [Review][Defer] C7 has no resume, partial-set or charge/CAS atomicity crash vector for a capacity-held pin [`:349`] — deferred: these are unexecuted future vectors, and the resume case belongs with pass-18 D1. C1 `:58` makes the charge atomic with the pin CAS, but the "Retry and key rotation" row asks only for the hold. Source: blind-hunter (BH19-14).
- [x] [Review][Defer] The handoff's terminality amendment depends on retiring today's recoverable `PublishFailed` writers [`:3451`] — deferred: pre-existing and tracked by open D17 (`deferred-work.md:5119`), with a pass-19 addendum appended to the ledger. Making "`Status` alone carry terminality" would make recoverable records read as terminal. `AggregateActor.cs:1725`, `:2707`, `:2756` and `:4422` write `PublishFailed` with a computed `Retryable`, but D17's evidence names only `:1719-1727` and `:2912`. C5's `RecoveryReasonCode="PublishFailed"` is also missing from the guide's reason-code table, so the 6.6 gate must cover whatever D17 settles. Sources: blind-hunter+acceptance-auditor+edge-case-hunter (BH19-15, AA19-4, EC19-9).
- [x] [Review][Defer] This round's model changes are verified only by manual runs [`:3461`] — deferred: already tracked by the open VG13-1/VG14-4/VG15-2 entry (`deferred-work.md:5040`), and the frozen documentation-only boundary forbids adding CI in this story. No duplicate ledger entry. Source: verification-gap (VG19-2).

**Rejected (pass 19):**
- BH19-1/BH19-2/AA19-2/VG19-O1/EC19-7: the record says `done`, the pass-17 note says `in-review`, the sprint row says `review` — low: the record wording is the spec under review, and this review's closure step syncs the sprint row.
- BH19-3 P1–P4 closed unreviewed — low: the fix edits the record, and this pass now reviews them.
- BH19-7 no sweep over pass-18 code, and the pass-17 sweep claim stands unqualified — low: the fix edits the record; the survivors such a sweep would find are the first two patches.
- BH19-8/AA19-3a the pass-18 note records only the first §Verification block — low: the fix edits the record; both blocks exit 0 at `17ccbed5`, including on the auditor's clean clone.
- AA19-3b/EC19-5 a fifth dead operand while the pass-17 note says four — low: carried from pass-18 EC18-17 (the fix edits the record, and the operand is harmless). The `17ccbed5` commit-message claim is history.
- BH19-10/EC19-8 pass-18 D1/D2 reuse pass-16 labels, and the checker reports every entry unclassified — low: each ledger entry carries its "(pass 18; …)" qualifier, renaming the roots edits the record, and the checker's classification gap predates this story.
- BH19-13/EC19-3 sibling sends during a capacity hold are unspecified — low: C2 `:103` installs each member's initial parent-member row from the pre-Prepared signed A8 member plan, not from revision zero. Pinned siblings therefore progress independently, as in any partial set (6.5a `:215`), delivery is unordered at-least-once, and the public reply is deterministic. Adjacent to pass-18 D1.
- BH19-17 pass 18 dropped the Acceptance Auditor — false: this pass ran it on the same round, and it found the A8 supersession consistent in C1, C6 item 8, C7 and the handoff.
- BH19-18 the A8 supersession is recorded only in the candidate — low: the candidate's handoff is the Story 6.5 integration input and states the supersession in four places; 6.5a is frozen.
- AA19-1 two `Pin` stores share one counter, so one MessageId can hold two pins, one of them uncharged — low: each model `Pin` is its own keyspace (pre-existing across C02e), no vector relies on cross-store duplicates, and the prose keys one global pin by exact MessageId. Fixing it means restructuring `Pin`. It does make pass-18 EC18-2's "no model shares a counter" premise inaccurate.
- EC19-1 a legacy handoff's pin CAS at a full counter — low: C4 `:213` binds one binary pin before any receipt reuse or acknowledgement, so the JSON stays unacknowledged; the A8 projection applies only where `ExpectedEntries` exist.
- EC19-2 overhead `o` changes during a held pin CAS — low: a rare administrative trigger, and the refund returns the recorded amount, so counters cannot drift. It falls within D1's scope (inputs that drift during the hold) and is adjacent to pass-17 EC11.
- EC19-4 6.5a A8 `:217` says the first POST reply never depends on publication state — false: 6.5a V24 (`:340`) already lets an independently authorized hold return without a committed pin when the publication observation is unproved or incomplete before the first pin; `:217` governs the pinned reply.
- VG19-O2b recomputing the destination ID from `scope[2]`/`scope[3]` survives — false: it is equivalent once `scope[2:4] != intent[:2]` has passed, and no outcome differs.

Review pass 21, 2026-09-29, owner-requested `/bmad-code-review 6.5c` after the pass-20 closure. Scope was the owner-selected `cc79c03a..d344019e` (355-line diff; `d344019e` was later rebased, patch-identical, onto `f378afdb` as `c765329e`): the pass-19 patches as applied, the pass-20 patches P1–P6 and the closure records. Pass 20 closed that round without an independent review. All four layers ran under the frozen 6.5a routing bar. At `d344019e`, both candidate §Verification blocks, extracted by fence line numbers (3486/4071 and 4077/4181), exit 0: 42 families, 169 mutations each rejected in its owning family, and the integrity success line. The parent reproduced both survivor classes below by single-line mutation (42 families, exit 0). In a scratch clone it also reproduced the merge failure and verified the attribution fix. Line numbers refer to the candidate unless another file is named.

- [x] [Review][Patch] The A8 partial-set rule is verified only for sets of up to five members [`:893`] — `expected_members[:5]` and `[-5:]` survive, because the C02e loop stops at five members, while 6.5a A8 admits up to 1,000 V1 (256 V2) members per command. A checker that reads only a first page of `ExpectedEntries` could therefore form revision zero while a later member's pin CAS is capacity-held. Fix: add one set at the 1,000-member legal maximum. All pinned, it gives `RevisionZero`; missing its first, a middle or its last member, it gives `CommandOutcomeHold`. Add `[:5]`, `[-5:]` and `[:999]` mutations. Tying the vector to the legal maximum makes every longer truncation equivalent on legal input, so this survivor class closes instead of moving to the next bound (it moved from 3 to 5 in pass 20). Sources: verification-gap+blind-hunter+edge-case-hunter+acceptance-auditor (VG21-1, BH21-3, EC21-1, AA21-3).
- [x] [Review][Patch] The exact pin charge is verified only for pins of 903–1,652 bytes [`:737`] — `'GlobalPin', min(pin_size(candidate), 1652)` and `min(…, 8192)` pass all 42 families, and so does `return min(1652, sum(…))` in `pin_size`. Undercharging lets a tenant exceed its ceiling, yet C1 admits a 1..6,123-byte decoded attestation and a Binary body up to 128 MiB (a Structured carrier up to 192 MiB). The floor `max(pin_size(candidate), 903)` also survives, because no charged pin is smaller than 903 bytes. This is pass-20 EC20-2 from both sides. Fix: add a pin at C1's largest admitted body and attestation, and one at its smallest. Each gets its literal `pin_size`, owner row and exact tenant and deployment charges, within the model's 1 GiB ceilings. Add charge-cap, `pin_size`-cap and 903-floor mutations. Sources: verification-gap+blind-hunter+edge-case-hunter+acceptance-auditor (VG21-2, BH21-4, EC21-2, AA21-2).
- [x] [Review][Patch] A clean merge fails the integrity script, and §Verification gives the wrong remedy for attribution failures [`:4173`] — local `main` is 1 ahead of and 1 behind `origin/main`. Merging `771269ae` into `d344019e` fails `touching <= OTHER_OWNER_COMMITS` with the merge commit's hash, although every path is named; `--full-history` lists the merge because it differs from its first parent. A rebase passes. This repository reconciles by merge (`05eb311a`, `c8127b7e`, `6e2f5199`, `311d9c89`), and `pull.rebase` is unset. The prose at `:4075` names only "a later path change outside `STORY | OWNER_AUTOMATION`" as a failure that needs a re-pin. Attribution also fails on any new other-owner commit that touches a named path, such as `AggregateActor.cs`, and the remedy there is adding its full hash to `OTHER_OWNER_COMMITS`, not changing the path list. Re-pinning a merge hash would also admit an evil merge. Fix: drop `--full-history`, so that git's default history simplification lists only the commits that explain the named paths' current content. The parent verified this in a scratch clone: HEAD passes and the clean merge passes. A story edit to `AggregateActor.cs` still fails whether it is committed after the merge, on the merged side, or inside an evil merge. Also update `:4075` to name both failure triggers and their remedies. Sources: verification-gap+blind-hunter+edge-case-hunter+acceptance-auditor (VG21-O1, BH21-7, BH21-8, EC21-3, AA21-4).
- [x] [Review][Patch] The handoff's field amendment is narrower than the hold that C5 and C11h project [`:3476`] — the amendment lets a nonterminal record carry only `Retryable` and `RecoveryReasonCode`. C5 `:297` keeps "the committed result's original rejection event type even for a rejection event" and every other nullable public metadata value. The C11h vector (`:3456-3464`) asserts `EventCount: 1`, `RejectionEventType: 'order-rejected'` and `DrainAttemptCount: 3` on the `EventsStored` projection. These contradict the `CommandStatusRecord` `EventCount` parameter doc ("Completed status only") and `docs/reference/command-api.md:315-316` ("(Completed status only)", "(Rejected status only)"), and the gate names neither surface. An integration can read C5 as copying either the last nonterminal revision (nulls) or the committed result (values), so the outcome is not deterministic. The C11h vector also refutes pass-20 BH20-5's rejection ("the hold newly fills only `Retryable` and `RecoveryReasonCode`"). Fix: state the committed result as the source in C5; name every field the hold carries in the handoff and C6; and add both field-level surfaces to the Story 6.6 gate. Sources: acceptance-auditor+edge-case-hunter (AA21-1, EC21-5).
- [x] [Review][Patch] More shipped surfaces tie publication failure to terminal `PublishFailed` [`:339`] — besides the four named ones, the following all state the old semantics:
  - `docs/concepts/command-lifecycle.md:197-203` and `:251` ("If publishing fails, the command reaches the PublishFailed state");
  - `docs/reference/command-api.md:354-365` and `:439-454` (poll "until a terminal status is returned"; `PublishFailed` is terminal);
  - the `CommandStatus.PublishFailed` XML doc ("Terminal — events stored but pub/sub permanently failed");
  - the generated `docs/reference/api/…CommandStatus.md` and `…CommandStatusRecord.md` pages.

  The `command-api.md` status response table also has no `retryable` or `recoveryReasonCode` row, so Story 6.6's four-surface gate would pass with all of these unamended. Each pass has added surfaces by hand (two, then three, then four). Fix: name these surfaces in the handoff and C6. Make the gate require a repository search of every shipped XML doc, OpenAPI remark and docs page that defines command terminality, `PublishFailed` or per-status field nullability, with the named list as its floor. Append an addendum to the pass-20 AA2 addendum, which says "all four". Sources: blind-hunter+edge-case-hunter (BH21-5, EC21-6).
- [x] [Review][Patch] The candidate's frontmatter still says `in-progress` [`:5`] — it was set at `95fb1eff` and never changed. The record is `done`, and the 6.5a and 6.5b candidates carry `candidate`. Set it to `candidate`. Source: edge-case-hunter (EC21-4, candidate part).
- [x] [Review][Patch] D15's ledger evidence is stale in both directions [`deferred-work.md:5112`] — it says `OWNER_AUTOMATION` exempts "three planning documents and four gitlinks". After pass-20 P3, commit attribution checks the planning documents. Pass 19 added a fifth gitlink (`references/Hexalith.Builds`) to what is now `BOOKKEEPING`. Append a D15 addendum. Sources: blind-hunter+acceptance-auditor (BH21-9, AA21-5).
- [x] [Review][Patch] The pass-20 AA2 addendum cites `CommandStatusController.cs:43-46` for both halves of its claim [`deferred-work.md:5180`] — the in-flight `EventsStored` line is `:40` and the Retry-After wording is at `:37`; cite `:37-46`. Sources: blind-hunter+acceptance-auditor (BH21-6, AA21-6).

**Rejected (pass 21):**
- BH21-1/EC21-4 (record and sprint-row part): the record is `done`, the sprint row is `review`, and both notes say status is unchanged — false: bmad-build's closure sets the record to `done` and the row to `review` (as at `72c5814c` and `d598ddbf`), and this review's closure step syncs the row. The notes describe the implementation round; any other change edits the record.
- BH21-2 the pass-20 round closed without an independent review or Acceptance Auditor — low: this pass is that review, with all four layers, and the fix edits the record.
- BH21-10/AA21-6 (heading part) "No new defer" beside a new pass-20 ledger heading — low: the heading holds P6's addendum, in the same form as pass 19's D17 addendum under its own pass heading, and the wording is in the record.
- VG21-3 the attribution guard has no scripted positive control — low: it fires today, as VG21-3 and the parent reproduced for committed, uncommitted, merged-side and evil-merge edits. A control only guards against a hypothetical future mis-edit, and the attribution patch re-runs those probes.
- EC21-2 (mode part) a mode-blind `pin_size` survives — low: `pin_size` is the model's stand-in, not a canonical codec, and the pin's record encoding is the open pass-19 defer.

## Implementation Notes

2026-09-29, pass-21 patch round (owner option 1, "apply every patch"; candidate and `deferred-work.md` only):
- A8 partial set: C02e adds a 1,000-member set, 6.5a A8's legal maximum. It gives `RevisionZero` when every member is pinned and `CommandOutcomeHold` when its first, middle (500) or last member is missing. The new `[:5]`, `[-5:]` and `[:999]` mutations die at that set. Only truncations at or above the legal maximum, such as `[:1000]`, survive, and they are equivalent on legal input.
- Pin charge: C02e adds a pin at C1's largest decoded body and attestation (128 MiB and 6,123 bytes; literal `pin_size` 134,224,635) and a pin whose body, attestation and identity parts are one byte each (literal 40, smaller than any admitted pin). Each has its exact owner row, and the tenant and deployment totals are asserted after both. The new mutations each die in C02e: a charge floor at 903, charge caps at 1,652 and at 128 MiB, and a `pin_size` cap at 1,652. A former `min(…, 8192)` survivor also dies. Only a floor of 40 or less survives, and it is equivalent on admitted pins.
- Integrity script: the attribution query drops `--full-history`, so git's default history simplification lists only the commits that explain the named paths' current content. §Verification now names both failure triggers and their remedies: a new path outside the lists needs a re-pin of the path list; a new commit on a named other-owner path needs its full hash added to `OTHER_OWNER_COMMITS`. During this round, a concurrent process reset local `main` from `d344019e` to `c765329e`, the same story content rebased onto `origin/main` `f378afdb` (reflog: `reset: moving to c765329e`). `f378afdb` is another owner's Dapr authentication and readiness commit, and it added two unnamed paths, so the script was re-pinned as §Verification prescribes: its full hash joins `OTHER_OWNER_COMMITS`, and `ITrustedEffectJointRetentionPolicy.cs` and `AppChannelTokenReadinessHostTests.cs` join `OTHER_OWNER`. The prose now counts six named commits. An external process then pushed `c765329e` to `origin/main`, so local `main` and `origin/main` match; this round's edits are uncommitted.
- Compatibility: C5 states that the hold's metadata comes from the authenticated committed result and that the last nonterminal revision supplies only the UTC timestamp. C6 and the handoff list every known shipped surface, including the field-level `EventCount`/`TimeoutDuration` parameter docs and the `command-api.md` response-field table. The handoff allows a nonterminal hold record to carry C11h's committed-result fields. The Story 6.6 gate must also search the repository for further surfaces, with the list as its floor.
- Candidate frontmatter: `status: 'candidate'`, matching the 6.5a and 6.5b candidates.
- Ledger: the pass-20 AA2 addendum's controller citation is corrected to `:37-46`. A pass-21 heading holds a second AA2 addendum and a D15 addendum. The integrity script's `deferred-work.md` label names them. `scripts/check-deferred-work.py` exits 0.
- Verification: both candidate §Verification blocks, extracted by fence line numbers (3503/4109 and 4115/4227), exit 0 on the working tree at `c765329e`: 42 families, 176 mutations each rejected in its owning family, and the integrity success line. This supersedes the 169 count below. The parent also ran a scratch clone of `c765329e` with these edits committed:
  - HEAD passes, and so does a clean merge of `origin/main` into `d344019e` plus these edits, which the old `--full-history` query fails.
  - The script fails, as intended, on an uncommitted and on a committed `AggregateActor.cs` edit, a story edit on the merged side, an evil merge, an unnamed `src` edit, a protected-artifact edit and a new unlisted path.
  - `git diff --check` passes.

2026-09-29, pass-20 fixes to the pass-19 patch round (candidate and `deferred-work.md` only):
- A8 partial set: C02e now also loops over sets of 2..5 members, all pinned in an uncharged `Pin` store so the capacity totals stay exact. Each all-pinned set gives `RevisionZero`, and a set missing any one position gives `CommandOutcomeHold`. The new `A8 partial set prefix only` (`[:2]`) and `A8 partial set suffix only` (`[-2:]`) mutations die in C02e.
- Pin charge: a pin whose body is `plain[:100]` has the fixed stand-in size 903, owner row `(b'tenant-capacity', 'GlobalPin', 903 + MIB)` and an exact tenant charge. The deployment `capacity.total` is now asserted after `other-held`, `held-3` and this pin. The new `pin charge floor` mutation (`max(pin_size(candidate), 1645)`) dies at that vector.
- Integrity script: other-owner paths are now checked by commit attribution rather than a blanket exemption. `OTHER_OWNER` covers the planning artifacts, evidence, `deploy/README.md`, guides, runtime and test files. Each must have no worktree diff against `HEAD`, and every commit in `BASELINE..HEAD` that touches any of them must be one of five other-owner commits named by full hash in `OTHER_OWNER_COMMITS`: `4fcb2b5c`, `489e5d76`, `33688a83`, `7509d952` and `771269ae`. Unnamed runtime/test/deploy/docs paths keep the `git diff --quiet BASELINE` check. Only the ledger, the sprint row and the gitlinks (`BOOKKEEPING`) are still admitted by the path list alone. The script also names `771269ae`'s three paths (`deploy/README.md`, `docs/guides/configuration-reference.md`, `docs/guides/trusted-effects.md`), because `origin/main` is one commit ahead of local `main`. This supersedes the pass-19 note's sentence that an edit to a named other-owner runtime path still passes (the D15 limitation). It also supersedes its claim that the labels' rebased hashes "match `origin/main`": they are ancestors of `origin/main`, which now also holds `771269ae`. Local `main` was not pulled, rebased or fast-forwarded.
- Compatibility: the handoff and C6 name the `CommandStatusController` status endpoint's OpenAPI remarks, which list `PublishFailed` after retry exhaustion as terminal, as a fourth shipped surface. Story 6.6's gate now covers all four. `DrainReasonCodes` is internal and not listed.
- Ledger: one open AA2 addendum is appended under a new pass-20 heading. It cites `CommandStatusRecord.cs:4-5` and `CommandStatusController.cs:43-46`; existing entries are unedited. `scripts/check-deferred-work.py` exits 0.
- Verification: both candidate §Verification blocks exit 0 on the working tree (`cc79c03a` plus these edits) and on a scratch clone of `origin/main` (`771269ae`) with these edits committed: 42 families, then 169 mutations each rejected in its owning family, then the integrity success line. In that clone the integrity script fails, as intended, on an uncommitted and on a committed edit to `AggregateActor.cs`, on an unnamed `src` edit, an unnamed `docs` edit, a protected-artifact edit and a new unlisted path. This supersedes the 166 count in the pass-19 note below. Record and sprint status are unchanged.

2026-09-29, pass-19 patch round (candidate and `deferred-work.md` only): applied all five pass-19 action items.
- A8 partial set: C02e adds `('still-missing', 'held')` → `CommandOutcomeHold`, a three-member set missing only its middle member (`CommandOutcomeHold`) and an all-pinned two-member set (`RevisionZero`). Last-member-only (`expected_members[-1:]`), first-member-only (`[:1]`) and end-members-only mutations each die at their own vector.
- Pin-CAS charge: the held pin's owner row must be `(b'tenant-capacity', 'GlobalPin', 1645 + MIB)` under `pin:held`, and a third pin with a 7-byte-longer attestation must have the fixed stand-in size 1,652 and add exactly `1652 + MIB` under `pin:held-3`. Constant-size charge (`1645`), constant `pin_size` (`1645`), `RetainedObject` kind, dropped `pin:` namespace and `object:` namespace mutations each die at those vectors. This corrects the pass-18 note below: its second pin had the same 1,645-byte size as the first, so "by its own size plus `o`" was unverified.
- Compatibility: the handoff and C6 name the `CommandStatusRecord` class summary ("Non-terminal states have null values for terminal-specific fields") as a third shipped surface, and Story 6.6's gate now covers all three. The candidate states the baseline writer set as terminal `Completed`, `Rejected` or `PublishFailed` records, because the drain-completion writer (`AggregateActor.cs:2648` at the baseline) also sets `Retryable: false`, on `Completed` or `Rejected`; the finding's "only on `PublishFailed` and `Rejected`" omitted it. The contradiction is unchanged.
- Integrity script: the `deferred-work.md` and `sprint-status.yaml` comments now list every story commit, including the pass-17 resolutions, pass-18 D1/D2 and D17 correction, the `review` flip, and the pass-19 reopen and defers. After the pass-19 review, a concurrent rebase onto `origin/main` (reflog: `rebase (start): checkout origin/main`) replayed `17ccbed5` and `36c29e03` as `d598ddbf` and `cc79c03a` on top of three other-owner commits: `489e5d76` (rollback-probe evidence), `33688a83` (trusted-effect runtime, tests and deployment guides) and `7509d952` (security guides). `cc79c03a` also bumps `references/Hexalith.Builds`. The unchanged script therefore failed at `cc79c03a` with 43 unnamed paths, so, as §Verification prescribes, the path list was re-pinned rather than the story changed. `OWNER_AUTOMATION` now names the Builds gitlink and the 42 other-owner paths with their commits, and the runtime/test/deploy/docs `git diff --quiet` excludes exactly those named runtime, test and guide paths. Every other runtime/test/deploy/docs path, and every protected artifact, is still checked. The labels cite the rebased hashes, which match `origin/main`.
- Ledger: a pass-18 heading now precedes D1/D2 in `deferred-work.md`; `scripts/check-deferred-work.py` exits 0 and attributes both to pass 18.
- Verification: both candidate §Verification blocks, extracted by fence line numbers and run verbatim, exit 0 on the working tree and on a scratch clone of `cc79c03a` with these edits committed: 42 families, 166 mutations each rejected in its owning family with its named exception, and the integrity success line. This supersedes the 158 count below. Each new mutation was also confirmed to die at the vector added for it. In the clone, the integrity script fails, as intended, on an edit to an unnamed `src` file, an unnamed `docs` file or a protected artifact, and on a new unlisted path. It still passes an edit to a named other-owner runtime path; that is the open D15 limitation. `git diff --check` passes.
- Status is unchanged (`in-progress`, sprint row `in-progress`); review and closure remain the parent's and owner's steps. Provider, broker and injected-crash vectors remain unexecuted, AD-13 remains `UNAPPROVED` and no Story 6.6 authority is claimed.

2026-09-29, pass-18 patches P1–P4 (candidate only): C03e adds a topic-only and a component-only scope vector, each `Conflict`, with single-field mutations. C02e adds a two-member partial expected set that must stay `CommandOutcomeHold` (`any`→`all` mutation); a second MessageId pin whose charge grows the counter by its own size plus `o`; and a pin under a second account whose charge lands on that account (constant-owner and fixed-account mutations). The capacity vector now asserts the fixed literal 1,645 for the held pin's `pin_size` and `1645 + MIB` totals, with a `pin_size` body mutation; the literal pins the model's stand-in size, not a canonical pin codec. The first candidate §Verification block exits 0 with 42 families and 158 mutations, each rejected in its owning family, superseding the 152 count below.

2026-09-29, pass-17 patch round (owner option 1 for P0; all ten action items are patches, so no loopback): applied every pass-17 action item in the candidate and `deferred-work.md`.
- P0: a full publication-retention counter at the pin CAS leaves no pin, no send and no A8 revision zero. The POST reply and status inspection therefore return A8's existing `CommandOutcomeHold` for a missing first pin, never `EventsStored` or a pending row, and the hold adds no `Retryable`, `RecoveryReasonCode` or `DrainAttemptCount` value of its own. The pin CAS resumes only after authenticated capacity readback shows room, retrying the same pin bytes and charge. C1, C6 item 8, C7 and the handoff state that the tenant and deployment levels are discovered after commit, superseding 6.5a A8's no-post-commit-discovery rule for those two levels only, with no admission backpressure. Counter recovery now precedes "the next pin CAS, side-record write or attach", not "new admissions".
- Accepted-delivery keys: the pinned intent now carries outbox tags `0a`, `0b`, `12` and `0e`, plus the immutable store for the reference form. `accepted_scope_fields` rejects a scope whose component/topic differ from tags `0a`/`0b` before it recomputes the ID. The finding's probe (`pubsub.orders`/`events` with its own derived ID) and a pinned ID under foreign tags both conflict, and reference-form keys and log bytes equal the inline-form ones.
- B1 charge point: `Pin.create` charges the exact pin length plus `o` through the C01d counters before it stores the pin; an exact replay charges nothing. A composed C02e vector fills the counter to one byte short, then requires `PublicationPinCapacityHold` with no pin, unchanged counters, a held send and A8 `CommandOutcomeHold`; after a refund it requires an exact `length + o` charge and revision zero. Mutations remove the charge, store the pin before charging, inflate the charge and drop both A8 outcome guards.
- Killing vectors: the pass-16 note's claim that every guard that loop added had a killing vector was false. Single-condition vectors and mutations now cover the finding's list: `not closure_proved`, `decoded < 1`, the C06 nonce, each C08g proposal precondition, the reference-form accepted intent and the `trust_key_id` type check. They also cover every other new operand a sweep found: C01b Binary JSON overhead; C01c byte-typed tags `0a` and `12` and a nonempty reference address; C01d overhead sign, account, owner, integer size and charged-owner refund; C02e resolution of an Unknown after member acceptance; `checked_n` integer type; canonical attestation re-encoding; the C03c input-version type; the C06 revision type; the C08d position type; the C08h maximum type; the C11b replayed anchor; and the C11c commit-UTC byte type. The combined `nonempty carrier attestation/headers`, `no early capacity refund`, `proposal preconditions` and `membership revision advance` mutations are split into single-condition mutations.
- Prose and labels: P1 names both shipped surfaces that define `Retryable=false` as terminal (the `CommandStatusRecord` XML doc and the retryability table in `docs/operations/drain-failure-reason-codes.md`) and that guide's missing `publication_retry_exhausted_hold` reason-code row, in the handoff and in C6's compatibility paragraph. P2 names every Binary `ce-*` header, including optional `ce-subject`/`ce-time`. The integrity-script labels now attribute `deferred-work.md` and `sprint-status.yaml` to this story's own bookkeeping and list each gitlink's actual bump commits; its behavior is unchanged.
- Ledger: the 6.5a BH6-1 destination-ID entry and the EC15-17/25 entry are `resolved`, and D17 now quotes the shipped first-failure writer (`retryable: drainReminderArmed || recoveryEntryTracked`, `AggregateActor.cs:1719-1727`).
- Verification: both candidate §Verification blocks, extracted and run verbatim, exit 0 on the working tree and on a scratch clone with these edits committed. They report 42 families, 152 mutations each rejected in its owning family with its named exception, and the integrity success line; `scripts/check-deferred-work.py` exits 0. A single-condition sweep replaced each `or` operand of every raise-guard on model lines added or changed since `801f3e52` with `False`: 151 removals, 38 survivors. Four survivors are new operands that an adjacent guard always pre-empts: the C01c reference-length check (by `size < 1 or size != len(address)`), the C01c digest-length check (by the SHA-256 equality), the C08e proof-arity check (by equality with an installed six-field rule) and the C08d attempts type check (by `checked_n`'s typed hold). The other 34 are operands that the matching `801f3e52` guard already had; they stay under D13. The same sweep over lines changed since `72c5814c` leaves no survivor. This supersedes the 120-mutation count, the `EventsStored` pin-hold wording and the killing-vector claim in the pass-16 entry below.
- Status: the record is `in-review` and the sprint row `review`; closure under the owner bar is the owner's step. Provider, broker and injected-crash vectors remain unexecuted, AD-13 remains `UNAPPROVED` and no Story 6.6 authority is claimed.

2026-09-29, pass-16 patch round (owner resolution of root B1; no loopback): applied P1–P10 and B1 in the candidate. `Retryable=false` is now stated as a public-contract change against the shipped `CommandStatusRecord` doc. The conversion wording names the mode-specific complete header image. The purpose-02 key ID is bounded to 1..738 bytes (5,385 + 738 = 6,123). Each global pin is charged at its exact size at the pin CAS before any send, replacing the admission-time reservation. A shared object keeps its first charged account. Accepted-delivery keys recompute the destination ID from the pinned outbox intent, and the plan-time derivation source is stated. The carried EC15-17/25 guards are fixed, and every guard this loop added now has a killing vector and mutation, except three conditions that an earlier guard always pre-empts. The parent re-ran both candidate §Verification blocks on the working tree and on a committed scratch clone: 42 families, 120 mutations each rejected in its owning family, integrity success, exit 0. This supersedes the 79-mutation count and the pin-reservation wording in the entry below. D1–D19 are appended to `deferred-work.md`, and its checker exits 0. The earlier EC15-17/25 and 6.5a BH6-1 ledger entries are now resolved but left unedited for closure bookkeeping.

2026-09-29, pass-15 focused loop under the owner routing bar: amended the candidate in place; the pre-loop candidate is the committed `801f3e52` content.
- Destination ID (BH15-9a): C1 derives one canonical `destinationId`, `hxdst1-` plus lowercase-hex SHA-256 over framed component, topic and the read-back configuration hash (71 bytes; component/topic 1..1,024 strict UTF-8). Four fixed known answers cover the inline/reference forms, both delimiter shifts and a configuration change. Every destination field and both accepted-delivery keys use it, and C1 and the handoff record that it resolves the open 6.5a BH6-1 ledger item.
- Capacity (BH15-12): `PublicationPinCapacityHold` has exact per-tenant and deployment publication-retention ceilings (`1 GiB ≤ tenant ≤ deployment`, per-object overhead `o`) over global pins, legacy side records and retained objects, reusing B6's pattern. Charges precede send, side-record write or attach; a known answer and a C6 item 8 entry were added.
- Prose fixes: one 1..6,123-byte decoded attestation bound for both modes (EC15-1); Structured carriers reject every `ce-*` header (EC15-4); header values reject CR, LF and NUL (EC15-5); the handoff replaces the unenforceable `Retryable=false` client fence (BH15-10).
- Models: EC15-2/3/6–15/18–24/26/27 are corrected in C01b/C02/C02b/C02c/C02e/C02f/C03b/C03c/C03e/C04/C05c/C06/C08d/C08f/C08h/C11b/C11c/C11d/C11f/C11g, each with a positive and a negative vector; the prose now states every rule those models enforce. New families C01c and C01d model the destination ID and capacity. The duplicate `C02` labels and `C04/C05c` became `C02e`, `C02f` and `C05c`.
- Verification: the candidate lists all 42 family lines and 79 mutations (37 retained, 42 new). Each target must occur exactly once and die in its owning family with its named exception. The integrity script is `baseline_commit`-relative, pins frozen-block SHA-256 `31b357f59c13c76b77ed946584c9510093e459bd4db13b0a8c5b7e64c95a6b96` and names the owner/automation paths in the range.
- Results: both candidate §Verification blocks, extracted and run verbatim, exit 0 (42 families; 79 mutations rejected in their owning families; the integrity success line). Deliberately broken copies (wrong family, duplicated target, wrong exception, changed frozen digest, unlisted changed path) each fail. The destination-ID known answers were recomputed independently with `sha256sum`. All 24 relative links resolve; protected artifacts, `src`, `tests`, `deploy` and `docs` match the baseline; AD-13 remains `UNAPPROVED`.
- Not done here: EC15-17/25, BH15-11 and BH15-13 stay deferred in `deferred-work.md`. Provider, broker and injected-crash vectors remain unexecuted, so no activation readiness or Story 6.6 authority is claimed.

2026-09-28, human-authorized third review cycle: Review pass 12 exceeded the second cycle's loop limit with eight unresolved `bad_spec` contract roots. Resetting the iteration counter opens a new review cycle; it does not resolve those findings or establish activation readiness. The pre-correction candidate is preserved byte-for-byte at `/tmp/bmad-6-5c-before-authorized-cycle-3.md`.

Cycle-3 loop-3 implementation: Re-derived the pass-14 contract roots around one destination-bearing codec-02 Accepted-delivery log and atomic reverse-index bundle, a discriminated mixed-kind retained-object anchor with nine-field attachment-v2, fifteen-field purpose-2c extension and separately keyed forward record, and an exact eighteen-tag provider effect readback consumed by `EffectReceiptHash` codec 03. Repaired the retained direct models for the fixed historical-obligation oracle, zero-send proof bytes, canonical aliases/proof generations, exact log/index/filter framing, full drain compare state, typed eight-tag terminal claims with exact Auth/count-framed Evidence, and the remaining input/state guards. The exact candidate extraction prints all 40 expected family lines, including the fixed C11g digest; all 37 named guard mutations are rejected, and every frozen matrix row maps to a passing family in C7. All 24 relative links resolve, the frozen block matches HEAD byte-for-byte, and only this record plus the candidate differ from HEAD. `git diff --check` passes, the five protected artifacts and runtime/tests/references/deploy/docs match HEAD, and AD-13 remains `UNAPPROVED`. Production provider, broker and injected-crash vectors remain unexecuted, so this documentation candidate does not establish activation readiness or authorize Story 6.6.

Cycle-3 loop-2 implementation and parent audit: Resolved the eight pass-13 contract roots with an acyclic renewal-head/post-CAS receipt, one `HistoricalAcceptedObligationHash`, an Accepted-delivery reverse index, purpose-2c mixed-kind retained-object extensions and per-delivery identity attachments, Structured complete-route acknowledgement, an exact 23-field legacy manifest and a linearizable 64-variant ledger. The direct header/core/routing, mapping, canonical-alias, atomic-attach, partition-manifest, drain-head, closed-AuthMode and typed-terminal-root models now include fixed C08c/C11g golden vectors. The parent independently extracted and ran all 40 model families; all passed, and all 15 prescribed guard mutations were rejected. All 24 relative links resolve, every frozen matrix row maps to a passing family in C7, the frozen block is byte-identical to HEAD, and only this record plus the candidate differ from HEAD. The five protected artifacts and runtime/tests/references/deploy/docs match HEAD, `git diff --check` passes, and AD-13 remains `UNAPPROVED`. Provider, broker and injected-crash vectors remain unexecuted; this documentation candidate does not establish activation readiness.

Cycle-3 loop-1 implementation: Resolved all eight pass-12 contract roots in C1–C5. A purpose-`2a` create-once outcome now fences membership changes between the immutable pin and first acceptance; purpose-`13` historical renewals have a complete old-obligation key, signed claim and exclusive CAS chain. `EventEffectKey` now includes physical subscription identity, and the effect contract separates its precommit record from the provider-assigned atomic postcommit receipt/readback. Purpose-`2b` canonical physical-object mappings give aliases and refreshed AD-31/broker proofs one provider-native handle, canonical ID and shared addressed/unidentified obligation head. Terminal drain/no-accept/policy claims now carry an exact `AuthMode` discriminator consumed by source hashes and `TerminalProofRoot`. Strengthened C02b and C11a/b/c/e/f/g directly reject missing result rows, changed request images, absent zero-send proof, renewal-owner changes, cross-subscription effect collisions, canonical-ID forks, reservation scope substitution, signed/CAS ETag mismatch, incomplete terminal source bytes and Auth variant substitution. All 40 embedded Python model families passed; ten targeted guard mutations failed as intended. All 24 relative link occurrences resolve, the five protected artifacts and runtime/tests/references/deploy/docs match HEAD, and `git diff --check` passes. Provider, broker and injected-crash vectors remain unexecuted; this documentation candidate does not establish activation readiness.

Cycle-2 loop-5 parent audit: Independently extracted the fenced Python block and ran 40 passing model families. Four further mutations of predicted accepted images, provider effect proof, signed proposal retry and preserved rejection metadata failed as expected. Verified all 24 relative links, frozen intent/matrix identity to HEAD, and the two-file changed-path footprint; `git diff --check` passed. The C7 mapping covers every frozen matrix row with a passing local check. Production provider, broker and crash evidence is still unexecuted.

Cycle-2 loop-5 implementation: Restored the reviewed pass-10 candidate snapshot and resolved the routed pass-11 contract roots in C1–C5. The global pin now precommits exact predicted accepted body/header images before send; the broker compares actual images atomically. Addressed and unidentified storage obligations use one canonical physical-object key/head, with proof generations treated as verified values. C3 binds effect decisions to postcommit provider receipt/readback and frames the route-decision key; C3 physical-filter identity derives from C2's signed Accepted result and an immutable broker log entry. C5 defines acyclic drain/no-accept/policy source hashes and TerminalProofRoot, preallocated signed drain-head ETags, an unsigned branch-scoped first-carrier proposal key, and preserved rejection metadata with Retry-After as status polling. All 32 retained and eight focused Python check families passed; eight targeted guard mutations failed as intended. All 24 relative links resolve, the frozen block and five protected documents match HEAD, only this execution record and candidate differ from HEAD, and git diff --check passes. Provider, broker and injected-crash vectors remain unexecuted; this documentation candidate does not establish activation readiness.

Cycle-2 loop-4 implementation: Restored the reviewed pass-10 candidate snapshot, then resolved the eight routed contract roots in C2–C5. The old accepted route now owns one historical replacement mapping/CAS with cross-provider exclusion; physical-filter identity derives from signed Accepted delivery plus handoff; a shared retained object has one partition/reference-scoped union fence across all handoffs; legacy attempt CAS, physical-source, route/receipt/bind and purpose-29 terminal-proposal hashes have explicit complete-byte inputs and acyclic post-CAS readback. A final class-01 rejection at the signed maximum has a typed nonterminal `PublicationRetryExhaustedHold` and operator gate. C02/C02c/C05c and focused C02d/C03e/C05d/C08h checks cover unapproved unique headers, canonical conversion/decoded equality, class-02 closure, competing mapping, stable filter identity, shared-object attachment/closure, CAS hash order and exhausted-retry proposal authority. All 32 embedded Python check families passed; five targeted mutations of those guards failed as intended. All 24 relative links resolve, `git diff --check` passes, the frozen intent/matrix and five protected documents match HEAD, and only this execution record plus the candidate differ from HEAD. Provider, broker and injected-crash vectors remain unexecuted; this documentation candidate does not establish activation readiness.

Cycle-2 loop-3 implementation and parent audit: Re-derived C1/C2 duplicate-field admission and conversion images; C3/C4 forward capture links, complete authenticated obligation entries/closures, atomic post-CAS receipts, exact legacy variant side records and purpose-18-anchored physical version chain. Corrected C02 nonce uniqueness, C05c duplicate generation, C08d contiguous A8 revisions and C08g failed-head proof. The parent extracted and ran all 28 embedded Python check families; all passed. Four independent nonce, capture-generation, skipped-revision and published-head guard mutations failed as intended; the implementer reported seven additional killed mutations. All 24 relative links resolve, `git diff --check` passes, and the frozen intent/matrix are byte-identical to HEAD. The only paths changed from HEAD are this record and the candidate; five protected documents and runtime/tests therefore match HEAD. Every frozen matrix row has a passing local check in the C7 mapping: retry C01/C02/C07, multiple routes C03/C06, legacy C04, poison C01b/C04b/C05, and rollout/time C01/C06/C09. Provider, broker and injected-crash vectors remain unexecuted; no activation readiness is claimed.

2026-09-28, human-authorized second review cycle: The first cycle stopped after review pass 6 at the workflow limit. Its full triage history remains below; resetting the iteration counter starts a new cycle, not a claim that the five unresolved specification roots are fixed. The baseline commit remains unchanged. The pre-correction candidate is preserved at `/tmp/bmad-6-5c-before-authorized-cycle-2.md`.

Cycle-2 implementation: Updated C1/C2/C4/C5 and the embedded C02/C04/C05/C05b/C08/C08d models for the five pass-6 roots and direct model gaps. Independent verification extracted and ran all 22 embedded checks; seven targeted guard mutations failed as intended. A first physical-scope mutation exposed one missing negative model case, which was added and then killed on rerun. All 24 relative links resolve; the frozen block matches HEAD byte-for-byte; only this execution record and the candidate differ from HEAD; `git diff --check` passes. The five protected documents and runtime/tests have no story diff. C7 provider, broker and injected-crash vectors remain unexecuted and no activation readiness is claimed.

Cycle-2 loop-2 implementation: Re-derived the 6.5c candidate from the preserved review-8 snapshot. C1 now sizes Structured carriers from actual decoded length and requires authenticated full-byte comparison throughout late-duplicate obligations. C2 atomically accepts complete request headers and separately binds request/accepted modes, renderings and full header images. C3/C4 give unidentified physical quarantine a separate no-MessageId acknowledgement path, replace per-route capture fences with one complete addressed-object obligation set and monotonic version chain, and explicitly supersede the draft 4 KiB effect-receipt cap with 16 KiB in the integration handoff. C5 rejects an all-Accepted failure and binds terminal public status to an atomic final-head pointer over a branch-scoped proposal and its original decision UTC. Focused C02b/C02c/C04/C05c/C06/C08b/C08d/C08e/C08g checks cover pending rows, exact duplicate bytes, active shared fences, header changes, terminal classes, per-member state, pre-create clock predecessors and pointer races. All 28 embedded model families passed; nine targeted guard mutations failed as intended. All 24 relative links resolve, the frozen block and five protected documents match HEAD bytes, only this execution record and candidate differ from HEAD, and `git diff --check` passed. Provider, broker and injected-crash vectors remain unexecuted; this documentation candidate does not establish activation readiness.

Cycle-2 loop-1 implementation: Rebuilt the reviewed candidate with complete outbound-header binding and a preservation probe gate, a purpose-specific parent-member successor chain, A8-compatible occupied-revision clock recovery, pre-send broker admission proof, addressed capture obligation fencing and authenticated drain-attempt counts. C02b/C05c/C08e/C08f and strengthened C08d provide local positive/negative vectors. Independent extraction ran all 26 embedded checks; six guard mutations for successor CAS, addressed expiry, clock predecessor/occupied outcome, drain count and pre-send prior-send exclusion failed as intended. All 24 links resolve, the frozen block matches HEAD, only this record and candidate differ from HEAD, and `git diff --check` passes. Provider, broker and injected-crash vectors remain unexecuted.

2026-09-27: Wrote C1–C7 in the existing 6.5c candidate. Source inventory covers the current outbox, subscriber marker, raw ingress, capture and public status seams. The proposed contracts consume 6.5a A3–A8 and all ten 6.5b integration gates. `BH37-9` is accepted as a historical wording conflict; the candidate retains the original-offset `T`/`O(T)` codec and four byte-level digest vectors. Runtime and historical files were not edited.

Independent review found that the first C4 draft acknowledged legacy JSON after handoff storage, before every addressed route had completed. C3/C4 and local checks C04/C05 now require broker acceptance and all durable route results before physical acknowledgement; poison requires capture-backed route quarantine or proved physical nonadmissibility with full-byte retention. This correction leaves the approved frozen block intact.

Local verification: C01–C10 passed when extracted from the candidate and run with `python3`; six digest/acknowledgement guard mutations failed as intended. All 24 relative links resolve. The normative draft, historical triage/design notes, and 6.5a/6.5b candidate files match their baseline bytes. `git diff --cached --check` passed. Future production/provider and injected-crash vectors remain unexecuted; local models do not prove provider readiness. Two concurrently modified submodules are outside this story and were excluded from staging and checks.

Review-loop-1 implementation: restored the sound candidate and added C1 separate encoded/decoded/header limits, C2 accepted-route drain authority, C3 canonical `Filtered` receipt, C4 bounded exact-attempt records/side-record accounting/stable physical quarantine, C5 authenticated terminal source records, and the corresponding C01b/C03/C04/C04b/C05/C06/C08 model cases. The parent independently ran all embedded checks and killed eight guard mutations. All 24 relative links resolve, five protected artifacts match baseline bytes, `src/` and `tests/` have no story diff, and `git diff --cached --check` passed. Retry, multi-route, legacy, poison and rollout matrix rows each have a passing local check; C7 keeps production/provider/crash vectors unexecuted. The unrelated submodule changes remain excluded.

Review-loop-2 implementation: corrected C1 transport relation, C2 per-attempt receipt renewal and historical grant/provider mapping, C3 exclusive route decisions and accepted-revision filter input, C4 feasible streaming retention and addressed broker full-byte reference, and C5 ordered terminal fence, segmented evidence, full public projection and committed `PublishFailed` replay gate. C01–C10 plus C01b/C04b/C08b pass when extracted from the candidate; the parent killed nine independent guard mutations before the final C08b addition and independently reran all checks afterward. The 24 relative links resolve, the five protected artifacts and `src/`/`tests/` remain unchanged, and `git diff --cached --check` passes. Each frozen matrix row has a passing local check. C7 explicitly leaves production provider, broker and crash-injection evidence unexecuted; this documentation candidate does not establish activation readiness.

Review-loop-3 implementation: added the canonical purpose-14 catalog filter claim/input, fenced `EffectReserved` takeover with uncertain-effect reconciliation, discriminated AD-31/broker quarantine references, zero-attempt terminal member proof, exact segment framing and corrected C02/C04/C10 local models. C01–C10 plus C01b/C03b/C03c/C04b/C05b/C08b/C08c pass independently; six targeted guard mutations fail after strengthening two negative assertions. All 24 relative links resolve, five protected artifact hashes and `src/`/`tests/` remain at baseline, and the story diff passes `git diff --cached --check`. Each frozen matrix row has at least one passing local check; C7 keeps production/provider/crash evidence unexecuted.

Review-loop-4 implementation: restored the fourth candidate snapshot and added a unique broker operation key with authenticated parent send binding and cross-destination terminal fence; an acyclic, signed pre-Prepared retry policy and member plan; compact terminal rows that verify full 1,024-byte identifiers; a signed revision clock; signed physical quarantine source records; and append-only takeover history. C04/C03b/C03c/C06/C10 local checks now cover the recorded edge cases. C01–C10 plus C01b/C03b/C03c/C04b/C05b/C08b/C08c/C08d pass from the extracted Python block. Seven targeted digest, acknowledgement, owner, route-scope and identifier-bound mutations fail. All 24 relative links resolve, five protected artifacts match HEAD, and both `git diff --check` and `git diff --cached --check` pass. Runtime/tests were not edited; provider and crash-injection vectors in C7 remain unexecuted, so this candidate does not establish activation readiness.

Review-loop-5 implementation: restored the fifth candidate snapshot and resolved every routed pass-5 finding in C2–C5. Broker send identity and the parent fence now include authenticated tenant; C3 receipt sizing and preflight cover admitted identifiers; accepted-time filter proof survives ordinary expiry; unidentified poison uses a signed isolated capture scope and active retention obligation fence; zero-attempt terminality binds reason-specific pre-send and complete post-fence ledger evidence; the A8 no-op branch precedes policy creation; and takeover tag 02 has one exact framed hash. C02/C04/C06/C08c/C08d and focused C03d/C05/C08a local checks cover new send IDs, exact headers, two destinations, one-based positions, identifier bounds, receipt capacity, scope/retention and no-op. Embedded Python checks passed; six digest/acknowledgement/scope/fence/position/identifier mutations failed as intended. All 24 relative links resolve, and the candidate passes git diff --check. Provider, broker and injected-crash vectors remain unexecuted; this documentation candidate does not prove activation readiness.

## Spec Change Log

2026-09-29, owner resolution after review pass 16 (intent_gap on root B1): The owner chose to charge each global publication pin at its exact size at the pin CAS before any send, replacing the undefined admission-time "conservative planned size" reservation, and to close after patching without a pass-17 review. Known-bad state avoided: a capacity hold whose admission-time firing point no two implementations can agree on. KEEP: the canonical `destinationId` derivation and its four known answers, the per-tenant/deployment ceilings and their side-record/attach charge points, the 42 unique family labels, the owning-family mutation harness and the `baseline_commit`-relative integrity script with its pinned frozen digest.

2026-09-29, owner routing decision after review pass 15 (intent_gap BH15-4): The owner adopted the Story 6.5a routing bar, now recorded in the frozen Boundaries block. Pass 15's four `bad_spec` roots split under it:
- BH15-9a (destination ID, a non-deterministic key) and BH15-12 (an ungrounded capacity hold) are fixed in this loop.
- BH15-11 and BH15-13 go to Story 6.5 integration through `deferred-work.md`, together with EC15-17/25 and the non-story BH15-14/15/16.

The candidate is amended in place, not reverted. The pass-15 focused-loop tasks give the exact scope.

Known-bad states this avoids:
- accepted-delivery keys forked by writer-selected destination IDs;
- a capacity hold that no implementation can evaluate;
- an integrity script that fails on every committed state while its scope checks test nothing;
- a mutation harness that counts a crash as a kill;
- model families that accept states the prose forbids.

KEEP: Every earlier KEEP stays binding, with one exception: the frozen block now carries the owner decision, so the integrity check pins the new block's digest instead of comparing bytes with HEAD. Also keep:
- the 40 passing families and 37 rejected mutations;
- the 24 links and the protected artifacts;
- the AD-13 `UNAPPROVED` receipt and the documentation-only footprint.

Add no contracts beyond the listed tasks. At the next review, a finding outside the bar is deferred, not fixed.

2026-09-28, authorized cycle 3 loop 3 after review pass 14: The reviewed candidate is preserved byte-for-byte at `/tmp/bmad-6-5c-before-review-14.md`. Re-derive the three non-frozen contract roots below before applying the retained direct model fixes. The frozen intent and documentation-only boundary are unchanged.

- C2/C3 Accepted delivery: replace the contradictory overlay on `HX-EV-ACCEPTED-DELIVERY-LOG-1` with one exact current codec/version. Assign every field, including destination ID and `HistoricalAcceptedObligationHash`, one ordered tag and type; give its field count, bounds, stable key, purpose-28 carrier and atomic reverse-index/log receipts consistently. Remove or explicitly historicalize the old tag-`0a` `ResultObservationHash` interpretation. `FilterAcceptedSourceHash`, the reverse index, redelivery lookup and C11d must consume the same exact claim bytes without Python-specific rendering.
- C3/C4 retained objects: make both physical-initial→addressed and addressed-initial→unidentified transitions constructible under one head. Define a discriminated initial anchor accepted by capture links, route proofs, closure records and readback; define the unidentified purpose-18 source variant for an extension-backed join without requiring a forbidden second physical initial fence. Remove the attachment/link cycle: the identity attachment committed in the extension contains only already available identity, scope, retention and opening evidence; bind the later capture link or physical-quarantine receipt through a separately keyed authenticated forward record and exact hash/readback rule. Preserve the original initial record/source and full union in either direction.
- C3 effect evidence: define the authenticated provider readback receipt as an exact domain/version/tagged codec with field types, bounds, authority, expected/result generation/ETag or transaction identity as applicable, complete stored record/effect/decision keys and byte hashes, and an acyclic installed-record relationship. `EffectReceiptHash`, duplicate recovery and route authorization must hash those exact bytes; provider-specific DTO serialization is not an identity codec.
- After the contracts are sound, repair every direct check retained from pass 14: replace obsolete/unframed C03e with final OP-2/reverse-index framing; bind exact zero-send proof bytes in C11a; exercise multiple aliases/proof generations on one C11b fence; encode/decode the exact reverse index in C11d; fully validate C11f predecessor compare state, count/latest pairing, issuer/authority/UTC and generation; parse complete eight-tag C11g claims, exact Auth and counted Evidence; correct purpose-2c's field count; reject empty legacy attempt keys, noncanonical obligation lists, missing roster operation identity, unsigned reason classification, missing revision-clock UTC, unbound version predecessors, contradictory cancellation readbacks, post-mutation canonical-map failures, invalid log generations and unproved exhausted status. Add the fixed `HistoricalAcceptedObligationHash`/filter-operation oracle and mutations for its framing, drain compare fields and Auth framing.
- Keep the candidate verification block reproducible and update its expected mutation count/names for every new guard. Continue to record exact positive, mutation, link, frozen, protected-scope and `UNAPPROVED` results. Do not add runtime/tests or CI automation here; carry VG14-4 for separately authorized work.

Known-bad state avoided: two byte meanings under one accepted-log codec, destination identity with no tag, a cross-kind join that requires an initial record forbidden by the same head, an immutable attachment that depends on a future link/receipt, effect hashes over provider-selected readback serialization, and local models that accept stale, malformed, unframed or incompletely bound evidence.

KEEP: Preserve one `HistoricalAcceptedObligationHash`, the atomic reverse index and immutable log ID, Structured/Binary complete-route acknowledgement, exact 23-field legacy manifest and linearizable 64-variant ledger, purpose-2c one-head union intent and per-delivery identity/scope/retention evidence, acyclic renewal/effect commit receipts, exact request/accepted images, canonical object/alias chain, signed routing values, full drain codec, closed terminal AuthMode, fixed C08c/C11g vectors, all sound cycle-2 and cycle-3 repairs, 40 passing families, all 24 links, frozen block bytes, protected artifacts, documentation-only footprint and AD-13 `UNAPPROVED`. Preserve all `/tmp` snapshots. Provider, broker and injected-crash vectors remain unexecuted and no activation or Story 6.6 authority may be claimed.

2026-09-28, authorized cycle 3 loop 2 after review pass 13: The reviewed candidate is preserved at `/tmp/bmad-6-5c-before-review-13.md`. Correct the eight non-frozen contract roots below coherently before the retained direct model fixes. Human-owned intent and the documentation-only boundary are unchanged.

- C2 historical renewal: make the head/CAS construction acyclic. Either preallocate the exact resulting generation/ETag under a provider capability and compare it atomically, or keep provider-assigned results exclusively in an authenticated post-CAS receipt that the next head consumes. No signed/pre-CAS record may depend on an unknown result.
- C2/C3 accepted-delivery identity: add one authenticated reverse create-once index from the exact first definitive Accepted result plus acceptance index, tenant/destination/subscription and partition to the one immutable physical delivery-log ID/generation. Redelivery must resolve that index; a competing ID or fork conflicts before another physical-filter OperationId can be derived.
- C3/C4 shared retained objects: define an exact signed cross-kind extension/version codec for addressed↔unidentified obligations, including stable key, predecessor/head, complete union, opening sources, purpose/issuer, CAS receipt, lost-acknowledgement readback and conflicts. Define how a later physical delivery's identity, capture scope and purpose-18 retention source bind into the existing object head without replacing the first source or creating another fence.
- C3 acknowledgement: explicitly apply the same committed handoff, complete-route terminal-decision and empty-set rules to identified addressed Structured CloudEvents as to Binary; keep legacy JSON's separate migration evidence and the unidentified no-MessageId branch.
- C4 legacy handoff: enumerate every tag `01..17` with its exact draft §4 type and value. Add one handoff-scoped linearizable variant-index/count head so concurrent distinct attempts cannot exceed 64; create the attempt/side record atomically with the reserved contiguous variant entry and define lost-acknowledgement readback.
- C2 historical authority: define one domain-separated `HistoricalAcceptedObligationHash` over the exact purpose-21 definitive Accepted result claim/carrier plus acceptance-index readback and use that same B32 value consistently in grant, renewal key/claim, replacement mapping and verification. Keep the full source bytes separately retained and verified.
- After contracts are sound, repair direct models: align header-pair accounting and require Content-Type; cover/compare Binary CloudEvent core and signed routing values; scope canonical handles and add reverse alias ownership; compare all duplicate mapping evidence; make attach atomic; reject empty/duplicate partition manifests; decode the full drain-head/receipt; close AuthMode; recompute typed terminal source hashes; add fixed C08c segment and C11g root golden vectors; and reject semantic source reordering.
- Expand the candidate verification checklist with reproducible commands/expected failures for the current C02b/C11 and golden-vector guards. Do not add runtime/tests in this story; retain VG13-1 for separately authorized automation.

Known-bad state avoided: renewal heads that require unknown ETags, forkable delivery-log identities, undefined cross-kind/shared-delivery storage transitions, Structured acknowledgements outside the complete-route rule, nonreproducible legacy manifests, a racy sixty-fifth variant, incompatible historical-obligation keys, and self-consistent models that accept missing decision fields, aliases, evidence, framing or source roles.

KEEP: Preserve every sound cycle-3 loop-1 correction: purpose-2a pin preservation for the true zero-row/zero-send case, complete purpose-13 claim/authority semantics, subscription-scoped eight-field effect keys, acyclic effect postcommit receipts, purpose-2b canonical object mappings and proof-refresh history, explicit terminal `AuthMode`, all sound cycle-2 repairs, 40 passing model families, 24 links, frozen block bytes, protected artifacts, documentation-only scope and AD-13 `UNAPPROVED`. Preserve exact request/accepted images, one MessageId pin, parent-member/attempt/terminal chains, complete object-wide no-expiry obligations, first-response metadata, BH37-9 vectors and all ten 6.5b gates. Provider, broker and crash vectors remain unexecuted and no activation or Story 6.6 authority may be claimed.

2026-09-28, authorized cycle 3 loop 1 after review pass 12: The reviewed candidate is preserved at `/tmp/bmad-6-5c-before-authorized-cycle-3.md`. Resolve every verified pass-12 `bad_spec` root coherently in the non-frozen candidate before direct model polish. The human-owned intent is unchanged.

- C2/C3: Include the exact physical subscription identity as well as `HandlerRouteId` in `EventEffectKey`, using one domain-separated framed formula aligned with C2's logical-consumer identity. Two subscriptions reusing one route ID must select distinct receipt keys, while redelivery of one logical route selects the same key.
- C1/C2: Define one authenticated outcome when membership changes after a MessageId pin but before first acceptance. Bind proof of no registered attempt, queue, in-flight send or acceptance under the old revision; preserve immutable event identity and reject silent repinning. Specify the exact recovery or closed typed hold, CAS/readback and lost-acknowledgement behavior.
- C2: Define historical purpose-13 grant renewal completely: claim bytes, signing purpose and issuer/trust interval, key, exclusive CAS owner/generation, old-obligation binding, readback and conflict behavior. Delayed owed routes must not gain authority from an informal renewal.
- C3: Remove the effect-receipt postcommit ETag/version sealing contradiction. Use a provider-proved preallocation-and-sign rule or an acyclic authenticated postcommit receipt that binds the immutable effect record, actual commit version/ETag and full readback; unsupported providers hold.
- C3/C4: Specify the canonical physical-object-ID mapping as an authenticated codec with exact bytes, signing purpose/issuer/trust rules, one unique partition/object CAS key, generation/ETag/readback and alias-conflict behavior. Reconcile refreshed AD-31 proof generations with immutable object identity and one historical-to-current version chain. Remove C4's competing implication that signed scope plus the full mutable tagged proof selects a different fence head.
- C5: Make each seven-tag terminal source record's signed-carrier versus backend-CAS `Auth` variant reproducible through an exact discriminator field or one independently authenticated immutable selector rule. Include that choice in source hashing and complete terminal-root verification.
- Correct the direct models only after those contracts are sound: C02b returns the specified `Hold` for a result without an installed row; C11a compares the complete pinned request image as well as accepted image; C11b exercises multiple handoffs and addressed/unidentified duties sharing one canonical physical object; C11e derives tenant/branch/scope/head only from and checks them against the reservation; C11f decodes and verifies the signed tag-`07` ETag against the CAS receipt; C11g hashes and verifies complete source claims, carriers/CAS `Auth` bytes and ordered descriptors. Add positive and negative vectors and mutation-kill each repaired guard.

Known-bad state avoided: cross-subscription effect-key collision, an immutable pin stranded by a first-send membership change, unauthenticated historical execution renewal, a receipt that must know a provider-assigned ETag before commit, aliases or refreshed proofs forking one retained-object fence, terminal roots whose authentication variant cannot be reproduced, and local models that pass while omitting request bytes, reservation scope, ETag contents, shared duties or complete terminal sources.

KEEP: Every earlier KEEP remains binding. Preserve all sound cycle-2 contract repairs and 40 passing model families; one global full-byte MessageId pin; exact request/accepted bodies and complete header images; signed parent-member, attempt and terminal chains; purpose-specific authority separation; one canonical object-wide no-expiry obligation union; immutable first-response metadata; BH37-9 original-offset vectors; all ten 6.5b gates; all 24 relative links; the frozen intent/matrix bytes; protected AD-13, triage, design, 6.5a and 6.5b artifacts; documentation-only footprint; and the six-field `UNAPPROVED` AD-13 receipt. Runtime/tests, historical notes and unrelated submodules remain untouched. Provider, broker and injected-crash vectors remain explicitly unexecuted and cannot be claimed as activation evidence.

2026-09-28, authorized cycle 2 loop 5 after review pass 11: The reviewed candidate is preserved at `/tmp/bmad-6-5c-before-review-11.md`; the on-disk copy was restored to the sound pre-cycle-2 baseline. This is the last permitted loop in this authorized cycle. Resolve every pass-11 `bad_spec` root coherently in the non-frozen candidate before review, without altering human-owned intent.

- C1/C2: Pin the **predicted exact accepted rendering and complete accepted header image before any send**, derived deterministically from immutable destination configuration, accepted revision and proposed mode. `TryPublishAtRevision` must atomically compare/return the actual accepted mode/body/image to that precommitted image; any broker-added or normalized header not in the prediction holds before acceptance rather than changing the global pin. Distinguish request versus accepted images: authorized Binary-to-Structured conversion may change canonical mode bytes and mode-specific `Content-Type`, while decoded body, attestation and six signed routing headers remain equal. Remove C2's contradictory claim that request and accepted complete images cannot differ. Full-byte same-key duplicate comparison still covers both images.
- C3/C4: Key each storage obligation fence by canonical **physical object ID** inside the authenticated partition: AD-31 immutable capture object key or broker immutable full-byte object ID, with an exact framed key formula and one-to-one authority mapping. The tagged reference's proof hash/generation is a verified value at that key, never a key component. A changed proof for the same object must follow the one object-wide version/CAS head or conflict; it cannot fork addressed or unidentified fences. The capture link, purpose-18 source and all handoff obligations continue to resolve that one head. Distinct object IDs may share bytes only if independently fenced; no alias may refer to the same object without a signed canonical-ID mapping.
- C3: Make `EffectReceiptHash` bind the complete immutable effect record **and** the authenticated provider commit/CAS/readback receipt in an acyclic postcommit formula; route decisions and duplicate readers verify both. Give `route-decision:` a single domain-separated, framed key formula over exact authenticated handoff-key bytes and `U HandlerRouteId` (and scope needed for uniqueness); the same canonical bytes select one CAS key across providers. Keep filtered/quarantine hashes and complete route-result readback.
- C3/C4: Define the physical-filter stable OperationId from a *named existing* signed C2 Accepted broker result and immutable delivery-log entry, with exact codec/hash framing, authority, partition, revision and duplicate source mapping. Do not refer to an undefined Accepted delivery claim. The same physical delivery/redelivery must select the same filter key; changed or missing broker evidence holds.
- C5: Give terminal drain, no-accept and policy/exhaustion source hashes and the combined `TerminalProofRoot` exact domain-separated framed byte formulas. Pointer tag `09` and proposal tags `07..09` must consume full authenticated records, signature carriers, CAS receipts and ordered segment descriptors without writer-specific choice. Give drain head predecessor hash an exact formula over signed claim/carrier and any intended backend receipt. Resolve resulting ETag circularity with a provider preallocation-and-sign rule or an atomic post-CAS receipt; if the provider cannot prove it, hold. No signed head may claim an unknown postcommit ETag.
- C5: Use a stable branch-scoped terminal proposal key derived from **unsigned exact proposal bytes/hash and final A8 head**, not the potentially variable purpose-29 signature carrier. CAS-create/read back the first complete signed proposal/carrier under that key; lost acknowledgement must reuse that retained carrier/decision UTC, and a second carrier at the same key conflicts. Define pointer tag `07` from the retained complete proposal and first carrier. Preserve final-head pointer CAS and no stale proposal publication.
- C5/status handoff: Keep the committed result's original `RejectionEventType` and all nullable public metadata in `PublicationRetryExhaustedHold`; never force a rejection event's type to null. Specify that existing `EventsStored` remains nonterminal, so current `CommandStatusController` emits `Retry-After: 1` even when this hold has `Retryable=false`; define that header as a **status polling interval**, not permission to reissue publication. State the intended 6.6 controller/response compatibility gate if a future implementation wants to suppress or change it; do not edit runtime here. Preserve original first-response pin, stable nonterminal UTC and support-safe hold diagnostics.
- Retain all 32 passing model families, add focused assertions for precommitted accepted header images, canonical object ID versus changed proof, effect record-plus-provider receipt hash, stable unsigned terminal proposal retry, drain predecessor/CAS receipt order, physical filter identity, exhaustive rejection metadata and polling semantics. Mutation-check the new guards. Keep provider/broker/crash vectors explicitly unexecuted.

Known-bad state avoided: impossible pin-before-acceptance, rejecting a valid converted mode image, forked fences through proof aliases, effect decisions that omit the provider commit proof, undefined or circular terminal roots, duplicate proposals after re-signing, unstable physical-filter keys, and a status projection that discards rejection metadata or misstates the current polling header.

KEEP: Every earlier KEEP still applies: original-offset BH37-9 vectors, one global full-byte MessageId pin, signed parent-member/nonce chains and complete request/accepted images, purpose-13 exclusive historical mapping, one object-wide no-expiry obligation union with full entry/closure proof, tagged AD-31/broker bytes and physical no-MessageId quarantine, acyclic CAS receipts, A8 occupied-revision clock recovery, signed terminal proposal/final-head pointer, ten B gates, all 24 links, frozen block, protected artifacts and AD-13 `UNAPPROVED`. Preserve prior `/tmp` snapshots and documentation-only footprint; no runtime/tests, 6.5a/6.5b, historical notes or unrelated submodule edits. Local models do not establish provider, broker or crash readiness.

2026-09-28, authorized cycle 2 loop 4 after review pass 10: Preserve the reviewed candidate at `/tmp/bmad-6-5c-before-review-10.md`; its on-disk copy was restored to the sound pre-cycle-2 baseline. Amend only non-frozen contracts, then direct model checks. All sixteen pass-10 findings have individual verdicts below; no human-owned intent change is required.

- C3/C4: Make the retention fence authoritative **per physical retained object** (authenticated partition plus exact tagged object reference), not per handoff. If one object backs several handoffs, atomically retain a union of every handoff's complete addressed route obligations, with a stable object-wide CAS head, individually keyed post-handoff links and full open-entry/closure chains. A new handoff extends that same fence before any quarantine decision; closing one handoff cannot release bytes owed to another. Alternatively prove at admission and in the signed reference that each object is exclusive to one handoff; any unproved shared reference holds. Keep prior no-expiry, full-byte and forward-link guarantees.
- C2: Define a canonical `HX-EV-HISTORICAL-EXECUTION-MAPPING` record, stable key derived from the **old accepted route obligation** (not replacement identity), one exclusive CAS owner/generation and authenticated competing-replacement readback. Require the old provider's exact-key/uncertain-operation reconciliation, a cross-provider exclusion fence and ownership CAS before any replacement handler invokes. A second replacement must follow the first exact mapping or hold; different provider/backend/endpoint bytes conflict. Preserve the purpose-13 grant, old EventEffectKey and no-double-effect rule.
- C3: Derive physical-filter `stable delivery OperationId` from immutable broker Accepted delivery identity and the C3 handoff key, with a canonical source/codec, signed accepted revision and create-once readback. A new broker attempt ID or redelivery cannot select a new physical-filter key; changed source/pin/route evidence conflicts.
- C3/C4/C5: Give **every cross-record hash** an exact domain-separated formula and complete byte inputs, including C3 route-decision, filtered/quarantine/physical-filter receipt and capture-route bind references; C4 physical identity/nonadmissibility/fence receipt tag `09` and legacy-attempt CAS receipt; and C5 terminal proposal/signature-carrier hash. Define the missing legacy attempt CAS receipt's key, complete codec, authority, generation/ETag, atomic create/readback and lost-ack path. Assign the terminal proposal a distinct signing purpose/issuer/trust map and carrier, with exact issued-UTC/interval/revocation checks and pointer tag-`07` formula. Verifiers must read full claims, carriers and CAS receipts before comparing hashes; no bare digest substitutes.
- C3: Remove the addressed-version/CAS-receipt hash cycle. The CAS receipt's installed-record tag hashes **only the exact pre-CAS version record**. `AddressedVersionHash` may then hash that record plus authenticated post-CAS receipt, and the *next* version may reference it. Apply the same acyclic order to initial sets, physical versions and legacy side records. A receipt must never name a value that includes itself.
- C5: Specify the reachable signed-maximum/class-01 Rejected branch as a typed, authenticated **nonterminal hold** with stable public status and a safe operator recovery gate under the original command identity. No extra attempt, terminal failure or new MessageId is inferred from exhaustion; recovery needs separately authorized policy/identity action with full old-obligation fencing and proof, or remains held. Ensure a retryable failed member cannot silently expose status 6 or become permanently invisible without a named diagnostic/recovery path.
- Correct direct checks after contracts: C02c parses canonical request/accepted renderings, verifies identical decoded body/attestation and signed routing projection plus exact mode-specific `Content-Type`, and rejects changed decoded content. C02 header model holds **unique as well as duplicate** non-routing names lacking signed configuration/probe approval and invalid canonical media-type values. C02 attempt observations retain closed rejection class and bar successor after class-02. C05c tracks the object-wide full open-list, individual closure and all addressed route decisions/post-handoff binds; unclosed removal or incomplete route set blocks original and duplicate 2xx. Keep all 28 existing model families, add focused positive/negative vectors and retain passing checks from earlier loops.

Known-bad state avoided: separate fences on one shared byte object, competing replacement handlers, a new filter key per retry, irreproducible cross-record hashes, a circular version receipt, an unclassified exhausted retryable member, and local checks that accept changed decoded content, unknown header behavior, terminal-rejected retry or incomplete capture obligations.

KEEP: Every earlier KEEP remains binding, especially one global full-byte pin, signed request/accepted header images, purpose-20–27 evidence, exclusive parent-member sends, object-scoped no-expiry retained bytes with complete open/closure evidence, tagged AD-31/broker authorities, exact physical no-MessageId quarantine, original-offset BH37-9 vectors, A8 revision clocks and failed-head terminal pointer, all ten B gates, 24 links, frozen intent/matrix, protected documents and AD-13 `UNAPPROVED`. Keep all `/tmp` snapshots and a documentation-only footprint; leave runtime/tests, 6.5a/6.5b, historical notes and unrelated submodules untouched. Do not treat local models as provider/broker/crash readiness evidence.

2026-09-28, authorized cycle 2 loop 3 after review pass 9: The reviewed candidate is preserved at `/tmp/bmad-6-5c-before-review-9.md`; its on-disk copy was restored to the sound pre-cycle-2 baseline before rederivation. Correct these non-frozen specification roots before direct model polish. BH9-2/BH9-3 and EC9-1 were rejected on the cited guards. The two FrontComposer CI gaps were pre-existing in HEAD and are moot while this loopback runs.

- C1/C2: Reconcile HTTP duplicate-name rules explicitly. Reject duplicate or case-fold-colliding **routing, CloudEvent, attestation and mode-defining** fields, while allowing exact ordered duplicate **non-routing** headers only when the signed destination configuration and full-byte broker/ingress probe prove they are non-decision inputs. Preserve original spelling/order/value in each complete request/accepted image, and define conversion-specific `Content-Type`/mode header changes as pinned request and accepted images with equal decoded body, attestation and six signed routing headers. Never reject an otherwise admitted duplicate non-routing image merely under C1's generic duplicate rule.
- C3/C4: Repair the shared capture-set proof direction. The immutable committed handoff cannot contain a future capture-set hash. Add an authenticated post-handoff link/receipt keyed to that exact handoff, initial complete route set and tagged storage reference; keep each route decision/receipt bound to the same link and initial set. Define canonical full open-obligation entries, sorted/framed codec, stable storage key, hashes, storage generation, readback and individually authenticated closure. Initial and version roots alone cannot prove enlargement or removal. Define a provider-capability rule that allocates and exposes the *resulting* generation/ETag inside the same linearizable CAS before sealing the addressed set/version and physical-fence record; otherwise use a canonical authenticated post-CAS receipt without a circular record field and hold unsupported providers. Apply the same rule consistently to C3 and C4.
- C4: For every whitespace-varied legacy attempt, give its encrypted full-byte side record a deterministic key from the stable handoff plus exact attempt key, a canonical record/hash and authenticated storage generation/ETag/readback. Bind it in the attempt record or a create-once post-attempt link before receipt reuse; duplicates must locate and compare that variant's **complete** body/core/header bytes, while the first immutable manifest and side record remain unchanged. Changed same-key bytes conflict; missing or unverifiable variant bytes hold.
- C4: Give unidentified physical obligation-fence updates an exact append-only version chain keyed by the signed capture scope and tagged reference, with prior generation/ETag, new generation/ETag, full open-obligation entries, closure evidence, authenticated CAS receipt and purpose-18 source linkage. The immutable initial signed source must anchor the chain; every original or duplicate 2xx verifies its entire chain to the current active no-expiry fence and full retained bytes. A later set update cannot silently stale the initial purpose-18 proof or relax retention.
- Correct direct models after contracts: C05c rejects same-initial `install` with changed generation/ETag unless a proved `extend` advanced it; C08d rejects skipped revision before occupying an A8 outcome; C08g checks an authenticated **failed** final A8 head before terminal pointer CAS and rejects a published head; C02 `AttemptObservations` rejects nonce reuse across all earlier ordinals. Add positive/negative vectors and retain the other 28 check families. The accepted-revision route preflight and Unknown reconciliation are already sound; do not weaken them.

Known-bad state avoided: ingress rejecting a broker-accepted non-routing duplicate, an impossible backward handoff/set binding, opaque obligation roots that conceal removal, records depending on unknown postcommit ETags, a legacy retry that cannot locate its retained exact bytes, a physical fence update that invalidates its signed source, and models that accept stale capture generation, skipped outcome revision, a published terminal head or reused nonce.

KEEP: All prior KEEP instructions remain binding. Preserve the global full-byte MessageId pin and authorized Binary/Structured conversion, exact request/accepted header images, parent-member and purpose-20–26 broker chains, one object-scoped addressed obligation set with a monotonic no-expiry fence, tagged AD-31/broker byte authorities, no-MessageId physical quarantine, one atomic failed-head terminal pointer, A8 revision-clock recovery, all 24 relative links, frozen block bytes, protected documents and AD-13 `UNAPPROVED`. Keep previous `/tmp` candidate snapshots and the documentation-only footprint; do not touch runtime/tests, 6.5a/6.5b, historical notes or unrelated submodules. Provider/broker/crash probes remain unexecuted and cannot be claimed as activation evidence.

2026-09-28, authorized cycle 2 loop 2 after review pass 8: Preserve the reviewed candidate at `/tmp/bmad-6-5c-before-review-8.md`; the on-disk candidate was restored to the pre-cycle-2 snapshot before rederivation. Correct the following non-frozen specification contradictions before direct model polish.

- C1: Replace the 128 MiB-specific Structured lower bound with the exact canonical padded-Base64 length of the **actual** decoded body plus its actual bounded JSON attributes and attestation. Keep 128 MiB's 178,956,972-byte figure solely as that boundary vector. Do not tombstone full global-pin bytes while any late delivery requires exact-byte comparison unless an authenticated, retained full-byte comparison source is pinned and proven available throughout that obligation; a hash alone is insufficient.
- C2: Add the **complete retained header image** to the atomic `TryPublishAtRevision` input and broker readback, not only a later hash. Encode request mode and accepted rendering mode separately in the immutable send value/hash and define exact duplicate and authorized conversion equality for both. Keep complete application/broker headers, the six-header signed projection, purpose-specific attempt authority and the parent-member CAS chain from loop 1.
- C3: Explicitly supersede draft §7's 4 KiB `EventEffectReceipt` cap with this candidate's 16 KiB complete-record cap in the Story 6.5 integration handoff, including provider preflight and reader compatibility. Separate identified addressed Binary/legacy acknowledgement (committed handoff plus all route decisions) from **unidentified** physical quarantine (signed no-route/fence, exact full bytes and physical receipt, no MessageId/handoff). Neither path can silently acknowledge a failed route.
- C3/C4: For several addressed routes referencing **one captured object**, install a complete addressed-obligation set under one atomic storage generation/ETag before any quarantine decision or 2xx. Bind the authenticated sorted route set/root to the handoff and all route receipts; all routes must read back the same immutable set/fence while obligations remain open. If the set must change, define monotonic CAS/versioned proof so a new route obligation never invalidates an earlier receipt; absent complete readback holds. Preserve both tagged AD-31 and broker byte authorities and the no-expiry-until-closure rule.
- C5: A permanent public `PublishFailed` decision requires at least one required **nonaccepted** member; a fully published set is an evidence conflict and holds. Resolve terminal decision versus A8 head races with a branch-scoped, immutable proposal and an authoritative terminal pointer/CAS bound to the exact authenticated final failed head, broker reject fence and complete proof. A stale proposal cannot occupy the one permanent decision key or block a later valid head; lost acknowledgement reads the same pointer, and public status never observes a proposal alone. Define key, codec, finalization/readback and retention. Project `Timestamp` directly from the authenticated final terminal decision and head, or define a complete status-record key/codec; remove the undefined copy into an unnamed record. Preserve the current public field shape and first-response pin.
- Correct direct models after the contracts: C02b accepts and verifies an installed initial send row with no nonce attempt as **pending**, while terminal verification still requires complete result/absence proof; C08b rejects final class-01 retryable Rejected and unresolved Unknown as terminal; C08e scopes its broker ledger by tenant/parent/member so member A cannot block member B; C08d rejects a reservation with a stale predecessor **before** it can create an immutable A8 outcome; C06 compares the complete header image on same-key broker duplicates; C04 poison ack rechecks C05c's active addressed fence on original and duplicate delivery, including after expiry. Add focused positive/negative vectors for each, and retain all previously passing local model families.

Known-bad state avoided: small valid Structured bodies rejected, hash-only late duplicates, broker sends that omit header or conversion mode, effect-receipt cap disagreement, unidentified poison requiring impossible handoff, multi-route capture fences invalidating one another, a false public failure for an all-published set, stale terminal decisions blocking recovery, and local models that bless expired capture or retryable terminality.

KEEP: Preserve every prior KEEP, including purpose-`1c` send-parent signing, complete outbound-header and six-header images, purpose-`20`–`23` attempt/parent signing, exclusive parent-member successor CAS, A8 occupied-revision clock reconciliation, purpose-`24` pre-send zero proof, purpose-`25`/`26` drain count evidence, AD-31-only and addressed exact-byte capture, the existing BH37-9 vectors, 26 embedded model families, all 24 links, frozen block bytes, signed fixtures, protected documents and `UNAPPROVED` AD-13 receipt. Keep the documentation-only footprint and previous `/tmp` snapshots; leave runtime/tests, 6.5a/6.5b, historical notes and unrelated submodules untouched.

2026-09-28, authorized cycle 2 loop 1 after review pass 7: The 6.5c candidate at `/tmp/bmad-6-5c-before-review-7.md` passed its local checks but review exposed eight specification-level roots. It was restored to the sound pre-cycle-2 snapshot before rederivation. Amend only the non-frozen candidate; keep the first cycle and pass-7 triage intact.

- C1/C2: Make the same-key send value cover every application/broker header whose bytes are part of the retained outbound publication, with exact original byte order, names and values, while explicitly identifying transport-managed fields that are excluded and proving they cannot affect routing, trust or effect. Keep the six signed routing-header projection, but bind/read back the complete retained header image in the broker send hash and duplicate comparison. Add a production broker/sidecar/ingress probe for original order/casing/full-byte preservation; unsupported normalization holds activation.
- C2: Define an exact append-only, authenticated **parent-member send-ID chain** keyed by tenant, ScopeOpHash and one A8 member. A member-level CAS must permit only one active successor from one definitive class-01 Rejected ID, atomically with the parent terminal-fence check; concurrent alternatives conflict. Specify rows, predecessor/ordinal/count, signed head, full-byte readback, accepted/unknown/terminal checks and retention so complete chain verification spans all send IDs and nonce attempts before any renewal, terminality or public status. Assign distinct numeric signing purposes and pinned issuer/trust/interval/revocation rules to attempt registration, result observation, attempt-chain head and parent-member head; no generic broker signature substitutes.
- C5: Reconcile the outcome clock with 6.5a A8's immutable `r+1` outcome key. An orphan reservation cannot itself publish a timestamp or block a valid branch, but once an `r+1` outcome exists it must be authenticated and reconciled to the head before a different observation is written at `r+2`. Define exact ordering and failed/lost-acknowledgement paths for outcome creation, clock reservation and head CAS. Correct C08d's model: reject a mismatched predecessor **before** any finalization and reject a different outcome at an occupied revision while permitting same-branch recovery and a later `r+2` observation.
- C5: Give class-03 pre-send proof an exact signed broker ledger/admission source and authority. Before the first possible send, atomically install a member-scoped permanent rejection rule and prove no accepted, queued, in-flight or registered attempt can precede it; bind the policy, source configuration, broker generation/ETag, rule and complete zero-attempt readback into the pre-send decision. The post-fence ledger remains separately required. A late revocation or a capability hash alone cannot produce public terminality.
- C3/C4: Apply an authenticated no-expiry-until-closure storage obligation fence to **addressed** route-quarantine bytes, including either tagged AD-31 or broker full-byte authority, before any 2xx. Bind exact capture reference, handoff/route decision, generation/ETag, complete bytes and all retry/rollback/incident obligations into its receipt/readback; missing or expiring evidence holds.
- C5: Source `DrainAttemptCount` from a complete authenticated coordinator drain-attempt ledger and bind its exact count or explicit absence to terminal drain/status evidence. Distinguish drain attempts from broker send attempts; preserve present zero versus null and the existing public field shape.
- Keep the pass-7 direct C08d predecessor negative vector, 22 local model families and prior seven guard mutations. Add positive/negative vectors for the new parent successor race/completeness, full headers, pre-send rule, addressed retention, drain-count source and A8 clock recovery. Keep future provider/crash probes explicitly unexecuted.

Known-bad state avoided: changed non-routing headers accepted as identical sends, two concurrent retry identities, an omitted member send ID or substituted broker signature, a clock taking an occupied immutable revision, fabricated zero-attempt terminality, expired addressed poison bytes after acknowledgement, and unbound public drain counts.

KEEP: Retain the purpose-`1c` send-parent authority, six-header original/canonical image and exact structured comparison, per-nonce immutable result history, AD-31-only tagged physical capture and full-byte readback, branch-keyed clock reservation/finalization (with A8 reconciliation correction), all sound C02/C04/C05/C05b/C08/C08d checks, the newly added first-attempt scope mismatch vector, and every earlier KEEP instruction. Preserve frozen intent/matrix bytes, all historical triage, signed fixtures, BH37-9 original-offset vectors, one global MessageId pin, A8 first-response pin, all ten 6.5b handoff gates, 24 links, protected artifact bytes, documentation-only scope and AD-13 `UNAPPROVED`; never edit runtime/tests, 6.5a/6.5b, historical notes or unrelated submodules.

2026-09-28, authorized cycle 2: Resolve the five verified pass-6 `bad_spec` roots in the non-frozen 6.5c candidate before any direct local-model polish. This is documentation-only specification work and does not authorize runtime behavior or Story 6.6.

- C2: Assign `HX-EV-SEND-PARENT-1` a distinct numeric signing purpose and a pinned issuer/trust domain. Define exact verification, interval and revocation handling, and bind the authorization to the accepted parent namespace. A generic signed carrier or an unpinned broker signer must not grant send authority.
- C1/C2: Frame the exact six routing headers as part of each broker immutable send value for both Binary and Structured modes, including original transported casing/order where relevant and canonical signed values. Define deterministic same-key equality/conflict and receipt readback so changed separately transported Structured headers cannot reuse an accepted key.
- C2: Give each nonce attempt an immutable identity and signed `Rejected`/`Accepted`/`Unknown` result, with exact lookup and complete attempt-chain reconciliation before renewal or a new send ID. An operation-level latest receipt cannot conceal an earlier uncertain attempt. Make C02 return the queried prior attempt's own immutable result and expose operation acceptance separately.
- C4: Resolve AD-31-only physical capture without requiring a broker full-byte reference. Either define a discriminated AD-31-only identity/retention/obligation source and exact authority-specific readback, or make the broker reference mandatory before physical quarantine. Keep bounded exact-byte capture and no false acknowledgement.
- C5: Make revision-clock creation and successor-head CAS recoverable if a competing/failed head CAS leaves an orphan. Define the reservation/finalization or alternate-key proof and deterministic retry/conflict behavior; no orphan may block a different valid observation at that revision or let an uncommitted clock supply a public timestamp.
- After the contracts are repaired, correct the direct pass-6 model gaps: C04 current-attempt identity on ack; C05 one broker-derived historical physical scope for a stable delivery; C08d exact Accepted reason; C05b imported `U` and receipt bounds; C08 no-op contradiction from proofs/fence/sequence. Add positive and negative local vectors without claiming provider or crash-injection proof.

Known-bad state avoided: unauthorized send-parent claims, changed Structured headers accepted as duplicates, a later receipt masking an uncertain earlier attempt, AD-31-only capture with unencodable mandatory broker reference, orphan clocks blocking valid status, and local models that acknowledge unverified attempts or contradictory evidence.

KEEP: Preserve every earlier KEEP instruction, the frozen intent/matrix byte-for-byte, all historical triage rows and signed fixtures, the original-offset BH37-9 vectors, one global MessageId pin, A8 first-response pin, all ten 6.5b handoff gates, the 24 relative links, protected artifact bytes, documentation-only footprint and AD-13 `UNAPPROVED` receipt. Keep all earlier `/tmp` snapshots and the new cycle-2 snapshot; do not edit runtime/tests, 6.5a/6.5b, historical notes or unrelated submodules.

2026-09-27, review loop 1: Three parallel layers reviewed the 65,513-byte diff. Verification Gap found no gap; Blind Hunter and Edge Case Hunter raised the rows below. The parent checked each against C1–C8, the embedded models and draft §7 before routing. The first candidate is preserved at `/tmp/bmad-6-5c-before-review-1.md`; restore its sound content and rederive only the missing contracts. The approved frozen block stays byte-identical. The following are specification-level requirements; direct model corrections follow them.

- Define distinct encoded Binary/structured, decoded body/attestation, and total header byte/count limits before parsing/allocation. Account Base64 and JSON expansion, exact-byte poison capture, and provider bounds; over-limit results hold without false acknowledgement.
- Define one canonical, durable, keyed `Filtered` receipt with signed catalog predicate/route revision, exact source/pin/route identity, create-once CAS and readback. It authorizes no effect. Apply its proof to normal and legacy physical acknowledgements and both local models.
- Fence membership changes while accepted deliveries still owe old routes, or retain proven historical execution authority until their receipts complete. A leave, rename, provider change or lease rotation cannot strand an addressed route; migration needs an authenticated old-to-new route mapping and no second effect.
- Reconcile whitespace-varied legacy JSON retries with an immutable first handoff: bind every admitted exact attempt's bytes and core/header evidence to the same canonical source, route set and binary pin under bounded create-once attempt records. Conflicting variants hold; no route effect runs twice. Charge original side-record bytes **plus** headers/framing/protection output under an exact preallocation bound, not a 128 MiB body-only cap.
- Give physical quarantine a stable create-once key independent of broker attempt ID, exact full-byte/header and subscription proof, duplicate lookup and conflict rule. Define canonical authenticated source bytes and verification for C5 terminal queue/drain, no-future-acceptance and policy/exhaustion proofs, including coordinator/broker fence and immutable public status transition; hashes alone confer no authority.
- Make local checks reject unauthenticated empty route sets and empty eventful publication sets; exercise matching, conflicting and ambiguous prior binary pins, filtered proof absence, changed route configuration/nonce and acceptance race. Keep models small and state their provider limits.

KEEP: C1's 37-field delivery codec, original-offset `T`/`O(T)` and four fixed digest-only vectors (they do not claim an admissible signed event); C2's production configuration/V3 probe and acceptance-time broker fence; C3 exact per-route effect transaction, one global pin and corrected all-route physical acknowledgement for Binary **and** legacy JSON; capture-backed route quarantine and proven unidentified physical quarantine; C5 original first-response pin and conservative terminal hold; all ten B handoff gates, source/test inventory, BH37-9 accepted disposition, C01–C10 sound checks, 24 relative links and protected-file hashes. Preserve signed V17/V20/V22/V23 literal bytes, the `UNAPPROVED` AD-13 receipt, and the documentation-only footprint. Do not touch the concurrently modified submodules.

2026-09-27, review loop 2: Three parallel layers reviewed the 92,714-byte revision. Verification Gap found no gap; the 20 Blind Hunter/Edge Case claims are verified individually below. Preserve the revised candidate at `/tmp/bmad-6-5c-before-review-2.md`; rederive from the original backlog document using this work order. The approved frozen block stays byte-identical. Correct these specification-level defects before polishing the local models:

- Make raw-body, encrypted-output and side-record limits simultaneously feasible under worst-case incompressible protection. Define exact retained-byte accounting without double charging a buffer that is streamed and not retained, or lower the admissible body maximum, and make the positive/negative budget vectors physically possible. Address structured carriers larger than local AD-31 capture: an addressed route quarantine must bind an authenticated broker-owned exact-full-byte reference and proof, or admission must prevent that size from becoming an addressed poison delivery.
- Give each addressed route **one** terminal-decision key/CAS across `Completed`, `Filtered` and `Quarantined`. Define an empty-route physical-filter codec, scoped stable key, exact source/pin/revision/predicate fields and readback. Pin the filtered predicate input as well as its accepted-revision predicate so current evolution cannot change an accepted decision; a historical reconstruction may be used only with authenticated proof.
- Define the historical execution grant's canonical bytes, signing purpose/issuer, exact old route/pin/effect/configuration binding, validity and revocation. On provider/backend replacement, query or migrate uncertain old effects/receipts before any handler rerun; without provable reconciliation, hold the mapping and route.
- Specify the order/atomicity of terminal broker reject fence, producer disable, queue drain and final empty observation so no accept can race the proof. Frame the member/receipt list deterministically and give a size-safe overflow/segmentation rule for the maximum complete set. Pin every existing public status field, including timestamp and nullable metadata. Reconcile terminal `PublishFailed` with `ReplayController`'s currently replayable status: partial accepted sets must not be resubmitted with new MessageIds unless separately proved safe; define the safe gate/hold and preserve public compatibility.
- Make embedded checks faithful to these contracts: C01b canonical mode, encoded/decoded relation and per-header-pair bound; C02 immutable receipt conflict; C03 unique routes; C04 authenticated `Completed` receipt; C05 full physical scope; C08 closed outcome states and terminal/published conflict. Include focused positive and negative assertions. These direct model corrections are retained across the spec loopback.

Known-bad state avoided: impossible budget assertions, stranded addressed poison, two terminal outcomes for one route, unprovable historical execution/replacement, evolving filter decisions, a terminal status ahead of an accepting send, oversized/unframed terminal evidence, incomplete public projection, and replaying a partially published command as a fresh execution.

KEEP: All previously logged KEEP constraints still apply. In particular retain original-offset delivery bytes and digest-only vectors, one global MessageId pin, the accepted-revision broker fence, all-route Binary/legacy acknowledgements, exact per-route effect receipts, authenticated filter/quarantine/readback, first POST pin, signed terminal evidence, ten B handoff gates, source/test inventory, 24 working relative links, documentation-only footprint and `UNAPPROVED` AD-13 receipt. Preserve the two prior candidate snapshots in `/tmp`; do not touch unrelated submodules or protected artifacts.

2026-09-27, review loop 3: Three parallel layers reviewed the 126,503-byte revision. Verification Gap found no gap; the twelve findings below were verified individually. Preserve the third candidate at `/tmp/bmad-6-5c-before-review-3.md`; restore its sound content and correct these non-frozen specification defects:

- Terminal source records must encode a **zero-attempt** member canonically: make last-attempt fields absent with explicit `O` typing or a discriminated state, bind that member's exact signed nonadmissibility proof in the roster/policy record and final root, and verify it before public terminality. State attempt ordinals contiguous only through the actual final attempt, bounded by the signed maximum; a member may stop earlier after Accepted or proven terminal exhaustion.
- Give all three terminal segment kinds exact complete byte formats: domain separator, version/count, ordered scoped header fields, row framing, ordinal/length bounds and hash input. Keep deterministic segment partition and previously specified 64 KiB/descriptor/operation reservations; no writer-specific serialization choice should alter a proof hash.
- Define the signed catalog filter predicate claim as canonical bytes with distinct signing purpose/issuer/interval/revocation, accepted-revision scope, filter expression/language, exact input schema and deterministic evaluation rule. Bind the claim and input through `Filtered` and physical-filter receipts; unknown predicates or historical transform bytes hold rather than filter.
- Discriminate C3 route-quarantine tag `08` as an authenticated AD-31 capture key **or** broker-owned full-byte reference with exact tagged encoding and authority-specific readback/retention verifier. A hash or untagged string never grants ack.
- Add owner/fence/lease, bounded expiry and takeover/recovery rules for `EffectReserved`. A crash after reservation must be resumable only after old-owner exclusion and exact uncertain-effect receipt query; no concurrent handler invocation or filter/quarantine transition may bypass the reservation.
- Correct local models: C04 must require independent no-prior-pin/send evidence before a new binary pin and permanent-poison proof before `Quarantined` ack; C10 must distinguish durable preparation before actor save and require readback/recovery; C02 must bind scope/destination/routing/header identity in the same-ID pin. Add positive and negative assertions for each, including an interrupted reservation and zero-attempt terminal member where practical. Keep model limitations explicit.

Known-bad state avoided: an unencodable terminal member, unbound nonadmissibility proof, ambiguous terminal segment hashes, diverging filter decisions, interchangeable poison-reference authorities, stranded or concurrent reserved effects, and local checks that pass unsafe pin/quarantine/cancellation paths.

KEEP: All prior KEEP instructions remain binding. Retain the feasible streaming body/capture budgets, accepted-revision historical grant and provider reconciliation, one exclusive route-decision CAS, signed accepted-revision filter input, physical filter/quarantine evidence, ordered broker reject fence, segmented member/attempt/policy evidence, complete public status projection, committed-`PublishFailed` replay gate, per-attempt broker receipt renewal, original-offset digest vectors, ten B handoff gates, all 24 working relative links, protected-file hashes and the `UNAPPROVED` AD-13 receipt. Keep this a documentation-only candidate; preserve all three `/tmp` snapshots and unrelated submodule changes.

2026-09-27, review loop 4: Three parallel layers reviewed the 158,263-byte revision. Verification Gap found no gap; the fifteen findings below received individual verdicts. The fourth candidate is preserved at `/tmp/bmad-6-5c-before-review-4.md`. Restore its sound content and amend these non-frozen contracts:

- Make the broker's `(domain,component,topic,member send OperationId)` a **unique** idempotency key and store canonical pin digest/mode bytes as immutable values under it; a different digest conflicts, not a second key. Bind each member send ID, including future retry nonce IDs, to the admitted parent command OperationId/ScopeOpHash through authenticated outbox/send-intent/broker records. The terminal reject fence must atomically reject the parent namespace on every accept path, even for a delayed or newly presented member ID; unbound IDs hold.
- Define the immutable signed retry policy in exact canonical bytes: issuer/purpose/key interval, command/destination scope, member count, per-member maximum 1..64, retryable/terminal reason rules, exhaustion and zero-attempt nonadmissibility. Bind it before A4 Prepared and authenticate it in terminal policy/status verification. A policy ID or hash alone grants no terminal failure.
- Keep A8's 1,024-byte identifier contract. Resolve C5's 512-byte terminal-row limit without dropping a valid committed member: compact rows may bind B32 hashes to exact authenticated A8 set/broker receipt IDs, or use a bounded hierarchical segment manifest with pre-A4 reservation. Independently verify full referenced identifier bytes at terminal readback; do not silently shrink the public/input cap.
- Give nonterminal status `Timestamp` an immutable authenticated revision-specific UTC source, key/codec and readback tied to the outcome/head without altering A8's imported twelve-tag outcome or four-tag head. Define retry-stable projection and missing-evidence hold.
- Define exact signed source records and authority checks for unidentified physical quarantine: stable physical delivery ID, complete byte/header hash, historical nonadmissibility/fence, immutable broker full-byte retention/reference and horizon. Bind them into C4's receipt and require byte-for-byte readback before 2xx; hashes alone are insufficient.
- Retain every `EffectReserved` takeover's prior owner/fence/ETag/reconciliation evidence in an append-only authenticated chain under the same route key, with exact predecessor and bounded capacity/recovery rules. A mutable latest proof hash cannot erase earlier exclusions; unavailable history holds.
- Bring local checks into line: C04 needs the signed empty-historical-route physical-filter branch and missing-proof hold. C03b rejects empty owner; C03c compares the claim to the exact accepted route scope; C06 duplicate Accepted must not recreate a closed obligation; C10 must reject commit/receipt proof when preparation/save flags claim no mutation. Keep C04/C05 proof Booleans explicitly as abstractions, as already recorded in the false-finding verdicts.

Known-bad state avoided: changed-pin double acceptance, a terminal fence bypass through unbound send IDs, unverifiable exhaustion, terminal proof overflow after a valid append, unstable status time, untrusted physical quarantine, discarded takeover history and local models that reopen or misclassify settled work.

KEEP: Every prior KEEP applies. Preserve exact original-offset delivery vectors, one global MessageId pin, per-attempt Rejected renewal, historical route grants/provider reconciliation, exclusive route decisions with fenced takeover, signed catalog filter input, tagged AD-31/broker quarantine authority, zero-attempt terminal proof, exact bounded segment framing, ordered terminal closure, committed-failure replay gate, all ten B handoff gates, 24 working links, protected-file hashes and AD-13 `UNAPPROVED`. Preserve all four `/tmp` candidate snapshots, documentation-only scope and unrelated submodule changes.

2026-09-27, review loop 5: Three parallel layers reviewed the 190,724-byte revision. Verification Gap found no gap; all fifteen new content/edge findings have individual verdicts below. Preserve the fifth candidate at `/tmp/bmad-6-5c-before-review-5.md` and restore its sound content. This is the last permitted spec loop; make the non-frozen contracts and local checks internally consistent before the next review:

- Include authenticated **tenant** in the broker's unique send-operation key, parent binding and terminal reject-fence scope, or prove global uniqueness across tenants with a canonical derivation. Equal execution/send IDs in different tenants must never collide or fence each other. Keep the digest as the key's immutable value, not another key component.
- Make C3 effect and route-decision receipt caps feasible for all admitted identifier lengths and provider descriptors. Define complete encoded per-field/record preflight before effect invocation (and capacity reservation before A4 Prepared for new work); choose compatible bounded records or compact references with authenticated full-byte readback. A valid admitted event must not commit an effect that can never be receipted.
- Distinguish signed catalog filter validity **at accepted membership revision** from later delivery after ordinary expiry. Retain the authenticated acceptance-time trust/interval proof; delayed completion uses that historical proof and exact retained predicate/input, while later key revocation or missing historical evidence holds. Do not reclassify an owed route from current settings.
- For unidentified poison, derive an authenticated isolated AD-31 storage/access scope from the broker's signed physical subscription/configuration record rather than an untrusted carrier tenant; bind it in the physical identity/capture proofs and prevent cross-tenant readback. Resolve finite retention against open obligations: no 2xx unless the exact full bytes are retained under a nonexpiring/fenced-until-closure obligation or a proven finite horizon extending beyond all retry/rollback/incident obligations; do not rely on an unguaranteed future renewal.
- Strengthen zero-attempt nonadmissibility: bind a pre-send broker/policy decision record with reason-specific immutable source/configuration evidence and proof that no attempt was accepted or queued before terminal fencing. The later reject fence alone cannot make a member historically ineligible; verify every referenced source at status readback.
- Define takeover tag `02` as one domain-separated hash of exact framed handoff and global pin bytes/identities with stable length and source rules, so providers reproduce the same chain record.
- Correct focused local models: C02 permits a newly parent-bound send ID only after an authenticated prior Rejected attempt while rejecting unrelated parents; C04 binds exact core/header bytes on every attempt and rejects changed-header/same-body retry; C06 tests one parent fence across **two** destinations; C08d requires one-based member positions; C08c rejects empty or >1,024-byte OperationId. Leave C08b as the documented segment arithmetic helper and C08c's opaque framing row as such, without claiming typed-row/provider coverage.
- Make the A8 zero-event no-op an explicit separate branch before retry-policy creation: its authenticated no-op witness has no publication members, policy, send IDs or terminal publication decision, and it preserves A8's `not-applicable` result. Do not force the 1..1,000 eventful policy on no-op.

Known-bad state avoided: cross-tenant broker collisions, effect commits without representable receipts, delayed routes held by ordinary claim expiry, untrusted poison storage scope or expiring retained bytes, a terminal zero-attempt assertion invented by the closure fence, divergent takeover hashes, model checks that miss authorized/forbidden retry identities and a no-op blocked by an eventful publication policy.

KEEP: All earlier KEEP constraints remain binding. Retain one global MessageId pin, tenant-safe broker uniqueness and parent-fenced sends, the acyclic signed retry plan/policy for eventful commands, full 1,024-byte identifier support with compact terminal references, immutable revision clocks, physical quarantine source proofs, append-only fenced takeover history, signed catalog input, zero-attempt terminal proof, exact bounded segment framing, original-offset vectors, ten B handoff gates, 24 relative links, protected-file hashes and the AD-13 `UNAPPROVED` receipt. Preserve all five `/tmp` snapshots and the documentation-only footprint; do not touch unrelated submodule changes.

## Review Triage Log

Review pass 1, 2026-09-27. Verdicts below precede grouping; `bad_spec` rows share this loopback, while direct `patch` rows are retained as local-check requirements for rederivation.

| Finding | Verdict, evidence, route |
| --- | --- |
| BH1 timestamp vector | **false / reject** — C1 explicitly uses the V17 body as a digest-only byte vector; it never claims that the modified body has a valid StoredDigest or purpose-02 signature. C7 leaves the admitted provider vector unexecuted. |
| BH2 transport size | **medium / bad_spec** — C1's one 128 MiB received-body limit cannot hold a 128 MiB decoded body in structured Base64 mode; absent separate encoded/decoded limits changes which mode can admit the pin without a specified outcome. |
| BH3 Filtered receipt | **medium / bad_spec** — C3 permits `Filtered` to satisfy physical ack but has no canonical durable proof, so subscriber and broker may disagree on a route's terminal disposition. |
| BH4 membership leave | **medium / bad_spec** — C2 invalidates old leases on revision change, while C3 still requires each old addressed route to complete; a leave before effect can strand the handoff indefinitely without a drain or historical authority rule. |
| BH5 JSON whitespace | **medium / bad_spec** — C4 allows equivalent JSON attempts yet keys one immutable manifest to the first exact JSON hash; a reserialized retry conflicts despite equal authenticated decoded content. |
| BH6 side-record bound | **medium / bad_spec** — C4's 128 MiB side-record cap must also retain core/headers and framing for a 128 MiB body, so the stated maximum has no feasible exact-byte representation. |
| BH7 quarantine key | **medium / bad_spec** — C4 says create-once/readback for unidentified poison without a stable key; a new broker attempt ID could create a second physical disposition. |
| BH8 terminal proof | **high / bad_spec** — C5 stores hashes for drain/future-acceptance/policy proof but no canonical authenticated source records or verifier; `PublishFailed` could become terminal without evidence that the broker cannot accept later. |
| BH9 prior-pin model | **medium / patch** — C4 allows a matching proved prior binary pin, but C04 always holds for `prior_binary=True`; the model misses a permitted retry branch. |
| BH10 broker model | **medium / patch** — C06 checks revision/expiry only, yet its acceptance claim includes configuration, probe, nonce and bytes; a same-revision config mutation passes this model. |
| EC1 header budget | **medium / bad_spec** — C1 bounds body and attestation but not arbitrary broker headers before exact-byte parsing/capture; a bounded body can still exhaust ingress memory. |
| EC2 empty routes | **medium / patch** — C03 and C04 accept an empty route set without the signed physical filter or quarantine proof that C3 requires. |
| EC3 prior-pin reuse | **medium / patch** — same C04 branch as BH9; the verified matching prior pin is rejected by the model despite C4's explicit reuse path. |
| EC4 Filtered model | **medium / bad_spec** — C04 accepts `Filtered` by name alone because C3 lacks the durable catalog-filter receipt in BH3; a physical JSON ack could precede authorized filter proof. |
| EC5 empty outcome | **medium / patch** — C08's `all([])` returns `published` although an eventful command with no expected publication members must hold under A8; no-op is separate. |

Review pass 2, 2026-09-27. Blind Hunter and Edge Case Hunter reviewed the 92,714-byte revised diff; Verification Gap reported none. Each new claim was checked independently against the candidate, local models and, for replay/public status, the current controller/response type before grouping.

| Finding | Verdict, evidence, route |
| --- | --- |
| BH2-1 side-record budget | **medium / bad_spec** — C4 charges raw plus full encrypted output under 193 MiB, but its C04b positive case assumes only 64 MiB encrypted output for a 128 MiB raw body; incompressible encryption cannot meet that assumption, so the advertised maximum may be impossible. |
| BH2-2 structured capture | **high / bad_spec** — C1 admits structured bodies up to 192 MiB, while C4 local capture stops at 128 MiB; route quarantine's tag `08` requires an AD-31 key and does not bind the broker-owned full-byte reference that C4 allows for physical quarantine, so an addressed over-cap poison carrier cannot close. |
| BH2-3 route terminal race | **high / bad_spec** — C3 gives `Completed`, `Filtered` and `Quarantined` separate receipt locations without one mutually exclusive route-decision CAS; concurrent valid effect and filter/quarantine decisions can both become durable for one route. |
| BH2-4 physical filter receipt | **medium / bad_spec** — C3 names a separately scoped physical filter receipt for an empty route set but specifies no codec, stable key or exact verification fields; independently implemented acks could accept different evidence. |
| BH2-5 historical grant | **medium / bad_spec** — C2's historical execution grant survives an expired/revoked current lease, yet no exact claim, issuer, interval, revocation or byte verifier is given; subscriber and broker can disagree on execution authority. |
| BH2-6 replacement provider | **high / bad_spec** — C2 preserves the old effect key across provider/backend mapping but does not require an old-provider uncertain-effect query or receipt migration before the replacement invokes the handler; one effect can execute twice. |
| BH2-7 filter input drift | **medium / bad_spec** — C3 fixes accepted-revision predicate bytes but its transcript uses the current effective view; a later registry evolution can change the input and therefore the filtered decision for one accepted delivery. |
| BH2-8 terminal fence order | **high / bad_spec** — C5 requires drain and reject-fence proofs but does not order their linearization; a broker accept between final empty observation and reject-fence install can escape the terminal proof. |
| BH2-9 terminal member framing | **medium / bad_spec** — C5's terminal drain record allows 1,000 members in an unframed receipt list within 64 KiB; valid receipt sets can exceed the cap with no defined overflow or deterministic encoding. |
| BH2-10 public status fields | **medium / bad_spec** — C5 pins selected `CommandStatusResponse` properties but leaves its required `Timestamp` and optional `TenantId`, `RejectionEventType`, `TimeoutDuration` unresolved; status projections can diverge despite the existing model's fields. |
| BH2-11 replay after partial publish | **high / bad_spec** — the live `ReplayController` includes `PublishFailed` in `_replayableStatuses` and resubmits the archived command with a new identity; C5 permits accepted members alongside terminal failure but gives no safe replay gate, so a replay can duplicate those members/effects. |
| BH2-12 carrier model relation | **medium / patch** — C01b checks independent numeric caps but accepts impossible decoded/encoded pairs and unknown mode names; its passing assertion overstates canonical transport admission. |
| EC2-1 header-pair model | **medium / patch** — C01b has total header bytes/count but no per-pair 8 KiB check; a single oversized pair passes its model despite C1's bound. |
| EC2-2 unknown-mode model | **medium / patch** — C01b treats every non-`Binary` mode as structured, so an unrecognized mode passes; same branch as BH2-12, retained as a separate finding. |
| EC2-3 stale Accepted model | **medium / patch** — C02 returns the earlier Accepted pin after `send(..., 'Rejected')` or another unrecognized receipt; C2's immutable authenticated receipt rule would require a conflict/hold. |
| EC2-4 duplicate routes model | **medium / patch** — C03 converts route names to `frozenset`, collapsing duplicate HandlerRouteIds; the required unique sorted route manifest would reject the malformed list before an ack. |
| EC2-5 unauthenticated Completed model | **medium / patch** — C04 `route_result(..., 'Completed')` accepts the name with no authenticated effect receipt; it can acknowledge despite C3's exact receipt/readback rule. |
| EC2-6 quarantine scope model | **medium / patch** — C05's physical key omits component/topic, unlike C4's specified four-part scope; two topics with one stable ID and subscription can collide in the model. |
| EC2-7 unexpected outcome state | **medium / patch** — C08 maps any state other than accepted/unknown/pending to private failed; an unrecognized state can become `PublishFailed` with proofs, unlike C5's closed five-state codec. |
| EC2-8 terminal/published conflict | **medium / patch** — C08 returns published for all-accepted states before checking a supplied terminal decision; C5 requires contradictory terminal evidence to hold as an incident. |

Review pass 3, 2026-09-27. The three layers reviewed the 126,503-byte diff; Verification Gap reported none. The eleven Blind Hunter findings and one Edge Case Hunter finding were checked separately against C1–C6 and C02/C04/C10 before grouping.

| Finding | Verdict, evidence, route |
| --- | --- |
| BH3-1 zero-attempt roster | **medium / bad_spec** — C5 permits a signed nonadmissibility member with zero attempts, but the mandatory terminal member row requires `U lastAttemptOperationId` and `B32 receiptHash`; no defined absent encoding can represent that legal member. |
| BH3-2 zero-attempt policy binding | **medium / bad_spec** — C5's policy row permits absent final receipt for zero-attempt nonadmissibility but contains no proof hash/reference; the signed reason cannot be tied to this member in the terminal root. |
| BH3-3 attempt ordinal wording | **medium / patch** — C5 says ordinals are contiguous `1..the signed member maximum`, which implies all 64 slots even after Accepted; C08b checks contiguity only through the actual last attempt. Clarify the contract wording to match that check. |
| BH3-4 exact segment bytes | **medium / bad_spec** — C5 gives fields and segment hashes but no exact ordered encoding for scoped headers and complete segment records, so two writers can hash different bytes for the same roster/attempt/policy rows. |
| BH3-5 filter claim | **high / bad_spec** — C3 relies on an exact signed catalog predicate claim, yet neither this candidate nor the referenced draft defines its codec/purpose/input schema or deterministic evaluation; a route can be filtered differently across consumers before ack. |
| BH3-6 quarantine reference | **high / bad_spec** — C3 tag `08` is one untagged `U` for AD-31 key or broker reference; a verifier cannot derive which authority/readback path applies from exact receipt bytes, risking unproved poison ack. |
| BH3-7 reservation recovery | **high / bad_spec** — C3's `EffectReserved` is durable before handler invocation, but has no owner/fence/takeover rule; a crash at that boundary can permanently strand a route or permit concurrent recovery attempts. |
| BH3-8 C04 no-prior-send proof | **medium / bad_spec** — C4 requires independent no-prior-binary-send proof, while C04 stages with `prior_binary=None` without it; this local model would pass a second-pin case that the acceptance contract forbids. |
| BH3-9 C04 poison guard | **medium / bad_spec** — C04 accepts a matching `Quarantined` tuple without proving permanent poison; a valid addressed event can be acknowledged as quarantined in the model despite C3's predicate. |
| BH3-10 C10 preparation | **medium / bad_spec** — C10 returns `cancelled-no-mutation` whenever save has not started, but C6 permits durable preparation before save and requires recovery; the model makes a false zero-mutation claim at that boundary. |
| BH3-11 C02 pin scope | **medium / bad_spec** — C02 compares body, attestation and mode bytes only, omitting C1's scope, destination configuration, routing intent and signed header identity; a same-MessageId altered send remains equal in this model. |
| EC3-1 zero-attempt roster | **medium / bad_spec** — independently, Edge Case confirms C5's mandatory last-attempt fields cannot encode a signed zero-attempt terminal member; same root cause as BH3-1, retained as its own verdict. |

Review pass 4, 2026-09-27. Three layers reviewed the 158,263-byte diff; Verification Gap reported none. The eleven Blind Hunter and four Edge Case findings were checked individually against C2–C5, the A8 identifier bound, C7's stated local-model limits and the cited Python checks before grouping.

| Finding | Verdict, evidence, route |
| --- | --- |
| BH4-1 broker idempotency key | **high / bad_spec** — C2 makes the digest part of the idempotency key while promising changed-pin conflict; the same operation with a new digest would occupy a different key unless the broker first enforces unique operation identity. |
| BH4-2 command/send fence binding | **high / bad_spec** — C5 fences the command OperationId, but C2 accepts member send OperationIds without an authenticated parent binding; delayed or invented member IDs can evade the terminal command fence. |
| BH4-3 retry policy bytes | **high / bad_spec** — C5 relies on an immutable signed retry policy and exhausted counts, but defines only its ID/version and no canonical bytes, signer or terminal decision algorithm; independent status readers cannot prove exhaustion. |
| BH4-4 terminal row capacity | **medium / bad_spec** — A8 permits 1,024-byte U identifiers; C5's 512-byte row cap may reject a valid committed publication member after append, with no pre-append compatible member-ID cap or alternate row representation. |
| BH4-5 status timestamp | **medium / bad_spec** — C5 projects nonterminal `Timestamp` from observation UTC, but the imported outcome/set/head codecs carry no such authenticated clock value; two readers can report different times for the same revision. |
| BH4-6 physical poison proofs | **high / bad_spec** — C4's physical quarantine receipt binds hashes for nonadmissibility, stable ID and retention but no exact signed source proof codec/issuer/readback; an untrusted proof hash could authorize 2xx. |
| BH4-7 takeover history | **medium / bad_spec** — C3 decision tag `0d` contains only the latest reconciliation hash; a second takeover can lose the first owner/fence evidence needed to exclude a late old commit. |
| BH4-8 C04 empty route | **medium / bad_spec** — C04 rejects every empty route set although C3 permits an authenticated physical-filter result for an empty legacy delivery; the model omits a valid branch and its missing-proof hold. |
| BH4-9 C04 boolean evidence | **false / reject** — C04's `complete` pointer and `broker_accepted` Boolean are explicit model stand-ins for C4's durable readback and Accepted receipt; C7 states these injected Booleans are not production evidence, and C4 itself requires side-record/route-record/receipt readback before ack. |
| BH4-10 C05 empty filter | **false / reject** — `capture_ack(...physical_filter=...)` models an authenticated identified physical out-of-scope filter, which C3 explicitly permits; C05's separate `PhysicalQuarantine` model handles unidentified poison and requires broker nonadmissibility. |
| BH4-11 C03 poison Boolean | **false / reject** — C03's `poison=True` and capture tuple are stated local proof stand-ins, not a source-validity oracle; C3 requires independently authenticated permanent source poison, and C04 separately rejects a quarantine result without that proof. |
| EC4-1 absent reservation owner | **medium / patch** — C03b `reserve(None)` leaves `owner` as `None`, allowing another reservation without advancing the fence despite C3's exclusive owner requirement. |
| EC4-2 wrong filter route | **medium / patch** — C03c checks only a truthy `scope`, so a signed claim for another accepted HandlerRouteId can filter this route in the model; C3's claim scope must match exactly. |
| EC4-3 accepted route re-owed | **medium / patch** — C06 `Broker.accept` adds an owed route even when returning a duplicate Accepted result after completion; membership change can be held again although C2's accepted-route obligation was closed. |
| EC4-4 false cancellation zero | **medium / patch** — C10 returns `cancelled-no-mutation` with `preparation_started=False`/`save_started=False` even if `commit_proven=True`; that inconsistent input needs a hold before the zero-mutation result. |

Review pass 5, 2026-09-27. Three layers reviewed the 190,724-byte diff; Verification Gap found none. The eleven Blind Hunter and four Edge Case claims were checked independently against C2–C5, A8's no-op/tenant/identifier rules and the local checks before grouping.

| Finding | Verdict, evidence, route |
| --- | --- |
| BH5-1 broker tenant scope | **high / bad_spec** — C2's unique broker key omits tenant, while A5 command identity is tenant-scoped and no globally unique send-ID derivation is specified; equal send IDs in different tenants can collide. |
| BH5-2 effect receipt size | **medium / bad_spec** — C3's 4 KiB effect/decision receipt caps have no compatible per-field preflight; multiple admitted 1,024-byte U identifiers can exceed 4 KiB after effect invocation. |
| BH5-3 delayed filter expiry | **medium / bad_spec** — C3 verifies filter validity at acceptance but later says authenticate its interval on receipt creation without distinguishing historical acceptance-time validity from current expiry; a delayed owed route could be stranded. |
| BH5-4 unidentified tenant scope | **medium / bad_spec** — C4 requires tenant-scoped AD-31 storage while unidentified poison has no authenticated tenant; the broker source records give physical subscription but no trusted capture/access scope mapping. |
| BH5-5 finite retention | **medium / bad_spec** — C4 signs finite retention-through UTC while retry/rollback/incident obligations can remain open; no renewal/readback fence prevents a previously acknowledged poison blob expiring too early. |
| BH5-6 zero-attempt evidence | **high / bad_spec** — C5's nonadmissibility record carries a reason and terminal reject-fence hash but no reason-specific pre-send evidence; a fence installed at terminal closure cannot prove the member was already ineligible before any attempt. |
| BH5-7 C02 new send ID | **medium / bad_spec** — C02 binds one member MessageId to one send OperationId forever, but C2's authenticated parent binding permits a later retry-nonce send ID; the model misses that permitted proved-rejection path. |
| BH5-8 C04 header variant | **medium / bad_spec** — C04's attempt model has no exact core/header argument, so it cannot conflict a changed-header, same-body redelivery as C4 requires. |
| BH5-9 C08b completeness | **false / reject** — C08b is explicitly an arithmetic/segmentation helper and C7 says local models do not prove complete provider records; C08 checks eventful nonempty outcome and C5 normatively verifies every member against the complete A8 set. The helper does not claim member-set completeness. |
| BH5-10 C08c typed row | **false / reject** — C08c tests exact segment framing/hash input with an opaque row; C7 expressly says local models do not parse typed terminal rows. The positive `b'row'` is not presented as a typed member-row acceptance test. |
| BH5-11 C06 destinations | **medium / patch** — C06 has only one destination-local parent-fence state; it does not exercise C2/C5's cross-destination rejection of a delayed send under the same parent. |
| EC5-1 no-op retry policy | **high / bad_spec** — C5 requires a pre-Prepared retry policy with 1..1,000 members, but A8 permits a zero-event no-op with no publication; the mandatory policy cannot encode that valid path. |
| EC5-2 compact row zero position | **medium / patch** — C08d compares row and policy positions but accepts both as zero; the signed member plan requires one-based positions. |
| EC5-3 segment OperationId bound | **medium / patch** — C08c hashes an empty or >1,024-byte OperationId without checking the imported U bound; the framing model accepts an inadmissible identity. |
| EC5-4 takeover tag02 | **medium / bad_spec** — C3 calls takeover tag `02` a handoff/pin hash but gives no exact input framing or derivation; independent providers can produce different record bytes and history hashes for one route. |

Review pass 6, 2026-09-28. The three layers reviewed the 220,962-byte diff. Verification Gap reported none. Blind Hunter's ten findings and Edge Case Hunter's three findings were checked separately against C1–C5 and the local models. Five specification-level roots remain after the fifth loop; the required loop increment reaches six, so the workflow stops here without changing the candidate.

| Finding | Verdict, evidence, route |
| --- | --- |
| BH6-1 send-parent signing purpose | **medium / bad_spec** — C2 requires a signed `HX-EV-SEND-PARENT-1` authorization but gives no distinct purpose number or pinned issuer for that claim. Draft §6's generic carrier cannot distinguish it from other broker authorizations. |
| BH6-2 broker header identity | **medium / bad_spec** — C1 pins and compares the six signed routing headers, while C2's broker immutable send value names mode/body/attestation rendering hashes without unambiguously framing those separately transported structured-mode headers. Two implementations may disagree on same-key header conflict. |
| BH6-3 per-attempt receipt lookup | **medium / bad_spec** — C2 allows repeated nonce attempts under one send OperationId, but `GetPublicationReceipt` is keyed only by operation and digest and does not identify the attempted nonce or define complete attempt-chain reconciliation. A later receipt can obscure an earlier uncertain attempt. |
| BH6-4 C02 old attempt result | **medium / patch** — C02's duplicate branch returns the operation's later Accepted pin when queried for the immutable first Rejected attempt; its assertion endorses that conflation. Return that attempt's Rejected result while exposing operation acceptance separately. Moot while bad-spec loopback is stopped. |
| BH6-5 AD-31-only physical source | **medium / bad_spec** — C4 permits tag `05` to name AD-31 capture, yet its mandatory purpose-16 identity and purpose-18 retention records require a broker full-byte reference ID. The candidate never states whether that ID is mandatory even when AD-31 holds the bytes or gives an AD-31-only encoding. |
| BH6-6 class-02 reason source | **false / reject** — C5 deliberately makes a signed broker `Rejected` receipt with a closed class-02 reason the definitive attempted-send outcome under the frozen policy; class-03 alone needs independent pre-send proof because no broker attempt exists. The proposed extra source is not required to establish class-02 terminality. |
| BH6-7 orphan revision clock | **medium / bad_spec** — C5 CAS-creates the immutable clock at the revision key before successor-head CAS. A competing or failed head CAS can leave a signed orphan clock that prevents a different valid observation from publishing that revision; only lost-acknowledgement same-clock retry is defined. |
| BH6-8 C04 current attempt ack | **medium / patch** — C04 `Handoff.ack()` checks the completed pointer/routes but takes no current attempt identity; a fresh redelivery can call it without its exact authenticated attempt record, unlike C4's per-attempt rule. Moot while bad-spec loopback is stopped. |
| BH6-9 C05 scope consistency | **medium / patch** — C05 keys quarantine by `(scope, component, topic, subscription, stable ID)` and explicitly accepts another signed scope for the same stable delivery. C4 requires one signed historical physical scope bound to the broker delivery log; the model misses that consistency check. Moot while bad-spec loopback is stopped. |
| BH6-10 C08d Accepted reason | **medium / patch** — C08d accepts an `Accepted` receipt with an arbitrary terminal reason, although C5 requires exact `Accepted` for that class. A direct model guard and negative vector suffice; moot while bad-spec loopback is stopped. |
| EC6-1 alternate physical scope | **medium / patch** — independently, C05 accepts a second signed isolation scope for the same physical stable ID. The C4 source claim derives one historical scope from immutable broker configuration; enforce that binding in the model. Same root as BH6-9, retained as its own verdict and moot under bad-spec stop. |
| EC6-2 oversized quarantine reference | **medium / patch** — C05b validates authority and proof hash but accepts a key over imported `U`'s 1,024-byte bound and can build a tag beyond the 16 KiB receipt cap. Add those two direct bounds and negative vectors; moot under bad-spec stop. |
| EC6-3 no-op contradiction | **medium / patch** — C08's no-op branch rejects states and terminal flag but ignores supplied proofs, active fence and sequence, returning clean `not-applicable` for contradictory publication evidence. C5 explicitly holds such evidence; add the direct guard. Moot under bad-spec stop. |

Review pass 7, 2026-09-28, authorized cycle 2. Blind Hunter reviewed the 260,622-byte baseline diff with finding floor 10; Edge Case Hunter and Verification Gap reviewed the same snapshot. Each claim below was triaged before grouping. The five pass-6 roots were repaired, but new specification-level roots require a cycle-2 loopback.

| Finding | Verdict, evidence, route |
| --- | --- |
| BH7-1 other transported headers | **medium / bad_spec** — C1 retains exact outbound bytes and caps all headers, but C2's same-key immutable value compares only the six routing headers. A changed non-routing transported header can escape exact retry equality; define its treatment and complete byte readback. |
| BH7-2 concurrent retry send IDs | **high / bad_spec** — C2 permits a new parent-bound send ID after a class-01 Rejected result but has no member-level exclusive successor CAS. Two coordinators can each register a different new ID from one rejection; the parent index must fence that race. |
| BH7-3 cross-send-ID completeness | **high / bad_spec** — C2's signed attempt head proves one send ID, while the parent index has no exact member-chain codec/count/predecessor/head readback. A later send ID could be omitted from terminal reconciliation. Same parent-index root as BH7-2, with a separate completeness failure. |
| BH7-4 attempt signing authority | **high / bad_spec** — The new attempt, result and chain-head records cite a pinned publication authority without numeric purposes or issuer/trust binding. A signature valid for another broker claim could be interpreted as attempt evidence. |
| BH7-5 orphan clock versus A8 revision | **high / bad_spec** — C5 lets a different observation reserve and win revision `r+1` after a failed head CAS, but 6.5a A8 requires an existing immutable `r+1` outcome to be reconciled first and the next observation to use `r+2`. The local orphan-wins vector models the contradictory transition. |
| BH7-6 pre-send ledger source | **high / bad_spec** — C5 pre-send tag `0b` names a broker zero-accept/zero-queued proof hash without an exact signed source, generation or readback procedure; the post-fence no-attempt record cannot establish the earlier condition. |
| BH7-7 pre-send admission enforcement | **high / bad_spec** — C5's permanent destination-revocation source and capability hash do not prove an installed, linearizable broker rejection rule before any possible send. Same pre-send authority root as BH7-6, with a distinct false-terminality path. |
| BH7-8 addressed identity poison | **false / reject** — C3 permits route quarantine only for authenticated permanent source poison; its handoff requires source identity and its last sentence denies authority to an untrusted carrier. If identity cannot be proved, C1/C3 hold non-2xx; the frozen poison matrix explicitly permits retry until proven quarantine. |
| BH7-9 addressed capture retention | **high / bad_spec** — C3 addressed-route quarantine accepts AD-31 or broker bytes with a retention proof/horizon, while C4's no-expiry obligation fence is expressly for unidentified physical quarantine. Addressed bytes can expire while delivery, rollback or incident obligations remain open. |
| BH7-10 public drain-attempt count | **medium / bad_spec** — The live `CommandStatusRecord.DrainAttemptCount` counts drain attempts, but C5 permits a final authenticated value without a source or binding for that count; the terminal member/send-attempt totals are different measures. Status readers could disagree or publish an invented count. |
| BH7-11 header preservation probe | **medium / bad_spec** — C2 now treats original header order and casing as immutable equality, while C1's production probe establishes streaming/size only. A normalizing broker/sidecar could pass readiness then make exact readback impossible; require byte-preservation proof or a safe hold before activation. |
| BH7-12 execution-record diff claim | **false / reject** — The note explicitly compares the working tree with `HEAD`; `git diff --name-only HEAD` showed only the candidate and this record. The review diff uses the older preserved `baseline_commit`, so its sprint/planning/gitlink entries do not refute the note. |
| EC7-1 occupied revision | **high / bad_spec** — Independently, C5's competing-clock branch conflicts with A8's immutable `r+1` outcome key. An occupied revision must be authenticated and reconciled before another observation advances at `r+2`; grouped with BH7-5. |
| VG7-1 mismatched predecessor model | **medium / patch** — Verification Gap removed C08d's predecessor check and all embedded checks still passed: the orphan negative case runs only after another branch finalized. Add a pre-finalization mismatched-predecessor vector after the clock contract is corrected; patch is moot during the bad-spec loopback. |

Review pass 8, 2026-09-28, authorized cycle 2 loop 1. Blind Hunter met its ten-finding floor on the 309,906-byte baseline diff. The three layers' findings were checked independently against C1–C5, 6.5a A8, draft §7 and the embedded models before grouping. Specification contradictions trigger another loopback; direct model corrections are retained below.

| Finding | Verdict, evidence, route |
| --- | --- |
| BH8-1 structured carrier lower bound | **medium / bad_spec** — C1 states every structured carrier must be at least the Base64 length of a 128 MiB body, although smaller valid decoded bodies have smaller canonical encodings and C01b admits them. Use the actual decoded length in the relation. |
| BH8-2 tombstone duplicate bytes | **medium / bad_spec** — C1 permits replacing full pin bytes with hashes during a finite redelivery horizon, while C2 requires exact-byte duplicate comparison. The retained broker full-byte source is not bound as an authoritative tombstone comparison source through that horizon. |
| BH8-3 acceptance header input | **medium / bad_spec** — `TryPublishAtRevision` takes transport bytes but no complete header image; the newly mandatory same-key broker comparison cannot be performed atomically from its specified inputs. |
| BH8-4 converted transport modes | **medium / bad_spec** — C2's immutable send value encodes one mode even when request Binary and accepted rendering Structured differ. Independent writers can hash or compare different mode choices. |
| BH8-5 effect receipt cap integration | **medium / bad_spec** — C3 admits a 16 KiB effect receipt while the imported draft §7 still caps that record at 4 KiB. The 6.5 integration handoff does not explicitly replace the old cap, so provider and reader limits can diverge. |
| BH8-6 unidentified physical acknowledgement | **medium / bad_spec** — C3 says every physical ack needs a handoff pointer, yet C4's unidentified quarantine has no authenticated MessageId to form one. Its safe proof path needs an explicitly separate ack rule; otherwise poison is permanently stuck despite proved quarantine. |
| BH8-7 shared addressed capture fence | **high / bad_spec** — C3 installs a storage fence per addressed route against one captured object generation/ETag. Installing route B's obligation may advance that object and invalidate route A's receipt, so the all-route ack can never verify both without a complete-set or versioned-generation rule. |
| BH8-8 all-published terminal failure | **high / bad_spec** — C5's permanent `PublishFailed` decision allows a complete `published` set, contrary to its required nonaccepted member and C08's all-Accepted conflict guard. That can emit a false terminal failure. |
| BH8-9 terminal decision/head race | **high / bad_spec** — C5 CAS-creates a terminal decision bound to a head without an atomic head linkage/recovery rule. A losing head CAS can leave stale decision bytes at the create-once key and block a later valid terminal transition. |
| BH8-10 terminal status record | **medium / bad_spec** — C5 copies decision time into an undefined immutable terminal status record: no key, codec, creation or readback rule exists. Status readers can disagree about the timestamp source. |
| BH8-11 pending initial send row | **medium / patch** — C02b `ParentMemberChain.verify` demands a result for every row, but C2 installs the initial row before the first attempt. Add a passing zero-attempt pending-chain vector and distinguish terminal complete-chain verification. |
| BH8-12 global pre-send model state | **medium / patch** — C08e's registered/queued/accepted/in-flight sets are global. A send for member A blocks member B's valid member-scoped class-03 rule, contrary to C5's `(tenant,ScopeOpHash,member)` namespace. |
| BH8-13 retryable terminal model | **medium / patch** — C08b accepts a nonempty final attempted receipt without checking its class. A class-01 retryable rejection can pass the local terminal helper despite C5's closed terminal policy. |
| EC8-1 pending initial row | **medium / patch** — Independently, C02b rejects verification of an installed initial send row before any nonce attempt. Same model root as BH8-11; keep a separate verdict. |
| EC8-2 retryable final receipt | **medium / patch** — Independently, C08b lacks a final-class guard and may accept retryable rejection as terminal. Same model root as BH8-13. |
| EC8-3 unrelated member send | **medium / patch** — Independently, C08e's global send set blocks member B's pre-send proof after member A sends. Same model root as BH8-12. |
| EC8-4 invalid clock predecessor | **medium / patch** — C08d `create_outcome` does not check the reservation predecessor against current head; it can occupy immutable `r+1` with an invalid branch even though finalization later conflicts. Add the pre-create guard and negative vector. |
| VG8-1 broker header duplicate model | **medium / patch** — Verification Gap demonstrated that C06 `Broker.accept` has no complete header-image input: same-key calls with changed `X-Trace` both returned true while the embedded block passed. Pass and compare the full image in C06. |
| VG8-2 addressed fence on ack | **medium / patch** — Verification Gap expired an addressed AD-31 fence and C05c held, but C04 `Handoff.ack` still returned true from a literal proof tuple. Make ack consult active C05c readback on original and duplicate poison deliveries. |

Review pass 9, authorized cycle 2 loop 2, 2026-09-28. Each report is judged independently before shared roots are grouped. Contract gaps below route to `bad_spec`; direct model corrections are retained for the next derivation. The FrontComposer findings arise from a submodule revision already in HEAD, not either 6.5c edit.

| Finding | Verdict, evidence, route |
| --- | --- |
| BH9-1 duplicate HTTP headers | **medium / bad_spec** — C1 rejects case-fold duplicates without limiting that rule to routing/CloudEvent fields, while C2 expressly preserves duplicate non-routing headers. The ingress and broker could disagree on the same carrier. |
| BH9-2 conversion `Content-Type` | **false / reject** — C2 explicitly retains *both* complete request and accepted header images and permits different canonical mode renderings while requiring only decoded body/attestation and the six-header projection to agree. It does not require identical images across authorized conversion. |
| BH9-3 route capacity after membership change | **false / reject** — C3 line 101 requires an exact-byte preflight for the accepted revision and actual provider descriptor/ETag before any handler or effect invocation; changed membership can hold at that gate without an unreceipted effect. The pre-Prepared reservation is for the then-planned routes, not authority to invoke a later route. |
| BH9-4 handoff/set binding direction | **medium / bad_spec** — C3 says the committed immutable handoff binds the addressed quarantine set, but its 17-tag handoff codec at line 97 has no set field and is committed before capture. A verifier cannot reproduce that claimed backward binding. |
| BH9-5 obligation entries | **medium / bad_spec** — C3's initial and version records retain only open-set roots; no canonical obligation entries, keys or authenticated closure records are specified. A storage verifier cannot establish enlargement or permitted removal from roots alone. |
| BH9-6 post-CAS ETag in record | **medium / bad_spec** — C3 set/version and C4 physical-fence codecs require the resulting object generation/ETag inside records installed under that same CAS without a provider allocation rule. A provider cannot seal reproducible bytes when it learns the ETag only after commit. |
| BH9-7 legacy variant side record | **medium / bad_spec** — C4's attempt key hashes exact body/core bytes, but its per-variant encrypted side record lacks a key, full-byte hash, generation or readback relation. A duplicate cannot locate and authenticate the correct variant source. |
| BH9-8 physical fence version | **medium / bad_spec** — C4 allows the obligation set to advance but the purpose-18 source binds only its initial fence/receipt. No authenticated version chain or current-fence duplicate rule proves that later generations preserve the source's obligation. |
| BH9-9 C05c duplicate generation | **medium / patch after loopback** — `AddressedRetention.install` compares only `initial`, so the same reference and bytes with changed generation/ETag silently succeed; assert exact duplicate generation/ETag or require `extend`. |
| BH9-10 C08d skipped revision | **medium / patch after loopback** — `RevisionClock.create_outcome` checks predecessor hash but not that its revision is the head revision plus one; an initial revision 100 can occupy an outcome directly. |
| BH9-11 C08g failed-head proof | **medium / patch after loopback** — `TerminalPointer.close` compares head bytes/ETag but has no authenticated failed-state input; the local model could close a mixed-member failure proposal against a published A8 head. C5 prose already requires the final failed head. |
| EC9-1 Unknown reconciliation | **false / reject** — `AttemptObservations.reconcile` appends a definitive result after one Unknown, and a Rejected result then allows the successor; the reported permanent block does not occur. |
| EC9-2 nonce reuse | **medium / patch after loopback** — `AttemptObservations.register` checks ordinal and previous class but never compares a new nonce with prior rows, contrary to C2's broker rule. |
| EC9-3 C05c duplicate generation | **medium / patch after loopback** — Independently demonstrates BH9-9: changed generation/ETag on the same initial capture bypasses `install`'s equality check. |
| EC9-4 C08d skipped revision | **medium / patch after loopback** — Independently demonstrates BH9-10: the clock helper accepts a noncontiguous revision from its initial head. |
| VG9-1 FrontComposer route focus CI | **medium / defer if no loopback** — The browser test exists but is not run by the checked FrontComposer CI workflow, leaving delayed route focus unguarded there. The submodule gitlink differs from the story baseline but matches HEAD; this is pre-existing, outside this 6.5c change. |
| VG9-2 FrontComposer page-search CI | **medium / defer if no loopback** — The browser test exists but is not run by the checked FrontComposer CI workflow, leaving stale-route shortcut behavior unguarded there. The same submodule gitlink matches HEAD, so this is pre-existing and outside 6.5c. |

Review pass 10, authorized cycle 2 loop 3, 2026-09-28. Verdicts below precede grouping. The eight contract roots, including the circular version receipt, route to `bad_spec`; direct model gaps are retained for rederivation.

| Finding | Verdict, evidence, route |
| --- | --- |
| BH10-1 shared physical object across handoffs | **medium / bad_spec** — C3's addressed fence key includes the handoff key. The same immutable broker full-byte object can be referenced by two physical handoffs, yielding separate fences and incompatible generation/closure authority over one byte object; no uniqueness or object-wide union rule excludes it. |
| BH10-2 historical replacement ownership | **high / bad_spec** — C2 requires a CAS mapping but defines no stable old-obligation key, canonical mapping record or competing-replacement readback. Two replacements could each pass uncertain-effect absence and invoke under different backends. |
| BH10-3 physical-filter operation ID | **medium / bad_spec** — C3's physical-filter key uses a stable delivery OperationId without defining its authenticated source or derivation. A broker retry can choose another value and evade the create-once key. |
| BH10-4 legacy attempt CAS receipt | **medium / bad_spec** — `LegacyAttemptHash` includes an exact attempt CAS receipt, yet C4 gives that receipt no codec, key, authority or readback rule. The side link's tag `01` cannot be reproduced. |
| BH10-5 physical source hash formulas | **medium / bad_spec** — C4 defines the retention/version hash but not exact identity, nonadmissibility or receipt tag-`09` inputs. Producers can disagree over claim versus signed carrier versus fence receipt bytes. |
| BH10-6 route and filter hashes | **medium / bad_spec** — C3 route decisions and capture-route binds name filtered/quarantine receipt and decision hashes with no domain-separated framing rule for those records; duplicate verifiers could compare different digests. |
| BH10-7 terminal proposal signature | **high / bad_spec** — C5's pointer tag `07` requires proposal-and-signature-carrier hash, but the proposal lacks a signing purpose, pinned issuer/trust rules, carrier and exact hash formula. The authoritative pointer cannot be independently reproduced. |
| BH10-8 class-01 at maximum | **medium / bad_spec** — A final class-01 Rejected at the signed maximum is admitted, cannot send again, and cannot terminalize; C5 leaves no typed operational recovery or status/readback rule for this reachable permanently open branch. Keep the nonterminal safety rule while defining an explicit safe disposition. |
| BH10-9 C02c decoded conversion | **medium / patch after loopback** — `RetainedSend` accepts an authorized Binary-to-Structured pair with unrelated accepted bytes because it compares only the retained tuple, not decoded body/attestation/signed projection. |
| BH10-10 C05c complete handoff acknowledgement | **medium / patch after loopback** — `AddressedRetention.acknowledge` takes one route and no complete route-decision/link set, so route A can acknowledge while route B remains unresolved. |
| BH10-11 C02 mode media type | **medium / patch after loopback** — C02 accepts unique `Content-Type: binary`/`structured` values even though C1 requires exact canonical mode media types; the local guard misses an invalid carrier. |
| BH10-12 class-02 retry model | **medium / patch after loopback** — `AttemptObservations` collapses all Rejected results to one class and permits a successor after a terminal class-02 rejection, contrary to C2/C5. |
| EC10-1 circular version receipt | **high / bad_spec** — C3's common CAS receipt tag `03` is the exact installed record hash, but the addressed-version paragraph says the receipt names the `AddressedVersionHash`, which itself includes that receipt. This circular input cannot be sealed or verified deterministically. |
| EC10-2 unique unapproved header | **medium / patch after loopback** — C02's header model holds only an unapproved *duplicate* non-routing name; a unique unapproved non-routing field passes without the signed destination configuration/probe required by C1/C2. |
| VG10-1 C02c conversion evidence | **medium / patch after loopback** — Preverified: a conversion from body-A to body-B returned `original-Accepted` in C02c; no check decodes the renderings or validates mode headers. Same model root as BH10-9. |
| VG10-2 C05c removed obligation | **medium / patch after loopback** — Preverified: `AddressedRetention.extend` has no open-list or closure input; omitting a live Retry duty still leaves its acknowledgement check passing. Track the full list and reject unclosed removal. |

Review pass 11, authorized cycle 2 loop 4, 2026-09-28. Each finding was classified before grouping. The two FrontComposer CI gaps are carried from VG9 because the same submodule code and omission still match HEAD; they are pre-existing and do not govern this loopback.

| Finding | Verdict, evidence, route |
| --- | --- |
| BH11-1 converted header image | **medium / bad_spec** — C2 acceptance says conversion cannot change the accepted complete image, while its later canonical rule permits a different mode-specific `Content-Type` and image. A legal Binary-to-Structured conversion is simultaneously permitted and rejected. |
| BH11-2 pin timing | **high / bad_spec** — C1 requires the global pin's accepted header image before send, but C2 returns actual accepted image only at broker acceptance. Broker-added accepted headers have no preaccept commitment or recoverable pin transition, so the required pin cannot be created safely. |
| BH11-3 addressed object-key alias | **high / bad_spec** — The object-wide addressed key includes the tagged reference's proof hash. Distinct valid proof generations for one storage object can select separate fences despite shared bytes. |
| BH11-4 physical object-key alias | **medium / bad_spec** — C4's unidentified physical key likewise includes the full tagged reference/proof. A renewed AD-31 item/index proof for the same object can select a second fence. Same canonical-object-identity root as BH11-3. |
| BH11-5 effect receipt hash | **medium / bad_spec** — C3 says the effect receipt digest authenticates provider commit/readback, but its exact `EffectReceiptHash` formula hashes only precommit record bytes. A route decision can match without binding the provider proof. |
| BH11-6 terminal proof root | **medium / bad_spec** — Pointer tag `09` and proposal source tags name a complete terminal-proof root, while drain/no-accept/policy source hashes and their combined framing lack exact formulas. Independent writers can derive different roots. |
| BH11-7 terminal proposal retry key | **medium / bad_spec** — The branch create-once key includes the purpose-29 signature carrier hash. A re-sign after lost acknowledgement can choose a second key rather than find the original proposal. |
| BH11-8 drain head resulting ETag | **medium / bad_spec** — The signed coordinator drain head places the resulting backend ETag inside pre-CAS claim bytes but has no allocation-before-signing or atomic post-CAS receipt rule. Its record cannot be reproducibly sealed on providers that assign ETags at commit. |
| BH11-9 accepted delivery identity | **medium / bad_spec** — C3 physical-filter derivation names an `Accepted delivery claim and carrier` without a codec or a precise mapping to C2 Accepted result and broker delivery-log identity. The stable operation ID can diverge on redelivery. |
| BH11-10 exhausted hold polling | **medium / bad_spec** — C5 projects nonterminal `EventsStored` with `Retryable=false`, but the current status controller sets `Retry-After: 1` for every nonterminal status. The candidate does not define the compatible header/polling behavior for this indefinite hold. |
| BH11-11 route-decision key framing | **medium / bad_spec** — The stable route key hashes the handoff key and U route ID without stating whether key text/digest is used or giving exact length framing. Two providers can create distinct CAS keys for the same route. |
| BH11-12 drain head predecessor hash | **medium / bad_spec** — The drain head calls tag `previous signed head hash` without saying whether it includes claim, carrier or backend receipt. Its append-only chain cannot be verified byte-for-byte across writers. |
| EC11-1 shared object alias | **high / bad_spec** — Independently reaches BH11-3: two handoffs with different valid proofs for one retained blob obtain separate addressed fence keys and one closure could release still-owed bytes. |
| EC11-2 rejection metadata on exhausted hold | **medium / bad_spec** — C5's exhausted-hold projection forces `RejectionEventType` null even for a committed rejection event, contradicting the immutable first-response/committed result metadata rule. |
| VG11-1 FrontComposer route focus CI | **medium / carried defer** — Carried VG9-1: the existing route-contract browser test is absent from FrontComposer CI; the gitlink matches HEAD, so this is pre-existing outside 6.5c. |
| VG11-2 FrontComposer page-search CI | **medium / carried defer** — Carried VG9-2: the existing page-toolbar browser test is absent from FrontComposer CI; the gitlink matches HEAD, so this is pre-existing outside 6.5c. |

Review pass 12, authorized cycle 2 loop 5, 2026-09-28. Each finding has an individual verdict before grouping. The verified contract roots below require `bad_spec`; the direct model gaps would be `patch` only after a sound spec. The two FrontComposer CI gaps are carried from VG9 as pre-existing.

| Finding | Verdict, evidence, route |
| --- | --- |
| BH12-1 effect key route namespace | **high / bad_spec** — C2 identifies a logical consumer by physical subscription plus HandlerRouteId, but C3's EventEffectKey includes only HandlerRouteId. Two subscriptions using the same route ID can collide at the receipt key and skip the second effect. |
| BH12-2 cross-tenant same MessageId handoff | **false / reject** — C1's global pin key is the exact MessageId and binds tenant/scope as immutable value; a second tenant using that same ID is a `DeliveryPinConflict` before either C3 or C4 handoff. The proposed valid cross-tenant reuse is unreachable under this candidate. |
| BH12-3 first-send membership change | **medium / bad_spec** — C1 pre-pins predicted accepted bytes from a membership revision, while C2 rejects first acceptance after that revision changes. If the new revision changes a pinned image, the candidate has no authenticated recovery, repin or closed hold disposition for the unsent member. |
| BH12-4 historical grant renewal | **medium / bad_spec** — C2 permits an exact-obligation renewal after purpose-13 grant expiry without defining its claim, key, CAS owner or readback; delayed owed routes lack reproducible execution authority. |
| BH12-5 effect receipt postcommit ETag | **high / bad_spec** — C3 places actual commit version/ETag in an effect receipt that `AtomicStore` writes in the same transaction producing them, but gives no allocation-before-seal or atomic receipt mechanism. A provider cannot produce the specified complete record deterministically. |
| BH12-6 canonical object-ID authority mapping | **high / bad_spec** — C3/C4 require a signed canonical-ID mapping to prevent aliases from forking the shared object fence, but do not define its bytes, issuer/purpose, unique physical-object CAS key or readback. Two aliases could still reach different heads. |
| BH12-7 refreshed physical reference | **medium / bad_spec** — C4 explicitly permits a refreshed AD-31 proof in the version chain but also forbids any reference change. Since the initial identity/source holds the original tagged proof, legitimate refresh has no defined historical-to-current verification rule. |
| BH12-8 physical fence key contradiction | **medium / bad_spec** — C4 first makes the canonical object ID the one stable fence key, then says the fence is keyed by signed capture scope and exact tagged reference. A changed proof would choose another head under the latter wording. |
| BH12-9 terminal Auth discriminator | **medium / bad_spec** — C5 says each seven-tag source record declares its signed-carrier versus backend-CAS `Auth` variant, but none of the listed seven-tag codecs has a discriminator field or an external immutable selector rule. Writers cannot reproduce the precreation choice. |
| BH12-10 C11e tenant/branch model | **medium / patch after loopback** — `TerminalProposalStore.create` hashes literal `b'tenant'` and accepts scope/head independently from its reservation; it can test a different key than C5. |
| BH12-11 C11g complete terminal root model | **medium / patch after loopback** — C11g hashes source hashes but omits full source claims and `Auth` bytes that C5's `TerminalProofRoot` explicitly includes, so the local check cannot catch a root encoder that drops them. |
| BH12-12 C11b cross-kind union model | **medium / patch after loopback** — C11b renews a proof but never exercises two handoffs and addressed/unidentified obligations on one physical object, despite this being the central shared-head rule. |
| EC12-1 C02b empty result | **low / patch after loopback** — The model indexes its last row when observing a result with no registered parent-member row, raising `IndexError`; a direct empty-row guard should produce the specified Hold. |
| EC12-2 C11a request image | **medium / patch after loopback** — `PrecommittedAcceptance.accept` compares only actual accepted bytes/image and decoded content. A changed request image can pass when the accepted image matches, contrary to the C1/C2 pin. |
| EC12-3 C11e reservation binding | **medium / patch after loopback** — Independently demonstrates BH12-10: proposal creation may supply another tenant/scope/head because only unsigned bytes are stored under the branch. |
| VG12-1 C11e isolation | **medium / patch after loopback** — Preverified: distinct tenant reservations with identical other bytes collided, and a changed scope made a second proposal key for one branch. Same model root as BH12-10. |
| VG12-2 C11f signed ETag | **medium / patch after loopback** — Preverified: `drain_head_hash` accepts a claim saying `etag-999` while both ETag arguments say `etag-1`; its fixture does not decode tag `07` or the CAS receipt. |
| VG12-3 FrontComposer route focus CI | **medium / carried defer** — Carried VG9-1: the route-contract browser test remains outside checked FrontComposer CI; its gitlink matches HEAD and is unrelated to 6.5c. |
| VG12-4 FrontComposer page-search CI | **medium / carried defer** — Carried VG9-2: the page-toolbar browser test remains outside checked FrontComposer CI; its gitlink matches HEAD and is unrelated to 6.5c. |

Review pass 12 routing: BH12-1/3/4/5/6/7/8/9 form verified `bad_spec` contract roots; BH12-2 is rejected; the direct C02b/C11a/C11b/C11e/C11f/C11g model corrections would follow a sound specification. The FrontComposer findings retain their earlier pre-existing verdict. The counter advanced from 5 to 6, exceeding step-04's maximum of 5: **HALT for human escalation**. The reviewed candidate and `/tmp/bmad-6-5c-cycle2-loop5-diff-7hmgmH.patch` are preserved; no spec rederivation, patching, staging, commit or push occurred after this review. Provider, broker and injected-crash evidence remains unexecuted, and this candidate is not activation-ready.

Review pass 13, authorized cycle 3 loop 1, 2026-09-28. Every finding is classified below before grouping. Verification-gap findings are accepted as preverified; the full-diff scope findings are judged against the current working tree and the explicit `match HEAD` wording.

| Finding | Verdict, evidence, route |
| --- | --- |
| BH13-1 renewal-head resulting ETag | **high / bad_spec** — C2 puts the resulting generation/ETag inside the exact renewal head that is hashed as the pre-CAS installed value, but defines neither provider preallocation nor an acyclic post-CAS head receipt. Commit-assigned ETag providers cannot seal interoperable bytes. |
| BH13-2 accepted-delivery-log reverse identity | **medium / bad_spec** — C3 keys the create-once log by a broker-selected physical log ID and merely asserts redelivery maps to it. Without an Accepted-result/acceptance-index reverse CAS, another ID can produce a second signed log and physical-filter key. |
| BH13-3 cross-kind retained-object extension | **high / bad_spec** — C3/C4 require a signed atomic addressed↔unidentified conversion on one object head but define no codec, purpose, predecessor, CAS receipt, recovery or conflict rules, so the mandatory transition is not reproducible. |
| BH13-4 Structured addressed acknowledgement | **medium / bad_spec** — Raw ingress admits Structured CloudEvents, but the normative physical-ack rule names only identified Binary and legacy JSON. The missing Structured disposition lets implementations choose incompatible acknowledgement paths. |
| BH13-5 legacy handoff tag schema | **medium / bad_spec** — `HX-EV-LEGACY-HANDOFF-1` calls tags `01..0d` exact while grouping their names without an ordered type/value mapping; independent encoders can disagree, particularly for scope and event key. |
| BH13-6 historical-obligation identity formula | **medium / bad_spec** — Grant, renewal and replacement sections alternate among Accepted-receipt, Accepted-result/acceptance-index and `ResultObservationHash` terminology without one domain-separated identity formula used by all three records. |
| BH13-7 header-pair bound | **medium / patch after loopback** — C01b charges `name+value+2` while C02 charges `name+value+8`; the prose does not make those two boundary decisions intentionally distinct, so one model accepts a pair the other rejects. |
| BH13-8 Binary CloudEvent core fixture | **medium / patch after loopback** — C02c's Binary decoder and fixture omit/ignore required `ce-specversion`, `ce-id`, `ce-type`, `ce-source` and optional signed core fields, so changed core metadata is not observed. |
| BH13-9 canonical-map handle scope | **medium / patch after loopback** — C11b indexes the model by bare provider handle although the contract key includes partition, authority and tag; legitimate equal handles across scopes collide and omission of scope is untested. |
| BH13-10 complete drain-head codec | **medium / patch after loopback** — C11f parses isolated tag-`07` fragments rather than the full ten-tag head and CAS receipt, so it cannot prove that the ETag belongs to that head and predecessor/generation. |
| BH13-11 closed AuthMode verifier | **medium / patch after loopback** — `terminal_hash` accepts an unknown parsed mode because it rejects only mismatches for the two recognized literals; a third literal falls through and hashes. |
| BH13-12 typed terminal-root verification | **medium / patch after loopback** — C11g trusts caller-supplied hashes and anonymous tuple positions instead of recomputing typed drain/no-accept/policy hashes; swapped or inconsistent sources produce another digest rather than `Hold`. |
| BH13-13 reproducible verification instructions | **medium / patch after loopback** — The verification section still names only four legacy mutations while the cycle-3 record claims ten additional guards. Exact current negative checks/results are not part of the reproducible checklist. |
| BH13-14 temporary snapshot durability | **false / reject** — The `/tmp` copy is same-run recovery evidence; the pre-cycle candidate is independently reconstructible from tracked `HEAD` and the unified diff. Later review does not depend on the temporary file. |
| BH13-15 baseline-diff footprint | **false / reject** — Current evidence explicitly compares protected/reference/runtime paths to `HEAD`, and the Design Notes describe files changed during implementation. Planning and gitlink changes are committed baseline-to-HEAD history, not unreported working-tree edits in cycle 3. |
| EC13-1 initial row before first attempt | **high / bad_spec** — Purpose-`2a` requires no parent-member row, while historical authority requires Accepted evidence. A membership change after initial row installation but before attempt falls into neither path and strands publication. |
| EC13-2 renewal-head ETag | **high / bad_spec** — Independently confirms BH13-1: a provider that learns ETag at CAS cannot sign the specified pre-CAS renewal head. |
| EC13-3 concurrent sixty-fifth legacy variant | **medium / bad_spec** — The 64-variant limit has no handoff-scoped counter/head CAS; two distinct hash-keyed creates can both observe 63 and commit variants 64 and 65. |
| EC13-4 second physical delivery on shared object | **medium / bad_spec** — A later delivery joins the shared fence, but no identity-binding/version record connects its purpose-18 source and capture scope to the immutable first identity stored at that head. |
| EC13-5 missing Content-Type model | **medium / patch after loopback** — `broker_header_image` succeeds without `Content-Type`, despite transport mode requiring exactly one canonical media type. |
| EC13-6 duplicate historical mapping evidence | **medium / patch after loopback** — C02d compares only replacement identity on duplicate; changed reconciliation, exclusion or ownership-CAS evidence silently returns the original mapping. |
| EC13-7 non-atomic attach model | **medium / patch after loopback** — `AddressedRetention.attach` mutates handoff/bind/opening state before `extend` can fail, leaving orphan state rather than modeling one atomic CAS. |
| EC13-8 incomplete pre-send partition manifest | **medium / patch after loopback** — `PreSendAdmission` accepts empty or duplicate partition manifests when both stored and presented tuples match, so zero-send evidence can omit or double-count partitions. |
| EC13-9 alias-to-handle fork | **medium / patch after loopback** — C11b has no reverse alias→scoped-handle guard; one alias can join two handles and select two canonical IDs/heads. |
| EC13-10 signed routing values | **medium / patch after loopback** — `PrecommittedAcceptance` stores `tuple(signed_six)` from a dictionary, retaining keys only. Changed signed values compare equal when fixed image arguments are reused. |
| EC13-11 deterministic routing claim | **medium / patch after loopback** — Independently confirms EC13-10: the advertised deterministic model does not compare signed routing values. |
| VG13-1 automated embedded-model execution | **medium / defer after loopback** — Preverified: normal repository CI does not run the fenced block. The frozen intent explicitly forbids runtime/test edits and defines documentation-only manual evidence, so a checked harness requires separate authorized work. |
| VG13-2 terminal-segment golden bytes | **medium / patch after loopback** — Preverified by changing the `N` encoder from eight to four bytes while all 40 families passed. C08c needs a fixed independent byte/digest oracle. |
| VG13-3 terminal-root golden order | **medium / patch after loopback** — Preverified by reversing source iteration while all 40 families passed. C11g needs typed roles plus a fixed root digest and rejection of reordering. |

Review pass 13 routing: BH13-1/2/3/4/5/6 and EC13-1/2/3/4 form eight `bad_spec` contract roots and trigger loopback. The direct model/checklist corrections remain required after rederivation; VG13-1 is separate deferred automation work because the frozen intent prohibits test edits. BH13-14/15 are rejected. The review counter advances from 0 to 1.

Review pass 14, authorized cycle 3 loop 2, 2026-09-28. All three layers reviewed the complete 549,959-byte baseline diff. Each finding is classified below before grouping; verification-gap findings are accepted as preverified.

| Finding | Verdict, evidence, route |
| --- | --- |
| BH14-1 logical-consumer identity | **false / reject** — the candidate imports draft §7 production membership, and the protected draft defines the identity exactly as canonical lowercase hex of `U physical subscription ID || U HandlerRouteId`; this is not writer-selected concatenation. |
| BH14-2 accepted-delivery log schema | **high / bad_spec** — the codec remains `000c` with twelve assigned tags, then the reverse-index paragraph changes tag `0a` and requires an additional destination ID without assigning it a new tag/version. No byte sequence can satisfy both exact descriptions. |
| BH14-3 C3 handoff-key formula | **false / reject** — the candidate reuses the imported C3 handoff key, whose protected draft definition is `binary-handoff:` plus lowercase SHA-256 of the domain/version and four framed `U` values; the candidate's four named values match that definition. |
| BH14-4 physical-first addressed anchor | **high / bad_spec** — the cross-kind extension can add an addressed duty to a physical initial head, but the addressed capture link and route proof still require the addressed `InitialSetHash`/initial-set receipt and name no physical-initial or extension anchor alternative. |
| BH14-5 addressed-first purpose-18 source | **high / bad_spec** — an unidentified join requires purpose-18 tag `09 = PhysicalFenceHash`, while the candidate forbids installing a physical initial fence over an existing addressed head and defines no purpose-18 extension-backed variant. |
| BH14-6 identity-attachment forward-link cycle | **high / bad_spec** — attachment tag `08` optionally embeds the capture-link or quarantine-receipt hash in the same extension that must open the duty before that later record can be created; an absent immutable tag never gains the promised binding. |
| BH14-7 provider readback receipt bytes | **medium / bad_spec** — `EffectReceiptHash` makes the provider readback receipt hash-critical but supplies only a narrative field list, not an exact domain/version/tag/type byte codec. Independent providers/readers can derive different hashes from the same transaction. |
| BH14-8 repeated pre-send membership churn | **false / reject** — the create-once rule explicitly makes a different new revision conflict and remain held. That conservative closed hold is a defined safe disposition, not permission to repin or send under an unevaluated revision. |
| BH14-9 obsolete C03e identity | **medium / patch after loopback** — C03e still tests the superseded `PHYSICAL-FILTER-OP-1` helper while C7 cites it; replace it with the final reverse-index/OP-2 identity or remove the stale evidence citation. |
| BH14-10 C11a zero-send proof binding | **medium / patch after loopback** — the model validates only truthy stand-ins and omits proof bytes from its create-once record, so changed proof bytes with equal revisions/images follow the old outcome. |
| BH14-11 C11b multi-alias fence | **medium / patch after loopback** — `CanonicalFence.attach` permits only the one stored proof value, so the model never exercises distinct authenticated aliases/proof generations joining the same canonical object and head. |
| BH14-12 C11d reverse-index encoding | **medium / patch after loopback** — the model hashes Python `repr(tuple)` and checks only selected tuple positions instead of encoding/decoding the exact signed index, scope, authority and CAS receipt. |
| BH14-13 C11f complete drain pair | **medium / patch after loopback** — the decoder reads all fields but the verifier ignores the receipt's predecessor compare values, authority/UTC and several head invariants; mutated ignored fields still hash. |
| BH14-14 C11g typed terminal sources | **medium / patch after loopback** — the fixture reduces an eight-tag claim to an arbitrary name plus tag `08` and treats evidence as opaque nonempty bytes, so its golden root does not validate the normative claim/evidence codecs. |
| BH14-15 reproducible verification location | **false / reject** — the change log required expansion of the candidate checklist, and candidate §Verification contains the exact extraction, 15 mutations, integrity commands and expected outputs. The execution record's short standing reminder does not replace or contradict it. |
| BH14-16 baseline-diff footprint | **false / reject (carried BH13-15)** — the statement is explicitly a working-tree comparison to HEAD and remains true; planning/gitlink paths in the baseline-to-HEAD review diff are committed history, not unreported cycle-3 edits. |
| EC14-1 purpose-2c field count | **medium / patch after loopback** — the prefix declares hexadecimal `0010` (sixteen fields) while only tags `01..0f` (fifteen) are defined. Correct the count or define tag `10`. |
| EC14-2 C03e concatenation ambiguity | **medium / patch after loopback** — the obsolete helper frames `accepted_claim + accepted_carrier` as one value, so shifted boundaries collide; the final replacement must frame each input independently. |
| EC14-3 empty legacy attempt key | **medium / patch after loopback** — `Handoff.stage` accepts `attempt=b''` and persists it, although later attempt/variant identity requires a nonempty exact key. |
| EC14-4 noncanonical obligation list | **medium / patch after loopback** — `AddressedRetention.extend` converts input directly to `set`, silently accepting duplicate or unsorted lists instead of rejecting noncanonical bytes. |
| EC14-5 terminal roster operation identity | **medium / patch after loopback** — `terminal_member` only requires a non-null last-operation field and compares the receipt field; it cannot prove the roster operation hash is the final attempted operation. |
| EC14-6 policy reason classification | **medium / patch after loopback** — `compact_policy_member` receives no signed reason-rule mapping, so any non-`Accepted` reason can be labeled `TerminalRejected` despite the class-02 policy requirement. |
| EC14-7 missing revision-clock UTC | **medium / patch after loopback** — `RevisionClock.reserve` accepts `utc=None`, and final status can return that unauthenticated null value although the normative clock uses required `Q`. |
| EC14-8 version/predecessor receipt binding | **medium / patch after loopback** — `capture_version_hash` checks only that `prior_receipt` is truthy and never binds it to the version's predecessor/compare state. |
| EC14-9 cancellation/readback contradiction | **medium / patch after loopback** — the no-preparation branch returns `cancelled-no-mutation` even when `preparation_readback` or `no_commit_readback` is supplied, accepting an inconsistent state. |
| EC14-10 canonical-map mutation order | **medium / patch after loopback** — `resolve` mutates handle/alias maps before `object_key` validates partition/authority/tag/object ID; a failing key validation can leave orphan model state. |
| EC14-11 accepted-log generation bounds | **medium / patch after loopback** — `AcceptedDeliveryIndex.create` accepts a truthy negative generation even though an installed broker log generation must be positive and ordered. |
| EC14-12 zero-count drain latest row | **medium / patch after loopback** — C11f checks only simultaneous optional presence, allowing present count zero with a present latest-row hash despite the C5 zero/positive pairing rule. |
| EC14-13 terminal Auth/evidence framing | **medium / patch after loopback** — C11g checks the Auth discriminator and truthiness only and does not parse the required `B(payload)` or counted `Evidence` framing. |
| EC14-14 exhausted-status receipt proof | **medium / patch after loopback** — `exhausted_public_status` accepts any truthy receipt and does not verify the final class-01 Rejected receipt at the signed maximum. |
| EC14-15 exact accepted-log claim | **high / bad_spec** — independently confirms BH14-2: the unchanged twelve-field log codec never assigns a tag for destination ID while later prose claims it is retained. |
| VG14-1 accepted-obligation golden oracle | **medium / patch after loopback** — preverified: removing one framing boundary from `HistoricalAcceptedObligationHash` still passes all 40 families and the 15-mutation suite. Add a fixed digest/operation vector and framing mutation. |
| VG14-2 drain predecessor compare verification | **medium / patch after loopback** — preverified: C11f accepted expected generation `999`, a wrong prior ETag/authority and different UTC. Add initial/successor compare-state and authority/time negatives. |
| VG14-3 exact Auth framing | **medium / patch after loopback** — preverified: `terminal_hash(..., b'\x01junk', ...)` returns a digest despite the missing `B` length prefix. Add an exact decoder and malformed/truncated/trailing-byte cases. |
| VG14-4 automated embedded-model execution | **medium / defer after loopback (carried VG13-1)** — normal CI still never executes the Markdown model; the frozen documentation-only boundary forbids adding the required repository test/harness in this story. |

Review pass 14 routing: BH14-2/4/5/6/7 and EC14-15 form three `bad_spec` roots: one exact accepted-delivery-log codec, constructible acyclic cross-kind retained-object transitions in both directions, and an exact provider readback-receipt codec. They trigger loopback. All direct model/codec patches remain required after rederivation; VG14-4 remains separately authorized deferred automation. BH14-1/3/8/15/16 are rejected. The review counter advances from 1 to 2.

Review pass 15, authorized cycle 3 loop 3, 2026-09-29. All three layers reviewed the complete 602,489-byte `e29b44a2..87e5b565` diff (Blind Hunter floor 10). The candidate content under review was committed by concurrent automation as `95fb1eff`, `bc747f70` and `87e5b565`; the working tree was clean. The parent independently re-ran the extracted model (40 family lines, exit 0) and the 37-mutation suite (all rejected: 36 on the intended assertion, `scoped canonical handle` on an uncaught `Conflict` inside its own C11b family). The integrity script exits 1 at HEAD. Each finding is classified below before grouping; verification-gap findings are accepted as preverified.

| Finding | Verdict, evidence, route |
| --- | --- |
| VG15-1 HEAD-relative integrity check | **medium / patch after loopback** — preverified and reproduced: the script asserts `git diff --name-only HEAD == {record, candidate}` and exits 1 with `AssertionError: set()` once the candidate is committed; its frozen-block and `git diff --quiet HEAD` scope checks then compare committed content with itself. Compare against the recorded `baseline_commit`, pin the frozen block by digest and list accepted non-story paths explicitly. |
| VG15-2 automated embedded-model execution | **medium / defer after loopback (carried VG14-4)** — normal CI still never executes the Markdown model or mutation harness; the frozen documentation-only boundary forbids adding the harness in this story. |
| VG15-3 story content under unrelated commit subjects | **low / reject (same root as BH15-2)** — see BH15-2. |
| BH15-1 Verification block fails at HEAD | **medium / patch after loopback (same root as VG15-1)** — independently reproduced; `git diff --name-only e29b44a2 -- references` lists four gitlinks that the HEAD-relative `--quiet` check cannot see. The `-2` record's "match HEAD" statements are this build's own spec and are not patched here. |
| BH15-2 misleading commit subjects | **low / reject** — real: `95fb1eff`, `bc747f70` and `87e5b565` carry candidate/record content under sprint-status or submodule subjects. They were created by concurrent automation, not by this build, and two are already on `origin/main`; the only fix is rewriting published history. Surfaced to the owner instead. |
| BH15-3 `/tmp`-only snapshots | **false / reject (carried BH13-14)** — same claim and location; `/tmp` copies are same-run recovery aids, and every reviewed state since pass 13 is now reconstructible from committed history. |
| BH15-4 no size budget or stopping rule | **high / intent_gap** — verified: 15 passes across three cycles with two human counter resets; the candidate is 428,517 bytes, close to the 441,713-byte AD-13 draft; passes 12–15 each opened 3–8 new `bad_spec` roots. The frozen AC ("contracts have exact fields, bounds, outcomes and evidence anchors") has two readings: every contract complete here, or a section candidate whose non-AC-breaking gaps defer to Story 6.5 integration as the owner decided for 6.5a. The intent does not choose, so the loop cannot terminate by itself. |
| BH15-5 latest loop not independently verified | **false / reject** — this review is the independent review task 5 names; the parent independently re-ran all 40 families and all 37 mutations for pass 15. |
| BH15-6 status/date inconsistency | **low / reject** — `-2` `in-review` versus candidate/tracker `in-progress` reflects workflow bookkeeping; the `-2` frontmatter is this build's spec and the tracker is updated at closure. |
| BH15-7 mutation harness accepts any nonzero exit | **low / patch after loopback** — reproduced: `returncode != 0` counts crashes as kills, and `model.count(old) >= 1` lets `scoped canonical handle` (two occurrences) mutate only the `resolve` copy, leaving `refresh` scoping unmutated. No current kill is vacuous; require the expected family/exception and exactly one occurrence per target. |
| BH15-8 non-unique family labels | **low / patch after loopback** — verified: three lines print `C02`, one prints `C04/C05c`, and C7 cites bare `C02`; the positive check verifies only count and first/last lines. Give unique labels and list all 40 expected lines. |
| BH15-9a destination-ID derivation | **medium / bad_spec** — the open ledger entry "Define the exact publication destination-ID derivation during Story 6.5/6.5c integration" (6.5a BH6-1) is unresolved, yet the candidate now uses `U destinationId` in the parent-member row/head, terminal rows and the accepted-delivery log and reverse-index **keys**. Independent brokers/verifiers can derive different keys for one delivery and fork the log or physical-filter OperationId. The intent does not exclude it. |
| BH15-9b ledger entries not closed | **low / reject** — closing the 6.5a PublishFailed-reconciliation ledger entry is story-closure bookkeeping, not a candidate defect. |
| BH15-9c VG13-1/VG14-4 absent from ledger | **false / reject** — defer rows are written only when a pass processes defers; every pass since 13 looped back first. |
| BH15-10 `Retryable=false` external clients | **low / patch after loopback** — `CommandStatusRecord` already lists "attempts exhausted" as a `false` case, so the hold's meaning matches the shipped doc. The real defect is the handoff sentence that fences clients inferring terminality from `Retryable=false`; external HTTP pollers cannot be fenced. Correct the sentence. |
| BH15-11 held deliveries after broker redelivery exhaustion | **medium / bad_spec** — every hold relies on redelivery ("redelivery resumes only incomplete routes"), but no contract covers a broker/DAPR retry budget, dead-letter routing or TTL that stops redelivering a held, non-poison delivery. "Retry exhaustion" appears only as an unexecuted C7 poison vector. A dead-lettered held route silently loses its obligation, against the frozen Poison/Rollout rows. |
| BH15-12 unbounded publication retention | **medium / bad_spec** — `PublicationPinCapacityHold` appears once ("Pin capacity is reserved before send") with no capacity; pins retain ≤128 MiB bodies plus renderings, and legacy side records and retained objects sit under no-expiry fences. C6 item 8 bounds only B6 replay and the named 64 GiB state. Implementations cannot agree when the hold fires, contrary to the epic bounded-cost constraint. |
| BH15-13 held commands not discoverable | **medium / bad_spec** — the candidate introduces indefinite holds, `PublicationRetryExhaustedHold` among them, that need operator action, but exposes them only through per-command status reads. There is no hold inventory, metric or alert contract, while today's exhaustion path emits a dead-letter message and activity error status. |
| BH15-14 McpCli approval record | **low / defer** — verified: no sprint-change proposal mentions McpCli; banners in `4fcb2b5c` assert approval. That commit is not this story's change. |
| BH15-15 McpCli propagation | **medium / defer** — Story 7.5 (`backlog`) still carries Admin.Cli typed-client work while the banner declares Admin.Cli obsolete; FR26/architecture wording remains partial. Caused by `4fcb2b5c`, not this story. |
| BH15-16 stale `epics.md` input digests | **low / defer** — verified `b99effdb…`/`7e3dbc7b…` versus actual `b3febbf2…`/`3b819c6f…`; pre-existing drift already in the ledger and widened by `4fcb2b5c`, not this story. |
| BH15-17 Implementation Notes ordering | **low / reject** — the fix edits this build's own spec. |
| EC15-1 Binary attestation cap | **low / patch after loopback** — C1 admits an 8 KiB decoded attestation (≤16 KiB encoded), but Binary carries it in `ce-hyevattestation`, whose name/value pair is capped at 8 KiB, so attestations above 6,123 bytes can never be sent in Binary. State one consistent bound. |
| EC15-2 physically impossible zero tuple | **low / patch after loopback** — reproduced: `carrier_bound` accepts zero attestation and zero headers, and line 418 asserts that as a positive vector, contrary to C1's physically-feasible rule. |
| EC15-3 empty attestation | **low / patch after loopback** — an empty `ce-hyevattestation` decodes to empty bytes and re-encodes equal, so an unsigned rendering is admitted. |
| EC15-4 Structured `ce-*` headers | **medium / patch after loopback** — Structured decoding rejects only `ce-hyevattestation`; a contradictory `ce-id`/`ce-type` header is admitted beside the JSON attributes, and the prose leaves Structured header/JSON disagreement undecided. Reject or require exact equality. |
| EC15-5 CR/LF/NUL in header values | **medium / patch after loopback** — names are validated, values are not; a retained image containing CR/LF/NUL would be replayed byte-exactly. Reject illegal field-value bytes. |
| EC15-6 Unknown then new nonce | **low / patch after loopback** — the C02 scoped-pin model raises `Hold` on `Unknown` without recording it, so a different nonce at the same attempt ordinal is later accepted. |
| EC15-7 Unknown replay after reconcile | **low / patch after loopback** — `AttemptObservations.register` raises `Conflict` for an identical lost-acknowledgement replay once a definitive observation follows the Unknown. |
| EC15-8 `N` width | **low / patch after loopback** — the renewal and compact-row models encode `N` with 4 bytes, while the normative `N` is 8-byte signed (as C08c's `n64` shows); large values raise an untyped `OverflowError`. |
| EC15-9 invoke without reservation | **low / patch after loopback** — reproduced: `EffectReservation().invoke(None, 0, -1, True)` executes the effect. |
| EC15-10 filter input version | **low / patch after loopback** — `catalog_filter` never bounds the accepted-effective input version, so 0 or >1024 becomes `Filtered`. |
| EC15-11 selector row order | **medium / patch after loopback** — the model sorts Python tuples, while C3 sorts by complete encoded `U`/`I` bytes; the orders differ for unequal string lengths, so signer and verifier disagree. |
| EC15-12 legacy variant entry framing | **medium / patch after loopback** — the entry hash concatenates body/core/side/link without framing, so boundary-shifted variants collide. C4 uses separate B32 tags. |
| EC15-13 closed handoff reopened | **medium / patch after loopback** — `extend` checks only `all_entries`, so a closed handoff can return to the open list without a new opening source. |
| EC15-14 attach to expired object | **medium / patch after loopback** — `attach` never checks `active`, so obligations join an expired fence. |
| EC15-15 membership revision regression | **low / patch after loopback** — `Broker.change` accepts a lower revision and reuses the fixed fence nonce. |
| EC15-16 replay of Rejected/TimedOut | **false / reject** — no runtime path writes `TimedOut`, and replaying a domain `Rejected` command is the intended replay feature, not a publication duplicate; the gate correctly targets committed `PublishFailed`. |
| EC15-17 `verify` with absent proof | **low / patch after loopback** — `PreSendAdmission.verify(member, None, …)` raises `TypeError` instead of `Hold`. |
| EC15-18 present zero flips to null | **medium / patch after loopback** — reproduced: `DrainLedger.status(0, 'head')` then `status(None, 'absent')` returns `0` then `None`, changing public `DrainAttemptCount`. |
| EC15-19 exhausted maximum bounds | **low / patch after loopback** — reproduced: `RetryExhausted(…, 0).status(0, 'Rejected01', True)` projects the hold with zero attempts. |
| EC15-20 alias count | **low / patch after loopback** — reproduced: 130 aliases are stored for one handle despite the 1..128 tag-`07` bound. |
| EC15-21 silent re-initialize | **low / patch after loopback** — `CanonicalFence.initialize` with a different proof silently succeeds without recording it. |
| EC15-22 closed duty reattached | **medium / patch after loopback** — `close` keeps the attachment, so an identical `attach` replay re-opens a closed duty without new opening proof. |
| EC15-23 effect readback not bound to commit | **medium / patch after loopback** — `effect_hash` checks tag `11` but never compares readback tags `04`/`05`/`0f`/`10` with commit tags `02`/`04`/`05`/`06`, or tag `06` with the expected key, as C3 requires. The multiple-routes matrix evidence therefore passes a cross-route or stale readback. |
| EC15-24 accepted log ID reuse | **medium / patch after loopback** — `AcceptedDeliveryIndex` detects conflicts only on the reverse key, so two obligations can share one log key; C3 requires conflict at either key. |
| EC15-25 proposal branch framing | **low / patch after loopback** — `reserve` concatenates unframed `scope`/`head` without checking 32-byte length. |
| EC15-26 C11f rejects present zero | **medium / patch after loopback** — C5 allows present count `0` with absent latest row, but C11f requires both optional fields to be present together and count ≥1. The pass-14 fix overcorrected. |
| EC15-27 empty terminal Evidence | **medium / patch after loopback** — `terminal_hash` parses the count but accepts zero items, although each role's fixed order begins with required records (for example the drain roster descriptor). |
| EC15-28 integrity checks after commit | **medium / patch after loopback (same root as VG15-1)** — reproduced; the fenced block also has no `set -e`, so a failing step does not stop the sequence. |
| EC15-29 tracker/record status | **low / reject (same root as BH15-6)** — workflow bookkeeping. |
| EC15-30 exact-bounds claim | **medium / patch after loopback (members EC15-1/11/26)** — the three contradictions are real and are grouped with those rows. |
| EC15-31 multiple-routes evidence claim | **medium / patch after loopback (same root as EC15-23)** — see EC15-23. |

Review pass 15 routing: BH15-4 is an `intent_gap`; it takes precedence and loops back to the human. BH15-9a/11/12/13 form four `bad_spec` contract roots: canonical destination identity, held-delivery redelivery exhaustion, aggregate publication-retention ceilings and held-command discoverability. The integrity-script, harness, label and model/prose guard patches remain required after any rederivation. BH15-14/15/16 are routed to defer as not this story's changes, and VG15-2 carries VG14-4. BH15-2/3/5/6/9b/9c/17 and EC15-16/29 are rejected. The review counter advances from 2 to 3. The candidate is not reverted pending the owner's resolution, because the choices below differ in whether its content survives.

Review pass 16, focused loop under the owner routing bar, 2026-09-29. All three layers reviewed the complete 686,055-byte `e29b44a2..` working-tree diff (Blind Hunter floor 10). The parent independently re-ran both candidate §Verification blocks on the working tree and on a scratch clone with the edits committed (42 families; 79 mutations each rejected in its owning family; integrity success line; exit 0), and recomputed the `hxdst1-4b06bdae…` known answer with `sha256sum`. Each finding below was classified before grouping under the frozen bar: fix only an ungrounded rule, a boundary with a non-deterministic outcome or overstated verification; defer other refinements to Story 6.5 integration. Verification-gap findings are accepted as preverified.

| Finding | Verdict, evidence, route |
| --- | --- |
| VG16-1 `bind_retry` after unresolved Unknown | **medium / patch** — preverified: the EC15-6 rewrite at candidate `:681` has no vector or mutation; removing it still passes and binds `send-2` after an Unknown. The loop's own task requires a mutation for each new guard. |
| VG16-2 C03 quarantine after commit | **low / patch** — preverified: `:1130` is never reached; with it removed, a committed route becomes `Quarantined` and is acknowledged as poison, while the family claims exclusive terminal decisions. |
| VG16-3 C08g propose without proof root or fence | **medium / patch** — preverified: `:2283` is never reached; with it removed, a proof-less, fence-less proposal closes to public `PublishFailed`. |
| VG16-O1 integrity script breaks when main moves | **medium / patch (root P9)** — verified: `git diff --name-only BASELINE` includes every later commit, so any later path outside `STORY \| OWNER_AUTOMATION` fails it. The task mandated this design; the defect is that the candidate presents it without stating its point-in-time scope. |
| VG16-O2 156 of 371 raise sites survive removal | **medium / defer (root D13)** — upper bound, some redundant; a systemic kill sweep over pre-existing guards, related to VG15-2. |
| EC16-1 exact pin charge above reservation | **medium / intent_gap (root B1)** — verified: "conservative planned size" (candidate `:59`) is defined nowhere. 6.5a A8's preflight reserves first-outcome records, not the C1 global pin, whose renderings and header images are CAS-pinned only before send (`:51`). Implementations cannot agree when the admission hold fires, the state BH15-12 was meant to remove. |
| EC16-2 mixed-kind shared object account | **medium / patch (root P4)** — reproduced: after `charge(b'tenant-a', b'object:x', …)`, `charge(b'scope:iso', b'object:x', …)` raises `Conflict`, although C3/C4 permit an addressed and an unidentified duty on one canonical object and the prose says "charged once" without naming the account. |
| EC16-3 unidentified scopes fill the deployment ceiling | **medium / defer (root D1)** — real design refinement; the outcome is a deterministic hold. |
| EC16-4 overhead `o` unbounded in C01d | **low / defer (root D3)** — reproduced (`o` = 2 GiB accepted); the prose bound is not exact either. |
| EC16-5 `tag_12` discriminator guard untested | **low / patch (root P5)** — verified: the `b'\x02' + config` vector also fails the prefix check, so removing the new guard at `:469` still passes. |
| EC16-6 reference address not decoded as `U` | **low / defer (root D5)** — the UTF-8 half is real (draft §4 `U` is strict UTF-8); the 1,024-byte half is false because §4 `U` has no general cap. The config bytes are still hash-verified. |
| EC16-7 configuration content vs component/topic | **low / defer (root D6)** — the derivation is deterministic; whether configuration content must agree with tags `0a`/`0b` is an outbox-admission refinement. |
| EC16-8 accepted-scope check is format-only | **medium / patch (root P8)** — verified: `accepted_scope_fields` (`:1284`) only matches `hxdst1-[0-9a-f]{64}`, so a well-formed foreign ID enters both keys; the prose requires recomputation, and this is the exact known-bad state the loop claims to avoid. |
| EC16-9 other illegal header-value bytes | **medium / defer (root D7)** — real; pass-15 scoped EC15-5 to CR/LF/NUL. |
| EC16-10 header-name charset narrower than tchar | **low / defer (root D8)** — pre-existing model restriction. |
| EC16-11 Structured optional `time`/`subject` rejected | **medium / defer (root D9)** — verified against draft §7 renderer rules; pre-existing C02c model deviation. |
| EC16-12 Binary `ce-time`/`ce-subject` unchecked | **medium / defer (root D9)** — pre-existing C02c model deviation; the prose rule is deterministic. |
| EC16-13 Binary requires `ce-datacontenttype` | **medium / defer (root D9)** — verified: draft §7 carries event content type as outer `Content-Type` in Binary; pre-existing model deviation. |
| EC16-14 commit tags not bound to readback | **medium / defer (root D10)** — commit tag `08` authority and tag `03` route-decision key hash (formula unpinned) are not compared; the suggested UTC comparison is false because commit and readback times differ by design. The explicit prose comparison list matches the model. |
| EC16-15 replayed Rejected01 consumes an attempt | **medium / defer (root D11)** — `ParentMemberChain.observe` (pre-existing) has no observation identity. |
| EC16-16 C11f count above 2^31−1 | **low / defer (root D12)** — unreachable under the signed attempt maximum; direct bound missing. |
| EC16-17 guards never exercised | **medium / split** — the new-loop members join root P5 (patch); the pre-existing `:412/:587/:593-595/:1606/:2097` members join root D13 (defer). |
| EC16-18 harness has no timeout | **low / defer (root D14)** — no current mutation hangs. |
| EC16-19 allowlisted paths exempt from content checks | **low / defer (root D15)** — real; pinning blob SHAs would break at closure bookkeeping. |
| EC16-20 untracked files invisible | **low / defer (root D16)** — `git diff BASELINE` ignores untracked files; the AC already requires a clean committed tree. |
| EC16-21 `references/` dropped from protected set | **low / defer (root D15)** — only the four allowlisted gitlinks are exempt; other gitlinks still fail the path check. |
| EC16-22 `Retryable=false` claim vs shipped doc | **medium / patch (root P1)** — verified: `CommandStatusRecord.cs:19` defines `false` as "terminal, no further automatic attempt"; the handoff's "never signals command terminality" contradicts source. |
| EC16-23 "same answer before and after commit" | **medium / patch (root P9)** — same root as VG16-O1. |
| EC16-24 no mutation for new guards | **medium / patch (root P5)** — verified: about 20 guard lines added or changed by this loop have no mutation targeting them (for example `:469`, `:532`, `:540`, `:681`, `:2140`, `:2538`), against the loop task "Add a mutation for each new guard". |
| EC16-25 plan-time `destinationId` source | **low / patch (root P7)** — verified: C5's retry plan precedes the outbox intent, yet C1 derives the ID only from the read-back intent; the plan-time source is ungrounded. |
| BH16-1 `Retryable=false` behavior change | **medium / patch (root P1)** — same root as EC16-22; today's exhausted record is `PublishFailed` with `Retryable=false` (`AggregateActor.cs:2912`). |
| BH16-2 today's `PublishFailed` writers omitted | **medium / defer (root D17)** — verified at `AggregateActor.cs:1721` (recoverable, drain armed) and `:2912` (exhausted); pre-existing inventory/handoff gap for integration. |
| BH16-3 conversion rule vs Structured `ce-*` rule | **medium / patch (root P2)** — verified: `:51` allows only "mode rendering and mode-specific Content-Type" while `:81` allows the "mode-specific complete header image"; after EC15-4 every conversion must drop the Binary `ce-*` headers. |
| BH16-4 C01b Binary minimum header set | **low / defer (root D18)** — the abstract length model omits Binary `ce-*` core headers; size bounds are unaffected. |
| BH16-5 6,123-byte bound vs largest legal attestation | **medium / patch (root P3)** — verified by arithmetic: the purpose-02 claim frames to 5,288 bytes at 1,024-byte identifiers, so the attestation is 5,385 bytes plus key ID; no key-ID bound exists, so any key ID over 738 bytes is unsendable in both modes, contrary to C1's "never meets an attestation that one mode cannot carry". |
| BH16-6 infeasible C01d object sizes | **low / defer (root D4)** — 600 MiB pin and 300 MiB side record exceed C1/C4 maxima; the ceiling arithmetic is unaffected. |
| BH16-7 shared-object account | **medium / patch (root P4)** — same root as EC16-2. |
| BH16-8 planned size, conversion and early release | **medium / intent_gap (root B1)** — same root as EC16-1; also "the unused part is released" reads against the no-early-release refund rule. |
| BH16-9 one backend descriptor, four stores | **low / defer (root D2)** — the counter's home is unnamed; per-object charges stay deterministic. |
| BH16-10 full counter blocks poison containment | **medium / defer (root D1)** — same root as EC16-3. |
| BH16-11 destination-ID models check format only | **medium / patch (root P8)** — same root as EC16-8. |
| BH16-12 known-answer config names other topic | **low / defer (root D6)** — same root as EC16-7. |
| BH16-13 integrity script validity and allowlist | **medium / split** — durability joins root P9; allowlist content joins D15; untracked files join D16; the "owner" ledger label is **false**, because those entries record the owner's 2026-09-29 routing decision. |
| BH16-14 frozen digest sealed by the editing loop | **false / reject** — this loop's diff leaves the frozen block byte-identical to committed `801f3e52`, the owner-approved state; the digest pins that block. |
| BH16-15 EC15-17/25 deferred beyond the owner decision | **low / patch (root P10; carried EC15-17 and EC15-25)** — verified still present: `PreSendAdmission.verify(member, None, …)` raises an untyped error, and `reserve` concatenates unframed, unchecked scope/head. The frozen decision says "correct every model/prose contradiction"; both carried rows keep their pass-15 `patch` route. |
| BH16-16 execution-record inconsistencies | **low / reject** — the fix edits this build's own spec. |
| BH16-17 BH6-1 ledger entry still open | **low / reject** — story-closure bookkeeping, as BH15-9b. |
| BH16-18 CR/LF/NUL carrier final disposition | **medium / defer (root D19)** — the quarantine path for a `DeliveryPinConflict` carrier is unstated while BH15-11 is deferred. |

Review pass 16 routing: root B1 (EC16-1/BH16-8, publication-pin reservation sizing) is acceptance-breaking but has two viable fixes that the spec does not choose between, and the frozen decision closes the story after this review. That conflict is an `intent_gap` for the owner. Patch roots P1–P10 stay required, and roots D1–D19 are deferred to Story 6.5 integration under the bar. BH16-14/16/17 are rejected. The candidate is not reverted pending the owner's resolution.

Owner resolution, 2026-09-29: B1 is fixed by charging each global pin at its exact size at the pin CAS before any send, dropping the admission-time planned-size reservation; a full counter holds before send with events stored and status nonterminal. With B1 now a patch, no `intent_gap` or `bad_spec` root remains, so no loopback occurs and the counter stays at 3. Patches P1–P10 and B1 are applied, both candidate verification blocks are re-run, D1–D19 are appended to `deferred-work.md`, and the story closes without another review pass, as the frozen decision requires.

Review pass 18, 2026-09-29, `/bmad-build 6.5c` resume after the pass-17 patch round. All three layers reviewed only that round's 121,085-byte working-tree diff against HEAD `59ac4a8e`, not the 767 KB `e29b44a2..` story diff; this follows pass 17's owner-set patch-round scope (Blind Hunter floor 10). Before review, the parent independently re-ran both candidate §Verification blocks on the working tree: 42 families, 152 mutations each rejected in its owning family, integrity success line, exit 0. It also confirmed the gitlink/ledger commit labels, the D17 writer quote and `docs/operations/drain-failure-reason-codes.md:27` against source. Each finding below was classified before grouping under the frozen bar. Verification-gap findings are accepted as preverified, and the parent reproduced every claimed survivor by single-line mutation (42 families, exit 0). Rows marked *carried* repeat a pass-17 `Rejected` entry.

| Finding | Verdict, evidence, route |
| --- | --- |
| VG18-1 C03e component/topic tested only together | **medium / patch (root P1)** — preverified and reproduced: `scope[2] != intent[0]` and `scope[3] != intent[1]` each survive, because `foreign_own_id` and `mixed_scope` change both tags. A caller-chosen topic under the pinned component and ID again forks the log/index keys, the state P8 removed. |
| VG18-2 A8 "every pin" tested with one member | **medium / patch (root P2)** — preverified and reproduced: `any(`→`all(` survives; under it a partial set `('held', 'still-missing')` forms `RevisionZero`, contradicting C1 `:63` and 6.5a A8. |
| VG18-3 pin owner key never varied | **medium / patch (root P3)** — preverified and reproduced: a constant `b'pin:'` owner survives, so a second equal-size pin charges 0 bytes (already-charged). |
| VG18-4 pin charge expected from its own `pin_size` | **medium / patch (root P4)** — preverified and reproduced: `pin_size` returning `1` survives; the filler, both expected totals and the `+ 4096` mutation all derive from the stand-in, so "exact length plus `o`" regenerates its own answer. |
| VG18-O1 sweep claim | **low / reject (same as BH18-5)** — the fix edits this build's spec; the survivors are fixed in P1–P4. |
| BH18-1 component/topic single field | **medium / patch (root P1)** — same defect as VG18-1. |
| BH18-2 single-member A8 vector | **medium / patch (root P2)** — same defect as VG18-2. The sub-claim that the helper's mutations "add nothing" is **false**: the helper is this family's encoding of 6.5a A8 `:207`/`:209`, like every other model family. |
| BH18-3 pin size, account and owner unverified | **medium / patch (roots P3, P4)** — reproduced: a hard-coded `b'tenant-capacity'` account also survives, since only one account and one MessageId are ever charged. The tenant = deployment ceiling sub-claim is **low**: C01d's known answer already covers a deployment-full hold, and `a8_first_outcome` depends only on pin presence, not on which level fired. |
| BH18-4 replay early return unkilled | **false / reject** — C01d `charge` resolves an existing owner to `already-charged` before any ceiling check, so without the early return a replay still charges nothing and stores the identical candidate; there is no bad outcome. |
| BH18-5 pass-17 sweep claim overstated | **low / reject** — true that the `or`-operand sweep cannot see slices, quantifiers, call arguments or helpers, but the fix edits this build's spec; the underlying survivors are P1–P4. |
| BH18-6 P2 list omits `ce-datacontenttype` | **false / reject** — draft §7 and C1 carry the Binary content type in the outer `Content-Type`, so the enumerated list matches the prose contract; the model's `ce-datacontenttype` is the pre-existing D9 renderer deviation (EC16-13). |
| BH18-7 capacity `CommandOutcomeHold` has no wire form or reason | **medium / defer (root D2)** — real: the owner-chosen projection is indistinguishable from evidence-corruption holds, and `CommandOutcomeHold`'s wire form is the still-open 6.5a "six new typed outcomes" ledger entry. The outcome is deterministic, so it is outside the bar. |
| BH18-8 no resume trigger; drain attempts | **medium / defer (root D1)** — the trigger is unnamed (liveness, as the deferred BH15-11). The sub-claim that retries can reach `PublicationRetryExhaustedHold` is **false**: exhaustion needs class-01 `Rejected01` receipts at the signed maximum, and a held pin CAS sends nothing. |
| BH18-9 pre-pin drift during a long hold | **medium / defer (root D1)** — deterministic downstream: after the pin, C2's first-send membership rule gives `ContinueSamePin` or `FirstSendMembershipChangedHold`, and an expired claim or lost key holds send. Whether to re-render instead is a refinement. |
| BH18-10 fairness, starvation, unbounded held commands | **medium / defer (root D1)** — each CAS outcome is deterministic; the owner decision accepts no admission backpressure. |
| BH18-11 "reuses B6" and 6.5a `:197` | **low / reject** — "reuses" names the ceiling/counter/refund structure, and the same paragraph states the charge point. 6.5a `:197`'s capacity sentence governs no-op evidence retention, which level one still reserves before Prepared. |
| BH18-12 post-commit hold missing from compatibility changes | **medium / defer (root D2)** — the reply shape is A8's existing outcome, whose public compatibility belongs to 6.5a/AD-13; the new cause needs disclosure at the Story 6.6 gate. |
| BH18-13 BH15-13 inventory omits capacity-held commands | **low / defer (root D2)** — real; the existing entry is not modified, and D2 carries it. |
| BH18-14 BH6-1 resolved without related open items | **low / reject** — the resolution names the candidate's C1; the related entries remain open on their own. |
| BH18-15 ledger checker cited as verification | **low / reject** — the fix edits this build's spec; the parent verified both status flips directly in the diff. |
| BH18-16 D17 correction not in the handoff | **low / reject** — the open D17 action is exactly to inventory today's `PublishFailed` writers in the handoff, and its evidence now quotes the no-reminder case. |
| BH18-17 C6 item 8 wording; C7 claim | **false / reject** — C6 item 8's "no pin" is scoped by "At a pin CAS", and C1 gives the member-level detail. The C7 half edits this build's spec. |
| BH18-18 integrity labels name uncommitted work | **low / reject** — comments only; a commit hash cannot exist before the commit, and behavior is unchanged. |
| EC18-1 Pin charges its constructor account | **low / patch (root P3)** — each model `Pin` serves one account, and C1 `:58` makes the account the authenticated tenant; the unverified attribution is the same defect as BH18-3's surviving hard-coded account. |
| EC18-2 second store gets already-charged | **low / reject** — unreachable: the global MessageId pin is one CAS keyspace, and no model or deployment shares a counter across two pin stores. |
| EC18-3 refunded owner still pinned | **false / reject** — a refund needs authenticated closure proving no future same-MessageId comparison can arise (C1), so no replay can follow it. |
| EC18-4 untyped `mid` raises `AttributeError` | **low / reject** — a loud failure on an input no caller supplies. |
| EC18-5 A8 checks presence, not pin-hash equality | **low / reject** — `Pin.create` conflicts on changed bytes for one MessageId, so presence implies the pinned bytes; hash equality is 6.5a A8's own rule. |
| EC18-6 tenant/domain/subscription/partition unpinned | **low / reject** — tenant and domain are the signed `hx-tenant-id`/`hx-domain` values authenticated upstream (pass-17 BH13/EC12); subscription and partition are the physical delivery identity, not intent fields. |
| EC18-7 Unknown attempt after acceptance | *carried* pass-17 EC3 — **low / reject**: it records a send that happened, and resolving it later conflicts. |
| EC18-8 `bool` accepted as `int` | *carried* pass-17 EC13/EC14 — **low / reject**: pre-existing, unreachable typed input. |
| EC18-9 `policy_position` untyped | **low / reject** — same class as pass-17 EC13/EC14; signed policy positions decode as integers. |
| EC18-10 no durable re-attempt trigger | **medium / defer (root D1)** — same as BH18-8. |
| EC18-11 resumed pin after claim, membership or key drift | **medium / defer (root D1)** — same as BH18-9. |
| EC18-12 partial pins starve each other | **medium / defer (root D1)** — same as BH18-10. |
| EC18-13 no reason code distinguishes the capacity hold | **medium / defer (root D2)** — same as BH18-7. |
| EC18-14 held rejection-event pin hides the domain rejection | **medium / defer (root D2)** — deterministic under the owner's rule (any missing member pin → `CommandOutcomeHold`), but the reply hides a pinned rejection until capacity frees. |
| EC18-15 failed counter reconciliation untyped | **false / reject** — an ambiguous deletion keeps its charge, and B6's no-fence hold applies by import (pass-17 P5 refuted part). |
| EC18-16 candidate calls BH6-1 "open" | **low / reject** — "resolves the open … item" names the item the section resolves, which matches its resolved ledger status. |
| EC18-17 fifth dead operand | **low / reject** — true: `receipt == 'Unknown'` in the Unknown-resolution `Conflict` guard, absent at `801f3e52`, is pre-empted by `receipt in history`; harmless, and the count correction edits this build's spec. |

Review pass 18 routing: no `intent_gap` or `bad_spec` root, so no loopback and the counter stays at 3. Patch roots P1–P4 (single-field C03e vectors; a partial-set A8 vector; per-MessageId and per-account charge vectors; a fixed-literal pin size and charge, each with its killing mutations) fix this round's overstated verification. They go to the implementation subagent. D1 (capacity-held pin CAS resume protocol) and D2 (capacity `CommandOutcomeHold` projection) are appended to `deferred-work.md` for Story 6.5 integration.

Review pass 20, 2026-09-29, `/bmad-build 6.5c` resume after the pass-19 reopen. The owner chose this scope: all three layers reviewed only the pass-19 patch round, the 45,787-byte working-tree diff against HEAD `cc79c03a` with the automation's `references/Hexalith.FrontComposer` gitlink excluded, not the `e29b44a2..` story diff (Blind Hunter floor 7). Before review, the parent independently re-ran both candidate §Verification blocks on the working tree: 42 families, 166 mutations each rejected in its owning family, integrity success line, exit 0. It confirmed the baseline drain-completion writer (`Retryable: false` on `Completed`/`Rejected`, `AggregateActor.cs:2648` at `e29b44a2`) and that every baseline `Retryable`/`RecoveryReasonCode` writer targets `Completed`, `Rejected` or `PublishFailed`. After review it confirmed that `origin/main` is one commit ahead at `771269ae` and reproduced the `[:2]`, `[-2:]` and `max(pin_size(candidate), 1645)` survivors by single-line mutation (42 families, exit 0). Each finding below was classified before grouping, under the frozen bar. Verification-gap findings are accepted as preverified. Rows marked *carried* repeat an earlier pass's verdict.

| Finding | Verdict, evidence, route |
| --- | --- |
| VG20-1 A8 partial set survives a prefix quantifier | **medium / patch (root P1)**: preverified and reproduced. `expected_members[:2]` and `[:3]` survive, because no vector has a missing member at index 2 or later, so the "every member pinned" rule is verified only for sets of up to three members. |
| VG20-2 integrity script exempts 42 named other-owner paths from any content check | **medium / patch (root P3)**: preverified. An edit to `AggregateActor.cs`, a named test or a named guide passes the script, and the `OTHER_OWNER_RUNTIME` `:(exclude)` pathspecs remove the only runtime-unchanged guard for 36 files. |
| VG20-O1 D15 scope omits the widened exemption | **low / patch (root P3)**: real (D15 names the ledger, sprint row, planning documents and four gitlinks), and the same exemption produced it. Once P3 gives the named paths a content check, no D15 widening is needed. |
| BH20-1 status flip vs the pass-19 note | **low / reject**: the `in-review` frontmatter is this review step's own flip, the fix would edit this build's spec, and closure syncs the sprint row. |
| BH20-2 re-pinned allowlist already stale | **medium / patch (root P4)**: verified. `origin/main` `771269ae` (another owner's trusted-effects docs) changes `deploy/README.md`, `docs/guides/configuration-reference.md` and `docs/guides/trusted-effects.md`, none of them named, so the script fails once this round is committed on `origin/main`. The sub-claim about the note's "match `origin/main`" wording would edit this build's spec (reject). |
| BH20-3 guard behavior changed beyond "comments only" | **medium / patch (root P3)**: same defect as VG20-2. The re-pin itself needs no owner decision, because §Verification prescribes one whenever other owners' commits enter the range. The loosening is what P3 fixes. |
| BH20-4 open-ended labels; dirty gitlink unmentioned | **low / reject**: comments only, and a hash cannot exist before its commit (carried reasoning from pass-18 BH18-18). The FrontComposer path is already named, and its uncommitted bump belongs to automation, outside this story. |
| BH20-5 amendment covers too few fields | **false / reject**: C5 `:297` projects the *original* `RejectionEventType`, `TimeoutDuration` and other nullable values of the committed `EventsStored` record. The shipped `EventsStored` writer (`WriteAdvisoryStatusAsync(command, CommandStatus.EventsStored)`, all optional arguments null) leaves them null, so the hold newly fills only `Retryable` and `RecoveryReasonCode`, exactly what the amendment names. |
| BH20-6 two more shipped surfaces | **medium / patch (root P5)** for the `CommandStatusController` OpenAPI remarks: verified. The remarks list "**PublishFailed**: Event publication failed after retry exhaustion" as terminal, which the hold contradicts, so a three-surface Story 6.6 gate would ship that text unamended. **False** for `DrainReasonCodes`: it is an `internal static class`, not a shipped surface, and the guide's table is the public enumeration the handoff already amends. |
| BH20-7 open contract-break ledger entry lists two surfaces | **low / patch (root P6)**: verified at `deferred-work.md:5134` (pass-17 AA2 cites only `CommandStatusRecord.cs:19` and the guide). The fix appends a direct addendum, as pass 19 did for D17. |
| BH20-8 `AggregateActor.cs` line drift after the rebase | **low / reject**: the candidate cites no `AggregateActor.cs` line. The drifted citations are in this build's spec and in committed ledger entries written before the external rebase, and each names its writer by symbol or quoted code. |
| BH20-9 kind/namespace mutations killed only by a literal row; ignored `charge()` result | **low / reject**: the owners-row assertion is exactly what pass-19 item 2 required. A cross-kind alias needs a combined kind+namespace mutation. The ignored `'already-charged'` result is *carried* pass-18 EC18-2 (no two pin stores share a counter). |
| BH20-10 size vector grows only the attestation; no deployment total | **medium / patch (root P2)**: the model's `Pin.create` does not validate attestation bytes, so the vector is valid model input. But size varies only upward, which lets a floor charge survive (EC20-2), and `capacity.total` is not asserted after `other-held`/`held-3`. The hold boundary at the new size is a refinement outside the bar. |
| BH20-11 overstated verification claims in the pass-19 note | **low / reject**: both claims live in this build's spec. The first-member-only mutation does die in C02e, at the pass-18 `('held', 'still-missing')` vector (parent-verified). |
| BH20-12 compatibility decision deferred to Story 6.6 | *carried* pass-17 AA2: **defer**, already open at `deferred-work.md:5134` ("Settle … at AD-13 approval or the Story 6.6 compatibility gate"). Not deferred again. |
| EC20-1 A8 missing first/last member of a 3+ set | **medium / patch (root P1)**: same defect as VG20-1; `[-2:]` also survives (reproduced). |
| EC20-2 floor charge survives | **medium / patch (root P2)**: reproduced. `max(pin_size(candidate), 1645)` passes all 42 families, because no charged pin is smaller than 1,645 bytes. |
| EC20-3 second `Pin` store pins a divergent duplicate | *carried* pass-18 EC18-2 / pass-19 AA19-1: **low / reject**, unreachable. The global MessageId pin is one CAS keyspace. |
| EC20-4 refunded pin owner replayed | *carried* pass-18 EC18-3: **false / reject**. A refund needs authenticated closure proving that no future same-MessageId comparison can arise. |
| EC20-5 duplicate expected MessageIds form revision zero | **false / reject**: one MessageId denotes one global pin (C1 keys it by exact MessageId, and `Pin.create` conflicts on different bytes), so a repeated pinned member is truthfully pinned. |
| EC20-6 named runtime/test/guide paths exempt forever | **medium / patch (root P3)**: same defect as VG20-2. |
| EC20-7 frontmatter vs note status | **low / reject**: same as BH20-1. |
| EC20-8 fails at `origin/main` `771269ae` | **medium / patch (root P4)**: same defect as BH20-2. |

Review pass 20 routing: no `intent_gap` or `bad_spec` root, so no loopback, and the counter stays at 3. Patch roots go to the implementation subagent:
- P1: size and position loop for the A8 partial set, with `[:2]`/`[-2:]` mutations.
- P2: a smaller, body-varied pin with exact tenant and deployment charges, plus a floor-charge mutation.
- P3: commit attribution for named other-owner paths, replacing the blanket `:(exclude)`.
- P4: name `771269ae`'s three paths.
- P5: the `CommandStatusController` OpenAPI remarks as a fourth public surface.
- P6: a ledger addendum to the pass-17 contract-break entry.

No new defer. BH20-12 is carried.

## Design Notes

No intent gaps or irreversible actions. Footprint: this record, the candidate and its `sprint-status.yaml` entry during implementation. Preserve backlog content until approval.

## Verification

- Run `git diff --check`; validate links and disposition/vector mappings.
- Run embedded checks with `python3`; mutation-check digest/acknowledgement assertions. Models do not prove provider behavior.
- Compare protected-file hashes and changed paths; inspect publisher, subscriber/marker, endpoint and capture tests. Future provider vectors remain unexecuted; runtime builds do not validate documentation.


## Migrated epic acceptance criteria

The proposed pinned publication and delivery bytes, membership/route/effect receipts, complete-route acknowledgement, legacy handoff, poison capture, provider probes, key retention, time-offset digest, compatibility, and rollout vectors are deterministic; no runtime edits or self-approval occur.

## Prior builds


### spec-6-5c-publication-subscription-and-rollout.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-6-5c-publication-subscription-and-rollout.md

## Intent

Specify stable publication and effect bytes, subscriber admission, delivery disposition, and mixed-version rollout as an input to the single Story 6.5 AD-13 artifact. This story changes no runtime behavior.

## Boundaries & Constraints

One committed MessageId retains one pinned publication identity through retry. Every addressed logical route has a durable completed or authenticated filtered result before physical acknowledgement. Poison, unavailable broker/provider evidence, or a failed route never becomes silent success. Existing signed fixture literals and public compatibility remain intact; no independent approval of Story 6.6 is granted.

## Tasks & Acceptance

- [x] Inventory outbox, broker, transport, subscription, marker, effect, dead-letter, and operator-evidence paths in this slice.
- [x] Propose exact publication/delivery codecs and pins, membership and route authority, per-route effect receipts, duplicate and poison handling, legacy JSON-to-binary handoff, and bounded capture/readback.
- [x] Propose reader-first and writer-cutover readiness, provider probes, key retention, mixed fleet rollback, package compatibility, and support-safe diagnostics.
- [x] Resolve `BH37-9`'s historical UTC-ticks versus original-offset wording with one normative delivery-digest rule and a byte-level vector; record its explicit disposition.

**Acceptance Criteria:**

- Given initial publication, redelivery, multi-route subscription, or legacy handoff, when bytes and effects are verified, then the same MessageId preserves exact authenticated evidence, each route has at most one effect, and acknowledgement waits for the complete addressed route set.
- Given changed bytes, membership, keys, broker claims, or a malformed/oversized carrier, when rollout or delivery proceeds, then readiness or admission holds with a typed outcome and no silent acknowledgement or payload disclosure.
- Given Story 6.5 integration, when this work is reviewed, then its section candidate and finding disposition are ready for reconciliation with Stories 6.5a and 6.5b; this child story alone authorizes no runtime work.

## Candidate authority and source inventory

This is a **documentation candidate**, grounded at `e29b44a2d185b01ddafe534672153308285b4444`. “MUST” below means proposed Story 6.6 behavior, not an implemented guarantee. The [single AD-13 draft](../../../../implementation-artifacts/spec-event-versioning-upcasting.md) remains unchanged with its §12 `UNAPPROVED` receipt; Story 6.6 is unauthorized. [6.5a](../../../archive-v6/implementation/spec-6-5a-event-contract-writer-and-migration-evidence.md) A3–A8 and [6.5b](../../../archive-v6/implementation/spec-6-5b-verified-read-replay-and-projection.md) B2/B6/B8 replace narrower draft wording as identified here. The [epic context](../../../archive-v6/implementation/epic-6-context.md) supplies complete-prefix, bounded-cost and compatibility constraints; Epic 8 remains optional.

| Boundary | Current source and test evidence | Required 6.5c seam |
| --- | --- | --- |
| Actor outbox/publication | [AggregateActor](../../../../../src/Hexalith.EventStore.Server/Actors/AggregateActor.cs) saves events then invokes [EventPublisher](../../../../../src/Hexalith.EventStore.Server/Events/EventPublisher.cs), which unprotects/restamps and calls generic DAPR object publication; range recovery retains identity but rebuilds bytes. [Unreadable publisher tests](../../../../../tests/Hexalith.EventStore.Server.Tests/Security/UnreadableProtectedDataBehaviorTests.cs) check readability, not exact pins. | 6.5a A5 same-save outbox/result/sidecar readback, one global MessageId binary pin and broker acceptance receipt. |
| Subscriber, marker, effect | [Processor](../../../../../src/Hexalith.EventStore.Client/Subscriptions/EventStoreDomainEventProcessor.cs) shares a MessageId marker across CLR handlers; [DAPR marker store](../../../../../src/Hexalith.EventStore.Client/Subscriptions/DaprEventStoreDomainEventMarkerStore.cs) reads on acquisition without persisting a lease. [Marker tests](../../../../../tests/Hexalith.EventStore.Client.Tests/Subscriptions/EventStoreDomainEventMarkerStoreTests.cs) and [processor tests](../../../../../tests/Hexalith.EventStore.Client.Tests/Subscriptions/EventStoreDomainEventProcessorTests.cs) document current skips/completion. | Stable logical HandlerRouteId, durable lease, effect key/receipt per route, complete physical route manifest. |
| Ingress | [Domain event endpoint](../../../../../src/Hexalith.EventStore.DomainService/EventStoreDomainEventsEndpointExtensions.cs) binds a DTO and returns 200 for invalid/no-handler skips, as [endpoint tests](../../../../../tests/Hexalith.EventStore.DomainService.Tests/EventStoreDomainEventsEndpointExtensionsTests.cs) expect. | Bounded raw Binary/structured/legacy adapter and verified transport context before DTO/marker/handler. |
| Poison/operator evidence | [Dead-letter parser](../../../../../src/Hexalith.EventStore.Operations/Capture/DeadLetterEnvelopeParser.cs) recognizes legacy JSON; [capture endpoint](../../../../../src/Hexalith.EventStore.Operations/Endpoints/DeadLetterOperationsEndpointExtensions.cs) defaults to 1 MiB and acknowledges oversize/conflict/unretainable; [drain actor](../../../../../src/Hexalith.EventStore.Operations/Actors/DeadLetterDrainActor.cs) saves current bounded item/index. [Capture tests](../../../../../tests/Hexalith.EventStore.Operations.Tests/DeadLetterCaptureBodyTests.cs) assert oversize 200; [actor tests](../../../../../tests/Hexalith.EventStore.Operations.Tests/DeadLetterDrainActorTests.cs) cover current item/index. | AD-31 exact bytes/headers, tenant-scoped encrypted retention and authenticated readback before poison ack. Current tests describe a gap. |
| Public status/deployment | [CommandStatus](../../../../../src/Hexalith.EventStore.Contracts/Commands/CommandStatus.cs) assigns terminal `PublishFailed=6`; [status response](../../../../../src/Hexalith.EventStore/Models/CommandStatusResponse.cs) carries optional retry/recovery fields, and [status controller](../../../../../src/Hexalith.EventStore/Controllers/CommandStatusController.cs) omits `Retry-After` for terminal states, as [status tests](../../../../../tests/Hexalith.EventStore.Server.Tests/Commands/CommandStatusControllerTests.cs) verify. | 6.5a A8 immutable first POST pin, latest status head and the terminality proof below. |

## C1. Exact publication and transport contract

Import draft §4's checked big-endian `U`, `B`, `B32`, `N`, `I`, `T`, `Q`, `O(X)` and `M` codecs, strict UTF-8/JSON, no duplicate names in canonical maps or JSON objects, and preallocation bounds. HTTP header multiplicity follows the explicit retained-image rule below; draft map uniqueness does not discard an admitted non-routing header duplicate. `T` is signed i64 **UTC instant ticks followed by signed i16 original offset minutes** in `[-840,840]`, consistent with DateTimeOffset; `Q` is a UTC instant only. Import draft §7's exact 37-field `HX-EV-DELIVERY-BODY-1\0 || 01 || 0025 || tags 01..25`: tag `09` stored Timestamp is `T`, tag `21` optional CloudEvent time is `O(T)`. The body has no digest, key ID, signature or attestation field. `DeliveryDigest = SHA256("HX-EV-DELIVERY-1\0" || 01 || B(exact body bytes))`. Its fields are: `01` StoredDigest B32, `02` MessageId U, `03..06` tenant/domain/aggregate ID/type U, `07..08` sequence/global position N, `09` T, `0a` correlation U, `0b..0d` causation/user/DomainServiceVersion O(U), `0e` stored EventTypeName U, `0f` stored MetadataVersion I, `10` stored canonical type O(U), `11` stored payload version O(I), `12` stored format U, `13` readable format U, `14` **original readable** payload B, `15` readable extensions O(M), `16` protection state U, `17` protection metadata version I, `18..1a` scheme/key alias/content hint O(U), `1b` flags O(M), `1c..1f` CloudEvent specversion/id/type/source U, `20` subject O(U), `21` time O(T), `22` content type U, `23..24` component/topic U, `25` six routing headers M. Subscriber compares every consumed metadata field, including original offset, to authenticated source and signed claim. Publisher never upcasts; subscriber creates a current purpose-01 view only after source admission. `ReadableExtensions` and protection flags retain absent/null/empty `O(M)` distinctions; first pin copies the stored extension map and replaces only the exact `eventstore.protection` key with canonical provider-returned unprotect metadata. A case-variant-only historical protection key holds for approved mapping and is never silently normalized. Extension limits are 64 entries, 256 UTF-8 bytes/key, 4,096 bytes/value, 256 KiB canonical map and 512 KiB complete encoded event metadata. Preflight retained history; valid old data beyond a new capability cap holds readiness, while authenticated permanent schema/metadata violation is poison only after AD-31 capture.

At actor commit, 6.5a A5 **codec-02** intent/receipt and member root bind exact immutable event, encoding/digest sidecars, outbox and **domain/append result payload hash**, including rejection events. The draft §7 outbox intent `HX-EV-OUTBOX-INTENT-1\0 || 01 || 0012` stages exact source URI, component/topic, routing map/policy, destination configuration digest/bytes or immutable reference, optional subject/time `O(T)` and stored-form core derivation in the same save. Its tag `12` is one `B` containing `00 || inline configuration` or `01 || complete immutable configuration-reference record`, with no nested second `B`; readback resolves and hashes the exact configuration. Mutable publisher options never fill absent intent. An old outbox without authenticated intended-route evidence holds for separately approved migration. Derive the first pin only from authenticated original source/readability and that read-back intent, after A5 complete generation readback and globally Committed batch root. Same-ID append retry compares the **entire** original batch/result/fingerprint; a member proof grants only one already committed member's publication/effect check.

**Canonical destination ID.** This resolves the open 6.5a BH6-1 ledger item in `deferred-work.md` ("Define the exact publication destination-ID derivation during Story 6.5/6.5c integration"). A8's `U destinationId` is exactly `"hxdst1-" || lowercase-hex(SHA256("HX-EV-DESTINATION-ID-1\0" || 01 || U component || U topic || B32 DestinationConfigurationHash))`: 71 ASCII bytes, encoded as `00000047` plus those bytes wherever a `U destinationId` or `U destination ID` appears. `component` and `topic` are the authenticated read-back outbox intent tags `0a` and `0b`, byte-for-byte, each 1..1,024 bytes of strict UTF-8 with no case folding, trimming or Unicode normalization. `DestinationConfigurationHash` is intent tag `0e`, used only after tag `12` resolves to exact configuration bytes whose SHA-256 equals tag `0e`; for the reference variant `01`, the resolved bytes must also match the reference record's own content hash. The storage variant is not identity, so equal resolved bytes give one ID. A missing or unresolved configuration, a length or UTF-8 violation, or any hash mismatch holds before pin, send or evidence write. The ID is derived, never chosen: display names, current or retry configuration, provider aliases and broker-assigned names cannot supply it. Every destination-ID field in this candidate carries exactly this value: A8 `ExpectedEntries`, the C2 parent-member row and head, the C3 accepted-delivery log and reverse index **and both of their keys**, and the C5 retry-plan, policy, pre-send, rule, partition-manifest, no-attempt and nonadmissibility records and terminal-row `destinationIdHash` inputs. A verifier recomputes it from the pinned outbox intent; any other bytes are a conflict that holds the record or status that carries them. Before the intent is committed, the admission owner derives the ID for the C5 retry plan and policy from the exact component, topic, tag-`12` and tag-`0e` values it will write into that intent; post-commit readback recomputation must reproduce it, or it conflicts. Known answers (C01c): configuration bytes `{"component":"pubsub","mode":"Binary","topic":"orders","version":1}` (SHA-256 `127208325ff55766b0a9b98a0c8bda6bf499bb5f4e8f15add0e1eb454272c2d2`) with component `pubsub` and topic `orders` give `hxdst1-4b06bdae283a395dcd542ab0c6328ea9403a7914589bc077fb9ca79ec6f0bd63` in both the inline and reference forms. The same configuration under the delimiter-shifted pairs `pubsub.orders`/`events` and `pubsub`/`orders.events` gives `hxdst1-5b1a8f0661e8f66202017982d87a9d73b42b4373c73da7db7951859f866dd1b6` and `hxdst1-f2e0c543f5186d36a46ba2855930203bb3ce9d0eb163094023806f9a454aa169`. Changing only `"version":1` to `"version":2` gives `hxdst1-991eef72e86e51e04f4a233ea44ac7297516469b085d0ec150c7fabf41caa16b`.

The exact global MessageId CAS pin contains decoded body, purpose-02 `HX-EV-ATTEST-1\0 || 01 || 0003` claim/key ID/64-byte P1363 signature, DeliveryDigest, StoredDigest, scope, old approved RegistryFingerprint, signed claim tag-`0a` issuance UTC, routing intent hash, renderer version, the exact accepted membership claim hash/revision, precomputed exact request and predicted accepted outbound bytes, C2 complete ordered request and predicted accepted transport-header images, and their equal six-header signed projection for each authorized mode pair, and exact hashes of the retained body, attestation, mode renderings and complete header images. Key is the **exact MessageId**, never `(MessageId,digest)`; changed body, header, destination, scope or same-mode rendering conflicts. Before any send, the publisher deterministically renders and CAS-pins **both** exact request and predicted accepted body/header images from the immutable destination configuration, accepted membership revision, proposed accepted mode, renderer version and signed routing intent. The broker must attest that its complete accepted image will equal this prediction; no post-acceptance result may choose new bytes for the global pin. An unpredicted broker-added, reordered or normalized header holds before acceptance, while an authorized Binary-to-Structured conversion may change only its predicted mode rendering and its mode-specific complete header image: `Content-Type` and every Binary `ce-*` header (the required `ce-specversion`, `ce-id`, `ce-source` and `ce-type`, the optional `ce-subject` and `ce-time` when present, and `ce-hyevattestation`), all of which the Structured image must omit. The two complete images are independently pinned and compared; decoded body, attestation and all six signed routing headers remain equal. A provider unable to inspect and compare the complete predicted image in its atomic accept path cannot advertise publication readiness. First-pin recovery requires durable no-prior-send proof; ambiguous prior send holds. Pin capacity is charged before send under the publication-retention ceilings below (`PublicationPinCapacityHold`). Its signed historic obligation remains through queue, broker retry, quarantine, rollback and late-delivery obligations. A hash-only tombstone cannot perform C2's required full-byte duplicate comparison. Full pin body, attestation, original/accepted renderings, complete ordered header images, signing evidence and source remain available byte-for-byte throughout every possible late duplicate, retry, route, rollback and incident obligation. Only after authenticated closure proves no future same-MessageId comparison can arise may a CAS tombstone replace these bytes; alternatively a tombstone may name one independently authenticated immutable full-byte comparison source, with exact authority/key/generation/ETag, source bytes and no-expiry obligation read back for the whole enforceable redelivery horizon. On every duplicate, the reader resolves that source and compares all bytes before returning Accepted; missing or expired source holds. No finite broker horizon by itself makes hashes sufficient. Missing historic key/pin/source holds, never permits a new send or false duplicate.

**Publication-retention capacity.** `PublicationPinCapacityHold` reuses 6.5b B6's per-operation/deployment storage pattern and adds a tenant sublimit. Level one is unchanged: the 6.5a A3/A8 1 GiB per-operation quota, which already reserves each eventful command's worst-case pins and referenced evidence before A4 Prepared. Level two is the **per-tenant publication-retention ceiling** and level three the **deployment publication-retention ceiling**. Both are exact u64 byte counts pinned in the authenticated deployment capability, for B6's stable `(deployment identity, canonical backend descriptor)` scope applied to the publication-retention backend, with `1 GiB ≤ tenant ceiling ≤ deployment ceiling`. The tenant ceiling is an intersection inside the deployment ceiling, never an extra allowance. Restarts, rolling upgrades, capability changes and namespace renames cannot reset either counter. Three kinds of retained object are charged:
- each global MessageId pin, with every separately stored full-byte rendering, complete header image, attestation, signing evidence and authenticated tombstone comparison source;
- each C4 legacy original or variant side record, with its manifest, attempt, side-link, variant-entry and head records;
- each retained object under a C3/C4 obligation fence, whether an AD-31 capture object or a broker-owned full-byte object.

An object's charge is its exact canonical encoded byte length plus the capability's pinned per-object overhead `o`: one exact byte count covering worst-case protection expansion (≤1 MiB, as C4 requires) and outer record metadata/framing. The account is the authenticated tenant; an unidentified physical object is charged to its purpose-`1b` signed isolated capture/access scope ID as its own tenant account. One physical owner is charged once, to the account of its first charge, when the purpose-`2b` canonical-object mapping or the pin/handoff key proves it is the same owner. A later attach from any account with the same kind and amount returns already-charged and charges nothing; a different kind or amount conflicts. The refund returns to the charged account after the object's final closure. Under B6's linearizable quota fence, each charge is taken atomically against both counters at these points:
- a global pin is charged at its exact size at the pin CAS, atomically with that CAS and before any send; there is no admission-time publication-retention reservation;
- a legacy side record is charged before the C4 variant bundle writes it;
- a retained object is charged before a C3/C4 fence install, attach or purpose-`2c` extension first adds an obligation to it.

If either counter would exceed its ceiling, the typed, nonterminal result is `PublicationPinCapacityHold`. At the pin CAS it creates no pin and permits no send, and the committed events and outbox stay stored. 6.5a A8 requires every `ExpectedEntries` entry to carry its `exactPublicationPinHash` and prepares each pin before the observation, so while any expected member's pin is missing A8 creates no revision zero, no pending member row and no first POST pin: the POST reply and status inspection return A8's existing `CommandOutcomeHold` for a missing first pin (6.5a V24), never `EventsStored`. This candidate adds no `Retryable`, `RecoveryReasonCode` or `DrainAttemptCount` value of its own to that hold. Pins already created for the command's other members keep their charges. The pin CAS resumes only after authenticated capacity readback shows room on both counters; it retries the same exact pin bytes and charge, and A8 then creates revision zero and the first POST pin normally. The per-tenant and deployment levels are therefore discovered after commit. For those two levels only, this supersedes 6.5a A8's rule that revision zero must never first discover after commit that its complete outcome is unrepresentable; command admission, append and A4 `Prepared` accept no backpressure from them, while level one still reserves before Prepared. At a side-record write or retained-object attach it returns non-2xx with no fence change, route decision or acknowledgement, and redelivery retries only after authenticated capacity readback. Refunds follow B6's no-early-release rule: only after authenticated closure of every obligation and deletion or tombstone readback, updating both counters once under the same fence. An ambiguous deletion keeps its charge, and recovery reconciles the counters before the next pin CAS, side-record write or attach. Known answer (C01d): with a 1 GiB tenant ceiling, a 2 GiB deployment ceiling and `o` = 1 MiB, charges of 100 MiB (a shared retained object, charged once although attached twice), 600 MiB and 300 MiB occupy 1,003 MiB; a further 20 MiB pin fits exactly at 1 GiB, while 21 MiB is `PublicationPinCapacityHold` with both counters unchanged. With another tenant at 1,024 MiB the deployment counter is full, so a 10 MiB unidentified object in its own scope account also holds until a refund with deletion readback frees capacity. A later attach of the shared object from that scope account returns already-charged, and its refund after final closure returns 101 MiB to the first tenant.

Transport is exact binary `application/vnd.hexalith.eventstore.v2+octet-stream` body with canonical padded Base64 `ce-hyevattestation`, or sorted structured CloudEvents JSON with canonical padded `data_base64` and `hyevattestation`. Both modes strictly decode to the same body/attestation and signed `specversion=1.0`, id/type/source, optional subject/time with original offset, content type, component/topic and six `hx-*` routing headers. The six are `hx-tenant-id`, `hx-domain`, `hx-aggregate-id`, `hx-aggregate-type`, `hx-event-contract-type`, `hx-payload-version`; structured mode keeps them outside the CloudEvent object. The attestation is always present and nonempty; an absent or empty `ce-hyevattestation` or `hyevattestation`, which would decode to an unsigned rendering, is `DeliveryPinConflict`. In Structured mode the CloudEvent attributes exist only in the JSON object: any `ce-*` HTTP header, in any case and including `ce-hyevattestation`, is `DeliveryPinConflict` before decode, so no header can agree or disagree with a JSON attribute. In Binary mode the `ce-*` headers are the only attribute source. Every header value is checked byte-for-byte: a value containing CR (`0x0d`), LF (`0x0a`) or NUL (`0x00`) is `DeliveryPinConflict`; it is never retained in a pin or header image, replayed, or used as a decision input. V1 header type/version comes from exact registered domain alias descriptor while stored body pair remains absent/null. Case-fold only legal HTTP header-name case to identify **decision fields**: the six routing names, every `hx-*`, CloudEvent `ce-*` field, `ce-hyevattestation`, `Content-Type`, and any configured mode or attestation selector. A duplicate of any such name, including a differently cased spelling, is `DeliveryPinConflict`; unknown `hx-*`/CloudEvent attributes, changed values, alternate Base64 and noncanonical mode rendering also conflict. Exact ordered duplicates of other HTTP names are admitted only when the signed destination configuration names them as non-decision inputs and the C2 full-byte broker/sidecar/ingress probe proves they cannot affect routing, trust, filtering, effects, quarantine identity or mode selection. Otherwise hold admission; the generic duplicate rule never rejects an otherwise proved non-routing image. JSON object member names remain unique under strict JSON parsing. Non-`hx-*` broker headers cannot route. All six signed headers are required on new deliveries and sorted by unsigned UTF-8 name; `hx-payload-version` is canonical unsigned ASCII decimal 1..1024 without sign, space or leading zero. Generic object publication/DTO binding does not satisfy this contract. Same-mode retry uses retained exact outbound bytes; a broker mode conversion is accepted only after strict decode and canonical re-render to the same pin.

Before parsing, Base64 decoding, JSON DOM creation, signature verification, or buffer allocation, admission obtains a streaming length bound on **each** byte domain: decoded delivery body ≤128 MiB, decoded attestation 1..6,123 bytes with canonical padded Base64 ≤8,164 bytes as the Binary header or Structured JSON value, complete Binary transport body ≤128 MiB, and complete structured JSON transport body ≤192 MiB. Canonical padded Base64 of a 128 MiB body is exactly 178,956,972 bytes; a structured carrier is admitted only when its exact canonical JSON length equals `4 * ceil(actual decoded body length / 3)` canonical padded-Base64 bytes plus the actual bounded JSON attribute, attestation and framing bytes and remains ≤192 MiB. The 178,956,972-byte figure is only the 128 MiB decoded-body boundary vector; it is not a lower bound for smaller bodies. Binary body length equals decoded body length. All broker/application headers together are ≤64 KiB of exact name/value bytes including separators, ≤128 entries and ≤8 KiB per name/value pair, each pair charged as its exact name and value bytes plus 8 framing bytes (the two u32 lengths of its C2 retained-image entry); the complete body-plus-header/framing carrier is ≤193 MiB. One attestation bound serves both modes: the Binary `ce-hyevattestation` pair is at most 18 + 8,164 + 8 = 8,190 bytes, inside the 8 KiB pair bound, so an authorized Binary/Structured conversion never meets an attestation that one mode cannot carry. This supersedes draft §6's 8 KiB decoded-attestation maximum for carriers under this candidate. The maximum admits every legal attestation: a purpose-02 `HX-EV-DELIVERY-CLAIM-1` claim with 1,024-byte identifiers frames to 5,288 bytes, so the attestation is 15 + 1 + 2 + (1 + 4 + 5,288) + (1 + 4 + key ID) + (1 + 4 + 64) = 5,385 bytes plus its key ID. The purpose-02 delivery key ID is therefore 1..738 bytes (5,385 + 738 = 6,123), and pinning a trust map rejects a longer key ID before any admission. A carrier has a nonempty body and attestation and at least seven headers, the six routing headers and `Content-Type`; a Binary carrier additionally carries its required `ce-*` core headers and exactly one `ce-hyevattestation` pair whose value length is the attestation's canonical Base64 length. A zero-length attestation or a shorter header set is not physically feasible and holds. Only `Binary` and `Structured` are legal modes. All domains and the mode/length relationship are independently checked before growth; a tuple of individually small but physically impossible lengths is invalid. The carrier is parsed/decoded incrementally in bounded chunks; a 192 MiB JSON DOM or full decoded-plus-encoded copy is never allocated. Length-prefixed fields, JSON strings, Base64 output, sorting scratch and signatures are charged before growth; overflow, unknown length, truncated stream or unsupported provider streaming limit yields `DeliveryCarrierLimitHold` and non-2xx, with no parsed identity or effect. A production probe must prove these bounds through broker, sidecar, ingress and AD-31 capture without a larger intermediate allocation. An over-limit carrier can be acknowledged only through C4's separately proved exact-full-byte physical quarantine; a truncated hash or captured prefix grants no authority.

### BH37-9 disposition and byte vectors

**Accepted historical wording conflict; superseded here.** [Loop-7](../../../../implementation-artifacts/story-6-5-design-notes.md) says CloudEvent time uses UTC ticks only. Draft §4 `T`, draft §7 tag `21` `O(T)` and [Loop-9](../../../../implementation-artifacts/story-6-5-design-notes.md) require the original offset. Equal instant with offsets 0 and +60 minutes has distinct `T` suffix `0000` and `003c`; canonical CloudEvent text has seven fractional digits with `Z` or original `+HH:MM`/`-HH:MM`. No UTC-offset normalization occurs in body, claim, digest or pin. Starting with **unchanged** 842-byte draft `V17DeliveryBody`, changing **only** tag `09` offset `0000→003c` changes digest `54a83b017e8357120374f60a175c438f48b0cd80013e065aa93360670a3f22ad` to `fa9dcf5c6ce3b8fe79a1b4bb6fee665f65431c8be5e10ac4af34ced59e6fb02e`. Making tag `21` present with the same UTC ticks yields two 852-byte bodies with digest `36cbbdd4d189651f90a150e0cccdd50a78495809e6decd9adc0296195c2444a4` at offset zero and `6a5b849b4f8399eb61a32becfaa496d970ff4e55a626737895c0bbdd4d70fcc1` at +60. The executable checks below derive all four without altering the historical literal.

## C2. Broker membership, acceptance and recovery

Import draft §7's exact signed `MembershipClaim` (`HX-EV-MEMBERSHIP-1\0 || 01 || 0008`), historical `ConsumerLeaseClaim` (`HX-EV-CONSUMER-LEASE-1\0 || 01 || 000f`), `PublicationFenceClaim` (`HX-EV-PUBLICATION-FENCE-1\0 || 01 || 0009`) and production `ConsumerConfiguration` **codec 02/000f**. Do not alter V23's historical configuration/lease literal bytes. Membership tags `01..08` are U domain/component/topic, N positive revision, B32 current domain RegistryFingerprint, B sorted member set, Q issued/expiry UTC. Each member is `U logical consumerIdentity || B32 exact configurationHash`, sorted unique by unsigned UTF-8; one logical identity is derived from `(physical subscription ID, HandlerRouteId)`. Consumer configuration codec-02 tags `01..0f` are U consumer/domain/component/topic/physical subscription/route/type selector/tenant rule, B32 binary capability hash, U duplicate mode, U effect mode (`AtomicStore` or `ProviderIdempotency`), U provider ID, B32 V3 probe receipt digest, U backend identity, N active revision. Historical lease tags `01..0f` retain U consumer/domain/component/topic, N revision, B32 membership hash/configuration hash/RegistryFingerprint/capability hash, U duplicate mode/provider ID, B32 probe hash, U backend, Q issued/expiry. Resolve lease tag `07` through exact authenticated codec-02 configuration and verify effect mode at its tag `0b`; changed configuration with unchanged lease bytes fails. Fence tags `01..09` retain domain/component/topic, revision, membership hash/fingerprint, operation ID, expiry, 16-byte broker nonce. Every claim is signed with its purpose-specific broker authority under the draft §6 carrier, distinct from event trust; signatures, key purpose, intervals/revocation and exact member order must validate.

Production tag-`09` capability is `SHA256("HX-EV-BINARY-CAP-2\0" || 01 || B32 base carrier capability hash || B32 current HandlerCompatibilityHash || B32 EffectProviderConfigurationHash || B(exact route capability evidence))`, where `EffectProviderConfigurationHash = SHA256("HX-EV-EFFECT-CONFIG-1\0" || 01 || U effect mode || U provider ID || U backend ID || B32 canonical provider-options hash)`. Route evidence contains the exact `52` row, optional `43` row and sorted `58` extras, or the exact signed external manifest; an unchanged lease cannot conceal a changed effect mode, backend or handler. One physical subscription with two routes has two independent logical configurations/leases **and one** pinned send. Internal route capability binds exact primary `52`, optional verified `43`, all sorted extra `58` event-type/format rows, `HandlerCompatibilityHash`, filter and effect provider configuration. External routes require the purpose-`0b` signed external manifest and independently broker-attested transitive loader graph, signed closure and current V3 provider probe. A `*` selector means only the exact attested nonempty multi-type set, never arbitrary event types. Membership carrier is at most 1 MiB/4,096 members/4 KiB each; external route set at most 256 KiB/1,024 rows, full external carrier at most 2 MiB and closure at most 1 MiB. Check lengths/counts before nested allocation.

Production duplicate-safety readiness requires draft `HX-EV-DEDUP-PROBE-3\0 || 03 || 0015`, with **two different** route IDs, one injected crash between A's effect and receipt commit, A retry and A/B duplicates, exactly one final effect and complete `EventEffectReceipt` per route, plus the six-row purpose-`0c` provider-signed transcript. Require one V3 probe for every mode/backend/options/revision in use; V23's one-route probe is historical fixture evidence only. Broker independently queries full provider receipts and validates transcript/key/mode/backend/version/ETag before signing a lease. An effect-capable DI dependency outside the selected atomic write session or exact-key provider blocks readiness; a configured provider name cannot stand in for a probe.

At acceptance, `TryPublishAtRevision(tenant, domain, component, topic, expectedRevision, fenceNonce, operationId, ExactCanonicalPinDigest, requestMode, exactRequestModeTransportBytes, exactCompleteRequestHeaderImage, proposedAcceptedMode, exactPredictedAcceptedTransportBytes, exactPredictedAcceptedHeaderImage)` atomically checks authoritative broker UTC, active member set, every lease/configuration/probe/fingerprint, revision and fence expiry/nonce **with the complete accepting body and header bytes**. `ExactCanonicalPinDigest = SHA256("HX-EV-BROKER-PIN-1\0" || 01 || B(exact decoded body) || B(exact decoded attestation))`. The proposed accepted mode is either the request mode or a specifically authorized canonical conversion; the broker atomically compares the actual accepted mode, exact canonical body rendering and complete accepted header image with the already pinned prediction and returns all three exact actual images in its signed Accepted result; any difference holds **before** acceptance with no new pin. Both modes are exactly `Binary` or `Structured`. Publisher precheck or a later header hash is insufficient. Join, leave, filter/handler/provider/registry change strictly advances the revision, installs a fresh never-reused fence nonce and invalidates old fence/leases; a lower or equal revision or a reused nonce holds or conflicts. Missing compare-and-accept is `ConsumerMembershipFenceUnavailable`. The broker enforces **one unique key** `(U tenant, U domain, U component, U topic, U memberSendOperationId)` before digest comparison; its immutable value binds the canonical pin digest, request mode and exact request body, accepted mode and exact accepted rendering, the complete request and accepted `HX-EV-BROKER-HEADERS-2` header images and authenticated parent binding. Both request and accepted body/header images are retained and read back byte-for-byte; conversion may change only the **precommitted** canonical mode rendering and its mode-specific complete header image, including Content-Type; decoded body, attestation and signed six-header projection remain equal. A different digest, either mode, bytes, either complete header image or parent under that same key conflicts; the digest is never part of key selection. Every member send OperationId, including a future retry-nonce ID, requires `HX-EV-SEND-PARENT-1\0 || 01 || 000c`: `01` U authenticated tenant, `02..04` U domain/component/topic, `05` U original parent command OperationId, `06` B32 A5 tenant-scoped ScopeOpHash, `07` N A8 member position, `08` U event MessageId, `09` U member send OperationId, `0a` B32 exact outbox-intent/pin binding hash (`SHA256(B(exact outbox intent) || B(exact global pin))`), `0b` U configured broker send-parent issuer ID and `0c` Q signed issuance UTC. Its complete record/signature carrier is ≤16 KiB, reserved before A4 Prepared; its key is the unique broker operation key above. Authenticate complete same-save outbox/preparation evidence, signed send intent and broker parent-index CAS/readback before acceptance. The broker parent index is append-only under the authenticated tenant and ScopeOpHash parent namespace; an unbound, mismatched or late-invented send ID holds before acceptance. A terminal parent reject fence keyed by the authenticated tenant and original command ScopeOpHash is checked atomically across **every** A8 destination in that tenant **before** the unique-key duplicate path on every accept path, including delayed old and newly presented member IDs; a broker without that cross-destination atomic check cannot certify C5 terminality; a matching historical Accepted receipt remains queryable but cannot create new acceptance. Accepted is idempotent only for the matching unique key and immutable value. After uncertain send, `GetPublicationReceipt` uses the exact attempt key and complete-chain rules below; an operation-level latest result cannot authorize retry or erase a prior Unknown. Matching Accepted records without resend; a proved class-01 Rejected permits renewal of fence/nonce for the same member send OperationId/pin; Unknown or unavailable evidence holds without new nonce/send. Receipt retention covers pin, parent binding, retry, handoff and rollback obligations. Cancellation after send starts follows the same lookup under a bounded recovery token; caller cancellation cannot infer nonacceptance.

If membership changes after the global pin is committed but before this member's first acceptance, the old pin is never rewritten or silently repinned. Before any send under the new revision, the broker freezes the old member namespace and produces one complete authenticated zero-send proof covering every configured destination/alias partition and the parent-member namespace from its initial generation. The proof has exactly one of two states: `EmptyNamespace`, with no purpose-20 attempt registration, parent-member row/head, queued or in-flight send, acceptance index or definitive/Unknown result; or `InitialRowOnly`, with exactly the immutable ordinal-one parent-member row and purpose-23 head required by the signed A8 plan, zero cumulative/local attempts, no result or acceptance index, and no queued or in-flight send. `InitialRowOnly` binds the complete row, head, purpose-23 carrier and row/head CAS receipts into the zero-send root; those bytes remain the ordinal-one predecessor under the new revision and are not recreated. Any later row, attempt, result, queue or acceptance evidence makes both states false. The broker then signs `HX-EV-FIRST-SEND-MEMBERSHIP-1\0 || 01 || 000f` (claim/carrier ≤16 KiB) under distinct purpose `2a`: ordered `01..04` U tenant/domain/component/topic, `05` U MessageId, `06` B32 ScopeOpHash, `07` N one-based A8 member position, `08` B32 immutable global-pin hash, `09` B32 old membership claim hash, `0a` N old revision, `0b` B32 new membership claim hash, `0c` N new revision, `0d` B32 complete zero-send proof root, `0e` U disposition and `0f` Q decision UTC. Disposition is exactly `ContinueSamePin` or `FirstSendMembershipChangedHold`. `ContinueSamePin` is legal only when the new signed membership/configuration deterministically selects the same logical consumer and destination and reproduces byte-for-byte the pinned request body/header image, predicted accepted body/header image, mode pair, renderer and six-header projection; it changes only the revision checked by the atomic accept and does not create another MessageId pin. Any changed pinned image, removed/renamed route, provider ambiguity, incomplete zero-send proof or inability to fence the old namespace yields the closed typed `FirstSendMembershipChangedHold`, which authorizes no send and requires a separately approved migration/new command path while preserving the original pin and identity.

The stable outcome key is `first-send-membership:` plus lowercase-hex `SHA256("HX-EV-FIRST-SEND-MEMBERSHIP-KEY-1\0" || 01 || U tenant || B32 ScopeOpHash || N member position || U MessageId || B32 immutable global-pin hash)`. The accepted broker membership authority named in both revisions owns one create-once CAS at this key; the exact claim, purpose-`2a` carrier and zero-send proof commit atomically with an authenticated receipt naming absent prior value, installed claim/carrier hash, resulting generation/ETag, authority and commit UTC. Verify issuer/SPKI, purpose, tenant/scope/member, both signed membership claims, decision UTC in the authority interval, current revocation, complete partition manifest/index roots and exact pinned bytes before following the disposition. Lost acknowledgement reads the same record and receipt; identical bytes resume, while a different new revision, disposition, proof, signer or image at that key conflicts and remains held. Once any attempt, row, queue or acceptance evidence exists, this pre-first-send outcome is unavailable and normal historical-obligation rules apply.

`HX-EV-SEND-PARENT-1` is signed under **distinct purpose `1c`**, by the configured broker send-intent authority named in the pre-Prepared destination configuration and accepted revision's broker trust map. Purpose-`1c` keys are bound to that issuer, tenant, destination and A5 parent ScopeOpHash namespace; event, membership, historical-grant, policy and generic broker signatures cannot substitute. Before broker parent-index CAS or any send, verify the exact twelve-tag claim, fixed P-256/P1363 draft §6 carrier, issuer/SPKI/purpose, signed tag-`0c` UTC within the issuer's `[notBefore,notAfter)` interval, current revocation state, complete same-save A5 outbox/preparation root, original command and member-plan position, MessageId, pin/outbox bytes and destination configuration. For a **new acceptance**, broker UTC must also be within the pinned purpose-`1c` authority interval and at or after signed issuance; reverify purpose, issuer, tenant/parent index and current revocation against the accepted revision's independently configured trust map. An old Accepted receipt remains queryable after key expiry only under its retained historic trust obligation; expiry cannot authorize another acceptance, and a fresh send ID after a proved rejection requires a freshly signed parent claim under an active key. A changed key or issuer without authenticated retained-history mapping holds. Retain the exact claim/carrier and original trust interval through all send, receipt, terminal, rollback and delayed-delivery obligations. A claim with a valid generic carrier but wrong purpose, unknown issuer, expired-at-issuance time or revoked key grants no send authority.

The complete retained outbound header image is `HX-EV-BROKER-HEADERS-2\0 || 01 || 0003`: tag `01` B is `u16 headerCount ||` each application or broker header at the accepted outbound publication boundary in **original byte order**, `B(exact name bytes) || B(exact value bytes)`, including duplicates and non-routing names; tag `02` B is the six received routing name/value pairs in their original relative order with the same framing; tag `03` B is the six canonical lowercase-name/exact signed-value pairs sorted by unsigned UTF-8 name. Tags `02` and `03` reconstruct the retained `HX-EV-BROKER-HEADERS-1` projection by prepending its exact domain/version/two-tag framing and enclosing these two payloads as its ordered `B` fields; its earlier hash remains a derived view and cannot replace tag `01`. Header count is 7..128 (at least C1's six routing headers and `Content-Type`), exact tag-`01` name/value/separator bytes obey C1's 64 KiB total and 8 KiB per pair, and the complete image is ≤192 KiB after the two derived six-header projections. The six routing entries must occur exactly once in tag `01`, with their original order/casing copied byte-for-byte into tag `02`; Structured keeps them separately transported outside its JSON CloudEvent body. Verify legal header names, field values free of CR, LF and NUL (C1), case-folded uniqueness of every C1 decision field (routing, CloudEvent, attestation and mode-defining), no unknown `hx-*`/CloudEvent field, and exact signed canonical values from the pinned body before constructing tag `03`. Preserve **every** other tag-`01` entry, its casing, order, duplicate position and value only when the signed destination configuration and full-byte probe prove it is a non-decision input; otherwise hold before acceptance. A permitted duplicate non-routing entry is part of exact same-key equality and cannot be rejected merely because its name repeats. The image hash is `SHA256("HX-EV-BROKER-HEADERS-HASH-2\0" || 01 || B(exact complete image))` and is compared with complete image bytes at duplicate readback. The global MessageId pin, broker immutable send value and exact original send attempt retain the complete request image and, on authorized conversion, the separately produced complete accepted image. Each image has its own full-byte readback and hash; the signed six-header projection must agree across both. A changed non-routing header in either image is a same-key conflict even when the six-header projection and body match.

Only fields outside the accepted publication's retained body/header image are transport-managed: protocol connection framing (`Content-Length`, `Transfer-Encoding`, hop-by-hop `Connection` and the headers it explicitly names), sidecar connection IDs and broker delivery-attempt metadata generated **after** immutable acceptance. A versioned, signed destination configuration enumerates their exact names, source boundary and parser behavior; **name alone never excludes a header present at the accepted boundary**. An excluded field cannot be used by any admission, routing, trust, filter, effect, quarantine-identity or status decision. If a sidecar or broker adds, removes, reorders or normalizes a field **before** immutable acceptance, that field belongs in tag `01`; an unknown or decision-affecting excluded field holds activation. The producer signs/retains the original image; broker acceptance and consumer ingress read back that same ordered byte sequence, including duplicate non-routing fields and casing, and prove the excluded fields have no decision input. A provider that exposes only normalized header maps cannot claim exact retry equality.

The broker immutable send hash is exactly `SHA256("HX-EV-BROKER-SEND-VALUE-3\0" || 01 || U tenant || U domain || U component || U topic || U memberSendOperationId || B32 ExactCanonicalPinDigest || U requestMode || B32 SHA256(exact request-mode body bytes) || U acceptedMode || B32 SHA256(exact accepted-mode rendered body bytes) || B32 SHA256("HX-EV-BROKER-HEADERS-HASH-2\0" || 01 || B(exact complete request header image)) || B32 SHA256("HX-EV-BROKER-HEADERS-HASH-2\0" || 01 || B(exact complete accepted header image)) || B32 ParentBindingHash)`, where `ParentBindingHash = SHA256("HX-EV-SEND-PARENT-HASH-1\0" || 01 || B(exact twelve-tag parent claim) || B(exact purpose-1c signature carrier))`. If no conversion occurs, request and accepted modes and their complete renderings/images are byte-identical. An authorized Binary-to-Structured conversion requires both canonical renderings and both complete images precomputed in the global pin **before send** and atomically compared inside `TryPublishAtRevision`, with equal decoded body/attestation, equal signed six-header projection and a pinned destination conversion capability at that revision; otherwise hold before acceptance. `Content-Type` and any other mode-defining field may differ only as the exact configured canonical Binary versus Structured rendering, retained separately in the request and accepted complete images. The verifier compares each image to its own pinned mode and rendering, rejects duplicate or case-fold-colliding decision-field names in either image, and never requires the two complete images to be identical across an authorized conversion. A changed non-routing duplicate or an unconfigured mode-header change remains a same-key conflict. The broker retains and reads back both full bodies, both complete header images, claim, carrier and conversion authority under the tenant-scoped unique operation key. Same-key duplicate equality compares **every** retained request and accepted byte sequence and both modes before returning the original Accepted result; a hash match alone is insufficient. The original Accepted result retains the actual accepted mode/body/header image and the equality proof against the precommitted prediction; duplicate and lost-acknowledgement lookup repeat full-byte comparison with both pinned images and reject any changed broker normalization. Changed body, request mode, accepted mode, conversion rule, parent claim, routing or non-routing header conflicts. The broker, sidecar and raw ingress must pass a production probe sending reordered, recased, duplicate non-routing and changed-value headers through both modes, comparing producer, broker readback and ingress **full bytes** and proving excluded transport fields cannot affect a decision. Normalization, lost ordering/casing, unavailable full-byte readback or an unproven exclusion holds activation; this probe is unexecuted in this candidate.

Every broker submission is an immutable nonce attempt. Before crossing the send boundary, CAS-register `HX-EV-PUBLICATION-ATTEMPT-1\0 || 01 || 000b` (≤16 KiB): tags `01..05` U tenant/domain/component/topic/member send OperationId, `06` N positive contiguous attempt ordinal ≤the signed member maximum, `07` B 16-byte fence nonce, `08` B32 exact broker immutable send hash above, `09` B32 predecessor attempt-link hash (zero for first), `0a` Q broker UTC registration instant and `0b` U broker attempt issuer ID. The attempt key is the unique operation key plus ordinal and exact nonce; the broker signs the registration under purpose 20 and its pinned attempt-registration issuer and rejects nonce reuse, ordinal gap or altered registration. Each immutable result observation is a purpose-21 signed `HX-EV-PUBLICATION-ATTEMPT-RESULT-1\0 || 01 || 0008` (≤16 KiB): `01` B32 exact attempt-record hash, `02` U literal `Accepted`, `Rejected` or `Unknown`, `03` O(U) closed reason code (present only for Rejected), `04` B32 exact immutable send-value hash, `05` Q broker result UTC, `06` U result authority ID, `07` B32 broker acceptance/rejection/fence evidence hash or zero for Unknown and `08` B32 predecessor result-chain hash. `AttemptRecordHash = SHA256("HX-EV-PUBLICATION-ATTEMPT-HASH-1\0" || 01 || B(exact signed attempt claim) || B(exact attempt signature carrier))` and `ResultObservationHash = SHA256("HX-EV-PUBLICATION-RESULT-HASH-1\0" || 01 || B(exact signed result claim) || B(exact result signature carrier))`. For attempt ordinal above one, attempt tag `09` is `SHA256("HX-EV-PUBLICATION-ATTEMPT-LINK-1\0" || 01 || B32 prior AttemptRecordHash || B32 prior **definitive** ResultObservationHash)`; the first has 32 zero bytes. Result tag `01` is the exact current AttemptRecordHash and result tag `08` is the prior ResultObservationHash for this attempt, or 32 zero bytes for its first observation. A result/carrier hash is valid only after its exact signed bytes and referenced broker evidence are authenticated.

A signed Unknown preserves uncertainty; it never proves nonacceptance. Result observations are CAS-created under the exact attempt key plus positive contiguous observation ordinal, with tag `08` binding the predecessor observation hash (zero for first); the signed chain head fixes its count and final hash. A later broker reconciliation may append one definitive Accepted or Rejected observation after Unknown without altering that Unknown; at most two observations exist per attempt, so repeated unresolved queries reuse the same signed Unknown. At most one definitive result is allowed per attempt; conflicting definitive results, a second result after a definitive result, a gap or missing broker proof are incidents. An Accepted result commits the immutable operation acceptance pin. Every exact-attempt lookup reads back the complete observation chain and broker evidence, never only the latest operation status. `GetPublicationReceipt(tenant,domain,component,topic,sendOperationId,attemptOrdinal,fenceNonce,expectedSendValueHash)` returns that attempt's complete authenticated observation history, its definitive result if any, and the complete ordered cross-attempt chain through the broker's signed append-only chain head; absence or ambiguous lookup holds. To register a subsequent attempt or new parent-bound send ID, reconcile **every** earlier ordinal and nonce against its exact signed result and broker acceptance index: all must end in class-01 retryable Rejected, with no **unresolved** Unknown, Accepted, missing observation, conflicting value or in-flight registration anywhere in the member chain. The predecessor hash and signed head must match exact count/order; operation-level Accepted is exposed separately and cannot be substituted for an old Rejected result. Terminal C5 proof verifies the same complete chain and accepts class-02 final Rejected only as that member's terminal outcome. Retain all attempts, results, chain heads and source proofs for the pin and terminal horizon. The broker's signed `HX-EV-PUBLICATION-ATTEMPT-CHAIN-1\0 || 01 || 000c` head has ordered `01..05` U tenant/domain/component/topic/send OperationId, `06` N checked registered attempt count, `07` B32 latest exact attempt-record hash (zero when none), `08` B32 latest result-observation hash (zero before a result), `09` B32 exact operation acceptance-index hash (zero absent), `0a` B32 exact purpose-`1c` parent-claim/carrier hash, `0b` U purpose-`22` issuer ID and `0c` Q signed broker head UTC. The pinned purpose-22 broker attempt-head issuer signs the complete ≤16 KiB head; its CAS generation and receipt bind the exact ordered attempt and observation keys, result count 0..2 per attempt and full byte hashes. Each registration or result observation advances that head atomically with the corresponding record; a torn record/head readback holds. Lookup verifies all ordinals 1..tag-`06`, nonces, predecessor hashes, every observation and the acceptance index under one broker generation. Pre-Prepared reservation charges the signed maximum attempts, up to two 16 KiB observations per attempt, chain heads and source proofs against A8's 64 MiB referenced-evidence limit; if the worst case cannot fit, lower the signed maximum before Prepared or hold. A valid committed member cannot be stranded by an unreserved attempt record.

The tenant is taken from authenticated A5 admission and the signed send-parent/outbox image, never from an untrusted request header. Broker uniqueness, receipt lookup, parent-index CAS and terminal reject-fence checks use the same ordered tenant/domain/component/topic/send key and tenant/ScopeOpHash namespace. A duplicate send ID in another tenant is independent even when all other ID bytes match; a fence in one tenant cannot suppress another tenant's send. A signed parent record with a different tenant or a broker incapable of atomically fencing every destination in that tenant holds before acceptance. The accepted receipt and its immutable value carry the exact tenant and parent binding for readback. A new retry-nonce send OperationId under that parent is permitted only after authenticated readback of the prior member send ID and a class-01 retryable Rejected receipt, with no Accepted or unresolved Unknown attempt anywhere in that member chain; class-02 terminal rejection cannot mint a new ID. Each new ID is signed and indexed under the same tenant/ScopeOpHash, original MessageId and immutable pin before acceptance.

Four **distinct hexadecimal signing-purpose IDs** govern the broker send evidence: `20` for `HX-EV-PUBLICATION-ATTEMPT-1` registration, `21` for `HX-EV-PUBLICATION-ATTEMPT-RESULT-1` observations, `22` for `HX-EV-PUBLICATION-ATTEMPT-CHAIN-1` heads, and `23` for the parent-member send-chain head below. Each claim's existing issuer tag, or the head's issuer tag added below, names the exact configured broker publication issuer in the signed pre-Prepared destination configuration and accepted-revision trust map; a generic broker signature or another purpose grants no authority. Use draft §6's fixed P-256/P1363 carrier with exact claim bytes, purpose, issuer/SPKI and signed broker UTC in the issuer's `[notBefore,notAfter)` interval. Before registration, result append or head CAS, check broker UTC against the active purpose-specific interval, independently configured issuer/tenant/destination/parent namespace and current revocation state; verify the same at signed issuance on historical readback and also reject a later explicit revocation unless an authenticated retained-history exception is approved. Ordinary key expiry does not erase a historical definitive receipt, but it never authorizes a new attempt or successor. Retain all four exact claims, carriers, trust maps and revocation/interval evidence until every publication, route, terminal, retry, rollback and incident obligation closes. A valid purpose-`1c` parent claim is necessary but cannot replace any of these four signatures.

The **parent-member send-ID chain** has one namespace key `parent-member-sends:` plus SHA-256 of `U authenticated tenant || B32 ScopeOpHash || N one-based A8 member position`. Its immutable `HX-EV-PARENT-MEMBER-SEND-1\0 || 01 || 000d` row (≤16 KiB) contains ordered `01` U tenant, `02` B32 ScopeOpHash, `03` U original command OperationId, `04` N member position, `05` U MessageId, `06` U destinationId, `07` U member send OperationId, `08` N positive contiguous send ordinal, `09` B32 predecessor row hash (zero only at first), `0a` O(B32) predecessor definitive class-01 Rejected result hash, `0b` O(B32) predecessor signed attempt-head hash, `0c` B32 exact purpose-`1c` parent-binding hash and `0d` N count of **all** earlier member nonce attempts. The two optional fields are absent at ordinal one and present together thereafter; null is invalid. `MemberSendRowHash = SHA256("HX-EV-PARENT-MEMBER-ROW-1\0" || 01 || B(exact row))`. Every row is CAS-created once under the exact namespace/ordinal and read back in full. The initial row is installed before the first possible send from the signed A8 plan; no row exists for C5's separately proved zero-attempt class-03 member.

`HX-EV-PARENT-MEMBER-HEAD-1\0 || 01 || 000d` (≤16 KiB) has ordered `01` U tenant, `02` B32 ScopeOpHash, `03` U original OperationId, `04` N member position, `05` U MessageId, `06` U destinationId, `07` B32 immutable global pin hash, `08` N send-row count, `09` B32 latest exact row hash, `0a` B32 previous signed head hash (zero at first), `0b` N broker CAS generation and `0c` U purpose-`23` issuer ID and `0d` Q signed broker head UTC. The broker signs each append-only head generation with purpose `23`; `MemberSendHeadHash = SHA256("HX-EV-PARENT-MEMBER-HEAD-HASH-1\0" || 01 || B(exact head) || B(exact purpose-23 carrier))`; its CAS receipt identifies the exact prior and new head ETags and the created row key/hash. A member-level linearizable CAS appends **row plus signed head together**, checks the tenant/ScopeOpHash parent terminal fence in the same transaction across every destination and rejects a second successor to one prior row. The first head has count one; each successor head increments count by one, names the immediately preceding signed head and row, and preserves the same member, destination, MessageId and pin. Before successor CAS, read back the complete prior send ID's purpose-`22` attempt head, every purpose-`20` registration and purpose-`21` result observation, broker acceptance index and exact parent claim; its final result must be definitive **class-01 retryable Rejected**, with no Accepted, unresolved Unknown, registered/in-flight attempt or class-02 result anywhere in this member's prior chains. The successor row binds that final result and head, the prior cumulative nonce count, and a freshly valid purpose-`1c` claim for the new send ID. Two coordinators proposing different successors from one Rejected ID race on the same head ETag; exactly one wins and the other must read and follow it or hold on different bytes. Neither may create an alternate branch or accept under an unindexed ID.

At every renewal, new ID, terminal decision or public status read, enumerate **all** send ordinals `1..head.count` from the broker's authenticated member namespace, read each full row/CAS receipt and each historical signed head, recompute row/head hashes and predecessor links, compare count, unique send IDs, cumulative prior nonce counts and the complete purpose-`20/21/22` per-ID attempt/observation chains. The per-ID attempt ordinal is local to its send ID; C5's flat terminal attempt ordinal is the contiguous member-wide order obtained by adding row tag-`0d` to that local ordinal. Sum of all IDs' nonce attempts stays ≤the one frozen 1..64 member maximum; send-row count cannot exceed that maximum. Any omitted ID, gap, fork, unindexed accepted operation, wrong issuer/purpose, changed pin or count mismatch holds every status projection; an unresolved signed Unknown holds renewal and terminality and may project only the authenticated A8 nonterminal `unknown` shape after complete chain verification. A latest operation receipt or parent-index hash alone cannot prove completeness. The head and all predecessor generations/rows remain retained through the maximum route, terminal, key-rotation, rollback and incident horizon. Before A4 Prepared, reserve worst-case 64 complete rows/heads plus every permitted attempt/result record under A8's 64 MiB referenced-evidence limit; a provider unable to atomically fence row/head/parent acceptance or retain their full bytes is not V3 ready.

One domain-separated identity names the definitive old Accepted obligation everywhere below. `HistoricalAcceptedObligationHash = SHA256("HX-EV-HISTORICAL-ACCEPTED-OBLIGATION-1\0" || 01 || B(exact first definitive purpose-21 Accepted result claim) || B(exact purpose-21 carrier) || B(exact broker acceptance-index record named by that result) || B(exact authenticated acceptance-index CAS/readback receipt))`. The verifier authenticates the purpose-20 attempt, purpose-21 result/carrier, purpose-22 chain head, immutable send value and the full acceptance-index bytes before computing it. The complete source bytes and receipts remain retained and are reverified; this B32 is an identity input, never a substitute for them. Grant tag `06`, renewal tag `09` and stable key, replacement mapping tag `08` and stable key, and the accepted-delivery reverse index in C3 all use this identical B32 value. Alternate `Accepted receipt`, `ResultObservationHash` or locally combined result/index digests are invalid for these fields.

An Accepted broker receipt freezes each addressed `(physical subscription ID, HandlerRouteId, configuration hash, membership revision)` as a historical execution obligation. The broker and coordinator refuse a join, leave, rename, filter, provider/backend change or lease replacement that would remove an owed route until its terminal result is authenticated, unless they first CAS-install an authenticated old-to-new execution mapping. `HX-EV-HISTORICAL-EXECUTION-GRANT-1\0 || 01 || 000e` is a ≤16 KiB ordered claim: `01..04` U domain/component/topic/physical subscription, `05` U old HandlerRouteId, `06` B32 `HistoricalAcceptedObligationHash`, `07` B32 global pin hash, `08` B32 old EventEffectKey hash, `09` B32 old configuration hash, `0a` B32 old handler/effect/backend capability hash, `0b` B32 old membership/lease hash, `0c` U replacement endpoint or old endpoint identity, `0d..0e` Q issued/expiry UTC. It is signed with distinct purpose `13` by the configured broker membership authority, whose stable issuer identity, SPKI, interval and revocation state are pinned in the accepted revision's broker trust map. Verify exact bytes, purpose, issuer, signature, the complete Accepted result/index source behind tag `06`, old key/configuration and broker UTC within `[issued,expiry)` on every invocation; a later revocation blocks the grant unless an authenticated safe replacement already owns the obligation. The grant authorizes **only** that old route/pin/effect key, no new publication or changed filter decision. The mapping binds this grant and the same historical obligation to the replacement endpoint/handler graph and provider mode/backend V3 probe. A replacement must query the old provider's exact-key receipt and every uncertain effect operation, then CAS-migrate authenticated completed receipts or install a fenced shared exact-key provider before any handler rerun. If the old provider is unreachable, an outcome is uncertain or a cross-provider transaction cannot prove one effect, hold mapping, membership transition and route; never rerun under a new backend. A mapping preserves the old HandlerRouteId and EventEffectKey; it cannot create a second effect or turn an incomplete route into `Filtered`. Grant validity or an authenticated exact-obligation renewal path must cover the full outstanding route horizon before a replacement revision activates; a grant expiry without renewal leaves the old route held under its original obligation and blocks that transition. Broker/coordinator readback proves drain or the exact mapping/grant and reconciliation before activating a revision.

Purpose-`13` renewal is itself an exact authenticated obligation, not an informal extension of `expiry`. `HX-EV-HISTORICAL-EXECUTION-RENEWAL-1\0 || 01 || 0011` (claim/carrier ≤16 KiB) has ordered `01` U issuer ID, `02` U authenticated tenant, `03..05` U domain/component/topic, `06` U old physical subscription, `07` U old HandlerRouteId, `08` N old accepted membership revision, `09` B32 `HistoricalAcceptedObligationHash`, `0a` B32 old global-pin hash, `0b` B32 old eight-field EventEffectKey hash, `0c` B32 old configuration/membership/lease hash, `0d` B32 predecessor authority hash, `0e` N positive contiguous renewal ordinal, `0f` U exclusive renewal owner ID and `10..11` Q issued/expiry UTC. At ordinal one, tag `0d` is `SHA256("HX-EV-HISTORICAL-GRANT-AUTH-1\0" || 01 || B(exact original purpose-13 grant claim) || B(exact original carrier))`; later it is the immediately preceding `HistoricalRenewalHash`. The same accepted-revision broker membership authority signs the renewal under purpose `13`; the distinct codec domain, exact old obligation and predecessor prevent interpreting another purpose-13 grant as a renewal. Verify the original grant, the complete Accepted result/index source behind tag `09`, pin, old key/configuration, issuer/SPKI, signed UTC in `[issued,expiry)`, current revocation and unchanged old obligation before invocation. Renewal extends only that obligation's execution window and never changes endpoint, provider, filter, bytes, effect key or mapping owner.

Its one stable key is `historical-execution-renewal:` plus lowercase-hex `SHA256("HX-EV-HISTORICAL-RENEWAL-KEY-1\0" || 01 || U tenant || U domain || U component || U topic || U old physical subscription || U old HandlerRouteId || N old revision || B32 HistoricalAcceptedObligationHash || B32 old EventEffectKey hash)`. Under this key the broker authority maintains one linearizable CAS head; claim, carrier and `HX-EV-HISTORICAL-RENEWAL-HEAD-1\0 || 01 || 0007` commit atomically. The **pre-CAS** head contains `01` B32 stable key hash, `02` N renewal ordinal, `03` B32 predecessor authority hash, `04` B32 exact renewal claim/carrier hash, `05` U exclusive owner ID, `06` O(N) expected predecessor generation and `07` O(U) expected predecessor ETag; tags `06..07` are absent together only for ordinal one and present together thereafter. No pre-CAS head or signed renewal claim contains its own resulting generation/ETag. The authenticated post-CAS `HX-EV-HISTORICAL-RENEWAL-CAS-1\0 || 01 || 0009` receipt has `01` U stable renewal key, `02` U deterministic CAS operation ID, `03` B32 exact pre-CAS head/claim/carrier installed hash, `04` O(N) expected generation, `05` O(U) expected ETag, `06` N resulting generation, `07` U resulting ETag, `08` U authority and `09` Q commit UTC. Its operation ID is lowercase hex `SHA256("HX-EV-HISTORICAL-RENEWAL-CAS-OP-1\0" || 01 || U stable key || N renewal ordinal || B32 exact pre-CAS installed hash)`. The provider atomically installs the claim/carrier/head and immutable receipt; the next head consumes receipt tags `06..07`. `HistoricalRenewalHash = SHA256("HX-EV-HISTORICAL-RENEWAL-HASH-1\0" || 01 || B(exact renewal claim) || B(exact purpose-13 carrier) || B(exact pre-CAS head) || B(exact post-CAS receipt))`. The authority-hash predecessor is the original grant at ordinal one and the immediately prior `HistoricalRenewalHash` thereafter; the storage compare predecessor is absent at ordinal one and the immediately prior receipt's resulting values thereafter. A gap, fork, changed owner, compare mismatch or overlapping different bytes conflicts. Lost acknowledgement queries the deterministic operation ID and same stable head key, authenticates the retained receipt and reuses identical bytes. A delayed owed route may execute only while the latest complete chain is valid and read back with its exact exclusive owner; expiry, unavailable readback or a competing renewal is `ConsumerMembershipFenceUnavailable`, not execution authority.

The replacement mapping is `HX-EV-HISTORICAL-EXECUTION-MAPPING-1\0 || 01 || 0010` (≤16 KiB), with ordered `01` U authenticated tenant, `02..04` U domain/component/topic, `05` U physical subscription, `06` U **old** HandlerRouteId, `07` N **old** accepted membership revision, `08` B32 `HistoricalAcceptedObligationHash`, `09` B32 old EventEffectKey hash, `0a` B32 old global-pin hash, `0b` B32 purpose-13 grant claim-and-carrier hash, `0c` U replacement endpoint identity, `0d` U replacement provider/backend identity, `0e` B32 replacement V3 probe/configuration/**handler-graph** hash, `0f` B32 exact old-provider reconciliation and exclusion-source hash and `10` N exclusive mapping generation. Its key is `historical-execution-mapping:` plus `SHA256("HX-EV-HISTORICAL-MAPPING-KEY-1\0" || 01 || U tenant || U domain || U component || U topic || U old physical subscription || U old HandlerRouteId || N old revision || B32 HistoricalAcceptedObligationHash)`; replacement bytes are values, never key material. The broker membership authority owns one linearizable create-once CAS at this key. Its authenticated CAS receipt includes the exact pre-CAS mapping-record hash, absent prior value, resulting generation/ETag, issuer and commit UTC, and is retained/read back with full mapping bytes. A lost acknowledgement queries this same key and receipt; an identical mapping follows it only after byte-identical comparison of the complete record, old-provider reconciliation, exclusion fence and ownership-CAS evidence, while any changed endpoint/provider/backend/probe/grant or evidence conflicts and may not create another mapping. Before the owner can invoke, it reads every exact-key old provider receipt, in-flight operation and uncertain-commit ledger under the old `EventEffectKey`, atomically installs a cross-provider exclusion fence against any old owner/handler commit, then CAS-owns the mapping generation with the exact signed reconciliation result. The old and replacement providers must jointly enforce that fence on every effect path and verify one shared key/receipt; missing old readback, uncertain effect, unsupported atomic fence, changed owner generation or competing mapping holds without invoking. Completion is CAS-recorded under the same mapping owner and old route-decision key; the replacement cannot reset that decision, issue a new effect key or bypass the old takeover chain. `ReplacementCapabilityHash = SHA256("HX-EV-HISTORICAL-REPLACEMENT-CAP-1\0" || 01 || B(exact replacement V3 probe claim/carrier) || B(exact replacement configuration) || B(exact handler graph and loader closure))` is tag `0e`; tag `08` is the one C2 `HistoricalAcceptedObligationHash`, after reauthenticating its complete purpose-21 result and acceptance-index sources. `OldEffectKeyHash = SHA256("HX-EV-OLD-EFFECT-KEY-1\0" || 01 || B(exact eight-field old EventEffectKey))`; `HistoricalMappingHash = SHA256("HX-EV-HISTORICAL-MAPPING-HASH-1\0" || 01 || B(exact mapping record) || B(exact authenticated mapping CAS receipt) || B(exact ownership-CAS receipt))`; tag `0f` is `SHA256("HX-EV-HISTORICAL-RECONCILIATION-1\0" || 01 || B(exact old-provider receipt and uncertain-operation ledger) || B(exact pre-mapping cross-provider exclusion-fence receipt))`; the ownership-CAS receipt is issued **after** sealing the mapping record, retained separately and authenticated in `HistoricalMappingHash`, never included in tag `0f`. The mapping receipt's installed-record tag hashes **only** the exact pre-CAS mapping record under `SHA256("HX-EV-HISTORICAL-MAPPING-RECORD-1\0" || 01 || B(exact record))`; its generation/ETag then contributes to the ownership CAS and `HistoricalMappingHash`. Purpose-13 grant or complete renewal-chain validity is checked separately at accepted revision and invocation; a mapping record or its digest alone grants no historical authority. Expired/revoked current leases prohibit new acceptance but do not erase an already accepted obligation; unprovable historical authority is `ConsumerMembershipFenceUnavailable` and keeps physical acknowledgement pending.

## C3. Raw ingress, route effects and physical acknowledgement

Every identified-addressed acknowledgement rule in C3 applies identically to authenticated Binary and Structured CloudEvents. Both modes use the same committed handoff key, complete addressed route set, empty-set physical-filter rule and all-route terminal-decision gate; Structured mode's canonical JSON/body and separately transported signed routing headers must verify against the global pin before the handoff can commit. Legacy JSON additionally requires C4's migration evidence. Therefore “identified addressed Binary or legacy JSON” below is inclusive shorthand for identified addressed Binary, identified addressed Structured and legacy JSON; no Structured delivery may bypass the committed handoff, complete-route decisions or empty-set proof.

Replace DTO-only `MapEventStoreDomainEvents` with bounded raw ingress that authenticates Binary or structured data, CloudEvent core, component/topic and `hx-*` application metadata into `VerifiedDeliveryContext` **before** DTO/marker/handler selection. It verifies purpose-02 signature, exact prior pin obligation where old RegistryFingerprint is approved, global Committed MessageId batch root and addressed member proof, fresh authenticated actor source/StoredDigest and current purpose-01 effective route/view. An old purpose-02 pin is valid only under original signed issuance/key interval and exact retained obligation; independently re-evolve the current view under active registry/trust. Missing old key/obligation or current source/view holds, not poison acceptance. DTO `isAdapted`, `verifiedEffectiveEvent` or caller headers never assert authority. The public unsealed six-argument `EventStoreDomainEventContext` and nullable `GlobalPosition` remain source/binary compatible; the additive immutable verified wrapper carries non-null signed global position where required, exact stored/effective provenance, route/digests and private proof copies. Old handlers remain callable only behind a proven effect-safe adapter.

At the authenticated physical membership revision, resolve the **complete** sorted addressed HandlerRouteId set. A valid addressed event with no handler is `HandlerCapabilityMismatch` and retries; a predeclared signed catalog filter may terminalize only its proven out-of-scope route. CAS-stage/read back `HX-EV-BINARY-HANDOFF-1\0 || 01 || 0011`: tags `01..08` U MessageId/tenant/domain/aggregate type/aggregate ID/component/topic/physical subscription ID, `09` N membership revision, `0a..0e` B32 StoredDigest/DeliveryDigest/pinned body hash/pinned attestation hash/route-set hash, `0f` B route set (`u32 count || sorted unique U HandlerRouteId`), `10` U stable delivery OperationId, `11` B32 pinned core/header/transport-rule hash. At most 4,096 routes and 1 MiB complete manifest. Its key hashes component/topic/physical subscription/MessageId; revision, digests and route set are **values** under that one key. Partial staging or changed evidence leaves physical delivery unacknowledged. A committed pointer authorizes the complete set only after all route records and pin read back. Duplicate admission checks global pin/tombstone, actor source, manifest and each route receipt first; another route's receipt never completes this route.

`EventEffectKey` is exactly `(tenant, domain, aggregateType, aggregateId, MessageId, DeliveryDigest, physicalSubscriptionId, HandlerRouteId)`, encoded as `HX-EV-EFFECT-KEY-2\0 || 02 || 0008 || 01 U tenant || 02 U domain || 03 U aggregateType || 04 U aggregateId || 05 U MessageId || 06 B32 DeliveryDigest || 07 U physicalSubscriptionId || 08 U HandlerRouteId`; `EventEffectKeyHash = SHA256("HX-EV-EFFECT-KEY-HASH-2\0" || 01 || B(exact eight-field key bytes))`. The final two fields are the logical-consumer identity from C2: two physical subscriptions reusing one HandlerRouteId select different effect keys, while redelivery to the same physical subscription/route selects the identical key. Provider's canonical precommit `HX-EV-EFFECT-RECORD-2\0 || 02 || 000d` (≤16 KiB) fields `01..08` are that eight-part key; `09` U provider operation ID, `0a` B32 committed effect-result digest, `0b` U provider identity, `0c` B exact backend descriptor and `0d` U mode. It deliberately contains no provider-assigned commit version or ETag. `ReceiptDigest = SHA256(exact complete precommit effect record)` remains the historical receipt-content digest; C3 terminal-decision references use the separately domain-separated postcommit `EffectReceiptHash` below. Authenticate full bytes/readback, not DTO or digest alone.

Within **one** serializable `AtomicStore` transaction, the provider allocates the definitive commit version/ETag, seals `HX-EV-EFFECT-COMMIT-1\0 || 01 || 0009` from those values, and atomically commits the enlisted effects, unique-key precommit record and commit receipt. The receipt has ordered `01` B32 exact precommit effect-record hash, `02` U provider operation ID, `03` B32 route-decision key hash, `04` U provider transaction ID, `05` N actual commit version, `06` U actual ETag, `07` B32 exact committed effect-result digest, `08` U provider authority ID and `09` Q commit UTC. The receipt is not embedded in or required to seal the precommit record.

The provider's authenticated readback is the exact `HX-EV-EFFECT-READBACK-1\0 || 01 || 0012` codec (complete record and authentication carrier ≤16 KiB): `01` U provider identity, `02` U provider authority ID, `03` U mode exactly `AtomicStore` or `ProviderIdempotency`, `04` U provider operation ID, `05` U definitive provider transaction or external-result identity, `06` B exact eight-field `EventEffectKey` bytes, `07` U immutable precommit-record storage key, `08` U committed-effect/result storage key, `09` U route-decision key, `0a` B32 exact complete precommit-record byte hash, `0b` B32 exact committed effect/result byte hash, `0c` B32 exact installed terminal-decision byte hash, `0d` O(N) expected prior generation, `0e` O(U) expected prior ETag, `0f` N positive resulting commit version/generation, `10` U resulting ETag, `11` B32 exact nine-tag `HX-EV-EFFECT-COMMIT-1` byte hash and `12` Q readback UTC. Tags `0d..0e` are absent together only for a create and present together for a compare/update; every U is 1..1,024 bytes, tag `06` is ≤12 KiB and the whole record is preflight under C3's cap. The configured effect-provider authority authenticates these exact bytes with a provider-specific signed carrier or backend transaction receipt whose issuer, mode, operation/transaction scope and trust interval are pinned by the V3 probe; provider DTO serialization is never an identity codec.

`EffectReadbackInstalledHash = SHA256("HX-EV-EFFECT-READBACK-INSTALLED-1\0" || 01 || B(exact precommit record) || B(exact committed effect/result bytes) || B(exact terminal-decision record) || B(exact nine-tag commit receipt))`. The provider seals the readback receipt only after all four inputs and the assigned version/ETag are known, but in the same atomic transaction as their immutable visibility; none of those installed inputs contains the readback receipt, its carrier or `EffectReceiptHash`. The provider then reads the three exact keys named by tags `07..09`, compares their complete bytes, recomputes tags `0a..0c`, authenticates tag `11` and the commit receipt's operation/transaction/result/version/ETag, and returns the retained readback receipt and authentication carrier. `ProviderIdempotency` enforces the same eight-field key on the external effect and atomically creates the same queryable commit and readback receipts with its definitive provider result; a provider unable to bind its idempotent commit and receipts atomically holds before invocation. Before handler invocation query the exact key/record/commit/readback tuple. After crash or uncertain commit query again; only a byte-identical complete tuple finalizes that route without invoking the handler. Changed subscription, route, key, mode, backend, operation/transaction identity, effect or decision bytes, expected/result generation/ETag, authority or authentication carrier conflicts. A standalone marker or a receipt synthesized later from mutable provider state cannot emulate atomic safety. `HandlerCapabilityHold` occurs before effect/ack if the route lacks this contract and its V3 probe.

All C3 effect, route-decision, filtered, route-quarantine and physical-filter records have a 16 KiB complete encoded cap, including domain/version/tag framing; the C4 physical-quarantine receipt has the same cap. Every U field obeys A8's 1,024-byte encoded-value bound, and the effect receipt's backend descriptor B is at most 1,024 bytes. Before A4 Prepared, preflight the worst-case complete encoded record for each planned member/route using full admitted identifiers, provider IDs, backend descriptor, ETag, signed claim and reference lengths; reserve its record slots, effect-provider transaction capacity, B6 scratch and A8 referenced-evidence quota. Before any handler/effect invocation, redo exact-byte preflight for the accepted revision and actual provider descriptor/ETag bound. A provider that cannot atomically store/read back the full receipt and terminal decision under those caps cannot advertise V3 readiness. If a valid admitted route cannot fit, hold before Prepared or before invocation; never commit an effect that cannot be receipted. The retry policy's maximum attempts must also fit the 64 MiB complete referenced-evidence reservation with up to two 16 KiB result observations per attempt plus chain heads, or admission lowers the signed maximum before Prepared. No identifier is truncated or assigned a new public cap.

A route has exactly **one** stable terminal-decision key, `route-decision:` plus lowercase-hex `SHA256("HX-EV-ROUTE-DECISION-KEY-1\0" || 01 || U authenticated tenant || U authenticated C3 handoff key text || U HandlerRouteId)`, independent of attempt ID or outcome. The committed handoff supplies the exact UTF-8 key text (including its namespace), not a digest or provider-local representation; `U` uses draft §4 length framing. Every provider uses those identical bytes to select the same CAS key, and changed scope or key text conflicts. `HX-EV-ROUTE-DECISION-1\0 || 02 || 000d` (≤16 KiB) has ordered `01..05` U component/topic/physical subscription/MessageId/HandlerRouteId, `06` B32 exact handoff hash, `07` B32 global pin hash, `08` U state (`EffectReserved`, `Completed`, `Filtered`, `Quarantined`), `09` O(B32) exact referenced effect/filter/quarantine receipt hash, `0a` O(U) reservation owner ID, `0b` O(N) positive monotonically increasing fence generation, `0c` O(Q) lease expiry UTC and `0d` O(B32) exact latest append-only takeover-record hash. `EffectReserved` has absent receipt hash, present owner/fence/expiry, and a takeover-chain hash only after takeover; `Completed` retains the winning owner/fence, has absent expiry, present receipt and a takeover-chain hash exactly when taken over; `Filtered`/`Quarantined` have absent owner/fence/expiry/reconciliation fields and present receipt. No null stands for an absent field. CAS/readback under one ETag permits absent→`EffectReserved`→`Completed` or absent→`Filtered`/`Quarantined`; an expired reservation may only CAS-renew or CAS-transfer to `EffectReserved` with a higher fence. No terminal state changes. The decision key lives in the effect provider's same linearizable transaction namespace; a two-store sequence unable to enforce the exclusive reservation and completion is unsupported.

Reserve for at most 60 seconds using the provider's authoritative UTC; renewal requires the current ETag, owner and fence before expiry. Every effect invocation carries that fence, and the provider must atomically exclude an older fence from new or late commits. A takeover after expiry first CAS-excludes the old owner, then queries the old fence's exact uncertain effect receipt and all pending commits under the same `EventEffectKey`; it binds the authenticated query/absence result in the append-only chain below. If the old effect committed, finalize its receipt without invoking again. Invocation under the new fence is permitted only when the provider proves that the old fence cannot commit later and that no effect/receipt exists; ambiguous or unavailable reconciliation holds. The old owner may never invoke after exclusion, and a second owner may never invoke concurrently. `AtomicStore` commits effect, receipt and `Completed` decision in one serializable transaction guarded by the live fence. `ProviderIdempotency` uses the reserved exact key for its external effect, queries an uncertain result after crash and finalizes `Completed` only from that authenticated receipt; a reservation never authorizes 2xx. Filter/quarantine CAS requires an absent decision and proved no reservation, including an expired one; timeout does not convert an effect into poison or filtered. Receipt records in separate locations have no terminal authority without the matching decision/readback. Every duplicate verifies the decision's exact handoff, pin, owner/fence history, evidence bytes and referenced receipt; a conflicting terminal outcome holds as an incident.

Each transfer appends `HX-EV-EFFECT-TAKEOVER-1\0 || 01 || 000d` under the **same route-decision key namespace** plus `:takeover:` and checked positive new-fence `N`, with ordered `01` B32 exact route-decision key hash, `02` B32 handoff/pin hash, `03` N old fence, `04` U old owner, `05` U old decision ETag, `06` Q old lease expiry, `07` N new fence, `08` U new owner, `09` B32 exact provider old-owner-exclusion receipt hash, `0a` B32 exact old-key uncertain-effect query/receipt hash, `0b` B32 predecessor takeover-record hash (all zero for the first), `0c` Q provider takeover UTC and `0d` U new decision ETag. The signed/provider-authenticated complete record and exact exclusion/query source images are ≤8 KiB and ≤16 KiB respectively, CAS-create once and read back in the provider's decision transaction. The provider must allocate and expose the new decision ETag inside the same linearizable CAS transaction before sealing tag `0d` of the takeover record, then prove that exact ETag in the authenticated postcommit readback; a provider that cannot do so cannot advertise fenced takeover. The decision's tag `0d` is the **latest complete takeover-record hash**, not a replaceable reconciliation assertion. Its first transfer links from the initial reservation's owner/fence/ETag; every later record must name the immediately preceding record, prior new owner/fence and decision ETag. Verify the full ordered chain from fence 1 to tag `0d`, each old-owner exclusion and uncertain-effect result, exact predecessor hashes, provider ETags and final receipt before invoking or acknowledging. Reserve up to 64 transfers and their ≤2 MiB total record/source evidence before first reservation; a 65th transfer or missing/ambiguous prior record holds the route and requires separately authorized recovery, never chain truncation or a reset fence. An accepted historical route/provider mapping retains this chain with the unchanged `EventEffectKey` through the maximum delivery/rollback horizon.

Takeover tag `02` is exactly `SHA256("HX-EV-EFFECT-TAKEOVER-BIND-1\0" || 01 || B(exact committed C3 binary handoff manifest) || B(exact global MessageId pin) || U tenant || U domain || U aggregateType || U aggregateId || U MessageId || B32 DeliveryDigest || U physicalSubscriptionId || U HandlerRouteId || U accepted providerId || U accepted backendId)`. B uses draft §4's checked four-byte length and hashes the complete retained bytes in streaming order; the scoped identifiers are the authenticated accepted eight-field EventEffectKey and configuration, each within A8's U bound. The accepted provider/backend identity stays fixed across every takeover even if a later mapping uses another provider. Read back the exact handoff, pin, key and accepted configuration, recompute tag `02` for every chain record, and require identical bytes and hash across the chain. A missing old pin/handoff or changed provider identity holds before another invocation.

Physical acknowledgement for an **identified addressed Binary or legacy JSON** delivery requires the committed handoff pointer and **every** addressed route's authenticated durable terminal decision and matching `Completed` effect receipt or permitted `Filtered` proof read back. A separately proven permanently invalid source uses a matching `Quarantined` decision and capture proof below; handoff alone is never a route result. One completed and one failed/unavailable route remains unacknowledged; redelivery resumes only incomplete routes. An authenticated identified empty addressed set is success only under C3's exact signed physical-filter receipt. C4's unidentified physical quarantine follows its separate no-MessageId rule and cannot be presented as a handoff or route result. `InProgress` acquisition needs a persisted fenced lease; current DAPR read-only acquisition is insufficient. Old `Completed`/`Dispatched` markers migrate by CAS only with independent scoped actor plus route-specific receipt/outbox/catalog proof and global-ID inventory; `Dispatched` finalizes from receipt, old `InProgress` retries only with proved idempotency. Ambiguous evidence holds. No-handler, unavailable key/provider, new capability/limit hold, cancellation or pin mismatch never maps to 200. Deterministic authenticated permanent schema/identity poison may be acknowledged **only after** exact-byte AD-31 durable capture/readback or the C4 authenticated broker-owned full-byte reference **and** one durable `Quarantined` decision/receipt for every addressed route. Its distinct canonical receipt is `HX-EV-ROUTE-QUARANTINE-1\0 || 01 || 000a`: `01..05` U component/topic/physical subscription/HandlerRouteId/MessageId, `06` O(B32) StoredDigest, `07` O(B32) DeliveryDigest, `08` B tagged authority reference, `09` B32 exact carrier-byte-and-header hash, `0a` B32 exact authenticated source/retention proof hash. Tag `08` is exactly `00 || U AD-31 capture key || B32 exact AD-31 item/index proof hash` or `01 || U broker immutable full-byte reference ID || B32 exact broker reference proof hash`, enclosed once by `B`; other discriminators, untagged strings and bare hashes are invalid. The `00` verifier decrypts and reads back the complete AD-31 item and index, checking exact bytes, headers, tenant/scope, ETag, proof and retention. The `01` verifier uses the accepted broker authority to resolve and read back the **entire** ≤193 MiB carrier and every header under its immutable ID, then checks signed reference/retention proof, byte-for-byte equality and the horizon. Neither authority's proof is interchangeable with the other. It is ≤16 KiB, keyed by physical delivery plus route ID under the handoff, create-once/read back, and its optional digests cannot be fabricated when parsing failed; the 128 MiB local capture limit never turns a larger structured addressed carrier into an uncloseable poison route. Compare exact source, route set, captured/referenced bytes and retention on duplicate. It records no effect and cannot stand in for `Completed` on a valid event, missing handler or unavailable capability. Only after all decisions, receipts, capture/reference and manifest readback may poison receive 2xx. Capture never permits replay/projection checkpoint advancement. An untrusted carrier is not proven permanent source poison.

An **addressed** `Quarantined` route needs one active **physical retained-object-scoped** complete obligation set before any route decision or 2xx; C4's unidentified physical **disposition receipt** has a separate key, while its storage obligation uses this same canonical object key and head. The canonical physical object ID is the immutable AD-31 capture object key (tag `00`) or broker immutable full-byte object ID (tag `01`), inside its authenticated storage partition and named storage authority. The tagged reference proof hash and generation/ETag are authenticated **values** at that object, never identity or key components. The stable key is `retained-object-obligation:` plus lowercase-hex `SHA256("HX-EV-RETAINED-OBJECT-KEY-1\0" || 01 || U authenticated storage partition || U storage authority ID || u8 authority tag || U canonical physical object ID)`; no handoff key or retry ID enters it. One storage object has exactly one linearizable head and one no-expiry fence even if several committed Binary/legacy handoffs cite it. Different bytes, partition or tagged authority at the same key conflict; changed reference proof follows the object-wide version/CAS chain with authenticated source and full-byte readback, or conflicts. An unproved exclusive-reference claim does not excuse use of the object-wide key. Capacity for up to 128 open entries, all anticipated handoff links and route binds is reserved before the first quarantine decision; a 129th obligation holds before attachment rather than splitting the same object across fences. An AD-31 item/index key or broker reference resolves to exactly one canonical object ID through an immutable signed authority mapping, verified with complete bytes and the storage CAS readback. Distinct IDs may carry identical bytes only with independent fences; two aliases for the **same** object require a signed canonical-ID mapping to this one key. A renewed proof/generation for the same object must traverse this one version/CAS head with full-byte readback or conflict; it cannot create another addressed or unidentified fence. Capture links, purpose-18 sources and every handoff obligation resolve the same canonical object/head.

The canonical-ID authority mapping is exact and precedes every retained-object key lookup. The storage provider first resolves any presented AD-31 item/index key or broker reference to its provider-native immutable object handle under the authenticated partition; this handle is provider-assigned, queryable and unique for one physical stored object, never chosen from carrier bytes or a proof generation. Its only mapping key is `canonical-physical-object:` plus lowercase-hex `SHA256("HX-EV-CANONICAL-PHYSICAL-OBJECT-KEY-1\0" || 01 || U authenticated storage partition || U storage authority ID || u8 authority tag || U provider-native immutable object handle)`. Providers that cannot return and atomically enforce one handle for all aliases of the same object cannot advertise quarantine readiness. The signed `HX-EV-CANONICAL-PHYSICAL-OBJECT-1\0 || 01 || 000f` claim (≤16 KiB) has ordered `01` U partition, `02` U storage authority ID, `03` B the exact one-byte authority tag, `04` U provider-native immutable object handle, `05` U canonical physical object ID, `06` B32 complete retained-body/ordered-header hash, `07` B complete sorted alias/proof set, `08` B32 authority configuration/trust hash, `09` U mapping issuer ID, `0a` B32 predecessor mapping hash (all zero at creation), `0b` N positive contiguous mapping version, `0c` Q signed mapping UTC, `0d` U literal `Canonical`, `0e` O(N) expected prior mapping generation and `0f` O(U) expected prior mapping ETag. The last two are absent only at version one and present together thereafter.

Tag `07` is `u16 aliasCount ||` 1..128 sorted unique entries, each `U alias kind || U exact alias identifier || B32 exact signed authority-proof hash || N proof generation || U proof ETag`; alias kind is exactly `AD31ItemIndex` for tag `00` or `BrokerFullByteReference` for tag `01`. The configured storage authority signs the complete mapping under distinct purpose `2b`, with issuer/SPKI/partition/tag/provider-handle scope, interval and revocation pinned in the storage trust map. Claim, carrier and an authenticated CAS receipt commit atomically at the one mapping key. The receipt names expected prior generation/ETag, exact pre-CAS claim/carrier hash, resulting generation/ETag, authority and commit UTC; `CanonicalPhysicalObjectMapHash = SHA256("HX-EV-CANONICAL-PHYSICAL-OBJECT-HASH-1\0" || 01 || B(exact mapping claim) || B(exact purpose-2b carrier) || B(exact mapping CAS receipt))`. Every update names the immediately prior map hash/version/compare values and preserves partition, authority tag, provider handle, canonical ID and complete carrier hash. A new alias appends its authenticated entry; a refreshed proof replaces only that alias's proof hash/generation/ETag while the predecessor map remains retained. Removal requires separately signed proof that the alias can never reference the object again and that no open obligation names it; otherwise it remains in the full set. Lost acknowledgement reads the same mapping generation and receipt. A competing canonical ID, handle, byte hash, authority/tag, fork, skipped version or same alias with unrelated proof conflicts. All addressed and unidentified fences derive their object key only from the latest verified mapping's partition, authority, tag and canonical ID, and retain the entire map chain; signed capture scope and mutable tagged proof are values verified against that chain, never alternative key material.

The storage authority CAS-installs `HX-EV-ADDRESSED-OBLIGATION-SET-1\0 || 02 || 000b` (≤16 KiB) at that object key: `01` U authenticated storage partition, `02` B exact tagged reference, `03` B32 complete carrier/body/ordered-header hash, `04` B32 signed immutable reference/source hash, `05` O(N) expected prior object generation, `06` O(U) expected prior ETag (both absent only at creation), `07` B complete canonical open-obligation entries, `08` U `NoExpiryUntilClosure`, `09` U storage authority, `0a` Q install UTC and `0b` B32 partition/access-policy hash. Resulting generation/ETag occur only in the atomic post-CAS receipt. This initial record CAS-creates the **one** shared retained-object head; an existing unidentified physical initialization at the same key prevents a second initial record and requires a signed conversion of all obligations under the one head or holds. The first handoff's `AddressedRoutes` entry opens in this initial list; a later handoff must CAS-append its own entry to the same head **before** its capture link or any quarantine decision. The immutable committed handoff contains only its own historical route set and pin; it never claims to bind a future object set. Every handoff independently proves all of its routes against its own post-handoff link, while object readback proves the union of every handoff's open obligations and closures.

The canonical open-list is `HX-EV-CAPTURE-OBLIGATIONS-1\0 || 01 || u16 count ||` 0..128 `B(exact entry)` fields sorted uniquely by `(kind, obligationId)` encoded bytes. Each `HX-EV-CAPTURE-OBLIGATION-ENTRY-1\0 || 01 || 0005` entry is `01` U kind from `AddressedRoutes`, `Retry`, `DelayedDelivery`, `Rollback`, `Backup`, `Incident`; `02` U stable obligation ID; `03` B32 exact authenticated opening-source hash; `04` Q opened UTC; `05` U owning authority. An initial list must be nonempty; a zero-entry later version is legal only with authenticated closure of every prior entry and broker no-future-duty proof. `CaptureEntryHash = SHA256("HX-EV-CAPTURE-ENTRY-HASH-1\0" || 01 || B(exact canonical entry))`; each opening-source hash is `SHA256("HX-EV-CAPTURE-OPEN-SOURCE-1\0" || 01 || B(exact authority record and carrier) || B(exact source readback receipt))`, whose authority and bytes are verified for that entry kind. Each `AddressedRoutes` entry uses one committed handoff key as its unique ID, with the exact handoff/route-set hash and authenticated opening receipt as source, and covers **every** route in that handoff's complete signed set. A shared object retains one distinct entry per handoff; closure of one requires all of that handoff's matching terminal route decisions/receipts and broker no-future-route proof, and cannot remove any other handoff entry. Every other open duty has a separate exact entry. The complete list is ≤12 KiB inside each ≤16 KiB set/version; source records, exact entries and their authority signatures are retained and read back, so a root alone grants no removal. An addition supplies an authenticated opening source and appears in the next full list before its duty becomes active. A removal requires `HX-EV-CAPTURE-OBLIGATION-CLOSE-1\0 || 02 || 0006`: `01` B32 exact entry hash, `02` B exact `InitialObjectAnchor`, `03` B32 authenticated completion-source hash, `04` B32 broker/storage no-future-duty proof hash, `05` Q closure UTC, `06` U closure issuer; its draft §6 P-256/P1363 carrier is signed under distinct capture-closure purpose `27` by the configured AD-31 or broker storage authority. Verify the anchor discriminator and exact initial record/receipt, claim bytes, issuer/SPKI, purpose, signed UTC within the pinned interval, revocation, complete completion/no-future-duty source and byte-identical readback before removing that one entry. The carrier, full source and readback are retained for the whole chain. Closure of one route cannot remove the collective `AddressedRoutes` entry. Unknown kinds, duplicate/unsorted IDs, missing source, unsupported count/byte capacity or an unproved closure hold before quarantine.

The common authenticated storage CAS receipt is `HX-EV-CAPTURE-CAS-RECEIPT-1\0 || 01 || 000a` (≤16 KiB): `01` U stable object key, `02` U unique CAS operation ID, `03` B32 `CaptureInstalledRecordHash = SHA256("HX-EV-CAPTURE-INSTALLED-1\0" || 01 || B(exact **pre-CAS** installed record))`, `04` O(N) expected prior generation, `05` O(U) expected prior ETag, `06` N resulting generation, `07` U resulting ETag, `08` B32 full retained-object bytes hash (including ordered headers for a carrier object), `09` U storage authority ID and `0a` Q commit UTC. `CaptureCasReceiptHash = SHA256("HX-EV-CAPTURE-CAS-RECEIPT-HASH-1\0" || 01 || B(exact authenticated receipt))`; all new CAS-receipt references use this hash after full receipt verification. The provider must atomically commit the record/object fence and persist this receipt under the operation ID, allocating the resulting generation/ETag inside that linearizable transaction. Lost acknowledgement queries the immutable receipt by operation ID; a changed replay conflicts. The selected provider capability is the atomic post-CAS receipt: it cannot place an unknown postcommit ETag inside a pre-CAS signed record or synthesize a receipt later from mutable object state. Set/version readback verifies exact installed bytes, receipt signature or backend authority, prior compare values, resulting generation/ETag, full retained bytes and current object head together; missing atomic receipt or unsupported provider holds. `InitialSetHash = SHA256("HX-EV-ADDRESSED-SET-HASH-1\0" || 01 || B(exact set record) || B(exact storage CAS receipt))`; `AddressedVersionHash = SHA256("HX-EV-ADDRESSED-VERSION-HASH-1\0" || 01 || B(exact version record) || B(exact storage CAS receipt))`. All references to initial set or predecessor version hash below use these formulas, after authenticating both full inputs.

The order is record bytes → `CaptureInstalledRecordHash` → atomic CAS receipt → `InitialSetHash` or `AddressedVersionHash` → next version. No record contains its own post-CAS receipt/hash, and no CAS receipt names a hash that includes that receipt. Apply this identical acyclic order to physical fence/version records and legacy side/attempt records.

Each closure-list value is `u16 count ||` 0..128 `B(item)` fields ordered by closed `CaptureEntryHash`, where `item = B(exact purpose-27 claim) || B(exact purpose-27 carrier) || B(exact completion-source readback receipt)`. Duplicate closure entries, an unclosed removal or a closure unrelated to the preceding open list conflict.

All C3 cross-record B32 fields use full authenticated bytes and the following exact formulas: `RouteDecisionHash = SHA256("HX-EV-ROUTE-DECISION-HASH-1\0" || 01 || B(exact decision record) || B(exact provider CAS receipt))`; `EffectReceiptHash = SHA256("HX-EV-EFFECT-RECEIPT-HASH-3\0" || 01 || B(exact complete immutable precommit effect record) || B(exact authenticated nine-tag provider effect-commit receipt) || B(exact eighteen-tag provider readback receipt) || B(exact provider readback authentication carrier))`; `FilteredReceiptHash = SHA256("HX-EV-FILTERED-RECEIPT-HASH-1\0" || 01 || B(exact filtered receipt) || B(exact predicate claim and carrier) || B(exact decision transcript) || B(exact CAS receipt))`; `RouteQuarantineHash = SHA256("HX-EV-ROUTE-QUARANTINE-HASH-1\0" || 01 || B(exact quarantine receipt) || B(exact tagged-authority full-byte readback receipt) || B(exact CAS receipt))`; `PhysicalFilterHash = SHA256("HX-EV-PHYSICAL-FILTER-HASH-1\0" || 01 || B(exact physical-filter receipt) || B(exact purpose-28 identity claim and carrier) || B(exact filter transcript) || B(exact CAS receipt))`; `CaptureRouteBindHash = SHA256("HX-EV-CAPTURE-ROUTE-BIND-HASH-1\0" || 01 || B(exact route-bind record) || B(exact backend CAS receipt))`. Their keys remain the stable keys named above; every referenced record/carrier/CAS receipt is read back and authority-verified before computing a hash. To avoid a self-reference, the atomic provider transaction writes the complete precommit effect record and `Completed` decision tag `09` as the historical `ReceiptDigest = SHA256(exact complete precommit effect record)`; it does not embed the commit receipt, provider-assigned version/ETag, readback receipt or `EffectReceiptHash`. The transaction then seals the nine-tag commit receipt and eighteen-tag readback receipt from the installed immutable bytes and actual assigned values. Only **after** complete readback does the verifier derive `EffectReceiptHash` and authorize the decision or route bind; a missing, changed or unqueryable commit/readback receipt or authentication carrier holds even if the precommit decision exists. `ProviderIdempotency` follows the same atomic definitive-result receipt and ordered readback rule. The decision verifier requires both its tag-`09` precommit digest and the postcommit `EffectReceiptHash`/provider receipts; neither may be inferred from the other. The C3 route-bind tag `04` uses `RouteDecisionHash`, tag `05` uses the matching one of `EffectReceiptHash`, `FilteredReceiptHash` or `RouteQuarantineHash`; C3 route-decision tag `09` uses the matching `FilteredReceiptHash` or `RouteQuarantineHash`; for `Completed` it uses the precommit `ReceiptDigest` and must additionally verify the postcommit `EffectReceiptHash` and both provider receipts before the state has terminal authority. A bare SHA-256 of a DTO, provider-selected serialization or hash-only proof grants no route decision. The embedded cross-record fields are also fixed: filtered receipt tag `12` is `FilteredDecisionTranscriptHash = SHA256("HX-EV-FILTER-TRANSCRIPT-HASH-1\0" || 01 || B(exact accepted-revision route transcript))`, while physical-filter tag `0e` is `PhysicalFilterDecisionTranscriptHash = SHA256("HX-EV-PHYSICAL-FILTER-TRANSCRIPT-HASH-1\0" || 01 || B(exact accepted-revision physical transcript))`. Route-quarantine tag `09` is `AddressedCarrierHash = SHA256("HX-EV-ADDRESSED-CARRIER-1\0" || 01 || B(exact complete transport body) || u32 orderedHeaderCount ||` each `B(exact original header name) || B(exact original header value))`; its tag `0a` uses the `HX-EV-ADDRESSED-ROUTE-PROOF-1` formula below. The tagged AD-31 reference proof is `SHA256("HX-EV-AD31-REFERENCE-PROOF-1\0" || 01 || B(exact signed item/index record and carrier) || B(exact storage CAS receipt) || B(exact full-byte readback receipt))`; the tagged broker reference proof uses the distinct `HX-EV-BROKER-REFERENCE-PROOF-1\0` domain with the same framed three source classes under broker authority. Compare each full authenticated source, signer, generation/ETag and byte stream before its digest. No alternate bare-hash encoding is accepted.

After the handoff's `AddressedRoutes` entry and identity attachment are installed and CAS/read back, create `HX-EV-ADDRESSED-CAPTURE-LINK-1\0 || 02 || 000b` (≤16 KiB) at `addressed-capture-link:` plus SHA-256 of `U handoff key || B32 exact handoff hash`: `01` U handoff key, `02` B32 handoff hash, `03` B32 full handoff route-set root, `04` B tagged reference, `05` B exact `InitialObjectAnchor`, `06` B32 active object-head CAS-receipt hash at this handoff attachment, `07` N resulting attachment generation, `08` U resulting attachment ETag, `09` B32 complete carrier/header hash, `0a` U storage authority ID and `0b` Q link UTC. The link verifies either initial kind plus the complete extension chain through the attachment generation; that generation must contain this handoff's exact entry/attachment. Its immutable create-once `HX-EV-ADDRESSED-CAPTURE-LINK-CAS-1\0 || 01 || 0007` receipt has `01` U link key, `02` B32 exact link hash, `03` U literal `Absent`, `04` N resulting link generation, `05` U resulting link ETag, `06` U authority and `07` Q commit UTC. `CaptureLinkHash = SHA256("HX-EV-ADDRESSED-CAPTURE-LINK-HASH-2\0" || 02 || B(exact link) || B(exact link CAS receipt))`. The corresponding `00` retained-object forward record is required before a route quarantine decision.

Each route-quarantine tag `0a` is `SHA256("HX-EV-ADDRESSED-ROUTE-PROOF-2\0" || 02 || B(exact permanent-poison proof) || B(exact link and link CAS receipt) || B(exact InitialObjectAnchor and initial record/receipt) || B(each complete extension/version and CAS receipt through this attachment) || B(exact addressed forward record and receipt) || B(exact full-byte readback receipt) || U HandlerRouteId)`. For every route, CAS-create `HX-EV-ADDRESSED-CAPTURE-ROUTE-BIND-1\0 || 02 || 0007`: `01` B32 exact capture-link hash, `02` B exact `InitialObjectAnchor`, `03` U HandlerRouteId, `04` B32 exact terminal route-decision hash, `05` B32 exact matching completed/filtered/quarantined receipt hash, `06` B32 committed handoff hash and `07` U receipt authority ID. It is backend-authenticated and read back with the exact decision/receipt. A completed or filtered decision made before capture is linked forward only here; a quarantined decision also binds the link and `00` forward record through its route proof. Before 2xx, enumerate the canonical handoff route set and require exactly one bind per route, all naming the same link/anchor/route root/reference and active chain. Missing link/bind/forward record, a route absent from the handoff, a conflicting reference or changed earlier decision holds. Preflight one link/receipt, one forward record/receipt and at most 4,096 route binds before the first quarantine decision.

To change duties, CAS-append `HX-EV-ADDRESSED-OBLIGATION-VERSION-1\0 || 01 || 0009` (≤16 KiB) under the same storage key plus contiguous version: `01` B32 initial set hash, `02` N version, `03` B32 prior version hash (initial set hash at version one), `04` N expected prior generation, `05` U expected prior ETag, `06` B complete **full** current open-list, `07` B exact list of `B(signed closure record and source receipt)` for entries removed at this version, sorted by the closed entry hash (empty if none), `08` U `NoExpiryUntilClosure`, `09` Q version UTC. The storage CAS atomically advances the object/head and persists a common post-CAS receipt whose tag `03` names only the exact pre-CAS version-record hash and whose later tags contain resulting generation/ETag; version `n+1` names version `n` and consumes its resulting compare values. Every prior open entry is present in the new full list unless its individually authenticated closure is in tag `07`; every addition has its opening source. A closed entry's `(kind, obligationId)` never reappears in a later list, version, extension or identity attachment, and no entry is added once the object's fence is inactive or expired; a later duty needs a new entry with its own opening source on an active fence. The initial object identity and each immutable handoff capture link never change; later handoff entries enlarge the object-wide union before their links are created. Earlier receipts retain the immutable initial link/set and verify **every** complete version, closure, receipt and full list through the active storage head rather than demand their initial ETag equal the current one. Every original or duplicate poison 2xx reads back the exact retained body and all ordered headers, active no-expiry fence, all open entries and closure proofs, handoff/link, and every addressed route decision/receipt under the current generation/ETag. Missing bytes, partial set, a gap, stale or expiring fence holds non-2xx. Storage atomically blocks expiry, deletion, key retirement and quota refund until every obligation closes with independent proof and no new delivery can arise; a calendar horizon or promised renewal is insufficient.

The catalog filter predicate is an independently signed, accepted-revision claim, not a mutable catalog lookup. `HX-EV-CATALOG-FILTER-1\0 || 01 || 0011` (claim plus signature carrier ≤4 KiB) uses draft §4 ordered tags: `01` U issuer ID; `02..05` U domain/component/topic/physical subscription; `06` U literal `Route` or `Physical`; `07` O(U) HandlerRouteId (present only for `Route`, absent only for `Physical`); `08` N positive accepted membership revision; `09` B32 accepted membership-claim hash; `0a` B32 exact accepted route or physical-filter configuration hash; `0b` B32 accepted RegistryFingerprint; `0c` B32 accepted transform implementation/manifest hash; `0d` U literal `HX-EV-SELECTOR-1`; `0e` B exact expression (≤2 KiB); `0f` U literal `HX-EV-FILTER-INPUT-1`; `10..11` Q issued/expiry UTC. The draft §6 carrier signs these **exact claim bytes** with distinct purpose `14` and the accepted revision's named catalog-filter authority/issuer, not an event, membership or historical-grant key. Verify signature, purpose, issuer/SPKI, scope, accepted revision/configuration, broker UTC in `[issued,expiry)` at acceptance, and signed revocation state before filtering; later revocation or missing historical trust proof holds an owed route rather than reevaluating under a new claim.

The only admitted expression language is `01 || u16 rowCount ||` 1..64 rows, each `U tenantId || U domain || U canonicalEventType || I minimumVersion || I maximumVersion`, with positive inclusive bounds ≤1024 and minimum ≤maximum. Rows are sorted uniquely by their complete encoded bytes; no wildcard, regex, host callback, locale, clock or implicit type alias exists. Evaluation is the Boolean OR of exact ordinal UTF-8 equality for the first three fields and inclusive integer comparison for version. `Filtered` requires that Boolean to be false. The exact accepted-revision input is `HX-EV-FILTER-INPUT-1\0 || 01 || 0007` with ordered `01..03` U tenant/domain/accepted-effective canonical event type, `04` I accepted-effective version (1..1,024, as C1's payload version; any other value holds rather than filters), `05` B32 authenticated original StoredDigest, `06` B32 accepted RegistryFingerprint and `07` B32 exact accepted transform implementation/manifest hash. It is retained as bytes with source/transform proof before any filter decision; the claim's schema ID and transform hash must match it. The input hash is SHA-256 of those **complete bytes**. Only authenticated reconstruction from the original source and the retained, exact accepted-revision transform bytes may replace a missing input, with byte-identical readback; unknown language, schema, transform or claim bytes hold. The route and physical-filter transcripts retain the exact claim, input, evaluation result and source proof; their receipt hashes bind those retained bytes. Check the complete 4 KiB signed-claim carrier and 16 KiB receipt capacities before accepted-revision activation; an oversized valid catalog configuration holds rather than truncating a claim or input. Current evolution cannot change an accepted filter decision.

Ordinary expiry after a route was accepted does not revoke its historical filter decision: the accepted broker receipt retains the signed claim, acceptance UTC, key/interval proof and exact predicate/input/transform bytes until the owed route closes. A delayed route decision verifies that the claim was valid **at acceptance**, not that delivery occurs before its expiry. Explicit later key revocation, missing accepted-time proof or changed retained bytes holds the route; current catalog settings never classify that already accepted delivery. Physical filtering for an empty accepted set uses the same historical-time rule.

`Filtered` has one distinct, durable, effect-free receipt: `HX-EV-FILTERED-RECEIPT-1\0 || 02 || 0014`, with ordered tags `01..08` equal to the exact eight `EventEffectKey` fields and `09..0a` U component/topic, `0b` N accepted membership revision, `0c` B32 handoff route-set hash, `0d..0e` B32 pinned body/attestation hashes, `0f` B exact purpose-specific signed catalog predicate claim, `10` N predicate/route revision, `11` B32 authenticated **accepted-revision** source/view proof hash, `12` B32 exact decision-transcript hash, `13` U literal `Filtered`, `14` B32 exact predicate-input hash. The complete record is ≤16 KiB; a separately retained ≤64 KiB transcript binds full source/pin, selected event type/version, accepted RegistryFingerprint/transform, exact effective predicate input bytes, catalog route identity, predicate bytes and deterministic out-of-scope decision. The accepted membership revision pins both predicate **and input**. Current evolution cannot silently substitute a later effective view; if the original input is unavailable, historical reconstruction is permitted only from authenticated original source and retained accepted-revision registry/transform implementation bytes plus a matching signed proof, otherwise hold. The signed catalog claim fixes predicate bytes, route revision, scope and validity at acceptance. Its receipt key is the C3 handoff key plus `U HandlerRouteId` and `filtered:`, independent of attempt ID. CAS create-once, authenticate the retained acceptance-time signed claim, broker UTC interval and trust proof at the accepted membership revision, plus current revocation state and exact transcript/source/input, then read back complete bytes and referenced proof before proposing the matching `Filtered` route decision. Changed pin, subscription, route, revision, input or decision conflicts. `Filtered` authorizes no handler/effect, marker completion by itself or checkpoint; a failed handler cannot be relabeled filtered.

An empty addressed set requires `HX-EV-PHYSICAL-FILTER-1\0 || 01 || 0010` (≤16 KiB), keyed by `physical-filter:` plus SHA-256 of `U component || U topic || U physical subscription || U stable delivery OperationId || U MessageId`, never broker attempt ID. Ordered tags are `01..05` those five U values, `06` N accepted membership revision, `07..08` B32 exact pinned body/attestation hashes, `09` B32 authenticated source/StoredDigest hash, `0a` B32 empty canonical route-set hash, `0b` B exact signed accepted-revision catalog predicate claim, `0c` N predicate/route revision, `0d` B32 accepted-revision predicate-input hash, `0e` B32 full decision-transcript hash, `0f` U literal `Filtered`, `10` B32 `FilterAcceptedSourceHash` from the first definitive C2 Accepted result and immutable broker delivery-log entry below. Its retained transcript proves the same accepted-revision source/input and deterministic physical out-of-scope predicate; no current route state substitutes. CAS create-once and authenticate/read back exact claim, input, transcript, pin, source, empty route set and broker receipt before 2xx. A duplicate with changed bytes, revision or proof conflicts. No unauthenticated empty set, status name alone or filter receipt lacking the matching decision authorizes physical acknowledgement.

The stable delivery OperationId in the physical-filter key and tag `04` is derived from C2's exact first definitive Accepted result and the single current accepted-delivery codec below. `HX-EV-ACCEPTED-DELIVERY-LOG-1\0 || 02 || 000d` (≤16 KiB) has exactly these ordered fields: `01` U authenticated tenant, `02` U domain, `03` U component, `04` U topic, `05` U destination ID (C1's canonical `destinationId`), `06` U physical subscription ID, `07` U broker-log partition, `08` U immutable physical delivery-log ID, `09` N positive accepted membership revision, `0a` N positive immutable broker delivery-log generation, `0b` B32 `HistoricalAcceptedObligationHash`, `0c` B32 `AcceptedImageHash` and `0d` B32 exact broker acceptance-index record-and-readback hash. Every U is 1..1,024 bytes. `AcceptedImageHash = SHA256("HX-EV-ACCEPTED-IMAGE-1\0" || 01 || B(exact accepted rendered body) || B(exact complete accepted header image))`. Tag `0b` is always the one C2 formula over the exact purpose-21 claim/carrier plus acceptance-index record/readback; codec version `01` and the historical tag-`0a` `ResultObservationHash` interpretation are superseded and have no current authority. The accepted-revision broker delivery authority signs the exact thirteen-field claim under purpose `28`, with issuer/SPKI, tenant/destination/subscription/partition scope, interval and revocation pinned in the accepted revision's broker trust map.

The create-once log key is `accepted-delivery-log:` plus lowercase-hex `SHA256("HX-EV-ACCEPTED-DELIVERY-LOG-KEY-2\0" || 01 || U tenant || U domain || U component || U topic || U destination ID || U physical subscription || U broker-log partition || U immutable physical delivery-log ID)`; broker attempt ID is never an input. The broker-selected log ID is discoverable only through `accepted-delivery-index:` plus lowercase-hex `SHA256("HX-EV-ACCEPTED-DELIVERY-INDEX-KEY-1\0" || 01 || B32 HistoricalAcceptedObligationHash || U tenant || U domain || U component || U topic || U destination ID || U physical subscription || U broker-log partition)`. In both keys, as in log tag `05` and index tag `06`, `U destination ID` is C1's canonical `destinationId` recomputed from the pinned outbox intent; a writer-selected, display or broker-assigned destination cannot select either key. `HX-EV-ACCEPTED-DELIVERY-INDEX-1\0 || 01 || 000d` (≤16 KiB) has ordered `01` B32 `HistoricalAcceptedObligationHash`, `02..08` U tenant/domain/component/topic/destination ID/physical subscription/partition, `09` U immutable physical delivery-log ID, `0a` N the same positive broker delivery-log generation as log tag `0a`, `0b` B32 exact purpose-28 log claim-and-carrier hash, `0c` B32 deterministic atomic bundle operation hash and `0d` U broker delivery authority. `AcceptedDeliveryBundleOperationHash = SHA256("HX-EV-ACCEPTED-DELIVERY-BUNDLE-OP-1\0" || 01 || U reverse-index key || U accepted-log key || B32 HistoricalAcceptedObligationHash || B32 log claim-and-carrier hash)`; its lowercase hex is the bundle operation ID. The same purpose-28 authority signs the exact index claim and retains both carriers. No pre-CAS claim contains the later bundle receipt or resulting record ETag.

Reverse index and log commit under one exact `HX-EV-ACCEPTED-DELIVERY-BUNDLE-CAS-1\0 || 01 || 000c` receipt: `01` U reverse-index key, `02` U accepted-log key, `03` U deterministic bundle operation ID, `04` B32 exact index claim-and-carrier hash, `05` B32 exact log claim-and-carrier hash, `06` U literal `Absent/Absent`, `07` N positive resulting reverse-index record generation, `08` U resulting reverse-index ETag, `09` N positive resulting accepted-log record generation, `0a` U resulting accepted-log ETag, `0b` U broker delivery authority and `0c` Q commit UTC. Receipt tag `03` is the lowercase-hex rendering of index tag `0c`. The provider atomically installs both exact claims/carriers and this backend-authenticated immutable receipt; neither signed claim contains its resulting record generation/ETag. `AcceptedDeliveryBundleReceiptHash = SHA256("HX-EV-ACCEPTED-DELIVERY-BUNDLE-CAS-HASH-1\0" || 01 || B(exact twelve-tag receipt))` is retained beside both records and consumed by `FilterAcceptedSourceHash`, not embedded back into either pre-CAS claim. Readback verifies both keys, claims, carriers, operation hash, record generations/ETags and the broker delivery-log generation independently. A different ID, generation, scope, destination, obligation, accepted image, acceptance index or carrier at either key conflicts before a second log or filter OperationId exists. Lost acknowledgement queries the reverse key first, authenticates the one bundle receipt and follows its exact log ID; a broker unable to provide this atomic bundle is not empty-route-filter ready.

`FilterAcceptedSourceHash = SHA256("HX-EV-PHYSICAL-FILTER-ACCEPTED-2\0" || 01 || B(exact first Accepted result claim) || B(exact purpose-21 carrier) || B(exact acceptance-index record) || B(exact authenticated acceptance-index readback receipt) || B(exact signed reverse-index claim) || B(exact purpose-28 reverse-index carrier) || B(exact signed thirteen-field log claim) || B(exact purpose-28 log carrier) || B(exact twelve-tag atomic bundle-CAS receipt))`. `StableFilterOperationId` is canonical lowercase hex of `SHA256("HX-EV-PHYSICAL-FILTER-OP-2\0" || 01 || B32 FilterAcceptedSourceHash || U exact committed C3 handoff key text)`. C3 physical-filter receipt tag `10` and purpose-28 identity tag `05` equal this source hash. The broker signs `HX-EV-PHYSICAL-FILTER-IDENTITY-1\0 || 01 || 0008` under purpose `28`: tags `01..03` U component/topic/subscription, `04` U derived OperationId, `05` B32 `FilterAcceptedSourceHash`, `06` B32 handoff hash, `07` N accepted membership revision and `08` Q Accepted UTC. Before its create-once CAS, verify and retain the complete purpose-20 attempt, purpose-21 result/carrier, purpose-22 head, acceptance-index record/readback, exact reverse-index and log claims/carriers, atomic bundle receipt and handoff. Redelivery resolves the reverse index before the log and reproduces the same source hash/OperationId; a bare log ID, Python/local tuple rendering, broker retry token or superseded `PHYSICAL-FILTER-OP-1` bytes has no authority.

Every retained-object head has one immutable discriminated initial anchor used by capture links, route proofs, closure records, purpose-18 retention and full readback: `InitialObjectAnchor = 00 || B32 InitialSetHash || B32 CaptureCasReceiptHash` for `AddressedInitial`, or `01 || B32 PhysicalFenceHash || B32 CaptureCasReceiptHash` for `PhysicalInitial`, enclosed exactly once by `B` when stored in a tagged codec. Other discriminators, a mixed extension presented as an initial anchor or a hash without the exact initial record and receipt are invalid. The anchor never changes after the first CAS. A physical-first→addressed join keeps discriminator `01`; the addressed capture link and every route proof accept and verify that physical initial record/source plus the complete extension chain. An addressed-first→unidentified join keeps discriminator `00`; purpose-18 uses the extension-backed retention variant below and never demands a forbidden second physical initial fence. All closures and 2xx readback start from this anchor, then traverse every exact common CAS receipt and extension through the current head.

When a new delivery kind joins, its pre-CAS identity is `HX-EV-CAPTURE-IDENTITY-ATTACHMENT-2\0 || 02 || 0009` (≤16 KiB): `01` U kind exactly `Addressed` or `Unidentified`, `02` U stable handoff key or stable physical delivery ID, `03` B32 exact committed handoff hash or purpose-16 `PhysicalIdentityHash`, `04` O(B32) exact purpose-1b capture-scope claim-and-carrier hash (absent for `Addressed`, present for `Unidentified`), `05` O(B32) exact retention-opening evidence hash (absent for `Addressed`, present for `Unidentified`), `06` B32 latest purpose-2b canonical-object mapping hash, `07` B32 exact opening `CaptureEntryHash`, `08` B exact `InitialObjectAnchor` and `09` B32 exact retained carrier/body-and-ordered-header hash. `RetentionOpeningHash = SHA256("HX-EV-RETENTION-OPENING-1\0" || 01 || B(exact tagged reference and full-byte readback receipt) || B(exact no-expiry storage authority/configuration claim) || B(exact purpose-18 issuer authorization))`; all inputs exist and authenticate before extension CAS, but it is not the later purpose-18 source. `IdentityAttachmentHash = SHA256("HX-EV-CAPTURE-IDENTITY-ATTACHMENT-HASH-2\0" || 02 || B(exact attachment))`. The attachment contains no capture-link, purpose-18 claim/carrier, physical-quarantine receipt or other future bytes. A later delivery sharing the object appends its own attachment and entries; it never replaces the original initial record/source, borrows another delivery's scope or collapses two physical identities.

The first cross-kind transition and every later mixed-kind update use signed `HX-EV-RETAINED-OBJECT-EXTENSION-1\0 || 01 || 000f` (fifteen fields, ≤16 KiB) at the existing canonical retained-object key: `01` U exact stable object-key text, `02` N positive contiguous extension ordinal, `03` U predecessor kind exactly `AddressedInitial`, `PhysicalInitial` or `MixedExtension`, `04` B32 authenticated immediate predecessor head hash, `05` N expected prior generation, `06` U expected prior ETag, `07` B complete current canonical open-obligation list, `08` B sorted unique new opening entries with their complete authority claims/carriers/readback receipts, `09` B sorted closure list using C3's exact closure codec, `0a` B32 latest canonical-object mapping hash, `0b` B32 complete retained-byte/header hash, `0c` B sorted unique complete identity attachments, `0d` U literal `NoExpiryUntilClosure`, `0e` U storage issuer and `0f` Q extension UTC. The configured storage authority signs the exact record under purpose `2c`, with issuer/SPKI/partition/object scope, interval and revocation pinned in the storage trust map. The common post-CAS receipt atomically commits the extension, full obligation union, new attachments and retained object, names only the pre-CAS extension hash plus tags `05..06`, and supplies resulting generation/ETag. `RetainedObjectExtensionHash = SHA256("HX-EV-RETAINED-OBJECT-EXTENSION-HASH-1\0" || 01 || B(exact extension) || B(exact purpose-2c carrier) || B(exact common post-CAS receipt))`; the next extension consumes this hash and the receipt's resulting compare values. The first extension preserves every predecessor entry and the initial anchor, adds the joining kind's complete entries/attachment in that same linearizable CAS, and leaves the original initial record/source byte-identical. Once mixed, all additions, removals, proof refreshes and later deliveries use this extension codec, never either single-kind version codec.

Each attachment gains later evidence only through create-once `HX-EV-RETAINED-OBJECT-FORWARD-1\0 || 01 || 0008` (≤16 KiB), keyed by lowercase-hex `SHA256("HX-EV-RETAINED-OBJECT-FORWARD-KEY-1\0" || 01 || U stable object key || U attachment kind || U attachment stable identity)`: `01` U stable object key, `02` B32 `IdentityAttachmentHash`, `03` B32 exact extension hash that installed it, `04` B exact `InitialObjectAnchor`, `05` B one-byte discriminator plus B32 target hash (`00 || CaptureLinkHash` for `Addressed`, `01 || PhysicalQuarantineReceiptHash` for `Unidentified`), `06` O(B32) exact purpose-18 source hash (absent only for `Addressed`), `07` U storage authority and `08` Q forward-record UTC. Its backend-authenticated CAS receipt names the exact pre-CAS record hash, absent prior value, resulting generation/ETag, authority and commit UTC. The addressed record is created after its capture link and before a quarantine decision can authorize 2xx; the unidentified record is created after purpose-18 and the physical-quarantine receipt, but before physical 2xx. An identical lost acknowledgement follows the same forward key/receipt; a second target, changed attachment/extension/anchor/source or wrong discriminator conflicts. Route proofs and physical receipt readback verify their exact forward record. This forward-only relationship removes every immutable attachment/link cycle.

For an unidentified duty installed by extension, purpose-18 uses `HX-EV-PHYSICAL-RETENTION-1\0 || 02 || 0009` with the same tags `01..08` as C4 and tag `09` changed from B32 to `B RetentionAnchor`: `00 || B32 PhysicalFenceHash` for physical-initial, or `01 || B32 RetainedObjectExtensionHash || B32 IdentityAttachmentHash` for extension-backed retention. The exact tagged value is enclosed once by `B`. The purpose-18 authority signs only after the referenced initial fence or extension and full-byte readback exist; therefore the source is acyclic and does not occur inside its attachment. `PhysicalRetentionSourceHash = SHA256("HX-EV-PHYSICAL-RETENTION-HASH-2\0" || 02 || B(exact purpose-18 claim) || B(exact carrier))`. The later physical receipt and forward record bind this source. Lost extension acknowledgement queries the deterministic operation ID derived from stable object key, ordinal and pre-CAS extension hash. A gap, stale compare, noncanonical union, missing source/attachment/forward record or attempt to install the other initial codec holds before quarantine or 2xx.

## C4. Legacy handoff, capture and safe diagnostics

The exact legacy manifest schema is `HX-EV-LEGACY-HANDOFF-1\0 || 01 || 0017` with these ordered draft §4 values, superseding the grouped `01..0d` summary below: `01` U component, `02` U topic, `03` U physical subscription ID, `04` N authenticated historical membership/configuration revision, `05` U MessageId, `06` U tenant, `07` U domain, `08` U aggregate type, `09` U aggregate ID, `0a` N aggregate sequence, `0b` N authenticated global position, `0c` B32 StoredDigest, `0d` N exact original JSON byte length, `0e` B32 exact received JSON byte hash, `0f` B32 exact original CloudEvent core/ordered-header identity hash, `10` B32 canonical decoded stored-event/readable-payload/protection/core identity hash, `11` B complete sorted historical route set, `12` U stable handoff OperationId, `13` B32 shared global binary-pin hash, `14` B32 exact binary delivery-body hash, `15` B32 exact purpose-02 attestation hash, `16` B exact immutable send-intent bytes, and `17` B32 authenticated encrypted first-variant side-record hash. Every N is checked nonnegative and within the imported bound; every U/B is length-framed once. The verifier compares all 23 exact tag/type/value triples, so scope and event identity cannot be encoded by a writer-selected composite.

The 64-variant limit is enforced by one handoff-scoped linearizable ledger, not by counting independent hash-keyed attempt records. `HX-EV-LEGACY-VARIANT-ENTRY-1\0 || 01 || 0008` has ordered `01` U stable handoff key, `02` N contiguous ordinal 1..64, `03` B32 exact attempt-key hash, `04` B32 exact attempt-record hash, `05` B32 exact protected variant-side hash, `06` B32 exact attempt-side-link hash, `07` B32 predecessor entry hash (zero only at ordinal one) and `08` Q storage commit UTC. Its reverse key is `legacy-variant-index:` plus lowercase-hex `SHA256("HX-EV-LEGACY-VARIANT-INDEX-KEY-1\0" || 01 || U stable handoff key || B32 exact attempt-key hash)` and maps one exact attempt to one immutable ordinal/entry.

`HX-EV-LEGACY-VARIANT-HEAD-1\0 || 01 || 0008` contains `01` U stable handoff key, `02` N checked variant count, `03` B32 latest entry hash, `04` B32 previous authenticated head hash (zero at first), `05` O(N) expected prior generation, `06` O(U) expected prior ETag, `07` U storage authority and `08` Q head UTC. Tags `05..06` are absent together only for the first CAS and present together thereafter; resulting generation/ETag occur only in `HX-EV-LEGACY-VARIANT-CAS-1\0 || 01 || 0009`: `01` U stable handoff key, `02` U deterministic CAS operation ID, `03` B32 exact pre-CAS bundle hash, `04` O(N) expected generation, `05` O(U) expected ETag, `06` N resulting generation, `07` U resulting ETag, `08` U storage authority and `09` Q commit UTC. The operation ID is derived from handoff key, proposed ordinal and exact pre-CAS bundle hash.

For a new exact attempt, one storage transaction CAS-compares the variant head and atomically creates the reverse index, contiguous entry, `HX-EV-LEGACY-ATTEMPT-1`, protected variant-side object/metadata, attempt CAS receipt, side CAS receipt, attempt-side link, new head and immutable bundle receipt. Ordinal one also binds manifest tag `17`; later ordinals preserve it. Duplicate lookup starts at the reverse key and compares the complete attempt/body/core/headers/protected side/link/head bytes. Lost acknowledgement queries the deterministic operation ID and reverse key, then follows the retained receipt; identical bytes reuse the ordinal. Two writers observing count 63 compete on the same head ETag, so only one ordinal 64 bundle can commit and the loser follows it or holds; count 64 rejects every distinct sixty-fifth attempt as `LegacyHandoffCapacityHold`. Any provider that cannot atomically reserve the ordinal with all attempt/side evidence holds before writing any partial variant or acknowledging the carrier. These atomic bundle rules supersede any later prose that could otherwise be read as permitting separate visible attempt, side and link commits.

Queued flat JSON is a separately selected ingress mode. Authenticate original broker component/topic/physical subscription/configuration revision, exact body/core/headers and original publication/outbox, then trusted source lookup by scoped MessageId. Derive the **historical complete** logical route set; current membership or broker attempt ID cannot fill a missing route. A one-time JSON→binary migration is permitted only with independent proof of **no prior binary pin/send**. If an authenticated prior binary pin already exists, reuse its exact bytes only after matching original JSON source, historic route set and send intent; an ambiguous prior send or pin conflicts/holds without a second pin. Under global MessageId CAS, install or reuse that one binary pin/shared send intent and `HX-EV-LEGACY-HANDOFF-1\0 || 01 || 0017` manifest plus every route record under one committed batch pointer. Handoff OperationId encodes component/topic/physical subscription/MessageId/original revision; per-route key adds HandlerRouteId. Manifest tags `01..0d` bind component/topic/subscription/revision/MessageId/scope/event key/sequence/StoredDigest/original JSON length; `0e` hashes **exact received JSON bytes**, `0f` binds exact original core/header identity, `10` hashes canonical decoded stored event/readable payload/protection/core identity, `11` complete sorted route set, `12` OperationId, `13..15` shared binary pin/body/attestation hashes, `16` exact immutable send intent, `17` authenticated encrypted original-body side-record hash. Manifest ≤2 MiB, send intent ≤1 MiB, ≤4,096 routes, original raw body ≤128 MiB and complete encrypted side record ≤193 MiB as specified below, checked before allocation. Whitespace may vary only when each exact attempt and all canonical decoded fields independently authenticate. Changed source, JSON content, route set, side record, revision or pin is `LegacyHandoffConflict` with no second effect. The old JSON physical delivery remains **unacknowledged** after handoff staging/readback. Acknowledge it only after the exact shared binary send has durable broker acceptance, side record/manifest/**all** route records and pin/send intent read back, **and every addressed route** has a durable terminal decision with authenticated `Completed`/`Filtered` receipt (or C3's capture-backed/broker-referenced `Quarantined` decision and receipt for proven permanent poison). No original JSON ack is inferred from merely creating a route record. Crash before pointer commit or before the last route result leaves JSON unacknowledged; after all results, redelivery reuses the same pin and receipts and only then acknowledges. A binary duplicate caused by redelivery uses the same per-route receipts and cannot create another effect.

Dead-letter parser accepts verified Binary/`data_base64` and legacy structured `data` with strict mode/size rules. It assigns replay-safe identity only after attestation and pinned transport/body/header verification; malformed identity gets only a support-safe unidentified hash, never an identified replay claim. AD-31 capture streams at most 128 MiB of raw body plus exact bounded headers into authenticated encrypted durable storage under the verified tenant scope for identified events or the broker-signed isolated physical capture scope for unidentified carriers, binding exact bytes, hash, scope/reason, retention horizon and actor index under CAS; read back all exact decrypted bytes/index before HTTP 200. A structured carrier above local capture size can be addressed poison only if the route-quarantine receipt binds a broker-owned immutable **full** carrier/header reference with authenticated byte-for-byte readback and retention beyond retry/rollback/incident obligations. If that primitive is unavailable, readiness must constrain broker admission so a >128 MiB structured carrier cannot become an addressed delivery; any unexpected carrier holds non-2xx. A malformed or over-cap carrier with no authenticated event identity or addressable route set follows a **separate physical-ack path with no MessageId or C3 handoff**. It can receive physical quarantine only when the broker proves its exact full bytes/header hash, immutable physical subscription, permanent nonadmissibility and durable exact-byte retention. The bounded `HX-EV-PHYSICAL-QUARANTINE-1\0 || 01 || 0009` receipt has `01..03` U component/topic/physical subscription, `04` B32 exact full transport byte-and-header hash, `05` B tagged authority reference, `06` B32 exact retention/readback proof hash, `07` U stable reason code, `08` U broker-signed stable physical delivery ID and `09` B32 broker nonadmissibility/fence proof hash; ≤16 KiB, create-once/read back before 2xx. Its tag `05` uses C3's exact `00 || U AD-31 key || B32 item/index proof hash` or `01 || U broker full-byte reference ID || B32 broker proof hash` inside one `B`, and the corresponding authority-specific full-byte/header readback verifier. Untagged or mismatched authority proof holds. It carries no MessageId, route completion or replay-safe identity and is unavailable if a valid addressed route might exist. Its 2xx rule is exact signed historical physical-scope/no-route proof, installed broker no-future-route fence, complete retained body and headers under the active C4 no-expiry storage obligation, then create-once physical receipt and full readback; a failed proof remains non-2xx. No handoff pointer or fabricated route decision is required or permitted on this path. Missing full-byte/retention/nonadmissibility proof, capacity or provider readback returns retryable non-2xx and holds activation; finite retries alone never prove quarantine. AD-31 capture proof is separate from `RawCorruptDisposition`, which closes inventory only and never lets replay pass corrupt history. Retain quarantine bytes/keys/source/pin/receipts through replay, rollback and incident obligations; deletion/quota refund require fenced authenticated absence. Diagnostics disclose access-controlled scope, sequence, size/bound, stored/effective version, readable/protection state, pin/lease/receipt/queue lifecycle and typed reason, never payload, secret, key alias, CLR identity, provider internals or stack.

For a whitespace-varied JSON redelivery, the first `HX-EV-LEGACY-HANDOFF` manifest and its tag-`17` original side record remain immutable; its tag-`0e` is the **first** exact JSON attempt hash, not a demand that all later raw attempts equal it. Each admitted exact attempt is independently authenticated and CAS-recorded as `HX-EV-LEGACY-ATTEMPT-1\0 || 01 || 000b`: `01..04` U component/topic/physical subscription/stable handoff OperationId, `05` N historical membership revision, `06` B32 exact body hash, `07` B32 exact core/header hash, `08` B32 canonical decoded source/readable/protection identity hash, `09` B32 first manifest hash, `0a` B32 route-set hash, `0b` B32 binary pin hash. Its stable key is the handoff key plus hashes of **exact** raw body and core/headers; a hash match requires full-byte encrypted side-record comparison. Create-once/readback binds each attempt's original bytes, core/header evidence, canonical source, route set and one binary pin before any receipt reuse or acknowledgement. At most 64 distinct attempts per handoff are retained; a new variant beyond that bound holds as `LegacyHandoffCapacityHold` without an effect or 2xx. Identical attempts reuse their record. Semantically equal whitespace may vary only when every exact attempt passes source and header authentication and yields the same canonical identity, route set and pin; changed decoded content, source, headers, revision or pin is `LegacyHandoffConflict`. The previous paragraph's changed-side-record conflict applies to changing the **first** side record or to any attempt that fails this binding. A matching authenticated prior binary pin follows the same attempt check and reuses its exact bytes; a conflicting pin is `LegacyHandoffConflict`, and unknown prior send authority holds.

Each first or whitespace-varied exact attempt has a deterministic encrypted full-byte variant side record at `legacy-variant-side:` plus SHA-256 of `U stable handoff key || B(exact attempt key)`, where the attempt key is the existing handoff key plus its exact body/core/header hashes. `HX-EV-LEGACY-VARIANT-SIDE-1\0 || 01 || 000a` (≤16 KiB metadata) has `01` U handoff OperationId, `02` B32 exact attempt-key hash, `03` N complete raw body length, `04` B32 exact raw body hash, `05` B32 exact canonical core/header hash, `06` B32 exact ordered original header-image hash, `07` B32 complete protected side-record output hash, `08` U isolated storage partition, `09` B32 exact protection configuration hash and `0a` U storage authority ID. Its protected output contains the **complete** original body, core and ordered header bytes under C4's 193 MiB side-record cap, including whitespace and duplicate non-routing headers; no normalized representation substitutes. The storage authority CAS-creates the immutable metadata and protected bytes, then issues the common post-CAS `HX-EV-CAPTURE-CAS-RECEIPT-1` with resulting generation/ETag and full encrypted-object hash. Readback decrypts the entire object, compares body/core/every original header byte to broker-authenticated attempt bytes, verifies metadata, generation/ETag, protection key and CAS receipt, and preserves the first manifest/tag-`17` side record unchanged. A duplicate locates **that variant** by handoff plus exact attempt key and performs complete byte comparison even if hashes match; same key with changed bytes conflicts, and missing/unverifiable bytes hold.

The attempt record is CAS-created at `legacy-attempt:` plus `SHA256("HX-EV-LEGACY-ATTEMPT-KEY-1\0" || 01 || U stable handoff key || B32 exact raw-body hash || B32 exact canonical core/header hash)` by the legacy storage authority. This stable key is independent of CAS retry ID, and its full byte source is authenticated before lookup. Its atomic `HX-EV-LEGACY-ATTEMPT-CAS-1\0 || 01 || 0009` receipt (≤16 KiB) is keyed by that same attempt key plus `SHA256("HX-EV-LEGACY-ATTEMPT-CAS-OP-1\0" || 01 || U attempt key || B32 LegacyAttemptRecordHash)` rendered as lowercase hex, and has ordered `01` U attempt key, `02` U CAS operation ID, `03` B32 `LegacyAttemptRecordHash = SHA256("HX-EV-LEGACY-ATTEMPT-RECORD-1\0" || 01 || B(exact **pre-CAS** attempt record))`, `04` O(N) prior generation, `05` O(U) prior ETag (both absent on create), `06` N resulting generation, `07` U resulting ETag, `08` U storage issuer and `09` Q commit UTC. The storage authority atomically commits the record and receipt; full-byte readback under that generation/ETag proves exact attempt bytes and authority. `LegacyAttemptCasReceiptHash = SHA256("HX-EV-LEGACY-ATTEMPT-CAS-HASH-1\0" || 01 || B(exact authenticated nine-tag attempt CAS receipt))`; `LegacyAttemptHash = SHA256("HX-EV-LEGACY-ATTEMPT-HASH-1\0" || 01 || B(exact attempt record) || B(exact attempt CAS receipt))`. The receipt hashes only pre-CAS record bytes in tag `03`, so these two post-CAS hashes are acyclic. A lost acknowledgement queries the receipt by operation ID and then the record by stable attempt key; identical bytes reuse it, changed bytes conflict, and absent or ambiguous readback holds.

Because `HX-EV-LEGACY-ATTEMPT-1` has no side-record field, CAS-create `HX-EV-LEGACY-ATTEMPT-SIDE-LINK-1\0 || 01 || 0006` (≤16 KiB) at `legacy-attempt-side-link:` plus SHA-256 of `U handoff key || B(exact attempt key)`: ordered `01` B32 `LegacyAttemptHash`, `02` B32 `LegacyVariantSideHash = SHA256("HX-EV-LEGACY-VARIANT-SIDE-HASH-1\0" || 01 || B(exact side metadata) || B(exact protected output))`, `03` B32 `CaptureCasReceiptHash` of the **variant side-record** CAS receipt, `04` B32 authenticated complete decrypted readback-receipt hash, `05` B32 exact original broker body/core/header source hash and `06` U storage authority ID. The link is backend-authenticated, create-once and read back with the complete attempt record, attempt CAS receipt, variant side metadata/protected bytes, side CAS receipt and full decrypted bytes before any old route receipt reuse or Binary/legacy physical 2xx. A crash between attempt, side and link creation resumes by querying these stable keys without another effect. The first attempt's link tag `02` must equal immutable manifest tag `17`; later attempts retain independent links and side records. A conflicting link or changed first manifest/side record holds. All variant records, links, generations/ETags, receipts and full bytes remain retained while retry, route, rollback or incident obligations remain open.

The 128 MiB legacy body cap is not a side-record cap. The durable side record retains **one** protected output over the exact original raw JSON, broker/application headers and canonical core framing; streaming input is not a second retained copy. Its checked reservation is `protected_output_bytes + unencrypted_record_metadata_bytes + nonce/tag/outer_framing_bytes ≤193 MiB`; the encrypted input is `raw_body_bytes + exact_header_bytes + canonical_core_framing_bytes`, with raw body ≤128 MiB, headers ≤64 KiB, core framing ≤1 MiB and provider-proven **worst-case incompressible** protection expansion ≤1 MiB over that complete input. Headers and core framing inside the protected output are charged **there once**, not again as unencrypted metadata. A provider with unknown or greater expansion must reduce its advertised raw-body limit to a value whose measured worst case fits, or hold before admission. Protection output must be ≥ complete encrypted-input length for the incompressible boundary vector; no assumed compression discount is valid. Input and protected-output streams use separately charged ≤1 MiB chunks as simultaneously live B6 scratch; a provider requiring a whole-body or whole-ciphertext buffer must lower its admitted maximum or hold. No buffer never retained is charged a second time as durable side-record bytes. The first side record and each of at most 64 variants consume reserved provider capacity; manifest (≤2 MiB), send intent (≤1 MiB), route records and side records are distinct retained objects under B6 operation/deployment quotas. AD-31 capture uses the same exact protected-output accounting; if it cannot retain/read back a carrier it cannot authorize ack. At a 128 MiB raw body, 64 KiB headers and 1 KiB core framing, 129 MiB protected output plus 1 MiB outer record metadata/framing fits the 193 MiB cap; 193 MiB protected output plus any nonzero outer framing fails. Over-limit or partial readback holds without dropping headers or protection overhead.

For unidentified physical poison, the tag-`08` stable physical delivery ID and tag-`09` nonadmissibility/fence proof in that receipt are mandatory. The stable CAS key is `physical-quarantine:` plus SHA-256 of `U signed capture scope ID || U component || U topic || U physical subscription || U stable physical delivery ID`, never broker attempt ID or a raw-byte hash. A broker must attest that this immutable ID denotes the same complete physical delivery across retries and that no valid addressed route exists under its pinned historical configuration. Before 2xx, read back the full exact body **and all headers**, encrypted AD-31 capture or broker-owned full-byte reference, its retention horizon, the complete receipt and signed broker proof; compare full bytes on duplicate. Same key with changed bytes, headers, subscription, reason or proof conflicts and remains non-2xx. A new attempt ID cannot create a second disposition. If the broker lacks a stable ID, full-byte access, historical route proof or a durable nonadmissibility fence, physical quarantine is unavailable and the carrier retries/holds. The reference and signing key persist through the maximum retry, rollback and incident horizon; a hash alone has no disposition authority.

For unidentified poison, the carrier supplies no trusted tenant. Before capture, the broker authenticates `HX-EV-PHYSICAL-CAPTURE-SCOPE-1\0 || 01 || 0008`: ordered `01` U broker issuer, `02..05` U domain/component/topic/physical subscription, `06` N immutable historical subscription/configuration revision, `07` U isolated capture/access scope ID and `08` B32 exact signed physical configuration hash. Its complete ≤16 KiB record is signed with distinct purpose `1b` by the physical-subscription authority and bound to the immutable broker delivery-log generation. The storage key is the scope ID plus stable physical delivery ID; the scope ID is derived only from signed subscription/configuration bytes, never from carrier tenant, headers or parser output. A single-tenant physical subscription may map to its authenticated tenant partition; a shared subscription uses a separate broker-owned isolation partition whose access policy is bound to the signed physical subscription and disallows tenant-scoped lookup. AD-31 encrypts, indexes and reads back in that exact partition; scope/configuration ambiguity or cross-tenant readback holds non-2xx. The capture-scope claim hash is SHA256(B(exact complete claim) || B(exact purpose-1b signature carrier)) and is bound into the identity source below.

The broker coordinates three separately signed **source records** before unidentified quarantine: its purpose-`16`/`17` authorities sign identity/nonadmissibility, while the selected AD-31 or broker storage authority signs purpose-`18` retention. Their body/header hash is `SHA256("HX-EV-PHYSICAL-CARRIER-1\0" || 01 || B(exact complete transport body) || u32 headerCount ||` each header in original broker order as `B(exact name) || B(exact value))`; preserve duplicate headers and original casing, and require the exact length/count limits or a broker streaming/full-byte quarantine capability. `HX-EV-PHYSICAL-IDENTITY-1\0 || 01 || 0009` has `01..04` U component/topic/subscription/stable physical delivery ID, `05` B32 complete carrier hash, `06` N broker immutable delivery-log generation, `07` B exact tagged authority reference from receipt tag `05` (`00` AD-31 capture key/proof or `01` broker immutable full-byte reference/proof) and `08` Q first-observed broker UTC and `09` B32 exact signed capture-scope claim hash. The distinct purpose-`16` broker delivery authority signs it only after it verifies the selected authority's exact reference/item-index proof and immutable delivery-log CAS/ETag readback; that readback proves the ID and complete bytes cannot change across attempt IDs. An AD-31 proof need not be broker-owned, but its exact scoped bytes and item/index generation must be authenticated to the broker signer before purpose-`16` issuance. `HX-EV-PHYSICAL-NONADMISSIBLE-1\0 || 01 || 0009` has `01` B32 identity-record hash, `02` N exact historical subscription/configuration revision, `03` B32 authenticated historical route-catalog/configuration hash, `04` B32 exact carrier hash, `05` U closed permanent parse/nonadmissibility reason, `06` B32 empty-addressable-route proof hash, `07` B exact broker no-route/reject fence receipt, `08` Q fence UTC and `09` U broker authority ID. Distinct purpose `17` signs it; the authority independently verifies the historical configuration, permanent reason, no possible addressed route and linearizable fence preventing later delivery of those bytes to a route. A parser failure alone cannot establish this. `HX-EV-PHYSICAL-RETENTION-1\0 || 01 || 0009` has `01` B32 identity-record hash, `02` B exact same tagged authority reference as identity tag `07` and receipt tag `05`, `03` B32 complete carrier hash, `04` N full retained byte length, `05` Q retention-through UTC, `06` B32 initial post-CAS storage generation/ETag receipt hash, `07` U retention authority ID, `08` B32 exact full-byte readback receipt hash and `09` B32 exact storage obligation-fence record-and-receipt hash; purpose `18` signs it. Each complete record/signature carrier is ≤16 KiB and uses draft §6's pinned issuer/SPKI, purpose, validity interval and revocation checks. C4 quarantine tag `05` names this exact reference/AD-31 authority, tag `06` hashes the complete signed retention record plus full-byte readback receipt, tag `08` equals identity tag `04`, and tag `09` is the domain-separated `PhysicalNonadmissibilityHash` above, computed after the complete signed nonadmissibility record and fence receipt verify; the receipt also binds the identity-record hash through both sources. Read back all three exact source records, current historical trust/revocation state, immutable broker log/reference, complete body and each header **byte-for-byte**, retained horizon and the receipt under one stable CAS key before 2xx. Missing signatures, revoked authority, lost reference, shorter horizon, an ETag change without its authenticated purpose-`18`-anchored version/CAS receipt, or merely matching hashes hold non-2xx. Retain the signed records and bytes for the longest retry, rollback or incident obligation.

For physical source and receipt references, `PhysicalIdentityHash = SHA256("HX-EV-PHYSICAL-IDENTITY-HASH-1\0" || 01 || B(exact purpose-16 claim) || B(exact purpose-16 carrier) || B(exact immutable broker-log readback receipt))`; `PhysicalNonadmissibilityHash = SHA256("HX-EV-PHYSICAL-NONADMISSIBLE-HASH-1\0" || 01 || B(exact purpose-17 claim) || B(exact purpose-17 carrier) || B(exact no-route/reject-fence receipt))`; `PhysicalQuarantineReceiptHash = SHA256("HX-EV-PHYSICAL-QUARANTINE-HASH-1\0" || 01 || B(exact nine-tag quarantine receipt) || B(exact authenticated receipt CAS readback))`. Receipt tag `06` is `SHA256("HX-EV-PHYSICAL-RETENTION-READBACK-1\0" || 01 || B(exact purpose-18 claim) || B(exact purpose-18 carrier) || B(exact **initial** full-byte readback receipt) || B(exact **initial** physical-fence CAS receipt))`, and tag `09` is `PhysicalNonadmissibilityHash`; later physical-version heads are verified separately on each 2xx and never rewrite immutable receipt tag `06`. Purpose-17 tag `01` and purpose-18 tag `01` are `PhysicalIdentityHash`. These inputs are authenticated in that order, with the exact complete carrier/header bytes and broker/storage readbacks verified before digest comparison. The physical quarantine receipt uses a create-once CAS under the stable physical key; its CAS receipt uses the common pre-CAS installed-record hash rule. No bare source digest, unsigned carrier or unverified ETag can authorize 2xx.

For current purpose-18 codec `02`, the preceding receipt-tag-`06` formula is superseded by `PhysicalRetentionReadbackHash = SHA256("HX-EV-PHYSICAL-RETENTION-READBACK-2\0" || 02 || B(exact purpose-18 claim) || B(exact purpose-18 carrier) || B(exact full-byte readback receipt at retention-source creation) || B(exact discriminated RetentionAnchor source bytes) || B(exact CAS receipt named by that anchor))`. For discriminator `00`, the final two inputs are the physical initial fence and its receipt. For discriminator `01`, they are the exact extension/attachment and common receipt that installed the unidentified duty; no physical initial fence exists. Physical-quarantine receipt tag `06` uses this hash. Its separate retained-object forward record later binds the exact `PhysicalQuarantineReceiptHash` without rewriting receipt tag `06`.

For an AD-31-only physical capture, tag `05` of the quarantine receipt, identity tag `07`, retention tag `02` and obligation-fence tag `02` all carry the **same** `00` tagged AD-31 key/item-index proof; no broker full-byte reference ID is required. The broker still signs the immutable physical delivery ID, complete byte/header hash, historical no-route proof and no-future-route fence from its own delivery log. Purpose-`18` is signed by the configured AD-31 storage authority, with the initial post-CAS generation/ETag receipt hash in tag `06`, exact AD-31 item/index readback-receipt hash in tag `08`, and the initial AD-31 no-expiry obligation record/receipt in tag `09`. Before 2xx, resolve the key only inside the signed purpose-`1b` isolated scope, decrypt and compare the **complete** retained transport bytes and ordered headers to broker source bytes, verify item/index proof, generation, ETag and fence in one authority-specific readback; a hash match without full bytes holds. This branch admits only a carrier fitting the 128 MiB AD-31 raw cap and exact protected-output/header budgets. For a larger carrier, the `01` broker-reference branch remains mandatory, with purpose-`18` and the obligation fence signed/read back by the broker storage authority. A mixed discriminator, missing authority-specific trust map, cross-scope reference, shorter retention or unsupported atomic storage fence holds. Both branches use the same stable physical CAS key, signed nonadmissibility record and receipt bound; neither grants an addressed route result.

The initial physical fence is `HX-EV-PHYSICAL-OBLIGATION-FENCE-1\0 || 01 || 000b` (≤16 KiB): `01` U signed capture scope ID, `02` B exact tagged authority reference from identity tag `07`, `03` B32 physical identity-record hash, `04` B32 complete carrier hash, `05` O(N) expected prior storage generation, `06` O(U) expected prior ETag (both absent only on create), `07` B exact complete canonical open-obligation list using C3's `HX-EV-CAPTURE-OBLIGATIONS-1` and entry/closure codecs, `08` U `NoExpiryUntilClosure`, `09` Q fence-install UTC, `0a` U storage authority ID and `0b` B32 partition/access-policy hash. The stable key is `retained-object-obligation:` plus lowercase-hex `SHA256("HX-EV-RETAINED-OBJECT-KEY-1\0" || 01 || U authenticated storage partition || U storage authority ID || u8 authority tag || U canonical physical object ID)` using C3's exact canonical-ID authority mapping; the tagged reference proof, signed capture scope and stable physical delivery ID are verified **values** at that one object key, never key components; the identity hash is an immutable value at that key, so changing identity bytes cannot create an alternate fence branch. The initial list includes separate exact retry, delayed-delivery, rollback, backup and incident entries with their signed opening sources; a broker no-future-delivery proof is necessary for their eventual closure. A second delivery or refreshed AD-31 item/index proof for this same physical object joins this head and extends its union before physical quarantine; a changed proof without a verified next CAS version conflicts. Purpose-18 tag `09`, the physical identity and quarantine receipt resolve this same canonical ID/head. A signed canonical-ID mapping is mandatory before any alias can name an already fenced object; it supplies the same canonical partition, authority ID, tag and object ID for key derivation regardless of the alias issuer. Independently fenced distinct IDs may carry equal bytes. The storage authority atomically installs the fence on the tagged AD-31 item/index or broker full-byte object and persists C3's common authenticated post-CAS receipt under the exact stable key and operation ID. This is the same key and CAS head used for addressed capture. If an addressed initial set already owns that head, a second physical initial fence conflicts; a signed, atomic cross-kind extension preserving the complete existing obligation union is required or physical quarantine holds. The inverse transition follows the same rule. A proof refresh can advance only this shared head and cannot create a second addressed or unidentified initial fence. The receipt, **not a pre-CAS record field**, contains resulting generation/ETag. Purpose-`18` retention tag `09` is `PhysicalFenceHash = SHA256("HX-EV-PHYSICAL-FENCE-HASH-1\0" || 01 || B(exact initial fence record) || B(exact initial post-CAS receipt))`; the signed purpose-`18` source and immutable full-byte reference anchor all later versions. If the provider cannot persist/query the post-CAS receipt atomically with the object CAS, physical quarantine holds before 2xx.

That last purpose-18 sentence describes only current codec-02 `RetentionAnchor` discriminator `00` (physical-first). If the addressed initial set already owns the head, the provider instead installs the unidentified attachment/open entries through purpose-2c, signs purpose-18 with discriminator `01 || RetainedObjectExtensionHash || IdentityAttachmentHash`, creates the physical receipt, and finally installs its `01` retained-object forward record. It never creates `HX-EV-PHYSICAL-OBLIGATION-FENCE-1`. Conversely, when physical initial owns the head, the later addressed attachment enters by purpose-2c and its link/route proof uses the physical `InitialObjectAnchor`. In both directions, every initial record/source remains immutable and the full union is verified under the one generation/ETag chain.

Every update appends `HX-EV-PHYSICAL-OBLIGATION-VERSION-1\0 || 01 || 000d` (≤16 KiB) under the stable physical key plus one-based contiguous version: `01` U signed capture scope, `02` B exact **current** tagged reference/proof, `03` B32 physical identity-record hash, `04` B32 exact initial signed purpose-`18` retention-source hash, `05` N version, `06` B32 immediate predecessor hash (initial fence hash at version one), `07` N expected prior generation, `08` U expected prior ETag, `09` B complete current canonical open-list, `0a` B exact signed closure records/source receipts for removed entries, sorted by the closed entry hash, `0b` B32 complete carrier hash, `0c` U `NoExpiryUntilClosure` and `0d` Q update UTC. The same storage CAS advances the current physical-fence head, installs this version, keeps full retained bytes and persists the common post-CAS receipt with resulting generation/ETag; the next version consumes those exact compare values. Define `PhysicalVersionHash = SHA256("HX-EV-PHYSICAL-VERSION-HASH-1\0" || 01 || B(exact version record) || B(exact version post-CAS receipt))` and `PhysicalRetentionSourceHash = SHA256("HX-EV-PHYSICAL-RETENTION-HASH-1\0" || 01 || B(exact signed purpose-18 claim) || B(exact purpose-18 carrier))`; version tag `04` uses the latter, and tag `06` uses the preceding `PhysicalVersionHash` (or `PhysicalFenceHash` at version one).

The physical-version codec is legal only while the head remains physical-only. After the first cross-kind extension, every update uses the fifteen-field purpose-2c extension and `PhysicalRetentionSourceHash` is the current codec-02 formula from C3; the version-01 hash formula above is historical. Extension-backed purpose-18 readback starts from the addressed `InitialObjectAnchor`, verifies the attachment and extension receipt named by its discriminator-`01` `RetentionAnchor`, and then traverses later purpose-2c records plus the physical forward record. No physical-version record may be appended beside or after a mixed extension.

The version verifies the purpose-`18` source's initial fence/receipt, the complete purpose-`2b` canonical-object mapping chain and every predecessor, opening source, individual closure and generation/ETag receipt. It cannot replace the initial signed purpose-`18` source, drop an unclosed entry or change capture scope, authority tag, provider-native handle, canonical physical object ID, carrier bytes or partition. Tag `02` **may** advance from an old AD-31 item/index or broker proof generation to its refreshed proof only when the immediately preceding canonical-object map version identifies the old alias/proof and the next map version, signed by the same storage authority, preserves the same handle/canonical ID/bytes and installs the new proof hash/generation/ETag under one CAS predecessor. The physical version then carries that exact current tagged proof and consumes the mapping update's authenticated receipt; a refreshed proof never rewrites the initial identity/source and never selects another fence key. A different alias is legal only after its alias entry joins that same canonical mapping and the physical version authenticates the old-to-current alias transition; an unregistered alias or another canonical ID conflicts. A closure record may remove one open entry only after independent signed completion and broker no-future-duty proof; a root alone never proves removal. The storage authority readback returns the complete initial source/fence, canonical mapping chain and **all** versions through the current head, current no-expiry state and all body/header bytes in one object generation. Every original and duplicate physical-quarantine 2xx repeats this full verification and the purpose-`16/17/18` source checks. A changed proof/generation without its mapping update and physical version/CAS receipt, missing bytes, stale or expiring fence, chain gap, changed scope/canonical ID or unproved removal holds non-2xx; the original purpose-`18` proof remains anchored and verifiable after a legitimate refresh. The backend blocks expiration, deletion, key retirement and quota refund until independently authenticated closure of every open duty and no future acceptance.

A finite retention-through UTC in the signed source is a lower bound, never permission to delete. Before 2xx the storage authority CAS-installs an authenticated obligation fence at the one C3 canonical retained-object key derived from partition, authority tag and canonical physical object ID; signed capture scope and the exact current tagged authority proof are verified values under that head, never alternate key inputs. The fence blocks expiration, deletion, quota refund and key retirement while **any** retry, delayed-delivery, rollback, backup or incident obligation is open. The signed purpose-18 source's tag `09` binds the exact initial fence record and post-CAS receipt, including its resulting generation/ETag, full initial open entries and no-expiry rule. Every readback traverses both the purpose-`18`-anchored physical version chain and the purpose-`2b` canonical mapping chain, verifies full bytes, historical-to-current proof transitions and the current active fence under that same canonical object. A finite expiry path is permitted only with a signed closed maximum horizon for every obligation, a storage-enforced expiry strictly later than that horizon and a broker proof that no new obligation can arise; otherwise the active fence remains nonexpiring until independently authenticated closure. Renewal intent or a calendar date alone never grants 2xx. Deletion requires a final fenced CAS proving all obligations closed and no future acceptance, then authenticated absence; a previously acknowledged poison blob cannot expire while an obligation is open.

In the current codec, “initial fence” in the retention rule means the exact discriminated `RetentionAnchor`: a physical fence for discriminator `00`, or the installing extension plus attachment for discriminator `01`. Likewise “physical version chain” means physical versions while physical-only and the purpose-2c extension chain after mixing. The same nonexpiry, full-byte and authenticated-closure rule applies to both forms.

## C5. A8 public outcome and terminal `PublishFailed`

The atomic receipt paired with each purpose-25 coordinator drain head is exactly `HX-EV-COORDINATOR-DRAIN-CAS-1\0 || 01 || 0008`: `01` B32 `SHA256("HX-EV-COORDINATOR-DRAIN-INSTALLED-1\0" || 01 || B(exact ten-tag head claim) || B(exact purpose-25 carrier))`, `02` N expected prior coordinator-index generation, `03` O(U) expected prior ETag, `04` N resulting coordinator-index generation, `05` U resulting ETag, `06` B32 exact predecessor `DrainHeadHash`, `07` U backend authority and `08` Q commit UTC. Tag `03` is absent only for the initial CAS; tag `06` is 32 zero bytes only for the first head. The full ten-tag head decoder must verify ordered tags `01..0a`, exact field types, nullable count/latest-row pairing, generation, tag-`07` ETag, predecessor and issuer before comparing this receipt. A matching isolated tag-`07` fragment is never proof of a head or receipt.

Import 6.5a A8's **codec-03** `HX-EV-COMMAND-OUTCOME-1\0` (not draft codec 01): its twelve tag types, `pending/published/failed/unknown/not-applicable`, tag `08` complete publication-set hash for every eventful outcome and absent only for no-op. Exactly one destination per committed event, including rejection events; the expected set is sorted `(ordinal, MessageId, destinationId, exact outbox-intent hash, exact pin hash)`. `HX-EV-PUBLICATION-SET-1\0 || 01 || 0006` binds every observation row under one coordinator fence; ≤1,000 V1 or 256 V2 members, ≤2 MiB complete set, ≤64 MiB distinct referenced receipt/proof evidence. Reserve worst-case complete-set capacity **before** A4 Prepared/append. Accepted rows remain accepted and are never resent; unknown broker attempts reconcile before retry; failed is a definitive **attempt** outcome and may move to higher admitted attempt. Reduce all accepted→published; otherwise any unknown→unknown; otherwise any pending→pending; otherwise failed. A no-op is `not-applicable` with no publication. A partial accepted/pending/failed set never yields published.

A8's authenticated zero-event no-op is a separate branch **before** retry-policy creation. Its A7 no-op witness and immutable append/result/response evidence prove the empty event set; it has no A8 publication members or set, retry policy, outbox, pin, member send ID, broker acceptance or C5 terminal decision. Public outcome remains `not-applicable` with A8's original no-op response bytes. A retry reads the same no-op witness and immutable public response pin without constructing an eventful policy; any publication or terminal evidence beside that witness is contradictory and holds.

For an eventful batch only, before A4 publishes `Prepared`, the admission owner CAS-creates and authenticates the exact signed `HX-EV-RETRY-POLICY-1\0 || 01 || 000e` at `retry-policy:` plus A5 ScopeOpHash: ordered `01` U configured issuer ID, `02` U original command OperationId, `03` B32 ScopeOpHash, `04` B32 pre-policy member-plan hash, `05` U tenant, `06` U domain, `07` B32 ordered destination-scope hash, `08` B32 exact destination-configuration-set hash, `09` N member count, `0a` B member-policy rows, `0b` B reason rules, `0c..0d` Q issued/expiry UTC and `0e` U policy version. Member rows are `u32 count ||` exactly count rows in A8 member-position order, each `u32 position || B32 SHA256(U full MessageId) || B32 SHA256(U full destinationId) || B32 exact destination-configuration hash || u8 maximumAttempts`; positions are contiguous from 1, count is 1..1,000 (≤256 V2), and every maximum is 1..64. Reason rules are `u16 count ||` 1..64 unique UTF-8-ordinal sorted `U closedReasonCode || u8 class || O(U sourceCodecId)`, with each reason code ≤48 UTF-8 bytes and the complete rule block ≤4 KiB, where classes are exactly `01` retryable, `02` definitive terminal rejection, `03` zero-attempt permanent nonadmissibility. The source codec ID is absent for classes 01/02 and present for class 03; it names one immutable, installed reason-specific decoder and authority, not a mutable registry lookup. No default class or unknown reason is allowed; the signed policy fixes the exact classifier and maximum for each member. Complete claim/signature carrier is ≤128 KiB, and rows, reason rules and expected-set full identifiers are premeasured before allocation. Draft §6's carrier uses distinct purpose `19` and the admitted destination policy authority's pinned issuer/SPKI, signing interval and revocation state. `PrePolicyPlanHash = SHA256("HX-EV-RETRY-PLAN-1\0" || 01 || u32 memberCount ||` each row `I original event ordinal || U full MessageId || U component || U topic || U full destinationId || B32 exact destination-configuration hash)` in event-ordinal order. Generate and freeze this ≤8 MiB exact plan from A4's original command/event allocation and immutable destination configuration **before** constructing any outbox intent or global pin; the policy rows and tag `08` destination-configuration-set hash derive only from it. `DestinationScopeHash = SHA256("HX-EV-RETRY-SCOPES-1\0" || 01 || u32 memberCount ||` each planned row's `I original event ordinal || U component || U topic || U full destinationId)`; it is policy tag `07`. `DestinationConfigurationSetHash = SHA256("HX-EV-RETRY-DESTINATIONS-1\0" || 01 || u32 memberCount ||` each planned row's `I original event ordinal || B32 exact destination-configuration hash)` in that same order; it is policy tag `08`. The plan contains no policy, outbox or pin hash, so signing it cannot depend on bytes that later bind the policy. `RetryPolicyHash = SHA256("HX-EV-RETRY-POLICY-HASH-1\0" || 01 || B(exact complete policy claim) || B(exact purpose-19 signature carrier))`. The A4 complete preparation capsule retains the signed policy and plan bytes; each A5 outbox intent's immutable routing-policy bytes then bind `RetryPolicyHash`. A8's expected set and every later pin must match the plan's full identifiers, event ordinal and destination configuration, and its outbox hash must carry that same `RetryPolicyHash`. Read back all three exact bindings before `Prepared`, every send and every terminal/status verification. A changed policy, missing authority or expired/revoked signing trust holds; current retry settings never amend it. `Rejected` receipts carry the closed reason code and signed broker authority. A failed member may terminalize only with a definitive class-`02` Rejected receipt (possibly before its maximum) or the class-`03` zero-attempt nonadmissibility proof; class-`01` retryable failures remain open even at the maximum. No attempts follow Accepted or a definitive terminal rejection. Exhaustion means the signed maximum was reached **and** the final definitive receipt is class `02`; a count alone, policy ID or hash never grants terminal failure. The policy and all complete receipts are retained and verified through the operation's rollback/incident horizon.

Resolve A8's public terminal mapping as follows. A private `failed` head **alone** cannot produce `CommandStatus.PublishFailed`: a failed member may retry. Permanent public failure requires the immutable provider/broker-authenticated `HX-EV-PUBLICATION-TERMINAL-1\0 || 01 || 000b` **proposal**: ordered `01` U original OperationId, `02` B32 committed batch-root hash, `03` B32 exact final publication-set hash, `04` B32 exact A8 final failed outcome-head hash, `05` N final head revision, `06` B exact coordinator fence, `07` B32 authenticated all-destination queue/outbox drain and no-in-flight-send proof hash, `08` B32 authenticated no-future-acceptance and fenced-operation proof hash, `09` B32 fixed policy/exhaustion decision hash, `0a` Q decision UTC, `0b` U support-safe failure reason code. The coordinator first CAS-reserves one unsigned eleven-tag proposal, including its decision UTC, at `publication-terminal-reservation:` plus lowercase-hex `SHA256("HX-EV-TERMINAL-BRANCH-1\0" || 01 || U authenticated tenant || B32 ScopeOpHash || B32 exact final failed A8 head hash)`. The reservation is backend-authenticated, bound to the exact head hash/revision/ETag and final proof hashes, and read back before signing. `TerminalProposalUnsignedHash = SHA256("HX-EV-TERMINAL-PROPOSAL-UNSIGNED-1\0" || 01 || B(exact reserved unsigned eleven-tag proposal))`. The create-once signed proposal key is `publication-terminal-proposal:` plus lowercase-hex `SHA256("HX-EV-TERMINAL-PROPOSAL-KEY-1\0" || 01 || U authenticated tenant || B32 ScopeOpHash || B32 exact final failed head hash || B32 TerminalProposalUnsignedHash)`; no signature bytes enter key selection. A retry first reads the branch reservation and then the proposal key; it reuses the first reserved UTC and complete signed carrier. Different unsigned bytes at the same branch reservation, or another carrier at the same proposal key, conflict; a different final head remains an inert separate branch. Complete proposal ≤64 KiB and each canonical referenced proof ≤64 KiB; reserve the complete framed member proof and source records under A8's same 1 GiB operation quota before terminalization. At least one required member must be **nonaccepted** with definitive class-02 or proved class-03 terminal evidence; an all-Accepted set is `published` and any terminal-failure proposal for it is an evidence conflict/`CommandOutcomeHold`. Every accepted member remains true; terminal `PublishFailed` means at least one required member cannot publish under this permanently closed operation, never that no event stored or another member did not publish. If a broker cannot prove absence of future acceptance after an ambiguous send, terminality is unavailable. Contradictory later acceptance is an incident/evidence conflict and `CommandOutcomeHold`, never a silent status rewrite.

The terminal proposal is signed under distinct purpose `29` by the configured command-outcome closure authority named in the pre-Prepared coordinator configuration, never by the broker's generic, event, membership or policy key. Its draft §6 P-256/P1363 signature carrier contains the exact proposal bytes; the issuer ID/SPKI, purpose, tenant/ScopeOpHash, key interval, signed proposal tag-`0a` UTC, authoritative broker UTC at decision and current revocation are verified against the pinned accepted command trust map. A proposal issued outside `[notBefore,notAfter)`, after revocation, with a missing carrier or a mismatched final failed head is inert. `TerminalProposalCarrierHash = SHA256("HX-EV-TERMINAL-PROPOSAL-CARRIER-1\0" || 01 || B(exact eleven-tag proposal) || B(exact purpose-29 signature carrier))`; pointer tag `07` is **exactly** this hash after full claim, carrier and trust verification. The carrier hash is used **only as a verified pointer value**, never as proposal key material. The first complete proposal/carrier and a provider-authenticated CAS receipt commit atomically under the unsigned branch key; the receipt names the pre-CAS proposal/carrier bytes hash and resulting ETag. A lost acknowledgement reads the reserved unsigned proposal, first carrier and its CAS receipt, reusing their UTC and exact bytes without re-signing. Any second carrier, even a valid signature over the same unsigned proposal, conflicts at that key. The immutable reservation, proposal, carrier and CAS receipt are retained with the pointer. A valid proposal remains nonpublic until the atomic failed-head pointer CAS.

The **authoritative** key is `publication-terminal-current:` plus B32 A5 ScopeOpHash. Its immutable `HX-EV-PUBLICATION-TERMINAL-POINTER-1\0 || 01 || 000a` (≤16 KiB) is ordered `01` U authenticated tenant, `02` U original OperationId, `03` B32 ScopeOpHash, `04` B32 exact final failed A8 head hash, `05` N final head revision, `06` U exact final head ETag, `07` B32 exact first retained proposal-and-signature-carrier hash, `08` B32 exact broker reject-fence receipt hash, `09` B32 `TerminalProofRoot` computed by the exact formula below and `0a` Q proposal tag-`0a` decision UTC. Compute the proposal hash from complete signed bytes; the pointer carries no independently sampled timestamp. After C5's ordered broker fence and final empty observation, authenticate/read back the complete proposal and all member/segment/source proofs, then **atomically** CAS-create/read back this pointer with a terminal-closure index under the same A8 head authority, conditional on the exact final failed head hash/ETag/revision, unchanged broker fence generation and absent closure. Every A8 successor-head writer must check that closure index in its own head CAS; once present, no further transition of this operation is allowed. A failed CAS leaves only an inert proposal; a competing head may create a different proposal and close only from its own final authenticated head. Lost pointer/CAS acknowledgement reads the pointer, closure index, head and CAS receipt and succeeds only when all exact bytes, fence and proof root match. Different existing pointer bytes, a stale proposal, missing atomic multi-key provider capability or uncertain head/fence holds; public status never observes a proposal alone. Retain proposal, pointer, CAS receipt, final head/clock and all referenced proof bytes and keys through status, retry, rollback and incident obligations.

Only with that proof may authorized status inspection project latest private failed to the **existing** `CommandStatusResponse`. Pin every field from authenticated committed source and final head: `CorrelationId`, `MessageId`, `AggregateId`, `EventCount`, `RejectionEventType` and `TimeoutDuration` retain their original immutable record values (including null versus value); `TenantId` is the original authorized tenant scope, never a caller override; `Status="PublishFailed"`, `StatusCode=6`, `Timestamp` is proposal tag-`0a` decision UTC authenticated directly by the terminal pointer tag `0a` and the exact final A8 head, `FailureReason` is the redacted terminal reason, `Retryable=false`, `RecoveryReasonCode="PublishFailed"`, and `DrainAttemptCount` is the final authenticated count or null when none is proven. For nonterminal revisions, `Timestamp` comes only from the immutable authenticated revision clock below and optional original metadata remains unchanged; a private failed revision is withheld from status inspection except for the separately authenticated `PublicationRetryExhaustedHold` projection specified below. No `Retry-After` header is sent for terminal status, matching existing `IsTerminal()`. Missing/ambiguous terminal pointer/proposal, key, final head, member receipt or no-future-acceptance proof returns `CommandOutcomeHold`, never status 6 or a fabricated nonterminal status. The terminal decision cannot transition to pending/published under the same operation; separately approved recovery needs a new execution identity and preserves original bytes. This adds no public enum, field or route. Pending/unknown use the existing nonterminal shape without `EventsPublished`/`Completed`.

Each A8 successor outcome revision, including a private `failed` observation, uses one `HX-EV-OUTCOME-CLOCK-1\0 || 01 || 0008` (≤4 KiB) with ordered `01` U original OperationId, `02` N revision, `03` B32 exact outcome-record hash, `04` B32 predecessor-head hash (zero at revision zero), `05` Q coordinator UTC observation instant, `06` U configured clock issuer, `07` B32 authenticated broker/observation source hash and `08` B32 exact successor-head hash. The accepted coordinator authority signs it under distinct purpose `1a`; verify issuer/SPKI, issuance interval, revocation and signed UTC source. Its reservation key is `outcome-clock-reservation:` plus ScopeOpHash, checked revision, predecessor-head hash and exact outcome-record hash, all framed with draft §4 `B32`/`N`; a reservation is branch-specific and is never public by itself. A same-branch retry uses the first signed reservation and UTC, even if its discarded clock sample differs; changed outcome, predecessor, successor head, issuer or source proof at the same key conflicts. A competing branch may hold a distinct inert reservation but cannot claim A8's occupied immutable outcome key.

For predecessor head revision `r`, execute this exact order under the A8 command fence. First read/authenticate the head and the **immutable** A8 outcome key for `r+1`. If that key already exists, authenticate its complete twelve-tag bytes, observation/receipt set and retained A8 predecessor/CAS-preparation evidence, then reconcile **that same** `r+1` outcome to the head from `r` (or verify its existing matching head transition) before considering any different observation. Its original signed clock reservation must match, and a finalization receipt must match if head CAS already occurred; if the record was created but the head CAS was lost, retry the same branch and same UTC. A different observation can be written only at `r+2` after this reconciliation. An occupied revision with changed bytes, absent preparation/clock, mismatched predecessor, invalid fence or unprovable CAS outcome is `CommandOutcomeHold`, never overwritten or skipped. If `r+1` is absent, retain A8's exact predecessor/CAS-preparation evidence under the command fence, derive the intended outcome bytes/hash and successor-head bytes, CAS-create/read back the branch-specific signed clock **reservation**, then CAS-create/read back the immutable A8 outcome at its fixed `r+1` key. A crash after reservation but before outcome leaves only an inert orphan; another valid branch may create `r+1` after checking the key. A crash after outcome creation obliges every branch to reconcile that existing outcome; an orphan reservation from another branch cannot block it.

Only after exact outcome and reservation readback does the successor-head CAS finalize the revision. It atomically checks the expected predecessor head ETag/fence/revision and issues `HX-EV-OUTCOME-CLOCK-FINAL-1\0 || 01 || 0007` with `01` B32 ScopeOpHash, `02` N revision, `03` B32 predecessor-head hash, `04` B32 outcome-record hash, `05` B32 exact signed clock-reservation record/carrier hash, `06` B32 exact successor-head hash and `07` U resulting head ETag. Retain the signed/backend-authenticated CAS receipt under the head generation. A failed CAS never finalizes an orphan and cannot publish its timestamp; after a lost acknowledgement, query the exact head and CAS receipt and return the pinned UTC only for the same outcome, predecessor and reservation. If the head is still `r`, retry finalization of the already-created `r+1` outcome under its valid fence. If the head already contains that transition, verify/read back and return it. If it moved differently or evidence is unavailable, hold; do not reserve or write a competing `r+1`. A later `r+2` needs its own predecessor evidence and signed clock. A provider unable to atomically issue/read back head CAS and clock binding cannot project that revision. A sweeper may reclaim an orphan reservation only after authenticated proof of no matching immutable outcome, head/CAS receipt or retry/rollback obligation. Status inspection verifies the committed A8 outcome/head, finalization receipt, signed reservation and predecessor chain before using tag `05` as its existing UTC `Timestamp`; terminal public status uses only the authenticated proposal/pointer decision time bound to the final head. No local wall-clock fallback exists.

The **first committed POST reply** remains 6.5a A8's immutable revision-zero pin and is publication-independent except its fixed `resultPayload` gate: only revision-zero `published` includes the payload. Revision-zero pending/unknown/failed accepted commands pin the same 202 `{correlationId,messageId}` application response; committed rejection pins existing ProblemDetails classified from immutable result bytes, never transient publication status. `HX-EV-RESPONSE-PREPARATION-1\0` proceeds NeverStarted→Rendering→Prepared→Pinned under fence, with one render and exact byte readback before first response. Later status revisions never replace that response; exact retry returns original status/application headers/body after current access checks. Never overwrite A5 domain/append result or first response pin with `PublishFailed`; failure after actor save is a publication observation, not proof of no commit. No-op returns its original no-op public shape without publication. Lost response, cancellation or ambiguous save reads back append, full observation, response preparation/pin and head under bounded recovery; missing authority holds without rerender or restaging.

Tags `07..09` of the terminal record hash three **separately retained authenticated canonical source records**, never operator assertions. Each uses draft §4 `U/B/B32/N/Q`, ordered tags, version byte, ≤64 KiB complete record and a purpose-specific broker/provider signature or backend-authenticated CAS/ETag under the exact OperationId and coordinator fence. Each source claim is codec `02` with an eighth `AuthMode` tag, so its authentication variant is part of the bytes before signing or CAS creation. `HX-EV-TERMINAL-DRAIN-1\0 || 02 || 0008` binds `01` U OperationId, `02` B32 final complete publication-set hash, `03` B **framed** complete member/last-attempt roster, `04` B32 combined authenticated outbox/queue empty-state and coordinator drain-ledger readback, `05` B32 in-flight send ledger closure, `06` B exact coordinator/backend fence (≤8 KiB), `07` Q final observation UTC and `08` U `AuthMode`, exactly `SignedCarrier` or `BackendCas`. Tag `03` is `u32 totalMemberCount || B32 completeRosterHash || u32 segmentCount ||` sorted contiguous descriptors, each `u32 firstOrdinal || u32 count || B32 segmentHash`; count is 1..1,000, segment count 1..1,000, no gaps/overlap, and the descriptor list is ≤48 KiB. Each retained `HX-EV-TERMINAL-MEMBERS-1\0 || 01` segment is ≤64 KiB and contains its exact framed rows: `u32 rowCount` followed by ascending `N ordinal || B32 MessageIdHash || B32 destinationIdHash || B32 pinHash || N actualAttemptCount || O(B32) lastAttemptOperationIdHash || U outcome || O(B32) exact lastReceiptHash || O(B32) exact signed nonadmissibilityProofHash`. For zero attempts the two last-attempt fields are **absent** (`00`), the proof hash is present (`02` plus B32), and outcome is `failed`; with one or more attempts the last-attempt fields are present and the nonadmissibility proof hash is absent. Explicit null (`01`) is invalid in all three optional fields. The proof hash names the exact signed member nonadmissibility record below and is bound by both this roster row and the policy row. `actualAttemptCount` is 0..the signed member maximum; roster outcome is exactly `accepted` or `failed` at terminality and must match the final publication-set row. No `unknown` or `pending` member can terminalize. Deterministically take the longest contiguous prefix satisfying both the kind's row-count cap and the complete 64 KiB encoded-segment cap, then the next; one oversized row holds. Set `segmentHash = SHA256(exact complete segment bytes)` and `completeRosterHash = SHA256("HX-EV-TERMINAL-ROSTER-1\0" || 01 || u32 totalMemberCount || u32 segmentCount || B(each exact ordered segment))`. Compare every row to the final publication set and every exact Accepted/rejected/exhausted definitive C2 result observation; the lastReceiptHash is C2 `ResultObservationHash` of that exact definitive observation/carrier, and the complete immutable observation chain and broker head must verify. The original A8 complete publication set remains ≤2 MiB; the separately retained segments and receipt images are charged under its ≤64 MiB referenced-evidence bound. The immutable signed retry policy fixes 1..64 attempts per member, with ≤1,000 members (≤256 V2) and ≤64,000 attempted sends. Before A4 Prepared, reserve the policy's **worst-case** two observations per attempt, chain head, segment, descriptor and roster bytes under A8's 64 MiB referenced-evidence and 1 GiB operation quotas; if the provider's exact receipt bound will not fit, lower and sign the retry maximum before Prepared or hold admission. It cannot grow afterward. Every roster/attempt/policy row is ≤512 bytes and each scoped segment header (OperationId hash, final-set hash, segment ordinal and row count) is ≤1 KiB. Deterministically fill each ≤64 KiB segment with the longest contiguous sorted row prefix satisfying its row-count and complete encoded-byte caps. A row or segment over its cap holds before the attempt or terminal decision that would exceed it. CAS-create segments under the same OperationId/final set/fence, authenticate exact backend ETag/readback and compare complete bytes to the signed root's descriptor hashes. At terminal CAS and each status inspection, verify **all** exact segments and referenced receipts. Missing, partial, ambiguous or over-budget evidence is `CommandOutcomeHold`, never a truncated proof.

`DrainAttemptCount` counts **coordinator drain invocations**, never broker publication sends or C2 nonce attempts. Before each actual drain invocation, the coordinator CAS-appends `HX-EV-COORDINATOR-DRAIN-ATTEMPT-1\0 || 01 || 0008` (≤16 KiB): `01` U authenticated tenant, `02` B32 ScopeOpHash, `03` U original OperationId, `04` N contiguous one-based drain ordinal, `05` U immutable drain invocation ID, `06` B32 predecessor drain-row hash (zero for first), `07` Q coordinator start UTC and `08` B32 exact coordinator fence/source hash. `DrainRowHash = SHA256("HX-EV-COORDINATOR-DRAIN-ROW-1\0" || 01 || B(exact backend-authenticated row))`. The row and indexed head generation commit atomically; invocation without durable registration is unsupported. A lost acknowledgement queries that exact invocation ID and cannot increment twice. The signed `HX-EV-COORDINATOR-DRAIN-HEAD-1\0 || 01 || 000a` (≤16 KiB) contains `01` U tenant, `02` B32 ScopeOpHash, `03` U OperationId, `04` O(N) count, `05` O(B32) latest row hash, `06` N coordinator index generation, `07` U resulting ETag, `08` B32 predecessor signed head hash, `09` Q coordinator UTC and `0a` U pinned issuer. Purpose `25` signs it under the accepted coordinator trust map, issuer/SPKI, interval and revocation rules. Before signing the head, the provider must preallocate and durably reserve its **resulting** ETag under the expected predecessor generation/ETag, then atomically CAS-install exactly that signed head and an immutable backend receipt naming its pre-CAS claim/carrier hash, expected compare values and same allocated result ETag. An unused allocation is inert; a mismatched allocated/actual ETag or provider without this atomic preallocation-and-sign capability holds. No signed head may guess or claim an unknown postcommit ETag. `DrainHeadHash = SHA256("HX-EV-COORDINATOR-DRAIN-HEAD-HASH-1\0" || 01 || B(exact signed purpose-25 head claim) || B(exact purpose-25 carrier) || B(exact atomic backend CAS receipt))`; head tag `08` is exactly the preceding generation's `DrainHeadHash` or 32 zero bytes for the first head. Read back and verify every predecessor claim, carrier and CAS receipt before using a count. Present count zero has present `O(N)` value `0` and absent latest row; present positive count matches all rows `1..count`. An **absent** `O(N)` and absent row hash mean explicit `null`, allowed only with a signed legacy/no-drain absence declaration and complete coordinator-index generation/ETag readback; it does not assert zero historical invocations. Explicit null and present zero have different exact bytes and status values. No invented count or head can be derived from broker attempt totals.

Explicit `null` additionally requires `HX-EV-COORDINATOR-DRAIN-ABSENCE-1\0 || 01 || 0008` (≤16 KiB): ordered `01` U tenant, `02` B32 ScopeOpHash, `03` U OperationId, `04` N complete coordinator-index generation, `05` U exact ETag, `06` Q observation UTC, `07` U literal `LegacyUninstrumented` or `NoDrainStarted`, and `08` U pinned coordinator issuer. Distinct purpose `26` signs the exact record under the accepted issuer/SPKI/interval/revocation rules; its backend CAS/readback proves the same index generation and the absence of registered drain rows. The purpose-`25` nullable head's absent count/row fields must identify the same tenant, operation, generation and ETag. `LegacyUninstrumented` represents an unknown historical count as `null`, never zero; `NoDrainStarted` is permitted only before any possible drain invocation and still projects `null` to preserve the existing no-drain shape. A present zero requires a different signed head with count zero, not an absence declaration. Once a present count, including zero, has been signed and projected for an operation, no later absence declaration can replace it; such a record holds, so `DrainAttemptCount` never flips from `0` to `null`. Missing trust, unreadable historical index or a row under an absence declaration holds.

The complete referenced drain evidence is one discriminated byte string: `00 || u32 rowCount ||` each ordinal-ordered `B(exact drain-attempt record) || B(exact backend CAS receipt)` for a present count, or `01 || B(exact purpose-26 absence record) || B(exact purpose-26 carrier) || B(exact coordinator-index absence receipt)` for explicit `null`. Present row count must equal the purpose-`25` head count, including the canonical zero-row `00 || u32(0)`; the absent variant requires absent count/row hash in that signed head. The terminal drain source's tag `04` is `SHA256("HX-EV-TERMINAL-DRAIN-READBACK-2\0" || 01 || B(exact outbox/queue empty-state receipt) || B(exact purpose-25 signed drain-head) || B(exact purpose-25 carrier) || B(exact discriminated drain evidence))`. Its final coordinator fence, index generation/ETag and UTC must agree with the tag-`05` in-flight closure and final status record; read back every drain row, head predecessor and backend receipt to prove the complete contiguous count. The terminal status record binds this exact head/evidence image and count. Status inspection projects `DrainAttemptCount` as the present count (including zero) or `null` from the authenticated absent variant, preserving its existing nullable integer shape. A count beyond `Int32.MaxValue`, missing row, changed head, absent declaration with a row or unavailable coordinator authority is `CommandOutcomeHold`. Admission reserves the configuration's maximum drain rows and receipts within A8's referenced-evidence/operation quotas before Prepared; after the reserved limit, another drain attempt holds rather than truncating history or inventing a count. Retain the complete source through status, retry, rollback and incident obligations.

`HX-EV-TERMINAL-NO-ACCEPT-1\0 || 02 || 0008` binds `01` U OperationId, `02` B32 final set, `03` B complete attempt-set descriptor, `04` B exact broker durable reject-fence receipt (≤16 KiB), `05` B exact producer/coordinator attempt-disable receipt (≤16 KiB), `06` B32 drain-record hash, `07` Q fence UTC and `08` U exact `AuthMode`. Tag `03` is `u32 totalAttemptCount || B32 completeAttemptSetHash || u32 segmentCount ||` contiguous descriptors `u32 firstFlatOrdinal || u32 rowCount || B32 segmentHash`; ≤512 segments, ≤24 KiB descriptors and 0..64,000 attempts. Zero attempts have zero segments and the canonical empty root; otherwise every segment is nonempty. Each `HX-EV-TERMINAL-ATTEMPTS-1\0 || 01` segment contains its scoped header and `u32 rowCount` followed by ≤512-byte rows sorted uniquely by `(memberOrdinal, attemptOrdinal)`: `u32 memberOrdinal || u32 attemptOrdinal || B32 brokerOperationIdHash || B exact 16-byte fenceNonce || B32 exactPinHash || U definitive outcome || B32 exactReceiptHash`. Member ordinals match the final set; attempt ordinals are contiguous `1..actualFinalAttemptOrdinal` for each member with attempts, where that ordinal is ≤ its immutable signed maximum of 1..64. A member may stop earlier after Accepted or proven terminal exhaustion; zero-attempt members have no attempt rows. Only authenticated `Accepted` or `Rejected` is definitive; `Unknown` prevents terminality. Within one send OperationId the broker operation identity and global pin remain unchanged across renewed nonces; C5 flat `attemptOrdinal` equals its C2 parent-member row tag-`0d` cumulative prior-attempt count plus the local per-send-ID ordinal, and every member-wide ordinal is contiguous across all signed send rows; a new send ID is allowed only by C2's signed same-parent retry chain after complete class-01 Rejected proof, and its original MessageId/pin cannot change. No attempt follows Accepted. `segmentHash = SHA256(exact complete segment bytes)`; `completeAttemptSetHash = SHA256("HX-EV-TERMINAL-ATTEMPT-SET-1\0" || 01 || u32 totalAttemptCount || u32 segmentCount || B(each exact ordered segment))`. Reconcile every row against **every** full parent-member send row, its purpose-23 signed head/predecessor generations, purpose-20/21/22 attempt/result/head chain and the exact definitive result observation for each indexed send ID. `exactReceiptHash` is C2 `ResultObservationHash` of that signed definitive result/carrier; a prior signed Unknown remains in the verified chain and cannot be silently discarded. An unresolved Unknown holds terminality. A zero-attempt member needs both the separately signed pre-send reason/source and post-fence complete zero-attempt ledger, bound by its nonadmissibility record. The broker fence still covers this OperationId and all current/future member send IDs on every accept path.

`HX-EV-TERMINAL-POLICY-1\0 || 02 || 0008` binds `01` U OperationId, `02` B32 final set, `03` B32 `RetryPolicyHash`, `04` B complete member-decision descriptor, `05` B32 drain hash, `06` B32 no-accept hash, `07` Q decision UTC and `08` U exact `AuthMode`. Tag `04` has the same framed descriptor form with `u32 memberCount || B32 completePolicySetHash || u32 segmentCount`; member count exactly matches the final set's sorted unique 1..1,000 (≤256 V2) members, with 1..8 segments and ≤1 KiB descriptors. Each `HX-EV-TERMINAL-POLICY-MEMBERS-1\0 || 01` segment contains its scoped header and ≤512-byte rows sorted uniquely by final-set member ordinal: `u32 memberOrdinal || B32 MessageIdHash || B32 terminalReasonHash || N actualAttemptCount || O(B32) exact final-attempt receipt hash || O(B32) exact signed nonadmissibilityProofHash`. For a zero-attempt member count is zero, final receipt is absent (`00`) and nonadmissibility proof hash is present (`02` plus B32); for any attempted member the final receipt is present and nonadmissibility proof absent. Explicit null is invalid. Counts/reasons match the complete attempt set and fixed signed policy; an Accepted member has exact terminal reason literal `Accepted` and its authenticated Accepted receipt, while every failed reason must occur in the signed rule table with the required class. A member ending below its signed attempt maximum requires an exact class-`02` terminal Rejected receipt or an Accepted receipt; the maximum is a ceiling, not a mandatory number of sends. `completePolicySetHash = SHA256("HX-EV-TERMINAL-POLICY-SET-1\0" || 01 || u32 memberCount || u32 segmentCount || B(each exact ordered segment))`. Retryable failures cannot satisfy exhaustion.

All three segment kinds use the **same exact complete record framing**, with only their ASCII NUL-terminated domain separator differing: `HX-EV-TERMINAL-MEMBERS-1\0`, `HX-EV-TERMINAL-ATTEMPTS-1\0` or `HX-EV-TERMINAL-POLICY-MEMBERS-1\0`. Exact bytes are `domainSeparator || 01 || u16(7) || 01 B32 OperationIdHash || 02 B32 finalPublicationSetHash || 03 B32 coordinatorFenceHash || 04 N zeroBasedSegmentIndex || 05 N firstOrdinal || 06 N rowCount || 07 B rowBlob`, with one-byte tag numbers shown, draft §4 scalar encodings, no extra bytes and complete record ≤65,536 bytes. `coordinatorFenceHash = SHA256(B(exact terminal coordinator fence))`; each segment's fence hash must match the terminal source records. The terminal member ordinal is the one-based **position** in A8's immutable expected set sorted by its original `I event ordinal`; it does not replace or renumber that original event ordinal. `firstOrdinal` is the first terminal member position for roster/policy, or the one-based flat ordinal in `(memberPosition, attemptOrdinal)` order for attempts. It matches its descriptor; segment indexes are contiguous from zero. `rowCount` is 1..1,000 for roster, 1..125 for attempts and 1..125 for policy, and also equals the descriptor count and the first `u32` in `rowBlob`. The remainder of `rowBlob` is exactly `rowCount` repetitions of `u32 rowByteLength || rowBytes`; `rowByteLength` is 1..512, fits within the declared `B` length, and `rowBytes` is **only** the ordered typed row fields given above, with no tags, padding, JSON, alternate integer widths or trailing bytes. Attempt and policy `u32` ordinals/counts use checked big-endian; roster's `N` uses signed big-endian i64 and must be positive. Canonically partition the sorted complete rows into the longest contiguous prefix whose **complete encoded segment** fits 65,536 bytes and whose row count stays within that kind's cap, then repeat; a row that cannot fit in a fresh segment holds. The ≤1 KiB scoped-header and 64 KiB segment reservations, existing per-kind descriptor caps and operation reservations still apply: `125 × (512 + 4) + 1,024 = 65,524 ≤ 65,536`, `64,000 / 125 = 512` attempt segments and `1,000 / 125 = 8` policy segments at the worst permitted row size. The complete encoded header, including all tags and the `B` length, consumes its actual bytes and must be ≤1,024. Each descriptor hash is SHA-256 of those exact complete segment bytes. Every set root's `B(each exact ordered segment)` means the concatenation of one draft §4 `B(segmentBytes)` per descriptor in order, including its length, so no serializer choice changes a hash. Zero attempts mean no attempt segment, count zero, and the root hashes the separator, version and two zero `u32` counts with no `B` values. CAS/readback compares the exact bytes before the final terminal root is trusted.

Terminal rows contain fixed-size identity hashes **only as references**, not as substitutes for complete identifiers. For every `B32 XHash` above, compute `SHA256(U(exact full identifier))` for MessageId, destinationId, member send/broker OperationId and terminal reason, and `SHA256(U(exact original command OperationId))` for the segment header. The terminal verifier independently reads the complete authenticated A8 expected set and outbox/pin images for both 1,024-byte MessageId and destinationId values, the C2 complete parent-member send-ID rows, CAS receipts, purpose-23 signed head generations and per-ID purpose-20/21/22 attempt/observation chains and definitive result observation for each send ID, and the signed retry-policy reason table for each failed reason code (or the fixed literal `Accepted` for an accepted member). It recomputes each hash from those **full bytes**, matches ordinal, parent, destination, pin, outcome, nonce and receipt, and rejects missing, multiple, conflicting or altered references. A digest alone cannot prove a member or attempt. The complete A8 expected set remains under its existing 2 MiB bound; the signed policy, all full-ID images, receipts and compact terminal segments are independently reserved before A4 Prepared under the existing 64 MiB referenced-evidence and 1 GiB operation budgets. Preflight uses the maximum 1,024-byte U fields and provider receipt bounds, so a valid committed member cannot encounter a new 512-byte terminal-row cap after append. If even the compact row or complete referenced evidence cannot be reserved, admission holds before Prepared, never drops a committed member. The full source records and identifiers outlive all open retry, rollback and status obligations.

The signed policy's class-`03` reason table is closed over exact reason-specific source codec IDs, verifier versions and authorities; each admitted reason binds its immutable destination configuration, actor source and the independently signed authoritative condition that made this member ineligible **before its first send**. `HX-EV-MEMBER-PRESEND-1\0 || 01 || 000c` is ordered `01` U broker/policy issuer, `02` U authenticated tenant, `03` U original OperationId, `04` N one-based member position, `05` U MessageId, `06` U destinationId, `07` B32 RetryPolicyHash, `08` U exact class-03 reason, `09` B32 immutable destination-configuration hash, `0a` B complete reason-specific source record and signature carrier (≤8 KiB), `0b` B32 broker pre-send zero-accept/zero-queued ledger proof hash and `0c` Q decision UTC. Purpose `1d` signs the complete ≤16 KiB record before any attempt under the accepted broker/policy authority. The verifier reads the full source record, its named rule decoder, the policy, destination configuration and broker ledger, and checks that the condition preceded all possible sends; unavailable or merely current configuration is insufficient. At terminal closure, after the producer disable and broker reject fence, the broker supplies a signed complete operation/send namespace ledger under the same tenant/ScopeOpHash showing zero accepted, zero queued, zero in-flight and zero attempted entries for this member across all destinations and nonce IDs, with generation/ETag and fence order. Its full bytes and readback, not a Boolean or terminal fence alone, yield tag `0c` of the nonadmissibility record. Any prior attempt, unknown ledger gap or source mismatch prevents a zero-attempt row.

The only base class-03 source codec admitted by this candidate is `HX-EV-PRESEND-DESTINATION-REVOKED-1\0 || 01 || 0009`, named exactly by the policy row. Its ordered tags are `01` U authenticated tenant, `02` U original OperationId, `03` N member position, `04` U destinationId, `05` B32 planned configuration hash, `06` B32 signed permanent destination-revocation decision hash, `07` Q revocation-effective UTC, `08` B32 broker no-admission capability/configuration hash and `09` U authoritative revocation issuer. The complete ≤8 KiB source and purpose-specific signature carrier must be issued by the destination policy authority before the first possible send; the verifier reads back the exact revocation decision/configuration and proves that the permanent revocation was effective at the pre-send decision. Other reason codecs require an approved extension to this candidate's closed table before a policy can name them. A temporary outage, unsupported current configuration or broker timeout has no class-03 source.

Class-`03` requires a **pre-send broker admission transaction**, not a later revocation inference.

A member whose final definitive result is class-`01` Rejected at its signed maximum has typed state `PublicationRetryExhaustedHold`, keyed by authenticated tenant/ScopeOpHash/member and the complete signed parent-member/attempt heads. It remains a private, nonterminal A8 `failed` observation under the original immutable first-response pin. For authorized status lookup, project the existing `EventsStored`/code-2 public shape from the authenticated committed batch and its last nonterminal UTC revision, with `Retryable=false`, `RecoveryReasonCode="publication_retry_exhausted_hold"`, null terminal-only `FailureReason` and the original `RejectionEventType`, `TimeoutDuration`, `TenantId` and every other nullable public metadata value (including null versus value). Those metadata values come from the authenticated committed result; the last nonterminal revision supplies only the UTC timestamp. As C11h asserts, `AggregateId`, `EventCount`, `RejectionEventType`, `TimeoutDuration` and `DrainAttemptCount` therefore keep the committed result's values, although today's nonterminal `EventsStored` writer leaves them null. `false` here means no automatic publication attempt is armed, **not** a terminal command result. This explicit hold exception never projects status 6 (`PublishFailed`) or `published`. Status and support-safe diagnostics expose the hold code, member ordinal, maximum, exact final class-01 receipt hash and broker generation without payload or secret. Missing committed batch or last authenticated nonterminal UTC source is `CommandOutcomeHold` rather than an invented code-2 timestamp. Every status read reauthenticates the complete chain and hold source; missing proof is `CommandOutcomeHold`, not invisible exhaustion. No extra nonce/send ID, changed MessageId, inferred class-02 result or terminal closure follows merely from reaching the ceiling. The operator recovery gate under the **same original command identity** requires a separately approved signed policy/identity action, authenticated fencing of every old send/route obligation and proof that no old acceptance/effect can emerge before any explicitly authorized continuation. Until that action and readback exist, publication remains held indefinitely and replay of the committed command remains blocked. The current `CommandStatusController` emits `Retry-After: 1` for **every nonterminal** `EventsStored` result, including this hold with `Retryable=false`; the header is a one-second **status polling interval**, never authority to reissue publication, send a new ID or retry the command. The status body keeps the committed result's original rejection event type even for a rejection event. A future 6.6 controller/response change that suppresses or changes this header requires a compatibility gate for existing clients and tests proving the same hold remains pollable and cannot trigger publication; this candidate changes no runtime response behavior.

Before the first possible parent-member registration, enqueue or broker accept, after freezing the A8 member plan/policy and authenticating the reason-specific permanent source, the broker atomically installs a permanent rule keyed by `(U tenant, B32 ScopeOpHash, N member position)` in the same linearizable namespace used by every destination's parent-member CAS, enqueue and acceptance paths. This rule rejects all current/future send IDs, aliases, nonce attempts and mode conversions for that member. Its install CAS is conditional on complete zero Accepted, queued, in-flight, registered and parent-send-row entries **since the namespace's initial generation**, not merely the latest attempt. The producer cannot open a send path before this rule or a normal first send-row path wins the same CAS; if either send evidence exists, zero-attempt terminality is permanently unavailable. The exact signed `HX-EV-MEMBER-PRESEND-ADMISSION-1\0 || 01 || 000e` (≤16 KiB) contains ordered `01` U broker admission issuer, `02` U tenant, `03` B32 ScopeOpHash, `04` U original OperationId, `05` N member position, `06` U MessageId, `07` U destinationId, `08` B32 RetryPolicyHash, `09` B32 immutable destination/source configuration hash, `0a` N broker installation generation, `0b` U resulting broker ETag, `0c` B32 exact permanent rejection rule and reason-source hash, and `0d` B32 complete pre-send zero-ledger readback root and `0e` Q broker installation UTC. Tag `0c` is `SHA256("HX-EV-PRESEND-RULE-SOURCE-1\0" || 01 || B(exact permanent rejection rule) || B(exact signed reason-specific source))`; tag `0d` is `SHA256("HX-EV-PRESEND-ZERO-ROOT-1\0" || 01 || B(exact zero snapshot) || B(each ordered partition proof))`. The broker signs the admission record with distinct purpose `24` and pins its issuer/SPKI/trust domain to the accepted pre-Prepared destination configuration. Verify signed tag-`0e` broker installation UTC against the exact CAS receipt UTC and the issuer's `[notBefore,notAfter)` interval, broker UTC at install, current revocation, purpose, tenant/parent/member/destination and reason-specific source. Expiry after install requires retained historical trust and current nonrevocation; an unpinned or substituted broker signer is invalid.

The installed rule's exact bytes are `HX-EV-MEMBER-PRESEND-RULE-1\0 || 01 || 000a`: ordered `01` U tenant, `02` B32 ScopeOpHash, `03` U original OperationId, `04` N member position, `05` U MessageId, `06` U destinationId, `07` B32 RetryPolicyHash, `08` B32 immutable configuration hash, `09` B32 exact signed permanent reason-source hash and `0a` U literal `RejectAllFutureSends`; ≤16 KiB. Its member-namespace CAS receipt binds the complete rule bytes, install generation/ETag and the prior absent rule/send-row state; it is read back before purpose-`24` issuance. The complete partition manifest is `HX-EV-MEMBER-PRESEND-PARTITIONS-1\0 || 01 || u32 partitionCount ||` each sorted unique `U destinationId || U aliasId || N generation || U ETag || B32 acceptedEmptyRoot || B32 queuedEmptyRoot || B32 inFlightEmptyRoot || B32 registeredEmptyRoot`. The signed frozen destination configuration supplies exactly the partition/alias set, so a missing or extra row conflicts; `partitionCount` is positive and preflighted against the 64 MiB referenced-evidence budget. Each empty root is the broker's backend-authenticated complete index root at the rule-install generation, with zero-count readback and no omitted shard; byte-identical full manifest/readback, not only its digest, is required. The manifest hash in zero-snapshot tag `06` is `SHA256("HX-EV-MEMBER-PRESEND-PARTITIONS-HASH-1\0" || 01 || B(exact manifest))`.

The zero-ledger root hashes the exact broker-authenticated snapshot `HX-EV-MEMBER-PRESEND-ZERO-1\0 || 01 || u16(8)` with ordered `01` B32 same parent-member namespace hash, `02` N initial generation, `03` N installation generation, `04` U installed-rule ID, `05` U broker configuration ID, `06` B32 complete indexed destination/alias partition-root manifest, `07` B sixteen bytes containing four checked big-endian `u32(0)` counts in Accepted, queued, in-flight, registered order, and `08` U snapshot ETag. The manifest enumerates all destination partitions/aliases from the signed policy/configuration, with a signed completeness root; each partition has an exact empty-index CAS/ETag readback at the installation generation. Broker installation, zero snapshot and rule share one atomic generation/ETag, and admission/registration/enqueue consult the same installed rule before any duplicate or new-key path. Read back the **complete** manifest and all partition index proofs, exact rule bytes, reason-specific source, broker generation/ETag and signed record; a hash or zero counter without the complete authoritative index is insufficient. The purpose-`1d` pre-send decision tag `0b` is exactly `SHA256("HX-EV-PRESEND-ADMISSION-PROOF-1\0" || 01 || B(exact purpose-24 admission record) || B(exact purpose-24 carrier) || B(exact zero snapshot) || B(each ordered partition proof))`; its separate reason-source tag remains unchanged. All records are retained through terminal/status and rollback. A late revocation, missing partition, capability hash or terminal reject fence cannot retroactively establish this pre-send condition.

The post-fence ledger proof is the signed `HX-EV-MEMBER-NO-ATTEMPT-1\0 || 01 || 000c` record: `01` U authenticated tenant, `02` B32 ScopeOpHash, `03` U original OperationId, `04` N member position, `05` U MessageId, `06` U destinationId, `07` B32 complete broker parent-index head, `08` B32 producer-disable receipt hash, `09` B32 broker reject-fence receipt hash, `0a` B32 complete destination queue/outbox/in-flight empty-state readback root, `0b` N zero accepted/queued/attempted count and `0c` Q final broker observation UTC. The purpose-`1f` broker authority signs its complete ≤16 KiB bytes after the reject fence and final empty observation. The broker verifier reads the full append-only send namespace and attempt/receipt ledger for the tenant/parent/member through the fenced generation, checks the zero count and all destination queues, and recomputes the exact root; a count without that complete authenticated ledger is insufficient. For this zero-attempt branch tag `07` is exactly 32 zero bytes, accompanied by a complete authenticated absence readback of the parent-member chain namespace from its initial generation through the installed pre-send rule and final fence; a nonempty send row, merely missing head or index gap holds. The signed nonadmissibility record tag `0c` is `SHA256(B(exact no-attempt record) || B(exact purpose-1f carrier))`. The pre-send proof at tag `0b` is `SHA256(B(exact presend record) || B(exact purpose-1d carrier) || B(exact signed reason-specific source) || B(exact purpose-24 admission record and carrier) || B(exact broker zero snapshot and complete partition proofs))`. Verify both exact records and their source bytes against the final A8 set and policy on every public terminal read.

A zero-attempt reason is `HX-EV-MEMBER-NONADMISSIBLE-1\0 || 01 || 000c` with ordered `01` U configured issuer ID, `02` U original OperationId, `03` N final-set member ordinal, `04` U MessageId, `05` U destinationId, `06` B32 exact pin hash, `07` B32 `RetryPolicyHash`, `08` U closed nonadmissibility reason code, `09` Q decision UTC, `0a` B32 broker reject-fence receipt hash, `0b` B32 exact signed pre-send decision/source proof hash and `0c` B32 exact broker no-attempt ledger proof hash. Its ≤16 KiB exact bytes are signed in the draft §6 carrier with distinct purpose `15` by the accepted broker/policy authority; verify issuer, SPKI, signature, purpose, interval/revocation, matching tenant-scoped original operation/member/policy/fence, complete signed pre-send source and complete post-fence zero-attempt ledger readback. The record must prove that this member could not be admitted under the frozen policy before any send; an unavailable broker or unknown prior attempt is not such proof. Retain and read back the complete signed record under the A8 referenced-evidence budget. `SHA256("HX-EV-MEMBER-NONADMISSIBLE-PROOF-1\0" || 01 || B(exact record) || B(exact signature carrier))` is the nonadmissibilityProofHash in **both** segment rows; their descriptor hashes feed the drain/policy source hashes and final terminal root. Missing, mismatched or revoked proof prevents public terminality.

The pre-send admission, post-fence no-attempt and nonadmissibility records and their exact source images/receipts are verified under one fence/head; source hashes alone confer no authority.

The three source hashes and final root have one acyclic byte order. For each terminal source, exact claim tag `08` selects its authentication bytes before creation. `Auth(x)` is exactly `01 || B(exact purpose-specific signed carrier)` when tag `08` is `SignedCarrier`, or `02 || B(exact backend-authenticated post-CAS receipt)` when tag `08` is `BackendCas`; any other value or discriminator/byte mismatch holds. For `SignedCarrier`, the named purpose-specific issuer signs the complete eight-tag claim including `AuthMode`; if the signed record is also persisted by CAS, `SourceCas(x)` is that exact authenticated storage receipt, otherwise it is the empty byte string. For `BackendCas`, `SourceCas(x)` is always the empty byte string because the one post-CAS receipt already appears inside `Auth(x)`. Every backend receipt, in either position, names only `SHA256("HX-EV-TERMINAL-INSTALLED-1\0" || 01 || B(exact pre-CAS eight-tag source claim))`, expected generation/ETag, resulting generation/ETag, authority and commit UTC; it never names its own source hash. The enclosing `B(SourceCas(x))` always appears once, including when empty. A signed carrier cannot be supplied for `BackendCas`, a backend receipt cannot substitute for `SignedCarrier`, and no writer or reader may choose the shorter variant after seeing a result.

`Evidence(x)` is `u32 count ||` one `B(exact authenticated item)` per item in the fixed order below. The count is at least one, because every role's fixed order begins with its required descriptor; a zero count holds. The drain order is its exact roster descriptor, then each complete roster segment in descriptor order, then each segment CAS/readback receipt, then the final queue/outbox/in-flight readback, then exact purpose-25 drain-head claim/carrier/CAS receipt and every predecessor head/receipt in ascending generation, then each coordinator drain row/CAS receipt in ascending ordinal (or the purpose-26 absence claim/carrier/index receipt), then the exact final coordinator-fence receipt. The no-accept order is its exact attempt descriptor, then each complete attempt segment and CAS/readback receipt in descriptor order, then the exact broker reject-fence receipt, producer-disable receipt, complete signed send/attempt ledger and final empty-state readback. The policy order is its exact member-decision descriptor, then each complete policy segment and CAS/readback receipt in descriptor order, then exact signed retry-policy claim/carrier, each full member identifier/outbox/pin image and every definitive C2 result observation/carrier in member and attempt order, each zero-attempt pre-send source/carrier and post-fence ledger/carrier where applicable. Counts, order, complete bytes, signatures, ETags and full identifiers are mandatory; absent evidence holds.

`TerminalDrainSourceHash = SHA256("HX-EV-TERMINAL-DRAIN-SOURCE-1\0" || 01 || B(exact eight-tag drain claim) || B(Auth(drain)) || B(SourceCas(drain)) || B(Evidence(drain)))`. Drain claim tag `04`, tag `08` and its descriptor are verified before this hash. No-accept claim tag `06` is exactly `TerminalDrainSourceHash`; `TerminalNoAcceptSourceHash = SHA256("HX-EV-TERMINAL-NO-ACCEPT-SOURCE-1\0" || 01 || B(exact eight-tag no-accept claim) || B(Auth(no-accept)) || B(SourceCas(no-accept)) || B(Evidence(no-accept)))`. Policy claim tags `05..06` are exactly these drain/no-accept hashes; `TerminalPolicySourceHash = SHA256("HX-EV-TERMINAL-POLICY-SOURCE-1\0" || 01 || B(exact eight-tag policy claim) || B(Auth(policy)) || B(SourceCas(policy)) || B(Evidence(policy)))`. Proposal tags `07..09` are respectively these three full-source hashes. `TerminalProofRoot = SHA256("HX-EV-TERMINAL-PROOF-ROOT-1\0" || 01 || U authenticated tenant || B32 ScopeOpHash || B32 exact final failed A8 head hash || B32 exact final publication-set hash || B32 TerminalDrainSourceHash || B32 TerminalNoAcceptSourceHash || B32 TerminalPolicySourceHash || B(exact eight-tag drain claim) || B(Auth(drain)) || B(SourceCas(drain)) || B(exact eight-tag no-accept claim) || B(Auth(no-accept)) || B(SourceCas(no-accept)) || B(exact eight-tag policy claim) || B(Auth(policy)) || B(SourceCas(policy)))`. The root consumes each complete authenticated source claim, its declared authentication bytes and any separate CAS receipt directly, as well as ordered segment evidence through the three hashes. Pointer tag `09` equals this root; pointer tag `07` equals the retained first proposal/carrier hash. Every proposal/pointer/status reader recomputes the full sequence from retained bytes, provider receipts and readbacks, with no writer-selected subset or postcommit ETag inside a pre-CAS claim.


Terminal closure has this required linearization order: (1) CAS-disable the producer/coordinator for the original OperationId under a durable fence, freezing the complete member/send-ID namespace and blocking new attempts; (2) atomically install and read back the broker reject fence for that **operation namespace**, so no future accept can succeed even with a delayed or newly presented ID; (3) query/reconcile every send that may have been accepted before the broker fence, retaining each Accepted receipt and definitive rejection, then drain all destination queues, outboxes and in-flight ledgers; (4) perform the **final** empty-state observation/readback after the broker fence, under the same fence generation, and build the drain/no-accept/policy records; (5) authenticate the final failed A8 head and its immutable clock/finalization receipt, CAS-create the branch-scoped terminal proposal, then atomically CAS the authoritative terminal pointer/closure index conditional on that exact head ETag and broker fence; public projection follows only pointer/head/proof readback. An accept between steps 1 and 2 is included in step 3; an accept after step 2 contradicts the broker fence and holds as an incident. Every source timestamp/ETag and broker fence generation is checked for this ordering; a stale empty observation cannot terminalize. A rejected fence installation, unknown send, changing queue, missing key or unproven closed delivery horizon is `CommandOutcomeHold`. The status reader authenticates the final head, terminal pointer and proposal, exact source records, at least one final nonaccepted member, every retained Accepted receipt and the ordered fence/empty evidence on each authorized lookup. Retry, status revision or rollback cannot un-fence the same OperationId or change the immutable first POST pin. Closure retains all required pin/key/source bytes until obligations end.

The live `ReplayController` includes `PublishFailed` in its replayable status set and resubmits the archived command with new correlation/MessageId. At the existing replay route, a terminal `PublishFailed` **must** pass a new authenticated replay-safety gate before mediator submission or ID allocation. Its default result is the existing 409 conflict shape with support-safe `ReplayPublicationConflict` reason: an eventful committed batch, and especially a partial Accepted set, must never be re-executed as a fresh command. A safe fresh-command replay requires independent authenticated proof that the old operation committed **no** domain event/result and no publication acceptance; C5's terminal `PublishFailed` has a committed batch root, so it cannot satisfy that proof. Recovery of a partial or zero-Accepted committed set uses a separately approved publication-resume operation that preserves original MessageIds, pins, accepted receipts and first POST bytes; it never invokes the archived command handler anew. Legacy status-6 records without the complete proof hold the same 409 gate until independently reconciled. Keep the public enum, route and response model; denial adds no success claim. A cancellation or lost reply after the gate cannot skip its proof.

## C6. Capability gates, rollout and package compatibility

The **entire** 6.5b ten-item integration handoff is a simultaneous activation checklist:

| Handoff | 6.5c gate / rollback disposition |
| --- | --- |
| 1. Current versus historical proof | Authenticate fresh purpose-10 source separately from A5 historic codec-02 complete save/provider images; valid retained V1 branch-02 and corrupt disposition remain distinct. Never require old commit ETag to equal today's head. |
| 2. Old writer/endpoint fence | Fence pre-existing V1 appenders at gateway **and actor**, reconcile in-flight old writes; new bounded evidence-writing V1 serves only after same-save/receipt probe. V1-only endpoints never receive V2 or mode-bearing work. |
| 3. Purpose-12 selector/trust | Install purpose-12 selector keys and revised TrustMapDigest verifier-first. Attest one new per-domain RegistryFingerprint across serving peers; restart stale paged operations at page 1. Retain historic fixture/pin/key obligations, including the distinct purpose-13 broker grant/renewal authority where an accepted route remains owed, purpose-2a first-send membership outcome authority, purpose-2b canonical physical-object mapping authority and purpose-2c retained-object extension authority. |
| 4. Route bounds/capability | Pin B6 complete phase reservation and R/W/legacy-array/deployment budgets; 64 MiB event + 64 MiB prior state + positive work holds. Select only a proven bounded current-type route, including all multi-type capabilities. |
| 5. Retention/rollback | Keep source, purpose-01/02/06/10/11/12 event keys, purpose-13 historical broker-grant/renewal keys and complete CAS heads/trust intervals, purpose-14 catalog-filter, purpose-15 member-nonadmissibility, purpose-1b physical capture-scope, purpose-1c send-parent keys, purpose-20/21/22/23 attempt/result/attempt-head/member-head authorities, purpose-24 pre-send admission, purpose-25/26 drain head/absence, purpose-27 capture-closure, purpose-28 physical-filter delivery identity, purpose-29 terminal-proposal closure, purpose-2a first-send membership outcome, purpose-2b canonical physical-object mapping and purpose-2c retained-object extension authorities, purpose-1d pre-send and purpose-1f no-attempt ledger keys/trust intervals, accepted-revision catalog predicate/input and transform bytes, old approved fingerprints, migration authority/decoder, backend evidence, pins, route decisions/reservation owner-fence histories/reconciliation proofs/receipts, broker-owned full-byte references or AD-31-only tagged references, canonical alias/proof mapping chains, cross-kind identity attachments and the one complete shared addressed/unidentified obligation fence with every version link, signed capture scopes, terminal proposals/pointers/closure CAS receipts, eight-tag source records with declared Auth bytes, segments/pre-send and zero-attempt proofs and response records through event/queue/retry/backup/rollback obligations. No capable endpoint → `RollbackReaderCapabilityHold`. |
| 6. Fold/query catalog | Activate B7 `5a` fold-mode and `5b` query catalog rows with pinned deployment capability. Read/Apply/handler semantic change needs authenticated rebuild; F-only write change refreshes transient proof without semantic invalidation. |
| 7. Cache classification | Atomically activate versioned-cache classification and quarantine old entries; no stale cache claims current query or route state. |
| 8. Storage ceilings | Pin B6 1 GiB **per-operation** quota and one **deployment** replay-storage ceiling across replicas, replay and B9 exports; ambiguous deletion retains charge. Named 64 GiB retained state has its own shared cap. Pin C1's per-tenant and deployment **publication-retention** ceilings (exact byte counts, `1 GiB ≤ tenant ≤ deployment`, per-object overhead `o`) over global pins, legacy side records and fenced retained objects; each global pin is charged at its exact size at the pin CAS before any send, and each side record or retained object before its write or attach; a full counter is `PublicationPinCapacityHold`. At a pin CAS the events stay stored but no pin or A8 revision zero exists, so the POST reply and status inspection return A8's `CommandOutcomeHold`. These two levels are discovered after commit and supersede 6.5a A8's no-post-commit-discovery rule for those levels only; command admission accepts no backpressure from them. |
| 9. Final visibility | Replay, timeline, query, export and named projection rows are visible only through authenticated final pointer/complete proof; partial generations authorize no subscription/command/publication status. |
| 10. Admin timeline | Disclose B9 behavior: target above 1,000 events/64 MiB cumulative timeline state or absent qualified protection returns `TimelineLimit`/`TimelineProtectionHold`, without partial timeline. |

Reader-first activation also needs A3 bounded V1 writer/result ingress, streaming raw provider readback **before typed materialization**, complete valid retained V1 signed manifest/sidecars/branch-02 or independently approved corrupt disposition, historical global MessageId collision inventory and same-backend cross-instance reservation/CAS proof. A5 new V1 branch-01 and V2 complete actor receipt capability precede their reads; a dormant binary advertises no active read capability. Keep old source/wire/DTO constructors and `EventStoreDomainEventContext` binary compatibility through additive optional members; old callers are V1 only under exact alias/capability gate. Public status compatibility: C5's `PublicationRetryExhaustedHold` projects nonterminal `EventsStored` with `Retryable=false`, a `RecoveryReasonCode` and the committed result's metadata, which shipped surfaces contradict. The `CommandStatusRecord` `Retryable` XML doc and the command-status retryability table in `docs/operations/drain-failure-reason-codes.md` define `false` as terminal. The `CommandStatusRecord` class summary gives non-terminal states null terminal-specific fields; its `EventCount` and `TimeoutDuration` parameter docs restrict those fields to `Completed` and `TimedOut`; and the status response-field table in `docs/reference/command-api.md` restricts `eventCount` to `Completed` and `rejectionEventType` to `Rejected` and has no `retryable` or `recoveryReasonCode` row. The `CommandStatusController` status endpoint's OpenAPI remarks, the `CommandStatus.PublishFailed` XML doc, the status sections of `docs/reference/command-api.md`, `docs/concepts/command-lifecycle.md` and the generated `docs/reference/api` pages for `CommandStatus` and `CommandStatusRecord` make a publication failure terminal `PublishFailed`. That guide's `recoveryReasonCode` field also names only values from its reason-code table, which has no `publication_retry_exhausted_hold` row. Story 6.6's compatibility gate must verify the integration amendment of every listed surface and that table before activation. It must also search the repository for any other shipped XML doc, OpenAPI remark or docs page that defines command terminality, `PublishFailed` or per-status field nullability; this list is the gate's floor, not its limit. Package and consumer manifests pin actual implementation/options/transitive managed/native dependency bytes and backend identity; changed package/handler graph cannot advertise unchanged capability. AOT/trimming is not claimed. A missing provider primitive holds affected domain/route; fixture-only hashes and historical V23 probe do not confer readiness. Epic 8 remains optional.

After reader/consumer, effect provider, capture and broker gates pass, enable binary V2 per domain/component/topic under current signed membership. Migrate queued JSON by C4 and reconcile old markers/outboxes/broker unacked counts before removing old ingress. Once V2 history exists, every serving command, replay, projection, rebuild and subscription endpoint in forward **and rollback** deployment must prove V2 read/evolution capability for all retained versions; returning writer mode to V1 does not erase V2 history. Fence a V1-only endpoint before Apply/effect; no capable endpoint is `RollbackReaderCapabilityHold`. A trust-only rotation refreshes transient proof and preserves compatible state after verification; read/Apply or selected handler semantic change requires authenticated replay/rebuild or approved migration. An unknown external member, lost key, changed route set, expired claim or unsupported rollback holds send/effect without acknowledgement. Every active logical consumer needs its own exact lease/probe, even behind one physical route.

Cancellation before preparation CAS leaves zero mutation. After durable preparation but before actor save, release requires proven no commit; after save begins A5 readback decides truth under one bounded recovery attempt then durable ownership/hold. Before first send, cancellation leaves committed outbox/pin pending; after send begins, broker receipt reconciliation precedes retry. After effect commits but before physical ack, redelivery reads receipt and completes only missing routes; cancellation after ack cannot retract it. Projection checkpoints/notification outboxes advance only after their independent fenced readback, with exact-byte notification retry. No cancellation branch labels a valid addressed event poison or removes a committed pin.

## C7. Outcome and future provider vectors

| Frozen matrix or risk | Model check below | Future production/provider/crash proof (unexecuted) |
| --- | --- | --- |
| Retry and key rotation | C01/C01b/C01c/C01d/C02/C02b/C02c/C02d/C02e/C02f/C07/C11a/C11d | Two independent verifiers recompute one canonical `destinationId` from the pinned outbox intent; fill a tenant's and then the deployment's publication-retention counter and require `PublicationPinCapacityHold` at the pin CAS, with no pin, send or A8 revision zero and `CommandOutcomeHold` public status until capacity readback. Crash after actor save/pin/send/accepted receipt; compare exact source, body, attestation, same-mode bytes, complete original ordered application/broker header image and six-header projection, purpose-1c and 20/21/22/23 issuer/trust intervals and current effective route. Query each nonce attempt and its complete signed observation chain plus every parent-member send-ID row/head; a result without a registered row holds, race two successors from one Rejected ID and reject omission, wrong purpose and stale head; an old Rejected remains Rejected after later acceptance, while unresolved Unknown holds. Change membership after pin but before first send: require the complete zero-send namespace proof and one purpose-2a create-once `ContinueSamePin` outcome only for byte-identical request/accepted images, otherwise retain the original pin under `FirstSendMembershipChangedHold`. Exercise same-key duplicate non-routing headers with original order/casing preserved, a changed request image even when accepted bytes match, and case-fold-colliding `Content-Type`/CloudEvent/attestation headers; authorized Binary/Structured conversion pins each mode-specific `Content-Type` in its own complete image. Changed bytes under one tenant-scoped broker operation key conflict; equal send IDs in different tenants remain independent, while delayed/new member send IDs in the fenced tenant carry the original parent binding and fail its terminal fence; missing old trust holds. |
| Multiple routes | C01c/C03/C03b/C03c/C03d/C03e/C06/C11c/C11d | Two logical routes behind one physical subscription and two physical subscriptions reusing one HandlerRouteId; the latter must select distinct eight-field effect keys while redelivery selects the original key. Crash after effect transaction allocation and after the precommit record; inspect the atomic postcommit provider receipt/readback and exclude any receipt that had to guess its version/ETag. Then inspect one exclusive route-decision CAS and full-size effect receipt per route, full handoff, accepted-revision filter input and no broker ack until second receipt. Delay a filtered route beyond ordinary claim expiry with retained acceptance-time proof, then revoke its key and require hold. Leave/rename/provider replacement must drain or preserve the exact `HistoricalAcceptedObligationHash`, grant and key; append two exact purpose-13 renewals at that obligation key, reject a gap/changed owner, race two replacements on the same old-obligation-scoped mapping CAS, and require duplicate mappings to compare complete reconciliation, exclusion and ownership evidence before following. Query every uncertain old-provider effect and prove cross-provider exclusion before replacement invocation. Changed provider/endpoint/evidence bytes on the same stable key must conflict. Race two immutable Accepted-delivery log IDs at one reverse-index key and reject the loser before a second log or filter OperationId. Chain two takeovers and inspect tag-02 exact handoff/pin hash, subscription identity, every old owner/fence/ETag and reconciliation source through the final decision. |
| Legacy handoff | C01d/C04/C04b | Queued original JSON and old marker; compare every exact `HX-EV-LEGACY-HANDOFF-1` tag `01..17`, source/route set/side record, whitespace-equivalent decoded value, each bounded exact attempt record and deterministic per-variant side key/link. Race two writers after variant count 63 and prove only one atomic reverse-index/entry/attempt/side/link/head bundle reaches ordinal 64; every distinct sixty-fifth variant holds before a partial write or 2xx. Crash/lost acknowledgement before and after that bundle, then require full body/core/header byte readback before receipt reuse, matching/conflicting/ambiguous prior binary pin and changed payload/header including a same-body changed-core/header retry. Crash before/after pointer and each route receipt; an empty historical set needs its purpose-28 signed Accepted-delivery-derived physical-filter OperationId and receipt; changed broker attempt ID must reuse the same create-once key; old physical JSON ack waits for the complete set; an addressed poison duplicate must recheck the shared capture-set fence. |
| Poison/capture | C01b/C01d/C04b/C05/C05b/C05c/C05d/C11b | Separate Binary/structured encoded, decoded, attestation and total header boundaries; physically feasible 128 MiB raw/protected-output side-record boundary, malformed/unidentified carrier, structured addressed poison above local AD-31 capture, changed full bytes at stable physical scope, lost blob/index readback and retry exhaustion. Prove purpose-1b isolated physical capture scope, purpose-16 identity, purpose-17 historical nonadmissibility/fence, purpose-18 active retention, purpose-2b canonical object mapping and purpose-2c cross-kind retained-object extension against complete byte/header readback for both AD-31-only and broker-reference authority. Resolve two aliases/proof generations through one authority-scoped provider-native handle and canonical-ID CAS chain; permit equal handle text in different scopes, but reject a reverse alias mapped to another handle/canonical ID. A refreshed proof advances that chain without changing the fence key, while a changed canonical ID conflicts. No 200 without the post-handoff capture link, complete framed addressed open entries and independently authenticated closures, atomic post-CAS generation/ETag receipts and all addressed quarantine decisions, or the separate unidentified signed no-route physical quarantine receipt and its purpose-18-anchored complete physical version chain. Test addressed-first→unidentified and physical-first→addressed construction under one discriminated initial anchor, two **handoffs** plus an unidentified duty sharing one canonical retained object, each complete nine-field `HX-EV-CAPTURE-IDENTITY-ATTACHMENT-2` retaining its own identity/scope/opening source, and each separately keyed forward record retaining the later capture-link or purpose-18 physical receipt without a future hash in the attachment. One fifteen-field purpose-2c object-wide union CAS, each handoff's complete route binds, added duty, closure of only one handoff, lost CAS acknowledgement, changed ETag without a version, and original/duplicate 2xx after version advance all require exact full-byte retention. |
| Rollout/time | C01/C06/C09 | Equal instant/different offset Binary and structured paths; old endpoint joins after V2 append, purpose-12/key rotation, multi-replica capacity, same-revision configuration/probe/nonce mutation and lease-expiry acceptance race. |
| A8 failure/recovery | C08/C08a/C08b/C08c/C08d/C08e/C08f/C08g/C08h/C10/C11e/C11f/C11g/C11h | Empty eventful set, partial Accepted set, definitive rejection later retried, ordered producer/broker fences and final empty observation, signed pre-Prepared retry-policy and acyclic member plan, full 1,024-byte identifiers through compact terminal rows, A8 immutable r+1 outcome reconciliation, orphan-safe revision-clock reservation/head-CAS finalization/readback and rejection of a skipped A8 outcome revision before creation, segmented complete roster/attempt/policy proofs including the atomic signed pre-send rejection rule/zero-admission ledger and separate post-fence complete zero-attempt ledger, explicit zero-event no-op without policy, permanent closure and coordinator drain-ledger count/explicit-absence status projection; deny fresh ReplayController resubmission of a committed `PublishFailed`, including partial acceptance. Derive proposal tenant/scope/head only from its retained reservation, decode the signed drain-head tag-07 ETag against the atomic CAS receipt, and hash each complete eight-tag terminal source claim with its declared `SignedCarrier`/`BackendCas` Auth bytes, separate SourceCas bytes and ordered descriptors. Inspect exact first pin/head, purpose-29 signed branch-scoped terminal proposals and pointer tag-07 carrier hash, class-01 Rejected-at-maximum `PublicationRetryExhaustedHold` with stable nonterminal public status/operator gate, authoritative pointer/closure CAS readback, authenticated **failed** final A8 head, source records and broker reject fence; a published head with the same bytes/ETag must not close a terminal pointer. |

Models do **not** establish production provider support. Vectors must inspect actor/provider raw bytes and complete A5 generation images; global pin or authenticated full-byte tombstone comparison source; signed broker claims, complete request/accepted mode and header readback, receipt and physical ack; route effect/receipt counts; encrypted AD-31 capture/readback; first response pin/head; and last-good checkpoint after each injected crash. Run on the configured production provider and a second independent provider or conforming harness. Do not mark activation ready from a runtime build, old tests or local arithmetic.

### Executable local codec and state-model checks

The block reads the unchanged V17 body. C01 checks both `T` placements byte-for-byte; C01b and C04b check independent transport and side-record arithmetic; C01c fixes the canonical `destinationId` known answers and C01d the publication-retention ceilings, which C02e charges at the pin CAS before the pin exists and A8's revision zero can form. C02–C10 and focused C02b/C02c/C02d/C02e/C02f/C03b/C03c/C03d/C03e/C05b/C05c/C05d/C08a/C08b/C08c/C08d/C08e/C08f/C08g/C08h/C11a–C11h model decisions, framing and crash boundaries; every family prints one uniquely labelled line, and §Verification lists all of them; injected auth/readback booleans stand for **unexecuted** provider evidence. The focused models parse only the explicitly modeled claim/receipt fields (including C11f's full drain head/CAS pair and C11g's typed terminal sources); they do not validate real signatures, emulate provider transactions or prove broker linearizability.

```python
from pathlib import Path
import hashlib
import re
import json
import base64
import binascii

draft = Path('_bmad-output/implementation-artifacts/spec-event-versioning-upcasting.md').read_text()
body = bytes.fromhex(re.search(r'^V17DeliveryBody=([0-9a-f]+)$', draft, re.M).group(1))
assert len(body) == 842
ticks = bytes.fromhex('08de48c8b4f80000')
old = b'\x09' + ticks + b'\x00\x00'
assert body.count(old) == 1

def digest(value):
    return hashlib.sha256(b'HX-EV-DELIVERY-1\0\x01' + len(value).to_bytes(4, 'big') + value).hexdigest()

def offset(minutes):
    return body.replace(old, b'\x09' + ticks + minutes.to_bytes(2, 'big', signed=True))

assert digest(offset(0)) == '54a83b017e8357120374f60a175c438f48b0cd80013e065aa93360670a3f22ad'
assert digest(offset(60)) == 'fa9dcf5c6ce3b8fe79a1b4bb6fee665f65431c8be5e10ac4af34ced59e6fb02e'
assert len(offset(60)) == 842 and offset(0) != offset(60)

def cloud_time(minutes):
    value = offset(minutes)
    marker = b'\x20\x00\x21\x00\x22'
    assert value.count(marker) == 1
    return value.replace(marker, b'\x20\x00\x21\x02' + ticks + minutes.to_bytes(2, 'big', signed=True) + b'\x22')

assert len(cloud_time(0)) == len(cloud_time(60)) == 852
assert digest(cloud_time(0)) == '36cbbdd4d189651f90a150e0cccdd50a78495809e6decd9adc0296195c2444a4'
assert digest(cloud_time(60)) == '6a5b849b4f8399eb61a32becfaa496d970ff4e55a626737895c0bbdd4d70fcc1'
print('C01 T/O(T) equal-instant offset bytes passed')

class Hold(Exception): pass
class Conflict(Exception): pass

def must_raise(error, action):
    try: action()
    except error: return
    raise AssertionError(f'expected {error.__name__}')
def must_raise_typed(expected, action):  # Any other exception type fails as an assertion, not a crash.
    try: action()
    except Exception as error:
        assert isinstance(error, expected), f'expected typed {expected.__name__}, got {type(error).__name__}'
        return
    raise AssertionError(f'expected {expected.__name__}')
def must_hold_typed(action): must_raise_typed(Hold, action)

MIB = 1 << 20
ATTESTATION_MAX = 6123  # One bound for both modes: 18-byte name + 8,164 Base64 bytes + 8 framing = 8,190.
ATTESTATION_HEADER = len(b'ce-hyevattestation')
ATTESTATION_KEY_ID_MAX = 738  # Purpose-02 delivery key ID: 5,385 fixed/claim bytes + 738 = 6,123.
def trust_key_id(key_id):  # Checked when the trust map is pinned, before any admission.
    if not isinstance(key_id, bytes) or not 1 <= len(key_id) <= ATTESTATION_KEY_ID_MAX: raise Hold()
    return key_id
def delivery_claim_bytes(identifier_length):  # HX-EV-DELIVERY-CLAIM-1: 3 x B32, 5 x U, N and Q.
    u = lambda: identifier_length.to_bytes(4, 'big') + b'i' * identifier_length
    return (b'HX-EV-DELIVERY-CLAIM-1\0\x01\x00\x0a' + b'\x01' + b's' * 32 + b'\x02' + b'd' * 32
            + b'\x03' + u() + b'\x04' + u() + b'\x05' + u() + b'\x06' + u() + b'\x07' + (1).to_bytes(8, 'big')
            + b'\x08' + u() + b'\x09' + b'r' * 32 + b'\x0a' + (1).to_bytes(8, 'big'))
def attestation_bytes(claim, key_id, signature):  # HX-EV-ATTEST-1: B claim, U key ID, B 64-byte signature.
    framed_value = lambda value: len(value).to_bytes(4, 'big') + value
    return (b'HX-EV-ATTEST-1\0\x01\x00\x03' + b'\x01' + framed_value(claim)
            + b'\x02' + framed_value(trust_key_id(key_id)) + b'\x03' + framed_value(signature))
def carrier_bound(decoded, attestation_decoded, attestation_encoded, encoded_body,
                  header_pairs, mode, framing=0, structured_overhead=0):
    if mode not in ('Binary', 'Structured'): raise Hold()
    if min(decoded, attestation_decoded, attestation_encoded, encoded_body, framing) < 0: raise Hold()
    if decoded < 1 or attestation_decoded < 1 or len(header_pairs) < 7: raise Hold()  # Body, attestation, six routing headers, Content-Type.
    if len(header_pairs) > 128 or any(name < 1 or value < 0 or name + value + 8 > 8192
                                      for name, value in header_pairs): raise Hold()
    headers = sum(name + value + 8 for name, value in header_pairs)
    padded_attestation = 4 * ((attestation_decoded + 2) // 3)
    if mode == 'Binary':
        expected_body = decoded
        if structured_overhead or (ATTESTATION_HEADER, padded_attestation) not in header_pairs: raise Hold()
    else:
        if structured_overhead < 1: raise Hold()
        expected_body = 4 * ((decoded + 2) // 3) + padded_attestation + structured_overhead
    if (attestation_encoded != padded_attestation or encoded_body != expected_body
        or decoded > 128 * MIB or attestation_decoded > ATTESTATION_MAX or headers > 64 * 1024
        or encoded_body > (128 if mode == 'Binary' else 192) * MIB
        or encoded_body + headers + framing > 193 * MIB): raise Hold()
    return True

ROUTING_PAIR_LENGTHS = ((12, 6), (9, 6), (15, 6), (17, 6), (22, 6), (18, 1))
def carrier_pairs(mode, attestation, *extra):
    pairs = ROUTING_PAIR_LENGTHS + ((12, 51 if mode == 'Binary' else 28),)  # Exact canonical Content-Type.
    if mode == 'Binary': pairs += ((ATTESTATION_HEADER, 4 * ((attestation + 2) // 3)),)
    return pairs + tuple(extra)

assert 4 * ((128 * MIB + 2) // 3) == 178956972 and 4 * ((ATTESTATION_MAX + 2) // 3) == 8164
full_structured = 178956972 + 8164 + 1024
assert carrier_bound(128 * MIB, ATTESTATION_MAX, 8164, full_structured,
                     carrier_pairs('Structured', ATTESTATION_MAX), 'Structured', structured_overhead=1024)
assert carrier_bound(128 * MIB, ATTESTATION_MAX, 8164, 128 * MIB, carrier_pairs('Binary', ATTESTATION_MAX), 'Binary')
assert carrier_bound(1, 1, 4, 4 + 4 + 17, carrier_pairs('Structured', 1), 'Structured', structured_overhead=17)  # Small valid body.
must_raise(Hold, lambda: carrier_bound(128 * MIB, 1, 4, 128 * MIB + 1, carrier_pairs('Binary', 1), 'Binary'))
must_raise(Hold, lambda: carrier_bound(1, 1, 4, 5, carrier_pairs('Structured', 1), 'Structured', structured_overhead=1))
must_raise(Hold, lambda: carrier_bound(1, 1, 4, 9, carrier_pairs('Structured', 1), 'Other', structured_overhead=1))
must_raise(Hold, lambda: carrier_bound(1, 1, 4, 1, carrier_pairs('Binary', 1, (1, 8184)), 'Binary'))
assert carrier_bound(1, 1, 4, 1, carrier_pairs('Binary', 1, (1, 8183)), 'Binary')  # Exact two-u32-framed pair boundary.
assert carrier_bound(1, 1, 4, 1, carrier_pairs('Binary', 1, (7, 0)), 'Binary')  # An empty non-routing value is legal.
assert carrier_bound(1, 1, 4, 1, carrier_pairs('Binary', 1, *((1, 1),) * 120), 'Binary')  # 128 entries.
must_raise(Hold, lambda: carrier_bound(1, 1, 4, 1, carrier_pairs('Binary', 1, *((1, 1),) * 121), 'Binary'))
must_raise(Hold, lambda: carrier_bound(128 * MIB + 1, 1, 4, 128 * MIB + 1, carrier_pairs('Binary', 1), 'Binary'))
# EC15-2: zero attestation or an empty/short header set is physically impossible, not a positive vector.
must_raise(Hold, lambda: carrier_bound(1, 0, 0, 4 + 17, carrier_pairs('Structured', 0), 'Structured', structured_overhead=17))
must_raise(Hold, lambda: carrier_bound(1, 1, 4, 4 + 4 + 17, (), 'Structured', structured_overhead=17))
must_raise(Hold, lambda: carrier_bound(1, 1, 4, 4 + 4 + 17, carrier_pairs('Structured', 1)[:6], 'Structured', structured_overhead=17))
# EC15-1: one attestation bound in both modes; Binary must carry it in its one ce-hyevattestation pair.
must_raise(Hold, lambda: carrier_bound(1, ATTESTATION_MAX + 1, 8168, 4 + 8168 + 17,
                                       carrier_pairs('Structured', ATTESTATION_MAX + 1), 'Structured', structured_overhead=17))
must_raise(Hold, lambda: carrier_bound(1, 1, 4, 1, carrier_pairs('Structured', 1), 'Binary'))
assert len(delivery_claim_bytes(1024)) == 5288  # Maximum purpose-02 claim at 1,024-byte identifiers.
assert len(attestation_bytes(delivery_claim_bytes(1024), b'k' * ATTESTATION_KEY_ID_MAX, b'g' * 64)) == ATTESTATION_MAX
must_raise(Hold, lambda: trust_key_id(b'k' * (ATTESTATION_KEY_ID_MAX + 1)))
must_raise(Hold, lambda: trust_key_id(b''))
must_hold_typed(lambda: trust_key_id('k'))  # A trust-map key ID is exact bytes, never text.
must_raise(Hold, lambda: carrier_bound(0, 1, 4, 0, carrier_pairs('Binary', 1), 'Binary'))  # Empty body.
must_raise(Hold, lambda: carrier_bound(1, 1, 4, 1, carrier_pairs('Binary', 1), 'Binary',
                                       structured_overhead=17))  # Binary carries no JSON overhead.
print('C01b canonical mode, encoded/decoded relation, attestation and header-pair bounds passed')

# C01c: one canonical destinationId from the authenticated read-back outbox intent (resolves 6.5a BH6-1).
CONFIG_REF_PREFIX = b'HX-EV-OUTBOX-CONFIG-REF-1\0\x01'
def destination_u(value):
    if not isinstance(value, bytes) or not 1 <= len(value) <= 1024: raise Hold()  # Intent tags 0a/0b.
    try: value.decode('utf-8', 'strict')
    except UnicodeDecodeError: raise Hold()
    return len(value).to_bytes(4, 'big') + value
def resolve_configuration(tag_12, immutable_store):
    if not isinstance(tag_12, bytes) or len(tag_12) < 2 or tag_12[0] not in (0, 1): raise Hold()
    if tag_12[0] == 0: return tag_12[1:]
    reference = tag_12[1:]
    if not reference.startswith(CONFIG_REF_PREFIX) or len(reference) < len(CONFIG_REF_PREFIX) + 36: raise Hold()
    content_hash = reference[len(CONFIG_REF_PREFIX):len(CONFIG_REF_PREFIX) + 32]
    size = int.from_bytes(reference[len(CONFIG_REF_PREFIX) + 32:len(CONFIG_REF_PREFIX) + 36], 'big')
    address = reference[len(CONFIG_REF_PREFIX) + 36:]
    if size < 1 or size != len(address) or address not in immutable_store: raise Hold()
    resolved = immutable_store[address]
    if hashlib.sha256(resolved).digest() != content_hash: raise Conflict()
    return resolved
def destination_id(component, topic, tag_12, configuration_digest, immutable_store=None):
    resolved = resolve_configuration(tag_12, immutable_store or {})
    if len(configuration_digest) != 32 or hashlib.sha256(resolved).digest() != configuration_digest: raise Conflict()
    digest = hashlib.sha256(b'HX-EV-DESTINATION-ID-1\0\x01' + destination_u(component) + destination_u(topic) + configuration_digest)
    return b'hxdst1-' + digest.hexdigest().encode('ascii')
def verify_destination_id(presented, component, topic, tag_12, configuration_digest, immutable_store=None):
    if presented != destination_id(component, topic, tag_12, configuration_digest, immutable_store): raise Conflict()
    return presented

destination_config = b'{"component":"pubsub","mode":"Binary","topic":"orders","version":1}'
destination_config_digest = hashlib.sha256(destination_config).digest()
assert destination_config_digest.hex() == '127208325ff55766b0a9b98a0c8bda6bf499bb5f4e8f15add0e1eb454272c2d2'
inline_config = b'\x00' + destination_config
fixture_destination = destination_id(b'pubsub', b'orders', inline_config, destination_config_digest)
assert fixture_destination == b'hxdst1-4b06bdae283a395dcd542ab0c6328ea9403a7914589bc077fb9ca79ec6f0bd63'
assert len(fixture_destination) == 71
config_address = b'config/pubsub/orders/1'
reference_config = (b'\x01' + CONFIG_REF_PREFIX + destination_config_digest
                    + len(config_address).to_bytes(4, 'big') + config_address)
assert destination_id(b'pubsub', b'orders', reference_config, destination_config_digest,
                      {config_address: destination_config}) == fixture_destination  # Storage form is not identity.
assert destination_id(b'pubsub.orders', b'events', inline_config, destination_config_digest) == (
    b'hxdst1-5b1a8f0661e8f66202017982d87a9d73b42b4373c73da7db7951859f866dd1b6')
assert destination_id(b'pubsub', b'orders.events', inline_config, destination_config_digest) == (
    b'hxdst1-f2e0c543f5186d36a46ba2855930203bb3ce9d0eb163094023806f9a454aa169')
changed_config = b'{"component":"pubsub","mode":"Binary","topic":"orders","version":2}'
assert destination_id(b'pubsub', b'orders', b'\x00' + changed_config, hashlib.sha256(changed_config).digest()) == (
    b'hxdst1-991eef72e86e51e04f4a233ea44ac7297516469b085d0ec150c7fabf41caa16b')
assert verify_destination_id(fixture_destination, b'pubsub', b'orders', inline_config, destination_config_digest)
must_raise(Conflict, lambda: verify_destination_id(b'hxdst1-' + fixture_destination[7:].upper(), b'pubsub', b'orders',
                                                   inline_config, destination_config_digest))
must_raise(Conflict, lambda: verify_destination_id(b'orders', b'pubsub', b'orders', inline_config, destination_config_digest))
must_raise(Conflict, lambda: destination_id(b'pubsub', b'orders', b'\x00' + changed_config, destination_config_digest))
must_raise(Conflict, lambda: destination_id(b'pubsub', b'orders', reference_config, destination_config_digest,
                                            {config_address: changed_config}))
must_hold_typed(lambda: destination_id(b'pubsub', b'orders', reference_config, destination_config_digest))
must_raise(Hold, lambda: destination_id(b'pubsub', b'orders', b'\x02' + CONFIG_REF_PREFIX + destination_config_digest
                                        + len(config_address).to_bytes(4, 'big') + config_address, destination_config_digest,
                                        {config_address: destination_config}))  # Only discriminators 00 and 01.
must_hold_typed(lambda: destination_id(b'pubsub', b'orders', b'', destination_config_digest))
must_raise(Hold, lambda: destination_id(b'pubsub', b'orders', b'\x01' + b'HX-EV-OUTBOX-CONFIG-REF-2\0\x01'
                                        + destination_config_digest + len(config_address).to_bytes(4, 'big') + config_address,
                                        destination_config_digest, {config_address: destination_config}))
must_raise(Hold, lambda: destination_id(b'pubsub', b'orders', b'\x01' + CONFIG_REF_PREFIX + destination_config_digest
                                        + (len(config_address) - 1).to_bytes(4, 'big') + config_address,
                                        destination_config_digest, {config_address: destination_config}))
mismatched_reference = (b'\x01' + CONFIG_REF_PREFIX + hashlib.sha256(changed_config).digest()
                        + len(config_address).to_bytes(4, 'big') + config_address)
must_raise(Conflict, lambda: destination_id(b'pubsub', b'orders', mismatched_reference, destination_config_digest,
                                            {config_address: destination_config}))  # Reference hash is read back.
must_raise(Hold, lambda: destination_id(b'pubsub', b'orders', b'\x02' + destination_config, destination_config_digest))
must_raise(Hold, lambda: destination_id(b'', b'orders', inline_config, destination_config_digest))
must_raise(Hold, lambda: destination_id(b'p' * 1025, b'orders', inline_config, destination_config_digest))
must_raise(Hold, lambda: destination_id(b'pub\xffsub', b'orders', inline_config, destination_config_digest))
assert destination_id(b'p' * 1024, b't' * 1024, inline_config, destination_config_digest).startswith(b'hxdst1-')
must_hold_typed(lambda: destination_id('pubsub', b'orders', inline_config, destination_config_digest))  # Tag 0a is bytes.
must_hold_typed(lambda: destination_id(b'pubsub', b'orders', bytearray(inline_config),
                                       destination_config_digest))  # Tag 12 is immutable bytes.
empty_address_reference = b'\x01' + CONFIG_REF_PREFIX + destination_config_digest + (0).to_bytes(4, 'big')
must_raise(Hold, lambda: destination_id(b'pubsub', b'orders', empty_address_reference, destination_config_digest,
                                        {b'': destination_config}))  # An empty address never resolves.
print('C01c canonical destinationId derivation, bounds and known answers passed')

# C01d: publication-retention charges fit the pinned per-tenant and deployment ceilings before send or attach.
class PublicationPinCapacityHold(Hold): pass
class PublicationRetention:
    def __init__(self, tenant_ceiling, deployment_ceiling, overhead):
        if (not all(isinstance(value, int) for value in (tenant_ceiling, deployment_ceiling, overhead))
            or not 1 << 30 <= tenant_ceiling <= deployment_ceiling < 1 << 63 or overhead < 0): raise Hold()
        self.tenant_ceiling = tenant_ceiling; self.deployment_ceiling = deployment_ceiling
        self.overhead = overhead; self.tenants = {}; self.total = 0; self.owners = {}
    def charge(self, account, owner, kind, canonical_bytes):
        if (not account or not owner or kind not in ('GlobalPin', 'LegacySideRecord', 'RetainedObject')
            or not isinstance(canonical_bytes, int) or canonical_bytes < 1): raise Hold()
        amount = canonical_bytes + self.overhead
        if owner in self.owners:  # Shared physical owner.
            if self.owners[owner][1:] != (kind, amount): raise Conflict()  # First charge's account keeps it.
            return 'already-charged'
        used = self.tenants.get(account, 0)
        if used + amount > self.tenant_ceiling or self.total + amount > self.deployment_ceiling:
            raise PublicationPinCapacityHold()
        self.owners[owner] = (account, kind, amount)
        self.tenants[account] = used + amount; self.total += amount
        return 'charged'
    def release(self, owner, closure_proved, deletion_readback):
        if owner not in self.owners or not closure_proved or not deletion_readback: raise Hold()
        account, _, amount = self.owners.pop(owner)
        self.tenants[account] -= amount; self.total -= amount

retention = PublicationRetention(1 << 30, 2 << 30, MIB)
assert retention.charge(b'tenant-a', b'object:canonical-1', 'RetainedObject', 100 * MIB) == 'charged'
assert retention.charge(b'tenant-a', b'object:canonical-1', 'RetainedObject', 100 * MIB) == 'already-charged'
assert retention.charge(b'tenant-a', b'pin:message-1', 'GlobalPin', 600 * MIB) == 'charged'
assert retention.charge(b'tenant-a', b'side:handoff-1:1', 'LegacySideRecord', 300 * MIB) == 'charged'
assert retention.tenants[b'tenant-a'] == 1003 * MIB and retention.total == 1003 * MIB
before_full = (dict(retention.tenants), retention.total, dict(retention.owners))
must_raise(PublicationPinCapacityHold, lambda: retention.charge(b'tenant-a', b'pin:message-2', 'GlobalPin', 21 * MIB))
assert (retention.tenants, retention.total, retention.owners) == before_full
assert retention.charge(b'tenant-a', b'pin:message-2', 'GlobalPin', 20 * MIB) == 'charged'  # Exactly 1 GiB.
must_raise(Conflict, lambda: retention.charge(b'tenant-a', b'object:canonical-1', 'RetainedObject', 101 * MIB))
assert retention.charge(b'tenant-b', b'pin:message-3', 'GlobalPin', 1023 * MIB) == 'charged'
must_raise(PublicationPinCapacityHold, lambda: retention.charge(b'scope:broker-isolation', b'object:unidentified-1',
                                                                'RetainedObject', 10 * MIB))  # Deployment is full.
must_raise(Hold, lambda: retention.release(b'pin:message-3', True, False))
must_raise(Hold, lambda: retention.release(b'pin:message-3', False, True))  # No refund before closure.
retention.release(b'pin:message-3', True, True)
assert retention.charge(b'scope:broker-isolation', b'object:unidentified-1', 'RetainedObject', 10 * MIB) == 'charged'
must_raise(Hold, lambda: retention.charge(b'tenant-b', b'pin:message-4', 'Rendering', MIB))
must_raise(Hold, lambda: PublicationRetention((1 << 30) - 1, 2 << 30, MIB))
must_raise(Hold, lambda: PublicationRetention(2 << 30, 1 << 30, MIB))
must_raise(Hold, lambda: PublicationRetention(float(1 << 30), 2 << 30, MIB))
must_raise(Hold, lambda: retention.charge(b'tenant-b', b'pin:zero', 'GlobalPin', 0))
assert retention.charge(b'scope:broker-isolation', b'object:canonical-1', 'RetainedObject', 100 * MIB) == 'already-charged'
assert retention.tenants[b'scope:broker-isolation'] == 11 * MIB  # Mixed accounts: charged once, to tenant-a.
must_raise(Conflict, lambda: retention.charge(b'scope:broker-isolation', b'object:canonical-1', 'LegacySideRecord', 100 * MIB))
retention.release(b'object:canonical-1', True, True)
assert retention.tenants[b'tenant-a'] == 923 * MIB  # The refund returns to the charged account.
must_raise(Hold, lambda: PublicationRetention(1 << 30, 2 << 30, -1))  # Overhead is a nonnegative byte count.
spare = PublicationRetention(1 << 30, 2 << 30, MIB)
must_raise(Hold, lambda: spare.charge(b'', b'pin:no-account', 'GlobalPin', MIB))
must_raise(Hold, lambda: spare.charge(b'tenant-c', b'', 'GlobalPin', MIB))
must_hold_typed(lambda: spare.charge(b'tenant-c', b'pin:fractional', 'GlobalPin', 1.5))
must_hold_typed(lambda: spare.release(b'pin:never-charged', True, True))
print('C01d publication-retention per-tenant/deployment ceilings and typed capacity hold passed')

ROUTING_HEADERS = (b'hx-tenant-id', b'hx-domain', b'hx-aggregate-id', b'hx-aggregate-type',
                   b'hx-event-contract-type', b'hx-payload-version')
MODE_FIELDS = {b'content-type', b'ce-hyevattestation'}
PROVEN_NONDECISION_HEADERS = {b'x-trace'}  # Stand-in for signed config + full-byte probe.
BINARY_MEDIA = b'application/vnd.hexalith.eventstore.v2+octet-stream'
STRUCTURED_MEDIA = b'application/cloudevents+json'
def broker_header_image(received, signed):
    if not 1 <= len(received) <= 128 or set(signed) != set(ROUTING_HEADERS): raise Hold()
    routing = []; canonical = {}; seen_decision = set(); seen_other = set()
    total = 0
    for name, value in received:
        if not isinstance(name, bytes) or not isinstance(value, bytes): raise Hold()
        if not name or any(c not in b"abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-" for c in name): raise Hold()
        if any(byte in (0, 10, 13) for byte in value): raise Conflict()  # Illegal field-value bytes are never retained.
        if len(name) + len(value) + 8 > 8192: raise Hold()
        total += len(name) + len(value) + 8
        lowered = name.lower()
        if lowered.startswith(b'hx-') and lowered not in ROUTING_HEADERS: raise Conflict()
        if lowered.startswith(b'ce-') and lowered not in {b'ce-specversion', b'ce-id', b'ce-type',
            b'ce-source', b'ce-subject', b'ce-time', b'ce-datacontenttype', b'ce-hyevattestation'}:
            raise Conflict()
        if lowered in ROUTING_HEADERS or lowered in MODE_FIELDS or lowered.startswith(b'ce-'):
            if lowered in seen_decision: raise Conflict()
            seen_decision.add(lowered)
        elif lowered not in PROVEN_NONDECISION_HEADERS: raise Hold()  # Unique names also need proof.
        else: seen_other.add(lowered)
        if lowered == b'content-type' and value not in (BINARY_MEDIA, STRUCTURED_MEDIA): raise Conflict()
        if lowered in ROUTING_HEADERS:
            if lowered in canonical or value != signed[lowered]: raise Conflict()
            canonical[lowered] = value
            routing.append((name, value))
    if (total > 65536 or len(routing) != 6 or set(canonical) != set(ROUTING_HEADERS)
        or b'content-type' not in seen_decision): raise Hold()
    def row(pairs):
        return len(pairs).to_bytes(2, 'big') + b''.join(len(name).to_bytes(4, 'big') + name
            + len(value).to_bytes(4, 'big') + value for name, value in pairs)
    full = row(received); original = row(routing); normalized = row(sorted(canonical.items()))
    image = (b'HX-EV-BROKER-HEADERS-2\0\x01\x00\x03\x01' + len(full).to_bytes(4, 'big') + full
             + b'\x02' + len(original).to_bytes(4, 'big') + original
             + b'\x03' + len(normalized).to_bytes(4, 'big') + normalized)
    if len(image) > 192 * 1024: raise Hold()
    return image

signed_headers = {name: b'value-' + bytes((i,)) for i, name in enumerate(ROUTING_HEADERS, 1)}
routing_headers = tuple((name, signed_headers[name]) for name in ROUTING_HEADERS)
original_headers = (*routing_headers, (b'Content-Type', BINARY_MEDIA))
header_image = broker_header_image(original_headers, signed_headers)
assert header_image == broker_header_image(original_headers, signed_headers)
assert header_image != broker_header_image(tuple(reversed(original_headers)), signed_headers)
assert header_image != broker_header_image(((b'HX-Tenant-Id', original_headers[0][1]),
                                          *original_headers[1:]), signed_headers)
changed_structured = list(original_headers); changed_structured[0] = (original_headers[0][0], b'changed')
must_raise(Conflict, lambda: broker_header_image(tuple(changed_structured), signed_headers))
must_raise(Conflict, lambda: broker_header_image((original_headers[0], original_headers[0],
                                                *original_headers[2:]), signed_headers))
must_raise(Hold, lambda: broker_header_image(original_headers[:-1], signed_headers))
must_raise(Hold, lambda: broker_header_image(routing_headers, signed_headers))
with_extra = (*original_headers, (b'X-Trace', b'one'), (b'x-trace', b'two'))
extra_image = broker_header_image(with_extra, signed_headers)
assert extra_image != header_image
assert broker_header_image(with_extra, signed_headers) != broker_header_image(
    (*original_headers, (b'X-Trace', b'two'), (b'x-trace', b'two')), signed_headers)
assert broker_header_image(with_extra, signed_headers) != broker_header_image(
    (*original_headers, (b'x-trace', b'one'), (b'X-Trace', b'two')), signed_headers)
assert broker_header_image(with_extra, signed_headers) != broker_header_image(
    (*original_headers, (b'x-trace', b'two'), (b'X-Trace', b'one')), signed_headers)
must_raise(Conflict, lambda: broker_header_image((*routing_headers,
    (b'Content-Type', BINARY_MEDIA), (b'content-type', BINARY_MEDIA)), signed_headers))
must_raise(Conflict, lambda: broker_header_image((*original_headers,
    (b'ce-id', b'one'), (b'CE-Id', b'one')), signed_headers))
must_raise(Conflict, lambda: broker_header_image((*original_headers,
    (b'ce-hyevattestation', b'a'), (b'CE-HyEvAtTeStAtIoN', b'a')), signed_headers))
must_raise(Hold, lambda: broker_header_image((*original_headers, (b'X-Unproved', b'one')), signed_headers))
must_raise(Hold, lambda: broker_header_image((*original_headers,
    (b'X-Unproved', b'one'), (b'x-unproved', b'two')), signed_headers))
assert broker_header_image(original_headers, signed_headers)
assert broker_header_image((*routing_headers, (b'Content-Type', STRUCTURED_MEDIA)), signed_headers)
for invalid_media in (b'binary', b'structured', b'application/json'):
    must_raise(Conflict, lambda invalid_media=invalid_media: broker_header_image(
        (*routing_headers, (b'Content-Type', invalid_media)), signed_headers))
must_raise(Hold, lambda: broker_header_image((*original_headers, (b'X-Trace', b'x' * 8192)), signed_headers))
must_raise(Hold, lambda: broker_header_image((*original_headers, *((b'X-Trace', b'x') for _ in range(123))), signed_headers))
assert broker_header_image((*original_headers, (b'X-Trace', b'a b\tc')), signed_headers)  # SP/HTAB remain legal.
for illegal_value in (b'split\r\nX-Injected: 1', b'line\nfeed', b'carriage\rreturn', b'nul\x00byte'):  # EC15-5.
    must_raise(Conflict, lambda illegal_value=illegal_value: broker_header_image(
        (*original_headers, (b'X-Trace', illegal_value)), signed_headers))

print('C02 exact header image, proved duplicate, decision-field collision and field-value guards passed')

def pin_size(candidate):  # Stand-in for the exact canonical pin length: every part u32-framed.
    value, attestation, mode_bytes, identity = candidate
    return sum(4 + len(part) for part in (value, attestation, mode_bytes, *identity))
def uncharged(*charge): return 'uncharged'  # A Pin with no retention counters charges nothing.
class Pin:
    def __init__(self, retention=None, account=b'tenant'):
        self.by_id = {}; self.first_operation = {}; self.by_operation = {}
        self.receipts = {}; self.accepted = {}
        self.charge = retention.charge if retention is not None else uncharged; self.account = account
    def create(self, mid, value, attestation, mode_bytes, identity):
        if len(identity) != 4 or not all(isinstance(part, bytes) and part for part in identity): raise Hold()
        candidate = (value, attestation, mode_bytes, identity)  # scope, destination, routing, signed headers
        if mid in self.by_id:
            if self.by_id[mid] != candidate: raise Conflict()
            return self.by_id[mid]  # Exact replay: the pin and its charge already exist.
        self.charge(self.account, b'pin:' + mid.encode('utf-8'), 'GlobalPin', pin_size(candidate))  # B1: at the pin CAS.
        self.by_id[mid] = candidate  # Created only after the exact charge succeeds.
        return candidate
    def bind_retry(self, mid, new_operation, parent, prior_operation, proved_rejected, retryable=True):
        if not proved_rejected or not retryable or not new_operation or new_operation in self.by_operation: raise Hold()
        old = self.by_operation.get(prior_operation)
        if old is None or old != (mid, self.by_id.get(mid), parent): raise Conflict()
        if any(row[0] == mid for op, row in self.by_operation.items() if op in self.accepted): raise Conflict()
        prior = sorted((number, history) for (op, number), (_, history) in self.receipts.items()
                       if op == prior_operation)
        if not prior or any(history[-1] != 'Rejected' for _, history in prior): raise Hold()
        self.by_operation[new_operation] = (mid, self.by_id[mid], parent)
    def send(self, mid, operation, attempt, nonce, receipt, parent='command'):
        if mid not in self.by_id or not operation or attempt < 1 or not nonce or not parent: raise Hold()
        if receipt not in ('Accepted', 'Rejected', 'Unknown'): raise Hold()
        pinned = self.by_id[mid]
        candidate = (mid, pinned, parent)
        if operation in self.by_operation:
            if self.by_operation[operation] != candidate: raise Conflict()
        else:
            if mid in self.first_operation and self.first_operation[mid] != operation: raise Conflict()
            self.first_operation[mid] = operation
            self.by_operation[operation] = candidate
        key = (operation, attempt)
        member_accepted = operation in self.accepted or any(
            row[0] == mid for op, row in self.by_operation.items() if op in self.accepted)
        if key in self.receipts:
            prior_nonce, history = self.receipts[key]
            if prior_nonce != nonce: raise Conflict()  # An unresolved Unknown still owns its ordinal and nonce.
            if receipt in history:
                if history[-1] == 'Unknown': raise Hold()
                return history[-1]
            if history != ('Unknown',) or receipt == 'Unknown' or member_accepted: raise Conflict()
        else:
            if receipt != 'Unknown' and member_accepted: raise Conflict()
            previous = sorted((number, history) for (op, number), (_, history) in self.receipts.items()
                              if op == operation)
            if attempt != len(previous) + 1 or (previous and previous[-1][1][-1] != 'Rejected'): raise Hold()
            nonces = {prior_nonce for (op, _), (prior_nonce, _) in self.receipts.items() if op == operation}
            if nonce in nonces: raise Conflict()  # A nonce is unique across the operation's attempts.
            history = ()
        self.receipts[key] = (nonce, history + (receipt,))  # Immutable observations for this attempt/fence nonce.
        if receipt == 'Unknown': raise Hold()
        if receipt == 'Accepted': self.accepted[operation] = pinned
        return receipt
    def operation_acceptance(self, operation):
        return self.accepted.get(operation)

pin = Pin(); plain = offset(0); attestation = b'fixture-attestation'
identity = (b'scope', fixture_destination, b'routing', header_image)
assert pin.create('m', plain, attestation, b'binary', identity) == pin.create('m', plain, attestation, b'binary', identity)
must_raise(Conflict, lambda: pin.create('m', offset(60), attestation, b'binary', identity))
must_raise(Conflict, lambda: pin.create('m', plain, attestation, b'changed-rendering', identity))
must_raise(Conflict, lambda: pin.create('m', plain, attestation, b'binary',
                                       (identity[0], identity[1], identity[2], extra_image)))

for changed_part in range(4):
    altered = list(identity); altered[changed_part] = b'changed'
    must_raise(Conflict, lambda altered=altered: pin.create('m', plain, attestation, b'binary', tuple(altered)))
must_raise(Hold, lambda: pin.send('m', 'op', 1, b'n1', 'Unknown'))
assert pin.send('m', 'op', 1, b'n1', 'Rejected') == 'Rejected'
assert pin.send('m', 'op', 1, b'n1', 'Rejected') == 'Rejected'
must_raise(Conflict, lambda: pin.send('m', 'op', 1, b'n1', 'Accepted'))
must_raise(Conflict, lambda: pin.send('m', 'op', 1, b'changed', 'Rejected'))
must_raise(Conflict, lambda: pin.send('m', 'op', 2, b'n1', 'Accepted'))
must_raise(Hold, lambda: pin.send('m', 'op', 3, b'n3', 'Accepted'))
assert pin.send('m', 'op', 2, b'n2', 'Accepted') == 'Accepted'
assert pin.send('m', 'op', 2, b'n2', 'Accepted') == 'Accepted'
assert pin.send('m', 'op', 1, b'n1', 'Rejected') == 'Rejected'
assert pin.operation_acceptance('op') == (plain, attestation, b'binary', identity)
must_raise(Conflict, lambda: pin.send('m', 'op', 2, b'n2', 'Rejected'))
must_raise(Conflict, lambda: pin.send('m', 'op', 3, b'n3', 'Rejected'))
must_raise(Conflict, lambda: pin.send('m', 'different-op', 1, b'n3', 'Accepted'))
must_raise(Conflict, lambda: pin.send('m', 'op', 1, b'n1', 'Rejected', parent='other-parent'))
retry_pin = Pin()
retry_pin.create('retry-member', plain, attestation, b'binary', identity)
assert retry_pin.send('retry-member', 'send-1', 1, b'nonce-1', 'Rejected') == 'Rejected'
must_raise(Hold, lambda: retry_pin.bind_retry('retry-member', 'send-2', 'command', 'send-1', False))
must_raise(Hold, lambda: retry_pin.bind_retry('retry-member', 'send-2', 'command', 'send-1', True, retryable=False))
must_raise(Conflict, lambda: retry_pin.bind_retry('retry-member', 'send-2', 'other-parent', 'send-1', True))
retry_pin.bind_retry('retry-member', 'send-2', 'command', 'send-1', True)
assert retry_pin.send('retry-member', 'send-2', 1, b'nonce-2', 'Accepted') == 'Accepted'
assert retry_pin.operation_acceptance('send-2') == (plain, attestation, b'binary', identity)
must_raise(Conflict, lambda: retry_pin.send('retry-member', 'send-2', 1, b'nonce-2', 'Accepted', parent='other-parent'))
must_raise(Conflict, lambda: retry_pin.bind_retry('retry-member', 'send-3', 'command', 'send-2', True))
must_raise(Conflict, lambda: retry_pin.send('retry-member', 'send-1', 2, b'nonce-late', 'Accepted'))  # Member accepted.
must_raise(Hold, lambda: retry_pin.send('retry-member', 'send-1', 2, b'nonce-late-unknown', 'Unknown'))  # Recorded send.
must_raise(Conflict, lambda: retry_pin.send('retry-member', 'send-1', 2, b'nonce-late-unknown',
                                            'Accepted'))  # Resolving it after member acceptance conflicts.
unresolved_pin = Pin(); unresolved_pin.create('r', plain, attestation, b'binary', identity)
must_raise(Hold, lambda: unresolved_pin.send('r', 'send-r1', 1, b'r-nonce', 'Unknown'))
must_raise(Hold, lambda: unresolved_pin.bind_retry('r', 'send-r2', 'command', 'send-r1', True))  # Unknown is not Rejected.
chained_pin = Pin(); chained_pin.create('c', plain, attestation, b'binary', identity)
assert chained_pin.send('c', 'send-c1', 1, b'c-nonce', 'Rejected') == 'Rejected'
chained_pin.bind_retry('c', 'send-c2', 'command', 'send-c1', True)
must_raise(Hold, lambda: chained_pin.bind_retry('c', 'send-c3', 'command', 'send-c2', True))  # No result for send-c2.
forged_pin = Pin(); forged_pin.create('f', plain, attestation, b'binary', identity)
must_raise(Hold, lambda: forged_pin.send('f', 'send-f', 1, b'f-nonce', 'Forged'))
assert pin.create('other-message', plain, attestation, b'binary', identity)
must_raise(Conflict, lambda: pin.send('other-message', 'op', 1, b'other-nonce', 'Accepted'))
must_raise(Hold, lambda: pin.send('m', 'op', 3, b'n3', 'Forged'))
unknown_pin = Pin(); unknown_pin.create('u', plain, attestation, b'binary', identity)  # EC15-6.
must_raise(Hold, lambda: unknown_pin.send('u', 'op-u', 1, b'unknown-nonce', 'Unknown'))
must_raise(Conflict, lambda: unknown_pin.send('u', 'op-u', 1, b'other-nonce', 'Accepted'))
must_raise(Hold, lambda: unknown_pin.send('u', 'op-u', 1, b'unknown-nonce', 'Unknown'))
must_raise(Hold, lambda: unknown_pin.send('u', 'op-u', 2, b'next-nonce', 'Accepted'))
assert unknown_pin.send('u', 'op-u', 1, b'unknown-nonce', 'Accepted') == 'Accepted'  # Reconciles the same attempt.
assert unknown_pin.receipts[('op-u', 1)] == (b'unknown-nonce', ('Unknown', 'Accepted'))
# B1 composed with C01d: the exact pin charge is taken at the pin CAS; a full counter leaves no pin and no A8 revision zero.
def a8_first_outcome(pin, expected_members):  # 6.5a A8: every ExpectedEntries entry carries its exactPublicationPinHash.
    if not expected_members: raise Hold()  # An eventful command has at least one expected member.
    if any(mid not in pin.by_id for mid in expected_members): return 'CommandOutcomeHold'  # No revision zero.
    return 'RevisionZero'
capacity = PublicationRetention(1 << 30, 1 << 30, MIB)
capacity_pin = Pin(capacity, b'tenant-capacity')
held_candidate = (plain, attestation, b'binary', identity)
assert pin_size(held_candidate) == 1645  # Fixed literal for the model's stand-in size, not a canonical pin codec.
capacity.charge(b'tenant-capacity', b'object:filler', 'RetainedObject',
                (1 << 30) + 1 - 2 * MIB - 1645)  # One byte short of room for the pin.
counters_before = (dict(capacity.tenants), capacity.total, dict(capacity.owners))
must_raise(PublicationPinCapacityHold, lambda: capacity_pin.create('held', plain, attestation, b'binary', identity))
assert 'held' not in capacity_pin.by_id
assert (dict(capacity.tenants), capacity.total, dict(capacity.owners)) == counters_before
must_raise(Hold, lambda: capacity_pin.send('held', 'send-held', 1, b'held-nonce', 'Accepted'))  # No pin, no send.
assert a8_first_outcome(capacity_pin, ('held',)) == 'CommandOutcomeHold'  # Not EventsStored or a pending row.
must_raise(Hold, lambda: a8_first_outcome(capacity_pin, ()))
capacity.release(b'object:filler', True, True)  # Authenticated capacity readback after a refund.
assert capacity_pin.create('held', plain, attestation, b'binary', identity) == held_candidate
assert capacity.tenants[b'tenant-capacity'] == capacity.total == 1645 + MIB  # Exact length plus o.
assert capacity.owners.get(b'pin:held') == (b'tenant-capacity', 'GlobalPin', 1645 + MIB)  # Kind and pin: owner key.
assert capacity_pin.create('held', plain, attestation, b'binary', identity) == held_candidate  # Replay charges nothing.
assert capacity.total == 1645 + MIB
assert a8_first_outcome(capacity_pin, ('held',)) == 'RevisionZero'
assert a8_first_outcome(capacity_pin, ('held', 'still-missing')) == 'CommandOutcomeHold'  # Partial set: no revision zero.
assert a8_first_outcome(capacity_pin, ('still-missing', 'held')) == 'CommandOutcomeHold'  # An earlier member is missing.
capacity_pin.create('held-2', offset(60), attestation, b'binary', identity)  # A distinct MessageId has its own charge.
assert capacity.tenants[b'tenant-capacity'] == capacity.total == 2 * (1645 + MIB)
assert a8_first_outcome(capacity_pin, ('held', 'held-2')) == 'RevisionZero'  # Every member pinned.
assert a8_first_outcome(capacity_pin, ('held', 'still-missing', 'held-2')) == 'CommandOutcomeHold'  # Middle member.
Pin(capacity, b'tenant-other').create('other-held', plain, attestation, b'binary', identity)
assert capacity.tenants.get(b'tenant-other') == 1645 + MIB  # The charge lands on the pin's own account.
assert capacity.tenants[b'tenant-capacity'] == 2 * (1645 + MIB)
assert capacity.total == 3 * (1645 + MIB)  # Deployment counter: both accounts.
sized_candidate = (plain, attestation + b'-longer', b'binary', identity)  # A pin of a different literal size.
assert pin_size(sized_candidate) == 1652
capacity_pin.create('held-3', *sized_candidate)
assert capacity.tenants[b'tenant-capacity'] == 2 * (1645 + MIB) + 1652 + MIB  # Its own size plus o.
assert capacity.owners.get(b'pin:held-3') == (b'tenant-capacity', 'GlobalPin', 1652 + MIB)
assert capacity.total == 3 * (1645 + MIB) + 1652 + MIB
short_candidate = (plain[:100], attestation, b'binary', identity)  # A body shorter than plain.
assert pin_size(short_candidate) == 903
capacity_pin.create('held-short', *short_candidate)
assert capacity.owners.get(b'pin:held-short') == (b'tenant-capacity', 'GlobalPin', 903 + MIB)
assert capacity.tenants[b'tenant-capacity'] == 2 * (1645 + MIB) + 1652 + MIB + 903 + MIB
assert capacity.total == 3 * (1645 + MIB) + 1652 + MIB + 903 + MIB
largest_candidate = (bytes(128 * MIB), bytes(ATTESTATION_MAX), b'binary', identity)  # C1's largest body and attestation.
assert pin_size(largest_candidate) == 134224635
capacity_pin.create('held-largest', *largest_candidate)  # A cap below the largest admitted pin undercharges it.
assert capacity.owners.get(b'pin:held-largest') == (b'tenant-capacity', 'GlobalPin', 134224635 + MIB)
tiny_candidate = (b'x', b'a', b'binary', (b's', b'd', b'r', b'h'))  # One-byte body, attestation and identity parts.
assert pin_size(tiny_candidate) == 40  # Smaller than any admitted pin, so no floor above it can pass.
capacity_pin.create('held-tiny', *tiny_candidate)
assert capacity.owners.get(b'pin:held-tiny') == (b'tenant-capacity', 'GlobalPin', 40 + MIB)
assert (capacity.tenants[b'tenant-capacity']
        == 2 * (1645 + MIB) + 1652 + MIB + 903 + MIB + 134224635 + MIB + 40 + MIB)
assert capacity.total == 3 * (1645 + MIB) + 1652 + MIB + 903 + MIB + 134224635 + MIB + 40 + MIB
a8_pins = Pin()  # Uncharged store, so the capacity totals above stay exact.
for size in range(2, 6):  # Every missing position k in sets of 2..5 members.
    members = tuple(f'a8-{size}-{index}' for index in range(size))
    for member in members: a8_pins.create(member, plain, attestation, b'binary', identity)
    assert a8_first_outcome(a8_pins, members) == 'RevisionZero'
    for missing in range(size):
        partial = members[:missing] + (f'a8-{size}-unpinned',) + members[missing + 1:]
        assert a8_first_outcome(a8_pins, partial) == 'CommandOutcomeHold', (size, missing)
members = tuple(f'a8-max-{index}' for index in range(1000))  # 6.5a A8: at most 1,000 V1 (256 V2) members.
for member in members: a8_pins.create(member, plain, attestation, b'binary', identity)
assert a8_first_outcome(a8_pins, members) == 'RevisionZero'
for missing in (0, 500, 999):  # At the legal maximum, any longer truncation is equivalent on legal input.
    partial = members[:missing] + ('a8-max-unpinned',) + members[missing + 1:]
    assert a8_first_outcome(a8_pins, partial) == 'CommandOutcomeHold', (1000, missing)
assert capacity_pin.send('held', 'send-held', 1, b'held-nonce', 'Accepted') == 'Accepted'
print('C02e scoped pin, pin-CAS capacity charge, recorded Unknown, immutable per-attempt result and separate operation acceptance passed')

class ParentMemberChain:  # C02b: signed/CAS evidence is modeled by pinned purpose and issuer inputs.
    def __init__(self, tenant, scope, member, message, destination, pin_hash, maximum=64):
        self.identity = (tenant, scope, member, message, destination, pin_hash)
        self.maximum = maximum
        self.rows = []
        self.head = b'\0' * 32
        self.terminal = False
        self.results = {}
    def append(self, send_id, expected_generation, parent, purpose, issuer, prior_result=None):
        if (expected_generation != len(self.rows) or self.terminal): raise Conflict()
        if (parent != self.identity or purpose != 23 or issuer != b'pinned-broker'
            or not send_id or any(row[0] == send_id for row in self.rows)): raise Hold()
        if self.rows:
            prior_id = self.rows[-1][0]
            attempts = self.results.get(prior_id)
            if (not attempts or prior_result != attempts[-1] or any(result != 'Rejected01' for result in attempts)
                or sum(len(v) for v in self.results.values()) >= self.maximum): raise Hold()
        elif prior_result is not None: raise Hold()
        previous = self.rows[-1][1] if self.rows else b'\0' * 32
        row_hash = hashlib.sha256(b'parent-member-row:' + previous + send_id
                                  + len(self.rows).to_bytes(4, 'big')).digest()
        self.rows.append((send_id, row_hash, previous))
        self.head = hashlib.sha256(b'purpose-23-head:' + self.head + row_hash).digest()
        return self.head
    def observe(self, send_id, result, purposes=(20, 21, 22), issuer=b'pinned-broker'):
        if (not self.rows or purposes != (20, 21, 22) or issuer != b'pinned-broker'
            or send_id != self.rows[-1][0]): raise Hold()
        if result not in ('Rejected01', 'Rejected02', 'Accepted', 'Unknown'): raise Hold()
        attempts = self.results.setdefault(send_id, [])
        if attempts and attempts[-1] != 'Rejected01': raise Hold()
        if sum(len(v) for v in self.results.values()) >= self.maximum: raise Hold()
        attempts.append(result)
    def verify(self, listed_ids, purpose=23, issuer=b'pinned-broker', terminal=False):
        if purpose != 23 or issuer != b'pinned-broker' or len(listed_ids) != len(self.rows): raise Hold()
        if tuple(listed_ids) != tuple(row[0] for row in self.rows): raise Hold()
        previous = b'\0' * 32
        head = b'\0' * 32
        for ordinal, (send_id, row_hash, predecessor) in enumerate(self.rows):
            if predecessor != previous or row_hash != hashlib.sha256(
                b'parent-member-row:' + previous + send_id + ordinal.to_bytes(4, 'big')).digest(): raise Hold()
            if send_id not in self.results or not self.results[send_id]:
                if terminal or ordinal != len(self.rows) - 1: raise Hold()  # Pending latest installed row.
            elif terminal and ordinal == len(self.rows) - 1 and self.results[send_id][-1] in ('Rejected01', 'Unknown'): raise Hold()
            previous = row_hash
            head = hashlib.sha256(b'purpose-23-head:' + head + row_hash).digest()
        if head != self.head: raise Hold()
        return True

parent_identity = (b'tenant', b'scope', 1, b'message', fixture_destination, b'pin')
member_chain = ParentMemberChain(*parent_identity)
member_chain.append(b'send-1', 0, parent_identity, 23, b'pinned-broker')
assert member_chain.verify((b'send-1',))  # Installed initial row has no attempt yet.
must_raise(Hold, lambda: member_chain.verify((b'send-1',), terminal=True))
member_chain.observe(b'send-1', 'Rejected01')
must_raise(Conflict, lambda: member_chain.append(b'race-loser', 0, parent_identity, 23, b'pinned-broker', 'Rejected01'))
member_chain.append(b'send-2', 1, parent_identity, 23, b'pinned-broker', 'Rejected01')
member_chain.observe(b'send-2', 'Accepted')
assert member_chain.verify((b'send-1', b'send-2'), terminal=True)
must_raise(Hold, lambda: member_chain.verify((b'send-2',)))
must_raise(Hold, lambda: member_chain.verify((b'send-1', b'send-2'), purpose=21))
must_raise(Hold, lambda: member_chain.verify((b'send-1', b'send-2'), issuer=b'generic-broker'))
must_raise(Hold, lambda: member_chain.append(b'send-3', 2, parent_identity, 23, b'pinned-broker', 'Accepted'))
wrong_scope = (b'tenant', b'other-scope', 1, b'message', fixture_destination, b'pin')
must_raise(Hold, lambda: member_chain.append(b'send-3', 2, wrong_scope, 23, b'pinned-broker', 'Accepted'))
uncertain_chain = ParentMemberChain(*parent_identity)
uncertain_chain.append(b'uncertain', 0, parent_identity, 23, b'pinned-broker')
uncertain_chain.observe(b'uncertain', 'Unknown')
must_raise(Hold, lambda: uncertain_chain.append(b'successor', 1, parent_identity, 23, b'pinned-broker', 'Unknown'))
empty_chain = ParentMemberChain(*parent_identity)
must_raise(Hold, lambda: empty_chain.observe(b'unregistered', 'Accepted'))

def checked_n(value):  # Draft §4 N: signed big-endian i64; out of range is a typed hold, never OverflowError.
    if not isinstance(value, int) or not -(1 << 63) <= value < 1 << 63: raise Hold()
    return value.to_bytes(8, byteorder='big', signed=True)
class HistoricalRenewals:
    def __init__(self, obligation):
        self.obligation = obligation; self.rows = []; self.owner = None
    def renew(self, obligation, ordinal, predecessor, owner, signed, expected_generation,
              expected_etag, resulting_generation, resulting_etag, claimed_result=None):
        expected = self.rows[-1]['hash'] if self.rows else b'original-grant'
        compare = (self.rows[-1]['result_generation'], self.rows[-1]['result_etag']) if self.rows else (None, None)
        if (obligation != self.obligation or ordinal != len(self.rows) + 1 or predecessor != expected
            or not owner or not signed or (expected_generation, expected_etag) != compare
            or not isinstance(resulting_generation, int)
            or resulting_generation <= (expected_generation or 0) or not resulting_etag
            or claimed_result is not None): raise Hold()  # Result values never occur in the signed/pre-CAS head.
        if self.owner is not None and self.owner != owner: raise Conflict()
        encode = lambda value: len(value).to_bytes(4, 'big') + value
        optional_generation = b'\x00' if expected_generation is None else b'\x02' + checked_n(expected_generation)
        optional_etag = b'\x00' if expected_etag is None else b'\x02' + encode(expected_etag)
        head = (encode(obligation) + checked_n(ordinal) + encode(predecessor) + encode(owner)
                + optional_generation + optional_etag)
        receipt = (hashlib.sha256(head).digest() + checked_n(resulting_generation)
                   + encode(resulting_etag))
        row_hash = hashlib.sha256(b'HX-EV-HISTORICAL-RENEWAL-HASH-1\0' + b'\x01' +
            encode(head) + encode(receipt)).digest()
        self.owner = owner
        self.rows.append({'hash': row_hash, 'head': head, 'result_generation': resulting_generation,
                          'result_etag': resulting_etag})
        return row_hash

renewals = HistoricalRenewals(b'old-subscription+route+accepted+effect-key')
renewal_1 = renewals.renew(renewals.obligation, 1, b'original-grant', b'owner-a', True,
                           None, None, 1, b'etag-1')
renewal_2 = renewals.renew(renewals.obligation, 2, renewal_1, b'owner-a', True,
                           1, b'etag-1', 2, b'etag-2')
assert renewal_2 != renewal_1
must_raise(Hold, lambda: renewals.renew(renewals.obligation, 4, renewal_2, b'owner-a', True,
    2, b'etag-2', 3, b'etag-3'))
must_raise(Conflict, lambda: renewals.renew(renewals.obligation, 3, renewal_2, b'owner-b', True,
    2, b'etag-2', 3, b'etag-3'))
must_raise(Hold, lambda: renewals.renew(renewals.obligation, 3, renewal_2, b'owner-a', True,
    2, b'etag-2', 3, b'etag-3', claimed_result=(3, b'etag-3')))
must_raise(Hold, lambda: HistoricalRenewals(b'obligation').renew(
    b'changed', 1, b'original-grant', b'owner', True, None, None, 1, b'etag-1'))
assert checked_n(1) == bytes.fromhex('0000000000000001')  # EC15-8: normative 8-byte signed N.
assert checked_n(1 << 40) == bytes.fromhex('0000010000000000')
wide_renewals = HistoricalRenewals(b'wide-obligation')
wide_1 = wide_renewals.renew(b'wide-obligation', 1, b'original-grant', b'owner', True, None, None, 1 << 40, b'etag-wide')
wide_renewals.renew(b'wide-obligation', 2, wide_1, b'owner', True, 1 << 40, b'etag-wide', (1 << 40) + 1, b'etag-next')
assert checked_n(1 << 40) in wide_renewals.rows[1]['head']
must_hold_typed(lambda: HistoricalRenewals(b'max').renew(b'max', 1, b'original-grant', b'owner', True,
                                                         None, None, 1 << 63, b'etag-overflow'))
must_hold_typed(lambda: checked_n(-(1 << 63) - 1))
must_hold_typed(lambda: checked_n(1.5))  # N is an integer, never a float.
must_hold_typed(lambda: HistoricalRenewals(b'typed').renew(b'typed', 1, b'original-grant', b'owner', True,
                                                           None, None, '2', b'etag-text'))
print('C02b pending row, empty-result hold, successor race, 8-byte N and historical-renewal guards passed')

def strict_attestation(encoded):
    try: attestation = base64.b64decode(encoded, validate=True)
    except (ValueError, binascii.Error): raise Conflict()
    if not attestation or base64.b64encode(attestation) != encoded: raise Conflict()  # Empty is an unsigned rendering.
    return attestation

class RetainedSend:  # C02c: canonical renderings and exact signed header projection.
    @staticmethod
    def render(body, attestation):
        obj = {'specversion': '1.0', 'id': 'fixture-event', 'type': 'fixture.contract',
               'source': 'urn:hexalith:fixture', 'datacontenttype': BINARY_MEDIA.decode('ascii'),
               'data_base64': base64.b64encode(body).decode('ascii'),
               'hyevattestation': base64.b64encode(attestation).decode('ascii')}
        return json.dumps(obj, sort_keys=True, separators=(',', ':')).encode('utf-8')
    @staticmethod
    def decode(rendering, headers, mode):
        if mode not in ('Binary', 'Structured'): raise Hold()
        header_map = {}
        core_names = (b'ce-specversion', b'ce-id', b'ce-type', b'ce-source', b'ce-datacontenttype')
        for name, value in headers:
            lowered = name.lower()
            if lowered in (b'content-type', b'ce-hyevattestation', *core_names):
                if lowered in header_map: raise Conflict()
                header_map[lowered] = value
        expected_media = BINARY_MEDIA if mode == 'Binary' else STRUCTURED_MEDIA
        if header_map.get(b'content-type') != expected_media: raise Conflict()
        expected_core = {b'ce-specversion': b'1.0', b'ce-id': b'fixture-event',
                         b'ce-type': b'fixture.contract', b'ce-source': b'urn:hexalith:fixture',
                         b'ce-datacontenttype': BINARY_MEDIA}
        if mode == 'Binary':
            encoded = header_map.get(b'ce-hyevattestation')
            if encoded is None or any(header_map.get(name) != value for name, value in expected_core.items()):
                raise Hold()
            return rendering, strict_attestation(encoded), tuple(sorted(expected_core.items()))
        if any(name.lower().startswith(b'ce-') for name, _ in headers): raise Conflict()  # Structured attributes live only in JSON.
        try:
            obj = json.loads(rendering)
            if set(obj) != {'specversion', 'id', 'type', 'source', 'datacontenttype',
                            'data_base64', 'hyevattestation'}: raise Conflict()
            body = base64.b64decode(obj['data_base64'], validate=True)
            attestation = strict_attestation(obj['hyevattestation'].encode('ascii'))
        except (ValueError, KeyError, TypeError, AttributeError, binascii.Error): raise Conflict()
        if RetainedSend.render(body, attestation) != rendering: raise Conflict()
        structured_core = {b'ce-specversion': obj['specversion'].encode('utf-8'),
                           b'ce-id': obj['id'].encode('utf-8'), b'ce-type': obj['type'].encode('utf-8'),
                           b'ce-source': obj['source'].encode('utf-8'),
                           b'ce-datacontenttype': obj['datacontenttype'].encode('utf-8')}
        if structured_core != expected_core: raise Conflict()
        return body, attestation, tuple(sorted(structured_core.items()))
    def __init__(self, body, headers, request_mode, accepted_mode, accepted_body,
                 accepted_headers, signed, conversion_authorized=False):
        request_projection = broker_header_image(headers, signed)
        accepted_projection = broker_header_image(accepted_headers, signed)
        request_decoded = self.decode(body, headers, request_mode)
        accepted_decoded = self.decode(accepted_body, accepted_headers, accepted_mode)
        if request_decoded != accepted_decoded: raise Conflict()
        if request_mode != accepted_mode and not conversion_authorized: raise Hold()
        if request_mode == accepted_mode and (body, headers) != (accepted_body, accepted_headers):
            raise Conflict()
        # Full images may differ on an authorized conversion; signed routing values may not.
        if request_projection is None or accepted_projection is None: raise Hold()
        self.value = (body, tuple(headers), request_mode, accepted_mode,
                      accepted_body, tuple(accepted_headers), tuple(sorted(signed.items())))
        self.comparison_source = self.value
        self.source_active = True
    def tombstone(self, authenticated_source):
        if not authenticated_source: raise Hold()
        self.comparison_source = self.value
    def duplicate(self, body, headers, request_mode, accepted_mode, accepted_body, accepted_headers):
        if not self.source_active or self.comparison_source is None: raise Hold()
        candidate = (body, tuple(headers), request_mode, accepted_mode,
                     accepted_body, tuple(accepted_headers), self.value[-1])
        if candidate != self.comparison_source: raise Conflict()
        self.decode(body, headers, request_mode)
        self.decode(accepted_body, accepted_headers, accepted_mode)
        return 'original-Accepted'

binary_headers = (*original_headers,
                  (b'ce-hyevattestation', base64.b64encode(b'fixture-attestation')),
                  (b'ce-specversion', b'1.0'), (b'ce-id', b'fixture-event'),
                  (b'ce-type', b'fixture.contract'), (b'ce-source', b'urn:hexalith:fixture'),
                  (b'ce-datacontenttype', BINARY_MEDIA))
structured_headers = (*routing_headers, (b'Content-Type', STRUCTURED_MEDIA))
structured_body = RetainedSend.render(b'body', b'fixture-attestation')
send = RetainedSend(b'body', binary_headers, 'Binary', 'Structured', structured_body,
                    structured_headers, signed_headers, conversion_authorized=True)
send.tombstone(authenticated_source=True)
assert send.duplicate(b'body', binary_headers, 'Binary', 'Structured',
                      structured_body, structured_headers) == 'original-Accepted'
must_raise(Conflict, lambda: RetainedSend(b'body', binary_headers, 'Binary', 'Structured',
    RetainedSend.render(b'other-body', b'fixture-attestation'), structured_headers,
    signed_headers, conversion_authorized=True))
must_raise(Conflict, lambda: RetainedSend(b'body', binary_headers, 'Binary', 'Structured',
    RetainedSend.render(b'body', b'other-attestation'), structured_headers,
    signed_headers, conversion_authorized=True))
must_raise(Conflict, lambda: RetainedSend(b'body', binary_headers, 'Binary', 'Structured',
    structured_body, (*structured_headers[:-1], (b'Content-Type', BINARY_MEDIA)),
    signed_headers, conversion_authorized=True))
must_raise(Conflict, lambda: RetainedSend(b'body', binary_headers, 'Binary', 'Structured',
    structured_body, (*structured_headers, (b'Content-Type', STRUCTURED_MEDIA)),
    signed_headers, conversion_authorized=True))
changed_core_headers = tuple((name, b'changed-event') if name.lower() == b'ce-id' else (name, value)
                             for name, value in binary_headers)
must_raise(Hold, lambda: RetainedSend(b'body', changed_core_headers, 'Binary', 'Structured',
    structured_body, structured_headers, signed_headers, conversion_authorized=True))
must_raise(Hold, lambda: RetainedSend(b'body', binary_headers, 'Binary', 'Structured',
    structured_body, structured_headers, signed_headers))
must_raise(Conflict, lambda: send.duplicate(b'body', (*binary_headers, (b'X-Trace', b'two')),
    'Binary', 'Structured', structured_body, structured_headers))
send.source_active = False
must_raise(Hold, lambda: send.duplicate(b'body', binary_headers, 'Binary', 'Structured',
    structured_body, structured_headers))
assert RetainedSend.decode(structured_body, structured_headers, 'Structured')[1] == b'fixture-attestation'
empty_binary_attestation = tuple((name, b'') if name == b'ce-hyevattestation' else (name, value)
                                 for name, value in binary_headers)
must_raise(Conflict, lambda: RetainedSend.decode(b'body', empty_binary_attestation, 'Binary'))  # EC15-3.
must_raise(Conflict, lambda: RetainedSend.decode(RetainedSend.render(b'body', b''), structured_headers, 'Structured'))
must_raise_typed(Conflict, lambda: strict_attestation(b'not base64!'))
must_raise(Conflict, lambda: strict_attestation(b'QR=='))  # Decodes, but is not the canonical encoding of its bytes.
numeric_attestation = json.dumps({'specversion': '1.0', 'id': 'fixture-event', 'type': 'fixture.contract',
    'source': 'urn:hexalith:fixture', 'datacontenttype': BINARY_MEDIA.decode('ascii'),
    'data_base64': base64.b64encode(b'body').decode('ascii'), 'hyevattestation': 5},
    sort_keys=True, separators=(',', ':')).encode('utf-8')
must_raise_typed(Conflict, lambda: RetainedSend.decode(numeric_attestation, structured_headers, 'Structured'))
for ce_header in ((b'ce-id', b'fixture-event'), (b'CE-Type', b'other.contract'), (b'ce-subject', b'x')):  # EC15-4.
    must_raise(Conflict, lambda ce_header=ce_header: RetainedSend.decode(
        structured_body, (*structured_headers, ce_header), 'Structured'))
print('C02c canonical conversion, decoded equality, nonempty attestation, mode headers and full-byte duplicate passed')

class AttemptObservations:
    def __init__(self): self.rows = {}; self.accepted = False
    def register(self, ordinal, nonce, result):
        if ordinal < 1 or not nonce or result not in ('Unknown', 'Rejected01', 'Rejected02', 'Accepted'): raise Hold()
        if ordinal in self.rows:
            if self.rows[ordinal][0] != nonce or self.rows[ordinal][1][0] != result: raise Conflict()
            return result  # Lost-acknowledgement replay of the immutable first observation.
        if ordinal != len(self.rows) + 1 or self.accepted: raise Hold()
        if any(previous_nonce == nonce for previous_nonce, _ in self.rows.values()): raise Conflict()
        if ordinal > 1 and self.rows[ordinal - 1][1][-1] != 'Rejected01': raise Hold()
        self.rows[ordinal] = (nonce, (result,))
        if result == 'Accepted': self.accepted = True
        return result
    def reconcile(self, ordinal, nonce, definitive):
        if definitive not in ('Rejected01', 'Rejected02', 'Accepted'): raise Hold()
        if ordinal not in self.rows or self.rows[ordinal] != (nonce, ('Unknown',)): raise Hold()
        if self.accepted: raise Conflict()
        self.rows[ordinal] = (nonce, ('Unknown', definitive))
        if definitive == 'Accepted': self.accepted = True
    def lookup(self, ordinal, nonce):
        if ordinal not in self.rows or self.rows[ordinal][0] != nonce: raise Conflict()
        return self.rows[ordinal][1], self.accepted

attempts = AttemptObservations()
assert attempts.register(1, b'n1', 'Unknown') == 'Unknown'
must_raise(Hold, lambda: attempts.register(2, b'n2', 'Rejected01'))
assert attempts.lookup(1, b'n1') == (('Unknown',), False)
attempts.reconcile(1, b'n1', 'Rejected01')
must_raise(Conflict, lambda: attempts.register(2, b'n1', 'Rejected01'))
assert attempts.lookup(1, b'n1') == (('Unknown', 'Rejected01'), False)
assert attempts.register(2, b'n2', 'Accepted') == 'Accepted'
assert attempts.lookup(1, b'n1') == (('Unknown', 'Rejected01'), True)
assert attempts.lookup(2, b'n2') == (('Accepted',), True)
retry_nonces = AttemptObservations()
assert retry_nonces.register(1, b'first', 'Rejected01') == 'Rejected01'
assert retry_nonces.register(2, b'second', 'Rejected01') == 'Rejected01'
must_raise(Conflict, lambda: retry_nonces.register(3, b'first', 'Rejected01'))
assert retry_nonces.register(3, b'third', 'Accepted') == 'Accepted'
terminal_rejection = AttemptObservations()
assert terminal_rejection.register(1, b'terminal', 'Rejected02') == 'Rejected02'
must_raise(Hold, lambda: terminal_rejection.register(2, b'another', 'Accepted'))
reconciled_terminal = AttemptObservations()
reconciled_terminal.register(1, b'unknown', 'Unknown')
reconciled_terminal.reconcile(1, b'unknown', 'Rejected02')
must_raise(Hold, lambda: reconciled_terminal.register(2, b'new', 'Accepted'))
must_raise(Conflict, lambda: attempts.lookup(1, b'changed'))
must_raise(Hold, lambda: attempts.register(3, b'n3', 'Rejected01'))
must_raise(Hold, lambda: attempts.reconcile(1, b'n1', 'Accepted'))
assert attempts.register(1, b'n1', 'Unknown') == 'Unknown'  # EC15-7: identical replay after reconciliation.
assert attempts.lookup(1, b'n1') == (('Unknown', 'Rejected01'), True)
must_raise(Conflict, lambda: attempts.register(1, b'n1', 'Rejected01'))  # Not the first observation.
must_raise(Conflict, lambda: attempts.register(1, b'n2', 'Unknown'))
print('C02f complete attempt observations, unique nonces, class-02 closure, Unknown hold and replay passed')

class HistoricalMapping:  # C02d: one old-obligation key, not one key per replacement.
    def __init__(self): self.by_old = {}
    def claim(self, old_obligation, replacement, old_query, exclusion, ownership_cas,
              grant=True, expected_generation=0):
        if not old_obligation or not replacement or not grant or not old_query or not exclusion or not ownership_cas:
            raise Hold()
        current = self.by_old.get(old_obligation)
        if current:
            duplicate = (replacement, 1, old_query, exclusion, ownership_cas, grant)
            if current != duplicate: raise Conflict()
            return current
        if expected_generation != 0: raise Conflict()
        self.by_old[old_obligation] = (replacement, 1, old_query, exclusion, ownership_cas, grant)
        return self.by_old[old_obligation]

mapping = HistoricalMapping()
old_obligation = (b'accepted-receipt', b'old-route', b'old-effect-key')
must_raise(Hold, lambda: mapping.claim(old_obligation, b'new-provider-a', True, False, True))
first_mapping = mapping.claim(old_obligation, b'new-provider-a', b'old-query', b'exclusion', b'ownership')
assert mapping.claim(old_obligation, b'new-provider-a', b'old-query', b'exclusion', b'ownership') == first_mapping
must_raise(Conflict, lambda: mapping.claim(old_obligation, b'new-provider-a',
    b'changed-query', b'exclusion', b'ownership'))
must_raise(Conflict, lambda: mapping.claim(old_obligation, b'new-provider-a',
    b'old-query', b'changed-exclusion', b'ownership'))
must_raise(Conflict, lambda: mapping.claim(old_obligation, b'new-provider-a',
    b'old-query', b'exclusion', b'changed-ownership'))
must_raise(Conflict, lambda: mapping.claim(old_obligation, b'new-provider-b', True, True, True))
must_raise(Conflict, lambda: mapping.claim(old_obligation, b'new-provider-a/changed-backend', True, True, True))
assert mapping.claim((b'other-accepted', b'old-route', b'old-effect-key'),
                     b'new-provider-b', b'old-query', b'exclusion', b'ownership')
print('C02d old-obligation mapping CAS, exclusion and competing replacement passed')

class Routes:
    def __init__(self, names, pinned, physical_filter=None):
        if tuple(names) != tuple(sorted(set(names))): raise Conflict()
        self.names = tuple(names); self.pinned = pinned
        self.effects = {}; self.decisions = {}; self.physical_filter = physical_filter
    def admit(self, names, pinned):
        if tuple(names) != self.names or pinned != self.pinned: raise Conflict()
    def commit(self, route):
        if route not in self.names: raise Hold()
        if route in self.decisions:
            if self.decisions[route][0] != 'Completed': raise Conflict()
            return
        self.decisions[route] = ('EffectReserved', None)
        self.effects[route] = self.effects.get(route, 0) + 1
        self.decisions[route] = ('Completed', (self.pinned, route, 'effect-receipt', True))
    def filter(self, route, proof):
        if route not in self.names or proof != (self.pinned, route, 'accepted-input', 'signed-predicate', True): raise Hold()
        if route in self.decisions and self.decisions[route] != ('Filtered', proof): raise Conflict()
        self.decisions[route] = ('Filtered', proof)
    def quarantine(self, route, proof):
        if route not in self.names or proof != (self.pinned, route, 'full-byte-capture', True): raise Hold()
        if route in self.decisions and self.decisions[route] != ('Quarantined', proof): raise Conflict()
        self.decisions[route] = ('Quarantined', proof)
    def ack(self, poison=False):
        if not self.names and self.physical_filter != (self.pinned, 'signed-physical-filter', True): raise Hold()
        if set(self.decisions) != set(self.names): raise Hold()
        for name, (state, proof) in self.decisions.items():
            expected = {'Completed': (self.pinned, name, 'effect-receipt', True),
                        'Filtered': (self.pinned, name, 'accepted-input', 'signed-predicate', True),
                        'Quarantined': (self.pinned, name, 'full-byte-capture', True)}.get(state)
            if proof != expected or (state == 'Quarantined' and not poison): raise Hold()
        return True

routes = Routes(('a', 'b'), (plain, attestation)); routes.commit('a')
must_raise(Conflict, lambda: routes.quarantine('a', ((plain, attestation), 'a', 'full-byte-capture', True)))
must_raise(Hold, routes.ack)
routes.admit(('a', 'b'), (plain, attestation)); routes.commit('a'); routes.commit('b')
assert routes.ack() and routes.effects == {'a': 1, 'b': 1}
must_raise(Conflict, lambda: routes.filter('a', ((plain, attestation), 'a', 'accepted-input', 'signed-predicate', True)))
must_raise(Conflict, lambda: routes.admit(('a',), (plain, attestation)))
must_raise(Conflict, lambda: routes.admit(('a', 'b'), (offset(60), attestation)))
must_raise(Conflict, lambda: Routes(('a', 'a'), (plain, attestation)))
must_raise(Hold, Routes((), (plain, attestation)).ack)
assert Routes((), (plain, attestation), physical_filter=((plain, attestation), 'signed-physical-filter', True)).ack()
filtered = Routes(('a',), (plain, attestation))
must_raise(Hold, lambda: filtered.filter('a', None))
must_raise(Hold, lambda: filtered.filter('a', ((plain, attestation), 'a', 'later-input', 'signed-predicate', True)))
filtered.filter('a', ((plain, attestation), 'a', 'accepted-input', 'signed-predicate', True))
assert filtered.ack() and filtered.effects == {}
must_raise(Conflict, lambda: filtered.commit('a'))
poison = Routes(('a',), (plain, attestation))
poison.quarantine('a', ((plain, attestation), 'a', 'full-byte-capture', True))
must_raise(Hold, poison.ack)
assert poison.ack(poison=True)
print('C03 unique complete routes, exclusive terminal decisions and authenticated receipts passed')

def receipt_capacity(identifiers, backend_descriptor, actual_etag):
    if len(identifiers) != 9 or any(not isinstance(x, bytes) or not 1 <= len(x) <= 1024
                                      for x in identifiers): raise Hold()
    if not isinstance(backend_descriptor, bytes) or len(backend_descriptor) > 1024: raise Hold()
    if not isinstance(actual_etag, bytes) or not 1 <= len(actual_etag) <= 1024: raise Hold()
    u = lambda x: 4 + len(x)
    # All U values, exact backend B, fixed fields, tags and domain/version/count.
    encoded = sum(map(u, identifiers)) + 4 + len(backend_descriptor) + u(actual_etag) + 256
    if encoded > 16 * 1024: raise Hold()
    return encoded

assert receipt_capacity((b'i' * 1024,) * 9, b'b' * 1024, b'e' * 1024) <= 16 * 1024
must_raise(Hold, lambda: receipt_capacity((b'i' * 1024,) * 9, b'b' * 1025, b'e'))
must_raise(Hold, lambda: receipt_capacity((b'i' * 1024,) * 8, b'b', b'e'))
print('C03d admitted full identifier/provider receipt capacity passed')

class EffectReservation:
    def __init__(self):
        self.owner = None; self.fence = 0; self.expiry = 0; self.effect_count = 0; self.history = []
    def reserve(self, owner, now):
        if self.owner is not None or not isinstance(owner, str) or not owner.strip(): raise Hold()
        self.owner = owner; self.fence = 1; self.expiry = now + 60
    def takeover(self, owner, now, old_owner_excluded, uncertain_receipt):
        if (self.owner is None or now < self.expiry or not old_owner_excluded
            or not isinstance(owner, str) or not owner.strip() or len(self.history) >= 64
            or uncertain_receipt not in ('Absent', 'Committed')): raise Hold()
        previous = self.history[-1] if self.history else None
        self.history.append((self.owner, self.fence, self.expiry, old_owner_excluded,
                             uncertain_receipt, previous))  # Append-only predecessor stand-in.
        self.owner = owner; self.fence += 1; self.expiry = now + 60
        if uncertain_receipt == 'Committed': self.effect_count = 1
        return 'finalize-old-receipt' if uncertain_receipt == 'Committed' else 'invoke-under-new-fence'
    def invoke(self, owner, fence, now, absence_proved):
        if self.owner is None or owner != self.owner or fence != self.fence or now >= self.expiry or not absence_proved: raise Hold()
        if self.effect_count: raise Conflict()
        self.effect_count += 1

must_raise(Hold, lambda: EffectReservation().reserve(None, 0))
must_raise(Hold, lambda: EffectReservation().reserve('', 0))
reserved = EffectReservation(); reserved.reserve('old', 0)
must_raise(Hold, lambda: reserved.takeover('new', 59, True, 'Absent'))
must_raise(Hold, lambda: reserved.takeover('new', 61, False, 'Absent'))
must_raise(Hold, lambda: reserved.takeover('new', 61, True, 'Unknown'))
must_raise(Hold, lambda: reserved.takeover('', 61, True, 'Absent'))
assert reserved.takeover('new', 61, True, 'Absent') == 'invoke-under-new-fence'
assert len(reserved.history) == 1 and reserved.history[0][:2] == ('old', 1)
must_raise(Hold, lambda: reserved.invoke('old', 1, 61, True))
must_raise(Hold, lambda: reserved.invoke('new', 2, 61, False))
reserved.invoke('new', 2, 61, True)
must_raise(Conflict, lambda: reserved.invoke('new', 2, 61, True))
committed = EffectReservation(); committed.reserve('old', 0)
assert committed.takeover('new', 61, True, 'Committed') == 'finalize-old-receipt'
must_raise(Conflict, lambda: committed.invoke('new', 2, 61, True))
repeated = EffectReservation(); repeated.reserve('first', 0)
assert repeated.takeover('second', 61, True, 'Absent') == 'invoke-under-new-fence'
assert repeated.takeover('third', 122, True, 'Absent') == 'invoke-under-new-fence'
assert repeated.history[1][-1] == repeated.history[0] and repeated.history[0][:2] == ('first', 1)
must_raise(Hold, lambda: EffectReservation().invoke(None, 0, -1, True))  # EC15-9: no reservation, no effect.
assert EffectReservation().effect_count == 0
print('C03b interrupted reservation, owner exclusion and uncertain-effect recovery passed')

def selector_row_bytes(row):  # U tenantId || U domain || U canonicalEventType || I minimum || I maximum.
    text = lambda value: len(value.encode('utf-8')).to_bytes(4, 'big') + value.encode('utf-8')
    return text(row[0]) + text(row[1]) + text(row[2]) + row[3].to_bytes(4, 'big', signed=True) + row[4].to_bytes(4, 'big', signed=True)
def catalog_filter(claim, accepted_input, accepted_revision, signed, unrevoked, transform_available, accepted_route='route-a'):
    scope, revision, registry, transform, language, rows = claim
    tenant, domain, event_type, version, source, input_registry, input_transform = accepted_input
    if (not signed or not unrevoked or not transform_available or scope != accepted_route or not source
        or revision != accepted_revision or registry != input_registry or transform != input_transform
        or language != 'HX-EV-SELECTOR-1' or not 1 <= len(rows) <= 64): raise Hold()
    if not isinstance(version, int) or not 1 <= version <= 1024: raise Hold()  # Accepted-effective input version.
    if any(not 1 <= row[3] <= row[4] <= 1024 for row in rows): raise Hold()
    encoded = [selector_row_bytes(row) for row in rows]
    if encoded != sorted(set(encoded)): raise Hold()  # Unique rows sorted by complete encoded bytes.
    matched = any((tenant, domain, event_type) == row[:3] and row[3] <= version <= row[4]
                  for row in rows)
    return 'Addressed' if matched else 'Filtered'

catalog_claim = ('route-a', 7, b'registry-7', b'transform-7', 'HX-EV-SELECTOR-1',
                 (('tenant', 'domain', 'type-a', 1, 3),))
accepted_input = ('tenant', 'domain', 'type-b', 2, b'source', b'registry-7', b'transform-7')
assert catalog_filter(catalog_claim, accepted_input, 7, True, True, True) == 'Filtered'
assert catalog_filter(catalog_claim, ('tenant', 'domain', 'type-a', 2, b'source',
                                     b'registry-7', b'transform-7'), 7, True, True, True) == 'Addressed'
must_hold_typed(lambda: catalog_filter(catalog_claim, ('tenant', 'domain', 'type-a', '2', b'source',
                                                       b'registry-7', b'transform-7'), 7, True, True, True))
must_raise(Hold, lambda: catalog_filter(catalog_claim, accepted_input, 7, True, True, True, 'route-b'))
must_raise(Hold, lambda: catalog_filter(catalog_claim, accepted_input, 7, False, True, True))
must_raise(Hold, lambda: catalog_filter(catalog_claim, accepted_input, 7, True, False, True))
must_raise(Hold, lambda: catalog_filter(catalog_claim, accepted_input, 7, True, True, False))
must_raise(Hold, lambda: catalog_filter(catalog_claim, accepted_input[:-1] + (b'later-transform',), 7,
                                        True, True, True))
must_raise(Hold, lambda: catalog_filter(catalog_claim[:4] + ('unknown', catalog_claim[5]),
                                        accepted_input, 7, True, True, True))
must_raise(Hold, lambda: catalog_filter(catalog_claim[:5] + ((),), accepted_input, 7, True, True, True))
for invalid_version in (0, 1025):  # EC15-10: out-of-range accepted-effective input is never Filtered.
    must_raise(Hold, lambda invalid_version=invalid_version: catalog_filter(
        catalog_claim, accepted_input[:3] + (invalid_version,) + accepted_input[4:], 7, True, True, True))
assert catalog_filter(catalog_claim, accepted_input[:3] + (1024,) + accepted_input[4:], 7, True, True, True) == 'Filtered'
python_order = (('tenant', 'domain', 'aa', 1, 1), ('tenant', 'domain', 'b', 1, 1))  # EC15-11.
assert tuple(sorted(python_order)) == python_order
must_raise(Hold, lambda: catalog_filter(catalog_claim[:5] + (python_order,), accepted_input, 7, True, True, True))
encoded_order = (python_order[1], python_order[0])  # U length prefix sorts 'b' before 'aa'.
assert catalog_filter(catalog_claim[:5] + (encoded_order,), ('tenant', 'domain', 'aa', 1, b'source',
                      b'registry-7', b'transform-7'), 7, True, True, True) == 'Addressed'
print('C03c signed accepted-revision selector, encoded row order and input guards passed')





def f_u(value):
    if not isinstance(value, bytes) or not 1 <= len(value) <= 1024: raise Hold()
    return len(value).to_bytes(4, 'big') + value
def f_n(value):
    if not isinstance(value, int) or value < 1 or value >= 1 << 63: raise Hold()
    return value.to_bytes(8, 'big', signed=True)
def f_b32(value):
    if not isinstance(value, bytes) or len(value) != 32: raise Hold()
    return value
def f_tag(tag, value): return bytes((tag,)) + value

def accepted_scope_fields(scope, intent):  # Recompute C1's destination ID from the pinned outbox intent.
    if len(scope) != 7 or len(intent) not in (4, 5): raise Hold()  # Tags 0a, 0b, 12, 0e [, immutable store].
    if scope[2:4] != intent[:2]: raise Conflict()  # Component/topic are intent tags 0a/0b, never the caller's.
    if scope[4] != destination_id(*intent): raise Conflict()
    return scope

def accepted_log_bytes(scope, intent, log_id, accepted_revision, log_generation,
                       obligation, accepted_image, acceptance_index_hash):
    scope = accepted_scope_fields(scope, intent)
    values = (*scope[:4], scope[4], scope[5], scope[6], log_id)
    return (b'HX-EV-ACCEPTED-DELIVERY-LOG-1\0\x02\x00\x0d' +
        b''.join(f_tag(tag, f_u(value)) for tag, value in enumerate(values, 1)) +
        f_tag(9, f_n(accepted_revision)) + f_tag(10, f_n(log_generation)) +
        f_tag(11, f_b32(obligation)) + f_tag(12, f_b32(accepted_image)) +
        f_tag(13, f_b32(acceptance_index_hash)))

def accepted_log_key(scope, intent, log_id):
    return (b'accepted-delivery-log:' + hashlib.sha256(
        b'HX-EV-ACCEPTED-DELIVERY-LOG-KEY-2\0\x01' +
        b''.join(f_u(value) for value in (*accepted_scope_fields(scope, intent), log_id))).hexdigest().encode('ascii'))

def accepted_index_key(scope, intent, obligation):
    return (b'accepted-delivery-index:' + hashlib.sha256(
        b'HX-EV-ACCEPTED-DELIVERY-INDEX-KEY-1\0\x01' + f_b32(obligation) +
        b''.join(f_u(value) for value in accepted_scope_fields(scope, intent))).hexdigest().encode('ascii'))

def accepted_bundle_operation(reverse_key, log_key, obligation, log_claim_carrier_hash):
    return hashlib.sha256(b'HX-EV-ACCEPTED-DELIVERY-BUNDLE-OP-1\0\x01' +
        f_u(reverse_key) + f_u(log_key) + obligation + log_claim_carrier_hash).digest()

accepted_scope = (b'tenant', b'domain', b'pubsub', b'orders', fixture_destination, b'subscription', b'partition')
accepted_intent = (b'pubsub', b'orders', inline_config, destination_config_digest)  # Intent tags 0a, 0b, 12, 0e.
accepted_obligation_fixture = hashlib.sha256(b'obligation').digest()
accepted_image_fixture = hashlib.sha256(b'accepted-image').digest()
acceptance_index_fixture = hashlib.sha256(b'acceptance-index').digest()
accepted_log_fixture = accepted_log_bytes(accepted_scope, accepted_intent, b'log-7', 7, 3,
    accepted_obligation_fixture, accepted_image_fixture, acceptance_index_fixture)
assert accepted_log_fixture.startswith(b'HX-EV-ACCEPTED-DELIVERY-LOG-1\0\x02\x00\x0d')
assert accepted_log_fixture.count(fixture_destination) == 1
accepted_log_key_fixture = accepted_log_key(accepted_scope, accepted_intent, b'log-7')
accepted_index_key_fixture = accepted_index_key(accepted_scope, accepted_intent, accepted_obligation_fixture)
accepted_log_claim_carrier_hash = hashlib.sha256(b'purpose-28-log').digest()
accepted_bundle_fixture = accepted_bundle_operation(accepted_index_key_fixture,
    accepted_log_key_fixture, accepted_obligation_fixture, accepted_log_claim_carrier_hash)
assert accepted_bundle_fixture != accepted_bundle_operation(accepted_index_key_fixture,
    accepted_log_key_fixture, accepted_obligation_fixture, hashlib.sha256(b'changed-log').digest())
must_raise(Hold, lambda: accepted_log_bytes(accepted_scope, accepted_intent, b'log-7', 7, 0,
    accepted_obligation_fixture, accepted_image_fixture, acceptance_index_fixture))
must_hold_typed(lambda: accepted_log_key(accepted_scope, accepted_intent[:3], b'log-7'))  # All four tags are pinned.
reference_intent = (b'pubsub', b'orders', reference_config, destination_config_digest,
                    {config_address: destination_config})  # Reference form of tag 12 with its immutable store.
assert accepted_log_key(accepted_scope, reference_intent, b'log-7') == accepted_log_key_fixture
assert accepted_index_key(accepted_scope, reference_intent, accepted_obligation_fixture) == accepted_index_key_fixture
assert accepted_log_bytes(accepted_scope, reference_intent, b'log-7', 7, 3, accepted_obligation_fixture,
                          accepted_image_fixture, acceptance_index_fixture) == accepted_log_fixture
must_hold_typed(lambda: accepted_log_bytes(accepted_scope[:-1], accepted_intent, b'log-7', 7, 3,
    accepted_obligation_fixture, accepted_image_fixture, acceptance_index_fixture))
display_scope = accepted_scope[:4] + (b'orders-destination',) + accepted_scope[5:]
must_raise(Conflict, lambda: accepted_log_key(display_scope, accepted_intent, b'log-7'))  # Writer-selected IDs cannot fork keys.
must_raise(Conflict, lambda: accepted_index_key(display_scope, accepted_intent, accepted_obligation_fixture))
foreign_scope = accepted_scope[:4] + (destination_id(b'pubsub.orders', b'events', inline_config,
                                                     destination_config_digest),) + accepted_scope[5:]
must_raise(Conflict, lambda: accepted_index_key(foreign_scope, accepted_intent, accepted_obligation_fixture))  # Well-formed, foreign.
foreign_own_id = (*accepted_scope[:2], b'pubsub.orders', b'events', foreign_scope[4], *accepted_scope[5:])
must_raise(Conflict, lambda: accepted_log_key(foreign_own_id, accepted_intent, b'log-7'))  # Caller-chosen tags 0a/0b.
must_raise(Conflict, lambda: accepted_index_key(foreign_own_id, accepted_intent, accepted_obligation_fixture))
mixed_scope = (*accepted_scope[:2], b'pubsub.orders', b'events', fixture_destination, *accepted_scope[5:])
must_raise(Conflict, lambda: accepted_log_key(mixed_scope, accepted_intent, b'log-7'))  # Pinned ID, foreign tags.
topic_only_scope = (*accepted_scope[:2], b'pubsub', b'events', fixture_destination, *accepted_scope[5:])
must_raise(Conflict, lambda: accepted_log_key(topic_only_scope, accepted_intent, b'log-7'))  # Foreign topic only.
component_only_scope = (*accepted_scope[:2], b'pubsub.orders', b'orders', fixture_destination, *accepted_scope[5:])
must_raise(Conflict, lambda: accepted_log_key(component_only_scope, accepted_intent, b'log-7'))  # Foreign component only.
must_raise(Conflict, lambda: accepted_log_bytes(display_scope, accepted_intent, b'log-7', 7, 3,
    accepted_obligation_fixture, accepted_image_fixture, acceptance_index_fixture))
print('C03e exact accepted-delivery log, canonical destination key field and OP-2 framing passed')

class Handoff:
    def __init__(self):
        self.original = None; self.pointer = None; self.broker_accepted = False
        self.results = {}; self.attempts = {}; self.pin = None; self.physical_filter = None; self.core_header = None
    def stage(self, source, names, pinned, attempt, canonical, prior_binary=None, complete=True,
              no_prior_pin_send_proof=False, historical_empty=False, core_header=b"exact-core-headers"):
        if not names and not historical_empty: raise Hold()  # Historical empty scope requires signed filtering.
        if tuple(names) != tuple(sorted(set(names))): raise Conflict()
        if prior_binary == 'ambiguous' or not isinstance(attempt, bytes) or not attempt: raise Hold()
        if not core_header: raise Hold()
        if self.core_header is not None and self.core_header != core_header: raise Conflict()
        if self.pin is None and prior_binary is None and not no_prior_pin_send_proof: raise Hold()
        if prior_binary is not None and prior_binary != pinned: raise Conflict()
        candidate = (source, tuple(names), pinned, canonical)
        if self.original is not None and candidate != self.original: raise Conflict()
        if attempt in self.attempts and self.attempts[attempt] != (candidate, core_header): raise Conflict()
        if len(self.attempts) >= 64 and attempt not in self.attempts: raise Hold()
        self.attempts[attempt] = (candidate, core_header)  # Exact attempt side record is create-once/read back.
        self.original = candidate
        self.core_header = core_header
        if self.pin is not None and self.pin != pinned: raise Conflict()
        self.pin = pinned
        if complete: self.pointer = candidate
    def accept_binary(self):
        if self.pointer is None: raise Hold()
        self.broker_accepted = True
    def filter_empty(self, proof):
        if not self.broker_accepted or self.pointer is None or self.pointer[1]: raise Hold()
        expected = (self.pointer, 'signed-historical-physical-filter', True)
        if proof != expected: raise Hold()
        if self.physical_filter is not None and self.physical_filter != proof: raise Conflict()
        self.physical_filter = proof
    def route_result(self, name, result, proof=None, permanent_poison=False):
        if not self.broker_accepted or name not in self.pointer[1]: raise Hold()
        kind = {'Completed': 'authenticated-effect-receipt',
                'Filtered': 'authenticated-filter', 'Quarantined': 'authenticated-capture'}.get(result)
        expected = (self.pointer, name, kind, 'permanent-source-poison', 'active-addressed-fence', True) if result == 'Quarantined' else (self.pointer, name, kind, True)
        if kind is None or proof != expected or (result == 'Quarantined' and not permanent_poison): raise Hold()
        if name in self.results and self.results[name] != (result, proof): raise Conflict()
        self.results[name] = (result, proof)  # One terminal CAS key across outcomes.
    def ack(self, attempt, core_header, addressed_fence_check=None):
        if self.pointer is None or self.pointer != self.original or not self.broker_accepted: raise Hold()
        if not attempt or not core_header or self.attempts.get(attempt) != (self.pointer, core_header): raise Hold()
        if not self.pointer[1] and self.physical_filter != (self.pointer, 'signed-historical-physical-filter', True): raise Hold()
        if set(self.results) != set(self.pointer[1]): raise Hold()
        for name, (result, proof) in self.results.items():
            kind = {'Completed': 'authenticated-effect-receipt',
                    'Filtered': 'authenticated-filter', 'Quarantined': 'authenticated-capture'}.get(result)
            expected = (self.pointer, name, kind, 'permanent-source-poison', 'active-addressed-fence', True) if result == 'Quarantined' else (self.pointer, name, kind, True)
            if kind is None or proof != expected: raise Hold()
            if result == 'Quarantined' and (addressed_fence_check is None or not addressed_fence_check(name)):
                raise Hold()  # Active complete object-set readback on every current attempt.
        return True

class LegacyVariantLedger:  # C04: one handoff-scoped CAS head reserves every exact variant.
    def __init__(self, handoff_key=b'legacy-handoff:fixture', utc=(9).to_bytes(8, 'big', signed=True)):
        self.entries = []; self.by_attempt = {}; self.head = b'\0' * 32
        self.handoff_key = handoff_key; self.utc = utc
    def append(self, attempt_key, expected_count, body, core_headers, protected_side, side_link):
        candidate = (body, core_headers, protected_side, side_link)
        if attempt_key in self.by_attempt:
            ordinal, retained = self.by_attempt[attempt_key]
            if retained != candidate: raise Conflict()
            return ordinal
        if expected_count != len(self.entries): raise Conflict()
        if len(self.entries) >= 64: raise Hold()
        if not all((attempt_key, body, core_headers, protected_side, side_link)): raise Hold()
        ordinal = len(self.entries) + 1
        B = lambda value: len(value).to_bytes(4, 'big') + value
        attempt_record = hashlib.sha256(B(body) + B(core_headers)).digest()  # Framed exact attempt fields.
        entry = hashlib.sha256(b'HX-EV-LEGACY-VARIANT-ENTRY-1\0\x01\x00\x08'
            + b'\x01' + B(self.handoff_key) + b'\x02' + ordinal.to_bytes(8, 'big', signed=True)
            + b'\x03' + hashlib.sha256(attempt_key).digest() + b'\x04' + attempt_record
            + b'\x05' + hashlib.sha256(protected_side).digest() + b'\x06' + hashlib.sha256(side_link).digest()
            + b'\x07' + (self.entries[-1] if self.entries else b'\0' * 32) + b'\x08' + self.utc).digest()
        new_head = hashlib.sha256(b'HX-EV-LEGACY-VARIANT-HEAD-1\0' + b'\x01' +
            ordinal.to_bytes(8, 'big') + self.head + entry).digest()
        # All validation precedes this atomic state replacement.
        self.entries = [*self.entries, entry]
        self.by_attempt = {**self.by_attempt, attempt_key: (ordinal, candidate)}
        self.head = new_head
        return ordinal

variant_ledger = LegacyVariantLedger()
must_raise(Hold, lambda: Handoff().stage(b'source', (b'route',), b'pin', b'', b'canonical',
                                        no_prior_pin_send_proof=True))
for variant_number in range(1, 64):
    key = b'variant-' + str(variant_number).encode('ascii')
    assert variant_ledger.append(key, variant_number - 1, key, b'core', b'side', b'link') == variant_number
assert variant_ledger.append(b'variant-64-a', 63, b'body-a', b'core', b'side', b'link') == 64
must_raise(Conflict, lambda: variant_ledger.append(
    b'variant-64-b', 63, b'body-b', b'core', b'side', b'link'))
must_raise(Hold, lambda: variant_ledger.append(
    b'variant-65', 64, b'body', b'core', b'side', b'link'))
assert variant_ledger.append(b'variant-64-a', 64, b'body-a', b'core', b'side', b'link') == 64
must_raise(Conflict, lambda: variant_ledger.append(
    b'variant-64-a', 64, b'changed', b'core', b'side', b'link'))
shifted_a = LegacyVariantLedger(); shifted_b = LegacyVariantLedger(); repeated_a = LegacyVariantLedger()  # EC15-12.
shifted_a.append(b'attempt', 0, b'{"a":1}', b'core', b'side', b'link')
shifted_b.append(b'attempt', 0, b'{"a":', b'1}core', b'side', b'link')
repeated_a.append(b'attempt', 0, b'{"a":1}', b'core', b'side', b'link')
assert shifted_a.entries == repeated_a.entries and shifted_a.entries != shifted_b.entries

handoff = Handoff(); source = ('pub', 'topic', 'sub', 7, 'm'); canonical = b'canonical-source'
must_raise(Hold, lambda: handoff.stage(source, ('a', 'b'), (plain, attestation), b'exact-json-1', canonical))
handoff.stage(source, ('a', 'b'), (plain, attestation), b'exact-json-1', canonical,
              complete=False, no_prior_pin_send_proof=True)
must_raise(Hold, lambda: handoff.ack(b'exact-json-1', b'exact-core-headers'))
handoff.stage(source, ('a', 'b'), (plain, attestation), b'exact-json-1', canonical)
must_raise(Hold, lambda: handoff.ack(b'exact-json-1', b'exact-core-headers'))
handoff.accept_binary()
must_raise(Hold, lambda: handoff.route_result('a', 'Completed'))
handoff.route_result('a', 'Completed', (handoff.pointer, 'a', 'authenticated-effect-receipt', True))
must_raise(Hold, lambda: handoff.ack(b'exact-json-1', b'exact-core-headers'))
handoff.stage(source, ('a', 'b'), (plain, attestation), b'{ "same":true }', canonical,
              prior_binary=(plain, attestation))
must_raise(Hold, lambda: handoff.route_result('b', 'Filtered'))
handoff.route_result('b', 'Filtered', (handoff.pointer, 'b', 'authenticated-filter', True))
assert handoff.ack(b'{ "same":true }', b'exact-core-headers')
must_raise(Hold, lambda: handoff.ack(b'unseen-redelivery', b'exact-core-headers'))
must_raise(Hold, lambda: handoff.ack(b'exact-json-1', b'changed-header'))
handoff.route_result('a', 'Completed', (handoff.pointer, 'a', 'authenticated-effect-receipt', True))
must_raise(Conflict, lambda: handoff.route_result('a', 'Filtered', (handoff.pointer, 'a', 'authenticated-filter', True)))
must_raise(Conflict, lambda: handoff.stage(source, ('a',), (plain, attestation), b'other', canonical))
must_raise(Conflict, lambda: handoff.stage(source, ('a', 'b'), (plain, attestation), b'other', b'changed'))
must_raise(Conflict, lambda: handoff.stage(source, ('a', 'b'), (plain, attestation),
                                           b'other-header', canonical, core_header=b'changed-header'))
must_raise(Conflict, lambda: handoff.stage(source, ('a', 'b'), (plain, attestation),
                                           b'exact-json-1', canonical, core_header=b'changed-header'))
must_raise(Conflict, lambda: handoff.stage(source, ('a', 'b'), (plain, attestation), b'other',
                                           canonical, prior_binary=(offset(60), attestation)))
must_raise(Hold, lambda: Handoff().stage(source, ('a', 'b'), (plain, attestation),
                                        b'exact-json-1', canonical, prior_binary='ambiguous'))
must_raise(Hold, lambda: Handoff().stage(source, (), (plain, attestation), b'exact-json-1', canonical))
empty_handoff = Handoff()
empty_handoff.stage(source, (), (plain, attestation), b'exact-json-1', canonical,
                    no_prior_pin_send_proof=True, historical_empty=True)
empty_handoff.accept_binary()
must_raise(Hold, lambda: empty_handoff.ack(b'exact-json-1', b'exact-core-headers'))
must_raise(Hold, lambda: empty_handoff.filter_empty((empty_handoff.pointer, 'unsigned-filter', True)))
empty_handoff.filter_empty((empty_handoff.pointer, 'signed-historical-physical-filter', True))
assert empty_handoff.ack(b'exact-json-1', b'exact-core-headers')
print('C04 exact current attempt/core/header, framed variant entry and complete nonpoison handoff ack passed')

def side_record_bound(raw_body, headers, core, protected_output, outer_framing, expansion_bound):
    if (expansion_bound is None or expansion_bound > MIB
        or min(raw_body, headers, core, protected_output, outer_framing) < 0
        or raw_body > 128 * MIB or headers > 64 * 1024 or core > MIB): raise Hold()
    encrypted_input = raw_body + headers + core
    if (protected_output < encrypted_input or protected_output > encrypted_input + expansion_bound
        or protected_output + outer_framing > 193 * MIB): raise Hold()
    return True

assert side_record_bound(128 * MIB, 64 * 1024, 1024, 129 * MIB, MIB, MIB)
assert side_record_bound(128 * MIB, 64 * 1024, 1024, 128 * MIB + 64 * 1024 + 1024, MIB, MIB)
must_raise(Hold, lambda: side_record_bound(128 * MIB, 64 * 1024, 1024, 128 * MIB, MIB, MIB))
must_raise(Hold, lambda: side_record_bound(128 * MIB, 64 * 1024, 1024, 129 * MIB, MIB, None))
must_raise(Hold, lambda: side_record_bound(128 * MIB, 64 * 1024, 1024, 129 * MIB, 64 * MIB + 1, MIB))
print('C04b feasible retained-output and side-record budget passed')

def capture_ack(raw, maximum, authenticated, retained, readback, addressed, quarantined,
                broker_full_reference=False, physical_filter=None):
    if not authenticated or not retained or not readback: raise Hold()
    if len(raw) > maximum and not broker_full_reference: raise Hold()
    if not addressed and physical_filter != ('signed-physical-filter', True): raise Hold()
    if set(quarantined) != set(addressed) or any(quarantined[name] is not True for name in addressed): raise Hold()
    return True

class PhysicalQuarantine:
    def __init__(self): self.by_delivery = {}; self.scope_by_delivery = {}
    def acknowledge(self, component, topic, subscription, broker_delivery_id, raw, headers,
                    retained, readback, signed_nonadmissible, stable_id_proved,
                    scope, signed_scope, active_retention_fence, broker_scope):
        if not all((component, topic, subscription, broker_delivery_id, retained, readback,
                    signed_nonadmissible, stable_id_proved, scope, signed_scope,
                    active_retention_fence, broker_scope)): raise Hold()
        if scope != broker_scope: raise Conflict()
        physical_key = (component, topic, subscription, broker_delivery_id)
        if physical_key in self.scope_by_delivery and self.scope_by_delivery[physical_key] != scope: raise Conflict()
        key = (scope, *physical_key)
        exact = (raw, headers, signed_nonadmissible, signed_scope, active_retention_fence)
        if key in self.by_delivery and self.by_delivery[key] != exact: raise Conflict()
        self.by_delivery[key] = exact
        self.scope_by_delivery[physical_key] = scope
        return True

must_raise(Hold, lambda: capture_ack(b'x' * 17, 16, True, True, True, ('a',), {'a': True}))
must_raise(Hold, lambda: capture_ack(b'x', 16, False, True, True, ('a',), {'a': True}))
must_raise(Hold, lambda: capture_ack(b'x', 16, True, True, False, ('a',), {'a': True}))
must_raise(Hold, lambda: capture_ack(b'x', 16, True, True, True, ('a', 'b'), {'a': True}))
must_raise(Hold, lambda: capture_ack(b'x', 16, True, True, True, (), {}))
assert capture_ack(b'x' * 17, 16, True, True, True, ('a',), {'a': True}, broker_full_reference=True)
assert capture_ack(b'x', 16, True, True, True, (), {}, physical_filter=('signed-physical-filter', True))
quarantine = PhysicalQuarantine()
must_raise(Conflict, lambda: PhysicalQuarantine().acknowledge(
    'c', 't', 'sub', 'fresh', b'bad', b'h', True, True, True, True,
    'another-signed-isolation', True, True, 'broker-isolation'))
q = lambda raw=b'bad', topic='t', scope='broker-isolation', signed=True, fence=True, broker_scope='broker-isolation': quarantine.acknowledge(
    'c', topic, 'sub', 'stable', raw, b'h', True, True, True, True, scope, signed, fence, broker_scope)
must_raise(Hold, lambda: quarantine.acknowledge('c', 't', 'sub', 'stable', b'bad', b'h',
                                                True, False, True, True, 'broker-isolation', True, True, 'broker-isolation'))
must_raise(Hold, lambda: q(signed=False))
must_raise(Hold, lambda: q(fence=False))
assert q()
assert q()
assert q(raw=b'other', topic='other')
must_raise(Conflict, lambda: q(scope='another-signed-isolation'))
must_raise(Conflict, lambda: q(scope='another-signed-isolation', broker_scope='another-signed-isolation'))
must_raise(Conflict, lambda: q(raw=b'changed'))
print('C05 physical scope, active retention fence and exact full-byte readback passed')

def quarantine_reference(authority, key, proof_hash, full_byte_readback, ad31_verified, broker_verified, receipt_base=0):
    if (authority not in (0, 1) or not isinstance(key, bytes) or not 1 <= len(key) <= 1024
        or len(proof_hash) != 32 or not full_byte_readback or receipt_base < 0): raise Hold()
    if authority == 0 and not ad31_verified: raise Hold()
    if authority == 1 and not broker_verified: raise Hold()
    inner = bytes((authority,)) + len(key).to_bytes(4, 'big') + key + proof_hash
    result = len(inner).to_bytes(4, 'big') + inner  # Exact outer B for C3 tag 08 / C4 tag 05.
    if receipt_base + len(result) > 16 * 1024: raise Hold()
    return result

ad31_ref = quarantine_reference(0, b'capture-key', b'p' * 32, True, True, False)
broker_ref = quarantine_reference(1, b'broker-reference', b'p' * 32, True, False, True)
assert ad31_ref[4] == 0 and broker_ref[4] == 1 and ad31_ref != broker_ref
must_raise(Hold, lambda: quarantine_reference(1, b'broker-reference', b'p' * 32, True, True, False))
must_raise(Hold, lambda: quarantine_reference(0, b'capture-key', b'p' * 32, True, False, True))
must_raise(Hold, lambda: quarantine_reference(2, b'untagged', b'p' * 32, True, True, True))
must_raise(Hold, lambda: quarantine_reference(1, b'broker-reference', b'p' * 32, False, False, True))
must_raise(Hold, lambda: quarantine_reference(0, b'', b'p' * 32, True, True, False))
must_raise(Hold, lambda: quarantine_reference(0, b'x' * 1025, b'p' * 32, True, True, False))
assert quarantine_reference(0, b'x' * 1024, b'p' * 32, True, True, False)
must_raise(Hold, lambda: quarantine_reference(1, b'broker-reference', b'p' * 32, True, False, True, receipt_base=16 * 1024))
print('C05b tagged quarantine authority and full-byte readback guards passed')

class AddressedRetention:  # C05c: one CAS head per partition plus tagged retained object.
    def __init__(self): self.objects = {}
    def install(self, routes, reference, raw, headers, generation, etag, source,
                signed=True, storage_cas=True, no_expiry=True, partition=b'partition', handoff=b'handoff-a',
                object_id=b'canonical-ad31-object'):
        routes = tuple(routes)
        if (not routes or routes != tuple(sorted(set(routes))) or not partition or not reference or not raw
            or not signed or not storage_cas or not no_expiry or not generation or not etag or not source
            or not object_id): raise Hold()
        key = (partition, object_id)
        initial = (raw, tuple(headers), source, reference)
        row = self.objects.get(key)
        if row and (row['initial'] != initial or (generation, etag) !=
                    (row['initial_generation'], row['initial_etag']) or
                    row['handoffs'].get(handoff) != routes): raise Conflict()
        if row is None:
            self.objects[key] = {'initial': initial, 'initial_generation': generation,
                                 'initial_etag': etag, 'generation': generation, 'etag': etag,
                                 'active': True, 'versions': (), 'handoffs': {handoff: routes},
                                 'open': {handoff}, 'closed': set(), 'binds': {handoff: {}},
                                 'all_entries': {handoff}}
        return key
    def extend(self, key, generation, etag, previous_generation, previous_etag,
               signed=True, monotonic=True, open_list=None, closures=()):
        row = self.objects[key]
        if (not signed or not monotonic or not row['active'] or generation <= row['generation']
            or (previous_generation, previous_etag) != (row['generation'], row['etag'])): raise Hold()
        if open_list is None:
            proposed = set(row['open'])
        else:
            canonical = tuple(open_list)
            if canonical != tuple(sorted(set(canonical))): raise Hold()
            proposed = set(canonical)
        if not proposed.issubset(row['open']): raise Hold()  # Only attach opens; a closed/removed handoff never returns.
        removed = row['open'] - proposed
        if removed != set(closures) or not set(closures).issubset(row['closed']): raise Hold()
        row['versions'] += ((generation, etag, frozenset(proposed), frozenset(closures)),)
        row['generation'], row['etag'], row['open'] = generation, etag, proposed
    def attach(self, key, handoff, routes, generation, etag, previous_generation, previous_etag,
               signed_handoff=True, opening_source=True, link_readback=True):
        row = self.objects[key]; routes = tuple(routes)
        if (not row['active'] or handoff in row['handoffs'] or not signed_handoff or not opening_source or not link_readback
            or not routes or routes != tuple(sorted(set(routes))) or len(row['open']) >= 128): raise Hold()
        if (previous_generation, previous_etag) != (row['generation'], row['etag']) or generation <= row['generation']:
            raise Hold()
        proposed_open = set(row['open']) | {handoff}
        version = (generation, etag, frozenset(proposed_open), frozenset())
        # Model one CAS replacement: a failed precondition leaves every collection unchanged.
        row['handoffs'] = {**row['handoffs'], handoff: routes}
        row['binds'] = {**row['binds'], handoff: {}}
        row['all_entries'] = set(row['all_entries']) | {handoff}
        row['versions'] = (*row['versions'], version)
        row['generation'], row['etag'], row['open'] = generation, etag, proposed_open
    def bind(self, key, handoff, route, terminal_decision, receipt, post_handoff_link=True):
        row = self.objects[key]
        if (handoff not in row['open'] or route not in row['handoffs'][handoff]
            or not post_handoff_link or not terminal_decision or not receipt): raise Hold()
        candidate = (terminal_decision, receipt)
        old = row['binds'][handoff].get(route)
        if old is not None and old != candidate: raise Conflict()
        row['binds'][handoff][route] = candidate
    def close(self, key, handoff, all_routes_complete, broker_no_future, signed_closure):
        row = self.objects[key]
        if (handoff not in row['open'] or not all_routes_complete or not broker_no_future
            or not signed_closure or set(row['binds'][handoff]) != set(row['handoffs'][handoff])): raise Hold()
        row['closed'].add(handoff)  # Removal still requires a later exact CAS version.
    def acknowledge(self, key, route, raw, headers, generation, etag, route_decision,
                    readback=True, open_obligations=True, complete_set=True, handoff=b'handoff-a'):
        row = self.objects.get(key)
        if (row is None or not readback or not route_decision or not open_obligations
            or not complete_set or not row['active'] or handoff not in row['open']
            or route not in row['handoffs'][handoff]
            or set(row['binds'][handoff]) != set(row['handoffs'][handoff])
            or (raw, tuple(headers)) != row['initial'][:2]
            or (generation, etag) != (row['generation'], row['etag'])): raise Hold()
        if any(entry not in row['all_entries'] for entry in row['open']): raise Hold()
        return True
    def expire(self, key): self.objects[key]['active'] = False

addressed = AddressedRetention()
shared_key = addressed.install((b'route-a', b'route-b'), b'\x00ad31', b'exact-body',
                               ((b'X-Trace', b'one'),), 7, b'etag', b'permanent-source')
addressed.bind(shared_key, b'handoff-a', b'route-a', b'decision-a', b'receipt-a')
must_raise(Hold, lambda: addressed.close(shared_key, b'handoff-a', True, True, True))
must_raise(Hold, lambda: addressed.acknowledge(shared_key, b'route-a', b'exact-body',
    ((b'X-Trace', b'one'),), 7, b'etag', True))
addressed.bind(shared_key, b'handoff-a', b'route-b', b'decision-b', b'receipt-b')
assert addressed.acknowledge(shared_key, b'route-a', b'exact-body',
                             ((b'X-Trace', b'one'),), 7, b'etag', True)
assert addressed.acknowledge(shared_key, b'route-b', b'exact-body',
                             ((b'X-Trace', b'one'),), 7, b'etag', True)
assert addressed.install((b'route-a', b'route-b'), b'\x00ad31', b'exact-body',
                         ((b'X-Trace', b'one'),), 7, b'etag', b'permanent-source') == shared_key
must_raise(Conflict, lambda: addressed.install((b'route-a', b'route-b'), b'\x00ad31-changed-proof',
    b'exact-body', ((b'X-Trace', b'one'),), 7, b'etag', b'permanent-source'))
assert shared_key != AddressedRetention().install((b'route-a',), b'\x00ad31', b'exact-body',
    ((b'X-Trace', b'one'),), 7, b'etag', b'permanent-source', object_id=b'other-object')
must_raise(Conflict, lambda: addressed.install((b'route-a', b'route-b'), b'\x00ad31',
    b'exact-body', ((b'X-Trace', b'one'),), 8, b'changed-etag', b'permanent-source'))
must_raise(Conflict, lambda: addressed.install((b'route-a',), b'\x00ad31', b'exact-body',
    ((b'X-Trace', b'one'),), 7, b'etag', b'permanent-source'))
must_raise(Hold, lambda: addressed.acknowledge(shared_key, b'route-a', b'exact-body',
    ((b'X-Trace', b'one'),), 7, b'etag', True, complete_set=False))
must_raise(Hold, lambda: addressed.acknowledge(shared_key, b'route-a', b'exact-body',
    ((b'x-trace', b'one'),), 7, b'etag', True))
must_raise(Hold, lambda: addressed.extend(shared_key, 8, b'etag-8', 6, b'etag'))
addressed.extend(shared_key, 8, b'etag-8', 7, b'etag')
must_raise(Hold, lambda: addressed.extend(shared_key, 9, b'etag-9', 8, b'etag-8', open_list=()))
assert addressed.acknowledge(shared_key, b'route-a', b'exact-body',
    ((b'X-Trace', b'one'),), 8, b'etag-8', True)
before_failed_attach = repr(addressed.objects[shared_key])
must_raise(Hold, lambda: addressed.attach(
    shared_key, b'orphan-handoff', (b'route-z',), 9, b'etag-9', 7, b'stale-etag'))
assert repr(addressed.objects[shared_key]) == before_failed_attach
addressed.attach(shared_key, b'handoff-b', (b'route-c',), 9, b'etag-9', 8, b'etag-8')
assert addressed.objects[shared_key]['open'] == {b'handoff-a', b'handoff-b'}
must_raise(Hold, lambda: addressed.acknowledge(shared_key, b'route-c', b'exact-body',
    ((b'X-Trace', b'one'),), 9, b'etag-9', True, handoff=b'handoff-b'))
addressed.bind(shared_key, b'handoff-b', b'route-c', b'decision-c', b'receipt-c')
assert addressed.acknowledge(shared_key, b'route-c', b'exact-body',
    ((b'X-Trace', b'one'),), 9, b'etag-9', True, handoff=b'handoff-b')
addressed.close(shared_key, b'handoff-a', True, True, True)
must_raise(Hold, lambda: addressed.extend(shared_key, 10, b'etag-10', 9, b'etag-9',
    open_list=(), closures=(b'handoff-a',)))
must_raise(Hold, lambda: addressed.extend(shared_key, 10, b'etag-10', 9, b'etag-9',
    open_list=(b'handoff-b', b'handoff-b'), closures=(b'handoff-a',)))
must_raise(Hold, lambda: addressed.extend(shared_key, 10, b'etag-10', 9, b'etag-9',
    open_list=(b'handoff-b', b'handoff-a'), closures=(b'handoff-a',)))
addressed.extend(shared_key, 10, b'etag-10', 9, b'etag-9',
                 open_list=(b'handoff-b',), closures=(b'handoff-a',))
assert addressed.objects[shared_key]['open'] == {b'handoff-b'}
assert addressed.acknowledge(shared_key, b'route-c', b'exact-body',
    ((b'X-Trace', b'one'),), 10, b'etag-10', True, handoff=b'handoff-b')
must_raise(Hold, lambda: addressed.acknowledge(shared_key, b'route-a', b'exact-body',
    ((b'X-Trace', b'one'),), 10, b'etag-10', True))
must_raise(Hold, lambda: addressed.extend(shared_key, 11, b'etag-11', 10, b'etag-10',
    open_list=(b'handoff-a', b'handoff-b')))  # EC15-13: a removed handoff needs a new attach/opening source.
addressed.extend(shared_key, 11, b'etag-11', 10, b'etag-10', open_list=(b'handoff-b',))
assert addressed.objects[shared_key]['open'] == {b'handoff-b'}
must_raise(Hold, lambda: addressed.install((b'route-c',), b'\x01broker', b'exact-body', (),
    7, b'etag', b'permanent-source', no_expiry=False, object_id=b'canonical-broker-object'))
broker_key = addressed.install((b'route-c',), b'\x01broker', b'exact-body', (),
                               7, b'etag', b'permanent-source', object_id=b'canonical-broker-object')
addressed.bind(broker_key, b'handoff-a', b'route-c', b'decision', b'receipt')
assert addressed.acknowledge(broker_key, b'route-c', b'exact-body', (), 7, b'etag', True)
addressed.expire(broker_key)
must_raise(Hold, lambda: addressed.acknowledge(broker_key, b'route-c', b'exact-body', (), 7, b'etag', True))
must_raise(Hold, lambda: addressed.attach(broker_key, b'handoff-late', (b'route-z',),
                                          8, b'etag-8', 7, b'etag'))  # EC15-14: no join to an expired fence.
assert b'handoff-late' not in addressed.objects[broker_key]['handoffs']

poison_handoff = Handoff()
poison_handoff.stage(source, ('a',), (plain, attestation), b'poison-json', canonical,
                     no_prior_pin_send_proof=True)
poison_handoff.accept_binary()
poison_proof = (poison_handoff.pointer, 'a', 'authenticated-capture', 'permanent-source-poison', 'active-addressed-fence', True)
must_raise(Hold, lambda: poison_handoff.route_result('a', 'Quarantined', poison_proof))
poison_handoff.route_result('a', 'Quarantined', poison_proof, permanent_poison=True)
must_raise(Hold, lambda: poison_handoff.ack(b'poison-json', b'exact-core-headers'))
poison_key = addressed.install((b'a',), b'\x00poison', b'poison-json',
                               ((b'X-Trace', b'one'),), 10, b'poison-etag', b'permanent-source', object_id=b'canonical-poison-object')
addressed.bind(poison_key, b'handoff-a', b'a', b'quarantined', b'capture-receipt')
def poison_fence(route):
    return addressed.acknowledge(poison_key, route.encode(), b'poison-json',
        ((b'X-Trace', b'one'),), 10, b'poison-etag', True)
assert poison_handoff.ack(b'poison-json', b'exact-core-headers', poison_fence)
poison_handoff.stage(source, ('a',), (plain, attestation), b'poison-json-duplicate', canonical,
                     prior_binary=(plain, attestation))
assert poison_handoff.ack(b'poison-json-duplicate', b'exact-core-headers', poison_fence)
addressed.expire(poison_key)
must_raise(Hold, lambda: poison_handoff.ack(b'poison-json', b'exact-core-headers', poison_fence))
must_raise(Hold, lambda: poison_handoff.ack(b'poison-json-duplicate', b'exact-core-headers', poison_fence))
print('C05c complete shared-set, no-reopen, active-fence attach and poison ack passed')


class Broker:
    def __init__(self):
        self.revision = 7; self.config = b'config-7'; self.probe = b'probe-7'
        self.nonce = b'nonce-7'; self.lease_expiries = (101, 101); self.used_nonces = {b'nonce-7'}
        self.fence_expiry = 100; self.owed = set(); self.accepted = {}
        self.parents = {}; self.fenced_parents = set(); self.domain = 'domain'
    def bind(self, operation, parent, scope_hash, pin_hash, tenant='tenant-a',
             destination=('component', 'topic'), authenticated=True):
        if not authenticated or not all((operation, parent, scope_hash, pin_hash, tenant, *destination)): raise Hold()
        candidate = (parent, scope_hash, pin_hash, destination)
        key = (tenant, operation)
        if key in self.parents and self.parents[key] != candidate: raise Conflict()
        self.parents[key] = candidate
    def fence_parent(self, tenant, scope_hash): self.fenced_parents.add((tenant, scope_hash))
    def accept(self, operation, revision, config, probe, nonce, mode_bytes, pin_hash, now,
               tenant='tenant-a', destination=('component', 'topic'), header_image=b'complete-headers'):
        binding = self.parents.get((tenant, operation))
        if binding is None or binding[3] != destination: raise Hold()
        if (tenant, binding[1]) in self.fenced_parents: raise Hold()  # Before duplicate-key lookup.
        if (revision != self.revision or config != self.config or probe != self.probe
            or nonce != self.nonce or now >= self.fence_expiry
            or not all(now < expiry for expiry in self.lease_expiries)): raise Hold()
        key = (tenant, self.domain, *destination, operation)  # Digest is immutable value.
        candidate = (mode_bytes, pin_hash, binding, header_image)
        if key in self.accepted:
            if self.accepted[key] != candidate: raise Conflict()
            return True  # Closed route must not become owed again.
        if binding[2] != pin_hash: raise Hold()
        self.accepted[key] = candidate
        self.owed.add((tenant, operation, destination, 'old-route'))
        return True
    def change(self, revision, config, nonce, mapped=False):
        if not isinstance(revision, int) or revision <= self.revision or not nonce: raise Hold()
        if nonce in self.used_nonces: raise Conflict()  # Every revision gets a fresh fence nonce.
        if self.owed and not mapped: raise Hold()
        self.used_nonces.add(nonce)
        self.revision = revision; self.config = config; self.nonce = nonce
    def complete(self, operation, tenant='tenant-a', destination=('component', 'topic')):
        self.owed.remove((tenant, operation, destination, 'old-route'))

broker = Broker()
must_raise(Hold, lambda: broker.accept('op', 7, b'config-7', b'probe-7', b'nonce-7', b'bytes', b'pin', 99))
broker.bind('op', 'command', b'scope-op-hash', b'pin')
broker.bind('other', 'other-command', b'other-scope-hash', b'pin')
must_raise(Conflict, lambda: broker.bind('op', 'different-parent', b'scope-op-hash', b'pin'))
assert broker.accept('op', 7, b'config-7', b'probe-7', b'nonce-7', b'bytes', b'pin', 99)
must_raise(Conflict, lambda: broker.accept('op', 7, b'config-7', b'probe-7', b'nonce-7',
                                           b'bytes', b'pin', 99, header_image=b'changed-X-Trace'))
must_raise(Conflict, lambda: broker.accept('op', 7, b'config-7', b'probe-7', b'nonce-7',
                                           b'changed-bytes', b'pin', 99))
must_raise(Conflict, lambda: broker.accept('op', 7, b'config-7', b'probe-7', b'nonce-7', b'bytes', b'changed-pin', 99))
must_raise(Hold, lambda: broker.accept('other', 7, b'changed', b'probe-7', b'nonce-7', b'bytes', b'pin', 99))
must_raise(Hold, lambda: broker.accept('other', 7, b'config-7', b'changed', b'nonce-7', b'bytes', b'pin', 99))
must_raise(Hold, lambda: broker.accept('other', 7, b'config-7', b'probe-7', b'changed', b'bytes', b'pin', 99))
must_raise(Hold, lambda: broker.accept('other', 7, b'config-7', b'probe-7', b'nonce-7', b'bytes', b'pin', 100))
broker.bind('op', 'tenant-b-command', b'tenant-b-scope', b'pin', tenant='tenant-b')
assert broker.accept('op', 7, b'config-7', b'probe-7', b'nonce-7', b'bytes', b'pin', 99, tenant='tenant-b')
must_raise(Hold, lambda: broker.change(8, b'config-8', b'nonce-8'))  # Leave cannot strand either tenant.
broker.complete('op', tenant='tenant-b')
broker.complete('op')
assert broker.accept('op', 7, b'config-7', b'probe-7', b'nonce-7', b'bytes', b'pin', 99)
assert not broker.owed  # Duplicate Accepted must not reopen completed route.
broker.fence_parent('tenant-a', b'scope-op-hash')
must_raise(Hold, lambda: broker.accept('op', 7, b'config-7', b'probe-7', b'nonce-7', b'bytes', b'pin', 99))
broker.bind('future-send', 'command', b'scope-op-hash', b'pin')
must_raise(Hold, lambda: broker.accept('future-send', 7, b'config-7', b'probe-7', b'nonce-7', b'bytes', b'pin', 99))
broker.bind('other-destination-send', 'command', b'scope-op-hash', b'pin',
            destination=('other-component', 'other-topic'))
must_raise(Hold, lambda: broker.accept('other-destination-send', 7, b'config-7', b'probe-7',
                                       b'nonce-7', b'bytes', b'pin', 99,
                                       destination=('other-component', 'other-topic')))
assert broker.accept('op', 7, b'config-7', b'probe-7', b'nonce-7', b'bytes', b'pin', 99, tenant='tenant-b')
broker.change(8, b'config-8', b'nonce-8')
must_raise(Hold, lambda: broker.change(7, b'config-7', b'nonce-lower'))  # EC15-15: no revision regression.
must_raise(Hold, lambda: broker.change(8, b'config-8b', b'nonce-8b'))
must_raise(Conflict, lambda: broker.change(9, b'config-9', b'nonce-8'))  # No fence-nonce reuse.
must_raise(Conflict, lambda: broker.change(9, b'config-9', b'nonce-7'))
assert (broker.revision, broker.nonce) == (8, b'nonce-8')
must_raise(Hold, lambda: broker.accept('other', 7, b'config-7', b'probe-7', b'nonce-7', b'bytes', b'pin', 99))
broker.change(9, b'config-9', b'nonce-9')
assert broker.accept('other', 9, b'config-9', b'probe-7', b'nonce-9', b'bytes', b'pin', 99)
must_raise(Hold, lambda: broker.change(10, b'config-10', b'', mapped=True))  # Every revision needs a fence nonce.
must_hold_typed(lambda: broker.change('10', b'config-10', b'nonce-10'))  # The revision is an integer.
print('C06 complete header image, tenant-scoped key, two-destination fence and monotonic revision/nonce passed')

def rotated_delivery(old_pin, source, current_view, old_key=True):
    if not old_key or old_pin is None or source is None or current_view is None: raise Hold()
    if old_pin[0] != source['body'] or source['digest'] != current_view['source_digest']: raise Conflict()
    return True

source = {'body': plain, 'digest': 'stored'}
assert rotated_delivery((plain, attestation), source, {'source_digest': 'stored'})
must_raise(Hold, lambda: rotated_delivery((plain, attestation), source, None))
must_raise(Hold, lambda: rotated_delivery((plain, attestation), source, {'source_digest': 'stored'}, old_key=False))
print('C07 old pin/current route and key hold passed')

TERMINAL_ORDER = ('producer-disable', 'broker-reject', 'reconcile', 'drain', 'final-empty', 'terminal-cas')
def outcome(states, terminal=False, proofs=(), fence_active=False, no_op=False, sequence=()):
    if no_op:
        if states or terminal or proofs or fence_active or sequence: raise Hold()
        return 'not-applicable'
    if not states or any(state not in ('accepted', 'unknown', 'pending', 'failed') for state in states): raise Hold()
    if all(state == 'accepted' for state in states):
        if terminal: raise Conflict()  # Terminal proof contradicts complete publication.
        return 'published'
    private = 'unknown' if 'unknown' in states else 'pending' if 'pending' in states else 'failed'
    assert private in ('pending', 'failed', 'unknown')  # Closed five-state outcome codec with above branches.
    if terminal:
        if private != 'failed': raise Conflict()
        if (proofs != ('authenticated-drain', 'broker-reject-fence', 'signed-policy')
            or not fence_active or sequence != TERMINAL_ORDER):
            raise Hold()
        return 'PublishFailed'
    if private == 'failed': raise Hold()  # Status inspection; private revision remains pinned.
    return private

def prepared_branch(event_count, no_op_witness, signed_policy, publication_members):
    if event_count == 0:
        if not no_op_witness or signed_policy or publication_members: raise Hold()
        return 'not-applicable'
    if event_count < 0 or no_op_witness or not signed_policy or publication_members != event_count: raise Hold()
    return 'eventful'

assert prepared_branch(0, True, False, 0) == 'not-applicable'
must_raise(Hold, lambda: prepared_branch(0, True, True, 0))
must_raise(Hold, lambda: prepared_branch(0, True, False, 1))
must_raise(Hold, lambda: prepared_branch(1, True, True, 1))
assert prepared_branch(1, False, True, 1) == 'eventful'
print('C08a no-op branch precedes eventful retry policy passed')

def fresh_replay(status, committed_batch, accepted_members, safe_no_commit_proof):
    if status == 'PublishFailed' and (committed_batch or accepted_members or not safe_no_commit_proof): raise Hold()
    return True

must_raise(Hold, lambda: outcome(()))
assert outcome((), no_op=True) == 'not-applicable'
must_raise(Hold, lambda: outcome((), no_op=True, proofs=('unexpected',)))
must_raise(Hold, lambda: outcome((), no_op=True, fence_active=True))
must_raise(Hold, lambda: outcome((), no_op=True, sequence=TERMINAL_ORDER))
assert outcome(('accepted', 'accepted')) == 'published'
assert outcome(('accepted', 'pending')) == 'pending'
must_raise(Hold, lambda: outcome(('accepted', 'invalid')))
must_raise(Hold, lambda: outcome(('accepted', 'failed')))
must_raise(Hold, lambda: outcome(('accepted', 'failed'), terminal=True))
must_raise(Hold, lambda: outcome(('accepted', 'failed'), terminal=True,
                                proofs=('authenticated-drain', 'broker-reject-fence', 'signed-policy')))
assert outcome(('accepted', 'failed'), terminal=True,
               proofs=('authenticated-drain', 'broker-reject-fence', 'signed-policy'),
               fence_active=True, sequence=TERMINAL_ORDER) == 'PublishFailed'
must_raise(Hold, lambda: outcome(('accepted', 'failed'), terminal=True,
                                proofs=('authenticated-drain', 'broker-reject-fence', 'signed-policy'),
                                fence_active=True, sequence=('final-empty', 'broker-reject')))
must_raise(Conflict, lambda: outcome(('accepted',), terminal=True,
                                    proofs=('authenticated-drain', 'broker-reject-fence', 'signed-policy'),
                                    fence_active=True))
must_raise(Hold, lambda: fresh_replay('PublishFailed', True, 1, True))
must_raise(Hold, lambda: fresh_replay('PublishFailed', True, 0, True))
assert fresh_replay('PublishFailed', False, 0, True)  # Independent no-commit proof, not C5 terminal.
print('C08 closed outcomes, ordered terminal proof/conflict and committed replay gate passed')

def terminal_segments(rows, maximum, per_member, segment_limit, allow_empty=False):
    if len(rows) > maximum or (not rows and not allow_empty): raise Hold()
    if tuple(rows) != tuple(sorted(set(rows))): raise Hold()
    if len({(member, ordinal) for member, ordinal, _ in rows}) != len(rows): raise Hold()
    by_member = {}
    for member, ordinal, size in rows:
        if member < 1 or member > 1000 or size < 1 or size > 512: raise Hold()
        by_member.setdefault(member, []).append(ordinal)
    if any(ordinals != list(range(1, len(ordinals) + 1)) or len(ordinals) > per_member
           for ordinals in by_member.values()): raise Hold()
    segment_sizes = []; segment_counts = []
    for _, _, size in rows:
        framed = size + 4  # Checked u32 row length.
        if not segment_sizes or segment_sizes[-1] + framed > 64 * 1024 or segment_counts[-1] == 125:
            segment_sizes.append(1024)  # Worst permitted scoped segment header.
            segment_counts.append(0)
        segment_sizes[-1] += framed
        segment_counts[-1] += 1
    descriptor_bytes = 40 + 40 * len(segment_sizes)
    if (len(segment_sizes) > segment_limit
        or descriptor_bytes > (24 * 1024 if segment_limit == 512 else 1024)): raise Hold()
    return len(segment_sizes)

attempt_rows = tuple((i // 64 + 1, i % 64 + 1, 512) for i in range(130))
assert terminal_segments(attempt_rows, 64000, 64, 512) == 2
assert terminal_segments((), 64000, 64, 512, allow_empty=True) == 0
assert (64000 + 124) // 125 == 512  # 512-byte row + u32 framing + 1 KiB header.
must_raise(Hold, lambda: terminal_segments(((1, 1, 512), (1, 1, 512)), 64000, 64, 512))
must_raise(Hold, lambda: terminal_segments(((1, 1, 511), (1, 1, 512)), 64000, 64, 512))
must_raise(Hold, lambda: terminal_segments(tuple((1, i, 512) for i in range(1, 66)), 64000, 64, 512))
must_raise(Hold, lambda: terminal_segments(((1001, 1, 512),), 64000, 64, 512))
must_raise(Hold, lambda: terminal_segments(((1, 1, 513),), 64000, 64, 512))
policy_rows = tuple((i + 1, 1, 512) for i in range(1000))
assert terminal_segments(policy_rows, 1000, 1, 8) == 8
must_raise(Hold, lambda: terminal_segments(policy_rows + ((1001, 1, 512),), 1000, 1, 8))
print('C08b segmented attempt/policy source-record boundaries passed')

def member_proof_hash(record, carrier):
    B = lambda value: len(value).to_bytes(4, 'big') + value
    return hashlib.sha256(b'HX-EV-MEMBER-NONADMISSIBLE-PROOF-1\0\x01'
                          + B(record) + B(carrier)).digest()

def terminal_member(attempts, maximum, roster, policy, signed_proof, final_class=None):
    if maximum < 1 or maximum > 64 or len(attempts) > maximum: raise Hold()
    if tuple(number for number, _, _ in attempts) != tuple(range(1, len(attempts) + 1)): raise Hold()
    if not attempts:
        if signed_proof is None or len(signed_proof) != 5 or signed_proof[2:] != (True, True, True): raise Hold()
        proof_hash = member_proof_hash(signed_proof[0], signed_proof[1])
        if roster != (0, None, None, proof_hash) or policy != (0, None, proof_hash): raise Hold()
        return 'zero-attempt-nonadmissible'
    if final_class not in ('Accepted', 'Rejected02'): raise Hold()
    if signed_proof is not None or roster[0] != len(attempts) or policy[0] != len(attempts): raise Hold()
    if (roster[1] != attempts[-1][1] or roster[2] != attempts[-1][2]
        or roster[3] is not None): raise Hold()
    if policy[1] != attempts[-1][2] or policy[2] is not None: raise Hold()
    return 'attempted'

nonadmissible = (b'exact-member-proof-record', b'exact-signature-carrier', True, True, True)
proof_hash = member_proof_hash(nonadmissible[0], nonadmissible[1])
zero_roster = (0, None, None, proof_hash)
zero_policy = (0, None, proof_hash)
assert terminal_member((), 64, zero_roster, zero_policy, nonadmissible) == 'zero-attempt-nonadmissible'
must_raise(Hold, lambda: terminal_member((), 64, (0, b'invented-attempt', None, proof_hash), zero_policy, nonadmissible))
must_raise(Hold, lambda: terminal_member((), 64, zero_roster, (0, None, b'changed'), nonadmissible))
must_raise(Hold, lambda: terminal_member((), 64, zero_roster, zero_policy, (nonadmissible[0], nonadmissible[1], False, True, True)))
must_raise(Hold, lambda: terminal_member((), 64, zero_roster, zero_policy, None))
must_raise(Hold, lambda: terminal_member((), 64, zero_roster, zero_policy,
                                        (nonadmissible[0], nonadmissible[1], True, False, True)))
must_raise(Hold, lambda: terminal_member((), 64, zero_roster, zero_policy,
                                        (nonadmissible[0], nonadmissible[1], True, True, False)))
must_raise(Hold, lambda: terminal_member((), 64, zero_roster, zero_policy,
                                        (nonadmissible[0], b'changed-carrier', True, True, True)))
receipt = b'exact-receipt-hash'; broker_operation = b'broker-op'
assert terminal_member(((1, broker_operation, receipt),), 64, (1, broker_operation, receipt, None),
                       (1, receipt, None), None, 'Rejected02') == 'attempted'
must_raise(Hold, lambda: terminal_member(((1, broker_operation, receipt),), 64, (1, b'wrong-operation', receipt, None),
                                        (1, receipt, None), None, 'Rejected02'))
must_raise(Hold, lambda: terminal_member(((1, broker_operation, receipt),), 64, (1, broker_operation, receipt, None),
                                        (1, receipt, None), None, 'Rejected01'))
must_raise(Hold, lambda: terminal_member(((1, broker_operation, receipt),), 64, (1, broker_operation, receipt, None),
                                        (1, receipt, None), None, 'Unknown'))
assert terminal_member(((1, broker_operation, receipt),), 64, (1, broker_operation, receipt, None),
                       (1, receipt, None), None, 'Accepted') == 'attempted'
must_raise(Hold, lambda: terminal_member(((2, broker_operation, receipt),), 64, (1, broker_operation, receipt, None),
                                        (1, receipt, None), None, 'Rejected02'))

def terminal_segment_bytes(kind, operation, final_set_hash, fence_hash, index, first, rows):
    domains = {'members': b'HX-EV-TERMINAL-MEMBERS-1\0',
               'attempts': b'HX-EV-TERMINAL-ATTEMPTS-1\0',
               'policy': b'HX-EV-TERMINAL-POLICY-MEMBERS-1\0'}
    if kind not in domains or not rows or any(not row or len(row) > 512 for row in rows): raise Hold()
    if not isinstance(operation, bytes) or not 1 <= len(operation) <= 1024: raise Hold()
    if len(final_set_hash) != 32 or len(fence_hash) != 32 or index < 0 or first < 1: raise Hold()
    cap = 1000 if kind == 'members' else 125
    if len(rows) > cap: raise Hold()
    u32 = lambda n: n.to_bytes(4, 'big')
    n64 = lambda n: n.to_bytes(8, 'big', signed=True)
    U = lambda b: u32(len(b)) + b
    B = lambda b: u32(len(b)) + b
    blob = u32(len(rows)) + b''.join(u32(len(row)) + row for row in rows)
    image = (domains[kind] + b'\x01\x00\x07' + b'\x01' + hashlib.sha256(U(operation)).digest()
             + b'\x02' + final_set_hash + b'\x03' + fence_hash
             + b'\x04' + n64(index) + b'\x05' + n64(first)
             + b'\x06' + n64(len(rows)) + b'\x07' + B(blob))
    if len(image) > 65536 or len(image) - len(blob) > 1024: raise Hold()
    return image

segment = terminal_segment_bytes('members', b'operation', b's' * 32, b'f' * 32, 0, 1, (b'row',))
assert segment == terminal_segment_bytes('members', b'operation', b's' * 32, b'f' * 32, 0, 1, (b'row',))
assert segment.hex() == ('48582d45562d5445524d494e414c2d4d454d424552532d3100010007015ee9ac9d'
                         'b9bb36d6f8ad7f0f75131aafa9990cdeef430697fce088a0a81894dd0273737373'
                         '737373737373737373737373737373737373737373737373737373730366666666'
                         '666666666666666666666666666666666666666666666666666666660400000000'
                         '00000000050000000000000001060000000000000001070000000b0000000100'
                         '000003726f77')
assert hashlib.sha256(segment).hexdigest() == '0b84bb3ff0d34a9da50412f43e83fb54294bc8a636d78f172e7f3f1d111ebcf6'
assert hashlib.sha256(segment).digest() != hashlib.sha256(terminal_segment_bytes(
    'policy', b'operation', b's' * 32, b'f' * 32, 0, 1, (b'row',))).digest()
assert hashlib.sha256(segment).digest() != hashlib.sha256(terminal_segment_bytes(
    'members', b'operation', b's' * 32, b'f' * 32, 0, 2, (b'row',))).digest()
assert terminal_segment_bytes('members', b'm' * 1024, b's' * 32, b'f' * 32, 0, 1, (b'row',))
assert terminal_segment_bytes('members', b'm' * 1024, b's' * 32, b'f' * 32, 0, 1, (b'row',)) != terminal_segment_bytes(
    'members', b'n' * 1024, b's' * 32, b'f' * 32, 0, 1, (b'row',))
must_raise(Hold, lambda: terminal_segment_bytes('members', b'', b's' * 32,
                                               b'f' * 32, 0, 1, (b'row',)))
must_raise(Hold, lambda: terminal_segment_bytes('members', b'm' * 1025, b's' * 32,
                                               b'f' * 32, 0, 1, (b'row',)))
must_raise(Hold, lambda: terminal_segment_bytes('members', b'operation', b's' * 32,
                                               b'f' * 32, 0, 1, (b'x' * 513,)))
must_raise(Hold, lambda: terminal_segment_bytes('attempts', b'operation', b's' * 32,
                                               b'f' * 32, 0, 1, (b'x',) * 126))
print('C08c presend/zero-ledger stand-ins and exact segment framing passed')

class PreSendAdmission:  # C08e: member-scoped atomic broker rule and zero-index source stand-ins.
    def __init__(self, partitions):
        self.partitions = tuple(partitions)
        if not self.partitions or self.partitions != tuple(dict.fromkeys(self.partitions)) \
                or any(not partition for partition in self.partitions): raise Hold()
        self.registered = set(); self.queued = set(); self.accepted = set(); self.inflight = set()
        self.rules = {}; self.generation = 0
    def has_prior(self, member):
        return any(entry[0] == member for ledger in
                   (self.registered, self.queued, self.accepted, self.inflight) for entry in ledger)
    def install(self, member, policy, configuration, source, manifest, purpose=24,
                issuer=b'pinned-admission', signed=True):
        manifest = tuple(manifest)
        if (purpose != 24 or issuer != b'pinned-admission' or not signed or not source
            or not policy or not configuration or not manifest
            or manifest != tuple(dict.fromkeys(manifest)) or manifest != self.partitions
            or self.has_prior(member) or member in self.rules): raise Hold()
        self.generation += 1
        self.rules[member] = (member, policy, configuration, source, self.generation, manifest)
        return self.rules[member]
    def send(self, member, send_id):
        if member in self.rules: raise Hold()
        self.registered.add((member, send_id))
    def verify(self, member, proof, manifest, signed=True):
        if not isinstance(proof, tuple) or len(proof) != 6: raise Hold()  # Absent or malformed proof.
        if (not signed or self.rules.get(member) != proof or proof[0] != member
            or tuple(manifest) != self.partitions or self.has_prior(member)): raise Hold()
        return True

presend = PreSendAdmission((b'destination-a', b'alias-a'))
presend.send((b'tenant', b'parent', b'member-a'), b'first-send')
member_b = (b'tenant', b'parent', b'member-b')
rule = presend.install(member_b, b'policy', b'config', b'permanent-revocation',
                       (b'destination-a', b'alias-a'))
assert presend.verify(member_b, rule, (b'destination-a', b'alias-a'))
must_raise(Hold, lambda: presend.install((b'tenant', b'parent', b'member-a'),
    b'policy', b'config', b'late-revocation', (b'destination-a', b'alias-a')))
must_raise(Hold, lambda: presend.send(member_b, b'late-send'))
must_raise(Hold, lambda: presend.verify(member_b, rule, (b'destination-a',)))
must_hold_typed(lambda: presend.verify((b'tenant', b'parent', b'member-c'), None, (b'destination-a', b'alias-a')))
must_raise(Hold, lambda: PreSendAdmission((b'destination-a',)).install(
    member_b, b'policy', b'config', b'late-revocation', (b'destination-a',), purpose=21))
must_raise(Hold, lambda: PreSendAdmission(()))
must_raise(Hold, lambda: PreSendAdmission((b'destination-a', b'destination-a')))
must_raise(Hold, lambda: presend.install(
    (b'tenant', b'parent', b'member-c'), b'policy', b'config', b'source', ()))
must_raise(Hold, lambda: presend.install(
    (b'tenant', b'parent', b'member-c'), b'policy', b'config', b'source',
    (b'destination-a', b'destination-a')))
print('C08e member-scoped pre-send rule and unrelated-member guard passed')

class DrainLedger:  # C08f: coordinator invocations differ from broker sends.
    def __init__(self): self.rows = []; self.broker_sends = 0; self.absence = False; self.present = False
    def register(self, invocation):
        if self.absence or not invocation or invocation in self.rows: raise Hold()
        self.rows.append(invocation)
    def status(self, reported, signed=True, complete=True, source=None):
        if not signed or not complete: raise Hold()
        if source == 'absent':
            if self.rows or reported is not None or self.present: raise Hold()  # Present zero never becomes null.
            self.absence = True
            return None
        if self.absence or source != 'head' or reported is None or reported < 0 or reported > 2**31 - 1: raise Hold()
        if reported != len(self.rows): raise Hold()
        self.present = True
        return reported

drain = DrainLedger()
drain.broker_sends = 3
assert drain.status(0, source='head') == 0
drain.register(b'invocation-1'); drain.register(b'invocation-2')
assert drain.status(2, source='head') == 2
must_raise(Hold, lambda: drain.status(3, source='head'))
must_raise(Hold, lambda: drain.status(2, source='head', complete=False))
must_raise(Hold, lambda: drain.status(None, source='absent'))
absent_drain = DrainLedger()
assert absent_drain.status(None, source='absent') is None
must_raise(Hold, lambda: absent_drain.status(0, source='absent'))
must_raise(Hold, lambda: absent_drain.register(b'late-invocation'))
assert absent_drain.status(None, source='absent') is None
zero_drain = DrainLedger()  # EC15-18: a projected present zero stays zero.
assert zero_drain.status(0, source='head') == 0
must_raise(Hold, lambda: zero_drain.status(None, source='absent'))
assert zero_drain.status(0, source='head') == 0
print('C08f authenticated drain count, stable present zero and explicit null passed')

def u_hash(value):
    if not isinstance(value, bytes) or not 1 <= len(value) <= 1024: raise Hold()
    return hashlib.sha256(len(value).to_bytes(4, 'big') + value).digest()

def compact_policy_member(full_set, broker_id, reason, row, policy, receipt_class,
                          signed_policy, signed_receipt, parent_bound, attempts=1, final_receipt=b'r' * 32):
    message_id, destination_id, pin_hash, configuration_hash = full_set  # Exact A8 set and outbox.
    position, msg_hash, dest_hash, send_hash, reason_hash, row_pin = row
    policy_position, policy_msg, policy_dest, policy_config, maximum, reason_rules = policy
    if (not signed_policy or not signed_receipt or not parent_bound or not 1 <= maximum <= 64
        or position < 1 or policy_position < 1 or position != policy_position or msg_hash != u_hash(message_id)
        or dest_hash != u_hash(destination_id) or send_hash != u_hash(broker_id)
        or reason_hash != u_hash(reason) or row_pin != pin_hash
        or (policy_msg, policy_dest, policy_config) != (msg_hash, dest_hash, configuration_hash)):
        raise Hold()
    if receipt_class not in ('Accepted', 'TerminalRejected'): raise Hold()
    if receipt_class == 'Accepted' and reason != b'Accepted': raise Hold()
    if (reason, receipt_class) not in reason_rules: raise Hold()
    if not isinstance(position, int) or position > 1000: raise Hold()  # u32 memberOrdinal, 1..1,000 members.
    if not isinstance(attempts, int) or not 1 <= attempts <= maximum or len(final_receipt) != 32: raise Hold()
    encoded = (position.to_bytes(4, 'big') + msg_hash + reason_hash + checked_n(attempts)
               + b'\x02' + final_receipt + b'\x00')  # Exact attempted policy row: receipt present, proof absent.
    if len(encoded) > 512: raise Hold()
    return encoded

full_member = (b'm' * 1024, b'd' * 1024, b'p' * 32, b'c' * 32)
compact_row = (1, u_hash(full_member[0]), u_hash(full_member[1]), u_hash(b'send'),
               u_hash(b'closed-reason'), full_member[2])
signed_reason_rules = ((b'Accepted', 'Accepted'), (b'closed-reason', 'TerminalRejected'))
signed_member_policy = (1, compact_row[1], compact_row[2], full_member[3], 2, signed_reason_rules)
assert len(compact_policy_member(full_member, b'send', b'closed-reason', compact_row,
                                 signed_member_policy, 'TerminalRejected', True, True, True)) < 512
must_raise(Hold, lambda: compact_policy_member((b'n' * 1024, full_member[1], full_member[2], full_member[3]),
                                           b'send', b'closed-reason', compact_row,
                                           signed_member_policy, 'TerminalRejected', True, True, True))
must_raise(Hold, lambda: compact_policy_member(full_member, b'send', b'closed-reason',
                                           (0, *compact_row[1:]), (0, *signed_member_policy[1:]),
                                           'TerminalRejected', True, True, True))
must_raise(Hold, lambda: compact_policy_member(full_member, b'invented-send', b'closed-reason',
                                           compact_row, signed_member_policy,
                                           'TerminalRejected', True, True, True))
must_raise(Hold, lambda: compact_policy_member(full_member, b'send', b'closed-reason',
                                           compact_row, signed_member_policy,
                                           'RetryableRejected', True, True, True))
invented_reason_row = (*compact_row[:4], u_hash(b'invented-reason'), compact_row[5])
must_raise(Hold, lambda: compact_policy_member(full_member, b'send', b'invented-reason',
                                           invented_reason_row, signed_member_policy,
                                           'TerminalRejected', True, True, True))
must_hold_typed(lambda: compact_policy_member(full_member, b'send', b'closed-reason', (1.0, *compact_row[1:]),
                                               (1.0, *signed_member_policy[1:]), 'TerminalRejected', True, True, True))
accepted_row = (compact_row[0], compact_row[1], compact_row[2], compact_row[3],
                u_hash(b'Accepted'), compact_row[5])
assert compact_policy_member(full_member, b'send', b'Accepted', accepted_row,
                             signed_member_policy, 'Accepted', True, True, True)
must_raise(Hold, lambda: compact_policy_member(full_member, b'send', b'closed-reason', compact_row,
                                               signed_member_policy, 'Accepted', True, True, True))
must_raise(Hold, lambda: compact_policy_member(full_member, b'send', b'closed-reason',
                                           compact_row, signed_member_policy,
                                           'TerminalRejected', False, True, True))
must_raise(Hold, lambda: compact_policy_member(full_member, b'send', b'closed-reason',
                                           compact_row, signed_member_policy,
                                           'TerminalRejected', True, True, False))
wide_policy = (*signed_member_policy[:4], 64, signed_reason_rules)  # EC15-8: N attempt count is 8 bytes.
wide_row = compact_policy_member(full_member, b'send', b'closed-reason', compact_row, wide_policy,
                                 'TerminalRejected', True, True, True, attempts=64)
assert len(wide_row) == 110 and wide_row[:4] == (1).to_bytes(4, 'big') and wide_row[68:76] == checked_n(64)
must_raise(Hold, lambda: compact_policy_member(full_member, b'send', b'closed-reason', compact_row, wide_policy,
                                               'TerminalRejected', True, True, True, attempts=65))
must_raise(Hold, lambda: compact_policy_member(full_member, b'send', b'closed-reason', compact_row,
                                               signed_member_policy, 'TerminalRejected', True, True, True, attempts=3))
must_raise(Hold, lambda: compact_policy_member(full_member, b'send', b'closed-reason', compact_row, wide_policy,
                                               'TerminalRejected', True, True, True, final_receipt=b'short'))
must_hold_typed(lambda: compact_policy_member(full_member, b'send', b'closed-reason', (1 << 32, *compact_row[1:]),
                                              (1 << 32, *wide_policy[1:]), 'TerminalRejected', True, True, True))

class RevisionClock:  # C08d: immutable A8 outcome key precedes final head CAS.
    def __init__(self, initial=b'prior'):
        self.reservations = {}
        self.outcomes = {}
        self.head = initial
        self.head_revision = 0
        self.final = {}
    def reserve(self, revision, predecessor, outcome_hash, head_hash, utc, signed, readback):
        if (not signed or not readback or revision < 1 or not outcome_hash or not head_hash
            or not isinstance(utc, int) or not -(2**63) <= utc < 2**63): raise Hold()
        key = (revision, predecessor, outcome_hash)
        row = (head_hash, utc)
        if key in self.reservations and self.reservations[key][0] != head_hash: raise Conflict()
        self.reservations.setdefault(key, row)
        return key
    def create_outcome(self, key, prepared, readback):
        if key not in self.reservations or not prepared or not readback: raise Hold()
        revision = key[0]
        if revision in self.outcomes and self.outcomes[revision] != key: raise Conflict()
        if revision not in self.outcomes and (key[1] != self.head or revision != self.head_revision + 1):
            raise Conflict()  # Before occupying only the next A8 revision.
        self.outcomes.setdefault(revision, key)
        return key
    def finalize(self, key, expected_head, signed_cas, readback):
        if key not in self.reservations or not signed_cas or not readback: raise Hold()
        revision, predecessor, _ = key
        if revision not in self.outcomes: raise Hold()
        if self.outcomes[revision] != key: raise Conflict()
        if predecessor != expected_head: raise Conflict()  # Reject before any finalization.
        if revision in self.final:
            if self.final[revision] != key: raise Conflict()
            return self.reservations[key][1]  # Lost acknowledgement, same branch.
        if self.head != expected_head: raise Conflict()
        self.head = self.reservations[key][0]
        self.head_revision = revision
        self.final[revision] = key
        return self.reservations[key][1]
    def status_time(self, revision):
        if revision not in self.final or self.outcomes.get(revision) != self.final[revision]: raise Hold()
        return self.reservations[self.final[revision]][1]

skipped_clock = RevisionClock()
skipped = skipped_clock.reserve(100, b'prior', b'skipped', b'skipped-head', 120, True, True)
must_raise(Conflict, lambda: skipped_clock.create_outcome(skipped, True, True))
assert 100 not in skipped_clock.outcomes
predecessor_clock = RevisionClock()
predecessor_key = predecessor_clock.reserve(1, b'other-predecessor', b'candidate', b'candidate-head',
                                             121, True, True)
must_raise(Conflict, lambda: predecessor_clock.create_outcome(predecessor_key, True, True))
assert 1 not in predecessor_clock.outcomes
must_raise(Hold, lambda: predecessor_clock.status_time(1))
clock = RevisionClock()
orphan = clock.reserve(1, b'prior', b'loser', b'loser-head', 122, True, True)
must_raise(Hold, lambda: clock.status_time(1))
winning = clock.reserve(1, b'prior', b'outcome', b'head', 123, True, True)
assert winning != orphan
clock.create_outcome(winning, True, True)
must_raise(Conflict, lambda: clock.create_outcome(orphan, True, True))
must_raise(Conflict, lambda: clock.finalize(winning, b'wrong-predecessor', True, True))
must_raise(Hold, lambda: clock.status_time(1))
assert clock.finalize(winning, b'prior', True, True) == 123
assert clock.finalize(winning, b'prior', True, True) == 123
assert clock.status_time(1) == 123
assert clock.reserve(1, b'prior', b'outcome', b'head', 124, True, True) == winning
assert clock.status_time(1) == 123
must_raise(Conflict, lambda: clock.reserve(1, b'prior', b'outcome', b'changed-head', 124, True, True))
must_raise(Conflict, lambda: clock.finalize(orphan, b'prior', True, True))
must_raise(Conflict, lambda: clock.create_outcome(
    clock.reserve(1, b'prior', b'different-observation', b'different-head', 126, True, True), True, True))
next_key = clock.reserve(2, b'head', b'later-observation', b'head-2', 127, True, True)
clock.create_outcome(next_key, True, True)
assert clock.finalize(next_key, b'head', True, True) == 127
assert clock.status_time(2) == 127
lost_ack = RevisionClock()
pending = lost_ack.reserve(1, b'prior', b'occupied', b'occupied-head', 130, True, True)
lost_ack.create_outcome(pending, True, True)
competing = lost_ack.reserve(1, b'prior', b'new-observation', b'new-head', 131, True, True)
must_raise(Conflict, lambda: lost_ack.create_outcome(competing, True, True))
assert lost_ack.finalize(pending, b'prior', True, True) == 130
later = lost_ack.reserve(2, b'occupied-head', b'new-observation', b'new-head-2', 132, True, True)
lost_ack.create_outcome(later, True, True)
assert lost_ack.finalize(later, b'occupied-head', True, True) == 132
must_raise(Hold, lambda: clock.reserve(3, b'head-2', b'x', b'y', 128, True, False))
must_raise(Hold, lambda: clock.reserve(3, b'head-2', b'x', b'y', None, True, True))
print('C08d exact compact policy row, contiguous A8 revision, occupied outcome, predecessor and clock recovery passed')

class TerminalPointer:  # C08g: proposals cannot become public without final-head CAS.
    def __init__(self):
        self.head = b'failed-head-1'; self.etag = b'etag-1'; self.head_state = 'failed'; self.proposals = set()
        self.pointer = None; self.closed = False
    def propose(self, head, members, proof_root, broker_fence):
        if not proof_root or not broker_fence or not members: raise Hold()
        if all(member == 'Accepted' for member in members): raise Conflict()
        if any(member not in ('Accepted', 'Rejected02', 'Nonadmissible03') for member in members): raise Hold()
        proposal = (head, tuple(members), proof_root, broker_fence)
        self.proposals.add(proposal)
        return proposal
    def advance(self, head, etag, state):
        if self.closed or state not in ('failed', 'published', 'pending'): raise Conflict()
        self.head, self.etag, self.head_state = head, etag, state
    def close(self, proposal, expected_head, expected_etag, authenticated=True,
              signed_final_head=True, final_head_state='failed'):
        if not authenticated or not signed_final_head or proposal not in self.proposals: raise Hold()
        if final_head_state != self.head_state or final_head_state != 'failed': raise Conflict()
        if proposal[0] != expected_head or (self.head, self.etag) != (expected_head, expected_etag):
            raise Conflict()
        pointer = (proposal, expected_head, expected_etag)
        if self.pointer is not None:
            if self.pointer != pointer: raise Conflict()
            return self.pointer  # Lost acknowledgement readback.
        self.pointer = pointer; self.closed = True  # One atomic pointer/closure CAS.
        return pointer
    def status(self):
        if self.pointer is None or not self.closed or self.pointer[1:] != (self.head, self.etag):
            raise Hold()
        return 'PublishFailed'

terminal_pointer = TerminalPointer()
must_raise(Hold, lambda: terminal_pointer.propose(b'failed-head-1', ('Accepted', 'Rejected02'), b'', b''))
must_raise(Conflict, lambda: terminal_pointer.propose(b'failed-head-1', ('Accepted',), b'proof', b'fence'))
must_raise(Hold, lambda: TerminalPointer().propose(b'failed-head-1', ('Accepted', 'Rejected02'), b'', b'fence'))
must_raise(Hold, lambda: TerminalPointer().propose(b'failed-head-1', ('Accepted', 'Rejected02'), b'proof', b''))
must_hold_typed(lambda: TerminalPointer().propose(b'failed-head-1', (), b'proof', b'fence'))  # No members.
old_proposal = terminal_pointer.propose(b'failed-head-1', ('Accepted', 'Rejected02'), b'proof-1', b'fence')
must_raise(Hold, lambda: terminal_pointer.status())  # Proposal alone has no public status.
terminal_pointer.advance(b'failed-head-2', b'etag-2', 'failed')
must_raise(Conflict, lambda: terminal_pointer.close(old_proposal, b'failed-head-1', b'etag-1'))
new_proposal = terminal_pointer.propose(b'failed-head-2', ('Accepted', 'Rejected02'), b'proof-2', b'fence')
pointer = terminal_pointer.close(new_proposal, b'failed-head-2', b'etag-2')
assert terminal_pointer.close(new_proposal, b'failed-head-2', b'etag-2') == pointer
assert terminal_pointer.status() == 'PublishFailed'
must_raise(Conflict, lambda: terminal_pointer.advance(b'published-head', b'etag-3', 'published'))
published_pointer = TerminalPointer()
published_proposal = published_pointer.propose(b'published-head', ('Accepted', 'Rejected02'),
                                                b'proof', b'fence')
published_pointer.advance(b'published-head', b'published-etag', 'published')
must_raise(Conflict, lambda: published_pointer.close(published_proposal,
    b'published-head', b'published-etag'))
must_raise(Conflict, lambda: published_pointer.close(published_proposal,
    b'published-head', b'published-etag', final_head_state='failed'))
must_raise(Hold, lambda: published_pointer.status())
failed_pointer = TerminalPointer()
failed_proposal = failed_pointer.propose(b'failed-head-1', ('Accepted', 'Rejected02'),
                                         b'proof', b'fence')
must_raise(Hold, lambda: failed_pointer.close(failed_proposal, b'failed-head-1',
    b'etag-1', signed_final_head=False))
assert failed_pointer.close(failed_proposal, b'failed-head-1', b'etag-1')
print('C08g authenticated failed A8 head, stale proposal and pointer passed')


def capture_version_hash(record, predecessor, expected_predecessor, generation, etag):  # C05d: acyclic CAS order.
    if (not record or predecessor != expected_predecessor or len(predecessor) != 3
        or len(predecessor[0]) != 32 or predecessor[1] < 0 or not predecessor[2]
        or generation != predecessor[1] + 1 or not etag): raise Hold()
    B = lambda value: len(value).to_bytes(4, 'big') + value
    installed = hashlib.sha256(b'HX-EV-CAPTURE-INSTALLED-1\0' + b'\x01' + B(record)).digest()
    receipt = (b'CAS:' + installed + B(predecessor[0])
               + predecessor[1].to_bytes(8, 'big', signed=True) + B(predecessor[2])
               + generation.to_bytes(8, 'big', signed=True) + B(etag))
    version = hashlib.sha256(b'HX-EV-ADDRESSED-VERSION-HASH-1\0' + b'\x01'
                             + B(record) + B(receipt)).digest()
    return installed, receipt, version

capture_predecessor = (hashlib.sha256(b'prior-version').digest(), 8, b'etag-8')
installed, cas_receipt, version_hash = capture_version_hash(
    b'pre-CAS-version', capture_predecessor, capture_predecessor, 9, b'etag-9')
assert installed in cas_receipt and version_hash not in cas_receipt
assert version_hash != capture_version_hash(
    b'changed-version', capture_predecessor, capture_predecessor, 9, b'etag-9')[2]
must_raise(Hold, lambda: capture_version_hash(b'pre-CAS-version', capture_predecessor,
    (hashlib.sha256(b'other-prior').digest(), 8, b'etag-8'), 9, b'etag-9'))
must_raise(Hold, lambda: capture_version_hash(
    b'pre-CAS-version', capture_predecessor, capture_predecessor, 10, b'etag-10'))
print('C05d pre-CAS record, post-CAS receipt and acyclic version hash passed')

class RetryExhausted:  # C08h: retryable max is visible, nonterminal, and gated.
    def __init__(self, first_response, maximum):
        if not isinstance(maximum, int) or not 1 <= maximum <= 64: raise Hold()  # Signed 1..64 member maximum.
        self.first_response = first_response; self.maximum = maximum
    def status(self, attempts, final_class, proof, recovery_action=False, old_fence=False):
        if not proof or attempts != self.maximum or final_class != 'Rejected01': raise Hold()
        if recovery_action and not old_fence: raise Hold()
        return ('EventsStored', 2, False, 'publication_retry_exhausted_hold', self.first_response)

exhausted = RetryExhausted(b'first-response', 2)
assert exhausted.status(2, 'Rejected01', True) == ('EventsStored', 2, False,
                                                  'publication_retry_exhausted_hold', b'first-response')
must_raise(Hold, lambda: exhausted.status(2, 'Rejected01', False))
must_raise(Hold, lambda: exhausted.status(2, 'Rejected01', True, recovery_action=True))
assert exhausted.status(2, 'Rejected01', True, recovery_action=True, old_fence=True)[1] == 2
assert RetryExhausted(b'first-response', 64).status(64, 'Rejected01', True)[3] == 'publication_retry_exhausted_hold'
for invalid_maximum in (0, 65):  # EC15-19: no hold is projected for zero attempts or an unsigned maximum.
    must_raise(Hold, lambda invalid_maximum=invalid_maximum: RetryExhausted(b'first-response', invalid_maximum))
must_hold_typed(lambda: RetryExhausted(b'first-response', '2'))  # The signed maximum is an integer.

def proposal_carrier_hash(proposal, carrier, purpose, issuer, signed_utc_in_interval, unrevoked):
    if (not proposal or not carrier or purpose != 29 or issuer != b'pinned-closure'
        or not signed_utc_in_interval or not unrevoked): raise Hold()
    return hashlib.sha256(b'HX-EV-TERMINAL-PROPOSAL-CARRIER-1\0' + b'\x01'
        + len(proposal).to_bytes(4, 'big') + proposal
        + len(carrier).to_bytes(4, 'big') + carrier).digest()

proposal_hash = proposal_carrier_hash(b'failed-head-proposal', b'purpose-29-carrier', 29,
                                     b'pinned-closure', True, True)
assert proposal_hash != proposal_carrier_hash(b'failed-head-proposal', b'changed-carrier', 29,
                                              b'pinned-closure', True, True)
must_raise(Hold, lambda: proposal_carrier_hash(b'failed-head-proposal', b'carrier', 21,
                                              b'pinned-closure', True, True))
must_raise(Hold, lambda: proposal_carrier_hash(b'failed-head-proposal', b'carrier', 29,
                                              b'pinned-closure', False, True))
print('C08h signed terminal proposal carrier and bounded exhausted retryable hold passed')

def rollout(v2_history, endpoint_v2, source_ok, scratch_ok):
    if v2_history and not endpoint_v2: raise Hold()
    if not source_ok or not scratch_ok: raise Hold()
    return True

assert rollout(True, True, True, True)
must_raise(Hold, lambda: rollout(True, False, True, True))
must_raise(Hold, lambda: rollout(False, True, False, True))
must_raise(Hold, lambda: rollout(False, True, True, False))
print('C09 rollback/source/budget admission passed')

def cancellation(preparation_started, save_started, commit_proven, receipt_proven,
                 no_commit_readback=False, preparation_readback=False):
    if receipt_proven and not commit_proven: raise Hold()
    if preparation_readback and not preparation_started: raise Hold()
    if no_commit_readback and commit_proven: raise Hold()
    if not preparation_started and (save_started or commit_proven or receipt_proven): raise Hold()
    if not preparation_started and not save_started: return 'cancelled-no-mutation'
    if save_started and not preparation_started: raise Hold()
    if preparation_started and not preparation_readback: raise Hold()
    if not save_started:
        if commit_proven or not no_commit_readback: raise Hold()
        return 'prepared-released-after-readback'
    if not commit_proven: raise Hold()
    return 'committed-pending' if not receipt_proven else 'committed-published'

assert cancellation(False, False, False, False) == 'cancelled-no-mutation'
must_raise(Hold, lambda: cancellation(False, False, True, False))
must_raise(Hold, lambda: cancellation(False, False, False, True))
must_raise(Hold, lambda: cancellation(False, False, True, True))
must_raise(Hold, lambda: cancellation(False, False, False, False, preparation_readback=True))
must_raise(Hold, lambda: cancellation(True, False, False, False))
must_raise(Hold, lambda: cancellation(True, False, False, False, no_commit_readback=True))
must_raise(Hold, lambda: cancellation(True, False, False, False, preparation_readback=True))
assert cancellation(True, False, False, False, no_commit_readback=True,
                    preparation_readback=True) == 'prepared-released-after-readback'
must_raise(Hold, lambda: cancellation(True, True, False, False, preparation_readback=True))
assert cancellation(True, True, True, False, preparation_readback=True) == 'committed-pending'
assert cancellation(True, True, True, True, preparation_readback=True) == 'committed-published'
must_raise(Hold, lambda: cancellation(True, True, True, False,
                                      no_commit_readback=True, preparation_readback=True))
print('C10 durable preparation/readback and cancellation commit truth passed')

# C11a: accepted body and full headers are predicted from immutable configuration before send.
class PrecommittedAcceptance:
    @staticmethod
    def signed_values(signed_six):
        if not isinstance(signed_six, dict) or set(signed_six) != set(ROUTING_HEADERS): raise Hold()
        return tuple(sorted(signed_six.items()))
    def __init__(self, request_body, request_headers, accepted_body, accepted_headers, decoded, attestation, signed_six):
        self.request = (request_body, tuple(request_headers))
        self.accepted = (accepted_body, tuple(accepted_headers))
        self.common = (decoded, attestation, self.signed_values(signed_six))
    def accept(self, request_body, request_headers, actual_body, actual_headers, decoded, attestation, signed_six):
        if ((request_body, tuple(request_headers)) != self.request
            or (actual_body, tuple(actual_headers)) != self.accepted
            or (decoded, attestation, self.signed_values(signed_six)) != self.common):
            raise Conflict()
        return self.request, self.accepted

precommitted = PrecommittedAcceptance(b'binary', ((b'Content-Type', BINARY_MEDIA),),
    b'structured', ((b'Content-Type', STRUCTURED_MEDIA),), b'body', b'attest', signed_headers)
assert precommitted.accept(b'binary', ((b'Content-Type', BINARY_MEDIA),),
    b'structured', ((b'Content-Type', STRUCTURED_MEDIA),),
    b'body', b'attest', signed_headers)[1][0] == b'structured'
must_raise(Conflict, lambda: precommitted.accept(b'changed-request', ((b'Content-Type', BINARY_MEDIA),),
    b'structured', ((b'Content-Type', STRUCTURED_MEDIA),), b'body', b'attest', signed_headers))
must_raise(Conflict, lambda: precommitted.accept(b'binary', ((b'Content-Type', BINARY_MEDIA),), b'structured',
    ((b'Content-Type', STRUCTURED_MEDIA), (b'X-Broker', b'added')), b'body', b'attest', signed_headers))
must_raise(Conflict, lambda: precommitted.accept(b'binary', ((b'Content-Type', BINARY_MEDIA),), b'structured',
    ((b'Content-Type', STRUCTURED_MEDIA),), b'changed', b'attest', signed_headers))
changed_signed_headers = dict(signed_headers); changed_signed_headers[b'hx-domain'] = b'changed-domain'
must_raise(Conflict, lambda: precommitted.accept(b'binary', ((b'Content-Type', BINARY_MEDIA),), b'structured',
    ((b'Content-Type', STRUCTURED_MEDIA),), b'body', b'attest', changed_signed_headers))

class FirstSendMembership:
    def __init__(self): self.outcomes = {}
    def decide(self, key, old_revision, new_revision, pinned_images, new_images, zero_send_proof):
        empty = (isinstance(zero_send_proof, tuple) and len(zero_send_proof) == 5
                 and zero_send_proof[0] == 'EmptyNamespace' and all(zero_send_proof[1:]))
        initial = (isinstance(zero_send_proof, tuple) and len(zero_send_proof) == 7
                   and zero_send_proof[0] == 'InitialRowOnly' and all(zero_send_proof[1:]))
        if not (empty or initial) or new_revision <= old_revision: raise Hold()
        disposition = 'ContinueSamePin' if pinned_images == new_images else 'FirstSendMembershipChangedHold'
        proof_values = tuple(value if isinstance(value, bytes) else str(value).encode('ascii')
                             for value in zero_send_proof)
        proof_bytes = b''.join(len(value).to_bytes(4, 'big') + value for value in proof_values)
        proof_hash = hashlib.sha256(b'HX-EV-FIRST-SEND-ZERO-PROOF-1\0\x01' + proof_bytes).digest()
        record = (old_revision, new_revision, pinned_images, new_images, proof_hash, zero_send_proof, disposition)
        if key in self.outcomes and self.outcomes[key] != record: raise Conflict()
        self.outcomes[key] = record
        return disposition

membership_outcome = FirstSendMembership()
pinned_images = (precommitted.request, precommitted.accepted)
assert membership_outcome.decide(b'message+scope+member+pin', 7, 8,
    pinned_images, pinned_images, ('EmptyNamespace', b'exact-zero-ledger', b'partition-manifest', True, True)) == 'ContinueSamePin'
assert FirstSendMembership().decide(b'installed-row-key', 7, 8, pinned_images, pinned_images,
    ('InitialRowOnly', b'row', b'purpose-23-head', b'row-head-CAS', b'zero-attempt-index',
     b'partition-manifest', True)) == 'ContinueSamePin'
must_raise(Hold, lambda: FirstSendMembership().decide(b'key', 7, 8,
    pinned_images, pinned_images, ('InitialRowOnly', b'row', b'purpose-23-head', b'',
                                   b'zero-attempt-index', b'partition-manifest', True)))
assert FirstSendMembership().decide(b'key', 7, 8, pinned_images,
    (precommitted.request, (b'changed', precommitted.accepted[1])),
    ('EmptyNamespace', b'exact-zero-ledger', b'partition-manifest', True, True)) == 'FirstSendMembershipChangedHold'
must_raise(Conflict, lambda: membership_outcome.decide(b'message+scope+member+pin', 7, 9,
    pinned_images, pinned_images, ('EmptyNamespace', b'exact-zero-ledger', b'partition-manifest', True, True)))
must_raise(Conflict, lambda: membership_outcome.decide(b'message+scope+member+pin', 7, 8,
    pinned_images, pinned_images, ('EmptyNamespace', b'changed-zero-ledger', b'partition-manifest', True, True)))
print('C11a precommitted request/accepted images and first-send membership outcome passed')

# C11b: authority proof generations are values at one canonical physical-object key.
def framed(value): return len(value).to_bytes(4, 'big') + value
def object_key(partition, authority, tag, object_id):
    if not partition or not authority or tag not in (0, 1) or not object_id: raise Hold()
    return hashlib.sha256(b'HX-EV-RETAINED-OBJECT-KEY-1\0' + b'\x01' +
        framed(partition) + framed(authority) + bytes((tag,)) + framed(object_id)).digest()

identity_attachment_prefix = b'HX-EV-CAPTURE-IDENTITY-ATTACHMENT-2\0\x02\x00\x09'
extension_prefix = b'HX-EV-RETAINED-OBJECT-EXTENSION-1\0' + b'\x01' + (15).to_bytes(2, 'big')
assert identity_attachment_prefix.endswith(b'\x02\x00\x09')
assert extension_prefix == b'HX-EV-RETAINED-OBJECT-EXTENSION-1\0\x01\x00\x0f'

class CanonicalObjectMap:
    def __init__(self): self.handles = {}; self.alias_owners = {}
    def resolve(self, partition, authority, tag, handle, canonical_id, alias, proof, carrier):
        resolved_key = object_key(partition, authority, tag, canonical_id)  # Validate before mutation.
        if not handle or not alias or not proof or not carrier: raise Hold()
        identity = (partition, authority, tag, canonical_id, carrier)
        scoped_handle = (partition, authority, tag, handle)
        scoped_alias = (partition, authority, tag, alias)
        owner = self.alias_owners.get(scoped_alias)
        if owner is not None and owner != scoped_handle: raise Conflict()
        current = self.handles.get(scoped_handle)
        if current is not None and current[:5] != identity: raise Conflict()
        aliases = {} if current is None else dict(current[5])
        if alias in aliases and aliases[alias] != proof: raise Conflict()
        aliases[alias] = proof
        if len(aliases) > 128: raise Hold()  # Tag 07 admits 1..128 aliases per handle.
        self.handles[scoped_handle] = identity + (aliases,)
        self.alias_owners[scoped_alias] = scoped_handle
        return resolved_key
    def refresh(self, partition, authority, tag, handle, alias, old_proof, new_proof, cas_receipt):
        refreshed_handle = (partition, authority, tag, handle)
        if not cas_receipt or refreshed_handle not in self.handles: raise Hold()
        current = self.handles[refreshed_handle]; aliases = dict(current[5])
        if aliases.get(alias) != old_proof: raise Hold()
        aliases[alias] = new_proof; self.handles[refreshed_handle] = current[:5] + (aliases,)

mapping = CanonicalObjectMap()
key_a = mapping.resolve(b'partition', b'ad31', 0, b'native-handle-1', b'object-1',
    b'item-index-a', b'proof-1', b'bytes')
assert key_a == object_key(b'partition', b'ad31', 0, b'object-1')
assert key_a == mapping.resolve(b'partition', b'ad31', 0, b'native-handle-1', b'object-1',
    b'item-index-b', b'proof-b', b'bytes')
must_raise(Conflict, lambda: mapping.resolve(b'partition', b'ad31', 0, b'native-handle-1',
    b'object-2', b'alias-c', b'proof-c', b'bytes'))
other_scope_key = mapping.resolve(b'other-partition', b'ad31', 0, b'native-handle-1', b'object-2',
    b'item-index-a', b'other-proof', b'other-bytes')
assert other_scope_key != key_a  # Equal provider handle text is legal in a different authenticated scope.
must_raise(Conflict, lambda: mapping.resolve(b'partition', b'ad31', 0, b'native-handle-2',
    b'object-2', b'item-index-a', b'fork-proof', b'bytes'))
before_invalid_map = (dict(mapping.handles), dict(mapping.alias_owners))
must_raise(Hold, lambda: mapping.resolve(b'', b'ad31', 0, b'native-handle-x',
    b'object-x', b'alias-x', b'proof-x', b'bytes'))
assert (mapping.handles, mapping.alias_owners) == before_invalid_map
alias_map = CanonicalObjectMap()  # EC15-20: at most 128 aliases per scoped handle.
for alias_number in range(128):
    alias_map.resolve(b'partition', b'ad31', 0, b'handle', b'object', b'alias-%d' % alias_number, b'proof', b'bytes')
assert len(alias_map.handles[(b'partition', b'ad31', 0, b'handle')][5]) == 128
must_raise(Hold, lambda: alias_map.resolve(b'partition', b'ad31', 0, b'handle', b'object',
                                           b'alias-128', b'proof', b'bytes'))
assert len(alias_map.handles[(b'partition', b'ad31', 0, b'handle')][5]) == 128
class CanonicalFence:
    def __init__(self): self.heads = {}; self.initial_proofs = {}
    def initialize(self, key, initial_kind, anchor, proof, carrier, cas_receipt=True):
        if (initial_kind not in ('AddressedInitial', 'PhysicalInitial') or not anchor
            or not proof or not carrier or not cas_receipt): raise Hold()
        candidate = (initial_kind, anchor, carrier)
        if key in self.heads:
            if self.heads[key][:3] != candidate or self.initial_proofs[key] != proof: raise Conflict()
            return  # Identical lost-acknowledgement replay; a new proof generation needs add_proof.
        self.heads[key] = candidate + ({proof}, set(), {}, {})
        self.initial_proofs[key] = proof
    def attach(self, key, proof, duty, identity_source, capture_scope=None,
               retention_opening=None, cas_receipt=True):
        old = self.heads.get(key)
        if (old is None or proof not in old[3] or not cas_receipt or not identity_source
            or duty[0] not in ('Addressed', 'Unidentified')): raise Hold()
        if duty[0] == 'Unidentified' and (not capture_scope or not retention_opening): raise Hold()
        if duty[0] == 'Addressed' and (capture_scope is not None or retention_opening is not None): raise Hold()
        duties = set(old[4]); attachments = dict(old[5]); forwards = dict(old[6])
        attachment = (identity_source, capture_scope, retention_opening, old[1])
        if duty in attachments and attachments[duty] != attachment: raise Conflict()
        if duty in attachments and duty not in old[4]: raise Hold()  # A closed duty needs a new duty and opening source.
        duties.add(duty); attachments[duty] = attachment
        self.heads[key] = old[:4] + (frozenset(duties), attachments, forwards)
    def forward(self, key, duty, target_kind, target_hash, purpose18=None, cas_receipt=True):
        old = self.heads.get(key)
        if (old is None or duty not in old[5] or target_kind not in ('CaptureLink', 'PhysicalReceipt')
            or not target_hash or not cas_receipt): raise Hold()
        if (duty[0] == 'Addressed') != (target_kind == 'CaptureLink'): raise Conflict()
        if target_kind == 'PhysicalReceipt' and not purpose18: raise Hold()
        if target_kind == 'CaptureLink' and purpose18 is not None: raise Hold()
        forwards = dict(old[6]); candidate = (target_kind, target_hash, purpose18)
        if duty in forwards and forwards[duty] != candidate: raise Conflict()
        forwards[duty] = candidate
        self.heads[key] = old[:6] + (forwards,)
    def close(self, key, duty, closure):
        old = self.heads.get(key)
        if not closure or old is None or duty not in old[4] or duty not in old[6]: raise Hold()
        duties = set(old[4]); duties.remove(duty)
        self.heads[key] = old[:4] + (frozenset(duties), old[5], old[6])
    def add_proof(self, key, prior_proof, new_proof, carrier, cas_receipt):
        old = self.heads.get(key)
        if (not cas_receipt or old is None or prior_proof not in old[3]
            or not new_proof or old[2] != carrier): raise Hold()
        self.heads[key] = old[:3] + (set(old[3]) | {new_proof},) + old[4:]

fence = CanonicalFence()
fence.initialize(key_a, 'AddressedInitial', b'\x00addressed-anchor', b'proof-1', b'bytes')
fence.initialize(key_a, 'AddressedInitial', b'\x00addressed-anchor', b'proof-1', b'bytes')  # Identical replay.
must_raise(Conflict, lambda: fence.initialize(key_a, 'AddressedInitial', b'\x00addressed-anchor',
                                              b'proof-other', b'bytes'))  # EC15-21: no silent re-initialize.
must_raise(Conflict, lambda: fence.initialize(key_a, 'AddressedInitial', b'\x00other-anchor',
                                              b'proof-1', b'bytes'))  # Same proof, changed anchor.
assert fence.heads[key_a][3] == {b'proof-1'}
fence.attach(key_a, b'proof-1', ('Addressed', 'handoff-a'), b'handoff-a')
fence.attach(key_a, b'proof-1', ('Addressed', 'handoff-b'), b'handoff-b')
fence.attach(key_a, b'proof-1', ('Unidentified', 'physical-delivery-c'),
             b'purpose-16-c', b'capture-scope-c', b'retention-opening-c')
fence.forward(key_a, ('Addressed', 'handoff-a'), 'CaptureLink', b'capture-link-a')
fence.forward(key_a, ('Addressed', 'handoff-b'), 'CaptureLink', b'capture-link-b')
fence.forward(key_a, ('Unidentified', 'physical-delivery-c'), 'PhysicalReceipt',
              b'physical-receipt-c', b'purpose-18-c')
assert len(fence.heads) == 1 and len(fence.heads[key_a][4]) == 3
fence.close(key_a, ('Addressed', 'handoff-a'), True)
must_raise(Hold, lambda: fence.attach(key_a, b'proof-1', ('Addressed', 'handoff-a'), b'handoff-a'))  # EC15-22.
assert ('Addressed', 'handoff-a') not in fence.heads[key_a][4]
fence.attach(key_a, b'proof-1', ('Addressed', 'handoff-b'), b'handoff-b')  # Open duty replay is idempotent.
assert ('Addressed', 'handoff-b') in fence.heads[key_a][4]
assert ('Unidentified', 'physical-delivery-c') in fence.heads[key_a][4]
assert fence.heads[key_a][5][('Unidentified', 'physical-delivery-c')][:3] == (
    b'purpose-16-c', b'capture-scope-c', b'retention-opening-c')
must_raise(Conflict, lambda: fence.attach(key_a, b'proof-1',
    ('Unidentified', 'physical-delivery-c'), b'purpose-16-changed', b'capture-scope-c', b'retention-opening-c'))
must_raise(Hold, lambda: fence.attach(key_a, b'proof-1',
    ('Unidentified', 'physical-delivery-d'), b'purpose-16-d'))
must_raise(Hold, lambda: fence.add_proof(key_a, b'proof-1', b'proof-2', b'bytes', False))
mapping.refresh(b'partition', b'ad31', 0, b'native-handle-1', b'item-index-a',
                b'proof-1', b'proof-2', True)
fence.add_proof(key_a, b'proof-1', b'proof-2', b'bytes', True)
fence.add_proof(key_a, b'proof-2', b'proof-b', b'bytes', True)
assert len(fence.heads) == 1 and fence.heads[key_a][3] == {b'proof-1', b'proof-2', b'proof-b'}
fence.attach(key_a, b'proof-b', ('Addressed', 'handoff-d'), b'handoff-d')
fence.forward(key_a, ('Addressed', 'handoff-d'), 'CaptureLink', b'capture-link-d')
must_raise(Hold, lambda: mapping.refresh(b'partition', b'ad31', 0, b'native-handle-1',
    b'item-index-a', b'proof-1', b'proof-3', True))
must_hold_typed(lambda: mapping.refresh(b'partition', b'ad31', 0, b'unknown-handle',
    b'item-index-a', b'proof-2', b'proof-4', True))
physical_first = CanonicalFence()
physical_first.initialize(key_a, 'PhysicalInitial', b'\x01physical-anchor', b'proof-2', b'bytes')
physical_first.attach(key_a, b'proof-2', ('Unidentified', 'physical-first'), b'purpose-16-first',
                      b'capture-scope-first', b'retention-opening-first')
physical_first.attach(key_a, b'proof-2', ('Addressed', 'handoff-after-physical'), b'handoff-after-physical')
must_raise(Hold, lambda: physical_first.forward(
    key_a, ('Unidentified', 'physical-first'), 'PhysicalReceipt', b'physical-receipt-first'))
physical_first.forward(key_a, ('Unidentified', 'physical-first'), 'PhysicalReceipt',
                       b'physical-receipt-first', b'purpose-18-first')
physical_first.forward(key_a, ('Addressed', 'handoff-after-physical'), 'CaptureLink', b'link-after-physical')
assert physical_first.heads[key_a][0] == 'PhysicalInitial'
print('C11b bounded aliases, replay-safe initialize, closed-duty guard, both cross-kind anchors and forward records passed')

# C11c: the postcommit effect hash authenticates immutable record and provider proof.
def effect_key(tenant, domain, aggregate_type, aggregate_id, message_id, delivery_digest,
               physical_subscription, route):
    values = (tenant, domain, aggregate_type, aggregate_id, message_id, physical_subscription, route)
    if any(not value for value in values): raise Hold()
    if len(delivery_digest) != 32: raise Hold()
    key = (b'HX-EV-EFFECT-KEY-2\0' + b'\x02\x00\x08' +
        b'\x01' + framed(tenant) + b'\x02' + framed(domain) +
        b'\x03' + framed(aggregate_type) + b'\x04' + framed(aggregate_id) +
        b'\x05' + framed(message_id) + b'\x06' + delivery_digest +
        b'\x07' + framed(physical_subscription) + b'\x08' + framed(route))
    return hashlib.sha256(b'HX-EV-EFFECT-KEY-HASH-2\0' + b'\x01' + framed(key)).digest()

delivery_digest = hashlib.sha256(b'delivery').digest()
effect_a = effect_key(b'tenant', b'domain', b'aggregate-type', b'aggregate-id', b'message',
    delivery_digest, b'subscription-a', b'route-1')
assert effect_a == effect_key(b'tenant', b'domain', b'aggregate-type', b'aggregate-id', b'message',
    delivery_digest, b'subscription-a', b'route-1')
assert effect_a != effect_key(b'tenant', b'domain', b'aggregate-type', b'aggregate-id', b'message',
    delivery_digest, b'subscription-b', b'route-1')
def effect_readback_bytes(provider, authority, mode, operation, transaction, effect_key_bytes,
                          record_key, result_key, decision_key, record_hash, result_hash,
                          decision_hash, expected_generation, expected_etag, resulting_generation,
                          resulting_etag, commit_hash, utc):
    if mode not in (b'AtomicStore', b'ProviderIdempotency') or not 1 <= len(effect_key_bytes) <= 12 * 1024:
        raise Hold()
    if (expected_generation is None) != (expected_etag is None): raise Hold()
    optional_n = b'\x00' if expected_generation is None else b'\x02' + f_n(expected_generation)
    optional_u = b'\x00' if expected_etag is None else b'\x02' + f_u(expected_etag)
    values = (
        f_u(provider), f_u(authority), f_u(mode), f_u(operation), f_u(transaction), framed(effect_key_bytes),
        f_u(record_key), f_u(result_key), f_u(decision_key), f_b32(record_hash), f_b32(result_hash),
        f_b32(decision_hash), optional_n, optional_u, f_n(resulting_generation), f_u(resulting_etag),
        f_b32(commit_hash), utc)
    if not isinstance(utc, bytes) or len(utc) != 8: raise Hold()
    receipt = b'HX-EV-EFFECT-READBACK-1\0\x01\x00\x12' + b''.join(
        bytes((tag,)) + value for tag, value in enumerate(values, 1))
    if len(receipt) > 16 * 1024: raise Hold()
    return receipt

EFFECT_COMMIT_PREFIX = b'HX-EV-EFFECT-COMMIT-1\0\x01\x00\x09'
def effect_commit_bytes(record_hash, operation, route_key_hash, transaction, version, etag,
                        result_digest, authority, utc):
    if not isinstance(utc, bytes) or len(utc) != 8: raise Hold()  # Commit tag 09 is Q.
    values = (f_b32(record_hash), f_u(operation), f_b32(route_key_hash), f_u(transaction), f_n(version),
              f_u(etag), f_b32(result_digest), f_u(authority), utc)
    return EFFECT_COMMIT_PREFIX + b''.join(bytes((tag,)) + value for tag, value in enumerate(values, 1))

effect_record = b'exact-effect-record'
effect_result = b'exact-effect-result'
effect_decision = b'exact-completed-decision'
effect_utc = (7).to_bytes(8, 'big', signed=True)
provider_commit = effect_commit_bytes(hashlib.sha256(effect_record).digest(), b'operation',
    hashlib.sha256(b'decision-key').digest(), b'transaction', 7, b'etag-7',
    hashlib.sha256(effect_result).digest(), b'authority', effect_utc)
def readback_for(effect_key_bytes=b'eight-field-effect-key', transaction=b'transaction', generation=7,
                 etag=b'etag-7', commit=provider_commit):
    return effect_readback_bytes(b'provider', b'authority', b'AtomicStore', b'operation',
        transaction, effect_key_bytes, b'record-key', b'result-key', b'decision-key',
        hashlib.sha256(effect_record).digest(), hashlib.sha256(effect_result).digest(),
        hashlib.sha256(effect_decision).digest(), None, None, generation, etag,
        hashlib.sha256(commit).digest(), effect_utc)
effect_readback = readback_for()
def c3_fields(record, prefix, kinds):
    if not record.startswith(prefix): raise Hold()
    cursor = len(prefix); values = {}
    for tag, kind in enumerate(kinds, 1):
        if cursor >= len(record) or record[cursor] != tag: raise Hold()
        cursor += 1
        if kind in ('U', 'B'):
            if cursor + 4 > len(record): raise Hold()
            size = int.from_bytes(record[cursor:cursor + 4], 'big'); cursor += 4
            if size < 1 or cursor + size > len(record): raise Hold()
            values[tag] = record[cursor:cursor + size]; cursor += size
        elif kind in ('B32', 'N', 'Q'):
            size = 32 if kind == 'B32' else 8
            if cursor + size > len(record): raise Hold()
            values[tag] = record[cursor:cursor + size]; cursor += size
        else:
            if cursor >= len(record) or record[cursor] not in (0, 2): raise Hold()
            discriminator = record[cursor]; cursor += 1
            if discriminator == 0: values[tag] = None
            elif kind == 'ON':
                if cursor + 8 > len(record): raise Hold()
                values[tag] = record[cursor:cursor + 8]; cursor += 8
            else:
                if cursor + 4 > len(record): raise Hold()
                size = int.from_bytes(record[cursor:cursor + 4], 'big'); cursor += 4
                if size < 1 or cursor + size > len(record): raise Hold()
                values[tag] = record[cursor:cursor + size]; cursor += size
    if cursor != len(record): raise Hold()
    return values
def effect_readback_fields(record):
    return c3_fields(record, b'HX-EV-EFFECT-READBACK-1\0\x01\x00\x12',
        ('U', 'U', 'U', 'U', 'U', 'B', 'U', 'U', 'U', 'B32', 'B32', 'B32', 'ON', 'OU', 'N', 'U', 'B32', 'Q'))
def effect_commit_fields(record):
    return c3_fields(record, EFFECT_COMMIT_PREFIX, ('B32', 'U', 'B32', 'U', 'N', 'U', 'B32', 'U', 'Q'))
def effect_hash(record, result, decision, provider_commit, provider_readback,
                readback_auth, expected_authority, expected_key):
    if not all((record, result, decision, provider_commit, provider_readback,
                readback_auth, expected_authority, expected_key)): raise Hold()
    fields = effect_readback_fields(provider_readback)
    commit = effect_commit_fields(provider_commit)
    resulting_generation = int.from_bytes(fields[15], 'big', signed=True)
    if (fields[2] != expected_authority or fields[3] not in (b'AtomicStore', b'ProviderIdempotency')
        or fields[10] != hashlib.sha256(record).digest()
        or fields[11] != hashlib.sha256(result).digest()
        or fields[12] != hashlib.sha256(decision).digest()
        or (fields[13] is None) != (fields[14] is None)
        or resulting_generation < 1 or fields[17] != hashlib.sha256(provider_commit).digest()): raise Hold()
    if fields[6] != expected_key: raise Hold()  # Readback tag 06 is this route's exact eight-field key.
    if (commit[1] != fields[10]
        or (fields[4], fields[5], fields[11], fields[15], fields[16]) != (commit[2], commit[4], commit[7], commit[5], commit[6])):
        raise Hold()  # Readback operation/transaction/result/version/ETag name this exact commit.
    return hashlib.sha256(b'HX-EV-EFFECT-RECEIPT-HASH-3\0' + b'\x01' +
        framed(record) + framed(provider_commit) + framed(provider_readback) + framed(readback_auth)).digest()
effect_args = (effect_record, effect_result, effect_decision, provider_commit)
effect_h = effect_hash(*effect_args, effect_readback, b'provider-readback-auth', b'authority', b'eight-field-effect-key')
must_raise(Hold, lambda: effect_hash(b'changed-effect', effect_result, effect_decision, provider_commit,
                                    effect_readback, b'provider-readback-auth', b'authority', b'eight-field-effect-key'))
must_raise(Hold, lambda: effect_hash(effect_record, effect_result, effect_decision, b'changed-commit',
                                    effect_readback, b'provider-readback-auth', b'authority', b'eight-field-effect-key'))
changed_readback = effect_readback_bytes(b'provider', b'authority', b'AtomicStore', b'operation',
    b'transaction', b'eight-field-effect-key', b'record-key', b'result-key', b'decision-key',
    hashlib.sha256(effect_record).digest(), hashlib.sha256(effect_result).digest(),
    hashlib.sha256(b'changed-decision').digest(), None, None, 7, b'etag-7',
    hashlib.sha256(provider_commit).digest(), effect_utc)
must_raise(Hold, lambda: effect_hash(*effect_args, changed_readback, b'provider-readback-auth',
                                    b'authority', b'eight-field-effect-key'))
must_raise(Hold, lambda: effect_hash(*effect_args, effect_readback, b'provider-readback-auth',
                                    b'wrong-authority', b'eight-field-effect-key'))
must_raise(Hold, lambda: effect_hash(*effect_args, effect_readback + b'trailing', b'provider-readback-auth',
                                    b'authority', b'eight-field-effect-key'))
must_raise(Hold, lambda: effect_hash(*effect_args, effect_readback, b'', b'authority', b'eight-field-effect-key'))
must_raise(Hold, lambda: effect_readback_bytes(b'provider', b'authority', b'AtomicStore', b'operation',
    b'transaction', b'eight-field-effect-key', b'record-key', b'result-key', b'decision-key',
    hashlib.sha256(effect_record).digest(), hashlib.sha256(effect_result).digest(),
    hashlib.sha256(effect_decision).digest(), 1, None, 7, b'etag-7',
    hashlib.sha256(provider_commit).digest(), effect_utc))
# EC15-23: a cross-route or stale readback that names the same commit hash still fails its field binding.
must_raise(Hold, lambda: effect_hash(*effect_args, readback_for(effect_key_bytes=b'other-route-effect-key'),
                                    b'provider-readback-auth', b'authority', b'eight-field-effect-key'))
must_raise(Hold, lambda: effect_hash(*effect_args, effect_readback, b'provider-readback-auth',
                                    b'authority', b'other-route-effect-key'))
for stale in ({'generation': 6}, {'etag': b'etag-6'}, {'transaction': b'other-transaction'}):
    must_raise(Hold, lambda stale=stale: effect_hash(*effect_args, readback_for(**stale),
                                                    b'provider-readback-auth', b'authority', b'eight-field-effect-key'))
stale_commit = effect_commit_bytes(hashlib.sha256(effect_record).digest(), b'operation',
    hashlib.sha256(b'decision-key').digest(), b'transaction', 6, b'etag-6',
    hashlib.sha256(effect_result).digest(), b'authority', effect_utc)
must_raise(Hold, lambda: effect_commit_bytes(hashlib.sha256(effect_record).digest(), b'operation',
    hashlib.sha256(b'decision-key').digest(), b'transaction', 7, b'etag-7',
    hashlib.sha256(effect_result).digest(), b'authority', b'short'))
must_raise(Hold, lambda: effect_commit_bytes(hashlib.sha256(effect_record).digest(), b'operation',
    hashlib.sha256(b'decision-key').digest(), b'transaction', 7, b'etag-7',
    hashlib.sha256(effect_result).digest(), b'authority', bytearray(8)))  # Tag 09 Q is immutable bytes.
foreign_record_commit = effect_commit_bytes(hashlib.sha256(b'other-record').digest(), b'operation',
    hashlib.sha256(b'decision-key').digest(), b'transaction', 7, b'etag-7',
    hashlib.sha256(effect_result).digest(), b'authority', effect_utc)
must_raise(Hold, lambda: effect_hash(effect_record, effect_result, effect_decision, foreign_record_commit,
                                    readback_for(commit=foreign_record_commit), b'provider-readback-auth',
                                    b'authority', b'eight-field-effect-key'))
must_raise(Hold, lambda: effect_hash(effect_record, effect_result, effect_decision, stale_commit,
                                    readback_for(commit=stale_commit), b'provider-readback-auth',
                                    b'authority', b'eight-field-effect-key'))
def route_key(tenant, handoff_key_text, route):
    return hashlib.sha256(b'HX-EV-ROUTE-DECISION-KEY-1\0' + b'\x01' +
        framed(tenant) + framed(handoff_key_text) + framed(route)).digest()
assert route_key(b'tenant', b'handoff:abc', b'route') == route_key(b'tenant', b'handoff:abc', b'route')
assert route_key(b'tenant', b'handoff:abc', b'route') != route_key(b'tenant', b'abc', b'route')
print('C11c subscription-scoped effect key, commit-bound provider readback and framed route key passed')

# C11d: physical filter identity consumes the C2 Accepted result and immutable log entry.
def historical_accepted_obligation(accepted_claim, carrier, acceptance_index, index_receipt):
    if not all((accepted_claim, carrier, acceptance_index, index_receipt)): raise Hold()
    return hashlib.sha256(b'HX-EV-HISTORICAL-ACCEPTED-OBLIGATION-1\0' + b'\x01' +
        framed(accepted_claim) + framed(carrier) + framed(acceptance_index) + framed(index_receipt)).digest()

def accepted_log_claim_carrier_hash(log_claim, log_carrier):
    if not log_claim or not log_carrier: raise Hold()
    return hashlib.sha256(b'HX-EV-ACCEPTED-DELIVERY-LOG-CLAIM-2\0\x01' +
        framed(log_claim) + framed(log_carrier)).digest()

def accepted_index_bytes(scope, obligation, log_id, log_generation, log_pair_hash,
                         operation_hash, authority):
    if len(scope) != 7 or log_generation < 1: raise Hold()
    values = (f_b32(obligation), *(f_u(value) for value in scope), f_u(log_id),
              f_n(log_generation), f_b32(log_pair_hash), f_b32(operation_hash), f_u(authority))
    return b'HX-EV-ACCEPTED-DELIVERY-INDEX-1\0\x01\x00\x0d' + b''.join(
        bytes((tag,)) + value for tag, value in enumerate(values, 1))

def accepted_bundle_receipt(reverse_key, log_key, operation_hash, index_claim, index_carrier,
                            log_claim, log_carrier, reverse_generation, reverse_etag,
                            log_record_generation, log_etag, authority, utc):
    if (min(reverse_generation, log_record_generation) < 1 or len(utc) != 8
        or not all((index_claim, index_carrier, log_claim, log_carrier))): raise Hold()
    index_pair = hashlib.sha256(b'HX-EV-ACCEPTED-DELIVERY-INDEX-CLAIM-1\0\x01' +
        framed(index_claim) + framed(index_carrier)).digest()
    log_pair = accepted_log_claim_carrier_hash(log_claim, log_carrier)
    values = (f_u(reverse_key), f_u(log_key), f_u(operation_hash.hex().encode('ascii')),
              index_pair, log_pair, f_u(b'Absent/Absent'), f_n(reverse_generation),
              f_u(reverse_etag), f_n(log_record_generation), f_u(log_etag), f_u(authority), utc)
    return b'HX-EV-ACCEPTED-DELIVERY-BUNDLE-CAS-1\0\x01\x00\x0c' + b''.join(
        bytes((tag,)) + value for tag, value in enumerate(values, 1))

class AcceptedDeliveryIndex:
    def __init__(self): self.rows = {}; self.logs = {}
    def create(self, scope, intent, obligation, log_id, log_generation, accepted_revision, accepted_image,
               acceptance_hash, log_carrier, index_carrier, reverse_generation, reverse_etag,
               log_record_generation, log_etag, authority, utc):
        if len(scope) != 7 or any(not value for value in scope) or len(obligation) != 32: raise Hold()
        reverse_key = accepted_index_key(scope, intent, obligation)
        log_key = accepted_log_key(scope, intent, log_id)
        log_claim = accepted_log_bytes(scope, intent, log_id, accepted_revision, log_generation,
            obligation, accepted_image, acceptance_hash)
        log_pair = accepted_log_claim_carrier_hash(log_claim, log_carrier)
        operation_hash = accepted_bundle_operation(reverse_key, log_key, obligation, log_pair)
        index_claim = accepted_index_bytes(scope, obligation, log_id, log_generation,
            log_pair, operation_hash, authority)
        bundle_receipt = accepted_bundle_receipt(reverse_key, log_key, operation_hash,
            index_claim, index_carrier, log_claim, log_carrier, reverse_generation, reverse_etag,
            log_record_generation, log_etag, authority, utc)
        key = hashlib.sha256(reverse_key).digest()
        candidate = (obligation, scope, log_id, log_generation, log_claim, log_carrier,
                     index_claim, index_carrier, bundle_receipt, operation_hash)
        if key in self.rows and self.rows[key] != candidate: raise Conflict()
        if log_key in self.logs and self.logs[log_key] != key: raise Conflict()  # Either key conflicts.
        self.rows[key] = candidate
        self.logs[log_key] = key
        return key, candidate

def filter_operation(accepted_claim, carrier, acceptance_index, index_receipt,
                     reverse_record, handoff_key):
    if not all((accepted_claim, carrier, acceptance_index, index_receipt, reverse_record,
                handoff_key)): raise Hold()
    obligation = historical_accepted_obligation(accepted_claim, carrier, acceptance_index, index_receipt)
    if reverse_record[0] != obligation: raise Conflict()
    _, _, _, _, log_claim, log_carrier, index_claim, index_carrier, bundle_receipt, _ = reverse_record
    source = hashlib.sha256(b'HX-EV-PHYSICAL-FILTER-ACCEPTED-2\0' + b'\x01' +
        framed(accepted_claim) + framed(carrier) + framed(acceptance_index) + framed(index_receipt) +
        framed(index_claim) + framed(index_carrier) + framed(log_claim) + framed(log_carrier) +
        framed(bundle_receipt)).digest()
    return hashlib.sha256(b'HX-EV-PHYSICAL-FILTER-OP-2\0' + b'\x01' +
        source + framed(handoff_key)).hexdigest()
accepted_claim = b'C2-Accepted'; accepted_carrier = b'purpose-21'
acceptance_index = b'acceptance-index'; index_receipt = b'acceptance-index-CAS'
obligation = historical_accepted_obligation(
    accepted_claim, accepted_carrier, acceptance_index, index_receipt)
assert obligation.hex() == '4ddfaecba4bc5963f96d74a7761f1f9109de3d3ae206db6fe8ac8ed739d56007'
delivery_scope = (b'tenant', b'domain', b'pubsub', b'orders', fixture_destination, b'subscription', b'partition')
delivery_index = AcceptedDeliveryIndex()
delivery_args = (delivery_scope, accepted_intent, obligation, b'log-id-7', 3, 7, hashlib.sha256(b'accepted-image').digest(),
    hashlib.sha256(b'acceptance-index').digest(), b'purpose-28-log', b'purpose-28-index',
    1, b'index-etag-1', 1, b'log-etag-1', b'delivery-authority', (7).to_bytes(8, 'big', signed=True))
_, reverse_record = delivery_index.create(*delivery_args)
assert delivery_index.create(*delivery_args)[1] == reverse_record
must_raise(Conflict, lambda: delivery_index.create(delivery_scope, accepted_intent, obligation, b'log-id-8', 3, 7,
    hashlib.sha256(b'accepted-image').digest(), hashlib.sha256(b'acceptance-index').digest(),
    b'purpose-28-log-8', b'purpose-28-index', 1, b'index-etag-1', 1, b'log-etag-1',
    b'delivery-authority', (7).to_bytes(8, 'big', signed=True)))
filter_id = filter_operation(accepted_claim, accepted_carrier, acceptance_index, index_receipt,
    reverse_record, b'handoff:7')
assert filter_id == filter_operation(accepted_claim, accepted_carrier, acceptance_index, index_receipt,
    reverse_record, b'handoff:7')
must_raise(Conflict, lambda: filter_operation(accepted_claim, accepted_carrier,
    b'changed-index', index_receipt, reverse_record, b'handoff:7'))
must_raise(Hold, lambda: filter_operation(b'', accepted_carrier, acceptance_index, index_receipt,
    reverse_record, b'handoff:7'))
must_raise(Hold, lambda: delivery_index.create(delivery_scope, accepted_intent, obligation, b'log-id-negative', -1, 7,
    hashlib.sha256(b'accepted-image').digest(), hashlib.sha256(b'acceptance-index').digest(),
    b'purpose-28-log', b'purpose-28-index', 1, b'index-etag-1', 1, b'log-etag-1',
    b'delivery-authority', (7).to_bytes(8, 'big', signed=True)))
other_obligation = historical_accepted_obligation(b'C2-Accepted-other', accepted_carrier, b'acceptance-index-other',
                                                  index_receipt)  # EC15-24: one log key has one obligation.
must_raise(Conflict, lambda: delivery_index.create(delivery_scope, accepted_intent, other_obligation, *delivery_args[3:]))
assert delivery_index.create(delivery_scope, accepted_intent, other_obligation, b'log-id-9', *delivery_args[4:])[1][2] == b'log-id-9'
print('C11d exact Accepted log/index bundle, both-key conflict and physical-filter identity passed')

# C11e: the first unsigned proposal and carrier are one branch-scoped CAS outcome.
class TerminalProposalStore:
    def __init__(self): self.reservations = {}; self.proposals = {}
    def reserve(self, tenant, scope, head, unsigned):
        branch = hashlib.sha256(b'HX-EV-TERMINAL-BRANCH-1\0' + b'\x01' +
            framed(tenant) + f_b32(scope) + f_b32(head)).digest()
        reservation = (tenant, scope, head, unsigned)
        if branch in self.reservations and self.reservations[branch] != reservation: raise Conflict()
        self.reservations[branch] = reservation
        return branch
    def create(self, branch, carrier, expected=None):
        if branch not in self.reservations: raise Hold()
        tenant, scope, head, unsigned = self.reservations[branch]
        if expected is not None and expected != (tenant, scope, head): raise Hold()
        uh = hashlib.sha256(b'HX-EV-TERMINAL-PROPOSAL-UNSIGNED-1\0' + b'\x01' + framed(unsigned)).digest()
        key = hashlib.sha256(b'HX-EV-TERMINAL-PROPOSAL-KEY-1\0' + b'\x01' +
            framed(tenant) + scope + head + uh).digest()
        if key in self.proposals and self.proposals[key] != (unsigned, carrier): raise Conflict()
        self.proposals[key] = (unsigned, carrier)
        return key, self.proposals[key]
proposal_store = TerminalProposalStore()
scope32 = hashlib.sha256(b'scope').digest(); head32 = hashlib.sha256(b'failed-head').digest()
branch = proposal_store.reserve(b'tenant', scope32, head32, b'proposal@UTC-1')
proposal_key, retained = proposal_store.create(branch, b'carrier-1',
    (b'tenant', scope32, head32))
assert proposal_store.create(branch, b'carrier-1') == (proposal_key, retained)
must_raise(Conflict, lambda: proposal_store.create(branch, b'carrier-2'))
must_raise(Hold, lambda: proposal_store.create(branch, b'carrier-1',
    (b'tenant', hashlib.sha256(b'other-scope').digest(), head32)))
must_raise(Conflict, lambda: proposal_store.reserve(b'tenant', scope32, head32, b'proposal@UTC-2'))
must_raise(Hold, lambda: proposal_store.reserve(b'tenant', b'scope', head32, b'proposal@UTC-3'))  # EC15-25.
must_raise(Hold, lambda: proposal_store.reserve(b'tenant', scope32, head32[:31], b'proposal@UTC-3'))
other_tenant_branch = proposal_store.reserve(b'other-tenant', scope32, head32, b'proposal@UTC-1')
other_key, _ = proposal_store.create(other_tenant_branch, b'carrier-1')
assert other_tenant_branch != branch and other_key != proposal_key
must_raise(Hold, lambda: proposal_store.create(b'missing-branch', b'carrier'))
print('C11e reservation-derived tenant/scope/head, first carrier and UTC retry passed')

# C11f: signed drain predecessor includes carrier and atomic CAS receipt; result ETag is allocated first.
DRAIN_HEAD_PREFIX = b'HX-EV-COORDINATOR-DRAIN-HEAD-1\0\x01\x00\x0a'
DRAIN_CAS_PREFIX = b'HX-EV-COORDINATOR-DRAIN-CAS-1\0\x01\x00\x08'
def tagged(tag, value): return bytes((tag,)) + value
def u_value(value): return framed(value)
def n_value(value): return value.to_bytes(8, 'big', signed=True)
def optional_value(value, encoder): return b'\x00' if value is None else b'\x02' + encoder(value)
def drain_head_bytes(tenant, scope, operation, count, latest, generation, etag, predecessor, utc, issuer):
    if len(scope) != 32 or len(predecessor) != 32 or len(utc) != 8: raise Hold()
    return (DRAIN_HEAD_PREFIX + tagged(1, u_value(tenant)) + tagged(2, scope) +
        tagged(3, u_value(operation)) + tagged(4, optional_value(count, n_value)) +
        tagged(5, optional_value(latest, lambda value: value)) + tagged(6, n_value(generation)) +
        tagged(7, u_value(etag)) + tagged(8, predecessor) + tagged(9, utc) + tagged(10, u_value(issuer)))
def drain_cas_bytes(installed, expected_generation, expected_etag, resulting_generation,
                    resulting_etag, predecessor, authority, utc):
    return (DRAIN_CAS_PREFIX + tagged(1, installed) + tagged(2, n_value(expected_generation)) +
        tagged(3, optional_value(expected_etag, u_value)) + tagged(4, n_value(resulting_generation)) +
        tagged(5, u_value(resulting_etag)) + tagged(6, predecessor) +
        tagged(7, u_value(authority)) + tagged(8, utc))
def decode_fields(record, prefix, kinds):
    if not record.startswith(prefix): raise Hold()
    cursor = len(prefix); values = {}
    for tag, kind in enumerate(kinds, 1):
        if cursor >= len(record) or record[cursor] != tag: raise Hold()
        cursor += 1
        if kind in ('U', 'B'):
            if cursor + 4 > len(record): raise Hold()
            size = int.from_bytes(record[cursor:cursor + 4], 'big'); cursor += 4
            if size < 1 or cursor + size > len(record): raise Hold()
            values[tag] = record[cursor:cursor + size]; cursor += size
        elif kind in ('B32', 'Q', 'N'):
            size = 32 if kind == 'B32' else 8
            if cursor + size > len(record): raise Hold()
            values[tag] = record[cursor:cursor + size]; cursor += size
        elif kind in ('ON', 'OB32', 'OU'):
            if cursor >= len(record) or record[cursor] not in (0, 2): raise Hold()
            discriminator = record[cursor]; cursor += 1
            if discriminator == 0: values[tag] = None
            elif kind == 'ON': values[tag] = record[cursor:cursor + 8]; cursor += 8
            elif kind == 'OB32': values[tag] = record[cursor:cursor + 32]; cursor += 32
            else:
                if cursor + 4 > len(record): raise Hold()
                size = int.from_bytes(record[cursor:cursor + 4], 'big'); cursor += 4
                if size < 1 or cursor + size > len(record): raise Hold()
                values[tag] = record[cursor:cursor + size]; cursor += size
    if cursor != len(record): raise Hold()
    return values
def drain_head_hash(claim, carrier, cas_receipt, allocated_etag, expected_previous=None):
    head = decode_fields(claim, DRAIN_HEAD_PREFIX,
        ('U', 'B32', 'U', 'ON', 'OB32', 'N', 'U', 'B32', 'Q', 'U'))
    receipt = decode_fields(cas_receipt, DRAIN_CAS_PREFIX,
        ('B32', 'N', 'OU', 'N', 'U', 'B32', 'U', 'Q'))
    installed = hashlib.sha256(b'HX-EV-COORDINATOR-DRAIN-INSTALLED-1\0' + b'\x01' +
        framed(claim) + framed(carrier)).digest()
    head_generation = int.from_bytes(head[6], 'big', signed=True)
    expected_generation = int.from_bytes(receipt[2], 'big', signed=True)
    resulting_generation = int.from_bytes(receipt[4], 'big', signed=True)
    count = None if head[4] is None else int.from_bytes(head[4], 'big', signed=True)
    if (not all((carrier, allocated_etag)) or head[7] != allocated_etag
        or receipt[5] != allocated_etag or receipt[1] != installed
        or head[6] != receipt[4] or head[8] != receipt[6]
        or head[10] != receipt[7] or head[9] != receipt[8]
        or (head[5] is not None) != (count is not None and count >= 1)
        or (count is not None and count < 0)
        or (head[5] is not None and len(head[5]) != 32)
        or head_generation < 1 or resulting_generation != head_generation): raise Hold()
    if expected_previous is None:
        if expected_generation != 0 or receipt[3] is not None or head_generation != 1 or head[8] != b'\0' * 32:
            raise Hold()
    else:
        prior_generation, prior_etag, prior_hash = expected_previous
        if (expected_generation != prior_generation or receipt[3] != prior_etag
            or head_generation != prior_generation + 1 or head[8] != prior_hash): raise Hold()
    return hashlib.sha256(b'HX-EV-COORDINATOR-DRAIN-HEAD-HASH-1\0' + b'\x01' +
        framed(claim) + framed(carrier) + framed(cas_receipt)).digest()
zero_hash = b'\0' * 32; utc_1 = (1).to_bytes(8, 'big', signed=True)
head_claim_1 = drain_head_bytes(b'tenant', b's' * 32, b'operation', 1, b'r' * 32,
    1, b'etag-1', zero_hash, utc_1, b'issuer')
installed_1 = hashlib.sha256(b'HX-EV-COORDINATOR-DRAIN-INSTALLED-1\0' + b'\x01' +
    framed(head_claim_1) + framed(b'purpose-25')).digest()
cas_receipt_1 = drain_cas_bytes(installed_1, 0, None, 1, b'etag-1',
    zero_hash, b'issuer', utc_1)
drain_head = drain_head_hash(head_claim_1, b'purpose-25', cas_receipt_1, b'etag-1')
must_raise(Hold, lambda: drain_head_hash(
    head_claim_1, b'changed-carrier', cas_receipt_1, b'etag-1'))
head_claim_2 = drain_head_bytes(b'tenant', b's' * 32, b'operation', 2, b't' * 32,
    2, b'etag-2', drain_head, utc_1, b'issuer')
installed_2 = hashlib.sha256(b'HX-EV-COORDINATOR-DRAIN-INSTALLED-1\0' + b'\x01' +
    framed(head_claim_2) + framed(b'purpose-25')).digest()
cas_receipt_2 = drain_cas_bytes(installed_2, 1, b'etag-1', 2, b'etag-2',
    drain_head, b'issuer', utc_1)
assert drain_head != drain_head_hash(head_claim_2, b'purpose-25', cas_receipt_2, b'etag-2',
                                    (1, b'etag-1', drain_head))
wrong_head_etag = drain_head_bytes(b'tenant', b's' * 32, b'operation', 1, b'r' * 32,
    1, b'etag-999', zero_hash, utc_1, b'issuer')
must_raise(Hold, lambda: drain_head_hash(wrong_head_etag, b'purpose-25', cas_receipt_1, b'etag-1'))
must_raise(Hold, lambda: drain_head_hash(head_claim_1, b'purpose-25',
    drain_cas_bytes(installed_1, 0, None, 1, b'etag-2', zero_hash, b'issuer', utc_1), b'etag-1'))
must_raise(Hold, lambda: drain_head_hash(head_claim_2, b'purpose-25',
    drain_cas_bytes(installed_2, 999, b'wrong-etag', 2, b'etag-2', drain_head, b'issuer', utc_1),
    b'etag-2', (1, b'etag-1', drain_head)))
must_raise(Hold, lambda: drain_head_hash(head_claim_2, b'purpose-25',
    drain_cas_bytes(installed_2, 999, b'etag-1', 2, b'etag-2', drain_head, b'issuer', utc_1),
    b'etag-2', (1, b'etag-1', drain_head)))
must_raise(Hold, lambda: drain_head_hash(head_claim_1, b'purpose-25',
    drain_cas_bytes(installed_1, 0, None, 1, b'etag-1', zero_hash, b'wrong-authority', utc_1), b'etag-1'))
must_raise(Hold, lambda: drain_head_hash(head_claim_1, b'purpose-25',
    drain_cas_bytes(installed_1, 0, None, 1, b'etag-1', zero_hash, b'issuer',
                    (2).to_bytes(8, 'big', signed=True)), b'etag-1'))
zero_count_head = drain_head_bytes(b'tenant', b's' * 32, b'operation', 0, b'r' * 32,
    1, b'etag-1', zero_hash, utc_1, b'issuer')
zero_count_installed = hashlib.sha256(b'HX-EV-COORDINATOR-DRAIN-INSTALLED-1\0' + b'\x01' +
    framed(zero_count_head) + framed(b'purpose-25')).digest()
must_raise(Hold, lambda: drain_head_hash(zero_count_head, b'purpose-25',
    drain_cas_bytes(zero_count_installed, 0, None, 1, b'etag-1', zero_hash, b'issuer', utc_1), b'etag-1'))
def first_drain_head(count, latest):
    claim = drain_head_bytes(b'tenant', b's' * 32, b'operation', count, latest, 1, b'etag-1', zero_hash, utc_1, b'issuer')
    installed = hashlib.sha256(b'HX-EV-COORDINATOR-DRAIN-INSTALLED-1\0' + b'\x01' + framed(claim) + framed(b'purpose-25')).digest()
    return drain_head_hash(claim, b'purpose-25', drain_cas_bytes(installed, 0, None, 1, b'etag-1', zero_hash,
                                                                b'issuer', utc_1), b'etag-1')
assert first_drain_head(0, None) != first_drain_head(None, None)  # EC15-26: present zero and explicit null.
must_raise(Hold, lambda: first_drain_head(1, None))
must_raise(Hold, lambda: first_drain_head(None, b'r' * 32))
must_raise(Hold, lambda: first_drain_head(-1, None))
must_raise(Hold, lambda: drain_head_hash(head_claim_1[:-1], b'purpose-25', cas_receipt_1, b'etag-1'))
must_raise(Hold, lambda: drain_head_hash(head_claim_1, b'purpose-25', cas_receipt_1[:-1], b'etag-1'))
print('C11f decoded signed tag-07 ETag, count/latest pairing and atomic CAS receipt order passed')

# C11g: terminal source hashes and root bind all three ordered authenticated sources.
TERMINAL_CLAIMS = {
    'drain': (b'HX-EV-TERMINAL-DRAIN-1\0\x02\x00\x08', ('U', 'B32', 'B', 'B32', 'B32', 'B', 'Q', 'U')),
    'no_accept': (b'HX-EV-TERMINAL-NO-ACCEPT-1\0\x02\x00\x08', ('U', 'B32', 'B', 'B', 'B', 'B32', 'Q', 'U')),
    'policy': (b'HX-EV-TERMINAL-POLICY-1\0\x02\x00\x08', ('U', 'B32', 'B32', 'B', 'B32', 'B32', 'Q', 'U')),
}
def terminal_field(kind, value):
    if kind in ('U', 'B'):
        if not isinstance(value, bytes) or not value: raise Hold()
        return framed(value)
    if kind == 'B32': return f_b32(value)
    if kind == 'Q':
        if not isinstance(value, bytes) or len(value) != 8: raise Hold()
        return value
    raise Hold()
def terminal_claim(role, operation, final_set, role_fields, utc, auth_mode):
    if role not in TERMINAL_CLAIMS or auth_mode not in (b'SignedCarrier', b'BackendCas'): raise Hold()
    prefix, kinds = TERMINAL_CLAIMS[role]
    values = (operation, final_set, *tuple(role_fields), utc, auth_mode)
    if len(values) != 8: raise Hold()
    claim = prefix + b''.join(bytes((tag,)) + terminal_field(kind, value)
                              for tag, (kind, value) in enumerate(zip(kinds, values), 1))
    if len(claim) > 64 * 1024: raise Hold()
    decode_fields(claim, prefix, kinds)
    return claim
def terminal_claim_fields(role, claim):
    if role not in TERMINAL_CLAIMS: raise Hold()
    return decode_fields(claim, *TERMINAL_CLAIMS[role])
def auth_bytes(discriminator, payload):
    if discriminator not in (1, 2) or not payload: raise Hold()
    return bytes((discriminator,)) + framed(payload)
def parse_auth_bytes(auth):
    if len(auth) < 6 or auth[0] not in (1, 2): raise Hold()
    size = int.from_bytes(auth[1:5], 'big')
    if size < 1 or 5 + size != len(auth): raise Hold()
    return auth[0], auth[5:]
def evidence_bytes(*items):
    if any(not isinstance(item, bytes) or not item for item in items): raise Hold()
    return len(items).to_bytes(4, 'big') + b''.join(framed(item) for item in items)
def parse_evidence(evidence):
    if len(evidence) < 4: raise Hold()
    count = int.from_bytes(evidence[:4], 'big'); cursor = 4; items = []
    for _ in range(count):
        if cursor + 4 > len(evidence): raise Hold()
        size = int.from_bytes(evidence[cursor:cursor + 4], 'big'); cursor += 4
        if size < 1 or cursor + size > len(evidence): raise Hold()
        items.append(evidence[cursor:cursor + size]); cursor += size
    if cursor != len(evidence): raise Hold()
    return tuple(items)
def terminal_hash(role, claim, auth, source_cas, evidence, prior_hashes=()):
    domains = {'drain': b'HX-EV-TERMINAL-DRAIN-SOURCE-1\0',
               'no_accept': b'HX-EV-TERMINAL-NO-ACCEPT-SOURCE-1\0',
               'policy': b'HX-EV-TERMINAL-POLICY-SOURCE-1\0'}
    if role not in domains: raise Hold()
    fields = terminal_claim_fields(role, claim)
    discriminator, _ = parse_auth_bytes(auth)
    if not parse_evidence(evidence): raise Hold()  # Every role's fixed order begins with its required descriptor.
    mode = fields[8]
    if (mode not in (b'SignedCarrier', b'BackendCas')
        or (mode == b'SignedCarrier' and discriminator != 1)
        or (mode == b'BackendCas' and (discriminator != 2 or source_cas))): raise Hold()
    if role == 'drain' and prior_hashes: raise Hold()
    if role == 'no_accept' and (len(prior_hashes) != 1 or fields[6] != prior_hashes[0]): raise Hold()
    if role == 'policy' and (len(prior_hashes) != 2
        or fields[5] != prior_hashes[0] or fields[6] != prior_hashes[1]): raise Hold()
    return hashlib.sha256(domains[role] + b'\x01' + framed(claim) + framed(auth) +
        framed(source_cas) + framed(evidence)).digest()
def terminal_root(tenant, scope, head, final_set, sources):
    if (len(sources) != 3 or any(len(value) != 32 for value in (scope, head, final_set))
        or not isinstance(tenant, bytes) or not 1 <= len(tenant) <= 1024): raise Hold()
    expected_roles = ('drain', 'no_accept', 'policy')
    computed = []; source_bytes = b''; operation = None
    for expected_role, source in zip(expected_roles, sources):
        if len(source) != 5: raise Hold()
        role, claim, auth, source_cas, evidence = source
        if role != expected_role: raise Hold()
        fields = terminal_claim_fields(role, claim)
        if fields[2] != final_set or (operation is not None and fields[1] != operation): raise Hold()
        operation = fields[1]
        source_hash = terminal_hash(role, claim, auth, source_cas, evidence, tuple(computed))
        computed.append(source_hash)
        source_bytes += framed(claim) + framed(auth) + framed(source_cas)
    return hashlib.sha256(b'HX-EV-TERMINAL-PROOF-ROOT-1\0' + b'\x01' +
        framed(tenant) + scope + head + final_set + b''.join(computed) + source_bytes).digest()

terminal_operation = b'operation'; terminal_set = hashlib.sha256(b'final-set').digest()
terminal_scope = hashlib.sha256(b'scope').digest(); terminal_head = hashlib.sha256(b'failed-head').digest()
terminal_utc = (17).to_bytes(8, 'big', signed=True)
drain_claim = terminal_claim('drain', terminal_operation, terminal_set,
    (b'roster-descriptor', hashlib.sha256(b'empty-state').digest(),
     hashlib.sha256(b'in-flight-closure').digest(), b'coordinator-fence'),
    terminal_utc, b'SignedCarrier')
drain_auth = auth_bytes(1, b'purpose-specific-drain-carrier')
drain_cas = b'drain-storage-CAS'
drain_evidence = evidence_bytes(b'roster-descriptor+segments', b'drain-head+receipts')
drain_source = terminal_hash('drain', drain_claim, drain_auth, drain_cas, drain_evidence)
no_accept_claim = terminal_claim('no_accept', terminal_operation, terminal_set,
    (b'attempt-descriptor', b'broker-reject-fence', b'producer-disable', drain_source),
    terminal_utc, b'BackendCas')
no_accept_auth = auth_bytes(2, b'no-accept-backend-receipt')
no_accept_evidence = evidence_bytes(b'attempt-descriptor+segments+fence')
no_accept_source = terminal_hash('no_accept', no_accept_claim, no_accept_auth, b'',
                                 no_accept_evidence, (drain_source,))
policy_claim = terminal_claim('policy', terminal_operation, terminal_set,
    (hashlib.sha256(b'retry-policy').digest(), b'policy-descriptor', drain_source, no_accept_source),
    terminal_utc, b'SignedCarrier')
policy_auth = auth_bytes(1, b'purpose-specific-policy-carrier')
policy_evidence = evidence_bytes(b'policy-descriptor+segments+member-sources')
policy_source = terminal_hash('policy', policy_claim, policy_auth, b'',
                              policy_evidence, (drain_source, no_accept_source))
sources = (('drain', drain_claim, drain_auth, drain_cas, drain_evidence),
           ('no_accept', no_accept_claim, no_accept_auth, b'', no_accept_evidence),
           ('policy', policy_claim, policy_auth, b'', policy_evidence))
root = terminal_root(b'tenant', terminal_scope, terminal_head, terminal_set, sources)
assert root.hex() == '756d9a00f0f90c34ab9bbb711fade80fd0acf6dcba68ce5b3b13a4f8dddcb9bf'
changed_policy_evidence = evidence_bytes(b'changed-policy-order')
changed_sources = sources[:2] + (('policy', policy_claim, policy_auth, b'', changed_policy_evidence),)
assert root != terminal_root(b'tenant', terminal_scope, terminal_head, terminal_set, changed_sources)
must_raise(Hold, lambda: terminal_root(b'tenant', terminal_scope, terminal_head, terminal_set,
    (sources[1], sources[0], sources[2])))
must_raise(Hold, lambda: terminal_root(b'tenant', terminal_scope, terminal_head, terminal_set,
    (('drain', drain_claim, drain_auth, b'changed-CAS', drain_evidence), sources[1], sources[2])))
must_raise(Hold, lambda: terminal_hash('drain',
    drain_claim, auth_bytes(2, b'wrong-backend-auth'), b'', drain_evidence))
unknown_mode_claim = drain_claim.replace(
    b'\x08' + framed(b'SignedCarrier'), b'\x08' + framed(b'UnknownMode'))
must_raise(Hold, lambda: terminal_hash(
    'drain', unknown_mode_claim, drain_auth, drain_cas, drain_evidence))
must_raise(Hold, lambda: terminal_hash('no_accept',
    no_accept_claim, no_accept_auth, b'unexpected-second-CAS', no_accept_evidence, (drain_source,)))
must_raise(Hold, lambda: terminal_hash('drain', drain_claim, drain_auth[:-1], drain_cas, drain_evidence))
must_raise(Hold, lambda: terminal_hash('drain', drain_claim, drain_auth + b'trailing', drain_cas, drain_evidence))
must_raise(Hold, lambda: terminal_hash('drain', drain_claim, drain_auth, drain_cas,
                                      b'\x00\x00\x00\x02' + framed(b'one-item')))
must_raise(Hold, lambda: terminal_hash('drain', drain_claim, drain_auth, drain_cas,
                                      drain_evidence + b'trailing'))
must_raise(Hold, lambda: terminal_hash('no_accept', drain_claim, no_accept_auth, b'',
                                      no_accept_evidence, (drain_source,)))
changed_drain_reference = terminal_claim('no_accept', terminal_operation, terminal_set,
    (b'attempt-descriptor', b'broker-reject-fence', b'producer-disable', hashlib.sha256(b'other').digest()),
    terminal_utc, b'BackendCas')
must_raise(Hold, lambda: terminal_hash('no_accept', changed_drain_reference, no_accept_auth, b'',
                                      no_accept_evidence, (drain_source,)))
must_raise(Hold, lambda: terminal_hash('drain', drain_claim, drain_auth, drain_cas, (0).to_bytes(4, 'big')))  # EC15-27.
must_raise(Hold, lambda: terminal_hash('no_accept', no_accept_claim, no_accept_auth, b'',
                                      (0).to_bytes(4, 'big'), (drain_source,)))
print('C11g complete claims, declared Auth bytes, nonempty ordered evidence and terminal root passed')

# C11h: exhausted rejection retains committed nullable metadata and polling interval.
def exhausted_public_status(original, member_receipt, utc_source, signed_maximum):
    if (not isinstance(member_receipt, tuple) or len(member_receipt) != 4 or not utc_source
        or not 1 <= signed_maximum <= 64): raise Hold()
    attempts, receipt_maximum, final_class, authenticated = member_receipt
    if (not authenticated or attempts != signed_maximum or receipt_maximum != signed_maximum
        or final_class != 'Rejected01'): raise Hold()
    retained = ('CorrelationId', 'MessageId', 'AggregateId', 'EventCount',
                'RejectionEventType', 'TimeoutDuration', 'TenantId', 'DrainAttemptCount')
    result = {field: original[field] for field in retained}
    result.update(Status='EventsStored', StatusCode=2, Retryable=False,
                  RecoveryReasonCode='publication_retry_exhausted_hold',
                  FailureReason=None, Timestamp=utc_source, **{'Retry-After': '1'})
    return result
source_status = {'CorrelationId': 'corr', 'MessageId': 'message', 'AggregateId': None,
    'EventCount': 1, 'RejectionEventType': 'order-rejected', 'TimeoutDuration': None,
    'TenantId': 'tenant', 'DrainAttemptCount': 3}
exhausted_receipt = (2, 2, 'Rejected01', True)
status = exhausted_public_status(source_status, exhausted_receipt, b'original-UTC', 2)
for field in ('CorrelationId', 'MessageId', 'AggregateId', 'EventCount', 'RejectionEventType',
              'TimeoutDuration', 'TenantId', 'DrainAttemptCount'):
    assert status[field] == source_status[field]
assert status['RejectionEventType'] == 'order-rejected' and status['Retryable'] is False
assert status['Retry-After'] == '1' and status['Timestamp'] == b'original-UTC'
assert exhausted_public_status(dict(source_status, RejectionEventType=None),
                               exhausted_receipt, b'UTC', 2)['RejectionEventType'] is None
must_raise(Hold, lambda: exhausted_public_status(source_status, (1, 2, 'Rejected01', True), b'UTC', 2))
must_raise(Hold, lambda: exhausted_public_status(source_status, (2, 2, 'Rejected02', True), b'UTC', 2))
must_raise(Hold, lambda: exhausted_public_status(source_status, (2, 2, 'Rejected01', False), b'UTC', 2))
print('C11h exhausted rejection metadata and status-polling semantics passed')
```

## Integration handoff and review disposition

Integrate C1–C6 with 6.5a A3–A8 and 6.5b B2/B6/B8 as **one** change to the AD-13 draft. Replace draft codec-01 public outcome with A8 codec-03 complete observations and immutable first POST pin; add C5 purpose-29 signed branch-scoped terminal proposal, atomic final-head pointer, nonterminal `PublicationRetryExhaustedHold`, explicit terminal-source `AuthMode` and complete evidence before public `PublishFailed`. The hold reuses the "no further automatic attempt (attempts exhausted)" meaning of `Retryable=false`, while `Status` stays the nonterminal `EventsStored` and `RecoveryReasonCode="publication_retry_exhausted_hold"` names the operator-held state. This `EventsStored` plus `Retryable=false` combination is a public-contract change on every shipped surface that makes a publication failure or retry exhaustion terminal, or that restricts a field the hold fills to one status. The `CommandStatusRecord` `Retryable` XML doc and the command-status retryability table in `docs/operations/drain-failure-reason-codes.md` both define `false` as "terminal", and today's exhausted record is `PublishFailed` with `Retryable=false`. The `CommandStatusRecord` class summary states "Non-terminal states have null values for terminal-specific fields". At the baseline, every shipped writer that sets `Retryable` or `RecoveryReasonCode` writes a terminal `Completed`, `Rejected` or `PublishFailed` record, and the `EventsStored` writer leaves every optional field null. The hold instead fills `Retryable`, `RecoveryReasonCode` and C5's committed-result metadata on the nonterminal `EventsStored`. Field by field, the `EventCount` and `TimeoutDuration` parameter docs restrict those fields to `Completed` and `TimedOut`. The status response-field table in `docs/reference/command-api.md` restricts `eventCount` to `Completed` and `rejectionEventType` to `Rejected`, and has no `retryable` or `recoveryReasonCode` row. The status endpoint's OpenAPI remarks in `CommandStatusController` list `**PublishFailed**: Event publication failed after retry exhaustion` among the terminal states and `EventsStored` among the in-flight ones, while the hold reports retry exhaustion as in-flight `EventsStored`. The same old semantics appear in the `CommandStatus.PublishFailed` XML doc ("Terminal — events stored but pub/sub permanently failed"), the status sections of `docs/reference/command-api.md` (terminal `PublishFailed`; poll "until a terminal status is returned"), `docs/concepts/command-lifecycle.md` ("If publishing fails, the command reaches the PublishFailed state") and the generated `docs/reference/api` pages for `CommandStatus` and `CommandStatusRecord`. That guide's `recoveryReasonCode` field names only values from its reason-code table, which has no `publication_retry_exhausted_hold` row. Integration must amend every listed surface and add that reason code to the table. After the amendment, `Status` alone carries terminality, and a nonterminal hold record may carry `Retryable`, `RecoveryReasonCode` and every value C5 copies from the committed result: C11h's `AggregateId`, `EventCount`, `RejectionEventType`, `TimeoutDuration` and `DrainAttemptCount`, null or not. Story 6.6 must gate the change in its compatibility checks (C6). The gate verifies each listed amendment and searches the repository for any other shipped XML doc, OpenAPI remark or docs page that defines command terminality, `PublishFailed` or per-status field nullability; this list is its floor. External HTTP pollers cannot be fenced, so no client fence is claimed; the hold authorizes no resend, new send ID or replay. C1/C2 add the purpose-2a pre-first-send membership outcome without repinning and the exact purpose-13 historical-renewal chain. C2 adds one old-obligation-keyed historical replacement owner/CAS. C3 scopes `EventEffectKey` by physical subscription plus route and separates the immutable precommit effect record from its exact eighteen-tag provider readback; `EffectReceiptHash` codec 03 consumes the precommit record, nine-tag commit, readback and its authentication carrier. C3/C4 require one purpose-2b canonical physical-object mapping and object-wide capture fence across all handoffs and unidentified duties, a single proof-refresh chain, purpose-28 stable physical-filter identity and acyclic pre-CAS-record/post-CAS-receipt hashes for every retained object. These additions replace any older route-only effect key, informal grant renewal, per-handoff/proof-keyed capture fence, hash-only cross-record or seven-tag terminal-source interpretation. **C3 supersedes draft §7's 4 KiB complete `EventEffectReceipt` cap with 16 KiB** for both writer/provider preflight and all readers (including old marker adapters and rollback consumers); activation requires a versioned receipt-capability/probe and reader-first compatibility across mixed fleets. An old 4 KiB-only reader may read historical ≤4 KiB records but must be fenced from any route that can produce a larger C3 receipt. No record may be truncated to fit the old cap. Replace V1/new V2 save assumptions with A5 codec-02 complete-set certificate/readback, and retain B2's V2 five-flag raw-proof rule. Preserve historic V17/V20/V22/V23 literals, old lease byte shape, old public constructors and §12 six-field `UNAPPROVED` receipt until separately approved integration. **BH37-9: accepted; historical Loop-7 UTC-only wording is superseded by C1's `T`/`O(T)` original-offset rule and four fixed digest vectors.** The historical triage row remains intact. No activation or Story 6.6 authorization follows from this child candidate.

The integration amendment must use the one `HistoricalAcceptedObligationHash` for grants, renewals, mappings and the accepted-delivery reverse index; introduce the thirteen-tag reverse index, thirteen-tag codec-02 destination-bearing immutable log and twelve-tag atomic bundle receipt before an empty-route filter identity exists; and apply C3's all-route acknowledgement rule to authenticated Structured and Binary carriers alike. It must import the exact 23-field legacy handoff manifest and the handoff-scoped 64-variant head/bundle transaction, not the earlier grouped summary or independent-record count. For retained objects it must import purpose-2c's fifteen-field codec-01 extension, the complete nine-field codec-02 identity attachment, the discriminated initial anchor, the separately keyed forward record and the purpose-18 extension variant under one shared mixed-kind extension head; each later unidentified delivery keeps its own purpose-16 identity, purpose-1b scope and purpose-18 retention source. C5 integration must import the full ten-tag drain-head/eight-tag CAS pairing, closed two-value terminal `AuthMode`, exact one-byte-plus-`B` Auth framing, counted Evidence, role-typed complete eight-tag terminal claims/hashes and the fixed drain/no-accept/policy source order. It must also import C1's canonical `destinationId` derivation and known answers for every destination field and both accepted-delivery keys, resolving the open 6.5a BH6-1 ledger item; the per-tenant and deployment publication-retention ceilings, charging each global pin at its exact size at the pin CAS before any send and each side record or retained object before its write or attach (`PublicationPinCapacityHold`); and C1's single 1..6,123-byte decoded-attestation bound with its 1..738-byte purpose-02 delivery key ID, which supersedes draft §6's 8 KiB maximum, together with the Structured `ce-*` rejection and CR/LF/NUL header-value rules. A pin-CAS capacity hold leaves no A8 revision zero, so the POST reply and status inspection return A8's `CommandOutcomeHold`. Because the tenant and deployment levels are discovered only after commit, they supersede 6.5a A8's rule that revision zero must never first discover after commit that its complete outcome is unrepresentable, for those two levels only, and command admission accepts no backpressure from them. Any integration that retains a shorter hash, alternate order or independently mutable component is incompatible and fenced before activation.

Independent review should challenge: A8 no-future-acceptance proof under a real broker and partial accepted set; same-transaction effect/receipt and multi-route pointer linearizability; raw ingress/capture preallocation and retention under actual DAPR intermediaries; offset preservation in Binary and structured carriers; B6 accounting across replicas; and all ten B handoff gates. An unresolved provider fact blocks readiness and requires approved integration amendment, not local 6.6 improvisation. C01–C11 and the focused model families, including C01c/C01d, prove only local byte/state models; C7 provider/crash vectors are unexecuted.

## Verification

Run these checks from the repository root. Each block stops at its first failure: the Python assertions and `check=True` subprocess calls raise immediately, and `set -eu` stops the shell. The first block extracts the one fenced Python model, requires exactly the 42 uniquely labelled family lines below, then runs every guard mutation. Each mutation target must occur exactly once, and each mutated model must exit nonzero after printing exactly the family lines that precede its owning family, with the named exception as its final error line. A crash in another family, a vacuous target or a different exception fails the check.

```sh
set -eu
python3 - <<'PY'
from pathlib import Path
import re
import subprocess

path = Path('_bmad-output/initiative-eventstore/archive-v6/implementation/spec-6-5c-publication-subscription-and-rollout.md')
blocks = re.findall(r'^```python\n(.*?)^```$', path.read_text(encoding='utf-8'), re.MULTILINE | re.DOTALL)
assert len(blocks) == 1, len(blocks)
model = blocks[0]
EXPECTED = [
    'C01 T/O(T) equal-instant offset bytes passed',
    'C01b canonical mode, encoded/decoded relation, attestation and header-pair bounds passed',
    'C01c canonical destinationId derivation, bounds and known answers passed',
    'C01d publication-retention per-tenant/deployment ceilings and typed capacity hold passed',
    'C02 exact header image, proved duplicate, decision-field collision and field-value guards passed',
    'C02e scoped pin, pin-CAS capacity charge, recorded Unknown, immutable per-attempt result and separate operation acceptance passed',
    'C02b pending row, empty-result hold, successor race, 8-byte N and historical-renewal guards passed',
    'C02c canonical conversion, decoded equality, nonempty attestation, mode headers and full-byte duplicate passed',
    'C02f complete attempt observations, unique nonces, class-02 closure, Unknown hold and replay passed',
    'C02d old-obligation mapping CAS, exclusion and competing replacement passed',
    'C03 unique complete routes, exclusive terminal decisions and authenticated receipts passed',
    'C03d admitted full identifier/provider receipt capacity passed',
    'C03b interrupted reservation, owner exclusion and uncertain-effect recovery passed',
    'C03c signed accepted-revision selector, encoded row order and input guards passed',
    'C03e exact accepted-delivery log, canonical destination key field and OP-2 framing passed',
    'C04 exact current attempt/core/header, framed variant entry and complete nonpoison handoff ack passed',
    'C04b feasible retained-output and side-record budget passed',
    'C05 physical scope, active retention fence and exact full-byte readback passed',
    'C05b tagged quarantine authority and full-byte readback guards passed',
    'C05c complete shared-set, no-reopen, active-fence attach and poison ack passed',
    'C06 complete header image, tenant-scoped key, two-destination fence and monotonic revision/nonce passed',
    'C07 old pin/current route and key hold passed',
    'C08a no-op branch precedes eventful retry policy passed',
    'C08 closed outcomes, ordered terminal proof/conflict and committed replay gate passed',
    'C08b segmented attempt/policy source-record boundaries passed',
    'C08c presend/zero-ledger stand-ins and exact segment framing passed',
    'C08e member-scoped pre-send rule and unrelated-member guard passed',
    'C08f authenticated drain count, stable present zero and explicit null passed',
    'C08d exact compact policy row, contiguous A8 revision, occupied outcome, predecessor and clock recovery passed',
    'C08g authenticated failed A8 head, stale proposal and pointer passed',
    'C05d pre-CAS record, post-CAS receipt and acyclic version hash passed',
    'C08h signed terminal proposal carrier and bounded exhausted retryable hold passed',
    'C09 rollback/source/budget admission passed',
    'C10 durable preparation/readback and cancellation commit truth passed',
    'C11a precommitted request/accepted images and first-send membership outcome passed',
    'C11b bounded aliases, replay-safe initialize, closed-duty guard, both cross-kind anchors and forward records passed',
    'C11c subscription-scoped effect key, commit-bound provider readback and framed route key passed',
    'C11d exact Accepted log/index bundle, both-key conflict and physical-filter identity passed',
    'C11e reservation-derived tenant/scope/head, first carrier and UTC retry passed',
    'C11f decoded signed tag-07 ETag, count/latest pairing and atomic CAS receipt order passed',
    'C11g complete claims, declared Auth bytes, nonempty ordered evidence and terminal root passed',
    'C11h exhausted rejection metadata and status-polling semantics passed',
]
labels = [line.split(' ', 1)[0] for line in EXPECTED]
assert len(EXPECTED) == 42 and len(set(labels)) == len(labels)
result = subprocess.run(['python3', '-'], input=model, capture_output=True, text=True)
assert result.returncode == 0, result.stderr
assert result.stdout.splitlines() == EXPECTED, result.stdout
print(f'{len(EXPECTED)} model families passed with unique labels')

MUTATIONS = [  # (name, owning family, expected final exception, exact unique target, replacement)
    ('header pair framing', 'C01b', 'AssertionError',
     'or name + value + 8 > 8192',
     'or name + value > 8192'),
    ('required Content-Type', 'C02', 'AssertionError',
     "or b'content-type' not in seen_decision",
     'or False'),
    ('Binary CloudEvent core', 'C02c', 'AssertionError',
     'if encoded is None or any(header_map.get(name) != value for name, value in expected_core.items()):',
     'if encoded is None:'),
    ('renewal result acyclicity', 'C02b', 'AssertionError',
     'or claimed_result is not None): raise Hold()',
     'or False): raise Hold()'),
    ('mapping duplicate evidence', 'C02d', 'AssertionError',
     'if current != duplicate: raise Conflict()',
     'if current[:2] != duplicate[:2]: raise Conflict()'),
    ('legacy 64-variant cap', 'C04', 'AssertionError',
     'if len(self.entries) >= 64: raise Hold()',
     'if len(self.entries) > 64: raise Hold()'),
    ('signed routing values', 'C11a', 'AssertionError',
     'return tuple(sorted(signed_six.items()))',
     'return tuple(sorted(signed_six))'),
    ('scoped canonical handle', 'C11b', 'Conflict',
     'scoped_handle = (partition, authority, tag, handle)',
     'scoped_handle = handle'),
    ('atomic identity attachment', 'C11b', 'AssertionError',
     'if duty in attachments and attachments[duty] != attachment: raise Conflict()',
     'if False: raise Conflict()'),
    ('complete partition manifest', 'C08e', 'AssertionError',
     'if not self.partitions or self.partitions != tuple(dict.fromkeys(self.partitions))',
     'if self.partitions != tuple(dict.fromkeys(self.partitions))'),
    ('Accepted reverse index conflict', 'C11d', 'AssertionError',
     'if key in self.rows and self.rows[key] != candidate: raise Conflict()',
     'if False: raise Conflict()'),
    ('full drain installed bytes', 'C11f', 'AssertionError',
     'or receipt[5] != allocated_etag or receipt[1] != installed',
     'or receipt[5] != allocated_etag or False'),
    ('closed terminal AuthMode', 'C11g', 'AssertionError',
     "if (mode not in (b'SignedCarrier', b'BackendCas')",
     'if (False'),
    ('terminal root field order', 'C11g', 'AssertionError',
     "framed(tenant) + scope + head + final_set + b''.join(computed) + source_bytes",
     "framed(tenant) + scope + final_set + head + b''.join(computed) + source_bytes"),
    ('C08c fixed golden', 'C08c', 'AssertionError',
     "n64 = lambda n: n.to_bytes(8, 'big', signed=True)",
     "n64 = lambda n: n.to_bytes(4, 'big', signed=True)"),
    ('HistoricalAccepted framing', 'C11d', 'AssertionError',
     'framed(accepted_claim) + framed(carrier) + framed(acceptance_index) + framed(index_receipt)).digest()',
     'framed(accepted_claim) + carrier + framed(acceptance_index) + framed(index_receipt)).digest()'),
    ('zero-send proof bytes', 'C11a', 'AssertionError',
     'proof_hash, zero_send_proof, disposition)',
     "b'', None, disposition)"),
    ('purpose-2c field count', 'C11b', 'AssertionError',
     "(15).to_bytes(2, 'big')",
     "(16).to_bytes(2, 'big')"),
    ('empty legacy attempt key', 'C04', 'AssertionError',
     'or not isinstance(attempt, bytes) or not attempt: raise Hold()',
     'or not isinstance(attempt, bytes): raise Hold()'),
    ('canonical obligation list', 'C05c', 'AssertionError',
     'if canonical != tuple(sorted(set(canonical))): raise Hold()',
     'if False: raise Hold()'),
    ('roster operation identity', 'C08c', 'AssertionError',
     'if (roster[1] != attempts[-1][1] or roster[2] != attempts[-1][2]',
     'if (False or roster[2] != attempts[-1][2]'),
    ('signed terminal reason', 'C08d', 'AssertionError',
     'if (reason, receipt_class) not in reason_rules: raise Hold()',
     'if False: raise Hold()'),
    ('revision-clock UTC', 'C08d', 'AssertionError',
     'or not isinstance(utc, int) or not -(2**63) <= utc < 2**63',
     'or False'),
    ('capture predecessor binding', 'C05d', 'AssertionError',
     'not record or predecessor != expected_predecessor or len(predecessor) != 3',
     'not record or False or len(predecessor) != 3'),
    ('cancellation preparation contradiction', 'C10', 'AssertionError',
     'if preparation_readback and not preparation_started: raise Hold()',
     'if False: raise Hold()'),
    ('cancellation commit contradiction', 'C10', 'AssertionError',
     'if no_commit_readback and commit_proven: raise Hold()',
     'if False: raise Hold()'),
    ('canonical key prevalidation', 'C11b', 'AssertionError',
     'resolved_key = object_key(partition, authority, tag, canonical_id)  # Validate before mutation.',
     "resolved_key = b'unvalidated'  # MUTATED"),
    ('positive N/log generation', 'C03e', 'AssertionError',
     'if not isinstance(value, int) or value < 1 or value >= 1 << 63: raise Hold()',
     'if not isinstance(value, int) or value < 0 or value >= 1 << 63: raise Hold()'),
    ('exhausted status proof', 'C11h', 'AssertionError',
     "or final_class != 'Rejected01'): raise Hold()",
     'or False): raise Hold()'),
    ('drain predecessor generation', 'C11f', 'AssertionError',
     'if (expected_generation != prior_generation or receipt[3] != prior_etag',
     'if (False or receipt[3] != prior_etag'),
    ('drain authority', 'C11f', 'AssertionError',
     'or head[10] != receipt[7] or head[9] != receipt[8]',
     'or False or head[9] != receipt[8]'),
    ('drain UTC', 'C11f', 'AssertionError',
     'or head[10] != receipt[7] or head[9] != receipt[8]',
     'or head[10] != receipt[7] or False'),
    ('Auth framing', 'C11g', 'AssertionError',
     'if size < 1 or 5 + size != len(auth): raise Hold()',
     'if size < 1: raise Hold()'),
    ('Evidence count framing', 'C11g', 'AssertionError',
     'if cursor != len(evidence): raise Hold()',
     'if False: raise Hold()'),
    ('effect authority', 'C11c', 'AssertionError',
     'if (fields[2] != expected_authority or fields[3] not in',
     'if (False or fields[3] not in'),
    ('effect decision hash', 'C11c', 'AssertionError',
     'or fields[12] != hashlib.sha256(decision).digest()',
     'or False'),
    ('physical forward purpose-18', 'C11b', 'AssertionError',
     "if target_kind == 'PhysicalReceipt' and not purpose18: raise Hold()",
     'if False: raise Hold()'),
    ('nonempty carrier body', 'C01b', 'AssertionError',
     'if decoded < 1 or attestation_decoded < 1 or len(header_pairs) < 7: raise Hold()',
     'if attestation_decoded < 1 or len(header_pairs) < 7: raise Hold()'),
    ('nonempty carrier attestation', 'C01b', 'AssertionError',
     'if decoded < 1 or attestation_decoded < 1 or len(header_pairs) < 7: raise Hold()',
     'if decoded < 1 or len(header_pairs) < 7: raise Hold()'),
    ('carrier minimum header set', 'C01b', 'AssertionError',
     'if decoded < 1 or attestation_decoded < 1 or len(header_pairs) < 7: raise Hold()',
     'if decoded < 1 or attestation_decoded < 1: raise Hold()'),
    ('Binary has no JSON overhead', 'C01b', 'AssertionError',
     'if structured_overhead or (ATTESTATION_HEADER, padded_attestation) not in header_pairs: raise Hold()',
     'if (ATTESTATION_HEADER, padded_attestation) not in header_pairs: raise Hold()'),
    ('single attestation bound', 'C01b', 'AssertionError',
     'or attestation_decoded > ATTESTATION_MAX or headers',
     'or attestation_decoded > 8 * 1024 or headers'),
    ('Binary attestation pair', 'C01b', 'AssertionError',
     'if structured_overhead or (ATTESTATION_HEADER, padded_attestation) not in header_pairs: raise Hold()',
     'if structured_overhead: raise Hold()'),
    ('destinationId U framing', 'C01c', 'AssertionError',
     'destination_u(component) + destination_u(topic)',
     'component + topic'),
    ('destinationId configuration binding', 'C01c', 'AssertionError',
     'if len(configuration_digest) != 32 or hashlib.sha256(resolved).digest() != configuration_digest: raise Conflict()',
     'if len(configuration_digest) != 32: raise Conflict()'),
    ('destinationId reference readback', 'C01c', 'AssertionError',
     'if hashlib.sha256(resolved).digest() != content_hash: raise Conflict()',
     'if False: raise Conflict()'),
    ('destinationId strict UTF-8', 'C01c', 'AssertionError',
     'except UnicodeDecodeError: raise Hold()',
     'except UnicodeDecodeError: pass'),
    ('destinationId exact form', 'C01c', 'AssertionError',
     'if presented != destination_id(component, topic, tag_12, configuration_digest, immutable_store): raise Conflict()',
     'if presented.lower() != destination_id(component, topic, tag_12, configuration_digest, immutable_store): raise Conflict()'),
    ('tenant publication ceiling', 'C01d', 'AssertionError',
     'if used + amount > self.tenant_ceiling or self.total + amount > self.deployment_ceiling:',
     'if False or self.total + amount > self.deployment_ceiling:'),
    ('deployment publication ceiling', 'C01d', 'AssertionError',
     'if used + amount > self.tenant_ceiling or self.total + amount > self.deployment_ceiling:',
     'if used + amount > self.tenant_ceiling or False:'),
    ('shared owner charged once', 'C01d', 'AssertionError',
     'if owner in self.owners:  # Shared physical owner.',
     'if False:'),
    ('refund needs closure', 'C01d', 'AssertionError',
     'if owner not in self.owners or not closure_proved or not deletion_readback: raise Hold()',
     'if owner not in self.owners or not deletion_readback: raise Hold()'),
    ('refund needs deletion readback', 'C01d', 'AssertionError',
     'if owner not in self.owners or not closure_proved or not deletion_readback: raise Hold()',
     'if owner not in self.owners or not closure_proved: raise Hold()'),
    ('refund of a charged owner', 'C01d', 'AssertionError',
     'if owner not in self.owners or not closure_proved or not deletion_readback: raise Hold()',
     'if not closure_proved or not deletion_readback: raise Hold()'),
    ('header value CR/LF/NUL', 'C02', 'AssertionError',
     'if any(byte in (0, 10, 13) for byte in value): raise Conflict()',
     'if False: raise Conflict()'),
    ('Unknown owns its ordinal', 'C02e', 'AssertionError',
     'if prior_nonce != nonce: raise Conflict()  # An unresolved Unknown',
     'if False: raise Conflict()  # An unresolved Unknown'),
    ('recorded Unknown attempt', 'C02e', 'AssertionError',
     'self.receipts[key] = (nonce, history + (receipt,))',
     "if receipt != 'Unknown': self.receipts[key] = (nonce, history + (receipt,))"),
    ('N eight-byte width', 'C02b', 'AssertionError',
     "return value.to_bytes(8, byteorder='big', signed=True)",
     "return value.to_bytes(4, byteorder='big', signed=True)"),
    ('typed N range hold', 'C02b', 'AssertionError',
     'if not isinstance(value, int) or not -(1 << 63) <= value < 1 << 63: raise Hold()',
     'if not isinstance(value, int): raise Hold()'),
    ('nonempty attestation', 'C02c', 'AssertionError',
     'if not attestation or base64.b64encode(attestation) != encoded: raise Conflict()',
     'if base64.b64encode(attestation) != encoded: raise Conflict()'),
    ('Structured ce-* headers', 'C02c', 'AssertionError',
     "if any(name.lower().startswith(b'ce-') for name, _ in headers): raise Conflict()",
     "if b'ce-hyevattestation' in header_map: raise Conflict()"),
    ('first-observation replay', 'C02f', 'Conflict',
     'if self.rows[ordinal][0] != nonce or self.rows[ordinal][1][0] != result: raise Conflict()',
     'if self.rows[ordinal] != (nonce, (result,)): raise Conflict()'),
    ('reserved effect owner', 'C03b', 'AssertionError',
     'if self.owner is None or owner != self.owner or fence',
     'if owner != self.owner or fence'),
    ('filter input version bound', 'C03c', 'AssertionError',
     'if not isinstance(version, int) or not 1 <= version <= 1024: raise Hold()',
     'if False: raise Hold()'),
    ('selector encoded order', 'C03c', 'AssertionError',
     'if encoded != sorted(set(encoded)): raise Hold()',
     'if list(rows) != sorted(set(rows)): raise Hold()'),
    ('canonical destination key recompute', 'C03e', 'AssertionError',
     'if scope[4] != destination_id(*intent): raise Conflict()',
     'if False: raise Conflict()'),
    ('accepted scope component/topic', 'C03e', 'AssertionError',
     'if scope[2:4] != intent[:2]: raise Conflict()',
     'if False: raise Conflict()'),
    ('accepted scope component only', 'C03e', 'AssertionError',
     'if scope[2:4] != intent[:2]: raise Conflict()',
     'if scope[2] != intent[0]: raise Conflict()'),
    ('accepted scope topic only', 'C03e', 'AssertionError',
     'if scope[2:4] != intent[:2]: raise Conflict()',
     'if scope[3] != intent[1]: raise Conflict()'),
    ('legacy variant entry framing', 'C04', 'AssertionError',
     'attempt_record = hashlib.sha256(B(body) + B(core_headers)).digest()',
     'attempt_record = hashlib.sha256(body + core_headers).digest()'),
    ('no handoff reopen', 'C05c', 'AssertionError',
     "if not proposed.issubset(row['open']): raise Hold()",
     "if not proposed.issubset(row['all_entries']): raise Hold()"),
    ('active fence attach', 'C05c', 'AssertionError',
     "if (not row['active'] or handoff in row['handoffs']",
     "if (handoff in row['handoffs']"),
    ('membership revision type', 'C06', 'AssertionError',
     'if not isinstance(revision, int) or revision <= self.revision or not nonce: raise Hold()',
     'if revision <= self.revision or not nonce: raise Hold()'),
    ('membership revision advance', 'C06', 'AssertionError',
     'if not isinstance(revision, int) or revision <= self.revision or not nonce: raise Hold()',
     'if not isinstance(revision, int) or not nonce: raise Hold()'),
    ('membership fence nonce present', 'C06', 'AssertionError',
     'if not isinstance(revision, int) or revision <= self.revision or not nonce: raise Hold()',
     'if not isinstance(revision, int) or revision <= self.revision: raise Hold()'),
    ('fresh fence nonce', 'C06', 'AssertionError',
     'if nonce in self.used_nonces: raise Conflict()',
     'if False: raise Conflict()'),
    ('present zero stays present', 'C08f', 'AssertionError',
     'if self.rows or reported is not None or self.present: raise Hold()',
     'if self.rows or reported is not None: raise Hold()'),
    ('compact row N attempt count', 'C08d', 'AssertionError',
     'reason_hash + checked_n(attempts)',
     "reason_hash + attempts.to_bytes(4, 'big')"),
    ('compact row ordinal bound', 'C08d', 'AssertionError',
     'if not isinstance(position, int) or position > 1000: raise Hold()',
     'if not isinstance(position, int): raise Hold()'),
    ('compact row position type', 'C08d', 'AssertionError',
     'if not isinstance(position, int) or position > 1000: raise Hold()',
     'if position > 1000: raise Hold()'),
    ('exhausted maximum type', 'C08h', 'AssertionError',
     'if not isinstance(maximum, int) or not 1 <= maximum <= 64: raise Hold()',
     'if not 1 <= maximum <= 64: raise Hold()'),
    ('exhausted maximum bounds', 'C08h', 'AssertionError',
     'if not isinstance(maximum, int) or not 1 <= maximum <= 64: raise Hold()',
     'if False: raise Hold()'),
    ('alias count bound', 'C11b', 'AssertionError',
     'if len(aliases) > 128: raise Hold()',
     'if False: raise Hold()'),
    ('replay-safe initialize', 'C11b', 'AssertionError',
     'if self.heads[key][:3] != candidate or self.initial_proofs[key] != proof: raise Conflict()',
     'if self.heads[key][:3] != candidate: raise Conflict()'),
    ('initialize anchor replay', 'C11b', 'AssertionError',
     'if self.heads[key][:3] != candidate or self.initial_proofs[key] != proof: raise Conflict()',
     'if self.initial_proofs[key] != proof: raise Conflict()'),
    ('closed duty reattach', 'C11b', 'AssertionError',
     'if duty in attachments and duty not in old[4]: raise Hold()',
     'if False: raise Hold()'),
    ('scoped refresh handle', 'C11b', 'Hold',
     'refreshed_handle = (partition, authority, tag, handle)',
     'refreshed_handle = handle'),
    ('effect expected key', 'C11c', 'AssertionError',
     'if fields[6] != expected_key: raise Hold()',
     'if False: raise Hold()'),
    ('effect commit binding', 'C11c', 'AssertionError',
     '(fields[4], fields[5], fields[11], fields[15], fields[16]) != (commit[2], commit[4], commit[7], commit[5], commit[6])',
     'False'),
    ('accepted log key conflict', 'C11d', 'AssertionError',
     'if log_key in self.logs and self.logs[log_key] != key: raise Conflict()',
     'if False: raise Conflict()'),
    ('drain count/latest pairing', 'C11f', 'AssertionError',
     'or (head[5] is not None) != (count is not None and count >= 1)',
     'or False'),
    ('nonempty terminal Evidence', 'C11g', 'AssertionError',
     'if not parse_evidence(evidence): raise Hold()',
     'parse_evidence(evidence)'),
    ('attestation key-ID bound', 'C01b', 'AssertionError',
     'if not isinstance(key_id, bytes) or not 1 <= len(key_id) <= ATTESTATION_KEY_ID_MAX: raise Hold()',
     'if not isinstance(key_id, bytes) or not key_id: raise Hold()'),
    ('attestation key-ID type', 'C01b', 'AssertionError',
     'if not isinstance(key_id, bytes) or not 1 <= len(key_id) <= ATTESTATION_KEY_ID_MAX: raise Hold()',
     'if not 1 <= len(key_id) <= ATTESTATION_KEY_ID_MAX: raise Hold()'),
    ('attestation maximum from claim framing', 'C01b', 'AssertionError',
     'ATTESTATION_KEY_ID_MAX = 738',
     'ATTESTATION_KEY_ID_MAX = 739'),
    ('destinationId U bounds', 'C01c', 'AssertionError',
     'if not isinstance(value, bytes) or not 1 <= len(value) <= 1024: raise Hold()  # Intent tags 0a/0b.',
     'if not isinstance(value, bytes): raise Hold()  # Intent tags 0a/0b.'),
    ('tag-12 discriminator', 'C01c', 'AssertionError',
     'or len(tag_12) < 2 or tag_12[0] not in (0, 1): raise Hold()',
     'or len(tag_12) < 2: raise Hold()'),
    ('tag-12 minimum length', 'C01c', 'AssertionError',
     'if not isinstance(tag_12, bytes) or len(tag_12) < 2 or',
     'if not isinstance(tag_12, bytes) or'),
    ('destinationId component bytes', 'C01c', 'AssertionError',
     'if not isinstance(value, bytes) or not 1 <= len(value) <= 1024: raise Hold()  # Intent tags 0a/0b.',
     'if not 1 <= len(value) <= 1024: raise Hold()  # Intent tags 0a/0b.'),
    ('tag-12 bytes type', 'C01c', 'AssertionError',
     'if not isinstance(tag_12, bytes) or len(tag_12) < 2 or',
     'if len(tag_12) < 2 or'),
    ('config reference nonempty address', 'C01c', 'AssertionError',
     'if size < 1 or size != len(address) or address not in immutable_store: raise Hold()',
     'if size != len(address) or address not in immutable_store: raise Hold()'),
    ('config reference prefix', 'C01c', 'AssertionError',
     'if not reference.startswith(CONFIG_REF_PREFIX) or len(reference)',
     'if len(reference)'),
    ('config reference size framing', 'C01c', 'AssertionError',
     'if size < 1 or size != len(address) or address not in immutable_store: raise Hold()',
     'if size < 1 or address not in immutable_store: raise Hold()'),
    ('config reference address readback', 'C01c', 'AssertionError',
     'if size < 1 or size != len(address) or address not in immutable_store: raise Hold()',
     'if size < 1 or size != len(address): raise Hold()'),
    ('publication ceiling order', 'C01d', 'AssertionError',
     'or not 1 << 30 <= tenant_ceiling <= deployment_ceiling < 1 << 63 or overhead < 0): raise Hold()',
     'or overhead < 0): raise Hold()'),
    ('publication overhead sign', 'C01d', 'AssertionError',
     'or not 1 << 30 <= tenant_ceiling <= deployment_ceiling < 1 << 63 or overhead < 0): raise Hold()',
     'or not 1 << 30 <= tenant_ceiling <= deployment_ceiling < 1 << 63): raise Hold()'),
    ('publication ceiling integer types', 'C01d', 'AssertionError',
     'if (not all(isinstance(value, int) for value in (tenant_ceiling, deployment_ceiling, overhead))',
     'if (False'),
    ('publication charge kind', 'C01d', 'AssertionError',
     "kind not in ('GlobalPin', 'LegacySideRecord', 'RetainedObject')",
     'False'),
    ('publication charge account', 'C01d', 'AssertionError',
     "if (not account or not owner or kind not in ('GlobalPin', 'LegacySideRecord', 'RetainedObject')",
     "if (not owner or kind not in ('GlobalPin', 'LegacySideRecord', 'RetainedObject')"),
    ('publication charge owner', 'C01d', 'AssertionError',
     "if (not account or not owner or kind not in ('GlobalPin', 'LegacySideRecord', 'RetainedObject')",
     "if (not account or kind not in ('GlobalPin', 'LegacySideRecord', 'RetainedObject')"),
    ('publication charge integer size', 'C01d', 'AssertionError',
     'or not isinstance(canonical_bytes, int) or canonical_bytes < 1): raise Hold()',
     'or canonical_bytes < 1): raise Hold()'),
    ('publication charge size', 'C01d', 'AssertionError',
     'or not isinstance(canonical_bytes, int) or canonical_bytes < 1): raise Hold()',
     '): raise Hold()'),
    ('typed capacity hold', 'C01d', 'Hold',
     'raise PublicationPinCapacityHold()',
     'raise Hold()'),
    ('charged account kept', 'C01d', 'Conflict',
     'if self.owners[owner][1:] != (kind, amount): raise Conflict()',
     'if self.owners[owner] != (account, kind, amount): raise Conflict()'),
    ('shared owner kind/amount', 'C01d', 'AssertionError',
     'if self.owners[owner][1:] != (kind, amount): raise Conflict()',
     'if False: raise Conflict()'),
    ('pin-CAS capacity charge', 'C02e', 'AssertionError',
     "        self.charge(self.account, b'pin:' + mid.encode('utf-8'), 'GlobalPin', pin_size(candidate))  # B1: at the pin CAS.",
     '        pass'),
    ('pin stored after capacity charge', 'C02e', 'AssertionError',
     "        self.charge(self.account, b'pin:' + mid.encode('utf-8'), 'GlobalPin', pin_size(candidate))  # B1: at the pin CAS.\n"
     '        self.by_id[mid] = candidate  # Created only after the exact charge succeeds.\n',
     '        self.by_id[mid] = candidate  # Created only after the exact charge succeeds.\n'
     "        self.charge(self.account, b'pin:' + mid.encode('utf-8'), 'GlobalPin', pin_size(candidate))  # B1: at the pin CAS.\n"),
    ('pin charge owner per MessageId', 'C02e', 'AssertionError',
     "self.charge(self.account, b'pin:' + mid.encode('utf-8'), 'GlobalPin'",
     "self.charge(self.account, b'pin:', 'GlobalPin'"),
    ('pin charge account', 'C02e', 'AssertionError',
     "self.charge(self.account, b'pin:'",
     "self.charge(b'tenant-capacity', b'pin:'"),
    ('pin size stand-in', 'C02e', 'AssertionError',
     '    return sum(4 + len(part) for part in (value, attestation, mode_bytes, *identity))',
     '    return 1'),
    ('pin size constant stand-in', 'C02e', 'AssertionError',
     '    return sum(4 + len(part) for part in (value, attestation, mode_bytes, *identity))',
     '    return 1645'),
    ('pin charge constant size', 'C02e', 'AssertionError',
     "'GlobalPin', pin_size(candidate))  # B1: at the pin CAS.",
     "'GlobalPin', 1645)  # B1: at the pin CAS."),
    ('pin charge kind', 'C02e', 'AssertionError',
     "b'pin:' + mid.encode('utf-8'), 'GlobalPin'",
     "b'pin:' + mid.encode('utf-8'), 'RetainedObject'"),
    ('pin owner namespace dropped', 'C02e', 'AssertionError',
     "b'pin:' + mid.encode('utf-8')",
     "mid.encode('utf-8')"),
    ('pin owner namespace replaced', 'C02e', 'AssertionError',
     "b'pin:' + mid.encode('utf-8')",
     "b'object:' + mid.encode('utf-8')"),
    ('A8 partial expected set', 'C02e', 'AssertionError',
     'if any(mid not in pin.by_id for mid in expected_members)',
     'if all(mid not in pin.by_id for mid in expected_members)'),
    ('A8 partial set last member only', 'C02e', 'AssertionError',
     'for mid in expected_members)',
     'for mid in expected_members[-1:])'),
    ('A8 partial set first member only', 'C02e', 'AssertionError',
     'for mid in expected_members)',
     'for mid in expected_members[:1])'),
    ('A8 partial set end members only', 'C02e', 'AssertionError',
     'for mid in expected_members)',
     'for mid in (expected_members[0], expected_members[-1]))'),
    ('A8 partial set prefix only', 'C02e', 'AssertionError',
     'for mid in expected_members)',
     'for mid in expected_members[:2])'),
    ('A8 partial set suffix only', 'C02e', 'AssertionError',
     'for mid in expected_members)',
     'for mid in expected_members[-2:])'),
    ('A8 partial set first five only', 'C02e', 'AssertionError',
     'for mid in expected_members)',
     'for mid in expected_members[:5])'),
    ('A8 partial set last five only', 'C02e', 'AssertionError',
     'for mid in expected_members)',
     'for mid in expected_members[-5:])'),
    ('A8 partial set all but last', 'C02e', 'AssertionError',
     'for mid in expected_members)',
     'for mid in expected_members[:999])'),
    ('pin charge floor', 'C02e', 'AssertionError',
     "'GlobalPin', pin_size(candidate))  # B1: at the pin CAS.",
     "'GlobalPin', max(pin_size(candidate), 1645))  # B1: at the pin CAS."),
    ('pin charge floor at smallest sized pin', 'C02e', 'AssertionError',
     "'GlobalPin', pin_size(candidate))  # B1: at the pin CAS.",
     "'GlobalPin', max(pin_size(candidate), 903))  # B1: at the pin CAS."),
    ('pin charge cap', 'C02e', 'AssertionError',
     "'GlobalPin', pin_size(candidate))  # B1: at the pin CAS.",
     "'GlobalPin', min(pin_size(candidate), 1652))  # B1: at the pin CAS."),
    ('pin charge cap at body bound', 'C02e', 'AssertionError',
     "'GlobalPin', pin_size(candidate))  # B1: at the pin CAS.",
     "'GlobalPin', min(pin_size(candidate), 128 * MIB))  # B1: at the pin CAS."),
    ('pin size cap', 'C02e', 'AssertionError',
     '    return sum(4 + len(part) for part in (value, attestation, mode_bytes, *identity))',
     '    return min(1652, sum(4 + len(part) for part in (value, attestation, mode_bytes, *identity)))'),
    ('exact pin charge size', 'C02e', 'AssertionError',
     "'GlobalPin', pin_size(candidate))  # B1: at the pin CAS.",
     "'GlobalPin', pin_size(candidate) + 4096)  # B1: at the pin CAS."),
    ('A8 revision zero needs every pin', 'C02e', 'AssertionError',
     "if any(mid not in pin.by_id for mid in expected_members): return 'CommandOutcomeHold'",
     "if False: return 'CommandOutcomeHold'"),
    ('A8 eventful expected set', 'C02e', 'AssertionError',
     'if not expected_members: raise Hold()',
     'if False: raise Hold()'),
    ('accepted member blocks Unknown resolution', 'C02e', 'AssertionError',
     "if history != ('Unknown',) or receipt == 'Unknown' or member_accepted: raise Conflict()",
     "if history != ('Unknown',) or receipt == 'Unknown': raise Conflict()"),
    ('retry after unresolved Unknown', 'C02e', 'AssertionError',
     "if not prior or any(history[-1] != 'Rejected' for _, history in prior): raise Hold()",
     'if not prior: raise Hold()'),
    ('retry without prior result', 'C02e', 'AssertionError',
     "if not prior or any(history[-1] != 'Rejected' for _, history in prior): raise Hold()",
     "if any(history[-1] != 'Rejected' for _, history in prior): raise Hold()"),
    ('closed receipt vocabulary', 'C02e', 'AssertionError',
     "if receipt not in ('Accepted', 'Rejected', 'Unknown'): raise Hold()",
     'if False: raise Hold()'),
    ('unresolved Unknown replay holds', 'C02e', 'AssertionError',
     "if history[-1] == 'Unknown': raise Hold()",
     'if False: raise Hold()'),
    ('single reconciliation of Unknown', 'C02e', 'AssertionError',
     "if history != ('Unknown',) or receipt == 'Unknown' or member_accepted: raise Conflict()",
     'if False: raise Conflict()'),
    ('accepted member blocks new attempt', 'C02e', 'Hold',
     "if receipt != 'Unknown' and member_accepted: raise Conflict()",
     'if False: raise Conflict()'),
    ('contiguous attempt ordinal', 'C02e', 'AssertionError',
     "if attempt != len(previous) + 1 or (previous and previous[-1][1][-1] != 'Rejected'): raise Hold()",
     'if False: raise Hold()'),
    ('operation nonce uniqueness', 'C02e', 'AssertionError',
     'if nonce in nonces: raise Conflict()',
     'if False: raise Conflict()'),
    ('Unknown is a hold', 'C02e', 'AssertionError',
     "if receipt == 'Unknown': raise Hold()",
     'if False: raise Hold()'),
    ('typed N integer', 'C02b', 'AssertionError',
     'if not isinstance(value, int) or not -(1 << 63) <= value < 1 << 63: raise Hold()',
     'if not -(1 << 63) <= value < 1 << 63: raise Hold()'),
    ('renewal result generation type', 'C02b', 'AssertionError',
     'or not isinstance(resulting_generation, int)',
     'or False'),
    ('canonical attestation re-encode', 'C02c', 'AssertionError',
     'if not attestation or base64.b64encode(attestation) != encoded: raise Conflict()',
     'if not attestation: raise Conflict()'),
    ('typed attestation decode failure', 'C02c', 'AssertionError',
     'except (ValueError, binascii.Error): raise Conflict()',
     'except ZeroDivisionError: raise Conflict()'),
    ('typed Structured decode failure', 'C02c', 'AssertionError',
     'except (ValueError, KeyError, TypeError, AttributeError, binascii.Error): raise Conflict()',
     'except (ValueError, KeyError, TypeError, binascii.Error): raise Conflict()'),
    ('exclusive quarantine decision', 'C03', 'AssertionError',
     "if route in self.decisions and self.decisions[route] != ('Quarantined', proof): raise Conflict()",
     'if False: raise Conflict()'),
    ('filter input version type', 'C03c', 'AssertionError',
     'if not isinstance(version, int) or not 1 <= version <= 1024: raise Hold()',
     'if not 1 <= version <= 1024: raise Hold()'),
    ('selector language', 'C03c', 'AssertionError',
     "or language != 'HX-EV-SELECTOR-1' or not 1 <= len(rows) <= 64): raise Hold()",
     'or not 1 <= len(rows) <= 64): raise Hold()'),
    ('selector row count', 'C03c', 'AssertionError',
     "or language != 'HX-EV-SELECTOR-1' or not 1 <= len(rows) <= 64): raise Hold()",
     "or language != 'HX-EV-SELECTOR-1'): raise Hold()"),
    ('accepted scope arity', 'C03e', 'AssertionError',
     'if len(scope) != 7 or len(intent) not in (4, 5): raise Hold()',
     'if len(intent) not in (4, 5): raise Hold()'),
    ('accepted intent arity', 'C03e', 'AssertionError',
     'if len(scope) != 7 or len(intent) not in (4, 5): raise Hold()',
     'if len(scope) != 7: raise Hold()'),
    ('reference-form accepted intent', 'C03e', 'Hold',
     'if len(scope) != 7 or len(intent) not in (4, 5): raise Hold()',
     'if len(scope) != 7 or len(intent) != 4: raise Hold()'),
    ('compact row attempt bound', 'C08d', 'AssertionError',
     'if not isinstance(attempts, int) or not 1 <= attempts <= maximum or len(final_receipt) != 32: raise Hold()',
     'if not isinstance(attempts, int) or len(final_receipt) != 32: raise Hold()'),
    ('compact row receipt width', 'C08d', 'AssertionError',
     'if not isinstance(attempts, int) or not 1 <= attempts <= maximum or len(final_receipt) != 32: raise Hold()',
     'if not isinstance(attempts, int) or not 1 <= attempts <= maximum: raise Hold()'),
    ('absent pre-send proof', 'C08e', 'AssertionError',
     'if not isinstance(proof, tuple) or len(proof) != 6: raise Hold()',
     'if False: raise Hold()'),
    ('proposal proof root', 'C08g', 'AssertionError',
     'if not proof_root or not broker_fence or not members: raise Hold()',
     'if not broker_fence or not members: raise Hold()'),
    ('proposal broker fence', 'C08g', 'AssertionError',
     'if not proof_root or not broker_fence or not members: raise Hold()',
     'if not proof_root or not members: raise Hold()'),
    ('proposal members present', 'C08g', 'AssertionError',
     'if not proof_root or not broker_fence or not members: raise Hold()',
     'if not proof_root or not broker_fence: raise Hold()'),
    ('refresh requires scoped handle', 'C11b', 'AssertionError',
     'if not cas_receipt or refreshed_handle not in self.handles: raise Hold()',
     'if not cas_receipt: raise Hold()'),
    ('effect commit UTC width', 'C11c', 'AssertionError',
     'if not isinstance(utc, bytes) or len(utc) != 8: raise Hold()  # Commit tag 09 is Q.',
     'if False: raise Hold()  # Commit tag 09 is Q.'),
    ('effect commit UTC bytes', 'C11c', 'AssertionError',
     'if not isinstance(utc, bytes) or len(utc) != 8: raise Hold()  # Commit tag 09 is Q.',
     'if len(utc) != 8: raise Hold()  # Commit tag 09 is Q.'),
    ('effect commit record hash', 'C11c', 'AssertionError',
     'if (commit[1] != fields[10]',
     'if (False'),
    ('terminal branch 32-byte framing', 'C11e', 'AssertionError',
     'framed(tenant) + f_b32(scope) + f_b32(head)).digest()',
     'framed(tenant) + scope + head).digest()'),
    ('drain count sign', 'C11f', 'AssertionError',
     'or (count is not None and count < 0)',
     'or False'),
]
assert len(MUTATIONS) == 176 and len({row[0] for row in MUTATIONS}) == len(MUTATIONS)
for name, family, exception, old, new in MUTATIONS:
    assert model.count(old) == 1, f'{name}: target must occur exactly once'
    mutated = subprocess.run(['python3', '-'], input=model.replace(old, new), capture_output=True, text=True)
    errors = [line for line in mutated.stderr.splitlines() if line.strip()]
    died = errors[-1].split(':', 1)[0] if errors else ''
    assert mutated.returncode != 0, f'{name}: mutation escaped every guard'
    assert mutated.stdout.splitlines() == EXPECTED[:labels.index(family)], f'{name}: did not die in {family}'
    assert died == exception, f'{name}: died by {died!r}, expected {exception}'
    print(f'REJECTED: {name} in {family} by {exception}')
print(f'{len(MUTATIONS)} guard mutations rejected, each in its owning family')
PY
```

It must exit zero, print `42 model families passed with unique labels`, one `REJECTED:` line per mutation and finally `176 guard mutations rejected, each in its owning family`. C01c compares the destination-ID known answers with fixed literals, recomputed independently with `sha256sum`; C08c compares the complete segment bytes and SHA-256 with its fixed literals; C11g compares the fixed terminal-root digest. An encoder-width, framing or source-order change therefore cannot regenerate its own expected answer.

Then run the documentation-integrity check. It compares against the recorded `baseline_commit`, not `HEAD`, so it gives the same answer before and after the story is committed. It pins the SHA-256 of the approved frozen block, which now carries the owner's 2026-09-29 routing decision. It names every other path changed after the baseline, each labelled with its commits. This story's own ledger and sprint-row bookkeeping and automation's gitlink bumps are admitted by the path list alone. The planning artifacts, evidence, deploy note, guides, runtime and test files that other owners changed are checked by commit attribution: each must have no worktree change against `HEAD`, and every commit that `git log BASELINE..HEAD` lists for them under git's default history simplification must be one of the six named other-owner commits, compared by full hash. That simplification lists only the commits that explain the paths' current content, so a clean merge that brings in a named commit passes, while a story edit to one of those files fails whether it is uncommitted, committed, on a merged side or inside a merge commit. The script is point-in-time evidence for this story's baseline range, and two later changes make it fail without any story fault. A path change outside `STORY | OWNER_AUTOMATION`, such as another story's file, a new gitlink bump or an unnamed `src`/`tests` edit, requires re-pinning the path list. A new commit that touches a named other-owner path, such as another owner's later `AggregateActor.cs` change, requires adding its full hash to `OTHER_OWNER_COMMITS` after confirming it is another owner's commit, and adding any new path it touches to `OTHER_OWNER`. Neither failure is fixed by editing the story. Any other changed path, any protected-artifact or unnamed runtime/test/deploy/docs change, a broken link, a whitespace error or a missing `UNAPPROVED` receipt fails it.

```sh
set -eu
python3 - <<'PY'
from pathlib import Path
import hashlib
import re
import subprocess

BASELINE = 'e29b44a2d185b01ddafe534672153308285b4444'
FROZEN_SHA256 = '31b357f59c13c76b77ed946584c9510093e459bd4db13b0a8c5b7e64c95a6b96'
root = '_bmad-output/implementation-artifacts/'
candidate = Path(root + 'spec-6-5c-publication-subscription-and-rollout.md')
record = Path(root + 'spec-6-5c-publication-subscription-and-rollout-2.md')
STORY = {candidate.as_posix(), record.as_posix()}
BOOKKEEPING = {  # This story's ledger and sprint row and automation's gitlink bumps; admitted by the path list alone.
    root + 'deferred-work.md',     # story ledger: owner-routed pass-15 defers (801f3e52), this story's pass-16
                                   # D1-D19 (72c5814c), pass-17 defers (59ac4a8e); pass-17 resolutions, pass-18 D1/D2
                                   # and the D17 evidence correction (d598ddbf, rebased from 17ccbed5); pass-19 defers
                                   # and D17 addendum (cc79c03a, rebased from 36c29e03); pass-19 round's pass-18
                                   # heading; pass-20 AA2 addendum; pass-21 AA2 citation fix, second AA2 addendum
                                   # and D15 addendum
    root + 'sprint-status.yaml',   # story status row: 95fb1eff in-progress, 72c5814c review, 59ac4a8e in-progress,
                                   # d598ddbf review (pass-17 round and pass-18 closure), cc79c03a in-progress (pass-19
                                   # reopen), and any later closure flip of this row
    'references/Hexalith.AI.Tools',        # automation gitlink bump: 3902ee0e
    'references/Hexalith.Builds',          # automation gitlink bump: cc79c03a
    'references/Hexalith.FrontComposer',   # automation gitlink bumps: 3902ee0e, bc747f70, 801f3e52, 788c62f2, cc79c03a
    'references/Hexalith.Memories',        # automation gitlink bump: 3902ee0e
    'references/Hexalith.Tenants',         # automation gitlink bumps: 3902ee0e, bc747f70, 87e5b565, 788c62f2
}
OTHER_OWNER_COMMITS = {  # Every other owner's commit after the baseline, by full hash.
    '4fcb2b5c913045a71ba8587560217e34f271a1dd',  # McpCli course correction
    '489e5d76253f68c6cf53c443aa8755ad059e621e',  # rollback-probe evidence
    '33688a83d658b760b66d9257d36b394f53805cfb',  # trusted-effect and app-channel token runtime, tests and guides
    '7509d95202d917303cd8761f4097ff11f9be1e52',  # security guides
    '771269ae9ba03357150b1deec8ee4b6e48f688f5',  # trusted-effects documentation
    'f378afdb7cdeec85144fffc20dd9a13a9775bf85',  # Dapr internal authentication and readiness runtime, tests and guides
}
OTHER_OWNER = {  # Paths only OTHER_OWNER_COMMITS may change; checked by commit attribution below.
    *('_bmad-output/planning-artifacts/' + name for name in (  # 4fcb2b5c
        'architecture.md', 'epics.md', 'prd.md')),
    *(root + 'evidence/6-1-p1r-3108/' + name for name in (  # 489e5d76
        'README.md', 'rollback-probe/NuGet.Config', 'rollback-probe/Program.cs', 'rollback-probe/README.md',
        'rollback-probe/v3108/Probe.csproj', 'rollback-probe/v370/Probe.csproj')),
    'deploy/README.md',  # 771269ae
    *('docs/guides/' + name for name in (  # 33688a83 (first four), 7509d952 (next two), 771269ae (last two);
                                          # f378afdb (first four and last)
        'deployment-azure-container-apps.md', 'deployment-docker-compose.md', 'deployment-kubernetes.md',
        'troubleshooting.md', 'security-model.md', 'upgrade-path.md', 'configuration-reference.md',
        'trusted-effects.md')),
    *('src/Hexalith.EventStore' + name for name in (  # 33688a83; f378afdb (AggregateActor, the retention policy
                                                    # interface and DaprInternalAuthenticationHandler)
        '.Server/Actors/AggregateActor.cs', '.Server/Actors/IdempotencyChecker.cs',
        '.Server/Actors/IdempotencyTenantLifecycleActor.cs', '.Server/Actors/TrustedEffectAggregateErasure.cs',
        '.Server/Commands/TrustedEffectAdmissionPolicy.cs', '.Server/Commands/TrustedEffectRetentionGate.cs',
        '.Server/Commands/ITrustedEffectJointRetentionPolicy.cs',
        '.Server/Events/AggregateMetadata.cs', '/Authentication/DaprAppChannelTokenValidator.cs',
        '/Authentication/DaprInternalAuthenticationHandler.cs', '/Authentication/JwtTrustedEffectDelegationVerifier.cs',
        '/Controllers/TrustedEffectsController.cs', '/HealthChecks/DaprAppChannelTokenHealthCheck.cs',
        '/HealthChecks/HealthCheckBuilderExtensions.cs', '/Program.cs')),
    *('tests/Hexalith.EventStore.' + name for name in (  # 33688a83; f378afdb (five of these and the readiness host)
        'Contracts.Tests/Effects/EffectIdentityCodecTests.cs',
        'Contracts.Tests/Packaging/TrustedEffectPackageContractTests.cs',
        'Server.Tests/Actors/IdempotencyTenantLifecycleActorTests.cs',
        'Server.Tests/Actors/TrustedEffectAggregateErasureTests.cs',
        'Server.Tests/Actors/TrustedEffectJointOffboardingTests.cs', 'Server.Tests/Actors/TrustedEffectReceiptTests.cs',
        'Server.Tests/Authentication/DaprInternalAuthenticationHandlerTests.cs',
        'Server.Tests/Authentication/JwtTrustedEffectDelegationVerifierTests.cs',
        'Server.Tests/Commands/ConfiguredTrustedEffectCommandAuthorityTests.cs',
        'Server.Tests/Commands/TrustedEffectAdmissionPolicyTests.cs',
        'Server.Tests/Commands/TrustedEffectGatewayProofTests.cs',
        'Server.Tests/Commands/TrustedEffectRetentionGateTests.cs',
        'Server.Tests/Controllers/CommandsControllerTrustedEffectNamespaceTests.cs',
        'Server.Tests/Controllers/TrustedEffectsControllerTests.cs', 'Server.Tests/Events/AggregateMetadataTests.cs',
        'Server.Tests/HealthChecks/HealthCheckRegistrationTests.cs',
        'Server.Tests/HealthChecks/AppChannelTokenReadinessHostTests.cs')),
}
OWNER_AUTOMATION = BOOKKEEPING | OTHER_OWNER  # Every path outside the two story files that changed after the baseline.
PROTECTED = [root + name for name in (
    'spec-event-versioning-upcasting.md', 'story-6-5-review-triage.md', 'story-6-5-design-notes.md',
    'spec-6-5a-event-contract-writer-and-migration-evidence.md',
    'spec-6-5b-verified-read-replay-and-projection.md')]

def git(*args):
    return subprocess.run(['git', *args], check=True, capture_output=True, text=True).stdout

record_text = record.read_text(encoding='utf-8')
assert re.search(r"^baseline_commit: '([0-9a-f]{40})'$", record_text, re.MULTILINE).group(1) == BASELINE
assert git('cat-file', '-t', BASELINE).strip() == 'commit'
frozen = re.findall(r'<frozen-after-approval.*?</frozen-after-approval>', record_text, re.DOTALL)
assert len(frozen) == 1 and hashlib.sha256(frozen[0].encode('utf-8')).hexdigest() == FROZEN_SHA256
links = [target.split('#', 1)[0] for target in
         re.findall(r'\[[^]]+\]\(([^)]+)\)', candidate.read_text(encoding='utf-8'))]
local = [target for target in links if target and '://' not in target]
missing = [target for target in local if not (candidate.parent / target).resolve().exists()]
assert len(local) == 24 and not missing, (len(local), missing)
changed = set(git('diff', '--name-only', BASELINE).splitlines())
assert STORY <= changed, sorted(STORY - changed)
assert changed <= STORY | OWNER_AUTOMATION, sorted(changed - STORY - OWNER_AUTOMATION)
subprocess.run(['git', 'diff', '--quiet', BASELINE, '--', *PROTECTED, 'src', 'tests', 'deploy', 'docs',
                *(':(exclude)' + path for path in sorted(OTHER_OWNER))], check=True)
subprocess.run(['git', 'diff', '--quiet', 'HEAD', '--', *sorted(OTHER_OWNER)], check=True)  # No uncommitted edit.
# Default history simplification lists only the commits that explain these paths' current content: a clean merge
# matches the parent it took them from and is not listed; a story edit on either side or in a merge still is.
touching = set(git('log', '--format=%H', BASELINE + '..HEAD', '--', *sorted(OTHER_OWNER)).split())
assert touching <= OTHER_OWNER_COMMITS, sorted(touching - OTHER_OWNER_COMMITS)
subprocess.run(['git', 'diff', '--check', BASELINE, '--', *sorted(STORY)], check=True)
assert 'ApprovalEvidence: UNAPPROVED' in Path(PROTECTED[0]).read_text(encoding='utf-8')
print('baseline and frozen digest match; 24 relative links resolve; only story and named owner/automation paths changed; '
      'protected artifacts and unnamed runtime/tests/deploy/docs unchanged; named other-owner paths changed only by '
      'their named commits; AD-13 UNAPPROVED')
PY
```

It must print its single success line. Current runtime tests establish only the inventory's present behavior; they do not validate this future contract. Production provider, broker and injected-crash vectors in C7 remain unexecuted, so no activation-readiness conclusion is permitted. Record exact local results and independent review findings in the separate 6.5c execution record.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R1 — FR33 in the approved v6 planning sources.
- R3 — NFR7 in the approved v6 planning sources.
