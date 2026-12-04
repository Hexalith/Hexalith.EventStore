---
title: 3.19 Prove profile-bridge SDK and import resolution
type: feature
created: '2026-11-17'
status: in-progress
route: dispatch
review_loop_iteration: 0
baseline_commit: 3b2350e7c1fff640131f8101596c78a59e31a03f
planning_baseline: 3b2350e7c1fff640131f8101596c78a59e31a03f
bridge_completion: 0c2c09ed4279473570d3243d5c01e48301c8e46e
context: []
ticket: 19
v6_key: 3-19-publication-authority-record-and-canonical-production-profile
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Bridge isolation closes application-source membership, but authenticated publication still lacks SDK/import-resolution proof.

**Approach:** Prove each invocation's execution-input closure within the existing trusted-toolchain boundary. Discharge only the build-input prerequisite.

## Boundaries & Constraints

**Always:** Work in EventStore; paths are owner-relative. Reuse the isolated snapshot and 38 unchanged owner sources, codecs and digest domains. Trust installed SDK/runtime/OS as before; hashes authenticate nothing. Honor unchanged `global.json`, including `latestPatch`; record resolved SDK. Keep SDK generators, bounded children, filtered environment, private outputs/caches, disabled fallback and Debug locally/Release in CI.

Before authenticated preflight, compare captured/control bytes with authenticated head bindings and exclude uncontrolled resolver/import channels. Trusted SDK preflight may then observe resolution; each later stage requires verified input closure before launch. Incomplete proof retains `PROFILE_BUILD_INPUT_PROOF_UNAVAILABLE`. Keep every unrelated qualification, ratification, issuer and Builds `ReleaseEvidenceCodec` refusal; authority evaluation still fails without a seal.

**Never:** Accept caller commands/properties, saved JSON or prior success as proof. Add binary attestation, packages, infrastructure selections, authority, production files, pushes or unpublished gitlink commits. Change approvals or parent acceptance/status.

## I/O & Edge-Case Matrix

| State | Required behavior |
| --- | --- |
| Complete bound invocation | Prove closure; validate v1/v2; authority remains unavailable |
| Unknown SDK/import/task/reference/analyzer or incomplete observations | Safe refusal before the affected stage |
| Changed snapshot, selection or generated input | Invalidate proof; never reuse stale results |
| Missing SDK/pack, fallback/network attempt, no-op child | Refuse; exit zero alone cannot pass |
| Forged proof or unbound control | Retain build-input refusal before preflight |

</frozen-after-approval>

## Code Map

- `tools/profile_bridge_build.py` — capture/configuration and `execute`; retain descriptor-safe reads.
- `tools/publication_authority.py` — `transition_inputs`, `evaluate_transition`, `profile_check`, `missing_prerequisites` own authenticated bindings, results and refusals.
- `tools/phase_4_transition.py` — reuse `Control.bounded_process` unchanged.
- Publication-validator BH2/BH3/EH2 define toolchain trust.

## Tasks & Acceptance

**Execution:**
- [x] `tools/ProductionProfileBridge/BuildProof.targets`, `tools/ProductionProfileBridge/ProductionProfileBridge.csproj` — add fixed observation targets and their sole explicit import; keep other imports/items closed. Observe task/compiler inputs and generated outputs.
- [x] `tools/profile_bridge_build.py` — capture the target; implement bounded preflight/stage checks. Resolve SDK/pack/runtime roots; combine evaluated/preprocessed imports with task/compiler observations covering sources, references, analyzers, additional files/configuration, response files and generated inputs. Classify inputs as verified snapshot, trusted toolchain or private output with verified producer/identity. Reject unknown paths, symlinks/escapes, incomplete observations and stage mutations. Bind proof to capture, installation, arguments/environment and invocation; preprocessing alone is insufficient.
- [x] `tools/profile_bridge_build.py` — suppress workload advertising using the SDK's supported opt-out; verify exact-environment process/network behavior including first use. Preserve offline restore controls.
- [x] `tools/publication_authority.py`, `tools/phase-4-transition.schema.json` — bind new controls/subjects, compare capture with authenticated head, recompute binding capacity. Replace only the unconditional build-input barrier with fixed verification; condition reporting on proof. Retain other barriers, head checks and owner-result validation.
- [x] `tools/tests/test_profile_bridge_build.py`, `tools/tests/test_publication_authority.py`, `tools/tests/test_phase_4_transition.py` — cover matrix, binding omissions, forged/stale/incomplete observations, stage mutations, unavailable tracing, bounded failures and no-op output; assert launch order/no seals.
- [x] `tools/tests/check_production_profile_bridge.py` — require genuine v1/v2 golden results and stage observations; test actual ancestor/user/resolver/response poisoning, pack absence, generated-input tampering and workload process/network behavior. Unavailable tracing cannot pass.
- [x] `docs/architecture/publication-authority-v1.md` — document proved closure, supported resolution envelope and remaining barriers. Preserve workflow/publisher/SDK pins.

**Acceptance Criteria:**
- Given authenticated exact-head inputs and a supported installed toolchain, when the fixed verifier succeeds, then only this invocation's build-input prerequisite is discharged and unchanged owner results match both digest domains.
- Given incomplete or invalid stage proof, when authenticated evaluation runs, then it retains the build-input refusal before that stage or any successor launches and emits no seal.
- Given a proved bridge but absent release-codec or qualification prerequisites, when evaluation continues, then those specific refusals remain and no authority is issued.

## Implementation Notes

- 2026-11-17: User approved this specification and requested continued implementation ("approve and continue"). Approved draft SHA-256: `29593a041d9543758382f110e863f7c118a6ca024e3adaee21dc6a7c9dc79e6c`. Frozen intent is unchanged; approval covers this engineering prerequisite only. Preserve existing preparation records, working changes and parent-story acceptance/status. No remote operation or unpublished submodule-pointer commit is authorized.

- Implemented fixed observation targets and invocation-bound preflight, task/compiler input checks, private output membership/seals and Linux ptrace/seccomp observation. SDK/pack/runtime selection directory identities invalidate drift between stages. Installed SDK/runtime/OS remain trusted; no binary attestation or package/tool installation was added. All other authority prerequisites remain mandatory.
- Parent audit read the complete tracked/untracked diff and every later source delta, checked all seven tasks/three acceptance criteria, and matched every matrix row to executed passing controls. All 38 owner sources, bridge body, pins, approvals, parent frozen/acceptance blocks and sprint statuses are preserved. Exact Git-blob control bytes remain required for authenticated preflight; normal CRLF-filtered checkout bytes are not silently normalized.

## Spec Change Log

## Review Triage Log

Review pass 1: all three independent layers completed before triage. Parent probes confirmed restored-mtime identity evasion, source mutation reaching csc before the later refusal, missing runtime/dependency metadata in a genuine proof, and transferable registered proof payloads. Verification-gap findings include executed mutation evidence. No frozen-intent change is required.

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| BH1: ordinary checkout EOL mismatch | medium | defer | `global.json` is already in baseline publication controls and unchanged `Control.prepare` already compares local bytes to authenticated raw blobs. Standard CRLF checkout therefore has a pre-existing source-binding prerequisite. Preserve the refusal; exact-byte verification-workspace preparation belongs to a separate caller integration. |
| BH2: restored-mtime installation rewrite | medium | patch | A parent `run-with-temp` probe rewrote an installed-file fixture at equal length and restored mtime; `fingerprint` stayed equal. Include change time in identities and cover this demonstrated mutation. |
| BH3: scalar values versus documented contract | low | patch | Isolated parser probes accept listed scalar names with varying values. Fixed project/CLI and trusted SDK remain the source of scalar configuration; unsupported target/language values fail compilation. Clarify the documentation's option-name/input contract rather than adding a second compiler policy. |
| BH4: output destination/presence policy | low | reject | Parser-only acceptance is real, but omitted or redirected assembly output cannot supply the required fresh assembly; overwriting a snapshot member fails post-child hash verification. The files are disposable and no proof is issued for those outcomes. A separate output-policy layer adds guards for a state not reached by the fixed SDK producer in everyday use. |
| BH5: source/identity change at csc handoff | medium | patch | Parent genuine probe changed captured Program.cs immediately before the parser call. csc ran and produced an intermediate assembly before the controller refused. Recheck the existing capture and installation seals while csc is stopped. |
| BH6: runtime/dependency/resolver metadata omitted | medium | patch | A genuine proof's identity table omitted dotnet/MSBuild/csc runtimeconfig and deps files. Existing-file edits do not change parent directory identities. Bind the supported execution metadata and refuse changes before dependent launches. |
| BH7: descendant environment not observed | medium | patch | The syscall observer reads argv but not envp; installed Microsoft.CSharp.Core.targets passes CscEnvironment. Starting-tracer equality does not bind the actual compiler environment. Observe and validate permitted descendant environments. |
| BH8: transferred capability payload/context | medium | patch | Registered-proof transfer to different OwnerOutput bytes is accepted by `proved`. Bind acceptance to the actual verifier result and invocation/capture context so consumers cannot confuse a transferred/prior capability with the current result. |
| BH9: AF_PACKET envelope | maybe-false | defer | The observer checks Internet families 2/10. Raw-packet transmission requires an additional socket envelope/capability and has not been demonstrated through any supported fixed SDK/bridge command. If reachable, the consequence is medium; a supported-toolchain trace or controlled reachable fixture, without replacing trusted binaries, would settle it. No generic hostile-toolchain sandbox is claimed. |
| BH10: genuine authenticated positive path absent | medium | patch | Mocked authenticated success and separate genuine bridge checks do not exercise their handoff together. Add a genuine exact-byte synthetic authenticated invocation reaching the retained unrelated authority barrier; keep the real checkout/issuance prerequisites separate. |
| EH1: nested late SDK import | medium | patch | The review's staged fixture adds a nested SDK wildcard import after preflight and still receives a proof. Only roots/immediate children are sealed. Close nested import-directory membership before dependent stages. |
| EH2: compiler environment claim | medium | patch | Same envp omission as BH7, corroborated by the installed CscEnvironment task parameter and the starting-only environment check. |
| VG1: capability handoff coverage | medium | patch | Pre-verified: removing `proofs.append(output)` left all 91 snapshot/publication/lifecycle tests passing. Add a real profile_check-to-evaluate_transition success boundary using the genuine verifier. |
| VG2: actual csc response boundary coverage | medium | patch | Direct parser tests and ambient csc.rsp poisoning never reject a changed generated response at the real stopped exec. Add that integration control and make parser-call removal fail it. |

