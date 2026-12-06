---
title: 'Sprint Change Proposal — One-Time Closure Exception for Story 2.20'
date: '2026-12-06'
project: eventstore
trigger_story: '2.20'
status: proposed
---

# One-Time Closure Exception for Story 2.20

## Proposed decision

For [Story 2.20 — Retire Gateway Command-Status Correlation Fallback](tickets/epic-api-and-ui-developers-get-safe-integration-surfaces/tickets/story-retire-gateway-command-status-correlation-fallback-plan.md#verification), accept the checks on the already-published release revision together with local tests on the exact implementation commit, in place of hosted checks on that original commit. Use explicit maintainer approval and merge of this exception PR in place of approval and merge of an implementation PR that does not exist.

Apply this exception only to `Hexalith/Hexalith.EventStore` implementation commit `9fd733c390704edc8dec4fd6030e82ab270eb542` and the existing v6.0.0 release revision `c1faa0bf14cf189b24453d50611c8613e58be545`. The [Phase 4 completion rules](sprint-change-proposal-2026-11-29.md) remain unchanged for everything else.

## Evidence and limits

- GitHub reports zero check runs, zero commit statuses and no associated PR for the [original implementation commit](https://github.com/Hexalith/Hexalith.EventStore/commit/9fd733c390704edc8dec4fd6030e82ab270eb542). Searches by commit, title and story number found no implementation PR. [PR #420](https://github.com/Hexalith/Hexalith.EventStore/pull/420) is for projections and is associated with the later release revision only.
- An isolated checkout of the original commit passed 144 focused server tests and 47 integration tests, with no failures or skips. The story plan lists the class-filter commands. Both test projects built with `dotnet build -m:1 -p:UseHexalithProjectReferences=true` with zero warnings and errors.
- `git merge-base --is-ancestor` confirmed that the implementation is in the [v6.0.0 tag](https://github.com/Hexalith/Hexalith.EventStore/releases/tag/v6.0.0). The status controller, command OpenAPI transformer and direct GET regression tests are unchanged between the two revisions. On that exact release revision, [push CI](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47442555906) passed, including 145 focused server cases. The separate [Integration Tests run](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47442555364) passed and its live-sidecar TRX confirms that the persisted Dapr exact-ID and alias test passed. These are checks on the release revision, not on the original commit.
- The [release workflow](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/47447856726) passed ApiCompat for all 14 manifest packages against 4.2.0. A focused package-only Gateway consumer also confirmed that the old constructor still links and that a correlation-only status lookup changes from HTTP 200 to 404 in v6.0.0. These results cover the affected slice, not the full [Story 3.18 compatibility gate](tickets/epic-maintainers-can-release-reproducible-verifiable-artifacts/tickets/tickets.toml).

## Approval and closeout

The exception takes effect only after the required checks pass on this PR and a maintainer explicitly approves and merges it. It does not create historical checks, retroactively approve the original implementation through a PR, or change any workflow, release tag or product code.

After adoption, link the merged exception PR in Story 2.20's Verification section. Keep the story `in-review` until the remaining 3.18 inventory, baselines and representative package-only consumer requirements, and the separately approved SemVer-major breaking-change proposal, are recorded. The exception does not waive those requirements or authorize a release.
