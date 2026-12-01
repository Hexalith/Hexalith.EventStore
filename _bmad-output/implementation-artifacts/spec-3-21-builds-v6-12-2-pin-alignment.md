---
title: 'Story 3.21 EventStore Hexalith.Builds v6.12.2 Pin Alignment (C1)'
type: 'chore'
created: '2026-12-01'
status: 'draft'
route: 'dispatch'
story_key: '3-21-production-dapr-runtime-pin-and-durable-broker-qualification'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-3-context.md'
  - '{project-root}/_bmad-output/planning-artifacts/sprint-change-proposal-2026-12-01-story-3-21-kafka-phase-a-admission.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** EventStore `.config/dotnet-tools.json` pins `Hexalith.Builds.Module.Cli` `6.8.5`, `references/Hexalith.Builds` points to untagged `6d560cb3`, and `v6.12.2`'s authenticated `hexalith-package-publication.v1.json` sits ephemerally in `/tmp` without an offline-verified `6.12.2` CLI archive.

**Approach:** Execute approved Story 3.21 `C1` alignment in EventStore: commit `v6.12.2`'s `hexalith-package-publication.v1.json` at `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json`, align `.config/dotnet-tools.json` (`6.8.5` → `6.12.2`) and `references/Hexalith.Builds` (`6d560cb3` → tagged `v6.12.2` / `9ebef3185051adc0dc0c0393e9c33998f048d712`), perform a one-time hash-verified fetch of `Hexalith.Builds.Module.Cli` `6.12.2` `.nupkg` from `api.nuget.org` into local cache/offline feed to prove CLI/catalog parity and isolated offline Release `dotnet restore`, and record exact verification evidence in Story 3.21.

## Boundaries & Constraints

**Always:** Retain `hexalith-package-publication.v1.json` at `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json` (Decision 1A). Fetch `hexalith.builds.module.cli.6.12.2.nupkg` once from `api.nuget.org` and verify its `archiveSha256` before extracting or restoring, then run all restore/catalog checks strictly offline against local cache/flat feed (Decision 2A). Keep all six `deploy/dapr/qualification/runtime-lock*.json` files, `platform-candidate-02.json`, and existing `public-identities/*` archives byte-identical. Confirm identical Git tree (`ff6e7b1b14bd52563be1cb30fff99c88585fd9c8`) when checking out `v6.12.2`, with zero nested submodule updates. Pass `scripts/check-committed-files.sh` (no `evidence/`, <= 1 MiB). Verify 6/6 `Dapr.*` `1.19.1` SHA-256 and `PackageArchiveReader.GetContentHash` SHA-512 across all Release `project.assets.json` files. Keep Story 3.21 `in-progress`, Candidate-02 `20/24` FAIL, RabbitMQ DW-28 deferral, and production eligibility `FAIL` unchanged.

**Never:** Edit `references/Hexalith.Platform`, `references/Hexalith.CiCd`, or any other submodule; run Docker, Kubernetes, or hosted CI dispatch; touch sealed `.github/workflows/{ci,integration}.yml`, `Directory.Packages.props`, or unrelated `.config/dotnet-tools.json` tools; commit `.nupkg` binaries or `evidence/`; or weaken NuGet audits/tests.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Publication retention | `/tmp/hexalith-package-publication.v1.json` (50,575 B) | Committed at `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json`; SHA-256 `d007b6dd…`, `version: "6.12.2"`, `sha: "9ebef318…"` | FAIL on missing file, hash drift, or `check-committed-files.sh` violation |
| Pin alignment | `.config/dotnet-tools.json` + `references/Hexalith.Builds` | CLI `6.12.2` + gitlink `9ebef318…` (tree `ff6e7b1b…`); other tools unchanged | FAIL on pin/gitlink mismatch, dirty submodule, or tree drift |
| CLI & catalog proof | Verified `Hexalith.Builds.Module.Cli` `6.12.2` `.nupkg` vs `v6.12.2` source | `archiveSha256` (`2e02e6b4…`), `Tooling.dll` (`4416c061…`), `--version` (`6.12.2+9ebef318…`), and embedded catalog match source (`1.19.2`/`1.19.1`/`1.19.1`) | FAIL before restore on any archive, DLL, version, or catalog mismatch |
| Offline Release restore | Empty `NUGET_PACKAGES` + flat local feed + `Hexalith.EventStore.slnx` | Clean Release restore; 6/6 `Dapr.*` `1.19.1` SHA-256 and SHA-512 match baseline | FAIL if any project fails or any `Dapr.*` hash diverges |
| Tamper guard | Pin-alignment verifier tests on valid vs mutated inputs | Valid repo state passes; mutated version, commit SHA, or digest fails closed | Non-zero exit naming exact mismatched field |

</frozen-after-approval>

## Code Map