Survivors group only by shared root: BH7/EH2 (actual descendant environment), and BH10/VG1 (genuine authenticated capability handoff). The nine patch entries are local corrections/tests/documentation within the approved execution-input proof, with no new public surface. BH1 and unverified BH9 are recorded separately in the Platform deferred-work ledger.

- Review pass 1 resolution: all nine accepted patch groups are implemented and verified. File/directory identities include ctime; selected SDK import directories and execution metadata are sealed; actual descendant environments and stopped-compiler source/identity/output seals are checked. Capabilities bind the minted result object/bytes and current capture. Genuine authenticated handoff and stopped-response controls catch their removal mutants. Compiler scalar-setting ownership is stated precisely. BH1 and unverified BH9 remain deferred; no authority or parent acceptance is issued.

## Verification

Use `run-with-temp`; await children and retain logs outside scratch. Run snapshot/publication/lifecycle unittest suites individually and `python3 -B tools/tests/check_production_profile_bridge.py`. Require genuine SDK/process/network observations and guard-removal failures. Check source hashes, golden bytes, approvals, parent acceptance/status, absent production slots and `git diff --check`. Fixtures complete no parent story.

Executed verification: **21 snapshot tests, 27 publication tests, 43 lifecycle tests and 58 genuine integration controls pass**. Both golden versions selected SDK 11.0.100. Final SDK-selection directory and path-guard deltas also passed the narrow unit checks and a genuine seven-stage run with poisoning/network/no-op controls. The authentication-argument removal mutant fails its regression as required. Commands, source identities, matrix coverage, log digests and supported limitations are recorded in the [verification summary](evidence/profile-bridge-sdk-proof-20261117/verification-summary.json). No live authenticated build-input proof, parent acceptance or production authority is claimed.

Post-review parent verification on unchanged source: **24 snapshot/SDK tests, 27 publication tests, all 43 lifecycle tests and 60 genuine integration control lines passed**. The full genuine suite includes both explicit profile versions, real synthetic authenticated handoff reaching the retained Builds-codec refusal with no seal, stopped-source/metadata/envp/response tampering, both removal mutants, first-use network controls, no-op refusal and actual missing-pack NETSDK1226. Whitespace checks passed. Commands run sequentially from the EventStore root beneath `run-with-temp`:

- `python3 -B -m unittest discover -s tools/tests -p test_profile_bridge_build.py -v`
- `python3 -B -m unittest discover -s tools/tests -p test_publication_authority.py -v`
- `python3 -B -m unittest discover -s tools/tests -p test_phase_4_transition.py -v`
- `python3 -B tools/tests/check_production_profile_bridge.py`
- `git diff --check`

Exact source/log identities and timings remain in the local ignored verification summary. Contributor policy keeps evidence directories out of commits; this spec records the commands and results. No remote CI was run and no live authenticated publication is claimed. Parent Story 3.19 remains in-progress and Platform 4.9/9.2 remain draft/backlog. Local commit identity is recorded by Git history and the Platform completion observation; no unpublished submodule pointer is committed.


## Migrated epic acceptance criteria

**Given** `deploy/dapr/production-profile.yaml` authored as the single production-profile inventory slot
**When** the validator bound by this story runs
**Then** it computes the canonical-byte SHA-256 of that file and requires it as the complete production-profile inventory
**And** it rejects absent, under-declared, unknown, or self-only profiles.

**Given** the Publication Authority Record schema
**When** a record is validated
**Then** it requires one valid predecessor-bound state chain with issuance, expiry, revocation, and invalidation
**And** existing candidate-publication evidence cannot be recorded as `release-available` or `production-promoted`.

**Given** the pinned Hexalith.Builds gitlink
**When** the publication-authority validator resolves `ReleaseEvidenceCodec`
**Then** a missing codec, or one whose identity differs from the pinned Builds publisher/validator, fails every record beyond `evidence-validated` with a named cause
**And** EventStore never re-implements the codec.

**Given** the build steps are complete
**When** maintainers authorize records for their exact immutable subjects via merged GitHub PRs with required green CI checks and explicit maintainer approval
**Then** EventStore's evidence-validated and release-available records bind its exact qualified server/package subject, while a Platform-composed `platform/eventstore` image starts a new Platform subject at `built` and its Platform-issued release-available/production-promoted records bind the eligible server/package, extension, catalog, runtime, resolved profile and rendered-deployment digests
**And** Story 3.15 and all existing records remain on their original subject; no container receipt or unrelated package authority transfers to a composed subject. Composed-host availability requires explicit maintainer PR approval of the subject and issuer split and of the extension API, with required green CI and independent peer review once there are two or more human maintainers. Story completion, AD-26 adoption and every issue-step prerequisite remain mandatory. The validator reports truthful FAIL when a prerequisite is missing.

**Given** the agreed EventStore/Platform template and per-release binding contract
**When** Platform generates a complete value-free resolved profile candidate
**Then** the deployment owner publishes accepted canonical bytes through PR and release review at EventStore's sole `deploy/dapr/production-profile.yaml` slot, Story 3.19 validates the exact bytes, and Platform release/deployment records bind that same digest
**And** templates, partial bindings, development manifests and second profile files cannot substitute for the full actual app/component/physical target/runtime/issuer/catalog/restore/envelope inventory.

**Current reconciliation (2026-10-07):** Backlog. Added by `sprint-change-proposal-2026-10-07.md` as the FR36-C3 owner required by OR29. Issue-step prerequisites named 2026-10-07 by `sprint-change-proposal-2026-10-07-architecture-routing.md`.

**Current reconciliation (2026-11-29):** In progress. The publication-authority v2 evaluator checks the `[ADOPTED]` AD-26 status and verifies exact PR and CI evidence for each predecessor in authenticated evaluation. Promotion still requires genuine Contracts bridge build-input proof, workload issuer approval under AD-36, the pinned Builds `ReleaseEvidenceCodec` and all technical prerequisites. Story 3.19 must still align `ProductionProfileValidator` with Kafka TLS endpoint schemes, deferred `pubsub.rabbitmq` and `pubsub.redis` rejection, and provider-neutral OIDC fields, then bind Platform's resolved inventory and passing 3.21/4.16/5.7/7.6/7.22 evidence.

## Prior builds


### spec-3-19-production-profile-validation.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-19-production-profile-validation.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Platform 4.9 needs an executable EventStore-owned profile contract. The approved draft template/binding design has no final schema, encoding or validator.

**Approach:** Implement the profile-construction slice of Story 3.19: one versioned contract, canonical codec and structural validator, with synthetic vectors. Platform consumes this owner implementation. This slice does not complete 3.19 or establish a qualified inventory.

## Boundaries & Constraints

**Always:** Bind all AD-26 production-proof fields and the approved template/binding split. Require caller-supplied expected app/component IDs from the composing inventory; a profile cannot establish its own complete coverage. Keep infrastructure and resolved digests separate: template plus provider/topology/tool pins versus the complete document. Return structural validity, digest and path/reason issues; authorization and qualification remain unevaluated.

**Never:** Publish `deploy/dapr/production-profile.yaml`, select a target, attest proof, issue lifecycle records, implement signing/approval infrastructure, duplicate Builds' `ReleaseEvidenceCodec`, change catalog codecs or mark either parent story complete. Do not modify the content-bound Platform preparation package or infer permission from a digest.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Complete synthetic | Closed v1 profile with linked instances/references | Structural success and reproducible digests | No authority claim |
| Incomplete | Null target, missing section, instance or reference | Structural refusal | Named path/reason |
| Malformed | Duplicate/unknown keys or IDs, wrong types/version, invalid digest | Refusal | No input-value echo |
| Binding mismatch | Wrong infrastructure digest or dangling app/component link | Refusal | Identify binding |
| Noncanonical | Alternate whitespace/order/encoding or trailing data | Refusal on decode | Encoder produces canonical bytes |
| Unproven | Complete fields with synthetic/unverified evidence references | Structural result only | Qualification remains unevaluated |

</frozen-after-approval>

## Code Map

- `_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md`, AD-26/AD-5 — inventory/isolation requirements; target ratification remains pending.
- `_bmad-output/initiative-eventstore/archive-v6/epics.md`, 3.19 — construction and issuance gates.
- `src/Hexalith.EventStore.Contracts/Routing/RouteCatalogCodec.cs` — closed JSON/error conventions; preserve its catalog-specific preimages.
- `tests/Hexalith.EventStore.Contracts.Tests/Routing/RouteCatalogV2Tests.cs` — golden/digest and refusal patterns.
- Platform `docs/contracts/ad26-preparation/{profile-template.draft.json,release-binding-contract.draft.md}` — approved design inputs, not an adopted schema or qualified target; available at `../../../../docs/contracts/ad26-preparation/` relative to this spec.

