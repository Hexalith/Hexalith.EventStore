---
title: 'Story 3.21 Phase B Rehearsal Receipt Verifier and Post-Attempt-2 Handoff'
type: 'feature'
created: '2026-12-01'
status: 'done'
baseline_commit: 'dd44399d806483a622f21021ba405d31483a14d8'
route: 'dispatch'
story_key: '3-21-production-dapr-runtime-pin-and-durable-broker-qualification'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-3-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 3.21 Phase A Hosted Attempt 2 (`Run 46700491285`) passed 12/12 Kafka vectors, yet EventStore has no offline verifier for incoming Platform Story 4.17 Phase B staging/Kubernetes rehearsal receipts, and pre-Attempt-2 handoff docs and a superseded Nov 26 sub-spec still report Phase A as pending or `in-progress`.

**Approach:** Add an unlocked stdlib-only Phase B rehearsal receipt verifier CLI (`hexalith.eventstore.dapr-phase-b-rehearsal-receipt.v1`) with CI-enrolled mutation tests, refresh Story 3.21's post-Attempt-2 handoff docs, and mark `spec-3-21-dapr-1-19-2-execution-profile.md` `superseded`.

## Boundaries & Constraints

**Always:** Keep all 7 `deploy/dapr/qualification/runtime-lock*.json` files, `platform-candidate-02.json`, `public-identities/*`, and all 61 files hash-locked in `runtime-lock-1.19.2-kafka-only-v2.json` byte-identical. Put new code/tests strictly in new unlocked files with zero runtime dependency on `references/` submodules (`submodules: false` CI safe). Bind Attempt 2 (`Run 46700491285`), Story 4.5 (`dapr-1.19.2.json` SHA-256 `4d245c228e0cab47e5f0df22bd1746daa83a0c8c79dbe802345dc26565981087`, Helm record `a8a65dec…`), and Builds `v6.12.2` constants verbatim from the Code Map sources, and load `v2` lock/Builds publication digests plus Dapr `1.19.2` / CLI & SDK `1.19.1` / Kafka `4.3.1` chart and image digests dynamically from EventStore's tracked files. Enforce `ProductionProfileV2`'s OpenBao floor (`>= 2.7.1`, or `2.6.x >= 2.6.4`), reject SQLite actor readback and non-Kafka brokers, require 9 Kubernetes checks and 7 Phase B vectors (including `cold-cert-revocation`), and keep `--require-production-authority` truthful `FAIL` (exit `1`, `selectedBroker: null`, `productionEligibility: "FAIL"`). Keep existing `<frozen-after-approval>` blocks intact, Story 3.21 `in-progress`, and `scripts/check-committed-files.sh` passing.

**Never:** Modify any hash-locked `tools/dapr_*.py`, `tools/qualify-*.py`, `tools/validate-dapr-broker-qualification.py`, `tools/tests/test_dapr*qualification.py`, or `DurableBroker*.cs`. Run live Docker, Kubernetes, CI, or network calls. Weaken `tools/publication_authority.py`, alter `src/` contracts, claim Phase B execution or AD-26 promotion, or write under `evidence/`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
| --- | --- | --- | --- |
| Valid Phase B receipt | Closed v1 JSON binding Attempt 2, exact `v2`/Builds/4.5/4.16 pins, OpenBao `>= 2.6.4`/`>= 2.7.1`, non-SQLite actor backend, 9/9 K8s checks `PASS`, 7/7 Phase B vectors `PASS` (distinct `cold-cert-revocation` certs, `staleEffects == 0`), `selectedBroker: null`, `productionEligible: false` | `--allow-failures` and default exit `0` (`integrity: "PASS"`, `technicalQualification: "PASS"`, `productionEligibility: "FAIL"`); `--require-production-authority` exits `1` | Canonical JSON on stdout; empty stderr |
| Integrity-valid failed rehearsal | Schema- and pin-valid receipt with any K8s check or Phase B vector `FAIL` (or `cold-cert-revocation` `staleEffects > 0` / `oldCertRejected != true`) | `--allow-failures` exits `0` (`integrity: "PASS"`, `technicalQualification: "FAIL"`, failed names listed); default and `--require-production-authority` exit `1` | Report all failed checks/vectors verbatim |
| Pin or boundary violation | Tampered Attempt 2/lock/Builds/4.5 digest, mutable `:tag` image, Dapr `< 1.18.3`, OpenBao `2.6.2`, `broker != "kafka"`, `actorStateBackend == "sqlite"`, `selectedBroker != null`, or `productionEligible: true` | Exit `2` in all modes naming offending field path | Fail closed; never emit PASS |
| Malformed or unsafe input | Duplicate JSON keys, depth `> 32`, unknown key, missing check/vector, symlinked path, or private key / `secretValue` / `password` / `token` | Exit `2` naming structural/hygiene violation with zero secret echo | Reject before technical evaluation |
| Phase A lock immutability | All 7 locks and 61 `v2`-locked files after changes | `v2` `--validate-only`, `test_dapr*qualification.py`, and `test_builds_pin_alignment.py` pass unchanged | Fail on any locked hash drift |

