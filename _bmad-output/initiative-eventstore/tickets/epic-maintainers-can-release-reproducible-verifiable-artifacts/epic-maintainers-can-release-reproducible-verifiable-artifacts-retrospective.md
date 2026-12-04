---
epic: epic-maintainers-can-release-reproducible-verifiable-artifacts
title: Maintainers Can Release Reproducible, Verifiable Artifacts — retrospective
---

# Retrospective

## Source: epic-3-retro-2026-09-07.md

# Epic 3 Retrospective: Maintainers Can Release Reproducible, Verifiable Artifacts

Project: eventstore
Date: 2026-09-07
Facilitator: bmad-retrospective (interactive)
Project Lead: Administrator

Every finding below carries a source reference. Claims that could not be tied to a file,
line, commit, or command result were dropped.

## Epic summary

**Epic.** Epic 3 — "Maintainers Can Release Reproducible, Verifiable Artifacts"
(`_bmad-output/planning-artifacts/epics.md:1974`). Selected from the invocation argument
(`/bmad-retrospective epic 3`), not auto-detected.

**Completeness gate.**
`sprint_status.py detect-epic --epic 3` returned `story_count: 15`, `pending_stories: []`,
`retro_key: epic-3-retrospective`, `retro_status: optional`. That empty list is **not**
evidence of a complete epic: the epic declares **sixteen** stories and the sixteenth was
never added to `sprint-status.yaml` (finding AGG-1). No unfinished-story confirmation was
requested from the user, because the script had none to report.

**Stories.** 15 tracked keys, all `done` (`sprint-status.yaml:92-106`); `epic-3` itself is
still `in-progress` (`sprint-status.yaml:91`). Story 3.16 is untracked.

**Diff range.** `87ac4450..9a20c059` — earliest recorded epic-3 story baseline
(`3-2-harden-dapr-etag-timeout-for-integration-conditions.md` frontmatter `baseline_commit`,
2026-07-08) through the last commit touching an epic-3-owned test
(`9a20c059`, 2026-09-06). Measured with
`git_evidence.py --range 87ac4450..9a20c059`: **739 commits**, 47 merges (43 measured — 4
merges unmeasured), 5,487 files, +1,019,788 / -318,828 lines.

**The range is not epic-3-exclusive and its aggregate churn must not be read as epic-3
delivery.** Epics 1, 2, 4 and 5 ran concurrently across the same window
(`sprint-status.yaml:109-140`). Where an aggregate number below is epic-3-specific it was
recomputed over the **48 non-merge commits whose subjects name an epic-3 story** (187
distinct files); those are labelled *attributed*. Range-wide numbers are labelled *range*.

**Evidence inventory.**

| Input | Status |
|-------|--------|
| Epic spec with declared acceptance criteria | Available — `epics.md:1974-2880`, Given/When/Then ACs per story. Verdict is **declared**, not profiled. |
| Epic context | Available — `_bmad-output/implementation-artifacts/epic-3-context.md` |
| Story artifacts | **Partial** — see AGG-5. No artifact for story 3.8; 3.7 only under its pre-split name; 3.16 only as an untracked chore spec. |
| Sprint status | Available — `_bmad-output/implementation-artifacts/sprint-status.yaml` |
| Diff range and per-story commits | Available — `git_evidence.py`, range above |
| Previous retrospective | Available — `epic-2-retro-2026-07-07.md` (and `epic-1-retro-2026-07-07.md`) |
| Deferred-work ledger | Available — `deferred-work.md`, 497 `DW-` entries |
| Session logs | **Absent** — no conversation records for epic-3 stories were found in the repository. Process-lesson analysis is therefore derived from committed artifacts only, and no claim below rests on what a session "intended". |

## Findings

Grouped by aggregate view. Disposition and upstream lesson are given per finding.

### AGG-1 — BLOCKING — Story 3.16 belongs to Epic 3 but was never tracked, so the completeness gate could not see it

**Source.** `_bmad-output/planning-artifacts/epics.md:2809` declares
`### Story 3.16: Latest-Compatible Dependency And Root Submodule Refresh`, with eight
Given/When/Then acceptance criteria through line 2879, closed by the explicit marker at
`epics.md:2880`: `<!-- Epic 3 story set includes the approved Story 3.16 maintenance
follow-up. -->`. `epic-3-context.md:19` lists it in the epic's story set, and
`epic-3-context.md:54` states the closure rule outright: *"Epic 3 stays open until positive
Story 3.15 parity and all other Epic 3 stories, including 3.16, complete."*
`sprint-status.yaml:91-107` contains no `3-16-*` key. `git log --all --grep` for `3.16`/`3-16`
matches only the semantic-release version commits `6f820987` and `4914d301`
(`chore(release): 3.16.0/3.16.1`), which are unrelated.

**Consequence.** `detect-epic --epic 3` reported `story_count: 15, pending_stories: []`. An
untracked story is indistinguishable from a finished one to every machine consumer — the
retro gate, sprint planning's open-work view, and any epic gate keying off the epic block.

**Related.** Work in 3.16's problem space *was* executed on 2026-09-06, off-book, as an
ad-hoc chore spec: `_bmad-output/implementation-artifacts/spec-update-all-hexalith-packages-to-latest.md`
(`status: 'done'`, `type: 'chore'`, `route: 'dispatch'`, `baseline_commit: b869bc26`),
landing through `41b740c7`, `c00ef1b3`, `7b7f8764`, `387200b9` and `623f5fba`. Its declared
scope is materially narrower than Story 3.16's: it covers "14 of the shared catalog's 72
`Hexalith.*` entries" plus root gitlink alignment, and explicitly states **"Never: Upgrade
non-Hexalith dependencies, .NET, or Aspire"**. Story 3.16's AC set requires the opposite —
`epics.md:2820` records "43 stable-pin and four prerelease-channel candidates across 15 audit
families", and `epics.md:2849` requires compatibility proof for
`Microsoft.OpenApi 3.x, xUnit 4.x, Roslyn 5.9, Aspire 13.5`. The chore run therefore does
**not** satisfy 3.16 and must not be recorded as satisfying it.

**Disposition.** Fix now (proposed — human applies).
**Upstream lesson.** A story added to `epics.md` after the sprint file was generated never
reaches `sprint-status.yaml`. Nothing in the loop reconciles the two, and the retro gate
trusts the sprint file alone.

### AGG-2 — BLOCKING — Story 3.15 is `done`, but its parity packet fails closed at 0 of 3 receipts

**Source.** `sprint-status.yaml:106` — `3-15-corrected-deployed-runtime-parity-closure: done`.
The story's own artifact contradicts it:
`_bmad-output/implementation-artifacts/3-15-corrected-deployed-runtime-parity-closure.md:3-8`
— *"**The packet fails closed at 0 of 3 receipts.** … Collecting three fresh receipts on issue
`#352` remains an **Ask First** owner action and was **not** performed. Deployed-runtime
parity is **unavailable**; no identity is selected."*

**Verified by execution** (not by reading):

```
$ python3 tools/validate-corrected-deployed-runtime-parity.py \
    _bmad-output/implementation-artifacts/evidence/story-3-15/f343bb0153e9cdcb8b12ec10153813072f5ad38d/closure.json \
    --packet-root _bmad-output/implementation-artifacts/evidence/story-3-15/f343bb0153e9cdcb8b12ec10153813072f5ad38d
[corrected-deployed-runtime-parity] fail: exactly three packet-bound receipts are required; rerun: ...
$ echo $?
1
```