## Tasks & Acceptance

**Execution:**
- [x] `docs/architecture/production-profile-v1.md` — define the closed versioned grammar and digest domains below, including full AD-26 field-to-contract mapping and structural-versus-authority distinction.
- [x] `src/Hexalith.EventStore.Contracts/Deployment/ProductionProfile.cs` and `Deployment/ProductionProfile*.cs` — add contract, section/result/issue types and `ProductionProfileValidationContext.cs` for expected instance IDs; one type per file. Required selections are non-null.
- [x] `src/Hexalith.EventStore.Contracts/Deployment/ProductionProfileValidator.cs` — compare expected-instance coverage, unique scoped identities, app/component/physical-target links, per-app actor isolation and credential-reference-only fields; missing context refuses. Collect deterministic path/code issues without logging values.
- [x] `src/Hexalith.EventStore.Contracts/Deployment/ProductionProfileCodec.cs` — implement closed parsing, canonical bytes, separate digest computations and expected-digest comparison; reject duplicates before deserialization and capture caller-owned buffers.
- [x] `tests/Hexalith.EventStore.Contracts.Tests/Deployment/ProductionProfileTests.cs`, `Deployment/Fixtures/` and the test `.csproj` — add independently calculated golden bytes/digests, matrix mutations and fixture copying; assert structural success never represents qualification or authority.

**Acceptance Criteria:**
- Given complete synthetic inputs, when encoded and decoded, then every declared inventory/binding field survives and independent golden digests match.
- Given a release or environment-binding change alone, when digests are computed, then the resolved digest changes while the infrastructure digest remains unchanged; changing a provider pin changes both.
- Given malformed or under-declared inputs, when validation runs, then it refuses with stable path/reason issues and exposes no raw credential values.
- Given structural validation, when its result is consumed, then it conveys no release availability, production promotion or authenticated qualification.

## Implementation Notes

- Implemented the focused construction slice in the owner Contracts library, with one type per file. All frozen intent remains unchanged. The full parent 3.19 publication/authority story remains incomplete; no production profile was created.
- Preserved baseline `df976e0051b9e2eaa9d3592b3054a0317d83d0cb`. Concurrent external commits advanced HEAD during implementation, including committing the contract types. The retained full baseline diff includes unrelated concurrent changes; `artifacts/production-profile-v1-verification/production-profile.diff` isolates this spec's files. Diff inspection used a disposable private index to preserve concurrent work. The final build-workflow local commit contains only this construction slice and its owner tracking; no remote operation or parent-workspace commit is performed.
- Matrix audit: complete synthetic and unproven rows are covered by `IndependentGoldenBytesAndBothDigestDomainsRoundTripEveryField`; incomplete, malformed and binding mismatch rows by `StructuralMatrixRefusesWithStableSafeReasonsBesidePositiveControl`, `CallerInventoryCannotBeMissingEmptyDuplicateOrUnderDeclared` and `ClosedDecodeMatrixRefusesWithoutEchoingInput`; noncanonical row by the closed-decode theory and canonical-order fact. The initial 80 focused cases ran with zero skips/failures; the review corrective pass expanded this to 129 passing cases. All 233 routing regressions and independent Python vectors passed. Full Contracts verification passed with preserved scratch Git metadata: 1,654 cases, zero failures, two pre-existing release-package-inventory skips. Logs and reproduction script are retained under `artifacts/production-profile-v1-verification/`.

## Spec Change Log

## Review Triage Log

All three review layers completed before triage. Every finding below was fixed and verified in the corrective pass; nothing was deferred. Each accepted finding below is a direct check/test correction on demonstrated reachable state, with no new public surface; route: `patch`. Duplicate reports remain individually recorded and share one implementation fix.

| Finding | Verdict | Route | Verified evidence |
| --- | --- | --- | --- |
| BH1: OpenBao floor | medium | patch | Architecture inventory requires 2.7.1 / 2.6.4; the comparison accepts a lower self-declared floor. Tighten the existing version predicate. |
| BH2: OpenBao pin | medium | patch | The observed server version is compared only to its floor, so it can contradict its selected provider version. |
| BH3: Actor credential alias | medium | patch | Isolation compares scoped IDs and associations but never the OpenBao logical name/key/generation shared by distinct IDs. |
| BH4: Reverse credential association | medium | patch | Credential component IDs only resolve; an actor credential omitted from the component list bypasses its isolation checks. |
| BH5: Issuer credential binding | medium | patch | Issuer bootstrap checks only reference existence, allowing a token associated exclusively with another app. |
| BH6: DNS target alias | medium | patch | Overlap uses case-insensitive raw host strings; a trailing DNS dot evades the same-target check. |
| BH7: State restore opt-out | medium | patch | Restore coverage trusts Stateful except scheduler/placement, permitting a known state.postgresql component to opt out. |
| BH8: Evidence subjects | medium | patch | Evidence subject digests are required and shaped but never compared with referenced section identities. |
| BH9: Evidence coverage | medium | patch | Section evidence checks association IDs only; arbitrary nonempty coverage passes. |
| BH10: Topology provider roles | medium | patch | Topology provider links only check existence, so PostgreSQL can supply all three management/workload/Rancher selections. |
| BH11: Package/image identity | medium | patch | Application ImageDigest is checked against any artifact kind, including module-package in the fixture. |
| BH12: Validator size | medium | patch | Validate hashes a successful graph without the codec size check; the reviewer reproduced success above 4 MiB. |
| VG1: Component evidence regression | medium | patch | Pre-verified gap: only app evidence association is mutated; removal of component checking remains undetected. |
| VG2: Placement restore regression | medium | patch | Pre-verified gap: the existing omission removes a stateful actor, leaving the independent non-stateful placement requirement untested. |
| VG3: Diagnostic paths regression | medium | patch | Pre-verified gap: code/sort checks never assert field paths, so root-only diagnostics would pass. |
| EH1: DNS target alias | medium | patch | Independently reproduced trailing-dot host alias acceptance; same cause as BH6. |
| EH2: Actor credential alias | medium | patch | Independently reproduced same logical credential under different IDs; same cause as BH3. |
| EH3: Issuer credential binding | medium | patch | Independently reproduced unrelated token as bootstrap; same cause as BH5. |
| EH4: Evidence binding | medium | patch | Independently reproduced unrelated coverage and subjects; same causes as BH8/BH9. |
| EH5: Validator size | medium | patch | Independently reproduced Validate success while Encode refuses size-limit; same cause as BH12. |

## Design Notes

Proposed v1 encoding follows existing owner conventions: strict JSON at the eventual `.yaml` slot, UTF-8 without BOM/whitespace/final LF, ordinal object keys, default BCL string escaping, decimal integers and lowercase SHA-256. Reject comments, duplicate/unknown keys, floats, noncanonical bytes, depth over 32 and documents over 4 MiB. Identity sets sort ordinally by scoped ID; restore-order arrays retain their declared order. Digests never contain themselves.

Require `schemaVersion: 1`, a fixed `purpose: eventstore-resolved-production-profile`, and sections `template`, `infrastructure`, `release`, `environment`, `applications`, `components`, `catalogs`, `protection`, `issuer`, `freshness`, `restore`, `evidence`, plus recomputed `infrastructureDigest`. Infrastructure holds provider/topology/tool pins only. Other sections retain exact runtime/CLI and loaded identities, Scheduler/placement, scopes/ACL/token/resiliency, secret contract/floor and credential references, catalog/AD-34 digests, mandatory append/erasure tuple/writers, replica posture and complete ordered restore coverage. Evidence references retain owners, qualification/source identities and coverage associations; presence is not authentication. The documentation maps every AD-26 requirement to typed required fields before implementation.

Hash infrastructure with purpose `platform-infrastructure-profile`, version 1, template and infrastructure only. Hash the complete resolved document separately; return its digest outside its own preimage. These are new owner profile encodings, not modifications to routing or release-evidence protocols.

## Verification

- Under `run-with-temp`, copy owner sources and required root-declared sibling sources into `$TMPDIR`. Run `dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj -c Debug -p:UseHexalithProjectReferences=true -p:UseNuGetDeps=false -m:1 --disable-build-servers`, then `dotnet tests/Hexalith.EventStore.Contracts.Tests/bin/Debug/net11.0/Hexalith.EventStore.Contracts.Tests.dll -class '*ProductionProfileTests'`. Retain commands, nonzero case count and logs outside scratch; wait for children.
- Compare golden bytes and digests with an independent small Python calculation under `run-with-temp`; exercise the full matrix beside a complete synthetic positive control.
- Check unchanged catalog golden vectors and the existing Contracts tests; this scope needs no deployed runtime. All evidence remains construction-only.

### Final construction verification (2026-11-16)

