---
title: 'Story 5.16: Declare and verify the Dapr state-store split'
type: feature
ticket: 16
created: '2026-12-08'
status: done
baseline_revision: 3934b7f686d5ab9fd5df7385fb02b427cf5b6d8c
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - module/hexalith.module-manifest.v2.json
  - deploy/dapr/statestore-postgresql.yaml
  - _bmad-output/initiative-eventstore/architecture-eventstore/architecture-eventstore.md
  - _bmad-output/initiative-eventstore/sprint-change-proposal-2026-12-02-story-4-16-path-c1-enforcement.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Traces:** R6, R9, R15

**Problem:** The accepted 5.6 AppHost separates actor, operational, and Tenants state. The deploy examples describe an older topology and do not establish the PostgreSQL target's logical contract.

**Approach:** Declare the split in non-deployable EventStore-owned YAML and exercise that declaration and independent invalid fixtures with the Server test harness. Treat the module manifest as the gateway consumer input and 5.6 as the binding input.

## Boundaries & Constraints

**Always:** Use only logical identities, binding keys and policy references. Keep diagnostics limited to a resource, field and reason. Leave the existing checkout changes untouched.

**Never:** Do not partially update deployable templates, copy Redis settings, or add provider values, credentials, or SQL. Do not select or implement a Path C1 verifier, edit Platform or Lifecycle, or change the frozen architecture or Story 4.16 contract. Leave production acceptance to 5.7 and invocation and broker policies to 5.17. No deployment, migration, physical-isolation or runtime-parity claims, readiness claim, commit, push or PR.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- | --- |
| R6 | Actor store | PostgreSQL candidate | Require `state.postgresql/v1`, actor-enabled `statestore`, scoped to `eventstore` alone | Identify store and rejected field |
| R6 | Operational store | Gateway state bindings and Admin binding | Require non-actor `operational-statestore` for exactly `eventstore` and `eventstore-admin` and their declared state consumers | Identify store and rejected field |
| R9 | Tenants store | 5.6 Tenants bindings | Require non-actor `tenants-statestore` for `tenants` only | Identify store and rejected field |
| R9 | Excluded app | Invocation-only or development-only app in a store scope | Reject the widened grant | Identify store and `scopes` |
| R6 | Binding drift | Missing, duplicate or wrong store/scope; wrong identity, actor flag or prefix | Reject; all three stores require explicit `keyPrefix: none` | Identify the resource and precise field |
| R15 | State resiliency | Missing, duplicate, orphaned or incorrect target | Require exactly one target per store and approved state policy references only | Identify target or its position and field |
| R15 | Diagnostics | Invalid YAML or arbitrary input in a rejected field | Reject without raw observed values or parser text | Report known resource/field or safe YAML location |

</frozen-after-approval>

## Code Map

- `module/hexalith.module-manifest.v2.json` — `identity.servers` maps `gateway` to `eventstore`. `runtime.dapr` declares gateway command-status, checkpoint, and read-model state keys. `runtime.extensions` supplies actor/operational component-path and resiliency inputs. Consume the existing manifest, unchanged.
- `src/Hexalith.EventStore.AppHost/DaprComponents/{statestore,operational-statestore,statestore-tenants,resiliency}.yaml` — 5.6 logical scopes, flags and key prefixes, plus policy references `defaultRetry`, `daprSidecar`, and `defaultBreaker`. Do not use provider metadata or numeric tuning.
- `src/Hexalith.EventStore.AppHost/Program.cs` and `src/Hexalith.EventStore.Aspire/HexalithEventStore{,DomainModule}Extensions.cs` — gateway binds its manifest keys to the operational store, Admin binds `AdminServer:StateStoreName` there, and Tenants binds read model and data protection to its own store. Invocation-only sidecars are `eventstore-admin-ui`, `sample`, `sample-api`, `sample-blazor-ui`, `tenants-api`. The test subscriber is development-only.
- `tests/Hexalith.EventStore.Server.Tests/DaprComponents/DaprYamlTestHelper.cs` — reuse YamlDotNet parsing and structured navigation. Existing `ProductionDaprComponentValidationTests` exercises legacy examples, including their old actor scope. Preserve its assertions.

## Tasks & Acceptance

**Execution:**
- [x] `docs/architecture/candidates/eventstore-postgresql-state-stores.yaml` — add a closed logical declaration with no deployable Dapr envelope, provider configuration, or link into deployment. Use it as the positive test fixture.
- [x] `tests/Hexalith.EventStore.Server.Tests/DaprComponents/PostgresqlStateStoreTopologyTests.cs` and `DaprComponents/DaprYamlTestHelper.cs` — validate exact shapes, bindings, policy references and cardinalities. Check the gateway state bindings against the manifest and the logical store posture against the accepted AppHost inputs. Reject duplicate YAML mappings in candidate parsing and sanitize diagnostic values.
- [x] `tests/Hexalith.EventStore.Server.Tests/DaprComponents/Fixtures/PostgresqlStateStores/` and `Hexalith.EventStore.Server.Tests.csproj` — add independent YAML negatives covering the matrix and copy test-only inputs to the focused test output so the test works with disposable artifacts.
- [x] `docs/architecture/candidates/README.md` — explain candidate ownership and limits and identify `deploy/dapr` state-store examples as legacy, not acceptance evidence.

