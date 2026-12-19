"""Focused evidence tests with no private daemon or qualification claim."""

import copy
import json
from pathlib import Path
import tempfile
import unittest
from urllib.parse import quote

import audit


PASS = "2026-12-06T15:00:00+00:00"
DIGEST = "a" * 64


class CaseMapTests(unittest.TestCase):
    def setUp(self):
        self.mapping = audit.read_json(audit.MAP)
        self.prior = {"cases": [dict(zip(("scenario", "case"), row["prior"], strict=True), expectedBoundary=
                                     "supported" if row["disposition"] == "package-tag-only" else row["disposition"])
                                for row in self.mapping["cases"]]}

    def test_exact_families_and_boundaries(self):
        expected = audit.check_map(self.mapping, self.prior)
        self.assertEqual(len(expected), 104)
        self.assertEqual(expected["post-upgrade-restore", "source-primary"]["boundary"], "supported")
        self.assertEqual(expected["pre-upgrade-restore", "source-independent"]["boundary"], "containment")
        self.assertEqual(expected["registered-evolution", "source-independent-registered-manifest-production-hop"]["boundary"], "refusal")

    def test_missing_case(self):
        self.mapping["cases"].pop()
        with self.assertRaisesRegex(audit.InvalidEvidence, "account for all"):
            audit.check_map(self.mapping, self.prior)

    def test_refusal_cannot_be_excluded(self):
        row = next(item for item in self.mapping["cases"] if item["disposition"] == "refusal")
        row["disposition"] = "package-tag-only"
        row["reason"] = "proposed omission"
        del row["source"]
        with self.assertRaisesRegex(audit.InvalidEvidence, "cannot remove a refusal"):
            audit.check_map(self.mapping, self.prior)

    def test_no_self_reported_skips_or_duplicate_ids(self):
        expected = {("replay", "primary"): {"boundary": "supported", "minAssertions": 1}}
        row = {"Scenario": "replay", "Case": "primary", "Execution": "passed", "Compatibility": "compatible",
               "Assertions": 1, "Started": PASS, "Ended": PASS, "Failures": [], "Error": None}
        self.assertEqual(audit.check_observations(expected, [row])["replay", "primary"], row)
        with self.assertRaisesRegex(audit.InvalidEvidence, "Case failed or unavailable"):
            audit.check_observations(expected, [dict(row, Execution="skipped")])
        with self.assertRaisesRegex(audit.InvalidEvidence, "Duplicate"):
            audit.check_observations(expected, [row, row])


