"""Fresh restore graph boundary checks without a package feed or Docker."""

import copy
from pathlib import Path
import tempfile
import unittest

import source


class RestoreGraphTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.role = "Probe"
        self.project = self.root / "consumer/Probe.csproj"
        self.project.parent.mkdir()
        self.assets = self.project.parent / "obj/project.assets.json"
        self.assets.parent.mkdir()
        self.output = self.project.parent / "bin/Debug/net11.0"
        self.output.mkdir(parents=True)
        self.deps = self.output / "Probe.deps.json"
        (self.output / "Probe.dll").write_bytes(b"fixture")
        self.lib = {}
        for role in source.ROLE_LIBRARIES:
            name = "Hexalith.EventStore." + role
            project = Path("references/Hexalith.EventStore/src") / name / (name + ".csproj")
            full = self.root / project
            full.parent.mkdir(parents=True)
            full.touch()
            binary = full.parent / "bin/Debug/net11.0" / (name + ".dll")
            binary.parent.mkdir(parents=True)
            payload = name.encode()
            binary.write_bytes(payload)
            (self.output / binary.name).write_bytes(payload)
            self.lib[name + "/1.0.0"] = {"type": "project", "msbuildProject": "../" + project.as_posix()}
        self.lib["Dapr.Client/1.19.1"] = {"type": "package"}
        self.graph = {"libraries": self.lib, "targets": {"net11.0": {}},
                      "packageFolders": {str(self.root / "packages"): {}}}
        self.runtime_graph = {"targets": {"net11.0": {}}, "libraries": {
            name: {"type": row["type"]} for name, row in self.lib.items()}}
        self.runtime_graph["libraries"]["Probe/1.0.0"] = {"type": "project"}

    def assess(self):
        source.write(self.assets, self.graph)
        source.write(self.deps, self.runtime_graph)
        return source.inspect_graph(self.project, self.root, self.output, self.role)

    def test_normalizes_fresh_cache_path_without_accepting_extra_cache(self):
        _, _, _, hashes = self.assess()
        self.assertIn("Probe", hashes)
        self.graph["packageFolders"][str(self.root / "fallback")] = {}
        with self.assertRaisesRegex(ValueError, "fresh private package directory"):
            self.assess()

    def test_rejects_restored_eventstore_package_and_deps_drift(self):
        changed = copy.deepcopy(self.graph)
        coordinate = "Hexalith.EventStore.Contracts/1.0.0"
        self.graph["libraries"][coordinate]["type"] = "package"
        with self.assertRaisesRegex(ValueError, "fell back to package"):
            self.assess()
        self.graph = changed
        self.runtime_graph["libraries"][coordinate]["type"] = "package"
        with self.assertRaisesRegex(ValueError, "deps.json differs"):
            self.assess()

    def test_copied_product_dll_must_match_source_output(self):
        (self.output / "Hexalith.EventStore.Contracts.dll").write_bytes(b"not the source build")
        with self.assertRaisesRegex(ValueError, "independently built assembly"):
            self.assess()
