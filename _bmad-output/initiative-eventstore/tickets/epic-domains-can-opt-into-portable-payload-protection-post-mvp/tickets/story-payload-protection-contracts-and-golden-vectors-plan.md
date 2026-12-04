---
title: Payload-protection contracts and golden vectors
type: feature
created: '2026-09-13'
status: done
route: dispatch
review_loop_iteration: 0
baseline_commit: dfc0ac557c43363159b55bffb4d40feceab1f787
context:
- _bmad-output/initiative-eventstore/archive-v6/implementation/epic-8-context.md
- _bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md
- docs/brownfield/development-guide.md
ticket: 2
v6_key: 8-2-payload-protection-contracts-and-golden-vectors
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Epic 8 lacks additive public contracts and independently reproducible vectors for one byte-exact `pdenc-v2` protocol. Story 8.1 authorizes this work only after exact digest and source-compatibility preflight.

**Approach:** Reopen Story 8.1 to approve the missing signatures; then add the contracts/defaults and synthetic fixtures, verify them with Node.js, Python, and .NET, and bind the evidence.

**Decision:** Amend Story 8.1 before source work to freeze the snapshot-carrier, completion-context, and default-overload API and obtain approval for its replacement digest.

## Boundaries & Constraints

**Always:** Treat digest `0f841d5a72a0d0b10fa42a7e765b7282a810f3a5a2aa2b41da2001d17a054ae7` as superseded only after replacement approval; block source until then. Preserve provider behavior, cancellation, v1 contracts, neutral dependencies, documented types, stable fixtures, bounded diagnostics, vector ownership, and exact evidence.

**Never:** Implement engine/backend/Server behavior; change topology, packability, the 14-package manifest, Parties, external resources, persisted data, or G5; expose sensitive data; invent a public signature; retain or claim authorization from the superseded digest after normative bytes change.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|---------------|----------------------------|----------------|
| Existing provider | Implements today's abstract members | Compiles/runs unchanged | Cancellation and conservative typed fallback remain |
| Context-aware call | Trusted identity and approved context | Override receives context losslessly | Invalid context cannot claim v2 |
| Golden/vector input | G-001, NIST, mutation, or future-owned case | Three toolchains agree; owned cases are exact and future cases stay gated | Drift, leak, or simulated proof fails |

</frozen-after-approval>

## Code Map

- `_bmad-output/implementation-artifacts/spec-shared-payload-protection-engine.md` -- immutable authority: sections 1, 6–9, 14–16, Appendix A, and approval packet.
- `src/Hexalith.EventStore.Contracts/Security/IEventPayloadProtectionService.cs:10` -- preserve all current members; add only authorized defaults.
- `src/Hexalith.EventStore.Contracts/Security/EventStorePayloadProtectionMetadata*.cs` and `UnreadableProtectedDataReason.cs` -- unchanged v1/fail-closed contracts to reuse.
- `src/Hexalith.EventStore.Server/Events/NoOpEventPayloadProtectionService.cs` and `src/Hexalith.EventStore.Testing/Fakes/FakeUnreadableProtectionService.cs` -- unchanged compatibility probes.
- `tests/Hexalith.EventStore.Contracts.Tests/Security` -- home for API, serialization, default-method, cancellation, vector/hash, mutation, and no-leak tests.
- `scripts/validate-consumer-package-references.py` and `tools/release-packages.json` -- existing package-only gate; manifest stays byte-identical.

## Tasks & Acceptance

**Execution:**
- [x] `_bmad-output/implementation-artifacts/evidence/story-8-2/` -- bind pre-edit HEAD/worktree, digest/approval, Contracts hashes/API inventory, baseline diff, and manifest hash; halt on incompatible drift.
- [x] Story 8.1 authority and sprint artifacts -- freeze the missing APIs, recompute the digest, supersede old approval, and block until replacement approval.
- [x] `src/Hexalith.EventStore.Contracts/Security/*.cs` -- after renewed approval, add the approved policy, erasure, occurrence, snapshot, and completion contracts, one documented type per file.
- [x] `IEventPayloadProtectionService.cs` -- add authorized context defaults without changing old members or dropping v2 context.
- [x] `tests/Hexalith.EventStore.Contracts.Tests/Security/Fixtures/PayloadProtectionV2/` and `scripts/payload-protection/` -- add atomic/derived fixtures, V001–V138 ownership, regeneration, and independent verifiers.
- [x] `PayloadProtectionV2ContractTests.cs` -- prove API shape, bounds, round trips, goldens, mutations, cancellation, compatibility, and no-leak behavior.
- [x] `_bmad-output/initiative-eventstore/archive-v6/implementation/8-2-payload-protection-contracts-and-golden-vectors.md` -- bind hashes/commands/results/limitations and keep Story 8.3 blocked until named approvals.

