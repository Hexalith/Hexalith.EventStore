---
title: 'Phase 4 Governance Simplification: Retire Custom Seal Machinery'
type: 'chore'
created: '2026-11-29'
status: 'ready-for-dev'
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
- [ ] `_bmad-output/planning-artifacts/{prd.md,architecture.md,epics.md}` -- Apply approved 2026-11-29 governance updates and Epic 9 supersession -- aligns planning artifacts with PR + CI + maintainer approval.
- [ ] `_bmad/custom/bmad-build.toml` -- Replace completion-script fact with PR + CI + maintainer approval guidance -- unblocks `/bmad-build`.
- [ ] Delete the 30 retired Phase 4 files listed in Code Map -- removes ~17.2k lines of custom seal machinery.
- [ ] Decouple the 6 Python files in `tools/` and `tools/tests/` -- preserves all retained technical checks with zero broken imports.
- [ ] `.editorconfig`, `.gitattributes`, `docs/architecture/oq8/README.md` -- Clean deleted-file pins and manual Phase 4 section while preserving OQ8 contracts.
- [ ] Story 2.18 & `#410` -- Verify `b5e4215fc` CI + Integration Tests; if green, close `#410` as superseded and mark Story 2.18 `done` in spec + `sprint-status.yaml` (else leave open/`review`).

**Acceptance Criteria:**
- Given updated planning docs and `bmad-build.toml`, then custom seals (`G-HIGH-RISK`, `G-BASELINE`, `G-CLAUSE`, `G-MVP-COVERAGE`, `G-READINESS`) and Stories 9.2–9.5 are retired by supersession while FR1–FR37, NFR1–NFR19, AD-12 real-Dapr rules, and Epics 2–8 ACs remain intact.
- Given the 30 deletions and 6 decoupled Python files, when all retained `tools/tests/` suites, `validate-oq8-governing-design.py`, `check-committed-files.sh`, and Release `dotnet build` run, then all exit 0 with zero warnings/errors.
- Given `git status`/`git diff`, then `.github/workflows/` is untouched and `references/Hexalith.CiCd` retains its pre-existing state.

## Implementation Notes

## Spec Change Log

## Review Triage Log

## Verification

**Commands:**
- `python3 -B -m unittest discover -s tools/tests -p 'test_*.py'` -- expected: all pass
- `python3 -B tools/tests/check_production_profile_bridge.py` -- expected: exit 0
- `python3 -B tools/validate-oq8-governing-design.py` -- expected: exit 0
- `bash scripts/check-committed-files.sh` -- expected: exit 0
- `dotnet build Hexalith.EventStore.slnx -c Release -warnaserror` -- expected: 0 warnings, 0 errors
- `git diff -- .github/workflows/` -- expected: empty