- Command: `run-with-temp bash artifacts/production-profile-v1-verification/verify.sh`.
- Exact required Debug project build with `-p:UseHexalithProjectReferences=true -p:UseNuGetDeps=false -m:1 --disable-build-servers`: zero warnings/errors. Direct xUnit invocation: 129/129 profile tests and 233/233 Routing tests passed; full Contracts run: 1,703 cases, zero failures, two skips because `EVENTSTORE_PACKAGE_CONTRACT_DIR` was not supplied. Independent Python: both canonical-byte vectors and both SHA-256 digests passed.
- Full-suite packaging tests require verified Git history and root-declared siblings; scratch copies preserve local Git metadata and origins, without initializing nested submodules. A corrective run exposed a reused MSBuild worker referencing an already-removed private TMPDIR. The retained reproduction sets `MSBUILDDISABLENODEREUSE=1` and `DOTNET_CLI_USE_MSBUILD_SERVER=0`; the complete rerun above passed. Failed and final logs are retained outside scratch. No production code/build gate was weakened.
- Verified the complete matrix again after review fixes. Additional passing tests assert section subject/semantic evidence associations, component-only evidence omission, placement restore omission, exact safe nested Path/Code pairs, credential aliases/reverse bindings, issuer bootstrap binding, topology/image-kind/version mismatches, DNS aliases and consistent four-MiB refusal. Golden fixtures use 90 distinct synthetic subjects; no evidence is authenticated.
- `git diff --check` passed. Seven approval-bound Platform preparation files match their recorded byte counts and SHA-256 values; the frozen intent is unchanged. The production profile slot remains absent. Parent Story 3.19 remains in progress, with publication, ratification, qualified inventory and issuance work still outstanding.
- Local records: `artifacts/production-profile-v1-verification/{build.log,production-profile-tests.log,routing-tests.log,contracts-tests.log,python-golden.log,boundaries.json,verified-inputs.json,production-profile-final.diff,commitlint.log}`. `verified-inputs.json` binds 37 implementation/document/test files by SHA-256. No CI execution or remote publication is claimed.

### spec-3-19-publication-authority-validator.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-19-publication-authority-validator.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Profile construction is implemented, but 3.19 lacks its Publication Authority Record contract and lifecycle validator.

**Approach:** Build the schema, chain validator and assurance integration using the existing profile implementation. Missing prerequisites refuse; this construction does not complete the parent story.

## Boundaries & Constraints

**Always:** Work in `references/Hexalith.EventStore`; paths below are owner-relative. Enforce `built → evidence-candidate-published → evidence-validated → release-available → production-promoted`. Bind schema/version, immutable subject/source, package/OCI, candidate, validator/result/receipt identities, predecessor digest, issuer/authentication evidence, registry, outcome, validity and assurance. Promotion also binds environment, complete resolved profile and rendered deployment. Separate EventStore package and Platform composed-host subjects; changes restart at `built`.

Reuse 9.2's authenticated owner-written GitHub comments, numeric role registry, push-based 24-hour window and separate sealed-run consumption. Missing fixed prerequisite verifiers refuse. Beyond `evidence-validated`, require the Builds-owned `ReleaseEvidenceCodec` at the bound publisher/gitlink identity; absent or unverified codec always refuses. Do not invent its future API or substitute `ReleaseRecordCodec`.

**Never:** Issue records, post comments, publish the production profile, select targets, deploy, change GitHub settings/pins, or relabel historical subjects. Do not rebuild deleted 9.1/parity-packet machinery, duplicate profile/release codecs, introduce caller-executable adapters or accept pass flags as proof. Preserve approved Platform preparation bytes, sealed CI inputs and existing story status. Fixtures grant no authority.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Structural control | Complete synthetic linked records | Schema/chain validity only | No authority claim |
| Broken chain | Skips, duplicates, unknown states, wrong predecessor/subject | Refuse | Stable safe codes |
| Invalid authority | Wrong role, edited/missing comment, expiry, revocation, invalidation, overstated assurance | Refuse | Recheck on consumption |
| Wrong profile | Absent/noncanonical/under-declared slot, alternate file or digest-domain substitution | Refuse | Use owner codec and external coverage |
| Missing prerequisite | Missing/mismatched Builds codec, qualification, ratification, issuer approval or sealed predecessor | No release/promotion | Named cause; no inherited authority |
| Changed consumption | Head, workflow, bound inputs or deployment changed | Reject previous result | Subject change requires new chain |

</frozen-after-approval>

## Code Map

- `docs/architecture/production-profile-v1.md`, `src/Hexalith.EventStore.Contracts/Deployment/ProductionProfile{Codec,Validator,ValidationContext}.cs` — structural contract; preserve both digest domains.
- `_bmad-output/planning-artifacts/{architecture,epics}.md` — AD-11/12/26, 3.19 and evidence-storage supersession.
- `tools/phase_4_transition.py`, `tools/phase-4-transition.schema.json`, `tools/validate-phase-4-gate-risk-matrix.py` — authentication, bounded execution, request binding and registry.

## Tasks & Acceptance

**Execution, ordered:**

- [x] `docs/architecture/publication-authority-v1.md`, `tools/publication-authority.schema.json` — specify closed records, canonical record-digest preimage, transition/role rules, separate subjects, lifecycle invalidation and structural-versus-authority results. Retain candidate references as identities; no committed proof packets.
- [x] `tools/production-profile.cs` — add a bounded read-only bridge to the Contracts validator, requiring separately bound composing-inventory coverage; no alternative canonicalization.
- [x] `tools/publication_authority.py`, `tools/validate-publication-authority.py` — implement schema/chain and fixed prerequisite checks with bounded inputs and safe 0/1/2 results. Validate the sole profile slot. Resolve publisher/gitlink identities from trusted repository inputs. Unavailable codec/proof verifiers refuse without a success override.
- [x] `tools/phase_4_transition.py`, `tools/phase-4-transition.schema.json` — integrate the fixed lifecycle business adapter and bind its code/schema/profile/inventory/record inputs. Reuse authenticated approval and consumption; retain unavailable business gates as failures, including G-RUNTIME-PARITY. Include exact 3.21, 5.7, 5.13, 7.22, AD-26, extension/issuer and assurance prerequisites.
- [x] `tools/tests/test_publication_authority.py`, `tools/tests/test_phase_4_transition.py`, `tests/Hexalith.EventStore.Contracts.Tests/Deployment/ProductionProfileTests.cs` — cover every matrix row beside positive structural and authenticated-transport controls; verify the genuine owner profile implementation and unchanged digest vectors. Fixture substitution cannot enable authority in production.
- [x] `.github/workflows/publication-authority.yml`, `.github/workflows/phase-4-transition-fixtures.yml` and the dedicated release/promotion workflows — add fixture checks and a non-promoting main evaluation reporting the real missing inputs. Prepare required fixture wiring without settings changes; keep seals confined to dedicated attempts. CI uses package/Release assets.
- [x] This spec and `_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml` — record commands/counts/full revision and available CI links; keep parent 3.19 in progress and historical 3.15/9.2 conclusions intact.

**Acceptance Criteria:**

- Given repository-only inputs today, when live evaluation runs, then it reports actual missing prerequisites and cannot establish release or promotion.
- Given structural success, when an authority consumer runs, then authenticated roles, exact subjects, prerequisite reruns and sealed consumption remain mandatory.
- Given a Platform-composed host, when evaluated with EventStore package receipts, then it cannot inherit the package subject's lifecycle.

## Implementation Notes

- Closed synthetic record chains are structural declarations only. Record digests and
  comment-claim digests have separate versioned preimages; the latter removes the two
  authentication-body hashes and the not-yet-created comment ID to avoid issuance
  cycles. The full record digest retains all three values.
- The lifecycle adapter reuses 9.2's authenticated transport, numeric registry,
  push-based window and separately sealed consumption. Required profile, inventory,
  source composition, records, owner implementation and rendered inputs also belong
  to the lifecycle subject so evidence-only bindings cannot bypass that window.
- The read-only bridge delegates canonical-byte validation and both digest domains
  to Contracts. No production profile, inventory, authority record or proof packet
  is published. The separate composing-inventory contract is documented in
  `../../docs/architecture/publication-authority-v1.md`.
- Builds publisher and gitlink revisions are bound independently from trusted
  workflow/Git inputs. Different whole commits are not assumed to imply different
  codec implementations. No approved `ReleaseEvidenceCodec` integration exists;
  its absence and every missing fixed proof verifier remain named refusals.
- Main evaluations report a retrievable truthful FAIL with no seal. Dedicated
  release/promotion workflows retain the existing authenticated consume protocol;
  no GitHub settings, publisher pins or historical authority subjects were changed.

## Spec Change Log

## Review Triage Log

Review pass 1 (2026-11-16): all three layers completed before triage. Direct CLI
probes reproduced BH1/BH2/BH5/BH6 in private scratch. Source tracing confirmed
remaining implementation findings; VG findings include reviewer-run mutation
proofs. No current record can confer authority because fixed prerequisites refuse.

