# RFC: Shared CI Pipeline Duration Optimization (Wave 2 — `Hexalith.Builds` + `Hexalith.CiCd`)

- **Status:** Proposed (upstream handoff from `Hexalith.EventStore` Wave 1)
- **Target Repositories:** `Hexalith/Hexalith.Builds`, `Hexalith/Hexalith.CiCd`
- **Originating Module:** `Hexalith/Hexalith.EventStore` (`perf/optimize-ci-duration`)
- **Date:** 2026-12-12

## 1. Problem Statement

`Hexalith.EventStore` GitHub Actions `CI` runs average **29m 41s** (`48973766988`: 27m 18s, `48970998845`: 29m 43s, `48990100145`: 32m 02s) because `Hexalith.Builds/.github/workflows/ci.yml` executes every stage serially inside one 4-vCPU `ubuntu-latest` job (`jobs.ci`):

```text
Guard -> Prepare -> Build -> Stage 3 Unit Tests (serial per project)
  -> Stage 4 Environment Setup (Dapr + Aspire + Playwright, cold & serial)
  -> after-unit-tests hook (offline)
  -> Stage 4 Integration Tests
  -> after-integration-tests hook (live-sidecar + payload-lifecycle + k8s-crypto)
```

**Wave 1** (implemented inside EventStore-owned `scripts/`, `tools/`, and `tests/`) removes module-internal serialization:
- Parallelizes `scripts/ci-product-checks.py` (`offline` 3 tracks + split `test_ext_protection_1*.py`; `integration` parallel image pulls + `kind` fetch + 2 concurrent live lanes) and `tools/pack-release-packages.py` (4 non-tool workers, `PackAsTool` isolated).
- Adds warm `~/.nuget/packages` `<fallbackPackageFolders>` in `scripts/validate-consumer-package-references.py` while keeping `--packages` and `<packageSourceMapping>`.
- Caches Roslyn `MetadataReference` instances in `RestApiGeneratorTestHarness`, shares one lazy assembly-scoped PostgreSQL + `daprd` runtime across the 6 parallel `PayloadProtectionDaprFixture` classes (with isolated per-class component slots and 0 boot cost on `Lane=KubernetesCrypto`), and eliminates `-m:1` and redundant full publishes in `Contracts.Tests/Packaging`.

Even after Wave 1, the shared `Hexalith.Builds` / `Hexalith.CiCd` single-job serialization caps EventStore CI at roughly **17–20 minutes**. Reaching **~9–11 minutes** without weakening any security, audit, or test gate requires three coordinated upstream changes in `Hexalith.Builds` and `Hexalith.CiCd`.

---

## 2. Proposed Upstream Solutions

### Solution 3: Bounded Parallel Unit Test Execution (`Hexalith.Builds`)

- **Current bottleneck:** `Github/lib/ci_pipeline.py` (`execute_test_projects`, L541) iterates `for project in sorted(projects):` serially. EventStore executes 20+ unit test projects in Stage 3; many are short or single-core-bound while tail suites (`Contracts.Tests`, `Server.Tests`) dominate wall time on a 4-vCPU runner.
- **Proposed change:**
  1. Execute independent test projects in `execute_test_projects` via a bounded `ThreadPoolExecutor` (default `max_workers = min(2, cpu_count)` or configurable `tests.maxParallelProjects` up to `4` in `hexalith.ci.v1`).
  2. Capture per-project stdout/stderr and flush atomically under a lock on project completion/failure so CI logs remain readable without interleaving.
  3. Synchronize `ci_reports.ReportSession.record(...)` across worker threads (each `(project, framework)` already owns an isolated `directory_for(project, framework)`).
  4. Schedule longest-running or multi-TFM projects first (or deterministic alphabetical queue) while strictly preserving complete-project failure semantics: finish all running projects, record all diagnostics, and fail closed if any project fails or violates `--minimum-expected-tests` / `--fail-skips on`.
- **Estimated savings:** **~2–4m** in Stage 3 (also speeds up local `python3 references/Hexalith.Builds/check.py` runs).

