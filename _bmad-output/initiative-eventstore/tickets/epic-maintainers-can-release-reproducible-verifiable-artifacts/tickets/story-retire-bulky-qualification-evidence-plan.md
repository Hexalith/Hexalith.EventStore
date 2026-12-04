---
ticket: 23
status: done
type: feature
v6_key: 3-23-retire-bulky-qualification-evidence
---

# Retire Bulky Qualification Evidence

The v6 board recorded this state but had no matching build record. This placeholder does not certify implementation beyond that board state.


## Migrated epic acceptance criteria

1. Create a bounded retirement manifest listing the exact paths, sizes, original hashes and commit identities, consuming readers, retained small fixtures, external artifact identities, and reason. Group repeated paths by shared artifact identity while preserving logical attempt identities and original outcomes. Keep a compact one-to-one path mapping for removed paths; externalize an oversized detailed inventory behind its own verified reference.
2. Amend preservation/frozen storage obligations through the dated owner process. Preserve original receipts and subjects; append a migration record. Do not regenerate or repin historical evidence to make it appear unchanged.
3. Upload or identify durable acceptance-relevant bytes and verify retrieval from a clean environment. Historical Git objects may be the explicitly selected source for legacy checks only when availability and verification are demonstrated; a shallow/default checkout cannot silently assume those objects exist.
4. Move content needed for ordinary unit tests into bounded offline fixtures with the same positive and hostile cases. Exact-historical-byte tests use explicit verified materialization. OQ8 directories remain outside the initial removal set unless this work proves their migration safe.
5. Remove the enumerated tracked output using `git rm` in its owning repository after dependent checks pass. Preserve any needed local diagnostic copy outside the checkout first. Do not run a blanket evidence deletion, history rewrite, object-store cleanup, or nested submodule update.
6. Re-run the affected tests and evidence validators on the post-removal candidate in a clean checkout using the approved external retrieval path. Report pre/post tracked bytes, remaining oversized files, removed duplicate checkout bytes, and unresolved consumers. Update owner-approved root-declared submodule pointers in a later owning-repository change; never sweep other workspaces recursively.

**Current reconciliation (2026-10-21):** Backlog. Approved as the second EventStore storage work package. No file deletion, fixture migration or artifact upload is claimed by this planning update. Git history remains intact; report measured current-tree savings only after the enumerated removals pass their dependent checks.

**Current reconciliation (2026-10-23):** Done — superseded by the [evidence-storage simplification spec](../../../../implementation-artifacts/spec-evidence-storage-simplification.md), which removed all committed evidence together with the validators, seals and closure tests that only re-verified it, instead of a manifest-driven migration. Rewriting `main` history to reclaim the stored bytes is a separate, explicitly confirmed owner step.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R12 — FR36 in the approved v6 planning sources.
- R17 — NFR10 in the approved v6 planning sources.
- R18 — NFR11 in the approved v6 planning sources.
- R21 — NFR16 in the approved v6 planning sources.
