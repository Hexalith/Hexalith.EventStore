---
title: 'Fix Main CI Server.Tests Regressions and Close Story 2.18'
type: 'bugfix'
created: '2026-11-29'
status: 'done'
baseline_commit: '0eaa531adf6b0442644287c1268c643706d80b54'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/planning-artifacts/sprint-change-proposal-2026-11-29.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** `main` CI (`ci / build-and-test`, runs `46241850106` on `b5e4215fc` and `46249040338` on `0eaa531ad`) fails deterministically on two `Hexalith.EventStore.Server.Tests` cases introduced by routing optimization commit `e305c56d2`, blocking Story 2.18 closure and issue `#410` retirement after the approved 2026-11-29 Phase 4 governance simplification.

**Approach:** Fix both failing `Hexalith.EventStore.Server.Tests` tests without weakening security or routing invariants, verify locally and in GitHub Actions `main` CI (`CI` + `Integration Tests`), and once green close issue `#410` as superseded and mark Story 2.18 `done` in its spec and `sprint-status.yaml`.

## Boundaries & Constraints

**Always:**
- Replace the static `"secret-token"` literal in `Sm4RouteCatalogOptimizationTests.cs:1353` with a runtime-generated ephemeral token (`Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32))`), matching `DevelopmentActorStateOwnerBindingTests.cs:30`.
- Keep `SecretsProtectionTests` and all production `src/` routing/security behavior completely untouched.
- Update `TerminalRefusalOrdinaryHttpTests.ScopedServicesAreIsolatedAcrossConcurrentRequestsAndDisposedByTheirRequestScopes` to assert the exact post-`e305c56d2` lease layout: 3 total active leases (1 shared active-generation outbound `POST /process` fence on the sender host with `SharedAdmissionSealed == false`, plus 2 independent per-request inbound fences on the `"sample"` receiver host with `SharedAdmissionSealed is null`).
- Record exact verification commands, pass/fail counts, commit SHA, and green CI + Integration Tests run URLs in Story 2.18's `Verification` section before marking Story 2.18 `done` in its spec and `sprint-status.yaml` and closing `#410` as superseded by `sprint-change-proposal-2026-11-29.md`.
- Preserve uncommitted `references/Hexalith.CiCd` submodule state and keep `.github/workflows/` untouched.

**Never:**
- Relax or add exemptions to `SecretsProtectionTests`.
- Disable active-generation fence sharing in `RouteCatalogInvocationHandler` or modify `src/` production code.
- Close `#410` or mark Story 2.18 `done` unless the pushed commit passes both `CI` and `Integration Tests` in GitHub Actions.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|---|---|---|---|
| Tracked secret scan | `SecretsProtectionTests.TrackedReusableContent_DoesNotContainUsableSecrets` after replacing `Sm4RouteCatalogOptimizationTests.cs:1353` | `violations.Length == 0` while `Sm4RouteCatalogOptimizationTests` still exercises `DevelopmentActorStateOwners` with a non-empty runtime token | Fail if any tracked file still contains static secret literals |
| Concurrent ordinary terminal refusals | 2 concurrent `SendThroughSdkAsync` `POST /process` calls paused in scoped terminal refusal callbacks | `leases.Count == 3`: 1 shared sender fence (`HostId == Hosts[0].HostId`, `SharedAdmissionSealed == false`) + 2 independent receiver fences (`HostId == sampleHost.HostId`, `SharedAdmissionSealed is null`); both requests drain cleanly to 0 leases | Fail if sender/receiver lease counts or isolation break |
| Story 2.18 closure gate | Post-fix `main` commit passes GitHub Actions `CI` and `Integration Tests` | Close `#410` as superseded; set Story 2.18 spec `status: 'done'` with Verification run URLs and `sprint-status.yaml` row to `done` | If CI fails, keep `#410` open and Story 2.18 at `in-review`/`review` |

</frozen-after-approval>

## Code Map