**Consequence.** `epic-3-context.md:54` makes positive Story 3.15 parity the epic's closure
condition, and the same paragraph binds FR36: *"FR36 is complete only when Epic 1
source/package parity and this epic's positive deployed-runtime parity both close under
distinct gates."* The epic's central deliverable — a proven deployed-runtime lineage — is
not established. The story artifact is honest; the sprint-status row is not.

**Disposition.** Fix now (proposed). Either collect the three owner receipts on issue #352
and re-run the assembler, or move `3-15` off `done` to reflect the fail-closed state.
**Upstream lesson.** `done` was applied to a story whose own acceptance verifier exits 1.
Nothing gates the status transition on the story's declared verifier.

### AGG-3 — HIGH — `Contracts.Tests` is red at HEAD; the breakage is in Story 3.15's own guard, introduced by the HEAD commit

**Source.** Executed at HEAD (`d45206f7`, 2026-09-07):

```
$ ./tests/Hexalith.EventStore.Contracts.Tests/bin/Release/net10.0/Hexalith.EventStore.Contracts.Tests
Total: 1942, Errors: 0, Failed: 2, Skipped: 0
```

Both failures:

1. `CorrectedDeployedRuntimeParityClosureTests.SubjectRestatingSurfacesNameTheCurrentSubject(relativePath: "_bmad-output/implementation-artifacts/sprint-status.yaml")`
   — `CorrectedDeployedRuntimeParityClosureTests.cs:2815`. Expected `sprint-status.yaml` to
   contain the current Story 3.15 subject `a5c07d178412d8fbac72ec660a3c0a94826a823f7376c61e0e7b98ea554c3448`; it does not.
2. `ProofPacketValidatorIntegrityTests.PacketAuthorizingSprintTransformMatchesNestedBlockerComments`
   — `ProofPacketValidatorIntegrityTests.cs:296`. Expected the Story 1.20 closure comment
   line exactly once; found zero.

**Cause, verified in the diff.** HEAD commit `d45206f7` — *"fix: remove outdated comments and
streamline development status in sprint-status.yaml"* — deletes the comment blocks both
guards bind to, including the exact line
`# Story 1.20 owner-approved parity closure is complete; authorizing commit C`
(`git show d45206f7 -- _bmad-output/implementation-artifacts/sprint-status.yaml`). The commit
message frames the deletion as removing "outdated comments"; the comments were load-bearing
assertions.

**Disposition.** Fix now (proposed). This is a live red build, not a historical artifact.
**Upstream lesson.** Epic 3's governance design binds guards to *comment text inside a
generated status file*. That coupling is invisible to anyone editing the file for
readability, and the guard names give no hint that a comment is a contract.

### AGG-4 — HIGH — Commit-subject attribution is unusable as story provenance

**Source.** `git_evidence.py` over `87ac4450..9a20c059`: 739 commits, of which **61** name any
epic-3 story in the subject (48 non-merge, 13 merge). Per-story subject counts:

| Story | Commits naming it | Story | Commits naming it |
|-------|------------------|-------|------------------|
| 3.13 | 26 | 3.6 | 3 |
| 3.15 | 6  | 3.4 | 2 |
| 3.1  | 8  | 3.11 | 2 |
| 3.12 | 5  | 3.3 | 1 |
| 3.14 | 5  | **3.2, 3.7, 3.8, 3.9, 3.10, 3.16** | **0** |

Six of sixteen stories have **zero** commits naming them. Their production changes exist but
are untraceable from history: Story 3.2's DAPR ETag work landed as `d4409ffd`
(2026-07-29, *"fix: enhance DaprETagService timeout handling and testing"*) and Story 3.4's
as `59301827` (2026-07-30, *"test(aspire): pin security resource naming"*) — neither names
its story.

**Corollary — do not misread the attributed churn.** The 48 attributed non-merge commits touch
**zero files under `src/`**. That is a measurement of the attribution gap, not of the epic:
stories 3.2, 3.4 and 3.5 demonstrably changed production source, in commits whose subjects
never named them. Any future analysis that reconstructs epic scope from commit subjects will
understate this epic's product-code delta as nil.

**Disposition.** Defer (process change, not a code fix).
**Upstream lesson.** Story keys exist in `sprint-status.yaml` and in artifact frontmatter but
are not required in commit subjects, and commitlint enforces Conventional Commits without
enforcing a story reference.

### AGG-5 — MEDIUM — The story-artifact inventory is incoherent: three naming conventions, one story with no artifact, one stale duplicate

**Source.** `ls _bmad-output/implementation-artifacts/`:

- **No artifact exists for `3-8-workflow-reference-and-validation-safety`.** The key appears
  only at `sprint-status.yaml:99` and in `epics.md:2360`. Nothing under
  `_bmad-output/` carries the slug (`grep -rl "workflow-reference-and-validation-safety"`
  returns `sprint-status.yaml` alone).
- **Story 3.7's artifact carries its pre-split name.**
  `spec-3-7-shared-ci-cd-security-gates-and-supply-chain-backlog.md`, while the tracked key is
  `3-7-shared-workflow-caller-migration` and `epics.md:2316` records the split.
- **A stale renumbered twin is still tracked.**
  `3-8-generated-api-dapr-aspire-smoke-preflight.md` (created 2026-07-05, no `story_key`, no
  `status`) sits beside `3-10-generated-api-dapr-aspire-smoke-preflight.md` (`story_key`,
  `status: done`) — same title, and `epics.md:2484` confirms 3.10 was "reissued from historical
  Story 3.8". The old file was never archived.
