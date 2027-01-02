"""Offline failure controls for owned product fixtures; no cloud or daemon access."""

from contextlib import redirect_stderr
from datetime import datetime, timedelta, timezone
import hashlib
import importlib.util
import io
import json
import os
from pathlib import Path
import signal
import subprocess
import sys
import tempfile
import threading
import unittest
from unittest import mock


ROOT = Path(__file__).resolve().parents[2]


def load(name, filename):
    spec = importlib.util.spec_from_file_location(name, ROOT / "scripts" / filename)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


runtime = load("legacy_sidecar_runtime", "legacy_sidecar_runtime.py")
azure = load("qualify_payload_azure", "qualify-payload-azure.py")
with mock.patch.dict(sys.modules, {"legacy_sidecar_runtime": runtime}):
    product = load("ci_product_checks", "ci-product-checks.py")


class FakeDocker:
    def __init__(self):
        self.rows = {"a" * 64: {"Id": "a" * 64, "Name": "/dapr_placement", "Image": "shared-1.19.1",
                               "HostConfig": {"PortBindings": {}}, "Mounts": [],
                               "NetworkSettings": {"Networks": {}}, "Config": {"Labels": {}}}}
        self.removed = []
        self.calls = []
        self.daemon = "fixture-daemon"
        self.failure = None
        self.logs = []
        self.log_failure = False

    def __call__(self, arguments):
        self.calls.append(arguments)
        if arguments[0] != "docker":
            return "1.18.2"
        args = arguments[3:]
        if args[0] == "info":
            return self.daemon
        if args[0] == "ps":
            return "\n".join(self.rows)
        if args[:2] == ["image", "inspect"]:
            return json.dumps([{"Id": "runtime-content-id"}])
        if args[0] == "pull":
            return ""
        if args[0] == "logs":
            self.logs.append(args[-1])
            if self.log_failure:
                raise TimeoutError("native log collection failed")
            return "native fixture startup log"
        if args[0] == "inspect":
            return json.dumps([self.rows[key] for key in args[1:]])
        if args[0] == "cp":
            Path(args[-1]).write_bytes(b"fixture-binary")
            return ""
        if args[0] in ("run", "create"):
            identity = f"{len(self.rows) + 1:064x}"
            name = args[args.index("--name") + 1]
            label, value = args[args.index("--label") + 1].split("=", 1)
            ports = {}
            if "--publish" in args:
                binding = args[args.index("--publish") + 1].split(":")
                ports[binding[-1] + "/tcp"] = [{"HostIp": binding[0], "HostPort": binding[1] or "45123"}]
            self.rows[identity] = {"Id": identity, "Name": "/" + name, "Image": "private-1.18.2",
                                   "HostConfig": {"PortBindings": ports}, "Mounts": [], "Config": {"Labels": {label: value}},
                                   "NetworkSettings": {"Networks": {}, "Ports": ports}}
            Path(args[args.index("--cidfile") + 1]).write_text(identity)
            if self.failure and name.endswith(self.failure):
                raise RuntimeError("Fixture startup failed after resource creation")
            return identity
        if args[:2] == ["rm", "-f"]:
            self.removed.append(args[2])
            del self.rows[args[2]]
            return ""
        raise AssertionError(args)


class PrivateRuntimeTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.docker = FakeDocker()
        self.fixture = runtime.LegacySidecarRuntime(Path(self.temporary.name) / "owned", execute=self.docker)
        self.environment = mock.patch.dict("os.environ", {"DOCKER_HOST": "unix:///fixture/docker.sock", "DOCKER_CONTEXT": ""})
        self.environment.start()
        self.addCleanup(self.environment.stop)

    def start(self):
        with mock.patch.object(runtime.socket, "create_connection"):
            return self.fixture.start()

    def test_private_1182_names_ports_and_cleanup_preserve_shared_1191(self):
        selected = self.start()
        self.assertTrue(selected["HEXALITH_OQ8_PLACEMENT_CONTAINER"].startswith("g6-oq8-"))
        self.assertNotEqual("dapr_placement", selected["HEXALITH_OQ8_PLACEMENT_CONTAINER"])
        self.assertNotEqual("6379", selected["EVENTSTORE_TEST_REDIS_PORT"])
        self.assertEqual(64, len(selected["EVENTSTORE_TEST_PLACEMENT_CONTAINER"]))
        self.fixture.close()
        self.assertEqual(["a" * 64], list(self.docker.rows))
        self.assertEqual("shared-1.19.1", self.docker.rows["a" * 64]["Image"])
        self.assertEqual(4, len(self.docker.removed))
        self.assertNotIn("a" * 64, self.docker.removed)

    def test_partial_startup_reconciles_created_ids_and_preserves_shared_resources(self):
        self.docker.failure = "placement"
        with self.assertRaisesRegex(RuntimeError, "after resource creation"):
            self.start()
        self.fixture.close()
        self.assertEqual(["a" * 64], list(self.docker.rows))
        self.assertEqual(3, len(self.docker.removed))

    def test_cleanup_refuses_replaced_ownership_but_continues_other_owned_ids(self):
        self.start()
        changed = self.fixture.ids[-1]
        self.docker.rows[changed]["Config"]["Labels"] = {}
        with self.assertRaisesRegex(ValueError, "Unrelated container identity"):
            self.fixture.close()
        self.assertNotIn(changed, self.docker.removed)
        self.assertEqual(3, len(self.docker.removed))
        self.assertIn("a" * 64, self.docker.rows)

    def test_daemon_replacement_refuses_cleanup_mutations(self):
        self.start()
        self.docker.daemon = "replacement-daemon"
        with self.assertRaisesRegex(ValueError, "daemon identity changed"):
            self.fixture.close()
        self.assertEqual([], self.docker.removed)

    def test_actual_context_normal_startup_and_body_exits_restore_handlers_and_owned_cleanup(self):
        for failure in (None, "startup", "body"):
            with self.subTest(failure=failure):
                docker = FakeDocker()
                docker.failure = "placement" if failure == "startup" else None
                docker.log_failure = failure == "body"
                fixture = runtime.LegacySidecarRuntime(Path(self.temporary.name) / str(failure), execute=docker)
                handlers = {kind: signal.getsignal(kind) for kind in (signal.SIGTERM, signal.SIGINT)}
                def enter():
                    with runtime.legacy_sidecar_runtime(fixture.directory) as selected:
                        self.assertEqual(64, len(selected["EVENTSTORE_TEST_REDIS_CONTAINER"]))
                        for kind, handler in handlers.items():
                            self.assertIsNot(handler, signal.getsignal(kind))
                        if failure == "body":
                            raise RuntimeError("body failure")
                with mock.patch.object(runtime, "LegacySidecarRuntime", return_value=fixture), \
                        mock.patch.object(runtime.socket, "create_connection"), \
                        mock.patch.object(runtime.sys, "stderr"):
                    if failure:
                        with self.assertRaises(RuntimeError):
                            enter()
                    else:
                        enter()
                self.assertEqual(handlers, {kind: signal.getsignal(kind) for kind in handlers})
                self.assertEqual(["a" * 64], list(docker.rows))
                self.assertEqual(3 if failure == "startup" else 4, len(docker.removed))
                self.assertNotIn("a" * 64, docker.removed)
                self.assertEqual(set(docker.removed) if failure else set(), set(docker.logs))
                self.assertNotIn("a" * 64, docker.logs)
                self.assertIn(runtime.RUNTIME_IMAGE, [args[-1] for args in docker.calls if args[3:4] == ["pull"]])
                self.assertEqual("daprio/dapr@sha256:9ec89d30076155d2376c06f98028b6920f31fac5df0eb40e0b8b94cc88dd5b59", runtime.RUNTIME_IMAGE)