| Finding | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| BH1: output traversal | medium | patch | An outside/../repository result path creates the protected profile and exits 0. Normalize before containment and retain symlink refusal. |
| BH2: unchecked child result | medium | patch | A no-op executable selected as the installed SDK returns 0; profile_check then accepts invalid {} bytes without an owner result. Require the closed structured owner result and matching digests. The existing installed toolchain remains a trusted dependency; no new binary-attestation service is implied. |
| BH3: incomplete executable-input closure | medium | patch | Contracts compiles sources beyond the bound ProductionProfile prefix and imports Builds. The complete executable closure is unverified. Refuse authenticated evaluation before launching that build while this fixed proof is unavailable; retain structural bridge results as unevaluated. |
| BH4: release/profile associations | medium | patch | The final association block compares only environment/rendered/OCI fields. Different package/server, extension, catalog-content or runtime-image identities can pass this preflight. Check those existing identity fields against the owner-decoded release. |
| BH5: malformed live exit status | medium | patch | Duplicate-key records produce SCHEMA_INVALID but exit 1; the documented malformed-input status is 2. Preserve collected refusal status. |
| BH6: symbolic input parent | medium | patch | Structural mode reads link/records.json and returns PASS because read checks only below its supplied symlinked root. Validate root ancestors too. |
| BH7: live job toolchain setup | medium | patch | The new live job lacks the owner SDK and pinned Builds setup needed by its genuine bridge once inputs exist; mirror the existing fixed setup. |
| BH8: fixture tied to absent production files | medium | patch | The required suite asserts actual repository files are absent; legitimate supplied inputs would fail the fixture job before its transition. Isolate missing-input assertions and retain a non-authorizing real smoke check. |
| BH9: fully bound lifecycle coverage | medium | patch | The existing transport test stops at missing bindings and checks only the outer refusal. Add a fully bound/authenticated control reaching the explicit fixed prerequisite and individual binding mutations. |
| BH10: lost epic-context guardrails | medium | defer | Context regeneration removed the explicit sealed/original-input preservation and separate-reseal boundary. Current planning treats the 1.19.1 refresh as historical, so it must not be restored as new target authority. Context-file corrections route to defer under this workflow. |
| EH1: output traversal | medium | patch | Independently reproduced the same protected profile creation as BH1; same root cause. |
| EH2: incomplete executable-input closure | medium | patch | The Contracts project and Builds imports execute inputs omitted from current exact bindings; same root cause as BH3. No complete build-input proof exists, so authenticated construction must refuse before execution. |
| EH3: deleted context constraints | medium | defer | Same deletion as BH10; future 3.21 context consumers lose the explicit reseal boundary. Agent-context changes route to defer. |
| VG1: wrong semantic approval claim | medium | patch | Pre-verified: removing semantic comment equality leaves all 16 tests green; hash-consistent approval of another claim is untested. Add direct negative controls. |
| VG2: promotion association coverage | medium | patch | Pre-verified: removing the final association block leaves publication and lifecycle tests green because bridge checks pass record=None. Add a genuine complete promotion and independent association mutations. |
| VG3: actual caller window coverage | medium | patch | Pre-verified: removing Control.subject_at delegation leaves tests green. Exercise the real caller with receipt-only and authored-claim histories and retain raw seal binding. |

Survivors group by shared roots: BH1/EH1; BH3/EH2; BH10/EH3. All
other findings retain separate roots. The grouped code corrections are direct
checks/test corrections on demonstrated inputs, add no public request/schema
surface, and route to patch. Full build-input qualification remains an explicit
unavailable prerequisite, consistent with the frozen fail-closed construction.

## Verification

- Use `run-with-temp`; copy owner/root-declared sibling sources and outputs under `$TMPDIR`. Preserve logs outside scratch; await children.
- In scratch: `python3 -B -m unittest discover -s tools/tests -p 'test_publication_authority.py'` and the existing transition, gate-decision, story-completion and matrix suites. Require nonzero passing counts and observed negative refusals; no network mutation.
- Build Contracts tests and the profile bridge in Debug with `-p:UseHexalithProjectReferences=true -p:UseNuGetDeps=false -m:1 --disable-build-servers`; invoke the built xUnit assembly with `-class '*ProductionProfileTests'`, then run Contracts regressions. Preserve existing unrelated blockers explicitly.
- Assert the evaluator's named truthful FAIL; check workflow syntax and `git diff --check`. Local tests provide no CI or qualification claim.

### Local implementation verification (2026-11-16)

- Full owner revision: `46936bf3d1091736762e5ed4bd02f721df8d8504` plus this
  uncommitted implementation. No CI execution or qualification is claimed; CI links
  are unavailable until the owner runs the prepared workflows.
- All Python jobs used `run-with-temp`; their fixtures and bounded child workspaces
  were private and cleaned after completion. Full output is retained locally under
  `/home/administrator/.cache/codex-verification/publication-authority-20261116-v7_pk387/` outside disposable scratch and the repository.
- `python3 -B -m unittest discover -s tools/tests -p 'test_publication_authority.py'`:
  **16 passed** (final rerun 0.398s), including observed CLI 0/1/2 controls, both
  subject kinds, authenticated comment refusals, receipt attachment and historical
  predecessor-window controls, fake-codec refusal and the real repository FAIL.
- `python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_transition.py'`:
  **41 passed** (637.891s), including genuine OQ8/authenticated transport controls,
  actual fixed lifecycle binding refusal and unchanged runtime-parity refusal.
- `python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_gate_decision.py'`:
  **16 passed** (125.833s).
- `python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_story_completion.py'`:
  **32 passed** (35.775s). Its schema-boundary assertions now preserve the 215-input
  story and 209-input ordinary limits beside the separate lifecycle allowance.
- `python3 -B -m unittest discover -s tools/tests -p 'test_phase_4_gate_risk_matrix.py'`:
  **147 passed** (15.512s). Total across the five suites: **252 passed**.
- `python3 -B tools/validate-publication-authority.py evaluate`: observed exit **1**,
  truthful `FAIL`, `seal: null`, named missing profile/records/composing coverage,
  unavailable Builds codec and each fixed prerequisite verifier. Trusted publisher
  and gitlink identities were resolved independently from the immutable Git tree.
- `actionlint` on publication-authority, transition-fixtures, release-available and
  production-promoted workflows: **passed**. `git diff --check`: **passed**.
- Outer Debug Contracts verification succeeded with zero warnings/errors, **130/130**
  focused profile cases passing, and **1,704** Contracts cases with zero failures and
  two existing package-inventory skips. Broad Contracts checks were not repeated for
  the subsequent bridge-only correction. Historical 3.15/9.2 conclusions and parent
  3.19's in-progress status are preserved.

### Bridge integration correction (2026-11-16)

- Fixed controlled refusal for `InvalidDataException`, including malformed,
  self-derived and wrong-schema inventory inputs, with no stack trace or input echo.
- The real fixed child resolves the installed `dotnet` executable before environment
  filtering, provides its runtime root and an existing package cache, copies the
  owner's exact `global.json` into scratch, and forces build-server reuse off.
  SDK/project/NuGet/build inputs now belong to exact transition control bindings.
- File-based SDK 11 builds use `-p:BuildInParallel=false`; `-m:1` remains on ordinary
  project builds, where it is supported.
- Added `python3 -B tools/tests/check_production_profile_bridge.py` to the required
  publication fixture job. It copies owner/root-declared sources into disposable
  workspaces and builds the genuine bridge in Debug/source mode locally or
  Release/package mode in CI. Its **12/12** cases passed: structural success,
  noncanonical bytes, under-declared coverage, wrong digest domain, absent sole slot,
  self-derived source, wrong/duplicate/malformed inventory without input echo,
  genuine fixed Python-child success/refusal, and refusal of an unavailable owner
  SDK with roll-forward disabled. Fixture controls confer no authority.
- Affected Python reruns: publication authority **16 passed** (0.455s); focused
  lifecycle control/input binding **1 passed** (24.066s). `actionlint` and
  `git diff --check` passed. Complete output is retained beside the earlier logs as
  `bridge-integration.log`, `publication-bridge-fix-python.log` and
  `publication-bridge-fix-transition.log`.

### Outer task and matrix audit (2026-11-16)

- Read the full baseline diff, including untracked files, through a disposable private
  Git index; preserved the real index and all pre-existing work. Every execution task
  and acceptance criterion is implemented. The frozen intent remains unchanged.
- Structural-control and broken-chain rows: `test_complete_synthetic_chain_and_all_prefixes_grant_only_structural_validity`,
  `test_skips_duplicates_unknown_states_and_wrong_predecessors_refuse`, subject/source
  mutation and Platform receipt-separation tests.
- Invalid-authority row: role/expiry/revocation/invalidation/assurance tests plus
  authenticated-comment and per-record historical-window controls.
- Wrong-profile row: all 12 genuine bridge cases, the 130 executed profile cases and
  independent canonical byte/digest vectors; no new case skipped.
- Missing-prerequisite row: fake/missing codec, all fixed verifier codes, real live
  evaluation and explicit `BUILDS_RECORD_IDENTITY_MISMATCH` assertion.
- Changed-consumption row: raw-byte receipt binding and deployment identity tests,
  plus shared transition head/workflow/input/consumption rejection controls in the
  passing 41-case suite. All matrix rows have executed passing coverage.
- Final publication audit rerun: 16/16 passed (0.489s), retained as
  `publication-audit.log` beside the other verification logs. The full Contracts
  suite executed 1,704 cases: 1,702 passed and two known release-package inventory
  skips; zero failures. No remote CI or issue-step qualification is claimed.

### Review resolution and independent final verification (2026-11-16)

- All 14 code/test findings were addressed and independently checked. BH10/EH3
  share one deferred agent-context correction recorded in the Platform
  `deferred-work.md`; no frozen intent or historical authority record changed.
- The authenticated adapter now reports `PROFILE_BUILD_INPUT_PROOF_UNAVAILABLE`
  before any .NET launch until complete execution-input proof is available.
  Standalone profile checks remain structural and non-authorizing.
- Independent final commands, each under `run-with-temp`: publication suite
  **23/23 passed** (0.726s); the three actual lifecycle binding/history/transport
  tests **3/3 passed** (24.711s); genuine bridge/child integration **23/23 passed**.
  All four edited workflows pass `actionlint`; `git diff --check` passes. Logs:
  `final-publication.log`, `final-transition.log`, `final-bridge.log`,
  `final-actionlint.log`, `final-diff-check.log` in the retained verification directory.