### Solution 5: Centralized Caching & Parallel Environment Setup (`Hexalith.Builds`)

- **Current bottleneck:**
  - `Github/lib/guard_actions.py:63` intentionally forbids `actions/cache` inside module-local `.github/actions/**` hooks, so only `Hexalith.Builds` can own vetted caching.
  - Every CI run cold-restores NuGet packages (including `.NET 11` SDK + ASP.NET + Aspire + Dapr + Roslyn + Testcontainers graphs), cold-downloads Playwright Chromium (`browsers: true`), cold-installs Aspire CLI (`aspire: true`), and runs `dapr init` sequentially (`dapr: true`).
  - `after-unit-tests` (`offline`) currently executes *after* `Stage 4 environment setup` (`ci.yml:143-164`), waiting on Dapr/Aspire/Playwright downloads that `offline` never uses.
- **Proposed change:**
  1. **Centralized NuGet package cache** in `Hexalith.Builds/.github/workflows/ci.yml` (pinned `actions/cache@<40-hex-SHA>` or `actions/setup-dotnet` cache path `~/.nuget/packages`) keyed on OS + SDK + `references/Hexalith.Builds/Props/Directory.Packages.props` + `Directory.Build.props` + `global.json`. Use restore-key fallback on PRs without weakening `NuGetAudit` (`--force-evaluate` still evaluates every vulnerability advisory against the restored graph).
  2. **Centralized Playwright browser cache** (`~/.cache/ms-playwright`, keyed by OS + resolved Playwright package version in `Directory.Packages.props`) inside `Github/ci-environment/action.yml`, falling back to `playwright.ps1 install` on cache miss.
  3. **Parallel Stage 4 tool setup** in `Github/lib/ci_environment.py`: run independent prerequisite installations (`setup_aspire`, `setup_dapr`, Playwright browser download) concurrently with buffered output and fail-closed error aggregation, while preserving `HEXALITH_DAPR_INITIALIZATION_RECEIPT` and `protect_hosted_dapr_ports`.
  4. **Reorder `after-unit-tests` ahead of `Stage 4 environment setup`** (when the hook does not declare Stage 4 runtime dependencies), or overlap them when running on separate jobs (Solution 4A).
- **Estimated savings:** **~3–5m** per warm CI run.

### Solution 4A: Multi-Job Fan-Out After Shared Release Build (`Hexalith.Builds` + `Hexalith.CiCd`)

- **Current bottleneck:** `Hexalith.Builds/.github/workflows/ci.yml` runs Stage 3 unit tests, `after-unit-tests`, Stage 4 environment setup, Stage 4 integration tests, and `after-integration-tests` sequentially in one `jobs.ci` runner. Even after Wave 1, EventStore's unit + offline phases (~6–7m) run strictly before integration environment setup + live sidecar phases (~6–7m).
- **Proposed change:**
  1. Split `Hexalith.Builds/.github/workflows/ci.yml` into a two-phase DAG (gated behind an opt-in `hexalith.ci.v1` schema flag such as `"parallelStages": true` for progressive rollout):
     - **`build` job:** Checkout -> Stage 1 Guard -> Validate & Prepare -> Setup SDK -> Stage 2 Restore & Release Build -> package & upload a SHA-256-verified build-outputs handoff artifact (built `bin/`/`obj/` or `artifacts/` + `CI_STAGE_STATE` + receipt digest, aligned with the existing `prepared-native-build-sha256` integrity contract).
     - **`unit` job (`needs: build`):** Download & verify build artifact digest -> Stage 3 Unit Tests (Solution 3) -> `after-unit-tests` hook.
     - **`integration` job (`needs: build`):** Download & verify build artifact digest -> Stage 4 Environment Setup (Solution 5) -> Stage 4 Integration Tests -> `after-integration-tests` hook.
     - **`ci` aggregator job (`needs: [build, unit, integration]`, `if: always()`):** Preserves a single stable required check name for repository rulesets/branch protection and re-exports workflow outputs (`source-sha`, `solution`, etc.) for downstream `restore`, `release`, and Windows legacy jobs.
  2. Update `Hexalith.CiCd/templates/.github/workflows/ci.yml.j2` and schema validation (`Github/lib/ci_config.py`) to expose the opt-in toggle cleanly without changing module-owned custom action interfaces (`.github/actions/after-unit-tests`, `.github/actions/after-integration-tests`).
  3. Ensure `restore` (`needs: [build, unit, integration]` or `needs: ci`) still runs strictly on `push` to `main` when `drift == 'true'`.
