#!/usr/bin/env python3
"""Install the exact Linux amd64 Dapr executables for the source-only P1R fixture."""

import argparse
import hashlib
import io
import json
import os
from pathlib import Path
import platform
import re
import subprocess
import sys
import tarfile
import urllib.request


RUNTIME, CLI = "1.19.3", "1.19.1"
LOCK = (
    "cd940f7da2ec8f4bb2f9c965ccb8e891ebd78508",
    "deploy/dapr/qualification/runtime-lock-1.19.3.json",
    "b84a92a4d1ce0655ddd7357c1923ff33d28e0f423856e18c6232f20f41037402",
)
PRODUCER = (
    "66bafeb09d3c2871118887e5e2fae842335201c2",
    "Props/dapr-toolchain-sha256.json",
    "ad8f86ad6530b2eac937d14dba0764a9a31d06d2b4dad91054466b753b696095",
)
SENTRY_SHA256 = "469790916ef5a361443eb11056b16e8f5da8cd9b9a159ab34b5fa05ea24857c5"
BINARIES = ("dapr", "daprd", "placement", "scheduler", "sentry")
HEX256 = re.compile(r"[0-9a-f]{64}")
ARCHIVE_LIMIT = 100 * 1024 * 1024
EXECUTABLE_LIMIT = 256 * 1024 * 1024


class RuntimeMismatch(ValueError):
    """An input or observation does not match the fixed runtime contract."""


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def git_document(repo, identity):
    revision, path, digest = identity
    result = subprocess.run(
        ["git", "-C", str(repo), "show", f"{revision}:{path}"],
        capture_output=True, timeout=30, check=False,
    )
    if result.returncode or sha256(result.stdout) != digest:
        raise RuntimeMismatch(f"Git blob unavailable or changed: {revision}:{path}")
    return json.loads(result.stdout)


def archive_identities(lock, producer):
    runtime = lock["runtime"]
    if (runtime["version"], runtime["cliVersion"], runtime["componentsVersion"]) != (RUNTIME, CLI, RUNTIME):
        raise RuntimeMismatch("EventStore lock runtime tuple differs")
    if lock["productionEligible"] is not False or lock["selectedBroker"] is not None:
        raise RuntimeMismatch("EventStore lock contains unrelated authority")
    if producer["schema"] != "hexalith.builds.dapr-toolchain-sha256.v1":
        raise RuntimeMismatch("Builds archive producer schema differs")

    for binary in BINARIES:
        cli = binary == "dapr"
        version = CLI if cli else RUNTIME
        release = "dapr/cli" if cli else "dapr/dapr"
        asset = f"{binary}_linux_amd64.tar.gz"
        url = f"https://github.com/{release}/releases/download/v{version}/{asset}"
        recorded = runtime["archives"][binary]
        expected = (
            SENTRY_SHA256 if binary == "sentry"
            else producer["cli" if cli else "runtime"][version][asset]
        )
        executable = (
            runtime["cliSha256"] if cli else runtime["binarySha256"] if binary == "daprd"
            else lock["images"][binary]["binarySha256"]
        )
        if recorded["url"] != url or recorded["sha256"] != expected:
            raise RuntimeMismatch(f"{binary}: pinned archive identity differs")
        if not HEX256.fullmatch(expected) or not HEX256.fullmatch(executable):
            raise RuntimeMismatch(f"{binary}: invalid SHA-256 identity")
        yield binary, {"asset": asset, "url": url, "archiveSha256": expected,
                       "executableSha256": executable,
                       "archiveAuthority": "upstream" if binary == "sentry" else "Builds"}


def fetch(url, byte_limit):
    with urllib.request.urlopen(url, timeout=120) as response:
        if response.geturl().split(":", 1)[0] != "https":
            raise RuntimeMismatch("release download redirected outside HTTPS")
        content = response.read(byte_limit + 1)
    if len(content) > byte_limit:
        raise RuntimeMismatch("release download exceeds the fixture byte limit")
    return content


def verify_sentry_checksum(receipt, payload):
    fields = payload.decode("ascii").split()
    if fields not in ([receipt["archiveSha256"], receipt["asset"]],
                      [receipt["archiveSha256"], "*" + receipt["asset"]]):
        raise RuntimeMismatch("sentry: upstream release checksum differs")


