---
title: 'Optimize and reduce CI workflow duration'
type: chore
ticket: ''
created: '2026-12-12'
status: built
baseline_revision: 'de7d767b82a2029bae89a4df9c2e3be99f4ca2c8'
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran:
  - quick
review_loop_iteration: 0
context:
  - _bmad-output/project-context.md
  - references/Hexalith.AI.Tools/hexalith-llm-instructions.md
  - references/Hexalith.AI.Tools/hexalith-git-instructions.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** GitHub Actions `CI` runs average **29m 41s** (`48973766988` 27m 18s, `48970998845` 29m 43s, `48990100145` 32m 02s) because all stages run sequentially on one 4-vCPU `ubuntu-latest` runner.

**Approach:**
1. **Wave 1 (EventStore implementation):** Parallelize `scripts/ci-product-checks.py` (`offline`, `integration`) and `tools/pack-release-packages.py`; add warm `~/.nuget/packages` fallback in `scripts/validate-consumer-package-references.py`; cache `MetadataReference` in `RestApiGeneratorTestHarness.cs`; back `PayloadProtectionDaprFixture` with one lazy assembly-shared Postgres+`daprd` runtime (per-class `DaprPayloadProtectionStateStore`); drop `-m:1` and redundant full publishes in `Contracts.Tests/Packaging`.
2. **Wave 2 (upstream RFC only):** Write `_bmad-output/initiative-eventstore/rfc-builds-cicd-ci-duration-optimization.md` for `Hexalith.Builds` + `Hexalith.CiCd` (Solutions 3, 5, 4A).
3. **Branching:** Fetch `origin main` and start product edits on `perf/optimize-ci-duration` from `origin/main` (isolated from the 3 unpushed local commits on `main`).

**Success signal:** Affected unit, Python, packaging, and live-sidecar suites plus `python3 references/Hexalith.Builds/check.py` pass with zero weakened gates, faster local hook/suite runtimes, and a complete Wave 2 RFC.

## Boundaries & Constraints

**Always:**
- Preserve all test counts, minimum-test thresholds, `--fail-skips on`, `TreatWarningsAsErrors=true`, analyzers, `projectReferenceCount == 0`, real 60s PostgreSQL TTL test, and Kind cleanup check.
- Follow C# standards: one top-level type per `.cs` file, `ConfigureAwait(false)`, Allman braces, file-scoped namespaces, XML docs on public/protected/internal members.
- Edit only EventStore-owned paths (`scripts/`, `tools/`, `tests/`, `_bmad-output/initiative-eventstore/`).
- Validate commits with commitlint (`perf(ci):`, never `chore`) and run `python3 references/Hexalith.Builds/check.py` before pushing.

**Never:**
- Edit `Hexalith.CiCd`-owned files or submodules (`.github/workflows/**`, `.github/hexalith-ci.json`, `.github/dependabot.yml`, `references/**`, owned instruction blocks, `.claude/settings.json` denies).
- Add `actions/cache` to `.github/actions/**`, disable `NuGetAudit`/analyzers, skip test projects, or add `[skip ci]` / `skip-checks`.
- Share one `DaprPayloadProtectionStateStore` across parallel classes (`ProbeAsync` calls `RevokeQualification()`), or put the 6 lifecycle classes in one `ICollectionFixture` (serializes 66s → ~86s).

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| OPT-01 | Parallel `integration` hook | Local Docker + Dapr 1.19.3 | `_normalize_local_docker()` runs first; parallel image pulls + `kind` fetch; `Server.LiveSidecar.Tests` + `IntegrationTests` overlap `payload-lifecycle` → `kubernetes-crypto`; Kind cleanup verified in `finally` | Buffered lane logs flush on failure; invalid Docker env fails before any `docker pull` |
| OPT-02 | Parallel `offline` hook | Prebuilt Release outputs | `dotnet test` lane, Platform build + parallel Python `unittest` modules (every `test_ext_protection_1*.py` receives `prebuilt` env), and pack→validate→consumer lane overlap | Buffered worker output flushes on error; fails closed |
| OPT-03 | Parallel `pack-release-packages.py` | `--no-build`, 14 manifest packages | Non-tool packages pack in 4 workers; `PackAsTool` (`Admin.Cli`) runs separately without racing `obj/` | Fails closed on non-zero `dotnet pack` |
| OPT-04 | Consumer warm fallback | `~/.nuget/packages` exists vs. absent | Adds `<fallbackPackageFolders>` only when present; `999.0.0-ci-test` packages still resolve from `local-release-packages` | Fails closed if `projectReferenceCount != 0` or version missing |
| OPT-05 | Lazy shared Postgres+`daprd` | 6 `payload-lifecycle` classes vs. `Lane=KubernetesCrypto` | 1 shared Postgres+`daprd` across 6 parallel classes with per-class unqualified `Store`; 0 lifecycle containers booted on `KubernetesCrypto` | Partial-init cleanup preserved; single teardown in `AssemblyFixture.DisposeAsync()` |
| OPT-06 | Generator ref cache | 322 parallel generator tests | `static readonly ImmutableArray<MetadataReference> BaseReferences` built once | Thread-safe immutable references |
| OPT-07 | Provenance fixture | 3 missing + 27 malformed + 1 dual-RID | Dual-RID drops `-m:1`; missing cases target `-t:ValidateContainerProvenanceInputs`; bounded MSBuild reuse with shutdown on dispose | All 30 negative + 1 positive assertions unchanged |