class ProvenanceTests(unittest.TestCase):
    def test_source_receipt_binds_the_frozen_successor(self):
        fixture = audit.HERE / "fixture.patch"
        receipt = {
            "projectsRevision": "887e17f4e5f5f7250c9a469c6a713fec47d04c21",
            "eventStoreRevision": "23acd54c4203144349dd2f1420439092823d0eb9", "dependencyMode": "source",
            "rootGitlinks": {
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
            },
            "projectsBuilds": {"revision": "3dd0b2970434a6a6735e341c42f008a3eb5db688",
                               "sha256": "fb977418ba62553584656ad71fb842a6c8685ee3a8bc0865b2308edf37b72b25",
                               "runtime": "1.19.3"},
            "platformBuilds": {"revision": "53b8ac80c4758a8df5f472be36ec87771a4a5cef",
                               "sha256": "fb977418ba62553584656ad71fb842a6c8685ee3a8bc0865b2308edf37b72b25"},
            "eventStoreNestedBuilds": "53b8ac80c4758a8df5f472be36ec87771a4a5cef", "caseMapSha256": DIGEST,
            "fixturePatchSha256": audit.digest(fixture), "predecessorPatchSha256": audit.PREDECESSOR_PATCH,
        }
        roots = (f"references/Hexalith.{name}" for name in ("EventStore", "Commons", "Tenants", "Builds"))
        receipt["materializedRoots"] = {key: receipt["rootGitlinks"][key] for key in roots}
        self.assertIn(f'internal const string Revision = "{audit.EVENTSTORE}";', fixture.read_text(encoding="utf-8"))
        audit.check_source(receipt, DIGEST, fixture)
        for field, key in (("rootGitlinks", "references/Hexalith.EventStore"),
                           ("rootGitlinks", "references/Hexalith.EventStore.PackageMode"),
                           ("rootGitlinks", "references/Hexalith.Builds"),
                           ("rootGitlinks", "references/Hexalith.Platform"),
                           ("rootGitlinks", "references/Hexalith.FrontComposer"),
                           ("projectsBuilds", "revision"), ("projectsBuilds", "sha256"), ("projectsBuilds", "runtime"),
                           ("platformBuilds", "revision"), ("platformBuilds", "sha256")):
            with self.subTest(field=field, key=key):
                wrong = copy.deepcopy(receipt)
                wrong[field][key] = "0" * len(wrong[field][key])
                with self.assertRaises(audit.InvalidEvidence):
                    audit.check_source(wrong, DIGEST, fixture)
        equated = copy.deepcopy(receipt)
        equated["rootGitlinks"]["references/Hexalith.EventStore.PackageMode"] = equated["eventStoreRevision"]
        with self.assertRaisesRegex(audit.InvalidEvidence, "Projects root gitlinks differ"):
            audit.check_source(equated, DIGEST, fixture)
        for prior in ("86e6c0f48c80ea1ec7e85860a69b2365a131aacc", "d826a810763d9f31040605681a64887596254863"):
            with self.subTest(prior=prior):
                with self.assertRaisesRegex(audit.InvalidEvidence, "Wrong Projects checkout"):
                    audit.check_source(dict(receipt, projectsRevision=prior), DIGEST, fixture)
        del receipt["rootGitlinks"]["references/Hexalith.Conversations"]
        with self.assertRaisesRegex(audit.InvalidEvidence, "Projects root gitlinks differ"):
            audit.check_source(receipt, DIGEST, fixture)

    @staticmethod
    def graph(cohort, role):
        edges = {"Hexalith.EventStore." + name for name in audit.SDK_LIBRARIES}
        if role == "Host":
            edges |= {"Hexalith.EventStore.Admin.Abstractions", "Hexalith.EventStore.Gateway"}
        return {
            "cohort": cohort, "role": role, "sourceRevision": audit.EVENTSTORE, "configuration": "Debug",
            "projectAssetsSha256": DIGEST, "depsSha256": DIGEST,
            "projectEdges": {edge: f"references/Hexalith.EventStore/src/{edge}/{edge}.csproj" for edge in sorted(edges)},
            "packageVersions": {"Dapr.Client": audit.DAPR_PACKAGES},
            "executableHashes": {role + extension: DIGEST for extension in (".dll", ".deps.json", ".runtimeconfig.json")},
            "builtAssemblyHashes": dict.fromkeys(edges | {role}, DIGEST),
        }

    def test_source_graph_rejects_fallback_and_path_escape(self):
        graphs = [self.graph(cohort, role) for cohort in ("source-primary", "source-independent")
                  for role in ("Host", "Domain", "Probe")]
        self.assertEqual(len(audit.check_graphs(graphs)), 6)
        substitution = copy.deepcopy(graphs)
        substitution[0]["packageVersions"]["HEXALITH.EventStore.Contracts"] = "6.0.0"
        with self.assertRaisesRegex(audit.InvalidEvidence, "restored from a package"):
            audit.check_graphs(substitution)
        graphs[0]["projectEdges"]["Hexalith.EventStore.Contracts"] = "references/Hexalith.Commons/a.csproj"
        with self.assertRaisesRegex(audit.InvalidEvidence, "outside its declared root"):
            audit.check_graphs(graphs)

    def test_source_loaded_hash_must_match(self):
        graph = self.graph("source-primary", "Host")
        row = {"identities": [{"name": name, "configuration": "Debug", "sha256": DIGEST,
                               "informationalVersion": "1.0.0+" + audit.EVENTSTORE}
                              for name in graph["builtAssemblyHashes"]]}
        audit.check_loaded(row, graph)
        row["identities"][0]["sha256"] = "0" * 64
        with self.assertRaisesRegex(audit.InvalidEvidence, "Loaded EventStore assemblies differ"):
            audit.check_loaded(row, graph)

    def test_native_pass_requires_exact_assembly_type_method_and_coordinator_hash(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "native.xml"
            xml = (f'<assemblies><assembly name="{audit.NATIVE_ASSEMBLY}" total="1" passed="1" failed="0" skipped="0" errors="0" not-run="0">'
                   f'<test name="{audit.NATIVE_TYPE}.{audit.NATIVE_METHOD}" type="{audit.NATIVE_TYPE}" '
                   f'method="{audit.NATIVE_METHOD}" result="Pass" /></assembly></assemblies>')
            path.write_text(xml)
            audit.check_native(path)
            for identity in (audit.NATIVE_ASSEMBLY, audit.NATIVE_TYPE, audit.NATIVE_METHOD):
                with self.subTest(identity=identity):
                    path.write_text(xml.replace(identity, "unrelated"))
                    with self.assertRaisesRegex(audit.InvalidEvidence, "Wrong or nonpassing"):
                        audit.check_native(path)
            path.write_text(xml.replace('skipped="0"', 'skipped="1"'))
            with self.assertRaisesRegex(audit.InvalidEvidence, "failed, errored or skipped"):
                audit.check_native(path)
        invocation = {"nativeExecution": {"assembly": audit.NATIVE_ASSEMBLY, "testType": audit.NATIVE_TYPE,
                                          "method": audit.NATIVE_METHOD, "sha256": DIGEST}}
        audit.check_native_execution(invocation, DIGEST)
        with self.assertRaisesRegex(audit.InvalidEvidence, "Executing native assembly identity"):
            audit.check_native_execution(invocation, "0" * 64)

    def test_graph_requires_all_role_assemblies(self):
        graphs = [self.graph(cohort, role) for cohort in ("source-primary", "source-independent")
                  for role in ("Host", "Domain", "Probe")]
        graphs[0]["builtAssemblyHashes"].pop("Hexalith.EventStore.Gateway")
        with self.assertRaisesRegex(audit.InvalidEvidence, "role SDK/entry assembly"):
            audit.check_graphs(graphs)

    def test_assets_bind_real_edges_and_exact_fresh_package_folder(self):
        graph = self.graph("source-primary", "Host")
        checkout = Path("/scratch/source-primary-Host")
        assets = {"project": {"restore": {"projectPath": str(checkout / "consumer/Host.csproj"),
                                          "packagesPath": str(checkout / "packages")}},
                  "packageFolders": {str(checkout / "packages"): {}},
                  "libraries": {edge + "/1.0.0": {"type": "project", "msbuildProject": "../" + project}
                                for edge, project in graph["projectEdges"].items()}}
        assets["libraries"]["Dapr.Client/1.19.1"] = {"type": "package"}
        deps = {"libraries": {key: {"type": library["type"]} for key, library in assets["libraries"].items()}}
        deps["libraries"]["Host/1.0.0"] = {"type": "project"}
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp)
            prefix = path / "source-primary-Host"
            deps_file = prefix.with_suffix(".deps.json")
            deps_file.write_text(json.dumps(deps))
            graph["depsSha256"] = audit.digest(deps_file)
            def check(selected):
                asset_file = prefix.with_suffix(".assets.json")
                asset_file.write_text(json.dumps(selected))
                graph["projectAssetsSha256"] = audit.digest(asset_file)
                audit.check_graph_artifacts(path, {("source-primary", "Host"): graph})
            check(assets)
            broken = copy.deepcopy(assets)
            broken["libraries"]["Hexalith.EventStore.Contracts/1.0.0"]["msbuildProject"] = "../extra.csproj"
            with self.assertRaisesRegex(audit.InvalidEvidence, "restore graph disagrees"):
                check(broken)
            broken = copy.deepcopy(assets)
            broken["packageFolders"]["/fallback"] = {}
            with self.assertRaisesRegex(audit.InvalidEvidence, "labeled fresh package folder"):
                check(broken)
            broken = copy.deepcopy(assets)
            broken["project"]["restore"]["packagesPath"] = "/wrong-role/packages"
            with self.assertRaisesRegex(audit.InvalidEvidence, "labeled fresh package folder"):
                check(broken)

    def test_outer_cleanup_has_own_independent_sentinel_observation(self):
        state = {"schema": "hexalith.eventstore.p1r-source-private-engine.v1", "sentinelBefore": "fixed",
                 "sentinelAfter": "fixed", "sentinelUnchanged": True, "privateResourcesAbsent": True,
                 "ownedResourcesAbsent": True, "cleanupVerified": True, "commandExit": 0, "wrapperExit": 0}
        audit.check_outer(state, {"workspaceAbsent": True})
        with self.assertRaisesRegex(audit.InvalidEvidence, "Private sentinel changed"):
            audit.check_outer(dict(state, sentinelAfter="other"), {"workspaceAbsent": True})
        with self.assertRaisesRegex(audit.InvalidEvidence, "scratch removal"):
            audit.check_outer(state, {"workspaceAbsent": False})

    def test_failed_attempt_cannot_become_accepted(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp)
            (path / "failure.json").write_text(json.dumps({"boundary": "source-restore", "command": "dotnet restore", "exitCode": 1}))
            report = audit.assess(path)
            self.assertEqual(report["blocker"]["exitCode"], 1)
            self.assertEqual(report["status"], "blocked")
            self.assertFalse(report["candidate"])
            self.assertFalse(report["resultAccepted"])
            self.assertFalse(report["p1rUsable"])
            self.assertIsNone(report["writableRollback"])