- **Three conventions coexist**: `<id>-<slug>.md` (3-1, 3-2, 3-3, 3-5, 3-9, 3-10, 3-12, 3-13,
  3-14, 3-15), `spec-<id>-<slug>.md` (3-4, 3-6, 3-7, 3-11, 3-13, 3-14, 3-15), and an untracked
  `spec-<slug>.md` (3.16's chore spec). Stories 3.13, 3.14 and 3.15 have **both** forms.
- **Frontmatter is not uniform.** 3-9 and 3-10 carry `status`; 3-1/3-2/3-3/3-5/3-12/3-13 carry
  `baseline_commit` but no `status`; 3-14 and 3-15 have **no frontmatter at all**. A
  stories-mode reader that keys off `status` would classify most of this epic as unknown.

**Disposition.** Fix now for the missing 3.8 artifact and the stale 3-8 twin; defer the
convention unification.
**Upstream lesson.** Two renumberings (`story-id-migration-2026-07-15.md`,
`story-id-migration-2026-08-01.md`) moved keys without moving, archiving, or rewriting the
artifacts they named.

### AGG-6 — MEDIUM — Renumbering left three prior action items pointing at a key that now means a different story

**Source.** `sprint-status.yaml` `action_items` — three entries (epic `D`, epic `1`, epic `2`)
close the DAPR/Aspire smoke-preflight action with the note *"tracked as Story 3.8"* and
*"Closed by Story 3.8: scripts/generated-api-smoke-preflight.sh"*. That work is now Story
**3.10** (`epics.md:2484`); key `3-8` today means *workflow reference and validation safety*
(`sprint-status.yaml:99`). The referenced script does exist
(`scripts/generated-api-smoke-preflight.sh`, 37,682 bytes), so the *work* landed — only the
pointer is wrong.

**Disposition.** Fix now (proposed — a note correction, no behavior change).
**Upstream lesson.** Same as AGG-5: renumbering had no reference-rewrite step.

### AGG-7 — MEDIUM — God-file growth in the packaging governance suite

**Source.** `wc -l tests/Hexalith.EventStore.Contracts.Tests/Packaging/*.cs` — 19 files,
30,608 lines total:

| File | Lines | Attributed churn in range |
|------|-------|---------------------------|
| `DeployedRuntimeParityClosureTests.cs` | 10,279 | +3,983 / -398 over 16 commits |
| `CorrectedDeployedRuntimeParityClosureTests.cs` | 4,815 | +1,788 / -247 over 3 commits |
| `Oq8PlatformClosureTests.cs` | 4,519 | (Epic 4) |
| `ReleasePackageManifestTests.cs` | 2,053 | — |
| `CorrectiveOciProvenanceReleaseTests.cs` | 1,893 | +664 / -80 over 2 commits |

The top three files are 64% of the directory. `DeployedRuntimeParityClosureTests.cs` alone is
larger than the other sixteen non-top-3 files combined. The range-wide figure for that file is
+15,914 / -1,080 across 27 commits — it was rewritten repeatedly rather than extended.

**Disposition.** Defer.
**Upstream lesson.** Each parity story added a new monolithic guard class rather than a shared
fixture plus per-story cases, so every review pass grew the same file.

### AGG-8 — MEDIUM — Two independent implementations of the "platform-owned, versioned evidence codec"

**Source.** `tools/deployed_runtime_parity_handlers/v1.py` (1,139 lines) and
`tools/release_evidence_handlers/v3.py` (1,055 lines) share **11** top-level function names of
29 and 26 respectively: `canonical_bytes`, `canonical_sha`, `validate_identity`,
`validate_packet_files`, `validate_release_manifest`, `load_json_bytes`, `_digest`,
`_exact_object`, `_pairs`, `_positive_integer`, `_sha`.

`epic-3-context.md` (Technical Decisions) declares a single authority: *"The platform-owned,
versioned evidence codec emits the canonical bytes used for hashing; verifiers do not
reserialize them."* Two parallel `canonical_bytes`/`canonical_sha` implementations are a
divergence risk against exactly that invariant — a change to one silently re-defines
canonical bytes for one packet family only.

**Disposition.** Defer (with a named risk). Project memory records that `v3.py` is pinned by
Story 3.15 and must not be edited, so consolidation needs its own authorized story.
**Upstream lesson.** The "one codec" decision was recorded in context prose but never enforced
by a test or an import boundary.

### AGG-9 — LOW — `epic-3` is still `in-progress` with every tracked story `done`

**Source.** `sprint-status.yaml:91` vs `:92-106`. Consistent with AGG-1 and AGG-2 being
genuinely open, but the file records no reason, so a reader cannot tell a deliberate hold from
a forgotten transition. Epics 2, 4 and 5 carry the same `in-progress` value
(`sprint-status.yaml:76, 109, 129`) — epic 2 even though its retro is `done` — so the field
carries no information in this project.

**Disposition.** Accept as-is; reconcile once AGG-1 and AGG-2 close.

### AGG-10 — OBSERVATION — Review transcripts were committed as repository content

**Source.** Range-wide per-file churn:
`_bmad-output/implementation-artifacts/evidence/story-3-13/_review-diff-2026-08-09.txt`
+90,729 / -90,729 over 2 commits; `_review-diff-2026-08-09-loop10.txt` +59,449 / -59,449;
`_review-content-2026-08-09.txt` +9,016 / -9,016; `_review-content-2026-08-09-loop10.txt`
+8,573 / -8,573; `_review-diff-2026-08-08.txt` +7,217 / -7,217;
`_review-content-2026-08-08.txt` +7,094 / -7,094;
`review-child-prompt-3-13-chunk1-blind-hunter.md` +5,477 / -5,477. Each was added and later
deleted in full — roughly 188,000 added lines of review transcript, all from Story 3.13.

Not a defect; recorded so a future reader does not mistake this for product churn, and so the
practice is a deliberate choice rather than an accident.

**Disposition.** Accept as-is.

### AGG-11 — MEDIUM — Story 3.8's spec pins a Builds commit the release caller no longer uses

**Source.** `epics.md:2372` (Story 3.8, Historical reconciliation) states: *"the production
release caller and `builds-execution-sha` are locked together at exact Builds commit
`f75daebd4c522c081a6f62e274cf25e07971de69`."* The live caller pins a different commit at both
sites — `.github/workflows/release.yml:115` (`uses: Hexalith/Hexalith.Builds/.github/workflows/domain-release.yml@22a578b5...`)
and `:122` (`builds-execution-sha: 22a578b576a515d2af214fe81859447fffc97981`) — and the
governance test agrees: `ContainerPublishingGovernanceTests.cs:15`,
`private const string ApprovedBuildsReleaseSha = "22a578b576a515d2af214fe81859447fffc97981";`.
`grep -rn f75daebd .github/` returns nothing.

The rotation is documented, but only in a *different* story's artifact:
`3-14-corrective-oci-provenance-release.md` records the chain `a07078ad…` (executed by the
corrective release) → `63409393…` (set while unpublished on the Builds remote, so a dispatch
could not have resolved it) → `22a578b5…` (2026-08-26). Story 3.8's own spec was never updated.

**Consequence.** The spec and the enforced value disagree. A reader reconciling Story 3.8
against the repository would conclude the pin had regressed. The test is the truth here; the
spec is stale.

**Disposition.** Fix now (proposed — a spec correction, no behavior change).
**Upstream lesson.** The pin is asserted in three places (workflow `uses:`, workflow input,
test constant) and narrated in a fourth (the story spec). Only the first three move together.

### Diff-scope review

Review was **narrowed** and the narrowing is recorded. The range `87ac4450..9a20c059` spans
739 commits and 5,487 files across four concurrent epics; reviewing it whole would review
epics 1, 2, 4 and 5. The staged diff was therefore restricted to Epic 3's actual code surface —
3,238 diff lines over eight files:

```
tools/assemble-corrected-deployed-runtime-parity.py       (481 lines,  7 commits in range)
tools/capture-corrected-deployed-runtime-parity-smokes.py (409 lines,  6 commits)
tools/deployed_runtime_parity_handlers/v1.py             (1139 lines,  8 commits)
tools/release_evidence_codec.py                            (11 lines,  6 commits)
tools/validate-corrected-deployed-runtime-parity.py       (326 lines,  8 commits)
tools/validate-corrective-release-evidence.py             (268 lines, 13 commits)
.github/workflows/release.yml                             (140 lines, 20 commits)
.github/workflows/ci.yml                                  (179 lines, 11 commits)
```

Everything outside those eight files was **not** reviewed at code level: the C# packaging
governance suite (30,608 lines), `tools/validate-oq8-platform-evidence.py` (Epic 4-owned), and
all evidence artifacts. Three lenses ran — adversarial, edge-case-hunter, verification-gap —
weighted to the 3.13/3.14/3.15 boundaries per the retro's brief.

**Verification status.** Phase 4 requires re-checking a lens finding against its primary source
before routing it. Findings marked **[verified]** below were re-opened in the repository by this
retro and hold. Findings marked **[reported]** carry a checkable source but were not
independently re-run here; they are recorded, not routed into action items on their own.
Overlap between lenses is kept, not deduped — two lenses independently reaching the same defect
is signal.

#### Verified findings

These were re-checked against the files and hold. Line numbers below are this retro's, and
supersede a lens's where they differed.

**DSR-1 [verified] — `deployed_runtime_parity` is a constant, not a verdict.**
`assemble-corrected-deployed-runtime-parity.py:324` writes the literal
`"deployed_runtime_parity": "available"`; `deployed_runtime_parity_handlers/v1.py:401` expects
that literal in `_expected_subject`, `:437` lists it as a required key, and `:599` is the guard
`document["deployed_runtime_parity"] != "available"`. The schema has no representable
"unavailable" verdict, so the guard **cannot fail on any packet this producer emits**. The
team saw the unconditional write — `assemble:277` carries the comment about it — and hardened
only the smoke precondition, leaving the field constant. *Green by construction.*

**DSR-2 [verified] — `observed_runtime_platform` observes image metadata, not a runtime.**
`capture-corrected-deployed-runtime-parity-smokes.py:258` reads
`docker image inspect --format {{.Os}}/{{.Architecture}}` and `:300` records it as
`observed_runtime_platform`; `v1.py:804` then asserts
`item["observed_runtime_platform"] != item["platform"]`. Both sides derive from the image's own
declared metadata after `docker pull --platform` already selected it, so the comparison is an
artifact validating its own claim. The one field that makes this deployed-**runtime** parity
rather than registry-metadata parity is decorative. *Green by construction.*

**DSR-3 [verified] — the producing codec and the validating codec are different programs.**
The frozen Story 3.14 packet declares its producer as
`successful/tools/release_evidence_codec.py`, sha `814502bd…`, **41,113 bytes**
(`evidence/story-3-14/f343bb01…/release-identity.json`, `codec.codec`). The live handler that
revalidates it is `tools/release_evidence_handlers/v3.py`, sha `b1a17562…`, **48,654 bytes**.
`v3.py:15` declares `EXPECTED_PACKET_CODEC_SHA256 = "814502bd…"` and `:216` checks the packet's
declared digest against that literal — so the check compares the packet's claim to a constant
living inside the drifted file. `validate-corrective-release-evidence.py:26,203` then compares
that constant to *another* repo-authored constant. Nothing anywhere compares producing bytes to
validating bytes.

**DSR-4 [verified] — the retained verifier's digest is never pinned, only its path.**
`v3.py:216-218` pins `codec_binding["sha256"]` against `EXPECTED_PACKET_CODEC_SHA256` but for
the verifier checks only `verifier_binding["file"] != RETAINED_VERIFIER_FILE`. There is no
`EXPECTED_PACKET_VERIFIER_SHA256`. The retained verifier bytes are self-consistent but
unreviewed.

**DSR-5 [verified] — the assembler's "executing from the repository" guard is tautological.**
`assemble-corrected-deployed-runtime-parity.py:113` defines
`repository_root() = Path(__file__).resolve().parents[1]`, and `executing_assembler_path`
(`:117-129`) then asserts `Path(__file__).resolve() == (root / v1.ASSEMBLER_FILE).resolve()`.
Both sides derive from `__file__`, so the identity holds for **any** copy of the script in any
directory named `tools`. Its own docstring claims it catches "a copy executed from elsewhere";
it catches only a rename or a move out of `tools/`. *Green by construction.*

**DSR-6 [verified] — `canonical_bytes` is not one function.**
`v1.py:225` and `capture…smokes.py:60` both pass `allow_nan=False`;
`release_evidence_handlers/v3.py` passes it **nowhere** (`grep -n allow_nan` returns no hit in
that file). A document containing `NaN`/`Infinity` therefore round-trips unchanged through v3's
canonical-bytes identity check while making v1 raise. This is the concrete divergence behind
AGG-8: "canonical" means two different things inside one trust chain.

**DSR-7 [verified] — `tools/release_evidence_codec.py` is an unpinned star-import facade.**
The 11-line file re-exports v3 via `from …release_evidence_handlers.v3 import *` inside a broad
`except ImportError`. Consequences, all checked: `import *` drops every `_`-prefixed helper
despite the docstring's claim that direct importers "keep their historical API"; there is no
`__all__`; the broad `except` would misdiagnose an `ImportError` raised *inside* v3 as a layout
problem; and the file appears in **neither** `validate-corrective-release-evidence.py`'s
`HANDLER_FILE_SHA256` nor `validate-corrected-deployed-runtime-parity.py`'s
`IMPORT_PATH_FILE_SHA256`, so importing through it executes v3 with no digest pin at all.

**DSR-8 [verified] — the release gate has a one-checkbox downgrade to a message linter.**
`release.yml:9` declares a `bypass-validation` dispatch input; `:36` reads it and `:48` sets
`source_ci_workflow="commitlint.yml"`. `commitlint.yml` builds and tests nothing. With that box
ticked, publication to NuGet and the container registry proceeds on a commit-message lint as
its source proof. Nothing restricts who may set it or requires CI to have also passed. *This is
the input that project memory records as intended for removal once
`require-publication-authority` became the opt-in mechanism; it survived.*

**DSR-9 [verified] — the deleted CI test-project manifest gate has no replacement.**
The range deletes the `Validate test project manifest` step from `ci.yml` — the diff shows the
step name, its `find tests -mindepth 2 -maxdepth 2 -name '*.csproj'` enumeration, and its
`CI test manifest is missing or over-declaring test projects.` failure message all removed.
Coverage is now split across `ci.yml`, `advisory-tests.yml` and `integration.yml` with nothing
asserting the union is complete. Checked today: 27 directories under `tests/`, 26 names declared
across the workflows; the two undeclared (`Hexalith.EventStore.ProviderVerification`,
`Hexalith.EventStore.TestSubscriber`) are support projects, so **the union is not currently
violated** — but the gate that would catch the next violation is gone, and a green CI is what
`release.yml` treats as publication proof. *Both the adversarial and edge-case lenses reached
this independently.*

**DSR-10 [verified] — the heavyweight container-publish tests run in no workflow.**
`Category=HeavyweightContainerPublish` appears in `.github/` exactly once, as
`--filter-not-trait` at `ci.yml:93`. No workflow runs it with `--filter-trait`, and all seven
workflows were checked. The tests carrying that trait — in
`CorrectiveOciProvenanceReleaseTests.cs`, `ContainerPublishingGovernanceTests.cs` and
`ReleasePackageManifestTests.cs` — are the only ones exercising a real SDK multi-RID publish and
provenance labelling, and they are permanently unexecuted.

**DSR-11 [verified] — the release-gating CI proof comes from a mutable ref.**
`release.yml:115` pins the release caller by SHA (`domain-release.yml@22a578b5…`), but the CI
run it gates on is produced by `ci.yml:18` `domain-ci.yml@main` (as are `ci.yml:148`,
`codeql.yml:20`, `dependency-review.yml:19`, `advisory-tests.yml:40`, `commitlint.yml:19`).
**This is by design** — `epic-3-context.md` states "CI uses shared Hexalith.Builds security
gates through `@main`" — so it is recorded as an accepted deviation with its residual risk
named, not as a defect: Builds `main` moving between two dispatches changes what the release
gate's proof means, with no record in the packet.

**DSR-12 [verified] — `docker inspect` failure is read as "already clean".**
`capture…smokes.py:114-115`: `if inspect.returncode != 0: return True`. A daemon that is down,
or any inspect failure that is not "no such object", is recorded as a successful cleanup, so a
timed-out container and its published port leak while the record claims otherwise.

**DSR-13 [verified] — `curl --max-time` has no lower clamp.**
`capture…smokes.py:238`: `format(min(5.0, curl_budget), ".6f")`. There is no floor, so a
`curl_budget` at or below zero near the deadline emits `--max-time 0.000000`, which disables
curl's own timeout on the final readiness poll.

#### Reported findings (sourced, not independently re-run)

Recorded for the ledger. Each carries a file:line a reader can open; none is routed into an
action item on its own evidence.

| # | Lens | Location | Issue |
|---|------|----------|-------|
| DSR-14 | adversarial | `release.yml:66-74` vs `:96,119` | Live-main-tip check runs in the unprotected `verify-source` job; nothing re-asserts it after the `production` environment approval — TOCTOU on the approval wait. |
| DSR-15 | adversarial | `release.yml:98-114` | The file's own comment states the legacy job inherits `attestations: write` + `id-token: write` "without using them … a real widening of the production job's token". |
| DSR-16 | adversarial | `assemble…py:179` vs `:281,:293,:378` | Packet files are written before the smoke-pass refusal; `main()` restores only `closure.json`, and only on verifier spawn/timeout failure. A failed assembly mutates hash-bound evidence. |
| DSR-17 | adversarial | `assemble…py:171-179`, `v1.py:845-860` | The owner-role registry is generated from `v1.EXPECTED_IDENTITIES`/`REQUIRED_ROLES` and then verified against those same constants, yet bound into the subject as independent authority. |
| DSR-18 | adversarial | `v1.py:106-127` | The externally authenticated authority comment names `reviewer-roster.json`; the artifact it authorizes is `registry/owner-role-registry.json`. The code accepts the mismatch in a comment. |
| DSR-19 | adversarial | `v1.py:73-83` vs `:971-979` | `REQUIRED_LIMITATIONS` discloses the self-attested Test Architect record but not that both GitHub owner receipts are checked only against packet-retained copies, never fetched live. |
| DSR-20 | adversarial | `v1.py:691-693` vs `v3.py:996-1003` | v1's `_validate_oci` drops the three descriptor assertions v3 makes (digest, size, mediaType); index→child linkage survives only transitively. A 3.14/3.15 boundary defect. |
| DSR-21 | adversarial | `v1.py:699`, `v3.py:117-124` | v1 reads predecessor OCI bytes with a raw `read_bytes()`, bypassing its own traversal guard; v3's `_file_binding` never rejects absolute or `..` paths, unlike v1's `_binding`. |
| DSR-22 | adversarial | `v1.py:762-773,806-818` | Every timing check is an upper bound; no floor and no minimum-attempt semantics, so a record with `started_at == ended_at` passes. |
| DSR-23 | adversarial | `validate-corrected…py:44-56,68-80` | `_verify_dispatch_table` compares two literal collections declared six lines apart in the same file — a typo detector presented as a trust boundary. |
| DSR-24 | edge-case | `v3.py:914-917` (via `v1.py:623`) | A FIFO, socket, or broken symlink in the predecessor packet is not rejected by the packet sweep. |
| DSR-25 | edge-case | `v3.py:411-417` | v3 reads through in-packet symlinks that v1's `_packet_file` rejects — two path-safety regimes in one chain. |
| DSR-26 | edge-case | `validate-corrected…py:38-46` | `release_evidence_codec.py` sits in the trusted `tools/` tree but is absent from `IMPORT_PATH_FILE_SHA256`. |
| DSR-27 | edge-case | `assemble…py:424` (raisers `:185,:217`) | The `except` clause omits `KeyError`/`IndexError`, so a malformed predecessor dies on a raw traceback instead of the fail-closed message. |
| DSR-28 | edge-case | `capture…smokes.py:217-222` | `docker port` emitting more than one host mapping silently uses the last line. |
| DSR-29 | edge-case | `capture…smokes.py:41` | The allowance constant is dead in the producer; only `v1.py:64` is live, so the pinned pair has one live side. |


#### Verification-gap findings

The verification-gap lens ran inside the repository against the governing suite. Its findings
concern whether Epic 3's guards can fail *by observation*. All five below were re-checked here
and hold; line numbers are this retro's.

**VG-1 [verified] — a documentation contract that is a literal tautology, inside a block that
never executes.**
`ContainerPublishingGovernanceTests.cs:1001-1007`:

```csharp
if (ci.Contains("release_evidence_handlers", StringComparison.Ordinal))
{
    ci.ShouldContain("release_evidence_handlers");   // restates the if-condition
    ci.ShouldContain("v4");
    ci.ShouldContain("HANDLER_FILE_SHA256");
    ci.ShouldContain("Category=HeavyweightContainerPublish");
}
```

Checked: `docs/ci.md` contains `release_evidence_handlers` **0** times, `HANDLER_FILE_SHA256`
**0** times, `v4` **0** times. The gate never opens. Three defects compound — the first
assertion restates the condition and cannot fail; `"v4"` names a handler that does not exist
(`ls tools/release_evidence_handlers/` → `__init__.py`, `v3.py`); and `:1006` is the **only**
assertion anywhere that the CI heavyweight-trait exclusion is documented, and it sits inside the
dead block. Net effect: Epic 3's entire trusted-live-handler model is documented nowhere, and
the test written to require that documentation cannot fail. *Directly compounds DSR-10.*

**VG-2 [verified] — the assembler's path guard is exercised only in the one shape that makes it
fire.** This is DSR-5 with the mutation demonstrated. Executed here:

```
/tmp/fake/tools/assemble-corrected-deployed-runtime-parity.py  → root=/tmp/fake   guard passes: True
/tmp/flat/assemble-corrected-deployed-runtime-parity.py        → root=/tmp        guard passes: False
```

`CorrectedDeployedRuntimeParityClosureTests.cs:3946-4004`
(`AssemblerRefusesExecutionOffTheBoundRepositoryPath`) copies the script to a **flat** temp file —
the second shape, the only one the guard catches. A layout-preserving copy runs to completion
with `repository_root()` silently rebased onto the copy, so `assembler_binding`,
`handler_binding`, `capture_binding` and `verifier_binding` in the emitted `closure.json` are
digests of the *copied* tools. The test name and the docstring both claim the opposite.

**VG-3 [verified] — the tests pin the unpinned ref rather than constraining it.**
`ReleasePackageManifestTests.cs:528` and `:712` both assert the literal
`uses: Hexalith/Hexalith.Builds/.github/workflows/domain-ci.yml@main`. So the mutable ref is
*required* by the suite. Contrast `ContainerPublishingGovernanceTests.cs:560-565`, which pins
`domain-release.yml@22a578b5…` and forbids `@main`. The release gate's non-bypass proof is "a
successful push run of `ci.yml` for this exact SHA" (`release.yml:44-46,71-90`), and what that
run executes is defined upstream. A regression that would not be caught: upstream adds
`continue-on-error: true`, or narrows `unit-test-projects` — every EventStore test still reports
green and the release still claims exact-source CI proof. The caller-block assertions
(`ReleasePackageManifestTests.cs:541,714`) inspect only the eight-line caller, never the callee.
*Refines DSR-11: the `@main` choice is declared, but the suite ratifying it is not.*

**VG-4 [verified] — the replacement for the deleted manifest gate is a whole-file substring
scan.** The deleted step compared sets (`diff -u expected discovered`). Its successor,
`ReleasePackageManifestTests.cs:953-984`, computes
`classified = ci.Contains(project) || integration.Contains(project) || advisory.Contains(project) || deferredProjects.Contains(project)`.
Two demonstrated weaknesses: **prefix collision** —
`tests/Hexalith.EventStore.ProviderVerification` (a host, not a test project) is reported
classified only because it is a prefix of the longer `…ProviderVerification.Tests` line at
`ci.yml:43`, so a genuinely orphaned project whose name is a prefix of a declared one is
invisible; and **position blindness** — a project moved from `unit-test-projects:` into a YAML
comment in the same file still satisfies `ci.Contains(project)`. Only
`Server.Tests` and `LoadTests.Tests` are separately pinned inside the job block
(`ReleasePackageManifestTests.cs:531-532`). *Sharpens DSR-9: the gate was not merely deleted,
it was replaced by something weaker that reads as equivalent.*

**VG-5 [verified] — the "producer and verifier cannot drift" test compares a live constant to a
dead one.** `CleanupAllowanceAgreesBetweenVerifierAndCaptureTool`
(`CorrectedDeployedRuntimeParityClosureTests.cs:2883-2907`) regex-extracts and compares two
`TIMESTAMP_TRANSITION_ALLOWANCE_SECONDS` literals, and its doc-comment says "nothing else keeps
the two files in step". But the producer's copy is inert:
`grep -n TIMESTAMP_TRANSITION_ALLOWANCE_SECONDS tools/capture-corrected-deployed-runtime-parity-smokes.py`
returns only line 41, the definition. The verifier's copy is live (`v1.py:64`, used at `:768`
and `:773`). Two matching `5`s stay green while the property they proxy for — that a record the
capture tool actually emits satisfies the verifier's bound — is asserted nowhere.
*Confirms DSR-29 and explains why it matters.*

