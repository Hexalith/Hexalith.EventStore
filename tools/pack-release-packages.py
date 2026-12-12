#!/usr/bin/env python3
"""Pack the EventStore NuGet release package inventory."""

from __future__ import annotations

import argparse
from concurrent.futures import ThreadPoolExecutor, wait
import os
import pathlib
import subprocess
import sys
import threading

from release_package_contract import load_release_manifest, validate_manifest_projects


ROOT = pathlib.Path(__file__).resolve().parents[1]
MAX_PACK_WORKERS = 4


def _build_pack_command(
    project: str,
    output_path: pathlib.Path,
    version: str,
    no_build: bool,
) -> tuple[list[str], bool]:
    command = [
        "dotnet",
        "pack",
        project,
        "--configuration",
        "Release",
        "--output",
        str(output_path),
        f"-p:Version={version}",
        "-p:GeneratePackageOnBuild=false",
        "-p:UseHexalithProjectReferences=false",
    ]
    is_tool = False
    if no_build:
        project_text = (ROOT / project).read_text(encoding="utf-8")
        if "<PackAsTool>true</PackAsTool>" in project_text:
            is_tool = True
            # Re-stamp PackAsTool binaries with the requested package version
            # without rebuilding shared library dependencies.
            command.extend(("--no-restore", "-p:BuildProjectReferences=false"))
        else:
            command.extend(("--no-build", "--no-restore"))
    return command, is_tool


def _run_buffered_pack(command: list[str], output_lock: threading.Lock) -> None:
    env = dict(os.environ)
    env.setdefault("DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER", "1")
    env.setdefault("MSBUILDDISABLENODEREUSE", "1")
    completed = subprocess.run(
        command,
        cwd=ROOT,
        env=env,
        check=False,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        text=True,
    )
    with output_lock:
        print(" ".join(command), flush=True)
        if completed.stdout:
            stream = sys.stderr if completed.returncode != 0 else sys.stdout
            print(completed.stdout, end="" if completed.stdout.endswith("\n") else "\n", file=stream, flush=True)
    if completed.returncode != 0:
        raise subprocess.CalledProcessError(completed.returncode, completed.args)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", help="Directory that receives packed .nupkg files.")
    parser.add_argument("version", help="Semantic-release version to stamp into packages.")
    parser.add_argument("--no-build", action="store_true", help="Pack existing Release outputs without restoring or rebuilding the module.")
    parser.add_argument(
        "--dry-run",
        action="store_true",
        help=(
            "Validate and print package commands without packing. Still evaluates every "
            "manifest project with the .NET SDK, so a restorable checkout is required."
        ),
    )
    args = parser.parse_args()

    packages = load_release_manifest()
    validate_manifest_projects(packages)
    output = pathlib.Path(args.output)
    output_path = output if output.is_absolute() else ROOT / output
    if not args.dry_run:
        output_path.mkdir(parents=True, exist_ok=True)

    commands = [_build_pack_command(package.project, output_path, args.version, args.no_build) for package in packages]
    if args.dry_run:
        for command, _ in commands:
            print(" ".join(command), flush=True)
        return 0

    if not args.no_build:
        for command, _ in commands:
            print(" ".join(command), flush=True)
            completed = subprocess.run(command, cwd=ROOT, check=False)
            if completed.returncode != 0:
                raise subprocess.CalledProcessError(completed.returncode, completed.args)
        return 0

    non_tool_commands = [command for command, is_tool in commands if not is_tool]
    tool_commands = [command for command, is_tool in commands if is_tool]
    output_lock = threading.Lock()

    if non_tool_commands:
        max_workers = min(MAX_PACK_WORKERS, len(non_tool_commands))
        with ThreadPoolExecutor(max_workers=max_workers) as executor:
            futures = [executor.submit(_run_buffered_pack, command, output_lock) for command in non_tool_commands]
            wait(futures)
        first_error: BaseException | None = None
        for future in futures:
            error = future.exception()
            if error is not None and first_error is None:
                first_error = error
        if first_error is not None:
            raise first_error

    # PackAsTool projects compile during pack; run them outside library pack concurrency.
    for command in tool_commands:
        _run_buffered_pack(command, output_lock)

    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as error:  # noqa: BLE001 - CI should print the exact release validation failure.
        print(f"pack-release-packages: {error}", file=sys.stderr)
        raise SystemExit(1)