class RecoveryTests(unittest.TestCase):
    def test_head_read_must_come_from_the_fresh_replay_process(self):
        actor = "tenant-a:counter:" + "0" * 32
        second = "tenant-b:counter:" + "0" * 32
        metadata = actor + ":metadata"
        previous = {metadata: DIGEST, actor + ":snapshot": DIGEST}
        previous.update({f"{actor}:events:{i}": DIGEST if 5 <= i <= 12 else None for i in range(1, 15)})
        appended = {**previous, metadata: "b" * 64, actor + ":events:13": DIGEST}
        other = {second + ":metadata": DIGEST, second + ":snapshot": None}
        other.update({f"{second}:events:{i}": DIGEST for i in range(1, 4)})
        def executions(append, profile, pid, count):
            return {"actor": actor, "append": append, "profileId": profile, "hostPid": pid,
                    "result": {"ok": True, "sequence": 13, "count": count, "metadata": {"retainedFloor": 5}}}
        def profile(name, backend, cohort, pid):
            return dict(profileId=name, redisContainer=backend, host={"Version": cohort},
                        owner="owner", appId="app", hostAddress="http://127.0.0.1:8080", hostProcessId=pid)
        profiles = [profile("original", "old", "source-primary", 1), profile("restored", "new", "source-primary", 17),
                    profile("restored", "new", "source-primary", 17), profile("fresh", "new", "source-independent", 24)]
        inventory_reads = []
        def inventory(address, hashes, active):
            ids = []
            for key, value in hashes.items():
                id_ = str(len(inventory_reads))
                ids.append(id_)
                inventory_reads.append(dict(Id=id_, Profile=active["profileId"], Backend=active["redisContainer"],
                    HostPid=active["hostProcessId"], AppId="app", Owner="owner", Actor=address, Key=key,
                    Address=f'http://127.0.0.1:8080/read/{quote(address, safe="")}/{quote(key, safe="")}',
                    Started=PASS, Ended=PASS, Status=404 if value is None else 200, ValueSha256=value, BodySha256=value, Bytes=64))
            return dict(hashes=hashes, readIds=ids, fixture=address, appId="app",
                        profileId=active["profileId"], database=active["redisContainer"],)
        measurements = {
            "ad17-mutation-freeze": [{"priorWriterPids": [1, 2, 3, 4], "noActiveWriters": True, "allExited": True}],
            "provider-backup": [{"sourceContainer": "old", "path": "owned-backup.rdb", "bytes": 999, "hash": DIGEST}],
            "durable-restored-head": [{"actor": actor, "profile": "fresh", "backend": "new", "metadataKey": metadata,
                                       "readId": "read", "head": 13, "floor": 5, "metadataHash": DIGEST}],
            "runtime-profile": [profiles[0], profiles[1], profiles[3]],
            "actual-execute-result": [executions(True, "restored", 17, 12), executions(False, "fresh", 24, 13)],
            "inventory:" + actor: [inventory(actor, hashes, active) for hashes, active in zip((previous, previous, appended, appended), profiles)],
            "inventory:" + second: [inventory(second, other, active) for active in profiles],
        }
        row = {"Measurements": {key + ("" if i == 1 else f"#{i}"): json.dumps(value)
                                 for key, values in measurements.items() for i, value in enumerate(values, 1)}}
        summary = {
            "stateReads": [{"Id": "read", "Status": 200, "HostPid": 24, "Profile": "fresh", "Backend": "new",
                            "Actor": actor, "Key": metadata, "ValueSha256": DIGEST}, *inventory_reads],
            "providerSaves": [{"container": "old", "started": PASS}],
            "managedLaunches": [{"Profile": "original", "Pid": pid, "Ended": PASS} for pid in (1, 2)],
            "daprLaunches": [{"Profile": "original", "Pid": pid, "Ended": PASS} for pid in (3, 4)],
            "files": [dict(Path="owned-backup.rdb", Purpose=label, Exists=exists, Sha256=DIGEST if exists else None, Bytes=999)
                      for label, exists in (("provider-backup-copied", True), ("provider-backup-before-restore", True),
                                            ("provider-backup-destroyed", False))],
        }
        audit.check_recovery(row, summary)
        without_execute = copy.deepcopy(row)
        del without_execute["Measurements"]["actual-execute-result#2"]
        with self.assertRaisesRegex(audit.InvalidEvidence, "Missing mandatory recovery execute"):
            audit.check_recovery(without_execute, summary)
        for field, altered in (("Backend", "unrelated"), ("Status", 200), ("ValueSha256", None)):
            broken = copy.deepcopy(summary)
            index = 3 if field == "Status" else 1
            broken["stateReads"][index][field] = altered
            with self.subTest(field=field), self.assertRaisesRegex(audit.InvalidEvidence, "Inventory read is not bound"):
                audit.check_recovery(row, broken)
        shortened = copy.deepcopy(row)
        label = "inventory:" + actor
        entry = json.loads(shortened["Measurements"][label])
        del entry["hashes"][actor + ":events:14"]
        shortened["Measurements"][label] = json.dumps(entry)
        with self.assertRaisesRegex(audit.InvalidEvidence, "Inventory keys"):
            audit.check_recovery(shortened, summary)
        summary["stateReads"][0]["HostPid"] = 17
        with self.assertRaisesRegex(audit.InvalidEvidence, "independent state read"):
            audit.check_recovery(row, summary)


