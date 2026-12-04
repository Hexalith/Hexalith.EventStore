---
title: 'Story 4.6: Resolve the Existing Successor Handoff'
type: chore
created: '2026-10-31'
status: done
route: oneshot
review_loop_iteration: 1
story_key: 4-6-global-position-sharding-spec-renegotiation
completion_scope: handoff-preparation-only
original_story_status: awaiting-operator
approval_state: approved-for-planning
planning_authorized: true
approved_by: jpiquot
approver_github_id: 6775094
approval_recorded_at_utc: '2026-10-31T06:24:18Z'
approval_conversation_id: 01a18ded-3ceb-7c92-b5f5-dbf1e38a4686
authorization_received: true
authorization_state: granted-subject-to-evidence-and-design
authorization_recorded_at_utc: '2026-10-31T06:30:17Z'
evidence_execution_state: local-mechanics-validated-production-evidence-pending
implementation_authorized: false
baseline_revision: 63e92c924244c6ba747fa4336d0018b47f7c7a01
context:
- '{project-root}/_bmad-output/initiative-eventstore/archive-v6/implementation/epic-4-context.md'
ticket: 6
v6_key: 4-6-global-position-sharding-spec-renegotiation
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 4.6 already has a reviewed successor and no unchecked implementation tasks. Architecture-owner approval, commissioned evidence, and separate implementation authority remain outstanding; this invocation supplies no new scope or records.

**Approach:** Verify the existing candidate and make its handoff concrete before selecting any further work. Preserve the existing specification while the user resolves the next action recorded outside this intent block.

## Boundaries & Constraints

**Always:** Keep frozen v1 authoritative. Bind approval to the exact candidate commit, successor blob, normative digest, reviewed content, and candidate-commit architecture owners. Distinguish validation from approval and production evidence. Record commands, counts, revision, and applicable CI links in story Verification; keep run output in workflow artifacts.

**Never:** Infer approval from this invocation, checks, merges, digests, or status. Change the existing story packet, tracker, ledger, code, contracts, state, topology, deployment, or migration. Recreate removed evidence packets. Stage, commit, push, or contact owners.


**Decision (2026-10-31):** The user selected option 1: continue the existing-candidate handoff. Prepare exact approval details and preserve the reviewed successor. This selection does not supply authenticated architecture-owner approval, production evidence, or implementation authority.

</frozen-after-approval>

## Implementation Notes

The handoff preparation is separate from completion of Story 4.6. The original wrapper, successor, frozen predecessor, and sprint row remain `awaiting-operator` where applicable and are unchanged. That handoff state is later than implementation/review; no sprint synchronization is needed. This follow-up changes only this record and the derived epic context. Concurrent source, test, and submodule changes are preserved. Nothing is staged, committed, or sent to another person.

### Exact approval subject

| Field | Verified value |
|---|---|
| Candidate commit | `411005b4ccb2352249c83330c54967c6a22beba1` |
| Successor | [`spec-dapr-global-event-ordering-v2.md`](../../../../implementation-artifacts/spec-dapr-global-event-ordering-v2.md) |
| Successor Git blob | `160331d25451928ff3c3dea2300b65cab4f97c3b` |
| Normative SHA-256 | `995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd` |
| Candidate-commit architecture owners | `jpiquot` |
| Approval at handoff preparation | Not established; no authenticated approval reference supplied at that time |

Approval must review the successor bytes at the candidate commit, rather than later mutable content. The full file SHA-256 is `bbec7a16661995849891fae2617cf74c281d3da155086d0e22a39d5a2488f59a`. Existing worktree and index bytes reproduce the committed candidate successor.

### Proposed owner statement — draft, not approval

For the candidate-commit architecture owner to review and publish through an authenticated channel:

> I approve the reviewed content of `_bmad-output/implementation-artifacts/spec-dapr-global-event-ordering-v2.md` at candidate commit `411005b4ccb2352249c83330c54967c6a22beba1`, successor Git blob `160331d25451928ff3c3dea2300b65cab4f97c3b`, and normative SHA-256 `995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd`, in my capacity as candidate-commit architecture owner `jpiquot`. This approval authorizes downstream planning only. It grants no runtime implementation, public-contract change, migration, deployment, topology change, or cutover authority.

Retain the authenticated record's durable reference outside the successor's normative content. An agent-authored copy of this statement does not satisfy approval. If reviewed bytes or any subject identity differ, obtain approval for the replacement identity instead.

### Next owner actions

1. Completed by the human approval recorded below: the user approved the offered exact candidate, and the connected GitHub identity matches the candidate's sole architecture owner, `jpiquot`. Preserve the approval reference and exact subject together.
2. After planning approval, commission a separately reviewed evidence specification. Before any isolated evidence candidate runs, obtain unanimous authenticated evidence-only authority binding the candidate, blob, normative digest, tested implementation artifact, test environment, and exclusive canonical UTC second-precision expiry. Require fencing, draining, and teardown at completion or expiry. This handoff grants none of that authority.
3. Produce every section 7 category: option capacity; position identity; multi-host concurrency; aggregate/event identity; restart/failover; mixed-version consumer safety; cursor/checkpoint/rebuild; inventory/migration; overflow/limits; hot-shard recovery; rollout/rollback; and the Story 4.5 applicability declaration. Every empirical row must bind the approved subject, tested artifact, provider profile/configuration, and topology, and inspect persisted end state. Apply section 7's additional capacity identity/expiry rules and authenticated seam-review rules. Preserve results using the current tests/CI artifact policy; do not recreate removed committed evidence packets.
4. Request separate implementation authority only after the applicable evidence and reviewed implementation design satisfy the successor. Until then, frozen v1 and the single global allocator remain authoritative.

### Verification

Investigation HEAD: `63e92c924244c6ba747fa4336d0018b47f7c7a01`.

- The original wrapper's embedded staged-blob verifier passed all six groups. With `PYTHONOPTIMIZE=1`, it exited 1 with `optimized Python disables verification assertions`, as required.
- `git diff --name-status 1194dfe59bcbc9b235390d1e46a7dfe4ee115d94..411005b4ccb2352249c83330c54967c6a22beba1` returned exactly added wrapper and modified successor.
- `git rev-parse 411005b4ccb2352249c83330c54967c6a22beba1:_bmad-output/implementation-artifacts/spec-dapr-global-event-ordering-v2.md` returned the successor blob above.
- `git show 411005b4ccb2352249c83330c54967c6a22beba1:_bmad-output/implementation-artifacts/1-20-github-approval-role-allowlist.json` resolved `architecture_owner` to `["jpiquot"]`.
- Before the approval recorded below, connected GitHub searches for the exact digest and Story 4.6 approval returned no issue matches; related PR 353 had no submitted reviews. External approval could have existed elsewhere; none had been supplied in this conversation at handoff preparation.
- No runtime tests apply to this documentation handoff. Final formatting and protected-file equality checks are recorded after review below.

Run the exact embedded verifier and optimization control from the repository root:

```bash
python3 - <<'PY'
from pathlib import Path
import os
import re
import subprocess
import textwrap

spec = Path('_bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-global-position-sharding-spec-renegotiation.md').read_text()
match = re.search(r"  ```bash\n  python3 - <<'PY'\n(.*?)\n  PY\n  ```", spec, re.S)
if match is None:
    raise SystemExit('Embedded verifier not found')
script = textwrap.dedent(match.group(1)) + '\n'
subprocess.run(['python3', '-'], input=script, text=True, check=True)
optimized = subprocess.run(
    ['python3', '-'], input=script, text=True, capture_output=True,
    env={**os.environ, 'PYTHONOPTIMIZE': '1'})
if optimized.returncode != 1 or 'optimized Python disables verification assertions' not in optimized.stderr:
    raise SystemExit('Optimization rejection failed')
print('optimized-execution rejection: PASS')
PY
```

Final results: the command above passed all six original groups and its optimization control. Documentation structure, local links, LF/no-BOM formatting, candidate byte/owner/scope checks, and protected-file equality passed. `git diff --check -- _bmad-output/initiative-eventstore/archive-v6/implementation/epic-4-context.md` passed. `git diff --cached --name-only` returned no staged paths. The original wrapper, successor, frozen predecessor, and sprint-status bytes still equal `HEAD`. The derived context contains all 17 Epic 4 stories.

## Review Triage Log

- `low`, patched — "Approval absent" exceeded the available external evidence; the handoff now says approval is not established and no authenticated reference was supplied.
- `low`, patched — the Verification section reported embedded-verifier results without exact invocations; it now includes the runnable extraction, normal invocation, and expected optimization rejection.
- `medium`, patched — the context refresh omitted the resume tuple and ordinal rule; restored `(MessageId, normalized CausationId, CommandType)` and ordinal matching, as required by Story 4.2.
- `medium`, patched — the context refresh omitted the OQ8 production-equivalent topology boundary; restored independent OS processes/sidecars, the PostgreSQL profile, production resiliency, and the supporting-only role of same-process/direct-actor evidence, as required by Story 4.14. Profile changes require requalification.

All four findings were addressed. No findings were deferred. Only this bounded handoff preparation is complete; original Story 4.6 remains awaiting operator action.

## Recorded Architecture-Owner Approval

Recorded at `2026-10-31T06:24:18Z` in Codex conversation `01a18ded-3ceb-7c92-b5f5-dbf1e38a4686`, after the completed handoff identified authenticated architecture-owner approval of the exact candidate as the next action.

The human's verbatim statement was:

> I approve

This statement approves the candidate offered in the immediately preceding handoff. The statement above is the human input; the longer proposed owner statement earlier in this record remains agent-authored draft text.

| Approval binding | Value |
|---|---|
| Approver's connected GitHub login | `jpiquot` |
| Stable GitHub account ID | `6775094` |
| Candidate commit | `411005b4ccb2352249c83330c54967c6a22beba1` |
| Reviewed successor | `_bmad-output/implementation-artifacts/spec-dapr-global-event-ordering-v2.md` |
| Successor Git blob | `160331d25451928ff3c3dea2300b65cab4f97c3b` |
| Normative SHA-256 | `995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd` |
| Complete successor SHA-256 | `bbec7a16661995849891fae2617cf74c281d3da155086d0e22a39d5a2488f59a` |
| Required candidate-commit owners | `["jpiquot"]` |
| Approval scope | Downstream planning only |

Authentication provenance: the current user's GitHub connector returned `{"login":"jpiquot","id":6775094}` from `github_get_user_login`; `github_get_profile` independently returned the same account ID and nickname. The human approval is preserved in the conversation above, with the connected account supplying its identity context. This is a conversation approval record, not a submitted GitHub review or an externally published signature.

Read-only verification reproduced the exact successor blob and normative digest from the candidate commit, matched candidate bytes to both worktree and index, and resolved the complete architecture-owner set from that candidate's immutable allowlist. All required owners are represented by the verified account. Verification HEAD was `211fe67676a89c969eb8821798b52c7be124dc6b`; unrelated intervening commits do not change the approved subject.

This record supersedes the earlier handoff snapshot's unestablished-approval status for this exact subject only. The original wrapper and successor retain their historical detached status text; no approved bytes, original story status, or sprint row were changed to publish this approval.

Downstream planning is now approved. A separately reviewed evidence specification may be prepared. No isolated evidence candidate may execute until the evidence-only authority binds its tested artifact, environment, expiry, and lifecycle controls. Production evidence and separate implementation authority remain outstanding; frozen v1 remains the runtime authority and Story 4.6 stays `awaiting-operator`.

## Recorded Downstream Authorization

Recorded at `2026-10-31T06:30:17Z` in conversation `01a18ded-3ceb-7c92-b5f5-dbf1e38a4686`. The human's verbatim instruction, following confirmation of candidate approval and the remaining evidence/implementation prerequisites, was:

> I authorize

The GitHub connector was checked again and returned `{"login":"jpiquot","id":6775094}`, matching the sole architecture owner in the approved candidate's immutable allowlist. This instruction commissions the downstream evidence work and authorizes proceeding toward implementation of the same approved semantic candidate once its evidence and design requirements are met. No further general authorization is requested.

The authorized subject remains candidate commit `411005b4ccb2352249c83330c54967c6a22beba1`, successor blob `160331d25451928ff3c3dea2300b65cab4f97c3b`, and normative SHA-256 `995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd`. The preceding approval record identifies the reviewed file and complete-file digest.

This authorization supersedes the earlier statement that a general downstream authorization is outstanding. It does not assert that empirical results exist or waive the approved successor's requirements. The `implementation_authorized: false` projection records that runtime execution is not yet eligible: the evidence and separately reviewed design are not complete. It must not be interpreted as a request for the same human authorization again. Artifact/environment/expiry-specific evidence authority must bind actual qualification inputs; those values are not invented in this record.

### Evidence preflight

At investigation HEAD `211fe67676a89c969eb8821798b52c7be124dc6b`:

- Local prerequisites are available: .NET SDK `10.0.403`, Dapr CLI `1.18.2`, installed Dapr runtime `1.18.7`, and Docker server `29.8.2`. These versions describe this machine; they do not ratify a production profile.
- `dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal` exited 0 with zero warnings and zero errors.
- `dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.Tests.dll -class '*GlobalPositionActorTests'` exited 0: 3 passed, 0 failed, 0 skipped. These are deterministic v1 baseline tests using an in-memory state manager; they do not satisfy a v2 production-provider evidence row.
- `rg -n 'tenant-domain-v2|composite-tenant-domain-v2|UnsupportedCrossShard|UnsupportedCrossGeneration' src tests perf -g '*.cs'` exited 1, with no matches. The existing allocator still targets actor `global`, and persisted/public positions remain scalar. No current v2 qualification implementation was found.
- `rg --files deploy -g '*production*profile*' -g '*oq8*' -g '*postgres*'` found `deploy/dapr/statestore-postgresql.yaml`; it did not find a canonical production profile. The OQ8 fixture can inform an isolated two-process PostgreSQL lane; broker qualification is a separate disposable experiment, not global-position evidence.
- The load harness documents one implemented synthetic command-load scenario and two stubs. It supplies neither a representative production trace nor an equivalent tenant/domain/composite allocator comparison. No section 7 capacity result can be derived from those scenarios.

### Required qualification work

| Evidence category | Next concrete qualification work |
|---|---|
| Option capacity | Bind the production trace and target profile; compare equivalent tenant, domain, and composite implementations under the same resources and measurement method. Prove composite throughput exceeds both alternatives by at least 20% and the observed production peak stays below 50% of its demonstrated rate. |
| Position identity | Exercise exact v1/v2 wire round trips and reject malformed, overflowed, duplicate, routing-mismatched, or colliding identities. |
| Multi-host concurrency | Run independent hosts and sidecars against the selected shared provider; inspect persisted uniqueness and shard/generation monotonicity. |
| Aggregate/event identity | Prove gapless aggregate sequence, stable message/CloudEvent identity, and unchanged retry results through actual persistence. |
| Restart/failover | Restart each authority component and inspect recovered generations, ceilings, and retry identity. |
| Mixed-version safety | Prove all specified unsupported comparisons and the absence of scalar fallback paths for v2. |
| Cursor/checkpoint/rebuild | Prove committed-source boundaries, before-first migration, stale shard-set handling, atomic progress, and failure recovery. |
| Inventory/migration | Account for every admissible pair and prove initialization, retirement, restore, and partial rollout preserve identities. |
| Overflow/limits | Measure supported bounds and prove failure before mutation or checkpoint advance. |
| Hot-shard recovery | Measure pair isolation and lifecycle-control cost; prove restore resumes above prior ceilings. |
| Rollout/rollback | Prove old-writer fencing and the permanent no-v1 boundary after the first durable v2 allocation. |
| Story 4.5 applicability | Bind an exact reviewed seam diff to the tested candidate; affected append/provider-write seams require the corresponding approved evidence. |

Every empirical row remains unqualified. Before collecting decision-grade evidence, the downstream design must bind the actual tested artifact, provider configuration, topology, environment, evidence expiry, and lifecycle controls to the approved subject. Capacity additionally requires its trace, acceptance limits, measurement method, and validity-profile authority/derivation. Results belong in tests/CI artifacts, with commands and counts retained here.

The outstanding human input is data, not permission: repository paths or artifact links for the representative production trace and the production provider/topology profile. An asynchronous question requested those two inputs while the available baseline checks ran. No synthetic result is substituted for them, and no production runtime or approved specification was changed.

## Development Defaults and Local Candidate

The owner's verbatim answer to the production-trace/profile question was:

> i dont know

Production inputs are therefore unavailable rather than waived. No repeated approval or data request is pending. Development work proceeded with synthetic identities and the existing in-memory state manager, with the repository's PostgreSQL fixture retained as a reference for a later provider lane; it is not silently selected as a ratified production profile.

The [local position mechanics record](../../../archive-v6/implementation/spec-4-6-local-position-mechanics.md) captures the isolated test-only candidate, review, exact commands, tested assembly identity, and limits. The Debug build succeeded with zero warnings/errors, and all 34 focused global-position cases passed. The synthetic workload covers 32 shards and persisted reservation ceilings across fixture restarts. All six review findings were addressed.

This completes an independent development step without claiming production capacity, distributed actor guarantees, metadata wire compatibility, or any satisfied section 7 empirical row. The production allocator, approved specification bytes, and original story/sprint status are unchanged. The required production trace/profile and further provider/migration qualification remain explicit future inputs/work; they are not represented as another missing general human authorization.

## Owner Closure Disposition (2026-11-29)

Per [sprint-change-proposal-2026-11-29-readiness-decisions.md](../../../sprint-change-proposal-2026-11-29-readiness-decisions.md), Story 4.6 (`4-6-global-position-sharding-spec-renegotiation`) is closed `done` for its **planning-only specification renegotiation scope**, satisfied by the `2026-10-31` `jpiquot` approval of `spec-dapr-global-event-ordering-v2.md` (normative SHA-256 `995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd`) and verified local mechanics (`spec-4-6-local-position-mechanics.md`, 34/34 passing).

- **Runtime authority unchanged:** Frozen `spec-dapr-global-event-ordering.md` (v1 single global allocator) remains the sole runtime authority.
- **Post-MVP follow-up:** Section 7 empirical production-provider qualification (requiring a production trace and ratified provider/topology profile) and any v2 sharded-allocator implementation remain explicitly outside Phase 4 MVP scope (`prd.md` §9.2) and require a separate implementation story and authorization. Original `spec-4-6-global-position-sharding-spec-renegotiation.md` and `spec-dapr-global-event-ordering-v2.md` remain byte-untouched.


## Migrated epic acceptance criteria

**Given** the approved global-ordering spec is frozen
**When** a sharded allocator is proposed
**Then** the required human renegotiation path records the exact old clauses being retained, amended, or superseded and produces a content-bound approved successor specification
**And** no source, persisted-state, public-contract, migration, or topology change starts before that approval.

**Given** tenant-scoped, domain-scoped, and any composite/hierarchical option are compared
**When** the architecture decision is made
**Then** each option documents allocation ownership, contention reduction, position uniqueness, monotonicity boundary, gap behavior, commit-order limitations, hot-shard behavior, failure recovery, scaling characteristics, and provider dependencies
**And** the selection names measurable reasons and rejected alternatives rather than assuming that a narrower actor ID is sufficient.

**Given** positions may no longer be totally comparable across shards
**When** the public and persisted ordering contract is specified
**Then** the representation, shard identity, equality/uniqueness rules, comparison rules, cursor/checkpoint semantics, projection/rebuild behavior, diagnostics, and unsupported comparisons are explicit
**And** consumers cannot accidentally sort shard-local scalar values as a trustworthy global order.

**Given** existing events and allocator state predate sharding
**When** migration and rollout are designed
**Then** the spec defines discovery, versioning, mixed-history reads, initialization, collision avoidance, cutover/rollback, partial deployment, downgrade behavior, and evidence needed to prove no identity reuse or sequence regression
**And** historical global positions remain immutable and interpretable under a documented compatibility rule.

**Given** later implementation changes allocation
**When** its focused and production-path tests execute
**Then** per-aggregate sequence remains gapless, event `MessageId` and CloudEvent ID remain stable, and positions are non-zero, unique, and monotonic within the approved shard boundary
**And** multi-host, restart/failover, mixed-version, migration, overflow, and failure tests prove the exact approved semantics through persisted state rather than mocks alone.

**Given** Story 4.6 completion is requested
**When** the specification packet is reviewed
**Then** the selected strategy, versioned schema/API impact, consumer guidance, rollout/rollback plan, evidence matrix, accountable owners, and approvals are complete and content-bound
**And** completion authorizes only downstream planning under that spec, not implementation, deployment, or migration by itself.

## Prior builds


### spec-4-6-global-position-sharding-spec-renegotiation.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-global-position-sharding-spec-renegotiation.md

<intent-contract>

## Intent

**Problem:** The simplified v2 global-position successor is not reviewable as an exact-content candidate: its normative digest is `PENDING`, its scope names an obsolete baseline and add-only diff, its required Story 4.6 wrapper is missing, and it does not explicitly supersede the rejected historical candidate. The frozen v1 allocator therefore remains the only authority.

**Approach:** Repair and content-bind the current simplified semantic successor, recreate this wrapper as the auditable story record, and complete every repository-local verification without changing runtime behavior. Finish `awaiting-operator` because architecture-owner approval, production-path evidence, and implementation authorization are human-owned follow-ups.

## Boundaries & Constraints

**Always:** Preserve the complete frozen v1 file byte-for-byte and reproduce its blob, file, frozen-inner, frozen-element, and 19 clause identities. Keep v1 authoritative until exact-content approval and all downstream evidence gates pass. Bind the final successor normative bytes to one SHA-256 in both artifacts after every normative edit, identify the actual pre-work baseline and `A`/`M` scope, explicitly supersede historical digest `2310f121dc48f59713a9c6bbc6ffe2e63be374d4d8ecc6e8d710a0d9cf3674de`, and distinguish verification from approval. Preserve unrelated work and orchestrator bookkeeping.

**Never:** Do not modify `sprint-status.yaml`, the stale blocked-result history, `deferred-work.md`, the v1 predecessor, planning authority, source, tests, public contracts, persisted state, migration data/code, DAPR/Aspire topology, deployment templates, or generated APIs. Do not claim that an agent, status value, digest, editable Markdown, commit, or review constitutes human approval or production evidence. Do not authorize implementation, deployment, migration, rollback, or cutover in this story.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|---------------|----------------------------|----------------|
| Predecessor binding | Frozen v1 bytes and 19 mapped clauses | Every declared identity reproduces; each clause is retained, amended, or superseded exactly once | Any drift or missing/extra clause invalidates the candidate |
| Candidate identity | Unique normative markers and final successor bytes | One digest matches successor frontmatter, content table, and wrapper | `PENDING`, duplicate markers, CRLF/BOM, mismatch, or stale digest fails validation |
| Mixed position comparison | Valid/invalid v1 and v2 positions across schemes, canonicalizations, shards, and generations | Full tagged identity is preserved; only positive v1 peers or same-partition v2 peers are ordered | Unknown, invalid, or unsupported comparisons fail closed with the specified outcome |
| Scope and authority | Final committed diff with no exact-content human approval | Only this wrapper is added and v2 is modified; status is `awaiting-operator` and v1 remains authoritative | Any forbidden path change or approval inference invalidates completion |

</intent-contract>

## Candidate Identity

| Identity | Final value |
|---|---|
| Candidate-scope baseline | `1194dfe59bcbc9b235390d1e46a7dfe4ee115d94` |
| Frozen v1 Git blob | `4c9edb37a8616aa373bd0054057c9e8eace6e0fa` |
| Frozen v1 file SHA-256 | `4bcff794a3c926f45e790ce462d562799db998feeab24aab1527ac6cf9ef1893` |
| Frozen v1 inner SHA-256 | `90be324c35d1545fd7c4dd53393ef27b08d2e6a3891d1bc9c6f38c9145740c10` |
| Frozen v1 element SHA-256 | `c827761ba1f58aa6fde85ca8acedfdfdcc5097cbcbd470d2887a1e4d073d5d2c` |
| Successor Git blob | `160331d25451928ff3c3dea2300b65cab4f97c3b` |
| Successor file SHA-256 | `bbec7a16661995849891fae2617cf74c281d3da155086d0e22a39d5a2488f59a` |
| Successor normative SHA-256 | `995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd` |
| Explicitly superseded historical digest | `2310f121dc48f59713a9c6bbc6ffe2e63be374d4d8ecc6e8d710a0d9cf3674de` (non-authoritative) |
| Required committed scope | `A` this wrapper; `M` the successor; no other path |

These identities are verification results, not approval. Exact-content approval
must bind the eventual candidate commit, successor blob, normative digest, and
reviewed content to every authenticated `architecture_owner` resolved from the
candidate commit's immutable allowlist. Until that human action and all section
7 evidence are complete, frozen v1 remains authoritative and implementation is
unauthorized.

## Code Map

- `_bmad-output/implementation-artifacts/spec-dapr-global-event-ordering-v2.md:28-516` -- writable normative successor; retain the simplified semantic direction, correct its content/scope and approval mechanics, then hash the final normative range.
- `_bmad-output/implementation-artifacts/spec-dapr-global-event-ordering-v2.md:519-533` -- writable detached identity/status area; publish the final digest and explicit supersession without placing approval evidence inside approved bytes.
- `_bmad-output/implementation-artifacts/spec-dapr-global-event-ordering.md:11-36,67-71` -- immutable v1 authority; verify complete and frozen byte identities without editing it.
- `_bmad-output/implementation-artifacts/1-20-github-approval-role-allowlist.json` -- read-only immutable role source; `architecture_owner` currently resolves to `jpiquot`, but approval must use membership at the candidate commit.
- `src/Hexalith.EventStore.Server/Events/DaprGlobalPositionAllocator.cs:8-20`, `Actors/GlobalPositionActor.cs:15-45`, and `Events/EventPersister.cs:51-142` -- read-only v1 single-actor, scalar counter, reservation-before-commit behavior; explains gaps and the absence of strict commit order.
- `src/Hexalith.EventStore.Contracts/Events/EventMetadata.cs:22-61`, `Server/Events/EventEnvelope.cs:29-46`, and `Contracts/Projections/ProjectionEventDto.cs:39-103` -- read-only scalar persisted/public surfaces that require a later versioned-contract story.
- `src/Hexalith.EventStore.Client/Queries/QueryCursorScope.cs:62-80`, `src/Hexalith.EventStore.Server/Projections/IProjectionCheckpointTracker.cs:5-30`, and `src/Hexalith.EventStore.DomainService/DomainSharedProjectionRebuildFingerprint.cs:18-36` -- read-only cursor/checkpoint/fingerprint seams; allocation labels are not committed-event cursors and cross-shard `Max(long)` is forbidden.
- `tests/Hexalith.EventStore.IntegrationTests/ContractTests/ProjectionWatermarkRebuildIntegrationTests.cs:28-98,185-195` -- read-only evidence of the current scalar watermark assumption; no test edit belongs to this spec-only story.
- `_bmad-output/implementation-artifacts/bmad-build-auto-result-4-6-global-position-sharding-spec-renegotiation.md` -- stale historical dirty-tree result; preserve as history and never treat it as current verification.
- `_bmad-output/initiative-eventstore/archive-v6/sprint-status.yaml` and `_bmad-output/implementation-artifacts/deferred-work.md` -- orchestrator/unrelated state; never write, stage, or revert.

## Tasks & Acceptance

**Execution:**

- [x] `_bmad-output/implementation-artifacts/spec-dapr-global-event-ordering-v2.md` -- preserve section 1's predecessor provenance baseline `5ddda34f2ff0ffb0f72a60c44b265f2e4838a332`; correct section 10 to the pre-work baseline and exact `A wrapper`/`M successor` commit scope; explicitly supersede the historical candidate; require a non-empty unique authenticated candidate-commit owner set; distinguish malformed recognized data from losslessly preserved unsupported identities; make invalid, unsupported, and unknown precedence explicit; bind equivalent strategy artifacts/configuration/resource budgets; require unanimous expiring evidence-only authority and teardown; require an exact unanimously approved Story 4.5 seam review for no-change applicability; fail closed when admitting a new post-cutover shard; require canonical second-precision UTC expiry; then replace both placeholder digest values with the SHA-256 of the final normative byte range.
- [x] `_bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-global-position-sharding-spec-renegotiation.md` -- preserve this intent contract, record matching final identities and verification evidence, validate staged Git blobs with optimized execution rejected, canonical frontmatter openers, duplicate-key rejection, complete-line unique normative markers, exactly five predecessor identity rows, worktree-to-index predecessor equality, exact canonical 19 ID/range/digest tuples, provenance-baseline and normative predecessor-table reproduction, complete frontmatter cross-binding, candidate-tree allowlist loading, and normative-range-only semantic checks; require both index and worktree equality with committed story paths, prove the eventual commit has exactly two paths, complete review records, correct code-map ranges, and finalize frontmatter as `awaiting-operator` with the non-empty operator action list.

**Acceptance Criteria:**

- Given the frozen v1 authority, when the successor is validated, then the predecessor blob/file/frozen-range identities and all 19 clause dispositions reproduce while the predecessor remains byte-identical.
- Given tenant, domain, and composite options, when the successor is reviewed, then ownership, contention, uniqueness, monotonicity, gaps, commit-order limits, hot shards, recovery, scaling, provider dependencies, and measurable selection gates support the selected composite tenant+domain boundary.
- Given v1, v2, mixed-history, invalid, partial-fleet, restart, migration, overflow, rollback, cursor, checkpoint, projection, and diagnostic cases, when the normative contract is applied, then complete identities remain lossless, unsupported comparisons fail closed, immutable event/aggregate guarantees remain intact, and no allocation label is misrepresented as a committed global cursor.
- Given the final successor bytes, when content verification runs, then unique LF/no-BOM normative markers delimit one range whose SHA-256 exactly matches both successor declarations and this wrapper, with historical digest `2310f121dc48f59713a9c6bbc6ffe2e63be374d4d8ecc6e8d710a0d9cf3674de` explicitly non-authoritative.
- Given baseline `1194dfe59bcbc9b235390d1e46a7dfe4ee115d94`, when final scope verification inspects the committed story change, then it reports only `A` for this wrapper and `M` for the v2 successor, and every forbidden surface is unchanged.
- Given every agent-capable task is verified and committed but exact-content approval and production evidence are absent, when the story completes, then both artifacts say `awaiting-operator`, the operator actions are imperative and non-empty, and runtime implementation/deployment/migration/cutover remain unauthorized.