class ManagedStageBoundaryTests(unittest.TestCase):
    def test_invalid_docker_selection_prevents_the_first_postgres_pull(self):
        inspection = mock.Mock(stdout=json.dumps([{"Endpoints": {"docker": {"Host": "tcp://remote.invalid:2375"}}}]))
        for context, host in (("", "tcp://remote.invalid:2375"), ("remote", "unix:///local.sock")):
            calls = []
            def fake_run(arguments, *args, **kwargs):
                calls.append(arguments)
                if arguments[:3] == ["docker", "context", "inspect"]:
                    return inspection
                raise AssertionError(f"Unexpected mutation command: {arguments}")
            with self.subTest(context=context), mock.patch.dict(os.environ, {"DOCKER_CONTEXT": context, "DOCKER_HOST": host}), \
                    mock.patch.object(subprocess, "run", side_effect=fake_run):
                with self.assertRaises(ValueError):
                    product.integration(Path("unused"))
                self.assertFalse(any(cmd[:2] == ["docker", "pull"] for cmd in calls))
                self.assertFalse(any(cmd[0] == "curl" for cmd in calls))

    def test_valid_selection_is_sanitized_before_the_first_child(self):
        class Done(Exception):
            pass
        observed = []
        observed_lock = threading.Lock()
        def first(arguments, **kwargs):
            with observed_lock:
                observed.append((arguments, os.environ.get("DOCKER_HOST"),
                                 [name for name in ("DOCKER_CONTEXT", "DOCKER_TLS_VERIFY", "DOCKER_CERT_PATH") if name in os.environ]))
            raise Done()
        with tempfile.TemporaryDirectory() as folder, \
                mock.patch.dict(os.environ, {"DOCKER_CONTEXT": "", "DOCKER_HOST": "unix:///local.sock",
                                             "DOCKER_TLS_VERIFY": "1", "DOCKER_CERT_PATH": "unused"}), \
                mock.patch.object(product.subprocess, "run", side_effect=first):
            with self.assertRaises(Done):
                product.integration(Path("unused"), Path(folder))
        self.assertTrue(observed)
        for arguments, docker_host, leaked in observed:
            self.assertEqual("unix:///local.sock", docker_host, f"Unsanitized DOCKER_HOST on {arguments}")
            self.assertEqual([], leaked, f"Leaked Docker variables on {arguments}")
            self.assertTrue(
                arguments[:2] == ["docker", "pull"]
                or arguments[0] == "curl"
                or (len(arguments) > 2 and arguments[2] == "tools/dapr_1193_installer.py"),
                f"Unexpected prep command: {arguments}",
            )

    def test_standalone_process_proof_keeps_the_packer_build_default(self):
        standalone = load("verify_process", "verify-process-packages.py")
        with mock.patch.object(standalone.subprocess, "run") as invoke:
            self.assertEqual(0, standalone.main())
        command = invoke.call_args_list[0].args[0]
        self.assertEqual("scripts/pack-release-packages.py", command[1])
        self.assertNotIn("--no-build", command)

    def test_offline_runs_latest_product_checks_without_legacy_compatibility_suites(self):
        prebuilt = {"EXT_PROTECTION_SNAPSHOT_COMPONENT_ASSEMBLY": "/tmp/Hexalith.Platform.Protection.Tests.dll"}
        expected_ext_modules = sorted(path.name for path in (ROOT / "tools/tests").glob("test_ext_protection_1*.py"))
        self.assertTrue(expected_ext_modules)
        _, expanded_ext_modules = product._expand_unit_test_patterns()
        self.assertEqual(expected_ext_modules, sorted(expanded_ext_modules))
        self.assertEqual(list(product.OFFLINE_PRIORITY_EXT_MODULES), expanded_ext_modules[:len(product.OFFLINE_PRIORITY_EXT_MODULES)])
        dotnet_calls = []
        dotnet_lock = threading.Lock()

        def record_dotnet(project, out, minimum, extra_options=(), environment=None):
            with dotnet_lock:
                dotnet_calls.append((project, out, minimum, extra_options, environment))

        with mock.patch.object(product, "run_dotnet_test", side_effect=record_dotnet), \
                mock.patch.object(product, "_build_ext_protection_component_assembly", return_value=prebuilt) as build_component, \
                mock.patch.object(product.subprocess, "run") as invoke:
            product.offline(Path("unused"))
        build_component.assert_called_once()
        self.assertEqual(3, len(dotnet_calls))
        self.assertEqual(
            [
                ("Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests", Path("unused/azure-schema"), 15),
                ("Hexalith.EventStore.PayloadProtection.Tests", Path("unused/payload"), 324),
                ("Hexalith.EventStore.PayloadProtection.Tests", Path("unused/payload-invariant"), 1),
            ],
            [(row[0], row[1], row[2]) for row in dotnet_calls],
        )
        self.assertEqual("1", dotnet_calls[2][4]["DOTNET_SYSTEM_GLOBALIZATION_INVARIANT"])
        commands = [call.args[0] for call in invoke.call_args_list]
        ext_calls = {
            call.args[0][-1]: call.kwargs["env"]
            for call in invoke.call_args_list
            if len(call.args[0]) >= 2 and call.args[0][-2] == "-p" and call.args[0][-1].startswith("test_ext_protection_1")
        }
        self.assertEqual(expected_ext_modules, sorted(ext_calls))
        for module, env in ext_calls.items():
            self.assertEqual(prebuilt, env, f"Missing prebuilt component env for {module}")
        self.assertTrue(any("test_install_dapr_1193_tools.py" in cmd for cmd in commands))
        packaging_scripts = [
            cmd[2] for cmd in commands
            if len(cmd) >= 3 and cmd[2] in (
                "scripts/pack-release-packages.py",
                "scripts/validate-nuget-packages.py",
                "scripts/validate-consumer-package-references.py",
            )
        ]
        self.assertEqual(
            [
                "scripts/pack-release-packages.py",
                "scripts/validate-nuget-packages.py",
                "scripts/validate-consumer-package-references.py",
            ],
            packaging_scripts,
        )
        self.assertFalse(any("test_builds_pin_alignment.py" in cmd for cmd in commands))
        self.assertFalse(any("test_dapr_qualification_locks.py" in cmd for cmd in commands))
        self.assertFalse(any("test_public_surface_compatibility.py" in cmd for cmd in commands))
        self.assertFalse(any("test_release_api_compatibility.py" in cmd for cmd in commands))
        self.assertFalse(any("Microsoft.DotNet.ApiCompat.Tool" in cmd for cmd in commands))
        self.assertFalse(any("tools/folded-snapshot-compatibility/run.py" in cmd for cmd in commands))

    def test_build_ext_protection_component_assembly_sets_all_pinned_reuse_variables(self):
        with tempfile.TemporaryDirectory() as folder:
            scratch = Path(folder)
            output_dir = scratch / "ext-protection-component"
            output_dir.mkdir(parents=True)
            assembly = output_dir / "Hexalith.Platform.Protection.Tests.dll"
            assembly.write_bytes(b"prebuilt-assembly")
            expected_sha = hashlib.sha256(b"prebuilt-assembly").hexdigest()
            clean_env = {
                k: v for k, v in os.environ.items()
                if k.lower() != "ci"
                and k not in ("EXT_PROTECTION_INTEROP_CONFIGURATION", "EXT_PROTECTION_INTEROP_PROJECT_REFERENCES")
            }
            with mock.patch.dict(os.environ, clean_env, clear=True), \
                    mock.patch.object(product.subprocess, "run") as invoke:
                env = product._build_ext_protection_component_assembly(scratch)
            self.assertEqual(1, invoke.call_count)
            args = invoke.call_args.args[0]
            self.assertEqual(["dotnet", "build"], args[:2])
            self.assertIn("Release", args)
            self.assertIn("-m:2", args)
            self.assertIn("-p:UseHexalithProjectReferences=false", args)
            self.assertEqual("Release", env["EXT_PROTECTION_INTEROP_CONFIGURATION"])
            self.assertEqual("false", env["EXT_PROTECTION_INTEROP_PROJECT_REFERENCES"])
            for prefix in ("LOOP7", "SNAPSHOT", "P13", "P34"):
                self.assertEqual(str(assembly.resolve()), env[f"EXT_PROTECTION_{prefix}_COMPONENT_ASSEMBLY"])
                self.assertEqual(expected_sha, env[f"EXT_PROTECTION_{prefix}_COMPONENT_SHA256"])

            for overrides in (
                {"EXT_PROTECTION_INTEROP_CONFIGURATION": "Debug"},
                {"EXT_PROTECTION_INTEROP_PROJECT_REFERENCES": "true"},
            ):
                with self.subTest(overrides=overrides), \
                        mock.patch.dict(os.environ, {**clean_env, **overrides}, clear=True), \
                        mock.patch.object(product.subprocess, "run") as rejected_invoke:
                    with self.assertRaisesRegex(ValueError, "Release assets and package references"):
                        product._build_ext_protection_component_assembly(scratch)
                    rejected_invoke.assert_not_called()

    def test_offline_flushes_buffered_worker_output_to_stderr_and_fails_closed(self):
        def fake_run(arguments, **kwargs):
            if "test_route_catalog_ci_tools.py" in arguments:
                raise subprocess.CalledProcessError(1, arguments, output="offline-worker-failure-canary\n")
            return subprocess.CompletedProcess(arguments, 0, stdout="")

        stderr = io.StringIO()
        with mock.patch.object(product, "run_dotnet_test"), \
                mock.patch.object(product, "_build_ext_protection_component_assembly", return_value={}), \
                mock.patch.object(product.subprocess, "run", side_effect=fake_run), \
                redirect_stderr(stderr):
            with self.assertRaises(subprocess.CalledProcessError):
                product.offline(Path("unused"))
        self.assertIn("offline-worker-failure-canary", stderr.getvalue())

    def test_folded_standalone_builds_and_managed_offline_skips_legacy_folded_snapshot(self):
        with tempfile.TemporaryDirectory() as folder:
            scratch = Path(folder)
            tool = scratch / "dotnet"
            tool.write_text(f"#!{sys.executable}\nimport json,os,sys\n"
                            "with open(os.environ['CAPTURE_FOLDED_COMMANDS'],'a') as output: output.write(json.dumps(sys.argv[1:])+'\\n')\n"
                            "raise SystemExit(0 if sys.argv[1]=='pack' else 19)\n")
            tool.chmod(0o755)
            for script in (
                ["bash", str(ROOT / "tools/folded-snapshot-compatibility/run.sh")],
                [sys.executable, "-B", str(ROOT / "tools/folded-snapshot-compatibility/run.py")],
            ):
                for reuse in (False, True):
                    log = scratch / (Path(script[-1]).name + "-" + str(reuse) + ".jsonl")
                    environment = dict(os.environ, PATH=str(scratch) + os.pathsep + os.environ["PATH"],
                                       CAPTURE_FOLDED_COMMANDS=str(log))
                    environment.pop("FOLDED_SNAPSHOT_REUSE_OUTPUTS", None)
                    if reuse:
                        environment["FOLDED_SNAPSHOT_REUSE_OUTPUTS"] = "true"
                    result = subprocess.run(script, env=environment, capture_output=True, text=True, timeout=30)
                    self.assertNotEqual(0, result.returncode, result.stdout + result.stderr)
                    commands = [json.loads(line) for line in log.read_text().splitlines()]
                    packs = [arguments for arguments in commands if arguments[0] == "pack"]
                    self.assertEqual(5, len(packs))
                    self.assertTrue(all(("--no-build" in arguments) == reuse for arguments in packs))
                    self.assertTrue(all(("--no-restore" in arguments) == reuse for arguments in packs))
        with mock.patch.object(product, "run_dotnet_test"), \
                mock.patch.object(product, "_build_ext_protection_component_assembly", return_value={}), \
                mock.patch.object(product.subprocess, "run") as invoke:
            product.offline(Path("unused"))
        folded = [call for call in invoke.call_args_list if call.args[0][1:3] == ["-B", "tools/folded-snapshot-compatibility/run.py"]]
        self.assertEqual(0, len(folded))

    def test_prepare_latest_dapr_1193_reuses_verified_host_binaries_or_installs_fallback(self):
        lock = json.loads((ROOT / product.LATEST_DAPR_LOCK).read_text(encoding="utf-8"))
        expected_daprd = lock["runtime"]["binarySha256"]
        expected_cli = lock["runtime"]["cliSha256"]
        with tempfile.TemporaryDirectory() as folder:
            scratch = Path(folder)
            fake_home = scratch / "home"
            host_daprd = fake_home / ".dapr/bin/daprd"
            host_cli = scratch / "bin/dapr"
            host_daprd.parent.mkdir(parents=True)
            host_cli.parent.mkdir(parents=True)
            host_daprd.write_bytes(b"host-daprd")
            host_cli.write_bytes(b"host-cli")

            def matching_hash(path):
                if path == host_daprd:
                    return expected_daprd
                if path == host_cli:
                    return expected_cli
                return None

            with mock.patch.object(product.Path, "home", return_value=fake_home), \
                    mock.patch.object(product.shutil, "which", return_value=str(host_cli)), \
                    mock.patch.object(product, "_file_sha256", side_effect=matching_hash), \
                    mock.patch.object(product.subprocess, "run") as invoke:
                daprd, cli, profile = product._prepare_latest_dapr_1193(scratch)
            self.assertEqual(str(host_daprd), daprd)
            self.assertEqual(str(host_cli), cli)
            self.assertEqual("1.19.3", profile["runtime"]["version"])
            invoke.assert_not_called()

            with mock.patch.object(product.Path, "home", return_value=fake_home), \
                    mock.patch.object(product.shutil, "which", return_value=str(host_cli)), \
                    mock.patch.object(product, "_file_sha256", return_value="0" * 64), \
                    mock.patch.object(product.subprocess, "run") as invoke:
                daprd, cli, profile = product._prepare_latest_dapr_1193(scratch)
            self.assertEqual(str(scratch / "dapr-1.19.3-tools/runtime/daprd"), daprd)
            self.assertEqual(str(scratch / "dapr-1.19.3-tools/cli/dapr"), cli)
            self.assertEqual("1.19.3", profile["runtime"]["version"])
            self.assertEqual(1, invoke.call_count)
            self.assertEqual("tools/dapr_1193_installer.py", invoke.call_args.args[0][2])

    def test_integration_runs_latest_dapr_1193_core_live_suites_only(self):
        lock = json.loads((ROOT / product.LATEST_DAPR_LOCK).read_text(encoding="utf-8"))
        with tempfile.TemporaryDirectory() as folder:
            scratch = Path(folder)
            output = scratch / "out"
            k8s_tools = scratch / "kubernetes-crypto-tools"
            k8s_tools.mkdir(parents=True)
            kind_path = k8s_tools / "kind"
            kind_path.write_bytes(b"kind-stub")
            fake_hash = mock.Mock(hexdigest=lambda: "eb244cbafcc157dff60cf68693c14c9a75c4e6e6fedaf9cd71c58117cb93e3fa")
            dotnet_calls = []
            dotnet_lock = threading.Lock()

            def record_dotnet(project, out, minimum, extra_options=(), environment=None):
                with dotnet_lock:
                    dotnet_calls.append((project, out, minimum, extra_options, environment))

            with mock.patch.object(product, "local_docker_environment", return_value={"DOCKER_HOST": "unix:///local.sock"}), \
                    mock.patch.object(product, "_prepare_latest_dapr_1193", return_value=("/opt/dapr/daprd", "/opt/dapr/dapr", lock)), \
                    mock.patch.object(product, "run_dotnet_test", side_effect=record_dotnet), \
                    mock.patch.object(product.subprocess, "run") as invoke, \
                    mock.patch.object(product.subprocess, "check_output", return_value="") as check_output, \
                    mock.patch.object(product.hashlib, "sha256", return_value=fake_hash):
                product.integration(output, scratch)

            by_out = {call[1].name: call for call in dotnet_calls}
            self.assertEqual(
                {"live-sidecar", "integration-parallelization", "payload-lifecycle", "kubernetes-crypto"},
                set(by_out),
            )
            self.assertEqual(4, len(dotnet_calls))
            order = [call[1].name for call in dotnet_calls]
            self.assertLess(order.index("live-sidecar"), order.index("integration-parallelization"))
            self.assertLess(order.index("payload-lifecycle"), order.index("kubernetes-crypto"))
            self.assertNotIn("Hexalith.EventStore.PublishedCompatibility.Tests", [call[0] for call in dotnet_calls])
            self.assertFalse(hasattr(product, "legacy_sidecar_runtime"))

            live_sidecar = by_out["live-sidecar"]
            self.assertEqual("Hexalith.EventStore.Server.LiveSidecar.Tests", live_sidecar[0])
            self.assertEqual(1, live_sidecar[2])
            self.assertEqual((), live_sidecar[3])
            self.assertEqual("1", live_sidecar[4]["HEXALITH_EVENTSTORE_RUN_PERFORMANCE_TESTS"])
            self.assertEqual("1.19.3", live_sidecar[4]["EVENTSTORE_DAPR_RUNTIME_PROFILE"])
            self.assertEqual("/opt/dapr/daprd", live_sidecar[4]["EVENTSTORE_TEST_DAPRD_PATH"])
            self.assertEqual("/opt/dapr/daprd", live_sidecar[4]["EVENTSTORE_ROUTE_CATALOG_DAPRD"])
            self.assertEqual("/opt/dapr/dapr", live_sidecar[4]["EVENTSTORE_ROUTE_CATALOG_DAPR_CLI"])

            integration_parallel = by_out["integration-parallelization"]
            self.assertEqual("Hexalith.EventStore.IntegrationTests", integration_parallel[0])
            self.assertEqual(1, integration_parallel[2])
            self.assertEqual(
                ("--filter-class", "Hexalith.EventStore.IntegrationTests.AssemblyParallelizationTests"),
                integration_parallel[3],
            )

            payload_lifecycle = by_out["payload-lifecycle"]
            self.assertEqual("Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests", payload_lifecycle[0])
            self.assertEqual(31, payload_lifecycle[2])
            self.assertEqual("1.19.3", payload_lifecycle[4]["DAPR_RUNTIME_VERSION"])
            self.assertEqual("/opt/dapr/daprd", payload_lifecycle[4]["EVENTSTORE_PAYLOAD_DAPRD"])

            kubernetes_crypto = by_out["kubernetes-crypto"]
            self.assertEqual("Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests", kubernetes_crypto[0])
            self.assertEqual(15, kubernetes_crypto[2])
            self.assertEqual(("--filter-trait", "Lane=KubernetesCrypto", "--explicit", "only"), kubernetes_crypto[3])
            self.assertEqual("/opt/dapr/daprd", kubernetes_crypto[4]["QUALIFICATION_DAPRD"])
            self.assertEqual(str(kind_path), kubernetes_crypto[4]["HEXALITH_PP_KIND"])

            check_output.assert_called_once()
            self.assertEqual([str(kind_path), "get", "clusters"], check_output.call_args.args[0])

            commands = [call.args[0] for call in invoke.call_args_list]
            self.assertIn(["docker", "pull", product.POSTGRES], commands)
            self.assertIn(["docker", "pull", product.REDIS], commands)
            self.assertIn(["docker", "pull", product.KIND_IMAGE], commands)
            for name in ("sentry", "placement", "scheduler"):
                self.assertIn(["docker", "pull", lock["images"][name]["reference"]], commands)
            self.assertFalse(any("tools/published_runtime_archives.py" in cmd for cmd in commands))
            self.assertFalse(any("tools/prepare-route-catalog-tools.py" in cmd for cmd in commands))

    def test_integration_fails_closed_when_kind_cluster_survives_cleanup(self):
        lock = json.loads((ROOT / product.LATEST_DAPR_LOCK).read_text(encoding="utf-8"))
        with tempfile.TemporaryDirectory() as folder:
            scratch = Path(folder)
            output = scratch / "out"
            k8s_tools = scratch / "kubernetes-crypto-tools"
            k8s_tools.mkdir(parents=True)
            (k8s_tools / "kind").write_bytes(b"kind-stub")
            fake_hash = mock.Mock(hexdigest=lambda: "eb244cbafcc157dff60cf68693c14c9a75c4e6e6fedaf9cd71c58117cb93e3fa")
            with mock.patch.object(product, "local_docker_environment", return_value={"DOCKER_HOST": "unix:///local.sock"}), \
                    mock.patch.object(product, "_prepare_latest_dapr_1193", return_value=("/opt/dapr/daprd", "/opt/dapr/dapr", lock)), \
                    mock.patch.object(product, "run_dotnet_test"), \
                    mock.patch.object(product.subprocess, "run"), \
                    mock.patch.object(product.subprocess, "check_output", return_value="pp-k8s-leaked\n"), \
                    mock.patch.object(product.hashlib, "sha256", return_value=fake_hash):
                with self.assertRaisesRegex(ValueError, "kind cluster survived cleanup"):
                    product.integration(output, scratch)

    def test_integration_flushes_buffered_lane_output_and_checks_kind_cleanup_on_failure(self):
        lock = json.loads((ROOT / product.LATEST_DAPR_LOCK).read_text(encoding="utf-8"))
        for clusters_output, expected_exc in (("", subprocess.CalledProcessError), ("pp-k8s-survivor\n", ValueError)):
            with self.subTest(clusters_output=clusters_output), tempfile.TemporaryDirectory() as folder:
                scratch = Path(folder)
                output = scratch / "out"
                k8s_tools = scratch / "kubernetes-crypto-tools"
                k8s_tools.mkdir(parents=True)
                kind_path = k8s_tools / "kind"
                kind_path.write_bytes(b"kind-stub")
                fake_hash = mock.Mock(hexdigest=lambda: "eb244cbafcc157dff60cf68693c14c9a75c4e6e6fedaf9cd71c58117cb93e3fa")

                def fake_run(arguments, **kwargs):
                    if "Lane=KubernetesCrypto" in arguments:
                        raise subprocess.CalledProcessError(1, arguments, output="k8s-lane-failure-canary\n")
                    return subprocess.CompletedProcess(arguments, 0, stdout="")

                stderr = io.StringIO()
                with mock.patch.object(product, "local_docker_environment", return_value={"DOCKER_HOST": "unix:///local.sock"}), \
                        mock.patch.object(product, "_prepare_latest_dapr_1193", return_value=("/opt/dapr/daprd", "/opt/dapr/dapr", lock)), \
                        mock.patch.object(product.subprocess, "run", side_effect=fake_run), \
                        mock.patch.object(product.subprocess, "check_output", return_value=clusters_output) as check_output, \
                        mock.patch.object(product.hashlib, "sha256", return_value=fake_hash), \
                        redirect_stderr(stderr):
                    with self.assertRaises(expected_exc):
                        product.integration(output, scratch)

                self.assertIn("k8s-lane-failure-canary", stderr.getvalue())
                check_output.assert_called_once()
                self.assertEqual([str(kind_path), "get", "clusters"], check_output.call_args.args[0])

    def test_integration_logs_secondary_kind_cleanup_failure_when_lane_zero_fails_first(self):
        lock = json.loads((ROOT / product.LATEST_DAPR_LOCK).read_text(encoding="utf-8"))
        with tempfile.TemporaryDirectory() as folder:
            scratch = Path(folder)
            output = scratch / "out"
            k8s_tools = scratch / "kubernetes-crypto-tools"
            k8s_tools.mkdir(parents=True)
            (k8s_tools / "kind").write_bytes(b"kind-stub")
            fake_hash = mock.Mock(hexdigest=lambda: "eb244cbafcc157dff60cf68693c14c9a75c4e6e6fedaf9cd71c58117cb93e3fa")

            def fake_run(arguments, **kwargs):
                if any("Server.LiveSidecar.Tests" in str(arg) for arg in arguments):
                    raise subprocess.CalledProcessError(1, arguments, output="lane-zero-failure-canary\n")
                return subprocess.CompletedProcess(arguments, 0, stdout="")

            stderr = io.StringIO()
            with mock.patch.object(product, "local_docker_environment", return_value={"DOCKER_HOST": "unix:///local.sock"}), \
                    mock.patch.object(product, "_prepare_latest_dapr_1193", return_value=("/opt/dapr/daprd", "/opt/dapr/dapr", lock)), \
                    mock.patch.object(product.subprocess, "run", side_effect=fake_run), \
                    mock.patch.object(product.subprocess, "check_output", return_value="pp-k8s-leaked\n"), \
                    mock.patch.object(product.hashlib, "sha256", return_value=fake_hash), \
                    redirect_stderr(stderr):
                with self.assertRaises(subprocess.CalledProcessError):
                    product.integration(output, scratch)

            captured_stderr = stderr.getvalue()
            self.assertIn("lane-zero-failure-canary", captured_stderr)
            self.assertIn("secondary concurrent failure: ValueError: A product-fixture kind cluster survived cleanup", captured_stderr)

    def test_live_scale_stage_runs_only_explicit_live_scale_lane_on_latest_dapr_1193(self):
        lock = json.loads((ROOT / product.LATEST_DAPR_LOCK).read_text(encoding="utf-8"))
        with tempfile.TemporaryDirectory() as folder:
            scratch = Path(folder)
            output = scratch / "out"
            with mock.patch.object(product, "local_docker_environment", return_value={"DOCKER_HOST": "unix:///local.sock"}), \
                    mock.patch.object(product, "_prepare_latest_dapr_1193", return_value=("/opt/dapr/daprd", "/opt/dapr/dapr", lock)), \
                    mock.patch.object(product, "run_dotnet_test") as dotnet_test, \
                    mock.patch.object(product.subprocess, "run") as invoke:
                product.live_scale(output, scratch)

            self.assertEqual(1, dotnet_test.call_count)
            args, kwargs = dotnet_test.call_args
            self.assertEqual("Hexalith.EventStore.Server.LiveSidecar.Tests", args[0])
            self.assertEqual(output / "live-scale", args[1])
            self.assertEqual(11, args[2])
            self.assertEqual(("--filter-trait", "Lane=LiveScale", "--explicit", "only"), args[3])
            self.assertEqual("1.19.3", kwargs["environment"]["EVENTSTORE_DAPR_RUNTIME_PROFILE"])
            self.assertEqual("/opt/dapr/daprd", kwargs["environment"]["EVENTSTORE_TEST_DAPRD_PATH"])
            commands = [call.args[0] for call in invoke.call_args_list]
            self.assertIn(["docker", "pull", product.REDIS], commands)
            for name in ("sentry", "placement", "scheduler"):
                self.assertIn(["docker", "pull", lock["images"][name]["reference"]], commands)
            self.assertFalse(any("tools/prepare-route-catalog-tools.py" in cmd for cmd in commands))

    def test_brokers_stage_runs_only_latest_broker_lock(self):
        with tempfile.TemporaryDirectory() as folder:
            scratch = Path(folder)
            output = scratch / "out"

            def fake_run(arguments, **kwargs):
                if "--require-production-authority" in arguments:
                    return mock.Mock(returncode=1)
                return mock.Mock(returncode=0)

            env = {
                "RUNNER_ENVIRONMENT": "github-hosted",
                "GITHUB_RUN_ID": "10",
                "GITHUB_JOB": "nightly",
                "GITHUB_RUN_ATTEMPT": "1",
                "PATH": os.environ["PATH"],
            }
            with mock.patch.dict(os.environ, env, clear=False), \
                    mock.patch.object(product.subprocess, "check_output", return_value="daemon-1"), \
                    mock.patch.object(product.subprocess, "run", side_effect=fake_run) as invoke:
                product.brokers(output, scratch)

            commands = [call.args[0] for call in invoke.call_args_list]
            self.assertEqual(4, len(commands))
            self.assertTrue(any("deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json" in cmd for cmd in commands))
            self.assertFalse(any("deploy/dapr/qualification/runtime-lock.json" in cmd for cmd in commands))
            self.assertFalse(any("deploy/dapr/qualification/runtime-lock-1.19.1.json" in cmd for cmd in commands))
            expected_platform_config = str(product.ROOT / "references/Hexalith.Platform" / product.LATEST_BROKER_PLATFORM_CONFIG)
            qualify_cmd = commands[1]
            self.assertIn("--brokers", qualify_cmd)
            self.assertEqual("kafka", qualify_cmd[qualify_cmd.index("--brokers") + 1])
            self.assertIn("--platform-config", qualify_cmd)
            self.assertEqual(expected_platform_config, qualify_cmd[qualify_cmd.index("--platform-config") + 1])
            for validate_cmd in commands[2:]:
                self.assertIn("--platform-config", validate_cmd)
                self.assertEqual(expected_platform_config, validate_cmd[validate_cmd.index("--platform-config") + 1])

    def test_brokers_stage_rejects_missing_or_mismatched_pinned_platform_config(self):
        env = {
            "RUNNER_ENVIRONMENT": "github-hosted",
            "GITHUB_RUN_ID": "10",
            "GITHUB_JOB": "nightly",
            "GITHUB_RUN_ATTEMPT": "1",
            "PATH": os.environ["PATH"],
        }
        with tempfile.TemporaryDirectory() as folder:
            base = Path(folder)
            fake_root = base / "eventstore"
            fake_root.mkdir()
            ambient_platform = base / "platform" / product.LATEST_BROKER_PLATFORM_CONFIG
            ambient_platform.parent.mkdir(parents=True)
            ambient_platform.write_bytes((ROOT / "references/Hexalith.Platform" / product.LATEST_BROKER_PLATFORM_CONFIG).read_bytes())
            scratch = base / "scratch"
            scratch.mkdir()
            output = base / "out"

            with mock.patch.object(product, "ROOT", fake_root), \
                    mock.patch.dict(os.environ, env, clear=False), \
                    mock.patch.object(product.subprocess, "check_output", return_value="daemon-1"), \
                    mock.patch.object(product.subprocess, "run") as invoke:
                with self.assertRaisesRegex(ValueError, "Expected pinned Platform broker configuration"):
                    product.brokers(output, scratch)
                invoke.assert_not_called()

            pinned_config = fake_root / "references/Hexalith.Platform" / product.LATEST_BROKER_PLATFORM_CONFIG
            pinned_config.parent.mkdir(parents=True)
            pinned_config.write_text('{"schemaVersion": 1}\n', encoding="utf-8")

            with mock.patch.object(product, "ROOT", fake_root), \
                    mock.patch.dict(os.environ, env, clear=False), \
                    mock.patch.object(product.subprocess, "check_output", return_value="daemon-1"), \
                    mock.patch.object(product.subprocess, "run") as invoke:
                with self.assertRaisesRegex(ValueError, "checksum mismatch"):
                    product.brokers(output, scratch)
                invoke.assert_not_called()

    def test_nightly_shards_run_all_product_checks_once_with_isolated_results(self):
        shards = json.loads((ROOT / ".github/actions/nightly/shards.json").read_text())
        self.assertCountEqual(shards, ["brokers", "buffered", "streamed", "projections"])
        with tempfile.TemporaryDirectory() as folder:
            scratch = Path(folder)
            output = scratch / "nightly"
            with mock.patch.object(product, "brokers") as brokers, \
                    mock.patch.object(product, "_normalize_local_docker"), \
                    mock.patch.object(product, "_prepare_latest_dapr_1193",
                                      return_value=("daprd", "dapr", {"runtime": {"version": "1.19.3"}})), \
                    mock.patch.object(product, "_pull_route_catalog_images"), \
                    mock.patch.object(product, "run_dotnet_test") as run:
                for shard in shards:
                    with mock.patch.dict(os.environ, HEXALITH_NIGHTLY_SHARD=shard,
                                         HEXALITH_NIGHTLY_SHARD_COUNT=str(len(shards))):
                        product.nightly(output, scratch)
            brokers.assert_called_once_with(output / "brokers", scratch / "brokers")
            groups = {call.args[1].parent.name: call.args for call in run.call_args_list}
            self.assertEqual(3, run.call_count)
            self.assertEqual({"buffered": 2, "streamed": 2, "projections": 7},
                             {group: args[2] for group, args in groups.items()})
            for group, args in groups.items():
                self.assertEqual(("--explicit", "only"), args[3][-2:])
                if group == "projections":
                    self.assertEqual(("--filter-trait", "Lane=LiveScale", "--filter-not-trait",
                                      "DispatcherOwner=buffered", "DispatcherOwner=streamed"), args[3][:-2])
                else:
                    self.assertEqual(("--filter-trait", "DispatcherOwner=" + group), args[3][:-2])

    def test_invalid_or_incomplete_nightly_matrix_cannot_pass(self):
        for shard, count in (("other", "4"), ("brokers", "3"), ("buffered", ""), ("", "4")):
            with self.subTest(shard=shard), mock.patch.dict(os.environ, HEXALITH_NIGHTLY_SHARD=shard,
                                                           HEXALITH_NIGHTLY_SHARD_COUNT=count):
                with self.assertRaisesRegex(ValueError, "nightly shard"):
                    product.nightly(ROOT, ROOT)

    def test_nightly_stage_runs_brokers_and_live_scale(self):
        with tempfile.TemporaryDirectory() as folder:
            scratch = Path(folder)
            output = scratch / "nightly"
            order = []
            with mock.patch.object(product, "brokers", side_effect=lambda o, s: order.append(("brokers", o, s))), \
                    mock.patch.object(product, "live_scale", side_effect=lambda o, s: order.append(("live-scale", o, s))):
                product.nightly(output, scratch)

            self.assertEqual(
                [
                    ("brokers", output / "brokers", scratch / "brokers"),
                    ("live-scale", output / "live-scale", scratch / "live-scale"),
                ],
                order,
            )


