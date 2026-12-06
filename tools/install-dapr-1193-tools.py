#!/usr/bin/env python3
"""Validate and install official Dapr 1.19.3 runtime and CLI 1.19.1 binaries from the locked intake profile."""
from __future__ import annotations

import argparse
import hashlib
import io
import json
import os
from pathlib import Path
import re
import tarfile
import urllib.request

ROOT = Path(__file__).resolve().parents[1]
DEFAULT_PROFILE = "deploy/dapr/qualification/runtime-lock-1.19.3.json"
EXPECTED_TUPLE = ("1.19.3", "1.19.1", "1.19.3")
EXPECTED_SOURCES = {
    ("dapr/dapr", "v1.19.3", "e2d5bfdff0ae1fc04be0ec72a96a195b6564dc70"),
    ("dapr/components-contrib", "v1.19.3", "19e249c945dbbbd187a86ff7b23cd214ba1e1258"),
    ("dapr/cli", "v1.19.1", "e6263a6e5e6aa63b73ae24ea76a685d074c21d96"),
}
SHA256_RE = re.compile(r"^[a-f0-9]{64}$")


def digest_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def safe_repo_file(root: Path, relative: str) -> Path:
    path = (root / relative).resolve()
    root_resolved = root.resolve()
    if root_resolved not in path.parents or not path.is_file():
        raise ValueError(f"inputs: missing or escaping path {relative}")
    return path


def load_and_validate_profile(profile_path: Path, root: Path = ROOT) -> tuple[bytes, dict]:
    data = profile_path.read_bytes()
    profile = json.loads(data.decode("utf-8"))
    if profile.get("productionEligible") is not False or profile.get("selectedBroker") is not None:
        raise ValueError("authority: candidate intake lock cannot authorize production or select a broker")
    runtime = profile["runtime"]
    selected = (runtime.get("version"), runtime.get("cliVersion"), runtime.get("componentsVersion"))
    if selected != EXPECTED_TUPLE:
        raise ValueError(f"runtime: expected tuple {EXPECTED_TUPLE}, got {selected}")
    sources = {(s["repository"], s["tag"], s["commit"]) for s in runtime.get("sources", [])}
    if sources != EXPECTED_SOURCES or len(runtime.get("sources", [])) != len(EXPECTED_SOURCES):
        raise ValueError("runtime.sources: upstream source commit identity mismatch")
    for field in ("binarySha256", "cliSha256"):
        if not SHA256_RE.fullmatch(runtime.get(field, "")):
            raise ValueError(f"runtime.{field}: invalid SHA-256")
    inputs = profile.get("inputs", {})
    if not inputs:
        raise ValueError("inputs: missing locked file inventory")
    for rel, expected_sha in inputs.items():
        if not SHA256_RE.fullmatch(expected_sha):
            raise ValueError(f"inputs.{rel}: invalid SHA-256")
        actual = digest_bytes(safe_repo_file(root, rel).read_bytes())
        if actual != expected_sha:
            raise ValueError(f"inputs.{rel}: SHA-256 mismatch")
    chart = profile.get("chart", {})
    if chart.get("version") != "1.19.3" or chart.get("appVersion") != "1.19.3":
        raise ValueError("chart: expected version/appVersion 1.19.3")
    if digest_bytes(safe_repo_file(root, chart["path"]).read_bytes()) != chart.get("sha256"):
        raise ValueError("chart: archive SHA-256 mismatch")
    for name, identity in {**profile["images"], "openbao": profile["openbao"]}.items():
        index_path = safe_repo_file(root, identity["manifest"]["path"])
        index_sha = digest_bytes(index_path.read_bytes())
        if index_sha != identity["manifest"]["sha256"] or identity["reference"].rsplit(":", 1)[-1] != index_sha:
            raise ValueError(f"images.{name}: OCI index digest mismatch")
        index_doc = json.loads(index_path.read_text(encoding="utf-8"))
        for arch in ("amd64", "arm64"):
            child = identity["children"][arch]
            child_sha = "sha256:" + digest_bytes(safe_repo_file(root, child["path"]).read_bytes())
            if child_sha != child["digest"]:
                raise ValueError(f"images.{name}.{arch}: child manifest digest mismatch")
            matches = [
                m for m in index_doc["manifests"]
                if m.get("platform", {}).get("os") == "linux"
                and m.get("platform", {}).get("architecture") == arch
                and m.get("digest") == child["digest"]
            ]
            if len(matches) != 1:
                raise ValueError(f"images.{name}.{arch}: child digest missing from index")
    return data, profile


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--profile", type=Path, default=ROOT / DEFAULT_PROFILE)
    parser.add_argument("--destination", type=Path)
    parser.add_argument("--validate-only", action="store_true", help="validate locked inputs without downloading")
    args = parser.parse_args(argv)
    if not args.validate_only and args.destination is None:
        parser.error("--destination is required for installation")
    data, profile = load_and_validate_profile(args.profile, ROOT)
    runtime = profile["runtime"]
    if args.validate_only:
        print(json.dumps({
            "profileSha256": digest_bytes(data),
            "version": runtime["version"],
            "cliVersion": runtime["cliVersion"],
            "daprdSha256": runtime["binarySha256"],
            "cliSha256": runtime["cliSha256"],
            "archives": {name: runtime["archives"][name] for name in ("daprd", "dapr")},
        }, indent=2))
        return 0
    executables: dict[Path, bytes] = {}
    for binary, field, folder in (("dapr", "cliSha256", "cli"), ("daprd", "binarySha256", "runtime")):
        identity = runtime["archives"][binary]
        with urllib.request.urlopen(identity["url"], timeout=120) as response:
            archive_bytes = response.read()
        if digest_bytes(archive_bytes) != identity["sha256"]:
            raise ValueError(f"{binary}: official archive checksum mismatch")
        with tarfile.open(fileobj=io.BytesIO(archive_bytes), mode="r:gz") as package:
            members = [m for m in package.getmembers() if Path(m.name).name == binary and m.isfile()]
            if len(members) != 1:
                raise ValueError(f"{binary}: ambiguous release executable")
            content = package.extractfile(members[0]).read()
        if digest_bytes(content) != runtime[field]:
            raise ValueError(f"{binary}: immutable executable checksum mismatch")
        executables[args.destination.resolve() / folder / binary] = content
    for destination, content in executables.items():
        destination.parent.mkdir(parents=True, exist_ok=True)
        destination.write_bytes(content)
        destination.chmod(0o755)
    if os.environ.get("GITHUB_PATH"):
        with open(os.environ["GITHUB_PATH"], "a", encoding="utf-8") as stream:
            stream.write(str(args.destination.resolve() / "cli") + "\n")
    if os.environ.get("GITHUB_ENV"):
        with open(os.environ["GITHUB_ENV"], "a", encoding="utf-8") as stream:
            stream.write("QUALIFICATION_DAPRD=" + str(args.destination.resolve() / "runtime/daprd") + "\n")
            stream.write("EVENTSTORE_ROUTE_CATALOG_DAPR_CLI=" + str(args.destination.resolve() / "cli/dapr") + "\n")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
