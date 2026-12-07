---
title: Qualify the Projects-pinned EventStore source with persisted P1R
type: chore
ticket: ''
created: 2026-12-06
status: built
baseline_revision: a08ca16db0cd6dd8c372084019c69d2e997f6301
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - ../projects/_bmad-output/planning-artifacts/architecture/solution-design-story-7-1-main-qualification.md
  - ../projects/_bmad-output/implementation-artifacts/evidence/epic7/7.1-main-source-only-preflight-d826a810.json
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Projects `d826a810763d9f31040605681a64887596254863` pins the same EventStore source at both root gitlinks. Five passing wire tests do not establish durable authority or recovery. Adapt the accepted November fixture to prove those behaviors on the exact source. Return an audited, **unaccepted** result or an exact failure and retained evidence.

## Boundaries & Constraints

**Always:** Work in `run-with-temp`, using clean committed inputs from the Projects root gitlink map. Build fresh Debug source consumers. Keep the fixture delta separate from product source and evidence outside scratch. Preserve earlier-point recovery as containment and writable rollback as `null`.

**Never:** Change the product, pins, renderer, hosted policy, fixed P1R, `5a42aabc` acceptance, Project ticket status or authority guard. Do not select or dispatch Story 7.1, accept results, or grant release or cutover authority. Do not initialize nested submodules or substitute EventStore NuGet/tag inputs.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- | --- |
| P1R-1 | Exact materialization | Projects commit and root map | Independently built and loaded Host, Domain and Probe match the source graph and assembly hashes. | Stop on a dirty or wrong input, unknown graph, or package fallback. |
| P1R-2 | Authority and persistence | Authenticated peers, two synthetic tenants and real Redis | Both peers agree on activation root/epoch and strong durable state. Replay, snapshot/tail, retention, projection and wire behavior satisfy the retained oracles. Denials and refusals do not write state. | Unexpected or missing mandatory observation fails the case. |
| P1R-3 | Fenced recovery | Head 12, floor 5 and a provider backup after writer/sidecar stop | Restore to fresh Redis, append 13 under one writer, replay on a fresh host, and independently read durable head 13. Preserve event/snapshot inventory and tenant isolation. | Earlier-point restore is containment only. Verify injected failure paths and owned cleanup. |

</frozen-after-approval>

## Code Map

- `tests/Hexalith.EventStore.PublishedCompatibility.Tests/ConsumerMaterializer.cs` and `Consumers/{Host,Domain,Probe}` — add a separate exact-source materializer. Old code assumes package/tag parity and forces package restore flags.
- `tests/Hexalith.EventStore.PublishedCompatibility.Tests/PublishedScenarioTests.cs`, `PublishedCluster*.cs`, `QualificationRuntime.cs` — reuse scenario oracles, route/activation/restore checks and per-invocation binary verification. Do not relabel the Release or tagged package lanes.
- `Directory.Build.props` and `Directory.Packages.props` — bind to the co-located Projects Builds, Commons and Tenants sources. EventStore's nested Builds gitlink `0ac0eaa59ac82b3dc823741419bc22c7f9dc4bf7` is provenance only. Projects Builds `d7dac1562a8c637b8ec7cb48666c4b2bf4f0a785` declares runtime 1.19.2. Leave it intact, assert the restored Dapr .NET graph is 1.19.1, and verify fixture runtime 1.19.3 separately from the catalog.
- `_bmad-output/implementation-artifacts/evidence/p1r-story-7-1-20261130/` — read-only predecessor. `private-engine-03/run/` holds `candidate-fixture.patch` and all 101 measured case dispositions. `governed-fixture/` holds the isolated daemon, sentinel and audit patterns. Do not modify the retained run.
- `deploy/dapr/qualification/runtime-lock-1.19.3.json` at `cd940f7da2ec8f4bb2f9c965ccb8e891ebd78508` — independent executable identities only. Read bytes, never execute that revision. Cross-check Builds `66bafeb` archive data and verify Sentry against upstream separately.

## Tasks & Acceptance

**Execution**

