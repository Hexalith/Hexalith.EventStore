"""Fresh restore graph boundary checks without a package feed or Docker."""

import copy
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import source


class FrozenProjectsTreeTests(unittest.TestCase):
    def test_exact_14_frozen_887e17f4_gitlinks_and_option_a_pair(self):
        expected = {
            "references/Hexalith.AI.Tools": "4e885f780c8d92f15704085239274930107736fd",
            "references/Hexalith.Builds": "3dd0b2970434a6a6735e341c42f008a3eb5db688",
            "references/Hexalith.CiCd": "81f60d66cf0cdda1a2608807a3ed5c4a2fe6c591",
            "references/Hexalith.Commons": "a9ed250c40d954ef4838f28ddd230fe18d95e3f9",
            "references/Hexalith.Conversations": "e9f72f13f93c3f99af68f2cf51136639aec1ceb3",
            "references/Hexalith.EventStore": "23acd54c4203144349dd2f1420439092823d0eb9",
            "references/Hexalith.EventStore.PackageMode": "dd6675c3b4fb612bd29273fde91205a95ca1d435",
            "references/Hexalith.Folders": "78c66f3f5ac1477f721505decad3fcc6621f6baa",
            "references/Hexalith.FrontComposer": "850f1419421b5519682ff8b71908c22297c27cf8",
            "references/Hexalith.McpCli": "29248dcc8aaa0999dd2aa237e56ae671d3a20c78",
            "references/Hexalith.Memories": "382b8dd12b8570301985ecdaf2bb403aeb6f9f83",
            "references/Hexalith.Parties": "b4e11826781fced8192387e23324c55199dd2e59",
            "references/Hexalith.Platform": "c65df3ffa1f4081c8135c20e871e4dd367913211",
            "references/Hexalith.Tenants": "4266eee52d581045ac11b4fa8208b0baad817d3d",
        }
        self.assertEqual(len(expected), 14)
        self.assertNotEqual(
            expected["references/Hexalith.EventStore"],
            expected["references/Hexalith.EventStore.PackageMode"],
        )
        projects = Path("projects-object-source")
        with patch.object(source, "tree", return_value=dict(expected)) as tree:
            self.assertEqual(source.frozen_projects_tree(projects), expected)
            tree.assert_called_once_with(projects, "887e17f4e5f5f7250c9a469c6a713fec47d04c21")
            for path in expected:
                with self.subTest(path=path):
                    tree.return_value = expected | {path: "b" * 40}
                    with self.assertRaisesRegex(ValueError, "frozen Projects root gitlinks"):
                        source.frozen_projects_tree(projects)
            # Option A pair must stay exact: equating PackageMode to source EventStore is rejected.
            tree.return_value = expected | {
                "references/Hexalith.EventStore.PackageMode": expected["references/Hexalith.EventStore"],
            }
            with self.assertRaisesRegex(ValueError, "frozen Projects root gitlinks"):
                source.frozen_projects_tree(projects)
            for drift in (expected | {"references/Hexalith.Other": "b" * 40},
                          {key: value for key, value in expected.items() if not key.endswith(".PackageMode")}):
                tree.return_value = drift
                with self.assertRaisesRegex(ValueError, "frozen Projects root gitlinks"):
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
