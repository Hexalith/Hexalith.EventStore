"""Focused evidence tests with no private daemon or qualification claim."""

import copy
import json
from pathlib import Path
import tempfile
import unittest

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
    @staticmethod
    def graph(cohort, role):
        edge = "Hexalith.EventStore.Contracts"
        return {
            "cohort": cohort, "role": role, "sourceRevision": audit.EVENTSTORE, "configuration": "Debug",
            "projectAssetsSha256": DIGEST, "depsSha256": DIGEST,
            "projectEdges": {edge: f"references/Hexalith.EventStore/src/{edge}/{edge}.csproj"},
            "packageVersions": {"Dapr.Client": audit.DAPR_PACKAGES},
            "executableHashes": {role + extension: DIGEST for extension in (".dll", ".deps.json", ".runtimeconfig.json")},
            "builtAssemblyHashes": {edge: DIGEST},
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
        row = {"identities": [{"name": "Hexalith.EventStore.Contracts", "configuration": "Debug", "sha256": DIGEST,
                                "informationalVersion": "1.0.0+" + audit.EVENTSTORE}]}
        audit.check_loaded(row, graph)
        row["identities"][0]["sha256"] = "0" * 64
        with self.assertRaisesRegex(audit.InvalidEvidence, "Loaded EventStore assemblies differ"):
            audit.check_loaded(row, graph)

    def test_native_pass_rejects_wrong_method_and_skip(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "native.xml"
            xml = ('<assemblies><assembly total="1" passed="1" failed="0" skipped="0" errors="0" not-run="0">'
                   '<test method="ProjectsPinnedSourceOnlyAsync" result="Pass" /></assembly></assemblies>')
            path.write_text(xml)
            audit.check_native(path, "ProjectsPinnedSourceOnlyAsync")
            with self.assertRaisesRegex(audit.InvalidEvidence, "Wrong or nonpassing"):
                audit.check_native(path, "HistoricalPackageMatrix")
            path.write_text(xml.replace('skipped="0"', 'skipped="1"'))
            with self.assertRaisesRegex(audit.InvalidEvidence, "failed, errored or skipped"):
                audit.check_native(path, "ProjectsPinnedSourceOnlyAsync")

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
        actor = "tenant-a:counter:fixture"
        second = "tenant-b:counter:fixture"
        metadata = actor + ":metadata"
        previous = {metadata: "before", actor + ":snapshot": "snapshot-hash", actor + ":events:12": "event-12-hash"}
        appended = {**previous, metadata: "after", actor + ":events:13": "event-13-hash"}
        other = {second + ":metadata": "isolation-hash"}
        def executions(append, profile, pid, count):
            return {"actor": actor, "append": append, "profileId": profile, "hostPid": pid,
                    "result": {"ok": True, "sequence": 13, "count": count, "metadata": {"retainedFloor": 5}}}
        def profile(name, backend, cohort):
            return {"profileId": name, "redisContainer": backend, "host": {"Version": cohort}}
        measurements = {
            "ad17-mutation-freeze": [{"priorWriterPids": [1, 2, 3, 4], "noActiveWriters": True, "allExited": True}],
            "provider-backup": [{"sourceContainer": "old", "path": "owned-backup.rdb", "bytes": 999, "hash": DIGEST}],
            "durable-restored-head": [{"actor": actor, "profile": "fresh", "backend": "new", "metadataKey": metadata,
                                       "readId": "read", "head": 13, "floor": 5, "metadataHash": DIGEST}],
            "runtime-profile": [profile("original", "old", "source-primary"), profile("restored", "new", "source-primary"),
                                profile("fresh", "new", "source-independent")],
            "actual-execute-result": [executions(True, "restored", 17, 12), executions(False, "fresh", 24, 13)],
            "inventory:" + actor: [{"hashes": hashes} for hashes in (previous, previous, appended, appended)],
            "inventory:" + second: [{"hashes": other}] * 4,
        }
        row = {"Measurements": {key + ("" if i == 1 else f"#{i}"): json.dumps(value)
                                 for key, values in measurements.items() for i, value in enumerate(values, 1)}}
        summary = {
            "stateReads": [{"Id": "read", "Status": 200, "HostPid": 24, "Profile": "fresh", "Backend": "new",
                            "Actor": actor, "Key": metadata, "ValueSha256": DIGEST}],
            "providerSaves": [{"container": "old", "started": PASS}],
            "managedLaunches": [{"Profile": "original", "Pid": pid, "Ended": PASS} for pid in (1, 2)],
            "daprLaunches": [{"Profile": "original", "Pid": pid, "Ended": PASS} for pid in (3, 4)],
            "files": [dict(Path="owned-backup.rdb", Purpose=label, Exists=exists, Sha256=DIGEST if exists else None, Bytes=999)
                      for label, exists in (("provider-backup-copied", True), ("provider-backup-before-restore", True),
                                            ("provider-backup-destroyed", False))],
        }
        audit.check_recovery(row, summary)
        summary["stateReads"][0]["HostPid"] = 17
        with self.assertRaisesRegex(audit.InvalidEvidence, "independent state read"):
            audit.check_recovery(row, summary)


if __name__ == "__main__":
    unittest.main()