## Spec Change Log

- **Review loop 1 (2026-08-30, `bad_spec`):** Review found that the verification plan named `python3` without an executable command, did not state the exact staged pre-commit scope command, and told operators to use a time-varying "current" owner roster while the normative design bound ownership to the candidate commit. The plan now embeds a reproducible static contract/matrix test, separates exact pre-commit and post-commit scope commands, preserves the predecessor provenance baseline while correcting only the candidate-scope baseline, and resolves every approver from the candidate commit's immutable allowlist. This avoids unrepeatable content claims and conflicting approval sets. **KEEP:** the simplified sections 2-9 semantic direction; all frozen-v1 byte and 19-clause bindings; composite tenant+domain selection; fail-closed comparisons; immutable mixed history; planning-only approval effect; explicit supersession of the rejected candidate; exact `A` wrapper/`M` successor scope; detached imperative operator actions; final digest cross-binding; and zero runtime, state, topology, test, deployment, v1, `deferred-work.md`, or `sprint-status.yaml` changes.
- **Review loop 2 (2026-08-30, `bad_spec`):** Review proved that the first executable verifier read mutable working-tree bytes instead of staged blobs, allowed duplicate YAML keys and under-specified clause rows, and that path-restricted diff checks could not prove the complete commit. It also exposed a vacuous empty owner-set approval and capacity evidence with no drift invalidation. The plan now verifies staged blobs, rejects duplicate keys, requires the exact 19 IDs and unique ranges with retained/amended/superseded vocabulary, asserts a non-empty unique authenticated candidate-commit owner set, binds capacity evidence to trace/provider/topology/limits/validity identity with mandatory revalidation, and requires exact whole-commit scope plus post-commit byte equality and revalidation. This avoids approving or committing bytes different from those reviewed, silently accepting malformed clause/frontmatter state, vacuous approval, and stale capacity evidence. **KEEP:** every loop-1 KEEP item; section 1's predecessor provenance baseline; the re-derived candidate-bound owner semantics; the semantic contract in sections 2-9 except the narrowly added evidence-validity rule; and the explicit preservation/exclusion of unrelated staged work.
- **Review loop 3 (2026-08-30, `bad_spec`):** Review showed that Python optimization could disable every assertion while retaining green output, several wrapper identities were declared but not cross-checked, clause rows were not pinned to the canonical ID/range/digest mapping, and semantic checks searched detached prose as well as normative bytes. It also exposed unspecified negative-v1 handling and capacity evidence that did not bind its measurement method, implementation artifact, validity authority, or exact expiry boundary. The plan now rejects optimized execution, reproduces the predecessor from its provenance commit, pins every canonical clause tuple, cross-checks every staged identity and authorization field, searches normative bytes only, classifies negative v1 positions, and binds capacity evidence to measurement, implementation, validity-profile, and exclusive-expiry identity with drift revalidation. This avoids vacuous verification, mutable self-declared predecessor mappings, detached-prose substitutions, comparison divergence, and stale or indefinitely valid capacity evidence. **KEEP:** every loop-1 and loop-2 KEEP item; the third derivation's exact two-path candidate scope, candidate-commit owner semantics, explicit historical supersession, detached operator handoff, and final identity approach; all existing sections 2-9 semantics except the narrow negative-position and evidence-validity clarifications.
- **Review loop 4 (2026-08-30, `bad_spec`):** Review found a circular evidence gate—production-path evidence required an implementation artifact before any implementation authority existed—and found that evidence outside capacity could survive artifact or provider drift. It also identified incomparable option benchmarks, an unspecified unknown outer metadata version, and verifier gaps for the frontmatter opener, normative predecessor-table declarations, candidate-tree allowlist, and post-commit index equality. The plan now permits a separately authorized isolated non-production evidence candidate without production/migration/cutover authority, binds every evidence row to artifact/provider/configuration/topology identity with drift invalidation, requires equivalent option artifacts and resource budgets, classifies unknown outer versions, and hardens every cited verifier seam. This avoids an impossible authorization cycle, stale cross-category evidence, biased strategy selection, divergent version handling, malformed frontmatter, drifted normative provenance claims, wrong approvers, and revalidation of uncommitted staged bytes. **KEEP:** every earlier KEEP item; negative-v1 handling; capacity method/artifact/validity/expiry binding; optimization rejection; canonical 19-clause tuples; complete wrapper identity cross-binding; normative-range-only checks; and the exact third-derivation successor identity approach, while treating its hashes as superseded diagnostics after normative amendment.
- **Review loop 5 (2026-08-30, `bad_spec`):** Review found that unknown outer metadata had no lossless public variant, evidence-only authority still excluded the persisted/public formats its mandatory proof must exercise, one non-empirical dependency declaration was swept into universal production execution, expiry encoding was not canonical, and marker validation counted only already-perfect marker-plus-LF bytes. The plan now defines an opaque raw unsupported-position variant, makes invalid-over-unknown precedence explicit, authorizes v2 format/runtime/topology work only inside an isolated non-production evidence candidate, distinguishes empirical evidence rows from content-bound applicability declarations, freezes expiry as canonical UTC second precision, and validates unique bare marker tokens plus exact LF termination. This avoids lossy future-version handling, a residual evidence deadlock, impossible provider proof for a no-change declaration, validator time disagreement, and hidden near-duplicate markers. **KEEP:** every earlier KEEP item; the fifth derivation's non-production/no-deploy boundary, equivalent strategy budgets, all-category evidence drift binding, unknown-version `UnsupportedScheme` outcome, hardened staged verifier, exact two-path commit, validated commit message, and final operator-only handoff; no runtime, state, topology, tests, v1, ledger, or sprint-status changes.
- **Review loop 6 (2026-08-31, `bad_spec`):** Review found ambiguous zero-v1 precedence, conflated malformed and unsupported identities, under-authorized evidence and no-change applicability paths, missing teardown, no fail-closed admission for post-cutover shards, and three verifier gaps around duplicate authority rows, predecessor worktree drift, and marker-line boundaries. The contract now orders invalid before unsupported before unknown, preserves only structurally valid unsupported identities, requires unanimous authenticated candidate-owner authority with expiry and teardown, binds no-change declarations to an exact unanimously approved seam review, and gates every new shard before reservation. The verifier now requires five authority rows before mapping, staged/worktree predecessor equality, and complete-line markers. **KEEP:** every earlier KEEP item; exact frozen-v1 and candidate identities; composite selection; immutable history; planning-only approval; exact two-path scope; and zero runtime, state, topology, test, v1, ledger, or sprint-status changes.

## Review Triage Log

### 2026-08-30 — Review pass
- verdicts: 33 findings — high 3, medium 17, low 1, false 12, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind hunter: the unrelated `deferred-work.md` rewrite makes the Story 4.6 candidate exceed two paths — the initial clean gate passed before that concurrent staged change appeared, section 10 permits pre-existing work outside the candidate, and the story commit is constrained to the wrapper and successor pathspec.
  - `[false]` `[reject]` Blind hunter: `status: in-review` contradicts the eventual operator handoff — `in-review` is the workflow-mandated transient status during this review and will be replaced only after review and commit complete.
  - `[false]` `[reject]` Blind hunter: checked tasks conflict with empty review logs and iteration zero — this was the first active review pass, the log is populated by this entry, and `review_loop_iteration` counts bad-spec loopbacks rather than ordinary review execution.
  - `[medium]` `[bad_spec]` Blind hunter: the `python3` verification item was prose rather than an executable command — the plan now embeds the exact static byte/frontmatter/clause/matrix test that the implementation must run.
  - `[medium]` `[bad_spec]` Blind hunter: documented post-commit scope commands did not reproduce the claimed staged pre-commit check — the plan now specifies separate exact `git diff --cached` pre-commit and baseline-to-`HEAD` post-commit commands.
  - `[false]` `[reject]` Blind hunter: complete-worktree validation has no required fail-closed tool — the contract requires inspection rather than a publication format, and exact candidate-commit name-status plus complete `git status` inspection detects whether unrelated work entered the candidate while allowing it to remain outside.
  - `[medium]` `[bad_spec]` Blind hunter: wrapper approval asks for "current" owners while the successor binds owners at the candidate commit — the frontmatter action now resolves the complete role membership from the candidate commit's immutable allowlist.
  - `[false]` `[reject]` Blind hunter: "reviewed content" lacks identity and an omitted record format makes approval impossible — candidate commit, successor blob, and normative digest jointly identify the reviewed bytes, while section 8 deliberately delegates publication encoding without weakening the required authenticated fields.
  - `[high]` `[defer]` Blind hunter: the concurrent ledger migration is invisible to `check-deferred-work.py` — verified 455 `### DW-*` records but checker JSON returned every count as zero with exit 0; this is external to Story 4.6 and must be fixed by the ledger/governance owner.
  - `[medium]` `[defer]` Blind hunter: the concurrent migration marks resolved or closed legacy records open — verified examples DW-62, DW-71, DW-73, DW-75, DW-296, DW-297, and DW-450; the story must preserve rather than edit that external change.
  - `[medium]` `[defer]` Blind hunter: DW-6 loses its deliberate accepted disposition under an outer open status — verified the accepted text is flattened into `reason` while the record status is `open`; external ledger-owner work.
  - `[medium]` `[defer]` Blind hunter: reconciliation prose became actionable open records — verified resolved Story 2.8 reconciliation is represented as open DW records; external ledger-owner work.
  - `[medium]` `[defer]` Blind hunter: structured provenance, ownership, evidence, severity, and disposition fields were flattened into `reason` — verified on migrated records including DW-6/DW-7; external ledger-owner work.
  - `[medium]` `[defer]` Blind hunter: generated ledger locations are truncated or non-actionable — verified missing closing braces and symbol-only locations; external ledger-owner work.
  - `[medium]` `[defer]` Blind hunter: the migration changes a whitespace reproducer from three spaces to one — the reviewed diff shows byte-changing normalization in external ledger data; ownership remains outside Story 4.6.
  - `[medium]` `[defer]` Blind hunter: migrated origin headings misattribute records from other stories — verified flattened origin metadata cannot preserve the actual source story reliably; external ledger-owner work.
  - `[low]` `[defer]` Blind hunter: a machine-local absolute `source_spec` remains in migrated reason text — verified at DW-362/DW-363-area records; low portability harm in external ledger work.
  - `[high]` `[defer]` Edge-case hunter: 455 structured records are silently omitted by the bullet-only governance parser — independently reproduced by the zero-count successful checker run; same external checker/ledger root cause.
  - `[medium]` `[defer]` Edge-case hunter: a closed regression class is reopened as DW-450 — verified `status: closed` inside `reason` and outer `status: open`; external ledger-owner work.
  - `[medium]` `[defer]` Edge-case hunter: top-level `source_spec` provenance is lost — verified it is flattened into free text and unavailable to structured consumers; external ledger-owner work.
  - `[medium]` `[defer]` Edge-case hunter: leading-dot repository locations are stripped — verified `.github/...` becomes `github/...`, breaking path resolution; external ledger-owner work.
  - `[medium]` `[defer]` Edge-case hunter: placeholder braces are truncated in generated locations — verified `acceptances/{subject_sha256}` becomes `acceptances/{subject_sha256`; external ledger-owner work.
  - `[false]` `[reject]` Edge-case hunter: wrapper remains unfinished at `in-review` — this is the mandated review-stage lifecycle value, not the finalized artifact value.
  - `[false]` `[reject]` Edge-case hunter: staged `deferred-work.md` necessarily violates the committed two-path scope — the file is pre-existing unrelated work and is excluded through an explicit story-only commit pathspec.
  - `[medium]` `[bad_spec]` Edge-case hunter: owner membership can drift between candidate and approval — the amended operator action and re-derived normative approval contract use only candidate-commit immutable membership.
  - `[high]` `[defer]` Verification-gap reviewer: normal docs validation treats the structured ledger as empty and all ledger-governance tests are skipped — verified the bullet-only parser and zero-count successful run; external governance-owner work.
  - `[medium]` `[defer]` Verification-gap reviewer: migrated resolved entries retain outer open status — verified multiple cited records; external ledger-owner work.
  - `[false]` `[reject]` Intent auditor: the wrapper lifecycle diverges from the requested operator handoff — review status is transient and finalization occurs only after commit and review evidence.
  - `[false]` `[reject]` Intent auditor: the unrelated ledger migration dominates the unified diff and therefore the story scope — it appeared after the clean baseline gate and remains outside the pathspec-constrained candidate commit.
  - `[medium]` `[bad_spec]` Intent auditor: document verification was only self-reported and no executable static test appeared in the diff — the plan now contains and requires the exact static contract/matrix test before any claims are recorded.
  - `[false]` `[reject]` Intent auditor: sharding runtime behavior is not exercised — the defensible and implemented intent is explicitly a spec renegotiation; production evidence is an operator action and runtime implementation is unauthorized.
  - `[false]` `[reject]` Intent auditor: orchestrator status does not prove verification — the diff correctly supplies content/scope evidence independently and leaves `sprint-status.yaml` untouched.
  - `[false]` `[reject]` Intent auditor: no commit exists yet despite the committed-outcome reading — commit is intentionally after review; the finding observes an intermediate workflow state rather than the finalized outcome.

### 2026-08-30 — Review pass 2
- verdicts: 38 findings — high 6, medium 18, low 1, false 13, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind hunter: the unrelated ledger rewrite is necessarily Story 4.6 candidate content — it is pre-existing concurrent staged work, and the amended whole-commit assertion plus explicit story-only pathspec commit proves it remains outside the candidate.
  - `[false]` `[reject]` Blind hunter: transient `in-review` makes the final `awaiting-operator` claim false — the embedded final-state test ran before review and will run again after finalization; review status is intentionally temporary.
  - `[medium]` `[bad_spec]` Blind hunter: identity validation read mutable worktree bytes rather than staged candidate blobs — the verifier now loads each story artifact from Git's index and separately requires no unstaged story diff before commit.
  - `[high]` `[bad_spec]` Blind hunter: the path-restricted staged scope command could not detect another candidate path — final scope is now asserted over the complete baseline-to-`HEAD` name-status set after an explicit story-only commit.
  - `[high]` `[bad_spec]` Blind hunter: enumerated forbidden surfaces left most repository paths unchecked — the amended whole-commit equality permits exactly two rows and therefore covers every repository path.
  - `[medium]` `[bad_spec]` Blind hunter: post-commit checks neither failed on modified story bytes nor revalidated committed identity — finalization now requires index/worktree equality with `HEAD` and reruns the staged-blob verifier after commit.
  - `[medium]` `[bad_spec]` Blind hunter: malformed extra clause rows could evade the strict row regex — the verifier now counts every `| \`V1-` line in the bounded clause section and requires all 19 to parse.
  - `[medium]` `[bad_spec]` Blind hunter: invented IDs or duplicate predecessor ranges could pass — the verifier now compares the exact ID set and requires 19 unique source ranges.
  - `[medium]` `[bad_spec]` Blind hunter: arbitrary non-empty dispositions could pass — every disposition must now begin with `Retained`, `Amended`, or `Superseded`.
  - `[false]` `[reject]` Blind hunter: the mixed-position static test claims to prove every broad acceptance scenario — it is explicitly the matrix-row contract test; semantic completeness is independently judged by review and is not claimed by its PASS label.
  - `[medium]` `[bad_spec]` Blind hunter: duplicate frontmatter keys could be silently accepted by `yaml.safe_load` — the exact verifier now uses a loader that rejects every duplicate mapping key.
  - `[medium]` `[bad_spec]` Blind hunter: an empty or duplicate candidate owner set could make approval vacuous — the normative contract and verifier now require a non-empty unique set of authenticated stable identities from the candidate allowlist.
  - `[false]` `[reject]` Blind hunter: omission of one approval-record serialization makes the operator action impossible — the candidate/blob/digest identify the reviewed bytes and the authenticated field requirements are format-independent; section 8 intentionally delegates publication encoding.
  - `[medium]` `[bad_spec]` Blind hunter: capacity evidence had no validity identity or revalidation trigger — the successor must now bind trace, provider, topology, limits, and validity window and rerun evidence after any relevant drift.
  - `[high]` `[defer]` Blind hunter: structured deferred-work records remain invisible to the bullet-only checker — reproduced as 455 headings and a zero-count successful result; unrelated external ledger/governance ownership.
  - `[medium]` `[defer]` Blind hunter: accepted/resolved/closed ledger records are reopened as `open` — verified cited examples; unrelated external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: migration flattens machine-readable provenance and dispositions — verified only a small minority retain top-level source/severity; unrelated external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: generated locations lose dots/braces or contain non-locations — verified examples; unrelated external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: migrated origins conflict with retained source provenance — verified cited cross-story attribution; unrelated external ledger ownership.
  - `[low]` `[defer]` Blind hunter: absolute machine-local paths remain in reason text — verified portability leak, but it is external ledger data and low impact relative to the governance failures.
  - `[medium]` `[defer]` Blind hunter: canonical open-record owner/review/grouping metadata is missing — verified the migrated shape cannot satisfy the current checker vocabulary even after parser support; unrelated external ledger ownership.
  - `[high]` `[defer]` Edge-case hunter: structured records are absent from governance input — independently reproduced; same external parser/migration root cause.
  - `[medium]` `[defer]` Edge-case hunter: DW-450's closed status is reopened — verified outer `open` contradicts retained closure; unrelated external ledger ownership.
  - `[medium]` `[defer]` Edge-case hunter: `source_spec` and accepted disposition are flattened — verified at DW-6; unrelated external ledger ownership.
  - `[medium]` `[defer]` Edge-case hunter: leading-dot repository paths are corrupted — verified `.github` becomes `github`; unrelated external ledger ownership.
  - `[medium]` `[defer]` Edge-case hunter: placeholder locations lose closing braces — verified at the acceptance path; unrelated external ledger ownership.
  - `[high]` `[bad_spec]` Edge-case hunter: post-commit checks could accept extra committed paths — the exact complete baseline-to-`HEAD` name-status assertion now rejects every additional path.
  - `[medium]` `[bad_spec]` Edge-case hunter: worktree bytes could differ from staged/committed bytes — the verifier now reads index blobs and finalization requires story paths equal `HEAD` before revalidation.
  - `[false]` `[reject]` Edge-case hunter: `in-review` is contradictory completion evidence — it is the workflow's temporary review state, not the finalized handoff.
  - `[high]` `[defer]` Verification-gap reviewer: the migrated ledger makes docs validation vacuously green and its tests are skipped — independently reproduced; unrelated external governance ownership.
  - `[false]` `[reject]` Intent auditor: the story is uncommitted — review necessarily precedes the required explicit story-only commit.
  - `[false]` `[reject]` Intent auditor: wrapper lifecycle is not yet `awaiting-operator` — review lifecycle is temporary and finalization occurs only after review and commit.
  - `[false]` `[reject]` Intent auditor: the embedded test cannot pass in the review diff — it validates final staged blobs, not the temporary unstaged review-status mutation, and is rerun after finalization.
  - `[false]` `[reject]` Intent auditor: external staged ledger content is part of the candidate — exact whole-commit verification distinguishes the eventual two-path candidate from preserved unrelated index state.
  - `[false]` `[reject]` Intent auditor: runtime behavior is untested — the selected intent is a specification renegotiation and expressly leaves production evidence and implementation unauthorized.
  - `[false]` `[reject]` Intent auditor: unchanged semantic sections mean no renegotiation occurred — the work reviews and exact-content-binds the simplified successor as a new candidate; a diff need not rewrite sound semantic clauses to make them authoritative candidates.
  - `[false]` `[reject]` Intent auditor: orchestrator ownership diverges — `sprint-status.yaml` remains untouched and is not used as verification.
  - `[false]` `[reject]` Intent auditor: skill/subagent use is not observable in the diff — that is a process property, not an artifact defect, and the workflow supplied it outside Git content.

### 2026-08-30 — Review pass 3
- verdicts: 33 findings — high 5, medium 15, low 1, false 12, maybe-false 0
- findings:
  - `[high]` `[defer]` Verification-gap reviewer: the concurrent structured ledger remains invisible to the bullet-only governance checker — reproduced 455 `### DW-*` records with a successful all-zero checker report; this is pre-existing external ledger/governance work and the Story 4.6 run must not edit it.
  - `[high]` `[defer]` Verification-gap reviewer: migrated DW identifiers conflict with the existing decision journal — verified `DW-450` names unrelated work in the ledger and `.bmad-loop/decisions.json`, while journal IDs `DW-459` and `DW-460` have no migrated record; external ledger-orchestrator ownership.
  - `[medium]` `[defer]` Verification-gap reviewer: completed ledger records are reopened by outer `status: open` fields — verified accepted/resolved/closed retained text at cited records; external ledger ownership.
  - `[high]` `[bad_spec]` Blind hunter: `PYTHONOPTIMIZE=1` disables every verifier assertion while leaving six green prints — the plan now refuses optimized execution before any assertion so a green run cannot be vacuous.
  - `[medium]` `[bad_spec]` Blind hunter: the declared successor file SHA-256 was never recomputed — the plan now hashes the staged successor and compares the complete-file SHA-256 to wrapper frontmatter.
  - `[medium]` `[bad_spec]` Blind hunter: wrapper approval and implementation flags were not cross-checked — the plan now requires both staged frontmatters to say approval absent and implementation unauthorized.
  - `[medium]` `[bad_spec]` Blind hunter: wrapper baseline, predecessor, successor-path, and superseded identities could drift — the plan now compares every declared static identity to canonical values and both staged artifacts.
  - `[high]` `[bad_spec]` Blind hunter: the 19 clause rows could be repointed to arbitrary predecessor ranges with recomputed hashes — the plan now pins the complete canonical ID-to-range-to-digest mapping before reproducing each range.
  - `[false]` `[reject]` Blind hunter: the 19 mapped clauses must be non-overlapping and collectively cover the predecessor — the contract binds 19 semantic source fragments, not a partition of every predecessor byte; canonical tuple pinning supplies the required identity guarantee.
  - `[medium]` `[bad_spec]` Blind hunter: current bytes did not prove predecessor provenance at commit `5ddda34f2ff0ffb0f72a60c44b265f2e4838a332` — the plan now loads that exact commit/path and compares its bytes to the staged frozen predecessor.
  - `[false]` `[reject]` Blind hunter: duplicate JSON object keys in the candidate allowlist can silently change current owners — the immutable candidate allowlist has no duplicate keys and is outside this two-path change; duplicate-key rejection was nevertheless added as a defense-in-depth verifier property.
  - `[false]` `[reject]` Blind hunter: consecutive-hyphen GitHub names make the current owner set malformed — the only candidate owner is `jpiquot`, so the claimed bad outcome does not occur; the syntax check was tightened without changing the owner source.
  - `[false]` `[reject]` Blind hunter: syntax validation falsely proves external authentication of owners — the verifier claims candidate allowlist structure and stable identifiers only; authenticated approval remains an explicit human operator action.
  - `[false]` `[reject]` Blind hunter: prefix-only operator-action validation lets the current instructions be arbitrary — both staged action lists contain the exact complete imperative instructions required by the intent; exact-list comparison was added without changing their content.
  - `[medium]` `[bad_spec]` Blind hunter: semantic phrase checks searched detached successor prose outside the hashed range — the plan now performs every scope, authority, comparison, and evidence phrase check against normative bytes only.
  - `[false]` `[reject]` Blind hunter: an unbounded validity window necessarily evades the gate — a downstream evidence specification owns the duration and method; the candidate requires that exact validity identity and expiry be bound rather than prescribing one universal duration.
  - `[medium]` `[bad_spec]` Blind hunter: capacity evidence could survive a changed implementation artifact or measurement method — the plan now binds both identities and requires revalidation on their drift.
  - `[medium]` `[bad_spec]` Blind hunter: negative signed v1 positions had no specified validation result — the plan now requires negative v1 scalars to produce `InvalidPosition` while zero alone remains `UnknownPosition`.
  - `[high]` `[defer]` Blind hunter: the concurrent ledger migration makes deferred-work governance vacuously green — independently reproduced and pre-existing outside Story 4.6; preserve it for the external owner.
  - `[medium]` `[defer]` Blind hunter: the concurrent ledger reopens resolved and closed records — verified cited outer/inner status contradictions; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: the concurrent ledger flattens provenance and governance metadata — verified canonical fields are embedded in free text and unavailable to the current checker; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: concurrent ledger locations lose braces or leading dots — verified cited malformed paths; external ledger ownership.
  - `[medium]` `[bad_spec]` Edge-case hunter: a changed sampling or statistical method did not invalidate capacity evidence — the plan now binds measurement-method identity and reruns evidence on drift.
  - `[low]` `[bad_spec]` Edge-case hunter: validity-window boundary semantics were ambiguous at the expiry instant — the plan now requires an exclusive UTC expiry and rejection at or after that instant.
  - `[medium]` `[defer]` Edge-case hunter: migrated ledger locations lose structural suffixes — verified in the concurrent ledger diff; external ledger ownership.
  - `[medium]` `[defer]` Edge-case hunter: legacy non-open dispositions become outer open records — verified in the concurrent ledger diff; external ledger ownership.
  - `[medium]` `[bad_spec]` Edge-case hunter: the successor claimed a validity profile while binding only a window — the plan now binds the validity-profile authority and derivation in addition to its exclusive UTC expiry.
  - `[false]` `[reject]` Intent auditor: the wrapper is not yet committed or `awaiting-operator` — `in-review` and an absent commit are mandatory transient workflow states; finalization occurs only after this review loop converges.
  - `[false]` `[reject]` Intent auditor: static checks do not perform human approval or production evidence — those actions are intentionally outside the repository and are the reason the final state is `awaiting-operator`.
  - `[false]` `[reject]` Intent auditor: most shard semantics predate the diff — Story 4.6 reviews and content-binds the simplified semantic candidate; sound retained clauses need not be rewritten to become part of the exact candidate.
  - `[false]` `[reject]` Intent auditor: runtime and automated test surfaces are unchanged — the captured intent is specification-only and expressly forbids runtime implementation before approval and evidence.
  - `[false]` `[reject]` Intent auditor: the complete review diff has three paths rather than the candidate's two — the third path is preserved concurrent index work that appeared after the clean gate; exact story-only commit and whole-commit verification exclude it.
  - `[false]` `[reject]` Intent auditor: reviewing the external ledger conflicts with preserving it — the workflow deliberately reviews the complete baseline diff for contamination while candidate scope and user authority require leaving that change untouched and uncommitted by this story.