**VG-6 [verified] — no test can detect semantic divergence between the canonical encoders, only
byte edits.** Each encoder file is SHA-pinned, so an *unauthorised* edit fails closed. But a
deliberate, re-pinned change to one encoder that leaves the others alone passes the whole suite,
because nothing ever compares their outputs. The `allow_nan` split (DSR-6) is that state today:
`v3.load_json_bytes` accepts a JSON `NaN` literal and `v3.canonical_bytes` re-emits it as
canonical, while `v1` raises on the same document.

**VG-7 [verified] — three deferred-work entries anchor into a file that no longer has those
lines.** `deferred-work.md:2678`, `:2687` and `:2696` record
`location: release_evidence_codec.py:69`, `:466` and `:770-790`. That file is now **11 lines**
(the facade of DSR-7); the code those entries describe moved to
`release_evidence_handlers/v3.py`. All three are `status: open`, and two carry a
`decision: 2026-09-06 Keep deferred` — so they were re-affirmed *after* the split, with their
anchors left unfollowable. `DW-360` additionally predates Epic 3's two added encoder copies and
still describes three canonicalisers where there are now four.

**VG-8 [verified] — the suite requires the release-bypass input to exist.**
`ContainerPublishingGovernanceTests.cs:588`: `dispatchInputNames.ShouldBe(["bypass-validation"])`.
The bypass path of DSR-8 is not merely tolerated; removing the input would fail the governance
suite. `ReleaseSourcePreflightFailsClosedAndEmitsSelectedSuccessfulPushProof`
(`ContainerPublishingGovernanceTests.cs:750-834`) runs both modes through one `[Theory]` and
asserts they behave symmetrically, so nothing asserts the bypass path is *narrower* than the
ordinary one. The behaviour is disclosed (`docs/ci.md:196-202`) and intentional; what is missing
is any constraint the tests could hold. This needs an explicit decision, which is why it is
routed as an action item rather than recorded as a defect.

