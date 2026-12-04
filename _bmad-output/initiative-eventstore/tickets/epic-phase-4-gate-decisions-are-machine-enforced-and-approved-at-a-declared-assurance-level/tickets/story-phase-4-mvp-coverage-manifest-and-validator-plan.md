---
ticket: 5
status: done
type: feature
v6_key: 9-5-phase-4-mvp-coverage-manifest-and-validator
---

# Phase 4 MVP Coverage Manifest And Validator

The v6 board recorded this state but had no matching build record. This placeholder does not certify implementation beyond that board state.


## Migrated epic acceptance criteria

**Given** the machine-readable MVP coverage manifest generated for the baseline in CI
**When** CI runs `python3 tools/validate-phase-4-mvp-coverage.py <manifest>` and Story 9.5 records the exact command, source and subject identities, manifest digest, pass/fail counts, result and CI run link in its Verification section
**Then** the manifest enumerates FR1-FR36, NFR1-NFR18, every stable §7.1 clause, and the `interactive_ui_hosts`, `nfr1_surfaces`, and `high_tier_evidence_cases` inventories
**And** each entry binds its primary owner, lifecycle state, exact evidence digest, validator command and result, approval, and the mandatory gate that blocks it when not passed.

**Given** the validator
**When** it evaluates the manifest
**Then** it rejects omissions, duplicate ownership, `done` unsupported by passing evidence, stale identities, unapproved or failed evidence, incomplete metric inventories, and `N/A` for any MVP ID
**And** it rejects any FR37 or NFR19 entry counted toward the MVP.

**Given** the complete `nfr1_surfaces` inventory
**When** the validator computes SM10
**Then** it reports protected MVP production surfaces with passing bound denial tests divided by all protected MVP production surfaces, counting each surface once
**And** it verifies the metadata and support-safe response for each claimed anonymous exception, requires a scope reason for every excluded UI surface, and omits both groups from the fraction. Unclassified entries, unexpected anonymous exceptions and failing exception checks fail validation.

**Given** the current baseline
**When** the validator first runs on `main`
**Then** it reports FAIL with every open requirement, clause, and gate
**And** the story closes on that truthful result.

**Given** a manifest digest offered for approval
**When** the approval is recorded
**Then** it uses the Story 9.2 Assurance Control and carries the computed label, `single-maintainer-attested` while the registry names one human
**And** each rejection path is proven by a negative fixture beside a positive control, and the workflow follows the Epic 9 truthful-FAIL CI rule.

**Current reconciliation (2026-10-07):** Backlog. Added by `sprint-change-proposal-2026-10-07.md`.

**Current reconciliation (2026-11-29):** Superseded by [sprint-change-proposal-2026-11-29.md](../../../sprint-change-proposal-2026-11-29.md); custom `G-MVP-COVERAGE` CI manifest and Python validator tooling is retired while FR1–FR36, NFR1–NFR18, and §7.1 clauses remain in scope via story specs, `sprint-status.yaml`, and CI. The row is closed `done` by supersession.