- **Security & integrity invariants:**
  - Every fan-out job verifies the exact `github.sha` and build artifact SHA-256 receipt before executing tests.
  - No `actions/cache` is permitted in module `.github/actions/**`; cache keys are owned exclusively by `Hexalith.Builds`.
  - All existing gates remain mandatory: Stage 1 Guard, `TreatWarningsAsErrors=true`, analyzers, `NuGetAudit`, `--fail-skips on`, `--minimum-expected-tests`, Kind cleanup verification, and single-source Release package mode (`UseHexalithProjectReferences=false`).
- **Estimated savings:** **~5–7m** wall-clock overlap between unit/offline and integration/live lanes.

---

## 3. Projected Duration Budget (`Hexalith.EventStore`)

| Stage / Phase | Pre-Wave 1 Baseline | After Wave 1 (EventStore) | After Wave 2 (Builds + CiCd) |
|---------------|--------------------:|--------------------------:|-----------------------------:|
| Guard + Prepare + SDK + Build | ~4m 30s | ~4m 30s | ~2m 30s – 3m 00s (Solution 5 NuGet cache) |
| Stage 3 Unit Tests | ~6m 00s | ~4m 30s | ~2m 30s – 3m 00s (Solution 3, in `unit` job) |
| `after-unit-tests` (`offline`) | ~3m 00s | ~1m 40s | ~1m 20s (in `unit` job, overlaps `integration`) |
| Stage 4 Env Setup (Dapr/Aspire/Playwright) | ~3m 00s | ~3m 00s | ~1m 00s – 1m 30s (Solution 5 caches + parallel) |
| `after-integration-tests` (`integration`) | ~6m 00s | ~4m 00s | ~4m 00s (in `integration` job, overlaps `unit`) |
| Artifact/checkout/upload overhead | ~7m 11s (incl. variance/cold pulls) | ~1m 00s | ~1m 30s (fan-out download + verify) |
| **Total Wall-Clock `CI`** | **~29m 41s** | **~17m – 20m** | **~9m – 11m** |

---

## 4. Upstream Implementation & Rollout Sequence

1. **`Hexalith.Builds` PR 1 (Solution 3 + Solution 5):**
   - Add bounded parallel project execution and thread-safe report recording in `Github/lib/ci_pipeline.py`.
   - Add centralized NuGet + Playwright caching and parallel Stage 4 tool setup in `.github/workflows/ci.yml`, `Github/ci-environment/action.yml`, and `Github/lib/ci_environment.py`.
   - Validate with `Hexalith.Builds` self-tests (`Github/lib/tests/`) and local `check.py` parity tests.
2. **`Hexalith.Builds` PR 2 (Solution 4A):**
   - Implement opt-in `parallelStages` fan-out (`build` -> `unit` + `integration` -> aggregator) with SHA-256 handoff verification and artifact size/retention bounds.
   - Cut a new `Hexalith.Builds` release tag.
3. **`Hexalith.CiCd` PR 3:**
   - Update `templates/.github/workflows/ci.yml.j2`, schema validation, and rendered module manifests for pilot rollout on `Hexalith.EventStore` first, verifying required status check names before enabling across other modules.
4. **Verification Gate:**
   - Compare 3 consecutive `Hexalith.EventStore` `CI` runs against the 29m 41s baseline; confirm zero skipped tests, identical minimum-test counts, intact `NuGetAudit` and Guard checks, and total wall-clock duration within **9–11m**.
