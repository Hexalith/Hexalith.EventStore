---
ticket: 3
status: done
type: feature
v6_key: 9-3-planning-baseline-manifest-and-drift-guard
---

# Planning Baseline Manifest And Drift Guard

The v6 board recorded this state but had no matching build record. This placeholder does not certify implementation beyond that board state.


## Migrated epic acceptance criteria

**Given** a candidate baseline manifest generated from one revision by the Story 9.3 validation lane and retained as CI output under AD-12
**When** the validator command bound by this story runs
**Then** it binds the SHA-256 of `prd.md`, `architecture.md`, the detailed DESIGN and EXPERIENCE documents, `ux.md`, `epics.md`, `sprint-status.yaml`, every story record it names, the relevant evidence digests, and the corrective scope and approval provenance in each owning spec under AD-12 and PRD §0
**And** the Story 9.3 spec records the source revision, invocation, manifest digest, findings and CI run so reviewers can verify that exact subject
**And** it rejects any digest mismatch, `draft` status, open `[ASSUMPTION]`, active or unreconciled corrective-work authorization, and any approval that predates the bytes it binds. The sole exception is an architecture whose only `[ASSUMPTION]` is AD-26 and whose `draft` status follows from it. That exception applies only while a current AD-26 baseline disposition binds the subject digest it records. A stale or missing disposition fails.

**Given** a manifest that binds an architecture digest different from the one `epics.md` records
**When** that digest is repinned in `epics.md`, the PRD §11.3 register, and the manifest
**Then** the same change adds every AD ID the newly pinned spine introduces to the **Architecture constraints** line of each affected story, starting from the staged table in `sprint-change-proposal-2026-10-07-architecture-routing.md` (Group 5)
**And** the validator rejects a repin that changes only digests, a constraint line that cites an AD ID absent from the pinned spine, and a staged story that omits its assigned AD ID.

**Given** the PRD and `epics.md`
**When** the drift guard runs
**Then** it compares PRD FR/NFR text with the epics Requirements Inventory, and PRD §7.1 and §11 primary ownership with each story's declared coverage
**And** every divergence fails with the requirement or clause ID and both texts.

**Given** every story key in `sprint-status.yaml`
**When** the lifecycle comparison runs
**Then** the tracker value, the story spec or wrapper frontmatter, and the `epics.md` current-reconciliation statement agree, or a dated reconciliation record explains the difference
**And** a tracker `done` without a spec `done` fails, with Stories 4.5, 5.2, 5.3, 5.4, and 6.1 as checked fixtures.

**Given** the current baseline
**When** the validator first runs on `main`
**Then** it reports FAIL and lists every cause it finds
**And** the story closes on that truthful result; it never refreshes, mints, or approves a digest to make the gate pass.

**Given** the validator's rejection paths and CI
**When** its tests and workflow run
**Then** each rejection is proven by a checked-in negative fixture observed failing, alongside a positive control, and no guard is green by construction
**And** the workflow follows the Epic 9 truthful-FAIL CI rule.

**Current reconciliation (2026-10-07):** Backlog. Added by `sprint-change-proposal-2026-10-07.md`. Extended 2026-10-07 by `sprint-change-proposal-2026-10-07-architecture-routing.md` (Group 5): the repin change carries the staged AD-ID propagation. Approved 2026-11-09 clarification: detailed UX is final; no digest is repinned by this correction. Substantive reconciliation, architecture closure/ratification, actual checks and final baseline approval remain pending under AD-12; Story 9.3 remains backlog.

**Current reconciliation (2026-11-29):** Superseded by [sprint-change-proposal-2026-11-29.md](../../../sprint-change-proposal-2026-11-29.md); custom `G-BASELINE` planning-manifest and Python drift-guard tooling is retired in favor of normal BMAD planning reviews, story specs, and GitHub PR approval. The row is closed `done` by supersession.