**Acceptance Criteria:**
- Given the frozen ADR and source, when preflight runs, then digest, authorization, compatibility, API inventory, and manifest checks pass before source edits.
- Given old providers, when source/package builds run, then behavior is unchanged and public differences are additive.
- Given approved context, when new APIs run, then overrides receive it exactly and defaults never claim v2, fabricate identity, suppress cancellation, or leak.
- Given checked-in fixtures, when three toolchains run, then exact goldens/hashes pass and future-owned vectors remain gated.
- Given completion, when all focused and package gates pass, then evidence is content-bound and Story 8.3 stays blocked pending explicit authorization.

## Implementation Notes

- Preflight evidence is captured under
  `_bmad-output/implementation-artifacts/evidence/story-8-2/`; current
  Contracts/Security bytes match approved historical source and the release
  manifest remains the exact 14-package baseline.
- Story 8.1 is reopened. Its replacement normative digest is
  `de9ba8866fd98a480629890ee2b89a492fbad96d4d5a927388e6aaa0fdd72b4e`
  at EventStore source `dfc0ac557c43363159b55bffb4d40feceab1f787`.
- The amendment freezes `ProtectedSnapshotPayloadV2`, completion context and
  persistence outcome, event/snapshot write wrappers, and six additive service
  defaults. Legacy defaults delegate only non-v2 operations; v2 cannot pass
  without an overriding implementation and exact completion context.
- `AR-20260801-01` is superseded for the new bytes. Jérôme Piquot confirmed
  `AR-20260913-01` at `2026-09-13T12:31:46Z` in all seven mandatory roles for
  the exact replacement digest/source, accepted the additive API and documented
  residual risks, and reported no open material finding. Source work is now
  authorized within the frozen Story 8.2 boundary.

## Spec Change Log

- 2026-09-13: Completed pre-amendment source/digest/manifest inventory and
  prepared the approved Option A normative amendment; implementation paused at
  the replacement content-bound approval gate.
- 2026-09-13: Recorded `AR-20260913-01`; Story 8.1 returned to done and Story
  8.2 implementation resumed against the unchanged replacement digest.
- 2026-09-13: Added the approved additive contracts and service defaults,
  synthetic golden/control fixtures, V001–V138 ownership ledger, and independent
  Node.js, Python, and .NET verification. All focused, full Contracts, solution
  build, 14-package, and isolated-consumer gates passed. Story 8.2 is ready for
  independent review; Story 8.3 remains explicitly predecessor-gated.
- 2026-09-13: Triaged all 36 independent-review findings individually: 30 were
  patched, 4 were disproved, one low wording concern was rejected because its
  proposed fix contradicted authority/edited the reviewed spec, and one
  pre-existing diagnostic-format issue was deferred. Reverification passed 31 focused and
  2,018 full Contracts tests, the solution build, both independent verifiers,
  all 14 package checks, and all isolated consumers.
- 2026-09-14: Recorded Jérôme Piquot's final acceptance of the exact reviewed
  Story 8.2 evidence and explicit authorization for Story 8.3 as
  `AR-20260914-01`. Story 8.2 moved to done; Story 8.3 remains unstarted and
  later successors remain predecessor/evidence gated.

## Review Triage Log

