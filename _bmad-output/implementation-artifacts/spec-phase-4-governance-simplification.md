---
title: 'Phase 4 Governance Simplification: Retire Custom Seal Machinery'
type: 'chore'
created: '2026-11-29'
status: 'done'
baseline_commit: 'b5e4215fc23abdfcc0eecdf249f76b9f34e42456'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/planning-artifacts/sprint-change-proposal-2026-11-29.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Custom Phase 4 seal machinery (30 files, ~17.2k lines) requires per-story Python completion adapters, a 5,227-line schema, 4 single-maintainer JSON issue comments, and a whole-tree 24-hour cooldown after code is on `main`, blocking stories like Story 2.18 with negative ROI.

**Approach:** Execute approved [sprint-change-proposal-2026-11-29.md](../planning-artifacts/sprint-change-proposal-2026-11-29.md) in `Hexalith.EventStore`: update PRD, Architecture, Epics, and `_bmad/custom/bmad-build.toml` to use GitHub PR + required CI + maintainer approval, delete the 30 retired files, decouple 6 referencing Python files, and unblock Story 2.18.

**Decision (owner, 2026-11-29 — Story 2.18 CI verification):** Option A — check `b5e4215fc23abdfcc0eecdf249f76b9f34e42456` **CI** (`46241850106`) and **Integration Tests** (`46241849736`) (descendant of `056c24dc2` with zero edits to 2.18 files). If both complete green, close `#410` as superseded, record those CI run URLs (noting `056c24dc2` runs were cancelled by concurrency), and mark Story 2.18 `done` in its spec and `sprint-status.yaml`; otherwise leave `#410` open and Story 2.18 at `review` and report the run URL/failure.

## Boundaries & Constraints

**Always:**
- Preserve FR1–FR37, NFR1–NFR19, Epics 2–8 product/runtime ACs, and AD-12's persisted-state/real-Dapr verification rule.
- Keep untouched: `tools/verify-release-api-compatibility.py`, `tools/validate-oq8-governing-design.py`, `tools/install-dapr-qualification-tools.py`, `tools/dapr_runtime_qualification.py`, `scripts/check-committed-files.sh`, all `.NET`/Dapr/Pact suites, existing `sprint-status.yaml` Epic 9 edits, `sprint-change-proposal-2026-11-29.md`, and uncommitted `references/Hexalith.CiCd` submodule state.
- Keep `.editorconfig`/`.gitattributes` LF endings and all OQ8 byte-contract rules intact.

**Never:**
- Edit `.github/workflows/` (`Hexalith.CiCd` owns workflow cleanup, including removing `phase-4-*.yml`, `assured-decision` in `oq8-governing-design.yml`, and `test_phase_4_transition.py` in `publication-authority.yml`).
- Change `src/` product behavior or weaken retained technical validators.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|
| OQ8 workflow contract | `oq8-governing-design.yml` pre- or post-CiCd cleanup | Strictly validates `name`, `push`/`pull_request`, `permissions`, `env`, `fixtures`, `live-evaluation`, checkout pins, `LIVE_SCRIPT`; accepts optional `workflow_dispatch` inputs and transitional `assured-decision` job | Rejects mutations to core OQ8 jobs/pins/permissions |
| `profile_bridge_build.py` | Subprocess call without `phase_4_transition` | Uses local subreaper `bounded_process()` raising local `Refusal` | 1 MiB output cap; reaps descendants on timeout/error |
| `publication_authority.py` | Validation/handoff without `owner-role-registry.json` on disk | Uses local `WINDOW_SECONDS`, `subject_digest`, `changed_push`, `moment`; raises `publication_authority.Refusal`; bridge checker skips reading deleted `P.REGISTRY` | Preserves exact error codes (`PROFILE_MISSING`, `BUILD_INPUT_PROOF`, `RELEASE_EVIDENCE_CODEC_UNAVAILABLE`, etc.) |

</frozen-after-approval>

## Code Map

