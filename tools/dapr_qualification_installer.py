#!/usr/bin/env python3
"""Pure Dapr qualification CLI/runtime installer without runner environment mutation."""
from __future__ import annotations

import argparse
import hashlib
import io
from pathlib import Path
import tarfile
import urllib.request

from dapr_runtime_qualification import VERSIONED_1192_IDS, load_profile

ROOT = Path(__file__).resolve().parents[1]


def install_qualification_tools(profile_path: Path, destination: Path, root: Path = ROOT) -> tuple[bytes, dict]:
    data, profile = load_profile(profile_path, root)
    executables: dict[Path, bytes] = {}
    for repository, version, binary, field, folder in (
        ("dapr/cli", profile["runtime"]["cliVersion"], "dapr", "cliSha256", "cli"),
        ("dapr/dapr", profile["runtime"]["version"], "daprd", "binarySha256", "runtime"),
    ):
        identity = profile["runtime"].get("archives", {}).get(binary)
        url = f"https://github.com/{repository}/releases/download/v{version}/{binary}_linux_amd64.tar.gz"
        if profile.get("profileId") in VERSIONED_1192_IDS:
            url = identity["url"]
        with urllib.request.urlopen(url, timeout=120) as response:
            archive_bytes = response.read()
        if identity and hashlib.sha256(archive_bytes).hexdigest() != identity["sha256"]:
            raise ValueError(binary + ": official archive checksum mismatch")
        with tarfile.open(fileobj=io.BytesIO(archive_bytes), mode="r:gz") as package:
            members = [m for m in package.getmembers() if Path(m.name).name == binary and m.isfile()]
            if len(members) != 1:
                raise ValueError("Ambiguous release executable")
            content = package.extractfile(members[0]).read()
        if hashlib.sha256(content).hexdigest() != profile["runtime"][field]:
            raise ValueError(binary + ": immutable executable checksum mismatch")
        executables[destination.resolve() / folder / binary] = content
    for target, content in executables.items():
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(content)
        target.chmod(0o755)
    return data, profile


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--profile", type=Path, required=True)
    parser.add_argument("--destination", type=Path, required=True)
    args = parser.parse_args(argv)
    install_qualification_tools(args.profile, args.destination, ROOT)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