- Earlier broad verification remains applicable to the unchanged Contracts
  implementation: 252 Python executions across the five original suites;
  **130/130** focused profile cases; **1,704** full Contracts cases with
  **1,702 passed, two known package-inventory skips, zero failures**; independent
  canonical vectors and both digests passed. Targeted checks were repeated for
  the reviewed changes; unaffected broad suites were not repeated.
- This construction spec is complete. Parent Story 3.19 stays **in-progress**:
  full build-input proof, qualified inventory, codec integration, ratification
  and authenticated authority issuance remain outstanding. No CI run, remote
  publication, accepted production profile or release/promotion authority is claimed.

### spec-3-19-production-profile-v2-infrastructure-scope.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-19-production-profile-v2-infrastructure-scope.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** V1 requires every shared instance to have a Kubernetes namespace and Dapr-style configuration digests. Required node-level containerd, node OS and cluster-scoped CRDs cannot truthfully supply these.

**Approach:** Add a focused owner v2 for actual infrastructure scope and applicable Dapr details. The user selected the mapping-first recommendation on 2026-11-16: adopt v1 if clean, otherwise prepare focused v2. The containerd mapping establishes the latter branch.

## Boundaries & Constraints

**Always:** Work in `references/Hexalith.EventStore`; execution paths below are owner-relative. Represent environment/cluster/node/namespace scope using applicable identifiers. Distinguish software and Dapr API versions. Retain provider pins, loaded identities, sources, owners, evidence and explicit bundle relationships. Require independent complete expected-instance coverage. Preserve mandatory Dapr configuration, actor isolation, token, physical-target and restore checks for applicable kinds.

Preserve separate infrastructure and resolved identities: template and declared invariant provider/topology/tool pins versus complete actual bindings. Actual instance scope, node/namespace/bundle bindings and loaded observations remain resolved-only. Explicitly version v2 preimages without expanding the infrastructure domain; keep v1 bytes/digests and strict version selection unchanged. Reuse owner types/canonicalization where suitable. Structural results leave authorization/qualification unevaluated.

**Never:** Invent namespaces/configuration, make every field nullable, hide omissions outside the resolved profile, infer constituent versions from distribution labels, duplicate the Platform codec, or add automatic fallback/migration services. Select targets, change pins, publish profiles, issue authority, modify approved preparation bytes or complete parent stories. Retain missing build-proof, qualification, codec and ratification refusals.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected behavior |
| --- | --- | --- |
| Node/cluster | Genuine scope/identity without Dapr metadata | Structurally representable |
| Dapr | Namespaced binding and separate API/software versions | Existing mandatory checks retained; omissions refuse |
| Bundle | Constituent pin/identity and parent relationship | Preserve both; dangling/cyclic/self-parent links refuse |
| Coverage | Missing, duplicate or unexpected expected instance | Refuse with safe path/code |
| Pair | Exact management/workload/Rancher tuple | Represent identities; qualification stays unevaluated |
| Version/digest | V1 vectors, v2 input, observation/pin changes | V1 unchanged; explicit v2 decoding; correct domain changes |

</frozen-after-approval>

## Code Map

- `docs/architecture/production-profile-v1.md`, `src/Hexalith.EventStore.Contracts/Deployment/ProductionProfile*.cs` — owner grammar, codec, validator and namespace gap; preserve v1 golden vectors.
- `tools/production-profile.cs`, `tools/publication_authority.py` — genuine structural bridge and fixed authority refusal; bind new execution inputs without claiming complete proof.

## Tasks & Acceptance

**Execution:**
- [x] `docs/architecture/production-profile-v2.md` — specify closed scope/kind fields, applicability, bundle links, complete coverage and both exact digest preimages. Separate declared invariant pins/topology from actual instance scope/bundle bindings and observations.
- [x] `src/Hexalith.EventStore.Contracts/Deployment/ProductionProfileV2*.cs` — implement owner model/validator/codec, one type per file; reuse unchanged sections and canonical rules. Preserve strict v1 consumers and reject invalid applicability/coverage/bundles.
- [x] `tests/Hexalith.EventStore.Contracts.Tests/Deployment/ProductionProfileV2Tests.cs`, `Deployment/Fixtures/` — cover every matrix row with synthetic controls and independent canonical/digest vectors; keep v1 vectors unchanged.
- [x] `tools/production-profile.cs`, `tools/publication_authority.py`, `docs/architecture/publication-authority-v1.md` — add explicit v2 structural consumption/coverage and required source bindings while preserving every fixed refusal.
- [x] `tools/tests/check_production_profile_bridge.py`, `tools/tests/test_publication_authority.py` — exercise genuine v2 bridge success/refusal and retained v1 behavior without authority claims.
- [x] `.github/workflows/publication-authority.yml` — run both profile test classes in the required fixture job; its current `*ProductionProfileTests` filter excludes `ProductionProfileV2Tests`.
- [x] This spec — record verification/revision; parent 3.19 stays in-progress. Platform adoption and actual inventory follow separately.

**Acceptance Criteria:**
- Given complete synthetic node/CRD instances, when v2 validates them, then no fabricated namespace or Dapr metadata is required.
- Given applicable Dapr requirements, when configuration or isolation is absent, then v2 refuses.
- Given structural success, when authority evaluates today's missing prerequisites, then publication still refuses.

## Implementation Notes

- V2 reuses all unchanged owner sections and the exact owner canonical writer;
  nonserialized validation views share the existing mandatory binding checks.
  No Platform codec or runtime migration/fallback was added.
- `components` is the complete v2 instance inventory. Closed scope/kind rules,
  separately pinned software versions, conditional Dapr details and explicit
  distribution parents preserve real identities without placeholder metadata.
- The separately bound composing-inventory schema explicitly chooses v1 or v2.
  Both owner contracts and all shared/v2 profile sources remain required inputs.
  Structural success leaves authorization and qualification unevaluated; every
  fixed authority refusal remains in place.
- Scoped-name uniqueness includes the closed instance kind so distinct resource
  kinds can truthfully share a name; Dapr component-name uniqueness is retained.
  Controls separately reject same-kind aliases and accept distinct-kind names.
- Parent Story 3.19 remains in-progress. No production inventory, selected pins,
  profile publication, qualification or approved preparation bytes changed.

## Spec Change Log

- 2026-11-16: Implemented the approved focused owner v2 in the working tree based
  on owner HEAD `70bf20dceaafd37229236e11d279a5d6ea434759`. Preserved the original
  planning/baseline revision and all frozen intent. Concurrent committed owner
  changes are retained; implementation has not been committed by this task.
- Verification-only adjustment: the pinned xUnit v4.0.3 runner rejects the
  proposed interior wildcard `*ProductionProfile*Tests` (exit 3: wildcards only
  at beginning/end). Use two supported `-class` filters instead:
  `-class '*ProductionProfileTests' -class '*ProductionProfileV2Tests'`. The
  required fixture workflow uses that exact selection for both classes.

## Review Triage Log

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| B1 | medium | patch | Topology counts include only provider-matching rows, so an additional same-cluster Kubernetes row with another provider evades the exactly-one rule. Count the cluster instances before checking their selected provider; apply the same exact-tuple rule to Rancher. |
| B2 | medium | patch | Scope checks require namespace presence but CheckShape treats namespace as arbitrary text. A space/slash-containing namespace reaches successful v2 sealing; validate actual Kubernetes namespace syntax for v2 while retaining v1 behavior. |
| B3 | maybe-false | defer (medium, unverified) | A container-runtime declaration can reference any generic provider with a matching version. The model has no trusted provider-category registry, and qualification remains unevaluated; authoritative kind/provider applicability metadata is needed to determine contradictory generic bindings without inventing a taxonomy. |
| B4 | medium | defer | phase_4_story_5_3.run writes selected logs before assert_stable inventories untracked files; an output directory inside the checkout can invalidate its own source check. This is concurrent committed authentication work, not introduced by focused v2. |
| B5 | medium | defer | KeycloakAuthFixture.SafeShutdownAsync clears the lease/app/builder handles after failed release attempts. A subsequent fixture disposal cannot retry those handles; concurrent authentication code predates this focused implementation. |
| B6 | false | reject | All current lease construction sites pass explicit private Redis endpoints. No current caller reaches the optional shared endpoint; the finding describes a possible future omitted argument rather than an observed unsafe call. |
| B7 | low | defer | The authentication controls observe one event key immediately after rejection and do not independently assert dispatch exclusion/completion. Current authorization rejects before mediator dispatch; strengthening the future-regression evidence belongs to the concurrent authentication work. |
| B8 | medium | patch | The closed applicability switch advertises operator and further Rancher/service/distribution scopes absent from executing positive/refusal cases. Add direct table controls to the existing v2 test class. |
| B9 | medium | patch (group with V2) | Only cluster-scoped distribution containment is exercised. Environment/node/nested distribution controls are absent; the node branch is the same untested root cause as V2. |
| B10 | medium | patch | The existing physical-target alias test uses a Dapr read-model row. Add a non-Dapr alias asserting actor-physical-target-reused so removing infrastructure collision checks cannot leave the suite green. |
| V1 | medium | patch | Pre-verified mutation replaces all three v2 configuration evidence subjects with loaded identity while all 181 cases still pass. Keep configuration digests non-null and remove each actual evidence subject, checking refusal and absent returned digests. |
| V2 | medium | patch (group with B9) | Pre-verified mutation makes node-parent containment always fail while all 181 cases still pass. Add same-node acceptance plus differing-node/cluster refusals. |

