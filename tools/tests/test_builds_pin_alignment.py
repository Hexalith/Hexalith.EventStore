"""Verify the active Builds release pin and replay the historical Story 3.21 C1 identity."""

from __future__ import annotations

import hashlib
import json
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]

@dataclass(frozen=True)
class BuildsPin:
    version: str
    commit: str
    tree: str
    publication_sha256: str
    artifact_run: int
    artifact_id: int
    artifact_digest: str
    cli_archive_sha256: str
    tooling_dll_sha256: str

    @property
    def tag(self) -> str:
        return f"v{self.version}"

    @property
    def tag_ref(self) -> str:
        return f"refs/tags/{self.tag}"

    @property
    def publication_relpath(self) -> str:
        return f"deploy/dapr/qualification/public-identities/builds-{self.tag}/hexalith-package-publication.v1.json"


# The frozen C1 receipt remains tied to this exact historical publication.
STORY_3_21_C1_PIN = BuildsPin(
    version="6.12.2",
    commit="9ebef3185051adc0dc0c0393e9c33998f048d712",
    tree="ff6e7b1b14bd52563be1cb30fff99c88585fd9c8",
    publication_sha256="d007b6dd2cdfa6885ab45642bb1eb9cb8252cd1f374604b04d1c841ef5d27dac",
    artifact_run=46589344222,
    artifact_id=15459042264,
    artifact_digest="sha256:870318053c1a8c5c2dbdf548cfb131b222fd22b056ace7f7b4cb37cb13818cd2",
    cli_archive_sha256="2e02e6b483701c9f4ad31d721f81b10ef4f763d207a0b3351f6cc85e7eed13c9",
    tooling_dll_sha256="4416c0612a1026850391821b440e14561c371720858663cda66b06ddc7533397",
)

# Only the active published tuple is accepted by the live checkout gate.
ACTIVE_PIN = BuildsPin(
    version="6.13.0",
    commit="46ccf74424acb17366f556aec3222ad2b6c8d99f",
    tree="5945a55fa2e572228d6ab8dd0f3cfbe793d444c8",
    publication_sha256="31a248453fc273ea8ef4efc6baab7632208d6035df69a695c40d9a7877f430fd",
    artifact_run=46847446799,
    artifact_id=15585989600,
    artifact_digest="sha256:632400318bfa1d3327d6170fcad4df2614213c086df7718d4476f3adcab2f474",
    cli_archive_sha256="9a9d5681cb459c5df1b6a5764927f79a09a4ee03019f36a9acec7f5a47d73ac0",
    tooling_dll_sha256="677b0622e5bbcd8c92ac8e1d879bbb453a429de386041b13f58a174f31674c5b",
)

EXPECTED_PUBLICATION_SIZE = 50_575
MAX_COMMITTED_FILE_BYTES = 1_048_576
EXPECTED_CLI_PACKAGE_ID = "Hexalith.Builds.Module.Cli"
EXPECTED_CLI_TOOL_KEY = "hexalith.builds.module.cli"
EXPECTED_CLI_FILES_COUNT = 330
EXPECTED_TOOLING_DLL_KEY = "tools/net11.0/any/Hexalith.Builds.Tooling.dll"

EXPECTED_TOOL_FIELDS = frozenset({"version", "commands", "rollForward"})
EXPECTED_OTHER_TOOLS = {
    "defaultdocumentation.console": {
        "version": "1.2.6",
        "commands": ["defaultdocumentation"],
        "rollForward": False,
    },
    "hexalith.eventstore.admin.cli": {
        "version": "5.3.0",
        "commands": ["eventstore-admin"],
        "rollForward": False,
    },
}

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

KAFKA_LOCK_RELPATH = "deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v1.json"
KAFKA_V2_LOCK_RELPATH = "deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json"
KAFKA_LOCK_RELPATHS = (KAFKA_LOCK_RELPATH, KAFKA_V2_LOCK_RELPATH)


def _local_name(tag: str) -> str:
    return tag.rsplit("}", 1)[-1]


def _exact_value(actual: object, expected: object) -> bool:
    return type(actual) is type(expected) and actual == expected


def _run_git(cwd: Path, *args: str) -> subprocess.CompletedProcess[str]:
    env = {key: value for key, value in os.environ.items() if not key.startswith("GIT_")}
    return subprocess.run(
        ["git", *args],
        cwd=cwd,
        env=env,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        text=True,
        check=False,
    )


def _nested_dict_get(mapping: object, *keys: str) -> object:
    current = mapping
    for key in keys:
        if not isinstance(current, dict):
            return None
        current = current.get(key)
    return current


