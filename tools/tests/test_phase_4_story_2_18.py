"""Registration, source binding and refusal checks for the native query proof."""

import base64
import copy
import hashlib
import json
from pathlib import Path
import secrets
import socket
import subprocess
import sys
import tempfile
from types import SimpleNamespace
import unittest
from unittest import mock
import xml.etree.ElementTree as ET

import test_phase_4_transition as T
import test_phase_4_story_completion as W
import phase_4_story_2_18 as A
import phase_4_story_completion as S
import phase_4_transition as C


class ConditionalQueryProofTests(unittest.TestCase):
    def setUp(self):
        scratch = tempfile.TemporaryDirectory()
        self.addCleanup(scratch.cleanup)
        self.root = Path(scratch.name)

    def claim(self, target):
        return {"story_key": A.STORY_KEY, "story_id": "2.18", "spec_path": A.SPEC, "target": target,
                "scope": "slice", "nfr_ids": ["NFR8", "NFR12"], "high_risk_nfr_ids": ["NFR12"],
                "coverage_sha256": "a" * 64}

    def test_only_the_exact_supporting_slice_registers_for_both_targets(self):
        for target in ("spec", "tracker"):
            claim = self.claim(target)
            self.assertIs(S.adapter_for(claim), A)
            for field, wrong in {"story_id": "2.19", "story_key": "2-18-other", "spec_path": A.SPEC.replace("spec-", ""),
                                 "scope": "story", "nfr_ids": ["NFR12"], "high_risk_nfr_ids": []}.items():
                with self.subTest(target=target, field=field):
                    self.assertIsNone(S.adapter_for({**claim, field: wrong}))

    def report(self):
        result = ET.Element("assemblies")
        assembly = ET.SubElement(result, "assembly", {"name": str(self.root / A.ASSEMBLY), "total": "6", "passed": "6",
                                                       "failed": "0", "skipped": "0", "not-run": "0", "errors": "0"})
        collection = ET.SubElement(assembly, "collection")
        for component, declarative, legacy in (
            ("pubsub", False, False), ("in-memory-events", False, False),
            ("in-memory-events", True, False), ("pubsub", False, True),
            ("in-memory-events", False, True), ("in-memory-events", True, True),
        ):
            display = f'{A.SELECTOR}(component: \\"{component}\\", declarative: {declarative}, legacyFinite: {legacy})'
            ET.SubElement(collection, "test", {"name": display, "type": A.TEST_TYPE, "method": A.METHOD, "result": "Pass"})
        return result

    def cases(self, report):
        path = self.root / "native.xml"
        ET.ElementTree(report).write(path)
        return A.passing_cases(path, self.root / A.ASSEMBLY)

    def test_exact_xunit_cases_normalize_independently_of_execution_order(self):
        report = self.report()
        reordered = copy.deepcopy(report)
        collection = reordered.find(".//collection")
        collection[:] = list(reversed(collection[:]))
        cases = self.cases(report)
        self.assertEqual(cases, self.cases(reordered))
        self.assertEqual(6, len(cases))
        self.assertTrue(all(row["result"] == "PASS" for row in cases))

    def test_evidence_schema_requires_the_producers_exact_case_order_and_membership(self):
        schema = json.loads((T.ROOT / "tools/phase-4-transition.schema.json").read_text())
        cases = self.cases(self.report())
        constraint = schema["$defs"]["story_2_18_evidence"]["properties"]["cases"]
        self.assertEqual({"const": cases}, constraint)
        alternate = copy.deepcopy(cases)
        alternate[2]["component"] = "pubsub"
        self.assertNotEqual(constraint["const"], alternate)

    def test_green_totals_cannot_hide_unrelated_duplicate_missing_or_skipped_cases(self):
        for change in ("unrelated", "duplicate", "missing", "skipped", "other_assembly", "assembly_error"):
            with self.subTest(change=change):
                report = self.report()
                collection = report.find(".//collection")
                if change == "unrelated":
                    collection[0].set("method", "AnotherPassingTest")
                elif change == "duplicate":
                    collection[5].set("name", collection[0].get("name"))
                elif change == "missing":
                    collection.remove(collection[0])
                elif change == "skipped":
                    collection[0].set("result", "Skip")
                elif change == "other_assembly":
                    report[0].set("name", str(self.root / "other.dll"))
                else:
                    report[0].set("errors", "1")
                with self.assertRaisesRegex(C.Refusal, "Story 2.18") as caught:
                    self.cases(report)
                self.assertEqual("STORY_EVIDENCE_FAILED", caught.exception.code)

    def test_wrong_runtime_does_not_reach_build_or_test(self):
        profile = self.root / A.CANDIDATE_PROFILE
        profile.parent.mkdir(parents=True)
        profile.write_bytes((T.ROOT / A.CANDIDATE_PROFILE).read_bytes())
        wrong = self.root / secrets.token_hex(8)
        wrong.write_bytes(b"not daprd")
        wrong.chmod(0o700)
        for path, reason in ((wrong, "differs from the pinned runtime"), (self.root / "missing", "prerequisite unavailable")):
            with self.subTest(path=path), mock.patch.dict("os.environ", {"QUALIFICATION_DAPRD": str(path)}):
                with self.assertRaisesRegex(C.Refusal, reason) as caught:
                    A.runtime_inputs(self.root)
                self.assertEqual("STORY_EVIDENCE_FAILED", caught.exception.code)

    def test_approval_subject_changes_when_the_authenticated_tree_changes(self):
        for root_tree in ("c" * 40, "d" * 40):
            api = SimpleNamespace(get=lambda path: {"sha": T.HEAD, "tree": {"sha": root_tree}})
            self.assertEqual(C.digest(C.canonical({"adapter": A.ADAPTER, "root_tree": root_tree})),
                             A.subject_at(api, T.HEAD))

    def test_git_snapshot_timeout_refuses_with_the_evidence_limit_code(self):
        control = SimpleNamespace(root=self.root, head=T.HEAD, story=self.claim("spec"), story_evidence=None)
        with mock.patch.object(A.Source, "git", side_effect=subprocess.TimeoutExpired("git", 60)):
            with self.assertRaisesRegex(C.Refusal, "Git snapshot exceeded its time limit") as caught:
                A.evaluate(control)
        self.assertEqual("STORY_EVIDENCE_LIMIT", caught.exception.code)
        self.assertIsNone(control.story_evidence)

    def test_invalid_nuget_zip_refuses_with_the_evidence_failure_code(self):
        package = self.root / "sample" / "1.0.0"
        package.mkdir(parents=True)
        content = b"not a zip archive"
        (package / "sample.1.0.0.nupkg").write_bytes(content)
        (package / "sample.1.0.0.nupkg.sha512").write_bytes(base64.b64encode(hashlib.sha512(content).digest()))
        tree = "c" * 40
        manifest = {"head": T.HEAD, "root_tree": tree, "submodules": [{"commit": "d" * 40}]}
        control = SimpleNamespace(root=self.root, story=self.claim("spec"), subject=A.subject_digest(tree),
                                  binding={}, story_evidence=None)
        with mock.patch.object(A, "inventory", return_value=manifest), \
             mock.patch.object(A, "run", side_effect=lambda root, _: A.Source.dependency_inventory(root)):
            with self.assertRaisesRegex(C.Refusal, "restored NuGet archive is invalid") as caught:
                A.evaluate(control)
        self.assertEqual("STORY_EVIDENCE_FAILED", caught.exception.code)
        self.assertIsNone(control.story_evidence)

    def test_fixture_docker_refuses_a_different_image_and_a_replaced_socket(self):
        docker = self.root / "fake-docker"
        docker.write_text(f"#!{sys.executable} -I\nimport json, sys\nprint(json.dumps(sys.argv[1:]))\n")
        docker.chmod(0o700)
        endpoint = self.root / "d.sock"
        host = "unix://" + str(endpoint)
        owner = "a" * 32
        with socket.socket(socket.AF_UNIX) as original, socket.socket(socket.AF_UNIX) as replacement:
            original.bind(str(endpoint))
            bound = endpoint.lstat()
            wrapper = A.write_fixture_docker(self.root, docker, host, (bound.st_dev, bound.st_ino), owner) / "docker"
            startup = ["--detach", "--rm", "--pull", "never", "--name", "catalog-redis-fixture", "--label",
                       "hexalith.route-catalog-fixture=fixture", "--publish", "127.0.0.1::6379", "--tmpfs", "/data"]
            command = [str(wrapper), "--host", host, "run"]
            accepted = subprocess.run([*command, *startup, A.REDIS_IMAGE, "redis-server", "--save", "", "--appendonly", "no"],
                                      check=True, capture_output=True, text=True)
            forwarded = json.loads(accepted.stdout)
            image_index = forwarded.index(A.REDIS_IMAGE)
            self.assertEqual(["--label", A.DOCKER_OWNER_LABEL + "=" + owner], forwarded[image_index - 2:image_index])

            # Supplying the pinned string as a flag value cannot authorize a different actual image.
            wrong_image = subprocess.run([*command, *startup, "--label", A.REDIS_IMAGE, "redis:latest", "redis-server"],
                                         capture_output=True, text=True)
            self.assertNotEqual(0, wrong_image.returncode)
            self.assertIn("requires the pinned Redis image", wrong_image.stderr)
            self.assertEqual("", wrong_image.stdout)

            # Option value validation: --pull, --publish, and owner --label overrides.
            for bad_args, message in (
                (["--detach", "--pull", "always", "--publish", "127.0.0.1::6379", A.REDIS_IMAGE], "requires --pull never"),
                (["--detach", "--pull", "never", "--publish", "0.0.0.0:6379:6379", A.REDIS_IMAGE], "requires loopback --publish"),
                (["--detach", "--pull", "never", "--label", A.DOCKER_OWNER_LABEL + "=forged", A.REDIS_IMAGE], "refuses caller owner label override"),
                (["--detach", "--pull", "never", "--label", A.DOCKER_OWNER_LABEL, A.REDIS_IMAGE], "refuses caller owner label override"),
                (["--detach", "--pull"], "incomplete Docker run option"),
            ):
                with self.subTest(run_args=bad_args):
                    refused = subprocess.run([*command, *bad_args], capture_output=True, text=True)
                    self.assertNotEqual(0, refused.returncode)
                    self.assertIn(message, refused.stderr)
                    self.assertEqual("", refused.stdout)

            # Constrained inspect, exec, and rm subcommands.
            for allowed in (
                ["inspect", "container-1"],
                ["exec", "container-1", "redis-cli", "ping"],
                ["rm", "--force", "container-1"],
            ):
                with self.subTest(allowed=allowed):
                    result = subprocess.run([*command[:3], *allowed], check=True, capture_output=True, text=True)
                    self.assertEqual(["--host", host, *allowed], json.loads(result.stdout))

            for rejected, message in (
                (["inspect", "--format", "{{.Id}}", "container-1"], "unexpected Docker inspect arguments"),
                (["inspect", "--help"], "unexpected Docker inspect arguments"),
                (["exec", "container-1", "sh", "-c", "id"], "unexpected Docker exec arguments"),
                (["exec", "--privileged", "container-1", "redis-cli", "ping"], "unexpected Docker exec arguments"),
                (["rm", "container-1"], "unexpected Docker rm arguments"),
                (["rm", "--force", "container-1", "container-2"], "unexpected Docker rm arguments"),
                (["rm", "--force", "--volumes"], "unexpected Docker rm arguments"),
            ):
                with self.subTest(rejected=rejected):
                    refused = subprocess.run([*command[:3], *rejected], capture_output=True, text=True)
                    self.assertNotEqual(0, refused.returncode)
                    self.assertIn(message, refused.stderr)
                    self.assertEqual("", refused.stdout)

            alias = subprocess.run([*command[:3], "container", "run", "redis:latest"], capture_output=True, text=True)
            self.assertNotEqual(0, alias.returncode)
            self.assertIn("refuses an unexpected Docker command", alias.stderr)
            self.assertEqual("", alias.stdout)

            next_endpoint = self.root / "replacement.sock"
            replacement.bind(str(next_endpoint))
            next_endpoint.replace(endpoint)
            changed = subprocess.run([*command, *startup, A.REDIS_IMAGE, "redis-server"], capture_output=True, text=True)
            self.assertNotEqual(0, changed.returncode)
            self.assertIn("Docker socket changed", changed.stderr)
            self.assertEqual("", changed.stdout)

    def test_native_topology_assigns_distinct_ports_and_preserves_primary_failure(self):
        self.assertEqual(2, len(set(A.loopback_ports(2))))
        endpoint = self.root / "docker.sock"
        fake_docker = self.root / "docker"
        fake_docker.write_text("#!/bin/sh\nexit 0\n")
        fake_docker.chmod(0o700)
        runtime = {
            "images": {
                "placement": A.CANDIDATE_IDENTITIES["images"]["placement"],
                "scheduler": A.CANDIDATE_IDENTITIES["images"]["scheduler"],
                "redis": A.REDIS_IMAGE,
            },
        }
        with socket.socket(socket.AF_UNIX) as listener:
            listener.bind(str(endpoint))
            with mock.patch.object(A, "require_executable", return_value=fake_docker), \
                 mock.patch.object(A, "Path", return_value=endpoint), \
                 mock.patch.object(A, "execute_bounded", return_value=("a" * 64 + "\n").encode()), \
                 mock.patch.object(A, "wait_for_control_ports"), \
                 mock.patch.object(A.Source, "cleanup_owned_containers",
                                   side_effect=C.Refusal("STORY_EVIDENCE_FAILED", "cleanup failed")):
                with self.assertRaisesRegex(C.Refusal, "primary failure") as caught:
                    with A.native_topology(self.root, runtime):
                        raise C.Refusal("STORY_EVIDENCE_LIMIT", "primary failure")
                self.assertEqual("STORY_EVIDENCE_LIMIT", caught.exception.code)

    def private_checkout(self, repository, files, gitlinks=()):
        repository.mkdir(parents=True, exist_ok=True)
        A.Source.write_index(repository, [])
        entries = list(gitlinks)
        for path, content in files.items():
            destination = repository / path
            destination.parent.mkdir(parents=True, exist_ok=True)
            destination.write_bytes(content)
            entries.append({"path": path, "mode": "100644", "git_sha": A.Source.store_object(repository, "blob", content)})
        A.Source.write_index(repository, entries)
        tree = A.Source.git(repository, "write-tree").decode().strip()
        head = A.Source.store_object(
            repository, "commit",
            (f"tree {tree}\nauthor Fixture <fixture@example.test> 0 +0000\n"
             "committer Fixture <fixture@example.test> 0 +0000\n\nNative evidence fixture\n").encode(),
        )
        (repository / ".git/HEAD").write_text(head + "\n")
        return head, tree, entries

    def test_live_inventory_uses_authenticated_root_and_exact_builds_gitlink(self):
        builds = self.root / A.BUILDS
        builds_head, builds_tree, _ = self.private_checkout(builds, {"Props/Directory.Packages.props": b"<Project />\n"})
        files = dict.fromkeys((*A.CONTROL_FILES, A.SPEC, A.PROJECT, A.TEST_SOURCE, A.CANDIDATE_PROFILE, "global.json",
                               "nuget.config", "Directory.Build.props", "Directory.Build.targets",
                               "Directory.Packages.props"), b"fixture\n")
        files[".gitmodules"] = (f'[submodule "Builds"]\npath = {A.BUILDS}\n'
                                'url = https://github.com/Hexalith/Hexalith.Builds.git\n').encode()
        gitlink = {"path": A.BUILDS, "mode": "160000", "git_sha": builds_head}
        head, tree, entries = self.private_checkout(self.root, files, [gitlink])
        documents = {
            "/git/commits/" + head: {"sha": head, "tree": {"sha": tree}},
            "/git/trees/" + tree + "?recursive=1": {
                "sha": tree, "truncated": False,
                "tree": [{"path": row["path"], "mode": row["mode"], "sha": row["git_sha"],
                          "type": "commit" if row["mode"] == "160000" else "blob"} for row in entries],
            },
        }
        control = SimpleNamespace(root=self.root, head=head, api=SimpleNamespace(get=documents.__getitem__))
        manifest = A.inventory(control)
        self.assertEqual((head, tree, builds_head), (manifest["head"], manifest["root_tree"], manifest["submodules"][0]["commit"]))
        A.assert_stable(self.root, manifest)
        control.story = self.claim("spec")
        control.subject = A.subject_digest("c" * 40)
        with mock.patch.object(A, "run") as run:
            with self.assertRaisesRegex(C.Refusal, "build tree differs from the authenticated approval subject"):
                A.evaluate(control)
            run.assert_not_called()

        (self.root / A.TEST_SOURCE).write_bytes(b"different conditional test\n")
        with self.assertRaisesRegex(C.Refusal, "source differs from bound Git blob"):
            A.inventory(control)
        (self.root / A.TEST_SOURCE).write_bytes(files[A.TEST_SOURCE])

        other_builds_head = A.Source.store_object(
            builds, "commit", (f"tree {builds_tree}\n\nOther revision with identical files\n").encode(),
        )
        (builds / ".git/HEAD").write_text(other_builds_head + "\n")
        with self.assertRaisesRegex(C.Refusal, "checkout revision differs from the bound revision"):
            A.inventory(control)
        with self.assertRaisesRegex(C.Refusal, "checkout revision differs from the bound revision"):
            A.assert_stable(self.root, manifest)