### 2026-08-30 — Review pass 4
- verdicts: 41 findings — high 5, medium 19, low 2, false 15, maybe-false 0
- findings:
  - `[high]` `[defer]` Verification-gap reviewer: the concurrent structured ledger makes deferred-work verification vacuously green — reproduced 455 records and 446 open statuses while the checker returned all zero counts and exit 0; external ledger/governance ownership.
  - `[high]` `[defer]` Blind hunter: the concurrent ledger format is invisible to the bullet-only checker — independently reproduced; preserve the unrelated change for its owner.
  - `[medium]` `[defer]` Blind hunter: open migrated records lack owner, review date, and grouping — verified across the concurrent ledger; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: DW-6 loses its accepted disposition under outer `open` — verified in the concurrent ledger; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: resolved and closed records are reopened — verified the cited records in the concurrent ledger; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: reconciliation narratives become actionable open work — verified DW-24 and DW-25; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: provenance, ownership, evidence, resolution, prior status, and severity are flattened into reason text — verified; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: migrated locations are corrupted or non-actionable — verified missing leading dots/braces and code fragments used as locations; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: most migrated records lose structured severity — verified 364 of 455 lack the top-level field; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: migrated origin headings conflict with retained source provenance — verified the cited cross-story record; external ledger ownership.
  - `[low]` `[defer]` Blind hunter: copied full findings create unstable oversized ledger headings — verified in concurrent ledger content; low-impact external ledger quality issue.
  - `[false]` `[reject]` Blind hunter: the ledger rewrite necessarily violates the two-path story commit — it is preserved concurrent index work, and the required explicit pathspec commit plus whole-commit assertion excludes it.
  - `[false]` `[reject]` Blind hunter: checked tasks and `in-review` falsely claim committed finalization — the review status and absent commit are workflow-mandated transient states; tasks describe implementation completion while final commit checks are intentionally later.
  - `[low]` `[bad_spec]` Blind hunter: real-index wording appeared stale after the parent staged review inputs — the recorded result is now explicitly labeled as the fourth-derivation implementation-handoff snapshot, avoiding a claim about current index state.
  - `[high]` `[bad_spec]` Blind hunter: implementation authorization was circular because evidence required an implementation artifact — the plan now permits a separately authorized isolated non-production evidence candidate while continuing to forbid production, migration, cutover, or v2 authority.
  - `[medium]` `[bad_spec]` Blind hunter: only capacity evidence was artifact/drift-bound — the plan now requires every evidence row to bind the tested artifact, provider/configuration, and topology and invalidates all categories on drift.
  - `[medium]` `[bad_spec]` Blind hunter: option capacity comparisons did not bind equivalent artifacts, configurations, and resource budgets — the plan now requires equivalent baselines, optimization policy, provider configuration, resource budget, and measurement method for all three strategies.
  - `[false]` `[reject]` Blind hunter: zero-v1 versus malformed-v2 comparison precedence is ambiguous — structural validation explicitly precedes comparison and `UnknownPosition` applies only to an otherwise-valid zero v1 position, so malformed input yields `InvalidPosition`.
  - `[medium]` `[bad_spec]` Blind hunter: unknown outer metadata versions had no outcome — the plan now requires them to return `UnsupportedScheme` without discarding raw identity.
  - `[medium]` `[bad_spec]` Blind hunter: the verifier did not require the canonical `---` frontmatter opener — the plan now rejects every staged artifact that lacks exact `---\n` opening bytes.
  - `[medium]` `[bad_spec]` Blind hunter: normative predecessor table values could drift independently of verified bytes — the plan now parses the bounded section-1 table and requires the exact five canonical identities.
  - `[false]` `[reject]` Blind hunter: disposition prefixes permit the current rows to be contradictory — every current disposition was semantically reviewed and each exact canonical clause appears once; the static test is not claimed to replace semantic review.
  - `[false]` `[reject]` Blind hunter: substring checks make the current semantics negated or unrelated — the cited current normative sentences are affirmative and unambiguous, and independent review supplies semantic validation beyond structural tests.
  - `[false]` `[reject]` Blind hunter: GitHub login syntax is claimed as external authentication — the verifier checks the immutable candidate roster; authenticated approval remains a separate human action bound to that roster.
  - `[high]` `[defer]` Edge-case hunter: structured ledger headings delete checker-visible input — independently reproduced; external ledger/governance ownership.
  - `[medium]` `[defer]` Edge-case hunter: accepted debt is reopened — verified in concurrent DW-6; external ledger ownership.
  - `[medium]` `[defer]` Edge-case hunter: owner and evidence fields become unqueryable reason text — verified in the concurrent ledger; external ledger ownership.
  - `[medium]` `[defer]` Edge-case hunter: resolved Story 2.8 reconciliation becomes false open work — verified; external ledger ownership.
  - `[medium]` `[defer]` Edge-case hunter: dot-prefixed locations lose their leading dot — verified; external ledger ownership.
  - `[medium]` `[bad_spec]` Edge-case hunter: arbitrary four-byte frontmatter prefixes could pass — the plan now requires the exact canonical opening delimiter before YAML parsing.
  - `[false]` `[reject]` Edge-case hunter: case-only duplicate owners affect the candidate — the candidate owner set contains only `jpiquot`; case-fold uniqueness was added as defense in depth.
  - `[false]` `[reject]` Edge-case hunter: contradictory duplicate conformance rows currently pass — the current table has one row per tested scenario; exact-one matching was added as defense in depth.
  - `[false]` `[reject]` Edge-case hunter: unknown clause IDs evade row counting — every `| `V1-` row is counted before regex parsing, so any extra or malformed ID changes the required count or canonical mapping and fails.
  - `[medium]` `[bad_spec]` Edge-case hunter: index-loaded owners need not equal candidate-tree owners when unrelated staging exists — the plan now loads the allowlist from the immutable candidate baseline, which the exact two-path commit leaves unchanged.
  - `[high]` `[bad_spec]` Edge-case hunter: post-commit worktree equality could coexist with different staged story bytes — finalization now requires both worktree and index equality to `HEAD` before rerunning the index-blob verifier.
  - `[false]` `[reject]` Intent auditor: the story does not implement runtime sharding — the defensible selected intent is specification renegotiation and explicitly leaves implementation unauthorized.
  - `[false]` `[reject]` Intent auditor: the wrapper is still `in-review` and uncommitted — those are mandatory transient review states; finalization occurs after convergence.
  - `[false]` `[reject]` Intent auditor: static tests do not execute the production behavior — production evidence is an explicit human-owned operator action and is not claimed by repository-local verification.
  - `[false]` `[reject]` Intent auditor: human approval and evidence remain absent — that is the intended reason for the final `awaiting-operator` handoff, and both artifacts say approval absent and implementation unauthorized.
  - `[false]` `[reject]` Intent auditor: the complete review diff includes the concurrent ledger — full-diff review detects contamination while the story-only commit and whole-commit assertion exclude it without editing or reverting user work.
  - `[false]` `[reject]` Intent auditor: skill and subagent use are not visible in content — those are execution-process properties supplied by the workflow, not artifact defects.

### 2026-08-30 — Review pass 5
- verdicts: 32 findings — high 5, medium 16, low 2, false 9, maybe-false 0
- findings:
  - `[false]` `[reject]` Blind hunter: the concurrent ledger is necessarily part of the story change — commit `a823ef4a` contains exactly the wrapper and successor, while the unrelated staged ledger remains outside it.
  - `[high]` `[defer]` Blind hunter: the concurrent ledger format remains invisible to the bullet-only checker — reproduced all-zero success for 455 structured records; external ledger/governance ownership.
  - `[high]` `[defer]` Blind hunter: migrated ledger IDs conflict with `.bmad-loop/decisions.json` and leave decisions orphaned — verified cited identities; external orchestrator/ledger ownership.
  - `[medium]` `[defer]` Blind hunter: open migrated records lack owner, next-review, and grouping — verified; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: structured provenance and severity are flattened or missing — verified top-level field counts; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: DW-6 loses its accepted disposition under outer `open` — verified; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: reconciliation history becomes actionable open work — verified cited DW-24 through DW-26; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: resolved Story 2.6 and 2.11 defects are reopened — verified cited records; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: owner-ratified accepted debt is reopened — verified cited record; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: closed DW-450 is reopened — verified outer/inner status contradiction; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: generated ledger locations lose leading dots or closing braces — verified; external ledger ownership.
  - `[medium]` `[defer]` Blind hunter: many generated ledger locations are symbols or truncated code rather than paths — verified cited examples; external ledger ownership.
  - `[low]` `[defer]` Blind hunter: migrated reasons retain machine-local absolute paths — verified; low portability and disclosure harm in external ledger data.
  - `[low]` `[bad_spec]` Blind hunter: wrapper Code Map line ranges were stale — the plan now requires derivation to calculate the final normative and detached ranges after all normative edits.
  - `[medium]` `[defer]` Blind hunter: verified external ledger defects had no structured wrapper handoff — earlier `bad_spec` cascades made defers moot; after convergence they must be grouped into the wrapper's single `deferred` list without editing the ledger.
  - `[high]` `[bad_spec]` Blind hunter: unknown outer metadata could not round-trip through a two-variant public union — the plan now requires an opaque raw unsupported-position variant that preserves the exact outer version and payload while remaining unordered.
  - `[medium]` `[bad_spec]` Blind hunter: invalid-versus-unknown precedence could diverge — the plan now states that both operands are fully validated first and any invalid input wins before zero/unknown handling.
  - `[high]` `[bad_spec]` Blind hunter: evidence-only authority still excluded the v2 formats its mandatory proof needs — the plan now expressly permits isolated v2 persisted/public formats, allocator behavior, and topology solely inside the non-production evidence candidate.
  - `[medium]` `[bad_spec]` Blind hunter: a Story 4.5 no-change applicability declaration could not satisfy universal empirical production evidence — the plan now distinguishes content-bound applicability declarations from empirical rows and requires empirical evidence only when the declaration identifies an affected seam.
  - `[medium]` `[bad_spec]` Blind hunter: near-duplicate marker tokens with trailing text evaded marker counting — the verifier now counts unique bare tokens and separately requires exact LF termination.
  - `[high]` `[bad_spec]` Edge-case hunter: unknown metadata versions lacked a lossless public representation — same opaque-variant root cause and amendment as the blind finding.
  - `[medium]` `[bad_spec]` Edge-case hunter: exclusive expiry had no canonical parse format — the plan now requires UTC `YYYY-MM-DDTHH:MM:SSZ` at second precision and rejects every other encoding.
  - `[medium]` `[defer]` Edge-case hunter: migrated ledger records lack source severity — verified in concurrent external data.
  - `[medium]` `[defer]` Edge-case hunter: closed legacy work is migrated as open — verified in concurrent external data.
  - `[false]` `[reject]` Edge-case hunter: wrapper `in-review` contradicts the operator handoff — this is the mandatory transient review status and is finalized after convergence.
  - `[false]` `[reject]` Edge-case hunter: committed story equality cannot be reproduced — the only difference is the transient review-status byte; exact post-commit equality passed before review and will be rerun after finalization.
  - `[false]` `[reject]` Intent auditor: final lifecycle is not visible in the review snapshot — commit `a823ef4a` already proves agent-capable work was committed, while wrapper finalization intentionally follows review convergence.
  - `[false]` `[reject]` Intent auditor: the transient wrapper status differs from final `awaiting-operator` — review status is an intermediate workflow property, not the final handoff.
  - `[false]` `[reject]` Intent auditor: the supplied baseline diff includes unrelated ledger work — the committed candidate excludes it and leaves that staged user/orchestrator change untouched.
  - `[false]` `[reject]` Intent auditor: static checks do not exercise runtime sharding — the selected defensible intent is specification-only and defers runtime work until approval and evidence.
  - `[false]` `[reject]` Intent auditor: human approval and production evidence remain external — their absence is accurately recorded and drives `awaiting-operator`; repository checks do not claim otherwise.
  - `[false]` `[reject]` Intent auditor: skill/subagent execution is not shown by file content — this is a process property, not an artifact defect.

### 2026-08-31 — Review pass 6
- verdicts: 44 findings — high 9, medium 20, low 1, false 14, maybe-false 0
- findings:
  - `[high]` `[defer]` Blind hunter: the concurrent structured ledger is invisible to the bullet-only checker — already captured by the wrapper's high-severity grouped ledger-governance deferral; Story 4.6 leaves the ledger untouched.
  - `[medium]` `[defer]` Blind hunter: accepted and resolved ledger work is reopened — verified and covered by the existing grouped external deferral.
  - `[medium]` `[defer]` Blind hunter: closed DW-450 becomes actionable — verified and covered by the existing grouped external deferral.
  - `[medium]` `[defer]` Blind hunter: structured provenance, severity, disposition, and ownership are flattened — verified and covered by the existing grouped external deferral.
  - `[medium]` `[defer]` Blind hunter: open migrated records lack canonical governance metadata — verified and covered by the existing grouped external deferral.
  - `[medium]` `[defer]` Blind hunter: migrated repository paths lose dots and braces — verified and covered by the existing grouped external deferral.
  - `[medium]` `[defer]` Blind hunter: many migrated locations are symbols rather than actionable files — verified and covered by the existing grouped external deferral.
  - `[low]` `[defer]` Blind hunter: migrated reasons retain machine-local paths — verified low portability harm and covered by the existing grouped external deferral.
  - `[high]` `[defer]` Blind hunter: ledger IDs conflict with the decision journal — verified and covered by the existing grouped external deferral.
  - `[medium]` `[patch]` Blind hunter: zero-v1 versus unsupported/invalid input precedence was difficult to read from list order — patched the ordered outcomes and prose so invalid wins, then unsupported, then otherwise-valid zero/unknown.
  - `[medium]` `[patch]` Blind hunter: malformed recognized v2 data and structurally valid unsupported schemes were not sharply distinguished — patched structural/support classification and broadened the opaque raw identity variant only for valid unsupported identities.
  - `[false]` `[reject]` Blind hunter: an ordinary public object cannot preserve unknown raw identity bytes — the opaque variant explicitly owns the exact raw buffer and forbids interpretation or normalized reserialization.
  - `[false]` `[reject]` Blind hunter: the successor must define payload-size limits — transport and persisted-event size limits are existing implementation constraints outside this spec-only renegotiation; the raw variant creates no new accepted production authority.
  - `[high]` `[patch]` Blind hunter: evidence-only authority had no named approver — patched it to require unanimous authenticated approval from the exact candidate-commit architecture-owner set, with expiry, fencing, and teardown.
  - `[high]` `[patch]` Blind hunter: a no-change Story 4.5 declaration could be self-authored — patched it to require an exact seam diff/review and unanimous authenticated candidate-owner approval.
  - `[false]` `[reject]` Blind hunter: capacity validity can be arbitrarily extended by the implementation author — the exact validity-profile authority and derivation are bound and owner-reviewed; this semantic spec intentionally leaves duration policy to that downstream evidence profile.
  - `[high]` `[patch]` Blind hunter: newly admitted post-cutover pairs lacked a fail-closed first-reservation gate — patched lifecycle authority, collision-free identity, unused generation, readiness/recovery, and checkpoint staleness requirements.
  - `[medium]` `[patch]` Blind hunter: duplicate predecessor authority rows could collapse through `dict` — patched the verifier to require exactly five parsed identity rows before mapping comparison.
  - `[medium]` `[patch]` Blind hunter: marker tokens could be prefixed on a noncanonical line — patched both markers to require start-of-file or preceding LF as well as exact following LF.
  - `[false]` `[reject]` Blind hunter: cumulative baseline scope fails to prove the story candidate — the story candidate is the complete run from captured baseline through final `HEAD`; exact A/M whole-tree equality intentionally permits the workflow's reviewed follow-up commit.
  - `[high]` `[defer]` Edge-case hunter: structured ledger headings disappear from governance — independently verified and covered by the existing grouped external deferral.
  - `[medium]` `[defer]` Edge-case hunter: closed ledger work is reopened — verified and covered by the existing grouped external deferral.
  - `[medium]` `[defer]` Edge-case hunter: source provenance is flattened — verified and covered by the existing grouped external deferral.
  - `[medium]` `[defer]` Edge-case hunter: severity is lost from structured fields — verified and covered by the existing grouped external deferral.
  - `[medium]` `[defer]` Edge-case hunter: open items lack owner/review/grouping — verified and covered by the existing grouped external deferral.
  - `[medium]` `[defer]` Edge-case hunter: dot-prefixed paths are corrupted — verified and covered by the existing grouped external deferral.
  - `[medium]` `[defer]` Edge-case hunter: placeholder paths lose closing braces — verified and covered by the existing grouped external deferral.
  - `[high]` `[defer]` Edge-case hunter: ledger IDs were allocated without reserving decision-journal IDs — verified and covered by the existing grouped external deferral.
  - `[medium]` `[patch]` Edge-case hunter: zero-v1 versus unsupported input outcome was ambiguous — resolved by the same explicit invalid/unsupported/unknown ordering patch.
  - `[high]` `[patch]` Edge-case hunter: evidence-only authority lacked the accountable role — resolved by unanimous authenticated candidate-owner approval and lifecycle controls.
  - `[high]` `[patch]` Edge-case hunter: a false no-seam declaration could bypass Story 4.5 — resolved by required seam diff/review and unanimous candidate-owner approval.
  - `[medium]` `[patch]` Edge-case hunter: duplicate or malformed predecessor authority rows could pass — resolved by exact five-row parsing plus canonical mapping equality.
  - `[medium]` `[patch]` Edge-case hunter: the verifier could miss worktree drift in frozen v1 — patched each exact run to require worktree predecessor bytes equal the staged frozen blob.
  - `[medium]` `[patch]` Edge-case hunter: marker validation omitted the preceding line boundary — resolved by complete-line anchoring for both bare tokens.
  - `[false]` `[reject]` Intent auditor: the diff cannot prove use of the named skill — skill use is an execution-process property supplied by this run, not a content defect.
  - `[false]` `[reject]` Intent auditor: orchestrator status ownership diverges — `sprint-status.yaml` is untouched and absent from candidate history.
  - `[false]` `[reject]` Intent auditor: commit completion is not visible in a unified diff — commit `a823ef4a` and the final reviewed follow-up commit provide Git-history evidence independently of the review snapshot.
  - `[false]` `[reject]` Intent auditor: the wrapper remains `in-review` — that byte is the mandatory transient review state and is finalized to `awaiting-operator` after this pass.
  - `[false]` `[reject]` Intent auditor: imperative operator actions are missing — both artifacts contain the same three exact, non-empty imperative actions.
  - `[false]` `[reject]` Intent auditor: cross-artifact lifecycle verification fails — it passed before review and is rerun after restoring the final wrapper status.
  - `[false]` `[reject]` Intent auditor: the three-path review diff is the story commit — the ledger is concurrent staged work; exact candidate history contains only A wrapper and M successor.
  - `[false]` `[reject]` Intent auditor: the review fails to preserve unrelated ledger work — that change remains staged, byte-preserved, and excluded from both story commits.
  - `[false]` `[reject]` Intent auditor: no runtime sharding implementation exists — the defensible selected story is explicitly a specification renegotiation and keeps implementation unauthorized.
  - `[false]` `[reject]` Intent auditor: repository checks do not perform human approval or production evidence — those external actions are intentionally absent and enumerated for the operator.

### 2026-08-31 — Review pass 7
- verdicts: 35 findings — high 14, medium 5, low 0, false 13, maybe-false 3
- findings:
  - `[maybe-false]` `[defer]` Blind hunter: the fixed Story 4.6 commit template could mislabel future loop commits — the literal is verified, but harm depends on whether the orchestrator resets this run-local unstaged override; the orchestrator lifecycle contract or a subsequent-run observation would settle it.
  - `[false]` `[reject]` Blind hunter: the reviewed Story 4.6 candidate changes four paths and omits the successor — the review snapshot includes preserved concurrent state, while `git diff --name-status 1194dfe5..HEAD` proves the committed candidate is exactly `A` wrapper and `M` successor.
  - `[false]` `[reject]` Blind hunter: wrapper `in-review` conflicts with final `awaiting-operator` — `in-review` is the mandatory transient review state; finalization restores both artifacts to `awaiting-operator` before verification and commit.
  - `[false]` `[reject]` Blind hunter: the path-restricted pre-commit check can silently include unrelated staged paths — the story uses an explicit pathspec commit, separately inspects full status, and follows with an unfiltered exact committed-range assertion.
  - `[high]` `[defer]` Blind hunter: the structured ledger is invisible to the bullet-only checker — independently reproduced as 456 headings with an all-zero successful report; routed to the grouped concurrent ledger-governance deferral without editing the ledger.
  - `[high]` `[defer]` Blind hunter: 447 open migrated records lack owner, review-date, and grouping fields — field counts verify the loss; routed to the grouped concurrent ledger-governance deferral.
  - `[high]` `[defer]` Blind hunter: structured source provenance is lost — only 6 of 456 records retain top-level `source_spec`; routed to the grouped concurrent ledger-governance deferral.
  - `[medium]` `[defer]` Blind hunter: structured severity is lost — only 92 of 456 records retain top-level `severity`; routed to the grouped concurrent ledger-governance deferral.
  - `[high]` `[defer]` Blind hunter: accepted DW-6 is reopened as `open` — the outer status conflicts with its preserved accepted disposition; routed to the grouped concurrent ledger-governance deferral.
  - `[high]` `[defer]` Blind hunter: reconciled or superseded DW-24 through DW-26 become open work — the migrated outer states conflict with their retained resolution text; routed to the grouped concurrent ledger-governance deferral.
  - `[high]` `[defer]` Blind hunter: multiple completed fixes are reopened — sampled DW-62, DW-71, DW-73, DW-75, DW-296, and DW-297 reproduce the conflict; routed to the grouped concurrent ledger-governance deferral.
  - `[high]` `[defer]` Blind hunter: closed historical DW-450 becomes actionable — its retained text says closed and history-only while the migrated outer state is `open`; routed to the grouped concurrent ledger-governance deferral.
  - `[high]` `[defer]` Blind hunter: migrated DW identifiers conflict with the decision journal — ledger DW-450 names different work and decision IDs above DW-456 are orphaned; routed to the grouped concurrent ledger-governance deferral.
  - `[medium]` `[defer]` Blind hunter: migrated locations lose syntax or are symbols rather than paths — malformed brace and symbol examples are present; routed to the grouped concurrent ledger-governance deferral.
  - `[medium]` `[defer]` Blind hunter: migrated records retain machine-local paths — 78 occurrences were reproduced; routed to the grouped concurrent ledger-governance deferral.
  - `[high]` `[defer]` Blind hunter: external repository ownership is flattened into prose — sampled Builds-owned records lack a structured owner-repository field; routed to the grouped concurrent ledger-governance deferral.
  - `[false]` `[reject]` Blind hunter: DW-456 contradicts itself by naming Story 4.6 as `source_spec` — `source_spec` records provenance, not ownership; the item explicitly assigns the separately owned ledger-governance surface and does not authorize Story 4.6 to edit it.
  - `[maybe-false]` `[defer]` Edge-case hunter: the fixed Story 4.6 template will affect another story — the outcome requires the orchestrator to retain a temporary override beyond this run; its reset behavior must be observed or documented.
  - `[high]` `[defer]` Edge-case hunter: heading-based ledger records disappear from governance — the checker parses bullets only and returned zero records; routed to the grouped concurrent ledger-governance deferral.
  - `[medium]` `[defer]` Edge-case hunter: migrated locations have unmatched braces or parentheses — representative malformed locations were verified; routed to the grouped concurrent ledger-governance deferral.
  - `[medium]` `[defer]` Edge-case hunter: machine-local source paths fail outside this workspace — 78 absolute workspace paths were verified; routed to the grouped concurrent ledger-governance deferral.
  - `[high]` `[defer]` Edge-case hunter: terminal legacy records are migrated as open — accepted, resolved, and closed examples were reproduced; routed to the grouped concurrent ledger-governance deferral.
  - `[high]` `[defer]` Edge-case hunter: structured ownership, provenance, and severity are flattened — top-level field counts reproduce the loss; routed to the grouped concurrent ledger-governance deferral.
  - `[false]` `[reject]` Edge-case hunter: the wrapper denies the claimed operator handoff — the observed `in-review` byte is a required transient and is replaced with final `awaiting-operator` before handoff.
  - `[false]` `[reject]` Edge-case hunter: the supplied change cannot satisfy exact candidate scope — the supplied review diff is based on the follow-up revision, while the authoritative candidate range from `1194dfe5` is exactly the required two paths.
  - `[high]` `[defer]` Verification-gap reviewer: normal documentation checks pass without parsing the migrated ledger — the all-zero successful checker output and skipped governance tests reproduce the gap; routed to the grouped concurrent ledger-governance deferral.
  - `[false]` `[reject]` Verification-gap reviewer: the orchestrator's `awaiting-operator` sprint row invalidates Story 4.6 — that row is explicitly orchestrator-owned bookkeeping, not a story artifact or defect, and an auxiliary sprint-planning parser does not own this handoff state.
  - `[high]` `[defer]` Verification-gap reviewer: ledger IDs are not checked against the decision journal — conflicting and orphaned keys were reproduced; routed to the grouped concurrent ledger-governance deferral.
  - `[maybe-false]` `[defer]` Verification-gap reviewer: the fixed commit template will suppress later semantic-release impact — this occurs only if the run-local override survives into later stories; orchestrator reset evidence is required.
  - `[false]` `[reject]` Intent auditor: the final Git candidate is a four-file modification rather than `A` wrapper and `M` successor — the auditor reviewed the whole dirty-tree follow-up snapshot, while candidate history independently proves the exact required scope.
  - `[false]` `[reject]` Intent auditor: no successor hunk means normative v2 was not implemented — the successor was implemented and committed before this resumed review; the current baseline intentionally captures only follow-up lifecycle changes.
  - `[false]` `[reject]` Intent auditor: final handoff state was moved from the wrapper to the sprint tracker — wrapper `in-review` is transient, finalization restores `awaiting-operator`, and the sprint row remains independently owned bookkeeping.
  - `[false]` `[reject]` Intent auditor: `baseline_commit` and `baseline_revision` are conflicting identities — the first binds candidate scope while the second records this resumed workflow's current `HEAD`, as required by the implementation workflow.
  - `[false]` `[reject]` Intent auditor: verification is removed and no runtime tests exercise the contract — Auto Run Result is regenerated after review, all four embedded matrix surfaces ran green, and the intent expressly forbids runtime implementation or test changes.
  - `[false]` `[reject]` Intent auditor: Story 4.6 modifies protected bookkeeping — those bytes are preserved concurrent changes captured by whole-tree review, absent from candidate history and excluded from the story-only commit.

## Design Notes

The current simplified successor is the active semantic draft. Historical digest `2310f121dc48f59713a9c6bbc6ffe2e63be374d4d8ecc6e8d710a0d9cf3674de` and blob `e12fc28b2aed3b1609a4d9b86935dd950357b6d9` identify a larger candidate whose final recorded review still contained unresolved `bad_spec` findings; they are recovery context, not authority. The pre-edit diagnostic digest `bf1a1e8651261de1bcc75bb6f75046d8f7fc93b8824482778da31b0b29aa03c8` is also non-authoritative because correcting the normative scope changes the hashed bytes. Hash only after normative review is complete.

## Verification

**Recorded results (2026-08-30):**

- Frozen-v1 worktree diff: exit `0`; Git blob
  `4c9edb37a8616aa373bd0054057c9e8eace6e0fa`; complete-file SHA-256
  `4bcff794a3c926f45e790ce462d562799db998feeab24aab1527ac6cf9ef1893`.
- Final staged-blob contract and matrix test: the embedded verifier printed all
  six `PASS` lines. A second run with `PYTHONOPTIMIZE=1` exited `1` before any
  assertion with `optimized Python disables verification assertions`, proving
  optimized execution is rejected.
- Final isolated whole-candidate name-status assertion: exactly `A` for this
  wrapper and `M` for the successor. Candidate whitespace validation exited `0`
  with no output.
- Final real-index inspection preserved the pre-existing staged
  `deferred-work.md` change while staging the two story paths. The explicit
  story-only commit excluded that unrelated path without editing or reverting
  it.
- Final post-commit validation reported exactly `A` for this wrapper and `M`
  for the successor relative to the candidate-scope baseline. Both worktree and
  index story bytes equaled `HEAD`, and committed-blob revalidation printed the
  same six `PASS` lines.

**Commands:**

- `git hash-object _bmad-output/implementation-artifacts/spec-dapr-global-event-ordering.md && sha256sum _bmad-output/implementation-artifacts/spec-dapr-global-event-ordering.md` -- expected: blob `4c9edb37a8616aa373bd0054057c9e8eace6e0fa` and file SHA-256 `4bcff794a3c926f45e790ce462d562799db998feeab24aab1527ac6cf9ef1893`.
- Run this exact staged-blob contract and matrix test both before commit and again after the committed-tree equality check below -- expected: six `PASS` lines and no assertion:

  ```bash
  python3 - <<'PY'
  import hashlib
  import json
  from pathlib import Path
  import re
  import subprocess
  import sys

  import yaml

  if sys.flags.optimize:
      raise SystemExit('optimized Python disables verification assertions')

  v1_path = '_bmad-output/implementation-artifacts/spec-dapr-global-event-ordering.md'
  v2_path = '_bmad-output/implementation-artifacts/spec-dapr-global-event-ordering-v2.md'
  wrapper_path = '_bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-global-position-sharding-spec-renegotiation.md'
  allowlist_path = '_bmad-output/implementation-artifacts/1-20-github-approval-role-allowlist.json'
  baseline = '1194dfe59bcbc9b235390d1e46a7dfe4ee115d94'

  class UniqueKeyLoader(yaml.SafeLoader):
      pass

  def unique_mapping(loader, node, deep=False):
      mapping = {}
      for key_node, value_node in node.value:
          key = loader.construct_object(key_node, deep=deep)
          assert key not in mapping, f'duplicate YAML key: {key}'
          mapping[key] = loader.construct_object(value_node, deep=deep)
      return mapping

  UniqueKeyLoader.add_constructor(yaml.resolver.BaseResolver.DEFAULT_MAPPING_TAG, unique_mapping)

  def staged(path):
      return subprocess.check_output(['git', 'show', f':{path}'])

  def frontmatter(payload):
      assert payload.startswith(b'---\n')
      text = payload.decode('utf-8')
      end = text.index('\n---\n', 4)
      return yaml.load(text[4:end], Loader=UniqueKeyLoader)

  def unique_json_object(pairs):
      mapping = {}
      for key, value in pairs:
          assert key not in mapping, f'duplicate JSON key: {key}'
          mapping[key] = value
      return mapping

  v1, v2, wrapper = staged(v1_path), staged(v2_path), staged(wrapper_path)
  assert Path(v1_path).read_bytes() == v1, 'worktree predecessor differs from staged predecessor'
  for path, payload in ((v1_path, v1), (v2_path, v2), (wrapper_path, wrapper)):
      payload.decode('utf-8', errors='strict')
      assert not payload.startswith(b'\xef\xbb\xbf') and b'\r' not in payload and payload.endswith(b'\n'), path

  v1_lines = v1.splitlines(keepends=True)
  assert hashlib.sha256(v1).hexdigest() == '4bcff794a3c926f45e790ce462d562799db998feeab24aab1527ac6cf9ef1893'
  assert hashlib.sha256(b''.join(v1_lines[11:35])).hexdigest() == '90be324c35d1545fd7c4dd53393ef27b08d2e6a3891d1bc9c6f38c9145740c10'
  assert hashlib.sha256(b''.join(v1_lines[10:36])).hexdigest() == 'c827761ba1f58aa6fde85ca8acedfdfdcc5097cbcbd470d2887a1e4d073d5d2c'
  assert subprocess.run(['git', 'hash-object', '--stdin'], input=v1, stdout=subprocess.PIPE).stdout.decode().strip() == '4c9edb37a8616aa373bd0054057c9e8eace6e0fa'
  provenance_commit = '5ddda34f2ff0ffb0f72a60c44b265f2e4838a332'
  assert subprocess.check_output(['git', 'show', f'{provenance_commit}:{v1_path}']) == v1
  v2_text = v2.decode('utf-8')
  clause_section = v2_text[v2_text.index('### 1.1 Exact disposition'):v2_text.index('## 2. Shard selection')]
  clause_lines = [line for line in clause_section.splitlines() if line.startswith('| `V1-')]
  rows = re.findall(r'^\| `(V1-[A-Z]+-[0-9]{2})` \| `(L([0-9]+):B([0-9]+)-B([0-9]+))` \| `([0-9a-f]{64})` \| ([^|]+) \|$', clause_section, re.MULTILINE)
  expected_clauses = {
      'V1-PROBLEM-01': ('L15:B13-B152', '0c68cd6d7d0f2c094d287ed44055803615d70374d5fa6896e48907e8979bd427'),
      'V1-PROBLEM-02': ('L15:B153-B317', '6edf7a21a1cd7be910fa0305694e45c85f7812547466a48134219fc3f7571f83'),
      'V1-APPROACH-01': ('L17:B14-B143', '69485cd508cd8b029e17f3fb7bc547214d6abac5ac19983a00036f192ef9af5b'),
      'V1-APPROACH-02': ('L17:B145-B276', '292f6a8c92901b8613d1ca1f2ec1a5835d5f32489864f782f31880bbe8a10803'),
      'V1-APPROACH-03': ('L17:B277-B384', 'cba5cd2562f1295274d034ee68c5caad2012d796ebc444e06538a1b553e918f1'),
      'V1-ALWAYS-01': ('L21:B12-B78', '24f68313de132e96bc578232fb45bb0e0c9b0281a4fc8fd3a6b7b187076c80c1'),
      'V1-ALWAYS-02': ('L21:B79-B131', 'c80a0344e68fb4272404b89b92ea0d13a4b51578dac61345ca2060ef4bc51e35'),
      'V1-ALWAYS-03': ('L21:B132-B215', '4cc4c1b73f6421db7072c555aae9c359378b704264a302d0105e66c3d18dc60a'),
      'V1-ALWAYS-04': ('L21:B216-B261', 'ae9052038db96ca79619ea3638b31da38174531b1dbd1a0e8e5e70c8c84aaf28'),
      'V1-ASK-01': ('L23:B15-B81', '10af81fc0e662671e4e4c9cb25194bef9a59d600403f9f8dc28b158f2de57e3d'),
      'V1-ASK-02': ('L23:B83-B126', '58545c552fe030a77258c1ebd1af20edcbffb1cea173194eb0840d3de1c75543'),
      'V1-ASK-03': ('L23:B131-B194', '1ae24060b647e77a702b1d4ba8e33e95db35a58686e440cd6e67e348b682fa90'),
      'V1-NEVER-01': ('L25:B11-B76', 'fb3495c3d6c9e0b3045ed876a65289776e606e21e12e9141195317553010548f'),
      'V1-NEVER-02': ('L25:B77-B162', 'd35c61b7fc7112389855ef766a32605dc55728f2b34cc67bc38b054166723875'),
      'V1-NEVER-03': ('L25:B163-B227', 'eb7af1f2df5fd0291e06ada3f868715ee0bf8f791c23e4dfce29192856736e11'),
      'V1-MATRIX-01': ('L31:B0-B192', '537c943ab6fd978efb4e904316a6f5ee2ebc79a07f054763279ad51c723caff1'),
      'V1-MATRIX-02': ('L32:B0-B197', '084b4196420fb288edb4defc630e4e65d912015a95895b75d77422329c43f699'),
      'V1-MATRIX-03': ('L33:B0-B145', '973e786b859b14b84d0012ed74216ff32cf10097d0898db32458634396ec7110'),
      'V1-MATRIX-04': ('L34:B0-B180', '4656e87697efd4547a9ea51ff987f17e346840bbbfccfcbad55e87d19f6ad355'),
  }
  assert len(clause_lines) == len(rows) == 19
  assert {row[0]: (row[1], row[5]) for row in rows} == expected_clauses
  for clause_id, _, line_text, start_text, end_text, declared, disposition in rows:
      line = v1_lines[int(line_text) - 1].removesuffix(b'\n')
      start, end = int(start_text), int(end_text)
      assert 0 <= start < end <= len(line) and hashlib.sha256(line[start:end]).hexdigest() == declared, clause_id
      assert disposition.strip().startswith(('Retained', 'Amended', 'Superseded')), clause_id
  print('matrix/predecessor-binding: PASS')

  begin_token = b'<!-- HX-GPOS-V2-NORMATIVE-BEGIN -->'
  end_token = b'<!-- HX-GPOS-V2-NORMATIVE-END -->'
  assert v2.count(begin_token) == v2.count(end_token) == 1
  begin_at, end_at = v2.index(begin_token), v2.index(end_token)
  assert begin_at < end_at
  assert begin_at == 0 or v2[begin_at - 1:begin_at] == b'\n'
  assert end_at == 0 or v2[end_at - 1:end_at] == b'\n'
  assert v2[begin_at:begin_at + len(begin_token) + 1] == begin_token + b'\n'
  assert v2[end_at:end_at + len(end_token) + 1] == end_token + b'\n'
  normative = v2[begin_at + len(begin_token) + 1:end_at]
  normative_text = normative.decode('utf-8')
  authority_section = normative_text[normative_text.index('## 1. Authority'):normative_text.index('### 1.1 Exact disposition')]
  authority_matches = re.findall(r'^\| ([^|]+?) \| `([^`]+)` \|$', authority_section, re.MULTILINE)
  assert len(authority_matches) == 5
  authority_rows = dict(authority_matches)
  assert authority_rows == {
      'Baseline commit': provenance_commit,
      'Git blob': '4c9edb37a8616aa373bd0054057c9e8eace6e0fa',
      'Complete file SHA-256': '4bcff794a3c926f45e790ce462d562799db998feeab24aab1527ac6cf9ef1893',
      'Frozen inner bytes SHA-256': '90be324c35d1545fd7c4dd53393ef27b08d2e6a3891d1bc9c6f38c9145740c10',
      'Complete frozen element SHA-256': 'c827761ba1f58aa6fde85ca8acedfdfdcc5097cbcbd470d2887a1e4d073d5d2c',
  }
  digest = hashlib.sha256(normative).hexdigest()
  v2_fm, wrapper_fm = frontmatter(v2), frontmatter(wrapper)
  assert re.fullmatch(r'[0-9a-f]{64}', digest)
  assert digest == v2_fm['normative_sha256'] == wrapper_fm['normative_sha256']
  assert re.findall(r'^\| Normative content SHA-256 \| `([0-9a-f]{64})` \|$', v2_text, re.MULTILINE) == [digest]
  v2_blob = subprocess.run(['git', 'hash-object', '--stdin'], input=v2, stdout=subprocess.PIPE).stdout.decode().strip()
  assert v2_blob == wrapper_fm['successor_blob']
  assert hashlib.sha256(v2).hexdigest() == wrapper_fm['successor_sha256']
  expected_wrapper = {
      'baseline_commit': '1194dfe59bcbc9b235390d1e46a7dfe4ee115d94',
      'baseline_revision': '924ddcca14af3efd44d8c0f8bd5bc98fc1ff3d89',
      'predecessor_path': v1_path,
      'predecessor_blob': '4c9edb37a8616aa373bd0054057c9e8eace6e0fa',
      'predecessor_sha256': '4bcff794a3c926f45e790ce462d562799db998feeab24aab1527ac6cf9ef1893',
      'predecessor_frozen_inner_sha256': '90be324c35d1545fd7c4dd53393ef27b08d2e6a3891d1bc9c6f38c9145740c10',
      'predecessor_frozen_element_sha256': 'c827761ba1f58aa6fde85ca8acedfdfdcc5097cbcbd470d2887a1e4d073d5d2c',
      'successor_path': v2_path,
      'superseded_normative_sha256': '2310f121dc48f59713a9c6bbc6ffe2e63be374d4d8ecc6e8d710a0d9cf3674de',
      'approval_state': 'absent',
      'implementation_authorized': False,
  }
  assert all(wrapper_fm[key] == value for key, value in expected_wrapper.items())
  assert v2_fm['predecessor_path'] == v1_path
  assert v2_fm['predecessor_blob'] == expected_wrapper['predecessor_blob']
  assert v2_fm['predecessor_sha256'] == expected_wrapper['predecessor_sha256']
  assert v2_fm['superseded_normative_sha256'] == expected_wrapper['superseded_normative_sha256']
  assert v2_fm['status'] == wrapper_fm['status'] == 'awaiting-operator'
  assert v2_fm['approval_state'] == wrapper_fm['approval_state'] == 'absent'
  assert v2_fm['implementation_authorized'] is wrapper_fm['implementation_authorized'] is False
  expected_actions = [
      'Approve the exact committed successor as every architecture_owner resolved from the candidate commit immutable allowlist, binding each approval to the candidate commit, successor blob, normative SHA-256, and reviewed content.',
      'Commission and preserve every production-provider and topology evidence category required by successor section 7 against the approved successor identity.',
      'Authorize a separately reviewed implementation story only after exact-content approval and every blocking evidence category are satisfied.',
  ]
  for fm in (v2_fm, wrapper_fm):
      assert fm['operator_actions'] == expected_actions
  print('matrix/candidate-identity: PASS')

  allowlist = json.loads(subprocess.check_output(['git', 'show', f'{baseline}:{allowlist_path}']), object_pairs_hook=unique_json_object)
  owners = allowlist['roles']['architecture_owner']
  assert isinstance(owners, list) and owners and len(owners) == len(set(owners)) == len({owner.casefold() for owner in owners})
  assert all(isinstance(owner, str) and '--' not in owner and re.fullmatch(r'[A-Za-z0-9](?:[A-Za-z0-9-]{0,37}[A-Za-z0-9])?', owner) for owner in owners)
  assert 'non-empty' in normative_text and 'unique' in normative_text and 'candidate commit' in normative_text
  print('approval-owner-set: PASS')

  outcomes = ['InvalidPosition', 'UnsupportedScheme', 'UnsupportedCrossScheme', 'UnsupportedCrossCanonicalization', 'UnsupportedCrossShard', 'UnsupportedCrossGeneration', 'UnknownPosition', 'Less', 'Equal', 'Greater']
  positions = [normative_text.index(f'`{outcome}`', normative_text.index('### 3.3 Validation')) for outcome in outcomes]
  assert positions == sorted(positions)
  for scenario, outcome in {'Same shard, different generation': 'UnsupportedCrossGeneration', 'Different tenant or domain': 'UnsupportedCrossShard', 'V1 versus v2': 'UnsupportedCrossScheme', 'Unknown or invalid data': 'InvalidPosition', 'Zero v1 with unsupported peer': 'UnsupportedCrossScheme', 'Unsupported versus malformed identity': 'InvalidPosition', 'Mixed-history cursor': 'no counter maximum is accepted as progress', 'Post-cutover new shard': 'cannot reserve'}.items():
      matches = [line for line in normative_text.splitlines() if line.startswith(f'| {scenario} |')]
      assert len(matches) == 1 and outcome in matches[0]
  assert 'Negative v1 values are invalid.' in normative_text
  assert 'Unknown outer metadata versions return `UnsupportedScheme`.' in normative_text
  assert 'opaque raw unsupported-position variant' in normative_text
  assert 'Unsupported outcomes take precedence over `UnknownPosition`.' in normative_text
  assert '`UnknownPosition` applies only when both operands are recognized, supported,' in normative_text
  assert 'the opaque\nvariant MUST NOT sanitize or preserve them as merely unsupported' in normative_text
  assert 'not malformed solely because its scheme\nor canonicalization discriminator is unrecognized' in normative_text
  assert 'Allocation positions MUST NOT be used as lossless committed-event cursors.' in normative_text
  print('matrix/mixed-position-comparison: PASS')

  assert f'Relative to baseline `{baseline}`' in normative_text
  assert '- `A` `_bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-global-position-sharding-spec-renegotiation.md`' in normative_text
  assert '- `M` `_bmad-output/implementation-artifacts/spec-dapr-global-event-ordering-v2.md`' in normative_text
  assert 'Exact-content architecture-owner approval authorizes downstream planning only.' in normative_text
  for phrase in ('equivalent resource budget', 'non-production evidence candidate', 'evidence-only authority', 'authenticated unanimous approval', 'exact candidate-commit', 'isolated v2 persisted and public formats', 'MUST be fenced and drained', 'MUST be torn down', 'every empirical evidence row', 'applicability declaration', 'exact candidate diff', 'Author self-declaration is not approval', 'fail-closed shard admission', 'checkpoint whose exact shard set', 'trace identity', 'provider profile', 'provider configuration', 'topology fingerprint', 'acceptance limits', 'measurement method identity', 'implementation artifact identity', 'validity profile authority', 'exclusive UTC expiry', 'canonical UTC second precision', 'MUST be re-run'):
      assert phrase in normative_text, phrase
  print('matrix/scope-and-authority: PASS')
  print('frontmatter/operator-actions: PASS')
  PY
  ```

- `git diff --quiet -- _bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-global-position-sharding-spec-renegotiation.md _bmad-output/implementation-artifacts/spec-dapr-global-event-ordering-v2.md && git diff --cached --name-status 1194dfe59bcbc9b235390d1e46a7dfe4ee115d94 -- _bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-global-position-sharding-spec-renegotiation.md _bmad-output/implementation-artifacts/spec-dapr-global-event-ordering-v2.md` -- expected immediately before commit: no unstaged story bytes, then exactly `A` wrapper and `M` successor.
- `git diff --cached --check -- _bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-global-position-sharding-spec-renegotiation.md _bmad-output/implementation-artifacts/spec-dapr-global-event-ordering-v2.md && git status --short` -- expected immediately before commit: no story whitespace errors; complete status inspected so unrelated `deferred-work.md` stays preserved outside the explicit story-only commit pathspec.
- `python3 -c 'import subprocess,sys; actual=subprocess.check_output(["git","diff","--name-status","1194dfe59bcbc9b235390d1e46a7dfe4ee115d94..HEAD"],text=True).splitlines(); expected=["A\t_bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-global-position-sharding-spec-renegotiation.md","M\t_bmad-output/implementation-artifacts/spec-dapr-global-event-ordering-v2.md"]; sys.exit((print("committed candidate scope: PASS") or 0) if actual==expected else (print((actual,expected),file=sys.stderr) or 1))'` -- expected immediately after the explicit story-only commit: one `PASS` line proving every committed path, not an allowlist subset.
- `git diff --quiet HEAD -- _bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-global-position-sharding-spec-renegotiation.md _bmad-output/implementation-artifacts/spec-dapr-global-event-ordering-v2.md && git diff --cached --quiet HEAD -- _bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-global-position-sharding-spec-renegotiation.md _bmad-output/implementation-artifacts/spec-dapr-global-event-ordering-v2.md` followed by the exact staged-blob test above -- expected after commit: both exits 0 and the same six `PASS` lines, proving worktree and index story bytes equal the committed tree before revalidation.

**Manual checks (if no CLI):**

- Confirm every normative section observes the outer semantic surface, human approval authorizes planning only, all blocking evidence remains owed, and no historical digest/status is presented as current approval.

## Auto Run Result

### Summary

The resumed autonomous pass confirmed that the agent-capable Story 4.6
candidate was already committed in `a823ef4a` and hardened in `924ddcca`.
This follow-up revalidated the frozen predecessor, content-bound successor,
four edge-case matrix surfaces, exact candidate scope, and operator handoff;
it added review pass 7 without changing runtime behavior or any owned
orchestrator/ledger artifact.

### Files changed

- `_bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-global-position-sharding-spec-renegotiation.md` — captures the resumed-run baseline, pass-7 triage, fresh verification evidence, grouped external deferrals, and final operator handoff.
- `_bmad-output/implementation-artifacts/spec-dapr-global-event-ordering-v2.md` — remains the previously committed content-bound normative successor; no bytes changed in this resumed pass.

### Review findings

- Patches applied: none.
- Deferred: 22 findings grouped into two separately owned entries — the
  potentially temporary BMad loop commit-template override, and the concurrent
  deferred-ledger migration/checker/decision-journal defects. Story 4.6 did
  not edit either owned surface.
- Rejected: 13 findings, each recorded in the pass-7 triage log:
  - The four-path review snapshot is not the Story 4.6 candidate; exact Git history proves the required two-path range.
  - The wrapper's `in-review` value was a mandatory transient, not a final lifecycle conflict.
  - The path-restricted pre-commit check is paired with explicit pathspec commit isolation and an unfiltered committed-range assertion.
  - DW-456's `source_spec` is provenance, not an assignment of ledger ownership to Story 4.6.
  - The edge-case lifecycle claim observed the same transient review byte rather than final handoff state.
  - The edge-case scope claim compared the follow-up dirty-tree snapshot instead of candidate history.
  - The `awaiting-operator` sprint row is orchestrator-owned bookkeeping, not a story defect or authority surface.
  - The intent audit's four-file scope claim is disproved by the exact `1194dfe5..HEAD` candidate range.
  - The missing successor hunk reflects the resumed baseline after successor implementation, not missing normative work.
  - Final handoff remains in both normative artifacts; the sprint tracker is independent bookkeeping.
  - `baseline_commit` binds candidate scope while `baseline_revision` identifies this resumed workflow's start revision.
  - Verification was rerun through the embedded staged-blob matrix; runtime tests are forbidden by the selected spec-only intent.
  - Protected bookkeeping changes are concurrent, preserved, and excluded from every Story 4.6 commit.

### Follow-up review recommendation

`false` — pass 7 patched high 0, medium 0, low 0. Deferred and rejected
findings do not count toward the recommendation.

### Verification

- Frozen-v1 Git blob and file SHA-256 reproduced exactly.
- The staged-blob verifier printed six `PASS` groups, covering predecessor
  binding, candidate identity, owner resolution, mixed-position behavior,
  scope/authority, and operator actions.
- `PYTHONOPTIMIZE=1` exited `1` with
  `optimized Python disables verification assertions` before any assertion
  could be disabled.
- Candidate history from `1194dfe5` reported exactly `A` wrapper and `M`
  successor; story-path whitespace validation passed.
- Frontmatter parsed as one YAML document with one `deferred` list and three
  non-empty imperative `operator_actions`.

### Residual risks

Exact-content architecture-owner approval, every required production-provider
and topology evidence category, and separate implementation authorization
remain absent and human-owned. Frozen v1 remains authoritative. Concurrent
ledger migration defects and the possibly temporary loop commit-template
override remain outside Story 4.6 and are preserved for their owners.

### spec-4-6-local-position-mechanics.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-local-position-mechanics.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The approved sharding specification has no executable local candidate, and the owner does not have a representative production trace or production profile. General downstream authorization was supplied in this conversation; the missing empirical inputs must not prevent independent development checks or be replaced with invented production results.

**Approach:** Prepare a small test-only reference candidate for decoded logical positions and reservation mechanics in `tests/Hexalith.EventStore.Server.Tests/GlobalPositions/`. Exercise exact tenant/domain identity, injective local state keys, comparison precedence, explicit admission, persisted reservation ceilings, restart continuity, reservation gaps, corrupt state, and overflow using the existing in-memory actor state manager. These are deterministic development checks, not provider qualification.

**Boundaries:** Preserve every production source and contract, the approved predecessor/successor/wrapper, and the sprint tracker. Do not implement metadata wire formats, cursors, migration, distributed admission, physical fencing, or production allocator replacement in this bounded phase. Candidate types remain internal to the test assembly and are not registered with production DI. Do not claim thread/process concurrency, provider atomicity, production capacity, or any completed section 7 evidence row from in-memory results. Preserve concurrent user changes; do not stage, commit, push, or publish. The owner's production-data answer was “i dont know”; record it as an unresolved production evidence input, not a waiver or an invented profile.

</frozen-after-approval>

## Implementation Notes

- Reuse `Hexalith.EventStore.Testing.Fakes.InMemoryStateManager` for staged versus committed state and restart checks. A candidate instance assumes serialized calls; its shared dictionary key layout is a development fixture, not the selected production actor layout.
- The local shard key uses separate Base64 encodings of exact, strictly valid UTF-8 tenant and domain bytes. Neither alphabet contains the separator, so concatenation cannot conflate pairs. No trimming, case folding, normalization, or hashing occurs. Provider key limits remain unqualified.
- The candidate compares already-decoded descriptors. JSON structural validation, opaque unsupported wire round trips, and public/persisted metadata integration remain outside this phase; comparison tests must not be presented as those proofs.
- Before code changes, `aspire start --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --isolated --non-interactive --format Json` succeeded. A filtered `aspire describe` showed healthy EventStore, Admin, sample, and security resources; `tenants` and `tenants-api` exited 1. These existing host failures are separate from deterministic candidate tests. The owned AppHost was stopped successfully with the exact-target Aspire stop command before building the test assembly.
- Added seven focused C# files: `QualificationShard`, `QualificationPosition`, `QualificationComparison`, `QualificationPositionComparer`, `QualificationAllocationState`, `QualificationAllocator`, and `GlobalPositionQualificationTests`. All are confined to the existing test project; candidate types are internal and require explicitly serialized calls.
- The synthetic development workload covers 32 exact tenant/domain pairs, 20 variable-sized reservation batches per pair, and four fixture-instance restarts. Every returned position and final committed ceiling is checked. There is no throughput or distributed-concurrency claim.

## Verification

Source baseline: `211fe67676a89c969eb8821798b52c7be124dc6b`, plus the seven uncommitted test-candidate files in this change. The approved semantic subject remains commit `411005b4ccb2352249c83330c54967c6a22beba1`, blob `160331d25451928ff3c3dea2300b65cab4f97c3b`, normative SHA-256 `995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd`.

- `dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal` — exit 0, zero warnings, zero errors.
- `dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.Tests.dll -class '*GlobalPosition*'` — exit 0, **34 passed, 0 failed, 0 skipped**: 31 local candidate cases plus the 3 existing v1 allocator cases.
- `sha256sum tests/Hexalith.EventStore.Server.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.Tests.dll` — tested assembly SHA-256 `d6e1c30e9698760857b11f35f6324ed6cd348926b3a142ce572272a789af1a65`. This identifies the local tested binary, not a production qualification artifact.
- `aspire stop --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive` — exit 0. Subsequent exact-target `aspire describe --non-interactive --format Json` reported no running AppHost.
- `git diff --check -- tests/Hexalith.EventStore.Server.Tests/GlobalPositions _bmad-output/initiative-eventstore/archive-v6/implementation/epic-4-context.md` — exit 0; explicit file formatting checks also cover untracked candidate files.

The original predecessor, successor, wrapper, and sprint tracker remain byte-identical to `HEAD`. Concurrent user source/test/submodule changes are preserved. No dependency or project configuration was changed. No staging, commit, push, external publication, or production mutation was performed.

No section 7 empirical production evidence row is marked passed. Wire-format validation, opaque unsupported round trips, actor/provider integration, multi-process concurrency, migration/cursor mechanisms, production-profile ratification, and representative production capacity remain future work. Those are excluded from this bounded development phase rather than deferred defects introduced by it.

## Review Triage Log

- `medium`, patched — the decoded model lacked a scheme tag and could not exercise unknown-scheme precedence. Added the decoded tag and tested unsupported versus zero and invalid operands in both directions.
- `medium`, patched — equal counters alone could hide scalar sorting before partition checks. Added lower/higher cross-shard and cross-generation counter cases in both operand directions.
- `low`, patched — nonpositive guards lacked negative-input coverage. Added `-1` and `int.MinValue`, with committed state checked after flushing pending state.
- `low`, patched — the successful Int64 boundary adjacent to overflow was untested. Added the final valid counter and a subsequent rejected reservation, asserting the complete position and persisted ceiling.
- `medium`, patched — rejection assertions could overlook staged mutations. Flush pending state after rejection before verifying admission, routing, corrupt-state, and invalid-input outcomes.
- `medium`, patched — pair-isolation and restart checks could miss incorrect returned identities. Assert full returned descriptors, including exact shard and generation, and exercise the synthetic 32-shard workload.

All six findings were addressed; none were deferred. Only this local development phase is complete. Parent Story 4.6 retains its independent operator/evidence state.

### spec-4-6-isolated-dapr-postgresql-sharding.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-isolated-dapr-postgresql-sharding.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The local sharding candidate proves serial arithmetic with an in-memory state manager, but has no independent-host Dapr/PostgreSQL lane.

**Approach:** Add a test-only actor host and focused executable test project. Drive two independent host/sidecar pairs sharing one disposable PostgreSQL instance, inspect durable state, and prove bounded synthetic reservation semantics across restarts.

## Boundaries & Constraints

**Always:** Preserve the owner approval and downstream authorization in the handoff. This user request authorizes implementation and isolated local execution with artifact/environment/expiry/lifecycle binding before resource creation; do not request the same general authorization again. Record actual versions, configuration, artifact hashes, commands, counts, cleanup and limits. Retain run output in ignored test artifacts. Fence, drain and tear down owned resources at completion or exclusive UTC expiry, including partial initialization failure. Preserve concurrent edits. Use Debug and existing central package pins. Independent review and focused tests are required.

**Never:** Change production allocator, public contracts, approved specifications, handoff, original story/sprint state, append/provider-write seams, dependencies, or other users' infrastructure. Do not stage, commit or push. Synthetic results do not qualify any production section 7 gate or production capacity. Do not invent a production trace/profile, authenticated signature, or authority beyond this local lane.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|
| Concurrent ranges | Two hosts, same admitted exact pair/generation | Every counter unique, consecutive disjoint ranges in allocation order; correct identity; durable final ceiling equals total reserved | Fail on any duplicate, loss or mismatch |
| Pair isolation | Shared tenant or domain, delimiters, case and Unicode variants | Independent counter/generation and injective physical actor identity | No normalization or reset |
| Restart and gaps | Persist unused reservation, restart both hosts and sidecars | New processes; same generation; next counter above persisted ceiling | No reconstruction from events |
| Admission | Missing, invalid or conflicting generation | Reject before allocation/state change; same-generation readmission preserves ceiling | Inspect durable state after rejection and restart |
| Bounds | Nonpositive count, final Int64 counter, overflowing batch | Last valid counter succeeds, overflow rejects with unchanged complete durable state | No staged mutation or reset |
| Lifecycle | Missing/invalid/expired binding, completion, partial startup failure | No execution without binding; owned processes/containers/scratch removed, teardown failures surface | No silent cleanup success |

</frozen-after-approval>

## Code Map

- `tests/Hexalith.EventStore.Server.Tests/GlobalPositions/` — reference arithmetic and exact UTF-8 identity. Internal DTOs cannot be blindly reused with JSON serialization.
- `tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/Oq8PostgresqlFixture.cs` — process/sidecar readiness, PostgreSQL digest and JSONB state-read pattern; avoid its production host/Sample/Redis coupling.
- `Oq8OwnedContainerLaunch`, `DockerPublishedPortResolver`, `Oq8BoundedLog`, `Oq8DiscoveryConfiguration` in that Fixtures folder — reusable small helpers or patterns. Private SQLite resolver avoids shared mDNS; NAMESPACE alone is insufficient.
- `tests/Directory.Build.props`, root build/package props, `.gitattributes`, `.editorconfig` — test imports, central Dapr 1.19.0 and xUnit 4.0.2 pins; C# one type per file, tracked LF.

## Tasks & Acceptance

**Execution:**

- [x] `tests/Hexalith.EventStore.Sharding.TestHost/` — minimal nonpackable test host (override inherited IsTestProject), test-only actor interface/request/state/result types with JSON-safe members. One actor per injectively encoded exact pair. Atomic persisted admission/ceiling, checked arithmetic before staging, explicit generation matching, internal test seed for near-overflow checks. No production references or DI registration.
- [x] `tests/Hexalith.EventStore.Sharding.Tests/` — focused xUnit project, disposable fixture, lifecycle/binding checks, live synthetic scenarios. Reuse allowed tiny helpers by compile links where sensible. Fresh unique app ID shared by both sidecars; private components, discovery, placement, scheduler and Postgres; loopback endpoints, random passwords and ports. Do not use shared control-plane infrastructure.
- [x] `tests/Hexalith.EventStore.Sharding.Tests/` — before execution write a run binding with approved subject, exact host/test/dependency/runtime identities, local environment, configuration/topology and explicit exclusive canonical UTC expiry supplied by operator environment (maximum one hour). Reject absent/invalid/expired input. Enforce expiry in host writes and fixture watchdog; cancel/drain work and stop all owned resources on expiry. Preserve redacted evidence and cleanup receipt outside deleted scratch.
- [x] `tests/Hexalith.EventStore.Sharding.Tests/README.md` — exact focused build/run instructions, binding variables, boundaries, limits, teardown and retained test artifacts. Keep configuration in the lane; no global solution or production edits required.
- [x] This spec — retain actual verification, independent review triage, exact artifact identity and remaining evidence gaps.

**Acceptance Criteria:**

- Given two hosts and sidecars, when both submit overlapping variable batches, then full returned identities and every reserved counter are unique per exact pair/generation and match PostgreSQL ceilings.
- Given completed or rejected operations, when durable state is read and both host/sidecar pairs are replaced, then admission, generation, unused ceilings, bounds and denial results remain correct.
- Given expiry or startup failure, when disposal runs, then only owned resources are removed and absence is verified; the binding predates workload execution.
- Given final scope review, when compared with the baseline, then production and approved artifacts remain byte-identical and local evidence is explicitly unqualified for production.

## Implementation Notes

The original Story 4.6 remains awaiting-operator; this follow-up uses parent_story_key without synchronizing its sprint row. The initial tree was clean; no worktree is necessary unless concurrent edits overlap. Repository baseline Aspire start/describe/stop completed before implementation; resource readiness was mixed, so it supplies lifecycle baseline only, not lane evidence. User authorization takes precedence over repeating the build workflow's general approval checkpoint. The implementation agent may build and inspect, but must leave live resource execution to the parent after the final binding is reviewable.

## Spec Change Log

## Review Triage Log

Three independent context-free reviewers read `/tmp/story46-isolated-review.patch` (89,790 bytes). All results were collected before triage. The accepted findings were fixed and verified. The follow-up reviewer confirmed the six original edge findings fixed, then confirmed the response-body correction and Int64 serialization/assertions with no remaining findings in those edits. No findings were deferred.

| Finding | Verdict and disposition | Evidence / action |
|---|---|---|
| Blind 1: expiry after preflight | medium, patch | Real preflight commands precede cancellation; move deadline enforcement before commands and cover elapsed setup. |
| Blind 2: remote Docker context | high, patch | Inherited CLI context can target external infrastructure; require and record a resolved local socket endpoint. |
| Blind 3: arbitrary nonempty binding dictionaries | false | The live fixture constructs these maps from observed tool/image/configuration values, writes them in private scratch, and hashes exact host/test files. Placeholder maps exist only in deterministic unit fixtures. This local record explicitly supplies no signature or production authorization verification; there is no live path accepting those placeholders from an external binding author. Host artifact and subject checks remain enforced. |
| Blind 4: missing CID ownership | medium, patch | Engine creation can precede CID-file persistence; reconcile the unique owner label with exact planned names and verify absence. |
| Blind 5: missing crash recovery IDs | medium, patch | README manual recovery promise requires ownership IDs before final cleanup; journal planned/started resources immediately. |
| Blind 6: log persistence aborts cleanup | medium, patch | Unguarded diagnostic writes can bypass scratch removal; aggregate write errors and continue teardown. |
| Blind 7: disposed before successful teardown | medium, patch | A failed first disposal can prevent a second attempt; preserve failure evidence and retry unverified teardown. |
| Blind 8: caller cancellation without drain | medium, patch | WaitAsync does not cancel its underlying proxy task; track and drain actor/command work before resource removal. |
| Blind 9: no actor write in expiry scenario | medium, patch | Add actual actor-boundary expiry checks and label explicit live expiry as lifecycle-only; do not claim physical provider-write fencing from timer/teardown evidence. |
| Blind 10: reply-derived batch expectations | medium, patch | Correlate each submitted count with its reply and assert the independently calculated total and unused ceiling. |
| Blind 11: zero-ceiling admission restart | medium, patch | Persist and inspect a newly admitted pair without reserving, then restart and assert its generation and first reservation. |
| Blind 12: unbounded diagnostic capture | low, patch | Complete Docker logs and ReadToEnd bypass the declared bound; bound capture while reading and request bounded log tails. |
| Edge 1: incompatible actor serializer | medium, patch | Independent serializer/proxy probe produced InvalidDataContractException before HTTP. Enable JSON on both host runtime and proxy; pinned 1.19.0 API inspection confirms both properties. |
| Edge 2: inherited Dapr endpoint | high, patch | Endpoint variables can take precedence over ports and target another sidecar. Pin both endpoints and app ID; remove inherited channel tokens. |
| Edge 3: elapsed preflight deadline | medium, patch | Same verified deadline defect as Blind 1; retain this finding separately and enforce deadline before preflight. |
| Edge 4: log-write cleanup failure | medium, patch | Same verified teardown defect as Blind 6/7; retain this finding separately and continue cleanup across evidence failures. |
| Edge 5: missing CID after engine creation | medium, patch | Same verified ownership gap as Blind 4; retain this finding separately and exercise the missing-CID window. |
| Edge 6: no actual work drain | medium, patch | Same verified lifetime gap as Blind 8; retain this finding separately and drain tracked operations and transient processes. |
| Verification 1: actor expiry not exercised | medium, patch | Removing actor guards/tokens would leave timer-only tests green. Add direct actor calls after expiry and across a gated state read, then inspect committed and pending state. |
| Verification 2: returned counts supply expectations | medium, patch | Consistent under-allocation could pass current checks. Independently assert requested sizes, total 316 and the exact 13-counter gap. |
| Runtime 1: PostgreSQL temporary server | medium, patch | Initial live run had 1 passed/3 failed. Socket pg_isready accepted initialization/shutdown state; use final TCP/database readiness. |
| Runtime 2: unsupported control-plane version flag | medium, patch | Actual placement binary rejects --version. Record observed startup-log version and immutable image identity instead. |
| Follow-up edge 1: response body cancellation | medium, patch | All six original edge findings were confirmed fixed. The linked token ended at headers while HttpClient buffered afterward; retain cancellation through body buffering and test a body that stalls after headers. |
| Runtime 3: Int64 JSON-number precision | medium, patch | Second live attempt persisted near-max ceiling as 9223372036854776000. Encode test-only Int64 identity fields as JSON strings and assert exact provider state immediately after seeding, including max generation. |

## Verification

Build the two lane projects in Debug with `-p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal`, then invoke the built xUnit assembly directly. Run existing Server.Tests `-class '*GlobalPosition*'` as the production-v1/local-mechanics regression. Record full commands, counts, source/binary hashes and cleanup outcomes after execution. Run `git diff --check` and verify protected bytes against HEAD. No commit or CI run is requested.

### Baseline and initial verification

- Baseline HEAD: `77e949a9d54444c43dcef2da17ea65f8c3674385`. Initial working tree clean; all additions are confined to two new test directories and this follow-up record.
- `dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal` — exit 0; 0 warnings, 0 errors.
- `dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.Tests.dll -class '*GlobalPosition*'` — exit 0; 34 passed, 0 failed/skipped.
- Both lane Debug project builds with the same build switches succeeded with 0 warnings/errors. `dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*BindingTests'` — exit 0; 22 passed, 0 failed/skipped before review fixes.
- `EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T08:00:00Z dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*SyntheticShardingTests' -class 'Hexalith.EventStore.Sharding.Tests.LifecycleTests'` — exit 1; 4 total, 1 passed, 3 failed, 0 skipped. This failed pre-qualification attempt exposed the two runtime findings above; it reached no two-host actor workload. Raw output: ignored `artifacts/sharding/implementation/live-tests-initial.log`.
- All four initial run cleanup receipts reported verified absence, independently confirmed using owned labels, process IDs and `/tmp/eventstore-<run-id>` absence. Failed runs were `sharding-2af5abfcbb024ee29c3fb5fa63330c87`, `sharding-453fb4a9e7254328a0182f1d31ac15d7`, `sharding-47db8f003ffe4f2f9202edfa6b3198b3`, and `sharding-a04add88a0b14b0fbabf75a7175e8ef3`.
- Pre-fix binary hashes were host `ab70bda4c07b6c3346c6ca446ba819339ca69e99755c28d29ec6816b3863ba58` and tests `6cdbfbb7e25506a5d1afdc3faf78f51ba2750887ee0dc2570a9c4d9e5657167f`; these do not identify the final tested artifact.