| Finding | Verdict | Evidence and route |
| --- | --- | --- |
| blind-01 | high | The replacement packet omitted the section 17.5 evidence-reference field, which made authorization traceability incomplete. Patched the detached record with content hashes and packet references. |
| blind-02 | high | The replacement packet named the roles but omitted the re-review method and prior independent toolchain output it re-bound. Patched it to record the exact method, versions/output hash, unchanged-vector basis, and explicit no-rerun qualification. |
| blind-03 | medium | A null `eventTypeName` bypassed the optional ordinal comparison and could reach a legacy provider. Patched both context-aware event defaults to reject null/whitespace before occurrence validation. |
| blind-04 | low | The protect defaults do call old providers before rejecting a v2 result, but this is the exact approved section 9 algorithm; unlike unprotect, the input format/carrier is not specified as a pre-delegation protect guard. Rejected because the proposed change would contradict authority and the remaining wording concern would edit the spec under review. |
| blind-05 | medium | G-001 inputs and outputs were mutually editable within one fixture. Patched all three implementations to pin the approved fixture SHA-256 and recompute/assert the approved normative digest. |
| blind-06 | medium | V002 decrypted locally assembled fields instead of parsing the fixture envelope. Patched all three implementations to canonical-decode, parse, validate, and decrypt the envelope fields. |
| blind-07 | medium | The NIST fixture's source/profile/reference values were not independently pinned. Patched all three implementations with the approved fixture hash plus exact source, profile, key, IV, and tag assertions. |
| blind-08 | medium | Manifest iteration accepted omissions, duplicates, extras, and escaping paths. Patched exact path allowlists, uniqueness, and repository/output containment checks. |
| blind-09 | medium | Numeric coverage alone did not bind future ownership metadata. Patched the full ownership-file hash plus digest, registry, bounded ranges, and exact executed/predecessor-gated state checks; the hash pins owners, tiers, sections, and tokens too. |
| blind-10 | medium | The built output proved the `RecursiveDir` target duplicated source directories and tests read the checkout. Patched flat fixture targets, copied verifier/spec inputs, and made .NET tests consume only `AppContext.BaseDirectory` copies. |
| blind-11 | medium | The reflection test located six methods without excluding extra context members or pinning return/parameter/default/nullability shape. Patched exact discovery, signature, optional-token, and nullability assertions. |
| blind-12 | medium | Several new public contract shapes were only compile-probed. Patched constructor/property/interface method and default-member reflection inventories. |
| blind-13 | medium | Cancellation precedence covered only event unprotect. Patched one test to exercise all six defaults with canceled tokens and otherwise invalid arguments, while proving no legacy call occurs. |
| blind-14 | medium | Combined v2 signals masked loss of one recognition branch. Patched format-only, scheme-only, carrier-only, and snapshot result/metadata-only matrices. |
| blind-15 | medium | The no-leak scan omitted `PayloadErasureStateRequest` and used unrelated occurrence canaries. Patched distinct request/key and occurrence/type canaries. |
| blind-16 | medium | The recorded full test used `--no-build` without a directly tied preceding build. Patched verification to build and run through one `dotnet test --project ... --no-restore` command and refreshed evidence after execution. |
| blind-17 | false | Standard CI invocation is not a Story 8.2 acceptance requirement: the two independent commands are explicit story gates and were executed. The separately valid clean-environment dependency concern is tracked as verification-other-01 and patched. |
| verification-01 | false | The search correctly proves normal CI does not execute the scripts, but the frozen acceptance criterion requires the three toolchains to run as explicit story commands, not integration into the repository's standard lane. |
| verification-02 | medium | Fixture-to-fixture digest agreement did not bind the approved authority. Patched Node/Python digest recomputation and .NET copied-authority recomputation; every fixture digest is asserted against the approved value. |
| verification-03 | medium | Non-executed ownership states could be renamed while the 135 count stayed green. Patched exact state assertions for every bounded assignment. |
| verification-04 | medium | Combined v2 inputs left each fail-closed predicate independently unproved. Patched a signal-isolation matrix for event and snapshot reads and snapshot protection results. |
| verification-05 | medium | Legacy event delegation tests did not capture arguments. Patched identity, event object, type, byte-array, format, result, and cancellation-token preservation assertions. |
| verification-06 | medium | `PayloadErasureStateRequest` was absent and occurrence fields lacked own canaries in diagnostic tests. Patched both paths with distinct sensitive values. |
| verification-07 | medium | Five cancellation-first defaults were uncovered. Patched all six defaults in a single precedence test with invalid inputs. |
| verification-other-01 | low | Python `cryptography` was not reproducibly declared. Patched a `requirements.txt` pin for validated version `46.0.5`, documented installation, and included its hash in the manifest. |
| edge-01 | medium | Same null event-type defect as blind-03; independently retained and patched in both event defaults. |
| edge-02 | false | The public occurrence contract is intentionally constructed by trusted EventStore storage context; constructor visibility cannot establish caller trust, and Story 8.3 owns cryptographic use validation. |
| edge-03 | medium | `PayloadProtectionWriteResult` allowed v2/context disagreement despite the explicit section 9 invariant. Patched construction to require a context exactly for v2 format/scheme results. |
| edge-04 | medium | `SnapshotProtectionWriteResult` had the same invariant gap for carrier/scheme results. Patched construction and all four valid/invalid combinations. |
| edge-05 | medium | Same future-state gap as verification-03; independently retained and covered by exact state/hash assertions. |
| edge-06 | medium | Same normative-binding gap as verification-02; independently retained and covered by digest recomputation and approved literal checks. |
| edge-07 | medium | Same manifest-shape gap as blind-08; independently retained and covered by exact unique contained paths. |
| edge-08 | low | An extreme or overflowing ownership range could hang/exhaust a verifier before coverage comparison. Patched `1 <= first <= last <= 138` guards before expansion in all three implementations. |
| edge-09 | medium | Same NIST source/profile gap as blind-07; independently retained and covered by exact profile/reference assertions. |
| edge-10 | false | The approved contracts specify value semantics and assign parser/engine enforcement to Story 8.3; Story 8.2 must not invent constructor guards. Exact constructor/property/interface shapes and enum bounds are now pinned. |
| edge-11 | medium | Logging an unreadable outcome can expose its retained sensitive-by-default metadata key alias. The generated formatting root cause predates Story 8.2 and changing existing v1 contracts is excluded, so appended a deferred-work entry for a separately authorized compatibility fix. |