</frozen-after-approval>

## Code Map

- `deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json` — read-only Phase A `v2` lock (`36c4c5b1…`, 61 locked inputs). Do NOT edit.
- `deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json` — read-only Builds `v6.12.2` manifest (`d007b6dd…`).
- `tools/publication_authority.py` (L41–45, L62–150) — mirror stdlib duplicate-key/depth/symlink/SHA/timestamp idioms; keep `STORY_3_21_QUALIFICATION_VERIFIER_UNAVAILABLE` untouched.
- `src/Hexalith.EventStore.Contracts/Deployment/ProductionProfileValidator.cs` (L501–502) — read-only reference for OpenBao floor (`>= 2.7.1`, or `2.6.x >= 2.6.4`).
- `scripts/ci-product-checks.py` (L71–77) — unlocked CI Python test list; enroll `test_dapr_phase_b_rehearsal.py`.
- `deploy/dapr/qualification/README.md` (L368–415) — unlocked guide; record Attempt 2 `12/12 PASS` and Phase B intake CLI.
- `docs/implementation/story-3-21-broker-remediation-evidence-contract.md` (L3–17) & `story-3-21-kafka-bounded-investigation.md` (L3–11) — add Attempt 2 `12/12 PASS` + `v2` (`operation = WRITE`) + Phase B cold-cert status banner above preserved history.
- `_bmad-output/implementation-artifacts/spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md` (L533, L556, L725, L730–749, L832–881) — authoritative full Attempt 2 and Story 4.5 64-hex hashes; append post-Attempt-2 Phase B intake and refreshed 3.17/5.7/5.9/3.19 handoff notes preserving `<frozen-after-approval>`.
- `tools/tests/test_builds_pin_alignment.py` (L18–27) — authoritative Builds `v6.12.2` commit/publication constants. Read-only.
- `_bmad-output/implementation-artifacts/spec-3-21-dapr-1-19-2-execution-profile.md` (L1–9) — set frontmatter `status: 'superseded'` (`superseded_by` / `superseded_on`), preserving `<frozen-after-approval>`.

## Tasks & Acceptance

