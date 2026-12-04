---
ticket: 4
status: done
type: feature
v6_key: 9-4-stable-clause-ledger-and-all-clauses-validator
---

# Stable Clause Ledger And All-Clauses Validator

The v6 board recorded this state but had no matching build record. This placeholder does not certify implementation beyond that board state.


## Migrated epic acceptance criteria

**Given** PRD §7.1
**When** the story completes
**Then** `epics.md` contains a Stable Clause Ledger listing every clause ID with exactly one primary slice and an evidence-identity field that reads `pending` until passing evidence exists
**And** each clause's primary story declares the same clause as PRD §7.1 and the epic ledger, including all five FR7 clauses. Check FR12 and FR36 against those ledgers. Check FR15’s six slices against PRD §11.1 and the epic FR15 completion rule.

**Given** the validator command bound by this story
**When** it runs
**Then** it rejects missing, duplicate, unknown, or unassigned clauses, any divergence between the ledger and PRD §7.1, and any parent requirement recorded as closed while one of its clauses lacks passing content-bound evidence
**And** it rejects closure that rests on a story status alone.

**Given** the current baseline
**When** the validator first runs on `main`
**Then** it reports FAIL and lists every clause without passing evidence
**And** the story closes on that truthful result.

**Given** the validator's rejection paths and CI
**When** its tests and workflow run
**Then** each rejection is proven by a negative fixture observed failing beside a positive control
**And** the workflow follows the Epic 9 truthful-FAIL CI rule.

**Current reconciliation (2026-10-07):** Backlog. Added by `sprint-change-proposal-2026-10-07.md`.

**Current reconciliation (2026-11-29):** Superseded by [sprint-change-proposal-2026-11-29.md](../../../sprint-change-proposal-2026-11-29.md); custom `G-CLAUSE` Python all-clauses validator tooling is retired in favor of story specs, tests, CI, and GitHub PR review. The row is closed `done` by supersession.
