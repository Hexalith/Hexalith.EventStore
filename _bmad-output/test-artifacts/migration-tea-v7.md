---
type: migration
title: 'TEA story outputs migration to v7 ticket keys'
status: done
created: '2026-12-07'
backup: '.tea-v7-migration-backup-20261207-2308/'
---

# TEA Story Outputs Migration to v7 Ticket Keys

## Backup

- Backup path: `.tea-v7-migration-backup-20261207-2308/`
- Verified byte-for-byte against `_bmad-output/test-artifacts/` (`diff -rq --exclude=.gitignore` returned exit 0).
- Contains `.gitignore` with `*` so it is never staged or committed.

## Set 1 — Trace run for Story 3.15 (`eventstore--e3-s15`)

- **Ticket `ref`:** `3.15`
- **Container:** `_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts`
- **Computed identity (`bmod-tea/contracts/story-identity.md` §4):**
  - `storyId`: `3.15`
  - `storyKey`: `eventstore--e3-s15`
  - `runKey`: `story-eventstore--e3-s15`
  - `ticketRef`: `3.15 @ _bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts`
  - `storyFile`: `""` (unpulled epic entry; `story_file` is `null`)
- **Exact evidence used:**
  1. `e2e-trace-summary.json` and `gate-decision.json` both declare `target.type = "story"`, `target.id = "3.15"`, `target.label = "Story 3.15 Corrected Deployed Runtime Parity Closure"`, and `links.trace_report_path = "_bmad-output/test-artifacts/traceability-matrix.md"`.
  2. `traceability-matrix.md` H1 heading states `# Traceability Matrix & Gate Decision - Story 3.15` and cites `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` and `_bmad-output/planning-artifacts/epics.md#story-315-corrected-deployed-runtime-parity-closure`.
  3. `_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/tickets.toml` entry `id = 15` carries `v6_key = "3-15-corrected-deployed-runtime-parity-closure"`.
  4. `_bmad-output/migration-v6-v7/migration-v6-v7.md` line 86 maps `3-15-corrected-deployed-runtime-parity-closure` to v7 ticket `3.15` (`tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-corrected-deployed-runtime-parity-closure-plan.md`).
  5. Confirmed with `uv run _bmad/method/scripts/tickets.py --project-root . find "_bmad-output/initiative-eventstore" "3.15"`.

### File Moves

| Old path | New path | Disposition | State |
| --- | --- | --- | --- |
| `_bmad-output/test-artifacts/traceability-matrix.md` | `_bmad-output/test-artifacts/trace/traceability-matrix-story-eventstore--e3-s15.md` | `adopted` | `rewritten` |
| `_bmad-output/test-artifacts/e2e-trace-summary.json` | `_bmad-output/test-artifacts/trace/e2e-trace-summary-story-eventstore--e3-s15.json` | `adopted` | `rewritten` |
| `_bmad-output/test-artifacts/gate-decision.json` | `_bmad-output/test-artifacts/trace/gate-decision-story-eventstore--e3-s15.json` | `adopted` | `rewritten` |

### Identity & Link Field Changes

#### `_bmad-output/test-artifacts/trace/traceability-matrix-story-eventstore--e3-s15.md`

| Field / Link | Old value | New value |
| --- | --- | --- |
| `runScope` | *(absent)* | `'story'` |
| `runKey` | *(absent)* | `'story-eventstore--e3-s15'` |
| `storyId` | *(absent)* | `'3.15'` |
| `storyKey` | *(absent)* | `'eventstore--e3-s15'` |
| `ticketRef` | *(absent)* | `'3.15 @ _bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts'` |
| `storyFile` | *(absent)* | `''` |
| `targetType` | *(absent)* | `'story'` |
| `targetId` | *(absent)* | `'3.15'` |
| `targetLabel` | *(absent)* | `'Story 3.15 Corrected Deployed Runtime Parity Closure'` |
| `migratedFrom` | *(absent)* | `{ path: '_bmad-output/test-artifacts/traceability-matrix.md', runKey: '', storyId: '3.15', storyKey: '', ticketRef: '' }` |
| `resolvedSources` | *(absent)* | 6 resolved citation rows (see Citation Resolution below); `inputDocuments` and `oracleSources` stay verbatim |
| Body reference to gate decision (lines 33, 298) | `_bmad-output/test-artifacts/gate-decision.json` | `_bmad-output/test-artifacts/trace/gate-decision-story-eventstore--e3-s15.json` |
| Body reference to trace summary (line 297) | `_bmad-output/test-artifacts/e2e-trace-summary.json` | `_bmad-output/test-artifacts/trace/e2e-trace-summary-story-eventstore--e3-s15.json` |

#### `_bmad-output/test-artifacts/trace/e2e-trace-summary-story-eventstore--e3-s15.json`

| Field / Link | Old value | New value |
| --- | --- | --- |
| `runKey` | *(absent)* | `"story-eventstore--e3-s15"` |
| `storyId` | *(absent)* | `"3.15"` |
| `storyKey` | *(absent)* | `"eventstore--e3-s15"` |
| `ticketRef` | *(absent)* | `"3.15 @ _bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts"` |
| `storyFile` | *(absent)* | `""` |
| `target` | `{ "type": "story", "id": "3.15", "label": "Story 3.15 Corrected Deployed Runtime Parity Closure" }` | unchanged |
| `links.trace_report_path` | `"_bmad-output/test-artifacts/traceability-matrix.md"` | `"_bmad-output/test-artifacts/trace/traceability-matrix-story-eventstore--e3-s15.md"` |
| `migratedFrom` | *(absent)* | `{ "path": "_bmad-output/test-artifacts/e2e-trace-summary.json", "trace_report_path": "_bmad-output/test-artifacts/traceability-matrix.md", "runKey": "", "storyId": "3.15", "storyKey": "", "ticketRef": "" }` |
| `resolvedSources` | *(absent)* | 2 resolved rows for `oracle.sources` (while `oracle.sources` stays verbatim) |