## Design Notes

Baseline `b200305978577530ee2e6ba9e92b886d26dc6f6f` and HEAD `dfc0ac557c43363159b55bffb4d40feceab1f787` have identical `Contracts/Security` source; the manifest hash remains `6b0b70b856839d4117bcd969f6a2de0093c477c109cb79f3f2882b1f05effcae`. Later epic wording introduced the missing signatures; the selected route resolves them in a newly approved normative amendment before implementation.

## Verification

**Commands:**
- Story 8.1 section 1.2 digest command before and after amendment -- expected: baseline first, then a distinct replacement digest with LF/no-BOM checks and matching renewed approval.
- `node scripts/payload-protection/verify-golden-vectors.mjs` -- expected: exact atomic/derived hashes and NIST control pass.
- `python3 scripts/payload-protection/verify-golden-vectors.py` -- expected: independently reconstructed bytes/hashes match.
- `dotnet test --project tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Release --no-restore --minimum-expected-tests 2018` -- expected: rebuild tested content and pass all 2,018 tests.
- `dotnet build Hexalith.EventStore.slnx --configuration Release -m:1` -- expected: warnings-as-errors build passes.
- Release pack plus NuGet/package-consumer validators in a temporary directory -- expected: exactly 14 provider-neutral packages validate.


## Migrated epic acceptance criteria

**Given** Story 8.2 activation is requested
**When** its preflight runs against the working baseline
**Then** the Story 8.1 normative markers, LF/no-BOM rule, SHA-256, fixture references, `AR-20260913-01` identities/roles/disposition, and `story_8_2_authorized` state match exactly, while current EventStore public/source/package identities and preservation seams are recorded and compared with the approved baseline
**And** a digest mismatch, altered normative byte, missing approval, incompatible drift, unresolved ambiguity, or working-tree uncertainty blocks code and returns the affected decision to the ADR rather than selecting a default.