- `tests/Hexalith.EventStore.Server.Tests/Routing/Sm4RouteCatalogOptimizationTests.cs:1353` -- Replace `"secret-token"` with runtime `Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32))` (reusing `System.Security.Cryptography.RandomNumberGenerator`).
- `tests/Hexalith.EventStore.Server.Tests/Routing/TerminalRefusalOrdinaryHttpTests.cs:151` -- Update `State.Leases.Count.ShouldBe(4)` to assert 3 active leases: 1 shared sender fence (`Hosts[0].HostId`, `SharedAdmissionSealed == false`) and 2 independent receiver fences (`sample` host, `SharedAdmissionSealed is null`).
- `src/Hexalith.EventStore.ServiceDefaults/Routing/RouteCatalogInvocationHandler.cs:199-203` & `RouteCatalogDispatchFence.cs:9-15` -- Reference only (do not modify): confirms outbound `POST /process` acquires a shared active-generation fence (`SharedAdmissionSealed == false`) while inbound receiver acquires independent fences (`SharedAdmissionSealed is null`).
- `tests/Hexalith.EventStore.Server.Tests/Security/SecretsProtectionTests.cs:29-40` -- Reference only (do not modify): scans all Git-tracked files for static secret literals.
- `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md` -- After green GitHub Actions CI + Integration Tests on the fix commit, append the green CI verification note and update frontmatter `status: 'done'`.
- `_bmad-output/implementation-artifacts/sprint-status.yaml:111` -- After green GitHub Actions CI + Integration Tests, update `2-18-bind-conditional-queries-to-the-returned-representation: done` with supersession note referencing `sprint-change-proposal-2026-11-29.md`.

## Tasks & Acceptance