The edge-case layer returned no findings. Each finding above is adjudicated
individually before grouping. B9/V2 share the missing node-parent verification
root cause; the other survivors remain distinct. Patches add no public surface
and address demonstrated states or executable verification gaps. Deferred
external findings are preserved separately without changing concurrent code.

## Verification

- Use `run-with-temp` and Debug/source-reference builds in disposable owner/root-declared sibling copies; retain logs outside scratch.
- Build Contracts tests with `-p:UseHexalithProjectReferences=true -p:UseNuGetDeps=false -m:1 --disable-build-servers`; run the built assembly with `-class '*ProductionProfileTests' -class '*ProductionProfileV2Tests'`. Require passing v1/v2 cases and unchanged v1 golden bytes/digests.
- Run `python3 -B tools/tests/check_production_profile_bridge.py` and `python3 -B -m unittest discover -s tools/tests -p 'test_publication_authority.py'`; preserve truthful authority refusal. Check workflow syntax with `actionlint`, local links and `git diff --check`. Fixtures grant no inventory acceptance.

### Implementation verification (2026-11-16)

- Disposable owner and root-declared Builds/Commons/Tenants source copies under
  `run-with-temp`: Debug Contracts test build using the required project-reference
  flags and serialized/no-server build succeeded with zero warnings/errors.
- Built Contracts assembly with both explicit class filters: **181/181 passed** (130 v1, 51 v2),
  zero failures/skips. This includes v1 golden and v2 scope/kind/applicability,
  bundles, complete coverage, exact pair, retained Dapr/isolation/token/restore,
  safe diagnostics, canonical size and both digest-domain controls.
- `run-with-temp python3 -B -m unittest discover -s tools/tests -p
  'test_publication_authority.py'`: **25/25 passed**. Fully bound v2 synthetic
  inputs still hit `PROFILE_BUILD_INPUT_PROOF_UNAVAILABLE` before child execution.
- Independent stdlib golden verification: four canonical vectors/four digests
  passed. All three original v1 fixture files remain byte-for-byte identical to
  the frozen baseline, including their digests.
- `actionlint .github/workflows/publication-authority.yml`, changed architecture
  document local links and `git diff --check`: passed.
- `run-with-temp python3 -B tools/tests/check_production_profile_bridge.py`:
  **48/48 controls passed** for explicit v1/v2 genuine structural consumption,
  retained promotion associations/refusals, SDK pinning and fixed authority
  refusals. The final run additionally asserts exact issue codes for canonical
  v2 negative fixtures (Dapr configuration, node scope and bundle references).
- Useful logs are retained outside scratch at
  `/home/administrator/.cache/hexalith-profile-v2-verification/`:
  `contracts.log`, `bridge-final.log`, `authority.log`, `static-checks.log`.
  All disposable verification jobs and their child work have exited. Fixtures
  grant no production inventory acceptance or publication authority.

### Enclosing matrix audit

All six rows are covered by tests in the executed 105-case v2 class and retained
130-case v1 class, with zero skipped or unrun cases:

| Matrix row | Executed coverage |
| --- | --- |
| Node/cluster | `IndependentVectorsBindTheExactVersionedPreimagesAndEveryScope`, infrastructure applicability refusals |
| Dapr | `ApplicableDaprRequirementsRemainMandatory`, exact-pair/token/restore checks |
| Bundle | Independent positive vector and dangling/self/cycle/scope/kind refusal cases |
| Coverage | `ExpectedInventoryMustBeIndependentCompleteNonemptyAndUnique`, genuine v2 bridge omissions |
| Pair | Exact positive tuple and management/workload/Rancher mismatch cases; unevaluated qualification asserted |
| Version/digest | Strict decoder selection, independent v1/v2 vectors, current-binding and invariant-pin changes |

The complete baseline diff also contains concurrently committed authentication
work from `a40642d90bcf11dc866c0e1204d32eb78a7c238e`; it is preserved external
work, not part of this focused implementation. No code was staged or committed
by this run.

### Review patches and combined verification

- B1: exact topology cardinality is checked before the selected provider identity;
  contradictory extra Kubernetes/Rancher rows now refuse.
- B2: actual v2 application/component namespaces require a 1–63-character
  lowercase Kubernetes DNS label. V1 namespace acceptance remains unchanged.
- B8/B9/B10/V1/V2: added complete positive/refusal kind/scope table controls,
  environment/node/nested distribution containment, populated configuration
  evidence omissions, and non-Dapr actor-target alias controls.
- Focused patch verification passed 105/105 v2 cases. The enclosing fresh
  disposable Debug/source-reference build and both class filters passed
  **235/235** (130 v1, 105 v2), zero warnings/errors/failures/skips.
- B3/B4/B5/B7 are recorded in Platform's deferred-work ledger with their exact
  evidence and external/unverified status. B6 is rejected on current callers.
  No concurrent authentication source was changed by this task.

### Final enclosing verification

- Fresh combined profile run: **235/235 passed** (130 v1, 105 v2), no
  failures/skips and no build warnings/errors; `contracts.log`.
- Fresh Python authority run: **25/25 passed**; `authority-reviewed.log`.
- Fresh genuine bridge run: **48/48 passed**, including both explicit versions
  and retained authority refusals; `bridge-reviewed.log`.
- Independent canonical vectors/digests, workflow syntax, unchanged v1 golden
  bytes, frozen intent and approved preparation identities, local links and
  whitespace checks pass. All disposable child work has finished.
- Three review layers completed. All accepted focused defects and verification
  gaps were patched and reverified; four external/unverified follow-ups are
  retained in Platform's ledger. Parent 3.19 remains in-progress; Platform
  adoption, qualified inventory and publication authority remain outstanding.

### spec-3-19-isolate-the-production-profile-bridge-build.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-19-isolate-the-production-profile-bridge-build.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The profile bridge builds all Contracts sources, Builds imports and Commons dependencies. Authenticated publication refuses because its bindings do not cover that executable graph.

**Approach:** Compile unchanged owner profile sources in a private SDK-only bridge from a verified disposable snapshot. Reduce the application build graph while retaining the authenticated build-proof refusal.

## Boundaries & Constraints

**Always:** Work in `references/Hexalith.EventStore`; paths below are owner-relative. Preserve owner codecs, canonical bytes/digests, strict versions, sole profile slot, external coverage, safe diagnostics and closed results. Authorization/qualification stay unevaluated. Keep `PROFILE_BUILD_INPUT_PROOF_UNAVAILABLE` before authenticated .NET execution and all other fixed refusals.

Verify complete bridge/project/configuration/source membership, bounded regular files, safe paths, no symbolic ancestors and SHA-256 before building. Bind new controls/sources in authenticated inputs. Build only verified snapshots with explicit compile items, no project/package references, private outputs, cleared package sources, disabled ancestor build/central-package imports and no build servers. Keep SDK generators. Use Debug locally, Release in CI. Preserve the existing installed-toolchain trust boundary; local hashes authenticate nothing.

**Never:** Fork profile semantics, duplicate codecs, follow nested submodules, fetch fallback packages, accept caller commands/properties or compile mutable checkout bytes. Change pins, issue authority, publish profiles/inventory, select infrastructure, implement a currency checker or complete parent stories.

## I/O & Edge-Case Matrix

| Scenario | Expected behavior |
| --- | --- |
| Complete v1/v2 synthetic inputs | Genuine unchanged owner results and digest domains; no authority |
| Missing/changed snapshot input or unbound authenticated source | Safe refusal before build; no partial snapshot accepted |
| Unrelated Contracts source or ancestor build/package configuration | Never compiled, imported or executed |
| Unavailable SDK/targeting pack, package fallback or no-op child | Refuse safely; no cached result or success from exit zero alone |
| Checkout changes after snapshot | Build only verified bytes; current-head binding checks still apply |
| Authenticated lifecycle evaluation | Existing build-proof refusal before .NET execution; no seal |

</frozen-after-approval>

## Code Map

- `tools/production-profile.cs` — move existing bridge behavior.
- `src/Hexalith.EventStore.Contracts/Deployment/ProductionProfile*.cs` — 38 self-contained System/profile-only sources; reuse exact bytes.
- `tools/publication_authority.py` — `transition_inputs`, `evaluate_transition`, `profile_check`, `validate_owner_result` own bindings/refusals/results.
- `tools/phase_4_transition.py` — reuse `Control.bounded_process` filtering, bounds and descendant reaping.
- Completed publication-validator spec BH2/BH3/EH2 — trusted installed toolchain; incomplete executable inputs.

## Tasks & Acceptance

**Execution:**
- [x] `tools/ProductionProfileBridge/Program.cs`, `ProductionProfileBridge.csproj`, `NuGet.Config` — move bridge body, add explicit SDK-only project/config; remove obsolete launcher after updating callers.
- [x] `tools/profile_bridge_build.py` — capture bounded owner inputs and hashes, verify copied snapshot bytes/membership before execution, and use the bounded child. Honor owner `global.json`; refuse package fallback. Structural capture grants no source authentication.
- [x] `tools/publication_authority.py` — route structural checks through snapshots; bind new controls/sources in inputs/subjects; retain authenticated refusal and head/seal rules.
- [x] `tools/tests/test_profile_bridge_build.py`, `test_publication_authority.py`, `test_phase_4_transition.py` — cover matrix, pre-launch sentinels, poisoned imports/environment, changed/missing/extra sources and snapshot mutation.
- [x] `tools/tests/check_production_profile_bridge.py` — retain both codecs and all existing controls; compare Contracts golden results and prove unrelated Contracts/Builds/Commons are unnecessary.
- [x] `.github/workflows/publication-authority.yml`, `docs/architecture/publication-authority-v1.md` — update bridge commands, require controls, document reduced graph/residual proof; preserve test coverage and workflow pins.