**Given** the existing Contracts security surface is inventoried
**When** additive API design is reviewed
**Then** every existing type/member, default-interface behavior, nullability, serialization shape, reason code, metadata bound, source/package consumer, fake/no-op provider, and compatibility test is mapped to retain, extend, or explicitly leave unchanged
**And** no existing provider/consumer is forced to implement new members, reference an engine/backend package, change current no-op behavior, reinterpret v1 metadata, or adopt a breaking binary/source/serialization contract.

**Given** the frozen Story 8.1 policy and erasure seams are implemented
**When** `src/Hexalith.EventStore.Contracts/Security` is inspected
**Then** one public type per file provides the exact approved `PersonalDataAttribute`, `PayloadProtectionPayloadKind`, `PersonalDataPolicyDecision`, `PersonalDataPolicyContext`, `IPersonalDataPolicy`, `PayloadErasureState` types, `IErasureStateProvider`, and selected stable v2 event/snapshot context, carrier, and completion contracts with documented ownership, bounds, nullability, cancellation, and typed outcomes
**And** the types contain no Azure/DAPR/Server/domain/UI dependency, legal-policy default, provider implementation detail, plaintext/key field, parallel lifecycle taxonomy, or unapproved reflection/discovery behavior.

**Given** `IEventPayloadProtectionService` lacks context required by the approved v2 contract
**When** it is extended
**Then** backward-compatible default overloads/adapters carry exact identity, payload kind, property path, key/version, and completion context while delegating safely for existing providers according to the frozen compatibility rule
**And** old implementations compile and run unchanged, unsupported v2 operations remain explicit typed outcomes, cancellation is preserved, and default methods never claim v2 protection, fabricate key identity, or silently drop authenticated context.

**Given** durable `pdenc-v2` fixture inputs are materialized
**When** the repository-owned vector manifest and files are generated/reviewed
**Then** every atomic field, UTF-8 byte sequence, path-manifest entry, 11-field AAD, key/nonce/plaintext/ciphertext/tag, envelope/wrapper, expected outcome, vector id, Story 8.1 section, and SHA-256 is explicit, bounded, synthetic, ordered, and immutable under a documented regeneration command
**And** fixtures contain no real tenant/payload/key/credential/provider identity, culture-dependent text, ambient randomness/time, hidden binary, or hand-edited derived value without a hash failure.

**Given** golden correctness is claimed
**When** two independent toolchains implement the frozen atomic inputs and encoding rules
**Then** both reproduce G-001, the NIST AES-256-GCM control, and every Story 8.2-assigned owner golden byte-for-byte—including path manifest, AAD, ciphertext/tag, envelope, wrapper, and hashes—and retained evidence records exact tool/runtime versions and commands
**And** shared generated code, one library called from two wrappers, copied expected output, author assertion, or comparison only after normalization does not count as independent reproduction.

**Given** malformed or hostile vectors are evaluated
**When** the Story 8.1 V001–V138 registry is traced
**Then** every vector maps to an owning story/test tier and Story 8.2 executes all contract/parser/encoding/API-assigned positive, negative, boundary, cross-scope substitution, path ambiguity, metadata mutation, unknown-version, oversized, cancellation, and no-leak cases with exact typed results
**And** unimplemented future engine/provider/persistence vectors remain visibly predecessor-gated rather than skipped, marked passing, weakened, or simulated as production proof.

**Given** contract serialization and diagnostic surfaces are tested
**When** types, fixtures, exceptions, test output, logs, and evidence render success or failure
**Then** durable names/values and reason codes match the frozen vocabulary, unknown fields/versions fail according to policy, equality/round-trip/bounds are deterministic, and output is constructively allowlisted
**And** no plaintext, raw protected bytes, DEK/KEK material, nonce/tag outside approved synthetic fixtures, provider URI/error, credential, unbounded metadata, or unsafe fixture value leaks into runtime-facing contracts or diagnostics.

**Given** source and package compatibility is validated
**When** Contracts restore/build/test and representative existing no-op/fake/custom providers compile against source and staged package outputs
**Then** current behavior remains unchanged unless the new overload is explicitly invoked, public API and serialization baselines show only approved additive differences, and dependency graphs remain provider-neutral
**And** a source-only green build, suppression, baseline overwrite without review, test fake updated to hide a breaking change, or package graph containing the future engine/adapter cannot satisfy compatibility.

