---
title: 'Fix EventStore container release discovery and provenance'
type: bugfix
ticket: ''
created: '2026-12-19'
status: built
baseline_revision: '99f471f7ea16836b917bbc5c79bf735bc39be6e4'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran:
  - quick
review_loop_iteration: 0
context:
  - Directory.Build.targets
  - src/Hexalith.EventStore/Hexalith.EventStore.csproj
  - tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectiveOciProvenanceReleaseTests.cs
  - references/Hexalith.Builds/Github/lib/release_build.py
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Standard `Hexalith.EventStore` releases (`v7.1.0`–`v7.4.0`) publish zero container images (`hexalith-release-containers:` is empty) because `Hexalith.Builds` `release_build.py` discovers containers via `<HexalithPublishContainer>true</HexalithPublishContainer>` (which no EventStore project sets) and EventStore's `ValidateContainerProvenanceInputs` target fails closed when `ContainerProvenanceSourceSha` and `ContainerProvenanceReleaseVersion` are not passed directly (standard `release_build.py` passes `SourceRevisionId`, `PackageVersion`, `ContinuousIntegrationBuild=true`, and `ContainerProvenanceCreated` instead).

**Approach:** Enable `<HexalithPublishContainer>true</HexalithPublishContainer>` and default multi-arch `<ContainerRuntimeIdentifiers>linux-musl-x64;linux-musl-arm64</ContainerRuntimeIdentifiers>` (when neither singular nor plural container RID is overridden) on the Gateway project (`src/Hexalith.EventStore/Hexalith.EventStore.csproj` → `eventstore`) only; allow `Directory.Build.targets` to derive `ContainerProvenanceSourceSha` and `ContainerProvenanceReleaseVersion` from `SourceRevisionId` and `PackageVersion` exclusively under `ContinuousIntegrationBuild=true` while preserving all fail-closed provenance validations; and prove end-to-end discovery and multi-arch OCI archive packaging against `Hexalith.Builds` `v6.22.1`.

**Decisions:**
- **Published container scope:** Gateway only (`src/Hexalith.EventStore/Hexalith.EventStore.csproj` → `eventstore`). `eventstore-admin`, `eventstore-admin-ui`, and `eventstore-operations` keep `<EnableContainer>true</EnableContainer>` without `<HexalithPublishContainer>true</HexalithPublishContainer>`.
- **Target platforms:** Multi-arch `linux/amd64` + `linux/arm64` via `linux-musl-x64;linux-musl-arm64` (matching `aspnet:11.0-alpine`, `CorrectiveOciMultiRidArchiveTests`, `Hexalith.Memories`, and pre-CiCd EventStore `v6.0.0`).

**Success signal:** `Hexalith.Builds` `release_build.py` (`discover_projects`) discovers only `src/Hexalith.EventStore/Hexalith.EventStore.csproj` (`eventstore`) with `("linux-musl-x64", "linux-musl-arm64")` from `Hexalith.EventStore.CI.slnx`, `publish_archives()` produces a dual-arch OCI archive passing `oci_archive.inspect_archive()` with all 7 provenance labels, and every existing fail-closed test in `CorrectiveOciProvenanceReleaseTests` remains green.

## Boundaries & Constraints

**Always:**
- Preserve all existing fail-closed checks in `ValidateContainerProvenanceInputs` when `ContinuousIntegrationBuild` is not `true` or when `SourceRevisionId` / `PackageVersion` / `ContainerProvenanceCreated` are missing or malformed.
- Keep `ContainerProvenanceCreated` strictly required with no MSBuild-local fallback.
- Ensure every published container satisfies `Hexalith.Builds` `oci_archive.inspect_archive()` (`org.opencontainers.image.source`, `revision`, `version`, `created`, `artifact.created`, plus `url` and `documentation`).
- Run `python3 references/Hexalith.Builds/check.py` and require success before finishing.