- `_bmad-output/planning-artifacts/prd.md:115,120-126,229-231,725-759` (and stray refs `L147,151,196,427,494,536,568,588,591,701-706,772-815`) -- Update `§0`, `§4`, `§11.4` (retire `G-HIGH-RISK`, `G-BASELINE`, `G-CLAUSE`, `G-MVP-COVERAGE`, `G-READINESS`); keep FR1–FR37, NFR1–NFR19, and technical gates.
- `_bmad-output/planning-artifacts/architecture.md:232,236,244-246,322,374-376,454,580-613` -- Update `AD-11`, `AD-12` (preserve persisted-state/real-Dapr rule), `AD-26`, summary table, and production gates table.
- `_bmad-output/planning-artifacts/epics.md:27,451-457,7992-8236` -- Add `2026-11-29` supersession callout, update Epic 9 summary, and append `**Current reconciliation (2026-11-29):**` footers to Stories 9.2–9.5 (preserving Epics 2–8 ACs).
- `_bmad/custom/bmad-build.toml:1-21` -- Replace `validate-phase-4-story-completion.py` fact with PR + CI + maintainer approval guidance.
- Delete 30 files: `tools/phase_4_*.py` (9), `tools/validate-phase-4-*.py` (4), `tools/validate-story-5-3-nfr.py` (1), `tools/phase-4-transition.schema.json` (1), `tools/tests/*phase_4*` (13), `_bmad-output/implementation-artifacts/{phase-4-gate-risk-matrix,owner-role-registry}.json` (2).
- `tools/profile_bridge_build.py:718,793-796` -- Inline `bounded_process()` from `phase_4_transition.py:782-871` raising local `Refusal`; drop `phase_4_transition` import.
- `tools/publication_authority.py:28,308,334,342,405-419` -- Inline `WINDOW_SECONDS`, `subject_digest()`, `changed_push()`; use local `moment()` and propagate `publication_authority.Refusal`; drop `phase_4_transition` imports.
- `tools/tests/test_profile_bridge_build.py:16,38,294-486` -- Patch `B.bounded_process`; use `B.Refusal`.
- `tools/tests/test_publication_authority.py:239,388,439-547` -- Drop `phase_4_transition` imports; patch `P.B.bounded_process`; assert `P.Refusal`.
- `tools/tests/check_production_profile_bridge.py:74-515` -- Use `P.B.bounded_process`, `P.B.Refusal`, `P.Refusal`; remove `P.REGISTRY` from L305 read.
- `tools/tests/test_oq8_governing_design.py:74-123,346-359` -- Drop `DISPATCH_INPUTS`/`ASSURED_JOB`; allow optional dispatch/transitional `assured-decision` job while strictly enforcing core OQ8 invariants.
- `.editorconfig:32-37,50-54`, `.gitattributes:24-26,30-32`, `docs/architecture/oq8/README.md:38,44-198` -- Remove deleted-file pins and obsolete Phase 4 manual decision section; keep OQ8 rules/binding block.
- `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md` & `sprint-status.yaml:111` -- If `b5e4215fc` CI + Integration Tests are green, close `#410` as superseded, record run links, and mark Story 2.18 `done`.

## Tasks & Acceptance

**Execution:**
- [x] `_bmad-output/planning-artifacts/{prd.md,architecture.md,epics.md}` -- Apply approved 2026-11-29 governance updates and Epic 9 supersession -- aligns planning artifacts with PR + CI + maintainer approval.
- [x] `_bmad/custom/bmad-build.toml` -- Replace completion-script fact with PR + CI + maintainer approval guidance -- unblocks `/bmad-build`.
- [x] Delete the 30 retired Phase 4 files listed in Code Map -- removes ~17.2k lines of custom seal machinery.
- [x] Decouple the 6 Python files in `tools/` and `tools/tests/` -- preserves all retained technical checks with zero broken imports.
- [x] `.editorconfig`, `.gitattributes`, `docs/architecture/oq8/README.md` -- Clean deleted-file pins and manual Phase 4 section while preserving OQ8 contracts.
- [x] Story 2.18 & `#410` -- Verify `b5e4215fc` CI + Integration Tests; if green, close `#410` as superseded and mark Story 2.18 `done` in spec + `sprint-status.yaml` (else leave open/`review`).

**Acceptance Criteria:**
- Given updated planning docs and `bmad-build.toml`, then custom seals (`G-HIGH-RISK`, `G-BASELINE`, `G-CLAUSE`, `G-MVP-COVERAGE`, `G-READINESS`) and Stories 9.2–9.5 are retired by supersession while FR1–FR37, NFR1–NFR19, AD-12 real-Dapr rules, and Epics 2–8 ACs remain intact.
- Given the 30 deletions and 6 decoupled Python files, when all retained `tools/tests/` suites, `validate-oq8-governing-design.py`, `check-committed-files.sh`, and Release `dotnet build` run, then all exit 0 with zero warnings/errors.
- Given `git status`/`git diff`, then `.github/workflows/` is untouched and `references/Hexalith.CiCd` retains its pre-existing state.

## Implementation Notes