def executable_bytes(binary, archive, identity):
    if sha256(archive) != identity["archiveSha256"]:
        raise RuntimeMismatch(f"{binary}: archive SHA-256 mismatch")
    # Never extract paths or restore modes from tar metadata. Copy only one exact regular entry.
    with tarfile.open(fileobj=io.BytesIO(archive), mode="r:gz") as payload:
        entries = [member for member in payload if Path(member.name).name == binary]
        if (len(entries) != 1 or entries[0].name not in {binary, "./" + binary}
                or not entries[0].isfile() or not (0 < entries[0].size <= EXECUTABLE_LIMIT)):
            raise RuntimeMismatch(f"{binary}: expected one regular executable entry")
        extracted = payload.extractfile(entries[0])
        if extracted is None:
            raise RuntimeMismatch(f"{binary}: executable could not be read")
        with extracted:
            content = extracted.read()
    if sha256(content) != identity["executableSha256"]:
        raise RuntimeMismatch(f"{binary}: executable SHA-256 mismatch")
    return content


def observe_versions(destination):
    def invoke(binary, *arguments):
        result = subprocess.run([destination / binary, *arguments], capture_output=True, text=True,
                                timeout=30, check=False)
        if result.returncode:
            raise RuntimeMismatch(f"{binary}: version command exited {result.returncode}")
        return result.stdout.strip()

    if invoke("daprd", "--version") != RUNTIME:
        raise RuntimeMismatch("daprd: observed runtime version differs")
    cli_probe = invoke("dapr", "--runtime-path", str(destination), "--version")
    if re.findall(r"(?m)^CLI version:\s*(\S+)[ \t]*$", cli_probe) != [CLI]:
        raise RuntimeMismatch("dapr: observed CLI version differs")


def write_new_json(path, value):
    with path.open("x", encoding="utf-8") as file:
        json.dump(value, file, indent=2, sort_keys=True)
        file.write("\n")


def install(eventstore, builds, destination, evidence):
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise RuntimeMismatch("fixture requires Linux amd64")
    scratch = Path(os.environ["TMPDIR"]).resolve(strict=True)
    destination = destination.resolve()
    evidence = evidence.resolve()
    if scratch not in destination.parents or evidence.is_relative_to(scratch):
        raise RuntimeMismatch("runtime binaries must stay in TMPDIR and the receipt outside it")
    if evidence.exists():
        raise RuntimeMismatch("runtime receipt already exists")
    identities = dict(archive_identities(git_document(eventstore, LOCK), git_document(builds, PRODUCER)))
    destination.mkdir(mode=0o700)
    for binary, identity in identities.items():
        try:
            if binary == "sentry":
                checksum = fetch(identity["url"] + ".sha256", 1024)
                verify_sentry_checksum(identity, checksum)
                identity["upstreamChecksumSha256"] = sha256(checksum)
            content = executable_bytes(binary, fetch(identity["url"], ARCHIVE_LIMIT), identity)
        except (OSError, EOFError, tarfile.TarError, UnicodeError) as error:
            raise RuntimeMismatch(f"{binary}: release acquisition failed ({type(error).__name__})") from error
        target = destination / binary
        with target.open("xb") as file:
            file.write(content)
        target.chmod(0o500)
        if sha256(target.read_bytes()) != identity["executableSha256"]:
            raise RuntimeMismatch(f"{binary}: installed executable hash differs")

    observe_versions(destination)
    selected = {"version": RUNTIME, "binaries": {
        name: identity["executableSha256"] for name, identity in identities.items()
    }}
    selected_path = destination / "selected-runtime.json"
    write_new_json(selected_path, selected)
    write_new_json(evidence, {
        "schema": "hexalith.eventstore.p1r-source-runtime.v1", "platform": "linux/amd64",
        "version": RUNTIME, "cliVersion": CLI, "binaries": identities,
        "archiveProducer": dict(zip(("revision", "path", "sha256"), PRODUCER, strict=True)),
        "executableLock": dict(zip(("revision", "path", "sha256"), LOCK, strict=True)),
        "selectedRuntimeSha256": sha256(selected_path.read_bytes()),
    })


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--eventstore-repo", type=Path, required=True)
    parser.add_argument("--builds-repo", type=Path, required=True)
    parser.add_argument("--destination", type=Path, required=True)
    parser.add_argument("--receipt", type=Path, required=True)
    args = parser.parse_args(argv)
    try:
        install(args.eventstore_repo, args.builds_repo, args.destination, args.receipt)
    except RuntimeMismatch as error:
        print(f"P1R runtime acquisition failed: {error}", file=sys.stderr)
        return 1
    except (OSError, ValueError, KeyError, TypeError, subprocess.SubprocessError) as error:
        print(f"P1R runtime acquisition failed ({type(error).__name__})", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
