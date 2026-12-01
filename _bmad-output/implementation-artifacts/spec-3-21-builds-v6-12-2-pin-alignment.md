---
title: 'Story 3.21 EventStore Hexalith.Builds v6.12.2 Pin Alignment (C1)'
type: 'chore'
created: '2026-12-01'
status: 'done'
baseline_commit: '5fe25baa64067a7e66677bca32febb597fe6f7ca'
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
- [x] `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json` -- copy `/tmp/hexalith-package-publication.v1.json` and verify exact SHA-256, `version: "6.12.2"`, and `sha: "9ebef318…"` -- durably retains authenticated Builds `v6.12.2` provenance.
- [x] `.config/dotnet-tools.json` & `references/Hexalith.Builds` -- set `hexalith.builds.module.cli` to `6.12.2` and checkout `v6.12.2` (`9ebef318…`), confirming tree `ff6e7b1b…` -- resolves EventStore manifest/gitlink drift.
- [x] Local NuGet cache (`~/.nuget/packages/hexalith.builds.module.cli/6.12.2/`) & temp offline feed -- download `hexalith.builds.module.cli.6.12.2.nupkg` once from `api.nuget.org`, assert exact `archiveSha256` and `Tooling.dll` SHA-256 before restore, populate local cache, run isolated offline `dotnet tool restore` (`hexalith-module --version` = `6.12.2+9ebef318…`), and compare embedded `platform-version-catalog.json` against `v6.12.2` `Tools/write-platform-version-catalog.ps1` (`1.19.2`/`1.19.1`/`1.19.1`) -- proves CLI/source parity.
- [x] Isolated offline Release restore -- run clean `dotnet restore Hexalith.EventStore.slnx --no-http-cache -p:Configuration=Release -m:1` against empty `NUGET_PACKAGES` + flat local feed and audit 6/6 `Dapr.*` `1.19.1` SHA-256 and `PackageArchiveReader.GetContentHash` SHA-512 across all `project.assets.json` files -- proves zero SDK drift.
- [x] `tools/tests/test_builds_pin_alignment.py` -- add positive and tamper tests covering `.config/dotnet-tools.json`, `references/Hexalith.Builds`, `Props/dapr-toolchain-sha256.json`, and the retained `v6.12.2` publication manifest -- enforces fail-closed alignment.
- [x] `_bmad-output/implementation-artifacts/spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md` -- record exact `C1` hashes, commands, and pass counts while keeping Story 3.21 `in-progress` -- preserves truthful handoff.

**Acceptance Criteria:**
- Given aligned EventStore pins (`6.12.2` / `v6.12.2`) and the retained `v6.12.2` publication manifest, when `check-committed-files.sh`, `check-doc-versions.sh`, `PackageOwnershipGovernanceTests`, and the Python qualification + pin-alignment suites run, then all pass and all six `runtime-lock*.json` files remain byte-identical.
- Given isolated offline `dotnet tool restore` and Release `dotnet restore Hexalith.EventStore.slnx`, when `hexalith-module`, embedded catalog, and every `project.assets.json` are audited, then `6.12.2+9ebef318…`, catalog SHA-256, and 6/6 `Dapr.*` `1.19.1` hashes match exactly.
- Given Story 3.21 gates, when inspected after completion, then Story 3.21 stays `in-progress`, Candidate-02 stays `20/24` FAIL, RabbitMQ stays deferred (DW-28), and production eligibility stays `FAIL`.

## Implementation Notes