class GuardedCompletionRefusals(unittest.TestCase):
    def setUp(self):
        self.writer = W.StoryCompletionTests(methodName="runTest")
        self.writer.setUp()
        self.addCleanup(self.writer.doCleanups)
        self.fixture = self.writer.f
        for path in A.CONTROL_FILES:
            destination = self.fixture.root / path
            destination.write_bytes((T.ROOT / path).read_bytes())
            self.fixture.blob(T.HEAD, path, destination.read_bytes())
        for commit, tree in ((T.HEAD, "c" * 40), (T.BEFORE, "d" * 40)):
            self.fixture.put("/git/commits/" + commit, {"sha": commit, "tree": {"sha": tree}})

    def select(self, target, approved_at="2026-01-02T00:00:00Z"):
        self.writer.select("2.18", target, path=A.SPEC)
        self.fixture.approve(created=approved_at, roles=["product-owner", "test-owner"])
        subject = A.subject_at(SimpleNamespace(get=self.fixture.api_document), T.HEAD)
        for reference in self.fixture.request["approvals"]:
            comment = self.fixture.api_document("/issues/comments/" + str(reference["comment_id"]))
            body = json.loads(comment["body"])
            body["subject_sha256"] = subject
            comment["body"] = C.canonical(body).decode()
            reference["body_sha256"] = C.digest(comment["body"].encode())

    def test_both_writers_require_seal_and_fresh_source_bound_proof(self):
        for target in ("spec", "tracker"):
            with self.subTest(target=target):
                self.select(target)
                self.writer.refused("SEAL_MISSING", target=target)
                missing_source = self.writer.evaluation("SOURCE_MISMATCH")
                self.assertTrue(set(A.CONTROL_FILES) <= {entry["path"] for entry in missing_source["binding"]["inputs"]})
                forged = {**missing_source, "result": "PASS", "codes": [],
                          "story_evidence": {"result": "PASS", "http_status_sequence": [200, 304, 200]}}
                self.fixture.artifact(candidate=forged)
                rejection = self.writer.refused("SOURCE_MISMATCH", target=target, authenticated=True)
                self.assertIn("checkout revision differs", rejection["message"])

    def test_source_only_push_requires_fresh_authenticated_approval(self):
        self.select("spec", approved_at="2026-01-01T23:59:59Z")
        for item in self.fixture.request["subjects"]:
            self.fixture.blob(T.BEFORE, item["path"], (self.fixture.root / item["path"]).read_bytes())
        self.writer.evaluation("APPROVAL_WINDOW")

    def test_post_proof_head_refusal_clears_only_story_2_18_evidence(self):
        self.select("spec")
        control = C.Control(self.fixture.root, self.fixture.request, None)
        evidence = {"result": "PASS"}

        def record_proof():
            control.story_evidence = evidence

        for conditional, retained in ((True, None), (False, evidence)):
            with self.subTest(conditional=conditional):
                control.conditional_story = conditional
                with mock.patch.object(control, "prepare"), mock.patch.object(control, "check_approvals"), \
                     mock.patch.object(control, "prerequisites", side_effect=record_proof), \
                     mock.patch.object(control, "current_head", side_effect=C.Refusal("SOURCE_MISMATCH", "main advanced")):
                    with self.assertRaises(C.Refusal) as caught:
                        control.evaluate()
                self.assertIs(retained, control.result("evaluate", [caught.exception.code])["story_evidence"])

    def test_level_mismatch_in_prerequisites_clears_story_2_18_evidence(self):
        self.select("spec")
        control = C.Control(self.fixture.root, self.fixture.request, None)
        control.required = "independent"
        control.achieved = "single-maintainer-attested"
        control.story = self.fixture.request["story"]

        def populate_evidence(ctrl):
            ctrl.story_evidence = {"result": "PASS"}

        with mock.patch.object(control, "prepare"), mock.patch.object(control, "check_approvals"), \
             mock.patch.object(A, "evaluate", side_effect=populate_evidence):
            with self.assertRaises(C.Refusal) as caught:
                control.evaluate()
        self.assertEqual("LEVEL_MISMATCH", caught.exception.code)
        self.assertIsNone(control.result("evaluate", [caught.exception.code])["story_evidence"])

    def test_consume_reconfirmation_and_refusals_clear_story_2_18_evidence(self):
        self.select("spec")
        tree = "c" * 40
        manifest = {"head": T.HEAD, "root_tree": tree, "submodules": [{"commit": "b" * 40}]}
        execution = {
            "dotnet_sdk": "11.0.100",
            "packages_sha256": "a" * 64,
            "runtime": {
                "version": A.RUNTIME,
                "daprd_sha256": A.CANDIDATE_IDENTITIES["binarySha256"],
                "images": {
                    "placement": A.CANDIDATE_IDENTITIES["images"]["placement"],
                    "scheduler": A.CANDIDATE_IDENTITIES["images"]["scheduler"],
                    "redis": A.REDIS_IMAGE,
                },
            },
            "cases": [
                {"component": component, "declarative": declarative, "legacy_finite": legacy, "result": "PASS"}
                for component, declarative, legacy in A.CASES
            ],
        }
        import os
        import phase_4_transport_fixture as HTTP

        with mock.patch.dict(os.environ, self.writer.environment()), \
             mock.patch("urllib.request.build_opener", return_value=HTTP.Transport()), \
             mock.patch.object(A, "inventory", return_value=manifest), \
             mock.patch.object(A, "run", return_value=execution), \
             mock.patch.object(A, "assert_stable"):
            candidate = C.Control(self.fixture.root, self.fixture.request, C.GitHub()).evaluate()

            # 1. Candidate result mismatch clears story_evidence.
            tampered = copy.deepcopy(candidate)
            tampered["story_evidence"]["packages_sha256"] = "f" * 64
            self.fixture.artifact(candidate=tampered)
            self.fixture.state_path.write_text(json.dumps(self.fixture.state))
            control = C.Control(self.fixture.root, self.fixture.request, C.GitHub())
            with self.assertRaises(C.Refusal) as caught:
                control.consume(7, 2)
            self.assertEqual("RESULT_MISMATCH", caught.exception.code)
            self.assertIsNone(control.story_evidence)
            self.assertIsNone(control.result("consume", [caught.exception.code])["story_evidence"])

            # Restore matching candidate for post-evaluate reconfirmation refusals.
            self.fixture.artifact(candidate=candidate)
            self.fixture.state_path.write_text(json.dumps(self.fixture.state))
            for name, method, refusal in (
                ("reconfirm_candidate", "reconfirm_candidate", C.Refusal("RESULT_MISMATCH", "artifact changed")),
                ("reconfirm_approvals", "reconfirm_approvals", C.Refusal("APPROVAL_INVALID", "approvals changed")),
                ("superseded_attempt", "current_attempt", C.Refusal("RUN_NOT_SUCCESSFUL", "attempt superseded")),
                ("post_proof_head", "current_head", C.Refusal("SOURCE_MISMATCH", "main advanced")),
            ):
                with self.subTest(failure=name):
                    control = C.Control(self.fixture.root, self.fixture.request, C.GitHub())
                    if method == "current_attempt":
                        real_attempt = control.current_attempt
                        calls = {"count": 0}

                        def fail_second_attempt(run_id, attempt):
                            calls["count"] += 1
                            if calls["count"] == 1:
                                return real_attempt(run_id, attempt)
                            raise refusal

                        patch = mock.patch.object(control, method, side_effect=fail_second_attempt)
                    elif method == "current_head":
                        real_head = control.current_head
                        calls = {"count": 0}

                        def fail_final_head():
                            calls["count"] += 1
                            if calls["count"] < 3:
                                return real_head()
                            raise refusal

                        patch = mock.patch.object(control, method, side_effect=fail_final_head)
                    else:
                        patch = mock.patch.object(control, method, side_effect=refusal)
                    with patch:
                        with self.assertRaises(C.Refusal) as caught:
                            control.consume(7, 2)
                    self.assertEqual(refusal.code, caught.exception.code)
                    self.assertIsNone(control.story_evidence)
                    self.assertIsNone(control.result("consume", [caught.exception.code])["story_evidence"])


if __name__ == "__main__":
    unittest.main()