### Consolidation

The three lenses converge on one theme, and it is the same theme this epic's own earlier review
passes kept finding: **guards that are green by construction rather than by observation.**
Seven distinct instances, each verified: DSR-1 (a constant verdict field), DSR-2 (an artifact
validating its own claim), DSR-5 / VG-2 (a self-derived path identity), DSR-17 (a registry
verified against the constants that generated it), DSR-23 (two literals compared six lines
apart), VG-1 (a tautology inside a dead block), VG-5 (a dead constant compared to a live one).

The second theme is the **3.13 / 3.14 / 3.15 boundary**, exactly where the retro brief predicted
it: DSR-3 (producing bytes ≠ validating bytes), DSR-6 / VG-6 (two `canonical_bytes`), DSR-20
(v1 dropped three descriptor assertions v3 makes), DSR-21 (two path-safety regimes), VG-7
(ledger anchors broken by the split). No single story's session saw both sides.

## Behavior verification

Epic 3's runtime surface is release governance tooling and its guards, so "exercising the
changed flows" means running the validators and the suite that gates them. Three things were
run:

1. **Story 3.15 parity verifier** —
   `tools/validate-corrected-deployed-runtime-parity.py` against the packet at
   `evidence/story-3-15/f343bb0153e9cdcb8b12ec10153813072f5ad38d/`.
   **Observed:** fail-closed, exit code **1**, `exactly three packet-bound receipts are
   required`. The story artifact's claim is accurate; the `done` status is not (AGG-2).