- Retained `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json` (50,575 B, SHA-256 `d007b6dd2cdfa6885ab45642bb1eb9cb8252cd1f374604b04d1c841ef5d27dac`).
- Updated `.config/dotnet-tools.json` (`hexalith.builds.module.cli` `6.8.5` → `6.12.2`) and checked out `v6.12.2` (`9ebef3185051adc0dc0c0393e9c33998f048d712`, tree `ff6e7b1b14bd52563be1cb30fff99c88585fd9c8`) in `references/Hexalith.Builds` with zero nested submodule updates.
- Verified `hexalith.builds.module.cli.6.12.2.nupkg` (`archiveSha256` `2e02e6b4…`, `Hexalith.Builds.Tooling.dll` `4416c061…`, 330/330 manifest files), populated `~/.nuget/packages/hexalith.builds.module.cli/6.12.2/`, verified isolated offline `dotnet tool restore` (`hexalith-module --version` = `6.12.2+9ebef3185051adc0dc0c0393e9c33998f048d712`), and confirmed embedded-vs-source `platform-version-catalog.json` byte-for-byte parity (SHA-256 `f1a584468fba80b3880277cd5aaeec60389ff989c66caf52ad76b6bb95dec03c`; Dapr `1.19.2`/`1.19.1`/`1.19.1`).
- Isolated offline Release `dotnet restore Hexalith.EventStore.slnx` produced 72 `project.assets.json` files with 6/6 `Dapr.*` `1.19.1` SHA-256 and `PackageArchiveReader.GetContentHash` SHA-512 exact matches.
- Added `tools/tests/test_builds_pin_alignment.py` (13/13 PASS; enrolled in `scripts/ci-product-checks.py` offline discovery) and recorded exact `C1` verification in Story 3.21.
- Pre-existing baseline blocker observed on `HEAD` (`5fe25baa6`): commit `a613898ec` (`DW-714`) modified `src/Hexalith.EventStore.Aspire/DevelopmentRouteCatalogTransport.cs` (`1c5381b9…` → `e7a8c17f…`) without archiving the displaced pre-DW-714 file in `deploy/dapr/qualification/public-identities/1.19.1-original-inputs/`, causing historical `1.19.1`-lock tests in `test_dapr_kafka_only_qualification.py` (2/15), `test_dapr_runtime_qualification.py`, `test_dapr_platform_broker_configuration.py`, and `test_dapr_platform_broker_qualification.py` to fail with `ValueError: inputs.src/Hexalith.EventStore.Aspire/DevelopmentRouteCatalogTransport.cs: source/component bytes drifted`. Existing `public-identities/*` archives were left untouched per C1 boundaries.

## Spec Change Log

## Review Triage Log

Review pass 1: all three independent review layers (`edge-case-hunter`, `blind-hunter`, `verification-gap`) completed before triage. No `intent_gap` or `bad_spec` entries; 1 finding rejected as `false` (`EH9`), 2 findings grouped into 1 pre-existing `defer` entry (`EH12`/`BH12`), and 27 findings grouped into 11 `patch` items sent to the implementation subagent.

