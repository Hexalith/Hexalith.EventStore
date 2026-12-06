"""Exercise the locked Dapr archive inputs without networking or containers."""

import io
import json
import os
from pathlib import Path
import tarfile
import tempfile
import unittest
from unittest import mock

import runtime


def archive_with(*names):
    result = io.BytesIO()
    with tarfile.open(fileobj=result, mode="w:gz") as archive:
        for name in names:
            member = tarfile.TarInfo(name)
            member.size = len(b"executable")
            archive.addfile(member, io.BytesIO(b"executable"))
    return result.getvalue()


class RuntimeArchiveTests(unittest.TestCase):
    def test_exact_executable_from_a_verified_archive(self):
        archive = archive_with("LICENSE", "daprd")
        self.assertEqual(b"executable", runtime.executable_bytes("daprd", archive, {
            "archiveSha256": runtime.sha256(archive),
            "executableSha256": runtime.sha256(b"executable"),
        }))

    def test_archive_digest_precedes_extraction(self):
        with self.assertRaisesRegex(runtime.RuntimeMismatch, "archive SHA-256 mismatch"):
            runtime.executable_bytes("daprd", b"not a tar", {"archiveSha256": "0" * 64})

    def test_rejects_duplicate_or_nonlocal_executable_entry(self):
        for names in [("daprd", "./daprd"), ("../daprd",), ("./other/daprd",)]:
            with self.subTest(names=names):
                archive = archive_with(*names)
                with self.assertRaisesRegex(runtime.RuntimeMismatch, "one regular executable"):
                    runtime.executable_bytes("daprd", archive, {"archiveSha256": runtime.sha256(archive)})

    def test_rejects_wrong_executable_bytes(self):
        archive = archive_with("daprd")
        with self.assertRaisesRegex(runtime.RuntimeMismatch, "executable SHA-256 mismatch"):
            runtime.executable_bytes("daprd", archive, {
                "archiveSha256": runtime.sha256(archive), "executableSha256": "0" * 64,
            })

    def test_sentry_checksum_can_neither_rename_the_asset_nor_override_the_pin(self):
        receipt = {"asset": "sentry_linux_amd64.tar.gz", "archiveSha256": runtime.SENTRY_SHA256}
        verified = f"{runtime.SENTRY_SHA256} *{receipt['asset']}\n".encode()
        runtime.verify_sentry_checksum(receipt, verified)
        for payload in [verified.replace(b"amd64", b"arm64"), b"0" * 64 + verified[64:]]:
            with self.assertRaisesRegex(runtime.RuntimeMismatch, "upstream release checksum differs"):
                runtime.verify_sentry_checksum(receipt, payload)

    def test_install_writes_selected_receipt_without_recording_machine_paths(self):
        payload = archive_with("daprd")
        url = "https://github.com/dapr/dapr/releases/download/v1.19.3/daprd_linux_amd64.tar.gz"
        identity = {"asset": "daprd_linux_amd64.tar.gz", "url": url, "archiveAuthority": "Builds",
                    "archiveSha256": runtime.sha256(payload), "executableSha256": runtime.sha256(b"executable")}
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            scratch = root / "scratch"
            scratch.mkdir()
            destination = scratch / "runtime"
            evidence = root / "runtime.json"
            with (mock.patch.dict(os.environ, {"TMPDIR": str(scratch)}),
                  mock.patch.object(runtime, "git_document"),
                  mock.patch.object(runtime, "archive_identities", return_value=[("daprd", identity)]),
                  mock.patch.object(runtime, "fetch", return_value=payload),
                  mock.patch.object(runtime, "observe_versions") as observe):
                runtime.install(root, root, destination, evidence)
                observe.assert_called_once_with(destination)
                with self.assertRaisesRegex(runtime.RuntimeMismatch, "already exists"):
                    runtime.install(root, root, destination, evidence)
            self.assertEqual(identity["executableSha256"], runtime.sha256((destination / "daprd").read_bytes()))
            selected = (destination / "selected-runtime.json").read_bytes()
            self.assertEqual({"version": "1.19.3", "binaries": {"daprd": identity["executableSha256"]}},
                             json.loads(selected))
            self.assertEqual(runtime.sha256(selected), json.loads(evidence.read_bytes())["selectedRuntimeSha256"])
            self.assertNotIn(str(root), evidence.read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main()