**Never:**
- Edit `Hexalith.CiCd`-owned files (`.github/workflows/**`, `.github/hexalith-ci.json`, `references/Hexalith.Builds`, `.gitmodules` Builds section, delivered instruction blocks).
- Modify or relax existing fail-closed assertions in `CorrectiveOciProvenanceReleaseTests`.
- Touch the unrelated dirty changes in the main checkout (`/home/administrator/projects/hexalith/eventstore`); all edits stay in the clean worktree (`/home/administrator/projects/hexalith/eventstore-fix-containers`).
- Mutate immutable releases (`v7.4.0`), tags, or Zot registry credentials from this change.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| C1 | Shared release discovery | `release_build.discover_projects()` on `Hexalith.EventStore.CI.slnx` | Discovers only `src/Hexalith.EventStore/Hexalith.EventStore.csproj` (`eventstore`) with `("linux-musl-x64", "linux-musl-arm64")` | `eventstore-admin`, `eventstore-admin-ui`, and `eventstore-operations` stay excluded |
| C2 | Standard `release_build.py` provenance validation | `ContinuousIntegrationBuild=true`, `SourceRevisionId=<40-hex>`, `PackageVersion=<semver>`, `ContainerImageTag=<semver>`, `ContainerProvenanceCreated=<utc-sec>`, no `ContainerProvenanceSourceSha`/`ReleaseVersion` | `ValidateContainerProvenanceInputs` succeeds; `ContainerProvenanceSourceSha == SourceRevisionId` and `ContainerProvenanceReleaseVersion == PackageVersion`; all 7 OCI labels populated | Fails closed if `SourceRevisionId` is not 40 lowercase hex or `PackageVersion` is invalid SemVer or differs from `ContainerImageTag` |
| C3 | Local/direct missing provenance (regression guard) | `ContinuousIntegrationBuild` unset/false; one of `ContainerProvenanceSourceSha`, `ContainerProvenanceReleaseVersion`, or `ContainerProvenanceCreated` omitted | `ValidateContainerProvenanceInputs` fails with existing exact error message | Existing 3 missing + 27 malformed fail-closed tests stay green |
| C4 | CI build missing `ContainerProvenanceCreated` | `ContinuousIntegrationBuild=true`, valid `SourceRevisionId` and `PackageVersion`, `ContainerProvenanceCreated` omitted | `ValidateContainerProvenanceInputs` fails closed | `"ContainerProvenanceCreated must be an exact UTC RFC 3339 second."` |
| C5 | End-to-end multi-arch OCI publish under `release_build.py` flags | `release_build.publish_archives()` with `release_flags` + `ContainerProvenanceCreated` + `release.targets` for `linux-musl-x64` and `linux-musl-arm64` | Dual-arch OCI archive (`linux/amd64`, `linux/arm64`) passes `oci_archive.combine_archives()` and `oci_archive.inspect_archive()` with all 7 EventStore provenance labels | Any label truncation, missing label, or platform mismatch fails verification |

</frozen-after-approval>

## Code Map

