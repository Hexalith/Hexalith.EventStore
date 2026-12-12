"""Keep isolated package probes independent of their mapped producer environment."""

from contextlib import redirect_stdout
import importlib.util
import io
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location(
    "package_consumer_validation", ROOT / "scripts/validate-consumer-package-references.py"
)
CONSUMERS = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(CONSUMERS)


class PackageConsumerEnvironmentTests(unittest.TestCase):
    def test_real_child_drops_producer_mapping_and_preserves_parent_and_package_cache(self):
        with tempfile.TemporaryDirectory(prefix="consumer-environment-") as scratch:
            directory = Path(scratch)
            output = directory / "child.json"
            # These are the actual pinned Builds exports, plus the existing path handoff.
            inherited = {name: str(directory / "producer.targets") for name in (
                "AfterMicrosoftNETSdkTargets", "CustomAfterDirectoryBuildTargets",
                "CustomAfterMicrosoftCommonProps", "CustomBeforeDirectoryBuildProps",
                "CustomBeforeDirectoryBuildTargets",
            )}
            inherited.update(HEXALITH_SOURCE_MAPPING_HASH="producer-mapping-hash",
                             HEXALITH_SOURCE_MAPPING_PATH=str(directory / "mapping.json"),
                             Configuration="Release", CONSUMER_UNRELATED="preserved")
            with patch.dict(os.environ, inherited):
                before = dict(os.environ)
                retained_keys = [*inherited, "NUGET_PACKAGES"]
                CONSUMERS.run([
                    sys.executable, "-c",
                    "import json,os,sys;keys=json.loads(sys.argv[2]);"
                    "open(sys.argv[1],'w').write(json.dumps({k:os.environ[k] for k in keys if k in os.environ}))",
                    str(output), json.dumps(retained_keys),
                ], cwd=directory)
                self.assertTrue(dict(os.environ) == before, "Consumer command changed the parent environment.")
            child = json.loads(output.read_text())
            mapping_keys = set(inherited) - {"Configuration", "CONSUMER_UNRELATED"}
            self.assertTrue(mapping_keys.isdisjoint(child))
            self.assertEqual(child["Configuration"], "Release")
            self.assertEqual(child["CONSUMER_UNRELATED"], "preserved")
            if "NUGET_PACKAGES" in before:
                self.assertEqual(child["NUGET_PACKAGES"], before["NUGET_PACKAGES"])

    def test_tool_cache_override_is_child_only_and_cannot_reintroduce_mapping(self):
        with tempfile.TemporaryDirectory(prefix="tool-consumer-environment-") as scratch:
            cache = Path(scratch) / "packages"
            with patch.dict(os.environ, {"cUSTOMbEFOREdIRECTORYbUILDpROPS": "producer.targets",
                                         "hexalith_source_mapping_hash": "producer-hash"}):
                before = dict(os.environ)
                with patch.object(CONSUMERS.subprocess, "run") as child:
                    child.return_value = subprocess.CompletedProcess(["dotnet", "tool", "install"], 0)
                    CONSUMERS.run(["dotnet", "tool", "install"], packages_folder=cache)
                self.assertTrue(dict(os.environ) == before, "Consumer command changed the parent environment.")
            environment = child.call_args.kwargs["env"]
            self.assertEqual(environment["NUGET_PACKAGES"], str(cache))
            self.assertFalse(any(key.casefold() == "custombeforedirectorybuildprops" for key in environment), "Caller import reached consumer child.")
            self.assertFalse(any(key.casefold().startswith("hexalith_source_mapping_") for key in environment), "Caller identity reached consumer child.")

    def test_real_msbuild_consumer_does_not_inherit_mapping_imports(self):
        hooks = (
            "CustomBeforeDirectoryBuildProps", "CustomAfterMicrosoftCommonProps",
            "CustomBeforeDirectoryBuildTargets", "CustomAfterDirectoryBuildTargets",
            "AfterMicrosoftNETSdkTargets",
        )
        with tempfile.TemporaryDirectory(prefix="package-consumer-mapping-test-") as folder:
            directory = Path(folder)
            injected = directory / "caller-mapping.props"
            injected.write_text(
                "<Project><PropertyGroup><CallerMappingImported>true</CallerMappingImported>"
                "</PropertyGroup></Project>", encoding="utf-8"
            )
            project = directory / "Consumer.csproj"
            project.write_text("""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
  <Target Name="ProbeStandaloneConsumer">
    <Error Condition="'$(CallerMappingImported)' == 'true'" Text="Caller source mapping leaked into standalone consumer." />
    <Error Condition="'$(ConsumerUnrelatedSetting)' != 'retained'" Text="Unrelated consumer environment was removed." />
  </Target>
</Project>""", encoding="utf-8")
            for hook in (*hooks, *(key.swapcase() for key in hooks)):
                with self.subTest(hook=hook), patch.dict(os.environ, {
                    hook: str(injected),
                    "HEXALITH_SOURCE_MAPPING_HASH": "synthetic-caller-mapping",
                    "ConsumerUnrelatedSetting": "retained",
                }):
                    before = dict(os.environ)
                    CONSUMERS.run([
                        "dotnet", "msbuild", str(project), "-nologo",
                        "-target:ProbeStandaloneConsumer", "-p:UseHexalithProjectReferences=false",
                    ], cwd=directory)
                    self.assertTrue(dict(os.environ) == before, "Consumer command changed the parent environment.")

    def test_expected_compiler_refusal_cannot_accept_success_or_a_loader_failure(self):
        for code, output, expected in (
                (1, "error HXRESTSDK001: SDK11 is required", True),
                (0, "HXRESTSDK001", False),
                (1, "error CS8784: loader failed; HXRESTSDK001", False),
                (1, "error UNRELATED001", False)):
            with self.subTest(code=code, output=output), patch.object(CONSUMERS.subprocess, "run") as child:
                child.return_value = subprocess.CompletedProcess(["dotnet", "build"], code, output, "")
                if expected:
                    CONSUMERS.run(["dotnet", "build"], expected_error_code="HXRESTSDK001")
                else:
                    with self.assertRaises(ValueError):
                        CONSUMERS.run(["dotnet", "build"], expected_error_code="HXRESTSDK001")

    def test_child_failure_keeps_original_exit_code(self):
        with patch.object(CONSUMERS.subprocess, "run") as child:
            child.return_value = subprocess.CompletedProcess(["dotnet", "restore"], 37)
            with self.assertRaises(subprocess.CalledProcessError) as failure:
                CONSUMERS.run(["dotnet", "restore"])
        self.assertEqual(failure.exception.returncode, 37)

    def test_nuget_config_adds_warm_fallback_only_when_present_outside_consumer(self):
        with tempfile.TemporaryDirectory(prefix="consumer-nuget-config-") as scratch:
            root = Path(scratch)
            consumer = root / "consumer"
            consumer.mkdir()
            feed = root / "local-feed"
            feed.mkdir()
            warm_cache = root / "warm-nuget-cache"
            warm_cache.mkdir()

            with patch.dict(os.environ, {"NUGET_PACKAGES": str(warm_cache)}, clear=False):
                config_path = CONSUMERS.write_nuget_config(consumer, feed)
            document = ET.fromstring(config_path.read_text(encoding="utf-8"))
            fallback = document.find("fallbackPackageFolders")
            self.assertIsNotNone(fallback)
            self.assertIsNotNone(fallback.find("clear"))
            adds = fallback.findall("add")
            self.assertEqual([str(warm_cache.resolve())], [node.attrib["value"] for node in adds])
            sources = {node.attrib["key"]: node.attrib["value"] for node in document.findall("./packageSources/add")}
            self.assertEqual({"local-release-packages": str(feed), "nuget.org": "https://api.nuget.org/v3/index.json"}, sources)
            mappings = {
                source.attrib["key"]: [pkg.attrib["pattern"] for pkg in source.findall("package")]
                for source in document.findall("./packageSourceMapping/packageSource")
            }
            self.assertEqual(
                {
                    "local-release-packages": ["Hexalith.EventStore", "Hexalith.EventStore.*"],
                    "nuget.org": ["*"],
                },
                mappings,
            )

            missing_cache = root / "does-not-exist"
            with patch.dict(os.environ, {"NUGET_PACKAGES": str(missing_cache)}, clear=False):
                config_path = CONSUMERS.write_nuget_config(consumer, feed)
            document = ET.fromstring(config_path.read_text(encoding="utf-8"))
            self.assertIsNone(document.find("fallbackPackageFolders"))

            inside_cache = consumer / "packages"
            inside_cache.mkdir()
            with patch.dict(os.environ, {"NUGET_PACKAGES": str(inside_cache)}, clear=False):
                config_path = CONSUMERS.write_nuget_config(consumer, feed)
            document = ET.fromstring(config_path.read_text(encoding="utf-8"))
            self.assertIsNone(document.find("fallbackPackageFolders"))

            fake_home = root / "fake-home"
            home_cache = fake_home / ".nuget" / "packages"
            home_cache.mkdir(parents=True)
            env_without_nuget = {k: v for k, v in os.environ.items() if k != "NUGET_PACKAGES"}
            with patch.dict(os.environ, env_without_nuget, clear=True), \
                    patch.object(CONSUMERS.pathlib.Path, "home", return_value=fake_home):
                config_path = CONSUMERS.write_nuget_config(consumer, feed)
            document = ET.fromstring(config_path.read_text(encoding="utf-8"))
            fallback = document.find("fallbackPackageFolders")
            self.assertIsNotNone(fallback)
            self.assertEqual([str(home_cache.resolve())], [node.attrib["value"] for node in fallback.findall("add")])

    def test_consumer_worker_bound_defaults_to_four_and_validates_range(self):
        env_without = {k: v for k, v in os.environ.items() if k != "EVENTSTORE_CONSUMER_VALIDATION_WORKERS"}
        with patch.dict(os.environ, env_without, clear=True):
            self.assertEqual(4, CONSUMERS.resolve_consumer_workers(13))
            self.assertEqual(2, CONSUMERS.resolve_consumer_workers(2))
        with patch.dict(os.environ, {"EVENTSTORE_CONSUMER_VALIDATION_WORKERS": "2"}, clear=False):
            self.assertEqual(2, CONSUMERS.resolve_consumer_workers(13))
        for invalid in ("0", "5", "-1", "abc"):
            with self.subTest(invalid=invalid), \
                    patch.dict(os.environ, {"EVENTSTORE_CONSUMER_VALIDATION_WORKERS": invalid}, clear=False):
                with self.assertRaises(ValueError):
                    CONSUMERS.resolve_consumer_workers(13)

    def test_main_validates_every_library_package_when_workers_set_to_one(self):
        with tempfile.TemporaryDirectory(prefix="consumer-single-worker-") as scratch:
            feed = Path(scratch) / "packages"
            feed.mkdir()
            version = "999.0.0-ci-test"
            fake_packages = [
                CONSUMERS.PackageMetadata(feed / f"{pkg_id}.{version}.nupkg", pkg_id, version, (), (), frozenset())
                for pkg_id in (
                    "Hexalith.EventStore.Contracts",
                    "Hexalith.EventStore.Client",
                    "Hexalith.EventStore.Server",
                    "Hexalith.EventStore.Admin.Cli",
                )
            ]
            validated_libraries: list[str] = []
            validated_tools: list[str] = []

            def fake_validate_library(package, _package_path):
                validated_libraries.append(package.package_id)
                return {
                    "packageId": package.package_id,
                    "version": package.version,
                    "kind": "library",
                    "probeExecuted": True,
                    "projectReferenceCount": 0,
                    "detail": "mock",
                }

            def fake_validate_tool(package, _package_path):
                validated_tools.append(package.package_id)
                return {
                    "packageId": package.package_id,
                    "version": package.version,
                    "kind": "dotnet-tool",
                    "probeExecuted": True,
                    "projectReferenceCount": 0,
                    "detail": "mock",
                }

            with patch.dict(os.environ, {"EVENTSTORE_CONSUMER_VALIDATION_WORKERS": "1"}, clear=False), \
                    patch.object(CONSUMERS, "validate_package_directory", return_value=(fake_packages, version)), \
                    patch.object(CONSUMERS, "validate_library_package", side_effect=fake_validate_library), \
                    patch.object(CONSUMERS, "validate_dotnet_tool_package", side_effect=fake_validate_tool), \
                    patch.object(sys, "argv", ["validate-consumer-package-references.py", str(feed)]), \
                    redirect_stdout(io.StringIO()):
                self.assertEqual(0, CONSUMERS.main())

            self.assertEqual(
                [
                    "Hexalith.EventStore.Contracts",
                    "Hexalith.EventStore.Client",
                    "Hexalith.EventStore.Server",
                ],
                validated_libraries,
            )
            self.assertEqual(["Hexalith.EventStore.Admin.Cli"], validated_tools)

    def test_nuget_config_skips_fallback_when_warm_cache_contains_validated_eventstore_version(self):
        with tempfile.TemporaryDirectory(prefix="consumer-fallback-shadow-") as scratch:
            root = Path(scratch)
            consumer = root / "consumer"
            consumer.mkdir()
            feed = root / "local-feed"
            feed.mkdir()
            warm_cache = root / "warm-cache"
            (warm_cache / "hexalith.eventstore.contracts" / "3.0.0").mkdir(parents=True)

            with patch.dict(os.environ, {"NUGET_PACKAGES": str(warm_cache)}, clear=False):
                safe_config = CONSUMERS.write_nuget_config(consumer, feed, package_version="999.0.0-ci-test")
            self.assertIsNotNone(ET.fromstring(safe_config.read_text(encoding="utf-8")).find("fallbackPackageFolders"))

            for colliding_id in ("hexalith.eventstore", "hexalith.eventstore.contracts"):
                with self.subTest(colliding_id=colliding_id):
                    cache = root / f"cache-{colliding_id}"
                    (cache / colliding_id / "999.0.0-ci-test").mkdir(parents=True)
                    with patch.dict(os.environ, {"NUGET_PACKAGES": str(cache)}, clear=False):
                        config_path = CONSUMERS.write_nuget_config(consumer, feed, package_version="999.0.0-ci-test")
                    self.assertIsNone(ET.fromstring(config_path.read_text(encoding="utf-8")).find("fallbackPackageFolders"))

    def test_assert_assets_use_packages_rejects_eventstore_package_absent_from_isolated_packages_dir(self):
        with tempfile.TemporaryDirectory(prefix="consumer-assets-isolation-") as scratch:
            consumer = Path(scratch)
            project_path = consumer / "PackageConsumer.csproj"
            assets_path = consumer / "obj" / "project.assets.json"
            assets_path.parent.mkdir(parents=True)
            assets_path.write_text(
                json.dumps({
                    "libraries": {
                        "Hexalith.EventStore.Client/999.0.0-ci-test": {
                            "type": "package",
                            "path": "hexalith.eventstore.client/999.0.0-ci-test",
                        },
                        "Hexalith.EventStore.Contracts/999.0.0-ci-test": {
                            "type": "package",
                            "path": "hexalith.eventstore.contracts/999.0.0-ci-test",
                        },
                        "Microsoft.Extensions.Logging.Abstractions/10.0.0": {
                            "type": "package",
                            "path": "microsoft.extensions.logging.abstractions/10.0.0",
                        },
                    },
                }),
                encoding="utf-8",
            )
            (consumer / "packages" / "hexalith.eventstore.client" / "999.0.0-ci-test").mkdir(parents=True)

            # Transitive Hexalith.EventStore.Contracts is absent from consumer/packages (e.g., shadowed from fallback).
            with self.assertRaisesRegex(ValueError, "outside isolated consumer packages folder"):
                CONSUMERS.assert_assets_use_packages(project_path, "Hexalith.EventStore.Client", "999.0.0-ci-test")

            (consumer / "packages" / "hexalith.eventstore.contracts" / "999.0.0-ci-test").mkdir(parents=True)
            # Third-party package remains allowed to resolve from fallback outside consumer/packages.
            self.assertEqual(
                0,
                CONSUMERS.assert_assets_use_packages(project_path, "Hexalith.EventStore.Client", "999.0.0-ci-test"),
            )


if __name__ == "__main__":
    unittest.main()
