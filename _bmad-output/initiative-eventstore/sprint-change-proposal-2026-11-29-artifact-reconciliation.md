---
title: 'Sprint Change Proposal: Post-2026-11-29 Planning Artifact and Sprint Tracker Reconciliation'
date: '2026-11-29'
project: 'eventstore'
trigger: 'Implementation Readiness Assessment (2026-11-29) — Concern #3: Cross-Artifact Staleness and Spec-vs-Tracker Drift Post-2026-11-29'
status: 'approved'
approved_date: '2026-11-29'
scope_classification: 'Minor'
author: 'Administrator (with BMAD Correct Course workflow)'
supersedes: []
related_proposals:
  - _bmad-output/initiative-eventstore/sprint-change-proposal-2026-11-29.md
  - _bmad-output/initiative-eventstore/implementation-readiness.md
---

# Sprint Change Proposal — Post-2026-11-29 Artifact & Tracker Reconciliation

## 1. Issue Summary

**Problem Statement:**
Following the approved `2026-11-29` Phase 4 governance simplification (`sprint-change-proposal-2026-11-29.md`) and the `2026-11-29` implementation readiness assessment (`implementation-readiness.md`, verdict `CONCERNS`), several planning and tracking artifacts retain stale pre-simplification metadata, references to retired Story `9.3` / `OR8` / `G-BASELINE`, a heading mismatch in Epic 6, and three spec-vs-tracker discrepancies in `sprint-status.yaml`.

