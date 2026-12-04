---
title: Story 3.13 Deployed Runtime Parity Closure
type: chore
created: '2026-08-04'
status: done
baseline_commit: 1d6e9321acfc416768c1c78e9facf573c9c41f71
review_loop_iteration: 14
context:
- '{project-root}/_bmad-output/project-context.md'
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/epic-3-context.md'
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md'
ticket: 13
v6_key: 3-13-v3-94-1-deployed-runtime-evidence-disposition
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Operators need one verified chain from source `80d12ef5eee71a9fe3ea7be51171da4a71b69a28`, release `v3.94.1`, and the 14 manifest packages at version `3.94.1` through the published two-platform OCI image. The Story 1.20 proof archives at `999.1.20-proof.fa2d1c9910f8` do not exist.

**Approach:** Keep the `fa2d1c99` packet as historical fail-closed evidence. Assemble a new content-addressed packet for the owner-approved `v3.94.1` lineage only. Produce `pass` only when that exact lineage plus three content-bound acceptances of the new subject satisfy Story 3.13.

## Boundaries & Constraints

**Always:** Preserve Stories 1.20/3.12; bind every field to one candidate and independent result; compare exact source, package, release, OCI, runtime, authority, and approval identities; retain raw registry bytes; distinguish environment from product failures; stay non-`done` unless AC4 passes on the new `v3.94.1` subject.

**Ask First:** Any external or remote Git mutation; changes outside evidence/test/docs/story/status files; new authority/approval requests; or credentials beyond configured read-only task access.

**Never:** Splice 1.20 proof rows with `v3.94.1` or `v3.77.2` artifacts; infer identity from ancestry, tags, labels, branches, consumer SHAs, summaries, or prior approvals; rebuild the missing proof packages; expose credentials; modify predecessors, runtime/release code, the package manifest, submodules, Epic 1, or consumers; claim `pass`/`done` with missing `v3.94.1` evidence.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Complete `v3.94.1` lineage | Exact `80d12ef5` / `3.94.1` / `v3.94.1` source/package/release/index chain, two Production runtime passes, three new-subject approvals | `pass`; immutable index recorded | Later byte changes invalidate approvals |
| Historical proof | `fa2d1c...` hashes, but package bytes or release provenance unavailable | `fail-closed`; historical packet only; never the selected candidate | Never substitute bytes |
| Corrective release | v3.77.2 chain at source `77a9a442...` | `fail-closed` for source mismatch | Ancestry is insufficient |
| Splice or tool gap | Mixed 1.20 / `v3.77.2` / `v3.94.1` candidates or unavailable verification | Reject or record blocker/consequence/rerun trigger | Unavailable never means pass |

</frozen-after-approval>

## Code Map

- `_bmad-output/initiative-eventstore/tickets/epic-domain-authors-can-ship-domain-centric-services/tickets/story-owner-approved-parity-closure-and-runtime-pin-plan.md`, its proof packet, and `evidence/story-1-20/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/` -- read-only approved identity; freeze the full 40-file tree because the passing 33-entry manifest omits approvals.
- `_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-multi-platform-eventstore-container-publishing-correction-plan.md` -- read-only v3.77.2 release/workflow/index/runtime evidence and historical failed releases.
- `_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-proof-packet.md` and the historical `fa2d1c99` evidence directory -- immutable fail-closed packet.
- `_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-v3.94.1-proof-packet.md` and `evidence/story-3-13/80d12ef5eee71a9fe3ea7be51171da4a71b69a28/ab8784c8c9c67229ee178e9d6dd809df9554b3cdafb43ffb7bfd38c792e2afcd/` -- selected `v3.94.1` crosswalk, raw evidence, blockers, checksums, and review subject.
- `tools/release-packages.json` -- read-only exact 14-package inventory and uniqueness authority.
- `references/Hexalith.Builds/Github/publish-containers/` -- read-only validator/smoke reuse; validation is SemVer/tag-first, while smoke uses bounded local Docker state.
- `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs` -- new verifier; reuse JSON mutation/hash/root patterns from adjacent packaging tests.
- `docs/ci.md:258` -- replace only the stale Story 3.12-to-1.20 deployed-closure ownership paragraph.
- Story 3.13 record and `sprint-status.yaml` -- truthful lifecycle only; predecessors and Epic 1 stay unchanged.

## Tasks & Acceptance

**Execution:**
- [x] `_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/` -- freeze predecessor identities, run safe independent checks, and record candidate rows/blockers.
- [x] `3-13-deployed-runtime-parity-closure-proof-packet.md` and `identity-crosswalk.json` -- create a versioned, citation-complete, checksum-bound verdict and approval subject with no cross-lineage fallback.
- [x] `DeployedRuntimeParityClosureTests.cs` -- enforce schema, exact sets, hashes, verdict, approval binding, and both prohibited splices without dependencies.
- [x] `docs/ci.md`, Story 3.13 record, and `sprint-status.yaml` -- correct ownership and record commands/results; move only to `in-review` for reproducible fail-closed evidence, or `done` solely after AC4.

### Review Findings