| ID | Verdict | Route | Evidence |
| --- | --- | --- | --- |
| EH1: `test_builds_pin_alignment.py:184-230` non-dict `dotnet-tools.json` | high | patch | Verified: `if isinstance(tools_data, dict):` has no `else`, so valid non-object JSON (`[]`, `null`) skips all checks and passes. |
| EH2: `test_builds_pin_alignment.py:292-335` non-dict `dapr-toolchain-sha256.json` | high | patch | Verified: `if isinstance(toolchain_data, dict):` has no `else`, so valid non-object JSON skips all toolchain and lock checks and passes. |
| EH3: `test_builds_pin_alignment.py:311-334` missing Kafka lock file | high | patch | Verified: `if lock_path.is_file():` has no `else`, so deleting `runtime-lock-1.19.2-kafka-only-v1.json` silently skips the cross-check and passes. |
| EH4: `test_builds_pin_alignment.py:313-322` malformed/non-dict Kafka lock | medium | patch | Verified: `json.loads(lock_path.read_text(...))` lacks `try/except` and dict guards on `lock_data`/`runtime`/`archives`, raising unhandled exceptions instead of returning errors. |
| EH5: `test_builds_pin_alignment.py:340` invalid UTF-8 in `Directory.Packages.props` | medium | patch | Verified: `props_path.read_text(encoding="utf-8")` has no `UnicodeDecodeError` handling and crashes instead of returning a fail-closed error. |
| EH6: `test_builds_pin_alignment.py:225-230` `rollForward: 0` passes `!= False` | low | patch | Verified: `EXPECTED_OTHER_TOOLS` compares with `!=`, where Python treats `0 == False`, unlike the strict `is not False` check on `hexalith.builds.module.cli`. |
| EH7: `test_builds_pin_alignment.py:184-187` missing `version`/`isRoot` check | medium | patch | Verified: `.config/dotnet-tools.json` validation does not assert top-level `"version": 1` (int) or `"isRoot": true`, allowing parent-manifest traversal. |
| EH8: `test_builds_pin_alignment.py:264-274` unqualified tag ref `v6.12.2` | medium | patch | Verified: `git rev-parse v6.12.2^{commit}` resolves a branch named `v6.12.2`; must use `--verify refs/tags/v6.12.2^{commit}`. |
| EH9: `test_builds_pin_alignment.py:236-280` superproject `ls-files --stage` gitlink | false | reject | Refuted: in CI/clean checkouts `git submodule update --init` checks out the committed gitlink into `references/Hexalith.Builds`, so `HEAD` inside the submodule catches a stale committed gitlink; enforcing index `ls-files --stage` inside unit tests breaks pre-staging local development and no-`git-add` review runs. |
| EH10: `test_builds_pin_alignment.py:349-367` only `Dapr.Client` checked | medium | patch | Verified: `Props/Directory.Packages.props` defines 8 `Dapr.*` `1.19.1` `PackageVersion` entries; checking only `Dapr.Client` misses skew in the other 7 packages. |
| EH11: `test_builds_pin_alignment.py:553-560` tamper `git commit` GPG/hooks fragility | medium | patch | Verified: `git commit --quiet -m "test: tamper"` omits `--no-gpg-sign --no-verify` and fails on hosts with global signing or hooks. |
| EH12: `spec-3-21-builds-v6-12-2-pin-alignment.md:62` claim check (4 suites fail on DW-714) | high | defer | Verified pre-existing defect: commit `a613898ec` (`DW-714`) before baseline `5fe25baa6` modified `DevelopmentRouteCatalogTransport.cs` without archiving the displaced copy under `1.19.1-original-inputs/`; C1 boundaries forbid modifying existing `public-identities/*`, so deferred to `deferred-work.md`. |
| EH13: `test_builds_pin_alignment.py:184-335` claim check (non-object JSON / missing lock) | high | patch | Verified: same root causes as EH1, EH2, and EH3. |
| BH1: `test_builds_pin_alignment.py:178-184,286-292,116-121` non-dict JSON fail-open | high | patch | Verified: same root cause as EH1/EH2 (`pub_data` also gets explicit non-dict guard). |
| BH2: `test_builds_pin_alignment.py:311-334` missing/malformed lock & runtime version check | high | patch | Verified: same root cause as EH3/EH4; also check `runtime.version`/`runtime.cliVersion`/`sdk.version` on `runtime-lock-1.19.2-kafka-only-v1.json`. |
| BH3: `test_builds_pin_alignment.py:232-281,421-429` missing `--show-toplevel` & nested submodule check | medium | patch | Verified for `--show-toplevel == builds_dir.resolve()` and nested `submodule status` missing from `verify_builds_pin_alignment` (and `--verify-repo`); superproject index `ls-files --stage` part refuted per EH9. |
| BH4: `test_builds_pin_alignment.py:336-367` regex XML parsing & partial `Dapr.*` check | medium | patch | Verified: `re.search` matches XML comments and duplicate overrides, and misses 7 of 8 `Dapr.*` entries; switch to `xml.etree.ElementTree` with `UnicodeDecodeError`/`ParseError` handling. |
| BH5: `test_builds_pin_alignment.py:265` unqualified tag ref | medium | patch | Verified: same root cause as EH8. |
| BH6: `test_builds_pin_alignment.py:184-230` `version`/`isRoot`, extra tool keys, `0 == False` | medium | patch | Verified: same root causes as EH6/EH7 plus missing exact-key check on tool entries. |
| BH7: `test_builds_pin_alignment.py:121-172` & Story 3.21 L670 `artifactDigest`/duplicate/`files` count | low | patch | Verified: `artifactDigest`, single-match package check, and 330-entry `files` count are omitted in verifier/Story 3.21 (file SHA-256 guards bytes, trivial to assert explicitly). |
| BH8: `test_builds_pin_alignment.py:71-72,88-93` dead `_sha256_file` and unused kwargs | low | patch | Verified: `_sha256_file`, `check_git_tree`, and `check_git_tag` are unused dead code; trivial deletion. |
| BH9: `test_builds_pin_alignment.py:405-609` missing tamper tests | medium | patch | Verified: missing tests for same-tree untagged commit, branch-spoofed/missing tag, lock mutations/deletion, `placement`/`scheduler`, non-dict JSON, XML-commented/other `Dapr.*` props, and invalid `dotnet-tools.json` fields. |
| BH10: `scripts/ci-product-checks.py` missing CI wiring for `test_builds_pin_alignment.py` | high | patch | Verified: `test_builds_pin_alignment.py` is not invoked by any CI check; wiring into `scripts/ci-product-checks.py` offline tuple keeps sealed workflows untouched. |
| BH11: Story 3.21 L680 `check-committed-files.sh` didn't inspect untracked new files | medium | patch | Verified: default `check-committed-files.sh` checks `git ls-files --stage` only; verify both new files via `check-committed-files.sh --staged` in a disposable clone and record accurately without mutating repo index. |
| BH12: `spec-3-21-builds-v6-12-2-pin-alignment.md:5,62,73,75` unmet AC1 / no DW item | high | defer | Spec-edit ask rejected per step-04 rule; underlying pre-existing DW-714 drift deferred to `deferred-work.md` (same root cause as EH12). |
| BH13: Story 3.21 L656,670-689 truncated hashes, placeholder arg, missing link/note | low | patch | Verified: C1 verification section truncates 4 SHA-256s, uses placeholder `--platform-config <schema-1-kafka-only>`, omits baseline link and EventStore row-1 resolution note; trivial cleanup. |
| VG1: `scripts/ci-product-checks.py:71-77` `test_builds_pin_alignment.py` unexecuted in CI | high | patch | Pre-verified: same root cause as BH10; wire `"test_builds_pin_alignment.py"` into `scripts/ci-product-checks.py:71-77`. |
| VG2: `test_builds_pin_alignment.py:311-334` Kafka-lock cross-check unpinned by tamper tests | high | patch | Pre-verified: deleting lines 311-334 leaves all 14 tests passing; add lock mutation & missing-lock tamper tests. |
| VGO1: `test_builds_pin_alignment.py:178-184,286-292` non-dict JSON fail-open | high | patch | Verified: same root cause as EH1/EH2/BH1. |
| VGO2: `test_builds_pin_alignment.py:311-334` missing/malformed Kafka lock fail-open/crash | high | patch | Verified: same root cause as EH3/EH4/BH2. |