class CleanupTests(unittest.TestCase):
    def test_each_drill_and_main_requires_distinct_final_scan(self):
        with tempfile.TemporaryDirectory() as temp:
            parent = Path(temp)
            names = ("matrix-cleanup-twice", "timeout-and-detached-descendant", "cancellation-and-startup-failure")
            owners = ["p1r-" + character * 32 for character in "abc"]
            summary = dict(disposed=True, processScans=[], cleanupPasses=[])
            observed = {}
            for owner, name in zip(owners, names, strict=True):
                (parent / owner).mkdir()
                (parent / owner / "cleanup.json").write_text("[]")
                root = "/scratch/invocations/" + owner
                observed["failure-cleanup", name] = {"Measurements": {
                    "cleanup-runtime": json.dumps({"owner": owner, "root": root})}}
                for i in range(3):
                    id_ = owner + str(i)
                    summary["processScans"].append(dict(Id=id_, Owner=owner, Pids=[], Started=PASS, Ended=PASS))
                    summary["cleanupPasses"].append(dict(Owner=owner, Root=root, ProcessScanId=id_, Started=PASS, Ended=PASS,
                        Final=i == 2, Baseline="baseline", After="baseline", Failures=0, RemainingProcesses=0))
            audit.check_inner(parent / owners[0], summary, observed)
            duplicate = copy.deepcopy(summary)
            duplicate["cleanupPasses"][3]["ProcessScanId"] = duplicate["cleanupPasses"][0]["ProcessScanId"]
            with self.assertRaisesRegex(audit.InvalidEvidence, "distinct owner process scans"):
                audit.check_inner(parent / owners[0], duplicate, observed)
            summary["cleanupPasses"][-1]["Final"] = False
            with self.assertRaisesRegex(audit.InvalidEvidence, "final disposal"):
                audit.check_inner(parent / owners[0], summary, observed)


if __name__ == "__main__":
    unittest.main()
