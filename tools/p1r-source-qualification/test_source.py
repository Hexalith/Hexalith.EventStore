"""Fresh restore graph boundary checks without a package feed or Docker."""

import copy
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import source


class FrozenProjectsTreeTests(unittest.TestCase):
    def test_only_the_two_successor_gitlinks_may_differ(self):
        prior = dict.fromkeys(source.ROOTS + tuple(source.SUCCESSOR_GITLINKS) + (
            "references/Hexalith.Conversations", "references/Hexalith.EventStore.PackageMode",
        ), "a" * 40)
        preflight = {"projectsRevision": "d826a810763d9f31040605681a64887596254863", "rootGitlinks": prior}
        projects = Path("projects-object-source")
        successor = prior | source.SUCCESSOR_GITLINKS
        with patch.object(source, "git", return_value=json.dumps({"candidate": preflight})) as git, \
                patch.object(source, "tree", return_value=successor) as tree:
            self.assertEqual(source.frozen_projects_tree(projects), successor)
            git.assert_called_once_with(projects, "show", f"{source.PREFLIGHT}:{source.PREFLIGHT_PATH}")
            tree.assert_called_once_with(projects, "86e6c0f48c80ea1ec7e85860a69b2365a131aacc")
            for path in successor:
                with self.subTest(path=path):
                    tree.return_value = successor | {path: "b" * 40}
                    with self.assertRaisesRegex(ValueError, "frozen Projects root gitlinks"):
                        source.frozen_projects_tree(projects)
            for drift in (successor | {"references/Hexalith.Other": "b" * 40},
                          {key: value for key, value in successor.items() if not key.endswith(".PackageMode")}):
                tree.return_value = drift
                with self.assertRaisesRegex(ValueError, "frozen Projects root gitlinks"):
                    source.frozen_projects_tree(projects)
            preflight["projectsRevision"] = source.PROJECTS
            git.return_value = json.dumps({"candidate": preflight})
            with self.assertRaisesRegex(ValueError, "historical Projects preflight anchor"):
                source.frozen_projects_tree(projects)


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