**Acceptance Criteria:**
- R15: WHEN the focused Debug xUnit v3 class runs, it shall accept the repository declaration and reject each invalid fixture with the expected resource and field.

## Implementation Notes

The checked-in declaration is the positive fixture. The focused run exercises it and 32 independent YAML negatives, including scope cardinality and widening, wrong store identity, flags and prefixes, missing and orphaned targets, unexpected fields, and malformed or duplicate YAML. Three additional in-memory manifest cases check explicit and implicit state consumer selection. AppHost files and the module manifest are read as test inputs only.

## Plan Change Log

## Review Triage Log

Quick review and local triage. Verdicts: 0 high, 2 medium, 2 low.

| Finding | Verdict | Route | Evidence and correction |
| --- | --- | --- | --- |
| Gateway manifest drift could agree with the candidate but disagree with completed 5.6 wiring | medium | patch | The Aspire extension injects three exact operational keys. The focused check now requires that exact set in the manifest, then compares it to candidate bindings. |
| A binding on the actor store was diagnosed as an invalid app ID | medium | patch | `eventstore` is the lawful actor-store scope. The violation is a nonempty application binding list, now reported as `statestore.bindings`. |
| New code did not follow repository brace and field style | low | patch | Applied Allman braces and underscore-prefixed private static fields without restyling the existing harness. |
| Extra field diagnostics did not pinpoint the offending key | low | patch | The validator now reports its YAML line and column without including the untrusted key or value. |

Resumed quick review at EventStore checkout `cef276b8f24ce32b62528aef39a92c078946ac18`.

| Finding | Verdict | Route | Evidence and correction |
| --- | --- | --- | --- |
| The manifest check ignored additional servers in a gateway state binding (R6, R9) | medium | patch | The former membership check discarded the rest of the selected server list. The check now requires the gateway as the sole selected state consumer and tests a second enabled server with both explicit and default selection. |
| An omitted manifest server list rejected an equivalent binding (R6) | medium | patch | The v2 schema makes `servers` optional. Omission now uses the enabled server list and is accepted only when that selects exactly the gateway. |
| The review diff also contains Story 5.7 and 5.17 files | low | reject | The baseline-to-branch range does include separate commits for those stories. The isolated 5.16 implementation commit `0d0706f6328f504be1109eb79a16627e92975a70` and the resumed patch do not change the verifier, invocation, or broker contract. No sibling work was edited or reverted. |

## Design Notes

Use the 5.6 state policy reference names for the candidate target per store. The Tenants target is a candidate declaration, not a claim that the 5.6 local resiliency file already contains it.

## Verification

- `run-with-temp bash -ec 'dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj -c Debug -m:1 -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/artifacts" && dotnet "$TMPDIR/artifacts/bin/Hexalith.EventStore.Server.Tests/debug/Hexalith.EventStore.Server.Tests.dll" -class Hexalith.EventStore.Server.Tests.DaprComponents.PostgresqlStateStoreTopologyTests'` — Debug build and focused xUnit v3 class pass.
- `git diff --check` and scoped local review — no whitespace errors or changes to the deployment profile, frozen contracts, or deferred stories. Record exact observed commands and results. Leave completion pending the normal maintainer and CI gates.
- Preserve the local build and class run output under ignored `.artifacts/` for the review. Do not retain disposable build files there.

Initial scoped source-reference Debug build and focused xUnit v3 run passed with 0 warnings, 0 errors, 33 passed, 0 failed, and 0 skipped. The implementation session also ran the two unchanged Dapr validation classes (46 passed, 0 failed, 0 skipped). This is local structural evidence only.

**Final checked command, after the review fixes:**

```bash
run-with-temp bash -o pipefail -ec '
  dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj -c Debug -m:1 -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/artifacts" 2>&1 | tee .artifacts/postgresql-state-stores/final-build.log
  dotnet "$TMPDIR/artifacts/bin/Hexalith.EventStore.Server.Tests/debug/Hexalith.EventStore.Server.Tests.dll" -class Hexalith.EventStore.Server.Tests.DaprComponents.PostgresqlStateStoreTopologyTests 2>&1 | tee .artifacts/postgresql-state-stores/final-test.log
'
```

