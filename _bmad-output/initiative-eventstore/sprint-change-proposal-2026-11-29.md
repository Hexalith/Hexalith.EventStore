---
title: 'Sprint Change Proposal: Retire Custom Phase 4 Seal Machinery in Favor of GitHub PR + Required CI + Maintainer Approval'
date: '2026-11-29'
project: 'eventstore'
trigger_story: '2.18 (2-18-bind-conditional-queries-to-the-returned-representation)'
status: 'approved'
approved_date: '2026-11-29'
scope_classification: 'Moderate'
author: 'Administrator (owner-directed course correction)'
---

# Sprint Change Proposal — Phase 4 Governance Simplification (2026-11-29)

## 1. Issue Summary

**Problem Statement:**
The Phase 4 Assurance Control defined by AD-11 / AD-12 and implemented under Epic 9 (Story 9.2) imposes negative ROI on a single-maintainer repository. Closing a single high-risk story currently requires writing hundreds of lines of story-specific Python completion adapter code, extending a 5,224-line JSON schema, running a ~13-minute Python fixture suite, posting four separate unedited JSON issue comments from the same maintainer (`github:jpiquot`), running two separate `workflow_dispatch` CI evaluations (`spec` and `tracker`), and waiting out a 24-hour post-push cooldown (`WINDOW_SECONDS = 86400`) bound to the entire repository `root_tree` — while the product code itself is already pushed live to `main`.

**Discovery Context:**
Discovered during `/bmad-build 2.18` on `2026-11-28`/`2026-11-29`:
- Story 2.18's actual product fix (`QueriesController.cs` and `EventReplayProjectionActor.cs`) is ~80 lines of C#.
- Its completion-guard tooling (`tools/phase_4_story_2_18.py`, `tools/tests/test_phase_4_story_2_18.py`, `tools/phase-4-transition.schema.json` additions, and workflow provisioning) totaled ~700+ lines, and most review findings on `f8e9662cb` were defects in the gate tooling itself rather than the product.
- Across the repository, custom Phase 4 transition/seal machinery has grown to **17,345 lines across 26 files** (`tools/*phase*4*`, `tools/tests/*phase*4*`, `.github/workflows/phase-4-*.yml`), including a 5,224-line schema and a ~13-minute `test_phase_4_transition.py` suite.
- Because `owner-role-registry.json` names a single human maintainer (`github:jpiquot`), four JSON comments add zero independent second-person review, and whole-`root_tree` hashing serializes the entire `main` branch because any unrelated commit resets the 24-hour clock.

**Precedent:**
On `2026-10-23`, the repository executed an analogous simplification (`spec-evidence-storage-simplification.md`), retiring committed evidence folders, Story 9.1's validator/workflow/schema, and Stories 3.22/3.23 in favor of **"proof = tests + CI recorded in the story/spec"**. This proposal completes that simplification for Phase 4 transition/approval governance.

---

## 2. Impact Analysis

### Epic Impact
- **Epic 9 (`Phase 4 Gate Decisions Are Machine-Enforced And Approved At A Declared Assurance Level`) — Retired / Superseded:**
  - **Story 9.1** (`done` by supersession `2026-10-23`): unchanged.
  - **Story 9.2** (`in-progress`): superseded by standard GitHub PR + required CI checks + maintainer PR approval; custom transition/seal/risk-matrix/story-completion tooling and workflows are retired.
  - **Stories 9.3 (`G-BASELINE`), 9.4 (`G-CLAUSE`), and 9.5 (`G-MVP-COVERAGE`)** (`backlog`): superseded/dropped — custom Python planning-manifest, clause-ledger, and MVP-coverage validators/workflows are replaced by normal BMAD planning reviews, story specs, and CI verification.
  - **Epic 9** closes as `done` (retired by supersession) once the cleanup executes.
