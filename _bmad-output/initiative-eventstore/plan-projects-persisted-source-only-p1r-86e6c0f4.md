---
title: Recapture persisted P1R on frozen Projects 86e6c0f4
type: chore
ticket: ''
created: '2026-12-08'
status: built
baseline_revision: 0100c9fe9129622860929b68b86d75cbe5b4cfd8
route: oneshot
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad-output/initiative-eventstore/plan-projects-persisted-source-only-p1r.md
  - ../projects/_bmad-output/planning-artifacts/architecture/solution-design-story-7-1-main-qualification.md
  - ../projects/tools/qualification/selections/2026-12-08-dapr-runtime-1193.json
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

The persisted P1R packet for Projects `d826a810` is exact to the former source anchor. Recapture it with the unchanged fixture and runtime on frozen Projects `86e6c0f48c80ea1ec7e85860a69b2365a131aacc`. The full root map must match the historical preflight except for Platform `21de2beb1fc2980813f5781ac5d3a0e530300ba3` and FrontComposer `6bcd004a65a90f51f23a99f73fc32264030f6777`. The Platform-selected Builds catalog must bind `b8ef4c255318e08d0d18515541ce93885983cb74` and SHA-256 `4448f2fdf4c5eb926f526749ee21d47269a721d04dadebdcf261579e65750379` independently of the unchanged Projects Builds catalog and runtime archive source.

Success is a fresh outside-scratch candidate with a matching standalone audit, measured case and assertion counts, and exact evidence digests. If a gate fails, retain the exact blocker. Leave `d826a810-attempt-04` untouched. Do not accept the result, update Projects pins or authority, or start Story 7.1.

</frozen-after-approval>

## Implementation Notes

- One-shot applies because the runner and auditor pin changes, historical-map delta check, and focused regression tests are under 100 changed code lines. Evidence identity is consequential, so this also requires the full native campaign and independent audit.
- The materializer compares the complete successor tree to the immutable historical preflight map with the two reviewed gitlink replacements. The standalone auditor pins the full successor map and catalog independently. The product, overlays, case map and runtime identities remain unchanged.
- The test command passed 26 tests. Campaign `p1r-source-only-86e6c0f4-attempt-01` exited 0 with 104 cases (100 supported, two containment, two refusal), 17,953 assertions, and 159 catalog profiles. Native verification required zero failures and skips. The existing private-engine and scratch checks confirmed both layers of owned cleanup and an unchanged sentinel.
- The [candidate](../implementation-artifacts/evidence/p1r-source-only-86e6c0f4-attempt-01/candidate-result.json) and [independent audit](../implementation-artifacts/evidence/p1r-source-only-86e6c0f4-attempt-01/independent-audit.json) matched byte for byte, SHA-256 `a47d1d82744c1b42fee20d135059b2ae71ca3347c52a48b992e7c13f9a0b7ba6`. The [evidenceSha256 map](../implementation-artifacts/evidence/p1r-source-only-86e6c0f4-attempt-01/evidence-sha256.json) contains 30 exact artifact digests. Owner acceptance remains pending.
- Before and after the campaign, the retained attempt-04 sorted file-hash inventory had SHA-256 `717f6fc1786957a17abee549136511c47c68161428977d6196d5156b39629435`. Projects HEAD, working tree, selection, authority and root gitlinks were unchanged.

## Plan Change Log

## Review Triage Log

- Medium, patched. The unit tests could miss an unchanged or nonmaterialized gitlink drift. The audit test now states all 14 expected pins independently, and the materializer test checks drift, addition, and removal, including the package-mode EventStore gitlink. All 26 tests passed again and the post-review audit was byte-identical.
- Medium, deferred as existing packet-format hardening. The auditor verifies the source and catalogs separately from the native invocation and its builds. It has no common run receipt that would reject a mixed packet assembled from otherwise valid separate runs. The fresh campaign did not reuse native evidence. It produced its own invocation and observation digests, distinct from attempt 04.
- Medium, deferred as existing packet-format hardening. `evidenceSha256` covers its 30 listed files, with separate top-level invocation and NDJSON digests. Not every nested cleanup or control-plane witness read by the audit is included in that map. The requested recapture preserves the existing packet format and verifies the exact listed digests.

## Verification

- `run-with-temp python3 -B -m unittest discover -s tools/p1r-source-qualification -p 'test_*.py'` — all focused tooling tests pass.
- `run-with-temp bash tools/p1r-source-qualification/run.sh 86e6c0f48c80ea1ec7e85860a69b2365a131aacc "$evidence"` — a fresh private source-only campaign retains native and cleanup receipts.
- `python3 -B tools/p1r-source-qualification/audit.py "$evidence" --output "$evidence/independent-audit.json"` followed by `cmp "$evidence/candidate-result.json" "$evidence/independent-audit.json"` — exact match with owner acceptance pending.
- Compare the historical packet's sorted file-hash inventory and Projects authority/pins before and after the campaign.