2. **`Hexalith.EventStore.Contracts.Tests`** — built `Release` (succeeded, 0 warnings, 0
   errors) and executed directly.
   **Observed:** 1,942 tests, **2 failed**, 0 skipped, 161.9s. Both failures are governance
   guards broken by the HEAD commit (AGG-3).
3. **`dotnet test` on the same project** — reports `Zero tests ran`, exit code 5, both with and
   without `--filter`, while the same assembly run directly executes 1,942 tests. Recorded as
   an observation about the local invocation, not attributed to Epic 3: nothing in the epic's
   diff was shown to cause it, and CI is not affected as far as this retro checked.

Not exercised: an actual release run, container publication, or registry verification. Those
require publication authority the epic explicitly withholds
(`epic-3-context.md`: *"Planning or story completion never authorizes external publication"*),
so no attempt was made.

## Previous-retro follow-through

`epic-2-retro-2026-07-07.md` and `epic-1-retro-2026-07-07.md` both exist, and
`sprint-status.yaml` carries an `action_items` array of **20** entries — 7 from epic `D`, 6
from epic `1`, 7 from epic `2`.

**Every one of the 20 is already `status: done`.** There is no prior action item in any state
other than `done`, so there is no `--set-action-status` transition to propose and none will be
offered. This is a checked result, not an absent one.

