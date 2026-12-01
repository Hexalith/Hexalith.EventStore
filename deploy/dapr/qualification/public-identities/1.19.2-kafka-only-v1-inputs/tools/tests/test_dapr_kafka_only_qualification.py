"""Offline unit, mocked-producer, synthetic-packet, and resealed mutation suites for Story 3.21 Kafka-only Phase A (diagnosticVersion: 2)."""
import contextlib
import copy
import hashlib
import importlib.util
import io
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tarfile
import tempfile
import types
import unittest
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from dapr_broker_qualification import (
    AUTHORIZER_LOG_FILE_CAPTURE_ARGV,
    KAFKA_A1_PRESSURE_ERROR,
    SCENARIOS,
    digest,
    evaluate,
    kafka_min_isr_effective,
    kafka_min_isr_restored,
    reconcile_publications,
    validate_observations,
    validate_packet,
    validate_profile,
    write_json,
)
from dapr_platform_broker_configuration import (
    CONFIGURATION_PATH,
    KAFKA_STARTUP,
    PROVENANCE_PATH,
    parse_configuration,
    provenance,
)
from dapr_runtime_qualification import (
    CANDIDATE_PROFILE,
    CONFIG_1192,
    INTAKE_1192,
    KAFKA_ONLY_1192_ID,
    KAFKA_ONLY_1192_PROFILE,
    LEGACY_PROFILE,
    PLATFORM_1192_PROFILE,
    PLATFORM_PROFILE,
    control_binary_sha,
    image_reference,
)
import test_dapr_platform_broker_configuration as platform_tests

ROOT = Path(__file__).resolve().parents[2]
KAFKA_ONLY_CONFIG = {
    "schemaVersion": 1,
    "platformRevision": "b" * 40,
    "platformPath": "docs/implementation/story-4-17-kafka-phase-a.json",
    "kafka": {
        "consumeRetryIntervalMilliseconds": 200,
        "group.initial.rebalance.delay.ms": 100,
    },
}
A1_ERROR_BODY = json.dumps({
    "details": [{
        "@type": "type.googleapis.com/google.rpc.ErrorInfo",
        "domain": "dapr.io",
        "reason": "DAPR_PUBSUB_PUBLISH_MESSAGE",
        "metadata": {
            "topic": "qualification.backpressure",
            "error": KAFKA_A1_PRESSURE_ERROR,
        },
    }]
})
B1_DENY_ERROR_BODY = json.dumps({
    "details": [{
        "@type": "type.googleapis.com/google.rpc.ErrorInfo",
        "domain": "dapr.io",
        "reason": "DAPR_PUBSUB_PUBLISH_MESSAGE",
        "metadata": {
            "topic": "qualification.events",
            "error": "kafka server: The client is not authorized to access this topic",
        },
    }]
})
B1_ACL_LIST_OUTPUT = (
    "Current ACLs for resource `ResourcePattern(resourceType=TOPIC, name=qualification.events, patternType=LITERAL)`:\n"
    " \t(principal=User:CN=client, host=*, operation=ALL, permissionType=DENY)\n"
    " \t(principal=User:CN=rotated, host=*, operation=WRITE, permissionType=ALLOW)\n"
)
B1_AUDIT_BEFORE = "[2026-12-01 12:00:00,000] INFO Principal = User:CN=rotated is Allowed Operation = Write from host = 127.0.0.1 on resource = Topic:LITERAL:qualification.events for request = Produce with resourceRefCount = 1 (kafka.authorizer.logger)\n"
B1_AUDIT_DENY_LINE = "[2026-12-01 12:00:01,250] INFO Principal = User:CN=client is Denied Operation = Write from host = 127.0.0.1 on resource = Topic:LITERAL:qualification.events for request = Produce with resourceRefCount = 1 (kafka.authorizer.logger)\n"
DESCRIBE_EFFECTIVE_OUTPUT = (
    "All configs for topic qualification.backpressure are:\n"
    "  min.insync.replicas=2 sensitive=false synonyms={DYNAMIC_TOPIC_CONFIG:min.insync.replicas=2, DEFAULT_CONFIG:min.insync.replicas=1}\n"
)
DESCRIBE_RESTORED_OUTPUT = (
    "All configs for topic qualification.backpressure are:\n"
    "  min.insync.replicas=1 sensitive=false synonyms={DEFAULT_CONFIG:min.insync.replicas=1}\n"
)


