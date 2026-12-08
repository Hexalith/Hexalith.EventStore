"""Offline controls for the pinned-runtime actor admission launcher."""
import hashlib
import importlib.util
import json
from pathlib import Path
import shutil
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "tools/run-actor-admission-runtime.py"
LOCK_1193 = ROOT / "deploy/dapr/qualification/runtime-lock-1.19.3.json"
SPEC = importlib.util.spec_from_file_location("run_actor_admission_runtime", SCRIPT)
LAUNCHER = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(LAUNCHER)


class RunActorAdmissionRuntimeTests(unittest.TestCase):
    def setUp(self):
        self.directory = tempfile.TemporaryDirectory()
        self.addCleanup(self.directory.cleanup)
        self.root = Path(self.directory.name)

    def test_mismatched_daprd_checksum_fails_before_creating_evidence(self):
        fake_daprd = self.root / "daprd"
        fake_daprd.write_bytes(b"not-the-pinned-daprd")
        evidence = self.root / "evidence"
        args = LAUNCHER.parse_args(
            [
                "--runtime-lock", str(LOCK_1193),
                "--daprd", str(fake_daprd),
                "--evidence", str(evidence),
            ]
        )
        with self.assertRaisesRegex(ValueError, "checksum mismatch"):
            LAUNCHER.create_qualification(args)
        self.assertFalse(evidence.exists())

    def test_pinned_1193_images_and_metadata_observations_are_recorded(self):
        lock = json.loads(LOCK_1193.read_text(encoding="utf-8"))
        fake_daprd = self.root / "daprd"
        fake_daprd.write_bytes(b"synthetic-daprd-1.19.3")
        expected_sha = hashlib.sha256(b"synthetic-daprd-1.19.3").hexdigest()
        synthetic_lock = self.root / "lock.json"
        lock["runtime"]["binarySha256"] = expected_sha
        synthetic_lock.write_text(json.dumps(lock), encoding="utf-8")

        evidence = self.root / "evidence"
        args = LAUNCHER.parse_args(
            [
                "--runtime-lock", str(synthetic_lock),
                "--daprd", str(fake_daprd),
                "--evidence", str(evidence),
                "--configuration", "Release",
            ]
        )
        run, runner = LAUNCHER.create_qualification(args)
        self.addCleanup(lambda: shutil.rmtree(run.runtime, ignore_errors=True))
        self.assertEqual(fake_daprd.resolve(), run.daprd)

        launched = []

        def fake_run(*argv, **kwargs):
            if argv[:2] == ("docker", "run"):
                cidfile = Path(argv[argv.index("--cidfile") + 1])
                cid = f"{len(launched) + 1:064x}"
                cidfile.write_text(cid, encoding="utf-8")
                image_index = argv.index("--entrypoint") + 2 if "--entrypoint" in argv else argv.index("-p") + 2
                launched.append((argv[argv.index("--name") + 1], cid, argv[image_index]))
                return cid
            if argv[:2] == ("docker", "port"):
                return "127.0.0.1:50099"
            if argv[:3] == ("docker", "image", "inspect"):
                return json.dumps([{"RepoDigests": [argv[3]]}])
            if argv[:2] == ("docker", "inspect"):
                _, cid, image = next(row for row in launched if row[1] == argv[2])
                return json.dumps([{"Id": cid, "Image": "sha256:" + "a" * 64, "Config": {"Image": image}}])
            raise AssertionError(argv)

        run.run = fake_run
        run.launch_container("redis", "redis:7-alpine", 6379)
        run.launch_container("placement", "daprio/dapr:1.18.7", 50005, "--port", "50005")
        run.launch_container("scheduler", "daprio/dapr:1.18.7", 50006, host_port=50099)

        self.assertEqual(
            [
                runner.REDIS_IMAGE,
                lock["images"]["placement"]["reference"],
                lock["images"]["scheduler"]["reference"],
            ],
            [row[2] for row in launched],
        )
        identities = json.loads((evidence / "selected-identities.json").read_text(encoding="utf-8"))
        self.assertEqual("1.19.3", identities["runtimeVersion"])
        self.assertEqual(expected_sha, identities["runtimeSha256"])
        self.assertEqual(lock["images"]["placement"]["reference"], identities["controlPlane"]["placement"]["image"])
        self.assertEqual(lock["images"]["scheduler"]["reference"], identities["controlPlane"]["scheduler"]["image"])

        fake_sidecar = type("Sidecar", (), {"pid": 4242})()
        run.nodes["eventstore"] = {"generation": 1, "sidecar": fake_sidecar, "sidecar_url": "http://127.0.0.1:3500"}
        with patch.object(runner.Qualification, "start_node", return_value=None), \
                patch.object(run, "request", return_value=(200, {}, json.dumps({"runtimeVersion": "1.19.3"}))):
            run.start_node("eventstore")
        observations = json.loads((evidence / "runtime-observations.json").read_text(encoding="utf-8"))
        self.assertEqual(
            [
                {
                    "node": "eventstore",
                    "generation": 1,
                    "pid": 4242,
                    "runtimeVersion": "1.19.3",
                    "binarySha256": expected_sha,
                }
            ],
            observations,
        )


if __name__ == "__main__":
    unittest.main()