- **Epics 2, 3, 4, 5, 6, 7, and 8 — Unblocked with zero product scope reduction:**
  - Every functional requirement (`FR1–FR37`) and non-functional requirement (`NFR1–NFR19`) stays 100% intact.
  - Open high-risk stories (`2.14`, `2.15`, `2.18`, `2.19`, `3.18–3.21`, `4.16`, `4.17`, `5.2`, `5.5–5.15`, `7.x`, `8.x`) no longer author per-story `phase_4_story_*.py` adapters, post 4-comment JSON seals, or wait 24 hours after pushes to `main`.
  - Release/deployment stories (`3.18–3.20`) retain immutable OCI digests, API compatibility checks (`tools/verify-release-api-compatibility.py`), and explicit maintainer sign-off via PR/release review without custom `phase-4-*.yml` seal workflows.

### Story Impact
- **Story 2.18 (`review`, commit `056c24dc2fd3d308a3d8d56eb41dee7881b223a7`):** Cancel the active 24-hour approval timer, close tracking issue `#410` as superseded, and close Story 2.18 to `done` once this simplification lands and CI on `056c24dc2` is verified green.
- **In-review / in-progress high-risk stories (`2.14`, `2.15`, `4.17`, `5.2`, `7.1`):** Unblocked to close via standard PR + green CI + maintainer approval + review.
- **New cleanup work:** One focused implementation spec (`spec-phase-4-governance-simplification.md`) in EventStore plus one workflow-removal PR in `Hexalith.CiCd`.

### Artifact Conflicts
- **PRD (`_bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md`):** Conflicts in `§0`, `§4` (`Owner Roles`, `Assurance Control`, `Guarded-transition consumption`), and `§11.4` (`G-HIGH-RISK`, `G-BASELINE`, `G-CLAUSE`, `G-MVP-COVERAGE`, `G-READINESS`, and approval rules). No conflict with FR1–FR37 or NFR1–NFR19.
- **Architecture (`_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md`):** Conflicts in `AD-11` (`Assurance level`), `AD-12` (`Gate validators` & `Evidence storage`), `AD-26` (`Ratification`), and the summary table (`Approval and assurance`). AD-12's technical persisted-state/real-Dapr verification rule remains unchanged.
- **Epics (`_bmad-output/initiative-eventstore/archive-v6/epics.md`) & Tracker (`_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml`):** Epic 9 reconciliation and status retirement.
- **UI/UX (`_bmad-output/initiative-eventstore/ux.md`, DESIGN, EXPERIENCE):** No conflicts (`N/A`).

### Technical & Tooling Impact
- **BMAD customization:** `_bmad/custom/bmad-build.toml` currently injects the mandatory `validate-phase-4-story-completion.py` persistent fact into every `/bmad-build` run; must be updated.
- **Retired tools & data (~17.3k lines):** `tools/phase_4_*.py`, `tools/validate-phase-4-*.py`, `tools/validate-story-5-3-nfr.py`, `tools/phase-4-transition.schema.json`, `tools/tests/*phase_4*`, `_bmad-output/implementation-artifacts/phase-4-gate-risk-matrix.json`, `_bmad-output/implementation-artifacts/owner-role-registry.json`.
- **Coupling points to decouple cleanly:** `tools/publication_authority.py`, `tools/profile_bridge_build.py`, `tools/tests/test_publication_authority.py`, `tools/tests/test_oq8_governing_design.py`, `tools/tests/test_profile_bridge_build.py`, and `tools/tests/check_production_profile_bridge.py`.
- **Retained technical validators (unchanged):** `tools/verify-release-api-compatibility.py`, `tools/validate-oq8-governing-design.py`, `tools/install-dapr-qualification-tools.py`, `tools/dapr_runtime_qualification.py`, `scripts/check-committed-files.sh`, and all .NET/Dapr/Pact test suites.
- **CI/CD workflows (`Hexalith.CiCd`-owned):** 8 `.github/workflows/phase-4-*.yml` files plus `phase_4` consumer jobs in `.github/workflows/oq8-governing-design.yml` and `.github/workflows/publication-authority.yml` (and any GitHub ruleset referencing `Phase 4 gate risk matrix fixtures`) must be removed via `Hexalith.CiCd` per repository CI/CD ownership policy.

---

## 3. Recommended Approach

**Selected Path:** **Option 1 — Direct Adjustment**

