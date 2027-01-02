"""Offline unit, CLI, and mutation tests for Story 3.21 Phase B rehearsal receipt verifier."""

from __future__ import annotations

import contextlib
import copy
import hashlib
import importlib.util
import io
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest
from unittest import mock
from urllib.parse import urlencode, urlunsplit

ROOT = Path(__file__).resolve().parents[2]
TOOLS_DIR = ROOT / "tools"
CLI_PATH = TOOLS_DIR / "validate-dapr-phase-b-rehearsal.py"

if str(TOOLS_DIR) not in sys.path:
    sys.path.insert(0, str(TOOLS_DIR))

import dapr_phase_b_rehearsal as verifier  # noqa: E402

_CLI_SPEC = importlib.util.spec_from_file_location("validate_dapr_phase_b_rehearsal_cli", CLI_PATH)
assert _CLI_SPEC is not None and _CLI_SPEC.loader is not None
_CLI_MODULE = importlib.util.module_from_spec(_CLI_SPEC)
_CLI_SPEC.loader.exec_module(_CLI_MODULE)


def _make_valid_receipt(repo_root: Path = ROOT) -> dict:
    baseline = verifier.load_pinned_baseline(repo_root=repo_root)
    return {
        "schema": verifier.SCHEMA,
        "schemaVersion": 1,
        "purpose": "non-authorizing-phase-b-kubernetes-rehearsal",
        "target": "self-hosted-kubernetes",
        "executionStage": "phase-b-staging-kubernetes-rehearsal",
        "productionEligible": False,
        "selectedBroker": None,
        "broker": "kafka",
        "capturedAt": "2026-12-01T19:30:00Z",
        "rehearsal": {
            "clusterId": "staging-k8s-eu-01",
            "namespace": "hexalith-eventstore-rehearsal",
            "platformCommit": "1" * 40,
            "eventStoreCommit": "2" * 40,
            "composedWorkloadImage": "ghcr.io/hexalith/platform-eventstore@sha256:" + "3" * 64,
            "actorStateBackend": "state.postgresql/v1",
            "openBao": {
                "version": "2.7.3",
                "image": "quay.io/openbao/openbao@sha256:" + "4" * 64,
            },
        },
        "phaseA": {
            "profileId": baseline["profileId"],
            "profilePath": baseline["profilePath"],
            "profileSha256": baseline["profileSha256"],
            "runId": verifier.ATTEMPT_2_RUN_ID,
            "jobId": verifier.ATTEMPT_2_JOB_ID,
            "tag": verifier.ATTEMPT_2_TAG,
            "platformCommit": verifier.ATTEMPT_2_PLATFORM_COMMIT,
            "eventStoreCommit": verifier.ATTEMPT_2_EVENTSTORE_COMMIT,
            "platformConfigSha256": verifier.ATTEMPT_2_PLATFORM_CONFIG_SHA256,
            "artifactId": verifier.ATTEMPT_2_ARTIFACT_ID,
            "artifactName": verifier.ATTEMPT_2_ARTIFACT_NAME,
            "artifactZipSha256": verifier.ATTEMPT_2_ARTIFACT_ZIP_SHA256,
            "technicalStdoutSha256": verifier.ATTEMPT_2_TECHNICAL_STDOUT_SHA256,
            "authorityStdoutSha256": verifier.ATTEMPT_2_AUTHORITY_STDOUT_SHA256,
            "passedVectors": verifier.ATTEMPT_2_PASSED_VECTORS,
            "totalVectors": verifier.ATTEMPT_2_TOTAL_VECTORS,
        },
        "runtime": {
            "version": baseline["runtimeVersion"],
            "minimum": baseline["minimumRuntimeVersion"],
            "componentsVersion": baseline["componentsVersion"],
            "cliVersion": baseline["cliVersion"],
            "sdkVersion": baseline["sdkVersion"],
            "kafkaVersion": baseline["kafkaVersion"],
            "chart": copy.deepcopy(baseline["chart"]),
            "images": copy.deepcopy(baseline["images"]),
        },
        "builds": copy.deepcopy(baseline["builds"]),
        "story45": {
            "helmLockPath": verifier.STORY_4_5_HELM_LOCK_PATH,
            "helmLockSha256": verifier.STORY_4_5_HELM_LOCK_SHA256,
            "helmQualificationRecordSha256": verifier.STORY_4_5_HELM_RECORD_SHA256,
        },
        "story416": {
            "path": verifier.STORY_4_16_PATH,
            "exceptionId": verifier.STORY_4_16_EXCEPTION_ID,
            "actorStateType": verifier.STORY_4_16_ACTOR_STATE_TYPE,
            "actorStateVersion": verifier.STORY_4_16_ACTOR_STATE_VERSION,
            "runtimeVersion": baseline["runtimeVersion"],
            "sdkVersion": baseline["sdkVersion"],
            "appendProtectionStatus": "pending-separate-proof",
            "triggerDigest": None,
        },
        "kubernetesChecks": {
            name: {
                "result": "PASS",
                "evidenceSha256": hashlib.sha256(f"check:{name}".encode("ascii")).hexdigest(),
            }
            for name in verifier.KUBERNETES_CHECKS
        },
        "vectors": {
            name: (
                {
                    "result": "PASS",
                    "evidenceSha256": hashlib.sha256(f"vector:{name}".encode("ascii")).hexdigest(),
                    "oldCertSha256": "a" * 64,
                    "newCertSha256": "b" * 64,
                    "oldCertRejected": True,
                    "staleEffects": 0,
                }
                if name == "cold-cert-revocation"
                else {
                    "result": "PASS",
                    "evidenceSha256": hashlib.sha256(f"vector:{name}".encode("ascii")).hexdigest(),
                }
            )
            for name in verifier.PHASE_B_VECTORS
        },
    }


def _run_cli(*args: str, cli_path: Path = CLI_PATH, cwd: Path = ROOT, python_flags: tuple[str, ...] = ("-B",)) -> subprocess.CompletedProcess[str]:
    env = os.environ.copy()
    env["PYTHONDONTWRITEBYTECODE"] = "1"
    return subprocess.run(
        [sys.executable, *python_flags, str(cli_path), *args],
        cwd=cwd,
        env=env,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        text=True,
        check=False,
    )