def verify_builds_pin_alignment(repo_root: Path, *, pin: BuildsPin = ACTIVE_PIN) -> list[str]:
    """Validate a known Builds publication tuple and return fail-closed error strings."""
    errors: list[str] = []

    pub_path = repo_root / pin.publication_relpath
    pub_data: dict | None = None
    if not pub_path.is_file():
        errors.append(f"publication.path: missing retained manifest at {pin.publication_relpath}")
    else:
        raw_bytes = pub_path.read_bytes()
        if len(raw_bytes) > MAX_COMMITTED_FILE_BYTES:
            errors.append(
                f"publication.size: {len(raw_bytes)} exceeds committed-file limit {MAX_COMMITTED_FILE_BYTES}"
            )
        if len(raw_bytes) != EXPECTED_PUBLICATION_SIZE:
            errors.append(
                f"publication.size: expected {EXPECTED_PUBLICATION_SIZE}, got {len(raw_bytes)}"
            )
        actual_pub_sha256 = hashlib.sha256(raw_bytes).hexdigest()
        if actual_pub_sha256 != pin.publication_sha256:
            errors.append(
                f"publication.fileSha256: expected {pin.publication_sha256}, got {actual_pub_sha256}"
            )
        try:
            parsed_pub = json.loads(raw_bytes.decode("utf-8"))
        except (UnicodeDecodeError, json.JSONDecodeError) as exc:
            errors.append(f"publication.json: failed to parse JSON ({exc})")
        else:
            if not isinstance(parsed_pub, dict):
                errors.append(
                    f"publication.json: expected JSON object, got {type(parsed_pub).__name__}"
                )
            else:
                pub_data = parsed_pub

    if pub_data is not None:
        if not _exact_value(pub_data.get("schema"), "hexalith.package-publication.v1"):
            errors.append(
                f"publication.schema: expected 'hexalith.package-publication.v1', got {pub_data.get('schema')!r}"
            )
        if not _exact_value(pub_data.get("repository"), "Hexalith/Hexalith.Builds"):
            errors.append(
                f"publication.repository: expected 'Hexalith/Hexalith.Builds', got {pub_data.get('repository')!r}"
            )
        if not _exact_value(pub_data.get("version"), pin.version):
            errors.append(
                f"publication.version: expected {pin.version!r}, got {pub_data.get('version')!r}"
            )
        if not _exact_value(pub_data.get("sha"), pin.commit):
            errors.append(
                f"publication.sha: expected {pin.commit!r}, got {pub_data.get('sha')!r}"
            )
        if not _exact_value(pub_data.get("artifactRun"), pin.artifact_run):
            errors.append(
                f"publication.artifactRun: expected {pin.artifact_run}, got {pub_data.get('artifactRun')!r}"
            )
        if not _exact_value(pub_data.get("artifactId"), pin.artifact_id):
            errors.append(
                f"publication.artifactId: expected {pin.artifact_id}, got {pub_data.get('artifactId')!r}"
            )
        if not _exact_value(pub_data.get("artifactDigest"), pin.artifact_digest):
            errors.append(
                f"publication.artifactDigest: expected {pin.artifact_digest!r}, "
                f"got {pub_data.get('artifactDigest')!r}"
            )

        packages = pub_data.get("packages")
        if not isinstance(packages, list):
            errors.append("publication.packages: expected JSON array")
        else:
            cli_entries = [
                entry
                for entry in packages
                if isinstance(entry, dict) and entry.get("id") == EXPECTED_CLI_PACKAGE_ID
            ]
            if len(cli_entries) != 1:
                errors.append(
                    f"publication.packages: expected exactly 1 {EXPECTED_CLI_PACKAGE_ID} entry, "
                    f"got {len(cli_entries)}"
                )
            else:
                cli_entry = cli_entries[0]
                archive_sha = cli_entry.get("archiveSha256")
                if not _exact_value(archive_sha, pin.cli_archive_sha256):
                    errors.append(
                        f"publication.packages[{EXPECTED_CLI_PACKAGE_ID}].archiveSha256: "
                        f"expected {pin.cli_archive_sha256}, got {archive_sha!r}"
                    )
                files_map = cli_entry.get("files")
                if not isinstance(files_map, dict):
                    errors.append(f"publication.packages[{EXPECTED_CLI_PACKAGE_ID}].files: expected object")
                else:
                    if len(files_map) != EXPECTED_CLI_FILES_COUNT:
                        errors.append(
                            f"publication.packages[{EXPECTED_CLI_PACKAGE_ID}].files.count: "
                            f"expected {EXPECTED_CLI_FILES_COUNT}, got {len(files_map)}"
                        )
                    tooling_sha = files_map.get(EXPECTED_TOOLING_DLL_KEY)
                    if not _exact_value(tooling_sha, pin.tooling_dll_sha256):
                        errors.append(
                            f"publication.packages[{EXPECTED_CLI_PACKAGE_ID}].files[{EXPECTED_TOOLING_DLL_KEY}]: "
                            f"expected {pin.tooling_dll_sha256}, got {tooling_sha!r}"
                        )

    tools_path = repo_root / ".config" / "dotnet-tools.json"
    if not tools_path.is_file():
        errors.append("dotnet-tools.json: missing .config/dotnet-tools.json")
    else:
        tools_data: dict | None = None
        try:
            parsed_tools = json.loads(tools_path.read_text(encoding="utf-8"))
        except (UnicodeDecodeError, json.JSONDecodeError) as exc:
            errors.append(f"dotnet-tools.json: failed to parse JSON ({exc})")
        else:
            if not isinstance(parsed_tools, dict):
                errors.append(
                    f"dotnet-tools.json: expected JSON object, got {type(parsed_tools).__name__}"
                )
            else:
                tools_data = parsed_tools

        if tools_data is not None:
            manifest_version = tools_data.get("version")
            if not _exact_value(manifest_version, 1):
                errors.append(
                    f"dotnet-tools.json:version: expected int 1, got {manifest_version!r} "
                    f"({type(manifest_version).__name__})"
                )
            is_root = tools_data.get("isRoot")
            if is_root is not True:
                errors.append(f"dotnet-tools.json:isRoot: expected True, got {is_root!r}")

            tools = tools_data.get("tools")
            if not isinstance(tools, dict):
                errors.append("dotnet-tools.json:tools: expected object")
            else:
                expected_keys = set(EXPECTED_OTHER_TOOLS) | {EXPECTED_CLI_TOOL_KEY}
                if set(tools.keys()) != expected_keys:
                    errors.append(
                        f"dotnet-tools.json:tools: expected keys {sorted(expected_keys)}, got {sorted(tools.keys())}"
                    )
                expected_all_tools = {
                    **EXPECTED_OTHER_TOOLS,
                    EXPECTED_CLI_TOOL_KEY: {
                        "version": pin.version,
                        "commands": ["hexalith-module"],
                        "rollForward": False,
                    },
                }
                for tool_name, expected_spec in expected_all_tools.items():
                    actual_tool = tools.get(tool_name)
                    if not isinstance(actual_tool, dict):
                        errors.append(f"dotnet-tools.json:tools.{tool_name}: expected object")
                        continue
                    if set(actual_tool.keys()) != EXPECTED_TOOL_FIELDS:
                        errors.append(
                            f"dotnet-tools.json:tools.{tool_name}: expected keys "
                            f"{sorted(EXPECTED_TOOL_FIELDS)}, got {sorted(actual_tool.keys())}"
                        )
                    for field, expected_value in expected_spec.items():
                        actual_value = actual_tool.get(field)
                        if not _exact_value(actual_value, expected_value):
                            errors.append(
                                f"dotnet-tools.json:tools.{tool_name}.{field}: "
                                f"expected {expected_value!r}, got {actual_value!r}"
                            )
                cli_tool = tools.get(EXPECTED_CLI_TOOL_KEY)
                if (
                    isinstance(cli_tool, dict)
                    and pub_data is not None
                    and pub_data.get("version") is not None
                    and not _exact_value(cli_tool.get("version"), pub_data.get("version"))
                ):
                    errors.append(
                        f"dotnet-tools.json:tools.{EXPECTED_CLI_TOOL_KEY}.version: "
                        f"diverges from publication.version ({cli_tool.get('version')!r} != {pub_data.get('version')!r})"
                    )

    builds_dir = repo_root / "references" / "Hexalith.Builds"
    if not builds_dir.is_dir():
        errors.append("references/Hexalith.Builds: missing submodule directory")
    else:
        toplevel_proc = _run_git(builds_dir, "rev-parse", "--show-toplevel")
        if toplevel_proc.returncode != 0:
            errors.append(
                f"references/Hexalith.Builds:toplevel: git rev-parse --show-toplevel failed "
                f"({toplevel_proc.stderr.strip()})"
            )
        else:
            actual_toplevel = Path(toplevel_proc.stdout.strip()).resolve()
            expected_toplevel = builds_dir.resolve()
            if actual_toplevel != expected_toplevel:
                errors.append(
                    f"references/Hexalith.Builds:toplevel: expected submodule repo root "
                    f"{expected_toplevel}, got {actual_toplevel}"
                )

        head_proc = _run_git(builds_dir, "rev-parse", "HEAD")
        if head_proc.returncode != 0:
            errors.append(f"references/Hexalith.Builds:HEAD: git rev-parse failed ({head_proc.stderr.strip()})")
        else:
            actual_head = head_proc.stdout.strip()
            if actual_head != pin.commit:
                errors.append(
                    f"references/Hexalith.Builds:HEAD: expected {pin.commit}, got {actual_head}"
                )
            if pub_data is not None and pub_data.get("sha") and actual_head != pub_data["sha"]:
                errors.append(
                    f"references/Hexalith.Builds:HEAD: diverges from publication.sha "
                    f"({actual_head} != {pub_data['sha']})"
                )

        tree_proc = _run_git(builds_dir, "rev-parse", "HEAD^{tree}")
        if tree_proc.returncode != 0:
            errors.append(
                f"references/Hexalith.Builds:tree: git rev-parse HEAD^{{tree}} failed ({tree_proc.stderr.strip()})"
            )
        else:
            actual_tree = tree_proc.stdout.strip()
            if actual_tree != pin.tree:
                errors.append(
                    f"references/Hexalith.Builds:tree: expected {pin.tree}, got {actual_tree}"
                )

        tag_proc = _run_git(builds_dir, "rev-parse", "--verify", f"{pin.tag_ref}^{{commit}}")
        if tag_proc.returncode != 0:
            errors.append(
                f"references/Hexalith.Builds:tag.{pin.tag}: missing tag {pin.tag_ref} "
                f"({tag_proc.stderr.strip()})"
            )
        elif head_proc.returncode == 0 and tag_proc.stdout.strip() != head_proc.stdout.strip():
            errors.append(
                f"references/Hexalith.Builds:tag.{pin.tag}: {pin.tag_ref} resolves to "
                f"{tag_proc.stdout.strip()}, HEAD is {head_proc.stdout.strip()}"
            )

        status_proc = _run_git(builds_dir, "status", "--porcelain")
        if status_proc.returncode != 0:
            errors.append(f"references/Hexalith.Builds:status: git status failed ({status_proc.stderr.strip()})")
        elif status_proc.stdout.strip():
            errors.append(f"references/Hexalith.Builds:status: dirty working tree ({status_proc.stdout.strip()})")

        sub_proc = _run_git(builds_dir, "submodule", "status")
        if sub_proc.returncode != 0:
            errors.append(
                f"references/Hexalith.Builds:submodules: git submodule status failed ({sub_proc.stderr.strip()})"
            )
        else:
            for line in sub_proc.stdout.splitlines():
                if line.strip() and not line.startswith("-"):
                    errors.append(
                        f"references/Hexalith.Builds:submodules: nested submodule must remain uninitialized ({line!r})"
                    )

        toolchain_path = builds_dir / "Props" / "dapr-toolchain-sha256.json"
        toolchain_data: dict | None = None
        if not toolchain_path.is_file():
            errors.append("dapr-toolchain-sha256.json: missing Props/dapr-toolchain-sha256.json")
        else:
            try:
                parsed_toolchain = json.loads(toolchain_path.read_text(encoding="utf-8"))
            except (UnicodeDecodeError, json.JSONDecodeError) as exc:
                errors.append(f"dapr-toolchain-sha256.json: failed to parse JSON ({exc})")
            else:
                if not isinstance(parsed_toolchain, dict):
                    errors.append(
                        f"dapr-toolchain-sha256.json: expected JSON object, got {type(parsed_toolchain).__name__}"
                    )
                else:
                    toolchain_data = parsed_toolchain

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
                        errors.append(
                            f"{lock_relpath}: expected JSON object, got {type(parsed_lock).__name__}"
                        )
                    else:
                        lock_data = parsed_lock

            if lock_data is not None:
                lock_runtime_ver = _nested_dict_get(lock_data, "runtime", "version")
                if not _exact_value(lock_runtime_ver, EXPECTED_DAPR_RUNTIME_VERSION):
                    errors.append(
                        f"{lock_relpath}:runtime.version: expected {EXPECTED_DAPR_RUNTIME_VERSION!r}, "
                        f"got {lock_runtime_ver!r}"
                    )
                lock_cli_ver = _nested_dict_get(lock_data, "runtime", "cliVersion")
                if not _exact_value(lock_cli_ver, EXPECTED_DAPR_CLI_VERSION):
                    errors.append(
                        f"{lock_relpath}:runtime.cliVersion: expected {EXPECTED_DAPR_CLI_VERSION!r}, "
                        f"got {lock_cli_ver!r}"
                    )
                lock_sdk_ver = _nested_dict_get(lock_data, "sdk", "version")
                if not _exact_value(lock_sdk_ver, EXPECTED_DAPR_SDK_VERSION):
                    errors.append(
                        f"{lock_relpath}:sdk.version: expected {EXPECTED_DAPR_SDK_VERSION!r}, "
                        f"got {lock_sdk_ver!r}"
                    )

                lock_archives = _nested_dict_get(lock_data, "runtime", "archives")
                if not isinstance(lock_archives, dict):
                    errors.append(f"{lock_relpath}:runtime.archives: expected object")
                elif toolchain_data is not None:
                    lock_pairs = [
                        ("dapr", ("cli", "1.19.1", "dapr_linux_amd64.tar.gz")),
                        ("daprd", ("runtime", "1.19.2", "daprd_linux_amd64.tar.gz")),
                        ("placement", ("runtime", "1.19.2", "placement_linux_amd64.tar.gz")),
                        ("scheduler", ("runtime", "1.19.2", "scheduler_linux_amd64.tar.gz")),
                    ]
                    for lock_key, (section, ver, archive_name) in lock_pairs:
                        lock_entry = lock_archives.get(lock_key)
                        if not isinstance(lock_entry, dict):
                            errors.append(
                                f"{lock_relpath}:runtime.archives.{lock_key}: expected object"
                            )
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
                for prop_name, expected_val in (
                    ("HexalithDaprRuntimeVersion", EXPECTED_DAPR_RUNTIME_VERSION),
                    ("HexalithDaprCliVersion", EXPECTED_DAPR_CLI_VERSION),
                ):
                    prop_elems = [
                        elem
                        for elem in props_root.iter()
                        if _local_name(elem.tag) == prop_name
                    ]
                    if len(prop_elems) != 1:
                        errors.append(
                            f"Directory.Packages.props:{prop_name}: expected exactly 1 declaration, "
                            f"got {len(prop_elems)}"
                        )
                    else:
                        actual_val = (prop_elems[0].text or "").strip()
                        if actual_val != expected_val:
                            errors.append(
                                f"Directory.Packages.props:{prop_name}: expected {expected_val!r}, "
                                f"got {actual_val!r}"
                            )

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
                    errors.append(
                        f"Directory.Packages.props:Dapr.*: unexpected PackageVersion entries {extra_dapr}"
                    )
                for pkg_name in EXPECTED_DAPR_PACKAGES:
                    versions = dapr_pkg_versions.get(pkg_name, [])
                    if len(versions) != 1:
                        errors.append(
                            f"Directory.Packages.props:{pkg_name}: expected exactly 1 PackageVersion, "
                            f"got {len(versions)}"
                        )
                    elif versions[0] != EXPECTED_DAPR_SDK_VERSION:
                        errors.append(
                            f"Directory.Packages.props:{pkg_name}: expected {EXPECTED_DAPR_SDK_VERSION!r}, "
                            f"got {versions[0]!r}"
                        )

    return errors