**Discovery Context:**
Surfaced during the `2026-11-29` readiness assessment (`_bmad-output/initiative-eventstore/implementation-readiness.md`, Concern #3, lines 55–65) before refreshing `_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml`.

**Supporting Evidence:**
1. **PRD frontmatter & sibling `OR8` references (`_bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md`):**
   - Lines 5–11 still report `implementation_readiness_status: blocked`, `implementation_readiness_result: reject`, and `implementation_readiness_last_assessed: 2026-10-06`, contradicting the `2026-11-29` governance update at line 116 (`§0`, `§11.4`) and the `2026-11-29` `CONCERNS` readiness assessment (`implementation-readiness.md:3-8`).
   - Sibling lines (`L142`, `L578`, `L645`, `L683`, `L705`) still cite the superseded `2026-10-06` `Reject` decision, retired `OR8` drift-guard blocks, or pre-closure Story `5.2` status.
2. **UX handoff & spine (`ux.md`, `EXPERIENCE.md`, `index.md`):**
   - `ux.md:23-35`, `EXPERIENCE.md:50`, `EXPERIENCE.md:416-418`, and `ux-designs/ux-eventstore-2026-07-05/index.md:24-30` still cite retired `Story 9.3` for baseline reconciliation and describe the PRD as `blocked` / `reject`.
3. **Epics internal consistency (`_bmad-output/initiative-eventstore/archive-v6/epics.md`):**
   - Line 492 retains the retired `Source-drift rule` requiring digest-recomputation failure, conflicting with lines 30 and 41 retiring Story `9.3` and `G-BASELINE`.
   - Epic 6's title differs between the Epic List (`### Epic 6: Long-Lived Streams Remain Efficient and Evolvable`, `L431`) and the body heading (`## Epic 6: Bounded Cost And Event Evolution`, `L5144`), whereas Epics 1–5 and 7–9 use identical titles in both locations.
   - Sibling reconciliation notes for Story `4.17` (`L4359`) and Story `5.2` (`L4429`) predate the `2026-11-29` seal retirement and `spec-5-2` loop-3 completion.
4. **Tracker vs. spec drift (`_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml`):**
   - `4-17-oq8-governing-design-authority-import` (`L198`) is listed as `review` while `spec-4-17-oq8-governing-design-authority-import.md:5` records `status: 'done'`, implementation is committed (`b882c1005`), hosted `oq8-governing-design.yml` CI passed (`44775644088`, `44726206620`, `44780280952`), and the manual Phase 4 seal job was retired on `2026-11-29`.
   - `5-2-admin-endpoint-authorization-and-tenant-filters` (`L203`) is listed as `review` while `spec-5-2-admin-endpoint-authorization-and-tenant-filters.md:5-7` records `status: 'done'`, `review_loop_iteration: 3`, `followup_review_recommended: false`, and `deferred: []`.
   - `epic-6-retro-item-1-complete-story-6-2` (`L654-L660`) remains `status: open` although `6-2-folded-snapshot-implementation` (`L232`) and `spec-6-2-folded-snapshot-implementation-2.md:5` are `done`.

---

## 2. Impact Analysis

### Epic Impact
- **Epics 1–5, 7, 8, 9:** Zero scope, story-count, or sequencing changes.
  - **Epic 4 & Epic 5:** Reconciling `4-17` and `5-2` from `review` to `done` accurately reflects completed work (moving completed story count from 95/145 to 97/145). Neither epic closes yet because other stories remain open (`4.5`, `4.6`, `4.16`; `5.5–5.11`, `5.14–5.15`).
  - **Epic 6:** Aligning the Epic 6 body heading (`L5144`) to the Epic List title (`L431`) and closing retrospective action item `epic-6-retro-item-1-complete-story-6-2` removes internal inconsistency without altering any story acceptance criteria. Epic 6 remains `in-progress` while Story `6.4` is open.

### Story Impact
- **Story 4.17:** Reconciled `review` → `done` in `sprint-status.yaml` and `epics.md:4359`. Frozen OQ8 identity blocks (`<!-- oq8-governing-design:begin -->` ... `<!-- oq8-governing-design:end -->`) in `prd.md`, `architecture.md`, `epics.md`, and `spec-4-17` remain completely untouched; `python3 tools/validate-oq8-governing-design.py` must continue to pass.
- **Story 5.2:** Reconciled `review` → `done` in `sprint-status.yaml` and `epics.md:4429`. All-host NFR3 conformance stays owned by Story `5.11`; Admin storage-index tenant isolation stays owned by Story `5.15`.
- **Story 6.2:** Already `done`; retrospective action item `epic-6-retro-item-1-complete-story-6-2` reconciled `open` → `done`.
- **No stories added, removed, renumbered, or re-scoped.** Non-executable Story `4.8` remains untracked in `sprint-status.yaml`.

### Artifact Conflicts
- **PRD (`_bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md`):** Frontmatter (`L5-L11`), `source_artifacts`, and sibling stale references (`L142`, `L578`, `L645`, `L683`, `L705`) require update. Zero changes to `FR1–FR37`, `NFR1–NFR19`, MVP scope, or active `§11.4` technical gates.
- **Architecture (`_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md`):** **No changes required** (`architecture.md` was already reconciled on `2026-11-29`; AD-26 ratification and AD-28/AD-36 ownership belong to Concern #1 / `bmad-architecture`, not this reconciliation).
- **UI/UX (`ux.md`, `EXPERIENCE.md`, `ux-designs/ux-eventstore-2026-07-05/index.md`):** Metadata/handoff status prose updated to replace retired `Story 9.3` and `blocked`/`reject` references with `CONCERNS` and the `2026-11-29` governance policy. Zero visual, component, route, interaction, or accessibility changes (`DESIGN.md` untouched).
- **Epics (`_bmad-output/initiative-eventstore/archive-v6/epics.md`):** `inputDocuments`, `L492` (`Source-drift rule`), `L5144` (Epic 6 heading), and sibling notes at `L4359` / `L4429`.
- **Sprint Tracker (`_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml`):** Stories `4-17`, `5-2`, and action item `epic-6-retro-item-1-complete-story-6-2`.

### Technical Impact
- **Zero code, infrastructure, dependency, workflow, or test changes.**
- **Validation check required after edits:** Run `python3 tools/validate-oq8-governing-design.py` to confirm all OQ8 identity bindings across `prd.md`, `architecture.md`, `epics.md`, and `spec-4-17` remain intact, and validate `sprint-status.yaml` YAML syntax.

---

## 3. Recommended Approach

**Selected Path:** **Option 1 — Direct Adjustment**

| Option | Viability | Effort | Risk | Assessment |
|---|---|---|---|---|
| **Option 1: Direct Adjustment** (Apply targeted documentation and tracker reconciliation edits) | **Viable (Selected)** | Low (~15 min) | Low | Resolves all Concern #3 staleness and spec-vs-tracker drift cleanly with zero code or scope churn. |
| **Option 2: Potential Rollback** | Not viable | High | High | Rolling back completed governance simplification or Stories 4.17/5.2/6.2 would reintroduce retired ceremony and discard verified work. |
| **Option 3: PRD MVP Review** | Not viable | N/A | N/A | MVP scope (`FR1–FR36`, `NFR1–NFR18`) and post-MVP scope (`FR37`, `NFR19`) are unaffected. |

**Rationale:**
This is pure post-simplification housekeeping across planning docs and `sprint-status.yaml`. Direct adjustment eliminates misleading `blocked`/`reject` and retired `Story 9.3` references, restores Epic 6 heading consistency, aligns tracker status with completed story specs, and unblocks clean `/bmad-sprint-planning` execution without claiming premature `READY` or release authority.

---

## 4. Detailed Change Proposals

### 4.1 PRD (`_bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md`)

#### Proposal 1A — Frontmatter Readiness Status (`L5-L11` & `source_artifacts`)
**OLD (`L5-L11`):**
```yaml
implementation_readiness_status: blocked
implementation_readiness_result: reject
implementation_readiness_last_assessed: 2026-10-06
implementation_readiness_last_baseline: a6fc951e2c01c1c816aed1d03c851c0639f12cdd
implementation_readiness_last_baseline_status: examined-dirty-unapproved
implementation_readiness_last_report: _bmad-output/initiative-eventstore/implementation-readiness.md
implementation_readiness_next_action: complete-active-section-11-4-technical-gates
```
**NEW (`L5-L11`):**
```yaml
implementation_readiness_status: concerns
implementation_readiness_result: concerns
implementation_readiness_last_assessed: 2026-11-29
implementation_readiness_last_baseline: 21c2453791c309aad5898bdff18d6e7055610d3d
implementation_readiness_last_baseline_status: assessed-superseding-2026-10-06-reject
implementation_readiness_last_report: _bmad-output/initiative-eventstore/implementation-readiness.md
implementation_readiness_next_action: resolve-readiness-concerns-and-complete-active-section-11-4-technical-gates
```
*(Also prepend `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-11-29-artifact-reconciliation.md` to `source_artifacts`.)*

**Rationale:** Synchronizes frontmatter with `prd.md:116` and the `2026-11-29` `CONCERNS` readiness report at `HEAD` `21c2453791c309aad5898bdff18d6e7055610d3d`.

#### Proposal 1B — Sibling Stale Readiness / `OR8` / Tracker References (`L142`, `L578`, `L645`, `L683`, `L705`)
- **Section `§1` (`L142`):**
  - **OLD:** `The two 2026-08-01 readiness reports are historical, with the post-correction report superseding the original for that date; the October 6 implementation-readiness assessment records the subsequent \`Reject\` decision. The baseline register in §11.3 and exit contract in §11.4 bind approval state, content identity, affected clauses, validation, and supersession; list membership and matching hashes alone never imply approval.`
  - **NEW:** `The two 2026-08-01 readiness reports and the 2026-10-06 \`Reject\` assessment are historical and superseded by the 2026-11-29 implementation-readiness assessment (\`CONCERNS\`) and the 2026-11-29 governance simplification ([sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md)). The baseline register in §11.3 and exit contract in §11.4 record current technical gate status and supersession; list membership and matching hashes alone never imply approval.`
- **Section `§10` `SM2` (`L578`):**
  - **OLD:** `SM2 cannot pass until \`epics.md\` owns every slice, the drift/closure guard passes, and the PRD, architecture, detailed UX, and epics are substantively reconciled and approved under OR8 and OR14.`
  - **NEW:** `SM2 cannot pass until \`epics.md\` owns every slice and open planning/architecture concerns (including AD-26 ratification under OR14) are resolved via standard BMAD planning reviews and PR approval (custom Story 9.3 / OR8 drift-guard tooling retired 2026-11-29).`
- **Section `§11.1` footer (`L645`):**
  - **OLD:** `Downstream handoff remains blocked until those slices close and the PRD/architecture/UX/epics approval sequence is reconciled under OR8 and OR14.`
  - **NEW:** `Remaining open slices close via standard GitHub PR + green CI + maintainer approval, and architecture ratification remains tracked under OR14 (custom OR8 / Story 9.3 drift-guard tooling retired 2026-11-29).`
- **Section `§11.2.1` footer (`L683`):**
  - **OLD:** `The existing §11.4 failures, OR8/OR14 reconciliation controls, and Epic 8 post-MVP boundary remain in force; no input/evidence digest is repinned by this policy slice.`
  - **NEW:** `The remaining active §11.4 technical gates, OR14 architecture ratification, and Epic 8 post-MVP boundary remain in force (custom OR8 / Story 9.3 drift-guard tooling retired 2026-11-29).`
- **Section `§11.3` `sprint-status.yaml and story wrappers` row (`L705`):**
  - Append: `On 2026-11-29 (sprint-change-proposal-2026-11-29-artifact-reconciliation.md), Stories 4.17 and 5.2 (both status: 'done' in their specs) were reconciled from review to done in sprint-status.yaml under the simplified PR + CI governance policy.`

**Rationale:** Removes internal PRD contradictions against `§11.4` and `§12` where `OR8` and `Story 9.3` are already recorded as retired.

---

### 4.2 UI/UX Specifications (`ux.md`, `EXPERIENCE.md`, `index.md`)

#### Proposal 2A — `_bmad-output/initiative-eventstore/ux.md` (`L4`, `L23-L25`, `L35`)
- **Metadata (`L4`):** `Updated: 2026-11-09` → `Updated: 2026-11-29`
- **Readiness notice (`L23-L25`):**
  - **OLD:**
    ```markdown
    UX document finality is not implementation readiness. The current PRD is
    `blocked` / `reject`; this handoff authorizes no implementation, release,
    deployment, migration, or readiness claim.
    ```
  - **NEW:**
    ```markdown
    UX document finality is not implementation readiness. The current PRD
    readiness verdict is `CONCERNS` (superseding the historical 2026-10-06
    `blocked` / `reject` assessment per [implementation-readiness.md](implementation-readiness.md));
    this handoff authorizes no release, deployment, migration, or `READY` claim.
    ```
- **Governance & Story 9.3 reference (`L35`):**
  - **OLD:** `...OR14 and Story 9.3 still own substantive source reconciliation, lifecycle agreement, final input renewal and approval. Document finality confers no readiness or release authority. The [approved 2026-11-09 correction](sprint-change-proposal-2026-11-09-readiness-recovery.md) records this planning alignment. Existing epics UX digests remain historical bindings and are not repinned; the October 7 source snapshot is retained.`
  - **NEW:** `...Per [sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md), Story 9.3 and custom G-BASELINE manifest tooling are retired; planning alignment is maintained via normal BMAD planning reviews, GitHub PRs, and maintainer approval, while OR14 retains AD-26 architecture ratification before production promotion. Document finality confers no readiness or release authority. The [approved 2026-11-09 correction](sprint-change-proposal-2026-11-09-readiness-recovery.md) records the prior planning alignment, and the October 7 source snapshot and existing epics UX digests remain historical records.`

#### Proposal 2B — `_bmad-output/initiative-eventstore/ux-eventstore-2026-07-05/EXPERIENCE.md` (`L5`, `L50`, `L416-L418`)
- **Frontmatter (`L5`):** `updated: 2026-11-09` → `updated: 2026-11-29`
- **Source authority (`L50`):**
  - **OLD:** `The reviewed source-snapshot base is \`c60503c13069fde13f329f2166ff39c90c3661c4\`; the digests identify the exact working-tree source bytes examined. Later source-byte changes reopen reconciliation; a later commit with unchanged inputs does not alter their captured identity or establish approval. PRD implementation readiness remains \`blocked\` / \`reject\`, and architecture remains \`draft\`. This UX update neither repins epics nor closes planning-source drift: OR14 and Story 9.3 own upstream baseline renewal and approval.`
  - **NEW:** `The reviewed source-snapshot base \`c60503c13069fde13f329f2166ff39c90c3661c4\` and the digests above are retained as historical October 7 observation records. As of 2026-11-29, PRD implementation readiness is \`CONCERNS\` (superseding the historical 2026-10-06 \`blocked\` / \`reject\` verdict), architecture remains \`draft\` pending AD-26 ratification under OR14, and Story 9.3 / custom \`G-BASELINE\` drift tooling is retired per [sprint-change-proposal-2026-11-29.md](../../sprint-change-proposal-2026-11-29.md); planning alignment is maintained via standard BMAD planning reviews, GitHub PRs, and maintainer approval.`
- **Handoff Boundaries (`L416-L418`, sibling lines):**
  - **OLD:**
    ```markdown
    - AD-16 and Story 5.14 now reflect PRD NFR1's enumerated UI-host exception class; this is a planning-contract alignment, not tested UI conformance or production eligibility. Story 7.14's acceptance list includes /types and the existing Type Catalog tab/default policy; the route-manifest implementation and tests remain pending. OR14 and Story 9.3 still own substantive source reconciliation, lifecycle agreement, final input renewal and approval. Document finality confers no readiness or release authority.
    - OR14 and Story 9.3 own atomic source reconciliation, drift validation, digest renewal, and approval. Fresh snapshot hashes here are observation evidence; epics pins remain stale and are not repinned by UX finalization.
    - The typed freshness horizon, capability availability, and production-profile/issuer qualification remain implementation prerequisites. No local horizon, performance budget, RTO/RPO, provider guarantee, or gate result is invented. Document finality does not satisfy implementation readiness, which remains blocked/reject.
    ```
  - **NEW:**
    ```markdown
    - AD-16 and Story 5.14 now reflect PRD NFR1's enumerated UI-host exception class; this is a planning-contract alignment, not tested UI conformance or production eligibility. Story 7.14's acceptance list includes /types and the existing Type Catalog tab/default policy; the route-manifest implementation and tests remain pending. Document finality confers no readiness or release authority.
    - Story 9.3 and custom `G-BASELINE` drift-guard tooling were retired on 2026-11-29 ([sprint-change-proposal-2026-11-29.md](../../sprint-change-proposal-2026-11-29.md)); planning alignment is maintained via standard BMAD planning reviews, GitHub PRs, and maintainer approval, while OR14 retains AD-26 architecture ratification before production promotion. Historical snapshot hashes and epics input digests are retained as archival records.
    - The typed freshness horizon, capability availability, and production-profile/issuer qualification remain implementation prerequisites. No local horizon, performance budget, RTO/RPO, provider guarantee, or gate result is invented. Document finality does not satisfy implementation readiness (currently `CONCERNS`, with open technical and architecture prerequisites tracked in PRD §11.4 and [implementation-readiness.md](../../implementation-readiness.md)).
    ```

#### Proposal 2C — `_bmad-output/initiative-eventstore/ux-eventstore-2026-07-05/index.md` (`L4`, `L24-L26`, `L30`, sibling lines)
- **Metadata (`L4`):** `Updated: 2026-11-09` → `Updated: 2026-11-29`
- **Readiness notice (`L24-L26`):**
  - **OLD:** `UX document finality never authorizes implementation or readiness; the current PRD remains \`blocked\` / \`reject\`.`
  - **NEW:** `UX document finality never authorizes release, deployment, or \`READY\` status; the current PRD readiness verdict is \`CONCERNS\` (superseding the historical 2026-10-06 \`blocked\` / \`reject\` assessment).`
- **Reconciliation (`L30`):**
  - **OLD:** `...OR14 and Story 9.3 still own substantive source reconciliation, lifecycle agreement, final input renewal and approval. Document finality confers no readiness or release authority.`
  - **NEW:** `...Per [sprint-change-proposal-2026-11-29.md](../../sprint-change-proposal-2026-11-29.md), Story 9.3 and custom G-BASELINE tooling are retired; planning alignment is maintained via normal BMAD planning reviews, GitHub PRs, and maintainer approval, while OR14 retains AD-26 architecture ratification before production promotion. Document finality confers no readiness or release authority.`

**Rationale (2A–2C):** Brings all UX planning handoff docs into sync with the `2026-11-29` governance update and `CONCERNS` readiness state while preserving all UX design, routing, accessibility, and safety rules unchanged.

---

### 4.3 Epics (`_bmad-output/initiative-eventstore/archive-v6/epics.md`)

#### Proposal 3A — Retire `Source-drift rule` (`L492`) & update frontmatter `inputDocuments`
- **Frontmatter (`inputDocuments`):** Prepend `_bmad-output/initiative-eventstore/sprint-change-proposal-2026-11-29-artifact-reconciliation.md`.
- **Rule (`L492`):**
  - **OLD:** `**Source-drift rule:** The frontmatter records SHA-256 digests for all five confirmed input documents before story generation. Final validation recomputes every digest and fails visibly on drift; changed inputs require reconciliation and renewed approval rather than silent continuation.`
  - **NEW:** `**Source-drift rule (retired by supersession 2026-11-29):** The frontmatter \`inputDocumentDigests\` map is retained as a historical snapshot only. Per [sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md), custom Story 9.3 / \`G-BASELINE\` digest-recomputation drift checks are retired; planning changes are reconciled via standard BMAD planning reviews, GitHub PRs, and explicit maintainer approval.`

**Rationale:** Eliminates direct contradiction with `epics.md:30` and `epics.md:41`.

#### Proposal 3B — Align Epic 6 Body Heading (`L5144`) with Epic List (`L431`)
- **OLD (`L5144`):** `## Epic 6: Bounded Cost And Event Evolution`
- **NEW (`L5144`):** `## Epic 6: Long-Lived Streams Remain Efficient and Evolvable`

**Rationale:** Epics 1–5 and 7–9 all use matching outcome-framed titles in both the Epic List and body headings; aligning `L5144` to `L431` restores 100% heading consistency.

#### Proposal 3C — Sibling Story 4.17 (`L4359`) & Story 5.2 (`L4429`) Reconciliation Notes
- **Story 4.17 (`L4359`):**
  - **OLD:** `**Current reconciliation (2026-11-20).** The dedicated fixture and live evaluation jobs passed for the committed revision identified in PRD §1.1. The manual assured-decision job was skipped. Each changed candidate needs fresh hosted checks. Runtime conformance, assurance and Epic 4 completion remain open.`
  - **NEW:** `**Current reconciliation (2026-11-29).** Done. The dedicated fixture and live evaluation jobs in \`.github/workflows/oq8-governing-design.yml\` passed on committed source (\`44775644088\`, \`44726206620\`, \`44780280952\`; PRD §1.1), and \`spec-4-17-oq8-governing-design-authority-import.md\` records \`status: 'done'\`. The previously skipped manual assured-decision seal job was retired on 2026-11-29 ([sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md)). Tracker synchronized to \`done\`. Each changed candidate still requires fresh hosted \`oq8-governing-design.yml\` checks; runtime conformance and Epic 4 completion remain separate.`
- **Story 5.2 (`L4429`):**
  - **OLD:** `**Current reconciliation (2026-10-07):** Story 5.2 is in review, neither backlog nor done (reconciled by \`sprint-change-proposal-2026-10-07.md\`, OR15). \`spec-5-2\` records status \`in-review\` at review loop 2. All seven execution tasks are checked, and the 2026-09-06 review pass returned 30 findings, 4 of them high, which the spec re-derived. The review that would close the story has not run. \`sprint-status.yaml\` recorded this row \`done\` from commit \`57fa0909\` until it was corrected to \`review\` on 2026-10-07; that commit is an unrelated IdempotencyChecker change whose subject never mentions a status change. The gaps this paragraph formerly listed (recent-command clamp, 1 MiB JSON cap, negative and boundary evidence for the endpoint matrix) are now spec tasks, but no accepted review covers them yet. **No NFR1 or NFR2 coverage may be claimed from this story until its review closes.**`
  - **NEW:** `**Current reconciliation (2026-11-29):** Done. Following the 2026-10-08 re-derivation and review pass 3 (\`review_loop_iteration: 3\`, \`followup_review_recommended: false\`, \`deferred: []\`), \`spec-5-2-admin-endpoint-authorization-and-tenant-filters.md\` records \`status: 'done'\` with Admin Server, Host, UI, Release build, and \`scripts/verify-admin-endpoint-inventory.py\` verification. Custom Phase 4 seal prerequisites were retired on 2026-11-29 ([sprint-change-proposal-2026-11-29.md](sprint-change-proposal-2026-11-29.md)). Tracker synchronized to \`done\`. (All-host NFR3 conformance remains owned by Story 5.11, and storage-index tenant isolation by Story 5.15.)`

**Rationale:** Aligns epic-level story narratives with their completed story specs and updated `sprint-status.yaml` rows without modifying any acceptance criteria or OQ8 identity blocks.

---

### 4.4 Sprint Tracker (`_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml`)

#### Proposal 4A — Story `4-17` (`L195-L198`)
**OLD:**
```yaml
  # 2026-11-10: local immutable authority import verified; 111 focused tests + offline check + actionlint pass.
  # Source baseline b2cab541ee3227e1e7a1600cb1d3da83f407dbf0; uncommitted implementation; dedicated CI pending authorized push.
  # Proof/limits: spec-4-17-oq8-governing-design-authority-import.md. Three review passes resolved; bounded implementation complete, other gates unchanged.
  4-17-oq8-governing-design-authority-import: review
```
**NEW:**
```yaml
  # 2026-11-10: immutable authority import verified; 111 focused tests + offline check + actionlint pass.
  # 2026-11-29: reconciled review -> done. Committed (b882c1005), hosted oq8-governing-design.yml passed
  # (runs 44775644088, 44726206620, 44780280952), spec-4-17 records status: 'done', and manual Phase 4 seal retired.
  4-17-oq8-governing-design-authority-import: done
```

#### Proposal 4B — Story `5-2` (`L203`)
**OLD:**
```yaml
  5-2-admin-endpoint-authorization-and-tenant-filters: review
```
**NEW:**
```yaml
  # 2026-11-29: reconciled review -> done. spec-5-2 completed review loop 3 (followup_review_recommended: false,
  # status: 'done') with Admin Server/Host/UI/inventory verification; custom Phase 4 seal retired 2026-11-29.
  5-2-admin-endpoint-authorization-and-tenant-filters: done
```

#### Proposal 4C — Action Item `epic-6-retro-item-1-complete-story-6-2` (`L654-L660`)
**OLD:**
```yaml
  - id: "epic-6-retro-item-1-complete-story-6-2"
    epic: 6
    action: "Implement the approved folded snapshot contract, including bounded bytes
      and automatic/manual replay parity (AGG-1; `epics.md:4913-4974`)."
    owner: "EventStore runtime owner"
    status: open
    ref: "_bmad-output/implementation-artifacts/epic-6-retro-2026-10-10.md"
```
**NEW:**
```yaml
  - id: "epic-6-retro-item-1-complete-story-6-2"
    epic: 6
    action: "Implement the approved folded snapshot contract, including bounded bytes
      and automatic/manual replay parity (AGG-1; `epics.md:4913-4974`)."
    owner: "EventStore runtime owner"
    status: done
    note: "Closed 2026-11-29: Story 6.2 (6-2-folded-snapshot-implementation) is done with spec-6-2-folded-snapshot-implementation-2.md verified."
    ref: "_bmad-output/implementation-artifacts/epic-6-retro-2026-10-10.md"
```

**Rationale (4A–4C):** Eliminates all three spec-vs-tracker discrepancies reported in `implementation-readiness.md` Concern #3.

---

## 5. Implementation Handoff

- **Change Scope Classification:** **Minor** (documentation and sprint-tracker reconciliation only; zero code, schema, dependency, architecture, or MVP scope changes).
- **Handoff Recipient & Responsibilities:**
  - **Developer Agent (direct execution upon approval):** Apply Proposals `1A–1B`, `2A–2C`, `3A–3C`, and `4A–4C` across the six target files (`prd.md`, `ux.md`, `EXPERIENCE.md`, `ux-designs/ux-eventstore-2026-07-05/index.md`, `epics.md`, `sprint-status.yaml`), update this proposal's frontmatter `status` to `approved`, and verify:
    1. `python3 tools/validate-oq8-governing-design.py` passes (exit 0).
    2. `sprint-status.yaml` parses cleanly as valid YAML with `4-17`, `5-2`, and `epic-6-retro-item-1-complete-story-6-2` set to `done`.
    3. Zero remaining active references to `blocked`/`reject` PRD status or live `Story 9.3` / `Source-drift rule` obligations in the reconciled files.
- **Success Criteria:**
  - All Concern #3 items from `implementation-readiness.md` and their closely coupled sibling lines are reconciled consistently across PRD, UX, Epics, and `sprint-status.yaml`.
  - No `FR1–FR37`, `NFR1–NFR19`, UX design/component contract, or OQ8 identity binding is altered.
  - Ready for follow-on `/bmad-sprint-planning` refresh (Concerns #1 and #2 remain tracked separately for `bmad-architecture` and owner decisions).
