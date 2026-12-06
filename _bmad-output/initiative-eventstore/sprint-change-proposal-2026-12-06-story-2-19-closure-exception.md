---
title: 'Sprint Change Proposal: One-Time Closure Exception for Story 2.19'
date: '2026-12-06'
project: eventstore
trigger_story: '2.19'
status: proposed
---

# One-Time Closure Exception for Story 2.19

## Proposed decision

Allow [Story 2.19 — Classify and Redact Query Adapter Failures](tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-classify-and-redact-query-adapter-failures-plan.md#verification) to close despite the absence of an approved and merged implementation PR. This exception applies only to implementation commit `a318c0d8ff045ed2721a7eec3749d0af60ba3d15` in `Hexalith/Hexalith.EventStore`. All technical verification requirements and the [Phase 4 completion rules](sprint-change-proposal-2026-11-29.md) for all other stories remain unchanged.

## Evidence

- The implementation commit reached `main` by push, passed [hosted build-and-test](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/46368785824/job/141680543490) on that exact SHA, and is included in [v6.0.0](https://github.com/Hexalith/Hexalith.EventStore/releases/tag/v6.0.0). The linked story plan records the local verification commands and results.
- The exact commit's GitHub associated-PR endpoint returned an empty list. A search of open and closed PRs by SHA, title, and story number found no implementation PR.
- The story plan records the retrospective approval given in the task conversation on 2026-12-06 by the user identifying themselves as maintainer. That approval concerns the shipped implementation. It is not approval of this proposal on GitHub.

## Adoption and closeout

For this one-time exception, the sole maintainer records explicit adoption in a comment on the PR from their GitHub account. The comment must identify Story 2.19 and implementation commit `a318c0d8ff045ed2721a7eec3749d0af60ba3d15`. GitHub does not let the author formally approve their own PR, so the comment is a record of the maintainer's decision, not an approving review or evidence of independent review. This procedure applies only to this exception and does not replace any required GitHub review or check.

The exception takes effect when the PR carrying that decision is merged with its required checks passing. The merge adopts the exception. It does not retroactively approve or merge the original implementation through a PR.

After adoption, link the merged exception PR in the story plan's **Verification** section and set Story 2.19 to `done` in both the plan and the ticket store. Until then, leave it `in-review`. No product code, release tag, or repository history needs to change.