def _make_disposable_repo(tmp_dir: Path, pin: BuildsPin = ACTIVE_PIN) -> Path:
    """Create a minimal disposable copy of the aligned inputs for tamper testing."""
    repo = tmp_dir / "repo"
    (repo / ".config").mkdir(parents=True)
    tools_path = repo / ".config" / "dotnet-tools.json"
    shutil.copy2(ROOT / ".config" / "dotnet-tools.json", tools_path)
    if pin != ACTIVE_PIN:
        tools = json.loads(tools_path.read_bytes())
        tools["tools"][EXPECTED_CLI_TOOL_KEY]["version"] = pin.version
        tools_path.write_text(json.dumps(tools, indent=2) + "\n", encoding="utf-8")

    pub_dst = repo / pin.publication_relpath
    pub_dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(ROOT / pin.publication_relpath, pub_dst)

    for lock_relpath in KAFKA_LOCK_RELPATHS:
        lock_dst = repo / lock_relpath
        lock_dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(ROOT / lock_relpath, lock_dst)

    builds_dst = repo / "references" / "Hexalith.Builds"
    builds_dst.parent.mkdir(parents=True, exist_ok=True)
    clone_proc = _run_git(
        tmp_dir,
        "clone",
        "--quiet",
        "--no-checkout",
        str(ROOT / "references" / "Hexalith.Builds"),
        str(builds_dst),
    )
    if clone_proc.returncode != 0:
        raise RuntimeError(f"local Builds clone failed: {clone_proc.stderr}")
    checkout_proc = _run_git(builds_dst, "checkout", "--quiet", pin.tag_ref)
    if checkout_proc.returncode != 0:
        raise RuntimeError(f"local Builds checkout failed: {checkout_proc.stderr}")
    return repo