**Execution:**
- [x] `tests/Hexalith.EventStore.Server.Tests/Routing/Sm4RouteCatalogOptimizationTests.cs` -- Replace `"secret-token"` at L1353 with a runtime-generated hex token via `RandomNumberGenerator.GetBytes(32)` -- satisfies `SecretsProtectionTests` without altering test semantics.
- [x] `tests/Hexalith.EventStore.Server.Tests/Routing/TerminalRefusalOrdinaryHttpTests.cs` -- Update L151 to assert 3 active leases (1 shared sender fence + 2 independent receiver fences) -- aligns assertion with `e305c56d2` active-generation fence sharing while proving request isolation.
- [x] Local verification (no push / no remote ops during implementation) -- build `Hexalith.EventStore.slnx -c Release -warnaserror`, run targeted `Server.Tests` (`SecretsProtectionTests`, `Sm4RouteCatalogOptimizationTests`, `TerminalRefusalOrdinaryHttpTests`), and run `scripts/check-committed-files.sh`.
- [x] Post-review remote step (parent coordinator only, after Step 4 review) -- validate commitlint, commit & push to `main`, watch GitHub Actions `CI` and `Integration Tests`, and once both are green close `#410` as superseded and mark Story 2.18 `done` in `_bmad-output/implementation-artifacts/spec-2-18-bind-conditional-queries-to-the-returned-representation.md` and `_bmad-output/implementation-artifacts/sprint-status.yaml`. Completed 2026-12-01 through [PR #412](https://github.com/Hexalith/Hexalith.EventStore/pull/412) instead of a direct push: the follow-up fix passed `CI` and `Integration Tests` on `21c2453791c309aad5898bdff18d6e7055610d3d` (recorded in Story 2.18's Verification), and the PR merges only after its required checks pass.

**Acceptance Criteria:**
- Given the two test edits, when `dotnet build Hexalith.EventStore.slnx -c Release -warnaserror`, `SecretsProtectionTests`, `Sm4RouteCatalogOptimizationTests`, `TerminalRefusalOrdinaryHttpTests`, and `scripts/check-committed-files.sh` run, then all pass with 0 failures and 0 warnings.
- Given the commit pushed to `main` (validated by commitlint), when GitHub Actions `CI` and `Integration Tests` complete green, then issue `#410` is closed as superseded and Story 2.18 is marked `done` in both its spec and `sprint-status.yaml` with exact run URLs recorded.
- Given `git status`, `.github/workflows/` is untouched and `references/Hexalith.CiCd` retains its pre-existing submodule state.

## Implementation Notes

- Replaced the static `ApiToken` literal in `tests/Hexalith.EventStore.Server.Tests/Routing/Sm4RouteCatalogOptimizationTests.cs` (L1353) with `Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32))`, reusing the existing `System.Security.Cryptography` import.
- Updated `tests/Hexalith.EventStore.Server.Tests/Routing/TerminalRefusalOrdinaryHttpTests.cs` (`ScopedServicesAreIsolatedAcrossConcurrentRequestsAndDisposedByTheirRequestScopes`, L151-159) to assert 3 active leases: 1 shared sender fence (`HostId == fixture.Catalog.Hosts[0].HostId`, `SharedAdmissionSealed == false`) plus 2 independent receiver fences (`HostId == sampleHost.HostId`, distinct `LeaseId`s, `SharedAdmissionSealed == null`). Used `== null` inside `ShouldAllBe` because Shouldly's expression-tree overload rejects `is null` (`CS8122`).
- Left `src/`, `SecretsProtectionTests.cs`, `.github/workflows/`, and `references/Hexalith.CiCd` completely untouched.
- Post-review patch (BH-2, BH-3) split `TerminalRefusalOrdinaryHttpTests.ScopedServicesAreIsolatedAcrossConcurrentRequestsAndDisposedByTheirRequestScopes` into two per-request release gates (`releaseFirst`/`releaseSecond`) correlated via `Command.CorrelationId`, proving the shared sender fence (`senderLease.LeaseId`, `SharedAdmissionSealed == false`) survives completing the first request while the second stays paused (`leases.Count == 2`, first scoped service disposed, second still active), and asserting 3 distinct non-empty `LeaseId`s bound to `fixture.Activation.RootDigest` and `Epoch == 1`.

## Spec Change Log

## Review Triage Log

| ID | Layer | Location | Verdict | Route | Evidence |
|---|---|---|---|---|---|
| BH-1 | blind-hunter | `_bmad-output/implementation-artifacts/spec-fix-main-ci-server-tests-and-close-story-2-18.md` | medium | patch | Verified: `SecretsProtectionTests` (`git ls-files`) and `check-committed-files.sh` without `--staged` skip untracked files; re-run both after staging before commit/push. |
| BH-2 | blind-hunter | `tests/Hexalith.EventStore.Server.Tests/Routing/TerminalRefusalOrdinaryHttpTests.cs:144-164` | medium | patch | Verified: a single shared `release` gate cannot distinguish 2 enrolled sender references from 1 or prove the shared sender fence survives completing the first request while the second remains paused; split into two per-request release gates and assert `leases.Count == 2` retaining `senderLease.LeaseId`, 1 remaining receiver lease, and 1 disposed scoped service after releasing the first request. |
| BH-3 | blind-hunter | `tests/Hexalith.EventStore.Server.Tests/Routing/TerminalRefusalOrdinaryHttpTests.cs:151-159` | low | patch | Verified: trivial tightening to assert 3 distinct non-empty `LeaseId`s across all active leases and that all active fences bind to `fixture.Activation.RootDigest` and `Epoch == 1` (keeping sender host aligned with `SendThroughSdkAsync`'s `Authorities[0]`). |
| BH-4 | blind-hunter | `tests/Hexalith.EventStore.Server.Tests/Routing/TerminalRefusalHttpTests.cs` | low | patch | Verified: local run covered 349 tests across 3 classes; include `TerminalRefusalHttpTests` and `RouteCatalogActiveGenerationLeaseTests` during post-patch verification. |
| BH-5 | blind-hunter | `_bmad-output/implementation-artifacts/spec-fix-main-ci-server-tests-and-close-story-2-18.md:19-65` | low | reject | Fix edits this build's spec (rejected per review rules); owner explicitly approved this spec and can choose PR vs direct push at Step 5 presentation. |
| BH-6 | blind-hunter | `_bmad-output/implementation-artifacts/spec-fix-main-ci-server-tests-and-close-story-2-18.md:27,51-60` | low | reject | Fix edits this build's spec (rejected per review rules); coordinator will include the `sprint-change-proposal-2026-11-29.md` supersession note in Story 2.18's `Spec Change Log` when closing Story 2.18. |
| BH-7 | blind-hunter | `_bmad-output/implementation-artifacts/spec-fix-main-ci-server-tests-and-close-story-2-18.md:24` | low | reject | Fix edits this build's spec (rejected per review rules); cross-project path is already clear from `Code Map` / `DevelopmentActorStateOwnerBindingTests.cs`. |

## Verification

**Commands:**
- `dotnet build Hexalith.EventStore.slnx -c Release -warnaserror` -- passed (exit 0, `0 Warning(s)`, `0 Error(s)`, `21.67s`)
- `dotnet tests/Hexalith.EventStore.Server.Tests/bin/Release/net11.0/Hexalith.EventStore.Server.Tests.dll -class '*SecretsProtectionTests' -class '*Sm4RouteCatalogOptimizationTests' -class '*TerminalRefusalOrdinaryHttpTests' -class '*TerminalRefusalHttpTests' -class '*RouteCatalogActiveGenerationLeaseTests'` -- passed post-patch (exit 0, `Total: 474, Errors: 0, Failed: 0, Skipped: 0, Not Run: 0, Time: 82.767s`)
- `bash scripts/check-committed-files.sh` -- passed (exit 0, `check-committed-files: tracked files pass (10915 checked).`)
- `gh run watch` on pushed commit's `CI` and `Integration Tests` workflows -- pending post-review parent coordinator step
