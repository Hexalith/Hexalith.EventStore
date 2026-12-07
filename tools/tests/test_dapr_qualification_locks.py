"""Verify product Dapr qualification locks and catalog consistency without governing the centrally owned Builds pin."""

from __future__ import annotations

import json
from pathlib import Path
import shutil
import tempfile
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]

EXPECTED_DAPR_RUNTIME_VERSION = "1.19.2"
EXPECTED_DAPR_CLI_VERSION = "1.19.1"
EXPECTED_DAPR_SDK_VERSION = "1.19.1"

EXPECTED_DAPR_PACKAGES = (
    "Dapr.Client",
    "Dapr.AspNetCore",
    "Dapr.Actors.AspNetCore",
    "Dapr.Actors.Generators",
    "Dapr.Actors",
    "Dapr.AI",
    "Dapr.AI.Microsoft.Extensions",
    "Dapr.Workflow",
)

EXPECTED_DAPR_TOOLCHAIN_DIGESTS = {
    ("cli", "1.19.1", "dapr_linux_amd64.tar.gz"): (
        "6e9a339d261e430e5914909cc4443572573c197c174c3e14504c34116831de3b"
    ),
    ("runtime", "1.19.2", "daprd_linux_amd64.tar.gz"): (
        "a5ab822a607f158666c214b918785698883202278312d931da63a6c24d61c8e4"
    ),
    ("runtime", "1.19.2", "placement_linux_amd64.tar.gz"): (
        "36cb7525818db7465f0ffd738e6b8e516e4fa550f6649bbd7d2b2ec10a41fa40"
    ),
    ("runtime", "1.19.2", "scheduler_linux_amd64.tar.gz"): (
        "493e6c7d3475742cc93c00326f0028f11aa3aced7cef5a8bcff9b825a710b538"
    ),
}

KAFKA_LOCK_RELPATHS = (
    "deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json",
    "deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json",
)


def _local_name(tag: str) -> str:
    return tag.rsplit("}", 1)[-1]


def _exact_value(actual: object, expected: object) -> bool:
    return type(actual) is type(expected) and actual == expected


def _nested_dict_get(mapping: object, *keys: str) -> object:
    current = mapping
    for key in keys:
        if not isinstance(current, dict):
            return None
        current = current.get(key)
    return current