- Inlined `bounded_process()` (with Linux subreaper descendant cleanup and 1 MiB output cap) into `tools/profile_bridge_build.py` raising local `Refusal`, and inlined `WINDOW_SECONDS`, `subject_digest()`, and `changed_push()` into `tools/publication_authority.py` using local `moment()` and propagating `publication_authority.Refusal`.
- Updated `tools/tests/test_oq8_governing_design.py` to accept both pre-CiCd (optional `workflow_dispatch.inputs` + transitional `assured-decision` job) and post-CiCd OQ8 workflows while strictly enforcing `name`, `push`/`pull_request`, `permissions`, `env`, `fixtures`, `live-evaluation`, checkout pins, and `LIVE_SCRIPT`.
- Verified Story 2.18 CI on `b5e4215fc23abdfcc0eecdf249f76b9f34e42456`: **CI** run `46241850106` (`https://github.com/Hexalith/Hexalith.EventStore/actions/runs/46241850106`) completed with `failure` in `ci / build-and-test` (`https://github.com/Hexalith/Hexalith.EventStore/actions/runs/46241850106/job/141280201657`: 2 failures in `Hexalith.EventStore.Server.Tests` — `SecretsProtectionTests.TrackedReusableContent_DoesNotContainUsableSecrets` and `TerminalRefusalOrdinaryHttpTests.ScopedServicesAreIsolatedAcrossConcurrentRequestsAndDisposedByTheirRequestScopes`), while **Integration Tests** run `46241849736` (`https://github.com/Hexalith/Hexalith.EventStore/actions/runs/46241849736`) completed with `success`. Per Owner Decision Option A, `#410` remains open and Story 2.18 remains at `review` / `in-review`.
- Post-review patches hardened `tools/profile_bridge_build.py` (`bounded_process` fd-based `fstat` 1 MiB cap), `tools/publication_authority.py` (`api_moment` restoring `API_INVALID`/exit 1, `isinstance(record, dict)`, and `scoped.subject is not None` guards), `tools/tests/test_publication_authority.py` (29/29 tests), `tools/tests/test_profile_bridge_build.py` (25/25 tests including `_execute` `PROOF_UNAVAILABLE` assertion, atomic PID file, streaming cap, unlinked-file bypass, env-token stripping, and `prctl` restoration), `tools/tests/test_oq8_governing_design.py` (111/111 tests including transitional `assured-decision` symmetry/guard checks and non-`[a-z-]` job rejection), and planning-doc frontmatter/`AD-25`/`seal: null` consistency.

## Spec Change Log

## Review Triage Log