**Execution:**
- [x] `tools/dapr_phase_b_rehearsal.py` — implement stdlib-only `hexalith.eventstore.dapr-phase-b-rehearsal-receipt.v1` loader and `validate_rehearsal_receipt()` binding Attempt 2, `v2` lock/Builds/4.5/4.16 pins, OpenBao floor, 9 K8s checks (`admissionAndSidecarInjection`, `mtlsAndTrustDomain`, `dnsAndNativeTls`, `openBaoGrantsAndGenerations`, `topicCatalogAndDlq`, `durableStorageRestart`, `schedulerAndPlacement`, `isolatedRestore`, `declarationDerivedSubscriptions`), 7 Phase B vectors (`cold-cert-revocation`, `at-least-once-delivery`, `message-identity`, `deduplication`, `dead-letter-capture`, `delivery-retention`, `backlog-recovery`), secret-leak rejection, and truthful authority refusal — enables offline verification of incoming Platform Phase B receipts without touching locked Phase A tools.
- [x] `tools/validate-dapr-phase-b-rehearsal.py` — add thin CLI (`<receipt.json> [--profile <v2-lock>] [--allow-failures] [--require-production-authority]`) returning exit `0`/`1`/`2` and canonical JSON — gives Platform 4.17 and CI a deterministic intake gate.
- [x] `tools/tests/test_dapr_phase_b_rehearsal.py` and `scripts/ci-product-checks.py` — unit/CLI/mutation tests covering every I/O matrix row and lock immutability; enroll test file in `scripts/ci-product-checks.py` — guards regressions in product CI.
- [x] `deploy/dapr/qualification/README.md`, `docs/implementation/story-3-21-broker-remediation-evidence-contract.md`, and `docs/implementation/story-3-21-kafka-bounded-investigation.md` — record Attempt 2 `12/12 PASS` and Phase B intake CLI/contract above preserved history — eliminates stale pre-Attempt-2 status wording.
- [x] `_bmad-output/implementation-artifacts/spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md` and `_bmad-output/implementation-artifacts/spec-3-21-dapr-1-19-2-execution-profile.md` — append dated post-Attempt-2 Phase B intake + refreshed 3.17/5.7/5.9/3.19 handoff notes and verification commands to parent spec (keeping `status: in-progress`); mark Nov 26 sub-spec `status: superseded` — keeps BMAD tracking and downstream handoffs current.

**Acceptance Criteria:**
- Given product CI's Python test runner, when `test_dapr_phase_b_rehearsal.py` is enrolled in `scripts/ci-product-checks.py`, then it runs offline with stdlib only and zero live Docker/Kubernetes/network calls.
- Given Story 3.21 tracking and `scripts/check-committed-files.sh`, when checked after implementation, then parent Story 3.21 remains `in-progress`, `spec-3-21-dapr-1-19-2-execution-profile.md` is `superseded`, no `<frozen-after-approval>` block is altered, and `check-committed-files.sh` exits `0`.

## Implementation Notes

- Added unlocked stdlib-only verifier [dapr_phase_b_rehearsal.py](../../tools/dapr_phase_b_rehearsal.py), CLI [validate-dapr-phase-b-rehearsal.py](../../tools/validate-dapr-phase-b-rehearsal.py), and 9-test mutation suite [test_dapr_phase_b_rehearsal.py](../../tools/tests/test_dapr_phase_b_rehearsal.py) enrolled in [ci-product-checks.py](../../scripts/ci-product-checks.py).
- Refreshed Attempt 2 `12/12 PASS` & Phase B intake banners/handoffs in [README.md](../../deploy/dapr/qualification/README.md), [story-3-21-broker-remediation-evidence-contract.md](../../docs/implementation/story-3-21-broker-remediation-evidence-contract.md), [story-3-21-kafka-bounded-investigation.md](../../docs/implementation/story-3-21-kafka-bounded-investigation.md), and [spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md](spec-3-21-production-dapr-runtime-pin-and-durable-broker-qualification.md), and marked [spec-3-21-dapr-1-19-2-execution-profile.md](spec-3-21-dapr-1-19-2-execution-profile.md) `superseded`.
- Baseline note: `test_builds_pin_alignment.py` reports 11/13 PASS and 2 pre-existing failures on `HEAD` (`dd44399d8`) because `references/Hexalith.Builds` is pinned at `a22f775d9a96b6cf5e4f065bf8ed24106577ba99` instead of `v6.12.2` (`9ebef3185051adc0dc0c0393e9c33998f048d712`); neither the submodule nor `test_builds_pin_alignment.py` was modified.

## Spec Change Log

## Review Triage Log