Spot-check of the item most load-bearing for Epic 3 — *"Add a local DAPR/Aspire smoke preflight
for generated API proofs"* (epic `D`, and its epic-1 and epic-2 twins): the deliverable exists
at `scripts/generated-api-smoke-preflight.sh` (37,682 bytes, executable). The item landed. Its
closure note points at the wrong story number (AGG-6), which is a pointer defect, not a
delivery defect.

None of the 20 entries carries an `id` — they predate id assignment — so any future transition
must select them by `epic` plus exact `action` text.

## Action items

Every item below is **proposed, not applied**. This retrospective does not run the dev loop and
does not edit the project contract; remediation and spec reconciliations are written up for a
human to execute. Owners are named from the roles this project's prior retros used.

Only findings **verified against their primary source** by this retro are routed. Findings
marked *[reported]* in the diff-scope table are recorded in this document but are not action
items on their own evidence.

### Blocking — the epic cannot be accepted while these stand

**A1. Track Story 3.16, or renegotiate it out of Epic 3.** — *owner: John (Product Manager)*
`epics.md:2809-2880` and `epic-3-context.md:19,54` put Story 3.16 in the epic and make epic
closure conditional on it; `sprint-status.yaml:91-107` has no `3-16-*` key. Either add the key so
the completeness gate can see it, or record an approved scope change removing it from the epic
set. Note that the 2026-09-06 chore spec `spec-update-all-hexalith-packages-to-latest.md` does
**not** satisfy 3.16's acceptance criteria (it excludes non-Hexalith, .NET and Aspire upgrades,
which `epics.md:2849` requires) and must not be recorded as closing it. *Source: AGG-1.*

**A2. Reconcile Story 3.15's `done` status with its fail-closed packet.** — *owner: Amelia
(Developer), with the release owner*
The verifier exits 1 at 0 of 3 receipts, confirmed by execution. Either collect the three
owner receipts on issue #352 and re-run the assembler, or move `3-15` off `done`. Until one
happens, `sprint-status.yaml:106` asserts something the repository disproves, and FR36 remains
open (`epic-3-context.md:54`). *Source: AGG-2.*

**A3. Restore the two sprint-status comment lines, or rebind the guards that need them.** —
*owner: Amelia (Developer)*
`Contracts.Tests` is red at HEAD (2 of 1,942). HEAD commit `d45206f7` deleted comments that
`CorrectedDeployedRuntimeParityClosureTests.cs:2815` and
`ProofPacketValidatorIntegrityTests.cs:296` assert on. Restoring the lines fixes the build; the
better fix is to stop binding executable guards to comment prose in a generated status file.
*Source: AGG-3.*

### High — verified defects in the fail-closed guarantee

**A4. Make `deployed_runtime_parity` a computed verdict or delete the field.** — *owner: Winston
(System Architect)*
`assemble…py:324` writes the literal, `v1.py:401,437,599` require it. The guard cannot fail on a
producer-emitted packet. A field that reads as the packet's headline verdict is a constant.
*Source: DSR-1.*

**A5. Observe the running container, not the image's own metadata.** — *owner: Murat (Test
Architect)*
`capture…smokes.py:258` reads `docker image inspect {{.Os}}/{{.Architecture}}` after
`docker pull --platform` already selected it; `v1.py:804` compares that to the requested
platform. Replace with a runtime observation — `docker exec … uname -m`, or have the smoked
endpoint return `RuntimeInformation.OSArchitecture`. Without it this is registry-metadata
parity, not deployed-runtime parity. *Source: DSR-2.*

**A6. Bind the validating codec bytes to the producing codec bytes.** — *owner: Winston (System
Architect)*
The frozen 3.14 packet names a 41,113-byte producer; the live validator is 48,654 bytes, and
every existing check compares repo-authored constants to each other
(`v3.py:15,216`; `validate-corrective-release-evidence.py:26,203`). Record the validating
handler's digest in the packet, and either prove behavioural equivalence on the frozen packet or
date each divergence. Pin the retained **verifier**'s sha too — `v3.py:216-218` pins only its
path. *Source: DSR-3, DSR-4.*

**A7. Collapse `canonical_bytes` to one implementation, with a cross-encoder equivalence test.**
— *owner: Winston (System Architect)*
Four encoders; `allow_nan=False` in `v1.py:225` and `capture…smokes.py:60`, absent in
`v3.py`. Because each file is SHA-pinned but no test compares their *outputs*, a deliberate
re-pinned change to one passes the whole suite. Add a shared fixture (non-ASCII, deep nesting,
`NaN`/`Infinity`) round-tripped through every encoder with byte-equality, plus an assertion that
enumerates the encoders so a fifth copy fails rather than joining silently. Consolidation itself
needs its own authorized story — project memory records `v3.py` as pinned by Story 3.15.
*Source: DSR-6, VG-6, AGG-8.*

**A8. Give the assembler a repository root not derived from `__file__`.** — *owner: Amelia
(Developer)*
Demonstrated: a layout-preserving copy at `/tmp/fake/tools/…` passes the guard. Derive the root
independently (`git rev-parse --show-toplevel`, or a marker such as
`Hexalith.EventStore.slnx`), and add a test row that copies the assembler *preserving the
`tools/` layout* — the shape the current test at
`CorrectedDeployedRuntimeParityClosureTests.cs:3946-4004` never exercises. *Source: DSR-5, VG-2.*

**A9. Make the trusted-handler documentation contract executable.** — *owner: Paige (Technical
Writer) with Murat (Test Architect)*
`ContainerPublishingGovernanceTests.cs:1001-1007` is a dead block whose first assertion restates
its own condition and whose `"v4"` names a handler that does not exist. Document the
`release_evidence_handlers` model in `docs/ci.md`, then make the assertions unconditional and
derive the version from the live handler directory rather than a literal. *Source: VG-1.*

**A10. Run the heavyweight container-publish tests somewhere.** — *owner: Murat (Test
Architect)*
`Category=HeavyweightContainerPublish` appears in `.github/` only as `--filter-not-trait`
(`ci.yml:93`). Add a scheduled or dispatch job that runs `--filter-trait`, and change the
governance assertions from "must be excluded from CI" to "must be executed by some named
workflow". These are the only tests exercising a real multi-RID publish and provenance
labelling. *Source: DSR-10, VG-1.*

**A11. Decide the `bypass-validation` question explicitly.** — *owner: the release owner*
`release.yml:9,36,48` downgrades the release source proof to `commitlint.yml`, which builds and
tests nothing, and `ContainerPublishingGovernanceTests.cs:588` **requires** the input to exist.
Project memory records the intent to strip both dispatch inputs once
`require-publication-authority` became the opt-in mechanism; one survived. Either remove it, or
constrain it in a way the tests can hold — bypass forbids `publish-containers`, or demands a
recorded reason — and change `:588` accordingly. This is a decision, not a bug report.
*Source: DSR-8, VG-8.*

