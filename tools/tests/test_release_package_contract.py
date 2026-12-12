"""Keep unpublished preparation dependencies outside publishable package metadata."""

from contextlib import redirect_stderr, redirect_stdout
import importlib.util
import io
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import threading
import time
import unittest
from unittest import mock
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
from release_package_contract import load_release_manifest, read_package_metadata


def _load_pack_module():
    spec = importlib.util.spec_from_file_location("pack_release_packages", ROOT / "tools" / "pack-release-packages.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class PublicationDependencyGuardTests(unittest.TestCase):
    def read_dependency(self, directory, version):
        path = Path(directory) / "published.nupkg"
        with ZipFile(path, "w") as archive:
            archive.writestr("published.nuspec", f"""<package><metadata>
                <id>Hexalith.EventStore.Server</id><version>3.128.3</version>
                <dependencies><group targetFramework="net10.0">
                <dependency id="Hexalith.Tenants.Contracts" version="{version}"/>
                </group></dependencies></metadata></package>""")
        return read_package_metadata(path)

    def test_published_dependency_ranges_remain_accepted(self):
        with tempfile.TemporaryDirectory() as directory:
            for version in ("5.10.1", "[5.10.1,)", "[5.10.1,6.0.0)", "5.10.1-rc.1"):
                with self.subTest(version=version):
                    package = self.read_dependency(directory, version)
                    self.assertEqual(package.dependencies[0].version, version)

    def test_unpublished_candidate_dependencies_are_rejected_in_every_range_spelling(self):
        candidate = "5.10.1-story512." + "a" * 40
        with tempfile.TemporaryDirectory() as directory:
            for version in (candidate, "[" + candidate + ",)", "[" + candidate + "]", candidate.upper()):
                with self.subTest(version=version):
                    with self.assertRaisesRegex(ValueError, "unpublished catalog candidate dependency"):
                        self.read_dependency(directory, version)

    def test_resolved_references_distinguish_project_outputs_from_nuget_packages(self):
        with tempfile.TemporaryDirectory() as scratch:
            root = Path(scratch)
            (root / "global.json").write_bytes((ROOT / "global.json").read_bytes())
            feed = root / "feed"
            feed.mkdir()
            (root / "NuGet.Config").write_text(
                '<configuration><packageSources><clear/><add key="test" value="feed"/></packageSources></configuration>'
            )
            env = {**os.environ, "NUGET_PACKAGES": str(root / "packages")}

            def project(name, content=""):
                folder = root / name
                folder.mkdir()
                path = folder / (name + ".csproj")
                path.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
                                '<TargetFramework>net11.0</TargetFramework></PropertyGroup>'
                                + content + '</Project>')
                return path

            package = project("Hexalith.EventStore.Packaged")
            source = project("Hexalith.EventStore.FromSource", '<PropertyGroup><Version>9.0.0</Version></PropertyGroup>')
            middle = project("Middle", f'<ItemGroup><ProjectReference Include="{source}"/></ItemGroup>')
            consumer = project("Consumer", f'<ItemGroup><ProjectReference Include="{middle}"/>'
                               '<PackageReference Include="Hexalith.EventStore.Packaged" Version="1.2.3"/></ItemGroup>'
                               f'<Import Project="{ROOT / "Directory.Build.targets"}"/>')
            subprocess.run(["dotnet", "pack", str(package), "-o", str(feed), "-p:Version=1.2.3"],
                           cwd=root, env=env, check=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
            for selected, valid in (("1.2.3", True), ("1.2.4", False)):
                with self.subTest(selected=selected):
                    result = subprocess.run(["dotnet", "build", str(consumer), "-c", "Release",
                                             "-p:HexalithEventStoreVersion=" + selected],
                                            cwd=root, env=env, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
                    if valid:
                        self.assertEqual(0, result.returncode, result.stdout)
                    else:
                        self.assertNotEqual(0, result.returncode)
                        self.assertIn("resolved Hexalith.EventStore.Packaged 1.2.3. "
                                      "The selected EventStore version is 1.2.4.", result.stdout)


class PackReleasePackagesConcurrencyTests(unittest.TestCase):
    def test_no_build_packs_non_tools_concurrently_then_runs_pack_as_tool_afterward(self):
        packer = _load_pack_module()
        packages = load_release_manifest()
        non_tool_count = sum(
            1 for pkg in packages
            if "<PackAsTool>true</PackAsTool>" not in (ROOT / pkg.project).read_text(encoding="utf-8")
        )
        self.assertGreater(non_tool_count, packer.MAX_PACK_WORKERS)

        lock = threading.Lock()
        active = 0
        max_active = 0
        completed_non_tools = 0
        tool_saw_completed_non_tools = None
        tool_saw_active = None
        commands_by_project: dict[str, list[str]] = {}
        barrier = threading.Barrier(2, timeout=5)

        def fake_run(command, **kwargs):
            nonlocal active, max_active, completed_non_tools, tool_saw_completed_non_tools, tool_saw_active
            project = command[2]
            is_tool = "<PackAsTool>true</PackAsTool>" in (ROOT / project).read_text(encoding="utf-8")
            with lock:
                commands_by_project[project] = list(command)
                if is_tool:
                    tool_saw_completed_non_tools = completed_non_tools
                    tool_saw_active = active
                active += 1
                max_active = max(max_active, active)
            if not is_tool:
                try:
                    barrier.wait()
                except threading.BrokenBarrierError:
                    pass
                time.sleep(0.01)
            with lock:
                active -= 1
                if not is_tool:
                    completed_non_tools += 1
            return subprocess.CompletedProcess(command, 0, stdout=f"packed {project}\n")

        with tempfile.TemporaryDirectory() as out_dir, \
                mock.patch.object(packer, "validate_manifest_projects"), \
                mock.patch.object(packer.subprocess, "run", side_effect=fake_run), \
                mock.patch.object(sys, "argv", ["pack-release-packages.py", out_dir, "999.0.0-ci-test", "--no-build"]), \
                redirect_stdout(io.StringIO()):
            self.assertEqual(0, packer.main())

        self.assertGreaterEqual(max_active, 2)
        self.assertLessEqual(max_active, packer.MAX_PACK_WORKERS)
        self.assertEqual(non_tool_count, tool_saw_completed_non_tools)
        self.assertEqual(0, tool_saw_active)
        for project, command in commands_by_project.items():
            is_tool = "<PackAsTool>true</PackAsTool>" in (ROOT / project).read_text(encoding="utf-8")
            if is_tool:
                self.assertNotIn("--no-build", command)
                self.assertIn("--no-restore", command)
                self.assertIn("-p:BuildProjectReferences=false", command)
            else:
                self.assertIn("--no-build", command)
                self.assertIn("--no-restore", command)

    def test_no_build_pack_failure_flushes_buffered_output_to_stderr_and_fails_closed(self):
        packer = _load_pack_module()
        tool_invoked = False

        def fake_run(command, **kwargs):
            nonlocal tool_invoked
            project = command[2]
            if "<PackAsTool>true</PackAsTool>" in (ROOT / project).read_text(encoding="utf-8"):
                tool_invoked = True
            if "Hexalith.EventStore.Contracts" in project:
                return subprocess.CompletedProcess(command, 17, stdout="pack-failure-diagnostic-canary\n")
            return subprocess.CompletedProcess(command, 0, stdout="ok\n")

        stderr = io.StringIO()
        with tempfile.TemporaryDirectory() as out_dir, \
                mock.patch.object(packer, "validate_manifest_projects"), \
                mock.patch.object(packer.subprocess, "run", side_effect=fake_run), \
                mock.patch.object(sys, "argv", ["pack-release-packages.py", out_dir, "999.0.0-ci-test", "--no-build"]), \
                redirect_stdout(io.StringIO()), \
                redirect_stderr(stderr):
            with self.assertRaises(subprocess.CalledProcessError) as failure:
                packer.main()

        self.assertEqual(17, failure.exception.returncode)
        self.assertIn("pack-failure-diagnostic-canary", stderr.getvalue())
        self.assertFalse(tool_invoked, "PackAsTool must not run after non-tool pack failures.")


if __name__ == "__main__":
    unittest.main()