class AzureRequestTests(unittest.TestCase):
    def environment(self, **changes):
        # Exact PascalCase schema from AzureLiveAuthority/AzureCustodyReceipt.
        # These are offline test bytes; every service command is mocked below.
        now = datetime.now(timezone.utc)
        binding = {"SourceSha": "b" * 40, "ResourceIdSha256": "1" * 64,
                   "IdentityIdSha256": "2" * 64, "NetworkIdSha256": "3" * 64, "Region": "westeurope"}
        custody = json.dumps({**binding, "ResourceType": "Microsoft.KeyVault/vaults", "Sku": "Premium",
                              "ProviderGenerated": True, "NonExportable": True, "KeyType": "RSA-HSM", "KeySize": 3072,
                              "PurgeProtection": True, "RetentionDays": 90, "PrivateEndpoint": True, "PrivateDnsVerified": True,
                              "PublicNetworkAccess": "Disabled", "TrustedServiceBypass": False,
                              "RuntimeRole": "Key Vault Crypto Service Encryption User", "KeyScopedRuntimeRole": True,
                              "SeparateProvisioningIdentity": True, "DiagnosticSinkSha256": "4" * 64,
                              "ObservedAtUtc": now.isoformat()}).encode()
        vault = "https://offline-fixture.vault.azure.net"
        document = {**binding, "Owner": "offline-test", "ExpiresAtUtc": (now + timedelta(hours=1)).isoformat(),
                    "VaultUri": vault, "KeyName": "offline-fixture",
                    "ManagedIdentityClientId": "11111111-1111-1111-1111-111111111111",
                    "DeniedManagedIdentityClientId": "22222222-2222-2222-2222-222222222222",
                    **{name: f"{vault}/keys/offline-fixture/{index:032x}" for index, name in enumerate(
                        ("InitialVersion", "RotationVersion", "DisabledVersion", "ExpiredVersion", "MissingVersion"), 1)},
                    "ExceptionDigest": "fcf861aa3ba5d723ca589a8ac8a2a31c54a972fe96a28ec71db69e560ecc2394",
                    "CorrectionDigest": "360da00f91d3134054e4ec3f18c0b96921a36911a89d5935e7d59409634ca07e",
                    "DiagnosticPolicyDigest": "a0a746aeab4de17c1b1b95cfa37fbf42a119e29af0c7354fe174d09512b389d9",
                    "CorrelationSupplementDigest": "4d84b1e303e41d97cca80d0259f1a28fb461e6b86a10e8c9269a90ae08e85feb",
                    "Operations": ["get-key", "wrapkey", "unwrapkey", "isolated-dapr-persistence", "engine-rewrap",
                                   "read-only-rollback", "cleanup-isolated-dapr", "retain-all-azure-keys"],
                    "Faults": ["401", "403", "404", "disabled", "expired", "429", "timeout", "dns", "5xx",
                               "cancellation", "breaker", "lost-wrap-response"],
                    "FaultWindows": [{"Fault": fault, "NotBeforeUtc": (now + timedelta(minutes=10 + index * 4)).isoformat(),
                                      "NotAfterUtc": (now + timedelta(minutes=12 + index * 4)).isoformat()}
                                     for index, fault in enumerate(("429", "5xx", "timeout", "dns"))],
                    "CustodyReceiptSha256": hashlib.sha256(custody).hexdigest(), **changes}
        authority = json.dumps(document)
        return {"PAYLOAD_AZURE_AUTHORITY_JSON": authority, "PAYLOAD_AZURE_CUSTODY_JSON": custody.decode(),
                "QUALIFICATION_SOURCE_SHA": "b" * 40, "QUALIFICATION_AUTHORITY_SHA256": hashlib.sha256(authority.encode()).hexdigest()}

    def test_valid_pascalcase_request_reaches_only_mocked_services_and_cleans_private_files(self):
        environment = self.environment()
        real_read, real_hash = Path.read_bytes, hashlib.sha256
        retained = []
        def read(path):
            return b"offline-runtime" if path.parts[-3:] == (".dapr", "bin", "daprd") else real_read(path)
        def digest(value):
            if value == b"offline-runtime":
                return mock.Mock(hexdigest=lambda: "e988a6f53abec017fc9ebcb4f89de9bed11bce005eb49bd8e85e8d3d6adbf488")
            return real_hash(value)
        def service(command, *, env, **_):
            policy, custody = (Path(env[name]) for name in ("HEXALITH_PAYLOAD_AZURE_AUTHORITY", "HEXALITH_PAYLOAD_AZURE_CUSTODY_RECEIPT"))
            self.assertEqual(environment["PAYLOAD_AZURE_AUTHORITY_JSON"].encode(), policy.read_bytes())
            self.assertEqual(environment["PAYLOAD_AZURE_CUSTODY_JSON"].encode(), custody.read_bytes())
            self.assertEqual(0o600, policy.stat().st_mode & 0o777)
            self.assertEqual(0o600, custody.stat().st_mode & 0o777)
            self.assertNotIn("PAYLOAD_AZURE_AUTHORITY_JSON", env)
            self.assertNotIn("PAYLOAD_AZURE_CUSTODY_JSON", env)
            retained.append((command, env.get("HEXALITH_PAYLOAD_AZURE_PHASE"), policy, custody))
        with mock.patch.dict(os.environ, environment), mock.patch.object(Path, "read_bytes", read), \
                mock.patch.object(azure.hashlib, "sha256", side_effect=digest), \
                mock.patch.object(azure.subprocess, "check_output", side_effect=["b" * 40, "1.18.7"]), \
                mock.patch.object(azure.subprocess, "run", side_effect=service):
            self.assertEqual(0, azure.main())
        self.assertEqual(3, len(retained))
        self.assertEqual(["healthy", "prepared-faults"], [row[1] for row in retained[1:]])
        self.assertTrue(all("--no-build" in row[0] for row in retained[1:]))
        self.assertTrue(all(not path.exists() for row in retained for path in row[2:]))

    def test_camelcase_aliases_are_incompatible_with_the_unchanged_closed_csharp_schema(self):
        environment = self.environment()
        document = json.loads(environment["PAYLOAD_AZURE_AUTHORITY_JSON"])
        document["sourceSha"] = document.pop("SourceSha")
        value = json.dumps(document)
        environment.update(PAYLOAD_AZURE_AUTHORITY_JSON=value, QUALIFICATION_AUTHORITY_SHA256=hashlib.sha256(value.encode()).hexdigest())
        with self.assertRaises(ValueError):
            azure.validate_request(environment, "b" * 40)

    def test_missing_authority_never_starts_service_commands(self):
        with mock.patch.dict("os.environ", {}, clear=True), mock.patch.object(azure.subprocess, "check_output", return_value="b" * 40), \
                mock.patch.object(azure.subprocess, "run") as service:
            with self.assertRaisesRegex(ValueError, "separately supplied"):
                azure.main()
            service.assert_not_called()

    def test_expiry_source_and_custody_fail_before_any_service_command(self):
        for changed in ({"SourceSha": "c" * 40}, {"ExpiresAtUtc": (datetime.now(timezone.utc) - timedelta(seconds=1)).isoformat()},
                        {"ExpiresAtUtc": (datetime.now(timezone.utc) + timedelta(days=2)).isoformat()},
                        {"CustodyReceiptSha256": "d" * 64}):
            with self.subTest(changed=changed), self.assertRaises(ValueError):
                azure.validate_request(self.environment(**changed), "b" * 40)

    def test_wrong_digest_and_duplicate_fields_fail_closed(self):
        environment = self.environment()
        environment["QUALIFICATION_AUTHORITY_SHA256"] = "0" * 64
        with self.assertRaises(ValueError):
            azure.validate_request(environment, "b" * 40)
        environment = self.environment()
        value = '{"Owner":"duplicate",' + environment["PAYLOAD_AZURE_AUTHORITY_JSON"][1:]
        environment.update(PAYLOAD_AZURE_AUTHORITY_JSON=value, QUALIFICATION_AUTHORITY_SHA256=hashlib.sha256(value.encode()).hexdigest())
        with self.assertRaisesRegex(ValueError, "Duplicate"):
            azure.validate_request(environment, "b" * 40)


if __name__ == "__main__":
    unittest.main()