**Given** Story 8.2 completion is requested
**When** digest/source preflight, public API inventory/diff, contract unit/property tests, fixture schema/hash validation, two-toolchain goldens, mutation/negative/no-leak corpus, existing-provider compatibility, and package-mode consumer checks pass
**Then** an immutable evidence packet binds exact source SHA, normative digest, contract/fixture inventory and hashes, commands/results, limitations, and named EventStore owner, Security Reviewer, and independent Test/Vector reviewer approvals
**And** Story 8.3 remains blocked until that exact evidence explicitly authorizes it; no core engine, production adapter, Server hook, packability/manifest change, Azure resource, Parties mutation, release, or G5 claim is created by Story 8.2.

## Prior builds


### 8-2-payload-protection-contracts-and-golden-vectors.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/8-2-payload-protection-contracts-and-golden-vectors.md

# Story 8.2 Payload-Protection Contracts And Golden Vectors

## Disposition

Story 8.2 implementation and technical verification completed on 2026-09-13
against EventStore baseline
`dfc0ac557c43363159b55bffb4d40feceab1f787` and approved replacement packet
`AR-20260913-01`. The exact Story 8.1 normative digest recomputes as
`de9ba8866fd98a480629890ee2b89a492fbad96d4d5a927388e6aaa0fdd72b4e`.

Jérôme Piquot approved this exact reviewed Story 8.2 implementation and
explicitly authorized Story 8.3 at `2026-09-14T07:04:19Z` in packet
`AR-20260914-01`, acting in the same seven named roles recorded for the
normative approval. Story 8.2 is done. Story 8.3 is authorized but not started;
Stories 8.4-8.11 and G5 remain blocked by their own predecessor and evidence
gates.

## Implemented Boundary

- Added the approved public policy, canonical-path, erasure-state, occurrence,
  protected-snapshot, write-result, and persistence-completion contracts under
  `src/Hexalith.EventStore.Contracts/Security`, one documented public type per
  file.
- Added exactly six occurrence/completion-aware default members to
  `IEventPayloadProtectionService`. Existing required members remain abstract.
  Legacy defaults preserve cancellation and non-v2 delegation, never fabricate
  completion identity, reject legacy v2 claims, return the existing typed
  unsupported outcome for v2 reads, and fault explicitly for unsupported
  completion work.
- Added owner fixtures for V001/V002 G-001 and V003 NIST AES-256-GCM Count 0,
  a complete V001-V138 ownership partition, independently implemented Node.js
  and Python verifiers, and .NET contract/vector tests.
- Kept `tools/release-packages.json`, the existing Server no-op provider, and
  the Testing unreadable-provider fake byte-identical to the baseline.

No payload-protection engine, backend, Server persistence path, package/project,
topology, Parties source, external resource, or persisted data was introduced
or changed.

## Content Binding

| Artifact | SHA-256 |
| --- | --- |
| Story 8.1 normative range | `de9ba8866fd98a480629890ee2b89a492fbad96d4d5a927388e6aaa0fdd72b4e` |
| `tools/release-packages.json` | `6b0b70b856839d4117bcd969f6a2de0093c477c109cb79f3f2882b1f05effcae` |
| Sorted complete Contracts/Security per-file hash stream | `a01dc5576702f08dc0a95caaa8a4158e457c2f1d85dd4337fc145d126a02fa2e` |
| Scoped implementation diff from the EventStore baseline | `cff0fd2ddebd68f4b8f944174667289e35680ba3af104adc580dd57ff037aaf9` |
| `IEventPayloadProtectionService.cs` | `bf642ba897581dae1870c524e10ee8c97824e4c4c1675ddcd0cbfe14f8f6781e` |
| `PayloadProtectionV2ContractTests.cs` | `02915db53d0a375aae067261961a5b9860b7dba833413e1bf39fe3f9c9b96abf` |
| Contracts test project | `1f996cc51b85147d641e0faedfd867bf379965b6d751643d95a1035eed474067` |
| Fixture manifest file | `cde3940952789d58f4b415c1fe36202f21cf93a534bd3f11741af3975f7570e9` |