| ID | Layer | Verdict | Route | Evidence |
| --- | --- | --- | --- | --- |
| VG-1 | verification-gap | medium | patch | Pre-verified gap: `runtime.images.*` lock-digest comparison (`tools/dapr_phase_b_rehearsal.py:848-852`) has no failure test because existing mutations fail `@sha256:` syntax earlier. |
| VG-2 | verification-gap | medium | patch | Pre-verified gap: `ALLOWED_ACTOR_STATE_BACKENDS` check (`L687-691`) is unreached because both tests contain `"sqlite"`. |
| VG-3 | verification-gap | medium | patch | Pre-verified gap: `story416.triggerDigest` validation under `appendProtectionStatus == "verified"` (`L946-947`) has no failure test. |
| VG-4 | verification-gap | medium | patch | Pre-verified gap: value-level `hvs.`, `ghp_`, `github_pat_`, and inline credential regexes in `SECRET_VALUE_PATTERNS` (`L223-226`) are unverified because `token-key` fails on key name first. |
| VG-5 | verification-gap | medium | patch | Pre-verified gap: `scripts/ci-product-checks.py:73` enrollment is checked only by source substring match rather than executing `offline()` with mocked runners. |
| VG-6 | verification-gap | high | patch | Verified at `L354-360, 383-384, 436-440`: forbidden/secret-bearing JSON keys echo verbatim in `field`/`error` and bypass `SECRET_VALUE_PATTERNS`. |
| BH-1 | blind-hunter | high | patch | Verified at `load_trusted_pins()` (`L504-569`): custom `--profile` is not verified against tracked `DEFAULT_PROFILE_RELPATH` SHA-256 or internal runtime/chart/manifest consistency, allowing forged profile+receipt to exit `0`. |
| BH-2 | blind-hunter | high | patch | Verified at `L332-340, 352-367, 383-384, 436-440`: `_check_depth()`, `scan_secret_hygiene()`, `unique_pairs()`, and `_require_closed_dict()` echo unredacted secret-bearing keys on stdout. |
| BH-3 | blind-hunter | medium | patch | Verified at `L220-228`: `SECRET_VALUE_PATTERNS` misses `hvr.`, empty-username URI `://:pass@`, JWTs, and inline `client_secret`/`vault_token`/`passphrase` assignments. |
| BH-4 | blind-hunter | medium | patch | Verified against `v2` lock `openbao.reference` (`2.6.2`) and `L693-700`: `rehearsal.openBao.image` is not prevented from reusing Phase A's vulnerable `2.6.2` OpenBao digest or Dapr/Kafka/workload digests. |
| BH-5 | blind-hunter | medium | patch | Verified at `L205`: `IMMUTABLE_IMAGE_RE` rejects valid `host:port/repo@sha256:...` staging registries and accepts malformed `..@sha256:...` paths. |
| BH-6 | blind-hunter | medium | patch | Verified at `L449-457, 491-501`: `_require_text` accepts whitespace-only and C1/bidi control chars, `rehearsal.namespace` is not checked as RFC 1123 DNS label, and `capturedAt` rejects fractional UTC seconds. |
| BH-7 | blind-hunter | medium | patch | Verified at `deploy/dapr/qualification/README.md:426-454`: prose omits exact closed schema key names needed by Platform Story 4.17 producers. |
| BH-8 | blind-hunter | false | reject | Checked `L1013-1061`: `--require-production-authority` still emits `technicalQualification: "FAIL"`, `failedChecks`, and `failedVectors` verbatim; distinct exit-2 vs exit-0/1 shapes match the spec I/O matrix. |
| BH-9 | blind-hunter | medium | patch | Verified at `L291-329`: NUL byte in path raises unhandled `ValueError`, and `os.open` lacks `O_NONBLOCK` for FIFO TOCTOU (`..` and symlink-ancestor checks remain intentional defense-in-depth). |
| BH-10 | blind-hunter | medium | patch | Verified at `tools/validate-dapr-phase-b-rehearsal.py:10`: CLI crashes with `ModuleNotFoundError` under `python3 -P` / `PYTHONSAFEPATH=1` (argparse stderr usage errors match repo CLI convention). |
| BH-11 | blind-hunter | low | patch | Verified at `L570-603`: `load_trusted_pins()` computes `pub_sha256` without pinning it to `d007b6dd...` or asserting `artifactRun`/`artifactId`. |
| BH-12 | blind-hunter | medium | patch | Verified at `test_dapr_phase_b_rehearsal.py:529-555`: test checks 61 `v2` inputs but not the 7 `runtime-lock*.json` files themselves, `platform-candidate-02.json`, or `builds-v6.12.2` manifest, and asserts brittle `len == 7`. |
| BH-13 | blind-hunter | medium | patch | Verified in `test_dapr_phase_b_rehearsal.py`: missing CLI `submodules: false` execution, tampered `--profile`, and file/type boundary tests (empty, UTF-8, directory, missing, top-level array, invalid `staleEffects`/`oldCertRejected`). |
| BH-14 | blind-hunter | low | patch | Self-spec verification edit rejected per review rule; verified parent spec `check-committed-files.sh` only checks tracked entries so the 4 new untracked files need explicit verification logged in parent spec. |
| EC-1 | edge-case-hunter | high | patch | Verified at `L352-367`: secret/forbidden key name echoes verbatim in `field`/`error` (same root cause as VG-6/BH-2). |
| EC-2 | edge-case-hunter | high | patch | Verified at `L379-386`: duplicate JSON key matching secret token leaks verbatim in stdout error (same root cause as VG-6/BH-2). |
| EC-3 | edge-case-hunter | high | patch | Verified at `L332-340`: depth `> 32` error runs before secret scan and echoes unredacted keys (same root cause as VG-6/BH-2). |
| EC-4 | edge-case-hunter | medium | patch | Verified at `L304-307`: NUL byte in path raises unhandled `ValueError` instead of exit `2` JSON (same root cause as BH-9). |
| EC-5 | edge-case-hunter | medium | patch | Verified at `L303-316`: missing `O_NONBLOCK` allows FIFO TOCTOU hang before `fstat` (same root cause as BH-9). |
| EC-6 | edge-case-hunter | medium | patch | Verified at `L449-457`: whitespace-only `clusterId` or `namespace` passes `_require_text` (same root cause as BH-6). |
| EC-7 | edge-case-hunter | medium | patch | Verified at `L205`: `host:port/` fails while `..@sha256:...` passes `IMMUTABLE_IMAGE_RE` (same root cause as BH-5). |
| EC-8 | edge-case-hunter | high | patch | Verified at `L510-538`: forged `--profile` or `runtime.version < runtime.minimum` bypasses `v2` lock binding (same root cause as BH-1). |
| EC-9 | edge-case-hunter | medium | patch | Verified at `tools/validate-dapr-phase-b-rehearsal.py:10`: `python3 -P`/`-I`/`PYTHONSAFEPATH=1` crashes with `ModuleNotFoundError` (same root cause as BH-10). |

## Verification

**Executed (2026-12-01, post-review patches):**
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest -v tools/tests/test_dapr_phase_b_rehearsal.py` — **10/10 PASS** (exit `0`).
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_dapr*qualification.py'` — **177/177 PASS** unchanged (exit `0`).
- `python3 -B tools/install-dapr-qualification-tools.py --profile deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json --validate-only` — **PASS** (exit `0`, `profileSha256: 36c4c5b157e7931cba494ad2bf9b36b4b5a2ef2210d495aa58c1a435959c4265`).
- `PYTHONDONTWRITEBYTECODE=1 python3 -B -m unittest discover -s tools/tests -p 'test_builds_pin_alignment.py'` — **11/13 PASS, 2 FAIL (pre-existing baseline `HEAD` `dd44399d8` pins `references/Hexalith.Builds` at `a22f775d`, untouched by this slice)**.
- `bash scripts/check-committed-files.sh && git diff --check` — **PASS** (exit `0`; verified `--staged` across all 4 newly added files before commit).