Concurrent work was preserved: while this task ran, another session advanced HEAD to `da1435b91681482371d65b7aa030c162509a8d62` and changed tracked `src/Hexalith.EventStore.Gateway/Hexalith.EventStore.Gateway.csproj`. It is outside this task's owned diff and was not reverted. The allocator/contracts and approved artifacts remain protected; only the two new test directories and this record belong to this implementation. Final artifact hashes bind the actual tested lane independently of that unrelated history movement.

### Corrected candidate, second runtime attempt

- `dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*BindingTests' -class '*FixturePreflightTests' -class '*TransportLifecycleTests' -class '*ShardActorExpiryTests'` — exit 0; 37 passed, 0 failed/skipped.
- `DAPR_HTTP_ENDPOINT=http://127.0.0.1:1 DAPR_GRPC_ENDPOINT=http://127.0.0.1:1 DAPR_API_TOKEN=[redacted] APP_API_TOKEN=[redacted] EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T08:30:00Z dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*SyntheticShardingTests' -class 'Hexalith.EventStore.Sharding.Tests.LifecycleTests'` — exit 1; 5 total, 4 passed, 1 failed, 0 skipped. All four controlled startup failures passed, including engine-created/missing-CID recovery. The synthetic workload passed concurrency and first restart checks, then failed exact near-Int64 provider readback. The complete JSONB ceiling had been rounded from seeded `9223372036854775806` to `9223372036854776000`; this is an observed local pipeline failure, not a qualified provider guarantee.
- All five environments reported verified cleanup and no owned containers remained. The main failed run was `sharding-ff064c2af1174dc08e018fd44e0359c7`; its observations preserve the rounding and actual version outputs. Raw logs: ignored `artifacts/sharding/implementation/final-deterministic-tests.log` and `final-live-tests.log`. These names describe the attempted final checks and do not assert success.
- Tested pre-string-encoding DLLs: host `8014434657d9d3e5f0616c7d7aa9f6d3f9330fa53d9bb03663b221857f999089`, tests `6618c23a875427d1c3203a56d940b21588230cf28f18ac73c892e23f441366b3`. Final artifact identity follows after the corrective run.
- The independently checked correction snapshot was `/tmp/story46-final-review.patch` (138,460 bytes). The follow-up confirmed all six original edge findings fixed and raised the one body-cancellation finding recorded above.
- The external concurrent commit also changed `package-lock.json`, `tests/Hexalith.EventStore.ProviderVerification/ProviderVerificationHost.cs` and added `ProviderVerificationControllerActivator.cs`; all were preserved outside this task's scope.