## Verification

**Commands (final post-review-patch verification):**
- `bash scripts/check-committed-files.sh && bash scripts/check-doc-versions.sh` -- PASS (`10958` tracked files pass; `1.19.1, 4 rows verified`; disposable-repo `check-committed-files.sh --staged` passed on both new files: `50,575` B publication manifest and `test_builds_pin_alignment.py`).
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_builds_pin_alignment.py' -v` -- PASS (**13/13**); `python3 -B tools/tests/test_builds_pin_alignment.py --verify-repo .` -- exit `0`.
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_managed_product_fixtures.py'` -- PASS (**15/15**); `test_dapr_broker_qualification.py` (**25/25**), `test_dapr_broker_execution_profile.py` (**6/6**), `test_check_committed_files.py` (**19/19**).
- `python3 -B tools/install-dapr-qualification-tools.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json --validate-only` & `qualify-dapr-brokers.py --validate-only` (with inline Kafka-only schema-1 `--platform-config`) -- exit `0` (`lockedInputs: 61`, `vectors: 12`, `brokers: ["kafka"]`, `diagnosticVersion: 2`).
- `dotnet build tests/Hexalith.EventStore.Contracts.Tests/Hexalith.EventStore.Contracts.Tests.csproj -c Debug --no-restore -m:1` (`0 warnings, 0 errors`) & `PackageOwnershipGovernanceTests` -- PASS (**10/10**).
- Isolated offline `dotnet tool restore` (`hexalith-module --version` = `6.12.2+9ebef3185051adc0dc0c0393e9c33998f048d712`), embedded-vs-source `platform-version-catalog.json` parity (SHA-256 `f1a584468fba80b3880277cd5aaeec60389ff989c66caf52ad76b6bb95dec03c`; `1.19.2`/`1.19.1`/`1.19.1`), and isolated offline Release `dotnet restore Hexalith.EventStore.slnx` (**72** `project.assets.json`, **6/6** `Dapr.*` `1.19.1` SHA-256 & `PackageArchiveReader.GetContentHash` SHA-512 exact match) -- PASS.
- `git diff --check` + byte-equality check on all six `runtime-lock*.json`, `platform-candidate-02.json`, existing `public-identities/*`, `.github/workflows/{ci,integration}.yml`, and `Directory.Packages.props` -- zero drift; Story 3.21 stays `in-progress` in `sprint-status.yaml` and Story 3.21 spec.
- Pre-existing baseline failure on `HEAD` (`5fe25baa6`, unrelated to C1): historical `1.19.1` lock tests in `test_dapr_kafka_only_qualification.py` (2/15 errors) and the three other `1.19.1`-lock suites fail on pre-baseline commit `a613898ec` (`DW-714`) `DevelopmentRouteCatalogTransport.cs` drift; deferred to `deferred-work.md`.