The complete fixture manifest is
`tests/Hexalith.EventStore.Contracts.Tests/Security/Fixtures/PayloadProtectionV2/manifest.json`.
It binds these independently checked inputs:

| Input | SHA-256 |
| --- | --- |
| `g-001.json` | `a821f36321bd5a020b35f89b1e3d18e7dc3070e3dbf694db5c0413847a012610` |
| `nist-gcm-256-count0.json` | `528a81472dc6bd4db653bf01dc52a16d5e092c7bcde2ef622f42878ba794a319` |
| `vector-ownership.json` | `a3886eac22cf3b77c210ae2bb166f237980bc5e8cf1e9cbaf8c569aa6b4dc087` |
| Node.js verifier | `5b0892d8ed6fa3dbe29159b0a6777636206350ec43b0f33b22b2a706c040b06a` |
| Python verifier | `f6a5003726478c445635653c8c0bd4c73a92001cdd65c4bdacf217d094851cf9` |
| Python dependency lock | `70c867286e0e8fae9c36dff5d479b0a017c1b2892e03382cbf772608714cce74` |

All three implementations produced AAD SHA-256
`cb83c07f5aee433bdc0a36e70d80e9841063598a1a72a3a72044996245046e7b`,
envelope SHA-256
`247381efe70c9c4844af998ddec864b41665461b466bda418beb8edc0e5406be`,
and wrapper SHA-256
`35388a17c7d950f775378c47b6263d75088be358fbe6372a71f2bec55a3356c3`.

The package-only proof used version `999.0.0-ci-test`. Both archive validators
accepted exactly 14 packages. Their observed archive hashes were:

| Package | SHA-256 |
| --- | --- |
| `Hexalith.EventStore.Admin.Abstractions` | `6e486c82f95e59b9dca692992d78117febd56d5fd4cc081adb249f5065b267b8` |
| `Hexalith.EventStore.Admin.Cli` | `aba41f0303e4c65b1519d763a64dd7fb8f3ebf38c40c8a8efc8c39c8d1dec8e0` |
| `Hexalith.EventStore.Admin.Server` | `af830072cd83e6a6a2aa590995d84efff865b6a368d5bdc041aaac5305da2b80` |
| `Hexalith.EventStore.Aspire` | `83f055f30448bcae1600d3c281c74d0e063683e279f69f61431ba17886bc213e` |
| `Hexalith.EventStore.Client` | `82f474c94b3650e5c1c91326e1d584ddffbf18663c5af8e17321581a6c06deab` |
| `Hexalith.EventStore.Contracts` | `5b7700fdf4461451338ad34ace5df04d7a1729945208ae0cbee0473fdaa91ed7` |
| `Hexalith.EventStore.DomainService` | `67678233e10fd187595bc837a8575215c183b60af8688db71477be3434899e39` |
| `Hexalith.EventStore.Gateway` | `c945b19796cd0b7c78e36f3cd3f5ca39fc261329fb839b6306819fb8740d34ce` |
| `Hexalith.EventStore.RestApi.Generators` | `5aba66211819659e4907c8f3ae1cfc101617fa8c158bf02f137444f28d7ee58a` |
| `Hexalith.EventStore.Server` | `93f1f1deeddff870e84bf930bbb19c41ad1363a619e5ce1e7f75b5497035117d` |
| `Hexalith.EventStore.ServiceDefaults` | `e923ba197970b495e194fc40a27d921f43708478b1f5e5c9da0c1f2be52212ef` |
| `Hexalith.EventStore.SignalR` | `490d50116393790dc4013ec7c96d434429b8a4c91312fac9892ca66ca542ce5c` |
| `Hexalith.EventStore.Testing` | `4957e696562fd27caca74fe89ab2ece07056e48efe31347de2c62d18826c96bd` |
| `Hexalith.EventStore.Testing.Integration` | `2c455e1424aaa1b1af799a1044651327b677250b5a0efb6c354e3adb539ece37` |

## Verification Results