</frozen-after-approval>

## Code Map

- `scripts/ci-product-checks.py:110-270` -- serial `offline()` (179s avg) and `integration()` (359s avg).
- `tools/tests/test_managed_product_fixtures.py:174-378` -- `ManagedStageBoundaryTests` covering `ci-product-checks.py`.
- `tools/pack-release-packages.py:40-67` -- serial 14-package `dotnet pack` loop (`PackAsTool` at L55-58).
- `scripts/validate-consumer-package-references.py:39-65,829-872` -- `write_nuget_config()` & `validate_library_package()`.
- `tools/tests/test_package_consumer_environment.py` -- consumer isolation tests.
- `tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiGeneratorTestHarness.cs:24-48,146-193` -- uncached `CreateMetadataReferences()` (29s).
- `tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/PayloadProtectionDaprFixture.cs:12-125` -- `IClassFixture` across 6 classes; back with lazy `PayloadProtectionSharedDaprRuntime.cs` + `PayloadProtectionSharedDaprAssemblyFixture.cs` (zero edits to the 6 classes; keep static `CleanupAsync` used by `LifecycleQualificationBackendTests.cs:79`).
- `tests/Hexalith.EventStore.Contracts.Tests/Packaging/{CorrectiveOciMultiRidArchiveTests.cs,CorrectiveOciProvenanceReleaseTests.cs,CorrectiveOciProvenanceFixture.cs}` -- `-m:1` dual-RID publish & 30 cold MSBuild/publish spawns (110s suite).
- `references/Hexalith.Builds/` & `references/Hexalith.CiCd/` (read-only) -- sources for Wave 2 RFC.

## Tasks & Acceptance

**Execution:**
- [x] `git` -- Fetch `origin main` and create `perf/optimize-ci-duration` from `origin/main` -- isolate PR from 3 unpushed local `main` commits.
- [x] `tools/pack-release-packages.py` -- Pack non-tool packages in `ThreadPoolExecutor(max_workers=4)` with buffered output; pack `PackAsTool` (`Admin.Cli`) outside library concurrency -- cuts 14s → ~4s.
- [x] `scripts/validate-consumer-package-references.py` & `tools/tests/test_package_consumer_environment.py` -- Add `<fallbackPackageFolders>` for warm `~/.nuget/packages` (when present) in `write_nuget_config()` keeping `--packages` & `packageSourceMapping`, plus unit test -- avoids 13× cold third-party restores.
- [x] `scripts/ci-product-checks.py` -- Parallelize `offline()` (3 overlapping tracks + split `test_ext_protection_1*.py` workers) and `integration()` (parallel pulls + `kind` fetch; overlap `Server.LiveSidecar.Tests` + `IntegrationTests` with `payload-lifecycle` → `kubernetes-crypto`) with buffered output -- hides 119s behind `Server.LiveSidecar.Tests` and cuts `offline()` ~60–80s.
- [x] `tools/tests/test_managed_product_fixtures.py` -- Update order-sensitive `ManagedStageBoundaryTests` assertions for concurrent execution and verify prebuilt env on every `test_ext_protection_1*.py` module + Docker pre-pull gate -- preserves fail-closed test coverage.
- [x] `tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiGeneratorTestHarness.cs` -- Cache `CreateMetadataReferences()` as `private static readonly ImmutableArray<MetadataReference>` -- saves ~15–20s.
- [x] `tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/{PayloadProtectionDaprFixture.cs,PayloadProtectionSharedDaprRuntime.cs,PayloadProtectionSharedDaprAssemblyFixture.cs}` -- Lazy assembly-shared Postgres+`daprd` runtime with per-class unqualified `DaprPayloadProtectionStateStore` and `[assembly: AssemblyFixture]` -- 6 containers → 1 with full parallelism and 0 overhead on `Lane=KubernetesCrypto`.
- [x] `tests/Hexalith.EventStore.Contracts.Tests/Packaging/{CorrectiveOciMultiRidArchiveTests.cs,CorrectiveOciProvenanceReleaseTests.cs,CorrectiveOciProvenanceFixture.cs}` -- Remove `-m:1` on dual-RID publish; run the 3 missing-property checks via `-t:ValidateContainerProvenanceInputs` and bounded MSBuild reuse with shutdown on dispose -- cuts `Contracts.Tests` ~25–45s.
- [x] `_bmad-output/initiative-eventstore/rfc-builds-cicd-ci-duration-optimization.md` -- Author concise Wave 2 RFC for `Hexalith.Builds` + `Hexalith.CiCd` (Solutions 3, 5, 4A) -- actionable upstream handoff to reach ~9–11m CI.