| ID | Layer | Location | Verdict | Route | Evidence |
|---|---|---|---|---|---|
| BH-1 | blind-hunter | `.github/workflows/` | medium | defer | `.github/workflows/` still invokes deleted `phase_4` scripts/tests until `Hexalith.CiCd` removes them; `.github/workflows/` is owned by `Hexalith.CiCd` and explicitly excluded by frozen boundaries. |
| BH-2 | blind-hunter | `tools/tests/test_oq8_governing_design.py:301-317` | medium | patch | `assert_workflow_contract` skips arbitrary 6-space `inputs:` lines and pops `assured-decision` without validating its `if:` guard/permissions/checkout pins or symmetry with `inputs:`. |
| BH-3 | blind-hunter | `tools/publication_authority.py:28,207,379` & `docs/architecture/publication-authority-v1.md` | medium | defer | `REGISTRY` still references deleted `owner-role-registry.json` and `publication-authority-v1.md` retains Story 3.19 wording; CLI `live()`/`structural` never read `REGISTRY`, and frozen Matrix Row 3 scopes this change to decoupling only (Story 3.19 owns updating the contract). |
| BH-4 | blind-hunter | `tools/publication_authority.py:322,392` | medium | patch | Replacing `phase_4_transition.timestamp()` (`API_INVALID`, exit 1) with `moment()` (`SCHEMA_INVALID`, exit 2) regressed error and exit codes on malformed GitHub API timestamps. |
| BH-5 | blind-hunter | `tools/tests/test_publication_authority.py` | medium | patch | Deleting `test_phase_4_transition.py` left newly inlined `changed_push()` and multi-file `subject_digest()` without negative `HISTORY_UNAVAILABLE`/timestamp/ordering unit tests. |
| BH-6 | blind-hunter | `tools/tests/test_profile_bridge_build.py:532-546` | medium | patch | `timeout_seconds=0.5` races with two nested Python startups and non-atomic `grandchild.pid` write; test also lacks mid-loop streaming cap, env-token stripping, and `prctl` restoration assertions. |
| BH-7 | blind-hunter | `references/Hexalith.CiCd` | false | reject | Refuted: `git show --stat 52bec86d3` confirms the owner committed the `references/Hexalith.CiCd` update before `/bmad-build` ran; `git diff HEAD -- references/Hexalith.CiCd` is empty. |
| BH-8 | blind-hunter | `spec-phase-4-governance-simplification.md` & `tools/tests/test_release_api_compatibility.py:235` | low | defer | Story 2.18 Option A is settled (`46241850106` CI failed; `46241849736` Integration Tests now `success`, so `#410` stays open and 2.18 stays `review`); the 1 failing test in untouched `test_release_api_compatibility.py` is a pre-existing local NuGet cache miss for `microsoft.netcore.app.ref` `10.0.15`. Spec-edit portion rejected per review rules. |
| BH-9 | blind-hunter | `_bmad-output/planning-artifacts/architecture.md:232,598` | low | patch | `tools/publication_authority.py:561-562,584` still emits `"seal": null` in JSON output; direct 2-line wording fix keeps `architecture.md` factually aligned with the existing evaluator. |
| BH-10 | blind-hunter | `_bmad-output/planning-artifacts/sprint-change-proposal-2026-11-29.md` | low | reject | Out of scope by frozen boundaries (`Keep untouched: ... sprint-change-proposal-2026-11-29.md`, already approved and committed in `52bec86d3`). |
| BH-11 | blind-hunter | `_bmad-output/planning-artifacts/{prd,architecture,epics}.md` | medium | patch | Verified stale `updated: 2026-11-26`, `prd.md:11` `implementation_readiness_next_action`, `architecture.md:355,364` (AD-25 still saying `G-BASELINE`/`G-HIGH-RISK` remain open), and missing `sprint-change-proposal-2026-11-29.md` frontmatter entries / `epics.md:40` Story 9.3 note (`sprint-status.yaml` and Epics 2–8 ACs stay untouched per frozen boundaries). |
| BH-12 | blind-hunter | `_bmad-output/planning-artifacts/implementation-readiness.md` & `spec-2-18` | low | defer | `spec-2-18` intentionally left untouched under Option A while CI is red; historical `implementation-readiness.md` supersession note is a minor follow-up outside proposal scope. |
| VG-1 | verification-gap | `tools/publication_authority.py:307-336` & `tools/tests/test_publication_authority.py` | medium | patch | Pre-verified regression gap: inlined `changed_push()` rejection branches (`HISTORY_UNAVAILABLE`, malformed timestamps), `"0" * 40` root termination, and multi-file `subject_digest()` sorting lack unit test coverage. |
| VG-2 | verification-gap | `tools/tests/test_profile_bridge_build.py:440-444` | medium | patch | Pre-verified broken-verification gap: `assertRaises(B.Refusal)` no longer proves `_execute()` normalizes `PROFILE_BRIDGE_UNAVAILABLE` into `B.PROOF_UNAVAILABLE` now that `bounded_process()` raises `B.Refusal`. |
| VG-3 | verification-gap | `.github/workflows/publication-authority.yml:28-29` | medium | defer | Pre-verified broken-verification gap in CI: step `L29` exits `5` (`NO TESTS RAN`) before `check_production_profile_bridge.py` runs; `.github/workflows/` is owned by `Hexalith.CiCd` and forbidden to edit here. |
| VG-Other-1 | verification-gap | `tools/publication_authority.py:28,207,379` | medium | defer | Same root cause as BH-3: `REGISTRY` still references deleted `owner-role-registry.json` for Story 3.19's unmounted `authenticate_records()`; CLI `live()`/`structural` unaffected and decoupling scope is fixed by Matrix Row 3. |
| ECH-1 | edge-case-hunter | `tools/profile_bridge_build.py:745-791` | low | reject | PID wrap-around within 20ms on Linux (`pid_max=4194304`) is unlikely in everyday use; pre-existing verbatim code from `phase_4_transition.py`, and fixing requires extra cleanup state/branches. |
| ECH-2 | edge-case-hunter | `tools/profile_bridge_build.py:781-790` | low | reject | `bounded_process` runs non-setuid `sys.executable`; PID recycling within 20ms is unlikely in everyday use; pre-existing verbatim code and fix adds exception-swallowing guard. |
| ECH-3 | edge-case-hunter | `tools/profile_bridge_build.py:770-808` | medium | patch | Verified: checking `output.stat().st_size` by path lets a child running in `cwd=scratch` unlink/replace `filename` and bypass the 1 MiB output cap; switch to `"w+b"` + `os.fstat(stream.fileno()).st_size` and fd read. |
| ECH-4 | edge-case-hunter | `tools/profile_bridge_build.py:764-766` | low | reject | Unlikely in everyday use (`scratch` is freshly created by `TemporaryDirectory` and `argv[0]` is `sys.executable`; CLI `main()` already catches `OSError`); pre-existing verbatim code and fix adds wrapper complexity. |
| ECH-5 | edge-case-hunter | `tools/publication_authority.py:318-321` | low | patch | Verified: a non-dict activity page element raises `AttributeError` on `record.get()`; trivial inline `isinstance(record, dict) and` addition inside existing `require(...)`. |
| ECH-6 | edge-case-hunter | `tools/publication_authority.py:322,392` | medium | patch | Same root cause as BH-4: `moment()` raises `SCHEMA_INVALID` (exit 2) instead of `API_INVALID` (exit 1) on invalid API timestamps. |
| ECH-7 | edge-case-hunter | `tools/publication_authority.py:368-369` | medium | patch | Verified: when `lifecycle_subject_at` returns `None` at `head`, `scoped.subject` is `None`, so `control.subject_at(after) == control.subject` matches `None == None`; add 1-line `require(scoped.subject is not None, "HISTORY_UNAVAILABLE", 1)`. |
| ECH-8 | edge-case-hunter | `tools/tests/test_oq8_governing_design.py:301-317` | medium | patch | Same root cause as BH-2: permissive `assured-decision` skip and `r"(?m)^  ([a-z-]+):\n"` regex allow altered transitional job permissions/guards or non-`[a-z-]` job names. |
| ECH-9 | edge-case-hunter | `tools/tests/test_profile_bridge_build.py:532-546` | medium | patch | Same root cause as BH-6: `timeout_seconds=0.5` races with nested Python startup and `grandchild.pid` write. |
| ECH-10 | edge-case-hunter | `_bmad-output/implementation-artifacts/owner-role-registry.json` | medium | defer | Same root cause as BH-3 / VG-Other-1: Story 3.19 owns removing `REGISTRY` from `publication_authority.py` and `publication-authority-v1.md`. |
| ECH-11 | edge-case-hunter | `tools/tests/test_phase_4_transition.py` | medium | defer | Same root cause as BH-1 / VG-3: `.github/workflows/` cleanup is owned by `Hexalith.CiCd`. |
| ECH-12 | edge-case-hunter | `tools/tests/test_phase_4_transition.py:changed_push` | medium | patch | Same root cause as BH-5 / VG-1: add negative `changed_push()` unit tests to `test_publication_authority.py`. |
| ECH-13 | edge-case-hunter | `tools/tests/test_release_api_compatibility.py:235` | low | defer | Same root cause as BH-8: pre-existing local offline NuGet cache dependency (`microsoft.netcore.app.ref` `10.0.15`) in untouched `test_release_api_compatibility.py`. |
| ECH-14 | edge-case-hunter | `tools/publication_authority.py:28-392` | medium | patch | Compound finding: `moment()` `API_INVALID`(1) regression routes to `patch` (with BH-4/ECH-6); deleted `REGISTRY` Story 3.19 update routes to `defer` (with BH-3/VG-Other-1/ECH-10). |