def _invoke_cli(*args: str) -> subprocess.CompletedProcess[str]:
    stdout_buf = io.StringIO()
    stderr_buf = io.StringIO()
    with contextlib.redirect_stdout(stdout_buf), contextlib.redirect_stderr(stderr_buf):
        try:
            code = _CLI_MODULE.main(list(args))
        except SystemExit as exc:
            code = exc.code if isinstance(exc.code, int) else (0 if exc.code is None else 1)
    return subprocess.CompletedProcess(
        args=[str(CLI_PATH), *args],
        returncode=code,
        stdout=stdout_buf.getvalue(),
        stderr=stderr_buf.getvalue(),
    )


def _write_receipt(directory: Path, payload: dict, name: str = "receipt.json") -> Path:
    target = directory / name
    target.write_text(json.dumps(payload, indent=2) + "\n", encoding="utf-8")
    return target


class PhaseBRehearsalVerifierTests(unittest.TestCase):
    def test_valid_receipt_cli_default_allow_failures_and_authority_refusal(self) -> None:
        with tempfile.TemporaryDirectory(prefix="phase-b-valid-") as tmp:
            receipt_path = _write_receipt(Path(tmp), _make_valid_receipt())

            default_proc = _run_cli(str(receipt_path))
            self.assertEqual(0, default_proc.returncode, default_proc.stdout + default_proc.stderr)
            self.assertEqual("", default_proc.stderr)
            default_data = json.loads(default_proc.stdout)
            self.assertEqual(verifier.canonical_json(default_data), default_proc.stdout)
            self.assertEqual("PASS", default_data["integrity"])
            self.assertEqual("PASS", default_data["technicalQualification"])
            self.assertEqual("FAIL", default_data["productionEligibility"])
            self.assertIsNone(default_data["selectedBroker"])
            self.assertEqual(9, default_data["passedChecks"])
            self.assertEqual(9, default_data["totalChecks"])
            self.assertEqual([], default_data["failedChecks"])
            self.assertEqual(7, default_data["passedVectors"])
            self.assertEqual(7, default_data["totalVectors"])
            self.assertEqual([], default_data["failedVectors"])

            allow_proc = _run_cli(str(receipt_path), "--allow-failures")
            self.assertEqual(0, allow_proc.returncode, allow_proc.stdout + allow_proc.stderr)
            self.assertEqual("", allow_proc.stderr)
            self.assertEqual(default_proc.stdout, allow_proc.stdout)

            auth_proc = _run_cli(str(receipt_path), "--require-production-authority")
            self.assertEqual(1, auth_proc.returncode, auth_proc.stdout + auth_proc.stderr)
            self.assertEqual("", auth_proc.stderr)
            auth_data = json.loads(auth_proc.stdout)
            self.assertEqual(verifier.canonical_json(auth_data), auth_proc.stdout)
            self.assertEqual("PASS", auth_data["integrity"])
            self.assertEqual("PASS", auth_data["technicalQualification"])
            self.assertEqual("FAIL", auth_data["productionEligibility"])
            self.assertIsNone(auth_data["selectedBroker"])
            self.assertIn("production eligibility FAIL", auth_data["error"])

            combined_proc = _run_cli(str(receipt_path), "--allow-failures", "--require-production-authority")
            self.assertEqual(1, combined_proc.returncode)
            self.assertEqual("", combined_proc.stderr)
            self.assertEqual("FAIL", json.loads(combined_proc.stdout)["productionEligibility"])

            explicit_profile_proc = _run_cli(
                str(receipt_path),
                "--profile",
                str(ROOT / verifier.DEFAULT_PROFILE_RELPATH),
            )
            self.assertEqual(0, explicit_profile_proc.returncode, explicit_profile_proc.stdout)
            self.assertEqual("", explicit_profile_proc.stderr)

            # Safe-path CLI execution (`python3 -P`) works without cwd on sys.path.
            safe_path_proc = _run_cli(str(receipt_path), python_flags=("-B", "-P"))
            self.assertEqual(0, safe_path_proc.returncode, safe_path_proc.stdout + safe_path_proc.stderr)
            self.assertEqual("", safe_path_proc.stderr)
            self.assertEqual(default_proc.stdout, safe_path_proc.stdout)

    def test_valid_receipt_openbao_floor_boundaries_registry_port_fractional_ts_and_verified_416(self) -> None:
        with tempfile.TemporaryDirectory(prefix="phase-b-bao-") as tmp:
            tmp_path = Path(tmp)
            for version in ("2.6.5", "2.6.9", "2.7.2", "2.7.3", "2.8.0", "3.0.0"):
                payload = _make_valid_receipt()
                payload["rehearsal"]["openBao"]["version"] = version
                receipt_path = _write_receipt(tmp_path, payload, f"bao-{version}.json")
                result, code = verifier.validate_rehearsal_receipt(receipt_path)
                self.assertEqual(0, code, f"Expected OpenBao {version} to pass: {result}")
                self.assertEqual("PASS", result["integrity"])
                self.assertEqual("PASS", result["technicalQualification"])

            # Valid host:port digest-pinned registry and fractional-second UTC timestamp.
            payload_reg = _make_valid_receipt()
            payload_reg["rehearsal"]["composedWorkloadImage"] = (
                "registry.staging.local:5000/hexalith/platform-eventstore@sha256:" + "3" * 64
            )
            payload_reg["rehearsal"]["openBao"]["image"] = (
                "registry.staging.local:5000/openbao/openbao@sha256:" + "4" * 64
            )
            payload_reg["capturedAt"] = "2026-12-01T19:30:00.123456789Z"
            receipt_reg = _write_receipt(tmp_path, payload_reg, "registry-port-frac-ts.json")
            result_reg, code_reg = verifier.validate_rehearsal_receipt(receipt_reg)
            self.assertEqual(0, code_reg, result_reg)

            payload_416 = _make_valid_receipt()
            payload_416["story416"]["appendProtectionStatus"] = "verified"
            payload_416["story416"]["triggerDigest"] = "c" * 64
            receipt_416 = _write_receipt(tmp_path, payload_416, "story416-verified.json")
            result_416, code_416 = verifier.validate_rehearsal_receipt(receipt_416)
            self.assertEqual(0, code_416, result_416)
            _, auth_code = verifier.validate_rehearsal_receipt(receipt_416, require_production_authority=True)
            self.assertEqual(1, auth_code)

    def test_submodules_false_zero_runtime_references_dependency_and_isolated_cli(self) -> None:
        with tempfile.TemporaryDirectory(prefix="phase-b-no-submodules-") as tmp:
            isolated_root = Path(tmp) / "eventstore-no-submodules"
            for relpath in (
                verifier.DEFAULT_PROFILE_RELPATH,
                verifier.BUILDS_PUBLICATION_RELPATH,
                "tools/dapr_phase_b_rehearsal.py",
                "tools/validate-dapr-phase-b-rehearsal.py",
            ):
                dst = isolated_root / relpath
                dst.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(ROOT / relpath, dst)
            self.assertFalse((isolated_root / "references").exists())

            receipt_path = _write_receipt(Path(tmp), _make_valid_receipt(isolated_root))
            result, code = verifier.validate_rehearsal_receipt(receipt_path, repo_root=isolated_root)
            self.assertEqual(0, code, result)
            self.assertEqual("PASS", result["integrity"])
            self.assertEqual("PASS", result["technicalQualification"])
            self.assertEqual("FAIL", result["productionEligibility"])

            # Execute the CLI subprocess itself from the isolated submodules-free root.
            isolated_cli = isolated_root / "tools" / "validate-dapr-phase-b-rehearsal.py"
            cli_proc = _run_cli(str(receipt_path), cli_path=isolated_cli, cwd=isolated_root, python_flags=("-B", "-P"))
            self.assertEqual(0, cli_proc.returncode, cli_proc.stdout + cli_proc.stderr)
            self.assertEqual("", cli_proc.stderr)
            cli_data = json.loads(cli_proc.stdout)
            self.assertEqual("PASS", cli_data["integrity"])
            self.assertEqual("PASS", cli_data["technicalQualification"])
            self.assertEqual("FAIL", cli_data["productionEligibility"])

    def test_integrity_valid_failed_kubernetes_checks_and_vectors(self) -> None:
        with tempfile.TemporaryDirectory(prefix="phase-b-tech-fail-") as tmp:
            tmp_path = Path(tmp)

            for check_name in verifier.KUBERNETES_CHECKS:
                payload = _make_valid_receipt()
                payload["kubernetesChecks"][check_name]["result"] = "FAIL"
                receipt_path = _write_receipt(tmp_path, payload, f"fail-check-{check_name}.json")

                allow_proc = _invoke_cli(str(receipt_path), "--allow-failures")
                self.assertEqual(0, allow_proc.returncode, allow_proc.stdout)
                self.assertEqual("", allow_proc.stderr)
                allow_data = json.loads(allow_proc.stdout)
                self.assertEqual("PASS", allow_data["integrity"])
                self.assertEqual("FAIL", allow_data["technicalQualification"])
                self.assertEqual([check_name], allow_data["failedChecks"])
                self.assertEqual([], allow_data["failedVectors"])

                default_proc = _invoke_cli(str(receipt_path))
                self.assertEqual(1, default_proc.returncode, default_proc.stdout)
                self.assertEqual("", default_proc.stderr)
                default_data = json.loads(default_proc.stdout)
                self.assertEqual("PASS", default_data["integrity"])
                self.assertEqual("FAIL", default_data["technicalQualification"])
                self.assertIn(check_name, default_data["error"])

                auth_proc = _invoke_cli(str(receipt_path), "--require-production-authority")
                self.assertEqual(1, auth_proc.returncode)
                self.assertEqual("", auth_proc.stderr)

            for vector_name in verifier.PHASE_B_VECTORS:
                payload = _make_valid_receipt()
                payload["vectors"][vector_name]["result"] = "FAIL"
                receipt_path = _write_receipt(tmp_path, payload, f"fail-vector-{vector_name}.json")

                allow_proc = _invoke_cli(str(receipt_path), "--allow-failures")
                self.assertEqual(0, allow_proc.returncode, allow_proc.stdout)
                self.assertEqual("", allow_proc.stderr)
                allow_data = json.loads(allow_proc.stdout)
                self.assertEqual("PASS", allow_data["integrity"])
                self.assertEqual("FAIL", allow_data["technicalQualification"])
                self.assertEqual([vector_name], allow_data["failedVectors"])

                default_proc = _invoke_cli(str(receipt_path))
                self.assertEqual(1, default_proc.returncode)
                self.assertIn(vector_name, json.loads(default_proc.stdout)["error"])

            # Combined check + vector failures report every failed name verbatim
            combined_payload = _make_valid_receipt()
            combined_payload["kubernetesChecks"]["mtlsAndTrustDomain"]["result"] = "FAIL"
            combined_payload["kubernetesChecks"]["isolatedRestore"]["result"] = "FAIL"
            combined_payload["vectors"]["dead-letter-capture"]["result"] = "FAIL"
            combined_payload["vectors"]["cold-cert-revocation"]["staleEffects"] = 2
            combined_path = _write_receipt(tmp_path, combined_payload, "fail-combined.json")
            combined_default = _run_cli(str(combined_path))
            self.assertEqual(1, combined_default.returncode)
            self.assertEqual("", combined_default.stderr)
            combined_data = json.loads(combined_default.stdout)
            self.assertEqual("PASS", combined_data["integrity"])
            self.assertEqual("FAIL", combined_data["technicalQualification"])
            self.assertEqual(["mtlsAndTrustDomain", "isolatedRestore"], combined_data["failedChecks"])
            self.assertEqual(["cold-cert-revocation", "dead-letter-capture"], combined_data["failedVectors"])
            for expected_name in ("mtlsAndTrustDomain", "isolatedRestore", "cold-cert-revocation", "dead-letter-capture"):
                self.assertIn(expected_name, combined_data["error"])

    def test_cold_cert_revocation_stale_effects_and_old_cert_rejected_fail_technical(self) -> None:
        with tempfile.TemporaryDirectory(prefix="phase-b-cold-cert-") as tmp:
            tmp_path = Path(tmp)

            for label, mutator in (
                ("stale-effects", lambda p: p["vectors"]["cold-cert-revocation"].__setitem__("staleEffects", 1)),
                ("old-cert-not-rejected", lambda p: p["vectors"]["cold-cert-revocation"].__setitem__("oldCertRejected", False)),
            ):
                payload = _make_valid_receipt()
                mutator(payload)
                receipt_path = _write_receipt(tmp_path, payload, f"{label}.json")

                allow_proc = _invoke_cli(str(receipt_path), "--allow-failures")
                self.assertEqual(0, allow_proc.returncode, allow_proc.stdout)
                self.assertEqual("", allow_proc.stderr)
                allow_data = json.loads(allow_proc.stdout)
                self.assertEqual("PASS", allow_data["integrity"])
                self.assertEqual("FAIL", allow_data["technicalQualification"])
                self.assertEqual(["cold-cert-revocation"], allow_data["failedVectors"])

                default_proc = _invoke_cli(str(receipt_path))
                self.assertEqual(1, default_proc.returncode)
                self.assertEqual("", default_proc.stderr)
                default_data = json.loads(default_proc.stdout)
                self.assertIn("cold-cert-revocation", default_data["error"])

                auth_proc = _invoke_cli(str(receipt_path), "--require-production-authority")
                self.assertEqual(1, auth_proc.returncode)
                self.assertEqual("", auth_proc.stderr)

    def test_pin_and_boundary_violations_exit_2_in_all_modes_and_never_emit_pass(self) -> None:
        v2_lock = json.loads((ROOT / verifier.DEFAULT_PROFILE_RELPATH).read_text(encoding="utf-8"))
        phase_a_bao_index = v2_lock["openbao"]["reference"]
        phase_a_bao_amd64 = "quay.io/openbao/openbao@" + v2_lock["openbao"]["children"]["amd64"]["digest"]
        phase_a_bao_arm64 = "quay.io/openbao/openbao@" + v2_lock["openbao"]["children"]["arm64"]["digest"]
        locked_daprd_ref = v2_lock["images"]["daprd"]["reference"]

        def _set_416_verified(p: dict, trigger: object) -> None:
            p["story416"]["appendProtectionStatus"] = "verified"
            p["story416"]["triggerDigest"] = trigger

        mutations: list[tuple[str, str, object]] = [
            ("tamper-attempt2-runid", "phaseA.runId", lambda p: p["phaseA"].__setitem__("runId", 46678385439)),
            ("tamper-attempt2-zip", "phaseA.artifactZipSha256", lambda p: p["phaseA"].__setitem__("artifactZipSha256", "0" * 64)),
            ("tamper-attempt2-config", "phaseA.platformConfigSha256", lambda p: p["phaseA"].__setitem__("platformConfigSha256", "0" * 64)),
            ("tamper-v2-lock-digest", "phaseA.profileSha256", lambda p: p["phaseA"].__setitem__("profileSha256", "0" * 64)),
            ("tamper-builds-pub-digest", "builds.publicationSha256", lambda p: p["builds"].__setitem__("publicationSha256", "0" * 64)),
            ("tamper-builds-commit", "builds.commit", lambda p: p["builds"].__setitem__("commit", "0" * 40)),
            ("tamper-45-helm-lock", "story45.helmLockSha256", lambda p: p["story45"].__setitem__("helmLockSha256", "0" * 64)),
            ("tamper-45-helm-record", "story45.helmQualificationRecordSha256", lambda p: p["story45"].__setitem__("helmQualificationRecordSha256", "0" * 64)),
            ("tamper-416-path", "story416.path", lambda p: p["story416"].__setitem__("path", "path-a")),
            ("tamper-416-trigger-non-null", "story416.triggerDigest", lambda p: p["story416"].__setitem__("triggerDigest", "e" * 64)),
            ("tamper-416-verified-null", "story416.triggerDigest", lambda p: _set_416_verified(p, None)),
            ("tamper-416-verified-bad-digest", "story416.triggerDigest", lambda p: _set_416_verified(p, "not-a-sha256")),
            ("tamper-chart-sha", "runtime.chart.sha256", lambda p: p["runtime"]["chart"].__setitem__("sha256", "0" * 64)),
            ("digest-mismatch-daprd", "runtime.images.daprd", lambda p: p["runtime"]["images"].__setitem__("daprd", "ghcr.io/dapr/daprd@sha256:" + "9" * 64)),
            ("digest-mismatch-kafka", "runtime.images.kafka", lambda p: p["runtime"]["images"].__setitem__("kafka", "docker.io/apache/kafka@sha256:" + "8" * 64)),
            ("digest-mismatch-sentry", "runtime.images.sentry", lambda p: p["runtime"]["images"].__setitem__("sentry", "ghcr.io/dapr/sentry@sha256:" + "7" * 64)),
            ("mutable-daprd-tag", "runtime.images.daprd", lambda p: p["runtime"]["images"].__setitem__("daprd", "ghcr.io/dapr/daprd:1.19.2")),
            ("mutable-kafka-tag", "runtime.images.kafka", lambda p: p["runtime"]["images"].__setitem__("kafka", "docker.io/apache/kafka:4.3.1")),
            ("mutable-workload-tag", "rehearsal.composedWorkloadImage", lambda p: p["rehearsal"].__setitem__("composedWorkloadImage", "ghcr.io/hexalith/platform-eventstore:latest")),
            ("malformed-workload-dotdot", "rehearsal.composedWorkloadImage", lambda p: p["rehearsal"].__setitem__("composedWorkloadImage", "../evil@sha256:" + "3" * 64)),
            ("malformed-workload-double-slash", "rehearsal.composedWorkloadImage", lambda p: p["rehearsal"].__setitem__("composedWorkloadImage", "ghcr.io/a//b@sha256:" + "3" * 64)),
            ("mutable-openbao-tag", "rehearsal.openBao.image", lambda p: p["rehearsal"]["openBao"].__setitem__("image", "quay.io/openbao/openbao:2.7.3")),
            ("openbao-reuses-phase-a-index", "rehearsal.openBao.image", lambda p: p["rehearsal"]["openBao"].__setitem__("image", phase_a_bao_index)),
            ("openbao-reuses-phase-a-amd64", "rehearsal.openBao.image", lambda p: p["rehearsal"]["openBao"].__setitem__("image", phase_a_bao_amd64)),
            ("openbao-reuses-phase-a-arm64", "rehearsal.openBao.image", lambda p: p["rehearsal"]["openBao"].__setitem__("image", phase_a_bao_arm64)),
            ("openbao-reuses-daprd-digest", "rehearsal.openBao.image", lambda p: p["rehearsal"]["openBao"].__setitem__("image", locked_daprd_ref)),
            ("openbao-reuses-workload-digest", "rehearsal.openBao.image", lambda p: p["rehearsal"]["openBao"].__setitem__("image", "quay.io/openbao/openbao@sha256:" + "3" * 64)),
            ("dapr-below-floor", "runtime.version", lambda p: p["runtime"].__setitem__("version", "1.18.2")),
            ("dapr-wrong-pin", "runtime.version", lambda p: p["runtime"].__setitem__("version", "1.19.1")),
            ("openbao-2.6.2", "rehearsal.openBao.version", lambda p: p["rehearsal"]["openBao"].__setitem__("version", "2.6.2")),
            ("openbao-2.6.3", "rehearsal.openBao.version", lambda p: p["rehearsal"]["openBao"].__setitem__("version", "2.6.3")),
            ("openbao-2.6.4", "rehearsal.openBao.version", lambda p: p["rehearsal"]["openBao"].__setitem__("version", "2.6.4")),
            ("openbao-2.7.0", "rehearsal.openBao.version", lambda p: p["rehearsal"]["openBao"].__setitem__("version", "2.7.0")),
            ("openbao-2.7.1", "rehearsal.openBao.version", lambda p: p["rehearsal"]["openBao"].__setitem__("version", "2.7.1")),
            ("non-kafka-broker", "broker", lambda p: p.__setitem__("broker", "rabbitmq")),
            ("sqlite-actor-backend", "rehearsal.actorStateBackend", lambda p: p["rehearsal"].__setitem__("actorStateBackend", "sqlite")),
            ("sqlite-dapr-backend", "rehearsal.actorStateBackend", lambda p: p["rehearsal"].__setitem__("actorStateBackend", "state.sqlite/v1")),
            ("redis-actor-backend", "rehearsal.actorStateBackend", lambda p: p["rehearsal"].__setitem__("actorStateBackend", "state.redis/v1")),
            ("whitespace-cluster-id", "rehearsal.clusterId", lambda p: p["rehearsal"].__setitem__("clusterId", "   ")),
            ("bidi-control-cluster-id", "rehearsal.clusterId", lambda p: p["rehearsal"].__setitem__("clusterId", "staging\u202ek8s")),
            ("invalid-namespace-upper", "rehearsal.namespace", lambda p: p["rehearsal"].__setitem__("namespace", "Invalid_NS")),
            ("invalid-namespace-hyphen", "rehearsal.namespace", lambda p: p["rehearsal"].__setitem__("namespace", "-bad-ns")),
            ("selected-broker-non-null", "selectedBroker", lambda p: p.__setitem__("selectedBroker", "kafka")),
            ("production-eligible-true", "productionEligible", lambda p: p.__setitem__("productionEligible", True)),
            (
                "cold-cert-identical-certs",
                "vectors.cold-cert-revocation.newCertSha256",
                lambda p: p["vectors"]["cold-cert-revocation"].__setitem__("newCertSha256", "a" * 64),
            ),
            (
                "cold-cert-negative-stale-effects",
                "vectors.cold-cert-revocation.staleEffects",
                lambda p: p["vectors"]["cold-cert-revocation"].__setitem__("staleEffects", -1),
            ),
            (
                "cold-cert-bool-stale-effects",
                "vectors.cold-cert-revocation.staleEffects",
                lambda p: p["vectors"]["cold-cert-revocation"].__setitem__("staleEffects", False),
            ),
            (
                "cold-cert-non-bool-old-cert-rejected",
                "vectors.cold-cert-revocation.oldCertRejected",
                lambda p: p["vectors"]["cold-cert-revocation"].__setitem__("oldCertRejected", "true"),
            ),
        ]

        with tempfile.TemporaryDirectory(prefix="phase-b-boundary-") as tmp:
            tmp_path = Path(tmp)
            for index, (label, expected_field, mutator) in enumerate(mutations):
                payload = _make_valid_receipt()
                mutator(payload)
                receipt_path = _write_receipt(tmp_path, payload, f"{label}.json")
                for flags in ((), ("--allow-failures",), ("--require-production-authority",)):
                    runner = _run_cli if index == 0 and flags == () else _invoke_cli
                    proc = runner(str(receipt_path), *flags)
                    self.assertEqual(2, proc.returncode, f"{label} {flags}: {proc.stdout} {proc.stderr}")
                    self.assertEqual("", proc.stderr)
                    self.assertNotIn('"PASS"', proc.stdout)
                    data = json.loads(proc.stdout)
                    self.assertEqual("FAIL", data["integrity"])
                    self.assertEqual("UNEVALUATED", data["technicalQualification"])
                    self.assertEqual("FAIL", data["productionEligibility"])
                    self.assertIsNone(data["selectedBroker"])
                    self.assertEqual(expected_field, data["field"], f"{label}: {data}")
                    self.assertIn(expected_field, data["error"], f"{label}: {data}")

    def test_malformed_structure_and_symlink_inputs_exit_2(self) -> None:
        with tempfile.TemporaryDirectory(prefix="phase-b-malformed-") as tmp:
            tmp_path = Path(tmp)

            # Duplicate JSON key
            dup_path = tmp_path / "dup.json"
            dup_path.write_text('{"schema": "a", "schema": "b"}\n', encoding="utf-8")
            proc = _invoke_cli(str(dup_path), "--allow-failures")
            self.assertEqual(2, proc.returncode)
            self.assertEqual("", proc.stderr)
            self.assertIn("duplicate JSON key", json.loads(proc.stdout)["error"])

            # Depth > 32
            deep: dict = {"leaf": 1}
            for _ in range(34):
                deep = {"nested": deep}
            deep_path = _write_receipt(tmp_path, deep, "deep.json")
            proc = _invoke_cli(str(deep_path))
            self.assertEqual(2, proc.returncode)
            self.assertIn("depth", json.loads(proc.stdout)["error"].lower())

            # Unknown key
            unknown_payload = _make_valid_receipt()
            unknown_payload["unexpectedExtraField"] = "value"
            unknown_path = _write_receipt(tmp_path, unknown_payload, "unknown.json")
            proc = _invoke_cli(str(unknown_path))
            self.assertEqual(2, proc.returncode)
            self.assertEqual("unexpectedExtraField", json.loads(proc.stdout)["field"])

            # Missing Kubernetes check
            missing_check_payload = _make_valid_receipt()
            del missing_check_payload["kubernetesChecks"]["isolatedRestore"]
            missing_check_path = _write_receipt(tmp_path, missing_check_payload, "missing-check.json")
            proc = _invoke_cli(str(missing_check_path))
            self.assertEqual(2, proc.returncode)
            self.assertEqual("kubernetesChecks.isolatedRestore", json.loads(proc.stdout)["field"])

            # Missing Phase B vector
            missing_vec_payload = _make_valid_receipt()
            del missing_vec_payload["vectors"]["backlog-recovery"]
            missing_vec_path = _write_receipt(tmp_path, missing_vec_payload, "missing-vec.json")
            proc = _invoke_cli(str(missing_vec_path))
            self.assertEqual(2, proc.returncode)
            self.assertEqual("vectors.backlog-recovery", json.loads(proc.stdout)["field"])

            # Symlinked file
            real_receipt = _write_receipt(tmp_path, _make_valid_receipt(), "real.json")
            symlink_receipt = tmp_path / "symlink-receipt.json"
            symlink_receipt.symlink_to(real_receipt)
            proc = _invoke_cli(str(symlink_receipt))
            self.assertEqual(2, proc.returncode)
            self.assertIn("symlink", json.loads(proc.stdout)["error"].lower())

            # Symlinked parent directory
            real_dir = tmp_path / "real-dir"
            real_dir.mkdir()
            nested_real = _write_receipt(real_dir, _make_valid_receipt(), "nested.json")
            symlink_dir = tmp_path / "symlink-dir"
            symlink_dir.symlink_to(real_dir)
            proc = _invoke_cli(str(symlink_dir / nested_real.name))
            self.assertEqual(2, proc.returncode)
            self.assertIn("symlink", json.loads(proc.stdout)["error"].lower())

            # Symlinked --profile rejected
            symlink_profile = tmp_path / "symlink-profile.json"
            symlink_profile.symlink_to(ROOT / verifier.DEFAULT_PROFILE_RELPATH)
            proc = _invoke_cli(str(real_receipt), "--profile", str(symlink_profile))
            self.assertEqual(2, proc.returncode)
            self.assertIn("symlink", json.loads(proc.stdout)["error"].lower())

            # Tampered custom --profile (even with valid v2 shape) rejected against tracked lock
            tampered_lock = json.loads((ROOT / verifier.DEFAULT_PROFILE_RELPATH).read_text(encoding="utf-8"))
            tampered_lock["images"]["daprd"]["reference"] = "ghcr.io/dapr/daprd@sha256:" + "f" * 64
            tampered_lock["images"]["daprd"]["manifest"]["sha256"] = "f" * 64
            tampered_profile = _write_receipt(tmp_path, tampered_lock, "tampered-v2-lock.json")
            tampered_profile_sha = hashlib.sha256(tampered_profile.read_bytes()).hexdigest()
            matching_receipt_payload = _make_valid_receipt()
            matching_receipt_payload["phaseA"]["profileSha256"] = tampered_profile_sha
            matching_receipt_payload["runtime"]["images"]["daprd"] = "ghcr.io/dapr/daprd@sha256:" + "f" * 64
            matching_receipt = _write_receipt(tmp_path, matching_receipt_payload, "matching-tampered.json")
            proc = _invoke_cli(str(matching_receipt), "--profile", str(tampered_profile))
            self.assertEqual(2, proc.returncode)
            self.assertEqual("profile", json.loads(proc.stdout)["field"])

            # Non-v2 profile rejected
            proc = _invoke_cli(
                str(real_receipt),
                "--profile",
                str(ROOT / "deploy/dapr/qualification/runtime-lock.json"),
            )
            self.assertEqual(2, proc.returncode)

            # Embedded NUL byte in file path returns exit 2 cleanly (no unhandled ValueError)
            nul_result, nul_code = verifier.validate_rehearsal_receipt(Path(str(tmp_path) + "/bad\x00path.json"))
            self.assertEqual(2, nul_code)
            self.assertEqual("FAIL", nul_result["integrity"])

            # File and top-level type boundaries: empty, invalid UTF-8, directory, missing, JSON array
            empty_path = tmp_path / "empty.json"
            empty_path.write_bytes(b"")
            self.assertEqual(2, _invoke_cli(str(empty_path)).returncode)

            bad_utf8_path = tmp_path / "bad-utf8.json"
            bad_utf8_path.write_bytes(b"\xff\xfe\xfd")
            self.assertEqual(2, _invoke_cli(str(bad_utf8_path)).returncode)

            self.assertEqual(2, _invoke_cli(str(tmp_path)).returncode)
            self.assertEqual(2, _invoke_cli(str(tmp_path / "does-not-exist.json")).returncode)

            array_path = tmp_path / "array.json"
            array_path.write_text("[]\n", encoding="utf-8")
            self.assertEqual(2, _invoke_cli(str(array_path)).returncode)

            # Strict integer/boolean and timestamp checks
            bool_schema_payload = _make_valid_receipt()
            bool_schema_payload["schemaVersion"] = True
            proc = _invoke_cli(str(_write_receipt(tmp_path, bool_schema_payload, "bool-schema.json")))
            self.assertEqual(2, proc.returncode)
            self.assertEqual("schemaVersion", json.loads(proc.stdout)["field"])

            bad_time_payload = _make_valid_receipt()
            bad_time_payload["capturedAt"] = "2026-02-30T19:00:00Z"
            proc = _invoke_cli(str(_write_receipt(tmp_path, bad_time_payload, "bad-time.json")))
            self.assertEqual(2, proc.returncode)
            self.assertEqual("capturedAt", json.loads(proc.stdout)["field"])

            # NaN constant rejected
            nan_path = tmp_path / "nan.json"
            nan_path.write_text('{"schemaVersion": NaN}\n', encoding="utf-8")
            proc = _invoke_cli(str(nan_path))
            self.assertEqual(2, proc.returncode)

    def test_secret_and_private_key_hygiene_rejects_with_zero_echo(self) -> None:
        three_part_b64_canary = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiJDQU5BUllfSldUXzg4MjAifQ.CANARY_JWT_SIG_8820"
        pem_block_label = "PRIVATE KEY"
        cases = [
            (
                "private-key-pem",
                "CANARY_PRIVATE_KEY_BODY_8811",
                lambda p, s: p["rehearsal"].__setitem__(
                    "clusterId", f"-----BEGIN {pem_block_label}-----\n{s}\n-----END {pem_block_label}-----"
                ),
            ),
            (
                "secret-value-key",
                "CANARY_SECRET_VALUE_8812",
                lambda p, s: p["rehearsal"].__setitem__("secretValue", s),
            ),
            (
                "password-key",
                "CANARY_PASSWORD_8813",
                lambda p, s: p.__setitem__("password", s),
            ),
            (
                "token-key",
                "hvs.CANARY_TOKEN_8814_SECRET",
                lambda p, s: p["rehearsal"]["openBao"].__setitem__("token", s),
            ),
            (
                "bearer-value",
                "CANARY_BEARER_8815_TOKEN",
                lambda p, s: p["rehearsal"].__setitem__("namespace", f"Bearer {s}"),
            ),
            (
                "uri-userinfo-value",
                "CANARY_URI_PASS_8816",
                lambda p, s: p["rehearsal"].__setitem__(
                    "clusterId", urlunsplit(("https", f"admin:{s}@vault.internal", "", "", ""))
                ),
            ),
            (
                "uri-empty-user-value",
                "CANARY_EMPTY_USER_8817",
                lambda p, s: p["rehearsal"].__setitem__(
                    "clusterId", urlunsplit(("https", f":{s}@vault.internal", "", "", ""))
                ),
            ),
            (
                "hvs-value-only",
                "hvs.CANARY_HVS_VALUE_8818",
                lambda p, s: p["rehearsal"].__setitem__("clusterId", s),
            ),
            (
                "hvr-value-only",
                "hvr.CANARY_HVR_VALUE_8819",
                lambda p, s: p["rehearsal"].__setitem__("clusterId", s),
            ),
            (
                "ghp-value-only",
                "ghp_CANARYGHPVALUE88211234",
                lambda p, s: p["rehearsal"].__setitem__("clusterId", s),
            ),
            (
                "github-pat-value-only",
                "github_pat_CANARYPATVALUE8822123456",
                lambda p, s: p["rehearsal"].__setitem__("clusterId", s),
            ),
            (
                "jwt-value-only",
                three_part_b64_canary,
                lambda p, s: p["rehearsal"].__setitem__("clusterId", s),
            ),
            (
                "inline-password-value",
                "CANARY_INLINE_PW_8823",
                lambda p, s: p["rehearsal"].__setitem__("clusterId", urlencode({"password": s})),
            ),
            (
                "inline-client-secret-value",
                "CANARY_CLIENT_SECRET_8824",
                lambda p, s: p["rehearsal"].__setitem__("clusterId", urlencode({"client_secret": s})),
            ),
            (
                "secret-in-regular-key-name",
                "hvs.CANARY_KEY_SECRET_8825",
                lambda p, s: p["rehearsal"].__setitem__(s, "benign"),
            ),
        ]

        with tempfile.TemporaryDirectory(prefix="phase-b-secrets-") as tmp:
            tmp_path = Path(tmp)
            for index, (label, canary, mutator) in enumerate(cases):
                payload = _make_valid_receipt()
                mutator(payload, canary)
                receipt_path = _write_receipt(tmp_path, payload, f"{label}.json")

                for flags in ((), ("--allow-failures",), ("--require-production-authority",)):
                    runner = _run_cli if index == 0 and flags == () else _invoke_cli
                    proc = runner(str(receipt_path), *flags)
                    self.assertEqual(2, proc.returncode, f"{label} {flags}: {proc.stdout}")
                    self.assertEqual("", proc.stderr)
                    self.assertNotIn(canary, proc.stdout)
                    self.assertNotIn(canary, proc.stderr)
                    self.assertNotIn('"PASS"', proc.stdout)
                    data = json.loads(proc.stdout)
                    self.assertEqual("FAIL", data["integrity"])
                    self.assertEqual("UNEVALUATED", data["technicalQualification"])

            # Secret-bearing duplicate key must redact key name with zero echo.
            dup_canary = "hvs.CANARY_DUP_KEY_8826"
            dup_path = tmp_path / "dup-secret-key.json"
            dup_path.write_text(f'{{"{dup_canary}": 1, "{dup_canary}": 2}}\n', encoding="utf-8")
            dup_proc = _invoke_cli(str(dup_path))
            self.assertEqual(2, dup_proc.returncode)
            self.assertEqual("", dup_proc.stderr)
            self.assertNotIn(dup_canary, dup_proc.stdout)
            self.assertNotIn(dup_canary, dup_proc.stderr)

            # Secret-bearing key in depth > 32 payload must redact key name with zero echo.
            deep_canary = "hvs.CANARY_DEEP_KEY_8827"
            deep_node: dict = {"leaf": 1}
            for _ in range(34):
                deep_node = {deep_canary: deep_node}
            deep_path = _write_receipt(tmp_path, deep_node, "deep-secret-key.json")
            deep_proc = _invoke_cli(str(deep_path))
            self.assertEqual(2, deep_proc.returncode)
            self.assertEqual("", deep_proc.stderr)
            self.assertNotIn(deep_canary, deep_proc.stdout)
            self.assertNotIn(deep_canary, deep_proc.stderr)

    def test_ci_product_checks_offline_executes_phase_b_unittest_pattern(self) -> None:
        spec = importlib.util.spec_from_file_location(
            "ci_product_checks_under_test",
            ROOT / "scripts" / "ci-product-checks.py",
        )
        assert spec is not None and spec.loader is not None
        module = importlib.util.module_from_spec(spec)
        scripts_dir = str(ROOT / "scripts")
        added = False
        if scripts_dir not in sys.path:
            sys.path.insert(0, scripts_dir)
            added = True
        try:
            spec.loader.exec_module(module)
        finally:
            if added:
                sys.path.remove(scripts_dir)

        recorded_runs: list[tuple[str, ...]] = []

        def fake_run(arguments: list[str] | tuple[str, ...], **_kwargs: object) -> None:
            recorded_runs.append(tuple(str(arg) for arg in arguments))

        with tempfile.TemporaryDirectory(prefix="ci-offline-mock-") as tmp:
            with (
                mock.patch.object(module, "run_dotnet_test", return_value=None),
                mock.patch.object(module, "_build_ext_protection_component_assembly", return_value={}),
                mock.patch.object(module.subprocess, "run", side_effect=fake_run),
            ):
                module.offline(Path(tmp))

        unittest_patterns = [
            args[args.index("-p") + 1]
            for args in recorded_runs
            if "unittest" in args and "discover" in args and "-p" in args
        ]
        self.assertIn("test_dapr_phase_b_rehearsal.py", unittest_patterns)

    def test_phase_a_locks_platform_candidate_and_publication_authority_immutability(self) -> None:
        expected_frozen_sha256 = {
            "deploy/dapr/qualification/runtime-lock.json": "326a24228313b4f76428f3091bfa449ba00c6a37fc4bdca55fb78409ab433238",
            "deploy/dapr/qualification/runtime-lock-1.19.1.json": "5bce69c02c7aee8e3ec37003186a7e602ef25adb2c2808137302b0f4a908ca58",
            "deploy/dapr/qualification/runtime-lock-1.19.1-platform-config-v1.json": "f3ccd47b47e4a2cfc3754a75983299025655376f95a22cb14b528460a4f8b9ac",
            "deploy/dapr/qualification/runtime-lock-1.19.2.json": "c6d02b1f73a733a5bae6c23789ea99138579b3c7c797ff80dc738a72c0ec8d21",
            "deploy/dapr/qualification/runtime-lock-1.19.2-platform-config-v1.json": "e44e0cc3e67ad6a769d64bd19d325728eb8cf2e695d8f8a503111c0c41579d00",
            "deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json": "b7d623c28462732159b685663f61c5a815858a41ad0f0201c17be34f15fa7ab0",
            "deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json": "36c4c5b157e7931cba494ad2bf9b36b4b5a2ef2210d495aa58c1a435959c4265",
            "deploy/dapr/qualification/platform-candidate-02.json": "b8601e3a6d4e8460d039573ca2f7e1728e52aa67e61fc0710d74cab5d072580b",
            "deploy/dapr/qualification/public-identities/builds-v6.12.2/hexalith-package-publication.v1.json": "d007b6dd2cdfa6885ab45642bb1eb9cb8252cd1f374604b04d1c841ef5d27dac",
        }
        actual_locks = sorted((ROOT / "deploy" / "dapr" / "qualification").glob("runtime-lock*.json"))
        expected_lock_names = [
            "runtime-lock-1.19.1-platform-config-v1.json",
            "runtime-lock-1.19.1.json",
            "runtime-lock-1.19.2-kafka-only-v1.json",
            "runtime-lock-1.19.2-kafka-only-v2.json",
            "runtime-lock-1.19.2-platform-config-v1.json",
            "runtime-lock-1.19.2.json",
            "runtime-lock-1.19.3.json",
            "runtime-lock.json",
        ]
        self.assertEqual(expected_lock_names, [p.name for p in actual_locks])
        for relpath, expected_sha in expected_frozen_sha256.items():
            target = ROOT / relpath
            self.assertTrue(target.is_file(), f"Missing frozen file: {relpath}")
            self.assertEqual(expected_sha, hashlib.sha256(target.read_bytes()).hexdigest(), f"Frozen file drifted: {relpath}")

        v2_lock_path = ROOT / verifier.DEFAULT_PROFILE_RELPATH
        v2_lock = json.loads(v2_lock_path.read_text(encoding="utf-8"))
        locked_inputs = v2_lock["inputs"]
        self.assertEqual(61, len(locked_inputs))

        from dapr_runtime_qualification import source_input
        for relpath, expected_sha256 in locked_inputs.items():
            file_path = source_input(v2_lock, ROOT, relpath, expected_sha256)
            self.assertTrue(file_path.is_file(), f"Missing v2 locked file: {relpath}")
            actual_sha256 = hashlib.sha256(file_path.read_bytes()).hexdigest()
            self.assertEqual(expected_sha256, actual_sha256, f"Locked Phase A file drifted: {relpath}")

        for new_unlocked in (
            "tools/dapr_phase_b_rehearsal.py",
            "tools/validate-dapr-phase-b-rehearsal.py",
            "tools/tests/test_dapr_phase_b_rehearsal.py",
        ):
            self.assertNotIn(new_unlocked, locked_inputs)

        pub_auth_text = (ROOT / "tools" / "publication_authority.py").read_text(encoding="utf-8")
        self.assertIn("STORY_3_21_QUALIFICATION_VERIFIER_UNAVAILABLE", pub_auth_text)


if __name__ == "__main__":
    unittest.main()