Exit 0. Debug build succeeded in 32.90 seconds with 0 warnings and 0 errors. xUnit v3 executed 33 tests (one positive, 32 negatives), with 0 errors, 0 failures, 0 skipped and 0 not run. `git diff --check` passed. The scoped review included untracked implementation files and found no changes to the deployment profile, AppHost source, manifest, frozen architecture, or legacy tests. No commit, push, or PR. No findings were deferred.

**Other implementation-session checks, not acceptance evidence:**

- The local baseline command below exited 2 with MSB4018 when concurrent `GenerateDepsFile` work collided on disposable build outputs. `describe` and `stop` were not reached. `aspire ps --non-interactive` confirmed no AppHost remained. No runtime or deployment check is counted.

  ```bash
  run-with-temp bash -ec 'export ArtifactsPath="$TMPDIR/artifacts" UseHexalithProjectReferences=true; timeout --signal=INT --kill-after=15s 180s aspire run --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --isolated --non-interactive --detach; aspire describe --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive; aspire stop --apphost src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj --non-interactive'
  ```

- The two unchanged Dapr validation classes passed 46 tests before the review fixes. Those classes exercise local YAML and legacy examples, not Story 5.16 acceptance.

  ```bash
  run-with-temp bash -o pipefail -ec 'dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj -c Debug -m:1 -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/artifacts" > .artifacts/postgresql-state-stores/legacy-build.log 2>&1
  legacy_root="$TMPDIR/legacy"
  legacy_output="$legacy_root/tests/Hexalith.EventStore.Server.Tests/bin/Debug/net11.0"
  mkdir -p "$legacy_output"
  ln -s "$PWD/src" "$PWD/deploy" "$PWD/docs" "$legacy_root"
  cp -a "$TMPDIR/artifacts/bin/Hexalith.EventStore.Server.Tests/debug/." "$legacy_output"
  dotnet "$legacy_output/Hexalith.EventStore.Server.Tests.dll" -class Hexalith.EventStore.Server.Tests.DaprComponents.DaprComponentValidationTests -class Hexalith.EventStore.Server.Tests.DaprComponents.ProductionDaprComponentValidationTests 2>&1 | tee .artifacts/postgresql-state-stores/legacy-test.log'
  ```

### Resumed review verification

The local run used EventStore checkout `cef276b8f24ce32b62528aef39a92c078946ac18` plus the uncommitted review patch. The pre-existing Builds checkout `d4d4ba5d13d1e5c1ab6a5450930a24913f98e091` was left unchanged.

```bash
run-with-temp bash -o pipefail -ec '
  dotnet build tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj -c Debug -m:1 -p:UseHexalithProjectReferences=true --artifacts-path "$TMPDIR/artifacts" > .artifacts/postgresql-state-stores/review-fix-build.log 2>&1
  dll=Hexalith.EventStore.Server.Tests.dll
  output="$TMPDIR/artifacts/bin/Hexalith.EventStore.Server.Tests/debug"
  dotnet "$output/$dll" -class Hexalith.EventStore.Server.Tests.DaprComponents.PostgresqlStateStoreTopologyTests 2>&1 | tee .artifacts/postgresql-state-stores/review-fix-test.log
  legacy_output="$TMPDIR/legacy/tests/Hexalith.EventStore.Server.Tests/bin/Debug/net11.0"
  mkdir -p "$legacy_output"
  ln -s "$PWD/src" "$PWD/deploy" "$PWD/docs" "$TMPDIR/legacy"
  cp -a "$output/." "$legacy_output"
  dotnet "$legacy_output/$dll" -class Hexalith.EventStore.Server.Tests.DaprComponents.DaprComponentValidationTests -class Hexalith.EventStore.Server.Tests.DaprComponents.ProductionDaprComponentValidationTests 2>&1 | tee .artifacts/postgresql-state-stores/review-fix-legacy-test.log
'
```

Exit 0. Debug build produced 0 warnings and 0 errors. The candidate class passed all 36 tests and the two legacy classes passed all 46 tests, with no failures or skips. `git diff --check 3934b7f686d5ab9fd5df7385fb02b427cf5b6d8c` passed. The isolated local AppHost started, its resource state was inspected, and it was stopped before the test edit. That startup check is not runtime parity evidence. No findings were deferred. There is no exact-commit CI or maintainer PR approval for the local patch. Keep the story at built.

### Acceptance & closure (2026-12-14)

- Merged to `main` via [PR #442](https://github.com/Hexalith/Hexalith.EventStore/pull/442) (`9fd66c6a2`, 2026-12-09), including the resumed-review patch.
- Verified on `main` at `d05f325e690e2a597da658d3c2d6955ee2e1b131` with green [CI run 49104742669](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/49104742669) and green [Release run 49131289415](https://github.com/Hexalith/Hexalith.EventStore/actions/runs/49131289415).
- Owner accepted and closed Story 5.16 to `done` on 2026-12-14 (candidate-only structural scope; production acceptance remains in Story 5.7 and drift tests in Story 5.8).