| Command | Result |
| --- | --- |
| Story 8.1 section 1.2 exact digest recomputation | PASS; replacement digest reproduced with unique markers, LF-only bytes, and no BOM |
| `node scripts/payload-protection/verify-golden-vectors.mjs` | PASS; Node v26.4.0/OpenSSL 3.5.7; V001-V003 executed; 135 future vectors gated |
| `python3 scripts/payload-protection/verify-golden-vectors.py` | PASS; Python 3.14.4/OpenSSL 3.5.5/cryptography 46.0.5; identical outputs |
| Focused xUnit v3 Story 8.2 class through the built test executable | PASS; 31/31 |
| `DOTNET_CLI_USE_MSBUILD_SERVER=0 MSBUILDDISABLENODEREUSE=1 dotnet test --project tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Release --no-restore --minimum-expected-tests 2018` | PASS; rebuilt tested content, then passed 2,018/2,018 in 2 minutes 56 seconds |
| `dotnet build Hexalith.EventStore.slnx --configuration Release --no-restore -m:1 -nodeReuse:false` | PASS; zero warnings and zero errors in 55.34 seconds |
| `python3 scripts/pack-release-packages.py /tmp/eventstore-story-8-2-reviewed-packages.i6Vzqa 0.0.0-ci-test` with MSBuild server reuse disabled | PASS; exact 14-package manifest packed at normalized version `999.0.0-ci-test` |
| `python3 scripts/validate-nuget-packages.py /tmp/eventstore-story-8-2-reviewed-packages.i6Vzqa` | PASS; exactly 14 archives |
| `python3 tools/validate-release-packages.py /tmp/eventstore-story-8-2-reviewed-packages.i6Vzqa 999.0.0-ci-test` | PASS; exactly 14 archives |
| `python3 scripts/validate-consumer-package-references.py /tmp/eventstore-story-8-2-reviewed-packages.i6Vzqa` with MSBuild server reuse disabled | PASS; 13 isolated library consumers and one isolated tool consumer |
| `git diff --check` | PASS; no whitespace errors |

The API-shape tests verify the exact six additive virtual default-interface
members and preservation of the four legacy required members. The compatibility
tests compile an implementation containing only those legacy required members,
exercise lossless delegation and all-default cancellation precedence, verify
occurrence context delivery to an override, reject mismatched context before
provider invocation, isolate every v2 recognition signal, enforce write-result
completion invariants, canonical-decode and decrypt V002, pin the named NIST
control, independently mutate every G-001 AAD field plus ciphertext and tag,
and scan call-scoped `ToString()` output for field-specific payload/key canaries.
The fixtures, authority, verifiers, and dependency lock are copied into and read
from test output. The full solution build also compiles the unchanged production
no-op and Testing fake providers.

## Limitations And Residual Gates

- Story 8.2 owns and executes only V001-V003. The ownership fixture maps every
  V001-V138 identifier exactly once; the other 135 are deliberately marked
  `predecessor-gated` for their owning Stories 8.3-8.11 and are not claimed as
  executed evidence.
- The NIST control is an independent comparison to the named CAVP vector, not a
  CAVP validation certificate.
- Package archive hashes describe this isolated verification run. Release
  signing, SBOM, provenance, vulnerability/license evidence, and the future
  14-to-16 package transition belong to Story 8.8/G5.
- No mock, interface, fixture, package build, or successful status here claims
  production payload protection, provider custody, Server persistence wiring,
  rollout readiness, erasure completion, rollback proof, or G5 closure.
- The shared build host exhibited MSBuild node contention with default server
  reuse. The clean package proof and supported Microsoft Testing Platform run
  therefore set `DOTNET_CLI_USE_MSBUILD_SERVER=0` and
  `MSBUILDDISABLENODEREUSE=1`; all recorded guarded runs completed successfully.
- Story 8.3 authorization permits its separately bounded planning and
  implementation work. It does not start Story 8.3, authorize Story 8.4 or
  later successors, or claim any Story 8.3 evidence.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R1 — FR37 in the approved v6 planning sources.
- R6 — NFR7 in the approved v6 planning sources.
- R9 — NFR12 in the approved v6 planning sources.
- R12 — NFR19 in the approved v6 planning sources.