**A12. Restore set-equality for the test-project manifest.** — *owner: Amelia (Developer)*
The deleted `diff -u expected discovered` step was replaced by a substring scan
(`ReleasePackageManifestTests.cs:953-984`) with a demonstrated prefix collision and position
blindness. Parse the `unit-test-projects:` blocks into a set and assert set equality against
discovery, with an explicit allowlist for the two non-test hosts. A green CI is what
`release.yml` treats as publication proof. *Source: DSR-9, VG-4.*

### Medium — spec and ledger reconciliation

**A13. Correct the Story 3.8 Builds pin in the spec.** — *owner: John (Product Manager)*
`epics.md:2372` names `f75daebd…`; the caller and its governance test both use `22a578b5…`
(`release.yml:115,122`; `ContainerPublishingGovernanceTests.cs:15`). The rotation is recorded
only in Story 3.14's artifact. *Source: AGG-11.*

**A14. Repair the three deferred-work anchors broken by the codec split.** — *owner: Amelia
(Developer)*
`deferred-work.md:2678,2687,2696` point into `release_evidence_codec.py` at lines 69, 466 and
770-790; that file is now 11 lines. Re-anchor to `release_evidence_handlers/v3.py`, and update
DW-360's "three canonicalisers" to four. *Source: VG-7.*

**A15. Give Story 3.8 an artifact and archive the stale 3-8 twin.** — *owner: John (Product
Manager)*
`3-8-workflow-reference-and-validation-safety` has no artifact anywhere;
`3-8-generated-api-dapr-aspire-smoke-preflight.md` is the pre-renumber twin of the tracked
`3-10-…` file and should move to an archive folder. Correct the three `action_items` notes that
say "tracked as Story 3.8" to name Story 3.10. *Source: AGG-5, AGG-6.*

### Process lessons

**A16. Require the story key in commit subjects.** — *owner: Administrator*
Six of sixteen stories have zero commits naming them; production changes for 3.2 and 3.4 landed
in commits whose subjects never referenced their story. Commitlint enforces Conventional Commits
without enforcing a story reference. Adding one makes story provenance recoverable from history
instead of from memory. *Source: AGG-4.*

**A17. Reconcile `epics.md` against `sprint-status.yaml` when either changes.** — *owner:
Administrator*
Story 3.16 shows the gap: a story added to the epic spec after the sprint file was generated
reaches no machine consumer, and the retro's own completeness gate reports the epic finished. A
check that the two story sets agree would have caught this at the moment it happened.
*Source: AGG-1.*

**A18. Stop binding executable guards to comment prose.** — *owner: Winston (System Architect)*
Two guards assert on comment text inside a generated status file. Anyone editing that file for
readability breaks the build, with no signal that a comment is a contract. Bind to a structured
field instead. *Source: AGG-3.*

**A19. Adopt "falsify by observation" as the standing bar for a new guard.** — *owner: Murat
(Test Architect)*
Seven verified green-by-construction guards in one epic, and the project's own memory records
this as a recurring pattern across stories 3.3, 3.4, 3.6, 4.3 and 4.5. The durable fix is a
review question every new guard must answer: *name the mutation to production source that makes
this fail, and show it failing.* Several of this epic's guards would not survive that question.
*Source: DSR-1, DSR-2, DSR-5, DSR-17, DSR-23, VG-1, VG-2, VG-5.*

## Acceptance verdict

**Verdict: rejected.** Criteria were **declared**, not profiled — `epics.md:1974-2880` states
Given/When/Then acceptance criteria for every story, and `epic-3-context.md:54` states the
epic-level closure condition.

The machine verdict and the evidence verdict agree here; no human override has been given, and
per the rule that an epic failing its criteria with no human decision is recorded as *not
accepted*, that is how it is recorded.

**Evidence for the verdict:**

1. **The epic's own declared closure condition is unmet.** `epic-3-context.md:54`: *"Epic 3 stays
   open until positive Story 3.15 parity and all other Epic 3 stories, including 3.16,
   complete."* Neither holds. Story 3.15's packet fails closed at 0 of 3 receipts — verified by
   running the verifier, exit 1 — and Story 3.16 was never tracked, let alone completed.
2. **FR36 is not closed.** `architecture.md:591` maps FR36's deployed-runtime parity closure to
   Stories 3.13, 3.14 and 3.15 together, and `architecture.md:354` states that no result
   *"closes positive FR36 parity without Story 3.15."* Story 3.15 has not closed.
3. **A blocking finding stands unresolved.** The governing test project is red at HEAD (2 of
   1,942), and the failure is in Story 3.15's own subject-restating guard.
4. **`pending_stories` was empty but not meaningful.** `detect-epic --epic 3` reported
   `story_count: 15, pending_stories: []`. Story 3.16 is absent from the file, so an untracked
   story was indistinguishable from a finished one. The completeness check ran, but on a
   fifteen-story view of a sixteen-story epic — recorded here so the empty list is never read as
   evidence of completeness.

**What this verdict is not.** It is not a judgment that Epic 3 delivered little. Substantial,
verified delivery landed:

- All seven root submodules are declared under `references/` with no root-level `Hexalith.*`
  directory (`.gitmodules`) — Story 3.3.
- `Server.LiveSidecar.Tests` is absent from CI's blocking `unit-test-projects` while
  `Server.Tests` is present (`ci.yml:24-43`), and `Hexalith.EventStore.slnx` is the only
  solution file — Story 3.1.
- `tools/release-packages.json` governs exactly 14 packages, matching the declared inventory —
  Story 3.6.
- **Story 3.14 genuinely closed.** Corrective release `v3.96.2` from source `f343bb01…`
  published: 14 packages visible on NuGet, `registry.hexalith.com/eventstore:3.96.2` resolving
  to an OCI index with exactly `linux/amd64` and `linux/arm64` children, both child digests
  passing the bounded smoke, and a canonical release identity binding the whole chain
  (`3-14-corrective-oci-provenance-release.md`).
- The epic held its own line on authority: `v3.94.1` was kept rejected and non-authorizing
  rather than retrofitted into a pass, and Story 3.15 refused to declare parity it could not
  prove. **The tooling failing closed at 0 of 3 receipts is the system working**; the defect is
  that `sprint-status.yaml` says `done` over the top of it.

The epic is rejected because two of its declared closure conditions are open and its test suite
is red — not because the work was weak.

## Open questions

These would materially change the outcome, and only a human can answer them.

1. **Is Story 3.16 still in Epic 3?** If it was deliberately dropped, the epic needs one fewer
   closure condition and A1 becomes a spec correction. If it stands, the epic has unstarted
   work. The 2026-09-06 chore spec suggests someone treated the need as real but routed it
   outside the story system.
2. **Are the three Story 3.15 receipts obtainable?** The story records collecting them on issue
   #352 as an owner action that was not performed. If they cannot be obtained, `3-15` needs a
   different disposition than "pending receipts" — and FR36 needs a different plan.
3. **Is `bypass-validation` a break-glass the project wants?** It is disclosed and intentional,
   and the suite now requires it. A11 cannot be actioned without this decision.
4. **Was `d45206f7`'s comment removal deliberate?** It reads as readability cleanup that did not
   know the comments were assertions. If deliberate, the guards need rebinding rather than the
   comments restoring.
5. **Should the two canonical codecs be consolidated now or deferred?** Project memory records
   `v3.py` as pinned by Story 3.15; consolidating before 3.15 closes would re-mint its subject
   again. A7 may need to wait on A2.