#### `_bmad-output/test-artifacts/trace/gate-decision-story-eventstore--e3-s15.json`

| Field / Link | Old value | New value |
| --- | --- | --- |
| `runKey` | *(absent)* | `"story-eventstore--e3-s15"` |
| `storyId` | *(absent)* | `"3.15"` |
| `storyKey` | *(absent)* | `"eventstore--e3-s15"` |
| `ticketRef` | *(absent)* | `"3.15 @ _bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts"` |
| `storyFile` | *(absent)* | `""` |
| `target` | `{ "type": "story", "id": "3.15", "label": "Story 3.15 Corrected Deployed Runtime Parity Closure" }` | unchanged |
| `links.trace_report_path` | `"_bmad-output/test-artifacts/traceability-matrix.md"` | `"_bmad-output/test-artifacts/trace/traceability-matrix-story-eventstore--e3-s15.md"` |
| `migratedFrom` | *(absent)* | `{ "path": "_bmad-output/test-artifacts/gate-decision.json", "trace_report_path": "_bmad-output/test-artifacts/traceability-matrix.md", "runKey": "", "storyId": "3.15", "storyKey": "", "ticketRef": "" }` |

### Citation Resolution

Historical citations in `inputDocuments`, `oracleSources`, and `oracle.sources` remain verbatim.

| Original citation | Current v7 location | Status |
| --- | --- | --- |
| `_bmad-output/implementation-artifacts/spec-3-15-corrected-deployed-runtime-parity-closure.md` | `_bmad-output/initiative-eventstore/tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/story-corrected-deployed-runtime-parity-closure-plan.md` | `resolved` |
| `_bmad-output/implementation-artifacts/epic-3-context.md` | `_bmad-output/initiative-eventstore/archive-v6/implementation/epic-3-context.md` | `resolved` |
| `_bmad-output/planning-artifacts/epics.md` | `_bmad-output/initiative-eventstore/archive-v6/epics.md` | `resolved` |
| `_bmad-output/planning-artifacts/epics.md#story-315-corrected-deployed-runtime-parity-closure` | `_bmad-output/initiative-eventstore/archive-v6/epics.md#story-315-corrected-deployed-runtime-parity-closure` | `resolved` |
| `_bmad-output/planning-artifacts/architecture.md` | `_bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md` | `resolved` |
| `_bmad-output/planning-artifacts/prd.md` | `_bmad-output/initiative-eventstore/prd-eventstore/prd-eventstore.md` | `resolved` |

## Non-Story Files Left Untouched

- `_bmad-output/test-artifacts/evidence/post-epic-10-r10a2-redis-backplane-runtime-proof/evidence-*.md` (5 operational runtime proof files — not TEA story outputs; `disposition: left`).

## Conflicts

None. None of the destination files under `_bmad-output/test-artifacts/trace/` exist.

## Unresolved Sets

None.

## Checklist Results

1. **Planned paths & no overwrites:** PASS — All 3 approved files sit at their planned paths under `_bmad-output/test-artifacts/trace/`; old root files are removed; no pre-existing destination existed or was overwritten.
2. **Git rename history & backup excluded:** PASS — `git mv` committed alone (`ca8c6a5e1`, 100% rename); `git log --follow` reaches prior commits back to `f2d2575cb` for all 3 files (4, 4, and 7 commits respectively); `.tea-v7-migration-backup-20261207-2308/` is gitignored with `*` and excluded from all commits.
3. **One set per workflow & preserved folder:** PASS — `_bmad-output/test-artifacts/trace/` holds exactly one set for `eventstore--e3-s15` (no duplicates, 0 conflicts).
4. **Checkpoint identity & preserved status/evidence:** PASS — Verified `runKey = "story-eventstore--e3-s15"`, `storyId = "3.15"`, `storyKey = "eventstore--e3-s15"`, `ticketRef`, and updated `links.trace_report_path` / body references match new locations; `stepsCompleted`, `lastStep`, `lastSaved`, `collectionStatus` / `collection_status` (`SUPERSEDED`), `gate_status` (`SUPERSEDED`), `coverage`, `tests`, and `rationale` equal the backup copies.
5. **In-progress checkpoint resume:** N/A (PASS) — The migrated Trace run completed all 5 steps (`lastStep: 'step-05-gate-decision'`); no in-progress checkpoints existed.
6. **Verbatim citations & `resolvedSources`:** PASS — `inputDocuments`, `oracleSources`, and `oracle.sources` are byte-identical to the backup; all 6 citation rows are marked `resolved` and every target file exists on disk.
7. **Preserved conflict files:** N/A (PASS) — Zero conflicts occurred; no `migration-tea-v7-preserved/` files were required.
8. **Idempotency & resume safety:** PASS — `migration-tea-v7.md` is now `status: done` with 0 unresolved sets and 0 remaining pre-v7 story outputs under `_bmad-output/test-artifacts/`; re-running detects completion and changes no files.
9. **Backup completeness:** PASS — `.tea-v7-migration-backup-20261207-2308/` holds all 8 files that existed under `_bmad-output/test-artifacts/` before the migration (3 Trace files + 5 runtime evidence files).