- `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json` (new) — retained copy of `/tmp/hexalith-package-publication.v1.json` (SHA-256 `d007b6dd2cdfa6885ab45642bb1eb9cb8252cd1f374604b04d1c841ef5d27dac`, run `46589344222`, artifact `15459042264`, `archiveSha256` `2e02e6b483701c9f4ad31d721f81b10ef4f763d207a0b3351f6cc85e7eed13c9`, `Tooling.dll` `4416c0612a1026850391821b440e14561c371720858663cda66b06ddc7533397`).
- `.config/dotnet-tools.json` (L19–22) — bump `hexalith.builds.module.cli` `6.8.5` → `6.12.2`; preserve other two tools.
- `references/Hexalith.Builds` — gitlink `6d560cb3726c95ce3d2a574cb2bf692d8dda6223` → `9ebef3185051adc0dc0c0393e9c33998f048d712` (`v6.12.2`, tree `ff6e7b1b14bd52563be1cb30fff99c88585fd9c8`); provides `Tools/write-platform-version-catalog.ps1` and `Props/dapr-toolchain-sha256.json`.
- `scripts/check-committed-files.sh`, `scripts/check-doc-versions.sh`, `tests/Hexalith.EventStore.Contracts.Tests/Packaging/PackageOwnershipGovernanceTests.cs` — existing guards; run unchanged.
- `tools/tests/test_builds_pin_alignment.py` (new) — offline alignment + tamper regression tests.
- `_bmad-output/implementation-artifacts/spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md` — append `C1` verification record; keep `in-progress`.
- Immutable: all six `runtime-lock*.json`, `platform-candidate-02.json`, existing `public-identities/*`, `.github/workflows/{ci,integration}.yml`, `Directory.Packages.props`.

## Tasks & Acceptance

**Execution:**
- [ ] `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json` -- copy `/tmp/hexalith-package-publication.v1.json` and verify exact SHA-256, `version: "6.12.2"`, and `sha: "9ebef318…"` -- durably retains authenticated Builds `v6.12.2` provenance.
- [ ] `.config/dotnet-tools.json` & `references/Hexalith.Builds` -- set `hexalith.builds.module.cli` to `6.12.2` and checkout `v6.12.2` (`9ebef318…`), confirming tree `ff6e7b1b…` -- resolves EventStore manifest/gitlink drift.
- [ ] Local NuGet cache (`~/.nuget/packages/hexalith.builds.module.cli/6.12.2/`) & temp offline feed -- download `hexalith.builds.module.cli.6.12.2.nupkg` once from `api.nuget.org`, assert exact `archiveSha256` and `Tooling.dll` SHA-256 before restore, populate local cache, run isolated offline `dotnet tool restore` (`hexalith-module --version` = `6.12.2+9ebef318…`), and compare embedded `platform-version-catalog.json` against `v6.12.2` `Tools/write-platform-version-catalog.ps1` (`1.19.2`/`1.19.1`/`1.19.1`) -- proves CLI/source parity.
- [ ] Isolated offline Release restore -- run clean `dotnet restore Hexalith.EventStore.slnx --no-http-cache -p:Configuration=Release -m:1` against empty `NUGET_PACKAGES` + flat local feed and audit 6/6 `Dapr.*` `1.19.1` SHA-256 and `PackageArchiveReader.GetContentHash` SHA-512 across all `project.assets.json` files -- proves zero SDK drift.
- [ ] `tools/tests/test_builds_pin_alignment.py` -- add positive and tamper tests covering `.config/dotnet-tools.json`, `references/Hexalith.Builds`, `Props/dapr-toolchain-sha256.json`, and the retained `v6.12.2` publication manifest -- enforces fail-closed alignment.
- [ ] `_bmad-output/implementation-artifacts/spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md` -- record exact `C1` hashes, commands, and pass counts while keeping Story 3.21 `in-progress` -- preserves truthful handoff.

**Acceptance Criteria:**
- Given aligned EventStore pins (`6.12.2` / `v6.12.2`) and the retained `v6.12.2` publication manifest, when `check-committed-files.sh`, `check-doc-versions.sh`, `PackageOwnershipGovernanceTests`, and the Python qualification + pin-alignment suites run, then all pass and all six `runtime-lock*.json` files remain byte-identical.
- Given isolated offline `dotnet tool restore` and Release `dotnet restore Hexalith.EventStore.slnx`, when `hexalith-module`, embedded catalog, and every `project.assets.json` are audited, then `6.12.2+9ebef318…`, catalog SHA-256, and 6/6 `Dapr.*` `1.19.1` hashes match exactly.
- Given Story 3.21 gates, when inspected after completion, then Story 3.21 stays `in-progress`, Candidate-02 stays `20/24` FAIL, RabbitMQ stays deferred (DW-28), and production eligibility stays `FAIL`.

## Implementation Notes

## Spec Change Log

## Review Triage Log

## Verification

**Commands:**
- `bash scripts/check-committed-files.sh && bash scripts/check-doc-versions.sh` -- expected: exit 0.
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_builds_pin_alignment.py'` -- expected: all PASS.
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` (plus execution-profile, platform-broker, check-committed-files suites) -- expected: all PASS.
- `python3 -B tools/install-dapr-qualification-tools.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json --validate-only` & `qualify-dapr-brokers.py --validate-only` -- expected: exit 0 (`lockedInputs: 61`, `vectors: 12`).
- `dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj -c Debug --no-restore -m:1` & run `PackageOwnershipGovernanceTests` -- expected: all PASS.
- Isolated offline `dotnet tool restore` (`6.12.2+9ebef318…`), embedded-vs-source catalog SHA-256 check, and Release `dotnet restore Hexalith.EventStore.slnx` 6/6 `Dapr.*` `1.19.1` hash readback -- expected: exact match.
- `git diff --check` + byte-equality check on all six `runtime-lock*.json` files -- expected: zero drift.