| Option | Viability | Effort | Risk | Assessment |
|---|---|---|---|---|
| **Option 1: Direct Adjustment** (Retire custom Phase 4 seal machinery; govern via GitHub PR + required CI + maintainer approval) | **Viable (Selected)** | Low (~1–2h) | Low | Preserves 100% of real technical CI checks, actually improves pre-merge protection on `main`, and removes ~17.3k lines of maintenance drag and 24h deadlocks. |
| **Option 2: Potential Rollback** | Not viable | High | High | Reverting Story 2.18 or earlier work would discard real product bug fixes. |
| **Option 3: PRD MVP Review** | Not viable | N/A | N/A | No product or MVP feature scope needs reduction; only internal governance ceremony changes. |

**Rationale & Trade-offs:**
- **Safety:** Shifting enforcement to **GitHub PR + required CI checks + maintainer PR approval** protects `main` *before* code merges (and automatically scales to independent second-reviewer approval via GitHub branch protection once ≥2 human maintainers exist), instead of delaying markdown/YAML status labels 24 hours *after* code is already on `main`.
- **Maintainability:** Eliminates per-story Python adapters, a 5,224-line schema, and ~13-minute transition fixture runs across all remaining Epics 2–8.
- **Residual Risk Accepted:** While the repository has a single maintainer (`github:jpiquot`), approvals remain single-maintainer PR approvals without a 24-hour post-push delay; automated CI checks (`ci.yml`, `integration.yml`, `oq8-governing-design.yml`, release compatibility checks) remain the mechanical enforcement layer.

---

## 4. Detailed Change Proposals

### 4.1 PRD (`_bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md`)

#### `§4` — `Owner Roles`, `Assurance Control`, & `Guarded-transition consumption`
- **OLD:** `Assurance Control` mandates sealed CI validation from Story 9.2's dedicated `phase-4-*.yml` workflows, unedited JSON issue-comment approvals created ≥24 hours after the latest subject-changing push to `main`, downstream assurance labels, and `validate-phase-4-transition.py evaluate`/`consume` with per-story Python adapters on every high-risk NFR `done` claim.
- **NEW:** Replace with **Owner Approval & CI Gate Control (supersedes 2026-09-26 / 2026-11-15 Assurance Control):** High-risk changes, story completion, releases, and readiness decisions are governed by **standard GitHub pull requests, required green CI checks on the exact commit SHA, and explicit maintainer PR approval/merge** (enforcing independent peer review via GitHub branch protection once ≥2 human maintainers exist). Custom `phase-4-*.yml` seal workflows, per-story Python completion adapters, JSON issue-comment approvals, whole-tree subject hashing, and the 24-hour cooldown are retired. Story specs continue to record exact verification commands, pass/fail counts, commit SHA, and CI run links.
- **Justification:** Removes negative-ROI ceremony while keeping 100% of FR/NFR technical verification intact.

#### `§0` & `§11.4` — `Phase 4 MVP Exit Decision Contract`
- **OLD:** `§0` binds corrective work to AD-12/§11.4 sealed evaluators; `§11.4` enforces 17 machine-gate rows including `G-HIGH-RISK`, `G-BASELINE`, `G-CLAUSE`, `G-MVP-COVERAGE`, and `G-READINESS` with per-row CI seals.
- **NEW:** `§0` authorizes scoped corrective work via normal PRs/specs + required CI + maintainer review. `§11.4` retires the custom Phase 4 machine-gate rows **`G-HIGH-RISK`**, **`G-BASELINE`**, **`G-CLAUSE`**, **`G-MVP-COVERAGE`**, and **`G-READINESS`** (and their custom Python manifest/transition validators) while retaining all technical product gates (`G-OQ8`, `G-TENANT`, `G-STATUS-ID`, `G-APPEND`, `G-NFR8`, `G-COMPAT`, `G-AUTH-HOSTS`, `G-RUNTIME-PARITY`, `G-NFR18`, `G5`) as concrete technical tests, CI checks, and release verifiers reviewed via standard GitHub PRs and release workflows.
- **Justification:** Keeps all real product quality and safety gates while removing self-referential governance gates.

### 4.2 Architecture (`_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md`)