def verify_dapr_qualification_locks(repo_root: Path) -> list[str]:
    """Validate EventStore Kafka-only Dapr locks and live Builds catalog Dapr SDK alignment."""
    errors: list[str] = []
    builds_dir = repo_root / "references" / "Hexalith.Builds"

    toolchain_path = builds_dir / "Props" / "dapr-toolchain-sha256.json"
    toolchain_data: dict | None = None
    if not toolchain_path.is_file():
        errors.append("dapr-toolchain-sha256.json: missing Props/dapr-toolchain-sha256.json")
    else:
        try:
            parsed = json.loads(toolchain_path.read_text(encoding="utf-8"))
        except (UnicodeDecodeError, json.JSONDecodeError) as exc:
            errors.append(f"dapr-toolchain-sha256.json: failed to parse JSON ({exc})")
        else:
            if not isinstance(parsed, dict):
                errors.append(f"dapr-toolchain-sha256.json: expected JSON object, got {type(parsed).__name__}")
            else:
                toolchain_data = parsed

    if toolchain_data is not None:
        if not _exact_value(toolchain_data.get("schema"), "hexalith.builds.dapr-toolchain-sha256.v1"):
            errors.append(
                "dapr-toolchain-sha256.json:schema: expected 'hexalith.builds.dapr-toolchain-sha256.v1', "
                f"got {toolchain_data.get('schema')!r}"
            )
        for (section, ver, archive_name), expected_digest in EXPECTED_DAPR_TOOLCHAIN_DIGESTS.items():
            actual_digest = _nested_dict_get(toolchain_data, section, ver, archive_name)
            if not _exact_value(actual_digest, expected_digest):
                errors.append(
                    f"dapr-toolchain-sha256.json:{section}.{ver}.{archive_name}: "
                    f"expected {expected_digest}, got {actual_digest!r}"
                )

    for lock_relpath in KAFKA_LOCK_RELPATHS:
        lock_path = repo_root / lock_relpath
        lock_data: dict | None = None
        if not lock_path.is_file():
            errors.append(f"{lock_relpath}: missing lock file")
        else:
            try:
                parsed_lock = json.loads(lock_path.read_text(encoding="utf-8"))
            except (UnicodeDecodeError, json.JSONDecodeError) as exc:
                errors.append(f"{lock_relpath}: failed to parse JSON ({exc})")
            else:
                if not isinstance(parsed_lock, dict):
                    errors.append(f"{lock_relpath}: expected JSON object, got {type(parsed_lock).__name__}")
                else:
                    lock_data = parsed_lock

        if lock_data is not None:
            for field_path, expected in (
                (("runtime", "version"), EXPECTED_DAPR_RUNTIME_VERSION),
                (("runtime", "cliVersion"), EXPECTED_DAPR_CLI_VERSION),
                (("sdk", "version"), EXPECTED_DAPR_SDK_VERSION),
            ):
                actual = _nested_dict_get(lock_data, *field_path)
                if not _exact_value(actual, expected):
                    errors.append(f"{lock_relpath}:{'.'.join(field_path)}: expected {expected!r}, got {actual!r}")

            lock_archives = _nested_dict_get(lock_data, "runtime", "archives")
            if not isinstance(lock_archives, dict):
                errors.append(f"{lock_relpath}:runtime.archives: expected object")
            elif toolchain_data is not None:
                for lock_key, (section, ver, archive_name) in (
                    ("dapr", ("cli", "1.19.1", "dapr_linux_amd64.tar.gz")),
                    ("daprd", ("runtime", "1.19.2", "daprd_linux_amd64.tar.gz")),
                    ("placement", ("runtime", "1.19.2", "placement_linux_amd64.tar.gz")),
                    ("scheduler", ("runtime", "1.19.2", "scheduler_linux_amd64.tar.gz")),
                ):
                    lock_entry = lock_archives.get(lock_key)
                    if not isinstance(lock_entry, dict):
                        errors.append(f"{lock_relpath}:runtime.archives.{lock_key}: expected object")
                        continue
                    lock_sha = lock_entry.get("sha256")
                    builds_sha = _nested_dict_get(toolchain_data, section, ver, archive_name)
                    if not _exact_value(lock_sha, builds_sha):
                        errors.append(
                            f"dapr-toolchain-sha256.json:{section}.{ver}.{archive_name}: "
                            f"diverges from {lock_relpath} runtime.archives.{lock_key}.sha256 "
                            f"({builds_sha!r} != {lock_sha!r})"
                        )

    props_path = builds_dir / "Props" / "Directory.Packages.props"
    if not props_path.is_file():
        errors.append("Directory.Packages.props: missing Props/Directory.Packages.props")
    else:
        try:
            props_root = ET.fromstring(props_path.read_text(encoding="utf-8"))
        except (UnicodeDecodeError, ET.ParseError) as exc:
            errors.append(f"Directory.Packages.props: failed to parse XML ({exc})")
        else:
            cli_elems = [e for e in props_root.iter() if _local_name(e.tag) == "HexalithDaprCliVersion"]
            if len(cli_elems) != 1 or (cli_elems[0].text or "").strip() != EXPECTED_DAPR_CLI_VERSION:
                errors.append("Directory.Packages.props:HexalithDaprCliVersion: expected 1.19.1")

            dapr_pkg_versions: dict[str, list[str | None]] = {}
            for elem in props_root.iter():
                if _local_name(elem.tag) != "PackageVersion":
                    continue
                include = elem.attrib.get("Include", "")
                if include.startswith("Dapr."):
                    dapr_pkg_versions.setdefault(include, []).append(elem.attrib.get("Version"))

            expected_dapr_set = set(EXPECTED_DAPR_PACKAGES)
            extra_dapr = sorted(set(dapr_pkg_versions) - expected_dapr_set)
            if extra_dapr:
                errors.append(f"Directory.Packages.props:Dapr.*: unexpected PackageVersion entries {extra_dapr}")
            for pkg_name in EXPECTED_DAPR_PACKAGES:
                versions = dapr_pkg_versions.get(pkg_name, [])
                if len(versions) != 1 or versions[0] != EXPECTED_DAPR_SDK_VERSION:
                    errors.append(
                        f"Directory.Packages.props:{pkg_name}: expected {EXPECTED_DAPR_SDK_VERSION!r}, got {versions!r}"
                    )

    return errors


class DaprQualificationLocksTests(unittest.TestCase):
    def test_live_dapr_qualification_locks_and_catalog_sdk_align(self) -> None:
        self.assertEqual([], verify_dapr_qualification_locks(ROOT))

    def test_tampered_kafka_lock_digest_fails_closed(self) -> None:
        with tempfile.TemporaryDirectory(prefix="dapr-lock-tamper-") as tmp:
            repo = Path(tmp) / "repo"
            for rel in (
                *KAFKA_LOCK_RELPATHS,
                "references/Hexalith.Builds/Props/dapr-toolchain-sha256.json",
                "references/Hexalith.Builds/Props/Directory.Packages.props",
            ):
                dst = repo / rel
                dst.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(ROOT / rel, dst)
            self.assertEqual([], verify_dapr_qualification_locks(repo))

            lock_file = repo / KAFKA_LOCK_RELPATHS[1]
            data = json.loads(lock_file.read_text(encoding="utf-8"))
            data["runtime"]["archives"]["daprd"]["sha256"] = "0" * 64
            lock_file.write_text(json.dumps(data), encoding="utf-8")
            errors = verify_dapr_qualification_locks(repo)
            self.assertTrue(any("daprd" in err for err in errors), errors)


if __name__ == "__main__":
    unittest.main()