**Acceptance Criteria:**
- OPT-01: WHEN `scripts/ci-product-checks.py integration` runs, all 4 live suites execute across 2 concurrent lanes with Kind cleanup verified and zero weakened minimums.
- OPT-02: WHEN `scripts/ci-product-checks.py offline` runs, all 3 `dotnet test` runs, all Python `unittest` modules (all `test_ext_protection_1*.py` with prebuilt env), and all 14 consumer validations pass (`projectReferenceCount=0`).
- OPT-03: WHEN `RestApi.Generators.Tests` and `Contracts.Tests` run in Release package mode, all 322 and 1,816 tests pass with 0 failures.
- OPT-04: WHEN `PayloadProtection.LiveSidecar.Tests` runs `payload-lifecycle`, 1 Postgres+`daprd` serves all 6 parallel classes; WHEN `Lane=KubernetesCrypto --explicit only` runs, 0 lifecycle containers boot.
- OPT-05: WHEN `python3 references/Hexalith.Builds/check.py` runs on the committed branch, Stages 1–3 exit 0.

## Implementation Notes

- Branch `perf/optimize-ci-duration` is fast-forwarded onto `origin/main` (`cf88a1990c195201f466ed4eecbde9d2b01119c0`) with `references/Hexalith.Builds` aligned to `v6.17.4` (`75991ae36de8a7f590953b91d9b13af64b4df45b`); local `main` and all `Hexalith.CiCd`-owned files/submodules remain untouched.
- `PayloadProtectionSharedDaprRuntime` pre-creates 12 isolated `state.postgresql` v2 component slots (`statestore-0`..`statestore-11`, dedicated tables, `keyPrefix: name`, `pool_max_conns=4`) so parallel classes sharing fixed KEK keys (`PayloadProtectionCatalogLiveTests`, `PayloadProtectionDrainLiveTests`) stay isolated with zero edits to the 6 lifecycle classes.
- `CorrectiveOciMsBuildServerAssemblyFixture` owns single assembly-teardown shutdown of the provenance MSBuild server (guarded by `Interlocked`) so sibling `Contracts.Tests` `dotnet msbuild` classes never race a mid-assembly shutdown.
- Post-patch verification: `test_managed_product_fixtures.py` 25/25, `test_package_consumer_environment.py` 10/10, `test_release_package_contract.py` 5/5, `test_ext_protection_1_build_policy.py` 8/8; `Hexalith.EventStore.CI.slnx` Release build 0 warnings / 0 errors; `RestApi.Generators.Tests` 335/335 (19.8s); `Contracts.Tests` 1,815 passed / 0 failed (49.9s vs. 110s baseline); `scripts/ci-product-checks.py offline` exit 0 in 46.2s (vs. 179s baseline, 13 library + 1 tool consumers at `projectReferenceCount=0`); `PayloadProtection.LiveSidecar.Tests` 32/32 non-lifecycle with 0 containers and 63/63 `payload-lifecycle` in 1m 06.7s with 1 shared `pp-lifecycle-*` container and 0 survivors.
- Wave 2 RFC authored at [rfc-builds-cicd-ci-duration-optimization.md](rfc-builds-cicd-ci-duration-optimization.md).

## Plan Change Log

## Review Triage Log