#### `AD-11` — `Assurance level` (line 236)
- **OLD:** Requires `owner-role-registry.json`, AD-12 sealed runs, 24-hour post-push window from latest subject-changing push to `main`, numeric-ID JSON issue comments, and propagated assurance labels across `READY`, `release-available`, `production-promoted`, and consumer removal.
- **NEW:** Governed by standard **GitHub pull requests, required green CI checks on the exact commit SHA, and explicit maintainer PR approval/merge** (peer review via GitHub once ≥2 maintainers exist). Retire `owner-role-registry.json`, the 24-hour cooldown, JSON issue-comment approvals, whole-tree subject hashing, and custom AD-12 transition seals. Retain immutable OCI digests, API compatibility verification (`tools/verify-release-api-compatibility.py`), and explicit release/deployment review.
- **Justification:** Aligns architecture governance with standard GitHub PR/CI controls.

#### `AD-12` — `Gate validators` & `Evidence storage` (lines 244–246)
- **OLD:** Requires Story 9.2 dedicated `phase-4-*.yml` seal workflows, offline risk-matrix validator, `evaluate`/`consume` seals, and pinned-commit predecessor re-execution.
- **NEW:** Retain AD-12's core technical rule unchanged (persisted-state / real-Dapr / real-process verification; mocks never substitute for data-loss, isolation, or delivery proof). Extend the `2026-10-23` Evidence Storage simplification to retire dedicated `phase-4-*.yml` seal workflows, `tools/phase_4_*.py` / `tools/validate-phase-4-*.py`, `tools/phase-4-transition.schema.json`, and `phase-4-gate-risk-matrix.json`. Verification runs in standard repository CI workflows and is recorded in the owning PR / story spec `Verification` section; `scripts/check-committed-files.sh` remains the committed-file hygiene guard.
- **Justification:** Preserves real technical verification while eliminating 17.3k lines of custom seal machinery.

#### `AD-26` (`Ratification`, line 374) & Decision Summary Table (`Approval and assurance`, line 454)
- **OLD:** Binds AD-26 ratification to the AD-11 24-hour main-push window, custom line-range subject digest, and consuming transition seal; summary table cites sealed AD-11/12 transitions and 24-hour interval.
- **NEW:** AD-26 ratification updates `AD-26` from `[ASSUMPTION]` to `[ADOPTED]` via a GitHub PR carrying passing qualification CI evidence and explicit maintainer approval/merge. Summary table row updates to: `Standard GitHub PR + required green CI checks on the exact commit SHA + explicit maintainer PR approval/merge (peer review once ≥2 maintainers exist).`
- **Justification:** Keeps AD-26 ratification clear, auditable, and free of custom seal deadlocks.

### 4.3 Epics & Sprint Status (`_bmad-output/initiative-eventstore/archive-v6/epics.md` & `_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml`)

#### `epics.md` — Epic 9 (`Stories 9.2–9.5`) & Open Epics 2–8
- **OLD:** Story 9.2 (`in-progress`) owns Phase 4 risk-matrix, Assurance Control, guarded transitions, per-story completion adapters, and 6+ dispatch workflows; Stories 9.3–9.5 (`backlog`) own custom Python `G-BASELINE`, `G-CLAUSE`, and `G-MVP-COVERAGE` manifests/validators.
- **NEW:** Add dated `Current reconciliation (2026-11-29)` retiring **Stories 9.2–9.5** and **Epic 9** by supersession (`sprint-change-proposal-2026-11-29.md`), mirroring the `2026-10-23` retirement of Story 9.1. Open stories across Epics 2–8 retain 100% of product/runtime/test ACs and drop custom per-story completion adapter and 24-hour seal prerequisites.
- **Justification:** Prevents backlog bloat and unblocks all remaining product stories immediately.

#### `sprint-status.yaml`
- **OLD:** `epic-9: in-progress`, `9-2-...: in-progress`, `9-3..9-5: backlog`, `2-18-...: review`.
- **NEW (applied upon approval + cleanup):** Close `9-2` through `9-5` and `epic-9` as `done` with explicit supersession comments (matching `3-22`, `3-23`, and `9-1`), and unblock `2-18` to close `done` once the cleanup lands and CI on `056c24dc2` is verified green.
- **Justification:** Preserves `sprint-status.yaml` schema compatibility and historical clarity.

### 4.4 Tooling, BMAD Customization & CiCd Handoff