class BuildsPinAlignmentTests(unittest.TestCase):
    def test_real_repository_pin_alignment_passes(self) -> None:
        errors = verify_builds_pin_alignment(ROOT)
        self.assertEqual([], errors, f"Expected clean alignment, got errors: {errors}")

    def test_cli_verify_repo_exits_zero_on_real_repository(self) -> None:
        proc = subprocess.run(
            [sys.executable, "-B", str(Path(__file__).resolve()), "--verify-repo", str(ROOT)],
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            text=True,
            check=False,
        )
        self.assertEqual(0, proc.returncode, proc.stdout + proc.stderr)
        self.assertIn(f"PASS: Builds {ACTIVE_PIN.tag} pin alignment verified", proc.stdout)

    def test_disposable_clone_baseline_passes(self) -> None:
        with tempfile.TemporaryDirectory(prefix="builds-pin-align-") as tmp:
            repo = _make_disposable_repo(Path(tmp))
            self.assertEqual([], verify_builds_pin_alignment(repo))

    def test_historical_c1_tuple_is_preserved_but_cannot_satisfy_active_gate(self) -> None:
        with tempfile.TemporaryDirectory(prefix="builds-pin-align-c1-") as tmp:
            repo = _make_disposable_repo(Path(tmp), STORY_3_21_C1_PIN)
            self.assertEqual([], verify_builds_pin_alignment(repo, pin=STORY_3_21_C1_PIN))

            active_manifest = repo / ACTIVE_PIN.publication_relpath
            active_manifest.parent.mkdir(parents=True)
            shutil.copy2(ROOT / ACTIVE_PIN.publication_relpath, active_manifest)
            errors = verify_builds_pin_alignment(repo)
            self.assertTrue(any(error.startswith("references/Hexalith.Builds:HEAD:") for error in errors), errors)
            self.assertTrue(
                any(error.startswith(f"dotnet-tools.json:tools.{EXPECTED_CLI_TOOL_KEY}.version:") for error in errors),
                errors,
            )

    def test_mutated_dotnet_tools_cli_version_fails_closed(self) -> None:
        with tempfile.TemporaryDirectory(prefix="builds-pin-align-") as tmp:
            repo = _make_disposable_repo(Path(tmp))
            tools_path = repo / ".config" / "dotnet-tools.json"
            data = json.loads(tools_path.read_text(encoding="utf-8"))
            data["tools"][EXPECTED_CLI_TOOL_KEY]["version"] = "6.8.5"
            tools_path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")

            proc = subprocess.run(
                [sys.executable, "-B", str(Path(__file__).resolve()), "--verify-repo", str(repo)],
                stdout=subprocess.PIPE,
                stderr=subprocess.PIPE,
                text=True,
                check=False,
            )
            self.assertNotEqual(0, proc.returncode)
            self.assertIn(f"dotnet-tools.json:tools.{EXPECTED_CLI_TOOL_KEY}.version", proc.stderr)

    def test_mutated_unrelated_dotnet_tool_and_strict_types_fail_closed(self) -> None:
        with tempfile.TemporaryDirectory(prefix="builds-pin-align-") as tmp:
            repo = _make_disposable_repo(Path(tmp))
            tools_path = repo / ".config" / "dotnet-tools.json"
            data = json.loads(tools_path.read_text(encoding="utf-8"))
            data["version"] = True
            data["isRoot"] = False
            data["tools"]["defaultdocumentation.console"]["version"] = "1.2.7"
            data["tools"]["defaultdocumentation.console"]["rollForward"] = 0
            data["tools"]["defaultdocumentation.console"]["extraField"] = "unexpected"
            tools_path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")

            errors = verify_builds_pin_alignment(repo)
            self.assertTrue(any("dotnet-tools.json:version" in err for err in errors), errors)
            self.assertTrue(any("dotnet-tools.json:isRoot" in err for err in errors), errors)
            self.assertTrue(
                any("dotnet-tools.json:tools.defaultdocumentation.console.version" in err for err in errors),
                errors,
            )
            self.assertTrue(
                any("dotnet-tools.json:tools.defaultdocumentation.console.rollForward" in err for err in errors),
                errors,
            )
            self.assertTrue(
                any("dotnet-tools.json:tools.defaultdocumentation.console: expected keys" in err for err in errors),
                errors,
            )

    def test_non_dict_json_files_fail_closed(self) -> None:
        with tempfile.TemporaryDirectory(prefix="builds-pin-align-") as tmp:
            repo = _make_disposable_repo(Path(tmp))
            (repo / ".config" / "dotnet-tools.json").write_text("[]\n", encoding="utf-8")
            (repo / "references" / "Hexalith.Builds" / "Props" / "dapr-toolchain-sha256.json").write_text(
                "null\n", encoding="utf-8"
            )
            (repo / ACTIVE_PIN.publication_relpath).write_text("[]\n", encoding="utf-8")

            errors = verify_builds_pin_alignment(repo)
            self.assertTrue(any("dotnet-tools.json: expected JSON object" in err for err in errors), errors)
            self.assertTrue(
                any("dapr-toolchain-sha256.json: expected JSON object" in err for err in errors),
                errors,
            )
            self.assertTrue(any("publication.json: expected JSON object" in err for err in errors), errors)

    def test_mutated_publication_fields_and_duplicates_fail_closed(self) -> None:
        with tempfile.TemporaryDirectory(prefix="builds-pin-align-") as tmp:
            repo = _make_disposable_repo(Path(tmp))
            pub_path = repo / ACTIVE_PIN.publication_relpath
            data = json.loads(pub_path.read_text(encoding="utf-8"))
            data["version"] = "6.12.1"
            data["sha"] = "6d560cb3726c95ce3d2a574cb2bf692d8dda6223"
            data["artifactDigest"] = "sha256:" + "0" * 64
            cli_pkg = next(p for p in data["packages"] if p["id"] == EXPECTED_CLI_PACKAGE_ID)
            cli_pkg["archiveSha256"] = "0" * 64
            cli_pkg["files"][EXPECTED_TOOLING_DLL_KEY] = "f" * 64
            cli_pkg["files"]["extra/tampered.txt"] = "a" * 64
            pub_path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")

            proc = subprocess.run(
                [sys.executable, "-B", str(Path(__file__).resolve()), "--verify-repo", str(repo)],
                stdout=subprocess.PIPE,
                stderr=subprocess.PIPE,
                text=True,
                check=False,
            )
            self.assertNotEqual(0, proc.returncode)
            for needle in (
                "publication.fileSha256",
                "publication.version",
                "publication.sha",
                "publication.artifactDigest",
                f"publication.packages[{EXPECTED_CLI_PACKAGE_ID}].archiveSha256",
                f"publication.packages[{EXPECTED_CLI_PACKAGE_ID}].files.count",
                EXPECTED_TOOLING_DLL_KEY,
            ):
                self.assertIn(needle, proc.stderr)

            # Duplicate CLI package entry must also be rejected.
            data["packages"].append(dict(cli_pkg))
            pub_path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")
            dup_errors = verify_builds_pin_alignment(repo)
            self.assertTrue(
                any(f"expected exactly 1 {EXPECTED_CLI_PACKAGE_ID} entry" in err for err in dup_errors),
                dup_errors,
            )

    def test_mutated_publication_bytes_only_and_missing_fail_closed(self) -> None:
        with tempfile.TemporaryDirectory(prefix="builds-pin-align-") as tmp:
            repo = _make_disposable_repo(Path(tmp))
            pub_path = repo / ACTIVE_PIN.publication_relpath
            pub_path.write_bytes(pub_path.read_bytes() + b"\n")

            errors = verify_builds_pin_alignment(repo)
            self.assertTrue(any("publication.fileSha256" in err for err in errors), errors)

            pub_path.unlink()
            missing_errors = verify_builds_pin_alignment(repo)
            self.assertTrue(any("publication.path" in err for err in missing_errors), missing_errors)

    def test_mutated_builds_commit_dirty_tree_and_same_tree_untagged_fail_closed(self) -> None:
        with tempfile.TemporaryDirectory(prefix="builds-pin-align-") as tmp:
            repo = _make_disposable_repo(Path(tmp))
            builds_dir = repo / "references" / "Hexalith.Builds"

            for git_args in (
                ("config", "user.name", "Test"),
                ("config", "user.email", "test@example.invalid"),
            ):
                proc = _run_git(builds_dir, *git_args)
                self.assertEqual(0, proc.returncode, proc.stderr)

            # A same-tree untagged commit cannot substitute for the published tag.
            empty_proc = _run_git(
                builds_dir,
                "commit",
                "--quiet",
                "--allow-empty",
                "--no-gpg-sign",
                "--no-verify",
                "-m",
                "test: same-tree untagged commit",
            )
            self.assertEqual(0, empty_proc.returncode, empty_proc.stderr)
            same_tree_errors = verify_builds_pin_alignment(repo)
            self.assertTrue(
                any("references/Hexalith.Builds:HEAD" in err for err in same_tree_errors),
                same_tree_errors,
            )
            self.assertTrue(
                any(f"references/Hexalith.Builds:tag.{ACTIVE_PIN.tag}" in err for err in same_tree_errors),
                same_tree_errors,
            )
            self.assertFalse(
                any("references/Hexalith.Builds:tree" in err for err in same_tree_errors),
                same_tree_errors,
            )

            # Dirty tree then tree-changing commit.
            (builds_dir / "tamper.txt").write_text("tamper\n", encoding="utf-8")
            dirty_errors = verify_builds_pin_alignment(repo)
            self.assertTrue(any("references/Hexalith.Builds:status" in err for err in dirty_errors), dirty_errors)

            for git_args in (
                ("add", "tamper.txt"),
                ("commit", "--quiet", "--no-gpg-sign", "--no-verify", "-m", "test: tamper"),
            ):
                proc = _run_git(builds_dir, *git_args)
                self.assertEqual(0, proc.returncode, proc.stderr)

            proc = subprocess.run(
                [sys.executable, "-B", str(Path(__file__).resolve()), "--verify-repo", str(repo)],
                stdout=subprocess.PIPE,
                stderr=subprocess.PIPE,
                text=True,
                check=False,
            )
            self.assertNotEqual(0, proc.returncode)
            self.assertIn("references/Hexalith.Builds:HEAD", proc.stderr)
            self.assertIn("references/Hexalith.Builds:tree", proc.stderr)

    def test_branch_spoofed_missing_tag_and_non_submodule_toplevel_fail_closed(self) -> None:
        with tempfile.TemporaryDirectory(prefix="builds-pin-align-") as tmp:
            repo = _make_disposable_repo(Path(tmp))
            builds_dir = repo / "references" / "Hexalith.Builds"

            # Delete the real tag and spoof it with a branch of the same name at HEAD.
            del_tag = _run_git(builds_dir, "tag", "-d", ACTIVE_PIN.tag)
            self.assertEqual(0, del_tag.returncode, del_tag.stderr)
            spoof_branch = _run_git(builds_dir, "branch", ACTIVE_PIN.tag, "HEAD")
            self.assertEqual(0, spoof_branch.returncode, spoof_branch.stderr)

            tag_errors = verify_builds_pin_alignment(repo)
            self.assertTrue(
                any(f"references/Hexalith.Builds:tag.{ACTIVE_PIN.tag}" in err for err in tag_errors),
                tag_errors,
            )

            # Remove Builds .git and make parent repo a git repo so --show-toplevel points to repo, not Builds.
            shutil.rmtree(builds_dir / ".git")
            init_proc = _run_git(repo, "init", "--quiet")
            self.assertEqual(0, init_proc.returncode, init_proc.stderr)
            toplevel_errors = verify_builds_pin_alignment(repo)
            self.assertTrue(
                any("references/Hexalith.Builds:toplevel" in err for err in toplevel_errors),
                toplevel_errors,
            )

    def test_mutated_dapr_toolchain_digests_including_placement_and_scheduler_fail_closed(self) -> None:
        with tempfile.TemporaryDirectory(prefix="builds-pin-align-") as tmp:
            repo = _make_disposable_repo(Path(tmp))
            toolchain_path = repo / "references" / "Hexalith.Builds" / "Props" / "dapr-toolchain-sha256.json"
            data = json.loads(toolchain_path.read_text(encoding="utf-8"))
            data["cli"]["1.19.1"]["dapr_linux_amd64.tar.gz"] = "2" * 64
            data["runtime"]["1.19.2"]["daprd_linux_amd64.tar.gz"] = "1" * 64
            data["runtime"]["1.19.2"]["placement_linux_amd64.tar.gz"] = "3" * 64
            data["runtime"]["1.19.2"]["scheduler_linux_amd64.tar.gz"] = "4" * 64
            toolchain_path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")

            proc = subprocess.run(
                [sys.executable, "-B", str(Path(__file__).resolve()), "--verify-repo", str(repo)],
                stdout=subprocess.PIPE,
                stderr=subprocess.PIPE,
                text=True,
                check=False,
            )
            self.assertNotEqual(0, proc.returncode)
            for needle in (
                "dapr-toolchain-sha256.json:cli.1.19.1.dapr_linux_amd64.tar.gz",
                "dapr-toolchain-sha256.json:runtime.1.19.2.daprd_linux_amd64.tar.gz",
                "dapr-toolchain-sha256.json:runtime.1.19.2.placement_linux_amd64.tar.gz",
                "dapr-toolchain-sha256.json:runtime.1.19.2.scheduler_linux_amd64.tar.gz",
            ):
                self.assertIn(needle, proc.stderr)

    def test_mutated_malformed_and_deleted_kafka_lock_fail_closed(self) -> None:
        for lock_relpath in KAFKA_LOCK_RELPATHS:
            with self.subTest(lock=lock_relpath), tempfile.TemporaryDirectory(prefix="builds-pin-align-") as tmp:
                repo = _make_disposable_repo(Path(tmp))
                lock_path = repo / lock_relpath

                # Mutated archive digest and versions.
                data = json.loads(lock_path.read_text(encoding="utf-8"))
                data["runtime"]["version"] = "1.19.1"
                data["runtime"]["cliVersion"] = "1.19.0"
                data["sdk"]["version"] = "1.19.0"
                data["runtime"]["archives"]["daprd"]["sha256"] = "9" * 64
                lock_path.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")
                mutated_errors = verify_builds_pin_alignment(repo)
                self.assertTrue(any(f"{lock_relpath}:runtime.version" in err for err in mutated_errors), mutated_errors)
                self.assertTrue(any(f"{lock_relpath}:runtime.cliVersion" in err for err in mutated_errors), mutated_errors)
                self.assertTrue(any(f"{lock_relpath}:sdk.version" in err for err in mutated_errors), mutated_errors)
                self.assertTrue(any(f"diverges from {lock_relpath}" in err for err in mutated_errors), mutated_errors)

                # Malformed nested structures (non-dict runtime/archives).
                lock_path.write_text(json.dumps({"runtime": {"archives": "not-a-dict"}}), encoding="utf-8")
                bad_nested_errors = verify_builds_pin_alignment(repo)
                self.assertTrue(
                    any(f"{lock_relpath}:runtime.archives: expected object" in err for err in bad_nested_errors),
                    bad_nested_errors,
                )

                # Non-dict JSON and invalid UTF-8 bytes.
                lock_path.write_text("[]\n", encoding="utf-8")
                self.assertTrue(
                    any(f"{lock_relpath}: expected JSON object" in err for err in verify_builds_pin_alignment(repo))
                )
                lock_path.write_bytes(b"\xff\xfe\x00")
                self.assertTrue(
                    any(f"{lock_relpath}: failed to parse JSON" in err for err in verify_builds_pin_alignment(repo))
                )

                # Deleted lock file.
                lock_path.unlink()
                missing_errors = verify_builds_pin_alignment(repo)
                self.assertTrue(
                    any(f"{lock_relpath}: missing lock file" in err for err in missing_errors),
                    missing_errors,
                )

    def test_mutated_xml_commented_non_client_dapr_and_malformed_props_fail_closed(self) -> None:
        with tempfile.TemporaryDirectory(prefix="builds-pin-align-") as tmp:
            repo = _make_disposable_repo(Path(tmp))
            props_path = repo / "references" / "Hexalith.Builds" / "Props" / "Directory.Packages.props"
            original = props_path.read_text(encoding="utf-8")

            # Comment out the real runtime pin (a regex would falsely match inside XML comments)
            # and drift a non-Dapr.Client package (Dapr.Workflow).
            mutated = original.replace(
                "<HexalithDaprRuntimeVersion>1.19.2</HexalithDaprRuntimeVersion>",
                "<!-- <HexalithDaprRuntimeVersion>1.19.2</HexalithDaprRuntimeVersion> -->",
            ).replace(
                '<PackageVersion Include="Dapr.Workflow" Version="1.19.1" />',
                '<PackageVersion Include="Dapr.Workflow" Version="1.19.2" />',
            )
            self.assertNotEqual(original, mutated)
            props_path.write_text(mutated, encoding="utf-8")

            errors = verify_builds_pin_alignment(repo)
            self.assertTrue(
                any("Directory.Packages.props:HexalithDaprRuntimeVersion" in err for err in errors),
                errors,
            )
            self.assertTrue(
                any("Directory.Packages.props:Dapr.Workflow" in err for err in errors),
                errors,
            )

            # Invalid UTF-8 and malformed XML must fail closed cleanly without unhandled exceptions.
            props_path.write_bytes(b"\xff\xfe\x00")
            utf8_errors = verify_builds_pin_alignment(repo)
            self.assertTrue(
                any("Directory.Packages.props: failed to parse XML" in err for err in utf8_errors),
                utf8_errors,
            )
            props_path.write_text("<Project><Broken></Project>", encoding="utf-8")
            xml_errors = verify_builds_pin_alignment(repo)
            self.assertTrue(
                any("Directory.Packages.props: failed to parse XML" in err for err in xml_errors),
                xml_errors,
            )


def _cli_main(argv: list[str]) -> int:
    if len(argv) == 2 and argv[0] == "--verify-repo":
        repo_root = Path(argv[1]).resolve()
        errors = verify_builds_pin_alignment(repo_root)
        if errors:
            for err in errors:
                print(f"FAIL: {err}", file=sys.stderr)
            return 1
        print(f"PASS: Builds {ACTIVE_PIN.tag} pin alignment verified ({repo_root})")
        return 0
    print("Usage: test_builds_pin_alignment.py --verify-repo <repo-root>", file=sys.stderr)
    return 2


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "--verify-repo":
        sys.exit(_cli_main(sys.argv[1:]))
    unittest.main()
