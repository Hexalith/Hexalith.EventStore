"""Offline checks for the build-only payload cryptography projection."""
import datetime as dt
import io
import os
import subprocess
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
import zipfile
from contextlib import redirect_stderr
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import payload_crypto_1192 as candidate


class CandidateTests(unittest.TestCase):
    launcher_sha = "1" * 64
    python_sha = "2" * 64

    @classmethod
    def setUpClass(cls):
        cls.profile = candidate.load_profile()
        cls.inputs = {
            name: subprocess.check_output(
                [candidate.GIT, "show", f"{cls.profile['source']['eventStoreCommit']}:{name}"],
                cwd=candidate.ROOT,
            )
            for name in cls.profile["source"]["projectedFiles"]
        }

    def test_execution_refuses_before_reading_configs_or_launching_processes(self):
        with patch.object(candidate, "load_profile", side_effect=AssertionError), patch.object(
            candidate.subprocess, "Popen", side_effect=AssertionError,
        ), redirect_stderr(io.StringIO()) as failure:
            self.assertEqual(candidate.main(["execute"]), 1)
        self.assertIn(candidate.REFUSAL, failure.getvalue())

    def test_projection_substitutes_only_exact_authority_files_and_measured_identity(self):
        packages = candidate.sha256(b"measured inventory")
        identity = candidate.source_identity(self.profile, self.inputs, {}, "base", "builds",
                                             self.launcher_sha, self.python_sha)
        token = identity["sourceToken"]
        projected = candidate.projected_files(self.profile, self.inputs, token, packages, self.launcher_sha, self.python_sha)
        self.assertEqual(set(projected), {candidate.AUTHORITY, candidate.FIXTURE, candidate.ENVIRONMENT})
        fixture = projected[candidate.FIXTURE]
        self.assertNotIn(b"runtime-lock-1.19.1", fixture)
        self.assertIn(candidate.PROFILE_SHA256.encode(), fixture)
        self.assertLess(fixture.index(b"await VerifyAdmissionAsync(token)"), fixture.index(b"Directory.CreateDirectory"))
        self.assertLess(fixture.index(candidate.REFUSAL.encode()), fixture.index(b"await RunAsync(_daprd"))
        self.assertIn(b'Environment.GetEnvironmentVariable("DOCKER_CONTEXT") is not null', fixture)
        self.assertIn(b'File.ReadAllLinesAsync("/proc/self/status", token)', fixture)
        self.assertIn(b'launcher[5] != "execute"', fixture)
        self.assertIn(self.launcher_sha.encode(), fixture)
        self.assertIn(self.python_sha.encode(), fixture)
        original = self.inputs[candidate.FIXTURE]
        for marker in (b"private async ValueTask CreateClusterAsync", b"private async ValueTask ProvisionKeysAsync"):
            offset = original.index(marker)
            end = original.find(b"private ", offset + 8)
            self.assertIn(original[offset:end], fixture)
        self.assertIn(self.profile["review"]["prospectiveAuthoritySha256"].encode(), projected[candidate.AUTHORITY])
        self.assertIn(packages.encode(), projected[candidate.ENVIRONMENT])
        self.assertIn(token.encode(), projected[candidate.ENVIRONMENT])
        self.assertNotEqual(token, self.profile["source"]["eventStoreCommit"])
        self.assertEqual(token, identity["sha256"][:40])
        self.assertNotEqual(token, candidate.source_identity(
            self.profile, self.inputs, {"changed": b"overlay"}, "base", "builds",
            self.launcher_sha, self.python_sha)["sourceToken"])
        self.assertNotIn(b"new('b', 40)", projected[candidate.ENVIRONMENT])
        self.assertNotIn(b"new('c', 64)", projected[candidate.ENVIRONMENT])

    def test_wrong_substitution_count_and_package_digest_are_refused(self):
        extra = {**self.inputs, candidate.AUTHORITY: self.inputs[candidate.AUTHORITY] * 2}
        with self.assertRaisesRegex(candidate.Refusal, "occurrence count"):
            candidate.projected_files(self.profile, extra, "0" * 40, "0" * 64, self.launcher_sha, self.python_sha)
        with self.assertRaisesRegex(candidate.Refusal, "package-set digest"):
            candidate.projected_files(self.profile, self.inputs, "0" * 40, "invalid", self.launcher_sha, self.python_sha)

    def test_profile_hash_drift_and_link_refuse(self):
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            path = root / candidate.PROFILE
            candidate.write_once(path, b"{}")
            with self.assertRaisesRegex(candidate.Refusal, "SHA-256 mismatch"):
                candidate.load_profile(root)
            path.unlink()
            path.symlink_to(candidate.ROOT / candidate.PROFILE)
            with self.assertRaisesRegex(candidate.Refusal, "nonlinked"):
                candidate.load_profile(root)

    def test_private_scratch_refuses_shared_and_linked_roots(self):
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            link = root / "link"
            link.symlink_to(root, target_is_directory=True)
            for name in (str(root), str(link)):
                with patch.dict(os.environ, dict.fromkeys(("TMPDIR", "TMP", "TEMP"), name), clear=True):
                    if name == str(root):
                        self.assertEqual(candidate.private_parent(), root)
                        root.chmod(0o755)
                        with self.assertRaisesRegex(candidate.Refusal, "private"):
                            candidate.private_parent()
                        root.chmod(0o700)
                    else:
                        with self.assertRaisesRegex(candidate.Refusal, "private"):
                            candidate.private_parent()

    def test_child_environment_does_not_inherit_external_context(self):
        unsafe = dict.fromkeys(("KUBECONFIG", "DOCKER_HOST", "DOCKER_CONTEXT", "DAPR_GRPC_ENDPOINT",
                                "HTTPS_PROXY", "GIT_INDEX_FILE", "MSBuildSDKsPath"), "ambient")
        with patch.dict(os.environ, unsafe, clear=True):
            actual = candidate.child_env(Path("/candidate"), Path("/dotnet/dotnet"))
        self.assertTrue(set(unsafe).isdisjoint(actual))
        self.assertEqual(actual["NuGetAudit"], "true")

    def test_receipt_binds_exact_artifact_overlay_case_set_and_time(self):
        profile = self.profile
        current = dt.datetime(2026, 12, 5, 15, 0, tzinfo=dt.timezone.utc)
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            bundle = root / "bundle.zip"
            bundle.write_bytes(b"candidate artifact")
            manifests = root / "manifest.json"
            approval = root / "approval.json"
            cases = candidate.full_case_names(profile)
            assembly = candidate.test_assembly(profile)
            overlay = {"additiveFiles": {candidate.SCRIPT: candidate.file_digest(candidate.ROOT / candidate.SCRIPT)}}
            manifest = {
                "status": "compiled-only-not-authorized-for-execution", "executionAuthorized": False,
                "qualificationResult": None, "profile": profile, "profileSha256": candidate.PROFILE_SHA256,
                "sourceOverlay": overlay, "sourceOverlaySha256": candidate.sha256(candidate.canonical(overlay)),
                "futureExecution": {"cases": cases},
                "testBundle": {"sha256": candidate.file_digest(bundle), "files": {assembly: {"sha256": "a" * 64}}},
            }
            manifests.write_bytes(candidate.canonical(manifest))
            receipt = {
                "schema": candidate.APPROVAL_SCHEMA,
                "decision": "approved-isolated-synthetic-execution",
                "decisionReference": "test-authenticated-decision",
                "workerFailureDisposition": candidate.FAILURE_DISPOSITION,
                "profileSha256": candidate.PROFILE_SHA256, "buildManifestSha256": candidate.file_digest(manifests),
                "bundleSha256": candidate.file_digest(bundle), "sourceOverlaySha256": manifest["sourceOverlaySha256"],
                "testAssemblySha256": "a" * 64, "casesSha256": candidate.sha256(candidate.canonical(cases)),
                "validFromUtc": "2026-12-05T14:00:00Z", "validUntilUtc": "2026-12-05T16:00:00Z", "worker": {},
            }
            approval.write_bytes(candidate.canonical(receipt))
            approval.chmod(0o600)
            valid = candidate.file_digest(approval)
            self.assertEqual(candidate.parse_receipt(approval, valid, manifests, bundle, profile, current)[0], receipt)
            for key, value in (("testAssemblySha256", "b" * 64), ("sourceOverlaySha256", "c" * 64),
                               ("casesSha256", "d" * 64), ("validUntilUtc", "2026-12-05T14:59:59Z"),
                               ("workerFailureDisposition", "reuse")):
                approval.write_bytes(candidate.canonical({**receipt, key: value}))
                with self.assertRaises(candidate.Refusal):
                    candidate.parse_receipt(approval, candidate.file_digest(approval), manifests, bundle, profile, current)
                with self.assertRaisesRegex(candidate.Refusal, "SHA-256 mismatch"):
                    candidate.parse_receipt(approval, valid, manifests, bundle, profile, current)
            approval.write_bytes(candidate.canonical(receipt))
            bundle.write_bytes(b"wrong compiled artifact")
            with self.assertRaises(candidate.Refusal):
                candidate.parse_receipt(approval, valid, manifests, bundle, profile, current)

    def test_socket_gate_refuses_non_socket_before_connecting(self):
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            (root / "docker.sock").write_text("not a socket")
            with patch.object(candidate.socket, "socket", side_effect=AssertionError):
                with self.assertRaisesRegex(candidate.Refusal, "nonlocal Docker endpoint"):
                    candidate.owned_daemon(root, {})

    def test_test_command_lists_every_exact_case_and_no_other_filter(self):
        args = candidate.test_command("dotnet", Path("/worker/projection"), self.profile, Path("/worker/results"), "11.0.0")
        self.assertEqual(args[:4], ["dotnet", "exec", "--fx-version", "11.0.0"])
        actual = [args[i + 1] for i, arg in enumerate(args) if arg == "--filter-method"]
        self.assertEqual(actual, candidate.full_case_names(self.profile))
        self.assertEqual(len(set(actual)), 15)
        self.assertNotIn("--filter-class", args)

    def test_worker_lock_refuses_overlap_and_link(self):
        with tempfile.TemporaryDirectory() as work:
            worker = Path(work)
            with candidate.exclusive_worker(worker):
                with self.assertRaisesRegex(candidate.Refusal, "already has an active launcher"):
                    with candidate.exclusive_worker(worker):
                        self.fail("overlapping lease")
            lock = worker / ".payload-crypto-1192.lock"
            lock.unlink()
            lock.symlink_to(worker / "unowned")
            with self.assertRaises(OSError):
                with candidate.exclusive_worker(worker):
                    self.fail("accepted linked lock")

    def test_staged_dotnet_runtime_is_exact_and_runtime_drift_refuses(self):
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            sdk = root / "worker/dotnet/dotnet"
            candidate.write_once(sdk, b"muxer")
            candidate.write_once(sdk.parent / "host/fxr/11.0.0/libhostfxr.so", b"host resolver")
            runtime = sdk.parent / "shared/Microsoft.NETCore.App/11.0.0/libcoreclr.so"
            candidate.write_once(runtime, b"runtime")
            candidate.write_once(sdk.parent / "shared/Microsoft.NETCore.App/11.0.1/libcoreclr.so", b"other runtime")
            pin = candidate.runtime_inventory(sdk, "11.0.0")
            staged = candidate.stage_runtime(sdk, pin, root / "sandbox", candidate.file_digest(sdk))
            self.assertEqual(candidate.runtime_inventory(staged, "11.0.0"), pin)
            self.assertFalse((staged.parent / "shared/Microsoft.NETCore.App/11.0.1").exists())
            runtime.write_bytes(b"tampered runtime")
            with self.assertRaisesRegex(candidate.Refusal, "runtime does not match"):
                candidate.stage_runtime(sdk, pin, root / "other", candidate.file_digest(sdk))

    def test_qualification_timeout_cannot_pass_even_after_termination(self):
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            with patch.object(candidate.subprocess, "Popen") as start, patch.object(candidate, "stop_lane_process") as stop:
                process = start.return_value
                process.wait.side_effect = subprocess.TimeoutExpired("unstarted-test-double", 1)
                with self.assertRaisesRegex(candidate.Refusal, "owned leftovers are unconfirmed"):
                    candidate.run_qualification(["unstarted-test-double"], root, {}, root / "log")
                stop.assert_called_once_with(process)

    def test_bundle_rejects_foreign_path_before_extraction(self):
        with tempfile.TemporaryDirectory() as work:
            root = Path(work)
            bundle = root / "test.zip"
            with zipfile.ZipFile(bundle, "x") as archive:
                archive.writestr("../foreign", b"no")
            files = {path: {} for path in (candidate.PROFILE, candidate.MARKER,
                                           candidate.test_assembly(self.profile), "../foreign")}
            with self.assertRaisesRegex(candidate.Refusal, "outside"):
                candidate.extract_bundle(bundle, {"files": files}, root / "projection", self.profile)
            self.assertFalse((root / "projection").exists())

    def test_persisted_trx_requires_each_exact_pass_with_no_skips_or_duplicates(self):
        names = candidate.full_case_names(self.profile)
        document = ET.Element("TestRun")
        definitions = ET.SubElement(document, "TestDefinitions")
        results = ET.SubElement(document, "Results")
        summary = ET.SubElement(document, "ResultSummary")
        ET.SubElement(summary, "Counters", total="15", executed="15", passed="15", failed="0", notExecuted="0")
        for index, name in enumerate(names):
            cls, method = name.rsplit(".", 1)
            unit = ET.SubElement(definitions, "UnitTest", id=str(index))
            ET.SubElement(unit, "TestMethod", className=cls, name=method)
            ET.SubElement(results, "UnitTestResult", testId=str(index), outcome="Passed")
        with tempfile.TemporaryDirectory() as work:
            path = Path(work) / "crypto.trx"
            path.write_bytes(ET.tostring(document))
            self.assertEqual(candidate.verify_trx(path, self.profile), path.read_bytes())
            results[0].set("outcome", "NotExecuted")
            path.write_bytes(ET.tostring(document))
            with self.assertRaises(candidate.Refusal):
                candidate.verify_trx(path, self.profile)
            results[0].set("outcome", "Passed")
            results[0].set("testId", results[1].get("testId"))
            path.write_bytes(ET.tostring(document))
            with self.assertRaises(candidate.Refusal):
                candidate.verify_trx(path, self.profile)


if __name__ == "__main__":
    unittest.main()