1. **`_bmad/custom/bmad-build.toml`:** Remove the mandatory `validate-phase-4-story-completion.py` persistent fact; replace with concise PR + CI + maintainer review closure guidance.
2. **Retire custom Phase 4 tooling in EventStore (`spec-phase-4-governance-simplification.md`):**
   - Delete `tools/phase_4_*.py`, `tools/validate-phase-4-*.py`, `tools/validate-story-5-3-nfr.py`, `tools/phase-4-transition.schema.json`, `tools/tests/*phase_4*`, `_bmad-output/implementation-artifacts/phase-4-gate-risk-matrix.json`, and `_bmad-output/implementation-artifacts/owner-role-registry.json`.
   - Decouple `tools/publication_authority.py`, `tools/profile_bridge_build.py`, `tools/tests/test_publication_authority.py`, `tools/tests/test_oq8_governing_design.py`, `tools/tests/test_profile_bridge_build.py`, and `tools/tests/check_production_profile_bridge.py` from `phase_4` imports so all retained technical tests pass cleanly.
   - Preserve untouched: `tools/verify-release-api-compatibility.py`, `tools/validate-oq8-governing-design.py`, `tools/install-dapr-qualification-tools.py`, `tools/dapr_runtime_qualification.py`, `scripts/check-committed-files.sh`, and all .NET/Dapr/Pact suites.
3. **`Hexalith.CiCd` workflow removal (owned repository):** Open a `Hexalith.CiCd` PR to remove the 8 `.github/workflows/phase-4-*.yml` workflows, strip `validate-phase-4-gate-decision.py` / `phase-4` seal job steps from `.github/workflows/oq8-governing-design.yml` and `.github/workflows/publication-authority.yml` (keeping the real OQ8 validator & fixture jobs), and remove `Phase 4 gate risk matrix fixtures` from GitHub `main` branch-protection rulesets if active.
4. **Story 2.18 cleanup:** Cancel the active 24-hour timer (`task-175`), close approval issue `#410` as superseded, and close Story 2.18 (`spec` + `sprint-status.yaml`) once CI on `056c24dc2` is verified green and `_bmad/custom/bmad-build.toml` is updated.

---

## 5. Implementation Handoff

- **Change Scope Classification:** **Moderate** (updates PRD, Architecture, Epics, Sprint Status, BMAD customization, removes ~17.3k lines of custom tooling/tests with 6 coupled Python files to cleanly decouple, and coordinates workflow removal in `Hexalith.CiCd`).
- **Handoff Recipients & Responsibilities:**
  1. **Product Owner / Architect (`Administrator` + BMAD planning update):** Approve this proposal; apply the documented edits to `prd.md`, `architecture.md`, `epics.md`, and `sprint-status.yaml`.
  2. **Developer Agent (EventStore cleanup spec `spec-phase-4-governance-simplification.md`):** Update `_bmad/custom/bmad-build.toml`, retire the Phase 4 scripts/schema/tests/data, decouple the 6 referencing Python files, run all retained Python + .NET tests to verify zero breakage, cancel the Story 2.18 timer, close `#410`, and finalize Story 2.18 once CI is green.
  3. **CI/CD Maintainer (`Hexalith.CiCd`):** Deliver workflow cleanup removing `.github/workflows/phase-4-*.yml`, decoupling `oq8-governing-design.yml` / `publication-authority.yml` from `phase_4` seal jobs, and cleaning up any `Phase 4 gate risk matrix fixtures` ruleset entry on GitHub.
- **Success Criteria:**
  - `prd.md`, `architecture.md`, `epics.md`, `sprint-status.yaml`, and `_bmad/custom/bmad-build.toml` consistently specify GitHub PR + required CI + maintainer approval with Epic 9 retired.
  - All retired `tools/*phase*4*` files are removed, coupled tools (`validate-oq8-governing-design.py`, `publication_authority.py`, `profile_bridge_build.py`) pass their full test suites, and `dotnet build Hexalith.EventStore.slnx -c Release -warnaserror` + `scripts/check-committed-files.sh` pass.
  - `Hexalith.CiCd` removes the 8 `phase-4-*.yml` workflows cleanly.
  - Story 2.18 closes `done` without waiting on a 24-hour JSON issue-comment seal.