### Final verified implementation

The isolated development phase is complete. Production allocator/contracts, approved successor/predecessor/wrapper, original handoff, and original Story 4.6/sprint state are unchanged by this task. The original story remains `awaiting-operator`. Nothing was staged, committed, pushed, published or deployed. There is no CI run link for this local execution.

The new host registers only the synthetic actor. Each exact pair has an injective Base64URL UTF-8 actor ID and one atomic admission/ceiling record. Int64 identity fields in this candidate use exact decimal JSON strings after the observed numeric-rounding failure; this is not an implementation of the approved public metadata envelope. The overflow seed is an explicit test seam, not naturally generated production history.

The fixture now pins a local Docker endpoint and per-node Dapr endpoints; uses private discovery/control-plane/provider resources; journals ownership before final cleanup; reconciles missing CID files by exact planned name plus owner label; bounds output; fences and drains actual requests/commands; and continues teardown across diagnostic failures with retryable failure evidence. Four injected startup paths include a missing-CID engine object. Deterministic actor tests inspect both pending and committed state at entry/read/stage/save expiry boundaries. The real expiry run proves lifecycle teardown, independently of physical provider-write fencing.

Final source execution HEAD: `da1435b91681482371d65b7aa030c162509a8d62`, plus the uncommitted lane files. Baseline remains the original full revision in frontmatter. Concurrent committed changes are preserved. The actual tested artifacts are:

| Artifact / binding | Identity |
|---|---|
| Host DLL SHA-256 | `e7cb1ee949aa055d50341cfe1bc917ccfccb89d8a4b646e5713c6288695c1fdc` |
| Test DLL SHA-256 | `53b02aab6d7ac547bb89c6f187f544aa99096ba98c97b241dc87b50446f69792` |
| Source manifest hash | `d9ecd77a1a0d2a01272c7971cea50db4c7fa54242e871fe4741242a82074bf96` |
| Main run | `sharding-34a1bd059b2e46d6b3fc517a2c5eecd2` |
| Binding created / exclusive expiry | `2026-10-31T08:05:34Z` / `2026-10-31T08:30:00Z` |
| PostgreSQL component SHA-256 | `e4de8482211cac5f954bf93a77bc76df71c316a4c5f7fc786fc84d4d675216b0` |
| Private discovery SHA-256 | `0f9e9cac8258afee445bdd864ee2dd3d6d2429e02743b38bf43a4e83ce1c46ad` |
| Topology fingerprint SHA-256 | `427d7e239142d85eb67549493cfb6086201d3a789c1959d4d0177f9008fa748f` |

The topology fingerprint hashes compact key-sorted UTF-8 JSON of the main binding's `app-id`, `namespace`, `topology`, `ports`, and `docker-endpoint` configuration fields. All host/test output files were rehashed after execution and still match their pre-execution manifests. The source manifest contains 33 lane/supporting files. Full manifests, command output, configuration, ownership and cleanup records remain in ignored `artifacts/sharding/`; none is added as a committed evidence packet.

Actual environment: Ubuntu 26.04 LTS x64; .NET SDK `10.0.403`, runtime `.NET 10.0.14`; Dapr .NET packages `1.19.0`; xUnit runner `4.0.2`; daprd `1.18.7` with SHA-256 `e988a6f53abec017fc9ebcb4f89de9bed11bce005eb49bd8e85e8d3d6adbf488`; Docker server `29.8.2`; PostgreSQL `18.4` (`18.4-1.pgdg13+1`); placement and scheduler both `1.18.1`, observed from their startup logs. The different sidecar/control-plane versions are recorded, not presented as a qualified production combination. All three exact image digests are in the lane README and run binding.

Provider profile: isolated synthetic `state.postgresql` version `v1`, `actorStateStore=true`, database `sharding`, table `public.state` with JSONB values, per-run random PostgreSQL credential, `sslmode=disable`, `connect_timeout=5`, local socket Docker endpoint `unix:///var/run/docker.sock`, loopback host port bindings. The run uses two independent host/sidecar pairs, one private PostgreSQL, one private placement and one private scheduler container, and SQLite discovery. It does not copy production resiliency or claim a production-equivalent security/resource profile. Raw credentials remain confined to deleted private scratch; retained configuration is redacted and its actual bytes are hash-bound.

### Exact final commands and counts

```bash
dotnet build tests/Hexalith.EventStore.Sharding.TestHost/Hexalith.EventStore.Sharding.TestHost.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal
dotnet build tests/Hexalith.EventStore.Sharding.Tests/Hexalith.EventStore.Sharding.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal

dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*BindingTests' -class '*FixturePreflightTests' -class '*TransportLifecycleTests' -class '*ShardActorExpiryTests'

DAPR_HTTP_ENDPOINT=http://127.0.0.1:1 DAPR_GRPC_ENDPOINT=http://127.0.0.1:1 DAPR_API_TOKEN=[redacted] APP_API_TOKEN=[redacted] EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T08:30:00Z dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*SyntheticShardingTests' -class 'Hexalith.EventStore.Sharding.Tests.LifecycleTests'

EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T08:06:00Z dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*ExpiryLifecycleTests' -explicit only

dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal
dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.Tests.dll -class '*GlobalPosition*'
```

All builds above exited 0 with zero warnings/errors. The final lane build includes the host project; the explicit host-only build was also verified during implementation. Final test invocations exited 0:

| Lane | Passed | Failed | Skipped / not run |
|---|---:|---:|---:|
| Deterministic binding/preflight/transport/actor expiry | 40 | 0 | 0 |
| Live synthetic + four injected startup failures | 5 | 0 | 0 |
| Explicit real expiry | 1 | 0 | 0 |
| Existing v1 + local global-position regression | 34 | 0 | 0 |
| Total distinct final cases | 80 | 0 | 0 |

Final console logs are `artifacts/sharding/implementation/verified-deterministic-tests.log`, `verified-live-tests.log`, and `verified-expiry-test.log`; the earlier global-position build/test output is also retained at `artifacts/sharding/implementation/global-regression-build.log` and `global-regression-tests.log`. Redirecting these command outputs did not change their arguments. Earlier failed attempts and their identities remain recorded above instead of being replaced by the final success.

The live main run proves 64 overlapping variable-sized reservations through both ingress sidecars, exactly 316 counters in that concurrent workload, and 15 exact tenant/domain pairs overall. Across all successful reservations it grants 423 counters in 92 ranges. It checks two complete replacement cycles of both independent host/sidecar pairs, persisted zero-ceiling admission, unused reservation ceilings, exact max-generation/Int64 ceilings, and complete JSONB equality for 14 denial operations: three generation conflicts, three invalid counts, two invalid generations, two missing admissions, three overflows, and one routing mismatch. Every unused range remains a permitted gap; response arrival order is not used as allocation order.

The explicit expiry environment was created at `2026-10-31T08:05:34Z`, reached both actor runtimes ready, fenced at its exclusive `2026-10-31T08:06:00Z` deadline, and completed verified teardown at `2026-10-31T08:06:02Z`. Across failed and successful live attempts, all 15 environments have verified cleanup: 28 containers removed with anonymous volumes, 28 host/sidecar processes absent, 550 transient command processes absent, private scratch removed, and no container with the unique sharding ownership label remains. Independent post-run checks verified actual container/PID/scratch absence. Retained artifacts are intentional test evidence, not running resources.

Formatting checks covered all 29 owned new files, including untracked content, for LF/no-BOM/trailing whitespace; `git diff --check` passed. The index is empty. At the first final scope check, protected source drift was the concurrent committed Gateway project change. A later concurrent commit also changed route-catalog builder/filter sources; all drift equals current HEAD and none belongs to this task. A concurrent Platform gitlink change is preserved unstaged. This task has no local production edits. Approved specification and handoff hashes remain unchanged.

### Remaining evidence gaps

No production section 7 row is qualified. Representative production trace, ratified provider/topology/resource/security profile, comparative tenant/domain/composite capacity and production peak evidence remain unavailable. This synthetic lane supplies no production capacity figure.

Still required separately: provider restart/failover and backup/restore; physical fencing/split-brain and old-writer controls; distributed lifecycle inventory/admission/retirement and generation lineage; real aggregate/event/CloudEvent identity and retry-result fidelity; strict public metadata/opaque wire round trips and mixed-version consumer behavior; committed-source cursor/checkpoint/rebuild/migration proof; provider key/value/page/generation operational bounds; hot-shard/lifecycle cost; rollout/rollback and content-bound Story 4.5 applicability/approval. The local Int64 seed does not measure production exhaustion behavior. The expiry tests do not prove that cancellation can undo an already accepted provider write.

The watchdog runs in the test process. External termination of that process or the machine can prevent automatic teardown; immediate retained ownership journals support exact manual recovery. No such interruption occurred here. CI integration and production qualification remain future work; the explicit local commands above are the verified lane.

Final workspace history moved again after test execution to `ed719ed52e571d2a82274f12aaf2d38f2c75ae80`, adding unrelated route-catalog source/tests. The parent worktree also has the external unstaged `references/Hexalith.Platform` pointer change from `f2b327edd5cf5d9895d8cce1424f6b6b0c04734f` to `32c2f26fec75b01f72eb8bb314e7c84a96903175`. Both are preserved. A deliberately strict final baseline check first reported `Protected file changed src/Hexalith.EventStore.Client/Routing/VersionedRouteCatalogBuilder.cs`; investigation established that this file and `GeneratedRouteCatalogFilter.cs` belong to the concurrent committed change and match current HEAD. The revised scope check verifies protected approved artifacts exactly, confirms each external source drift equals current HEAD, and checks all owned source hashes against the executed run. It does not reset or absorb concurrent work.

### spec-4-6-provider-ambiguity-qualification-follow-up.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-provider-ambiguity-qualification-follow-up.md

## Intent

Plan evidence beyond the bounded test-only provider commit/acknowledgement and
interrupted-admission phase. Its actual implementation, attempts, verification
and limitations are recorded in [the phase spec](../../../archive-v6/implementation/spec-4-6-provider-commit-ambiguity.md).
This document grants no production runtime or infrastructure authority and
does not amend completed specifications.

Preserve the [owner approval and downstream authorization](story-global-position-sharding-spec-renegotiation-plan.md):
candidate `411005b4ccb2352249c83330c54967c6a22beba1`, successor blob
`160331d25451928ff3c3dea2300b65cab4f97c3b`, normative SHA-256
`995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd`.
The remaining inputs and qualification mechanisms are evidence gaps, not another
request for the same general authorization.

## Evidence boundary

The current extension is a synthetic actor lane with one owned local PostgreSQL
database/volume, two independent hosts and two Dapr sidecars. It instruments
exact-key writes with a test-only PostgreSQL trigger/sequence and an unencrypted
protocol proxy. A second test-only witness key forces the provider's explicit
multi-operation transaction path; the ordinary single-key path does not emit
explicit COMMIT and remains separately unqualified for these fault windows.
Deterministic COMMIT gates sample two specific windows; they do
not exhaust protocol, provider, network, transaction, cancellation or crash
states. The trigger and proxy alter the tested configuration and cannot silently
qualify the uninstrumented production provider profile. Sequence observations
are captured before provider restart; PostgreSQL sequences are not a general
crash-durable execution ledger. Host journals detect executions within this
bounded process-replacement experiment, not machine-loss recovery.

## Required follow-up work

- [ ] `tests/Hexalith.EventStore.Sharding.Tests/`: separately instrument the ordinary one-key implicit-transaction path and extend fault sampling only with explicit observable boundaries and exact-attempt accounting. Cover additional runtime/provider versions, actual deployed transport/TLS, commit cancellation, transaction errors and overlapping routing failures. Given a failed request, complete durable state and all observed attempts must determine the outcome; failure to establish a boundary is a failed experiment.
- [ ] A separately designed durable retry-result lane: integrate the real allocator and command/event pipeline. Given failure after reservation or event persistence, preserve the original complete command result, aggregate sequence, `MessageId`, CloudEvent ID and full position identity; distinguish safe command replay from unsafe reservation replay.
- [ ] Production lifecycle design: inventory every admissible exact pair, physical identity and durable generation lineage. Given corrupt, missing, retired, concurrent or partially persisted admission, reject allocation until the approved authority transition completes. A single atomic synthetic record does not prove distributed admission phases, checkpoint invalidation or retirement.
- [ ] Backup/restore design: bind the exact archived authority, backup boundary and all externally granted ceilings. Given stale/incomplete restored authority, remain fenced; never reconstruct readiness or ceilings from event maxima. No backup/restore command is commissioned by this record.
- [ ] Physical fencing/failover design: identify approved replicas, partition topology and stale-writer controls. Given overlapping old and new writers, provider-enforced authority must reject stale writes. Same-storage provider restart and process replacement provide no HA or split-brain qualification.
- [ ] Public contracts/consumers: strict v1/v2 and opaque unsupported wire round trips, exact comparison partitions, mixed-version rejection, committed-source cursors, checkpoint/rebuild and migration evidence. Allocation ceilings cannot stand in for committed-event progress.
- [ ] Production capacity inputs: representative production trace, ratified provider/topology/resource/security profile, equivalent tenant/domain/composite candidates, frozen method/limits/expiry derivation and actual production peak. Synthetic counts and instrumented latency supply no production capacity figure.
- [ ] Operational/CI evidence: provider/key/value/batch/generation/page bounds, hot-pair and lifecycle-control cost, authenticated workload authority, rollout/rollback, content-bound Story 4.5 applicability, automated artifact/source drift validation, and a watchdog outside the test process. Given an externally killed test process or machine, recover only exact recorded owned resources; the current in-process watchdog cannot guarantee teardown then.

## Future run requirements

Before execution bind the approved subject, complete implementation/output/source
manifests, observed versions, actual provider configuration, topology/environment,
storage ownership, instrumentation, exclusive canonical UTC second expiry and
fence/drain/teardown plan. Record every attempt, uncertainty, count and complete
durable outcome, including failed experiments. Remove all owned resources and
independently verify their absence. Retain redacted ignored artifacts and report
CI identity when CI exists. No synthetic result closes original Story 4.6 or a
production section 7 gate.

### spec-4-6-recovery-qualification-follow-up.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-recovery-qualification-follow-up.md

## Intent

Extend the bounded same-storage synthetic recovery results toward decision-grade
recovery evidence only after the relevant real inputs and mechanisms exist.
This is a follow-up planning record, not authorization to change production.
The completed phase is recorded in [the provider recovery spec](../../../archive-v6/implementation/spec-4-6-isolated-postgresql-recovery.md).
Preserve the [owner approval and downstream authorization](story-global-position-sharding-spec-renegotiation-plan.md):
candidate `411005b4ccb2352249c83330c54967c6a22beba1`, successor blob
`160331d25451928ff3c3dea2300b65cab4f97c3b`, normative digest
`995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd`.
No repeated general authorization is required; missing production data remains
an evidence input, not an approval failure.

## Evidence boundary

The implemented lane uses one local disposable PostgreSQL database, two synthetic
.NET hosts and two Dapr sidecars. It exercises graceful shutdown, SIGKILL with a
blocked save, caller response loss, exact persisted authority and later host
replacement. Its seeded Int64 boundary is synthetic. It has no real aggregate,
event, persisted command result, authenticated production authority, ratified
production profile, comparative capacity trace, backup image or replica.

A provider process restart on unchanged storage is not backup/restore or HA.
The deterministic blocked save does not sample all crash windows. The discarded
response occurs after successful HTTP receipt inside the caller transport; it
does not cover every sidecar/provider response-loss window. Request exceptions
remain uncertain, and durable outcomes may consume unused ranges. Internal
rerouting/component retry behavior is not a general exactly-once guarantee.

## Concrete follow-up work

- [ ] `tests/Hexalith.EventStore.Sharding.Tests/`: extend observable fault coverage to commit/ack loss between PostgreSQL and Dapr, admission interruption, and repeated failure cycles. Bind the exact runtime's retry behavior and verify every attempt without replaying ambiguous reservations. Given any such failure, durable authority must remain complete, generation-stable and above all acknowledged/reserved ceilings after recovery and replacement.
- [ ] A separately designed backup/restore lane: identify exact backup boundary, archived authority and all externally acknowledged positions; prove restore cannot reopen below any granted ceiling or reuse a generation. Given a stale or incomplete restore, allocation must remain fenced rather than infer state from event maxima. No backup command is authorized by this record.
- [ ] A separately designed physical-fencing/failover lane: introduce approved replica/placement/partition topology and old-writer controls. Given overlapping old/new writers, provider-enforced authority must reject stale writes. Process replacement alone is insufficient.
- [ ] Real allocator integration design: inventory every admissible tenant/domain pair and durable generation lineage; cover admission, retirement, partial lifecycle persistence, restore and collision handling. Given missing/corrupt authority, all reservations must fail closed without reconstruction.
- [ ] `tests/Hexalith.EventStore.Server.Tests/` and a separately reviewed live lane: prove real aggregate sequence, `MessageId`/CloudEvent identity and persisted retry-result fidelity. Given a retried command after failure, the original full result and position identities must survive.
- [ ] Public metadata/consumer design: strict v1/v2 wire validation, opaque unsupported round trips, mixed-version comparison rejection, committed-source cursor/checkpoint/rebuild and migration proof. Allocation ceilings cannot be committed-event cursors.
- [ ] Production evidence inputs: obtain representative trace and ratified provider/topology/resource/security profile, then freeze option-capacity method, limits, peak derivation and expiry. Compare equivalent tenant/domain/composite implementations as required by successor sections 2 and 7. Synthetic counts supply no capacity figure.
- [ ] Operational qualification: measure provider key/value, batch, generation, cursor/page bounds, hot-pair isolation, lifecycle cost and rollout/rollback behavior. Preserve the permanent no-v1 boundary after the first durable production v2 allocation.
- [ ] Content-bound Story 4.5 applicability: review the exact future production diff against every append-fencing/provider-write seam; obtain the specified owner evidence/approval for the applicable declaration. This test-only phase changes no such production seam.

## Run and completion requirements

Every future empirical run must bind the exact approved subject, artifact,
configuration, provider/topology, environment, storage ownership and exclusive
canonical UTC expiry before execution; fence/drain and verify complete owned
teardown. Preserve actual versions, commands, counts, source/output manifests,
durable outcomes and limitations as test/CI artifacts. The current in-process
watchdog cannot clean resources after its process or machine is killed; ownership
journals support exact manual recovery. CI integration remains outstanding.

The original Story 4.6 and production section 7 rows retain their independent
operator/evidence state. None of these gaps is silently waived or represented as
another request for the same general approval.

### spec-4-6-isolated-postgresql-recovery.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-isolated-postgresql-recovery.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The existing synthetic two-host lane replaces hosts and sidecars but has no provider restart or interrupted-save recovery proof.

**Approach:** Extend only this test lane with graceful PostgreSQL stop/start, abrupt termination while a save is observably blocked, and a deliberately lost successful response. Preserve the same database storage and inspect exact durable authority before resuming with distinct reservations.

## Boundaries & Constraints

**Always:** Preserve the owner approval and downstream authorization recorded in the unchanged handoff. The current user authorizes implementation, independent review and isolated local runs; no repeated general approval checkpoint is needed. Preserve staged additions and concurrent edits; write unstaged changes only. Bind artifact manifests, environment, exclusive canonical UTC expiry (maximum one hour), topology, provider storage ownership and teardown before resource creation. Fence/drain at completion/expiry, remove all owned processes, containers, volumes and private scratch, verify absence, retain redacted ignored artifacts. Use central package pins and Debug. Record actual commands, versions, configuration, counts and limitations.

**Never:** Change production allocator, public contracts, production DI, dependencies, approved predecessor/successor/handoff, prior completed specs, original story or sprint state. Do not stage, commit, push or use shared infrastructure. Do not claim production capacity, section 7 qualification, backup/restore, HA, physical fencing or split-brain proof. Never blindly retry an ambiguous reservation or equate a transport failure with unchanged durable state.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|
| Graceful restart | Admission, ranges, unused ceiling, max Int64 digits | Same container/storage, admission/generation/ceiling survive; live hosts resume above all ceilings | Bound and observe actual stop/start |
| Provider unavailable | Warm admitted pair, unadmitted pair, attempted admission | No acknowledged positions or fallback; recovery inspects full records | Exceptions are uncertain, explicit denials known |
| Interrupted save | Exclusive SQL table lock; provider backend observably waits for relation lock | Abrupt kill, drain request, same storage starts; inspect complete absent/previous/next record as appropriate | Allow gaps; never assert no mutation from exception |
| Lost response | Consume successful HTTP result then throw before caller receives it | Uncertain caller outcome; exact durable reservation preserved; next distinct call exceeds it | Exactly one SDK HTTP send; no test retry |
| Later replacement | Recovered provider then both hosts/sidecars replaced | New PIDs; same full authority; next counters above durable and acknowledged ceilings | No authority reconstruction |
| Isolation/bounds | Shared tenant/domain, delimiter/case/Unicode variants and near-max strings | Exact independent pair records and decimal Int64 strings survive both provider recovery and host replacement | Missing admission remains rejected |

</frozen-after-approval>

## Code Map

- `tests/Hexalith.EventStore.Sharding.Tests/ShardingFixture.cs`: reuse binding, bounded commands, lifecycle lock, activity drain, provider queries and exact ownership journal. Existing PostgreSQL image declares `/var/lib/postgresql` as its volume.
- New `ShardingFixture.ProviderRecovery.cs`: partial fixture for lifecycle operations, SQL lock observation and owned named-volume inspection/teardown. Keep long SQL lock holder tracked and bounded; no detached tasks.
- `RunCancellationHandler.cs`: wrap optional transport for deterministic discarded success; observe send count and prevent SDK retries without changing ordinary calls.
- `tests/Hexalith.EventStore.Sharding.TestHost/ShardActor.cs`: evict staged/cache state after every failed save, propagate uncertainty; pre-save rejection and save-started cancellation have different semantics.
- `SyntheticShardingTests.cs`, `LifecycleTests.cs`, `ShardActorExpiryTests.cs`: retain existing coverage, adjust only save-started cancellation expectations. New focused recovery and failure-state tests.

## Tasks & Acceptance