**Acceptance Criteria:**
- Given the fixed project/configuration, bridge, profile sources and installed SDK, when synthetic v1/v2 profiles validate, then results match unchanged golden vectors without external packages.
- Given poisoned unrelated build inputs, when structural validation runs, then only verified snapshot application code executes.
- Given source isolation, when authenticated publication evaluates, then fixed barriers still refuse authority before .NET execution.

## Implementation Notes

Intent gaps/irreversibles: none. Footprint: private bridge/helper, tests, workflow/docs; no public API. Complete SDK/import-resolution proof and genuine Builds ReleaseEvidenceCodec remain later prerequisites. Platform 4.9/9.2 stay draft/backlog; EventStore 3.19 stays in-progress.

- 2026-11-16: User approved this focused specification and requested continued implementation. Its frozen intent is unchanged. Parent Story 9.2 remains draft/backlog; this approval covers the bridge-isolation prerequisite only.
- Implemented fixed project/configuration and a private snapshot helper. The bridge body is byte-identical after removing launcher directives; all 38 owner profile sources and existing SDK/dependency/publisher pins are unchanged. Structural checks capture data as well as code, verify source membership and snapshot hashes before/after children, clear package fallback and reject SDK redirection. Authenticated evaluation retains its unconditional build-proof refusal.
- Lifecycle bindings now include the helper/project/configuration/body and fixed source set. `tools/phase-4-transition.schema.json` increases publication binding maxima from 260 to 265 (209 base + 18 controls + 38 sources), with a consistency assertion. Publication fixtures materialize sources lazily so unrelated lifecycle cases avoid unnecessary serialized input overhead.
- Read the complete unified tracked/untracked implementation diff against the preserved baseline and checked every task and matrix row. Parent Story 3.19 remains in-progress; Platform 4.9/9.2 remain draft/backlog. No canonical profile, composing inventory or authority records were created, and no remote operation or commit was performed.

## Spec Change Log

## Review Triage Log

Review pass 1: all three independent layers completed before triage. Edge-case hunter returned no findings. The following rows classify every blind-hunter and verification-gap finding before grouping.

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| BH1: implicit SDK library-pack source | medium | patch | The installed SDK marks `RestoreAdditionalProjectSources` local and can append its library-packs folder despite the empty global property. This breaks the private restore configuration's explicit source closure on SDK installations with that folder. Set the existing SDK opt-out and verify evaluated sources; no successful fallback restoration was demonstrated. |
| BH2: SDK workload advertising | maybe-false | defer | Actual background download under the filtered installed SDK was not demonstrated. The previous dotnet-run bridge also lacked this opt-out; complete SDK behavior remains unproven. A controlled network/process trace under the exact filtered environment would settle this medium-severity claim if true. |
| BH3: populated caller-cache fixture claim | low | patch | The missing-pack fixture does not construct a known usable caller cache. The private-cache override is separately tested, but the integration comment overstates this fixture's evidence. Remove that unsupported comment claim rather than inventing an availability proof. |
| BH4: owner-result call-site gap | medium | patch | An in-memory removal of only `profile_check`'s result-validation call leaves all 25 publication tests passing. The existing no-op case refuses first because no assembly exists. Exercise empty/malformed/authorizing output after fresh assembly production through the real caller. |
| BH5: process tests excluded from new filter | false | reject | `phase-4-transition-fixtures.yml` runs the complete lifecycle suite on every main push/PR without path filters, including token stripping, bounds, timeout and descendant reaping. All 43 cases executed and passed locally; shared process code is unchanged. Adding duplicate execution to another workflow would not close a coverage gap. |
| BH6: scratch SDK-pin mutation gap | medium | patch | The helper checks the separate scratch `global.json` before/after each child, but existing tests mutate only snapshot members. Add a deterministic mutation after restore and prove no build starts. |
| BH7: aggregate/data budget gap | medium | patch | Existing size tests cover an oversized program only. Aggregate capture and larger data-file budgets have no executed boundary controls. Add valid individual-size inputs exceeding the total and oversized data, both refused before launch. |
| BH8: descriptor traversal race gap | medium | patch | Static symlink cases do not exercise replacement after preliminary checks. Add deterministic intermediate-directory and leaf substitution at descriptor open, proving the no-follow traversal refuses before any child. |
| BH9: observer finally diagnostic | low | reject | A rare launch failure can be followed by a missing observation object; exception chaining still preserves the original failure and the integration run fails. Additional observer guards for this uncommon diagnostic path exceed a direct correction, so reject under the workflow's low-severity rule. |
| BH10: generic stage diagnostics | medium | defer | The former single dotnet-run bridge already returned `PROFILE_OWNER_VALIDATION_FAILED` and discarded private diagnostics for build/runtime failures. Safe stage identification could help developers, but this is pre-existing behavior and requires no change to this slice. |
| VG1: actual response-file ancestry | medium | patch | Pre-verified: removing `-noAutoResponse` leaves all ten snapshot tests passing. Real execution with poison in its actual ancestor succeeds with the flag and fails NETSDK1045 without it; current integration poison is on a sibling checkout. Put poison on the real execution ancestry and assert golden results. |

Each surviving patch has a distinct demonstrated configuration/test root and adds no public surface. BH2 and BH10 are recorded separately in the Platform deferred-work ledger; no intent or specification loopback is required.

- 2026-11-17 resolution: BH1, BH3, BH4, BH6, BH7, BH8 and VG1 are fixed. The production correction is the fixed `DisableImplicitLibraryPacksFolder=true` argument. Actual execution ancestry is now poisoned, unsupported cache wording is removed, and caller-result/SDK-pin/budget/descriptor-race controls cover the demonstrated gaps. The owner-result call-removal mutant now fails all four invalid-output subcases. No frozen intent, profile semantics, pins or authority barriers changed.

## Verification

Use `run-with-temp`; retain logs outside scratch and wait for children. Run `python3 -B -m unittest discover -s tools/tests -p 'test_profile_bridge_build.py'`, publication/lifecycle suites, and `python3 -B tools/tests/check_production_profile_bridge.py` with real .NET. Require both profile classes/golden vectors, matrix controls and no production files created. Run workflow `actionlint` and `git diff --check`. Fixtures satisfy no parent acceptance.

Executed results and exact commands are retained in the [verification summary](evidence/profile-bridge-isolation-20261116/verification-summary.json): snapshot 10/10, publication 25/25, lifecycle 43/43, original profile classes 130/130 and 105/105, and genuine bridge 51/51. Workflow actionlint and whitespace checks pass. All child work was awaited and disposable jobs used `run-with-temp`.

| Matrix row | Executed passing coverage |
| --- | --- |
| Complete v1/v2 | Both original test classes; real `complete-synthetic` and golden digest controls |
| Missing/changed/unbound | Snapshot membership/mutation/pre-launch sentinels; authenticated control and all 38 source-binding mutations |
| Unrelated inputs | Real poisoned Contracts/ancestor/environment controls without Builds/Commons/Tenants; closed project/configuration tests |
| SDK/pack/fallback/no-op | SDK-redirection/unavailable/no-op unit controls; real owner SDK pin and missing reference-pack NETSDK1226 refusal |
| Checkout changes | Real v1/v2 `verified-snapshot-survives-checkout-mutation`; snapshot byte/hash controls and lifecycle head binding |
| Authenticated lifecycle | Actual authenticated CLI reaches retained build-proof refusal with no child/seal; full 43-case lifecycle regression suite |

Earlier timing failures and the initial inadequate missing-pack fixture remain retained. The exact baseline and sequential modified-tree retries both passed; the final full lifecycle suite passed after lazy fixture setup. The corrected missing-pack fixture copies the selected SDK privately and proves actual NETSDK1226 refusal. No production deadline/property was weakened.

Post-review parent verification is complete: **15 snapshot tests, 25 publication tests, all 43 lifecycle tests and 52 genuine bridge controls pass**, as do actionlint and whitespace checks. The [final verification summary](evidence/profile-bridge-isolation-20261116/review-final-verification-summary.json) retains commands, timings, logs and all 38 source hashes. The original 130 + 105 passing profile cases remain applicable to unchanged source/fixture bytes. All six matrix rows have executed passing controls, including real poisoned build ancestry and the SDK source-evaluation probe; the latter establishes evaluated sources only and claims no package-restoration proof.

The [preservation check](evidence/profile-bridge-isolation-20261116/review-final-preservation-check.log) confirms exact owner source/body bytes, unchanged pins and absent production files. Existing configuration is compared with `git cat-file --filters` because `global.json` intentionally has a CRLF checkout and LF Git blob. The initial raw-byte comparison of those two formats was corrected without editing configuration. Disposable verification jobs and all child work have finished.

Completion: three independent review layers and all final checks are complete. The workflow records the owner change in a local Conventional Commit; its exact revision is reported in the Platform parent completion record. No push or remote CI run is performed. Production authority, complete SDK proof, ratified inventory and parent-story acceptance remain outstanding.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R12 — FR36 in the approved v6 planning sources.
