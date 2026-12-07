#!/usr/bin/env python3
"""Verify published and current folded snapshot wire compatibility."""

from __future__ import annotations

import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import time


ROOT = Path(__file__).resolve().parents[2]
FIXTURE_ROOT = ROOT / "tools" / "folded-snapshot-compatibility"
PACK_PROJECTS = (
    "src/Hexalith.EventStore.Contracts/Hexalith.EventStore.Contracts.csproj",
    "src/Hexalith.EventStore.Client/Hexalith.EventStore.Client.csproj",
    "src/Hexalith.EventStore.ServiceDefaults/Hexalith.EventStore.ServiceDefaults.csproj",
    "src/Hexalith.EventStore.DomainService/Hexalith.EventStore.DomainService.csproj",
    "src/Hexalith.EventStore.Server/Hexalith.EventStore.Server.csproj",
)
LEGACY_HELPERS = (
    "LegacyConsumer.cs",
    "LegacyInvoker.cs",
    "LegacyProcessor.cs",
    "LegacySuccessEvent.cs",
    "LegacyRejectionEvent.cs",
    "LegacyEventfulResult.cs",
    "LegacySnapshotManager.cs",
)


def main() -> int:
    old_version = os.environ.get("FOLDED_SNAPSHOT_OLD_VERSION", "3.119.0")
    configuration = os.environ.get("FOLDED_SNAPSHOT_CONFIGURATION", "Release")
    reuse_outputs = os.environ.get("FOLDED_SNAPSHOT_REUSE_OUTPUTS", "false") == "true"
    new_version = f"99.6.2-local{time.time_ns()}"

    with tempfile.TemporaryDirectory(prefix="folded-snapshot-") as temporary:
        work_root = Path(temporary)
        package_root = work_root / "packages"
        old_dir = work_root / "old"
        current_dir = work_root / "current"
        package_root.mkdir()
        old_dir.mkdir()
        current_dir.mkdir()

        for project in PACK_PROJECTS:
            if reuse_outputs:
                subprocess.run(
                    [
                        "dotnet", "pack", str(ROOT / project),
                        "--no-build", "--no-restore",
                        "--configuration", configuration,
                        "-m:1",
                        f"-p:Version={new_version}",
                        "-p:NuGetAudit=true",
                        "-p:NuGetAuditMode=all",
                        "-p:NuGetAuditLevel=low",
                        "-p:UseHexalithProjectReferences=false",
                        "-o", str(package_root),
                    ],
                    cwd=ROOT,
                    check=True,
                )
            else:
                subprocess.run(
                    [
                        "dotnet", "pack", str(ROOT / project),
                        "--configuration", configuration,
                        "-m:1",
                        f"-p:Version={new_version}",
                        "-p:NuGetAudit=true",
                        "-p:NuGetAuditMode=all",
                        "-p:NuGetAuditLevel=low",
                        "-p:UseHexalithProjectReferences=false",
                        "-o", str(package_root),
                    ],
                    cwd=ROOT,
                    check=True,
                )

        # Isolate only consumer restores that install uniquely versioned compatibility packages.
        nuget_packages = str(work_root / "nuget-packages")

        nuget_config = work_root / "NuGet.Config"
        nuget_config.write_text(
            "<configuration><packageSources><clear />\n"
            f'<add key="local" value="{package_root}" />\n'
            '<add key="nuget.org" value="https://api.nuget.org/v3/index.json" />\n'
            "</packageSources></configuration>\n",
            encoding="utf-8",
        )

        old_project = old_dir / "LegacyConsumer.csproj"
        old_project.write_text(
            '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>\n'
            "<OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>\n"
            "<Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings>\n"
            "</PropertyGroup><ItemGroup>\n"
            f'<PackageReference Include="Hexalith.EventStore.Server" Version="{old_version}" />\n'
            "</ItemGroup></Project>\n",
            encoding="utf-8",
        )
        for filename in LEGACY_HELPERS:
            shutil.copy2(FIXTURE_ROOT / filename, old_dir / filename)

        # The immutable old package is a wire-compatibility reader, not current security acceptance.
        subprocess.run(
            [
                "dotnet", "restore", str(old_project),
                "--configfile", str(nuget_config),
                "-p:NuGetAudit=false",
                "-p:UseHexalithProjectReferences=false",
            ],
            cwd=ROOT,
            env=dict(os.environ, NUGET_PACKAGES=nuget_packages),
            check=True,
        )
        subprocess.run(
            [
                "dotnet", "build", str(old_project),
                "--configuration", configuration,
                "--no-restore",
                "-m:1",
                "-p:UseHexalithProjectReferences=false",
            ],
            cwd=ROOT,
            env=dict(os.environ, NUGET_PACKAGES=nuget_packages),
            check=True,
        )

        old_dll = old_dir / "bin" / configuration / "net10.0" / "LegacyConsumer.dll"
        old_snapshot = work_root / "old-snapshot.json"
        old_request = work_root / "old-request.json"
        old_wire = work_root / "old-wire.json"
        emitted = subprocess.run(
            ["dotnet", str(old_dll), "--emit-old", str(old_snapshot), str(old_request)],
            cwd=ROOT,
            env=dict(os.environ, NUGET_PACKAGES=nuget_packages),
            capture_output=True,
            text=True,
            check=True,
        )
        old_wire.write_text(emitted.stdout, encoding="utf-8")

        current_project = current_dir / "CurrentConsumer.csproj"
        current_project.write_text(
            '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>\n'
            "<OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework>\n"
            "<Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings>\n"
            "</PropertyGroup><ItemGroup>\n"
            f'<PackageReference Include="Hexalith.EventStore.Server" Version="{new_version}" />\n'
            "</ItemGroup></Project>\n",
            encoding="utf-8",
        )
        shutil.copy2(FIXTURE_ROOT / "CurrentConsumer.cs", current_dir / "CurrentConsumer.cs")

        subprocess.run(
            [
                "dotnet", "restore", str(current_project),
                "--configfile", str(nuget_config),
                "-p:NuGetAudit=true",
                "-p:NuGetAuditMode=all",
                "-p:NuGetAuditLevel=low",
                "-p:UseHexalithProjectReferences=false",
            ],
            cwd=ROOT,
            env=dict(os.environ, NUGET_PACKAGES=nuget_packages),
            check=True,
        )
        subprocess.run(
            [
                "dotnet", "build", str(current_project),
                "--configuration", configuration,
                "--no-restore",
                "-m:1",
                "-p:UseHexalithProjectReferences=false",
            ],
            cwd=ROOT,
            env=dict(os.environ, NUGET_PACKAGES=nuget_packages),
            check=True,
        )

        current_dll = current_dir / "bin" / configuration / "net11.0" / "CurrentConsumer.dll"
        new_snapshot = work_root / "new-snapshot.json"
        new_request = work_root / "new-request.json"
        new_wire = work_root / "new-wire.json"
        subprocess.run(
            [
                "dotnet", str(current_dll),
                str(old_dll), str(old_wire),
                str(old_snapshot), str(old_request),
                str(new_snapshot), str(new_request), str(new_wire),
            ],
            cwd=ROOT,
            env=dict(os.environ, NUGET_PACKAGES=nuget_packages),
            check=True,
        )
        subprocess.run(
            ["dotnet", str(old_dll), "--read-new", str(new_snapshot), str(new_request), str(new_wire)],
            cwd=ROOT,
            env=dict(os.environ, NUGET_PACKAGES=nuget_packages),
            check=True,
        )

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