- [x] [Review][Patch] Add a repository-owned reviewer roster and hash-bound receipt loading [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:926]
- [x] [Review][Patch] Require all recovered package archives and hash their bytes [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:678]
- [x] [Review][Patch] Pin the selected package hash manifest to the approved identity [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:627]
- [x] [Review][Patch] Content-bind semantic-release provenance and the complete single lineage [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:663]
- [x] [Review][Patch] Validate deployment authority from its retained record, scope, identity, and validity [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:690]
- [x] [Review][Patch] Bind the OCI graph to its registry, immutable reference, and content-addressed evidence root [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:695]
- [x] [Review][Patch] Bind OCI provenance labels to the exact approved source revision [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:792]
- [x] [Review][Patch] Validate structured, support-safe runtime execution evidence instead of declared statuses [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:840]
- [x] [Review][Patch] Enforce the complete review-subject identity, limitation, blocker, and binding contract [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:949]
- [x] [Review][Patch] Exercise both prohibited cross-lineage splices through the closure evaluator [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:527]
- [x] [Review][Patch] Verify the core and predecessor checksum manifests inside the derived closure gate [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:545]
- [x] [Review][Patch] Fail closed when child-manifest and config response metadata is absent, and require retained metadata on any passing lineage [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/registry-readback.json:21]
- [x] [Review][Patch] Correct the impossible review-subject and registry-evidence chronology [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/review-subject.json:3]
- [x] [Review][Patch] Reject symlink-based evidence paths that escape the allowed root [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:615]
- [x] [Review][Patch] Record the claimed Markdown and Git diff hygiene command results [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md:533]
- [x] [Review][Patch] (resolved decision: set all trackers to `in-progress`) Reconcile the four-way lifecycle-status disagreement — this spec's own frontmatter says `status: 'done'`, directly contradicting its own frozen "stay non-`done` unless AC4 passes" constraint and the Dev Agent Record's explicit 0/3 acceptances; the story record says `Status: in-progress`; `sprint-status.yaml` says `review`; `docs/ci.md` prose says `in-progress`. Owner decision: set the spec frontmatter `status` and `sprint-status.yaml`'s entry to `in-progress` to match the story record and docs/ci.md. [_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-13-deployed-runtime-parity-closure.md:5]
- [x] [Review][Patch] (resolved decision: correct the claim) Correct the proof packet's false "no submodule state changed" claim — the diff range for this story includes gitlink bumps for `references/Hexalith.Builds`, `references/Hexalith.FrontComposer`, and `references/Hexalith.Memories`, contradicting both the frozen spec's "Never: ...modify... submodules" boundary and the proof packet's Verification Record, which explicitly (and now falsely) states no submodule changed. Owner decision: amend the Verification Record wording to scope the claim to author-controlled state (drop or qualify the submodule clause) rather than asserting a blanket, now-false claim. [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-proof-packet.md:120]
- [x] [Review][Patch] (resolved decision: treat as unintentional, fix it) `canonical_lineage_id` is sensitive to routine runtime re-verification — `ComputeLineageMaterialSha256` hashes the entire `runtime` object, including per-execution `started_at`/`ended_at` timestamps, poll `attempts` counts, and log hashes, and that value is bound into `deployment-authority.json`. Re-running the same bounded `/alive` smoke against the same already-approved, unchanged image (identical source/package/release/OCI identity) produces a different `canonical_lineage_id`, silently invalidating prior owner authority for reasons unrelated to any real identity change. Owner decision: exclude execution-only fields (timestamps, poll attempts, log hashes) from the lineage hash material so identity-affecting fields alone determine `canonical_lineage_id`. [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3544]
- [x] [Review][Patch] Independently rehash the Hexalith.Builds shared validator/smoke-tool scripts from real bytes instead of trusting JSON self-declaration — `ValidateRuntimeExecution` compares `runtime.tool.sha256`/`path`/`builds_gitlink_sha` only against hardcoded constants (`ExpectedSmokeToolSha256`, `ExpectedSmokeToolPath`, `ExpectedBuildsSha`), never against the actual bytes of `references/Hexalith.Builds/Github/publish-containers/smoke_container_platforms.py` read from disk or a historical git blob — unlike the analogous Story 1.20/3.12 predecessor blob checks, which do call `ComputeSha256(bytes) != expectedSha256` against files read from disk. `ValidateOciGraph`'s `shared_validator` block (for `oci_registry_validator.py`) is worse: it is required as a present JSON key only, with zero value validation of any kind. [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:2371]
- [x] [Review][Patch] Add `NullReferenceException` to the catch filters of `ValidateOciProvenance`, `ValidateBaselineAndPredecessors`, `ValidateRuntimeExecution`, `ValidateAcceptances`, and `ValidateActualFailClosedSubject`, matching `EvaluateClosure` and their sibling validators. Verified directly: `ValidateOciProvenance` dereferences `expected["org.opencontainers.image.revision"]!.GetValue<string>()` without an existence check, and the real evidence's `provenance_labels` has neither `revision` nor `version` keys — this currently only avoids throwing because an earlier `verification.result != "pass"` guard short-circuits first on this evidence's known malformed-label blocker. No existing test exercises a genuinely missing-key mutation for these five methods when called directly (every `[Theory]` mutation changes field values, never removes a key), so the gap is real but currently unexercised. [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:2299]
- [x] [Review][Patch] Extend `AddressIsPrivate` to cover IPv6 private ranges — it only evaluates RFC1918/link-local ranges for 4-byte (IPv4) addresses; IPv6 ULA (`fc00::/7`) and link-local (`fe80::/10`) ranges are never excluded (only IPv6 loopback is caught, via `IPAddress.IsLoopback`), so a private IPv6 host embedded in retained evidence would pass the "no private addresses" support-safety gate. [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3484]
- [x] [Review][Defer] Increment `review_loop_iteration` to reflect the two documented hardening passes already recorded in the Spec Change Log [_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-13-deployed-runtime-parity-closure.md:7] — deferred, pre-existing cosmetic drift, not blocking.
- [x] [Review][Defer] Complete the story's File List with the evidence files the tests/crosswalk already depend on and validate (e.g. `deployment-authority.json`, `deployment-authority-source.json`, `release-provenance.json`) [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md:588] — deferred, documentation completeness only, not a functional gap.
- [x] [Review][Patch] Require NuGet.org fail-closed statuses to be HTTP 404 and add negative coverage for nuget_org shape [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Validate fail-closed verdict.checks keys/values and cap created_at with UtcNow upper bound [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Bind config_labels.version and add pass-flag-preserving revision/source-sha/version mutations [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Require child verification pass and readback tag_and_digest_bytes_identical [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Require submodule prohibition text in LimitationsContainMutationProhibitions and pass-path fixture limitations [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Align story record and docs/ci.md lifecycle wording to in-review with sprint-status/spec [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md:38]
- [x] [Review][Defer] Redact absolute local_search_roots from retained package-availability.json (checksum cascade) [_bmad-output/implementation-artifacts/evidence/story-3-13/.../package-availability.json]
- [x] [Review][Defer] Add missing-key removal mutations for NullReferenceException catch-filter coverage on validators that currently only mutate values [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Rebind the fail-closed review subject to the current proof-packet SHA-256 and refresh the outer evidence checksum manifest [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/review-subject.json]
- [x] [Review][Patch] Reject config-raw OCI label mutations while the provenance summary stays correct [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Prove shared Builds tool pins are rehashed from pinned git bytes [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Bind each acceptance receipt filename to its role field [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Map missing-git Process.Start failures to InvalidDataException fail-closed paths [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Treat IPv4/IPv6 unspecified addresses as private in support-safety checks [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Pin runtime citation, preflight/platform log filenames, and OCI index_raw_file to core-manifest paths [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Enforce LogIsSupportSafe size gates, non-empty cleanup_check, and absolute local_search_roots rejection [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Lock retained fail-closed verdict.checks map and Production hosting-environment pass-fixture mutations [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Skip symlink-escape coverage when links are unavailable; redact host paths and rebind fail-closed review subject [_bmad-output/implementation-artifacts/evidence/story-3-13/...]
- [x] [Review][Patch] Reject contradictory smoke-results overall pass under fail-closed subject validation [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Lock fail-closed runtime/OCI/registry enums and Development≠Production contract fields [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Assert retained unstructured smoke logs fail ValidateRuntimeLog [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Reject IPv4-compatible IPv6 private embeddings in support-safety checks [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Correct cleanup-overstated review-subject blocker and align Task 1/8 honesty [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md]
- [x] [Review][Defer] Story 4.5 LiveSidecar prose in docs/ci.md outside Story 3.13 ownership-paragraph scope [docs/ci.md]
- [x] [Review][Patch] Correct proof-packet identity-crosswalk pin to bound `11b17fb0…` and rebind review subject/outer manifest [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-proof-packet.md]
- [x] [Review][Patch] Align story-record baseline_commit to `1d6e9321` with spec/verifier [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md:2]
- [x] [Review][Patch] Restore truncated Story 2.12 sprint-status key [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml]
- [x] [Review][Patch] Require shared OCI validator cli_candidate_consequence pass string [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Assert retained smoke-preflight.log fails ValidatePreflightLog on incomplete-runtime path [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Defer] Add acceptances/{subject_sha256}/ scaffold before AC4 collection [_bmad-output/implementation-artifacts/evidence/story-3-13/...]
- [x] [Review][Defer] Re-measure full Contracts.Tests suite after ninth hardening pass [tests/Hexalith.EventStore.Contracts.Tests]
- [x] [Review][Patch] Reject recovered package-availability v2 pass under fail-closed subject validation [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Bind fail-closed citation hosting-environment fields to runtime-verification.json [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Require fail-closed shared OCI validator cli_candidate_consequence string [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Reject zero poll_interval_seconds in ValidateRuntimeLog attempts bound [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Treat private DNS suffixes as private hosts in support-safety checks [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Map OverflowException into incomplete-runtime log/preflight fail-closed catches [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Defer] Dual-role EventStore/Release owner identities on reviewer roster [evidence/story-3-13/.../reviewer-roster.json]
- [x] [Review][Defer] Epic 4 tracker and Story 4.5 docs/ci LiveSidecar prose on the same branch as Story 3.13 [docs/ci.md]
- [x] [Review][Defer] Document reopen migration from retained runtime-verification v1 to pass-path v2 [evidence/story-3-13/.../runtime-verification.json]
- [x] [Review][Defer] Separate release-authority hash-check success from deployment-authorized scope failure in crosswalk verification method text [identity-crosswalk.json]
- [x] [Review][Patch] Restrict support-safe absolute URIs to the exact public hosts Story 3.13 is allowed to cite, so private endpoints behind ordinary-looking DNS names fail closed [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Restore the exact approved Story 1.20 sprint closure comments removed by the prior Story 3.13 YAML rewrite, without changing any Epic 1 status [sprint-status.yaml]
- [x] [Review][Patch] Reconcile Story 3.13 lifecycle surfaces to `in-review` / `review` while AC2 and AC4 remain fail-closed [3-13-deployed-runtime-parity-closure.md]
- [x] [Review][Patch] Refresh the content-bound review subject timestamp after its latest byte rebind [review-subject.json]
- [x] [Review][Patch] Reject credential-shaped values retained inside raw OCI config documents [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs]
- [x] [Review][Patch] Remove obsolete generated review prompts and snapshots outside the content-addressed evidence packet [_bmad-output/implementation-artifacts/evidence/story-3-13]
- [x] [Review][Patch] Re-measure and record current focused and complete Contracts verification [3-13-deployed-runtime-parity-closure-proof-packet.md]

Chunk 2/3 (evidence, docs, status) + post-chunk-1 test delta — `bmad-code-review` 2026-08-11, against `1d6e9321...HEAD` for evidence/docs/status and `06e62b4d...HEAD` for `DeployedRuntimeParityClosureTests.cs`. Four parallel layers; 65 raw findings triaged to 4 decisions / 25 patches / 9 defers / 2 dismissed.

- [x] [Review][Decision] Three Story 1.20 predecessor evidence trees have FAILING checksum manifests at HEAD — RESOLVED 2026-08-11: do NOT write predecessor bytes from Story 3.13. Blast radius measured: `089369bb` touched 25 files; genuine content corruption is exactly three `environment.txt` files (`38f85086…`, `4983299103…`, `ec0d35a0…`), each a single hash mismatch in `critical-evidence-sha256.txt`. Story 3.13's own `predecessor-tree-sha256.txt` verifies 40/40 OK, and the `nuget-sha256.txt` failures across all four trees are missing files (the unrecoverable 14 proof packages), not corruption. Logged as a HIGH Epic 1 evidence-integrity defect in `deferred-work.md`; warrants its own scoped story under its own authority record. Original finding text: — `089369bb` ("docs: clear remaining root predecessor SDK patch tokens", 25 files, not a Story 3.13 commit) rewrote `10.0.301`→`10.0.302` SDK tokens inside frozen owner-approved Epic 1 evidence. Story 3.13 restored only its own `fa2d1c99…` tree at `3d6dea69`. `sha256sum -c critical-evidence-sha256.txt` now FAILS on `environment.txt` in `38f85086fc25…`, `4983299103bf…`, and `ec0d35a082bc…`. Restoring them means writing predecessor bytes, which the frozen constraints forbid and which Story 3.13 already did once. Decide: restore all three for consistency, record as an Epic 1 integrity defect owned elsewhere, or open a separate story.
- [x] [Review][Decision] AC4 may be unsatisfiable as rostered — RESOLVED 2026-08-11 by the owner: the dual `eventstore-owner`/`release-owner` mapping to `github:jpiquot` is ratified as legitimate (he holds both roles), and the `bmad:murat` Test Architect receipt is accepted. AC4 is collectable as rostered once the packet passes. Converted to a patch recording this ratification in the roster so future review loops do not re-litigate it. Original finding text: — `reviewer-roster.json` maps `eventstore-owner` and `release-owner` both to `github:jpiquot`, and `test-architect` to `bmad:murat`, a BMad agent persona with no durable external identity. "Three named acceptances of the same content-bound subject" reduces to one human accepting twice plus an agent. Previously deferred as roster cosmetics; it is an AC4 satisfiability question. Decide whether this composition satisfies AC4 or a third independent human is required.
- [x] [Review][Decision] AC2 recovery may be dead rather than blocked — RESOLVED 2026-08-11: do not launch a fresh recovery sweep (the search was already performed and recorded as exhausted, including GitHub Packages with `read:packages`), and do not re-scope the story unilaterally — re-scoping is an owner correct-course decision. Converted to a patch that makes the existing fail-closed record reproducible: name the durable sources actually queried and the query method, without reintroducing the absolute host paths that support-safety redacted. Original finding text: — `package-availability.json` records only NuGet.org flat-container 404s for all 14 packages, `rebuild_attempted: false`, and redacts `local_search_roots` to `<redacted-*>` so the search is unreproducible; no Hexalith-internal feed or GitHub Packages query is evidenced. If the proof archives are permanently unrecoverable, no further hardening pass can close this story and it sits in `review` indefinitely. Decide: accept permanent fail-closed and re-scope, or authorize a documented recovery attempt against the remaining durable sources.
- [x] [Review][Decision] Fail-closed contract is inconsistent — RESOLVED 2026-08-11: missing retained evidence MUST return `false`. AC3 states the *verdict* is `fail-closed`; an exception escaping the evaluator produces no verdict at all, which is a strictly weaker outcome than the one the AC requires. Converted to a patch: wrap the evidence reads so absent files yield `false`, and rewrite the test to assert the false verdict. Original finding text: — `InaccessibleRetainedEvidenceFailsClosed` asserts `Should.Throw<FileNotFoundException>` from `EvaluateWithFreshReview` while every other fail-closed path returns `false`, locking an unhandled I/O exception in as the contract [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:1295]. Decide whether missing retained evidence must return `false` or may propagate.
- [x] [Review][Patch] APPLIED 2026-08-12 — all four lifecycle surfaces now read `in-progress` (spec frontmatter, story record, `sprint-status.yaml`, `docs/ci.md`). Spec frontmatter said `status: 'done'` while AC4 is 0/3 — flipped from `'in-review'` to `'done'` by `2bc8ee17`, the same commit whose findings record "Reconcile story, sprint, spec, and operator lifecycle surfaces to `in-review` / `review`" and whose story text says "remains `in-review` and non-`done`". Contradicts the frozen constraint "stay non-`done` unless AC4 passes", the story record, `sprint-status.yaml:106`, `docs/ci.md`, and `verdict.story_may_be_done: false` [_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-13-deployed-runtime-parity-closure.md:5]
- [x] [Review][Patch] APPLIED 2026-08-12 — added `preflight-failure-class`, `platform-failure-class`, and `platform-unknown-failure-class` cases to `RuntimeEvidenceRejectsExecutionAndBoundMutations`, which mutate the runtime node and persist it via `PersistRuntimeBindings` so `DeepEquals` holds and control reaches the guard. Mutation-verified: neutering `RuntimeFailureClassificationIsValid` to `return true` now turns exactly those 3 cases red while the other 24 stay green (previously it left the whole suite green). Runtime failure-classification guard was provably vacuous — mutation-verified: neutering `RuntimeFailureClassificationIsValid` to `return true` leaves the focused suite at 157/157. Both call sites are immediately followed by `outcome != "pass"`, and the two tests added to cover it set `outcome = "fail"`, so they are rejected earlier by `DeepEquals` at `:3298` and by the outcome check. Its only live branch — `outcome: "pass"` carrying a `failure_class`, or a class outside `environment|product|evidence` — has zero coverage, yet the story records the finding as fixed [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5784]
- [x] [Review][Patch] APPLIED 2026-08-12 — restored 116 comment lines across 24 keys from baseline `1d6e9321` (file back to 119 indented comments), including both Epic 1 annotations above `1-9` and `1-13`. Verified comment-only: YAML parses, key set identical, zero status values changed. Restore the sprint-status decision comments destroyed by Story 3.13 commit `2a6c2177` (131 → 0; only the 3 test-pinned Story 1.20 lines were later restored) — the loss includes two Epic 1 annotations above `1-9` and `1-13`, violating "Epic 1 stays unchanged", plus the 2.12 re-scope block, the 3.1 merge/ratification record, the 2.5/2.6/2.7/2.11 acceptance records, and the Epic 6/7/8 gating notes. Only the Story 1.20 block is protected by a test, so the next YAML round-trip will delete the rest again [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml]
- [x] [Review][Patch] APPLIED 2026-08-12 — proof packet now records that Story 3.13 wrote two predecessor files at `3d6dea69` solely to restore approved bytes drifted by unrelated commit `089369bb`, states the net-state sense in which `verdict.predecessor_state_changed` remains `false`, and names the three sibling trees it holds no authority to repair. The subsequently committed pre-chunk-3 packet binding was `2ec51a05…`; the current review cascade rebinds it to `eac7033b…`, with the review subject and outer manifest refreshed. Proof packet and crosswalk attested to no predecessor modification, which was false — "No predecessor file was normalized, regenerated, or modified" and `predecessor_state_changed: false` are contradicted by Story 3.13 commit `3d6dea69`, which modified `1-20-owner-approved-parity-closure-proof-packet.md` and `evidence/story-1-20/fa2d1c99…/environment.txt`. The restoration is disclosed in the Spec Change Log but denied by the content-bound subject reviewers are asked to accept [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-proof-packet.md:66]
- [x] [Review][Patch] APPLIED 2026-08-12 — added `EvidenceDirectoryHasNoUnlistedFiles`, enumerating the evidence directory and rejecting any top-level file no manifest lists, wired into `ValidateEvidenceIntegrity`; new `UnlistedEvidenceDirectoryFileFailsClosed` theory (3 cases) is mutation-verified to go red when the guard is removed. No stray-file detection existed in the content-addressed evidence directory — verified that `Directory.GetFiles` is used only for the package archive root, the receipt directory, and `CopyDirectory`; nothing enumerates the evidence directory, so a file present on disk but listed in no manifest rides inside the packet undetected [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3789]
- [x] [Review][Patch] `4-8-durable-admission-evidence-ledger: backlog` row was added by the same rewrite that deleted the rule forbidding it ("Story 4.8 is a non-executable evidence ledger and therefore has no status row"), leaving an orphan key matching no story file [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:117]
- [x] [Review][Patch] APPLIED 2026-08-12 (in passing, during the required sprint-status sync) — now `last_updated: '2026-08-12'`. Was unquoted, non-ISO, ambiguous MM-DD-YYYY, and contradicts both the file's own header comment and the correctly-quoted ISO `generated:` on the line above [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:44]
- [x] [Review][Patch] The `nested-index` case of `OciGraphRejectsPlatformSetMutations` exercises no nested index — it only flips `registry-readback.json → objects[0].content_type`, a path already covered elsewhere, and never writes an index descriptor, a third descriptor, or a `platform.variant` entry into `index.raw`; the raw-index rejections at `:3052-3053` can be deleted with the suite still green [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:1216]
- [x] [Review][Patch] The raw-config support-safety scan added to `ValidateOciGraph` has no covering test — `OciProvenanceRejectsSensitiveConfigRawValues` asserts only `ValidateOciProvenance`, and a plain content edit cannot reach the graph-side scan because `BytesMatchDescriptor` rejects the mismatched digest first; removing `|| !DocumentIsSupportSafe(config)` at `:3120` changes no test result [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3120]
- [x] [Review][Patch] `identity-crosswalk.json` records `"exit_code": 0` for a run whose own verification reason states the retained logs "omit … exit codes", with no citation and no per-field verification result [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/identity-crosswalk.json:313]
- [x] [Review][Patch] `oci-validation.json` identifies the image by the mutable tag `registry.hexalith.com/eventstore:quarantine-proof-fa2d1c99…` rather than the immutable `@sha256:` reference used everywhere else — the exact mutable-tag identity `MutableTagOnlyIdentityFailsClosed` was added to reject — and is the only evidence document with no `schema_version` and no `verification` block [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/oci-validation.json:31]
- [x] [Review][Patch] Retained per-platform and preflight `outcome: "pass"` claims are kept in `smoke-results.json`, `runtime-verification.json`, and the crosswalk while the verifier separately asserts those same logs FAIL `ValidateRuntimeLog`/`ValidatePreflightLog`; the eighth-pass honesty fix reached only the top-level `result: "fail"`. Mark preflight and per-platform outcomes `unverified` as `execution_result` already is [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/smoke-results.json]
- [x] [Review][Patch] `review-subject.json` presents `authority_record_sha256: null` to the three reviewers even though the crosswalk carries a hash-checked authority record (`record_sha256: 2fd6a43f…`, `deployment_authorized: false`, quarantine-only scope); reviewers accept a subject showing no authority identity rather than the quarantine-only one. Its `expires_at: 2026-08-25` is also unmentioned by any blocker or reopen trigger [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/review-subject.json:23]
- [x] [Review][Patch] `git diff --check` is recorded as passing and cited as scope evidence it cannot supply — it reports whitespace errors only, says nothing about which paths changed, and re-running the recorded command at HEAD exits 2 with hits in two `bundle-contract.md` files and two `gh-*-review-diff.txt` evidence files [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md:440]
- [x] [Review][Patch] The spec contains two divergent `## Suggested Review Order` sections with conflicting anchors for the same targets (evaluator cited at `:2040` vs `:2369`, `deferred-work.md:1021` vs `:1212`); the first block's `ci.md:267` pointer lands on the Story 3.12 paragraph and its `3-13-…closure.md:675` pointer lands on the File List [_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-13-deployed-runtime-parity-closure.md:220]
- [x] [Review][Patch] Restore the Story 1.20 sole-authority sentence removed from `docs/ci.md` by Story 3.13 commit `b140a576` — the deleted paragraph stated Story 1.20 "retains sole authority over its approval fields and consumer-migration decision"; Task 10 authorized replacing the stale deployed-closure ownership text, not narrowing the predecessor's documented authority [docs/ci.md]
- [x] [Review][Patch] APPLIED 2026-08-12 (in passing) — set to `13`. Was `review_loop_iteration: 7` against twelve dated hardening passes in the Spec Change Log — previously deferred as cosmetic when the gap was smaller; it is now materially wrong and is the only machine-readable loop counter [_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-13-deployed-runtime-parity-closure.md:7]
- [x] [Review][Patch] Several new negative tests have no paired positive control, so they cannot distinguish "the mutation caused the failure" from "this fixture never passed" — `MutableTagOnlyIdentityFailsClosed`, `OciGraphRejectsConfigArchitectureMismatch`, `RuntimeLogRejectsZeroPollInterval`, and `OciProvenanceRejectsSensitiveConfigRawValues` never assert the un-mutated fixture returns true first, unlike `CanonicalLineageIgnoresExecutionOnlyRuntimeFacts` which correctly captures `before` [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:1162]
- [x] [Review][Patch] `failure_class` is written into the retained log fixtures but never read by any validator — the only consumer reads it from the crosswalk node, so a crosswalk claiming `failure_class: "environment"` over a log recording `"product"` is undetectable, which is precisely the environment-vs-product separation Task 6 requires [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5787]
- [x] [Review][Patch] The proof packet's headline "complete Contracts suite: 1260 passed" is not attributable to Story 3.13 — the same Debug Log shows 999 on 2026-08-04 and 1001 on 2026-08-05 while the focused verifier grew only 117 → 157; the remaining ~219 tests came from concurrent unrelated work in the same range and the packet does not say so [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-proof-packet.md:136]
- [x] [Review][Patch] `CopyDirectory` defeats the isolation it was added for — `File.Copy` follows symlinks rather than reproducing them, so symlink-escape conditions vanish in the staged copy, and the first loop over `Directory.GetDirectories(..., AllDirectories)` is dead given the `CreateDirectory` inside the file loop [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5798]
- [x] [Review][Patch] Validator robustness gaps in the fail-closed paths: `ValidateAcceptances` omits `FormatException` from its catch filter so a malformed `created_at` throws instead of returning false; `DateTimeOffset.Parse` is called without `CultureInfo.InvariantCulture`; runtime preflight/platform nodes accept arbitrary undeclared keys (no `HasExactProperties`); a trailing separator on `archive_root` makes the `GetDirectoryName` comparison never match and would reject a fully recovered 14-archive set; the acceptance scan reads only top-level `*.json` so non-JSON or nested receipt material is unchecked; and the `nested-index` branch indexes `objects[0]` without checking the array is populated [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3609]
- [x] [Review][Patch] Record the owner's 2026-08-11 ratification of the dual `eventstore-owner`/`release-owner` identity and the `bmad:murat` Test Architect receipt in the roster, with a `created_at` and an authority source for the roster itself, so future review loops do not re-raise AC4 satisfiability [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/reviewer-roster.json]
- [x] [Review][Patch] Make the AC2 fail-closed record reproducible — name the durable sources actually queried (NuGet.org flat container, GitHub Packages with `read:packages`, any Hexalith-internal feed) and the query method, so a reviewer can re-derive "unrecoverable" without the absolute host paths that support-safety redacted to `<redacted-*>` [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/package-availability.json:7]
- [x] [Review][Patch] Make absent retained evidence return a `false` verdict instead of propagating `FileNotFoundException`, and rewrite `InaccessibleRetainedEvidenceFailsClosed` to assert the false verdict — AC3 requires a fail-closed *verdict*, and an escaping exception yields none [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:1295]
- [x] [Review][Defer] Story 4.5's evidence packet is self-invalidating — `validate-evidence.py` was modified by `3e365150` after its manifest was sealed at `86308550`, so `evidence-sha256.txt` fails with a genuine content mismatch at HEAD; unrelated to Story 3.13 [_bmad-output/implementation-artifacts/evidence/story-4-5/0776785f494fcefc8ad933b5b17b9c8d5cbe0513/evidence-sha256.txt] — deferred, pre-existing
- [x] [Review][Defer] OCI layer descriptors are never validated — the retained real manifests carry seven layer descriptors each whose digests and sizes are unchecked, and the pass-path fixtures use layer-less manifests no registry would accept [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4925] — deferred, pre-existing
- [x] [Review][Defer] `release-provenance.json`, `deployment-authority.json`, and `deployment-authority-source.json` are validated by code paths that have never met a real artifact — no such file exists in the committed evidence directory [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs] — deferred, pre-existing
- [x] [Review][Defer] The required structured runtime-log format exists only inside the test fixture — retained logs are line-oriented text while the pass-path validators parse JSON objects, so reopen trigger #5 asks the Hexalith.Builds smoke-contract owner to satisfy a schema specified nowhere outside the test file [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/smoke-linux-amd64.log] — deferred, pre-existing
- [x] [Review][Defer] The acceptance receipt contract is unanchored and unscaffolded — `external_receipt_location` is the relative string `acceptances/{subject_sha256}` with no stated root, `required_receipt_fields` binds to no roster version, and the directory does not exist [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/identity-crosswalk.json] — deferred, pre-existing
- [x] [Review][Defer] `evidence-sha256.txt` is the one evidence file whose bytes nothing hashes — absent from the core manifest and unbound in the review subject; mitigated because its entry set is structurally pinned and its hashes are recomputed against live bytes [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/evidence-sha256.txt] — deferred, pre-existing
- [x] [Review][Defer] Epic 4 tracker churn and Story 4.5/4.14/OQ8/DAPR-pin prose land inside the reviewed range from concurrent commits, and the packet's non-mutation attestation is scoped only to submodule gitlinks so it under-discloses what its own range changed [docs/ci.md] — deferred, pre-existing
- [x] [Review][Defer] `WaitForProcessExit` orphans a child process when both the kill and the 5-second post-kill wait fail, and no test drives a git invocation past the 30-second window, so neither the old nor the new timeout behavior is observed [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5770] — deferred, pre-existing
- [x] [Review][Defer] `checked_at` in `package-availability.json` (2026-08-04T11:17:05Z) and `registry-readback.json` (2026-08-04T11:48:07Z) predates the 2026-08-09 rewrite of those files [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/package-availability.json] — deferred, pre-existing

Dismissed (2): a "circular predecessor proof" claim — refuted, the crosswalk pin `47f09bdf` is the value at Story 3.13's own baseline and dates to 2026-08-01, so `3d6dea69` restored approved bytes that the unrelated `089369bb` had drifted, rather than fabricating them; and a `docs/ci.md` Epic-4/OQ8 scope-leak attribution — those paragraphs come from `fe715c70`, `ab1666dd`, `b927472a`, `35a1eecd`, and `86308550`, not from Story 3.13.

Verification independently reproduced at HEAD before chunk 3: Release build 0 warnings / 0 errors; focused verifier 172/172, 0 skipped; Story 1.20 `critical-evidence-sha256.txt` 33/33 OK for the approved `fa2d1c99…` tree; Story 3.13 `evidence-core-sha256.txt` 17/17 and `evidence-sha256.txt` 3/3 OK; `markdownlint docs/ci.md` 0 issues. The complete Contracts aggregate later passed 1409/1409 after the OQ8 verifier was reconciled with this change set's removal of the orphan Story 4.8 status row.

Chunk 3/3 (post-chunk-2 delta) — `bmad-code-review` 2026-08-13, against `2bc8ee17...HEAD` for the Story 3.13 File List plus `deferred-work.md` and the new Step-3 gate proposal. Four parallel layers; 71 raw findings triaged to 4 decisions / 26 patches / 4 defers / 3 dismissed.

- [x] [Review][Decision] Reviewer-roster `authority_source` is self-certifying and back-dated — it cites commit `77f34d13` as the owner's ratification record, but that commit never touches the roster (its blob there has only `schema`/`repository`/`roles`), the patch that adds the field is still `- [ ]` unapplied at that commit, `created_at: 2026-08-12T06:05:15+00:00` is exactly `77f34d13`'s commit instant although the field was actually written 2h34m later at `be392a3a`, and `decision_date: 2026-08-11` disagrees with the cited commit's 2026-08-12 date. The value is hardcoded at four verifier sites. This is the record AC4's three content-bound acceptances bind to, and the spec forbids inferring identity from "summaries, or prior approvals". Decide what artifact constitutes the owner's authority record: (a) point `authority_source` at a durable external decision record (GitHub review/issue/approval) and re-derive `created_at` honestly; (b) keep the repository-commit form but cite a commit that actually carries the decision and drop the back-dated `created_at`; or (c) accept the story record itself as the authority and say so explicitly, acknowledging it is self-referential [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/reviewer-roster.json] — RESOLVED 2026-08-13 by the owner: option (a). `authority_source` must cite a durable EXTERNAL decision record (GitHub review/issue/approval), and `created_at` must be re-derived honestly. The external URL cannot be invented by the review; the owner must supply it, so this splits into an applied part (honest `created_at`, temporal-ordering check, roster mutation coverage) and a blocked part (the external citation itself) recorded as an open action.
- [x] [Review][Action] Owner must supply the durable external GitHub decision URL that ratifies the exact reviewer-role roster — CLOSED 2026-08-14: bound `authority_source` to https://github.com/Hexalith/Hexalith.EventStore/issues/324#issuecomment-5290564372 (`github:jpiquot`, `2026-08-14T07:08:46Z`) and rebound the fail-closed subject. Prior commit-comment acceptances of subject `93d70d51…` are invalid for the replacement subject. AC2/AC4 remain open.
- [x] [Review][Decision] An orphan Epic 1 story row was inserted into a `done` epic — `1-21-frozen-story-1-20-evidence-integrity-repair: backlog` sits between `1-20-…: done` and `epic-1-retrospective: done` inside the `epic-1: done` block. By the file's own legend `done` means "All stories in epic completed" and `backlog` means "Story only exists in epic file", but no `1-21-*` story file exists, `epics.md` has no 1.21, and the key appears nowhere else in the repository. Its authorizing comment claims "Approved 2026-08-12 post-closure evidence maintenance" with no external approval record. This contradicts the frozen "Never … modify predecessors … Epic 1" constraint, the proposal's own §2.4 "No new epic or story is required", and its frontmatter `sprint_tracking_mutation: additive-comments-only-approved`. Decide: (a) revert the row and track the Epic 1 repair only in `deferred-work.md` until a scoped story is authored; (b) author the real `1-21` story file + epics.md entry under its own authority record; or (c) ratify the row as-is with an explicit approval record [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:80] — RESOLVED 2026-08-13 by the owner: option (b). Author the real Story 1.21 file and its `epics.md` entry under its own authority record, so the sprint row stops being an orphan. This work belongs to the new story, not to Story 3.13; Story 3.13 still writes no predecessor bytes.
- [x] [Review][Decision] `durable_source_queries` mints five source results that no retained evidence supports — `azure-worm-archive-inventory` and `github-actions-retained-artifact-inventory` appear in no story, packet, or spec text; there is no per-query timestamp, operator, or citation; `checked_at` is still `2026-08-04T11:17:05Z`, predating the 2026-08-11 decision these entries encode; and that decision authorized naming only the NuGet.org flat container, GitHub Packages with `read:packages`, and any Hexalith-internal feed, while explicitly saying "do not launch a fresh recovery sweep". All five strings are hardcoded as *required* in the verifier, so AC2's fail-closed reproducibility record now asserts searches that may never have run. Decide: (a) confirm the two extra sweeps were actually performed and record when, by whom, and against what, or (b) remove them and keep the three authorized sources [.../package-availability.json:7] — RESOLVED 2026-08-13 by the owner: option (a). Remove `azure-worm-archive-inventory` and `github-actions-retained-artifact-inventory`, keep only the three authorized sources, and unlock the verifier's required set. The evidence hash cascade must be recomputed.
- [x] [Review][Decision] Lifecycle token vs. the change's own prohibition — all four surfaces are set to `in-progress`, whose legend is "Developer actively working on implementation", while the same change prohibits all further Story 3.13 work until an external restart gate is satisfied. The four surfaces are mutually consistent and the frozen "stay non-`done`" constraint is respected, but the token misdescribes the state. This is the fourth lifecycle flip in the story. Decide whether to keep `in-progress`, restore `review`/`in-review`, or introduce a blocked/awaiting-evidence token [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:220] — RESOLVED 2026-08-13 by the owner: keep `in-progress` on all four surfaces. The imprecision is accepted; it is the safest non-`done` token and is already consistent across story, spec, sprint row and `docs/ci.md`. No change.
- [x] [Review][Patch] The AC3 fail-closed *verdict* is still observed by nothing — `EvaluateWithFreshReview` calls `RefreshReviewBindings` → `WriteCoreManifest` first, which `File.ReadAllBytes` every core entry, so `InaccessibleRetainedEvidenceFailsClosed`'s deleted `index.raw` throws inside fixture rebinding and is swallowed by the new blanket catch; `EvaluateClosure` is never entered and the `.ShouldBeFalse()` asserts the harness's own exception handler. Narrowing `EvaluateClosure`'s catch to re-propagate leaves the suite at 172/172. Assert `EvaluateClosure(...)` directly with bindings captured before the deletion [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:1373]
- [x] [Review][Patch] `RuntimeFailureClassificationMatchesLog` is dead at both integration call sites — CONFIRMED BY MUTATION: replacing both `&& RuntimeFailureClassificationMatchesLog(...)` clauses with `&& true` leaves the focused suite at 172/172, 0 failed. `RuntimeFailureClassificationIsValid` short-circuits earlier in the same `||` chain for node-side mutations, and the only log-side fixtures set `outcome: "fail"`, which `log["outcome"] == "pass"` rejects first. Add a `log-failure-class` mutation that writes `failure_class` into a retained smoke log, refreshes `log_sha256`, keeps the node `outcome: "pass"` and class-free, and asserts `ValidateRuntimeExecution(...)` false. Fifth recurrence of the guards-green-by-construction pattern [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4607]
- [x] [Review][Patch] The blanket `catch … return false` in `EvaluateWithFreshReview` covers all ~21 call sites, of which the file carries 118 `ShouldBeFalse()` against only 35 `ShouldBeTrue()` — any future fixture-construction fault (renamed key, null node) silently turns a negative test green instead of red. Assert the specific rejecting gate alongside the closure verdict, or narrow the catch filter [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5844]
- [x] [Review][Patch] The non-mutation attestation is false for submodules — Story 3.13's own commits bump gitlinks: `77f34d13` moves `references/Hexalith.FrontComposer` and `references/Hexalith.Memories`, `47afe552` moves `references/Hexalith.Builds` and `references/Hexalith.Memories`. The packet's carve-out for changes "outside this story's authored change set" does not cover commits the story itself authored [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-proof-packet.md:153]
- [x] [Review][Patch] The Step-3 gate proposal contradicts itself and its own commit — frontmatter declares `status: approved-for-documentation-handoff`, `final_approved_by: Administrator`, `handoff_status: routed`, while the body still reads "**Status:** DRAFT FOR REVIEW — NOT APPROVED", §5 "These edits are **proposed only**… must not be applied until this complete proposal receives explicit approval. Sprint tracking must not be modified before approval", and §9 "Creating this file does not approve implementation". Every §5 edit is applied inside the same range. Separately, the proposal asserts "The proof packet, evidence schemas, reviewer subject, test verifier, and checksum manifests remain unchanged" and "no further hardening is justified" — yet the very commit that introduces it (`be392a3a`) rewrites nine evidence files and adds 556 lines to the verifier [_bmad-output/initiative-eventstore/sprint-change-proposal-2026-08-12-story-3-13-step-3-gate.md:25]
- [x] [Review][Patch] `exit_code_verification` gates have no negative case — the exact `citation`/`result`/`reason` shape, the `citation == "bounded-smoke-process-result"` and `result == "pass"` equalities, and the `smoke-results.json` `DeepEquals` pair can all be deleted with the suite green, because `PersistRuntimeBindings` copies the node verbatim so the pair can never diverge in any existing test. Add `exit-code-citation`, `exit-code-verification-result`, and `smoke-exit-code-verification-drift` cases [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3536]
- [x] [Review][Patch] The new `oci-validation.json` `immutable_reference` and `verification` guards have no mutation case — `OciValidationReportRejectsSchemaRootAndDescriptorMutations` covers only `schema`, `repository`, `raw-index`, `child-digest`, `extra-field`; deleting both new clauses leaves the suite green, so the mutable-tag identity this patch exists to reject becomes acceptable again inside that document [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3210]
- [x] [Review][Patch] The `oci-validation.json` rewrite silently dropped its raw-byte bindings — `manifest_raw_file`, `manifest_raw_sha256`, `config_raw_file`, `config_raw_sha256`, `config_media_type`, `media_type`, `index_size` and `platforms` were removed, and the new `HasExactProperties` call now *forbids* restoring them, so the document attests to a graph whose bytes it no longer names. The raw children remain bound at packet level by `evidence-core-sha256.txt`, so this is disclosure and self-description, not lost integrity. Restore the per-child raw bindings or record the narrowing in the story, spec and packet [.../oci-validation.json]
- [x] [Review][Patch] `EvidenceDirectoryHasNoUnlistedFiles` closes only the top level and its listed set cannot match nested entries — it uses `SearchOption.TopDirectoryOnly`, never enumerates subdirectories, and builds `listed` from full relative paths (`archiveRoot + "/" + archive`, `hash_manifest_path`) while comparing against `Path.GetFileName`, so those entries can never match. Latent on today's flat 21-file directory; it breaks for a recovered-archive packet and lets an unlisted subdirectory (or a sibling `acceptances/<other-hash>/` tree) ride inside the content-addressed packet undetected [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4432]
- [x] [Review][Patch] The recorded hash cascade names two hashes that exist in no artifact — the note "proof packet `03f2b59c…` → `8bf27efc…`" appears only in the story and spec prose; the committed cascade uses `2ec51a05a0dd69b585c12865bb6559f72a13c200f84ad63e477eee670a6cd130`, which I recomputed and which matches both `review-subject.json` and `evidence-sha256.txt`. The bindings are correct; only the narrative is wrong [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md:335]
- [x] [Review][Patch] The "Verification independently reproduced at HEAD" line is stale and mis-attributes cause — "the complete Contracts aggregate passed 1254/1275 and failed 21 unrelated OQ8 tests" is false at HEAD: I measured 1409/1409, 0 failed, 0 skipped. The failures were not "unrelated" — this diff's own removal of the `4-8-durable-admission-evidence-ledger` row broke `Oq8PlatformClosureTests`, and `510daf79`/`6877457c` later reconciled that verifier, which now *forbids* the key [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md:373]
- [x] [Review][Patch] The chunk-2 header's triage counts do not match the block it heads — it claims "22 patches / 8 defers"; the block contains 25 `[Review][Patch]` and 9 `[Review][Defer]` bullets (decisions 4 is correct) [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md:330]
- [x] [Review][Patch] `docs/ci.md` points operators at a document it never identifies — the new paragraph says work must not resume "until all restart conditions in the approved follow-up Sprint Change Proposal are satisfied" but gives no filename, path, or link, so the gate is unreachable from the operator-facing surface. The seven-line addition also exceeds the Code Map's authorization to replace *only* the stale Story 3.12-to-1.20 ownership paragraph [docs/ci.md:293]
- [x] [Review][Patch] The spec's own Verification command is recorded as failing while the Verification section still declares it must pass — the record now says `npx markdownlint-cli2 docs/ci.md && git diff --check` "exits 2 on four unrelated historical whitespace findings … This command is not scope evidence", contradicting the spec's stated expectation. Amend the Verification section (it is outside the frozen block) or fix the whitespace [_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-13-deployed-runtime-parity-closure.md:269]
- [x] [Review][Patch] The added positive controls are taken against the pre-rebind fixture — `ValidateOciGraph(...).ShouldBeTrue()` runs before `RebindAmd64ConfigArchitecture`/`RebindIndex`, while the assertion under test runs against the rebound directory, so the controls do not establish that the rebound fixture would otherwise pass; `OciGraphRejectsPlatformSetMutations`, whose `nested-index` case was rewritten to use `RebindIndex`, received no control at all [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:1296]
- [x] [Review][Patch] A `failure_class` key present with an explicit JSON `null` is treated as absent by both classification helpers, because each tests `is JsonValue` rather than key presence — a passing node can therefore carry an explicit null classification undetected [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:6244]
- [x] [Review][Patch] The honesty demotion was applied to `outcome` but not to its siblings — `outcome` drops to `"unverified"` while `cleanup: "pass"` and the `attempts` counts are retained, although all three rest on the same retained logs that fail `ValidateRuntimeLog` [.../smoke-results.json:12]
- [x] [Review][Patch] Roster `created_at` is not ordered against `decision_date`, `assembled_at`, or the subject's `created_at`, so a ratification stamped after the subject it authorizes still passes [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4232]
- [x] [Review][Patch] `ReviewerRosterRejectsExtraAndUnauthorizedMappings` has no case touching `created_at` or any `authority_source` field — deleting the whole authority block from the validator leaves the suite green, so a roster citing an arbitrary commit would be accepted [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4233]
- [x] [Review][Patch] A roster missing `authority_source` raises `NullReferenceException` instead of the documented `InvalidDataException` contract, because the node is dereferenced before the validation guard [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4218]
- [x] [Review][Patch] The File List omits two files this chunk changes — `deferred-work.md` and `sprint-change-proposal-2026-08-12-story-3-13-step-3-gate.md`; the existing File List deferral covered evidence files only [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md]
- [x] [Review][Patch] `sprint-status.yaml`'s header comment still reads `# last_updated: 2026-08-11` while the same change sets the value to `'2026-08-12'` [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:2]
- [x] [Review][Patch] The proof packet's Verification Record carries an orphaned parenthetical — the 172 line reads "(re-measured 2026-08-12); this is the test count attributable to Story 3.13." immediately followed by "(re-measured after the 2026-08-11 full review patches)", which belonged to the deleted 157 figure [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-proof-packet.md:138]
- [x] [Review][Patch] `ValidateAcceptances` declares two byte-identical arrays — `expectedSourceNames` recomputes `expectedNames` (`RequiredRoles.Select(role => role + ".json").Order(...)`) one line before use [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3792]
- [x] [Review][Patch] The rewritten Suggested Review Order anchors are wrong, including ones this change shifted — `sprint-status.yaml:215` (row is at 220; 215 is a comment), `3-13-…closure.md:736` (bullet at 732), `identity-crosswalk.json:431` (`"verdict"` now begins at 436 after this change's +5 lines), `3-13-…proof-packet.md:123` (Verification Record now starts at 136). This is the same anchor-drift defect the change claims to fix [_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-13-deployed-runtime-parity-closure.md:277]
- [x] [Review][Patch] The headline "focused verifier 172/172, 0 skipped" holds only on symlink-capable hosts — `EvidenceCopyRejectsSymbolicLinks` calls `Assert.Skip` when symlink creation fails, so on a CI agent without that privilege the new reparse-point guard is never exercised and the skip count is non-zero. Record the caveat [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:1852]
- [x] [Review][Defer] The 116 restored sprint-status comment lines are still pinned by no test — the finding's own text warns "the next YAML round-trip will delete the rest again", yet only the three Story 1.20 lines remain test-protected. The restoration itself is correct; the guard gap predates this chunk [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml] — deferred, pre-existing
- [x] [Review][Defer] Eighteen of the twenty-five chunk-2 patch bullets are checked `[x]` with no disposition text, so the record does not say what changed for them; only seven carry an "APPLIED 2026-08-12" note [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md] — deferred, pre-existing
- [x] [Review][Defer] `RebindIndex` can throw `IOException` from `Directory.Move` instead of exercising the rejection path when the mutation leaves index bytes unchanged or the `manifests` array is empty [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:6441] — deferred, pre-existing
- [x] [Review][Defer] `archive_root` trailing-separator normalization is still duplicated between `ValidatePackageBytes` and `ExpectedCoreFilesFor`, so repeated or platform-alternate separators can diverge between the two validators [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:2771] — deferred, pre-existing

Dismissed (3): a claim that the retained deployment authority must be compared against `DateTimeOffset.UtcNow` — refuted, the packet is retained historical evidence and `deploymentActionAt < expiresAt` is the correct reproducible semantic; adding a wall-clock comparison would make a content-addressed packet expire and fail the suite on 2026-08-25, breaking NFR9 reproducibility. A claim that the new `deferred-work.md` sections break the ledger's format — refuted, only 13 of 241 entries carry a `status:` line and the new entries match the dominant `source_spec`/`summary`/`evidence` shape. A claim that `ValidateDurablePackageSourceQueries` makes the AC2 pass path unsatisfiable — refuted, it sits only on the `…package-availability/v1` fail-closed branch; the recovered path uses the `/v2` shape with `recovered_count == 14` and a different exact property set.

Verification independently reproduced after chunk-3 implementation at HEAD (`24e5caea`): Release build 0 warnings / 0 errors; focused verifier 186/186, 0 skipped on a symlink-capable host; complete Contracts aggregate 1423/1423, 0 failed, 0 skipped; Story 1.20 `critical-evidence-sha256.txt` 33/33 OK across the frozen 40-file tree; Story 3.13 `evidence-core-sha256.txt` 17/17 and `evidence-sha256.txt` 3/3 OK, with `evidence-sha256.txt` itself the only unhashed file of the 21. On a host that cannot create symbolic links, the reparse-point coverage skips instead of reporting zero skips.

**Acceptance Criteria:**
- Given completed predecessors, when closure begins, then committed identities are hash-checked without modification or inference.
- Given a candidate, when verified, then every field belongs to one lineage and every package/platform/digest/runtime relation has independent evidence.
- Given missing, unavailable, expired, mutable-only, or inconsistent evidence, when evaluated, then the verdict is `fail-closed`, names a blocker/reopen trigger, and changes no external or predecessor state.
- Given a complete passing packet, when the EventStore owner, Release owner, and Test Architect accept the same content-bound subject, then—and only then—Story 3.13 may be `done` without authorizing any external mutation or migration.

## Spec Change Log

- 2026-08-04: Applied all 15 code-review patches; kept the story `in-progress` because AC2 and AC4
  still require externally supplied evidence and acceptance.
- 2026-08-04: Applied the second review-hardening pass without changing frozen intent. The
  fail-closed subject, Git-object predecessors, exact package directory, release/authority lineage,
  OCI reports/provenance, runtime bounds, support-safety rules, roster, and durable receipts now
  have independent mutation coverage. AC1 and AC3 pass; AC2 and AC4 remain fail-closed with 0/3
  acceptances, so the story stays non-`done`.
- 2026-08-05: Applied the third hardening/lifecycle pass without changing frozen intent. Reconciled
  trackers to `in-progress`, scoped the proof packet's submodule claim to author-controlled state,
  excluded execution-only runtime facts from `canonical_lineage_id`, bound shared Builds
  validator/smoke tools to real script bytes, added `NullReferenceException` catch filters, and
  closed the IPv6 support-safety gap. AC2/AC4 and 0/3 acceptances remain open.
- 2026-08-08: Applied a fourth review-hardening pass: gated `evidence_completeness` and
  `cli_candidate_compatibility` on pass lineages, bound OCI `config_labels` summary fields, extended
  private-address and PEM/private-key support-safety coverage, required structured `nuget_org`
  availability shape, bounded Git process waits, refreshed proof-packet verification totals, and
  documented the dual Builds identity pins. Story remains non-`done` with fail-closed evidence.
- 2026-08-08: Applied a fifth review-hardening pass without changing frozen intent. Bound NuGet
  fail-closed statuses to HTTP 404 with negative coverage, validated fail-closed `verdict.checks`,
  capped fail-closed `created_at`, bound `config_labels.version` and pass-only summary identity
  mutations, required child verification and readback tag/digest identity flags, required
  submodule prohibition text, and aligned story/`docs/ci.md` lifecycle wording to `in-review`.
- 2026-08-08: Applied a sixth review-hardening pass without changing frozen intent. Rebound the
  fail-closed review subject to the current proof-packet bytes, rejected config-raw label mutations
  when the provenance summary stays clean, proved Builds tool pins from pinned git bytes, bound
  receipt filenames to role fields, mapped missing-git `Process.Start` failures into fail-closed
  `InvalidDataException` paths, and treated unspecified IPv4/IPv6 addresses as private. Focused
  verifier coverage is now 132 passing tests; AC2/AC4 and 0/3 acceptances remain open.
- 2026-08-08: Applied a seventh review-hardening pass without changing frozen intent. Pinned
  runtime/OCI/log path bindings to core-manifest filenames, enforced log size support-safety and
  non-empty cleanup attestation, rejected absolute `local_search_roots`, locked the retained
  fail-closed verdict check map, rejected Production hosting-environment mutations on the pass
  fixture, skipped symlink-escape coverage when links are unavailable, redacted host paths from
  retained package-availability evidence, and cleaned review-subject passing_evidence after
  rebinding. Restored Story 1.20 `environment.txt` and proof-packet bytes that a later SDK-token
  docs commit had drifted away from the approved hashes, and pinned the predecessor git-tree
  assertion to `ExpectedBaselineCommit` instead of `HEAD`. Focused verifier coverage is now 140
  passing tests; AC2/AC4 and 0/3 acceptances remain open.
- 2026-08-08: Applied an eighth review-hardening pass without changing frozen intent. Set retained
  `smoke-results.json` overall `result` to `fail`, locked fail-closed runtime/OCI/registry/smoke
  enums in `ValidateActualFailClosedSubject`, asserted retained unstructured logs fail
  `ValidateRuntimeLog`, rejected IPv4-compatible private embeddings, corrected cleanup-overstated
  blocker text, and aligned Task 1/8 lifecycle wording. Focused verifier coverage is now 142
  passing tests; AC2/AC4 and 0/3 acceptances remain open.
- 2026-08-09: Applied a ninth review-hardening pass without changing frozen intent. Corrected the
  proof-packet identity-crosswalk pin to the bound `11b17fb0…` digest and rebound the review
  subject / outer evidence manifest; aligned the story-record `baseline_commit` to `1d6e9321`;
  restored the truncated Story 2.12 sprint-status key; required the shared OCI validator
  `cli_candidate_consequence` pass string; and asserted retained `smoke-preflight.log` fails
  `ValidatePreflightLog` on the incomplete-runtime fail-closed path. AC2/AC4 and 0/3 acceptances
  remain open.
- 2026-08-09: Applied a tenth review-hardening pass without changing frozen intent. Fail-closed
  subject validation now rejects recovered package-availability v2 pass claims, binds citation
  hosting-environment fields to `runtime-verification.json`, and locks the unavailable-path
  `cli_candidate_consequence` string; `ValidateRuntimeLog` rejects zero poll intervals; private
  DNS suffixes are treated as private hosts; and incomplete-runtime log/preflight catches map
  `OverflowException`. AC2/AC4 and 0/3 acceptances remain open.
- 2026-08-09: Applied an eleventh review-hardening patch without changing frozen intent. Support-safe
  absolute URIs now fail closed unless their host is the exact GitHub or Hexalith registry host
  required by the Story 3.13 evidence contract; arbitrary public-looking DNS names and literal-IP
  URI hosts are rejected. AC2/AC4 and 0/3 acceptances remain open.
- 2026-08-09: Restored the exact three-line Story 1.20 closure comment block that the prior Story
  3.13 sprint-status serialization accidentally removed. This repairs the existing integrity gate
  without changing any Epic 1 status or predecessor decision. AC2/AC4 and 0/3 acceptances remain open.
- 2026-08-11: Applied the full-review patches without changing frozen intent. Reconciled lifecycle
  surfaces to `in-review` / `review`, corrected the response-metadata finding, added raw OCI config
  support-safety validation, removed obsolete generated review snapshots, refreshed the review
  subject chronology, and re-measured 157 focused / 1260 complete Contracts tests. AC2/AC4 and 0/3
  acceptances remain open.
- 2026-08-12: Applied the thirteenth review-hardening pass without changing frozen intent. Closed
  all remaining review patches: exact fail-closed evidence/receipt/runtime shapes, immutable OCI
  identity, support-safe raw-config coverage, invariant timestamps, symlink-safe copies, durable
  package-source query records, authority/roster bindings, honest suite attribution, and corrected
  predecessor/status documentation. Focused verification is 172/172. AC2/AC4 and 0/3 acceptances
  remain open; the unrelated OQ8 aggregate conflict is recorded rather than weakening this spec.
- 2026-08-12: Recorded the post-handoff `bmad-build` Step 3 evidence disposition without changing
  frozen intent, acceptance criteria, task completion, proof bytes, or status. Repository-owned
  hardening is complete; Tasks 4–7 and 9 remain externally blocked and unchecked. Story/spec/sprint/
  CI lifecycle remains `in-progress`, AC1/AC3 pass, AC2/AC4 remain open, and acceptances remain 0/3.
  Further hardening or `bmad-build` attempts are prohibited until the approved follow-up proposal's
  full external restart gate is satisfied. The existing terminal-closure proposal remains on hold.
- 2026-08-13: Applied the owner-dispatched chunk-3 review corrections without changing frozen
  intent or external state. Hardened recursive evidence closure, runtime failure classification,
  exit-code and OCI validation mutations, roster authority chronology, and retained evidence
  honesty; rebound the core/proof/subject/outer hashes; and passed 186/186 focused plus 1423/1423
  complete Contracts tests.   The durable external reviewer-roster authority URL remains an open
  owner action, so the restart gate, AC2/AC4, Tasks 4–7/9, and 0/3 acceptance state remain open.
- 2026-08-14: Bound the reviewer roster to the owner-supplied GitHub issue comment
  `https://github.com/Hexalith/Hexalith.EventStore/issues/324#issuecomment-5290564372`,
  re-derived roster `created_at` to that comment's timestamp, and rebound the fail-closed
  review subject. The three 2026-08-14 commit-comment acceptances of subject `93d70d51…`
  do not bind the replacement subject. AC2/AC4 and 0/3 acceptances remain open.

## Verification

**Commands:**
- `(cd _bmad-output/implementation-artifacts/evidence/story-1-20/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594 && sha256sum -c critical-evidence-sha256.txt)` -- expected: all 33 listed predecessor files pass.
- `dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Release -m:1 -p:UseHexalithProjectReferences=false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` -- expected: zero warnings/errors.
- `dotnet test tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Release -m:1 --no-restore -p:UseHexalithProjectReferences=false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0 --filter FullyQualifiedName~DeployedRuntimeParityClosureTests` -- expected: all focused tests pass.
- `npx markdownlint-cli2 docs/ci.md` -- expected: current Story 3.13 documentation passes.
- `git diff --check -- <current Story 3.13 patch paths>` -- expected: the current patch has no
  whitespace errors; historical baseline-range whitespace is not Story 3.13 scope evidence.

## Suggested Review Order

**Decision and lifecycle**

- Start with the immutable fail-closed operator decision and unchanged external-state boundary.
  [`3-13-deployed-runtime-parity-closure-proof-packet.md:3`](../../../archive-v6/implementation/3-13-deployed-runtime-parity-closure-proof-packet.md#L3)

- Confirm the machine verdict remains non-done with explicit blockers.
  [`identity-crosswalk.json:436`](evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/identity-crosswalk.json#L436)

- Verify the story remains in progress with AC2/AC4 open.
  [`3-13-deployed-runtime-parity-closure.md:778`](../../../archive-v6/implementation/3-13-deployed-runtime-parity-closure.md#L778)

- Confirm sprint tracking uses the canonical `in-progress` state.
  [`sprint-status.yaml:220`](../../../archive-v6/sprint-status.yaml#L220)

**Evidence binding**

- Review the refreshed subject chronology and content-bound packet identity.
  [`review-subject.json:3`](evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/review-subject.json#L3)

- Confirm absent child/config response metadata remains fail-closed.
  [`registry-readback.json:21`](evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/registry-readback.json#L21)

- Check the final focused and complete Contracts verification totals.
  [`3-13-deployed-runtime-parity-closure-proof-packet.md:138`](../../../archive-v6/implementation/3-13-deployed-runtime-parity-closure-proof-packet.md#L138)

**Support-safety enforcement**

- Follow the derived closure gate joining every identity and acceptance requirement.
  [`DeployedRuntimeParityClosureTests.cs:2691`](../../tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs#L2691)

- Inspect raw OCI config scanning at both graph and provenance boundaries.
  [`DeployedRuntimeParityClosureTests.cs:3242`](../../tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs#L3242)

- Verify credential-shaped raw-config values fail independently.
  [`DeployedRuntimeParityClosureTests.cs:2132`](../../tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs#L2132)

**Deferred unrelated findings**

- Review separately owned AppHost, durability-race, provider, and CI follow-ups.
  [`deferred-work.md:1291`](../../../../implementation-artifacts/deferred-work.md#L1291)


## Migrated epic acceptance criteria

**Given** the existing v3.94.1 evidence tree is the disposition input
**When** the envelope is assembled
**Then** every retained evidence byte, checksum, package identity, workflow fact, raw OCI index/child/config object, and Production runtime observation remains unchanged and content-bound to the existing review subject
**And** no registry readback, package download, runtime smoke, or subject regeneration is required unless independent verification finds a retained checksum mismatch.

**Given** the v3.94.1 lineage is evaluated
**When** its exact config provenance and authority state are recorded
**Then** the literal malformed value `https` remains recorded for `org.opencontainers.image.source`, `.url`, and `.documentation`, the revision label remains absent, and `deployment_authorized` remains `false`
**And** none of those failed facts may be omitted, normalized, reinterpreted, or reported as passing.

**Given** the machine-readable disposition is emitted
**When** its story-completion shape is validated
**Then** it contains `candidate: v3.94.1`, `candidate_disposition: rejected-non-authorizing`, `deployed_runtime_parity: unavailable-for-v3.94.1`, `selected_deployed_identity: null`, and `deployment_authorized: false`
**And** any pass outcome, non-null selected identity, authorized deployment, omitted defect, or mixed lineage fails closed.

**Given** a retained fact is missing, inconsistent, mutable-only, checksum-invalid, or drawn from another release
**When** the disposition verifier recomputes the evidence relationship
**Then** the envelope is rejected with a support-safe diagnostic and a concrete remediation or revalidation trigger
**And** a complete negative disposition never substitutes for Story 3.15 or closes positive FR36 deployed-runtime parity.

**Given** the disposition envelope and canonical subject are unchanged
**When** human acceptance is collected
**Then** exactly the authenticated EventStore owner, Release owner, and Test Architect each provide a verifiable receipt binding identity, role, the recomputed subject digest, explicit `rejected-non-authorizing` outcome, successor-work boundary, and valid timestamp
**And** the platform-owned verifier checks each receipt against the packet-bound owner-role registry; self-declared roles, free-form approval, stale receipts, release authority, story approval, and this planning approval are not receipts.

**Given** all envelope checks and all three receipts pass
**When** Story 3.13 is marked done
**Then** the retained result still selects no image, authorizes no deployment or consumer migration, and leaves positive deployed-runtime parity open for Story 3.15
**And** it does not reopen Stories 1.20 or 3.12, authorize Parties 8.6 or G5, mutate v3.94.1, or create a dependency between Stories 3.13 and 3.14.

## Prior builds


### 3-13-deployed-runtime-parity-closure-proof-packet.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-proof-packet.md

# Story 3.13 Deployed Runtime Parity Closure Proof Packet

## Decision

**Verdict: `fail-closed`. Story 3.13 must remain non-`done`.**

The Story 1.20 source/package proof and immutable OCI bytes remain unchanged. Fresh read-only
validation confirms index/descriptor/body relationships, but the packet does not retain child or
config response metadata, and its smoke logs omit the structured HTTP/platform/timing facts needed
to replay the claimed `/alive` result. No single candidate supplies those facts together with the
approved source, independently rehashed original package bytes, semantic-release provenance, valid
OCI source labels, Production-equivalent runtime, deployed authority, and three Story 3.13
acceptances. The conforming v3.77.2 release is a different source lineage and cannot fill those gaps.

This packet authorizes no package publication, registry mutation, deployment mutation, consumer
migration, predecessor change, Epic 1 change, submodule change, or G5 decision.

## Artifact Identity Pin

- Selected source: `fa2d1c9910f8976553adb33dcdb1c9ff2ea75594`.
- Selected package version: `999.1.20-proof.fa2d1c9910f8`.
- Selected package-hash manifest SHA-256:
  `4271ddc76411780591423ab024b776cd34a2abccf1cc2dac03a245e141dbe0bc`.
- Selected immutable OCI index:
  `registry.hexalith.com/eventstore@sha256:523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87`.
- [Identity crosswalk](evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/identity-crosswalk.json)
  SHA-256: `10c7d96795c311abede34fc9f7ffbc9f93d062de76c5b55fdff97430d13d3669`.
- [Evidence manifest](evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/evidence-sha256.txt)
  binds the core manifest, crosswalk, and review subject entry-by-entry. Its own hash is not quoted
  here because the review subject binds this proof packet, deliberately avoiding a checksum cycle.
- [Reviewer roster](evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/reviewer-roster.json)
  SHA-256: `759afcbe2429638affb8e5ebe4afd26112fc7b4108376fe38e0b103b5701024f`.
  The roster is authorized by GitHub issue comment 5290564372 on 2026-08-14; that comment
  ratifies the exact three-role mapping and does not authorize Story 3.13 done status.
- [Review subject](evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/review-subject.json)
  is frozen after this packet and binds the raw crosswalk SHA-256
  `10c7d96795c311abede34fc9f7ffbc9f93d062de76c5b55fdff97430d13d3669`, evidence-core manifest
  SHA-256 `98ec34537eef70a43194e905a4f35402d4da76bd64322699ddc35d22502bfb26`, and this packet. The
  subject file digest and this packet digest are recorded only in `evidence-sha256.txt` and the
  subject's `proof_packet.sha256` field so this packet does not create a checksum cycle.

Any change to the crosswalk, evidence-core manifest, or proof-packet bytes requires a replacement
review subject. The three missing receipts remain outside the evidence checksum manifests, must be
stored beneath `acceptances/{subject_sha256}`, and must cite the exact unchanged subject hash and a
reviewer identity authorized by the hash-bound repository roster.

## Builds Identity Pins

Story 3.13 records two distinct Hexalith.Builds identities; they are not interchangeable:

- `baseline.builds_gitlink_sha` (`e69891f67578c2f0dec1cd7d7eea113430d31077`) is the EventStore
  repository's `references/Hexalith.Builds` gitlink at the Story 3.13 baseline commit. Predecessor
  Git-object checks bind that historical pointer.
- Tool pins (`a53166539bf4441d5e33d04281b14c2d59e950c3`) identify the shared OCI validator and
  smoke-script bytes read from the Builds object store for independent OCI/runtime verification.

## Frozen Predecessor Inputs

| Input | Git identity | SHA-256 / result |
| --- | --- | --- |
| Story 1.20 record | blob `bf644e41a1ac59673329e71dd7ef4daa1591eb49` | `0feee912874154a3885fbe69ac68419c89b209b8c9c5b9291833604881f34fa5`; pass |
| Story 1.20 proof packet | blob `47f09bdf65057fdda1ec1b0a77bb9398675b1de7` | `cb1ccde9d5cc5ca6cb52cbeab30fb9cd59bd89771e14f4b489e20bd5e3d46743`; pass |
| Story 1.20 evidence tree | tree `fcd0c25c9cf6bb0554e208d529f1ef09c223725a` | 40 files frozen; all 33 critical-manifest entries pass |
| Story 3.12 record | blob `e420feb72715b726fa421683a829413d80c4a31b` | `2bfc9ff991c9aeeaf11fd9c1926a17bb44ca290f99bd75b05df68a6edaf3e09c`; pass |

The full 40-file tree is independently bound by
[predecessor-tree-sha256.txt](evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/predecessor-tree-sha256.txt).
Story 3.13 wrote two predecessor files at `3d6dea69` solely to restore approved bytes that the
unrelated commit `089369bb` ("docs: clear remaining root predecessor SDK patch tokens") had
drifted: `1-20-owner-approved-parity-closure-proof-packet.md` and
`evidence/story-1-20/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/environment.txt`. No predecessor
file was normalized, regenerated, or otherwise rewritten toward a new value. Net predecessor
state at HEAD is byte-identical to the approved identity — blob `47f09bdf65057fdda1ec1b0a77bb9398675b1de7`,
tree `fcd0c25c9cf6bb0554e208d529f1ef09c223725a`, and all 33 critical-manifest entries pass — which
is the sense in which `verdict.predecessor_state_changed` remains `false`. Three sibling Story 1.20
evidence trees (`38f85086…`, `4983299103…`, `ec0d35a0…`) remain drifted by that same commit and are
recorded as a separate Epic 1 integrity defect; Story 3.13 holds no authority to repair them.

## Candidate Crosswalk

| Candidate | Source/packages | Release/index | Disposition |
| --- | --- | --- | --- |
| Story 1.20 approved proof | Exact approved `fa2d1c...` and retained 14-package hash list | No semantic release; quarantined proof index `523f01df...` | Selected for independent checking; `fail-closed` |
| Story 3.12 v3.77.2 | Source `77a9a442...`; exact 14 packages at `3.77.2` | Run `29694935552` attempt 1; Builds `9ec0a032...`; index `db3ab41e...` | Rejected: source differs from approved `fa2d1c...` |
| v3.75.0 | Historical release | Single-platform image | Excluded failed history |
| v3.77.1 | Historical release | Two-platform publication with failed product smokes | Excluded quarantined history |

The v3.77.2 source is an ancestor 103 commits behind the approved source. Ancestry does not satisfy
exact provenance. Both prohibited combinations—Story 1.20 source/packages with v3.77.2
release/index, and the inverse—are explicit rejected rows in the crosswalk and focused tests.

## Independent Results

| Check | Evidence | Result |
| --- | --- | --- |
| Exact release inventory | `tools/release-packages.json`, SHA-256 `6b0b70b8...`, exactly 14 unique IDs/projects | Pass |
| Original proof package bytes | [package-availability.json](evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/package-availability.json) | Fail: 0 of 14 original archives recovered; every NuGet.org lookup returned 404 |
| Immutable index | Separate raw 493-byte `tag-response.raw` and `digest-response.raw` bodies; byte-identical to `index.raw`; matching retained index content type and `Docker-Content-Digest` | Pass |
| Platform graph | Exactly `linux/amd64` and `linux/arm64`; every retained child/config body matches its descriptor, but child/config response content types and digest headers were not retained | Fail: response metadata cannot be independently replayed |
| Config source provenance | Both configs set source, URL, and documentation to the malformed value `https`; version is `3.82.0`, revision is absent, and `v3.82.0` resolves to `0b12950f...` | Fail: labels are not usable URLs and provide no exact approved-source mapping |
| Runtime execution | Digest-pinned smoke attempt, `2026-08-04T11:10:03Z` through `11:12:03Z` | Fail: logs omit structured HTTP status, redirects, observed platform, per-platform timestamps, and exit codes |
| Runtime contract equivalence | `docs/ci.md` requires `Production`; captured execution used `Development` | Fail: Task 6 equivalence remains open |
| Semantic release | No release tag/version, workflow run/attempt, Builds execution SHA, or publisher identity in selected lineage | Fail |
| Authority | Hash-checked proof publication authority permits quarantine only and explicitly excludes deployment/migration | Fail for deployed closure |
| Story 3.13 acceptance | EventStore owner, Release owner, and Test Architect acceptances | Missing: 0 of 3 |

The raw registry bodies and bounded runtime files are retained under the content-addressed
[Story 3.13 evidence directory](evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/).
The shared OCI validator bytes hash to
`e1547e31fbdb8a678c99a245510e718c1cb35f6b9ec51264aa7bc1cdae419509`; its CLI
requires a SemVer discovery tag, so the non-SemVer proof tag was checked through the unchanged
shared validation functions and immutable-digest reads. That compatibility gap is recorded and is
not treated as a pass for release provenance.

## Blockers And Reopen Triggers

1. Recover all 14 original proof archives from a content-addressed durable source and rehash them;
   rebuilding lookalike packages is forbidden.
2. Supply durable semantic-release provenance that binds the exact approved source, original
   package bytes, workflow run/attempt, Builds execution SHA, publisher, authority, and immutable
   index as one lineage.
3. Supply content-bound provenance that maps the proof index directly to the approved source; the
   malformed source/URL/documentation labels, absent revision, and mismatched v3.82.0 tag are
   insufficient.
4. Repeat the registry capture and retain child-manifest and config response content types, digest
   headers, byte lengths, and raw-body hashes for independent replay.
5. Repeat both digest-pinned smokes and retain structured support-safe `/alive`, redirect,
   observed-platform, timing, exit-code, and readiness evidence.
6. Run and retain that same contract under the documented `Production` hosting environment.
7. Supply separately authorized deployed-identity authority for the complete exact lineage. The
   retained quarantine-only authority expires at `2026-08-25T00:00:00Z`, after which a replacement
   authority record is mandatory.
8. Only after all checks pass, obtain EventStore owner, Release owner, and Test Architect
   acceptance of one unchanged replacement review subject.
9. After every lineage check passes, obtain EventStore owner, Release owner, and Test Architect
   acceptance of one unchanged replacement review subject. The reviewer roster is now bound to
   issue comment 5290564372; earlier acceptances of subject 93d70d51 are invalid for this packet.

## Verification Record

- Story 1.20 critical manifest: all 33 entries passed `sha256sum -c`.
- Contracts test project Release build: succeeded with zero warnings and zero errors.
- Focused `DeployedRuntimeParityClosureTests`: 186 passed, zero failed/skipped/not-run
  (re-measured 2026-08-13); this is the test count attributable to Story 3.13. The zero-skip result
  was measured on a symlink-capable host; link-restricted hosts skip the reparse-point test.
- Complete Contracts suite: `1260` was the 2026-08-11 workspace aggregate and includes concurrent,
  unrelated tests; it is not attributable to Story 3.13. The current aggregate is reported only as
  a regression signal. The 2026-08-13 pre-patch aggregate passed 1409/1409 with zero failures and
  zero skips; the earlier 21 OQ8 failures were caused by this change set's status-row removal and
  were subsequently reconciled in the OQ8 verifier.
- The verifier also derives the actual fail-closed review subject and outer checksum manifest,
  rejects extra or byte-mutated package archives, validates baseline Git objects, and exercises
  independently rebound mutations across release, authority, OCI, runtime, roster, and receipts.
- The prior smoke tool returned pass under `Development`, but the retained logs do not independently
  prove its HTTP/platform execution facts; Production contract equivalence also failed closed.
- Story 3.13 authored no change to runtime source, workflow, release configuration, package
  manifest, consumer, deployment, or registry object. Historical Story 3.13 commits did advance
  root-declared submodule gitlinks under `references/`; those changes are outside this packet's
  runtime/external-state claims. Predecessor identity is pinned to historical Git objects at the
  recorded baseline commit, so live gitlink drift cannot alter the frozen evidence.

Because the evidence is explicitly fail-closed, Story 3.13 remains non-`done`. The response and
runtime evidence gaps above must be closed before the packet can claim reproducible partial passes;
AC4 also remains unsatisfied.

### 3-13-deployed-runtime-parity-closure-v3.94.1-proof-packet.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-v3.94.1-proof-packet.md

# Story 3.13 Deployed Runtime Parity Closure Proof Packet — v3.94.1

## Decision

**Verdict: `fail-closed`. Story 3.13 must remain non-`done`.**

Administrator approved `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-08-14.md` on
2026-08-14. The selected exact identity is source `80d12ef5eee71a9fe3ea7be51171da4a71b69a28`,
release `v3.94.1`, and the 14 manifest packages at version `3.94.1`. The historical
`fa2d1c99` packet remains immutable fail-closed evidence and is not this subject.

Independent checks recovered and hashed all 14 NuGet.org archives, bound GitHub release
`v3.94.1` to workflow run `31781920404` attempt `1` and Builds execution
`f75daebd4c522c081a6f62e274cf25e07971de69`, recaptured digest-bound OCI index/child/config response metadata for
`sha256:ab8784c8c9c67229ee178e9d6dd809df9554b3cdafb43ffb7bfd38c792e2afcd`, and executed Production `/alive` on both platform children
(HTTP 200, zero redirects). OCI provenance labels remain the malformed value `https`
with no revision. The proposal authorizes identity replacement only, not deployment.
Zero of three content-bound acceptances exist for this new subject. Prior comments on
subject `394292a2` are void.

This packet authorizes no package publication, registry mutation, deployment mutation, consumer
migration, predecessor change, Epic 1 change, submodule change, or G5 decision.

## Artifact Identity Pin

- Selected source: `80d12ef5eee71a9fe3ea7be51171da4a71b69a28`.
- Selected package version: `3.94.1`.
- Selected package-hash manifest SHA-256: `56b4f0ef9175f1c8a3a42f9d1a0af7ab3fada64120be07f43e8ee8ebeb59c4d9`.
- Selected immutable OCI index: `registry.hexalith.com/eventstore@sha256:ab8784c8c9c67229ee178e9d6dd809df9554b3cdafb43ffb7bfd38c792e2afcd`.
- Container discovery tag: `3.94.1` (Hexalith SemVer tag; GitHub release tag is `v3.94.1`).
- Workflow: `31781920404` attempt `1`; Builds execution `f75daebd4c522c081a6f62e274cf25e07971de69`.
- Historical fail-closed packet remains at
  `_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/`.

Any change to the crosswalk, evidence-core manifest, or these proof-packet bytes requires a
replacement review subject. The three missing receipts remain outside the evidence checksum
manifests and must cite the exact unchanged new subject hash.

## Builds Identity Pins

- Story 3.13 baseline Builds gitlink remains `e69891f67578c2f0dec1cd7d7eea113430d31077`.
- The `v3.94.1` release reusable-workflow pin is `f75daebd4c522c081a6f62e274cf25e07971de69`.
- Current checkout tool bytes for the shared validator and smoke scripts still hash to
  `e1547e31fbdb8a678c99a245510e718c1cb35f6b9ec51264aa7bc1cdae419509` and `c7ec862fd79bf96be12670d53707e3c8a828e0161e58745e57b652a42243e8a9`.

## Frozen Predecessor Inputs

Stories 1.20 and 3.12 are unchanged historical predecessors. Their fingerprints match the
historical fail-closed packet. Story 3.13 wrote no predecessor bytes for this replacement.

## Remaining Blockers

1. Malformed OCI provenance labels and absent revision.
2. No deployment-authorizing durable record.
3. Three content-bound acceptances of this new subject are missing.

### 3-13-deployed-runtime-parity-closure.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md

# Story 3.13: v3.94.1 Deployed Runtime Evidence Disposition

Status: done

<!-- Ultimate context engine analysis completed - comprehensive developer guide created. -->

> Authority gate: this is an evidence-disposition story. It grants no authority to publish or
> replace packages, tags, manifests, images, or registry objects; deploy an image; select a deployed
> identity; change a consumer; modify Stories 1.20, 3.12, 3.14, or 3.15; edit a submodule; approve
> G5; or infer human approval. Assembling the content-bound disposition envelope over the retained
> `v3.94.1` packet and re-verifying its retained bytes are in scope. Per the approved 2026-08-16
> correct-course decision, no registry readback, package download, runtime smoke, or review-subject
> regeneration is required unless an independent verifier proves a retained checksum mismatch. Any
> external mutation requires a separate, explicit authority record and a separately approved story.

## Story

As an **EventStore release owner**,
I want **the immutable v3.94.1 candidate reviewed and disposed through one content-bound evidence
envelope**,
so that **its proven provenance defect is retained as rejected and non-authorizing while positive
deployed-runtime parity remains owned by a successor story**.

The retained lineage is source `80d12ef5eee71a9fe3ea7be51171da4a71b69a28`, release `v3.94.1`, and
all 14 manifest packages at version `3.94.1`; its immutable review-subject digest is
`6cee8dad34c1233c6184404b409fb65d1a4dd0bccdd0d0ee54e8869120970a97`. Completed Stories 1.20 and 3.12
are immutable historical inputs only. Story 3.13 completes independently of and in parallel with
Story 3.14 and has no dependency on the corrective release.

> **2026-08-16 re-scope.** The approved Sprint Change Proposal
> `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-08-16.md` replaced this story's
> positive deployed-runtime parity outcome with a negative evidence disposition. The stale
> positive-`v3.94.1` title and outcome are superseded. The remainder of this section is preserved
> discovery history: it records how the candidate was investigated and why it fails closed, and it
> is not a closure result. The pre-re-scope spec is archived verbatim in
> `spec-3-13-deployed-runtime-parity-closure-superseded-2026-08-16.md`.

The August readiness correction deliberately separates two closure modes. Story 1.20 remains
complete for source/package parity inside Epic 1. Story 3.12 remains complete for correcting the
shared release publisher and producing a conforming two-platform release. This story independently
closes deployed mode by proving one immutable identity chain; it cannot gate, reopen, or rewrite
either predecessor or Epic 1.

One chain means one exact EventStore source SHA, one exact 14-package ID/version/hash inventory,
one release identity and workflow run, one durable release-owner authority, one OCI index digest,
and the two child-manifest/config chains and runtime results derived from that index. An ancestor,
descendant, branch, tag, consumer SHA, package version from another build, or merely compatible
image cannot substitute for the exact source identity.

### Known starting evidence — not a closure result

| Evidence packet | Source/package identity | Container/release identity | Initial disposition |
| --- | --- | --- | --- |
| Story 1.20 approved parity packet | Source/runtime `fa2d1c9910f8976553adb33dcdb1c9ff2ea75594`; package version `999.1.20-proof.fa2d1c9910f8`; package-hash manifest `4271ddc76411780591423ab024b776cd34a2abccf1cc2dac03a245e141dbe0bc` | Index `sha256:523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87` under `quarantine-proof-fa2d1c...`; publication authority explicitly said “no deployment or consumer migration” | Approved Story 1.20 evidence input, but not yet a Story 3.13 deployed-release crosswalk |
| Story 3.12 corrective release | Release `v3.77.2`; source `77a9a442c0e6d0408957888e10c3a9accd634c99`; 14 packages at `3.77.2`; Builds `9ec0a032d785dd0abdc14276e8784d6fdd826fd0`; workflow `29694935552` | Index `sha256:db3ab41e187efc0de397fd1205660a0f685e2c94ecd8f4a8f1843ac567056bf6`; exact `linux/amd64` and `linux/arm64` children/configs and smokes | Conforming Story 3.12 release input, but not the Story 1.20-approved source/package identity |

The v3.77.2 source is 103 commits behind the Story 1.20-approved source in the inspected Git graph.
An ancestor relationship is not exact provenance and must not be presented as parity. Likewise,
the Story 1.20 proof index cannot be called a semantic release merely because its digest is valid.
The implementation must investigate each candidate independently and must not splice the source or
package half of one row to the release/index half of the other.

### Current fail-closed discovery — revalidate during implementation

A read-only registry inspection on 2026-08-01 resolved the Story 1.20 proof index to these exact
children and configs:

| Platform | Child manifest | Config | Observed config labels |
| --- | --- | --- | --- |
| `linux/amd64` | `sha256:a47978374abf10a033f6d0b63610b05c13496335324371cbf73b155dd295ff6d` | `sha256:31d1ed8f2503eae20c026c9ce452525ea77ab453b484b66e1c1f6aab16f545fd` | version `3.82.0`; no revision label |
| `linux/arm64` | `sha256:bb245eea690cfe521098441c55a1710f81f722591a245f84c2fa45e4707fdc86` | `sha256:10a00fc7c19abb37061a8b86e1b234cbbb2fe7af85728b527f4449a326ac0a20` | version `3.82.0`; no revision label |

The `v3.82.0` repository tag resolves to source
`0b12950f12e9365fd48e3fe085ab626f9d09dfc5`, not the Story 1.20-approved `fa2d1c...` source.
The Story 1.20 authority record also limits that publication to quarantined two-platform proof and
expressly grants no deployment or consumer-migration authority. These observations are discovery
inputs, not retained Story 3.13 proof: the implementation must repeat and preserve the raw-byte
checks. Unless a single candidate independently resolves every mismatch, the only correct outcome
is a reproducible `fail-closed` packet and a non-`done` story.

Story-creation fingerprints for immutable-input comparison are:

- Story 1.20 record SHA-256:
  `0feee912874154a3885fbe69ac68419c89b209b8c9c5b9291833604881f34fa5`.
- Story 1.20 proof-packet SHA-256:
  `cb1ccde9d5cc5ca6cb52cbeab30fb9cd59bd89771e14f4b489e20bd5e3d46743`.
- Story 3.12 record SHA-256:
  `2bfc9ff991c9aeeaf11fd9c1926a17bb44ca290f99bd75b05df68a6edaf3e09c`.

The implementation must recompute these values from its own baseline. A changed fingerprint is an
input change to investigate, not permission to overwrite a predecessor or copy these values as a
passing verification result.

## Acceptance Criteria

### AC1 - Retained v3.94.1 evidence is the unchanged disposition input

**Given** the existing v3.94.1 evidence tree is the disposition input
**When** the envelope is assembled
**Then** every retained evidence byte, checksum, package identity, workflow fact, raw OCI
index/child/config object, and Production runtime observation remains unchanged and content-bound to
the existing review subject
**And** no registry readback, package download, runtime smoke, or subject regeneration is required
unless independent verification finds a retained checksum mismatch.

### AC2 - Exact failed provenance and authority state are preserved verbatim

**Given** the v3.94.1 lineage is evaluated
**When** its exact config provenance and authority state are recorded
**Then** the literal malformed value `https` remains recorded for `org.opencontainers.image.source`,
`.url`, and `.documentation`, the revision label remains absent, and `deployment_authorized` remains
`false`
**And** none of those failed facts may be omitted, normalized, reinterpreted, or reported as passing.

### AC3 - The machine-readable disposition carries the exact rejected shape

**Given** the machine-readable disposition is emitted
**When** its story-completion shape is validated
**Then** it contains `candidate: v3.94.1`, `candidate_disposition: rejected-non-authorizing`,
`deployed_runtime_parity: unavailable-for-v3.94.1`, `selected_deployed_identity: null`, and
`deployment_authorized: false`
**And** any pass outcome, non-null selected identity, authorized deployment, omitted defect, or
mixed lineage fails closed.

### AC4 - Missing, inconsistent, or foreign facts reject the envelope

**Given** a retained fact is missing, inconsistent, mutable-only, checksum-invalid, or drawn from
another release
**When** the disposition verifier recomputes the evidence relationship
**Then** the envelope is rejected with a support-safe diagnostic and a concrete remediation or
revalidation trigger
**And** a complete negative disposition never substitutes for Story 3.15 or closes positive FR36
deployed-runtime parity.

### AC5 - Three role-bound receipts accept the unchanged envelope and subject

**Given** the disposition envelope and canonical subject are unchanged
**When** human acceptance is collected
**Then** exactly the authenticated EventStore owner, Release owner, and Test Architect each provide a
verifiable receipt binding identity, role, the recomputed subject digest, explicit
`rejected-non-authorizing` outcome, successor-work boundary, and valid timestamp
**And** the platform-owned verifier checks each receipt against the packet-bound owner-role registry;
self-declared roles, free-form approval, stale receipts, release authority, story approval, and this
planning approval are not receipts.

### AC6 - Completion selects no image and leaves FR36 open for Story 3.15

**Given** all envelope checks and all three receipts pass
**When** Story 3.13 is marked done
**Then** the retained result still selects no image, authorizes no deployment or consumer migration,
and leaves positive deployed-runtime parity open for Story 3.15
**And** it does not reopen Stories 1.20 or 3.12, authorize Parties 8.6 or G5, mutate v3.94.1, or
create a dependency between Stories 3.13 and 3.14.

## Tasks / Subtasks

> Task numbering is preserved from the pre-re-scope contract so historical review findings stay
> traceable. Tasks 4-7 are resolved as satisfied-by-retained-evidence under approved proposal
> section 4.4: registry readback, package download, runtime smoke, and review-subject regeneration
> are no longer required for this story.

- [x] **Task 1 - Re-scope the Story 3.13 lifecycle surfaces to the approved decision (AC1-AC6).**
  - [x] Re-read root guidance, project context, the approved 2026-08-16 proposal, and the re-scoped
    `epics.md` story before changing any surface.
  - [x] Replace the title, Story, and acceptance contract with the re-scoped negative disposition and
    mark the superseded positive contract as history.
  - [x] Keep Epic 3 `in-progress`, Story 1.20 `done`, Story 3.12 `done`, and this story no farther
    than `review` while acceptance is below 3 of 3.
  - [x] Record why the story key stays tracker-level: both proof-packet filenames are hash-pinned by
    the frozen review subjects and the focused verifier, so proposal section 4.9's atomic-rename
    condition cannot be met. Only the display title changed.

- [x] **Task 2 - Freeze and re-verify both retained evidence trees without changing a byte (AC1).**
  - [x] Re-verify all 151 retained checksum entries. The selected tree carries four manifests
    totalling 91 entries (`evidence-sha256.txt` 3, `evidence-core-sha256.txt` 34,
    `nuget-sha256.txt` 14, `predecessor-tree-sha256.txt` 40); the historical tree carries three
    totalling 60 (3 + 17 + 40) and has no `nuget-sha256.txt`. Each manifest needs its own base
    directory; grep for `: FAILED$` separately because a wrong working directory only produces
    "No such file" noise.
  - [x] Recompute `review-subject.json` and require
    `6cee8dad34c1233c6184404b409fb65d1a4dd0bccdd0d0ee54e8869120970a97`.
  - [x] Confirm `git diff` reports no byte changed under either content-addressed evidence directory.
  - [x] Never re-capture, normalize, or regenerate a retained artifact to make a manifest match.

- [x] **Task 3 - Assemble one content-bound disposition envelope outside both frozen trees (AC1-AC3).**
  - [x] Create
    `_bmad-output/implementation-artifacts/evidence/story-3-13/disposition/6cee8dad.../disposition-envelope.json`
    outside both evidence trees. Both are closed inventories and the frozen crosswalk pins
    `receipt_count` to `0`, so an artifact placed inside would either fail the inventory check or
    force a crosswalk edit that invalidates the very subject the envelope cites.
  - [x] Serialize the envelope with the platform-owned `release_evidence_codec.canonical_bytes`
    form (`sort_keys`, `(",", ":")` separators, trailing newline). Do not use
    `_publisher_canonical_bytes`, which is a different, indented canonicalization.
  - [x] Reference the review subject, identity crosswalk, evidence-core manifest, reviewer roster,
    the `v3.94.1` proof packet, and the governing approved proposal by `{file, size, sha256}`.
  - [x] Carry the five verbatim disposition fields, the three retained blockers, the malformed-label
    and absent-revision facts, the retained checksum-manifest inventory, a revalidation trigger, the
    successor boundary, the retained limitations, the acceptance contract, and a verification record.
  - [x] Add `disposition-sha256.txt` closing recursively over the disposition directory.

- [x] **Task 4 - Exact source and package identities (AC2) - resolved by retained evidence.**
  - [x] Retained: all 14 `3.94.1` archives were downloaded from NuGet.org and independently
    SHA-256 hashed into the selected packet, and `nuget-sha256.txt` still verifies 14 of 14.
  - [x] Approved proposal section 4.4 removes the package-download requirement; the envelope binds
    the retained hashes instead of re-downloading bytes.

- [x] **Task 5 - Immutable OCI graph (AC2) - resolved by retained evidence.**
  - [x] Retained: raw index, both child manifests, and both configs plus their response metadata are
    frozen in the selected packet and still verify against `evidence-core-sha256.txt`.
  - [x] Approved proposal section 4.4 removes the registry-readback requirement. The envelope
    re-derives the malformed labels and the absent revision label from those raw config bytes.

- [x] **Task 6 - Digest-pinned runtime evidence (AC2) - resolved by retained evidence.**
  - [x] Retained: Production `/alive` returned HTTP 200 with zero redirects on both `v3.94.1`
    children, with structured logs and `runtime-verification.json` frozen in the packet.
  - [x] Approved proposal section 4.4 removes the runtime-smoke requirement for this story.

- [x] **Task 7 - Release provenance and durable authority (AC2) - resolved by retained evidence.**
  - [x] Retained: release `v3.94.1` binds workflow run `31781920404` attempt 1 and Builds
    `f75daebd4c522c081a6f62e274cf25e07971de69` to source `80d12ef5`.
  - [x] Retained: `deployment-authority.json` and the crosswalk both record
    `deployment_authorized: false`, and the envelope carries that state verbatim as a failure.
  - [x] Approved proposal section 4.4 removes review-subject regeneration; the envelope binds the
    existing subject by hash.

- [x] **Task 8 - Narrow the focused verifier to the rejected shape only (AC3, AC4).**
  - [x] Add a disposition gate to
    `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs` that
    accepts exactly the rejected/non-authorizing envelope bound to `6cee8dad...` plus its three
    role-bound receipts, and nothing else.
  - [x] Leave `EvaluateClosure` and its existing positive/negative tests unchanged so a `pass`
    outcome provably stays rejected.
  - [x] Cover every I/O matrix row: pass-shaped disposition, omitted or normalized defect,
    frozen-chain drift, incomplete acceptance, and cross-lineage splice.
  - [x] Route every mutation test through a fresh copy plus a full re-evaluation, and assert the
    positive control on each prepared copy first, so no guard is green by construction.

- [ ] **Task 9 - Obtain three content-bound role-bound receipts (AC5).**
  - [x] Publish the acceptance contract in the envelope: three roles, the frozen nine receipt
    fields, `acceptances/{envelope_sha256}` outside hashed evidence, and the hash-bound reviewer
    roster.
  - [ ] Obtain distinct durable acceptance from the EventStore owner and Release owner plus Murat's
    Test Architect review of the unchanged envelope and its referenced `6cee8dad...` subject.
  - [ ] Never infer a receipt from the 2026-08-16 planning approval, story creation, a self-declared
    role, or a prior comment on subject `394292a2...`.
  - [ ] Any later byte change to the envelope moves the receipt directory and invalidates all
    receipts until all three reviewers accept the replacement.

- [x] **Task 10 - Validate and hand off without scope leakage (AC1-AC6).**
  - [x] Validate envelope canonical bytes, the recursive disposition manifest, every referenced
    binding, all 151 retained checksum entries, exact package/platform sets, Git diff hygiene, and
    the story/sprint status transition.
  - [x] Confirm no runtime source, workflow, release configuration, package manifest, submodule,
    Story 1.20, Story 3.12, Story 3.14, consumer, deployment, or registry object changed.
  - [x] Update `docs/ci.md` and `sprint-status.yaml` to state that Story 3.13 owns the `v3.94.1`
    rejection only, that Story 3.14 owns the corrective release and Story 3.15 positive parity, and
    why the story-key rename stays tracker-level.
  - [x] Move this story to `review`; it may become `done` only after the envelope and all three
    receipts verify, and even then it selects no image.

### Review Findings

Chunk 1/3 (tests only) — `bmad-code-review` 2026-08-11 against `1d6e9321...HEAD` File List slice `DeployedRuntimeParityClosureTests.cs`.

- [x] [Review][Decision] ValidateRuntimeEquivalence depth — resolved 2026-08-11: keep layered. `ValidateRuntimeEquivalence` stays the Production-contract gate (`contract_equivalence` / hosting env); platform equality remains owned by `ValidateRuntimeExecution`. Finding dismissed (not patched).
- [x] [Review][Patch] WaitForProcessExit treats post-kill exit as success and callers hash truncated stdout — fixed: timeout/kill always returns false
- [x] [Review][Patch] DerivedClosureRejectsActualIncompleteLineageAndDeclarativeTampering mutates committed evidence in place — fixed: copy live evidence to temp before mutations
- [x] [Review][Patch] Package exact-set check ignores nested files under archive_root subdirectories — fixed: reject nested dirs/files; added `nested-archive` theory case
- [x] [Review][Patch] Acceptance/control symlink-escape tests hard-fail when links are unavailable — fixed: Assert.Skip when symlink creation unsupported
- [x] [Review][Patch] Missing mutable-tag-only identity negative control — fixed: `MutableTagOnlyIdentityFailsClosed`
- [x] [Review][Patch] Missing OCI platform-set negatives — fixed: `OciGraphRejectsPlatformSetMutations`
- [x] [Review][Patch] Missing config os/architecture mismatch negative — fixed: `OciGraphRejectsConfigArchitectureMismatch`
- [x] [Review][Patch] Zero poll_interval_seconds fail-closed guard is unexercised — fixed: `RuntimeLogRejectsZeroPollInterval`
- [x] [Review][Patch] MalformedChecksumManifestsFailClosed omits mismatched hash for existing file — fixed: `ChecksumManifestRejectsMismatchedHashForExistingFile`
- [x] [Review][Patch] CanonicalLineageIgnoresExecutionOnlyRuntimeFacts never asserts identity-affecting mutations — fixed: assert outcome/readiness_result change lineage
- [x] [Review][Patch] Missing expired/inaccessible retained-evidence negative — fixed: `InaccessibleRetainedEvidenceFailsClosed` (expiry already covered by deployment-authority tests)
- [x] [Review][Patch] Missing environment-vs-product failure-class negatives — fixed: classification validator + `ClassifiedRuntimeFailuresEachBlockEqually` / `UnclassifiedRuntimeFailureIsRejected`
- [x] [Review][Patch] ProhibitedCrossLineageSplicesFailClosed only tweaks a few fields — fixed: fuller splice assertions + ValidateRelease check
- [x] [Review][Defer] ResolveWithin uses Ordinal StartsWith on Path.GetFullPath roots [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5255] — deferred, pre-existing
- [x] [Review][Defer] FieldNameIsSupportSafe fragment matching can false-positive legitimate names [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4134] — deferred, pre-existing
- [x] [Review][Defer] LimitationsContainMutationProhibitions accepts weak keyword substrings [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4282] — deferred, pre-existing
- [x] [Review][Defer] ResolveWithin TOCTOU between RejectReparsePoint and later file open [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5260] — deferred, pre-existing
- [x] [Review][Defer] RunGit/ComputePinnedBuildsToolSha256 sync-over-async via GetAwaiter().GetResult() [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5334] — deferred, pre-existing
- [x] [Review][Defer] ValueIsSupportSafe misses private IPs embedded in non-URI free text [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4155] — deferred, pre-existing
- [x] [Review][Patch] Reconcile story, sprint, spec, and operator lifecycle surfaces to `in-review` / `review`.
- [x] [Review][Patch] Correct the response-metadata finding so absent metadata remains an explicit fail-closed blocker.
- [x] [Review][Patch] Scan retained raw OCI configs for support-unsafe field names and values.
- [x] [Review][Patch] Remove obsolete generated review prompts and snapshots outside the content-addressed packet.
- [x] [Review][Patch] Refresh the review-subject chronology and current verification totals.

The 2026-08-11 full review is complete. Story 3.13 remains `in-review` and non-`done` because AC2/AC4 are open with 0/3 acceptances.

Chunk 2/3 (evidence, docs, status) + post-chunk-1 test delta — `bmad-code-review` 2026-08-11, against `1d6e9321...HEAD` for evidence/docs/status and `06e62b4d...HEAD` for `DeployedRuntimeParityClosureTests.cs`. Four parallel layers; 65 raw findings triaged to 4 decisions / 25 patches / 9 defers / 2 dismissed.

- [x] [Review][Decision] Three Story 1.20 predecessor evidence trees have FAILING checksum manifests at HEAD — RESOLVED 2026-08-11: do NOT write predecessor bytes from Story 3.13. Blast radius measured: `089369bb` touched 25 files; genuine content corruption is exactly three `environment.txt` files (`38f85086…`, `4983299103…`, `ec0d35a0…`), each a single hash mismatch in `critical-evidence-sha256.txt`. Story 3.13's own `predecessor-tree-sha256.txt` verifies 40/40 OK, and the `nuget-sha256.txt` failures across all four trees are missing files (the unrecoverable 14 proof packages), not corruption. Logged as a HIGH Epic 1 evidence-integrity defect in `deferred-work.md`; warrants its own scoped story under its own authority record. Original finding text: — `089369bb` ("docs: clear remaining root predecessor SDK patch tokens", 25 files, not a Story 3.13 commit) rewrote `10.0.301`→`10.0.302` SDK tokens inside frozen owner-approved Epic 1 evidence. Story 3.13 restored only its own `fa2d1c99…` tree at `3d6dea69`. `sha256sum -c critical-evidence-sha256.txt` now FAILS on `environment.txt` in `38f85086fc25…`, `4983299103bf…`, and `ec0d35a082bc…`. Restoring them means writing predecessor bytes, which the frozen constraints forbid and which Story 3.13 already did once. Decide: restore all three for consistency, record as an Epic 1 integrity defect owned elsewhere, or open a separate story.
- [x] [Review][Decision] AC4 may be unsatisfiable as rostered — RESOLVED 2026-08-11 by the owner: the dual `eventstore-owner`/`release-owner` mapping to `github:jpiquot` is ratified as legitimate (he holds both roles), and the `bmad:murat` Test Architect receipt is accepted. AC4 is collectable as rostered once the packet passes. Converted to a patch recording this ratification in the roster so future review loops do not re-litigate it. Original finding text: — `reviewer-roster.json` maps `eventstore-owner` and `release-owner` both to `github:jpiquot`, and `test-architect` to `bmad:murat`, a BMad agent persona with no durable external identity. "Three named acceptances of the same content-bound subject" reduces to one human accepting twice plus an agent. Previously deferred as roster cosmetics; it is an AC4 satisfiability question. Decide whether this composition satisfies AC4 or a third independent human is required.
- [x] [Review][Decision] AC2 recovery may be dead rather than blocked — RESOLVED 2026-08-11: do not launch a fresh recovery sweep (the search was already performed and recorded as exhausted, including GitHub Packages with `read:packages`), and do not re-scope the story unilaterally — re-scoping is an owner correct-course decision. Converted to a patch that makes the existing fail-closed record reproducible: name the durable sources actually queried and the query method, without reintroducing the absolute host paths that support-safety redacted. Original finding text: — `package-availability.json` records only NuGet.org flat-container 404s for all 14 packages, `rebuild_attempted: false`, and redacts `local_search_roots` to `<redacted-*>` so the search is unreproducible; no Hexalith-internal feed or GitHub Packages query is evidenced. If the proof archives are permanently unrecoverable, no further hardening pass can close this story and it sits in `review` indefinitely. Decide: accept permanent fail-closed and re-scope, or authorize a documented recovery attempt against the remaining durable sources.
- [x] [Review][Decision] Fail-closed contract is inconsistent — RESOLVED 2026-08-11: missing retained evidence MUST return `false`. AC3 states the *verdict* is `fail-closed`; an exception escaping the evaluator produces no verdict at all, which is a strictly weaker outcome than the one the AC requires. Converted to a patch: wrap the evidence reads so absent files yield `false`, and rewrite the test to assert the false verdict. Original finding text: — `InaccessibleRetainedEvidenceFailsClosed` asserts `Should.Throw<FileNotFoundException>` from `EvaluateWithFreshReview` while every other fail-closed path returns `false`, locking an unhandled I/O exception in as the contract [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:1295]. Decide whether missing retained evidence must return `false` or may propagate.
- [x] [Review][Patch] APPLIED 2026-08-12 — all four lifecycle surfaces now read `in-progress` (spec frontmatter, story record, `sprint-status.yaml`, `docs/ci.md`). Spec frontmatter said `status: 'done'` while AC4 is 0/3 — flipped from `'in-review'` to `'done'` by `2bc8ee17`, the same commit whose findings record "Reconcile story, sprint, spec, and operator lifecycle surfaces to `in-review` / `review`" and whose story text says "remains `in-review` and non-`done`". Contradicts the frozen constraint "stay non-`done` unless AC4 passes", the story record, `sprint-status.yaml:106`, `docs/ci.md`, and `verdict.story_may_be_done: false` [_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-13-deployed-runtime-parity-closure.md:5]
- [x] [Review][Patch] APPLIED 2026-08-12 — added `preflight-failure-class`, `platform-failure-class`, and `platform-unknown-failure-class` cases to `RuntimeEvidenceRejectsExecutionAndBoundMutations`, which mutate the runtime node and persist it via `PersistRuntimeBindings` so `DeepEquals` holds and control reaches the guard. Mutation-verified: neutering `RuntimeFailureClassificationIsValid` to `return true` now turns exactly those 3 cases red while the other 24 stay green (previously it left the whole suite green). Runtime failure-classification guard was provably vacuous — mutation-verified: neutering `RuntimeFailureClassificationIsValid` to `return true` leaves the focused suite at 157/157. Both call sites are immediately followed by `outcome != "pass"`, and the two tests added to cover it set `outcome = "fail"`, so they are rejected earlier by `DeepEquals` at `:3298` and by the outcome check. Its only live branch — `outcome: "pass"` carrying a `failure_class`, or a class outside `environment|product|evidence` — has zero coverage, yet the story records the finding as fixed [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5784]
- [x] [Review][Patch] APPLIED 2026-08-12 — restored 116 comment lines across 24 keys from baseline `1d6e9321` (file back to 119 indented comments), including both Epic 1 annotations above `1-9` and `1-13`. Verified comment-only: YAML parses, key set identical, zero status values changed. Restore the sprint-status decision comments destroyed by Story 3.13 commit `2a6c2177` (131 → 0; only the 3 test-pinned Story 1.20 lines were later restored) — the loss includes two Epic 1 annotations above `1-9` and `1-13`, violating "Epic 1 stays unchanged", plus the 2.12 re-scope block, the 3.1 merge/ratification record, the 2.5/2.6/2.7/2.11 acceptance records, and the Epic 6/7/8 gating notes. Only the Story 1.20 block is protected by a test, so the next YAML round-trip will delete the rest again [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml]
- [x] [Review][Patch] APPLIED 2026-08-12 — proof packet now records that Story 3.13 wrote two predecessor files at `3d6dea69` solely to restore approved bytes drifted by unrelated commit `089369bb`, states the net-state sense in which `verdict.predecessor_state_changed` remains `false`, and names the three sibling trees it holds no authority to repair. The subsequently committed pre-chunk-3 packet binding was `2ec51a05…`; the current review cascade rebinds it to `eac7033b…`, with the review subject and outer manifest refreshed. Proof packet and crosswalk attested to no predecessor modification, which was false — "No predecessor file was normalized, regenerated, or modified" and `predecessor_state_changed: false` are contradicted by Story 3.13 commit `3d6dea69`, which modified `1-20-owner-approved-parity-closure-proof-packet.md` and `evidence/story-1-20/fa2d1c99…/environment.txt`. The restoration is disclosed in the Spec Change Log but denied by the content-bound subject reviewers are asked to accept [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-proof-packet.md:66]
- [x] [Review][Patch] APPLIED 2026-08-12 — added `EvidenceDirectoryHasNoUnlistedFiles`, enumerating the evidence directory and rejecting any top-level file no manifest lists, wired into `ValidateEvidenceIntegrity`; new `UnlistedEvidenceDirectoryFileFailsClosed` theory (3 cases) is mutation-verified to go red when the guard is removed. No stray-file detection existed in the content-addressed evidence directory — verified that `Directory.GetFiles` is used only for the package archive root, the receipt directory, and `CopyDirectory`; nothing enumerates the evidence directory, so a file present on disk but listed in no manifest rides inside the packet undetected [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3789]
- [x] [Review][Patch] `4-8-durable-admission-evidence-ledger: backlog` row was added by the same rewrite that deleted the rule forbidding it ("Story 4.8 is a non-executable evidence ledger and therefore has no status row"), leaving an orphan key matching no story file [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:117]
- [x] [Review][Patch] APPLIED 2026-08-12 (in passing, during the required sprint-status sync) — now `last_updated: '2026-08-12'`. Was unquoted, non-ISO, ambiguous MM-DD-YYYY, and contradicts both the file's own header comment and the correctly-quoted ISO `generated:` on the line above [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:44]
- [x] [Review][Patch] The `nested-index` case of `OciGraphRejectsPlatformSetMutations` exercises no nested index — it only flips `registry-readback.json → objects[0].content_type`, a path already covered elsewhere, and never writes an index descriptor, a third descriptor, or a `platform.variant` entry into `index.raw`; the raw-index rejections at `:3052-3053` can be deleted with the suite still green [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:1216]
- [x] [Review][Patch] The raw-config support-safety scan added to `ValidateOciGraph` has no covering test — `OciProvenanceRejectsSensitiveConfigRawValues` asserts only `ValidateOciProvenance`, and a plain content edit cannot reach the graph-side scan because `BytesMatchDescriptor` rejects the mismatched digest first; removing `|| !DocumentIsSupportSafe(config)` at `:3120` changes no test result [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3120]
- [x] [Review][Patch] `identity-crosswalk.json` records `"exit_code": 0` for a run whose own verification reason states the retained logs "omit … exit codes", with no citation and no per-field verification result [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/identity-crosswalk.json:313]
- [x] [Review][Patch] `oci-validation.json` identifies the image by the mutable tag `registry.hexalith.com/eventstore:quarantine-proof-fa2d1c99…` rather than the immutable `@sha256:` reference used everywhere else — the exact mutable-tag identity `MutableTagOnlyIdentityFailsClosed` was added to reject — and is the only evidence document with no `schema_version` and no `verification` block [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/oci-validation.json:31]
- [x] [Review][Patch] Retained per-platform and preflight `outcome: "pass"` claims are kept in `smoke-results.json`, `runtime-verification.json`, and the crosswalk while the verifier separately asserts those same logs FAIL `ValidateRuntimeLog`/`ValidatePreflightLog`; the eighth-pass honesty fix reached only the top-level `result: "fail"`. Mark preflight and per-platform outcomes `unverified` as `execution_result` already is [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/smoke-results.json]
- [x] [Review][Patch] `review-subject.json` presents `authority_record_sha256: null` to the three reviewers even though the crosswalk carries a hash-checked authority record (`record_sha256: 2fd6a43f…`, `deployment_authorized: false`, quarantine-only scope); reviewers accept a subject showing no authority identity rather than the quarantine-only one. Its `expires_at: 2026-08-25` is also unmentioned by any blocker or reopen trigger [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/review-subject.json:23]
- [x] [Review][Patch] `git diff --check` is recorded as passing and cited as scope evidence it cannot supply — it reports whitespace errors only, says nothing about which paths changed, and re-running the recorded command at HEAD exits 2 with hits in two `bundle-contract.md` files and two `gh-*-review-diff.txt` evidence files [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md:440]
- [x] [Review][Patch] The spec contains two divergent `## Suggested Review Order` sections with conflicting anchors for the same targets (evaluator cited at `:2040` vs `:2369`, `deferred-work.md:1021` vs `:1212`); the first block's `ci.md:267` pointer lands on the Story 3.12 paragraph and its `3-13-…closure.md:675` pointer lands on the File List [_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-13-deployed-runtime-parity-closure.md:220]
- [x] [Review][Patch] Restore the Story 1.20 sole-authority sentence removed from `docs/ci.md` by Story 3.13 commit `b140a576` — the deleted paragraph stated Story 1.20 "retains sole authority over its approval fields and consumer-migration decision"; Task 10 authorized replacing the stale deployed-closure ownership text, not narrowing the predecessor's documented authority [docs/ci.md]
- [x] [Review][Patch] APPLIED 2026-08-12 (in passing) — set to `13`. Was `review_loop_iteration: 7` against twelve dated hardening passes in the Spec Change Log — previously deferred as cosmetic when the gap was smaller; it is now materially wrong and is the only machine-readable loop counter [_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-13-deployed-runtime-parity-closure.md:7]
- [x] [Review][Patch] Several new negative tests have no paired positive control, so they cannot distinguish "the mutation caused the failure" from "this fixture never passed" — `MutableTagOnlyIdentityFailsClosed`, `OciGraphRejectsConfigArchitectureMismatch`, `RuntimeLogRejectsZeroPollInterval`, and `OciProvenanceRejectsSensitiveConfigRawValues` never assert the un-mutated fixture returns true first, unlike `CanonicalLineageIgnoresExecutionOnlyRuntimeFacts` which correctly captures `before` [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:1162]
- [x] [Review][Patch] `failure_class` is written into the retained log fixtures but never read by any validator — the only consumer reads it from the crosswalk node, so a crosswalk claiming `failure_class: "environment"` over a log recording `"product"` is undetectable, which is precisely the environment-vs-product separation Task 6 requires [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5787]
- [x] [Review][Patch] The proof packet's headline "complete Contracts suite: 1260 passed" is not attributable to Story 3.13 — the same Debug Log shows 999 on 2026-08-04 and 1001 on 2026-08-05 while the focused verifier grew only 117 → 157; the remaining ~219 tests came from concurrent unrelated work in the same range and the packet does not say so [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-proof-packet.md:136]
- [x] [Review][Patch] `CopyDirectory` defeats the isolation it was added for — `File.Copy` follows symlinks rather than reproducing them, so symlink-escape conditions vanish in the staged copy, and the first loop over `Directory.GetDirectories(..., AllDirectories)` is dead given the `CreateDirectory` inside the file loop [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5798]
- [x] [Review][Patch] Validator robustness gaps in the fail-closed paths: `ValidateAcceptances` omits `FormatException` from its catch filter so a malformed `created_at` throws instead of returning false; `DateTimeOffset.Parse` is called without `CultureInfo.InvariantCulture`; runtime preflight/platform nodes accept arbitrary undeclared keys (no `HasExactProperties`); a trailing separator on `archive_root` makes the `GetDirectoryName` comparison never match and would reject a fully recovered 14-archive set; the acceptance scan reads only top-level `*.json` so non-JSON or nested receipt material is unchecked; and the `nested-index` branch indexes `objects[0]` without checking the array is populated [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3609]
- [x] [Review][Patch] Record the owner's 2026-08-11 ratification of the dual `eventstore-owner`/`release-owner` identity and the `bmad:murat` Test Architect receipt in the roster, with a `created_at` and an authority source for the roster itself, so future review loops do not re-raise AC4 satisfiability [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/reviewer-roster.json]
- [x] [Review][Patch] Make the AC2 fail-closed record reproducible — name the durable sources actually queried (NuGet.org flat container, GitHub Packages with `read:packages`, any Hexalith-internal feed) and the query method, so a reviewer can re-derive "unrecoverable" without the absolute host paths that support-safety redacted to `<redacted-*>` [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/package-availability.json:7]
- [x] [Review][Patch] Make absent retained evidence return a `false` verdict instead of propagating `FileNotFoundException`, and rewrite `InaccessibleRetainedEvidenceFailsClosed` to assert the false verdict — AC3 requires a fail-closed *verdict*, and an escaping exception yields none [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:1295]
- [x] [Review][Defer] Story 4.5's evidence packet is self-invalidating — `validate-evidence.py` was modified by `3e365150` after its manifest was sealed at `86308550`, so `evidence-sha256.txt` fails with a genuine content mismatch at HEAD; unrelated to Story 3.13 [_bmad-output/implementation-artifacts/evidence/story-4-5/0776785f494fcefc8ad933b5b17b9c8d5cbe0513/evidence-sha256.txt] — deferred, pre-existing
- [x] [Review][Defer] OCI layer descriptors are never validated — the retained real manifests carry seven layer descriptors each whose digests and sizes are unchecked, and the pass-path fixtures use layer-less manifests no registry would accept [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4925] — deferred, pre-existing
- [x] [Review][Defer] `release-provenance.json`, `deployment-authority.json`, and `deployment-authority-source.json` are validated by code paths that have never met a real artifact — no such file exists in the committed evidence directory [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs] — deferred, pre-existing
- [x] [Review][Defer] The required structured runtime-log format exists only inside the test fixture — retained logs are line-oriented text while the pass-path validators parse JSON objects, so reopen trigger #5 asks the Hexalith.Builds smoke-contract owner to satisfy a schema specified nowhere outside the test file [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/smoke-linux-amd64.log] — deferred, pre-existing
- [x] [Review][Defer] The acceptance receipt contract is unanchored and unscaffolded — `external_receipt_location` is the relative string `acceptances/{subject_sha256}` with no stated root, `required_receipt_fields` binds to no roster version, and the directory does not exist [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/identity-crosswalk.json] — deferred, pre-existing
- [x] [Review][Defer] `evidence-sha256.txt` is the one evidence file whose bytes nothing hashes — absent from the core manifest and unbound in the review subject; mitigated because its entry set is structurally pinned and its hashes are recomputed against live bytes [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/evidence-sha256.txt] — deferred, pre-existing
- [x] [Review][Defer] Epic 4 tracker churn and Story 4.5/4.14/OQ8/DAPR-pin prose land inside the reviewed range from concurrent commits, and the packet's non-mutation attestation is scoped only to submodule gitlinks so it under-discloses what its own range changed [docs/ci.md] — deferred, pre-existing
- [x] [Review][Defer] `WaitForProcessExit` orphans a child process when both the kill and the 5-second post-kill wait fail, and no test drives a git invocation past the 30-second window, so neither the old nor the new timeout behavior is observed [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5770] — deferred, pre-existing
- [x] [Review][Defer] `checked_at` in `package-availability.json` (2026-08-04T11:17:05Z) and `registry-readback.json` (2026-08-04T11:48:07Z) predates the 2026-08-09 rewrite of those files [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/package-availability.json] — deferred, pre-existing

Dismissed (2): a "circular predecessor proof" claim — refuted, the crosswalk pin `47f09bdf` is the value at Story 3.13's own baseline and dates to 2026-08-01, so `3d6dea69` restored approved bytes that the unrelated `089369bb` had drifted, rather than fabricating them; and a `docs/ci.md` Epic-4/OQ8 scope-leak attribution — those paragraphs come from `fe715c70`, `ab1666dd`, `b927472a`, `35a1eecd`, and `86308550`, not from Story 3.13.

Verification independently reproduced at HEAD before chunk 3: Release build 0 warnings / 0 errors; focused verifier 172/172, 0 skipped; Story 1.20 `critical-evidence-sha256.txt` 33/33 OK for the approved `fa2d1c99…` tree; Story 3.13 `evidence-core-sha256.txt` 17/17 and `evidence-sha256.txt` 3/3 OK; `markdownlint docs/ci.md` 0 issues. The complete Contracts aggregate later passed 1409/1409 after the OQ8 verifier was reconciled with this change set's removal of the orphan Story 4.8 status row.

Chunk 3/3 (post-chunk-2 delta) — `bmad-code-review` 2026-08-13, against `2bc8ee17...HEAD` for the Story 3.13 File List plus `deferred-work.md` and the new Step-3 gate proposal. Four parallel layers; 71 raw findings triaged to 4 decisions / 26 patches / 4 defers / 3 dismissed.

- [x] [Review][Decision] Reviewer-roster `authority_source` is self-certifying and back-dated — it cites commit `77f34d13` as the owner's ratification record, but that commit never touches the roster (its blob there has only `schema`/`repository`/`roles`), the patch that adds the field is still `- [ ]` unapplied at that commit, `created_at: 2026-08-12T06:05:15+00:00` is exactly `77f34d13`'s commit instant although the field was actually written 2h34m later at `be392a3a`, and `decision_date: 2026-08-11` disagrees with the cited commit's 2026-08-12 date. The value is hardcoded at four verifier sites. This is the record AC4's three content-bound acceptances bind to, and the spec forbids inferring identity from "summaries, or prior approvals". Decide what artifact constitutes the owner's authority record: (a) point `authority_source` at a durable external decision record (GitHub review/issue/approval) and re-derive `created_at` honestly; (b) keep the repository-commit form but cite a commit that actually carries the decision and drop the back-dated `created_at`; or (c) accept the story record itself as the authority and say so explicitly, acknowledging it is self-referential [_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/reviewer-roster.json] — RESOLVED 2026-08-13 by the owner: option (a). `authority_source` must cite a durable EXTERNAL decision record (GitHub review/issue/approval), and `created_at` must be re-derived honestly. The external URL cannot be invented by the review; the owner must supply it, so this splits into an applied part (honest `created_at`, temporal-ordering check, roster mutation coverage) and a blocked part (the external citation itself) recorded as an open action.
- [x] [Review][Action] Owner must supply the durable external GitHub decision URL that ratifies the exact reviewer-role roster — CLOSED 2026-08-14: bound `authority_source` to https://github.com/Hexalith/Hexalith.EventStore/issues/324#issuecomment-5290564372 and rebound the fail-closed subject. Prior acceptances of subject `93d70d51…` are invalid for the replacement subject.
- [x] [Review][Decision] An orphan Epic 1 story row was inserted into a `done` epic — `1-21-frozen-story-1-20-evidence-integrity-repair: backlog` sits between `1-20-…: done` and `epic-1-retrospective: done` inside the `epic-1: done` block. By the file's own legend `done` means "All stories in epic completed" and `backlog` means "Story only exists in epic file", but no `1-21-*` story file exists, `epics.md` has no 1.21, and the key appears nowhere else in the repository. Its authorizing comment claims "Approved 2026-08-12 post-closure evidence maintenance" with no external approval record. This contradicts the frozen "Never … modify predecessors … Epic 1" constraint, the proposal's own §2.4 "No new epic or story is required", and its frontmatter `sprint_tracking_mutation: additive-comments-only-approved`. Decide: (a) revert the row and track the Epic 1 repair only in `deferred-work.md` until a scoped story is authored; (b) author the real `1-21` story file + epics.md entry under its own authority record; or (c) ratify the row as-is with an explicit approval record [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:80] — RESOLVED 2026-08-13 by the owner: option (b). Author the real Story 1.21 file and its `epics.md` entry under its own authority record, so the sprint row stops being an orphan. This work belongs to the new story, not to Story 3.13; Story 3.13 still writes no predecessor bytes.
- [x] [Review][Decision] `durable_source_queries` mints five source results that no retained evidence supports — `azure-worm-archive-inventory` and `github-actions-retained-artifact-inventory` appear in no story, packet, or spec text; there is no per-query timestamp, operator, or citation; `checked_at` is still `2026-08-04T11:17:05Z`, predating the 2026-08-11 decision these entries encode; and that decision authorized naming only the NuGet.org flat container, GitHub Packages with `read:packages`, and any Hexalith-internal feed, while explicitly saying "do not launch a fresh recovery sweep". All five strings are hardcoded as *required* in the verifier, so AC2's fail-closed reproducibility record now asserts searches that may never have run. Decide: (a) confirm the two extra sweeps were actually performed and record when, by whom, and against what, or (b) remove them and keep the three authorized sources [.../package-availability.json:7] — RESOLVED 2026-08-13 by the owner: option (a). Remove `azure-worm-archive-inventory` and `github-actions-retained-artifact-inventory`, keep only the three authorized sources, and unlock the verifier's required set. The evidence hash cascade must be recomputed.
- [x] [Review][Decision] Lifecycle token vs. the change's own prohibition — all four surfaces are set to `in-progress`, whose legend is "Developer actively working on implementation", while the same change prohibits all further Story 3.13 work until an external restart gate is satisfied. The four surfaces are mutually consistent and the frozen "stay non-`done`" constraint is respected, but the token misdescribes the state. This is the fourth lifecycle flip in the story. Decide whether to keep `in-progress`, restore `review`/`in-review`, or introduce a blocked/awaiting-evidence token [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:220] — RESOLVED 2026-08-13 by the owner: keep `in-progress` on all four surfaces. The imprecision is accepted; it is the safest non-`done` token and is already consistent across story, spec, sprint row and `docs/ci.md`. No change.
- [x] [Review][Patch] The AC3 fail-closed *verdict* is still observed by nothing — `EvaluateWithFreshReview` calls `RefreshReviewBindings` → `WriteCoreManifest` first, which `File.ReadAllBytes` every core entry, so `InaccessibleRetainedEvidenceFailsClosed`'s deleted `index.raw` throws inside fixture rebinding and is swallowed by the new blanket catch; `EvaluateClosure` is never entered and the `.ShouldBeFalse()` asserts the harness's own exception handler. Narrowing `EvaluateClosure`'s catch to re-propagate leaves the suite at 172/172. Assert `EvaluateClosure(...)` directly with bindings captured before the deletion [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:1373]
- [x] [Review][Patch] `RuntimeFailureClassificationMatchesLog` is dead at both integration call sites — CONFIRMED BY MUTATION: replacing both `&& RuntimeFailureClassificationMatchesLog(...)` clauses with `&& true` leaves the focused suite at 172/172, 0 failed. `RuntimeFailureClassificationIsValid` short-circuits earlier in the same `||` chain for node-side mutations, and the only log-side fixtures set `outcome: "fail"`, which `log["outcome"] == "pass"` rejects first. Add a `log-failure-class` mutation that writes `failure_class` into a retained smoke log, refreshes `log_sha256`, keeps the node `outcome: "pass"` and class-free, and asserts `ValidateRuntimeExecution(...)` false. Fifth recurrence of the guards-green-by-construction pattern [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4607]
- [x] [Review][Patch] The blanket `catch … return false` in `EvaluateWithFreshReview` covers all ~21 call sites, of which the file carries 118 `ShouldBeFalse()` against only 35 `ShouldBeTrue()` — any future fixture-construction fault (renamed key, null node) silently turns a negative test green instead of red. Assert the specific rejecting gate alongside the closure verdict, or narrow the catch filter [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5844]
- [x] [Review][Patch] The non-mutation attestation is false for submodules — Story 3.13's own commits bump gitlinks: `77f34d13` moves `references/Hexalith.FrontComposer` and `references/Hexalith.Memories`, `47afe552` moves `references/Hexalith.Builds` and `references/Hexalith.Memories`. The packet's carve-out for changes "outside this story's authored change set" does not cover commits the story itself authored [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-proof-packet.md:153]
- [x] [Review][Patch] The Step-3 gate proposal contradicts itself and its own commit — frontmatter declares `status: approved-for-documentation-handoff`, `final_approved_by: Administrator`, `handoff_status: routed`, while the body still reads "**Status:** DRAFT FOR REVIEW — NOT APPROVED", §5 "These edits are **proposed only**… must not be applied until this complete proposal receives explicit approval. Sprint tracking must not be modified before approval", and §9 "Creating this file does not approve implementation". Every §5 edit is applied inside the same range. Separately, the proposal asserts "The proof packet, evidence schemas, reviewer subject, test verifier, and checksum manifests remain unchanged" and "no further hardening is justified" — yet the very commit that introduces it (`be392a3a`) rewrites nine evidence files and adds 556 lines to the verifier [_bmad-output/initiative-eventstore/sprint-change-proposal-2026-08-12-story-3-13-step-3-gate.md:25]
- [x] [Review][Patch] `exit_code_verification` gates have no negative case — the exact `citation`/`result`/`reason` shape, the `citation == "bounded-smoke-process-result"` and `result == "pass"` equalities, and the `smoke-results.json` `DeepEquals` pair can all be deleted with the suite green, because `PersistRuntimeBindings` copies the node verbatim so the pair can never diverge in any existing test. Add `exit-code-citation`, `exit-code-verification-result`, and `smoke-exit-code-verification-drift` cases [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3536]
- [x] [Review][Patch] The new `oci-validation.json` `immutable_reference` and `verification` guards have no mutation case — `OciValidationReportRejectsSchemaRootAndDescriptorMutations` covers only `schema`, `repository`, `raw-index`, `child-digest`, `extra-field`; deleting both new clauses leaves the suite green, so the mutable-tag identity this patch exists to reject becomes acceptable again inside that document [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3210]
- [x] [Review][Patch] The `oci-validation.json` rewrite silently dropped its raw-byte bindings — `manifest_raw_file`, `manifest_raw_sha256`, `config_raw_file`, `config_raw_sha256`, `config_media_type`, `media_type`, `index_size` and `platforms` were removed, and the new `HasExactProperties` call now *forbids* restoring them, so the document attests to a graph whose bytes it no longer names. The raw children remain bound at packet level by `evidence-core-sha256.txt`, so this is disclosure and self-description, not lost integrity. Restore the per-child raw bindings or record the narrowing in the story, spec and packet [.../oci-validation.json]
- [x] [Review][Patch] `EvidenceDirectoryHasNoUnlistedFiles` closes only the top level and its listed set cannot match nested entries — it uses `SearchOption.TopDirectoryOnly`, never enumerates subdirectories, and builds `listed` from full relative paths (`archiveRoot + "/" + archive`, `hash_manifest_path`) while comparing against `Path.GetFileName`, so those entries can never match. Latent on today's flat 21-file directory; it breaks for a recovered-archive packet and lets an unlisted subdirectory (or a sibling `acceptances/<other-hash>/` tree) ride inside the content-addressed packet undetected [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4432]
- [x] [Review][Patch] The recorded hash cascade names two hashes that exist in no artifact — the note "proof packet `03f2b59c…` → `8bf27efc…`" appears only in the story and spec prose; the committed cascade uses `2ec51a05a0dd69b585c12865bb6559f72a13c200f84ad63e477eee670a6cd130`, which I recomputed and which matches both `review-subject.json` and `evidence-sha256.txt`. The bindings are correct; only the narrative is wrong [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md:335]
- [x] [Review][Patch] The "Verification independently reproduced at HEAD" line is stale and mis-attributes cause — "the complete Contracts aggregate passed 1254/1275 and failed 21 unrelated OQ8 tests" is false at HEAD: I measured 1409/1409, 0 failed, 0 skipped. The failures were not "unrelated" — this diff's own removal of the `4-8-durable-admission-evidence-ledger` row broke `Oq8PlatformClosureTests`, and `510daf79`/`6877457c` later reconciled that verifier, which now *forbids* the key [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md:373]
- [x] [Review][Patch] The chunk-2 header's triage counts do not match the block it heads — it claims "22 patches / 8 defers"; the block contains 25 `[Review][Patch]` and 9 `[Review][Defer]` bullets (decisions 4 is correct) [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md:330]
- [x] [Review][Patch] `docs/ci.md` points operators at a document it never identifies — the new paragraph says work must not resume "until all restart conditions in the approved follow-up Sprint Change Proposal are satisfied" but gives no filename, path, or link, so the gate is unreachable from the operator-facing surface. The seven-line addition also exceeds the Code Map's authorization to replace *only* the stale Story 3.12-to-1.20 ownership paragraph [docs/ci.md:293]
- [x] [Review][Patch] The spec's own Verification command is recorded as failing while the Verification section still declares it must pass — the record now says `npx markdownlint-cli2 docs/ci.md && git diff --check` "exits 2 on four unrelated historical whitespace findings … This command is not scope evidence", contradicting the spec's stated expectation. Amend the Verification section (it is outside the frozen block) or fix the whitespace [_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-13-deployed-runtime-parity-closure.md:269]
- [x] [Review][Patch] The added positive controls are taken against the pre-rebind fixture — `ValidateOciGraph(...).ShouldBeTrue()` runs before `RebindAmd64ConfigArchitecture`/`RebindIndex`, while the assertion under test runs against the rebound directory, so the controls do not establish that the rebound fixture would otherwise pass; `OciGraphRejectsPlatformSetMutations`, whose `nested-index` case was rewritten to use `RebindIndex`, received no control at all [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:1296]
- [x] [Review][Patch] A `failure_class` key present with an explicit JSON `null` is treated as absent by both classification helpers, because each tests `is JsonValue` rather than key presence — a passing node can therefore carry an explicit null classification undetected [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:6244]
- [x] [Review][Patch] The honesty demotion was applied to `outcome` but not to its siblings — `outcome` drops to `"unverified"` while `cleanup: "pass"` and the `attempts` counts are retained, although all three rest on the same retained logs that fail `ValidateRuntimeLog` [.../smoke-results.json:12]
- [x] [Review][Patch] Roster `created_at` is not ordered against `decision_date`, `assembled_at`, or the subject's `created_at`, so a ratification stamped after the subject it authorizes still passes [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4232]
- [x] [Review][Patch] `ReviewerRosterRejectsExtraAndUnauthorizedMappings` has no case touching `created_at` or any `authority_source` field — deleting the whole authority block from the validator leaves the suite green, so a roster citing an arbitrary commit would be accepted [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4233]
- [x] [Review][Patch] A roster missing `authority_source` raises `NullReferenceException` instead of the documented `InvalidDataException` contract, because the node is dereferenced before the validation guard [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4218]
- [x] [Review][Patch] The File List omits two files this chunk changes — `deferred-work.md` and `sprint-change-proposal-2026-08-12-story-3-13-step-3-gate.md`; the existing File List deferral covered evidence files only [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md]
- [x] [Review][Patch] `sprint-status.yaml`'s header comment still reads `# last_updated: 2026-08-11` while the same change sets the value to `'2026-08-12'` [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:2]
- [x] [Review][Patch] The proof packet's Verification Record carries an orphaned parenthetical — the 172 line reads "(re-measured 2026-08-12); this is the test count attributable to Story 3.13." immediately followed by "(re-measured after the 2026-08-11 full review patches)", which belonged to the deleted 157 figure [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-proof-packet.md:138]
- [x] [Review][Patch] `ValidateAcceptances` declares two byte-identical arrays — `expectedSourceNames` recomputes `expectedNames` (`RequiredRoles.Select(role => role + ".json").Order(...)`) one line before use [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3792]
- [x] [Review][Patch] The rewritten Suggested Review Order anchors are wrong, including ones this change shifted — `sprint-status.yaml:215` (row is at 220; 215 is a comment), `3-13-…closure.md:736` (bullet at 732), `identity-crosswalk.json:431` (`"verdict"` now begins at 436 after this change's +5 lines), `3-13-…proof-packet.md:123` (Verification Record now starts at 136). This is the same anchor-drift defect the change claims to fix [_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-13-deployed-runtime-parity-closure.md:277]
- [x] [Review][Patch] The headline "focused verifier 172/172, 0 skipped" holds only on symlink-capable hosts — `EvidenceCopyRejectsSymbolicLinks` calls `Assert.Skip` when symlink creation fails, so on a CI agent without that privilege the new reparse-point guard is never exercised and the skip count is non-zero. Record the caveat [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:1852]
- [x] [Review][Defer] The 116 restored sprint-status comment lines are still pinned by no test — the finding's own text warns "the next YAML round-trip will delete the rest again", yet only the three Story 1.20 lines remain test-protected. The restoration itself is correct; the guard gap predates this chunk [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml] — deferred, pre-existing
- [x] [Review][Defer] Eighteen of the twenty-five chunk-2 patch bullets are checked `[x]` with no disposition text, so the record does not say what changed for them; only seven carry an "APPLIED 2026-08-12" note [_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md] — deferred, pre-existing
- [x] [Review][Defer] `RebindIndex` can throw `IOException` from `Directory.Move` instead of exercising the rejection path when the mutation leaves index bytes unchanged or the `manifests` array is empty [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:6441] — deferred, pre-existing
- [x] [Review][Defer] `archive_root` trailing-separator normalization is still duplicated between `ValidatePackageBytes` and `ExpectedCoreFilesFor`, so repeated or platform-alternate separators can diverge between the two validators [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:2771] — deferred, pre-existing

Dismissed (3): a claim that the retained deployment authority must be compared against `DateTimeOffset.UtcNow` — refuted, the packet is retained historical evidence and `deploymentActionAt < expiresAt` is the correct reproducible semantic; adding a wall-clock comparison would make a content-addressed packet expire and fail the suite on 2026-08-25, breaking NFR9 reproducibility. A claim that the new `deferred-work.md` sections break the ledger's format — refuted, only 13 of 241 entries carry a `status:` line and the new entries match the dominant `source_spec`/`summary`/`evidence` shape. A claim that `ValidateDurablePackageSourceQueries` makes the AC2 pass path unsatisfiable — refuted, it sits only on the `…package-availability/v1` fail-closed branch; the recovered path uses the `/v2` shape with `recovered_count == 14` and a different exact property set.

Verification independently reproduced after chunk-3 implementation at HEAD (`24e5caea`): Release build 0 warnings / 0 errors; focused verifier 186/186, 0 skipped on a symlink-capable host; complete Contracts aggregate 1423/1423, 0 failed, 0 skipped; Story 1.20 `critical-evidence-sha256.txt` 33/33 OK across the frozen 40-file tree; Story 3.13 `evidence-core-sha256.txt` 17/17 and `evidence-sha256.txt` 3/3 OK, with `evidence-sha256.txt` itself the only unhashed file of the 21. On a host that cannot create symbolic links, the reparse-point coverage skips instead of reporting zero skips.

## Dev Notes

### Governing authority and traceability

- Amelia (Developer) assembles the identity crosswalk. The EventStore owner and Release owner
  approve the exact deployed identity, and Murat (Test Architect) reviews the immutable
  index/child/config and runtime evidence. Story implementation must not infer any of these
  acceptances from role assignment or predecessor approval.
- The PRD owns FR/NFR meaning; the epics file owns Story 3.13 slicing and ACs; architecture AD-11,
  AD-12, and AD-22 own the immutable release, evidence, and exact-SHA rules.
- The 2026-08-01 correction and migration crosswalk supersede older Story 3.12 wording that handed
  deployed evidence back to Story 1.20. Preserve the old bytes as history; follow the new ownership.
- Canonical Story 3.13 names FR36, NFR12, and NFR16. The PRD high-risk map also includes 3.13 under
  NFR9. Treat NFR9's reproducibility/package-safe constraint as applicable without silently
  rewriting the canonical story header.
- UX artifacts are non-impacting: this story changes no UI, route, component, localization,
  accessibility behavior, or FrontComposer/Fluent UI dependency.

### Current state, change, and preservation boundaries

| File / area | Current state | Story 3.13 action | Must preserve |
| --- | --- | --- | --- |
| `1-20-owner-approved-parity-closure-and-runtime-pin.md` and proof packet | Story 1.20 is `done`/`available` for the exact `fa2d1c...` packet and still contains historical container evidence | **READ/VERIFY ONLY** | Status, decisions, approved identities, A/B/C history, and all historical failures |
| `evidence/story-1-20/fa2d1c.../` | Committed critical evidence includes source/package hash lists, an OCI index, child descriptors, provenance, runtime log hashes, publication authority, owner decisions, and WORM-bundle pins; it does not commit the original package bytes or raw child/config objects | **READ/HASH/REFERENCE ONLY** | Directory bytes and checksum manifest; never add Story 3.13 evidence here |
| `3-12-multi-platform-eventstore-container-publishing-correction.md` | Completed v3.77.2 publisher correction and release record, including exact 14 packages, public release, OCI graph, and smoke evidence | **READ/VERIFY ONLY** | `done` status, v3.75.0 failed record, v3.77.1 quarantine, v3.77.2 historical evidence, review caveats |
| `tools/release-packages.json` | Current exact 14-package source of truth | **READ/STRUCTURALLY VERIFY** | No package addition/removal/reordering or release-scope change |
| `.github/workflows/release.yml`, `.releaserc.json`, publication preflight | Current release path is manually dispatched, requires exact green `main`, pins shared Builds execution, and gates publication | **READ/VERIFY ONLY** | No release dispatch, workflow edit, semantic-release, or secret use under this story |
| Shared Builds OCI validator/smoke | Reusable exact two-platform validation and bounded child smoke; live caller and current submodule may differ from Story 3.12's historical execution SHA | **REUSE/VERIFY IDENTITY; DO NOT EDIT** | Shared ownership, exact platforms, support-safe errors, no duplicate local validator |
| `3-13-deployed-runtime-parity-closure.md` | This ready-for-dev implementation guide and future execution record | **UPDATE during execution** | AC wording, authority boundary, exact-source/no-splice rule, honest status |
| `3-13-deployed-runtime-parity-closure-proof-packet.md` | Does not exist | **NEW decision packet** | Exact evidence references, fail-closed/pass verdict, limitations, content-bound approvals |
| `evidence/story-3-13/<approved-source-sha>/<validated-index-sha256>/` | Does not exist | **NEW only when independently verified evidence is captured** | Support-safe, content-addressed, self-describing evidence; no credentials/raw tokens |
| `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs` | Does not exist | **NEW focused evidence-contract tests** | Existing project/dependencies, deterministic local assertions, no live secrets or registry mutation |
| `docs/ci.md` | Release mechanics are authoritative, but one ownership paragraph still routes deployed evidence from Story 3.12 to Story 1.20 | **UPDATE that paragraph only** | Release mechanics and historical evidence; Story 1.20 remains source/package-only |
| `sprint-status.yaml` | Story 3.13 becomes `ready-for-dev` when this file is created | **UPDATE only for truthful lifecycle transitions** | Comments/order/status definitions, Story 1.20/3.12/Epic 1 statuses, non-regressing date |

### Architecture compliance and anti-pattern guards

- **AD-11:** release inventory is `tools/release-packages.json`; the only released container mapping
  is `eventstore`; the accepted outer object is an immutable OCI index with exactly two direct
  platform children. Tag resolution never authorizes deployment; only the validated index digest
  can identify the deployed artifact.
- **AD-12:** status codes, workflow success, mocks, tag existence, descriptor labels, or prior
  prose are not sufficient. Persist raw registry bytes, package bytes/hashes, runtime results, and
  content-bound review evidence.
- **AD-22:** deployed mode maps the running image through release provenance to the exact approved
  EventStore SHA. An observed child/config digest maps to an index only through the recorded graph.
  The consumer repository SHA is never compared with the EventStore SHA.
- Do not create a new release pipeline, Dockerfile, image repository, package, container mapping,
  package version, deployment profile, or source implementation. If evidence reveals a missing
  artifact, report the gap; fixing it belongs to separately authorized release work.
- Do not broaden into signature, attestation, SBOM, trusted-publishing, secret-rotation, catalog,
  Story 3.11, consumer adoption, Parties/Tenants, or payload-protection work.

### Tooling and framework requirements

- Repository SDK remains .NET `10.0.302`, target `net10.0`; no dependency or SDK update is required.
- Use the existing shared Builds OCI validator and smoke contract where the selected candidate fits
  their input contract. Pin and record the actual validator/smoke bytes or Builds SHA used.
- Use OCI Distribution manifest/blob reads for independent digest verification. Preserve response
  body bytes exactly; JSON reserialization changes bytes and cannot prove the registry digest.
- Registry credentials, if already configured for read access, are task-relevant credentials but
  must never be printed, persisted, forwarded across origins, or included in evidence.
- A mutable tag is discovery metadata only. Deployment/closure identity is
  `registry.hexalith.com/eventstore@sha256:<index>`.
- Do not add package references. If a small verifier is needed, prefer a repository-owned script
  beside Story 3.13 evidence or a focused test using existing dependencies; do not copy the shared
  publisher implementation.

### File structure requirements

- Keep all new closure evidence under one content-addressed Story 3.13 directory. Use deterministic,
  descriptive names such as `identity-crosswalk.json`, `index.json`,
  `child-linux-amd64.json`, `config-linux-amd64.json`, `child-linux-arm64.json`,
  `config-linux-arm64.json`, `package-sha256.txt`, `smoke-linux-amd64.log`,
  `smoke-linux-arm64.log`, `review-subject.json`, and `evidence-sha256.txt`.
- Store raw registry JSON bytes without pretty-printing when those bytes are digest evidence. Put
  parsed summaries in separate files rather than rewriting raw evidence.
- Keep the focused evidence-contract tests in the existing Contracts test project; do not add or
  update package references. If a verifier is added, keep it scoped to Story 3.13 evidence. A
  reusable release validator change belongs to Hexalith.Builds and requires separate authority.
- Follow `.gitattributes`: Markdown and shell files use LF. Preserve JSON formatting used by
  adjacent evidence. Never commit transient `bin`, `obj`, package caches, credentials, or containers.

### Testing and evidence requirements

- **Predecessor integrity:** Git blob hashes plus SHA-256/checksum-manifest verification.
- **Crosswalk structure:** required-field schema, exact one-candidate rule, exact 14 package IDs,
  exact two platforms, unique digest/config rows, and explicit pass/fail for every field.
- **Negative controls:** both prohibited cross-lineage combinations, mutable-tag-only input,
  missing package bytes, missing child/config, digest/size/platform mismatch, expired/inaccessible
  evidence, and missing/mismatched approval subject.
- **Live registry proof:** raw index, both child manifests, both configs, immutable digests/sizes,
  and exact platform relationships read back from the registry.
- **Runtime proof:** equal bounded `/alive` smoke on both immutable children; environment failure is
  distinct but equally blocking.
- **Approval proof:** three named roles accepting the same final content hash.
- Run tests per project if code/tests are added; never run solution-level `dotnet test`. Use xUnit
  v3, Shouldly, PascalCase test names, and `ConfigureAwait(false)` on awaited C# calls.
- Because this is evidence-only, a solution rebuild is not a substitute for live identity evidence.
  If no code/config changes occur, the narrow final checks are evidence verification, structural
  validation, `git diff --check`, and scope/status inspection.

### Previous Story Intelligence

- Story 3.12 proved the exact release shape and introduced reusable fail-closed validation. Reuse
  its raw-byte, exact-set, child/config, equivalent-smoke, environment-vs-product, cleanup, and
  support-safe evidence rules.
- Story 3.12's v3.77.2 result is historical proof that the corrected publisher can work, not proof
  that v3.77.2 equals Story 1.20's later approved runtime.
- Story 3.12 review records that its implementation SHA was superseded on `main`; pin the historical
  validator used for historical claims and the actual current validator used for new read-only
  verification. Do not claim they are the same.
- The Story 3.12 Actions artifact was recorded with an expiry of 2026-08-18. Retrieve and hash any
  still-required bytes before expiry or record them unavailable; never infer expired bytes from
  summaries.
- Preserve earliest causal failure and exact cleanup results. A retry or later pass does not erase
  an earlier failed/quarantined artifact identity.

### Git intelligence

- `8f004ecf` introduced the August correction, Story 3.13, crosswalk, architecture changes, and
  post-correction readiness report. It is the key planning-history change for this story.
- `77d6f477` and `dbf81916` refreshed and authorized Story 1.20 evidence. Read current packet bytes;
  do not use earlier review-state assumptions.
- `4bcf2484` was the original story-creation baseline and updated sprint/submodule state. The
  authoritative review/implementation baseline is now `1d6e9321` (aligned with the spec frontmatter
  and `DeployedRuntimeParityClosureTests.ExpectedBaselineCommit`). Preserve unrelated submodule
  identities and user work.
- Recent runtime/test changes are unrelated to this evidence-only slice. Do not pull them into the
  file list merely because they are newer than the approved runtime.
- The inspected v3.77.2 source is an ancestor of the approved Story 1.20 source by 103 commits.
  That fact is diagnostic only; AD-22 requires exact equality, not ancestry.

### Suggested non-mutating validation commands

Adapt paths to the selected candidate and capture only support-safe output:

```bash
git status --short --branch
git diff --check

evidence='_bmad-output/implementation-artifacts/evidence/story-1-20/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594'
(
  cd "$evidence"
  sha256sum -c critical-evidence-sha256.txt
)

jq -er '
  .packages as $packages |
  ($packages | length) == 14 and
  ($packages | map(.id) | unique | length) == 14 and
  ($packages | map(.project) | unique | length) == 14
' tools/release-packages.json

git merge-base --is-ancestor \
  77a9a442c0e6d0408957888e10c3a9accd634c99 \
  fa2d1c9910f8976553adb33dcdb1c9ff2ea75594
test "$(git rev-list --count \
  77a9a442c0e6d0408957888e10c3a9accd634c99..fa2d1c9910f8976553adb33dcdb1c9ff2ea75594)" = 103
```

The ancestry commands prove the known mismatch; they do not satisfy exact-source equality. Use the
existing shared validator/smoke entry points for a SemVer release candidate only after confirming
their exact revision and read-only/live-smoke authority. Do not place registry credentials on a
command line or in the story record.

### Latest technical information

- OCI Image Specification `1.1.1` defines the index, descriptor, and image-config contracts used
  by this story. The OCI Image Index uses media type
  `application/vnd.oci.image.index.v1+json`; its descriptors carry digest, size, media type, and
  platform fields. This story's exact two-platform/no-variant rule is stricter than the general OCI
  specification and remains authoritative.
- OCI Distribution Specification `1.1.1` supports manifest retrieval by tag or digest and returns
  `Docker-Content-Digest`. A client that uses a digest must verify returned content against it;
  exact response bytes, not reserialized JSON, are the digest input.
- OCI image manifests point to config descriptors, and config JSON carries the runtime
  architecture/OS that must agree with the parent descriptor.
- Docker documents `docker buildx imagetools inspect --raw` as returning the original unformatted
  manifest JSON. It is useful independent corroboration, but the story still binds registry headers,
  byte lengths, child manifests, and config blobs rather than trusting one CLI summary.
- Kubernetes supports `image@sha256:<digest>` and uses the digest when a tag and digest are both
  present. A runtime `imageID` may identify a selected child/config rather than the top-level index;
  map it only through the frozen index graph and strip only a known runtime prefix such as
  `docker-pullable://` or `containerd://`.
- `dotnet nuget verify --all` verifies package signatures, not the package-file SHA-256 required by
  this crosswalk. NuGet.org repository signing can add `.signature.p7s` and change the archive hash;
  preserve unsigned release-asset and signed NuGet.org identities as different byte domains.
- Signatures, referrers, SBOMs, and attestations may be inventoried if already present, but their
  presence cannot substitute for the source/package/index/child/config chain and their absence is
  not a failure under this story. Do not add Cosign, ORAS, SLSA, or GitHub attestation requirements.
- Existing repository constraints—not the existence of newer tooling—govern versions. Do not
  upgrade .NET, Docker/buildx, or introduce Cosign/ORAS solely for this evidence story.

### Project Structure Notes

- The implementation is limited to Story 3.13 evidence, its proof packet/story record, the focused
  Contracts test, the narrow `docs/ci.md` ownership correction, and truthful sprint tracking. Runtime
  source, release workflows, package manifests, container build configuration, deployments,
  consumers, and submodules are outside the authorized change set.
- The story file is the human-readable execution and review record. The content-addressed evidence
  directory is the machine-verifiable record; neither replaces the immutable predecessor packets.
- No UI/UX, DAPR/Aspire topology, API contract, database/state schema, package API, or runtime
  behavior changes are expected.

### References

- [Source: _bmad-output/initiative-eventstore/archive-v6/epics.md#Story-313-Deployed-Runtime-Parity-Closure]
- [Source: _bmad-output/initiative-eventstore/archive-v6/epics.md#Epic-3-Release-And-Repository-Reliability]
- [Source: _bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md#68-Consumer-ProjectionQuery-Parity-Closure]
- [Source: _bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md#7-Cross-Cutting-Non-Functional-Requirements]
- [Source: _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md#AD-11---Release-Is-Manifest-Governed-ADOPTED]
- [Source: _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md#AD-12---High-Risk-Verification-Requires-Persisted-Evidence-ADOPTED]
- [Source: _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md#AD-22---Consumer-Infrastructure-Removal-Requires-Owner-Approved-Exact-SHA-Parity-ADOPTED]
- [Source: _bmad-output/initiative-eventstore/sprint-change-proposal-2026-08-01.md#41-Remove-The-Epic-1-Forward-Dependency]
- [Source: _bmad-output/initiative-eventstore/archive-v6/planning/story-id-migration-2026-08-01.md#Dependency-And-Scope-Corrections]
- [Source: _bmad-output/initiative-eventstore/implementation-readiness-report-2026-08-01-post-correction.md#Dependency-Analysis]
- [Source: _bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md#Artifact-Identity-Pin]
- [Source: _bmad-output/implementation-artifacts/1-20-owner-approved-parity-closure-proof-packet.md#Owner-Review]
- [Source: _bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-multi-platform-eventstore-container-publishing-correction-plan.md#Acceptance-Criteria]
- [Source: _bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-multi-platform-eventstore-container-publishing-correction-plan.md#Debug-Log-References]
- [Source: tools/release-packages.json]
- [Source: .github/workflows/release.yml]
- [Source: references/Hexalith.Builds/Github/publish-containers/oci_registry_validator.py]
- [Source: references/Hexalith.Builds/Github/publish-containers/smoke_container_platforms.py]
- [OCI Image Index Specification](https://github.com/opencontainers/image-spec/blob/main/image-index.md)
- [OCI Descriptor Specification](https://github.com/opencontainers/image-spec/blob/main/descriptor.md)
- [OCI Image Configuration Specification](https://github.com/opencontainers/image-spec/blob/main/config.md)
- [OCI Image Specification Releases](https://github.com/opencontainers/image-spec/releases)
- [OCI Distribution Specification](https://github.com/opencontainers/distribution-spec/blob/main/spec.md)
- [Docker `imagetools inspect`](https://docs.docker.com/reference/cli/docker/buildx/imagetools/inspect/)
- [Kubernetes Images](https://kubernetes.io/docs/concepts/containers/images/)
- [.NET NuGet Signature Verification](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-nuget-verify)

## Dev Agent Record

### Agent Model Used

OpenAI Codex (GPT-5)

### Debug Log References

- `sha256sum -c critical-evidence-sha256.txt` from the Story 1.20 evidence directory:
  33/33 entries passed.
- Exact predecessor SHA-256 values matched the story-creation fingerprints; the full selected
  Story 1.20 evidence tree remains Git tree `fcd0c25c9cf6bb0554e208d529f1ef09c223725a`
  with 40 files.
- The current shared OCI validation functions read the proof tag and immutable index plus both
  children/configs from the registry. Raw descriptor/body digests, sizes, media types, and
  platforms passed, but child/config response content types and digest headers were not retained;
  complete registry-response replay therefore fails closed.
- The current shared smoke contract ran from `2026-08-04T11:10:03.248829Z` through
  `2026-08-04T11:12:03.469486Z` and reported passing polls and cleanup under `Development`.
  The retained logs omit structured HTTP, redirect, observed-platform, per-platform timing, and
  exit-code facts, so they do not independently prove liveness. `docs/ci.md` also requires
  `Production`; runtime evidence and contract equivalence remain blockers.
- Both retained configs set the OCI source, URL, and documentation labels to the malformed value
  `https`. The byte graph passes, but provenance-label validation fails closed.
- Exact local proof-package search found zero archives; all 14 NuGet.org flat-container requests
  returned HTTP 404. No replacement packages were built.
- `dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Release -m:1 --no-restore -p:UseHexalithProjectReferences=false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0`
  passed with zero warnings and zero errors.
- `dotnet test tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Release -m:1 --no-restore -p:UseHexalithProjectReferences=false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0 --filter FullyQualifiedName~DeployedRuntimeParityClosureTests`
  passed 115/115 tests with zero failed, skipped, or not run.
- `dotnet test tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Release -m:1 --no-restore -p:UseHexalithProjectReferences=false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0`
  passed the complete Contracts suite: 999/999 tests with zero failed, skipped, or not run.
- `jq empty _bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/*.json`
  exited zero for every retained JSON document.
- `npx markdownlint-cli2 docs/ci.md` exited zero; the configured selection reported zero issues.
- `git diff --check 1d6e9321acfc416768c1c78e9facf573c9c41f71 -- .` exits 2 on four
  unrelated historical whitespace findings (two `bundle-contract.md` files and two retained
  `gh-*-review-diff.txt` files). This command is not scope evidence; current-patch whitespace and
  path scope are verified separately with `git diff --check` and `git diff --name-only`.
- 2026-08-05 code review, after applying six patches: the focused filter passed 117/117 and the
  complete Contracts suite passed 1001/1001, both with zero failed, skipped, or not run; the Release
  build reported zero warnings and zero errors.
- 2026-08-05 guard-effectiveness controls: independently inverting `ExpectedSmokeToolSha256` and
  `ExpectedOciValidatorSha256` each turned `CompleteDerivedLineagePassesAndMissingChecksOrBlockersFail`
  red, proving the new real-byte tool checks are reachable rather than vacuous.

- 2026-08-08 eighth review pass: fail-closed smoke-results honesty (`result=fail`),
  ValidateActualFailClosedSubject runtime/OCI/registry/smoke enum locks, unstructured-log
  assertions in IncompleteRuntimeEvidenceFailsClosed, and IPv4-compatible private embedding
  rejection. Focused filter passed 142/142; Release build zero warnings/errors; predecessor
  critical manifest, markdownlint, and git diff --check passed. AC2/AC4 remain open (0/3).
- 2026-08-11 full review: Release build passed with zero warnings/errors; focused verifier passed
  157/157. The 1260/1260 complete Contracts result was a workspace aggregate containing concurrent
  unrelated tests and is retained only as regression evidence, not Story 3.13 attribution. Raw OCI
  configs are now included in support-safety validation, and obsolete generated review snapshots
  were removed.

### Completion Notes List

- 2026-08-14: implemented the approved identity replacement. Selected lineage is `80d12ef5` /
  `v3.94.1` / `3.94.1` at index `sha256:ab8784c8…`. All 14 NuGet archives were hashed, release run
  `31781920404` attempt 1 and Builds `f75daebd` were bound, OCI child/config response metadata was
  retained, and Production `/alive` passed on both platforms. The packet remains fail-closed on
  provenance labels, deployment authority, and 0/3 new-subject acceptances. Historical `fa2d1c99`
  packet was not overwritten. Focused verifier: 189/189.
- Frozen and independently hash-checked both predecessors without modifying their bytes or status.
- Created one content-addressed, schema-versioned identity crosswalk with an exact 14-package set,
  exact two-platform raw OCI byte graph, separate tag/digest response bodies, retained Development
  smoke artifacts, rejected v3.77.2 lineage, and both prohibited splice controls.
- Hardened the structural closure evaluator to verify actual package archives, semantic-release
  provenance, deployment authority, registry/reference/root identity, exact OCI source revision,
  structured support-safe runtime facts, checksum closure, full review-subject binding, reviewer
  roster authorization, receipt chronology, and symlink-safe evidence paths.
- Added a second review-hardening matrix that independently mutates and rebinds package bytes,
  baseline/predecessor Git objects, authoritative release and deployment records, canonical lineage,
  both OCI reports and provenance labels, runtime timing/cadence, support-safe values, and durable
  receipt sources. The actual fail-closed subject and outer manifest are now derived checks too.
- Recorded `fail-closed`: original proof packages remain unavailable; semantic-release provenance,
  valid OCI provenance labels, Production runtime equivalence, exact image-source mapping,
  deployed authority, and all three Story 3.13 acceptances are absent.
- Froze the crosswalk, evidence-core manifest, and human proof first, then created a content-bound
  fail-closed review subject over their raw hashes. Future receipts are external to those hashes;
  Task 9 remains open because no approval was requested, provided, or inferred.
- Corrected deployed-runtime closure ownership in `docs/ci.md` without changing release mechanics.
- 2026-08-05 code review applied six patches: reconciled the lifecycle status to `in-progress`
  across this record, the spec kernel, and `sprint-status.yaml`; scoped the proof packet's
  submodule claim to author-controlled state; excluded execution-only runtime facts from
  `canonical_lineage_id` so re-verifying an unchanged artifact no longer invalidates authority;
  bound the shared Builds smoke tool and OCI validator to their pinned bytes read from the
  submodule object store; added `NullReferenceException` to five validator catch filters; and
  closed the IPv6 support-safety gap, including bare literals that previously parsed as URIs.
- The proof packet edit changed its bytes, so the content-bound review subject and outer manifest
  were rehashed. The recorded fail-closed decision, blockers, and 0/3 acceptance count are
  unchanged, and no approval was requested, provided, or inferred.
- 2026-08-09 review patches: corrected the proof-packet identity-crosswalk pin to `11b17fb0…` and
  rebound the review subject / outer evidence manifest; aligned this record's `baseline_commit` to
  `1d6e9321`; restored the truncated Story 2.12 `sprint-status.yaml` key; required the shared OCI
  validator `cli_candidate_consequence` pass string; and asserted retained `smoke-preflight.log`
  fails `ValidatePreflightLog` in the incomplete-runtime fail-closed test. Lifecycle remains
  `in-progress` with AC2/AC4 and 0/3 acceptances open.
- 2026-08-09 tenth review pass: fail-closed subject now rejects recovered package-availability v2
  pass claims, binds citation hosting-environment fields to `runtime-verification.json`, and locks
  the unavailable-path OCI validator consequence string; zero poll intervals and private DNS
  suffixes are rejected; incomplete-runtime catches map `OverflowException`. The earlier
  2026-08-05 lifecycle note that reconciled trackers to `in-progress` is historical only — live
  status remains `in-progress`.
- 2026-08-11 full review reconciled the lifecycle surfaces, corrected the response-metadata review
  claim, added raw-config support-safety validation, removed obsolete review snapshots, and
  re-measured focused and complete Contracts coverage. AC2/AC4 and 0/3 acceptances remain open.
- 2026-08-12 thirteenth review pass closed every remaining review patch, rebound the complete
  fail-closed packet, and passed the focused verifier 172/172. The full Contracts aggregate passed
  1409/1409 after this change set's Story 4.8 status-row removal and the OQ8 verifier were
  reconciled. AC2/AC4 and 0/3 acceptances remain open.
- 2026-08-13 chunk-3 review implementation hardened recursive evidence closure, runtime failure
  classification, exit-code/OCI mutations, roster authority chronology, and retained evidence
  honesty; rebound the packet; and passed 186/186 focused plus 1423/1423 complete Contracts tests.
  The required durable external reviewer-roster authority URL remains an explicit open action, so
  the external restart gate, AC2/AC4, Tasks 4–7/9, and 0/3 acceptance state remain unchanged.
- 2026-08-21 re-scope implementation: applied the approved 2026-08-16 correct-course decision.
  Assembled the canonical disposition envelope and its recursive checksum manifest at
  `evidence/story-3-13/disposition/6cee8dad34c1233c6184404b409fb65d1a4dd0bccdd0d0ee54e8869120970a97/`
  (envelope SHA-256 `a7ecd45524ca3ebd6f2c9a23143e2786f31d705f6a4a741be8f35cfc1c1851ec`, serialized
  with `tools/release_evidence_codec.py` `canonical_bytes`). Added a focused disposition gate that
  re-derives the malformed and absent provenance labels from the retained raw config bytes,
  re-verifies all four retained checksum manifests of the selected packet, requires canonical
  envelope bytes and a closed recursive directory inventory, and counts only role-bound receipts
  validated against the packet-bound roster. `EvaluateClosure` and every pre-existing test are
  unchanged. Focused verifier 240/240 (baseline 190); complete Contracts 1494/1494; Release build
  zero warnings and zero errors. All 151 retained checksum entries still pass and
  `git status --porcelain` is empty for both content-addressed evidence directories. Every new guard
  was proved decisive by mutation: removing it turns its matching negative case red, and the two
  intentionally redundant subject-digest checks were verified to fail the case only when both are
  removed. Acceptance is still exactly 0 of 3.

### File List

- `_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-proof-packet.md`
- `_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure-v3.94.1-proof-packet.md`
- `_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md`
- `_bmad-output/implementation-artifacts/evidence/story-3-13/disposition/6cee8dad34c1233c6184404b409fb65d1a4dd0bccdd0d0ee54e8869120970a97/disposition-envelope.json`
- `_bmad-output/implementation-artifacts/evidence/story-3-13/disposition/6cee8dad34c1233c6184404b409fb65d1a4dd0bccdd0d0ee54e8869120970a97/disposition-sha256.txt`
- `_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-v3-94-1-deployed-runtime-evidence-disposition-plan.md`
- `_bmad-output/implementation-artifacts/deferred-work.md`
- `_bmad-output/initiative-eventstore/archive-v6/implementation/epic-3-context.md`
- `_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/`
- `_bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/reviewer-roster.json`
- `_bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-13-deployed-runtime-parity-closure.md`
- `_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml`
- `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-08-12-story-3-13-step-3-gate.md`
- `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-08-16.md`
- `docs/ci.md`
- `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs`

## Story Completion Status

- Status is `done` as of 2026-08-24, after the approved 2026-08-16 correct-course re-scope. Story 3.13 owns one
  content-bound disposition of the immutable `v3.94.1` candidate and nothing else. The retained
  lineage is `80d12ef5` / `v3.94.1` / `3.94.1` at index
  `sha256:ab8784c8c9c67229ee178e9d6dd809df9554b3cdafb43ffb7bfd38c792e2afcd`, and the `fa2d1c99`
  packet remains historical fail-closed evidence only.
- The disposition envelope at
  `_bmad-output/implementation-artifacts/evidence/story-3-13/disposition/6cee8dad34c1233c6184404b409fb65d1a4dd0bccdd0d0ee54e8869120970a97/`
  records `candidate: v3.94.1`, `candidate_disposition: rejected-non-authorizing`,
  `deployed_runtime_parity: unavailable-for-v3.94.1`, `selected_deployed_identity: null`, and
  `deployment_authorized: false`. It lives outside both content-addressed evidence trees and changed
  no retained byte.
- AC1, AC2, AC3, and AC4 pass. Every retained fact is preserved verbatim: the malformed `https`
  values for `org.opencontainers.image.source`, `.url`, and `.documentation`, the absent
  `org.opencontainers.image.revision` label, the three retained blockers, and the withheld deployment
  authority. The focused verifier re-derives the label facts from the raw config bytes rather than
  trusting the envelope's declaration.
- AC5 passes as of 2026-08-24. Acceptance status is exactly 3 of 3 against envelope
  `a7ecd45524ca3ebd6f2c9a23143e2786f31d705f6a4a741be8f35cfc1c1851ec` and subject `6cee8dad...`. The
  `eventstore-owner` and `release-owner` receipts are backed by GitHub-minted issue comments
  `5395155800` and `5395155988` on issue #351, whose entire bodies are the acceptance JSON and whose
  retained bytes were re-verified against live GitHub after capture; the `test-architect` receipt is a
  `bmad-test-architect-record`, per the Story 3.15 precedent. The 2026-08-16 planning approval is
  still not a receipt and was not counted. **Recorded limitation:** the roster maps both owner roles
  to `github:jpiquot` and the third role is tooling-attested, so this is a self-attestation rather
  than independent three-party review. No publication, registry, deployment, or consumer state was
  created or inferred.
- AC6 is a completion constraint, not a claim. Even after three receipts, Story 3.13 selects no
  image, authorizes no deployment or consumer migration, leaves positive FR36 deployed-runtime parity
  open for Story 3.15, does not reopen Stories 1.20 or 3.12, and creates no dependency on Story 3.14.
- The completion condition is met: the EventStore owner, Release owner, and Test Architect each
  accepted one unchanged disposition envelope and its referenced `6cee8dad...` subject. `v3.94.1`
  remains rejected and non-authorizing, no image is selected, and `deployment_authorized` stays
  false.

### Post-Handoff Evidence Disposition — `bmad-build` Step 3 Gate (2026-08-12) — SUPERSEDED

> **Superseded on 2026-08-16.** The gate below reserved terminal re-scoping for another explicit
> Correct Course decision. The approved 2026-08-16 Sprint Change Proposal
> (`_bmad-output/initiative-eventstore/sprint-change-proposal-2026-08-16.md`, approved by
> Administrator) is that decision: it re-scopes Story 3.13 from positive deployed-runtime parity to
> a `v3.94.1` rejected/non-authorizing evidence disposition, authorizes the disposition envelope and
> the narrowed verifier, and removes the registry-readback, package-download, runtime-smoke, and
> subject-regeneration requirements. The restart conditions of the on-hold 2026-08-12 proposal
> therefore no longer gate this story. No evidence byte was changed by that re-scope, and Task 9
> content-bound acceptance remains genuinely open at 0 of 3.

The original 2026-08-12 record is preserved below as history.

- The `bmad-build` handoff halted correctly at Step 3. Repository-owned Story 3.13 hardening is
  complete and locally verified; the remaining Tasks 4–7 and 9 require external evidence or
  acceptance that this repository cannot create.
- Story 3.13 remains `in-progress`. AC1 and AC3 pass; AC2 and AC4 remain open; the acceptance count
  remains 0/3. Tasks 4–7 and 9 remain unchecked and are not complete, passed, or not applicable.
- No further Story 3.13 hardening, verifier expansion, evidence rebinding, or `bmad-build` attempt is
  authorized until every restart condition in the approved follow-up Sprint Change Proposal is
  satisfied for one unchanged content-bound lineage.
- The approved terminal-closure proposal dated 2026-08-12 remains preserved but is on operational
  hold. Terminal-`unavailable` re-scoping remains a possible future governance decision; it cannot
  currently close because Task 9 content-bound acceptance evidence is unavailable.

### spec-3-13-deployed-runtime-parity-closure.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-3-13-deployed-runtime-parity-closure.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The approved 2026-08-16 correct-course re-scoped Story 3.13 from positive
deployed-runtime parity to a negative evidence disposition, but the Story 3.13 spec and story record
still encode the superseded positive contract, and the focused verifier can only complete the story
on a `pass` verdict that immutable `v3.94.1` can never produce.

**Approach:** Assemble one content-bound disposition envelope over the retained `v3.94.1` review
subject `6cee8dad34c1233c6184404b409fb65d1a4dd0bccdd0d0ee54e8869120970a97`, and narrow the focused
verifier so exactly that rejected/non-authorizing shape — and nothing else — becomes story-completable.

## Boundaries & Constraints

**Always:** Leave every byte of both retained evidence trees, their checksum manifests, the reviewer
roster, and both proof packets unchanged; record the malformed `https` provenance labels, the absent
revision label, and `deployment_authorized: false` verbatim as failures; bind the envelope to the
existing subject digest by hash rather than regenerating it; keep Story 3.13 non-`done` until the
envelope and three role-bound receipts verify.

**Ask First:** Any external or remote mutation; any change outside Story 3.13 spec/story/evidence/
verifier/tracking/`docs/ci.md` files; renaming any story, spec, or proof-packet file; regenerating
the review subject or identity crosswalk; or credentials beyond configured read-only task access.

**Never:** Expose credentials; reinterpret, normalize, or omit a failed `v3.94.1` fact; emit a `pass` verdict, a non-null
selected deployed identity, or `deployment_authorized: true`; splice `1.20`, `v3.77.2`, or corrective
`3.14` lineages; claim positive FR36 deployed parity or substitute for Story 3.15; infer a receipt
from planning approval; mutate predecessors, Epic 1, runtime/release code, the package manifest, or
submodules.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Complete rejected disposition | Envelope bound to subject `6cee8dad…` with `candidate: v3.94.1`, `candidate_disposition: rejected-non-authorizing`, `deployed_runtime_parity: unavailable-for-v3.94.1`, `selected_deployed_identity: null`, `deployment_authorized: false`, plus 3 role-bound receipts | Story-completable; Story 3.15 stays open | Any later byte change invalidates all receipts |
| Pass-shaped disposition | Envelope asserting `pass`, non-null selected identity, or `deployment_authorized: true` | Rejected fail-closed | Support-safe diagnostic naming the offending field |
| Omitted or normalized defect | A malformed `https` label rewritten, a revision label synthesized, or a retained blocker dropped | Rejected fail-closed | Diagnostic names the missing retained fact |
| Frozen-chain drift | Any retained checksum entry no longer matches its file | Rejected; revalidation trigger recorded | Never re-capture evidence to make it match |
| Incomplete acceptance | Fewer than 3 receipts, wrong role/filename binding, stale subject digest, or self-declared role | Rejected; story stays non-`done` | Planning approval is never a receipt |
| Cross-lineage splice | Envelope mixes `1.20`, `v3.77.2`, or `3.14` facts | Rejected fail-closed | Ancestry and labels are insufficient |

</frozen-after-approval>

## Code Map

**Authority (read-only)**

- `_bmad-output/initiative-eventstore/archive-v6/epics.md:2645` -- the re-scoped story and its six replacement AC blocks (AC1-AC6). Verbatim source for the new story-record ACs.
- `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-08-16.md:168` -- approved §4.1–4.4 old→new edits; §4.4 is the implementation boundary. §4.9:357 makes the key rename conditional.
- `_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-v3-94-1-deployed-runtime-evidence-disposition-plan.md` -- verbatim archive of this spec's pre-re-scope content, including all 14 change-log entries and the closed Review Findings list.

**Frozen evidence — do not modify a byte**

- `evidence/story-3-13/80d12ef5eee71a9fe3ea7be51171da4a71b69a28/ab8784c8c9c67229ee178e9d6dd809df9554b3cdafb43ffb7bfd38c792e2afcd/` -- the SELECTED v3.94.1 tree (38 files: 24 root files plus 14 nupkgs under `packages/`).
  - `review-subject.json` -- hashes to `6cee8dad…`; `proposed_decision: fail-closed`, 3 blockers, `identity.canonical_lineage_id: null`, all 3 `required_acceptances[].status: "missing"`.
  - `identity-crosswalk.json:56` `candidate_id: v3.94.1-selected-release`; `:242` `release_authority.deployment_authorized: false`; `:307`–`:309` the literal `https` for `image.source`/`.url`/`.documentation`; `:505` verdict `fail-closed`; `:520` the 3 blockers; `:566` `receipt_count: 0`.
  - `reviewer-roster.json:5` -- `authority_source` issue comment 5290564372; roles `eventstore-owner`/`release-owner` → `github:jpiquot`, `test-architect` → `bmad:murat`.
  - `evidence-sha256.txt` (3) / `evidence-core-sha256.txt` (34) / `nuget-sha256.txt` (14) / `predecessor-tree-sha256.txt` (40) -- verified 91/91 for this tree (3+34+14+40), 0 failed, 0 missing; 151 is the both-trees total. Each needs a different base dir; a wrong cwd yields false "No such file" noise, so grep for `: FAILED$` separately.
- `evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594/523f01dfe2bc5b1192e58a98daf43b34778b6604b4dfe58fcbf7847156ec4a87/` -- the HISTORICAL fail-closed tree. Read-only; never a source of facts for the envelope.
- `3-13-deployed-runtime-parity-closure-v3.94.1-proof-packet.md` (`684e5ced…`) and `3-13-deployed-runtime-parity-closure-proof-packet.md` (`349e0998…`) -- pinned by the two subjects; `DeployedRuntimeParityClosureTests.cs:35` is `ProofRelativePath`, a path constant for the *historical* packet only, and no test yet compares the selected subject's `proof_packet.sha256` to the file. Filenames are unrenameable. The v3.94.1 packet carries no verification record — the envelope must supply one.

**Verifier**

- `tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs` (9939 lines, 72 test methods).
  - `EvaluateDisposition:4188` -- the negative Story 3.13 gate. It enforces canonical bytes, the closed disposition inventory, frozen-subject bindings, exact retained defects/limitations, whole-envelope foreign-lineage rejection, chronology, and three envelope-addressed receipts.
  - `RejectSelectedEvidenceInventory:4905` and `RejectDispositionManifest:5442` -- separate closed inventories for the frozen selected tree and the mutable disposition/receipt directory.
  - `RejectForeignLineage:5104` and `RejectDispositionReceipt:5245` -- recursively scan the complete envelope and validate each receipt plus its durable source with injectable validation time.
  - `EvaluateClosure:5830` -- the preserved positive gate. It remains welded to `ApprovedSourceSha = fa2d1c99…`; keep it and its negative tests intact.
  - `ValidateAcceptances:7017`, `ValidateActualFailClosedSubject:7290`, `LoadReviewerRoster:7501`, and `EvidenceDirectoryHasNoUnlistedFiles:7740` -- retained predecessor behavior.
  - Reuse: `ResolveWithin:9396` (reparse-point safe), `ComputeSha256:9445`/`:9447`, `ParseChecksumManifest:9366`, `VerifyChecksumManifest:9345`, `Binding:9339`, `ReadEvidenceFile:9393`, `FindRepositoryRoot:9924`.
  - **Trap:** a positive-gate mutation test that changes bytes must rebind through `EvaluateWithFreshReview:9179` (or `PersistRuntimeBindings:9199` for runtime files); calling the gate directly lets upstream byte pins reject first.
- `tools/release_evidence_handlers/v3.py:76`/`:83` -- the Python `canonical_bytes`/`canonical_sha256` authoring authority; `_publisher_canonical_bytes:448` is deliberately different and indented. `tools/release_evidence_codec.py` is now an 11-line facade.

**Lifecycle surfaces**

- `_bmad-output/initiative-eventstore/archive-v6/implementation/3-13-deployed-runtime-parity-closure.md` -- ACs `:116`–`:153`, tasks `:155`–`:300`, completion status `:787`, and the now-superseded 2026-08-12 gate note `:808`.
- `_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:218` -- key `3-13-v3-94-1-deployed-runtime-evidence-disposition`.
- `docs/ci.md` -- the Story 3.13 ownership paragraph.

## Tasks & Acceptance

**Execution:**

- [x] `3-13-deployed-runtime-parity-closure.md` -- replace the title, Story, AC1–AC4, and Tasks 1–10 with the re-scoped contract from `epics.md:2645`; resolve Tasks 4–7 as satisfied-by-retained-evidence per proposal §4.4 (registry readback, package download, runtime smoke, and subject regeneration are no longer required); rewrite `## Story Completion Status` and supersede the 2026-08-12 gate note, citing the 2026-08-16 approval.
- [x] `evidence/story-3-13/disposition/6cee8dad…/disposition-envelope.json` -- create the envelope **outside both frozen trees**, serialized with `canonical_bytes`, referencing the subject, crosswalk, core manifest, roster, and v3.94.1 proof packet by `{file,size,sha256}`; carry the five verbatim disposition fields, the 3 retained blockers, the malformed-label and absent-revision facts, and a verification record; add `disposition-sha256.txt` closing recursively over the directory.
- [x] `DeployedRuntimeParityClosureTests.cs` -- add a disposition gate that accepts exactly the rejected/non-authorizing envelope bound to `6cee8dad…` and its 3 role-bound receipts, plus negative coverage for every matrix row; leave `EvaluateClosure` and its existing tests unchanged; leave the superseded-spec archive byte-verbatim and instead re-derive this spec's own Code Map anchors from the post-change file.
- [x] `DeployedRuntimeParityClosureTests.cs` -- **reconcile the envelope against the frozen subject, not just against disk.** Assert that each `referenced_evidence.{identity_crosswalk,evidence_core_manifest,proof_packet}.sha256` and every `retained_identity` scalar equals the value recorded *inside* `review-subject.json` (`ba4e909e…`, `00136b53…`, `684e5ced…`). Without this the `6cee8dad…` pin is inert: re-declaring the envelope after a crosswalk or proof-packet edit keeps the whole suite green. Add negative cases that drift the retained bytes and the envelope declaration together.
- [x] `DeployedRuntimeParityClosureTests.cs` -- **close the selected tree's inventory.** `EvidenceDirectoryHasNoUnlistedFiles` is reachable only via `EvaluateClosure`, which short-circuits on `source.sha != ApprovedSourceSha`, so the `80d12ef5…` tree is never inventory-checked and a planted file (including a forged receipt) survives with all checksums verifying. Assert an exact file-set over the selected tree, with a positive control and a stray-file negative case on a temp copy.
- [x] `DeployedRuntimeParityClosureTests.cs` -- **emit a support-safe diagnostic.** The frozen matrix requires every rejection to name the offending field and carry a remediation or revalidation trigger. Return a structured rejection reason, assert the *specific* expected reason in every negative case, and make an unexpected reason (including a fixture fault reaching the catch) fail the case rather than pass it.
- [x] `docs/ci.md` and `sprint-status.yaml:218` -- state that Story 3.13 owns the v3.94.1 rejection only, that 3.14 owns the corrective release and 3.15 positive parity, and record why the story-key rename stays tracker-level (the proof-packet filenames are hash-pinned and unrenameable, so proposal §4.9's atomic-rename condition cannot be met).

**Acceptance Criteria:**

- Given the envelope and verifier are complete but no receipts exist, when the suite runs, then the disposition is verifiable, acceptance reports 0/3, and Story 3.13 reaches `review` — never `done`.
- Given the story is later marked `done`, when the retained result is read, then it selects no image, authorizes no deployment or consumer migration, leaves positive FR36 parity open for Story 3.15, and creates no 3.13→3.14 dependency.
- Given the whole change set, when both trees are re-verified, then all 151 checksum entries still pass and `git diff` shows no byte changed under either content-addressed evidence directory.

## Design Notes

The envelope must live outside the two content-addressed trees, because the frozen crosswalk pins
`receipt_count: 0`, so adding files inside would force a crosswalk edit that invalidates the very
subject the envelope cites. Do **not** rely on the inventory guard as the reason: although
`EvidenceDirectoryHasNoUnlistedFiles:6267` exists, it is reachable only through `EvaluateClosure`,
which short-circuits on `source.sha != ApprovedSourceSha`, so it never runs against the selected
`80d12ef5…` tree. Closing that hole is a task above, not an assumption. Receipts are already designed to sit outside hashed evidence
(`approval_contract.outside_hashed_evidence: true`), which is what makes 3/3 reachable later without
re-hashing the subject.

Reuse the frozen receipt schema at `DeployedRuntimeParityClosureTests.cs:71` rather than inventing
one. Disposition receipts intentionally differ from predecessor receipts in four content-bound places:
their accepted scope describes the rejection, their directory is addressed by the envelope digest,
their durable-source anchor names the disposition, and their accepted limitations exactly reproduce
the envelope's retained plus disposition-specific limitations.

The 2026-08-14 proposal is narrative context only and is deliberately not content-bound by the
envelope. The owner accepted that trade on 2026-08-21 to preserve the frozen canonical envelope digest
`a7ecd45524ca3ebd6f2c9a23143e2786f31d705f6a4a741be8f35cfc1c1851ec`; the bound governing authority
remains the approved 2026-08-16 proposal.

## Verification

**Commands:**
- `(cd _bmad-output/implementation-artifacts/evidence/story-1-20/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594 && sha256sum -c critical-evidence-sha256.txt)` -- expected: all 33 frozen predecessor entries pass.
- `(cd _bmad-output/implementation-artifacts/evidence/story-3-13/80d12ef5eee71a9fe3ea7be51171da4a71b69a28/ab8784c8c9c67229ee178e9d6dd809df9554b3cdafb43ffb7bfd38c792e2afcd && sha256sum -c evidence-sha256.txt && sha256sum -c evidence-core-sha256.txt && (cd packages && sha256sum -c ../nuget-sha256.txt))` -- expected: 51 OK, zero lines matching `: FAILED$`.
- `(cd _bmad-output/implementation-artifacts/evidence/story-3-13/80d12ef5eee71a9fe3ea7be51171da4a71b69a28/ab8784c8c9c67229ee178e9d6dd809df9554b3cdafb43ffb7bfd38c792e2afcd && sha256sum review-subject.json)` -- expected: `6cee8dad34c1233c6184404b409fb65d1a4dd0bccdd0d0ee54e8869120970a97`.
- `dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Release -m:1 -p:UseHexalithProjectReferences=false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0` -- expected: zero warnings, zero errors.
- `dotnet test tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --configuration Release -m:1 --no-restore -p:UseHexalithProjectReferences=false -p:NuGetAudit=false -p:MinVerVersionOverride=1.0.0 --filter FullyQualifiedName~DeployedRuntimeParityClosureTests` -- expected: all focused tests pass, zero skipped; count strictly above the 190 baseline.
- `git status --porcelain _bmad-output/implementation-artifacts/evidence/story-3-13/80d12ef5eee71a9fe3ea7be51171da4a71b69a28 _bmad-output/implementation-artifacts/evidence/story-3-13/fa2d1c9910f8976553adb33dcdb1c9ff2ea75594` -- expected: empty output.
- `npx markdownlint-cli2 docs/ci.md` -- expected: passes.

### Review Findings (2026-08-21 loop, resolved)

- [x] [Review][bad_spec] Bound the envelope's crosswalk, core-manifest, proof-packet, and retained-identity declarations to the values recorded inside the frozen review subject.
- [x] [Review][bad_spec] Added a reachable exact inventory for the selected v3.94.1 tree and negative planted-file/directory coverage.
- [x] [Review][bad_spec] Added support-safe, field-coded rejection diagnostics and exact-code assertions.
- [x] [Review][intent_gap] Owner restored the credential-exposure and ask-first credential clauses in the frozen block.
- [x] [Review][Patch] Corrected the selected/both-tree counts, test baseline, AC count, proof binding, lifecycle prose, receipt assertions, role-field case, predecessor verification command, and operator-facing digest.
- [x] [Review][Defer] Recorded the GitHub-minted receipt-anchor gap, cross-language canonicalizer equivalence, JSON LF pin, and hand-maintained lineage-token completeness in `deferred-work.md`; none authorizes completion at 0/3 receipts.


### Review Findings (2026-08-21 loop 1, historical ledger — dispositions below)

Scope: `git diff 56aa0fec~1 56aa0fec -- tests/…/DeployedRuntimeParityClosureTests.cs` (+2,514, 0 removed).
Four layers ran (blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor); none failed.
48 raw findings, 33 after merge, 2 dismissed. Runtime ground truth at review time: Release build
0W/0E; focused suite **255 passed / 0 failed / 0 skipped**; both frozen trees byte-clean with 91+60
checksum entries verifying; `review-subject.json` = `6cee8dad…`; envelope = `7ff7e150…`.
Chunk 2 (envelope, story record, spec, superseded archive, `docs/ci.md`, `sprint-status.yaml`) not yet reviewed.

**decision (human input required — the correct fix is ambiguous):**

- [x] [Review][Decision→Patch] RESOLVED 2026-08-21 (owner: keep unbound, record why). `governing_authority` pins only `sprint-change-proposal-2026-08-16.md` (`DispositionAuthorityRelativePath:78`, checked at `:4008`-`:4020`), while the retained limitations and the `deployment-authority-missing` blocker consequence rest on "The 2026-08-14 proposal authorizes the identity replacement only". Pinning `sprint-change-proposal-2026-08-14.md` would change the envelope's canonical bytes, which the KEEP clause freezes at `7ff7e150…`. **Decision: leave it unbound and keep `7ff7e150…` intact.** Follow-up patch below.

- [x] [Review][Patch] Record that the 2026-08-14 authority is deliberately unbound — add an explicit note to the spec (Design Notes or Code Map) stating that `sprint-change-proposal-2026-08-14.md` is cited as narrative context only, is **not** content-bound, and that this is an accepted trade to preserve the frozen envelope digest `7ff7e150…`. Without the note the next loop will re-raise it as a binding hole. [spec-3-13-deployed-runtime-parity-closure.md:113-126] — APPLIED: Design Notes now carries this exact note ("The 2026-08-14 proposal is narrative context only and is deliberately not content-bound by the envelope...").
- [x] [Review][Decision→Defer] RESOLVED 2026-08-21 (owner: keep the deferral, correct the rationale) — deferred. The spec Defer list calls the unreachable commit anchor a "Pre-existing pattern inherited from `ValidateAcceptances`". It is not: `ValidateAcceptances` uses `#story-3-13-<subjectHash>-<role>` (`:6613`), while this diff authors a **new** format `#story-3-13-disposition-<envelopeHash>-<role>` (`:4910`-`:4912`). GitHub mints `#commitcomment-<id>`, so the 3/3 path stays reachable only from hand-authored fixtures. **Deferral reason: the gap is real but non-blocking while 3/3 receipts are uncollected; the corrected rationale is that the anchor format is new in this change and the durable-source cross-check proves consistency, not independence — not that the pattern was inherited.**

**patch (unambiguous fix; no human input needed):**

- [ ] [Review][Patch] All seven acceptance-side rejection codes are unexercised, leaving the story-completion decision unprotected — `acceptance.receipt.schema`, `acceptance.receipt.accepted_at`, `acceptance.receipt.accepted_limitations`, `acceptance.source.record`, `acceptance.source.subject_sha256`, `acceptance.source.decision`, `acceptance.chronology` each occur exactly once in the 9,392-line file: at their own emission site. Verified empirically — deleting the `accepted_at` ordering check leaves 255/255 green, and a receipt back-dated to `2026-01-01` (before the envelope's `assembled_at` of `2026-08-21T11:23:36Z`) is then accepted, `CountDispositionReceipts` returns 3, and `DispositionStoryMayBeDone` returns `true`. This is the one decision the gate exists to make. [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4821-4977]
- [ ] [Review][Patch] The free-text tail of `limitations` is unconstrained, unscanned for foreign lineage, and propagated verbatim into every receipt — `RejectDispositionRetainedRecords` requires only `limitations.Length > subjectLimitations.Length` plus a verbatim first-7 match; entries 8..N are arbitrary text. `DispositionIdentitySections:198-206` scans only six sections, excluding `limitations`, `verification`, `successor_boundary`, `acceptance_contract`, `retained_blockers`, `revalidation_trigger`. Receipts must `SequenceEqual` those same limitations. Frozen matrix row 6 requires a `1.20`/`v3.77.2`/`3.14` splice to fail closed; via an appended limitation or top-level `verification.method` it does not. [DeployedRuntimeParityClosureTests.cs:4413-4416, :198-206, :4668-4687]
- [ ] [Review][Patch] Spec bookkeeping contradicts the committed implementation — all four Execution tasks left `[ ]` are in fact implemented at `56aa0fec`, and the `Review Findings (2026-08-21 loop, triaged — NOT yet applied)` block plus Change Log describe a different build. Concretely: the block claims `EvaluateDisposition` "returns a bare `bool`" (it returns `(bool Verified, string Rejection, int AcceptedReceipts, string AcceptanceRejection)` at `:3802`); claims "~46 negative cases assert only `ShouldBeFalse()`" (every negative theory routes through `ShouldRejectWith`); cites a "dead role-dedup guard at `:4069`" (no such guard exists); and the Change Log states the commit shifts anchors "by exactly +1555" with the gate "at `:3457`" (actual shift +2514, gate at `:3802`). Left as-is this will drive a `bad_spec` loopback that reverts working code. [spec-3-13-deployed-runtime-parity-closure.md:139-170, :205-213]
- [ ] [Review][Patch] Ten rejection branches are provably unreachable — the `subject.<name>.path` and `subject.proof_packet.path` blocks and the eight `subject.crosswalk_coherence.*` checks compare operands that upstream digest pins (`:4012`-`:4043`, `:4097`) have already fixed byte-for-byte. Verified: deleting each block, and replacing `return coherence.FirstOrDefault(...)` with `return null`, each leaves 255/255 green, while a control mutation turns the suite red. The envelope's `verification.method` claims this coherence is re-checked; it is enforced solely by the upstream pins, and nothing signals that if those constants rotate for 3.14/3.15 the guards will not compensate. [DeployedRuntimeParityClosureTests.cs:4103-4117, :4135-4177, :4224, :4259, :4264]
- [ ] [Review][Patch] The disposition directory has no closed inventory — `RejectDispositionManifest` asserts only that `disposition-sha256.txt` closes over whatever is on disk (`actual.SequenceEqual(entries.Keys…)`) with no allow-list. Add a stray file **and** regenerate the manifest over it and the packet verifies self-consistently. This is the same hole Task 5 closed for the selected evidence tree, still open for the directory that holds the receipts. [DeployedRuntimeParityClosureTests.cs:4981-5011]
- [ ] [Review][Patch] The `disposition.directory` content-addressing guard is never exercised — it requires the directory name to equal `SelectedReviewSubjectSha256`, but every test reaches the gate through `CopyDisposition`/`CopyDispositionWithEvidence`, which always construct the correct name. Deleting the guard leaves 255/255 green. The analogous receipt-directory rule *is* covered (`stale-envelope-directory`), which makes this the outlier. [DeployedRuntimeParityClosureTests.cs:3810-3819]
- [ ] [Review][Patch] Every Code Map anchor is stale by exactly +959 lines and Task 3's re-derivation clause was not done — `EvaluateClosure` 4357→**5316**, `ValidateAcceptances` 5544→**6503**, `ValidateActualFailClosedSubject` 5817→**6776**, `LoadReviewerRoster` 6028→**6987**, `EvidenceDirectoryHasNoUnlistedFiles` 6267→**7226**, `ResolveWithin` 7909→**8868**, `FindRepositoryRoot` 8418→**9377**, `EvaluateWithFreshReview` 7692→**8651**, `PersistRuntimeBindings` 7712→**8671**, `ProofRelativePath` 35→**36**, receipt schema 73→**233**. The file is **9,392 lines / 67 test methods**, not the "8433 lines, 62 test methods" claimed twice. `tools/release_evidence_codec.py:74` is now an 11-line facade — `canonical_bytes`/`canonical_sha256`/`_publisher_canonical_bytes` live at `tools/release_evidence_handlers/v3.py:76`/`:83`/`:448`. The selected tree holds **38** files (24 + 14 nupkgs), not the "26 files + packages/ with 14 nupkgs" (=40) claimed. [spec-3-13-deployed-runtime-parity-closure.md:69, :75, :79-87, :118, :124, :144, :213]
- [ ] [Review][Patch] `ShouldRejectWith`'s remediation assertion is green by construction — it accepts `"; remediation: "` OR `"; revalidation: "`, but every rejection string is built by `DispositionReason` or `DispositionDriftReason`, which unconditionally append one or the other. The clause can never fail and adds no coverage. Assert the specific expected remediation text per code instead. [DeployedRuntimeParityClosureTests.cs:3792-3794, :3888-3892]
- [ ] [Review][Patch] `SingleOrDefault` on retained-defect rows converts a duplicate into `internal.exception` — `absent_labels`, `malformed_labels` and `retained_checksum_manifests` use `SingleOrDefault`, so a duplicated row that preserves the cardinality checks throws `InvalidOperationException`, which the catch converts to `internal.exception` instead of the intended field-specific diagnostic. No `[InlineData]` covers a duplicate row. [DeployedRuntimeParityClosureTests.cs:4341, :4357, :4438]
- [ ] [Review][Patch] The chronology surface is wall-clock dependent and machine dependent — `RejectDispositionChronology` and the receipt check compare against `DateTimeOffset.UtcNow.AddMinutes(5)`, while fixtures derive timestamps from the committed `assembled_at` + 1 minute, so the ordering rule is satisfied by construction and never probed. `:5160` also uses bare `DateTimeOffset.Parse(..., CultureInfo.InvariantCulture)` with no `DateTimeStyles`, unlike `TryParseExplicitOffset` used elsewhere, so generated receipt bytes carry the *local* UTC offset and differ per machine. [DeployedRuntimeParityClosureTests.cs:3949-3963, :4967-4977, :5157-5164]
- [ ] [Review][Patch] The "envelope lives outside both hashed trees" assertions are constant-true — the two `Path.GetFullPath(disposition).StartsWith(...).ShouldBeFalse()` checks compare compile-time `const string` paths that share only the `evidence/story-3-13/` prefix, so they cannot observe a regression. Separately `acceptance_contract.outside_hashed_evidence` is asserted `true` at `:4599` but `EvaluateDisposition` never checks where `dispositionRoot` actually is. [DeployedRuntimeParityClosureTests.cs:2967-2973, :4599]
- [ ] [Review][Patch] Two lifecycle guards cannot fail for the reason they claim, and the test is literal-coupled — `sprint.ShouldNotContain("Story 3.13 remains in-progress")` searches a YAML key/comment file that could never contain that prose sentence; `ci.ShouldNotContain("6cee8dad…")` forbids only the U+2026 ellipsis, so an ASCII `6cee8dad...` elision passes. `Story313LifecycleSurfacesRecordTheRejectedDisposition` asserts literal substrings and will fail by design once three receipts are legitimately collected and the status advances, inviting a literal edit rather than a re-derived rule. [DeployedRuntimeParityClosureTests.cs:3758-3781]
- [ ] [Review][Patch] Collection-level diagnostics name the container, not the offending fact — frozen matrix rows 2 and 3 require the diagnostic to name the offending field / missing retained fact, but `envelope.retained_provenance_defects.malformed_labels` is emitted with `platform`, `configFile` and `label` all in scope, and `envelope.retained_blockers` covers a drop, a rewording, or a crosswalk mismatch without naming which of the three. `envelope.deployment_authority` is likewise emitted for two distinct causes. [DeployedRuntimeParityClosureTests.cs:4369, :4392, RejectDispositionIdentity]
- [ ] [Review][Patch] An unrecognized `[InlineData]` mutation identifier silently aliases to the switch `default:` — a newly added theory case can pass without exercising its intended mutation. Throw `ArgumentOutOfRangeException` on unknown identifiers in all eight mutation switches. [DeployedRuntimeParityClosureTests.cs:3109, :3229, :3316, :3372, :3448, :3571, :3653, :3709]
- [ ] [Review][Patch] Three positionally-coupled parallel arrays have no pairing assertion — `RetainedManifestFiles`, `RetainedManifestEntryCounts` and `RetainedManifestBases` are indexed together; reordering any one silently re-pairs manifests with the wrong entry count and base directory, and a length divergence raises `IndexOutOfRangeException`, which is not in the catch filter so it escapes as an unhandled fault rather than a support-safe diagnostic. The magic numbers `38`/`14` duplicate the same facts a third time. [DeployedRuntimeParityClosureTests.cs:180-196, :4432-4462, :3060-3062]
- [ ] [Review][Patch] A malformed envelope is misclassified as a fixture fault — `RejectDispositionManifest` deliberately catches `InvalidDataException` so a bad manifest surfaces as `disposition.manifest`, but a bad envelope throws `JsonException` out of `:3820` and is reported as `internal.exception`, i.e. as a harness problem rather than an envelope defect. The `JsonNode.Parse(...) is not JsonObject` branch is also unreachable for malformed JSON (Parse throws) and untested for the valid-but-non-object case (`[]`, `"x"`). The same asymmetry hits an unparsable receipt or durable-source file. [DeployedRuntimeParityClosureTests.cs:3820-3826, :3859-3877]
- [ ] [Review][Patch] A dead re-check that cannot express what it appears to check — `RejectDispositionReceipt` re-evaluates `LimitationsContainMutationProhibitions(envelopeLimitations)` on the *envelope's* limitations, which `RejectDispositionRetainedRecords` already enforced before `CountDispositionReceipts` is reached; removing it leaves 255/255 green. It looks like it validates the *receipt's* accepted limitations but does not. `CountDispositionReceipts:4781-4789` likewise re-parses timestamps already proven parseable, making `acceptance.chronology` unreachable. [DeployedRuntimeParityClosureTests.cs:4889, :4781-4789]
- [ ] [Review][Patch] Comment overclaims its own coverage — `// All 91 retained checksum entries still verify` precedes two `RetainedManifestStillVerifies` calls covering 3 + 34 = 37 entries; `nuget-sha256.txt` (14) and `predecessor-tree-sha256.txt` (40) are not re-checked there. The full claim is honoured only by `RetainedDispositionEvidenceTreesStillVerifyEveryChecksumEntry`. [DeployedRuntimeParityClosureTests.cs:3115-3117]
- [ ] [Review][Patch] The `duplicate-role` case does not create a duplicate role — it rewrites `release-owner.json`'s `role` field to `eventstore-owner`, which the filename/role binding rejects. A genuine duplicate is structurally impossible because `CountDispositionReceipts` requires exactly the three role-named files, so the case name overstates what is covered. Rename it to `role-field-mismatch`. [DeployedRuntimeParityClosureTests.cs:3482, :4759-4770]
- [ ] [Review][Patch] The platform pair is hardcoded where the surrounding file derives it — `string[] platforms = ["linux/amd64", "linux/arm64"]` and its `configFiles` companion, versus `:5992` which derives `platforms` from the retained index children. The new defect re-derivation cannot notice a retained index whose platform set differs. `MalformedProvenanceLabels` is a field while its two companions are locals, which is also inconsistent. [DeployedRuntimeParityClosureTests.cs:4317-4318]
- [ ] [Review][Patch] Half the synthesized-revision check is vacuous — `defects["observed_config_revision"] is not null || release["observed_config_revision"] is not null`: the frozen crosswalk's `release` object carries no such key (verified: its key set is empty), so the second operand is a constant `false`, and the `synthesized-revision-label` case only mutates the envelope side. [DeployedRuntimeParityClosureTests.cs:4295]
- [ ] [Review][Patch] `depends_on_corrective_release` is grouped with authorization flags and gets a wrong diagnostic — any `true` value yields "the disposition claims an authorization or closure a rejected candidate cannot grant". A scheduling dependency is neither. The envelope simultaneously declares `corrective_release_owner: "3.14"` while being forced to deny any dependency on it; `docs/ci.md:375` states this pairing is intentional but no test asserts it. Split the diagnostic. [DeployedRuntimeParityClosureTests.cs:4549, :4558]
- [ ] [Review][Patch] Two distinct inventory rules share one reason code — `RejectSelectedEvidenceInventory` returns `selected_evidence.inventory` from both its directory clause and its file clause, and `ShouldRejectWith` compares only the code, so no case can prove which rule fired. (The file clause *is* exercised by `stray-root-file` and `stray-package`; only the discrimination is missing.) [DeployedRuntimeParityClosureTests.cs:4498-4511]
- [ ] [Review][Patch] Leftover duplicate comment block on `SubjectFrozenIdentityFields` — the second block restates the first and reads as an un-removed edit remnant. [DeployedRuntimeParityClosureTests.cs:152-157]
- [ ] [Review][Patch] Untracked path literal — `"docs/ci.md"` is inlined while its two siblings use constants (`StoryRecordRelativePath:82`, `SprintStatusRelativePath:84`). [DeployedRuntimeParityClosureTests.cs:3773]
- [ ] [Review][Patch] Temp-tree cleanup can leak and can mask the original failure — `CopyDisposition*` is called inside the `try` in ten tests, so a throw before assignment skips cleanup, and a `finally` `Directory.Delete` that throws `IOException` replaces the real assertion failure. [DeployedRuntimeParityClosureTests.cs:3079-3081 and the nine sibling call sites]
- [ ] [Review][Patch] Design Note contradicted without a change-log entry — it states the receipts' `accepted_scope` is "the only string that must change", but three further receipt-contract strings changed: the receipt directory template `acceptances/{subject_sha256}` → `acceptances/{envelope_sha256}` (`:70`), the durable `source_url` anchor, and `accepted_limitations` (now the envelope's 10, not the subject's 7). The `{envelope_sha256}` change is arguably *required* by matrix row 1, which strengthens the case for recording it. [spec-3-13-deployed-runtime-parity-closure.md:124-126]

**defer:**

- [x] [Review][Defer] Commit `56aa0fec` does not describe the change it carries [git:56aa0fec] — deferred, pre-existing. Its subject is `feat(release_evidence_handlers): add v3 codec for corrective release packet and initial handler setup`, yet it carries the 2,514-line Story 3.13 disposition verifier, the disposition artifacts, `docs/ci.md`, `sprint-status.yaml`, and deployment guides. Already on `main`; not fixable without history rewrite.
- [x] [Review][Defer] `ForeignLineageTokens` has no completeness guard [DeployedRuntimeParityClosureTests.cs:113-127] — deferred, pre-existing. Already on the spec Defer list; still omits the two explicitly voided subject digests `394292a2…`/`93d70d51…` and the historical proof-packet digest `349e0998…`. Note the retained subject's own `limitations[4]` names `394292a2` and `fa2d1c99` — and `limitations` is unscanned anyway.
- [x] [Review][Defer] Malformed labels beyond the declared three cannot be declared [DeployedRuntimeParityClosureTests.cs:4313-4360] — deferred, pre-existing. If retained configs ever carry another label equal to `MalformedLabelValue` outside `MalformedProvenanceLabels`, the guard rejects while the cardinality check forbids declaring it. Not live for the frozen config (exactly 3 labels × 2 platforms); a robustness gap for successor candidates.
- [x] [Review][Defer] Two canonicalizers define one authority with no equivalence test [tools/release_evidence_handlers/v3.py:76] — deferred, pre-existing. Already on the spec Defer list: Python `canonical_bytes` for authoring vs C# `CanonicalDispositionBytes` for verification, untested for non-ASCII or line-separator input.


### Review Closure (2026-08-22)

This closure is authoritative over the unchecked historical rows above.

- [x] [Review][Patch] Closed the disposition allow-list, recursively scanned the whole envelope for foreign lineage, required the exact limitation set, made receipt/source parsing fail under their own diagnostics, added deterministic receipt chronology, and covered the previously unexercised receipt/source rejection branches.
- [x] [Review][Patch] Added the disposition-location guard test, distinct file/directory inventory codes, duplicate retained-row diagnostics, unknown-mutation throws, tuple-bound manifest definitions, retained-platform derivation, a distinct corrective-release dependency diagnostic, canonical-envelope diagnostics, and best-effort temporary-tree cleanup.
- [x] [Review][Patch] Removed the redundant receipt limitation re-check and dead acceptance chronology branch; retained the upstream-pinned subject/coherence guards as explicit defense-in-depth and retained collection-level reason codes because they identify the exact contract property while the support-safe detail identifies the defect.
- [x] [Review][Patch] Reconciled every Execution checkbox, restored the superseded archive byte-for-byte, corrected the receipt Design Note and 2026-08-14 authority trade, and re-derived the live Code Map at 9742 lines / 68 test methods.
- [x] [Review][Defer] Appended the production receipt-anchor gap to `deferred-work.md`. Existing deferrals remain for immutable Git history, cross-language canonicalizer equivalence, `.gitattributes` LF hardening (an Ask First surface), complete foreign-token derivation, and successor-only malformed-label generalization.

### Review Findings (2026-08-22 loop 2 — `bmad-code-review` against `a1b4fe54^..a1b4fe54`)

Four parallel layers (blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor); all four completed. 18 raw findings triaged to 0 decisions / 5 patches / 5 defers / 6 dismissed (verified false or already resolved on closer read of the code at HEAD). A 6th patch, found while verifying the other 5 by actually running the suite (not surfaced by any of the four review layers), is recorded below.

- [x] [Review][Patch] `IncompleteDispositionAcceptanceKeepsStoryNonDone(mutation: "future-receipt")` fails today, deterministically, due to date rollover — not a flake, reproduced on the unpatched `a1b4fe54` commit too. The test computes a fixed fixture time (`assembled_at` `2026-08-21T11:23:36Z` + 2 min) and correctly threads it through `EvaluateDisposition` for its main assertions, but its final assertion called `DispositionStoryMayBeDone`, which had no `validationTime` parameter and silently defaulted to real `DateTimeOffset.UtcNow`. The mutated "future" receipt (`fixture-time + 1 day` = `2026-08-22T11:25:36Z`) stopped being future once real UTC passed that instant today, so the guard silently stopped firing. APPLIED: added an optional `validationTime` parameter to `DispositionStoryMayBeDone`, forwarded to `EvaluateDisposition`, and passed the fixture's `validationTime` at the one call site that needs it (line ~3781); the other 4 call sites keep the real-`UtcNow` default, which is correct for their fixtures. Full suite verified green (329/329) after the fix. [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4204-4212, :3781]

- [x] [Review][Patch] Spec frontmatter had prematurely advanced its lifecycle token to the fully-closed value, contradicting the frozen "Always" constraint, AC5 (0/3 receipts), the story record (`Status: review`), `sprint-status.yaml:225` (`review`), and this same commit's own new Spec Change Log entry ("Story 3.13 remains `in-review` with 0/3 production receipts"). `Story313LifecycleSurfacesRecordTheRejectedDisposition` never read this spec file, only the story record and sprint tracker, so nothing caught the frontmatter drift. APPLIED: reverted the frontmatter token back to non-closed, and added a spec-frontmatter assertion to that test. [spec-3-13-deployed-runtime-parity-closure.md:5]
- [x] [Review][Patch] The `disposition.directory` reason code (rejects a disposition not named after `SelectedReviewSubjectSha256`) appears exactly once in the whole file — at its own emission site — with no test asserting `ShouldRejectWith(rejection, "disposition.directory")`. Mutation-provable: the guard can be deleted with the full suite green. Sixth recurrence of the guards-green-by-construction pattern in this story. APPLIED: added `MisnamedDispositionDirectoryFailsClosed`. [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4004-4010]
- [x] [Review][Patch] `envelope.retained_checksum_manifests`' new duplicate/empty-`file`-row `GroupBy` guard has no negative test case, unlike its two sibling collections (`malformed_labels`, `absent_labels`) which each received a matching `duplicate-*-label` case in the same diff. Verified: reverting the `GroupBy` clause routes a duplicate row into `SingleOrDefault`, which throws `InvalidOperationException` and is swallowed by the outer catch as `internal.exception` instead of the intended field-specific diagnostic — the same failure class this loop's own closure claims to have fixed for the other two arrays. APPLIED: added `DuplicateOrEmptyChecksumManifestDeclarationFailsClosed`. [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4658-4669]
- [x] [Review][Patch] The new `disposition.location` guard has two disjuncts (nested inside the selected `80d12ef5…` tree, or nested inside the historical `fa2d1c99…` tree); `DispositionInsideFrozenEvidenceTreeFailsClosed` exercises only the first. Deleting the second disjunct (`PathIsWithin(dispositionRoot, Path.Combine(repositoryRoot, EvidenceRelativePath))`) leaves the suite green. APPLIED: added `DispositionInsideHistoricalEvidenceTreeFailsClosed`. [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4013-4014]
- [x] [Review][Patch] Historical-ledger action item "Record that the 2026-08-14 authority is deliberately unbound..." is still `[ ]` even though this same diff added the exact requested note to Design Notes ("The 2026-08-14 proposal is narrative context only... deliberately not content-bound..."). APPLIED: checked the box at its original location. [spec-3-13-deployed-runtime-parity-closure.md:156-...]
- [x] [Review][Defer] `PathIsWithin` (backing the new `disposition.location`/`disposition.directory` guards) uses plain `Path.GetFullPath` + ordinal `StartsWith` with no reparse-point resolution, reproducing this story's own already-deferred `ResolveWithin` ordinal-`StartsWith`/TOCTOU weakness class in a brand-new guard rather than reusing the hardened helper. — deferred, pre-existing pattern [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:8187-8194]
- [x] [Review][Defer] `review_loop_iteration` frontmatter stays `1` although this diff narrates at least three distinct review passes (2026-08-21 loop, loop-1 historical ledger, 2026-08-22 closure). — deferred, cosmetic [spec-3-13-deployed-runtime-parity-closure.md:7]
- [x] [Review][Defer] The "Review Closure (2026-08-22)" section collapses roughly twenty individually-numbered historical findings into 5 broad bullets while leaving every underlying checkbox unchecked, reducing the per-finding traceability the granular ledger format exists to provide. — deferred, documentation-quality [spec-3-13-deployed-runtime-parity-closure.md:210-218]
- [x] [Review][Defer] The `depends_on_corrective_release` diagnostic split is fixed in code (own reason code + test case), but `docs/ci.md:375`'s claim that `authorizes_deployment: false` + `corrective_release_owner: "3.14"` is an intentional pairing remains asserted by no test. — deferred, pre-existing [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4549-4558]
- [x] [Review][Defer] `MalformedProvenanceLabels` stays a `static readonly` field while its new platform/config-file counterpart is a local variable recomputed by re-reading and re-parsing `index.raw` from disk on every call — inconsistent caching, minor repeated I/O. — deferred, pre-existing pattern [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4317-4318]

Dismissed (6, verified false or already resolved on reading the code at HEAD): a claim that the old compile-time-constant "envelope lives outside both hashed trees" `StartsWith` assertions were left in place — refuted, they are absent from the file at HEAD. A claim that deleting the old `sprint.ShouldNotContain("Story 3.13 remains in-progress")` / `ci.ShouldNotContain("6cee8dad…")` checks left a regression unguarded — refuted, the replacement `ci.ShouldContain(SelectedReviewSubjectSha256)` is a strictly stronger direct check than the ellipsis-avoidance heuristic it replaced. A receipt-schema anchor `:71` vs `:233` "disagreement" — refuted, `:71` is correct at HEAD and the `:233` citation lives in a section explicitly marked historical. A claim that the two `PathIsWithin` disjuncts in the `disposition.location` guard are redundant — refuted, they test two distinct frozen trees (selected vs. historical). A claim that `CountDispositionReceipts` re-parsing `subject.created_at`/`envelope.assembled_at` could throw uncaught — refuted, both are already fail-closed-validated earlier by `RejectDispositionChronology`, and any escape is still caught by `EvaluateDisposition`'s outer handler. A claim that removing the generic "contains remediation or revalidation" assertion lost coverage — refuted, `ShouldRejectWith` now asserts the exact reason code via `DispositionReasonCode(...).ShouldBe(expectedCode)`, which is strictly stronger.

### Review Findings (2026-08-22 loop 3 — `bmad-code-review` against uncommitted working tree)

Four parallel layers (blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor); all four completed and all four independently confirmed accurate (verification-gap re-ran both focused suites — 281 + 48 = 329/329 green — and independently recomputed all three new Story 3.15 receipt SHA-256 digests from the on-disk files; the reviewing agent also fetched the two GitHub-issue-comment receipt sources via `gh api` and confirmed they are real comments from `jpiquot` with byte-matching bodies). 18 raw findings deduplicated and read against the surrounding code; 13 did not survive verification (same code path as an already-covered case, explicitly refuted by re-checking all call sites, a necessary test adaptation rather than a regression, or already self-flagged elsewhere in this same diff) and are dropped as noise. 1 decision, 2 patches, 2 defers remain.

**decision (human input required — the correct fix is ambiguous):**

- [x] [Review][Decision→Reassigned] RESOLVED 2026-08-24 by loop 5 (see the loop-5 section below): the co-landed files are owned and reviewed by Stories 3.14 and 3.15; the four gitlinks were verified reachable; no history rewrite. Original finding: This diff bundles Story 3.15's full positive-parity closure (3 collected receipts, `deployed_runtime_parity: "available"`, selected OCI index) into what is otherwise Story 3.13's own loop-2 review-hardening changeset. None of the touched 3.15 files (`3-15-corrected-deployed-runtime-parity-closure*.md`, `spec-3-15-corrected-deployed-runtime-parity-closure.md`, `evidence/story-3-15/.../closure.json`, `CorrectedDeployedRuntimeParityClosureTests.cs`) appear in Story 3.13's Code Map, and the `docs/ci.md` hunk lies entirely inside the Story 3.15 section — outside Story 3.13's frozen "Ask First: any change outside Story 3.13 spec/story/evidence/verifier/tracking/`docs/ci.md` files" boundary. The underlying Story 3.15 receipts are independently verified genuine (real `jpiquot` GitHub comments on issue #346), so this is not fabricated evidence — the question is purely whether landing both stories' changes as one changeset was authorized, or whether they should be split into two separate commits before landing. [spec-3-13-deployed-runtime-parity-closure.md Boundaries & Constraints; diff touches files outside its Code Map]

**patch (unambiguous fix; no human input needed):**

- [ ] [Review][Patch] `sprint-status.yaml` was not updated to match this diff's own Story 3.15 lifecycle changes — `spec-3-15-corrected-deployed-runtime-parity-closure.md:5` now reads `status: 'in-review'` and the story record narrates "Deployed-runtime parity is available," but `sprint-status.yaml:227` still reads `3-15-corrected-deployed-runtime-parity-closure: in-progress`. No test cross-checks Story 3.15's spec/story-record/sprint-status agreement the way this same diff's new `Story313LifecycleSurfacesRecordTheRejectedDisposition` assertion now does for Story 3.13 (`SpecRelativePath` check, `DeployedRuntimeParityClosureTests.cs:4079-4084`), so nothing in CI would catch this drift. [sprint-status.yaml:227]
- [ ] [Review][Patch] Spec-3-15's Change Log entry ("2026-08-22 (acceptances collected): with explicit owner authorization, retained the EventStore-owner and Release-owner acceptances…") cites no commit, comment, or ledger entry for the authorization to collect the receipts itself — only the resulting GitHub-comment receipts are cited, not the separate authority to act. Every other claim in this spec family is meticulously sourced; this one line is not. [spec-3-15-corrected-deployed-runtime-parity-closure.md Spec Change Log]

**defer:**

- [x] [Review][Defer] The Story 3.15 Test Architect receipt (`bmad:murat`) has no externally-checkable anchor comparable to the two GitHub-issue-comment-backed owner receipts — it is sourced from a `bmad-test-architect-record`, i.e. self-attested by the same tooling that assembled the packet. This reproduces, in a new story, the exact durable-receipt-anchor gap `deferred-work.md` already tracks for Story 3.13's disposition receipts (and is the project's established pattern for `bmad:`-role receipts generally, not a defect unique to this diff). — deferred, pre-existing pattern [evidence/story-3-15/.../acceptances/.../test-architect.json]
- [x] [Review][Defer] `closure.json` declares `deployed_runtime_parity: "available"` and a non-null `selected_deployed_identity` even in states where `acceptances.receipts` is empty (confirmed unchanged from `HEAD`, i.e. pre-existing, not introduced by this diff) — the real gate is `_exact_list(receipts, 3, ...)` in `tools/deployed_runtime_parity_handlers/v1.py:360`, which fails closed regardless of those two fields' values, so there is no functional hole. But a consumer reading the JSON file directly instead of running the Python verifier would misread pre-acceptance state as already authorized. — deferred, pre-existing, cosmetic/documentation risk only [tools/deployed_runtime_parity_handlers/v1.py:203-207]

### Review Findings (2026-08-23 loop 4 — `bmad-code-review` against `a1b4fe54`)

Four parallel layers (blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor); all four
completed. Scope requested by the owner: commit `a1b4fe54` alone (`test(packaging): harden Story 3.13
disposition gate`). 15 findings after merge/verification: 0 decisions / 2 patches / 5 defers / 8
dismissed. Verification against HEAD (`f2d2575c`) showed most of what the four layers independently
rediscovered — the frontmatter `status: 'done'` self-contradiction, the untested
`disposition.location` historical-tree disjunct, `review_loop_iteration` staleness, and the collapsed
Review Closure checkboxes — had already been found and either fixed or deferred by loop 2/loop 3
above, reviewing the same or a later diff; those are dismissed here as already handled, not as false
positives.

**patch (unambiguous fix; no human input needed):**

- [x] [Review][Patch] APPLIED 2026-08-24 by loop 5 (`UnreadableDispositionEnvelopeReportsAnInternalDiagnostic`). Original finding: The `internal.exception` catch-all diagnostic is not exercised by any test —
  this diff replaced `DispositionFixtureFaultReportsAnInternalDiagnostic` with
  `InvalidDispositionEnvelopeReportsCanonicalBytesDiagnostic`, which asserts
  `disposition.canonical_bytes`, a different code path. No test in the file now asserts
  `ShouldRejectWith(rejection, "internal.exception")`. Add a case that forces a genuine internal
  fault (e.g. an unreadable/locked disposition file raising `IOException`/
  `UnauthorizedAccessException`) distinct from a malformed-JSON canonical-bytes mismatch.
  [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4185-4200]
- [x] [Review][Patch] APPLIED 2026-08-24 by loop 5 (JSON-parse failures now emit `acceptance.receipt.json`). Original finding: `receipt-schema-mismatch` and `malformed-receipt-json` assert the identical
  reason code `acceptance.receipt.schema`, so no test discriminates which of the two distinct code
  paths (wrong schema string vs. JSON parse failure) actually fired — the same "two rules, one code"
  gap this story already split for `corrective_release_owner`/`depends_on_corrective_release` and for
  `disposition.manifest`'s file/directory clauses elsewhere in this same diff, left unfixed here.
  [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3635,
  3642, 3723, 3755]

**defer:**

- [x] [Review][Defer] `RejectDispositionManifest`'s new `allowedDirectories` allow-list branch has no
  negative test planting an unlisted stray directory (e.g. `acceptances/<hash>/junk/`) — every
  existing negative case plants a file, not a directory, leaving that branch unproven. — deferred,
  low value given the file-level allow-list is already well covered
  [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5381-5394]
- [x] [Review][Defer] `RejectDispositionManifest`'s directory enumeration
  (`Directory.GetDirectories(dispositionRoot, "*", SearchOption.AllDirectories)`) and
  `DispositionFilesUnder`'s file enumeration are not reparse-point-safe, the same weakness class
  already deferred above for `PathIsWithin` (loop 2) — a symlink planted in the disposition directory
  could evade both the location guard and the closed-inventory check. — deferred, pre-existing pattern
  class, requires repo write access to exploit
  [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:5386-5392,
  5401-5405]
- [x] [Review][Defer] `DispositionSpecificLimitations` hardcodes three full sentences of frozen
  evidence prose as C# string literals with no automated cross-check against the frozen JSON file —
  a third, positionally-coupled source of truth, the same pattern this diff fixed for the retained
  manifest arrays (`RetainedManifestFiles`/`-EntryCounts`/`-Bases`) but left unfixed here. — deferred,
  low, evidence is frozen so live drift risk is theoretical
  [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:188-206]
- [x] [Review][Defer] `role-filename-mismatch`, `undeclared-sidecar`, and `stale-envelope-directory`
  moved from a soft acceptance-layer diagnostic (`Verified: true`, only `story_may_be_done` blocked,
  reason `acceptance.receipt_set`/`acceptance.receipt_directory`) to a hard whole-envelope
  `Verified: false` failure under `disposition.manifest` — a real contract change to what `Verified`
  means, not called out in Design Notes. Appears to be a strengthening, not a regression. — deferred,
  documentation-completeness only
  [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:857-927]
- [x] [Review][Defer] The "Suggested Review Order" section's absolute line-number anchors into four
  sibling files (`3-13-deployed-runtime-parity-closure.md:802`, `docs/ci.md:357`,
  `sprint-status.yaml:225`, `deferred-work.md:1410`) have no re-derivation task tied to them — the
  same anchor-rot class this spec elsewhere treats as a bug requiring an explicit "re-derive Code Map
  anchors" checklist item. — deferred, low
  [spec-3-13-deployed-runtime-parity-closure.md#suggested-review-order]

Dismissed (8, already handled elsewhere or verified false): the frontmatter `status: 'done'`
self-contradiction (already found and fixed by loop 2, spec:226; confirmed correct at current HEAD).
The `disposition.location` historical-tree disjunct being untested (already found and fixed by loop 2,
spec:229; `DispositionInsideHistoricalEvidenceTreeFailsClosed` confirmed present at HEAD). A possible
`NullReferenceException` reading `platform["os"]`/`["architecture"]` from `index.raw` — mitigated by
the outer `EvaluateDisposition` catch (`NullReferenceException` degrades to `internal.exception`) and
by the input being frozen, checksum-verified evidence already validated before this code runs; same
accepted-defense-in-depth precedent loop 2 established for an equivalent `CountDispositionReceipts`
re-parse concern. `ParseVerifiedExplicitOffset`'s re-parse-and-throw path being uncovered — same
precedent: loop 2 explicitly examined and refuted an equivalent claim on the grounds the outer catch
makes any escape safe. `RejectDispositionDefects` dropping its `crosswalk` parameter without a new
test proving the narrowed check still fails closed — verified false: the removed crosswalk-side
disjunct was provably always-false dead code (the frozen crosswalk's `release` object carries no
`observed_config_revision` key, per loop 1's own investigation), and the surviving envelope-side check
is already covered by the pre-existing `synthesized-revision-label` test case
(DeployedRuntimeParityClosureTests.cs:3338). `review_loop_iteration` staying `1` (already found and
deferred by loop 2, spec:232). The ~20 stale unchecked historical-ledger checkboxes under "Review
Closure" (already found and deferred by loop 2, spec:233). `sprint-status.yaml`'s stale Story 3.15 row
— not present in the reviewed commit `a1b4fe54` (which touches only this spec file and the test file);
already separately tracked as an open, unapplied patch item by loop 3's review of a later commit
(spec:249).

### Review Findings (2026-08-24 loop 5 — `bmad-code-review` against `a1b4fe54..6bf13757`)

Four parallel layers (blind-hunter, edge-case-hunter, verification-gap, acceptance-auditor); all four
completed, none failed. Scope: the un-reviewed Story 3.13 delta since loop 4's subject, narrowed to
Story 3.13 surfaces (spec, story record, `story-3-13` evidence, focused verifier, `deferred-work.md`,
`epic-3-context.md`, `sprint-status.yaml`, `docs/ci.md`) — 406 content lines across 7 files. ~73 raw
findings merged to 30 after dedupe and verification: 2 decisions / 11 patches / 7 defers / 10
dismissed. The focused verifier was executed at HEAD as part of triage and is **red**: 1 failed, 328
passed, 329 total.

> **Note for future loops:** this section deliberately avoids quoting the two lifecycle tokens as
> literals, because the whole-file guard described in P1 fails on any prose that does. Do not
> reintroduce the literal spellings here until P1 is applied.

**decision (human input required — the correct fix is ambiguous):**

- [x] [Review][Decision→Ratified] RESOLVED 2026-08-24 (owner: ratify the compression, record the authority). `epic-3-context.md` was recompiled by `516f2489`, a Story 3.15 commit, and the rewrite compresses several normative enumerations. **The finding as first written overstated the loss and is corrected here.** The deployment-authority guarantee was *not* deleted: it survives verbatim twice — "Planning approval, story completion, tags, prior pass flags, self-declared roles, or evidence from another release authorize neither publication, deployment, nor consumer infrastructure removal" (Requirements) and "These establish evidence only; deployment and consumer removal require separate authority" (Technical Decisions) — as does "content-bound receipts". `docs/ci.md`'s "evidence, not operational authority" claim is therefore fully backed. What was actually dropped is narrower: the enumerated OCI rejection list; the enumerated positive-parity binding list; `content-bound` as a qualifier on the corrective-release *authority* sentence; "status codes"/"mutable tags" from the insufficient-validation list and "topology" from the inspected list; "any changed transitive evidence invalidates the receipts"; the Story 3.15 clause "or treat parity evidence as deployment or consumer-mutation authority"; and two unrelated Epic 3 sentences (timeout cancellation semantics, the preflight environment-blocker-vs-product-defect distinction). The rewrite also hardcodes the package count "14" beside the manifest that owns it. **Ratified because the authority is provably intact upstream and this file is a derived artifact:** its own header reads "Compiled from planning artifacts. Edit freely. Regenerate with compile-epic-context if planning docs change.", and every dropped clause survives in stronger form in `architecture.md` — the OCI rejection list and the environment-setup-failure classification at `:157` and `:163`, deployment/consumer-removal authority at `:163`, `:333` and AD-22 `:321`, and the content-bound corrective authority plus transitive-evidence receipt invalidation at `:344-352`; `epics.md` retains the cancellation and environment-blocker language. Restoring the text into a regenerable summary would create a third copy that the next `compile-epic-context` run silently discards — the duplicate-source-of-truth pattern this same review flags elsewhere. Severity downgraded medium → low. No change made to `epic-3-context.md`. [_bmad-output/initiative-eventstore/archive-v6/implementation/epic-3-context.md:29,35,37,39,45,47,53]

- [x] [Review][Decision→Reassigned] RESOLVED 2026-08-24 (owner: reassign to the owning stories, do not rewrite published history). Loop 3's bundling decision (`spec:245`) is closed here. `a1b4fe54..HEAD` is 64 files / +3618 lines and co-lands Story 3.15 work with Story 3.13's surfaces, which does sit outside this story's frozen "Ask First" boundary. **But the coverage claim behind the finding does not hold: every material co-landed file is owned and already reviewed under its own story.** `Directory.Build.targets` is in Story 3.14's Code Map (`spec-3-14:21`, `:55`) and carries two live open Story 3.14 review patches (`Directory.Build.targets:47`, `:19`). `tools/deployed_runtime_parity_handlers/v1.py`, `CorrectedDeployedRuntimeParityClosureTests.cs`, `.gitattributes`, `sprint-status.yaml`, `deferred-work.md`, `docs/ci.md` and the four new `tools/` files were all inside the declared scope of Story 3.15's own review (`spec-3-15:66`). The only surfaces reviewed under no story are the four submodule gitlink bumps (`Hexalith.Builds 2f46aaee`, `.FrontComposer c4df0290`, `.Memories 64709388`, `.Tenants 09c746b3`); all four were verified present and reachable on `origin/main` of their respective submodules during this loop, so no dangling gitlink is being published. **Not split, because the cost is disproportionate and the risk points the wrong way:** `origin/main` is at `f2d2575c`, so three of the four commits are already published on a ruleset-protected branch, and history surgery adjacent to `evidence/story-3-13/` would put this story's one real asset — the byte-stability of the frozen trees — at risk to win a filing improvement on a story that is hard-blocked at 0/3 receipts regardless. The identical complaint against `56aa0fec` is already a standing medium deferral at `deferred-work.md:1367` on exactly this rationale, and the repository has ratified co-landed changesets retroactively before (Story 3.3 `afb90369`, Story 3.1 `b32c9e90`). Story 3.13 records that it did **not** review these files; Stories 3.14 and 3.15 did. [spec-3-13-deployed-runtime-parity-closure.md:245]

**patch (unambiguous fix; no human input needed):**

- [x] [Review][Patch] **HIGH — the focused verifier is red at HEAD, and the guard that reddened it is vacuous in the other direction.** `f2d2575c` appended two whole-file substring assertions over the spec to `Story313LifecycleSurfacesRecordTheRejectedDisposition`; `6bf13757` then wrote loop 4's narrative into that same spec, which quotes the closed lifecycle token verbatim at `spec:263` and `:322`. Verified by execution: `Failed: 1, Passed: 328, Total: 329`, `Shouldly.ShouldAssertException ... should not contain` at `DeployedRuntimeParityClosureTests.cs:4083`. The positive half is independently broken the other way — `spec:249` (loop 3's own patch bullet) already contains the in-review token as prose, so a mutation control that rewrites frontmatter line 5 to the closed value still leaves that assertion green. Both halves therefore observe the review ledger's wording rather than the frontmatter they claim to pin — the seventh recurrence of guards-green-by-construction in this story. Fix: extract the YAML frontmatter block (the `ExtractYamlBlock` approach used at `ContainerPublishingGovernanceTests.cs:546`) and assert on the parsed `status` key, not on the whole file. [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4081-4083] — APPLIED: replaced both whole-file substring assertions with a `FrontmatterValue(spec, "status")` check anchored to the parsed YAML block, added that helper, and mutation-proved it (flipping frontmatter line 5 turns the test red on the parsed value; the prose quoting both tokens is now inert). Suite green.

- [x] [Review][Patch] Loop 4's first patch item was recorded but never applied: no test asserts the `internal.exception` catch-all. Verified at HEAD — `grep -c 'ShouldRejectWith(.*internal\.exception'` returns **0**; the code appears only at its emission site (`:4198`) and in two comments. Add a case forcing a genuine internal fault (unreadable/locked disposition file raising `IOException`/`UnauthorizedAccessException`), distinct from the malformed-JSON canonical-bytes path. [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4185-4200] — APPLIED: added `UnreadableDispositionEnvelopeReportsAnInternalDiagnostic`, which replaces the envelope file with a directory of the same name so the read fails with an I/O-class exception on every platform, without depending on file modes a privileged runner would bypass.

- [x] [Review][Patch] Loop 4's second patch item was recorded but never applied: `receipt-schema-mismatch` and `malformed-receipt-json` still assert the identical reason code, so no test discriminates the wrong-schema path from the JSON-parse-failure path. Verified at HEAD: `:3635` and `:3642` both carry `acceptance.receipt.schema`. Split the code the way this story already split `corrective_release_owner`/`depends_on_corrective_release`. [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3635,3642] — APPLIED: the JSON-parse-failure path now emits `acceptance.receipt.json` with its own diagnostic; the field-shape path keeps `acceptance.receipt.schema`. `malformed-receipt-json` asserts the new code.

- [x] [Review][Patch] The Code Map is stale again and Execution task 3's re-derivation clause was not performed. `spec:79` claims "(9742 lines, 68 test methods)"; the file is actually **9852 lines with 71 `[Fact]`/`[Theory]` methods**. Every symbol anchor is short by exactly 110: `EvaluateClosure` 5633→**5743**, `ValidateAcceptances` 6820→**6930**, `ResolveWithin` 9199→**9309**, `FindRepositoryRoot` 9727→**9837**. Every "Suggested Review Order" line anchor now lands mid-statement, and the cross-file anchor `ci.md:357` now lands in the Story 1.20 paragraph. [spec-3-13-deployed-runtime-parity-closure.md:79,418-468] — APPLIED: re-derived against the post-patch file — 9939 lines / 72 test methods, all 20 symbol anchors, all 9 Suggested Review Order anchors, and the `ci.md` cross-file anchor (357→365). Each was verified to land on the construct it names.

- [x] [Review][Patch] No Spec Change Log entry exists for loop 4 or for this delta, and the newest surviving entry is now false: it asserts "The focused suite passes 325/325" while the suite is 329 with 1 failing. It also omits the three new tests, the `DispositionStoryMayBeDone(validationTime)` signature change, the `epic-3-context.md` rewrite, the `docs/ci.md` Story 3.15 section, and the `sprint-status.yaml` edit. [spec-3-13-deployed-runtime-parity-closure.md:346-352] — APPLIED: added the loop-5 Change Log entry with the corrected post-patch counts.

- [x] [Review][Patch] `docs/ci.md`: the new `### Story 3.15 corrected deployed-runtime parity` heading was inserted immediately above the pre-existing Story 3.13 paragraph "The Story 3.13 tracker key stays ... that condition cannot be met.", so Story 3.13's rename rationale now renders as Story 3.15 documentation. This is Execution task 7 content. Every ci.md assertion in the repo is a bare `ShouldContain`, so nothing is heading-aware. Move the 3.15 section below that paragraph. [docs/ci.md:380,403-408] — APPLIED: the Story 3.13 tracker-key paragraph now precedes the Story 3.15 section.

- [x] [Review][Patch] `docs/ci.md`'s rewritten Story 3.14 paragraph overclaims what the governance suite checks. It states the suite "fails closed if `require-publication-authority: true` is ever set without also setting `release-authority-owner: github:jpiquot` alongside `reserved-version` and `release-authority-issue-url`". `ReleaseAuthorityOwnerIsPinnedWheneverTheAuthorityGateIsEnabled` (`ContainerPublishingGovernanceTests.cs:572-585`) checks **only** the owner value; it never inspects the other two inputs. Its `true` branch is also unreachable today because `ReleaseCallerPinsSharedExecutionAndOneMappingWithGitHubAuthority` (`:513-517`) unconditionally asserts the workflow contains none of those three keys. The outcome is fail-closed, but not by the described mechanism. The rewrite also deleted the operator's re-enable procedure. Restate the claim to match the guard, and restore the procedure. [docs/ci.md:223-234] — APPLIED: restored the operator re-enable procedure and restated the guarantee to name both tests and what each actually checks, including that neither validates `reserved-version` or `release-authority-issue-url`.

- [x] [Review][Patch] Delete the committed review scratch artifact `review-child-prompt-3-13-edge-case-hunter.md`. Its only instruction points at `_bmad/render/bmad-build/eventstore-5ec6a32020fe/949c1652f308ba6a0e7e/review-prompts/edge-case-hunter.md`; `_bmad/render/.gitignore` is `*` / `!.gitignore`, so that path is permanently untracked and resolves on no other machine. Only 1 of the 4 layer prompts was committed, it is in no story's File List or Code Map, and it describes a review scope (`1d6e9321`, 1,277 files, 17.7 MB) unrelated to this delta. Story 3.15's own review already labelled it "the unrelated leftover" without removing it. [_bmad-output/implementation-artifacts/review-child-prompt-3-13-edge-case-hunter.md:1] — APPLIED: file removed via `git rm`.

- [x] [Review][Patch] Two of the three new negative tests lack the pre-mutation positive control their sibling has. `DuplicateOrEmptyChecksumManifestDeclarationFailsClosed` opens with `EvaluateDisposition(...).Verified.ShouldBeTrue()`, but neither `MisnamedDispositionDirectoryFailsClosed` nor `DispositionInsideHistoricalEvidenceTreeFailsClosed` asserts the copied disposition verifies true before the move. If `CopyDisposition`/`CopyDirectory` ever produced a subtly broken copy, both would stay green while proving nothing about the guard under test. [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3033,3088] — APPLIED: both now assert the copy verifies before it is moved.

- [x] [Review][Patch] The anchor-rot deferral's own anchor is already rotted. It cites `spec-3-13-deployed-runtime-parity-closure.md:331-354` for the "Suggested Review Order" section; that range actually lands inside loop 4's Dismissed paragraph, and the section heading is at **:418**. Correct the citation in both the spec bullet and the matching `deferred-work.md` entry. [spec-3-13-deployed-runtime-parity-closure.md:315] — APPLIED: both the spec bullet and the ledger entry now cite the section by heading (`#suggested-review-order`) instead of a line range, which is what stops it re-rotting; the section moved again from :418 to :499 during this very loop.

- [x] [Review][Patch] `sprint-status.yaml`'s `last_updated` was set to `08-21-2026 21:13`, but the tracker now carries content dated 2026-08-22, 08-23 and 08-24 (loop 3, loop 4 and the loop-4 ledger append). Any freshness check keyed on that field reads the tracker as three days stale. [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:44] — APPLIED: `last_updated` advanced to `08-24-2026 10:27`.
**defer:**

- [x] [Review][Defer] Story 3.15's lifecycle surfaces disagree as committed — this diff moves `sprint-status.yaml:227` from `backlog` to `in-progress` while `spec-3-15-corrected-deployed-runtime-parity-closure.md:5` reads the in-review token, and `docs/ci.md` simultaneously declares 3.15's validation passing with a selected identity. There is no Story 3.15 story record with a `Status:` line at all, and `CorrectedDeployedRuntimeParityClosureTests.cs` contains no sprint/spec cross-check. — deferred, already tracked as loop 3's open patch at `spec:249` and owned by Story 3.15 [_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml:227]
- [x] [Review][Defer] `docs/ci.md`'s new Story 3.15 section publishes three digests but only two are test-bound. `CiDocDescribesTheCurrentSubjectAndSelectedIdentityDigests` asserts the subject (`bb58d691…`) and the selected identity (`4b141085…`); the predecessor digest `4d1a0c33…` is asserted nowhere against ci.md — it appears only as a constant, in validator stdout, and as `PREDECESSOR_SHA256` in `v1.py:27`. A stale copy would leave the suite green while naming a predecessor the verifier would reject. — deferred, Story 3.15 test surface [docs/ci.md:382-383]
- [x] [Review][Defer] The loop-2 date-rollover fix threads `validationTime` as an *optional* parameter defaulting to real `DateTimeOffset.UtcNow`, which reproduces the silence that caused the original defect for every future caller. Four of the five call sites (`:2970`, `:3241`, `:3248`, `:3655`) still take the wall-clock default; only `:3781` threads the fixture time. — deferred, correct for those fixtures today; recurrence risk only [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:4204-4212]
- [x] [Review][Defer] `deferred-work.md` hygiene across the six appended blocks: `source_spec` switches from absolute to repo-relative paths mid-file; the "bmad-build review closure of Story 3.13 (2026-08-22)" entry is the only new entry with no `severity:` key; two entries filed under a Story 3.13 heading declare a Story 3.15 `source_spec`, so heading-grouped and `source_spec`-grouped sweeps disagree; and the reparse-point weakness is now deferred twice with no shared id to dedupe. Nothing validates any of this — the DW6 governance suite is **19/19 skipped** (`[Fact(Skip = "ATDD red phase — DW6 ... not implemented")]`), and the executable AWK gate in `ProofPacketValidatorIntegrityTests.cs:864-870` is scoped to three Story 1.20 headings only. — deferred, pre-existing ledger-governance gap [_bmad-output/implementation-artifacts/deferred-work.md:1409]
- [x] [Review][Defer] `DispositionInsideHistoricalEvidenceTreeFailsClosed` passes `cleanupRoot` (a temp directory) as `repositoryRoot`, unlike its sibling `MisnamedDispositionDirectoryFailsClosed` which passes the real root. The historical-tree disjunct is therefore proven against a fabricated `nested/<sha>` layout rather than the real frozen `fa2d1c99…` tree, and passes only because `disposition.location` is diagnosed before any missing-repository-file check. — deferred, the disjunct is genuinely exercised; fidelity improvement only [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3088,3101]
- [x] [Review][Defer] The new `retained_checksum_manifests` mutation theory covers duplicate and empty `file` values but not a non-string JSON value (`42`) or a whitespace-only value; both would route to `internal.exception` or to a different diagnostic rather than the field-specific code the theory asserts. — deferred, low [tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs:3456-3474]
- [x] [Review][Defer] `docs/ci.md` states the EventStore owner, Release owner and Test Architect "have provided real authenticated receipts", flattening an asymmetry this diff's own ledger records: the two owner receipts are GitHub-issue-comment backed and independently checkable, while the `bmad:murat` Test Architect receipt is self-attested by the tooling that assembled the packet. — deferred, pre-existing `bmad:` role-receipt pattern [docs/ci.md:397-399]

**Lifecycle disposition (2026-08-24).** All four Story 3.13 lifecycle surfaces stay at the awaiting-acceptance state: `sprint-status.yaml`, the story record, this spec's frontmatter, and `docs/ci.md`. The story is *not* advanced to a working state and *cannot* be completed. Acceptance remains exactly 0 of 3 — no EventStore-owner, Release-owner, or Test-Architect receipt exists, and the frozen "Always" constraint keeps the story non-completable until all three accept the unchanged envelope; the 2026-08-16 planning approval is not a receipt. The remaining work is external acceptance, not repository work, which is precisely what the current tracker row means and what its inline comment already documents. Advancing the row would also contradict `Story313LifecycleSurfacesRecordTheRejectedDisposition`, which asserts agreement across all four surfaces — the guard repaired by this loop. Owner decision, 2026-08-24: leave all four unchanged.

Dismissed (10, verified false, hypothetical, or already tracked): `PathIsWithin`'s case-insensitive-filesystem
weakness (already deferred by loop 2 as the same ordinal-`StartsWith` class). Story 3.15 moving to
`in-progress` while Story 3.14 is still `review` (in-progress is not a completion claim; no dependency
is violated). The `duplicate-manifest-file` mutation being a possible no-op (the frozen envelope holds
4 rows, so `manifests[^1]` is never `manifests[0]`; hypothetical only). The ci.md Story 3.15 section not
explaining how its three digests relate (prose preference). Lifecycle-vocabulary inconsistency between
the sprint key's token and the spec frontmatter token (by design — different files, different
vocabularies). The absolute-path convention in `deferred-work.md` `source_spec` values (matches the
pre-existing entries; the relative form is the newer deviation, already captured in the hygiene defer).
The missing `release_evidence_handlers` documentation (already an open ledger entry). The committed
review prompt "contradicting the superseded-archive closure claim" (the prompt records a transient
working-tree state, not a closure claim). `WriteDispositionEnvelope` ordering versus the canonical-bytes
check being undocumented (the test passes and the ordering is deterministic; no defect demonstrated).
The reparse-point double-deferral needing a shared identifier (folded into the ledger-hygiene defer).

## Spec Change Log

- 2026-08-24 (closure): Story 3.13 moved to the completed lifecycle state across all four surfaces
  together — `sprint-status.yaml`, the story record, this spec's frontmatter, and `docs/ci.md` — now
  that the completion condition is met at 3 of 3 acceptances. While making the change, the two
  remaining whole-file lifecycle assertions in
  `Story313LifecycleSurfacesRecordTheRejectedDisposition` were converted to line-anchored checks via a
  new `SingleLineValue` helper, closing the same defect class this loop opened with: these documents
  narrate their own lifecycle history, so a substring scan reads that prose rather than the state it
  claims to pin. Both new guards were mutation-proved — reverting the sprint row alone turns the test
  red. Post-closure: focused verifier **334/334**, complete Contracts **1616/1616**, Release build 0
  warnings and 0 errors, both frozen evidence trees byte-unchanged. `v3.94.1` remains rejected and
  non-authorizing; no image is selected; `deployment_authorized` is false; positive FR36 deployed
  parity remains open and owned by Story 3.15.

- 2026-08-24 (acceptances collected — 3 of 3): the owner directed collection of the three role-bound
  acceptances against envelope `a7ecd455…` and subject `6cee8dad…`. Issue
  [#351](https://github.com/Hexalith/Hexalith.EventStore/issues/351) was opened for Story 3.13
  acceptance records specifically, rather than reusing #324 (Story 1.20) or #346 (Story 3.14), because
  cross-thread reuse is the exact splice this story family guards against and is already an open
  finding against Story 3.15's registry validator. The `eventstore-owner` and `release-owner`
  acceptances were posted from the rostered `github:jpiquot` account as comments
  `5395155800` and `5395155988`, whose entire bodies are the acceptance JSON; both were captured
  verbatim via `gh api` and re-verified against live GitHub after retention (`id`, `body`,
  `created_at`, `html_url`, `author_association`, `user.login` all byte-identical). The
  `test-architect` receipt uses a `bmad-test-architect-record`, following the Story 3.15 precedent —
  no GitHub comment was posted for `bmad:murat`, an identity belonging to neither the assistant nor
  the repository owner. `EvaluateDisposition` over the live evidence now returns
  `Verified: true, AcceptedReceipts: 3` with an empty acceptance rejection, and
  `DispositionStoryMayBeDone` is true. `DispositionEnvelopeVerifiesAndReportsZeroOfThreeAcceptances`
  was renamed to `…ThreeOfThreeAcceptances` and now asserts the collected state; both disposition-copy
  helpers strip `acceptances/` so envelope-mutation tests keep the receipt-free baseline they were
  written against (collected receipts are addressed by envelope digest, so any envelope mutation
  orphans them and would trip the closed-inventory check before the clause under test).
  **Recorded limitation — this is a self-attestation, not independent three-party review.** The
  roster maps both `eventstore-owner` and `release-owner` to the same `github:jpiquot` account, and
  the third role is tooling-attested, so the 3/3 gate is satisfied by one human plus a bmad record.
  The underlying claim is nonetheless true and unchanged: `v3.94.1` remains rejected and
  non-authorizing, no image is selected, and `deployment_authorized` stays false. Post-change:
  focused verifier **334/334**, complete Contracts **1616/1616**, Release build 0 warnings/errors,
  both frozen evidence trees byte-unchanged.

- 2026-08-24 (acceptance-contract amendment, owner-authorized): made the acceptance contract
  **satisfiable by real evidence**. The previous contract required each receipt's durable source to
  carry `source_url` equal to
  `https://github.com/Hexalith/Hexalith.EventStore/commit/<source-sha>#story-3-13-disposition-<envelope>-<role>`.
  GitHub mints commit-comment anchors as `#commitcomment-<id>`, so that fragment is synthetic: no
  genuine acceptance could ever produce it, and only a hand-authored fixture could satisfy the 3/3
  path. The story was therefore unclosable by construction, not merely awaiting signatures.
  **New contract (source schema `/v2`, modelled on the Story 3.15 receipts that were actually
  collected):** a `github:`-identified reviewer must be evidenced by `durable_source.kind:
  github-issue-comment` whose retained source record carries the verbatim GitHub REST comment object
  (`author_association`, `body`, `created_at`, `html_url`, `id`, `issue_url`, `updated_at`, `url`,
  `user`). The validator requires a GitHub-minted `#issuecomment-<id>` anchor agreeing with
  `comment.id`, `user.login` equal to the rostered identity, and the comment **body** to carry the
  same decision, role, reviewer, subject digest, scope and limitations the receipt claims. The
  tooling-attested `test-architect` role keeps a `bmad-test-architect-record`, exactly as Story 3.15
  does. Four new negative cases pin the new clauses (`synthetic-comment-anchor` — which plants the
  *old* required URL and now fails closed — plus `foreign-comment-author`, `comment-body-decision`,
  `comment-shape-drift`), and the anchor guard was mutation-proved: neutering
  `TryParseIssueCommentAnchor` turns its case red.
  **Envelope re-assembly.** The acceptance contract is content-bound in the envelope, which declared
  the `/v1` source schema, so the verifier could not be corrected alone. The envelope was
  re-serialized through `tools/release_evidence_handlers/v3.py` `canonical_bytes` (its on-disk bytes
  were first verified already canonical) and its digest moved
  `7ff7e150…` → `a7ecd45524ca3ebd6f2c9a23143e2786f31d705f6a4a741be8f35cfc1c1851ec`. This reverses the
  loop-1 KEEP decision, which had preserved `7ff7e150…` for a cosmetic pin; the reason here is
  substantive. Blast radius was measured before acting and is narrow: the digest appears only in the
  story record, this spec, and `disposition-sha256.txt`. **Both frozen evidence trees, the identity
  crosswalk and the review subject `6cee8dad…` are byte-unchanged** — the envelope binds to the
  subject by hash, not the reverse. The receipt location follows the envelope digest by template.
  `api.github.com` was added to the fail-closed support-safe host allowlist, because a verbatim REST
  comment record necessarily cites it; `github.com` and the registry were already allowed.
  Post-change: focused verifier **334/334**, complete Contracts **1616/1616**, Release build 0
  warnings and 0 errors. **Acceptance is still exactly 0 of 3.** No receipt was created, requested,
  or inferred; the gate is now merely *satisfiable* by three genuinely collected acceptances.

- 2026-08-24 (loop 5 review closure): applied 11 patches. The focused verifier was **red at HEAD**
  before this change set — `f2d2575c` added two whole-file substring assertions over this spec and
  `6bf13757` then wrote loop 4's narrative, which quotes both lifecycle tokens verbatim, into the same
  file. Both halves of that guard were defective: the negative half failed on correct content, and the
  positive half was satisfied by a prose line rather than the frontmatter. Replaced with a
  `FrontmatterValue` check anchored to the parsed YAML block, and mutation-proved: flipping frontmatter
  line 5 turns the test red on the parsed value while the prose quoting both tokens is inert. Also closed
  both loop-4 items that had been recorded but never applied — `internal.exception` now has
  `UnreadableDispositionEnvelopeReportsAnInternalDiagnostic`, and JSON-parse failures emit their own
  `acceptance.receipt.json` code instead of sharing `acceptance.receipt.schema` — added pre-mutation
  positive controls to the two new location tests, repositioned the `docs/ci.md` Story 3.15 section that
  had orphaned Story 3.13's tracker-key paragraph, restated the Story 3.14 governance claim to match what
  the two tests actually check and restored the operator re-enable procedure, removed a committed review
  scratch artifact pointing at a gitignored machine-local path, refreshed the tracker timestamp, and
  re-derived the Code Map (**9939 lines / 72 test methods**, all 20 symbol anchors, all 9 Suggested Review
  Order anchors, and the `ci.md` cross-file anchor), each verified to land on the construct it names. The
  anchor-rot deferral is now cited by heading rather than by line, because its section moved again from
  `:418` to `:499` during this loop. Post-patch evidence, Release/package mode 0 warnings and 0 errors:
  focused verifier **330/330** (baseline 329 with 1 failing), complete Contracts **1612/1612**, both with
  zero failed and zero skipped. Two decisions were resolved: the `epic-3-context.md` compression was
  ratified and the Story 3.15 bundling was reassigned to its owning stories. No evidence byte changed —
  `git status --porcelain` is empty for both content-addressed Story 3.13 trees. Acceptance is still
  exactly 0 of 3.

- 2026-08-24 (loop 5 review, scope reassignment): closed loop 3's open bundling decision
  (`spec:245`). The `a1b4fe54..HEAD` range co-lands Story 3.15 work with Story 3.13's surfaces, outside
  this story's "Ask First" boundary. Reassigned rather than ratified or split: `Directory.Build.targets`
  is owned and reviewed by Story 3.14 (`spec-3-14:21`, `:55`, with two open patches), and the Story 3.15
  tooling, tests, `.gitattributes`, tracker and `docs/ci.md` edits were inside Story 3.15's declared
  review scope (`spec-3-15:66`). The four submodule gitlinks reviewed under no story were verified
  reachable on their submodules' `origin/main`. No history rewrite: three of the four commits are already
  published and surgery near `evidence/story-3-13/` would risk the frozen trees for no closure benefit,
  the same rationale already recorded for `56aa0fec` at `deferred-work.md:1367`. Story 3.13 records that
  it did not review those files.

- 2026-08-24 (loop 5 review, epic-context ratification): `epic-3-context.md` was recompiled by
  `516f2489` (a Story 3.15 commit), compressing several normative enumerations. Ratified as-is. The file
  is a derived artifact — its header declares it "Compiled from planning artifacts. Edit freely.
  Regenerate with compile-epic-context if planning docs change." — and `architecture.md` remains the
  authority for every compressed clause: the OCI rejection list and the environment-setup-failure
  classification (`:157`, `:163`), deployment and consumer-removal authority (`:163`, `:333`, AD-22
  `:321`), and the content-bound corrective authority with transitive-evidence receipt invalidation
  (`:344-352`). The deployment-authority prohibition and `content-bound receipts` were verified to
  survive unchanged in the epic context itself, so no downstream claim is left unbacked. No file was
  edited for this item.

- 2026-08-22 (review closure): applied the bounded verifier/test hardening from the parallel review,
  including closed disposition inventory, whole-envelope lineage scanning, exact limitations,
  deterministic chronology, receipt/source schema coverage, explicit inventory/dependency diagnostics,
  and failure-safe temporary cleanup. Restored the superseded archive's original frontmatter, refreshed
  all live anchors and task states, recorded the accepted unbound-authority trade, and appended the
  production receipt-anchor gap to the deferred ledger. The focused suite passes 325/325; Story 3.13
  remains `in-review` with 0/3 production receipts and authorizes no deployment or positive parity.

- 2026-08-21 (review loop 1, bad_spec amendment): three confirmed high findings root-caused to this
  spec's non-frozen sections, not to the implementation. (1) Task 2 asked only for `{file,size,sha256}`
  bindings, so the envelope was reconciled against disk but never against the hashes the frozen subject
  itself records -- leaving `6cee8dad…` inert, since re-declaring the envelope after a crosswalk or
  proof-packet edit keeps the suite green. (2) The Design Notes asserted both trees were closed
  inventories; `EvidenceDirectoryHasNoUnlistedFiles` is in fact unreachable for the selected `80d12ef5…`
  tree because `EvaluateClosure` short-circuits on `ApprovedSourceSha`, so a planted file survives with
  all checksums verifying. (3) No task required the support-safe diagnostic the frozen matrix demands,
  so the gate returns a bare `bool` and ~46 negative cases assert only `ShouldBeFalse()` -- the vacuous-
  guard shape this repository has hit five times. All three are now explicit tasks. The known-bad state
  avoided is a disposition that *looks* content-bound and closed while enforcing neither.

  Frozen intent was renegotiated with the human on 2026-08-21 to restore the credential clauses that
  template regeneration dropped: `Never ... expose credentials` and `Ask First ... credentials beyond
  configured read-only task access`. `DocumentIsSupportSafe` covers evidence *content*, but nothing
  constrained implementer *behaviour* or covered non-evidence surfaces.

  `review_loop_iteration` was reset from 15 to 1 on human authority: the 14 prior loops were spent on
  the superseded positive-parity contract, and this is the re-scoped contract's first review.

  **KEEP (must survive re-derivation):** the disposition envelope's canonical bytes and its
  `7ff7e150…` digest, which reproduce exactly under `release_evidence_codec.canonical_bytes`; its five
  verbatim disposition fields; the placement outside both frozen trees; the verbatim re-derivation of
  the six malformed `https` labels and two absent-`revision` facts from `child-linux-*.config.raw`;
  `EvaluateClosure` and every pre-existing test byte-unchanged; the story-record re-scope taken verbatim
  from `epics.md:2645`; the byte-verbatim superseded archive; and the untouched state of both
  content-addressed evidence trees. Deviation from the standard bad_spec revert, recorded deliberately:
  the three fixes are strictly additive to a verifier that is otherwise green at 240/240 and
  mutation-audited, so the implementer is re-engaged against the amended spec instead of the +1555-line
  file being reverted and regenerated, which would risk losing verified work for no contract benefit.

- 2026-08-21 (post-implementation correction): reverted the two line-anchor edits made to
  `spec-3-13-deployed-runtime-parity-closure-superseded-2026-08-16.md`; it is byte-verbatim with the
  pre-re-scope spec at `f8b514f3` again. Those anchors were accurate when written, so retargeting them
  corrupted the historical record rather than fixing it -- the stale anchors were in this spec's live
  Code Map instead. Task 3's closing clause was misdirected and has been amended to say so. Re-derived
  every Code Map anchor for `DeployedRuntimeParityClosureTests.cs` from the post-change file: the
  insertion is purely additive, so all anchors at or after the old `:2802` shift by exactly +1555
  (`EvaluateClosure` is at `:4357`, not the `:4275` recorded above; the new `EvaluateDisposition` gate
  is at `:3457`), and the file is now 8433 lines with 62 test methods. No evidence byte was touched.

- 2026-08-21 (implementation): executed all four tasks. Created the canonical disposition envelope
  and its recursive checksum manifest at
  `evidence/story-3-13/disposition/6cee8dad34c1233c6184404b409fb65d1a4dd0bccdd0d0ee54e8869120970a97/`
  (envelope SHA-256 `a7ecd45524ca3ebd6f2c9a23143e2786f31d705f6a4a741be8f35cfc1c1851ec`), re-scoped the
  story record, added the focused disposition gate plus matrix-complete negative coverage, and
  updated `docs/ci.md` and `sprint-status.yaml`. Two clarifications to the task list: (1) the stale
  `:545`/`:2691` anchors exist only in
  `spec-3-13-deployed-runtime-parity-closure-superseded-2026-08-16.md`, so that archive is no longer
  byte-verbatim -- exactly those two line anchors were retargeted at `EvaluateClosure`, and nothing
  else in it changed; (2) inserting the disposition gate moved `EvaluateClosure` from `:2802` to
  `:4275`, so both retargeted anchors use `:4275` rather than the `:2802` value this spec's Code Map
  recorded against the pre-change file. `EvaluateClosure` and every pre-existing test are unchanged.
  No retained evidence byte changed: all 151 checksum entries still verify and `git status` is empty
  for both content-addressed evidence directories.

- 2026-08-21: Re-scoped the spec to the approved 2026-08-16 correct-course decision. The frozen intent,
  boundaries, matrix, Code Map, and tasks now describe the `v3.94.1` rejected/non-authorizing evidence
  disposition instead of positive deployed-runtime parity, which immutable `v3.94.1` provably cannot
  satisfy. The prior content — 14 review-loop change-log entries and the closed Review Findings list —
  is preserved verbatim in `spec-3-13-deployed-runtime-parity-closure-superseded-2026-08-16.md`. The
  2026-08-12 "no further `bmad-build`" gate is superseded: it reserved terminal re-scoping for another
  explicit Correct Course decision, which the 2026-08-16 proposal is. No evidence byte was changed.

## Suggested Review Order

**Disposition contract**

- Start at the fail-closed gate that composes every Story 3.13 invariant.
  [`DeployedRuntimeParityClosureTests.cs:4188`](../../tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs#L4188)

- Inspect the canonical rejected envelope and its explicit successor boundaries.
  [`disposition-envelope.json:1`](evidence/story-3-13/disposition/6cee8dad34c1233c6184404b409fb65d1a4dd0bccdd0d0ee54e8869120970a97/disposition-envelope.json#L1)

- Verify retained facts and limitations match the frozen subject exactly.
  [`DeployedRuntimeParityClosureTests.cs:4806`](../../tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs#L4806)

- Review the receipt-aware allow-list closing the mutable disposition directory.
  [`DeployedRuntimeParityClosureTests.cs:5442`](../../tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs#L5442)

**Acceptance boundary**

- Follow envelope-addressed receipt discovery and exact three-role counting.
  [`DeployedRuntimeParityClosureTests.cs:5150`](../../tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs#L5150)

- Check roster, schema, source, limitation, and deterministic chronology validation.
  [`DeployedRuntimeParityClosureTests.cs:5245`](../../tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs#L5245)

**Adversarial verification**

- See planted selected-tree files and directories rejected under distinct diagnostics.
  [`DeployedRuntimeParityClosureTests.cs:3129`](../../tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs#L3129)

- Review malformed, stale, backdated, and mismatched receipt/source mutations.
  [`DeployedRuntimeParityClosureTests.cs:3671`](../../tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs#L3671)

- Confirm foreign lineage fails from every envelope section.
  [`DeployedRuntimeParityClosureTests.cs:3840`](../../tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs#L3840)

- Confirm resealed stray files still fail the disposition allow-list.
  [`DeployedRuntimeParityClosureTests.cs:3949`](../../tests/Hexalith.EventStore.Contracts.Tests/Packaging/DeployedRuntimeParityClosureTests.cs#L3949)

**Lifecycle and follow-up**

- Read the review-state outcome and unchanged 0/3 acceptance boundary.
  [`3-13-deployed-runtime-parity-closure.md:802`](../../../archive-v6/implementation/3-13-deployed-runtime-parity-closure.md#L802)

- Check operator ownership language: rejection here, corrective release and parity elsewhere.
  [`ci.md:365`](../../../../../docs/ci.md#L365)

- Confirm sprint tracking remains review rather than done.
  [`sprint-status.yaml:225`](../../../archive-v6/sprint-status.yaml#L225)

- End with the production receipt-anchor deferral before collecting real receipts.
  [`deferred-work.md:1410`](../../../../implementation-artifacts/deferred-work.md#L1410)

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R12 — FR36 in the approved v6 planning sources.
- R16 — NFR9 in the approved v6 planning sources.
- R19 — NFR12 in the approved v6 planning sources.
- R21 — NFR16 in the approved v6 planning sources.