- `Directory.Build.targets` (lines 36–123) -- Central `EnableContainer == 'true'` defaults, `ContainerLabel` items, `ValidateContainerProvenanceInputs` (lines 84–107), and `RebindContainerProvenanceLabels` (lines 110–123). Add CI-only fallback for `ContainerProvenanceSourceSha` and `ContainerProvenanceReleaseVersion` at the top of the `EnableContainer == 'true'` `PropertyGroup` (above `ContainerImageTag` and URL defaults).
- `src/Hexalith.EventStore/Hexalith.EventStore.csproj` (lines 3–10) -- Gateway host (`EnableContainer=true`, `ContainerRepository=eventstore`). Add `<HexalithPublishContainer>true</HexalithPublishContainer>` and conditional `<ContainerRuntimeIdentifiers Condition="'$(ContainerRuntimeIdentifiers)' == '' and '$(ContainerRuntimeIdentifier)' == ''">linux-musl-x64;linux-musl-arm64</ContainerRuntimeIdentifiers>`.
- `src/Hexalith.EventStore.Admin.Server.Host/Hexalith.EventStore.Admin.Server.Host.csproj`, `src/Hexalith.EventStore.Admin.UI/Hexalith.EventStore.Admin.UI.csproj`, `src/Hexalith.EventStore.Operations/Hexalith.EventStore.Operations.csproj` -- Other `EnableContainer=true` projects; keep unchanged (not opted into `HexalithPublishContainer`).
- `tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectiveOciProvenanceReleaseTests.cs` (lines 28–322) -- Existing fail-closed provenance tests (`ContainerPublicationRejectsMissingProvenanceInputs`, 27 malformed cases, defaults). Do not relax; add focused tests covering `HexalithPublishContainer`, `ContainerRuntimeIdentifiers`, and standard `release_build.py` CI provenance derivation + fail-closed cases.
- `tests/Hexalith.EventStore.Contracts.Tests/Packaging/PackagingMsBuildEvaluationCache.cs` (line 14) -- Shared MSBuild evaluation cache; add `HexalithPublishContainer` and `ContainerRuntimeIdentifiers` so `ContainerDefaultsRetainTheProductReleaseContract` asserts them directly.
- `references/Hexalith.Builds/Github/lib/release_build.py` (lines 55–76, 124–192, 322–350) -- Read-only reference for exact `discover_projects()`, `release_flags()`, and `publish_archives()` contract.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.EventStore/Hexalith.EventStore.csproj` -- Add `<HexalithPublishContainer>true</HexalithPublishContainer>` and `<ContainerRuntimeIdentifiers Condition="'$(ContainerRuntimeIdentifiers)' == '' and '$(ContainerRuntimeIdentifier)' == ''">linux-musl-x64;linux-musl-arm64</ContainerRuntimeIdentifiers>` -- Enables `Hexalith.Builds` `release_build.py` multi-arch (`linux/amd64` + `linux/arm64`) Gateway container discovery while keeping single-RID overrides intact.
- [x] `Directory.Build.targets` -- Derive `ContainerProvenanceSourceSha` from `$(SourceRevisionId)` and `ContainerProvenanceReleaseVersion` from `$(PackageVersion)` at the top of `<PropertyGroup Condition="'$(EnableContainer)' == 'true'">` only when `'$(ContinuousIntegrationBuild)' == 'true'` and `'$(SourceRevisionId)' != ''` -- Aligns EventStore's provenance gate with standard `release_build.py` flags while keeping local/direct missing-input checks fail-closed.
- [x] `tests/Hexalith.EventStore.Contracts.Tests/Packaging/PackagingMsBuildEvaluationCache.cs` and `tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectiveOciProvenanceReleaseTests.cs` -- Add tests covering C1–C4 (Gateway release discovery & multi-arch RID evaluation, non-Gateway exclusion, CI provenance fallback success, and CI missing/malformed rejection) -- Prevents regression in both standard CI release publishing and fail-closed provenance validation.

**Acceptance Criteria:**
- AC-1: WHEN `references/Hexalith.Builds/Github/lib/release_build.py` runs `discover_projects()` against `Hexalith.EventStore.CI.slnx`, it shall discover only `src/Hexalith.EventStore/Hexalith.EventStore.csproj` (`eventstore`) with runtimes `("linux-musl-x64", "linux-musl-arm64")` and zero other container projects.
- AC-2: WHEN `release_build.publish_archives()` executes with exact `release_build.py` flags (`ContinuousIntegrationBuild=true`, `SourceRevisionId`, `PackageVersion`, `ContainerImageTag`, `ContainerProvenanceCreated`, and `release.targets`, without `ContainerProvenanceSourceSha` or `ContainerProvenanceReleaseVersion`), the resulting dual-arch OCI archive (`linux/amd64`, `linux/arm64`) shall pass `oci_archive.combine_archives()` and `oci_archive.inspect_archive()` with all 7 EventStore provenance labels intact.
- AC-3: WHEN `CorrectiveOciProvenanceReleaseTests` runs, all existing missing-input (3) and malformed-input (27) fail-closed tests plus the new release-discovery and CI-fallback tests shall pass.
- AC-4: WHEN `python3 references/Hexalith.Builds/check.py` runs from the worktree root, it shall exit 0.

## Implementation Notes

- Updated [Hexalith.EventStore.csproj](../../src/Hexalith.EventStore/Hexalith.EventStore.csproj), [Directory.Build.targets](../../Directory.Build.targets), [PackagingMsBuildEvaluationCache.cs](../../tests/Hexalith.EventStore.Contracts.Tests/Packaging/PackagingMsBuildEvaluationCache.cs), and [CorrectiveOciProvenanceReleaseTests.cs](../../tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectiveOciProvenanceReleaseTests.cs) in clean worktree `/home/administrator/projects/hexalith/eventstore-fix-containers`.
- Verified Release build (0 warnings, 0 errors), `CorrectiveOciProvenanceReleaseTests` (45/45 passed), and end-to-end `release_build.py` (`discover_projects` -> `['eventstore']` with `('linux-musl-x64', 'linux-musl-arm64')`; `publish_archives` + `oci_archive.inspect_archive` -> dual-arch `linux/amd64` + `linux/arm64` with all 7 OCI provenance labels verified).
- Applied 3 `quick`-review patches to [CorrectiveOciProvenanceReleaseTests.cs](../../tests/Hexalith.EventStore.Contracts.Tests/Packaging/CorrectiveOciProvenanceReleaseTests.cs) (ambient env-var isolation in child MSBuild calls, adding the 3 `samples/` container projects to `NonGatewayContainerProjectsDoNotOptIntoReleasePublication`, and adding empty-`PackageVersion` and `ContinuousIntegrationBuild=false` version-fallback guard rows). Re-ran Release build (0 warnings, 0 errors) and `CorrectiveOciProvenanceReleaseTests` (50/50 passed).
- Rebasing onto current `origin/main` (`9d128acc19454a5858eca3859ce73dff645a0707`, `Hexalith.Builds` `v6.22.2`), initializing the direct submodules declared in `.github/hexalith-ci.json`, committing with commitlint validation, and running `python3 references/Hexalith.Builds/check.py` to satisfy AC-4.

## Plan Change Log

## Review Triage Log

### Pass 1 (`quick`) — Verdicts: `high: 0`, `medium: 3`, `low: 1`, `false: 0`, `maybe-false: 0`

| Finding | Verdict | Route | Evidence |
|---------|---------|-------|----------|
| Worktree base behind `origin/main` (`9d128acc1`, `v6.22.2`) & `AC-4` (`check.py` requires clean committed tree + initialized direct submodules) | `medium` | `defer` (landing gate) | Verified: `origin/main` received delivered CiCd commit `9d128acc1` at 19:06Z after worktree creation, and `local_check.py:143-155` requires a clean committed tree and initialized `Hexalith.Tenants`/`Hexalith.Platform`/`Hexalith.FrontComposer` submodules. Cannot run before rebasing and committing; tracked for explicit pre-push landing rather than modifying the separate main checkout's `deferred-work.md`. |
| Ambient env vars (`ContinuousIntegrationBuild`, `SourceRevisionId`, `PackageVersion`, `ContainerRuntimeIdentifiers`) not cleared in child MSBuild test environments (`CorrectiveOciProvenanceReleaseTests.cs:77-80, 348-370, 480-483`) | `medium` | `patch` | Verified: `Directory.Build.targets:37-38` now reads `ContinuousIntegrationBuild`, `SourceRevisionId`, and `PackageVersion`, and `Hexalith.EventStore.csproj:11` reads `ContainerRuntimeIdentifiers`; ambient CI env vars can silently bypass fail-closed assertions in `EvaluateMissingProvenanceAsync`, `ContainerRuntimeIdentifiersYieldsToExplicitSingleRidOverride`, and `ContainerPublicationCiFallbackRejectsMissingOrMalformedInputs`. |
| `NonGatewayContainerProjectsDoNotOptIntoReleasePublication` omits the 3 `samples/` `<EnableContainer>true</EnableContainer>` projects in `Hexalith.EventStore.CI.slnx` (`CorrectiveOciProvenanceReleaseTests.cs:325-342`) | `medium` | `patch` | Verified: `samples/Hexalith.EventStore.Sample/Hexalith.EventStore.Sample.csproj:7`, `Sample.Api.csproj:6`, and `Sample.BlazorUI.csproj:8` all set `<EnableContainer>true</EnableContainer>` and are evaluated by `release_build.discover_projects()`. |
| Missing empty `PackageVersion` under CI and independent `ContinuousIntegrationBuild=false` version-fallback guard test cases (`CorrectiveOciProvenanceReleaseTests.cs:435-493`) | `low` | `patch` | Verified: all 6 rows pass non-empty `packageVersion`, and the `ContinuousIntegrationBuild=false` row leaves `explicitSourceSha` empty so validation stops at the first `<Error>` (`ContainerProvenanceSourceSha`) before testing that `ContainerProvenanceReleaseVersion` is not derived outside CI. |

## Design Notes

Placing the CI fallback at the top of `<PropertyGroup Condition="'$(EnableContainer)' == 'true'">` in `Directory.Build.targets` ensures sequential MSBuild evaluation populates `ContainerProvenanceSourceSha` and `ContainerProvenanceReleaseVersion` before `ContainerImageTag`, `ContainerProvenanceReleaseUrl`, `ContainerProvenanceDocumentationUrl`, and `<ContainerLabel>` items are evaluated:

```xml
<ContainerProvenanceSourceSha Condition="'$(ContainerProvenanceSourceSha)' == '' and '$(ContinuousIntegrationBuild)' == 'true' and '$(SourceRevisionId)' != ''">$(SourceRevisionId)</ContainerProvenanceSourceSha>
<ContainerProvenanceReleaseVersion Condition="'$(ContainerProvenanceReleaseVersion)' == '' and '$(ContinuousIntegrationBuild)' == 'true' and '$(SourceRevisionId)' != '' and '$(PackageVersion)' != ''">$(PackageVersion)</ContainerProvenanceReleaseVersion>
```

Gating both fallbacks on `'$(ContinuousIntegrationBuild)' == 'true' and '$(SourceRevisionId)' != ''` guarantees that:
- `CorrectiveOciProvenanceReleaseTests.EvaluateMissingProvenanceAsync` (which omits `ContinuousIntegrationBuild` and `SourceRevisionId`, even though it passes `-p:Version=...`) continues to fail closed on all 3 missing properties.
- Standard `Hexalith.Builds` `release_build.py` (which always passes `ContinuousIntegrationBuild=true`, `SourceRevisionId=<sha>`, `PackageVersion=<ver>`, `ContainerImageTag=<ver>`, and `ContainerProvenanceCreated=<utc-second>`) satisfies `ValidateContainerProvenanceInputs` and produces identical labels across `Directory.Build.targets` and `release.targets`.
- `ContainerProvenanceCreated` keeps zero default, preserving the single-publisher-clock invariant.

## Verification

**Commands:**
- `dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj -c Release -p:UseHexalithProjectReferences=false` -- expected: 0 warnings, 0 errors.
- Run `CorrectiveOciProvenanceReleaseTests` via the built xUnit v3 test assembly (`-class Hexalith.EventStore.Contracts.Tests.Packaging.CorrectiveOciProvenanceReleaseTests`) -- expected: all tests pass (including all 3 missing + 27 malformed fail-closed cases and new CI-fallback tests).
- Run a Python verification one-liner invoking `references/Hexalith.Builds/Github/lib/release_build.py` (`discover_projects`, `release_flags`, `publish_archives`) + `oci_archive.inspect_archive` against the worktree -- expected: discovers only `src/Hexalith.EventStore/Hexalith.EventStore.csproj` (`eventstore`) with `("linux-musl-x64", "linux-musl-arm64")` and produces a verified dual-arch OCI archive.
- `python3 references/Hexalith.Builds/check.py` (from worktree root) -- expected: exits 0.