def producer():
    spec = importlib.util.spec_from_file_location("kafka_only_broker_runner", ROOT / "tools/qualify-dapr-brokers.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def installer():
    spec = importlib.util.spec_from_file_location("kafka_only_installer", ROOT / "tools/install-dapr-qualification-tools.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class KafkaOnlyProfileAndCliTests(unittest.TestCase):
    def setUp(self):
        self.scratch = Path(self.enterContext(tempfile.TemporaryDirectory()))
        self.profile = ROOT / KAFKA_ONLY_1192_PROFILE
        self.config = self.scratch / "kafka-only-config.json"
        self.config.write_text(json.dumps(KAFKA_ONLY_CONFIG, indent=2) + "\n", encoding="utf-8")
        self.output = self.scratch / "packet"

    def cli(self, tool, *args):
        return subprocess.run(
            [sys.executable, "-B", str(ROOT / "tools" / tool), *map(str, args)],
            text=True, capture_output=True, check=False,
        )

    def testInstallerValidateOnlyAndOfflineDownloadVerification(self):
        result = self.cli("install-dapr-qualification-tools.py", "--profile", self.profile,
                          "--validate-only", "--destination", self.scratch / "install")
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        payload = json.loads(result.stdout)
        self.assertEqual(payload["profileSha256"], digest(self.profile))
        self.assertIn("/v1.19.2/", payload["archives"]["daprd"]["url"])
        self.assertIn("/v1.19.1/", payload["archives"]["dapr"]["url"])
        self.assertFalse((self.scratch / "install").exists())

        mod = installer()
        data, profile = mod.load_profile(self.profile, ROOT)
        runtime = profile["runtime"]
        archives = {}
        for binary in ("dapr", "daprd"):
            content = ("kafka-only fixture " + binary).encode()
            buf = io.BytesIO()
            with tarfile.open(fileobj=buf, mode="w:gz") as writer:
                member = tarfile.TarInfo(binary)
                member.size = len(content)
                writer.addfile(member, io.BytesIO(content))
            identity = runtime["archives"][binary]
            identity["sha256"] = hashlib.sha256(buf.getvalue()).hexdigest()
            archives[identity["url"]] = (buf.getvalue(), content)
        runtime["cliSha256"] = hashlib.sha256(archives[runtime["archives"]["dapr"]["url"]][1]).hexdigest()
        runtime["binarySha256"] = hashlib.sha256(archives[runtime["archives"]["daprd"]["url"]][1]).hexdigest()
        dest = self.scratch / "installed"
        argv = ["install-dapr-qualification-tools.py", "--profile", str(self.profile), "--destination", str(dest)]
        with mock.patch.object(sys, "argv", argv), \
                mock.patch.object(mod, "load_profile", return_value=(data, profile)), \
                mock.patch.object(mod.urllib.request, "urlopen", side_effect=lambda url, **kw: io.BytesIO(archives[url][0])) as fetched, \
                mock.patch.dict(os.environ, {"GITHUB_PATH": "", "GITHUB_ENV": ""}):
            self.assertEqual(mod.main(), 0)
        self.assertEqual([call.args[0] for call in fetched.call_args_list],
                         [runtime["archives"]["dapr"]["url"], runtime["archives"]["daprd"]["url"]])
        self.assertEqual((dest / "cli/dapr").read_bytes(), archives[runtime["archives"]["dapr"]["url"]][1])
        self.assertEqual((dest / "runtime/daprd").read_bytes(), archives[runtime["archives"]["daprd"]["url"]][1])

    def testProducerValidateOnlyAccepts12KafkaVectorsAndRejectsInvalidScope(self):
        for extra in ([], ["--brokers", "kafka"]):
            with self.subTest(extra=extra):
                plan = self.cli("qualify-dapr-brokers.py", "--profile", self.profile,
                                "--platform-config", self.config, "--validate-only", *extra)
                self.assertEqual(plan.returncode, 0, plan.stdout + plan.stderr)
                receipt = json.loads(plan.stdout)
                self.assertEqual(receipt["profile"], KAFKA_ONLY_1192_PROFILE)
                self.assertEqual(receipt["profileSha256"], digest(self.profile))
                self.assertEqual(receipt["brokers"], ["kafka"])
                self.assertEqual(receipt["diagnosticVersion"], 2)
                self.assertEqual(receipt["vectors"], 12)
                self.assertNotIn("captureAdmission", receipt)
                self.assertEqual(set(receipt["componentSha256"]), {"kafka"})
                self.assertEqual(set(receipt["configuration"]["settings"]), {"kafka"})

        rabbit_config = self.scratch / "with-rabbitmq.json"
        rabbit_config.write_text(json.dumps({
            **KAFKA_ONLY_CONFIG,
            "rabbitmq": {"reconnectWaitSeconds": 2},
        }), encoding="utf-8")
        altered_lock = self.scratch / "altered-lock.json"
        altered_lock.write_bytes(self.profile.read_bytes() + b"\n")
        for label, args, pattern in (
            ("missing platform-config", ["--profile", self.profile, "--validate-only"], "required together"),
            ("rabbitmq key in config", ["--profile", self.profile, "--platform-config", rabbit_config, "--validate-only"], "rabbitmq"),
            ("two-broker flag", ["--profile", self.profile, "--platform-config", self.config, "--brokers", "rabbitmq,kafka", "--validate-only"], "exact --brokers kafka"),
            ("rabbitmq-only flag", ["--profile", self.profile, "--platform-config", self.config, "--brokers", "rabbitmq", "--validate-only"], "exact --brokers kafka"),
            ("extra broker flag", ["--profile", self.profile, "--platform-config", self.config, "--brokers", "kafka,extra", "--validate-only"], "exact --brokers kafka"),
            ("altered lock bytes", ["--profile", altered_lock, "--platform-config", self.config, "--validate-only"], "exact versioned lock bytes differ"),
        ):
            with self.subTest(label=label):
                attempt = self.cli("qualify-dapr-brokers.py", *args)
                self.assertEqual(attempt.returncode, 1, attempt.stdout + attempt.stderr)
                self.assertIn(pattern, attempt.stdout)

    def testKafkaOnlyLockStructureAndHistoricalLocksRemainByteIdentical(self):
        profile = json.loads(self.profile.read_text())
        validate_profile(profile, ROOT)
        self.assertEqual(profile["profileId"], KAFKA_ONLY_1192_ID)
        self.assertEqual(profile["brokers"], ["kafka"])
        self.assertEqual(profile["diagnosticVersion"], 2)
        self.assertNotIn("captureAdmission", profile)
        self.assertEqual(set(profile["images"]), {"daprd", "operator", "injector", "sentry", "placement", "scheduler", "kafka"})
        self.assertNotIn(CONFIG_1192, profile["inputs"])
        self.assertFalse(any("rabbitmq" in key for key in profile["inputs"]))
        for name in ("daprd", "placement", "scheduler", "kafka", "openbao"):
            identity = profile["openbao"] if name == "openbao" else profile["images"][name]
            self.assertTrue(image_reference(profile, name).endswith("@" + identity["children"]["amd64"]["digest"]))

        expected_historical = {
            LEGACY_PROFILE: "326a24228313b4f76428f3091bfa449ba00c6a37fc4bdca55fb78409ab433238",
            CANDIDATE_PROFILE: "5bce69c02c7aee8e3ec37003186a7e602ef25adb2c2808137302b0f4a908ca58",
            PLATFORM_PROFILE: "f3ccd47b47e4a2cfc3754a75983299025655376f95a22cb14b528460a4f8b9ac",
            INTAKE_1192: "c6d02b1f73a733a5bae6c23789ea99138579b3c7c797ff80dc738a72c0ec8d21",
            PLATFORM_1192_PROFILE: "e44e0cc3e67ad6a769d64bd19d325728eb8cf2e695d8f8a503111c0c41579d00",
            CONFIG_1192: "b8601e3a6d4e8460d039573ca2f7e1728e52aa67e61fc0710d74cab5d072580b",
        }
        for path, expected_sha in expected_historical.items():
            with self.subTest(path=path):
                self.assertEqual(digest(ROOT / path), expected_sha)
        for lock in (LEGACY_PROFILE, CANDIDATE_PROFILE, PLATFORM_PROFILE, PLATFORM_1192_PROFILE):
            with self.subTest(lock=lock):
                validate_profile(json.loads((ROOT / lock).read_text()), ROOT)

    def testMinIsrHelpersAnchorEffectiveValueAndTopicHeader(self):
        self.assertTrue(kafka_min_isr_effective(DESCRIBE_EFFECTIVE_OUTPUT))
        self.assertTrue(kafka_min_isr_restored(DESCRIBE_RESTORED_OUTPUT))
        # Effective min.insync.replicas=3 with DEFAULT_CONFIG:min.insync.replicas=1 synonym must NOT pass as restored.
        tricky = (
            "All configs for topic qualification.backpressure are:\n"
            "  min.insync.replicas=3 sensitive=false synonyms={STATIC_BROKER_CONFIG:min.insync.replicas=3, DEFAULT_CONFIG:min.insync.replicas=1}\n"
        )
        self.assertFalse(kafka_min_isr_restored(tricky))
        wrong_topic = DESCRIBE_EFFECTIVE_OUTPUT.replace("qualification.backpressure", "qualification.events")
        self.assertFalse(kafka_min_isr_effective(wrong_topic))
        self.assertFalse(kafka_min_isr_restored(DESCRIBE_RESTORED_OUTPUT.replace("qualification.backpressure", "qualification.events")))


class KafkaOnlyMockedProducerTests(unittest.TestCase):
    def _new_run(self):
        scratch = Path(self.enterContext(tempfile.TemporaryDirectory()))
        config_path = scratch / "kafka-only.json"
        config_path.write_text(json.dumps(KAFKA_ONLY_CONFIG), encoding="utf-8")
        mod = producer()
        args = types.SimpleNamespace(
            profile=ROOT / KAFKA_ONLY_1192_PROFILE,
            platform_config=config_path,
            output=scratch / "packet",
            brokers="kafka",
        )
        run = mod.Run(args)
        self.addCleanup(shutil.rmtree, run.private_parent, True)
        run.broker = "kafka"
        run.broker_container = "c" * 64
        run.broker_port = 12345
        run.app_port = 23456
        run.app_url = "http://127.0.0.1:23456"
        run.bao_url = "https://127.0.0.1:8200"
        run.broker_secret = {"brokers": "127.0.0.1:12345"}
        run.broker_secret_version = 1
        run.consumer = mock.Mock()
        run.consumer_url = "http://127.0.0.1:40001"
        run.publisher = mock.Mock(pid=19999)
        run.publisher_url = "http://127.0.0.1:40002"
        (run.private / "client.crt").write_text("PUBLIC-CERT-GEN-1\n", encoding="utf-8")
        (run.private / "rotated.crt").write_text("PUBLIC-CERT-GEN-2\n", encoding="utf-8")
        (run.private / "rotated.key").write_text("-----BEGIN PRIVATE KEY-----\nSECRET-GEN-2\n-----END PRIVATE KEY-----\n", encoding="utf-8")
        run.redactions.append((run.private / "rotated.key").read_text())
        return mod, run

    def testRunInitProvenancePreparePullListStartBrokerAndMainBlockedLoop(self):
        mod, run = self._new_run()
        # Verify Run(args) wrote Kafka-only provenance.json with zero rabbitmq settings.
        prov = json.loads((run.output / PROVENANCE_PATH).read_text())
        self.assertEqual(set(prov["settings"]), {"kafka"})

        # Verify run.prepare() pulls only Kafka-only images (no rabbitmq).
        owner = types.SimpleNamespace(capture=mock.Mock(), endpoint="unix:///synthetic.sock", daemon_id="d1", socket_identity=(1, 2), worker_id="w1")
        run.args.exclusive_worker = None
        run.inventory = mock.Mock(return_value={})
        run.command = mock.Mock(return_value=(0, "1.19.2"))
        pulled = []
        run.docker = mock.Mock(side_effect=lambda *a, **kw: pulled.append(a) or (0, ""))
        run.certificates = mock.Mock()
        run.openbao = mock.Mock()
        run.process = mock.Mock()
        run.extract_control = mock.Mock(return_value="/synthetic/control")
        run.wait = mock.Mock()
        daprd = run.output.parent / "daprd"
        cli = run.output.parent / "dapr"
        with mock.patch.object(mod, "ExclusiveDocker", return_value=owner), \
                mock.patch.object(mod.shutil, "which", return_value=str(cli)), \
                mock.patch.dict(os.environ, {"QUALIFICATION_DAPRD": str(daprd)}), \
                mock.patch.object(mod, "digest", side_effect=lambda path: run.profile["runtime"]["binarySha256" if Path(path) == daprd else "cliSha256"]):
            run.prepare()
        pull_refs = [args[1] for args in pulled if args[0] == "pull"]
        self.assertEqual(pull_refs, [image_reference(run.profile, name) for name in ("placement", "scheduler", "kafka", "openbao")])
        self.assertFalse(any("rabbitmq" in ref for ref in pull_refs))

        # Verify start_broker("kafka") captures broker_secret_version from OpenBao response.
        _, run2 = self._new_run()
        for name in ("ca.crt", "client.crt", "client.key", "server.crt", "server.key", "admin.crt", "admin.key"):
            (run2.private / name).write_text("pem-" + name, encoding="utf-8")
        run2.container = mock.Mock(return_value="c" * 64)
        run2.broker_ready = mock.Mock()
        run2.kafka_topics = mock.Mock()
        run2.refresh_forwarder = mock.Mock(return_value=run2.private / "target")
        run2.process = mock.Mock(return_value=mock.Mock(poll=lambda: None))
        run2.wait = mock.Mock()
        run2.bao = mock.Mock(return_value={"data": {"version": 7}})
        run2.docker = mock.Mock(return_value=(0, json.dumps([{"Id": "c" * 64, "Image": "sha256:" + "d" * 64, "Config": {"Image": "img"}}])))
        run2.start_broker("kafka")
        self.assertEqual(run2.broker_secret_version, 7)

        # Verify main() 12-vector Kafka-only blocked-vector loop when prepare() fails.
        scratch = Path(self.enterContext(tempfile.TemporaryDirectory()))
        cfg = scratch / "cfg.json"
        cfg.write_text(json.dumps(KAFKA_ONLY_CONFIG), encoding="utf-8")
        out = scratch / "blocked-packet"
        argv = ["qualify-dapr-brokers.py", "--profile", str(ROOT / KAFKA_ONLY_1192_PROFILE),
                "--platform-config", str(cfg), "--brokers", "kafka", "--output", str(out)]
        def blocked_prepare(self_run):
            self_run.receipts.append({
                "argv": ["docker", "context", "inspect"],
                "startedUtc": "2026-12-01T12:00:00+00:00",
                "endedUtc": "2026-12-01T12:00:00+00:00",
                "exitCode": 1,
                "output": "offline-blocked",
            })
            raise RuntimeError("offline-blocked")

        with mock.patch.object(sys, "argv", argv), \
                mock.patch.object(mod.Run, "prepare", blocked_prepare), \
                mock.patch("signal.signal"), \
                contextlib.redirect_stdout(io.StringIO()):
            code = mod.main()
        self.assertEqual(code, 1)
        pkt = json.loads((out / "packet.json").read_text())
        self.assertEqual(list(pkt["brokers"]), ["kafka"])
        self.assertEqual(len(pkt["brokers"]["kafka"]), 12)
        result = validate_packet(out, allow_failures=True, platform_config=cfg)
        self.assertEqual(result["integrity"], "PASS")
        self.assertEqual(result["technicalQualification"], "FAIL")
        self.assertEqual(len(result["failedScenarios"]), 12)

    def testActualProducerMissingBindingsEmitsDiagnosticVersion2(self):
        _, run = self._new_run()
        ledger = []

        def fake_docker(*argv, check=True, **kwargs):
            output = "qualification.events\nqualification.backpressure\n"
            run.receipts.append({"argv": ["docker", *map(str, argv)], "startedUtc": "2026-12-01T12:00:00+00:00",
                                 "endedUtc": "2026-12-01T12:00:01+00:00", "exitCode": 0, "output": output})
            return 0, output

        def fake_request(url, data=None, *, token=None, timeout=3, context=None, method=None):
            if url.endswith("/readback"):
                body = {"kind": "persisted-application-http-readback", "stateComponent": "qualification-state",
                        "stateReadback": {"status": 200, "value": [r for r in ledger if r["kind"] == "effect"], "etag": "e1"},
                        "ledger": list(ledger)}
                run.receipts.append({"argv": ["HTTP", "GET", url], "startedUtc": "2026-12-01T12:00:02+00:00",
                                     "endedUtc": "2026-12-01T12:00:02+00:00", "elapsedSeconds": 0.01, "exitCode": 0,
                                     "httpStatus": 200, "output": json.dumps(body)})
                return 200, body
            status = 500 if "missing-binding" in url else 204
            run.receipts.append({"argv": ["HTTP", "POST", url], "startedUtc": "2026-12-01T12:00:01+00:00",
                                 "endedUtc": "2026-12-01T12:00:01+00:00", "elapsedSeconds": 0.05,
                                 "exitCode": 0 if status == 204 else 1, "httpStatus": status, "output": "", "input": data})
            if status == 204:
                eid = data["id"]
                ledger.append({"id": eid, "messageId": eid, "kind": "receipt", "route": "/events", "receivedUtc": "2026-12-01T12:00:01+00:00"})
                ledger.append({"id": eid, "messageId": eid, "kind": "effect", "route": "/events", "persistedUtc": "2026-12-01T12:00:01+00:00"})
            return status, {}

        run.docker = fake_docker
        run.request = fake_request
        obs = run.scenario("missing-bindings")
        obs.update(broker="kafka", scenario="missing-bindings")
        readback = run.readback()
        diagnostic = run.diagnostics()
        self.assertEqual(obs["diagnosticVersion"], 2)
        self.assertTrue(evaluate("missing-bindings", obs))
        validate_observations("missing-bindings", obs, readback, diagnostic, run.receipts,
                              require_diagnostics=True, expected_version=2, directory=run.output)

    def testActualProducerA1PressureSequenceAndDescribeCleanupSafety(self):
        _, run = self._new_run()
        ledger = []
        fault_active = {"min_isr": False}
        paused = {"on": False}
        clock = {"t": 0.0}
        offset = {"latest": 0}

        def next_window(elapsed):
            start = f"2026-12-01T12:00:{clock['t']:06.3f}+00:00"
            clock["t"] += elapsed
            end = f"2026-12-01T12:00:{clock['t']:06.3f}+00:00"
            return start, end

        def fake_docker(*argv, check=True, **kwargs):
            s, e = next_window(0.01)
            output = ""
            if argv[0] == "pause":
                paused["on"] = True
            elif argv[0] == "unpause":
                paused["on"] = False
            elif argv[0] == "exec":
                joined = " ".join(str(x) for x in argv)
                if "--add-config min.insync.replicas=2" in joined:
                    fault_active["min_isr"] = True
                elif "--delete-config min.insync.replicas" in joined:
                    fault_active["min_isr"] = False
                elif "--describe" in joined and "--entity-type topics" in joined:
                    output = DESCRIBE_EFFECTIVE_OUTPUT if fault_active["min_isr"] else DESCRIBE_RESTORED_OUTPUT
                elif "kafka-get-offsets.sh" in joined:
                    output = "qualification.backpressure:0:" + ("0" if "--time earliest" in joined else str(offset["latest"]))
                elif "kafka-consumer-groups.sh" in joined:
                    output = ""
            run.receipts.append({"argv": ["docker", *map(str, argv)], "startedUtc": s, "endedUtc": e, "exitCode": 0, "output": output})
            return 0, output

        def fake_request(url, data=None, *, token=None, timeout=3, context=None, method=None):
            if url.endswith("/readback"):
                body = {
                    "kind": "persisted-application-http-readback",
                    "stateComponent": "qualification-state",
                    "stateReadback": {"status": 200, "value": [r for r in ledger if r["kind"] == "effect"], "etag": "e1"},
                    "ledger": list(ledger),
                }
                s, e = next_window(0.01)
                run.receipts.append({"argv": ["HTTP", "GET", url], "startedUtc": s, "endedUtc": e, "elapsedSeconds": 0.01, "exitCode": 0, "httpStatus": 200, "output": json.dumps(body)})
                return 200, body
            if paused["on"]:
                elapsed = 0.5
                s, e = next_window(elapsed)
                run.receipts.append({"argv": ["HTTP", "POST", url], "startedUtc": s, "endedUtc": e, "elapsedSeconds": elapsed, "exitCode": 1, "httpStatus": 599, "output": "timed out", "input": data})
                return 599, {"body": "timed out"}
            if fault_active["min_isr"]:
                elapsed = 0.2
                s, e = next_window(elapsed)
                run.receipts.append({"argv": ["HTTP", "POST", url], "startedUtc": s, "endedUtc": e, "elapsedSeconds": elapsed, "exitCode": 1, "httpStatus": 500, "output": A1_ERROR_BODY, "input": data})
                return 500, json.loads(A1_ERROR_BODY)
            elapsed = 0.05
            s, e = next_window(elapsed)
            run.receipts.append({"argv": ["HTTP", "POST", url], "startedUtc": s, "endedUtc": e, "elapsedSeconds": elapsed, "exitCode": 0, "httpStatus": 204, "output": "", "input": data})
            offset["latest"] += 1
            event_id = data["id"]
            ledger.append({"id": event_id, "messageId": event_id, "kind": "receipt", "route": "/backpressure", "receivedUtc": e})
            ledger.append({"id": event_id, "messageId": event_id, "kind": "effect", "route": "/backpressure", "persistedUtc": e})
            return 204, {}

        run.docker = fake_docker
        run.request = fake_request
        run.stop = mock.Mock()
        run.sidecar = mock.Mock(return_value=(mock.Mock(), "http://127.0.0.1:40003"))
        with mock.patch("time.monotonic", side_effect=[10.0, 10.5, 11.0, 11.1]):
            observation = run.scenario("cancellation-backpressure")
        observation.update(broker="kafka", scenario="cancellation-backpressure")
        readback = run.readback()
        run.reconcile("cancellation-backpressure", observation, readback)
        diagnostic = run.diagnostics()

        self.assertEqual(observation["diagnosticVersion"], 2)
        self.assertEqual(observation["acknowledgedBeforeCount"], 2)
        self.assertEqual(observation["acknowledgedAfterCount"], 2)
        self.assertEqual(observation["acknowledgedCount"], 4)
        self.assertEqual(observation["acknowledgedLoss"], 0)
        self.assertEqual(observation["rejectedPersistedEffects"], 0)
        self.assertEqual(len(observation["rejectedConfirmReceipts"]), 3)
        self.assertTrue(evaluate("cancellation-backpressure", observation))
        validate_observations("cancellation-backpressure", observation, readback, diagnostic, run.receipts,
                              require_diagnostics=True, expected_version=2, directory=run.output)

        # Verify --describe failure after --add-config still triggers --delete-config cleanup.
        _, run_err = self._new_run()
        calls = []

        def failing_kafka(script, *args, check=True):
            calls.append((script, *args))
            if "--describe" in args and len([c for c in calls if "--describe" in c]) == 1:
                raise RuntimeError("describe failed")
            run_err.receipts.append({"argv": ["docker", "exec", "c" * 64, "/opt/kafka/bin/" + script, *args], "startedUtc": "2026-12-01T12:00:00+00:00", "endedUtc": "2026-12-01T12:00:00+00:00", "exitCode": 0, "output": ""})
            return 0, ""

        run_err.stop = mock.Mock()
        run_err.publish = mock.Mock(return_value=("id", 204))
        run_err.pressure_state = mock.Mock(return_value=[0, 1, 2])
        run_err.kafka = failing_kafka
        with self.assertRaisesRegex(RuntimeError, "describe failed"):
            run_err.kafka_pressure_v2()
        self.assertTrue(any("--delete-config" in c and "min.insync.replicas" in c for c in calls))

    def testActualProducerB1LeanRotationPassesForBothAuditLogSourcesAndGuardsFailures(self):
        for audit_source in ("authorizer-log-file", "container-stdout"):
            with self.subTest(audit_source=audit_source):
                _, run = self._new_run()
                ledger = []
                stale_called = {"done": False}
                post_audit_attempts = {"n": 0}
                clock = {"t": 0.0}
                old_proc = mock.Mock(pid=21001)
                old_proc.poll.return_value = None
                new_proc = mock.Mock(pid=21002)
                new_proc.poll.return_value = None
                consumer_proc = mock.Mock(pid=21003)
                sidecars = iter([
                    (old_proc, "http://127.0.0.1:41001"),
                    (consumer_proc, "http://127.0.0.1:41003"),
                    (new_proc, "http://127.0.0.1:41002"),
                ])

                def next_window(elapsed):
                    start = f"2026-12-01T12:00:{clock['t']:06.3f}+00:00"
                    clock["t"] += elapsed
                    end = f"2026-12-01T12:00:{clock['t']:06.3f}+00:00"
                    return start, end

                def fake_sidecar(role, app_port, mutation=None, ready=True):
                    proc, endpoint = next(sidecars)
                    port_str = endpoint.rsplit(":", 1)[1]
                    s, e = next_window(0.01)
                    run.receipts.append({
                        "argv": ["/synthetic/daprd", "--app-id", role, "--dapr-http-port", port_str],
                        "startedUtc": s, "endedUtc": e, "exitCode": 0, "output": "",
                    })
                    return proc, endpoint

                def fake_docker(*argv, check=True, **kwargs):
                    s, e = next_window(0.01)
                    code, output = 0, ""
                    if list(argv) == ["exec", run.broker_container, *AUTHORIZER_LOG_FILE_CAPTURE_ARGV]:
                        if audit_source == "authorizer-log-file":
                            if stale_called["done"]:
                                post_audit_attempts["n"] += 1
                                # Emit DENY on second poll to exercise Log4j2 settle retry.
                                output = B1_AUDIT_BEFORE + (B1_AUDIT_DENY_LINE if post_audit_attempts["n"] >= 2 else "")
                            else:
                                output = B1_AUDIT_BEFORE
                        else:
                            code = 44
                    elif argv[0] == "logs":
                        self.assertEqual(argv, ("logs", run.broker_container))
                        output = B1_AUDIT_BEFORE + (B1_AUDIT_DENY_LINE if stale_called["done"] else "")
                    elif argv[0] == "exec" and "--list" in argv and "kafka-acls.sh" in " ".join(str(x) for x in argv):
                        output = B1_ACL_LIST_OUTPUT
                    run.receipts.append({"argv": ["docker", *map(str, argv)], "startedUtc": s, "endedUtc": e, "exitCode": code, "output": output})
                    return code, output

                def fake_request(url, data=None, *, token=None, timeout=3, context=None, method=None):
                    if url.endswith("/readback"):
                        body = {
                            "kind": "persisted-application-http-readback",
                            "stateComponent": "qualification-state",
                            "stateReadback": {"status": 200, "value": [r for r in ledger if r["kind"] == "effect"], "etag": "e1"},
                            "ledger": list(ledger),
                        }
                        s, e = next_window(0.01)
                        run.receipts.append({"argv": ["HTTP", "GET", url], "startedUtc": s, "endedUtc": e, "elapsedSeconds": 0.01, "exitCode": 0, "httpStatus": 200, "output": json.dumps(body)})
                        return 200, body
                    if ":41001/" in url and any(r.get("argv", [])[:2] == ["PROCESS", "liveness"] and r["argv"][3] == "pre-stale" for r in run.receipts):
                        stale_called["done"] = True
                        elapsed = 0.25
                        s, e = next_window(elapsed)
                        run.receipts.append({"argv": ["HTTP", "POST", url], "startedUtc": s, "endedUtc": e, "elapsedSeconds": elapsed, "exitCode": 1, "httpStatus": 500, "output": B1_DENY_ERROR_BODY, "input": data})
                        return 500, json.loads(B1_DENY_ERROR_BODY)
                    elapsed = 0.15
                    s, e = next_window(elapsed)
                    run.receipts.append({"argv": ["HTTP", "POST", url], "startedUtc": s, "endedUtc": e, "elapsedSeconds": elapsed, "exitCode": 0, "httpStatus": 204, "output": "", "input": data})
                    event_id = data["id"]
                    ledger.append({"id": event_id, "messageId": event_id, "kind": "receipt", "route": "/events", "receivedUtc": e})
                    ledger.append({"id": event_id, "messageId": event_id, "kind": "effect", "route": "/events", "persistedUtc": e})
                    return 204, {}

                def fake_bao(path, data=None, token=None, method=None):
                    s, e = next_window(0.01)
                    run.receipts.append({
                        "argv": ["HTTP", "POST", run.bao_url + "/v1/" + path],
                        "startedUtc": s, "endedUtc": e, "elapsedSeconds": 0.01, "exitCode": 0,
                        "httpStatus": 200, "output": "<secret-administration-response-omitted>",
                    })
                    return {"data": {"version": 2}}

                run.sidecar = fake_sidecar
                run.docker = fake_docker
                run.request = fake_request
                run.bao = fake_bao
                run.stop = mock.Mock()
                tick = {"now": 0.0}

                def fake_monotonic():
                    tick["now"] += 0.2
                    return tick["now"]

                with mock.patch("time.sleep"), mock.patch("time.monotonic", side_effect=fake_monotonic):
                    observation = run.scenario("secret-rotation")
                observation.update(broker="kafka", scenario="secret-rotation")
                readback = run.readback()
                run.reconcile("secret-rotation", observation, readback)
                diagnostic = run.diagnostics()

                self.assertEqual(observation["diagnosticVersion"], 2)
                self.assertEqual(observation["denialObservation"]["auditLog"]["source"], audit_source)
                self.assertFalse(observation["denialObservation"]["auditLog"]["truncated"])
                self.assertTrue(observation["brokerAuditDenyMatched"])
                self.assertTrue(observation["oldGenerationDenied"])
                self.assertNotIn("SECRET-GEN-2", json.dumps(observation))
                self.assertNotIn("BEGIN PRIVATE KEY", json.dumps(run.receipts))
                self.assertTrue(evaluate("secret-rotation", observation))
                validate_observations("secret-rotation", observation, readback, diagnostic, run.receipts,
                                      require_diagnostics=True, expected_version=2, directory=run.output)

        # Verify capture_kafka_authorizer_log never falls back when source_hint == "authorizer-log-file".
        _, run_err = self._new_run()
        docker_calls = []

        def fail_exec(*argv, check=True, **kwargs):
            docker_calls.append(argv)
            run_err.receipts.append({"argv": ["docker", *map(str, argv)], "startedUtc": "2026-12-01T12:00:00+00:00", "endedUtc": "2026-12-01T12:00:00+00:00", "exitCode": 1, "output": ""})
            return 1, ""

        run_err.docker = fail_exec
        with self.assertRaisesRegex(RuntimeError, "authorizer log file capture failed"):
            run_err.capture_kafka_authorizer_log(source_hint="authorizer-log-file")
        self.assertFalse(any(call[0] == "logs" for call in docker_calls))

    def testFinishUsesUntruncatedLogsForV2Profile(self):
        _, run = self._new_run()
        cidfile = run.private / "kafka.cid"
        cidfile.write_text("c" * 64, encoding="utf-8")
        run.containers = [cidfile]
        run.context = "unix:///synthetic.sock"
        calls = []

        def fake_docker(*argv, check=True, **kwargs):
            calls.append(argv)
            if argv[0] == "inspect":
                return 0, json.dumps([{"Id": "c" * 64, "Config": {"Labels": {"hexalith.qualification": run.run_id}}}])
            return 0, ""

        run.docker = fake_docker
        run.inventory = mock.Mock(return_value={})
        with mock.patch("signal.signal"):
            run.finish()
        log_calls = [call for call in calls if call[0] == "logs"]
        self.assertEqual(log_calls, [("logs", "c" * 64)])


class KafkaOnlySyntheticPacketAndMutationTests(unittest.TestCase):
    def setUp(self):
        self.prepare_kafka_only_packet()

    def prepare_kafka_only_packet(self, *, audit_source="authorizer-log-file"):
        scratch = Path(self.enterContext(tempfile.TemporaryDirectory()))
        self.directory = scratch / "packet"
        self.directory.mkdir()
        self.source = scratch / "kafka-only-config.json"
        data = (json.dumps(KAFKA_ONLY_CONFIG, indent=2) + "\n").encode("utf-8")
        self.source.write_bytes(data)
        config = parse_configuration(data, allowed_brokers=("kafka",))
        profile = json.loads((ROOT / KAFKA_ONLY_1192_PROFILE).read_text())
        self.profile = profile

        for name in set(profile["inputs"]) | {KAFKA_ONLY_1192_PROFILE}:
            dest = self.directory / "inputs" / name
            dest.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(ROOT / name, dest)
        for name in profile["inputs"]:
            if name.startswith("tools/") and name.endswith(".py"):
                dest = self.directory / "execution-tools" / name.removeprefix("tools/")
                dest.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(ROOT / name, dest)
        (self.directory / CONFIGURATION_PATH).parent.mkdir(parents=True, exist_ok=True)
        (self.directory / CONFIGURATION_PATH).write_bytes(data)
        write_json(self.directory / PROVENANCE_PATH, provenance(data, config, allowed_brokers=("kafka",)))

        custody = {"exclusive": True, "endpoint": "unix:///synthetic.sock", "daemonId": "daemon-1", "socketIdentity": [1, 2], "workerId": "worker-1"}
        self.commands = []
        clock = {"sec": 0.0}

        def ts(delta=0.01):
            s = f"2026-12-01T12:00:{clock['sec']:06.3f}+00:00"
            clock["sec"] += delta
            e = f"2026-12-01T12:00:{clock['sec']:06.3f}+00:00"
            return s, e

        def add_cmd(argv, *, exit_code=0, output="", delta=0.01, **extra):
            s, e = ts(delta)
            row = {"argv": argv, "startedUtc": s, "endedUtc": e, "exitCode": exit_code, "output": output, **extra}
            self.commands.append(row)
            return len(self.commands) - 1

        def add_daemon_info():
            return add_cmd(["docker", "--host", custody["endpoint"], "info", "--format", "{{.ID}}"],
                           output=custody["daemonId"], socketIdentity=custody["socketIdentity"])

        info_idx = add_daemon_info()
        admission_idx = add_cmd(["WORKER", "exclusive-allocation"], output=json.dumps(custody, sort_keys=True),
                                daemonObservation=info_idx, leaseLocked=True)

        def add_docker(*args, output="", exit_code=0):
            d_obs = add_daemon_info()
            argv = ["docker", *map(str, args)]
            return add_cmd(argv, exit_code=exit_code, output=output, dockerCustody=custody,
                           executedArgv=["docker", "--host", custody["endpoint"], *map(str, args)],
                           daemonObservation=d_obs, workerAdmission=admission_idx)

        def add_inventory(phase):
            obs = {}
            for kind, listing in (("container", ["ps", "-aq", "--no-trunc"]),
                                  ("network", ["network", "ls", "-q", "--no-trunc"]),
                                  ("volume", ["volume", "ls", "-q"])):
                obs[kind] = {"listingReceipt": add_docker(*listing, output=""), "inspectionReceipt": None}
            return add_cmd(["WORKSPACE", "inventory", phase], output="{}", resourceObservations=obs)

        before_inv = add_inventory("before")
        daprd = "/synthetic/measured/daprd"
        daprd_hash_idx = add_cmd(["SHA256", daprd], output=profile["runtime"]["binarySha256"])

        control_plane = {}
        control_ports = {"placement": "50005", "scheduler": "50006"}
        for name in ("placement", "scheduler"):
            img = image_reference(profile, name)
            cid = ("a" if name == "placement" else "b") * 64
            c_idx = add_docker("create", "--name", "story-" + name, img, "./" + name, output=cid)
            bin_path = "/synthetic/" + name
            cp_idx = add_docker("cp", cid + ":/" + name, bin_path)
            sha = control_binary_sha(profile, name)
            h_idx = add_cmd(["SHA256", bin_path], output=sha)
            l_idx = add_cmd([bin_path, "--port", control_ports[name]], processId=10000 + int(control_ports[name]), event="native-launch")
            control_plane[name] = {
                "image": img, "binarySha256": sha, "creationReceipt": c_idx,
                "extractionReceipt": cp_idx, "hashReceipt": h_idx, "launchReceipt": l_idx,
            }

        run = producer().Run.__new__(producer().Run)
        run.output = self.directory
        run.retained_inputs = self.directory / "inputs"
        run.receipts = self.commands
        run.private = Path(self.enterContext(tempfile.TemporaryDirectory(prefix="kafka-only-render-")))
        run.platform_configuration = config
        run.rendered_inputs = []
        run.bao_url = "https://127.0.0.1:8200"
        run.broker_port = 12345
        run.broker = "kafka"
        run.profile = profile
        for name in ("server.key", "server.crt", "ca.crt", "admin.key", "admin.crt"):
            (run.private / name).write_text("disposable-pem", encoding="utf-8")
        run.kafka_config()

        kafka_cid = "c" * 64
        kafka_img = image_reference(profile, "kafka")
        add_docker("run", "-d", "--cidfile", str(run.private / "kafka.cid"), "--name", "story-3-21-kafka",
                   "--label", "hexalith.qualification=story-3-21", "-p", "127.0.0.1::12345",
                   "-v", str(run.private) + ":/work:ro", "-v", str(run.private / "kafka") + ":/var/lib/kafka/data",
                   kafka_img, "/bin/bash", "-ec", KAFKA_STARTUP, output=kafka_cid)
        add_docker("inspect", kafka_cid, output=json.dumps([{"Id": kafka_cid, "Image": "sha256:" + "d" * 64, "Config": {"Image": kafka_img}}]))
        write_json(self.directory / "kafka/image-identity.json", {
            "containerId": kafka_cid, "imageId": "sha256:" + "d" * 64,
            "requestedImage": kafka_img, "kind": "disposable-broker-container",
        })

        def add_sidecar(role, http_port, mutation=None, exit_code=0, output=""):
            res_path = run.components(role, mutation)
            add_cmd([
                daprd, "--app-id", role, "--dapr-http-port", str(http_port),
                "--resources-path", str(res_path), "--config", str(res_path / "config.yaml"),
                "--placement-host-address", "127.0.0.1:50005", "--scheduler-host-address", "127.0.0.1:50006",
            ], exit_code=exit_code, output=output)
            return str(res_path)

        add_sidecar("qualification-consumer", 41000, output="not allowed qualification.quarantine-denied")
        add_sidecar("qualification-publisher", 41001)
        add_sidecar("qualification-publisher", 41002)
        tls_neg_dir = add_sidecar("qualification-publisher", 41003, mutation="tls-negative", exit_code=1, output="certificate rejected")
        sec_neg_dir = add_sidecar("qualification-publisher", 41004, mutation="missing-secret", exit_code=1, output="failed to get secret")

        for role in ("qualification-publisher", "qualification-consumer", "qualification-forbidden"):
            metadata = {"id": role, "runtimeVersion": "1.19.2", "components": [{"name": "pubsub", "type": "pubsub.kafka", "version": "v1"}]}
            write_json(self.directory / "kafka/metadata" / (role + ".json"), metadata)
            add_cmd(["HTTP", "GET", "http://127.0.0.1:41001/v1.0/metadata"], httpStatus=200, output=json.dumps(metadata))

        def kexec(*args, output="", exit_code=0):
            return add_docker("exec", kafka_cid, *args, output=output, exit_code=exit_code)

        def pub(msg_id, status=204, *, port_num=41001, topic="events", output="", elapsed=0.05):
            return add_cmd(
                ["HTTP", "POST", f"http://127.0.0.1:{port_num}/v1.0/publish/pubsub/qualification.{topic}?metadata.rawPayload=false"],
                httpStatus=status, output=output, elapsedSeconds=elapsed, delta=elapsed, input={"id": msg_id},
            )

        def kstate(latest_offset):
            return [
                kexec("/opt/kafka/bin/kafka-get-offsets.sh", "--topic", "qualification.backpressure", "--time", "earliest", output="qualification.backpressure:0:0"),
                kexec("/opt/kafka/bin/kafka-get-offsets.sh", "--topic", "qualification.backpressure", "--time", "latest", output=f"qualification.backpressure:0:{latest_offset}"),
                kexec("/opt/kafka/bin/kafka-consumer-groups.sh", "--describe", "--group", "qualification-consumer", output=""),
            ]

        self.packet = {"schemaVersion": 3, "profile": KAFKA_ONLY_1192_PROFILE, "productionEligible": False, "selectedBroker": None, "brokers": {"kafka": {}}}

        def record_scenario(scenario, observation, ledger):
            body = {
                "kind": "persisted-application-http-readback",
                "stateComponent": "qualification-state",
                "stateReadback": {"status": 200, "value": [r for r in ledger if r["kind"] == "effect"], "etag": "e1"},
                "ledger": ledger,
            }
            rb_idx = add_cmd(["HTTP", "GET", "http://127.0.0.1:23456/readback"], httpStatus=200, output=json.dumps(body))
            readback = {**body, "commandReceipt": rb_idx}
            diag_idx = kexec("/opt/kafka/bin/kafka-consumer-groups.sh", "--describe", "--all-groups", output="ok")
            diagnostic = {"kind": "broker-administration-diagnostic", "exitCode": 0, "output": "ok", "commandReceipt": diag_idx}
            observation.update(broker="kafka", scenario=scenario)
            rel = f"kafka/{scenario}/"
            write_json(self.directory / rel / "observation.json", observation)
            write_json(self.directory / rel / "application-readback.json", readback)
            write_json(self.directory / rel / "broker-diagnostics.json", diagnostic)
            self.packet["brokers"]["kafka"][scenario] = {
                "result": "PASS",
                "observation": rel + "observation.json",
                "applicationReadback": rel + "application-readback.json",
                "brokerDiagnostics": rel + "broker-diagnostics.json",
            }

        for scenario in SCENARIOS:
            eid = "kafka-" + scenario
            if scenario == "secret-rotation":
                pre_id, new_id, stale_id = "rot-pre", "rot-new", "rot-stale"
                l_pre = add_cmd(["PROCESS", "liveness", "old-publisher", "pre-rotation"],
                                output=json.dumps({"alive": True, "httpPort": 41001, "pid": 31001}, sort_keys=True))
                pre_idx = pub(pre_id, 204, port_num=41001, elapsed=0.2)
                add_cmd(["HTTP", "POST", "https://127.0.0.1:8200/v1/secret/data/dapr/qualification-kafka"],
                        httpStatus=200, output="<secret-administration-response-omitted>")
                kv_idx = add_cmd(["OPENBAO", "kv-version", "qualification-kafka", "rotated"],
                                 output=json.dumps({"newVersion": 2, "oldVersion": 1}, sort_keys=True))
                new_idx = pub(new_id, 204, port_num=41002, elapsed=0.1)
                rev_idx = kexec("/opt/kafka/bin/kafka-acls.sh", "--add", "--deny-principal", "User:CN=client", "--operation", "All", "--topic", "qualification.events")
                acl_idx = kexec("/opt/kafka/bin/kafka-acls.sh", "--list", "--topic", "qualification.events", output=B1_ACL_LIST_OUTPUT)
                if audit_source == "authorizer-log-file":
                    b_audit = kexec(*AUTHORIZER_LOG_FILE_CAPTURE_ARGV, output=B1_AUDIT_BEFORE)
                else:
                    b_audit = add_docker("logs", kafka_cid, output=B1_AUDIT_BEFORE)
                l_pre_stale = add_cmd(["PROCESS", "liveness", "old-publisher", "pre-stale"],
                                      output=json.dumps({"alive": True, "httpPort": 41001, "pid": 31001}, sort_keys=True))
                stale_idx = pub(stale_id, 500, port_num=41001, output=B1_DENY_ERROR_BODY, elapsed=0.3)
                l_post_stale = add_cmd(["PROCESS", "liveness", "old-publisher", "post-stale"],
                                       output=json.dumps({"alive": True, "httpPort": 41001, "pid": 31001}, sort_keys=True))
                if audit_source == "authorizer-log-file":
                    a_audit = kexec(*AUTHORIZER_LOG_FILE_CAPTURE_ARGV, output=B1_AUDIT_BEFORE + B1_AUDIT_DENY_LINE)
                else:
                    a_audit = add_docker("logs", kafka_cid, output=B1_AUDIT_BEFORE + B1_AUDIT_DENY_LINE)
                audit_path = "kafka/secret-rotation/authorizer-audit-delta.log"
                (self.directory / audit_path).parent.mkdir(parents=True, exist_ok=True)
                (self.directory / audit_path).write_text(B1_AUDIT_DENY_LINE, encoding="utf-8")
                ledger = [
                    {"id": pre_id, "messageId": pre_id, "kind": "receipt", "route": "/events", "receivedUtc": "2026-12-01T12:00:05+00:00"},
                    {"id": pre_id, "messageId": pre_id, "kind": "effect", "route": "/events", "persistedUtc": "2026-12-01T12:00:05+00:00"},
                    {"id": new_id, "messageId": new_id, "kind": "receipt", "route": "/events", "receivedUtc": "2026-12-01T12:00:06+00:00"},
                    {"id": new_id, "messageId": new_id, "kind": "effect", "route": "/events", "persistedUtc": "2026-12-01T12:00:06+00:00"},
                ]
                pubs = [{"id": pre_id, "status": 204}, {"id": new_id, "status": 204}, {"id": stale_id, "status": 500}]
                obs = {
                    "diagnosticVersion": 2,
                    "messageId": new_id,
                    "preRotationMessageId": pre_id,
                    "preRotationPublishStatus": 204,
                    "preRotationElapsedSeconds": 0.2,
                    "preRotationEffects": 1,
                    "preRotationReceiptCount": 1,
                    "newPublishStatus": 204,
                    "newGenerationEffects": 1,
                    "staleMessageId": stale_id,
                    "stalePublishStatus": 500,
                    "staleReceiptCount": 0,
                    "staleEffects": 0,
                    "oldGenerationDenied": True,
                    "brokerAuditDenyMatched": True,
                    "controlledRestart": True,
                    "rotationIsolation": {
                        "oldPublisherPid": 31001,
                        "newPublisherPid": 31002,
                        "oldPublisherHttpPort": 41001,
                        "newPublisherHttpPort": 41002,
                        "oldCertSha256": "1" * 64,
                        "newCertSha256": "2" * 64,
                        "oldKvVersion": 1,
                        "newKvVersion": 2,
                        "kvVersionReceipt": kv_idx,
                        "livenessReceipts": {"preRotation": l_pre, "preStale": l_pre_stale, "postStale": l_post_stale},
                        "oldPublisherAlivePreRotation": True,
                        "oldPublisherAlivePreStale": True,
                        "oldPublisherAlivePostStale": True,
                        "coldCertRevocationClaimed": False,
                        "wireCloudEventCorrelationClaimed": False,
                    },
                    "denialObservation": {
                        "preRotationPublicationReceipt": pre_idx,
                        "newPublicationReceipt": new_idx,
                        "publicationReceipt": stale_idx,
                        "revocationReceipts": [rev_idx],
                        "stateReceipt": acl_idx,
                        "auditLog": {
                            "source": audit_source,
                            "beforeReceipt": b_audit,
                            "afterReceipt": a_audit,
                            "beforeSha256": hashlib.sha256(B1_AUDIT_BEFORE.encode()).hexdigest(),
                            "afterSha256": hashlib.sha256((B1_AUDIT_BEFORE + B1_AUDIT_DENY_LINE).encode()).hexdigest(),
                            "deltaPath": audit_path,
                            "deltaSha256": hashlib.sha256(B1_AUDIT_DENY_LINE.encode()).hexdigest(),
                            "truncated": False,
                        },
                    },
                    "boundedObservationOnly": True,
                    "publicationReconciliation": reconcile_publications(pubs, {"ledger": ledger}),
                }
                record_scenario(scenario, obs, ledger)
                continue
            if scenario == "cancellation-backpressure":
                pre_ids = ["a1-pre-1", "a1-pre-2"]
                fault_ids = ["a1-flt-1", "a1-flt-2", "a1-flt-3"]
                post_ids = ["a1-post-1", "a1-post-2"]
                cancel_id = "a1-cancel"
                for mid in pre_ids:
                    pub(mid, 204, topic="backpressure")
                before_s = kstate(2)
                apply_idx = kexec("/opt/kafka/bin/kafka-configs.sh", "--alter", "--entity-type", "topics",
                                  "--entity-name", "qualification.backpressure", "--add-config", "min.insync.replicas=2")
                desc_eff_idx = kexec("/opt/kafka/bin/kafka-configs.sh", "--describe", "--entity-type", "topics",
                                     "--entity-name", "qualification.backpressure", "--all", output=DESCRIBE_EFFECTIVE_OUTPUT)
                rejected_idxs = [pub(mid, 500, topic="backpressure", output=A1_ERROR_BODY) for mid in fault_ids]
                remove_idx = kexec("/opt/kafka/bin/kafka-configs.sh", "--alter", "--entity-type", "topics",
                                   "--entity-name", "qualification.backpressure", "--delete-config", "min.insync.replicas")
                desc_rest_idx = kexec("/opt/kafka/bin/kafka-configs.sh", "--describe", "--entity-type", "topics",
                                      "--entity-name", "qualification.backpressure", "--all", output=DESCRIBE_RESTORED_OUTPUT)
                for mid in post_ids:
                    pub(mid, 204, topic="backpressure")
                after_pub_s = kstate(4)
                add_docker("pause", kafka_cid)
                pub(cancel_id, 599, topic="events", output="timed out", elapsed=1.0)
                add_docker("unpause", kafka_cid)
                after_rb_s = kstate(4)
                ledger = []
                for mid in (*pre_ids, *post_ids):
                    ledger.append({"id": mid, "messageId": mid, "kind": "receipt", "route": "/backpressure", "receivedUtc": "2026-12-01T12:00:10+00:00"})
                    ledger.append({"id": mid, "messageId": mid, "kind": "effect", "route": "/backpressure", "persistedUtc": "2026-12-01T12:00:10+00:00"})
                pre_rows = [{"id": mid, "status": 204} for mid in pre_ids]
                fault_rows = [{"id": mid, "status": 500} for mid in fault_ids]
                post_rows = [{"id": mid, "status": 204} for mid in post_ids]
                all_rows = [*pre_rows, *fault_rows, *post_rows]
                obs = {
                    "diagnosticVersion": 2,
                    "cancelled": True,
                    "cancelledMessageId": cancel_id,
                    "cancelledEffects": 0,
                    "boundedSeconds": 1.0,
                    "negativeConfirmRejected": True,
                    "acknowledgedBeforeCount": 2,
                    "acknowledgedAfterCount": 2,
                    "acknowledgedCount": 4,
                    "acknowledgedLoss": 0,
                    "rejectedPersistedEffects": 0,
                    "publishResults": all_rows,
                    "preFaultResults": pre_rows,
                    "faultResults": fault_rows,
                    "postFaultResults": post_rows,
                    "rejectedConfirmReceipts": rejected_idxs,
                    "pressureFaultObservation": {
                        "applyReceipt": apply_idx,
                        "describeEffectiveReceipt": desc_eff_idx,
                        "removeReceipt": remove_idx,
                        "describeRestoredReceipt": desc_rest_idx,
                    },
                    "brokerStateReceipts": {"before": before_s, "afterPublish": after_pub_s, "afterReadback": after_rb_s},
                    "consumerGroupStates": {"before": False, "afterPublish": False, "afterReadback": False},
                    "boundedObservationOnly": True,
                    "publicationReconciliation": reconcile_publications([*all_rows, {"id": cancel_id, "status": 599}], {"ledger": ledger}),
                }
                record_scenario(scenario, obs, ledger)
                continue
            if scenario == "missing-bindings":
                pub(eid, 204)
                b_rec = kexec("/opt/kafka/bin/kafka-topics.sh", "--list", output="qualification.events\nqualification.backpressure\n")
                pub(eid + "-unbound", 500, topic="missing-binding")
                a_rec = kexec("/opt/kafka/bin/kafka-topics.sh", "--list", output="qualification.events\nqualification.backpressure\n")
                ledger = [
                    {"id": eid, "messageId": eid, "kind": "receipt", "route": "/events", "receivedUtc": "2026-12-01T12:00:15+00:00"},
                    {"id": eid, "messageId": eid, "kind": "effect", "route": "/events", "persistedUtc": "2026-12-01T12:00:15+00:00"},
                ]
                obs = {
                    "diagnosticVersion": 2,
                    "messageId": eid,
                    "unboundMessageId": eid + "-unbound",
                    "unboundPublishStatus": 500,
                    "allowedEffects": 1,
                    "bindingAbsent": True,
                    "bindingObservation": {"beforeReceipt": b_rec, "afterReceipt": a_rec},
                }
                record_scenario(scenario, obs, ledger)
                continue

            pub(eid, 204)
            route = "/quarantine" if scenario == "durable-quarantine" else "/events"
            ledger = [
                {"id": eid, "messageId": eid, "kind": "receipt", "route": "/poison" if scenario == "durable-quarantine" else route, "receivedUtc": "2026-12-01T12:05:00+00:00"},
                {"id": eid, "messageId": eid, "kind": "receipt", "route": "/poison" if scenario == "durable-quarantine" else route, "receivedUtc": "2026-12-01T12:05:01+00:00"},
                {"id": eid, "messageId": eid, "kind": "effect", "route": route, "persistedUtc": "2026-12-01T12:05:02+00:00"},
            ]
            obs = {"messageId": eid}
            if scenario == "crash-redelivery":
                add_cmd(["python3", "dapr_broker_probe.py"], exit_code=86)
                obs.update(receiptCount=2, effectCount=1, crashExitCode=86, sameId=True)
            elif scenario == "broker-restart":
                r_idx = add_docker("restart", kafka_cid)
                obs.update(beforeContainerId=kafka_cid, afterContainerId=kafka_cid, effectCount=1, publishedWhileOffline=True, restartReceipt=r_idx)
            elif scenario == "durable-quarantine":
                r_idx = add_docker("restart", kafka_cid)
                obs.update(poisonReceipts=2, quarantineEffects=1, survivedRestart=True, restartReceipt=r_idx)
            elif scenario == "failed-diversion":
                r_idx = add_docker("restart", kafka_cid)
                ledger = [row for row in ledger if row["kind"] == "receipt"]
                obs.update(denialObserved=True, quarantineEffects=0, sourceRecoveredAfterRestart=True, restartReceipt=r_idx)
            elif scenario == "retention-expiry":
                off_idx = kexec("/opt/kafka/bin/kafka-get-offsets.sh", "--topic", "qualification.expiry", "--time", "earliest", output="qualification.expiry:0:1")
                obs.update(controlEffects=1, expiredMessageId="expired-1", expiredEffects=0, outageSeconds=3, brokerRetentionObserved=True, beforeReplayReceiptCount=1, offsetReceipts=[off_idx])
            elif scenario == "stable-id-deduplication":
                obs.update(receiptCount=2, effectCount=1, sameId=True)
            elif scenario == "app-topic-scopes":
                pub(eid + "-app", 403)
                pub(eid + "-topic", 403, topic="not-enrolled")
                obs.update(allowedEffects=1, forbiddenAppStatus=403, forbiddenTopicStatus=403, forbiddenSubscriptions=0,
                           forbiddenAppMessageId=eid + "-app", forbiddenTopicMessageId=eid + "-topic")
            elif scenario in ("tls-negative", "missing-secret"):
                obs.update(allowedEffects=1, negativeReady=False, negativeExitedNaturally=True, negativeExitCode=1,
                           negativeResourceDirectory=tls_neg_dir if scenario == "tls-negative" else sec_neg_dir,
                           diagnosticMatched=True)
            record_scenario(scenario, obs, ledger)

        after_inv = add_inventory("after")
        write_json(self.directory / "workspace-before.json", {})
        write_json(self.directory / "workspace-after.json", {})
        write_json(self.directory / "cleanup.json", {
            "ownedResourcesRemaining": [], "complete": True, "errors": [],
            "unrelatedContainersUnchanged": True, "ownershipLabel": "story-3-21", "privateMaterialRemoved": True,
        })
        write_json(self.directory / "execution-identities.json", {
            "stage": "local-docker-first-stage",
            "targetProof": False,
            "preflightPassed": True,
            "daprdSha256": profile["runtime"]["binarySha256"],
            "cliSha256": profile["runtime"]["cliSha256"],
            "daprdExecutable": {"path": daprd, "hashReceipt": daprd_hash_idx},
            "dockerCustody": custody,
            "controlPlane": control_plane,
            "workspaceInventories": {"before": before_inv, "after": after_inv},
        })
        write_json(self.directory / "commands.json", self.commands)
        self.seal()

    def seal(self):
        self.packet["artifacts"] = {
            str(p.relative_to(self.directory)): digest(p)
            for p in sorted(self.directory.rglob("*"))
            if p.is_file() and p != self.directory / "packet.json"
        }
        write_json(self.directory / "packet.json", self.packet)

    def verify(self, **kwargs):
        return validate_packet(self.directory, platform_config=self.source, **kwargs)

    def mutate_and_expect_fail(self, fn, pattern):
        backup = self.directory.parent / "backup"
        shutil.copytree(self.directory, backup)
        orig_packet = copy.deepcopy(self.packet)
        orig_commands = copy.deepcopy(self.commands)
        try:
            fn()
            write_json(self.directory / "commands.json", self.commands)
            self.seal()
            with self.assertRaisesRegex(ValueError, pattern):
                self.verify()
        finally:
            shutil.rmtree(self.directory)
            shutil.move(str(backup), str(self.directory))
            self.packet = orig_packet
            self.commands = orig_commands

    def testPositive12VectorKafkaOnlyPacketsVerifyForBothAuditSources(self):
        for source in ("authorizer-log-file", "container-stdout"):
            with self.subTest(audit_source=source):
                self.prepare_kafka_only_packet(audit_source=source)
                result = self.verify()
                self.assertEqual(result["integrity"], "PASS")
                self.assertEqual(result["technicalQualification"], "PASS")
                self.assertEqual(result["productionEligibility"], "FAIL")
                self.assertIsNone(result["selectedBroker"])
                self.assertEqual(list(self.packet["brokers"]), ["kafka"])
                self.assertEqual(len(self.packet["brokers"]["kafka"]), 12)

    def testMatrixInputsAndExecutionToolsTamperingFail(self):
        with self.assertRaisesRegex(ValueError, "separate original"):
            validate_packet(self.directory)

        rabbit_cfg = self.source.with_name("rabbit-config.json")
        rabbit_cfg.write_text(json.dumps({**KAFKA_ONLY_CONFIG, "rabbitmq": {"reconnectWaitSeconds": 1}}), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "rabbitmq"):
            validate_packet(self.directory, platform_config=rabbit_cfg)

        def drop_vector():
            del self.packet["brokers"]["kafka"]["missing-bindings"]
        self.mutate_and_expect_fail(drop_vector, "incomplete scenario")

        def add_rabbitmq_broker():
            self.packet["brokers"]["rabbitmq"] = copy.deepcopy(self.packet["brokers"]["kafka"])
        self.mutate_and_expect_fail(add_rabbitmq_broker, "unexpected or missing broker in the 12-vector matrix")

        def add_stray_rabbitmq_file():
            stray = self.directory / "rabbitmq/stray.json"
            stray.parent.mkdir(parents=True, exist_ok=True)
            stray.write_text("{}", encoding="utf-8")
        self.mutate_and_expect_fail(add_stray_rabbitmq_file, "kafka-only packet cannot contain rabbitmq artifacts")

        def add_inputs_rabbitmq_file():
            stray = self.directory / "inputs/deploy/dapr/qualification/rabbitmq.yaml"
            stray.parent.mkdir(parents=True, exist_ok=True)
            stray.write_text("kind: Component\n", encoding="utf-8")
        self.mutate_and_expect_fail(add_inputs_rabbitmq_file, "kafka-only packet cannot contain rabbitmq artifacts")

        def add_unlisted_input_file():
            extra = self.directory / "inputs/extra-unlisted.txt"
            extra.write_text("extra\n", encoding="utf-8")
        self.mutate_and_expect_fail(add_unlisted_input_file, "unlisted or missing retained inputs")

        def tamper_execution_tool():
            (self.directory / "execution-tools/qualify-dapr-brokers.py").write_text("# tampered\n", encoding="utf-8")
        self.mutate_and_expect_fail(tamper_execution_tool, "execution-tools: capture source binding mismatch")

    def testA1PressureResealedMutationsFail(self):
        obs_path = self.directory / "kafka/cancellation-backpressure/observation.json"
        rb_path = self.directory / "kafka/cancellation-backpressure/application-readback.json"

        def wrong_error_89():
            obs = json.loads(obs_path.read_text())
            idx = obs["rejectedConfirmReceipts"][0]
            self.commands[idx]["output"] = A1_ERROR_BODY.replace(KAFKA_A1_PRESSURE_ERROR, "kafka server: The throttling quota has been exceeded")
        self.mutate_and_expect_fail(wrong_error_89, "v2 A1 counters|rejected-confirm")

        def trailing_period_error():
            obs = json.loads(obs_path.read_text())
            idx = obs["rejectedConfirmReceipts"][0]
            self.commands[idx]["output"] = A1_ERROR_BODY.replace(KAFKA_A1_PRESSURE_ERROR, KAFKA_A1_PRESSURE_ERROR + ".")
        self.mutate_and_expect_fail(trailing_period_error, "v2 A1 counters|rejected-confirm")

        def bad_describe_effective():
            obs = json.loads(obs_path.read_text())
            self.commands[obs["pressureFaultObservation"]["describeEffectiveReceipt"]]["output"] = DESCRIBE_RESTORED_OUTPUT
        self.mutate_and_expect_fail(bad_describe_effective, "min.insync.replicas=2 was not verified effective")

        def bad_describe_restored_synonym_trick():
            obs = json.loads(obs_path.read_text())
            self.commands[obs["pressureFaultObservation"]["describeRestoredReceipt"]]["output"] = (
                "All configs for topic qualification.backpressure are:\n"
                "  min.insync.replicas=3 sensitive=false synonyms={STATIC_BROKER_CONFIG:min.insync.replicas=3, DEFAULT_CONFIG:min.insync.replicas=1}\n"
            )
        self.mutate_and_expect_fail(bad_describe_restored_synonym_trick, "min.insync.replicas restoration was not verified")

        def missing_describe():
            obs = json.loads(obs_path.read_text())
            del obs["pressureFaultObservation"]["describeEffectiveReceipt"]
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(missing_describe, "missing A1 min.insync.replicas fault receipts")

        def reordered_apply_and_describe():
            obs = json.loads(obs_path.read_text())
            f = obs["pressureFaultObservation"]
            a, d = f["applyReceipt"], f["describeEffectiveReceipt"]
            for key in ("argv", "executedArgv", "output"):
                self.commands[a][key], self.commands[d][key] = self.commands[d][key], self.commands[a][key]
            f["applyReceipt"], f["describeEffectiveReceipt"] = d, a
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(reordered_apply_and_describe, "ordering invariant violated")

        def missing_pause_receipt():
            for row in self.commands:
                if row["argv"][:2] == ["docker", "pause"]:
                    row["argv"] = ["docker", "ps"]
                    row["executedArgv"] = ["docker", "--host", row["dockerCustody"]["endpoint"], "ps"]
        self.mutate_and_expect_fail(missing_pause_receipt, "missing docker pause/unpause receipts")

        def missing_unpause_receipt():
            for row in self.commands:
                if row["argv"][:2] == ["docker", "unpause"]:
                    row["argv"] = ["docker", "ps"]
                    row["executedArgv"] = ["docker", "--host", row["dockerCustody"]["endpoint"], "ps"]
        self.mutate_and_expect_fail(missing_unpause_receipt, "missing docker pause/unpause receipts")

        def flat_offsets():
            obs = json.loads(obs_path.read_text())
            latest_after_pub = obs["brokerStateReceipts"]["afterPublish"][1]
            self.commands[latest_after_pub]["output"] = "qualification.backpressure:0:2"
        self.mutate_and_expect_fail(flat_offsets, "latest offsets did not advance")

        def off_topic_publish():
            obs = json.loads(obs_path.read_text())
            pid = obs["preFaultResults"][0]["id"]
            for row in self.commands:
                if row.get("input", {}).get("id") == pid:
                    row["argv"][2] = row["argv"][2].replace("qualification.backpressure", "qualification.events")
        self.mutate_and_expect_fail(off_topic_publish, "must target qualification.backpressure")

        def bounded_seconds_exceeds_10():
            obs = json.loads(obs_path.read_text())
            cid = obs["cancelledMessageId"]
            for row in self.commands:
                if row.get("input", {}).get("id") == cid:
                    row["startedUtc"] = "2026-12-01T12:00:00.000+00:00"
                    row["endedUtc"] = "2026-12-01T12:00:10.500+00:00"
                    row["elapsedSeconds"] = 10.5
            obs["boundedSeconds"] = 10.5
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(bounded_seconds_exceeds_10, "cancellation bound contradicts")

        def readback_before_after_readback_snapshot():
            obs = json.loads(obs_path.read_text())
            new_after = []
            for idx in obs["brokerStateReceipts"]["afterReadback"]:
                copied = copy.deepcopy(self.commands[idx])
                d_info = copy.deepcopy(self.commands[copied["daemonObservation"]])
                self.commands.append(d_info)
                copied["daemonObservation"] = len(self.commands) - 1
                self.commands.append(copied)
                new_after.append(len(self.commands) - 1)
            obs["brokerStateReceipts"]["afterReadback"] = new_after
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(readback_before_after_readback_snapshot, "ordering invariant violated")

        def omitted_diagnostic_version():
            obs = json.loads(obs_path.read_text())
            del obs["diagnosticVersion"]
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(omitted_diagnostic_version, "missing versioned broker diagnostics")

        def boolean_counter():
            obs = json.loads(obs_path.read_text())
            obs["acknowledgedLoss"] = False
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(boolean_counter, "exact integers")

        def fewer_than_four_acks():
            obs = json.loads(obs_path.read_text())
            pid = obs["preFaultResults"][0]["id"]
            for row in self.commands:
                if row.get("input", {}).get("id") == pid:
                    row["httpStatus"] = 500
            obs["preFaultResults"][0]["status"] = 500
            obs["publishResults"][0]["status"] = 500
            obs["acknowledgedBeforeCount"] = 1
            obs["acknowledgedCount"] = 3
            obs["rejectedPersistedEffects"] = 1
            for rec in obs["publicationReconciliation"]:
                if rec["id"] == pid:
                    rec["httpStatus"] = 500
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(fewer_than_four_acks, "false result")

        def persisted_rejected_id():
            obs = json.loads(obs_path.read_text())
            rb = json.loads(rb_path.read_text())
            fid = obs["faultResults"][0]["id"]
            eff = {"id": fid, "messageId": fid, "kind": "effect", "route": "/backpressure", "persistedUtc": "2026-12-01T12:00:11+00:00"}
            rb["ledger"].append(eff)
            rb["stateReadback"]["value"].append(eff)
            body = {k: v for k, v in rb.items() if k != "commandReceipt"}
            self.commands[rb["commandReceipt"]]["output"] = json.dumps(body)
            write_json(rb_path, rb)
            obs["rejectedPersistedEffects"] = 1
            obs["publicationReconciliation"] = reconcile_publications([*obs["publishResults"], {"id": obs["cancelledMessageId"], "status": 599}], body)
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(persisted_rejected_id, "false result")

    def testB1LeanRotationResealedMutationsFail(self):
        obs_path = self.directory / "kafka/secret-rotation/observation.json"
        rb_path = self.directory / "kafka/secret-rotation/application-readback.json"
        audit_file = self.directory / "kafka/secret-rotation/authorizer-audit-delta.log"

        def reused_pid():
            obs = json.loads(obs_path.read_text())
            obs["rotationIsolation"]["newPublisherPid"] = obs["rotationIsolation"]["oldPublisherPid"]
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(reused_pid, "PIDs must be distinct")

        def reused_port():
            obs = json.loads(obs_path.read_text())
            obs["rotationIsolation"]["newPublisherHttpPort"] = obs["rotationIsolation"]["oldPublisherHttpPort"]
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(reused_port, "ports must be distinct")

        def stale_publish_wrong_port():
            obs = json.loads(obs_path.read_text())
            idx = obs["denialObservation"]["publicationReceipt"]
            self.commands[idx]["argv"][2] = self.commands[idx]["argv"][2].replace(":41001/", ":41002/")
        self.mutate_and_expect_fail(stale_publish_wrong_port, "HTTP publish endpoints do not match")

        def missing_sidecar_port_receipt():
            for row in self.commands:
                if "--dapr-http-port" in row.get("argv", []) and "41002" in row["argv"]:
                    row["exitCode"] = 1
        self.mutate_and_expect_fail(missing_sidecar_port_receipt, "lack successful qualification-publisher sidecar receipts")

        def off_topic_rotation_publish():
            obs = json.loads(obs_path.read_text())
            idx = obs["denialObservation"]["preRotationPublicationReceipt"]
            self.commands[idx]["argv"][2] = self.commands[idx]["argv"][2].replace("qualification.events", "qualification.backpressure")
        self.mutate_and_expect_fail(off_topic_rotation_publish, "must target qualification.events")

        def missing_openbao_write():
            for row in self.commands:
                if row.get("argv", [])[:2] == ["HTTP", "POST"] and "/v1/secret/data/dapr/qualification-kafka" in row["argv"][2]:
                    row["httpStatus"] = 500
                    row["exitCode"] = 1
        self.mutate_and_expect_fail(missing_openbao_write, "missing OpenBao secret write receipt")

        def duplicate_revocations():
            obs = json.loads(obs_path.read_text())
            r = obs["denialObservation"]["revocationReceipts"][0]
            obs["denialObservation"]["revocationReceipts"] = [r, r]
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(duplicate_revocations, "absent or duplicated")

        def non_events_revocation():
            obs = json.loads(obs_path.read_text())
            r = obs["denialObservation"]["revocationReceipts"][0]
            self.commands[r]["argv"][-1] = "qualification.backpressure"
            self.commands[r]["executedArgv"][-1] = "qualification.backpressure"
        self.mutate_and_expect_fail(non_events_revocation, "revocations must include qualification.events")

        def missing_rotated_allow_acl():
            obs = json.loads(obs_path.read_text())
            s_idx = obs["denialObservation"]["stateReceipt"]
            self.commands[s_idx]["output"] = "(principal=User:CN=client, host=*, operation=ALL, permissionType=DENY)\n"
        self.mutate_and_expect_fail(missing_rotated_allow_acl, "lacks User:CN=client DENY or User:CN=rotated ALLOW")

        def reused_cert():
            obs = json.loads(obs_path.read_text())
            obs["rotationIsolation"]["newCertSha256"] = obs["rotationIsolation"]["oldCertSha256"]
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(reused_cert, "certificate SHA-256 digests must be distinct")

        def non_advancing_kv():
            obs = json.loads(obs_path.read_text())
            obs["rotationIsolation"]["newKvVersion"] = 1
            self.commands[obs["rotationIsolation"]["kvVersionReceipt"]]["output"] = json.dumps({"newVersion": 1, "oldVersion": 1}, sort_keys=True)
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(non_advancing_kv, "KV v2 version must strictly advance")

        def slow_pre_rotation():
            obs = json.loads(obs_path.read_text())
            idx = obs["denialObservation"]["preRotationPublicationReceipt"]
            self.commands[idx]["startedUtc"] = "2026-12-01T12:00:00.000+00:00"
            self.commands[idx]["endedUtc"] = "2026-12-01T12:00:02.500+00:00"
            self.commands[idx]["elapsedSeconds"] = 2.5
            obs["preRotationElapsedSeconds"] = 2.5
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(slow_pre_rotation, "false result")

        def dead_old_publisher():
            obs = json.loads(obs_path.read_text())
            idx = obs["rotationIsolation"]["livenessReceipts"]["preStale"]
            self.commands[idx]["output"] = json.dumps({"alive": False, "httpPort": 41001, "pid": 31001}, sort_keys=True)
            obs["rotationIsolation"]["oldPublisherAlivePreStale"] = False
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(dead_old_publisher, "false result")

        def truncated_tail_log():
            obs = json.loads(obs_path.read_text())
            audit = obs["denialObservation"]["auditLog"]
            audit["source"] = "container-stdout"
            for idx in (audit["beforeReceipt"], audit["afterReceipt"]):
                argv = ["docker", "logs", "--tail", "150", "c" * 64]
                self.commands[idx]["argv"] = argv
                self.commands[idx]["executedArgv"] = ["docker", "--host", self.commands[idx]["dockerCustody"]["endpoint"], *argv[1:]]
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(truncated_tail_log, "truncated broker authorizer log")

        def arbitrary_exec_audit_cmd():
            obs = json.loads(obs_path.read_text())
            audit = obs["denialObservation"]["auditLog"]
            idx = audit["afterReceipt"]
            argv = ["docker", "exec", "c" * 64, "/bin/sh", "-c", "echo /opt/kafka/logs/kafka-authorizer.log"]
            self.commands[idx]["argv"] = argv
            self.commands[idx]["executedArgv"] = ["docker", "--host", self.commands[idx]["dockerCustody"]["endpoint"], *argv[1:]]
        self.mutate_and_expect_fail(arbitrary_exec_audit_cmd, "differs from exact untruncated contract")

        def mismatched_audit_source():
            obs = json.loads(obs_path.read_text())
            obs["denialObservation"]["auditLog"]["source"] = "container-stdout"
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(mismatched_audit_source, "differs from exact untruncated contract")

        def truncated_flag_true():
            obs = json.loads(obs_path.read_text())
            obs["denialObservation"]["auditLog"]["truncated"] = True
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(truncated_flag_true, "must be untruncated")

        def non_monotonic_audit_log():
            obs = json.loads(obs_path.read_text())
            audit = obs["denialObservation"]["auditLog"]
            self.commands[audit["afterReceipt"]]["output"] = B1_AUDIT_DENY_LINE
            audit["afterSha256"] = hashlib.sha256(B1_AUDIT_DENY_LINE.encode()).hexdigest()
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(non_monotonic_audit_log, "monotonic untruncated append")

        def reordered_b1_liveness():
            obs = json.loads(obs_path.read_text())
            l = obs["rotationIsolation"]["livenessReceipts"]
            a, b = l["preStale"], l["postStale"]
            self.commands[a]["argv"], self.commands[b]["argv"] = self.commands[b]["argv"], self.commands[a]["argv"]
            l["preStale"], l["postStale"] = b, a
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(reordered_b1_liveness, "B1-lean command ordering invariant violated")

        def readback_before_after_audit():
            obs = json.loads(obs_path.read_text())
            audit = obs["denialObservation"]["auditLog"]
            after_copy = copy.deepcopy(self.commands[audit["afterReceipt"]])
            d_info = copy.deepcopy(self.commands[after_copy["daemonObservation"]])
            self.commands.append(d_info)
            after_copy["daemonObservation"] = len(self.commands) - 1
            self.commands.append(after_copy)
            audit["afterReceipt"] = len(self.commands) - 1
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(readback_before_after_audit, "B1-lean command ordering invariant violated")

        def missing_audit_file():
            audit_file.unlink()
        self.mutate_and_expect_fail(missing_audit_file, "missing retained file")

        def missing_deny_line():
            obs = json.loads(obs_path.read_text())
            audit = obs["denialObservation"]["auditLog"]
            wrong_line = B1_AUDIT_DENY_LINE.replace("is Denied", "is Allowed")
            self.commands[audit["afterReceipt"]]["output"] = B1_AUDIT_BEFORE + wrong_line
            audit["afterSha256"] = hashlib.sha256((B1_AUDIT_BEFORE + wrong_line).encode()).hexdigest()
            audit["deltaSha256"] = hashlib.sha256(wrong_line.encode()).hexdigest()
            audit_file.write_text(wrong_line, encoding="utf-8")
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(missing_deny_line, "StandardAuthorizerData INFO DENY match contradicts")

        def debug_level_instead_of_info():
            obs = json.loads(obs_path.read_text())
            audit = obs["denialObservation"]["auditLog"]
            wrong_line = B1_AUDIT_DENY_LINE.replace("] INFO ", "] DEBUG ")
            self.commands[audit["afterReceipt"]]["output"] = B1_AUDIT_BEFORE + wrong_line
            audit["afterSha256"] = hashlib.sha256((B1_AUDIT_BEFORE + wrong_line).encode()).hexdigest()
            audit["deltaSha256"] = hashlib.sha256(wrong_line.encode()).hexdigest()
            audit_file.write_text(wrong_line, encoding="utf-8")
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(debug_level_instead_of_info, "StandardAuthorizerData INFO DENY match contradicts")

        def private_key_leak_audit():
            obs = json.loads(obs_path.read_text())
            audit = obs["denialObservation"]["auditLog"]
            leaked = B1_AUDIT_DENY_LINE + "-----BEGIN PRIVATE KEY-----\nLEAKED\n-----END PRIVATE KEY-----\n"
            self.commands[audit["afterReceipt"]]["output"] = B1_AUDIT_BEFORE + leaked
            audit["afterSha256"] = hashlib.sha256((B1_AUDIT_BEFORE + leaked).encode()).hexdigest()
            audit["deltaSha256"] = hashlib.sha256(leaked.encode()).hexdigest()
            audit_file.write_text(leaked, encoding="utf-8")
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(private_key_leak_audit, "private key material leaked")

        def private_key_snake_case_field():
            obs = json.loads(obs_path.read_text())
            obs["private_key"] = "not-even-pem"
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(private_key_snake_case_field, "private key material leaked")

        def private_key_in_command_input():
            obs = json.loads(obs_path.read_text())
            idx = obs["denialObservation"]["preRotationPublicationReceipt"]
            self.commands[idx]["input"]["leaked"] = "-----BEGIN RSA PRIVATE KEY-----\nSECRET\n-----END RSA PRIVATE KEY-----"
        self.mutate_and_expect_fail(private_key_in_command_input, "private key material leaked")

        def false_cold_cert_claim():
            obs = json.loads(obs_path.read_text())
            obs["rotationIsolation"]["coldCertRevocationClaimed"] = True
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(false_cold_cert_claim, "cannot claim cold-cert revocation")

        def false_wire_correlation_claim():
            obs = json.loads(obs_path.read_text())
            obs["rotationIsolation"]["wireCloudEventCorrelationClaimed"] = True
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(false_wire_correlation_claim, "cannot claim cold-cert revocation or wire CloudEvent correlation")

        def stale_persisted_effect():
            obs = json.loads(obs_path.read_text())
            rb = json.loads(rb_path.read_text())
            sid = obs["staleMessageId"]
            eff = {"id": sid, "messageId": sid, "kind": "effect", "route": "/events", "persistedUtc": "2026-12-01T12:00:08+00:00"}
            rb["ledger"].append(eff)
            rb["stateReadback"]["value"].append(eff)
            body = {k: v for k, v in rb.items() if k != "commandReceipt"}
            self.commands[rb["commandReceipt"]]["output"] = json.dumps(body)
            write_json(rb_path, rb)
            obs["staleEffects"] = 1
            obs["oldGenerationDenied"] = False
            obs["publicationReconciliation"] = reconcile_publications(
                [{"id": obs["preRotationMessageId"], "status": 204}, {"id": obs["messageId"], "status": 204}, {"id": sid, "status": 500}], body)
            write_json(obs_path, obs)
        self.mutate_and_expect_fail(stale_persisted_effect, "false result")

    def testCrossVersionDowngradeAndUpgradeGuards(self):
        for scenario in ("missing-bindings", "secret-rotation", "cancellation-backpressure"):
            with self.subTest(downgrade=scenario):
                def downgrade(sc=scenario):
                    path = self.directory / "kafka" / sc / "observation.json"
                    obs = json.loads(path.read_text())
                    obs["diagnosticVersion"] = 1
                    write_json(path, obs)
                self.mutate_and_expect_fail(downgrade, "diagnosticVersion 1 differs from profile diagnosticVersion 2")

        def boolean_diag_version():
            path = self.directory / "kafka/missing-bindings/observation.json"
            obs = json.loads(path.read_text())
            obs["diagnosticVersion"] = True
            write_json(path, obs)
        self.mutate_and_expect_fail(boolean_diag_version, "diagnosticVersion True differs")

        # Reject diagnosticVersion: 2 under historical v1 lock across all 3 versioned scenarios.
        for scenario in ("missing-bindings", "secret-rotation", "cancellation-backpressure"):
            with self.subTest(upgrade_under_v1=scenario):
                control = platform_tests.PlatformPacketTests()
                self.addCleanup(control.doCleanups)
                control.prepare_packet(PLATFORM_1192_PROFILE, ROOT / CONFIG_1192)
                path = control.f.directory / "kafka" / scenario / "observation.json"
                obs = json.loads(path.read_text())
                obs["diagnosticVersion"] = 2
                write_json(path, obs)
                control.f.seal()
                with self.assertRaisesRegex(ValueError, "diagnosticVersion 2 differs from profile diagnosticVersion 1"):
                    control.verify()

    def testAuthorityRefusalCitesAdoptedAd26AndNeverIssuesAuthority(self):
        with self.assertRaises(ValueError) as ctx:
            self.verify(require_authority=True)
        message = str(ctx.exception)
        for phrase in ("production eligibility FAIL", "adopted-AD-26", "PR/CI/maintainer", "Story 4.16", "Story 7.22", "Phase B", "Story 3.19", "never issues authority"):
            self.assertIn(phrase, message)
        cli_run = subprocess.run(
            [sys.executable, "-B", str(ROOT / "tools/validate-dapr-broker-qualification.py"),
             str(self.directory), "--platform-config", str(self.source), "--require-production-authority"],
            text=True, capture_output=True, check=False,
        )
        self.assertEqual(cli_run.returncode, 1)
        self.assertIn("adopted-AD-26", cli_run.stdout)
        self.assertEqual(cli_run.stderr, "")


if __name__ == "__main__":
    unittest.main()