| # | Lens | Location | Verdict | Route | Evidence |
|---|------|----------|---------|-------|----------|
| 1 | quick | `scripts/validate-consumer-package-references.py:976-989,1028-1042` | high | patch | Verified: `resolve_consumer_workers` permits `1..4`, so `EVENTSTORE_CONSUMER_VALIDATION_WORKERS=1` hits `if max_workers == 1: results.append(_validate_one(library_packages[0]))`, silently skipping 12 of 13 library packages while reporting all 13 validated. |
| 2 | quick | `scripts/validate-consumer-package-references.py:39-89,826-852` | high | patch | Verified: `<fallbackPackageFolders>` is checked outside `<packageSourceMapping>` and `assert_assets_use_packages` does not verify `Hexalith.EventStore*` packages were restored into `consumer_dir / "packages"`, allowing a cached matching version in `~/.nuget/packages` to shadow `local-release-packages`. |
| 3 | quick | `tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectiveOciProvenanceFixture.cs:102-111`, `CorrectiveOciProvenanceReleaseTests.cs:203-223` | medium | patch | Verified: `IClassFixture.DisposeAsync()` runs user-global `dotnet build-server shutdown --msbuild` while sibling `Contracts.Tests` classes invoke `dotnet msbuild` without `-nodeReuse:false`, and `ShutdownMsBuildServerAsync()` omits `CreateMsBuildServerEnvironment()`. |
| 4 | quick | `scripts/ci-product-checks.py:77-85,217-221,333-345,395-400` | medium | patch | Verified: `_wait_all_raise_first` and the `build_future`/`dapr_future` error paths drop secondary exceptions without logging, so a Kind cluster leak `ValueError` or checksum mismatch `ValueError` in another lane/task is silently lost when an earlier future fails. |
| 5 | quick | `perf/optimize-ci-duration` (`HEAD` `4c902a46d` vs `origin/main` `cf88a1990`) | high | patch | Verified: `origin/main` advanced with delivered `Hexalith.CiCd` commit `cf88a1990` updating `Hexalith.Builds` `v6.17.3` -> `v6.17.4`; `AGENTS.md` forbids basing a product branch on an older commit predating delivered CI/CD changes. |
| 6 | quick | `tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectiveOciProvenanceReleaseTests.cs:23-25,45,157,209`, `tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/PayloadProtectionDaprFixture.cs:46` | low | patch | Verified: added/modified `internal` methods lack XML documentation comments required by `hexalith-llm-instructions.md:177` and plan constraints, and `ContainerPublicationRejectsMissingProvenanceInputs` still has a stale `<summary>` citing real publish instead of provenance target validation. |
| 7 | quick | `tests/Hexalith.EventStore.RestApi.Generators.Tests/RestApiGeneratorTestHarness.cs:29` | low | patch | Verified: private field `BaseReferences` violates `.editorconfig:57-65` and `hexalith-llm-instructions.md:173` (`_camelCase` private fields); renaming to `_baseReferences` is a direct correction preserving OPT-06 semantics. |

## Design Notes

- Capture parallel worker stdout/stderr per task and flush under a `threading.Lock` on completion/failure for readable CI logs.
- `PayloadProtectionSharedDaprRuntime` uses `SemaphoreSlim(1, 1)` for lazy one-time init of `OwnedPostgresContainer` + `daprd` + `DaprClient`; `PayloadProtectionDaprFixture.InitializeAsync()` creates a fresh `new DaprPayloadProtectionStateStore(client)` per class so `RevokeQualification()` never races across classes.
- Resolve fallback NuGet folder via `os.environ.get("NUGET_PACKAGES") or str(Path.home() / ".nuget/packages")`, emitting `<fallbackPackageFolders>` only if it exists outside `consumer_dir`.

## Verification

**Commands:**
- `python3 -B -m unittest discover -s tools/tests -p "test_managed_product_fixtures.py"` -- expected: all pass.
- `python3 -B -m unittest discover -s tools/tests -p "test_package_consumer_environment.py"` -- expected: all pass.
- `python3 -B -m unittest discover -s tools/tests -p "test_release_package_contract.py"` -- expected: all pass.
- `dotnet build Hexalith.EventStore.CI.slnx --configuration Release -p:UseHexalithProjectReferences=false` -- expected: 0 warnings, 0 errors.
- `dotnet test --project tests/Hexalith.EventStore.RestApi.Generators.Tests/Hexalith.EventStore.RestApi.Generators.Tests.csproj --no-build --no-restore --configuration Release -p:UseHexalithProjectReferences=false` -- expected: 322 passed.
- `dotnet test --project tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj --no-build --no-restore --configuration Release -p:UseHexalithProjectReferences=false` -- expected: 1,814+ passed, 0 failed.
- `python3 -B scripts/ci-product-checks.py offline` -- expected: exits 0, 13 library + 1 tool consumers pass.
- `dotnet test --project tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests/Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests.csproj --no-build --no-restore --configuration Release -p:UseHexalithProjectReferences=false` -- expected: 63+ passed (when local Docker/Dapr available).
- `python3 references/Hexalith.Builds/check.py` (on committed branch) -- expected: exit 0.