- [x] Fixture: bind a uniquely named, labeled provider volume and recovery configuration before creation; journal ownership and actual mount; compare same mount/container after recovery; remove and verify owned volumes even on partial startup failure.
- [x] Fixture/transport: record acknowledged-success, known-rejection and uncertain outcomes; discarded successful response; explicit single HTTP attempt. Configure scoped actor/component zero-retry resiliency using documented Dapr policies, hash/retain configuration; record limitations of built-in rerouting retries.
- [x] Host: clear staged/cache state on save failure and propagate uncertain outcome, including cancellation once saving begins. Deterministic failure tests prove a later runtime save cannot flush a failed pending reservation.
- [x] Recovery tests: graceful outage requests with original hosts alive; exact durable recovery; interrupted save using granted table lock plus observed blocked PostgreSQL transaction before SIGKILL; discarded response; no ambiguous retry; isolation, exact Int64 strings, uniqueness and later replacement. Assert accepted range sizes/identities independently.
- [x] README/spec: exact focused commands and limitations; final artifact hashes, versions, counts, cleanup, review triage; new follow-up spec for remaining evidence gaps.

**Acceptance Criteria:**

- Given each injected boundary, when the provider recovers, then complete durable records determine conservative next allocation and all acknowledged positions remain unique per exact pair/generation.
- Given recovered authority, when both independent host/sidecar pairs are subsequently replaced, then admission, exact generation and unused ceilings survive and allocations continue strictly above prior acknowledged and durable ceilings.
- Given run completion, startup failure or expiry, when disposal drains work, then exact owned resources including provider storage are absent and retained receipts verify it.

### Review Findings

Code review 2026-10-31 (`bmad-code-review 4.6`, full mode, four layers). The combined uncommitted lane diff covering this phase and `spec-4-6-provider-commit-ambiguity.md` was reviewed together; that spec holds the full triage (49 findings: 1 decision, 10 patches, 31 rejected). Entries owned by this phase:

- [x] [Review][Patch] `ShardActorExpiryTests` name and summary still say requests "deny" at every boundary, but the `save` case now expects propagated cancellation (uncertain), not a denial; rename/re-document the case [tests/Hexalith.EventStore.Sharding.Tests/ShardActorExpiryTests.cs:19]
- [x] [Review][Patch] README adds two consecutive blank lines before "## Same-storage provider recovery" (markdownlint MD012 under the repo's `default: true` config) [tests/Hexalith.EventStore.Sharding.Tests/README.md:139]

Rejected (this phase's code):

- Acceptance: blocked-save observation not tied to the interrupted request — `low`: the test runs one writer at a time and fixture queries take only `AccessShareLock`, so the `RowExclusiveLock` waiter is that save; key attribution is not visible in the parameterized upsert text and would need new instrumentation.
- Acceptance: after graceful restart only the main, zero-admission and bounds pairs allocate on live hosts — `low`: every pair's complete durable record is asserted after recovery and all pairs allocate after replacement; extra allocation steps expand the case.
- Acceptance: recorded `postgres-stop-signal`/`postgres-image-volumes` never asserted — `low`: the image is digest-pinned and `ProviderIdentityAsync` asserts the actual named-volume mount; adding guards is beyond a direct correction.
- Blind: throwing `ProcessIds` getter inside `Record(...)` drops `provider-stopped`/`provider-recovered` diagnostics — `low`: only on the already-failing path where an owned process exited; a guarded capture adds branching.
- Edge: `pg_sleep(25)` may expire before SIGKILL after two 12 s waits — `low`: a lapse fails loudly (interrupted request and lock holder would not error); a longer sleep collides with the 30 s command bound.
- Edge: no-mutation assertions on uncertain missing-admission reservations — `false`: a reservation has no code path that creates a record for an unadmitted pair, so absence tests the no-manufactured-authority invariant; the outage `Admit`, which could write, is handled as either outcome.

## Implementation Notes

No intent gaps or irreversible external effects: only owned disposable data is mutated/deleted. Existing staged files are the authorized baseline; no worktree is needed unless overlapping external edits appear. Snapshot and index evidence are retained under ignored `artifacts/sharding/recovery-implementation/`. Parent executes live runs after implementation and binding inspection. Implementation agent may build and run deterministic tests; do not run live resources. Keep every source file focused on one type.

## Spec Change Log

## Review Triage Log

Three context-free reviewers examined `/tmp/story46-recovery-review-2kzml74a.patch` (59,727 bytes). All results were collected before triage. The verification-gap reviewer reported no gaps. Each independent finding is retained below, including overlapping reports.

| Finding | Verdict / route | Evidence and correction |
|---|---|---|
| Blind 1: culture-dependent unit binding | medium / patch | Thai locale reproduced two failures; use invariant canonical timestamps and rerun under that locale. |
| Blind 2: expected exception could hide blocked retry | medium / patch | Generic exception assertion could swallow the retry guard. Expose per-call transport counts and discarded-success flag; assert them outside the expected exception. |
| Blind 3: PID equality without liveness | medium / patch | Retained Process.Id remains readable after exit. ProcessIds now rejects exited current processes at every recorded provider boundary. |
| Blind 4: unpropagated observation timeout | medium / patch | SQL command could outlast its local deadline. Link the observer token to actual command cancellation/drain and check it after each query. |
| Blind 5: volume-only startup stage untested | medium / patch | Add failure immediately after named-volume creation, before any container, and verify teardown. |
| Blind 6: non-cancellation staging failure untested | medium / patch | Add staged-then-thrown IOException case and prove later runtime save cannot publish the pending range. |
| Blind 7: unidentified surviving volume diagnostic | medium / patch | Label-query survivors could yield an empty failure message. Include their names in the cleanup exception and receipt. |
| Blind 8: final evidence not yet populated | false | The reviewed snapshot was an intermediate in-review record, not a completion claim. The existing recording task is fulfilled by actual final results below before status becomes done. |
| Edge 1: SQL query outlives local deadline | medium / patch | Same root cause as Blind 4; retain independently and apply the linked command/query token correction. |
| Edge 2: original hosts may have exited | medium / patch | Same root cause as Blind 3; retain independently and require current process liveness, not just matching IDs. |

The original blind reviewer independently rechecked all seven corrections, the live collection and sidecar identity check: no remaining issues. It also ran 20 focused deterministic cases under Thai culture, all passed, without changing files or starting live resources. No accepted defect is deferred. A pre-review deterministic failure exposed cleanup attempting Docker without a bound endpoint; that direct correction skips volume queries before resource-capable preflight. A concurrent live run exposed temporary port collisions between fixture classes; serialize the live classes and verify bound sidecar app identity during readiness. These runtime corrections are included in final regression coverage.

## Verification

Build each lane project with `dotnet build <project> --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal`. Invoke built test assembly directly with `-class '*ProviderRecoveryTests'`, deterministic classes, existing synthetic/lifecycle classes and explicit expiry. Build Server.Tests separately and run `-class '*GlobalPosition*'`. Capture exact expiry, full commands/results, manifests and cleanup outside scratch. No solution-level tests or production changes.


### Final verified development phase

Only this isolated development phase is complete. The production allocator,
public contracts, production source, dependencies, approved artifacts, handoff,
prior completed specs, original Story 4.6 and sprint state are unchanged. Original
Story 4.6 remains awaiting operator evidence. There is no CI run or production
qualification claim. No staging, commit, push, dependency update or deployment
was performed.

At the initial repository inspection the previous lane was staged against
`0aa1b0b6fae8ae9efefa6fe1cdb66d6277f1170f`. A concurrent session recorded it as
`cf34253ad846f6fd0131ed8c6bfcd8cb6d1ac0bb` before this implementation's snapshot.
That full revision is this phase's baseline and final HEAD. The index equals the
captured implementation snapshot; all phase changes remain unstaged/untracked.
No overlapping concurrent source edits required a worktree.

The approved subject remains candidate commit
`411005b4ccb2352249c83330c54967c6a22beba1`, successor blob
`160331d25451928ff3c3dea2300b65cab4f97c3b`, normative SHA-256
`995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd`.
The preserved handoff records the owner's approval and downstream authorization;
this phase does not replace them or repeat a general authorization request.

### Exact final commands and results

Run from the repository root. All build commands exited 0 with zero warnings and
zero errors. The lane build also builds its referenced test host in Debug.
The separate Server.Tests build and focused regression passed before the last
fixture-only corrections; those corrections do not affect that project.

```bash
dotnet build tests/Hexalith.EventStore.Sharding.Tests/Hexalith.EventStore.Sharding.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal

dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*BindingTests' -class '*FixturePreflightTests' -class '*TransportLifecycleTests' -class '*ShardActorExpiryTests' -class '*ShardActorRecoveryTests'

LANG=th_TH.UTF-8 LC_ALL=th_TH.UTF-8 dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*ShardActorRecoveryTests'

DAPR_HTTP_ENDPOINT=http://127.0.0.1:1 DAPR_GRPC_ENDPOINT=http://127.0.0.1:1 DAPR_API_TOKEN=${DAPR_API_TOKEN} APP_API_TOKEN=${APP_API_TOKEN} EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T09:20:00Z dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*ProviderRecoveryTests' -class '*SyntheticShardingTests' -class 'Hexalith.EventStore.Sharding.Tests.LifecycleTests'

EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T09:13:15Z dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*ExpiryLifecycleTests' -explicit only

dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal
dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.Tests.dll -class '*GlobalPosition*'
```

| Final case group | Passed | Failed | Skipped / not run |
|---|---:|---:|---:|
| Deterministic binding, preflight, transport, actor expiry/recovery | 44 | 0 | 0 |
| Live provider recovery, existing synthetic lane, five partial startup failures | 7 | 0 | 0 |
| Explicit expiry teardown | 1 | 0 | 0 |
| Existing v1/local global-position mechanics | 34 | 0 | 0 |
| Distinct final cases | 86 | 0 | 0 |
| Additional Thai-locale rerun of four already-counted cases | 4 | 0 | 0 |

Ignored console logs are under `artifacts/sharding/recovery-implementation/`:
`build-final-reviewed.log`, `deterministic-reviewed.log`, `thai-reviewed.log`,
`live-reviewed.log`, `expiry-reviewed.log`, `global-build.log`, `global-tests.log`.
The independent follow-up reviewer also passed 20 overlapping deterministic
cases under Thai culture. These repeated cases are not counted as new coverage.

Preserved earlier results: initial build failed with CA1062 and was corrected;
initial deterministic run had 42 passed/1 failed because simulated preflight
cleanup had no bound Docker endpoint; initial focused recovery passed 1/1; the
first combined live run had 5 passed/1 failed at readiness with a metrics response
on a colliding temporary port. After the collection/identity correction the
combined run passed 6/6, followed by final reviewed 7/7 after adding volume-only
startup coverage. The reviewer reproduced two Thai-locale failures before the
invariant timestamp correction. Earlier logs/bindings are retained rather than
being represented as final evidence. Every resource-bearing attempt was cleaned.

### Final artifact and environment binding

| Identity | Actual value |
|---|---|
| Main run | `sharding-9b90d7568bd44d3a86aeca06a57f3712` |
| Created UTC | `2026-10-31T09:10:18Z` |
| Exclusive expiry | `2026-10-31T09:20:00Z` |
| Binding SHA-256 | `45f9fe9d656638ba7c5b58b945dd5fbeb6dc642bd6f90bd86e65f73a09cca3a2` |
| Host DLL SHA-256 | `91bfc9f5e3e40a06bdef211463acf83866d73c9019d5d19b8a462619060fea75` |
| Test DLL SHA-256 | `d65c7ef0352bfb550368f9e1b589b075a172404fe190818033f0bdf162f9779b` |
| Source manifest SHA-256 | `a002bcc0e2fd0d07e15c47dfa574be571356422aa51d904ed59333069ef2b602` |
| Topology fingerprint SHA-256 | `fbe089292ec420a568b9736cbc8f064aae15dca89cfa7778e1b88246740abf08` |
| PostgreSQL component SHA-256 | `f5fb307e81d5807a5919ad88f031f31243c40b287e0b567b91cf21ce69ce02d4` |
| Discovery SHA-256 | `e8c17fdc9ef27ad04795ec7704320b300b521e4b76425b67d9f6f07b3bcfa372` |
| Resiliency SHA-256 | `c85b8b27b83d615b49827859f674227074fac77034b932481e0ad11e98fe95d4` |

The full 39-file source manifest and every host/test output/dependency hash were
rechecked after execution and match the pre-execution binding. The topology
fingerprint hashes compact, key-sorted UTF-8 JSON of binding configuration keys
`app-id`, `namespace`, `topology`, `ports`, `docker-endpoint`, `provider-storage`
and `resiliency-sha256`. Runtime/compiler dependency manifests, redacted configs,
actual commands, ownership, operations and provider reads remain in the run's
ignored artifact directory. `final-run-summary.json` preserves derived values;
`cleanup-audit.json` preserves the independent absence audit.

Actual environment: Ubuntu 26.04 LTS X64, SDK `10.0.403`, runtime `.NET 10.0.14`,
Dapr .NET packages `1.19.0`, xUnit runner `4.0.2`, Docker server `29.8.2`, daprd
`1.18.7` with SHA-256
`e988a6f53abec017fc9ebcb4f89de9bed11bce005eb49bd8e85e8d3d6adbf488`.
PostgreSQL is `18.4` (`18.4-1.pgdg13+1`); placement and scheduler each report
`1.18.1` in startup logs. The exact three pinned image digests are in the README
and each binding. The PostgreSQL image reports stop signal `SIGINT` and volume
`/var/lib/postgresql`. This observed version combination is not a ratified
production profile.

Configuration: `state.postgresql` component `v1`, `actorStateStore=true`, database
`sharding`, `public.state` JSONB values, per-run random credential, loopback host
port bindings, local Docker endpoint `unix:///var/run/docker.sock`, `sslmode=disable`,
`connect_timeout=5`. Two independent host/sidecar pairs share that provider and
private placement/scheduler with SQLite discovery. Scoped actor/component
`maxRetries: 0` configuration is hash-bound before launch; one SDK send and actual
successful-response discard are asserted outside expected exceptions. Internal
routing/component behavior is not claimed as a general exactly-once guarantee.

### Actual recovery observations and matrix audit

The final recovery case contains 44 acknowledged successful actor operations,
7 known rejections, and 6 uncertain actor outcomes. It acknowledges 68 distinct
full positions in 23 ranges across ten admitted exact pairs, including eight
pair-isolation variants, zero-ceiling admission and the Int64 bounds pair.
The 13-counter unused acknowledged range remains reserved. The caller-lost
response reserves 17 additional counters durably and leaves that full gap before
the next distinct allocation. The synthetic overflow seed is not generated
history and is not counted as acknowledged allocation.

Both graceful and abrupt recovery retained container, volume/mount and PostgreSQL
system identifier `7702756785381728305`. Graceful stop observed `false|0|false`
(running/exit/OOM); SIGKILL observed `false|137|false`. Before SIGKILL, PostgreSQL
reported an active `INSERT INTO state ... ON CONFLICT ... DO UPDATE` transaction
waiting for a `RowExclusiveLock`, with the exclusive lock holder in `PgSleep`.
All four original host/sidecar processes remained alive. Both replacement pairs
subsequently had new PIDs and continued above inspected durable ceilings.

For the main pair, the interrupted reservation's inspected ceiling remained 16;
the test permits either complete ceiling 16 or 27. The lost response persisted
ceiling 36, then resumed at 37. Its final post-replacement ceiling is 39. Outage
admission was absent on durable inspection; a committed complete zero-ceiling
admission is also a permitted uncertain result. No uncertain write receives an
unchanged-state assertion or an automatic reservation retry. Missing-admission
reservations remain unable to manufacture authority.

Every matrix row is covered by the final passing provider-recovery case; expiry,
preflight, transport and actor-failure edge cases have the additional passing
focused tests. All complete pair records are checked after each provider recovery
and after replacement, including exact decimal JSON-string generations/ceilings
at Int64 maximum and the final overflow denial. The existing synthetic regression
retains its 64 concurrent batches/316 counters, 12 exact pair variants and two
host/sidecar replacement cycles. Deterministic save-failure tests cover both
commit-before-failure and failure-before-commit, plus staged-then-thrown failure;
only fake instrumentation supplies their known durable outcomes.

### Teardown, scope and remaining limits

All 22 resource-bearing environments created by this phase, including earlier
attempts and startup/expiry failures, have verified receipts. Independent final
checks found all 48 containers, 78 host/sidecar processes and 1,734 transient
commands absent; all 22 named provider volumes and 22 private runtime scratch
directories were removed. No container or volume with the sharding owner label
remains. The new volume-only failure path is included. The final explicit expiry
run `sharding-637b387ccd2e4a0a9b6dd6e91afcceff` was bound at
`2026-10-31T09:12:47Z`, fenced at exclusive `2026-10-31T09:13:15Z`, and completed
verified teardown at `2026-10-31T09:13:17Z`. Retained ignored test artifacts are
intentional evidence. Temporary review scratch is removed after review.

Final formatting checks cover tracked and new files for LF/no-BOM/trailing
whitespace, with `git diff --check` passing. Exact protected-file and production
source hashes equal the initial snapshot, and the index is unchanged. The prior
approval/downstream authorization and original story status are preserved.

The new [follow-up spec](../../../archive-v6/implementation/spec-4-6-recovery-qualification-follow-up.md) records
remaining commit/ack/admission fault windows, repeated failures, backup/restore,
physical fencing/failover, production profile/trace, comparative capacity, real
event/retry identity, wire/consumer/cursor/migration/lifecycle and Story 4.5 gaps.
None is waived. These results qualify no production-capacity, backup/restore,
HA or production section 7 gate. The watchdog remains in-process; external
termination of the test process or machine can prevent cleanup, and retained
ownership journals support exact manual recovery. No such external interruption
occurred in this phase.

### Review corrections verified — 2026-10-31

The accepted patches above are closed by [the provider-lane correction record](../../../archive-v6/implementation/spec-4-6-provider-review-corrections.md). The user approved that bounded scope in this session. Corrective source was recorded by concurrent Git work as `7ead2f24547c0669b86686340c58c83d883157be`; this follow-up did not stage, commit, merge, push or release. Earlier run records and frozen intent remain preserved.

Fresh validation passed 97 deterministic cases, 10 live provider/recovery/synthetic/startup cases, both explicit expiry cases and 34 global-position cases (143 distinct selections, zero failed/skipped/not-run). Both Debug builds had zero warnings/errors; README lint and whitespace checks passed. The correction record supplies exact commands, actual expiries, artifact hashes, versions and the disclosed initial test-setup failure. The independent audit verified all 12 owned environments removed: 26 containers, 44 host/sidecar processes, 1,491 transient commands, 12 named volumes and 12 private runtime directories; proxy listeners and sessions are absent. All bound source/output hashes remain unchanged. Raw logs and receipts remain ignored local artifacts; no CI run is claimed.

Only these development-phase review fixes are closed. The original Story 4.6 and sprint state, approved subject, production allocator/contracts and remaining qualification gaps retain their independent status.


The subsequent independent correction review yielded two regression-test patches, both applied and verified. The final reviewed assembly passed the same 143 distinct selections with no failures/skips/not-run. Fresh reviewed bindings and expiry commands, final artifact hashes and complete triage are in the correction record. Across initial and final runs, the independent audit confirms all 24 environments removed (52 containers, 88 host/sidecar processes, 3,000 commands, 24 named volumes and 24 private runtime directories). Only the bounded development phase is done; parent Story 4.6 remains awaiting operator evidence.

### spec-4-6-one-key-provider-boundaries.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-one-key-provider-boundaries.md

<frozen-after-approval reason="Explicit user authorization to implement, independently review and validate this bounded lane">

## Intent

Qualify two observable failure windows of the existing synthetic actor's ordinary
one-key implicit-transaction save, following the evidence gap in
[the follow-up](../../../archive-v6/implementation/spec-4-6-provider-ambiguity-qualification-follow-up.md).
Keep the actual save path and establish outcomes from complete durable state,
all submissions, SDK sends, actor stages and provider executions.

## Boundaries & Constraints

Preserve the reviewed uncommitted corrections as the authorized baseline; no
staging, commits, pushes, merges or releases. Preserve all existing specifications
and original story/sprint state. Change only the isolated test projects, their
README, this new phase record and ignored evidence. No production code, contracts,
dependencies, migrations or production infrastructure. Retain the approved subject
identities already enforced by RunBinding. No production qualification claim.

Bind fresh output/source manifests, versions, local environment, ownership,
exclusive canonical UTC second expiry and fence/drain/teardown before live
execution. The user commissions local execution and delegate-selected expiry
within the existing one-hour limit. Independently verify cleanup afterward.
Keep prior two-key regressions. Never replay ambiguous operations or hide runtime
retries. Missing boundaries and unexplained attempts fail experiments.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|
| Before execution | Exact admission/reservation upsert selected on wire | Hold execution-capable frame; zero sequence executions; prior full state/absence | Break, drain, verify every attempt |
| After implicit commit | Exact upsert success and idle ReadyForQuery | Withhold successful response until idle commit observed; direct read shows complete next state | Break before Dapr acknowledges; retain uncertain outcome |
| Recovery | Settled faults followed by provider restart and host replacement | Exact generations and ceilings survive; distinct allocations exceed all committed ceilings | Missing authority and stale generations deny unchanged |
| Invalid evidence | Wrong key, malformed/unsupported framing, provider error, duplicate execution | No manufactured readiness; complete ledger rejects unexplained observations | Fail with retained diagnostics and cleanup |

</frozen-after-approval>

## Code Map

- `tests/Hexalith.EventStore.Sharding.TestHost/AttemptJournal.cs`: currently couples witness enablement to proxy existence. Separate one-key selection while preserving two-key behavior. `ShardActor.cs` already saves one key when witness disabled; retain that implementation.
- `tests/Hexalith.EventStore.Sharding.Tests/PostgresProxySession.cs`, `PostgresFrame.cs`, `PostgresFaultProxy.cs`: framed plaintext loopback relay; existing exact NOTICE and explicit COMMIT gates must survive. Extend with strict exact-key upsert selection, statement/portal attribution, complete execution ledger and response withholding through successful idle completion. Do not mistake CommandComplete or Sync alone for commit.
- Pinned components-contrib v1.18.6 PostgreSQL v1 `Multi(single operation)` executes directly on the pool. `doSet` uses key=$1, value=$2, isbinary=$3 and optional etag=$4. Observe actual protocol; strict Parse/Bind/Execute support can reject unsupported simple-query writes. Retain prepared statements across idle, clear portals at idle, and handle Close. Withhold CommandComplete while reading through successful ReadyForQuery(I); include ordinary saves in the ledger and require zero explicit COMMITs in one-key mode.
- `ShardingFixture.cs`, `ShardingFixture.CommitAmbiguity.cs`, `ShardingFixture.ProviderRecovery.cs`: reuse binding, journals, owned provider restart, replacement, failure-path diagnostics and verified teardown. New partial fixture file may isolate one-key behavior.
- `RegisteredShardOperation.cs`, `ShardAttemptValidator.cs`: bind full request/route/PID and ordered stage evidence. Add a separate one-key validator if that keeps two-key checks strict.
- `ProviderCommitAmbiguityTests.cs`: reviewed baseline and two-key regression; preserve byte-for-byte. Add a separate ordinary one-key live class and focused protocol/accounting tests. Test helpers may be extended.
- `artifacts/sharding/one-key-phase-20261101/`: initial tracked-file hashes, full HEAD, uncommitted diff and status already captured; retain commands/results/reviews here. This directory is ignored.

## Tasks & Acceptance

**Execution:**

- [x] `tests/Hexalith.EventStore.Sharding.Tests/` and `tests/Hexalith.EventStore.Sharding.TestHost/AttemptJournal.cs`: add bound one-key mode, real wire gates and complete attribution without forcing a second save key.
- [x] New focused protocol/validator tests: cover exact selection, real pre-execution and post-commit gates, response withholding, cancellation, malformed/error evidence and unexpected replays.
- [x] New live test: admission and reservation at both boundaries over two provider recovery/replacement cycles; inspect complete durable records and all application state rows, prove absent witnesses, exact Int64 generation/ceiling strings, pair isolation, denial, abandoned committed ranges and final overflow preservation.
- [x] `tests/Hexalith.EventStore.Sharding.Tests/README.md` and this record: document commands, actual outcomes, failed attempts and remaining gaps; independently review implementation and independently inspect owned cleanup receipts/resources.

**Acceptance Criteria:**

- Given either mutation, when the exact fault is observed, then one SDK send and one ordered actor turn reconcile with all provider attempts; pre-execution has zero forwarded execution and zero trigger calls, post-commit has one execution and full durable next state before acknowledgement.
- Given completed faults, when same-storage PostgreSQL recovery and two-host/sidecar replacement occur, then complete authority and missing admissions remain exact and distinct subsequent reservations preserve generation and ceilings without replay.
- Given ordinary and faulted operations, when final accounting and cleanup run, then no unregistered save, provider-only retry, second key or owned resource is unexplained.

## Implementation Notes

Planning: no unresolved user intent gaps; local synthetic mutations are disposable
and explicitly authorized. Footprint is confined to isolated test code and
evidence. Existing dirty tree is explicitly authorized; no branch change needed.
The user requested implementation through review and validation, authorizing
continuation without a second approval checkpoint. Parent story status stays
untouched. Implementation agent must not run live infrastructure; report build
and focused checks to the coordinator, who will bind and run the live phase.

## Spec Change Log

## Review Triage Log

First independent review: three context-free reviewers read the full 163432-byte
HEAD-to-working-tree diff, including untracked additions. Edge reviewer returned
no findings. Every other finding is recorded individually below; all route to
private test/harness patches under the existing intent. No baseline correction
or approved specification needs changing.

| Finding | Verdict | Evidence and disposition |
|---|---|---|
| Blind 1: arbitrary initialization SQL | medium | `ValidateSql` bypasses validation while initialization is active; unknown application writes would have only hashes. Restrict this allowance to identified pinned schema/metadata/read SQL; retain scoped observations. |
| Blind 2: error before Execute | medium | `_error` can be set by a prior backend error while last status remains idle; Execute checks only status. Reject this path and test that no gate is announced. |
| Blind 3: non-write completion tags | medium | A queued non-write accepts any CommandComplete without validating its tag. Validate supported read completions and reject COMMIT masquerading as a read. |
| Blind 4: missing read completion | medium | ReadyForQuery clears pending non-write entries without checking completion absent an error. Require the supported completion/error sequence. |
| Blind 5: ordinary save with fault metadata | medium | `saved` classification precedes fault-field checks. Require all fault metadata absent for ordinary saves and test each corruption. |
| Blind 6: invalid generation accepted by oracle | medium | Expected admission transition does not independently reject nonpositive generation. Add legality checking and zero/negative generation corruptions. |
| Blind 7: faulted row overwritten before recovery | high | Immediate follow-up reservation replaces the committed-fault row before restart. Defer the next distinct reservation until full recovery/replacement snapshots are checked. |
| Blind 8: stale generation after recovery | medium | Generation denial currently runs before recovery only. Assert unchanged complete rows for stale-generation attempts after provider recovery and host replacement. |
| Blind 9: high ceiling not faulted | medium | Faulted reservation currently has a small ceiling; only the untouched bound pair has a large ceiling. Seed the faulted pair above 2^53 before reservations and preserve its exact digits throughout faults. |
| Blind 10: formats/invalid binary values | medium | Socket cases tie UPDATE to binary and use a uniform format code. Add text-etag UPDATE, mixed formats, and malformed binary JSONB/etag cases. |
| Verification gap 1: authorization self-comparison | medium | Live expected authorization is produced by the same helper as the binding; existing deterministic tests cover only old modes. Assert the one-key phase filename independently in deterministic and deserialized-live checks. |
| Independent fix verification: startup CREATE TABLE shape | medium | Follow-up edge reviewer confirmed the eleven fixes by inspection, then matched startup SQL to pinned source and found two literals omitted whitespace preserved by normalization. Correct those exact literals and use actual multiline source-shaped positive test inputs; remaining migration shapes matched. |

## Verification

Build isolated host/tests in Debug with `-p:UseHexalithProjectReferences=true -m:1`.
Run built xUnit assemblies with single-dash class filters: new focused tests,
existing dependency-free regressions, then fresh-expiry one-key and existing
two-key/recovery live classes. Keep raw output ignored. Record exact commands,
counts and cleanup checks. Compare protected baseline hashes afterward.


### Implementation handoff (2026-11-01)

The implementation adds a bound ordinary one-key mode, strict protocol/key/value
selection, pre-Execute and successful-idle gates, complete ordinary/faulted write
accounting, full provider-row snapshots and a separate two-cycle live class. The
original two-key class and pre-existing corrections were preserved. Initial and
replacement schema initialization windows retain connection-attributed SQL hashes;
workload execution revalidates cached statements against the pinned Get/Set/ping
allowlist. No production files, dependencies, story/sprint state or resources were
changed. No live infrastructure was executed by the implementation agent.

Commands executed from repository root:

```bash
dotnet build tests/Hexalith.EventStore.Sharding.Tests/Hexalith.EventStore.Sharding.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal
dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*OneKeyProtocolTests' -class '*OneKeyAttemptValidatorTests' -class '*OneKeyAttemptJournalTests' -class '*BindingTests' -class '*FixturePreflightTests' -class '*TransportLifecycleTests' -class '*ShardActorExpiryTests' -class '*ShardActorRecoveryTests' -class '*PostgresFaultProxyTests' -class '*PostgresFaultProxyFailureTests' -class '*PostgresFaultProxyIsolationTests' -class '*AttemptJournalTests' -class '*ShardAttemptValidatorTests' -class '*FaultExperimentTests' -class '*FixtureProxyCleanupTests'
```

The final build passed with zero warnings/errors, including its referenced host.
The final built-assembly run passed 146 cases, zero failures/skips/not-run: 49 new
one-key cases and 97 existing dependency-free regressions. Raw output:
`artifacts/sharding/one-key-phase-20261101/implementation-build-final.log` and
`implementation-focused-final.log`. An initial build failed CA1822 for a helper
that did not access instance state; marking it static resolved the failure. The
initial focused run passed 46 cases; an intermediate regression filter passed 98
cases because `*AttemptJournalTests` also included the one new journal case.
Independent review, fresh-bound live execution and independent cleanup audit
remain the coordinator's next steps. Acceptance is not yet claimed.

### Coordinator verification (2026-11-01 local date)

The final isolated build passed with zero warnings/errors. Three independent
reviewers produced eleven initial findings; a follow-up independent source check
found the CREATE TABLE whitespace issue. All twelve findings were patched and
verified; none were deferred. The reviewed final scenario preserves two separate
faulted reservation rows, seeded above 2^53, unchanged until complete snapshots
have passed after provider recovery and host replacement. Subsequent distinct
allocations follow those checks. Stale generations deny without changing full
provider rows at both stages.

Commands below ran from repository root. The ignored
`artifacts/sharding/one-key-phase-20261101/` directory retains each named command's
exact argument vector, UTC start/end, exit code and supplied expiry in
`<name>.command.json`, together with `<name>.log`. No CI identity exists for these
local executions. The approved subject remains candidate
`411005b4ccb2352249c83330c54967c6a22beba1`, successor blob
`160331d25451928ff3c3dea2300b65cab4f97c3b`, normative SHA-256
`995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd`.

| Retained command name | Actual command / result |
|---|---|
| `final-build` | `dotnet build tests/Hexalith.EventStore.Sharding.Tests/Hexalith.EventStore.Sharding.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal` — exit 0, zero warnings/errors; referenced host built too. |
| `final-focused` | Built assembly with explicit positive class filters listed below — exit 0, **176 passed**, zero failed/skipped/not-run. |
| `live-one-key` | `dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*ProviderOneKeyTests'` — exit 0, **1 passed**, 98.859 seconds. |
| `live-preserved-regressions` | Same assembly, `-class '*ProviderCommitAmbiguityTests' -class '*ProviderRecoveryTests' -class '*SyntheticShardingTests' -class '*LifecycleTests'` — exit 0, **13 passed**, zero failed/skipped, one explicit expiry case not run by default; 191.959 seconds. Three overlapping transport cases are not extra distinct coverage. |
| `live-exclusive-expiry` | Same assembly, `-class '*ExpiryLifecycleTests' -explicit only` — exit 0, **1 passed**, zero failed/skipped/not-run; separately executes the preceding explicit case. |
| `live-proxy-expiry` | Same assembly, `-class '*ProviderProxyExpiryTests' -explicit only` — exit 0, **1 passed**, zero failed/skipped/not-run. |
| `global-position-build` | `dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal` — exit 0, zero warnings/errors. |
| `global-position-tests` | `dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.Tests.dll -class '*GlobalPosition*'` — exit 0, **34 passed**, zero failed/skipped/not-run. |
| `readme-lint` | `npx --no-install markdownlint-cli2 tests/Hexalith.EventStore.Sharding.Tests/README.md` — exit 0, zero issues. |

The final focused invocation was:

```bash
dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*BindingTests' -class '*FixturePreflightTests' -class '*TransportLifecycleTests' -class '*ShardActorExpiryTests' -class '*ShardActorRecoveryTests' -class '*PostgresFaultProxyTests' -class '*PostgresFaultProxyFailureTests' -class '*PostgresFaultProxyIsolationTests' -class '*AttemptJournalTests' -class '*ShardAttemptValidatorTests' -class '*FaultExperimentTests' -class '*FixtureProxyCleanupTests' -class '*OneKeyProtocolTests' -class '*OneKeyAttemptValidatorTests'
```

The one-key run and retained live regression batch supplied
`EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T23:58:00Z`; the one-key binding was
created at `2026-10-31T23:28:08Z`. Explicit expiry regressions used separately
recorded deadlines `2026-10-31T23:33:55Z` and `2026-10-31T23:34:22Z` selected and
recorded before execution. `live-plan.json` and the two expiry plan records bind
environment, ownership and fence/drain/teardown intent. Each fixture wrote its
own binding before resource creation: 102 host files, 195 test output files and
78 source files, exact configuration and immutable image identities. Observed
profile: SDK 10.0.403, .NET 10.0.14, daprd 1.18.7, PostgreSQL 18.4,
placement/scheduler 1.18.1, Docker 29.8.2, Linux x64, local Unix Docker socket,
two independent hosts/sidecars and plaintext loopback provider transport.

One-key artifact identity: `sharding-423176f63f3f4cad815bf295e7736cea`. Final
accounting reconciled **64 mutations, 224 journal records, six host PIDs and 48
write-frame observations**: 40 acknowledged saves, eight uncertain faults and
16 known rejections. Four fault executions were held without forwarding or
trigger execution; four committed with acknowledgements withheld. The eight
per-fault sequence samples were zero/one as appropriate before any restart.
Forty ordinary executions completed successfully. No unexplained actor/provider
replay or explicit workload transaction passed validation. The test checked 57
unique acknowledged counters, ten abandoned committed reservation counters,
80 complete application-state snapshots, two same-storage recoveries (graceful
then SIGKILL), and two replacements of both host/sidecar pairs. Missing admission,
exact generation strings, ceilings and the final Int64 overflow denial survived.
The actual actor save implementation is unchanged; no witness row was present.

The first live one-key experiment passed; no live experiment failed. Earlier
development failures remain recorded: the initial CA1822 build failure described
above and coordinator `-notclass` runner invocation (exit 3, unsupported option,
no tests executed). Positive class filters corrected the invocation. Intermediate
146/79-case runs are retained and are not counted as additional final coverage.

Independent script command:
`python3 artifacts/sharding/one-key-phase-20261101/verify_cleanup.py <the 13 paths in run-directories.json>`.
It passed **2,619 checks across all 13 invocations**, separately probing exact
container IDs, ownership labels, named volumes, recorded host/sidecar and
transient command PIDs, private scratch and bound listeners, and checking proxy
session drain. `independent-cleanup.json` retains actual Docker query vectors and
results. Each fixture cleanup receipt also passed. `source-drift-check.json` and
`output-drift-check.json` found no source or output drift in all thirteen bound
invocations. Redacted ignored evidence is retained; no evidence was force-added.

A second independent agent audit passed all thirteen invocations and retained
`second-cleanup-audit.json`: 68 fresh read-only Docker queries covered ownership
labels, 29 exact container IDs and provider-volume identities; `/proc` checks
covered 56 host/sidecar PID records and 2,251 transient command PID records;
thirteen scratch paths were absent and 200 bound-port probes returned connection
refused. Both expiry receipts were included. No resources were changed by either
independent audit.

Final preservation verification matched all 9,821 protected tracked regular files
against the invocation baseline, including every reviewed dirty correction,
production/configuration/dependency file, approved specification and story/sprint
record. Only the seven intended tracked isolated harness/README files differ;
thirteen isolated test source files and this new phase record are added locally.
`git diff --check` and untracked-file whitespace checks passed. HEAD remains
`7ead2f24547c0669b86686340c58c83d883157be`; index contents are unchanged. No staging,
commit, push, merge, release or publication occurred. Only this bounded phase is
complete; the publication hold remains in force.

### Remaining qualification gaps

Completion applies only to this instrumented synthetic development lane. The
original story/sprint state and follow-up checklist remain unchanged. This does
not qualify production, another runtime/provider version, deployed TLS/transport,
commit cancellation, arbitrary transaction errors or overlapping routing faults.
Real allocator/command/event result fidelity, admission lineage and lifecycle,
backup/restore, HA, physical fencing, split-brain, public wire/cursor contracts,
production capacity and operational/CI qualification remain unproven. The exact
trigger/sequence and plaintext proxy alter the tested profile. Sequence samples
precede recovery and supply no general crash-durable execution ledger. Host
journals cover this process-replacement experiment; they do not prove machine-loss
recovery. The watchdog lives inside the test process; externally killed process
or machine recovery still requires the exact ownership journal. The explicit
expiry cases cover retained default/two-key modes, not a new live one-key save
racing expiry. No full solution or broader production suite/CI run is claimed.

### spec-4-6-provider-commit-ambiguity.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-provider-commit-ambiguity.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The previous synthetic recovery lane does not fault the provider/Dapr commit acknowledgement boundary, interrupt admission there, or verify repeated recovery cycles and actual reservation executions.

**Approach:** Extend only the existing two-host test lane with an observable PostgreSQL protocol fault boundary, execution-attempt instrumentation and repeated same-storage recovery/replacement scenarios. Resolve uncertainty through complete durable inspection before distinct subsequent allocations.

## Boundaries & Constraints

**Always:** Preserve the recorded owner approval and downstream authorization for candidate `411005b4ccb2352249c83330c54967c6a22beba1`, blob `160331d25451928ff3c3dea2300b65cab4f97c3b`, normative digest `995fcecd16b3421ec9ff666d0884bfb5e436932aa49529c152fb7c439172a1fd`. The current request authorizes implementation, independent review and bounded isolated local execution without another general checkpoint. Preserve dirty baseline changes, comparing preimages before editing. Bind manifests, actual configuration/environment, exclusive canonical UTC expiry, storage ownership and teardown before execution. Keep one owned database/volume and two independent hosts/sidecars. Use Debug and existing dependencies. Record actual attempts, commands, versions, counts, complete durable outcomes and limitations; remove and independently verify all owned resources and scratch.

**Never:** Change production allocator, public contracts, dependencies, approved records, completed specs or original story/sprint status. Stage, commit or push. Retry an ambiguous reservation. Infer unchanged state from a transport exception, manufacture admission readiness, reset generation or reconstruct authority from maxima. Claim production capacity, backup/restore, physical fencing, HA or section 7 qualification.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|
| Before commit | Actual provider transaction blocked before forwarding COMMIT | Observable boundary; interruption rolls back complete write; previous record or absent admission only if instrumentation proves no commit/retry | Caller remains uncertain; inspect durable outcome |
| Lost commit acknowledgement | PostgreSQL COMMIT completion withheld before Dapr receives it | Direct durable read proves complete committed admission/reservation while response is withheld; drop connection and inspect again | No replay; unused ranges permitted |
| Interrupted admission | Fresh exact pair at both boundaries | Absent authority remains unable to reserve; committed complete authority retains exact generation and zero ceiling | Inspect before first distinct allocation; conflicting generation rejected |
| Repeated cycles | At least two cycles, acknowledged and unused ranges, provider restart then both pairs replaced | Same storage identity; every complete state survives; new allocations exceed every acknowledged/durable ceiling | All actual sends, actor entries/save attempts and proxy commits counted; detect duplicates |
| Isolation and Int64 | Shared tenant/domain, delimiter/case/Unicode variants, near-max strings | Independent exact records and decimal Int64 strings survive every cycle | Overflow rejects before mutation |
| Lifecycle | Completion, startup failure, expiry | Proxy connections/tasks/listener drained along with existing owned resources | Absence verification and cleanup failures remain visible |

</frozen-after-approval>

## Code Map

- `tests/Hexalith.EventStore.Sharding.Tests/ShardingFixture.cs` and `.ProviderRecovery.cs`: reuse binding, source/output manifests, owned volume, lifecycle lock, commands, durable reads, restart and teardown. Optional proxy mode must leave existing direct-provider regressions available. Record new configuration before creation.
- New `PostgresFaultProxy.cs` and supporting single-type files: dependency-free loopback TCP proxy, PostgreSQL framed messages, frontend COMMIT and backend CommandComplete COMMIT gates. Target the exact state key using a test-only PostgreSQL AFTER INSERT OR UPDATE trigger emitting a unique NOTICE; a per-fault nontransactional sequence counts executions including rolled-back writes and later retries. AFTER avoids double counting an upsert's INSERT and UPDATE paths. Only a connection with the matching provider notice may satisfy a fault. Keep trigger instrumentation until the request drains and assert sequence/proxy counts outside expected exceptions. Fail if the selected runtime never exposes a marker. Do not log credentials or raw startup/authentication frames. Gate completion is explicit; no timed crash inference. Count all observed commit executions, including unexpected retries.
- `tests/Hexalith.EventStore.Sharding.TestHost/ShardRequest.cs`, `ShardActor.cs` and new attempt-journal helper: optional test operation identifier with durable per-host actor-entry/save-start/save-complete observations. Preserve constructor compatibility and arithmetic/state semantics; no deduplication that would hide duplicate execution. Retain journals across replacements. Fixture prevents reusing mutating operation IDs and asserts actual journal counts separately from expected exceptions.
- Optional proxy-mode transaction witness: the observed daprd 1.18.7 component skips explicit transactions for a one-operation save. Stage a second test-only witness key containing the operation ID and exact next state alongside the unchanged reservation record, solely in the pre-bound instrumentation mode. Inspect both records for previous/absent versus complete committed outcomes. This forces and qualifies only the synthetic multi-operation provider transaction path; direct one-key/autocommit fault qualification remains a separate gap.
- New fixture partial and `ProviderCommitAmbiguityTests.cs`: arm one fault with no competing mutations, observe boundary, inspect state, explicitly break connection, drain outcome, restart same provider and replace both host/sidecars. Compare all exact records before/after every recovery. New focused proxy tests prove framing, gating, cancellation and observation counters without Docker.

## Tasks & Acceptance

- [x] Implement and test deterministic provider/Dapr fault proxy and owned teardown.
- [x] Bind optional proxy configuration and operation-attempt evidence; retain actual retries and duplicate execution detection.
- [x] Cover both commit boundaries for reservations and admissions through at least two full recovery/replacement cycles, uniqueness, ceilings, isolation and exact Int64 persistence.
- [x] Extend lane README, complete independent review and triage, run focused faults and existing lane regressions, independently audit absence and protected bytes.
- [x] Record results here and remaining evidence gaps in a new follow-up spec, preserving prior records.

**Acceptance Criteria:**

- Given an armed provider fault, when the request fails, then an observed PostgreSQL boundary and all actual attempts establish its classification and complete durable outcome.
- Given each recovery and replacement, when allocation resumes, then acknowledged identities stay unique and every new range exceeds the inspected durable and acknowledged ceiling in its exact generation.
- Given missing or uncertain admission, when inspected, then only a complete matching durable record enables reservations; no fallback creates authority.
- Given disposal or expiry, when work drains, then every owned resource including the proxy listener and sessions is absent and independently checked.

### Review Findings

Code review 2026-10-31 (`bmad-code-review 4.6`, full mode, four layers: blind, edge-case, verification-gap, acceptance). Reviewed the combined uncommitted lane diff against HEAD `61e6fa853` (40 files, both this phase and the recovery phase it builds on). 49 raw findings: 1 decision-needed, 10 patch entries (8 owned by this phase, 2 by `spec-4-6-isolated-postgresql-recovery.md`), 0 defer, 31 rejected.

- [x] [Review][Decision] Resolved 2026-10-31 by the owner: accept the disclosed two-key scope; the finding is rejected and the one-key gap remains owned by `spec-4-6-provider-ambiguity-qualification-follow-up.md` (no `deferred-work.md` entry). One-key implicit-transaction save path still has no COMMIT-boundary fault — Intent/Problem: "does not fault the provider/Dapr commit acknowledgement boundary". Proxy mode stages the test-only `commit-witness` key, so every faulted save is the two-key explicit-transaction path (`ShardActor.cs:139-143`); the ordinary one-key authority write (daprd 1.18.7 `Multi` shortcut) is never faulted. The change came through the Spec Change Log/Code Map, not a renegotiation of the frozen intent, and is disclosed in `spec-4-6-provider-ambiguity-qualification-follow-up.md`. Options: accept the disclosed two-key scope with the one-key gap owned by the follow-up spec, or extend this phase with a one-key wire fault (e.g. hold `Sync` before execution / hold `ReadyForQuery` after the implicit commit).
- [x] [Review][Patch] README focused deterministic command omits four new test classes; `-class '*PostgresFaultProxyTests' -class '*AttemptJournalTests'` selects neither `PostgresFaultProxyFailureTests`/`PostgresFaultProxyIsolationTests` nor `ShardAttemptValidatorTests`/`FaultExperimentTests`, and the lane has no CI, so a documented rerun skips the tests behind the README's isolation/drain/validator/evidence claims [tests/Hexalith.EventStore.Sharding.Tests/README.md:261]
- [x] [Review][Patch] Journal I/O sits inside the save `try`: a `Record("save-complete")` failure after a committed save clears cache, journals `save-failed` and throws (caller sees uncertain failure for a durable success); a `save-start` failure is journaled as a failed save that never started; a throwing `save-failed`/`actor-exit` record masks the original exception [tests/Hexalith.EventStore.Sharding.TestHost/ShardActor.cs:164]
- [x] [Review][Patch] Proxy-mode run binding records the wrong authorizing specs — `configuration["authorization"]` names only the recovery and isolated-lane specs even when `providerCommitProxy` is true; this spec is never bound [tests/Hexalith.EventStore.Sharding.Tests/ShardingFixture.cs:164]
- [x] [Review][Patch] README says SDK sends are asserted "before trigger removal and provider restart", but `FaultAsync` runs `sends.ShouldBe(1)` in the action after `CompleteCommitFaultAsync`, which drops the trigger/function/sequence; reorder the final evidence actions (or correct the sentence) [tests/Hexalith.EventStore.Sharding.Tests/ProviderCommitAmbiguityTests.cs:158]
- [x] [Review][Patch] A proxy `DisposeAsync` that reports retained protocol/accept failures throws before `VerifyProxyAbsentAsync` runs, so listener absence is never probed and the receipt records `proxyListenerAndSessionsAbsent=false` for a stopped listener (AC4 "independently checked" on the failure path); split the dispose and probe `try` blocks [tests/Hexalith.EventStore.Sharding.Tests/ShardingFixture.cs:433]
- [x] [Review][Patch] A failed proxy absence probe (`VerifyProxyAbsentAsync` returns false: proxy not stopped, or a foreign listener on the port) adds no entry to `failures`, so teardown throws "Owned-resource teardown failed: " with an empty cause [tests/Hexalith.EventStore.Sharding.Tests/ShardingFixture.cs:433]
- [x] [Review][Patch] README says both durable keys are inspected before and after every fault, but `FaultAsync` reads only the witness before arming; admission faults never inspect the fresh pair's reservation key beforehand [tests/Hexalith.EventStore.Sharding.Tests/ProviderCommitAmbiguityTests.cs:133]
- [x] [Review][Patch] README "Provider COMMIT and interrupted admission" section links no follow-up spec, unlike the recovery section; add `spec-4-6-provider-ambiguity-qualification-follow-up.md` [tests/Hexalith.EventStore.Sharding.Tests/README.md:284]

Rejected:

- VG/blind/edge (3 reports) COMMIT completion FIFO assumes `CommandComplete("COMMIT")` — `low`: a COMMIT answered by `ROLLBACK` tag or `ErrorResponse` leaves a stale queued ID, but the pinned `Multi` flow rolls back failed operations instead of committing and the misattribution fails closed in ledger reconciliation; the fix adds settlement branches.
- Acceptance: proxy sessions not independently checked (counters only) — `low`: session tasks are awaited and sockets disposed in each session's `finally`; an OS socket-table probe adds new instrumentation.
- Acceptance: proxy torn down before draining in-flight work — `false`: `DisposeAsync` cancels `_work` before cleanup, the host fence cancels the same save at expiry, and breaking a held gate first is what unblocks a gated actor turn; fixture `docker exec psql` reads bypass the proxy.
- Acceptance: Inspect executions excluded from attempt accounting — `low`: Inspect never saves (a stray save would break the save-start/ledger equality); registering read-only IDs changes `BindOperation` reuse semantics.
- Acceptance: missing `<param>` XML docs on new internal members — `low`: matches existing lane members (`InitializeAsync` `readExpiry`/`beforePreflight`/`resolveDockerEndpoint` were already undocumented), CS1591 not enforced here; a doc sweep is beyond a direct correction.
- Blind/edge (2 reports) `BeginProviderRestart`/`EndProviderRestart` race `AcceptAsync` — `low`: a session accepted inside a few-instruction window can miss or keep the expected-disconnect mark; hiding a failure additionally needs a later truncated frame on that exact session; the fix adds a lock.
- Blind: pinned daprd/components-contrib version recorded but not enforced — `false`: boundaries are observed, not inferred; a runtime that skips explicit COMMIT times out in `AwaitCommitFaultAsync` and breaks ledger/save-start reconciliation.
- Blind: zero-retry resiliency load not verified — `low`: retries would surface as extra SDK sends, actor entries, sequence executions or ledger entries, all asserted; a load check needs log-level/metadata plumbing.
- Blind: commit-ambiguity cycles never SIGKILL the provider — `low`: the frozen matrix requires provider restart, and SIGKILL recovery is covered by the recovery lane; a crash cycle is new scope.
- Blind: `extended`/`cancel` InlineData rows coupled — `false`: framing only affects `IsCommit` and break/cancel only affect `GateAsync` exit; no code path depends on the combination.
- Blind: two-key witness failure paths untested — `low`: witness staging/save failures share the single bare `catch`/save `catch` already exercised; adding Nth-call failure injection is beyond a direct correction.
- Blind: validator lacks full duplicate-saved, split-PID, `Sends != 1` cases — `low`: duplicate stages already fail the `SequenceEqual` exercised by `illegal-save-failed`; the remaining clauses need new switch arms and only matter on deliberate deletion.
- Blind: live proxy expiry runs no traffic — `low`: held-gate cancellation is covered at socket level; an in-flight live expiry scenario is new scope.
- Blind: interrupted admission never re-admitted after proven absence — `low`: beyond the frozen matrix row; absence and conflicting-generation rejection are asserted.
- Blind: faults always enter via node 0 without placement assertion — `low`: coverage expansion; journal PIDs are retained for diagnosis.
- Blind: two-segment frame writes without `NoDelay` (Nagle/delayed ACK) — `maybe-false`, low if true: latency-only on loopback, no correctness effect; would be settled by timing a gated vs direct run.
- Blind: journal host identity is PID-only — `low`: PID reuse inside one bounded run is implausible and would also fail the replacement-PID disjointness assertion loudly; adding start time changes the record shape.
- Edge: unnamed statement/portal kept after simple `Query`; failed Parse/Bind keeps COMMIT flag — `low`: a conforming client (pgx) never executes a destroyed or failed portal, and a phantom COMMIT fails ledger reconciliation; the error-correlation half needs new tracking.
- Edge: gate reached after the 12 s wait is never broken — `low`: the case has already failed, waits are bounded (15 s exit, 25 s settle), direct `psql` reads do not block on row locks; a second break guard is extra branching.
- Edge: sidecar kill during `RestartAsync` resets a proxied connection — `low`: a reset would fail loudly, and every live replacement in both cycles drained cleanly; a replacement allowance adds lifecycle branches.
- Edge: validator canonical-route check rejects routing-mismatch rejections — `false`: no proxy-mode caller passes an `actorId` override; only `SyntheticShardingTests` does, without proxy mode, so no ID is journaled.
- Edge: "connection-attributed COMMIT ledger" claim unchecked — `false`: each entry carries `ConnectionId`, markers come only from the connection receiving the exact NOTICE, and the validator matches the ledger to save starts, successes and faults as the README states.

## Implementation Notes

No intent gaps. Only owned disposable data is mutated. Changes remain unstaged. Baseline source copies, protected hashes and index identity are in ignored `artifacts/sharding/commit-ambiguity-implementation/`. Existing dirty recovery changes are the authorized input; use additive files and guarded localized edits, switching to isolation if overlapping external changes appear. Implementation agent may build and run deterministic tests; parent performs live runs after inspecting the binding. No unrelated Aspire topology is started for this explicitly isolated lane.

The initial source/output snapshot included prior uncommitted recovery work. This phase changes only the additional 22 files recorded in `phase-files.json`, including two new specs. Concurrent production work advanced HEAD to `5e3c2f0e60b114cdaab52594ccbb254829d40e0f`; it is external to this phase and preserved. The initial Server.Tests build intersected that work and failed with eight missing route-catalog symbol errors. The same Debug command passed after that commit settled; all 34 freshly built global-position cases passed.

Pre-review verification: clean Debug lane build; 56 deterministic cases passed; two new live cases passed (eight actual provider faults plus injected proxy-startup cleanup); seven existing provider/synthetic/startup cases passed. A broad expiry suffix filter exposed a new-class naming collision: the proxy expiry case passed, then the original case correctly rejected the already-expired shared deadline. Rename only the new class to `ProviderProxyExpiryTests`, preserving the original documented filter. Rebuild passed and 12 focused deterministic cases passed. Each explicit expiry case is subsequently run alone with its own bound future deadline. Failed diagnostic attempts and complete cleanup remain retained rather than replaced by success claims.

## Spec Change Log

- Initial live diagnosis: the first explicit COMMIT gate correctly timed out with zero observed COMMIT messages after successful ordinary saves. The pinned provider optimizes one-operation saves without an explicit transaction. Add a bound optional second witness key to reach its actual multi-operation transaction boundary; preserve ordinary mode, exact reservation authority, per-attempt evidence and all before/after durable assertions. The initial failed run remains diagnostic and unqualified; final evidence must be rebound after rebuilding.

## Review Triage Log

Three independent context-free reviewers examined the phase diff against its captured dirty baseline: `/tmp/story46-commit-ambiguity-review-0zqanv2l.patch` (103,404 bytes). All three returned before triage. The blind review's finding floor was ten. Each finding is retained separately below, including duplicate reports. The full review input is retained in ignored artifacts; corrections remain within the authorized lane.

| Finding | Verdict / route | Verified evidence and required correction |
|---|---|---|
| Blind 1: failed boundary/assertion skips final evidence | medium / patch | `FaultAsync` only breaks the gate in `finally`; later counter/durable reads are skipped on failure. Capture settled request, all attempts and both durable records before teardown even when the experiment fails. |
| Blind 2: SDK task is not actor termination | medium / patch | No actor-exit or save-failed observation precedes trigger removal. Observe server termination before final accounting; a timeout must retain uncertainty and diagnostics. |
| Blind 3: unreconciled global provider ledger | medium / patch | Final global COMMIT counts are merely recorded. A provider replay outside an armed fault can write the same value again without changing actor-stage counts or durable state. Reconcile total transactions against saves and observed fault completions. |
| Blind 4: missing or illegal save stages accepted | medium / patch | The validator only checks save counts are at most one. Record actual submitted outcomes and require each complete permitted stage sequence. |
| Blind 5: journal attribution is unchecked | medium / patch | Grouping by operation ID alone does not match the full request, actor route or owned host incarnation, and ignores unknown mutations. Reconcile every mutating entry with its submission and host. |
| Blind 6: truncated frame swallowed | medium / patch | `EndOfStreamException` inherits `IOException` and is accepted as ordinary disconnect. Separate explicit fault/teardown disconnects from unexpected framing failure and retain the latter. |
| Blind 7: prepared portal lifecycle is stale | low / patch | Close and idle transaction completion do not invalidate maps; an invalid reused COMMIT portal can be classified as a gate. Directly correct the supported protocol map lifecycle and add a negative probe; this is not future-runtime qualification. |
| Blind 8: accept failure skips session await | medium / patch | Awaiting a faulted accept task exits disposal before collecting all session tasks. Drain every accepted task before reporting aggregated accept/protocol failures. |
| Blind 9: connection/reset negative probes absent | medium / patch | Existing exact-marker probes use one connection and never test reset at idle ReadyForQuery. Add observable negative cases for both boundaries. |
| Blind 10: proxy startup failure has no sessions | medium / patch | Failure immediately after listener creation precedes hosts. Add proxy-enabled failure at the existing first-node-ready boundary and assert actual sessions accepted/drained. |
| Edge 1: failed experiment loses final outcomes | medium / patch | Independently confirms Blind 1 at `FaultAsync`'s exceptional path. Preserve its report and apply the same final evidence correction. |
| Verification 1: duplicate rejection validator untested | medium / patch | Existing tests retain duplicate entries but do not submit them to the actual validator. A weakened actor-entry check would miss duplicated rejected operations. Feed duplicate rejected executions through that consumer and assert rejection; a single no-save rejection must pass. |

All twelve findings were corrected. The independent verification reviewer rechecked the implementation, confirmed eleven rows, then identified that the connection/reset negative probes still covered only BeforeCommit. Both probes were parameterized for acknowledgement loss, including backend COMMIT responses; eight focused isolation cases passed. The same reviewer then confirmed all twelve rows addressed. No accepted defect was deferred. Review commands were read-only and created no resources or scratch.

The parent also corrected two implementation details before final evidence: failed-save cache eviction must precede journal I/O, and clean EOF must not turn the proxy's own peer cancellation into a false protocol failure. Focused real-socket and actor tests passed. The final implementation records full submitted requests/outcomes, validates journal route/PID/stage attribution, observes actor exit, reconciles the complete COMMIT ledger, preserves failed-experiment evidence and drains sessions even after accept failure. This strengthens only the bounded synthetic evidence; it is not a general exactly-once or physical-fencing guarantee.

## Verification

Build the lane Debug project with `-p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal`. Run the built executable with focused proxy/attempt/fault classes and all deterministic lane classes. Bind an explicit UTC expiry before running the new live class, then existing provider/synthetic/lifecycle and explicit expiry regressions. Run Server.Tests `-class '*GlobalPosition*'` if its build is available. Capture exact commands/results and manifests. Generate review diffs without staging. Verify index and protected preimages and independent resource absence before completion.

### Final verified development phase

Only this isolated development phase is done. Final scope is 33 files: 31 lane files and two new specs, superseding the pre-review 22-file count above. The captured dirty recovery baseline is preserved, including 28 untouched lane files. Production allocator, public contracts, dependencies, approved records, completed specs and original Story 4.6/sprint status were not changed by this phase. The original story remains awaiting operator evidence. No staging, commit, push, deployment or CI run was performed.

Concurrent work advanced HEAD first to `5e3c2f0e60b114cdaab52594ccbb254829d40e0f` (routing), then to `61e6fa853d81cf822d67d6abfd6a130bdbb14ce2` (CI and packaging tests). Those changes were preserved. All external production source differences equal current HEAD, and the index equals current HEAD. The final bound lane source/output manifests still match actual files after those unrelated commits. No overlapping lane edits required a worktree.

The approved subject and owner/downstream authorization remain unchanged. This run binding is local execution evidence under that authorization, not a new authenticated signature or production authority. No production section 7 evidence row is qualified.

### Exact final commands and counts

From the repository root; command output is retained under ignored `artifacts/sharding/commit-ambiguity-implementation/`.

```bash
dotnet build tests/Hexalith.EventStore.Sharding.Tests/Hexalith.EventStore.Sharding.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal

dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*BindingTests' -class '*FixturePreflightTests' -class '*TransportLifecycleTests' -class '*ShardActorExpiryTests' -class '*ShardActorRecoveryTests' -class '*PostgresFaultProxy*' -class '*AttemptJournalTests' -class '*ShardAttemptValidatorTests' -class '*FaultExperimentTests'

EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T16:10:00Z dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*ProviderCommitAmbiguityTests' -class '*ProviderRecoveryTests' -class '*SyntheticShardingTests' -class 'Hexalith.EventStore.Sharding.Tests.LifecycleTests'

EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T15:40:25Z dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*ExpiryLifecycleTests' -explicit only

EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T15:42:46Z dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*ProviderProxyExpiryTests' -explicit only

dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal
dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.Tests.dll -class '*GlobalPosition*'
```

All final commands exited 0. Both project builds had zero warnings/errors. The lane build includes its test host. The final proxy-expiry wrapper selected the canonical future UTC second before spawning the exact command; its environment/arguments are retained in `verified-proxy-expiry-command.json`.

| Final case group | Passed | Failed | Skipped / not run |
|---|---:|---:|---:|
| Deterministic binding/preflight/transport/actor/protocol/accounting/failure-path | 84 | 0 | 0 |
| New eight-fault live scenario and proxy startup failures at listener/first node | 3 | 0 | 0 |
| Existing provider recovery, synthetic concurrency and five startup failures | 7 | 0 | 0 |
| Direct and proxy explicit expiry | 2 | 0 | 0 |
| Freshly built production-v1/local global-position regression | 34 | 0 | 0 |
| Distinct final cases | 130 | 0 | 0 |

Final logs: `verified-build.log`, `verified-deterministic.log`, `verified-live.log`, `verified-expiry-direct.log`, `verified-expiry-proxy-current.log`, `global-build-retry.log`, `global-tests-fresh.log`. The combined live run took 204.946 seconds; this is test execution time, not a capacity measurement. Additional focused and earlier passing reruns are retained without counting them as distinct coverage.

Preserved failed attempts: the initial single-key live boundary case timed out because the real provider emitted no explicit COMMIT (1 passed/1 failed); its failed path did not retain the complete final fault ledger/durable inspection, so it supplies no boundary proof. Review corrected that evidence-loss path. A suffix collision selected both explicit expiry classes against one deadline (proxy passed; direct rejected expired input), then the new class was renamed. One invalid internal-wildcard CLI filter exited 3 before test discovery and was corrected. A later operator deadline was already past when invoked and was rejected before resources; the final proxy run used a newly bound future second. The initial Server.Tests build intersected concurrent source edits and failed with eight missing-symbol errors; the same fresh build later passed. These failures, actual outputs and cleanup receipts remain retained and are not represented as successful qualification.

### Final artifact, configuration and environment binding

Main run: `sharding-93d5709f0ed64861a91509248ab41535`, created `2026-10-31T15:35:41Z`, exclusive expiry `2026-10-31T16:10:00Z`. Its `binding.json` predates owned storage/container/proxy creation and binds the approved candidate, blob and normative digest, environment, exact implementation/dependency outputs, 64 source files, configuration, private topology, storage ownership, instrumentation and teardown.

| Identity | SHA-256 |
|---|---|
| Binding | `e8a8a9680117adedd30e7191f8dab128d45dddee7f5e02f89ea55890eaabb2eb` |
| Host DLL | `a20edad6ca0a22dfe856c1e1e3fa39e0096bf388acac7325ec37b34dbd5ebed9` |
| Test DLL | `bae1e86d4a5c14aae6cf9c3328fc88e825e6b3628152b69a934a2489c3b122ef` |
| Sources JSON file | `1a0fe6a04004000be589b31415393eb1ccad776c84ae039083a822808cafaed2` |
| Bound compact source manifest | `d4dcce7e81d5e8ba12974c4f987fba41b7ee8513595130c9ddc1ad5d73fd48cb` |
| Complete configuration fingerprint | `92d9c6893ee96ee532ffb2ab3c5a761aaa1a3f1f478318c585743c4ca838643e` |
| PostgreSQL component | `e142e4badec0280ea51d97daf20e6172619ab6466d89a2048fd479e4fbb4387f` |
| Discovery | `3059f9d9fa5f548f538ebf2668ce544a2a5349c196d4708481446dc4d09ee1fb` |
| Resiliency | `cc7e6de88bb38e88e53239b16f1ad9a66e61ae5ac2e3fa81e91b8ab45fe17b8a` |

The independent summary verified all 102 host-output and 195 test-output files plus all 64 sources against the pre-execution binding. The configuration fingerprint is SHA-256 of compact UTF-8 JSON with sorted configuration keys. Full source/output maps, exact commands, redacted configuration, per-host flushed journals and observations are retained with the run; derived checks are in `final-run-summary.json` and `final-independent-summary.log`.

Observed environment: Ubuntu 26.04 LTS X64; .NET SDK 10.0.403 and runtime 10.0.14; xUnit runner 4.0.2; Dapr .NET packages 1.19.0; daprd 1.18.7 (SHA-256 `e988a6f53abec017fc9ebcb4f89de9bed11bce005eb49bd8e85e8d3d6adbf488`); Docker 29.8.2; PostgreSQL 18.4 (`18.4-1.pgdg13+1`); placement/scheduler each 1.18.1 from actual startup logs. Immutable image identities are unchanged from the lane README and present in each binding. Version-tag source inspection is retained in `provider-source-identity.json`; it explains the observed one-operation transaction shortcut without changing installed components.

Configuration: local `unix:///var/run/docker.sock`; loopback-only private PostgreSQL, placement, scheduler and two independent host/sidecar pairs; SQLite discovery; `state.postgresql` v1 with `actorStateStore=true`, database `sharding`, `public.state` JSONB, random per-run credential, `sslmode=disable`, `connect_timeout=5`; scoped actor/component `maxRetries: 0`. Proxy mode adds the bound exact-key AFTER trigger/sequence and the second `commit-witness` key. Both keys are saved through the real multi-operation transaction path. This instrumented two-key profile is not a ratified production profile, and qualifies no fault boundary on the ordinary one-key implicit-transaction path.

### Durable outcomes, attempts and matrix audit

The main case has 77 actor-call outcomes: 61 acknowledged successes (including inspections), eight known rejections and eight uncertain fault outcomes. It registers 58 mutating submissions, retains 254 journal entries, and reconciles exactly 50 COMMIT attempts: 42 ordinary successful transactions and eight instrumented faults. There are 46 backend COMMIT completions: all 42 ordinary saves plus four withheld acknowledgements. Each fault has exactly one SDK send, actor entry/save-start/save-failed/actor-exit sequence, provider sequence execution, matching NOTICE, COMMIT attempt and reached gate. No retry or duplicate execution was observed. Negative tests verify the actual validator rejects duplicates, unexplained execution, wrong attribution, illegal stages and extra provider commits.

| Cycle / fault | Final complete authority | Forwarded / completed COMMIT |
|---|---|---|
| 0 reservation before commit | Main ceiling remains `1` | 0 / 0 |
| 0 admission before commit | Both authority/witness absent | 0 / 0 |
| 0 reservation lost acknowledgement | Main ceiling `8` | 1 / 1, acknowledgement withheld |
| 0 admission lost acknowledgement | Generation `9223372036854775707`, ceiling `0`, matching witness | 1 / 1, acknowledgement withheld |
| 1 reservation before commit | Main ceiling remains `10` | 0 / 0 |
| 1 admission before commit | Both authority/witness absent | 0 / 0 |
| 1 reservation lost acknowledgement | Main ceiling `17` | 1 / 1, acknowledgement withheld |
| 1 admission lost acknowledgement | Generation `9223372036854775706`, ceiling `0`, matching witness | 1 / 1, acknowledgement withheld |

All failed caller outcomes remain uncertain. Before-commit unchanged state is established by actual target-provider notice, withheld COMMIT, explicit disconnect, terminated actor and single-attempt evidence. After-commit outcomes are inspected while PostgreSQL's acknowledgement is withheld and again after request/actor termination. Both complete records are checked; reservation gaps are permitted and retained. No uncertain reservation is replayed.

The test acknowledges 63 unique complete positions in 32 ranges across 11 exact pair/generation partitions. Two uncertain committed reservations leave ten additional unused counters as gaps. Distinct resumed allocations begin above every inspected ceiling; the main pair finishes at ceiling `19` in generation `9223372036854775807`. Synthetic Int64 seeding is not counted as generated history. The bounds pair reaches `long.MaxValue`, then overflow rejects without mutation. Exact decimal strings, delimiter/case/Unicode pair isolation, missing admission rejection and generation conflicts survive both cycles.

Both graceful provider recoveries retain the same container/mount/named volume and system identifier `7702856094312161323`; stopped status is `false|0|false`. Each is followed by replacement of both host/sidecar pairs, with four new distinct PIDs, then inspection and allocation above durable authority. All witnessed zero-ceiling admissions survive replacement before their first reservation. The existing regression also passes its provider SIGKILL/blocked-save/caller-response-loss cases and 64 concurrent batches totaling 316 counters.

Every matrix row ran and passed: the eight-fault case covers both provider boundaries, interrupted admission, repeated recovery/replacement, isolation and Int64; deterministic socket/actor/accounting tests cover malformed frames, connection/reset selection, failed evidence capture and duplicate detection; listener/first-node startup failures and both explicit expiry tests cover owned teardown. The post-teardown ledger equals the validated pre-teardown ledger, with all 24 main-run sessions drained and no active session or listener.

### Teardown, preservation and remaining limits

All 36 resource-bearing environments created by this phase, including diagnostic and failed attempts, have verified cleanup receipts. Independent exact-ID/label/PID/socket/filesystem checks found all 76 containers, 130 host/sidecar processes, 4,438 transient commands, 36 named provider volumes and 36 private runtime scratch directories absent. Owned unit-test scratch is absent. Reviewers created no resources or scratch; parent-owned temporary review files are removed after retaining their artifact copies. Ignored evidence artifacts are intentionally retained.

An initially broad unit-scratch scan found `/tmp/sharding-cleanup-unit-0a58d21f84204e8baa74615a3aa40892`; its timestamps and historical receipt establish `2026-10-31T09:00:15Z`, before this phase. It is unowned pre-existing work and was preserved. The final ownership-scoped audit does not silently remove or claim it as this phase's cleanup. Scope and absence results are retained in `scope-audit.json`, `cleanup-audit.json` and `cleanup-totals.json`.

This phase supplies no production capacity, backup/restore, physical-fencing, split-brain, HA, real event/retry-result, public wire/cursor or production lifecycle qualification. Only the explicit synthetic two-key transaction path was faulted. The in-process watchdog still cannot guarantee teardown after external test-process or machine termination. The new [qualification follow-up](../../../archive-v6/implementation/spec-4-6-provider-ambiguity-qualification-follow-up.md) records one-key fault coverage, real allocator/event identity, production lifecycle/inventory, backup/restore, physical failover, public consumers/cursors, capacity inputs, operational bounds, CI and external-watchdog gaps. No gap is waived or recast as another missing general authorization.

### Review corrections verified — 2026-10-31

The accepted patches above are closed by [the provider-lane correction record](../../../archive-v6/implementation/spec-4-6-provider-review-corrections.md). The user approved that bounded scope in this session. Corrective source was recorded by concurrent Git work as `7ead2f24547c0669b86686340c58c83d883157be`; this follow-up did not stage, commit, merge, push or release. Earlier run records and frozen intent remain preserved.

Fresh validation passed 97 deterministic cases, 10 live provider/recovery/synthetic/startup cases, both explicit expiry cases and 34 global-position cases (143 distinct selections, zero failed/skipped/not-run). Both Debug builds had zero warnings/errors; README lint and whitespace checks passed. The correction record supplies exact commands, actual expiries, artifact hashes, versions and the disclosed initial test-setup failure. The independent audit verified all 12 owned environments removed: 26 containers, 44 host/sidecar processes, 1,491 transient commands, 12 named volumes and 12 private runtime directories; proxy listeners and sessions are absent. All bound source/output hashes remain unchanged. Raw logs and receipts remain ignored local artifacts; no CI run is claimed.

Only these development-phase review fixes are closed. The original Story 4.6 and sprint state, approved subject, production allocator/contracts and remaining qualification gaps retain their independent status.


The subsequent independent correction review yielded two regression-test patches, both applied and verified. The final reviewed assembly passed the same 143 distinct selections with no failures/skips/not-run. Fresh reviewed bindings and expiry commands, final artifact hashes and complete triage are in the correction record. Across initial and final runs, the independent audit confirms all 24 environments removed (52 containers, 88 host/sidecar processes, 3,000 commands, 24 named volumes and 24 private runtime directories). Only the bounded development phase is done; parent Story 4.6 remains awaiting operator evidence.

### spec-4-6-provider-review-corrections.md

Original: _bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-provider-review-corrections.md

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Ten accepted review findings remain unresolved in the implemented synthetic provider lane. Journal failures can misrepresent persistence outcomes, proxy cleanup can skip independent verification, and documented reruns omit relevant tests.

**Approach:** Close those findings as one reliability correction to the existing experiment. Preserve the accepted two-key transaction scope and verify the corrected failure handling and evidence collection.

## Boundaries & Constraints

**Always:** Keep persistence outcomes distinct from observation failures. Retain original save exceptions when recording diagnostics also fails; incomplete observations must fail the experiment. Preserve the recorded owner approval and downstream authorization. Before live runs bind fresh source/output manifests, environment, canonical exclusive UTC expiry, resource ownership and teardown. Use Debug and existing dependencies; record commands, counts and cleanup results.

**Never:** Change production allocator/contracts/DI, dependencies, approved specification bytes, completed specs or original story/sprint state. Extend qualification to the one-key path, production capacity, backup/restore, HA or physical fencing. Retry ambiguous reservations or infer unchanged state from exceptions. Stage, commit or push this follow-up automatically.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|
| Journal failure | Recording fails before save, after save, or during error/exit reporting | Actual save stage and durable outcome remain distinguishable | Retain original errors; fail incomplete evidence |
| Proxy cleanup | Disposal throws or absence probe fails | Probe still runs; receipt contains outcome and a concrete cause | Continue other owned cleanup; fail visibly |
| Fault experiment | Reservation or fresh admission | Inspect reservation and witness before arming; assert SDK sends before removing instrumentation | Drain request and attempt independent evidence actions on failure |
| Binding | Direct-provider or proxy mode | Proxy mode includes its authorizing phase specification | Preserve direct-mode authority |
| Expiry | Before save or after save starts | Documentation distinguishes known denial from uncertain cancellation | Preserve existing runtime semantics |

</frozen-after-approval>

## Code Map

- `tests/Hexalith.EventStore.Sharding.TestHost/ShardActor.cs`: isolate journal writes from save exception classification and prevent exit reporting from masking failures; reuse `AttemptJournal` and current cache eviction.
- `tests/Hexalith.EventStore.Sharding.Tests/ShardingFixture.cs`: conditional authorization binding and independent proxy disposal/absence checks; retain aggregate cleanup diagnostics.
- `tests/Hexalith.EventStore.Sharding.Tests/ProviderCommitAmbiguityTests.cs`: preserve `FaultExperiment` independent final actions and existing durable witness assertions.
- `tests/Hexalith.EventStore.Sharding.Tests/AttemptJournalTests.cs`: extend persisted-state and execution-stage assertions with deterministic journal failure coverage.
- `tests/Hexalith.EventStore.Sharding.Tests/ShardActorExpiryTests.cs`: correct naming/documentation only.
- `tests/Hexalith.EventStore.Sharding.Tests/README.md`: repair deterministic selection, timing claims, follow-up link and spacing.

## Tasks & Acceptance

**Execution:**

- [x] `tests/Hexalith.EventStore.Sharding.TestHost/ShardActor.cs` and `tests/Hexalith.EventStore.Sharding.Tests/AttemptJournalTests.cs` -- separate observation failures from save outcomes; cover failures at start, completion, failed-save reporting and actor exit with complete persisted-state assertions.
- [x] `tests/Hexalith.EventStore.Sharding.Tests/ShardingFixture.cs` and focused fixture tests -- include proxy-phase authorization, always attempt independent absence verification, and diagnose false probes.
- [x] `tests/Hexalith.EventStore.Sharding.Tests/ProviderCommitAmbiguityTests.cs` -- inspect both durable records before fault arming and assert send counts before instrumentation removal, retaining independent cleanup/evidence actions.
- [x] `tests/Hexalith.EventStore.Sharding.Tests/ShardActorExpiryTests.cs` -- rename and document denial versus uncertain cancellation.
- [x] `tests/Hexalith.EventStore.Sharding.Tests/README.md` -- include all six proxy/journal/validator/experiment classes, correct timing claims, link the existing qualification follow-up and remove duplicate blank lines.
- [x] `_bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-provider-commit-ambiguity.md` and `_bmad-output/initiative-eventstore/archive-v6/implementation/spec-4-6-isolated-postgresql-recovery.md` -- close only verified findings and append fresh results; preserve frozen intent and historical runs.

**Acceptance Criteria:**

- Given each accepted finding, when the final diff and tests are checked, then its correction has attributable evidence and no accepted defect is silently deferred.
- Given corrected source, when deterministic and bounded live regressions run, then complete durable outcomes, execution counts and owned-resource absence remain verified.
- Given phase completion, when protected paths and sprint state are compared with the baseline, then production behavior and parent qualification claims remain unchanged.

## Implementation Notes

Approved by the user in this session on 2026-10-31. The original baseline identifier is preserved. Concurrent Git work rebased the earlier security commit to `84f463af17dac5b55910f8b352f781c13143d745`, then recorded these corrections as `7ead2f24547c0669b86686340c58c83d883157be`. The exact correction source range is `84f463af17dac5b55910f8b352f781c13143d745..7ead2f24547c0669b86686340c58c83d883157be`; adjacent committed production changes belong to the concurrent session. This follow-up performed no staging, commit, merge, push or release. Final verification records remain ordinary working-tree edits. The publication coordination hold is honored.

All ten previously accepted findings are corrected. Journal observation failures carry their actual stage; secondary journal failures remain attached to the original exception. Tests inspect both persisted keys, pending state, a sentinel and the next distinct reservation. Cleanup probes run independently of disposal and false probes carry explicit causes. SDK sends are asserted as an independent final action before instrumentation removal. The README selects every relevant proxy/journal/validator/experiment/cleanup class.

## Spec Change Log

## Review Triage Log

### Independent correction review — 2026-10-31

All three context-free layers completed before triage. Edge-case review returned no findings. Blind review reported nine findings (floor: min(floor(sqrt(66.329) + 1), 10) = 9); verification review reported one regression gap. Every finding is retained below before grouping.

| Finding | Verdict / route | Evidence |
|---|---|---|
| Blind 1: cache eviction can replace the original journal/save error | low / reject | A second state-manager cleanup exception could replace it, but both paths still fault the experiment. This unreproduced combination supplies no accepted reservation or incorrect durable-success claim; adding another exception-policy guard is more than a direct correction for an uncommon diagnostic failure. |
| Blind 2: exception Data has no proven remoting retention | low / reject | The correction guarantees in-process original exception identity and retained malformed/incomplete journals fail validation. It does not claim secondary Data is serialized by Dapr. A new transport diagnostic mechanism would add complexity for combined observation failures rather than correct a demonstrated successful-but-invalid experiment. |
| Blind 3: filesystem failure remains active through actor exit | low / reject | The persistent failure deliberately exercises the original masking defect and each primary stage is asserted separately. No bad behavior was demonstrated for a later successful append; adding transient-failure permutations is coverage expansion rather than a direct correction. |
| Blind 4: partial write/flush failure lacks a dedicated test | low / reject | Current tests inject real append I/O failure; the same RecordAttempt catch classifies later I/O errors. A partial line is rejected on journal parsing and a missing stage by the validator. Dedicated stream/flush injection needs additional test mechanisms without a demonstrated escaping failure. |
| Blind 5: empty ledger and acknowledged-success registration can mask the negative test's rejection reason | medium / patch | Stage validation currently runs before COMMIT reconciliation, but the broad exception assertion could stay green after stage checking regresses. Add an otherwise-valid positive accounting control and assert the exact stage-error category for the incomplete observations. |
| Blind 6: disposal-failure fixture has no accepted session | false / reject | The already-executed AcceptFailureStillDrainsPreviouslyAcceptedSessionAsync covers an accepted stalled session and accept failure, asserting zero active/one drained. The new fixture test adds independent listener probing and receipt/scratch assertions after disposal fails; the combined coverage already exercises both responsibilities. |
| Blind 7: authorization helper test does not observe persisted binding | medium / patch | Confirmed: changing initialization to AuthorizationFor(false) leaves helper tests green. Assert the actual retained binding in the proxy and direct-provider live callers. Group with Verification 1. |
| Blind 8: generic final-action test does not lock private caller ordering | low / reject | FaultExperimentTests verifies independent evidence actions after failures, not private caller instruction placement. Current FaultAsync runs its independent SDK assertion before CompleteCommitFaultAsync and retained request observations record sends before instrumentation removal. Additional order instrumentation would mirror that implementation rather than fix an observed bad execution. |
| Blind 9: predecessor update contradicts completed-spec prohibition | false / reject | Both target phase files have status in-progress, with the accepted patch rows still open at baseline. The user-approved execution task explicitly names findings closure and verification appends there. No status-done spec or either frozen phase intent is changed. |
| Verification 1: generated proxy binding lacks authorization assertion | medium / patch | Accepted as filed: the helper is tested, but the live caller never asserts Configuration["authorization"] in retained binding.json. Group with Blind 7 and add actual serialized binding assertions. |

Surviving groups: the isolated negative validator regression and generated-binding assertions. Both need only focused test edits; neither changes runtime behavior, public surface or the approved intent. No finding is deferred.


## Verification

Build the sharding test project in Debug with `-p:UseHexalithProjectReferences=true -m:1`, then invoke its built assembly directly with xUnit `-class` selectors. Run all dependency-free classes, including new journal/cleanup cases; run the documented provider-ambiguity, recovery and synthetic regressions with fresh bindings and separate explicit expiry runs. Reuse the Server.Tests build and run `-class '*GlobalPosition*'` for production-v1/local mechanics. Check README formatting and `git diff --check`. Record exact commands, counts, baseline revision, actual expiry and cleanup results here; raw output remains ignored local artifacts. No CI run is implied.

### Executed verification — 2026-10-31

Both Debug builds passed with zero warnings and zero errors. Direct xUnit assembly runs passed all 143 distinct selected cases: 97 deterministic, 10 live provider/recovery/synthetic/startup, two explicit expiry cases and 34 global-position regressions. Nothing was skipped or not run in those selections. README markdownlint and `git diff --check` passed. The first deterministic attempt had 96 passed/one failed because the extended rejection test inherited the save-failure fake's default; explicitly selecting the fake's intended behavior corrected that test setup. The original failed log is retained. Final runs all passed. No CI run exists for this local validation.

Exact commands, from the repository root:

```bash
dotnet build tests/Hexalith.EventStore.Sharding.Tests/Hexalith.EventStore.Sharding.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal
dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*BindingTests' -class '*FixturePreflightTests' -class '*TransportLifecycleTests' -class '*ShardActorExpiryTests' -class '*ShardActorRecoveryTests' -class '*PostgresFaultProxy*' -class '*AttemptJournalTests' -class '*ShardAttemptValidatorTests' -class '*FaultExperimentTests' -class '*FixtureProxyCleanupTests'
EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T22:56:42Z dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*ProviderCommitAmbiguityTests' -class '*ProviderRecoveryTests' -class '*SyntheticShardingTests' -class 'Hexalith.EventStore.Sharding.Tests.LifecycleTests'
EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T22:41:25Z dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*ProviderProxyExpiryTests' -explicit only
EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T22:41:40Z dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*ExpiryLifecycleTests' -explicit only
dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj --configuration Debug -p:UseHexalithProjectReferences=true -m:1 --nologo --verbosity minimal
dotnet tests/Hexalith.EventStore.Server.Tests/bin/Debug/net10.0/Hexalith.EventStore.Server.Tests.dll -class '*GlobalPosition*'
node /home/administrator/.npm/_npx/3c2a9ea6c4b6e0a2/node_modules/markdownlint-cli2/markdownlint-cli2-bin.mjs tests/Hexalith.EventStore.Sharding.Tests/README.md
git diff --check
```

The recorded expiries identify these completed runs, not reusable future deadlines. Every later live run requires its own future expiry and binding. Logs and bindings are retained under ignored `artifacts/sharding/`, with console logs named `provider-review-*` and the independent check in `provider-review-independent-audit.json`.

The main fault run is `sharding-c4b58c17428649b18c308f1597d19f52`. It observed all eight armed fault boundaries across two provider recovery and both-host replacement cycles, with 58 submitted mutations reconciled against actual host journals and the provider COMMIT ledger. The bound host DLL SHA-256 is `125acfe9b1d2720709e23098b36ac99daee1b77145c3c1ce8aa8571ac9c09bee`; the test DLL SHA-256 is `e2dac036838a01b1bbb218caa43ee7d535071036c8130b73910a80800d3de7b6`; its binding SHA-256 is `8c56e6a6d25fe4d6a2936c5ec0eed2041c8a79fb14b02cf35ed6bbb0660d9395`. Actual versions: SDK 10.0.403, .NET 10.0.14, daprd 1.18.7, PostgreSQL 18.4, placement/scheduler 1.18.1 and Docker 29.8.2. These observed versions are not a ratified production profile.

All 12 live environments have verified cleanup receipts and an independent exact-ID/label/PID/socket/filesystem audit: 26 containers, 44 host/sidecar processes, 1,491 transient commands, 12 named provider volumes and 12 private runtime directories are absent. Proxy listeners/sessions are stopped and drained. All source and host/test output hashes match their pre-execution manifests. Approved predecessor/successor/handoff bytes, dependency wrapper and original sprint row equal the original baseline. No production source changes were authored; production source and protected hashes also match the pre-live snapshot after the external merge.

Matrix audit: journal failures are covered by eight `AttemptJournalTests` theory cases and persisted-state controls; proxy cleanup by three `FixtureProxyCleanupTests` cases; conditional binding by two `BindingTests` cases and live bindings; fault-record inspection/SDK timing by the passing provider fault case plus `FaultExperimentTests`; expiry semantics by four actor-boundary cases and both passing explicit lifecycle cases. Every covering case ran. This completes only the bounded development correction. The original Story 4.6 remains awaiting operator evidence, with the one-key path and production qualification gaps owned by the existing follow-up records.

### Final verification after review patches — 2026-10-31

Both surviving review groups were patched with three test-file edits. Journal cases now pass a complete supported registration/stage/COMMIT control before requiring the incomplete actual observations to fail specifically on missing execution stages. Both live main cases deserialize the real retained binding and compare the serialized authorization with the selected-mode authority. The verification reviewer independently rechecked those assertions and confirmed its gap resolved, with no direct defect. No finding is deferred.

The rebuilt Debug lane passed with zero warnings/errors. The implementation agent ran only its affected AttemptJournalTests (13/13 passed); the parent then reran the full 97 deterministic selections, all 10 live cases, both explicit expiry cases and all 34 global-position cases. Final result: 143 distinct selected cases passed, zero failed/skipped/not-run. Repeated cases are not counted as extra distinct coverage. README lint and whitespace checks passed again.

Build/deterministic/global commands are the same as recorded above; reviewed logs use `provider-review-rework-build.log`, `provider-review-deterministic-reviewed.log`, `provider-review-live-reviewed.log`, `provider-review-proxy-expiry-reviewed.log`, `provider-review-expiry-reviewed.log` and `provider-review-global-tests-reviewed.log`. The final live commands used these exact bindings:

```bash
EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T23:10:25Z dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*ProviderCommitAmbiguityTests' -class '*ProviderRecoveryTests' -class '*SyntheticShardingTests' -class 'Hexalith.EventStore.Sharding.Tests.LifecycleTests'
EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T22:54:43Z dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*ProviderProxyExpiryTests' -explicit only
EVENTSTORE_SHARDING_EXPIRES_UTC=2026-10-31T22:54:57Z dotnet tests/Hexalith.EventStore.Sharding.Tests/bin/Debug/net10.0/Hexalith.EventStore.Sharding.Tests.dll -class '*ExpiryLifecycleTests' -explicit only
```

The final main fault run is `sharding-177689c5faaf4340bc7574557d6c0a29`, with all eight fault boundaries and both complete recovery/replacement cycles passing. Its binding SHA-256 is `770ed1e9dcea7ffd68ec166fcdec775127b15c239f165b338ccf5df8d9e7b4b7`; host DLL SHA-256 `ae241ad60bf77b6ea4f82acc4ae522b6eda13026867c644f87297f7d2460f079`; test DLL SHA-256 `02aa1cd8109e7151ecaed3ea855a660747577e0b0aa8acdc6f916953c94b8ebc`. All 65 source files and complete output manifests match each of the 12 final pre-execution bindings. Earlier run identities above remain historical results checked before the review edits and are not substituted for final evidence.

The final independent audit covers all 24 initial/final environments: 52 containers, 88 host/sidecar processes, 3,000 transient commands, 24 named provider volumes and 24 private runtime directories are absent. All proxy listeners/sessions are stopped and drained. The final 12 environments account for 26 containers, 44 host/sidecar processes and 1,509 commands. Results are retained in ignored `artifacts/sharding/provider-review-independent-audit-reviewed.json`. Production/protected hashes match the pre-live snapshot, and approved subject/sprint bytes still match the original baseline. The correction is done; original Story 4.6 remains awaiting operator evidence. No production qualification or CI success is claimed.

The source snapshot and earlier correction draft were committed externally during this run as recorded above. This workflow's subsequent test assertions and final records remain uncommitted. Automatic staging/commit is intentionally omitted to honor the approved frozen constraint; pushes, merges and releases remain on hold. No user work or unrelated concurrent commit was reverted.

## Migrated requirement crosswalk

These IDs carry forward the v6 planning coverage. They do not add acceptance claims.

- R3 — FR24 in the approved v6 planning sources.
- R8 — NFR6 in the approved v6 planning sources.
- R9 — NFR7 in the approved v6 planning sources.