- [x] `tools/p1r-source-qualification/case-map.json` — map all 101 predecessor rows to named source cases, containment/refusal controls, or explicit package/tag-only exclusions. Preserve behavioral checks when a historical identity comparison cannot run. Review before execution.
- [x] `tools/p1r-source-qualification/fixture.patch` — materialize the predecessor overlay plus a source-only entry, materializer, and case contract under scratch. Verify project assets, `.deps.json`, and live hashes for the three consumers. Use separate source launches for replay and recovery.
- [x] `tools/p1r-source-qualification/run.sh` — adapt the private-daemon wrapper with read-only root inputs, fresh restore caches, digest-pinned images and verified Linux amd64 Dapr runtime/CLI. Preserve mTLS, sentinel comparison, native evidence, and ownership-scoped cleanup.
- [x] `tools/p1r-source-qualification/audit.py` and focused tests — independently reject bad hashes, fallback, missing cases, skips, cleanup or identity drift. Summarize the result in a new source-only schema. Retain sanitized evidence and the fixture delta even when the attempt fails.

**Acceptance criteria**

- When the fixture runs, the auditor shall account for every predecessor case and require each mandatory source case to execute and pass without skipping.
- When the run exits, the outer observer shall verify scratch removal, no remaining owned resources, and unchanged sentinel identity and state.
- If a mandatory gate fails, the packet shall record the failing command and exact boundary with no accepted result.

## Implementation Notes

- Attempt 01 stopped on private restore folder normalization. Attempt 02 passed 103 of 104 cases and verified cleanup. The failed fault drill used a backup basename excluded by the fixture ownership check. Attempt 03 reran the corrected overlay from source and passed.
- The independent source-only audit reported 104 cases (100 supported, two containment and two bounded refusals), 17,933 assertions and 159 catalog profiles. Native xUnit passed its single matrix with zero skipped. Both forward restores independently read durable head 13 at floor 5. All 21 focused tooling tests passed.
- Attempt 03 is a predecessor for the built fixture. Review tightened its proof and required a fresh native run on the revised overlay.

## Plan Change Log

## Review Triage Log

| Verdict | Route | Evidence and correction |
| --- | --- | --- |
| High | Patch | The restore drill claimed no writer admission but made no write attempt. Challenge the stopped writer and independently bind the denial to unchanged durable state. |
| High | Patch | The unknown query was lookup-only and denial checked response/counter rather than durable state. Exercise live dispatch refusals and compare both tenants and authority. |
| High | Patch | The graph verifier did not bind actual restore paths, private package folders, or mandatory role assembly sets. Validate them from retained assets and runtime identities. |
| Medium | Patch | The native verifier accepted a matching method name without assembly, class or executing hash. Bind all three to the planned coordinator. |
| High | Patch | The forward-restore verifier did not bind inventory rows to durable read IDs or validate exact tenants and ranges. Verify each from the retained native read receipts. |
| Medium | Patch | A cleanup pass could be repeated instead of furnishing a distinct drill receipt. Bind each drill to its own final pass and empty process scan. |
| Medium | Patch | Prelaunch fixture input errors and bootstrap failures did not always retain the original command. Capture the precise stage and failing command in a blocked packet. |
| Medium | Patch | Missing restore observations could raise an unhandled index error. Make that outcome a failed receipt. |
| Low | Patch | The overlay adds internal members without the required XML documentation. Document the introduced members. |

## Verification

- Final Attempt 04 exited 0 after the review fixes. It recorded 104 native cases with zero failed or skipped, 17,953 assertions, and 159 independently verified paired catalog profiles. Both actual stopped-writer append challenges were refused, and the durable heads remained unchanged in the failure drills. Both forward restores independently read durable head 13 at floor 5. All 24 focused tooling tests passed.
- [Attempt 04 independent audit](../implementation-artifacts/evidence/p1r-source-only-d826a810-attempt-04/independent-audit.json) exactly matches `candidate-result.json`. SHA-256 `acb4507f2763d5f1b944e9f939a034f25a0f2c97bb81e08187d7565820347204`. Outer and inner cleanup passed, and the Projects authority index validated unchanged. Owner acceptance remains pending, Projects main remains blocked, and no authority or ticket status was changed.

- Preparation already verified `git apply --check` on a clean disposable checkout of `a08ca16d`, local Linux amd64 Docker and .NET `11.0.100`, and all three predecessor container image identities. The committed runtime lock matches all four runtime archive hashes in the Projects preflight. No persisted test ran.
- Run `python3 -m unittest discover -s tools/p1r-source-qualification -p 'test_*.py'`. Then run `run-with-temp bash tools/p1r-source-qualification/run.sh` with the exact source anchor and a fresh evidence destination. Invoke `audit.py` independently on the resulting packet.
- Check the owning checkout diff and Projects authority index. The old acceptance, production authority, and dependency inputs must remain unchanged.