## Verification

**Commands:**
- `python3 -B -m unittest discover -s tools/tests -p 'test_*.py'` -- Full discovery ran 650 tests pre-patch (648 passed, 1 existing skip, 1 pre-existing local NuGet cache miss in untouched `test_release_api_compatibility.RealApiCompatTests.test_actual_compatible_removed_member_and_named_argument_controls`: missing offline `microsoft.netcore.app.ref` `10.0.15`, deferred). Post-patch all decoupled suites passed 100%: `test_profile_bridge_build.py` (25/25), `test_publication_authority.py` (29/29), `test_oq8_governing_design.py` (111/111).
- `python3 -B tools/tests/check_production_profile_bridge.py` -- PASS (exit 0, both v1 and v2 profiles + all stopped-csc/handoff/missing-pack checks)
- `python3 -B tools/validate-oq8-governing-design.py` -- PASS (exit 0, verified `1a55b0302e91233e12db91e6e245f0a22d6bf13fcf6cdf5ee0cbe5759f08dcd8`)
- `bash scripts/check-committed-files.sh` -- PASS (exit 0, 10,945 tracked files checked)
- `dotnet build Hexalith.EventStore.slnx -c Release -warnaserror` -- PASS (exit 0, 0 warnings, 0 errors)
- `git diff -- .github/workflows/` -- empty (exit 0)
