"""Offline verification tests for the Dapr 1.19.3 runtime lock and installer."""
from __future__ import annotations

import hashlib
import importlib.util
import io
import json
import os
from pathlib import Path
import tarfile
import tempfile
import unittest
from unittest import mock

ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "tools" / "install-dapr-1193-tools.py"
LOCK = ROOT / "deploy" / "dapr" / "qualification" / "runtime-lock-1.19.3.json"


def load_module():
    spec = importlib.util.spec_from_file_location("install_dapr_1193_tools", SCRIPT)
    assert spec is not None and spec.loader is not None
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def make_tar_gz(member_name: str, payload: bytes) -> bytes:
    buf = io.BytesIO()
    with tarfile.open(fileobj=buf, mode="w:gz") as tf:
        info = tarfile.TarInfo(name=member_name)
        info.size = len(payload)
        tf.addfile(info, io.BytesIO(payload))
    return buf.getvalue()


class InstallDapr1193ToolsTests(unittest.TestCase):
    def setUp(self) -> None:
        self.mod = load_module()

    def test_locked_1193_profile_validates_cleanly(self) -> None:
        data, profile = self.mod.load_and_validate_profile(LOCK, ROOT)
        self.assertEqual(profile["runtime"]["version"], "1.19.3")
        self.assertEqual(profile["runtime"]["cliVersion"], "1.19.1")
        self.assertEqual(profile["runtime"]["componentsVersion"], "1.19.3")
        self.assertEqual(len(profile["inputs"]), 42)
        self.assertGreater(len(data), 1000)

    def test_validate_only_emits_expected_json(self) -> None:
        stdout = io.StringIO()
        with mock.patch("sys.stdout", stdout):
            rc = self.mod.main(["--profile", str(LOCK), "--validate-only"])
        self.assertEqual(rc, 0)
        payload = json.loads(stdout.getvalue())
        self.assertEqual(payload["version"], "1.19.3")
        self.assertEqual(payload["cliVersion"], "1.19.1")
        self.assertIn("/v1.19.3/daprd_linux_amd64.tar.gz", payload["archives"]["daprd"]["url"])
        self.assertIn("/v1.19.1/dapr_linux_amd64.tar.gz", payload["archives"]["dapr"]["url"])

    def test_tampered_profile_is_rejected(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            doc = json.loads(LOCK.read_text(encoding="utf-8"))
            doc["productionEligible"] = True
            bad = Path(tmp) / "bad.json"
            bad.write_text(json.dumps(doc), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "cannot authorize production"):
                self.mod.load_and_validate_profile(bad, ROOT)

            doc = json.loads(LOCK.read_text(encoding="utf-8"))
            first_key = next(iter(doc["inputs"]))
            doc["inputs"][first_key] = "0" * 64
            bad.write_text(json.dumps(doc), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "SHA-256 mismatch"):
                self.mod.load_and_validate_profile(bad, ROOT)

    def test_install_verifies_archive_and_binary_hashes_and_sets_github_env(self) -> None:
        dapr_bin = b"fake-dapr-cli-1.19.1"
        daprd_bin = b"fake-daprd-1.19.3"
        dapr_tar = make_tar_gz("dapr", dapr_bin)
        daprd_tar = make_tar_gz("daprd", daprd_bin)
        doc = json.loads(LOCK.read_text(encoding="utf-8"))
        doc["runtime"]["cliSha256"] = hashlib.sha256(dapr_bin).hexdigest()
        doc["runtime"]["binarySha256"] = hashlib.sha256(daprd_bin).hexdigest()
        doc["runtime"]["archives"]["dapr"]["sha256"] = hashlib.sha256(dapr_tar).hexdigest()
        doc["runtime"]["archives"]["daprd"]["sha256"] = hashlib.sha256(daprd_tar).hexdigest()

        class FakeResponse(io.BytesIO):
            def __enter__(self):
                return self

            def __exit__(self, *args):
                return False

        def fake_urlopen(url: str, timeout: int = 120):
            if "daprd_linux_amd64" in url:
                return FakeResponse(daprd_tar)
            if "dapr_linux_amd64" in url:
                return FakeResponse(dapr_tar)
            raise AssertionError(f"Unexpected URL: {url}")

        with tempfile.TemporaryDirectory() as tmp:
            tmp_path = Path(tmp)
            profile_file = tmp_path / "lock.json"
            profile_file.write_text(json.dumps(doc), encoding="utf-8")
            dest = tmp_path / "tools"
            gh_env = tmp_path / "gh_env"
            gh_path = tmp_path / "gh_path"
            with (
                mock.patch.object(self.mod.urllib.request, "urlopen", side_effect=fake_urlopen),
                mock.patch.dict(os.environ, {"GITHUB_ENV": str(gh_env), "GITHUB_PATH": str(gh_path)}),
            ):
                rc = self.mod.main(["--profile", str(profile_file), "--destination", str(dest)])
            self.assertEqual(rc, 0)
            self.assertEqual((dest / "cli" / "dapr").read_bytes(), dapr_bin)
            self.assertEqual((dest / "runtime" / "daprd").read_bytes(), daprd_bin)
            self.assertIn("QUALIFICATION_DAPRD=" + str(dest.resolve() / "runtime/daprd"), gh_env.read_text(encoding="utf-8"))
            self.assertIn(str(dest.resolve() / "cli"), gh_path.read_text(encoding="utf-8"))

    def test_archive_hash_mismatch_fails_closed_without_writing(self) -> None:
        class FakeResponse(io.BytesIO):
            def __enter__(self):
                return self

            def __exit__(self, *args):
                return False

        with tempfile.TemporaryDirectory() as tmp:
            dest = Path(tmp) / "tools"
            with mock.patch.object(self.mod.urllib.request, "urlopen", return_value=FakeResponse(b"corrupt")):
                with self.assertRaisesRegex(ValueError, "official archive checksum mismatch"):
                    self.mod.main(["--profile", str(LOCK), "--destination", str(dest)])
            self.assertFalse(dest.exists())


if __name__ == "__main__":
    unittest.main()
