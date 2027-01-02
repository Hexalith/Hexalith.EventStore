#!/usr/bin/env python3
"""Retained product checks using the single shared package-mode Release build."""

from __future__ import annotations

import argparse
from concurrent.futures import Future, ThreadPoolExecutor, wait
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import threading

from legacy_sidecar_runtime import local_docker_environment


ROOT = Path(__file__).resolve().parents[1]
POSTGRES = "postgres@sha256:a02db8cac496f15b094798a38254f14d6e00741f709360e5e00bb6668ea31636"
REDIS = "redis@sha256:c35b83ce044bb6d148c484d36e059ad28e02d5714ba6731fb55b6421e2ed0ccf"
KIND_IMAGE = "kindest/node:v1.35.0@sha256:452d707d4862f52530247495d180205e029056831160e22870e37e3f6c1ac31f"
KIND_SHA256 = "eb244cbafcc157dff60cf68693c14c9a75c4e6e6fedaf9cd71c58117cb93e3fa"
LATEST_DAPR_LOCK = "deploy/dapr/qualification/runtime-lock-1.19.3.json"
LATEST_BROKER_LOCK = "runtime-lock-1.19.2-kafka-only-v2.json"
LATEST_BROKER_PLATFORM_CONFIG = "docs/implementation/story-4-17-kafka-phase-a.json"
LATEST_BROKER_PLATFORM_CONFIG_SHA256 = "f715a06e23a79d43f6819bf65d11a68703a03ea0ca75befcb9b99573d32b7fca"
OFFLINE_PYTHON_WORKERS = 2
OFFLINE_CONSUMER_WORKERS = 4
OFFLINE_PRIORITY_UNIT_TESTS = ("test_dapr_phase_b_rehearsal.py",)
OFFLINE_PRIORITY_EXT_MODULES = (
    "test_ext_protection_1_loop7_installation.py",
    "test_ext_protection_1_cross_language.py",
)
_OUTPUT_LOCK = threading.Lock()
UNIT_TEST_PATTERNS = (
    "test_release_package_contract.py",
    "test_package_consumer_environment.py",
    "test_ext_protection_1*.py",
    "test_dapr_phase_b_rehearsal.py",
    "test_route_catalog_ci_tools.py",
    "test_qualify_internal_actor_admission.py",
    "test_run_actor_admission_runtime.py",
    "test_actor_admission_diagnostics.py",
    "test_dapr_broker_execution_profile.py",
    "test_profile_bridge_build.py",
    "test_managed_product_fixtures.py",
    "test_install_dapr_1193_tools.py",
)


def _run_buffered(
    command: list[str],
    *,
    cwd: Path = ROOT,
    env: dict[str, str] | None = None,
) -> None:
    try:
        completed = subprocess.run(
            command,
            cwd=cwd,
            env=env,
            check=True,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            text=True,
        )
    except subprocess.CalledProcessError as error:
        output = error.output
        if isinstance(output, str) and output:
            with _OUTPUT_LOCK:
                print(output, end="" if output.endswith("\n") else "\n", file=sys.stderr, flush=True)
        raise
    output = getattr(completed, "stdout", None)
    if isinstance(output, str) and output:
        with _OUTPUT_LOCK:
            print(output, end="" if output.endswith("\n") else "\n", flush=True)


def _wait_all_raise_first(futures: list[Future[object]]) -> None:
    wait(futures)
    first_error: BaseException | None = None
    secondary_errors: list[BaseException] = []
    for future in futures:
        error = future.exception()
        if error is not None:
            if first_error is None:
                first_error = error
            else:
                secondary_errors.append(error)
    if secondary_errors:
        with _OUTPUT_LOCK:
            for error in secondary_errors:
                print(
                    f"ci-product-checks: secondary concurrent failure: {type(error).__name__}: {error}",
                    file=sys.stderr,
                    flush=True,
                )
    if first_error is not None:
        raise first_error


def run_dotnet_test(
    project: str,
    output: Path,
    minimum: int,
    extra_options: tuple[str, ...] = (),
    environment: dict[str, str] | None = None,
) -> None:
    _run_buffered(
        [
            "dotnet", "test",
            "--project", f"tests/{project}/{project}.csproj",
            "--no-build", "--no-restore",
            "--configuration", "Release",
            "-p:UseHexalithProjectReferences=false",
            "--fail-skips", "on",
            "--minimum-expected-tests", str(minimum),
            "--results-directory", str(output),
            "--report-xunit-trx",
            *extra_options,
        ],
        cwd=ROOT,
        env=environment,
    )


def _build_ext_protection_component_assembly(scratch: Path) -> dict[str, str]:
    configuration = os.environ.get("EXT_PROTECTION_INTEROP_CONFIGURATION", "Release")
    project_references = os.environ.get("EXT_PROTECTION_INTEROP_PROJECT_REFERENCES", "false")
    if configuration not in ("Debug", "Release") or project_references not in ("true", "false"):
        raise ValueError("Invalid offline interop build configuration")
    if configuration != "Release" or project_references != "false":
        raise ValueError("Offline product checks require Release assets and package references")

    platform = ROOT / "references/Hexalith.Platform"
    project = platform / "tests/Hexalith.Platform.Protection.Tests/Hexalith.Platform.Protection.Tests.csproj"
    if not project.is_file():
        platform = ROOT.parent / "platform"
        project = platform / "tests/Hexalith.Platform.Protection.Tests/Hexalith.Platform.Protection.Tests.csproj"

    output_dir = scratch / "ext-protection-component"
    argv = [
        "dotnet", "build", str(project),
        "-c", configuration,
        "-m:2",
        "-p:UseHexalithProjectReferences=" + project_references,
        "-p:HexalithEventStoreRoot=" + str(ROOT),
        "-p:OutputPath=" + str(output_dir) + "/",
        "-p:AppendTargetFrameworkToOutputPath=false",
        "-p:CustomAfterMicrosoftCommonProps=" + str(ROOT / "tools/tests/ext_protection_component_runtime.props"),
        "-p:GeneratePackageOnBuild=false",
        "-p:RunAnalyzers=false",
        "-nodeReuse:false",
    ]
    build_env = os.environ.copy()
    build_env.setdefault("DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER", "1")
    build_env.setdefault("MSBUILDDISABLENODEREUSE", "1")
    _run_buffered(argv, cwd=platform, env=build_env)
    assembly = (output_dir / "Hexalith.Platform.Protection.Tests.dll").resolve()
    digest = _file_sha256(assembly)
    if digest is None:
        raise ValueError(f"Expected prebuilt Platform protection test assembly at {assembly}")

    env = os.environ.copy()
    env["EXT_PROTECTION_INTEROP_CONFIGURATION"] = configuration
    env["EXT_PROTECTION_INTEROP_PROJECT_REFERENCES"] = project_references
    for prefix in ("LOOP7", "SNAPSHOT", "P13", "P34"):
        env[f"EXT_PROTECTION_{prefix}_COMPONENT_ASSEMBLY"] = str(assembly)
        env[f"EXT_PROTECTION_{prefix}_COMPONENT_SHA256"] = digest
    return env


def _expand_unit_test_patterns() -> tuple[list[str], list[str]]:
    other_patterns: list[str] = []
    ext_modules: list[str] = []
    tests_dir = ROOT / "tools/tests"
    for pattern in UNIT_TEST_PATTERNS:
        if pattern == "test_ext_protection_1*.py":
            matched = sorted(path.name for path in tests_dir.glob(pattern))
            if not matched:
                raise ValueError(f"Expected at least one test module matching {pattern}")
            ext_modules.extend(matched)
        else:
            other_patterns.append(pattern)
    priority = [pattern for pattern in OFFLINE_PRIORITY_UNIT_TESTS if pattern in other_patterns]
    remaining = [pattern for pattern in other_patterns if pattern not in priority]
    priority_ext = [module for module in OFFLINE_PRIORITY_EXT_MODULES if module in ext_modules]
    remaining_ext = [module for module in ext_modules if module not in priority_ext]
    return [*priority, *remaining], [*priority_ext, *remaining_ext]


def offline(output: Path) -> None:
    other_patterns, ext_modules = _expand_unit_test_patterns()

    def _run_dotnet_lane() -> None:
        # The live project's offline schema class never receives Azure switches or secrets.
        run_dotnet_test(
            "Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests",
            output / "azure-schema",
            15,
            ("--filter-class", "Hexalith.EventStore.PayloadProtection.AzureKeyVault.LiveTests.AzureIdentityAuthoritySchemaTests"),
        )
        run_dotnet_test("Hexalith.EventStore.PayloadProtection.Tests", output / "payload", 324)
        run_dotnet_test(
            "Hexalith.EventStore.PayloadProtection.Tests",
            output / "payload-invariant",
            1,
            ("--filter-method", "Hexalith.EventStore.PayloadProtection.Tests.AadPathTests.V029_InertPlatformNormalizer_FailsClosedThroughCoreWriteSeams"),
            environment=dict(os.environ, DOTNET_SYSTEM_GLOBALIZATION_INVARIANT="1"),
        )

    def _run_python_lane(scratch: Path) -> None:
        def _run_unittest(pattern: str, env: dict[str, str] | None) -> None:
            _run_buffered(
                [sys.executable, "-B", "-m", "unittest", "discover", "-s", "tools/tests", "-p", pattern],
                cwd=ROOT,
                env=env,
            )

        with ThreadPoolExecutor(max_workers=OFFLINE_PYTHON_WORKERS) as pool:
            # Schedule the longest standalone Python suite onto worker 1 immediately while
            # worker 2 builds the Platform protection assembly and runs remaining modules.
            priority_futures: list[Future[object]] = []
            remaining_patterns = other_patterns
            if other_patterns and other_patterns[0] in OFFLINE_PRIORITY_UNIT_TESTS:
                priority_futures.append(pool.submit(_run_unittest, other_patterns[0], None))
                remaining_patterns = other_patterns[1:]
            build_future = pool.submit(_build_ext_protection_component_assembly, scratch)
            other_futures: list[Future[object]] = [
                *priority_futures,
                *(pool.submit(_run_unittest, pattern, None) for pattern in remaining_patterns),
            ]
            wait([build_future])
            if build_future.exception() is not None:
                _wait_all_raise_first([build_future, *other_futures])
            ext_protection_env = build_future.result()
            ext_futures: list[Future[object]] = [
                pool.submit(_run_unittest, module, ext_protection_env) for module in ext_modules
            ]
            _wait_all_raise_first([*other_futures, *ext_futures])

    def _run_packaging_lane(scratch: Path) -> None:
        packages = scratch / "packages"
        _run_buffered(
            [sys.executable, "-B", "scripts/pack-release-packages.py", str(packages), "999.0.0-ci-test", "--no-build"],
            cwd=ROOT,
        )
        _run_buffered(
            [sys.executable, "-B", "scripts/validate-nuget-packages.py", str(packages)],
            cwd=ROOT,
        )
        # The DomainService consumer executes the hosted checkpointed-process proof.
        consumer_env = dict(os.environ, EVENTSTORE_CONSUMER_VALIDATION_WORKERS=str(OFFLINE_CONSUMER_WORKERS))
        _run_buffered(
            [sys.executable, "-B", "scripts/validate-consumer-package-references.py", str(packages)],
            cwd=ROOT,
            env=consumer_env,
        )

    with tempfile.TemporaryDirectory(prefix="eventstore-package-checks-") as temporary:
        scratch = Path(temporary)
        with ThreadPoolExecutor(max_workers=3) as executor:
            futures: list[Future[object]] = [
                executor.submit(_run_dotnet_lane),
                executor.submit(_run_python_lane, scratch),
                executor.submit(_run_packaging_lane, scratch),
            ]
            _wait_all_raise_first(futures)


def _normalize_local_docker() -> None:
    # Each live stage runs in a dedicated process. Normalize its inherited Docker
    # selection once so every child, including fixture-owned tools, sees it.
    docker_env = local_docker_environment()
    os.environ.pop("DOCKER_CONTEXT", None)
    os.environ.pop("DOCKER_TLS_VERIFY", None)
    os.environ.pop("DOCKER_CERT_PATH", None)
    os.environ["DOCKER_HOST"] = docker_env["DOCKER_HOST"]


def _file_sha256(path: Path) -> str | None:
    if not path.is_file():
        return None
    return hashlib.sha256(path.read_bytes()).hexdigest()


def _prepare_latest_dapr_1193(scratch: Path) -> tuple[str, str, dict]:
    profile = json.loads((ROOT / LATEST_DAPR_LOCK).read_text(encoding="utf-8"))
    expected_daprd = profile["runtime"]["binarySha256"]
    expected_cli = profile["runtime"]["cliSha256"]

    host_daprd = Path.home() / ".dapr/bin/daprd"
    host_cli_raw = shutil.which("dapr")
    host_cli = Path(host_cli_raw) if host_cli_raw else None
    if _file_sha256(host_daprd) == expected_daprd and host_cli is not None and _file_sha256(host_cli) == expected_cli:
        return str(host_daprd), str(host_cli), profile

    destination = scratch / "dapr-1.19.3-tools"
    _run_buffered(
        [sys.executable, "-B", "tools/dapr_1193_installer.py", "--profile", LATEST_DAPR_LOCK, "--destination", str(destination)],
        cwd=ROOT,
    )
    return str(destination / "runtime/daprd"), str(destination / "cli/dapr"), profile


def _pull_docker_image(image: str) -> None:
    _run_buffered(["docker", "pull", image], cwd=ROOT)


def _pull_route_catalog_images(profile: dict) -> None:
    images = (*(profile["images"][name]["reference"] for name in ("sentry", "placement", "scheduler")), REDIS)
    with ThreadPoolExecutor(max_workers=len(images)) as executor:
        futures: list[Future[object]] = [executor.submit(_pull_docker_image, image) for image in images]
        _wait_all_raise_first(futures)


def _prepare_kind(scratch: Path) -> Path:
    destination = scratch / "kubernetes-crypto-tools"
    destination.mkdir(parents=True, exist_ok=True)
    # Fetch the pinned kind executable only inside this owned fixture directory.
    kind_path = destination / "kind"
    _run_buffered(
        [
            "curl", "--fail", "--location", "--silent", "--show-error",
            "--output", str(kind_path),
            "https://github.com/kubernetes-sigs/kind/releases/download/v0.31.0/kind-linux-amd64",
        ],
        cwd=ROOT,
    )
    if hashlib.sha256(kind_path.read_bytes()).hexdigest() != KIND_SHA256:
        raise ValueError("kind 0.31.0 checksum mismatch")
    kind_path.chmod(0o755)
    return kind_path


def integration(output: Path, job_tmp: Path | None = None) -> None:
    _normalize_local_docker()
    scratch = job_tmp if job_tmp is not None else Path(os.environ.get("TMPDIR") or tempfile.gettempdir())

    with ThreadPoolExecutor(max_workers=6) as prep_pool:
        dapr_future = prep_pool.submit(_prepare_latest_dapr_1193, scratch)
        kind_future = prep_pool.submit(_prepare_kind, scratch)
        pull_futures: list[Future[object]] = [
            prep_pool.submit(_pull_docker_image, image)
            for image in (POSTGRES, REDIS, KIND_IMAGE)
        ]
        wait([dapr_future])
        if dapr_future.exception() is not None:
            _wait_all_raise_first([dapr_future, kind_future, *pull_futures])
        daprd_1193, dapr_cli, profile_1193 = dapr_future.result()
        route_futures: list[Future[object]] = [
            prep_pool.submit(_pull_docker_image, profile_1193["images"][name]["reference"])
            for name in ("sentry", "placement", "scheduler")
        ]
        _wait_all_raise_first([kind_future, *pull_futures, *route_futures])
        kind_path = kind_future.result()

    runtime_version = profile_1193["runtime"]["version"]

    base_env = dict(
        os.environ,
        TMPDIR=str(scratch),
        TMP=str(scratch),
        TEMP=str(scratch),
        EVENTSTORE_DAPR_RUNTIME_PROFILE=runtime_version,
        EVENTSTORE_TEST_DAPRD_PATH=daprd_1193,
        EVENTSTORE_ROUTE_CATALOG_DAPRD=daprd_1193,
        EVENTSTORE_ROUTE_CATALOG_DAPR_CLI=dapr_cli,
        EVENTSTORE_PAYLOAD_DAPRD=daprd_1193,
        DAPR_RUNTIME_VERSION=runtime_version,
    )
    k8s_env = dict(
        base_env,
        QUALIFICATION_DAPRD=daprd_1193,
        HEXALITH_PP_KIND=str(kind_path),
    )

    def _run_server_and_integration_lane() -> None:
        run_dotnet_test(
            "Hexalith.EventStore.Server.LiveSidecar.Tests",
            output / "live-sidecar",
            1,
            environment=dict(base_env, HEXALITH_EVENTSTORE_RUN_PERFORMANCE_TESTS="1"),
        )
        run_dotnet_test(
            "Hexalith.EventStore.IntegrationTests",
            output / "integration-parallelization",
            1,
            ("--filter-class", "Hexalith.EventStore.IntegrationTests.AssemblyParallelizationTests"),
        )

    def _run_payload_and_k8s_lane() -> None:
        run_dotnet_test(
            "Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests",
            output / "payload-lifecycle",
            31,
            environment=base_env,
        )
        try:
            run_dotnet_test(
                "Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests",
                output / "kubernetes-crypto",
                15,
                ("--filter-trait", "Lane=KubernetesCrypto", "--explicit", "only"),
                environment=k8s_env,
            )
        finally:
            clusters = subprocess.check_output([str(kind_path), "get", "clusters"], text=True, env=k8s_env)
            if any(name.startswith("pp-k8s-") for name in clusters.splitlines()):
                raise ValueError("A product-fixture kind cluster survived cleanup")

    with ThreadPoolExecutor(max_workers=2) as executor:
        lane_futures: list[Future[object]] = [
            executor.submit(_run_server_and_integration_lane),
            executor.submit(_run_payload_and_k8s_lane),
        ]
        _wait_all_raise_first(lane_futures)


# Every explicit LiveScale test without a dedicated owner stays in the remainder.
LIVE_SCALE_GROUPS = {
    "buffered": (2, ("--filter-trait", "DispatcherOwner=buffered")),
    "streamed": (2, ("--filter-trait", "DispatcherOwner=streamed")),
    "projections": (7, ("--filter-trait", "Lane=LiveScale", "--filter-not-trait",
                        "DispatcherOwner=buffered", "DispatcherOwner=streamed")),
}


def live_scale(output: Path, job_tmp: Path | None = None, *, group: str = "") -> None:
    minimum, filters = LIVE_SCALE_GROUPS[group] if group else (11, ("--filter-trait", "Lane=LiveScale"))
    _normalize_local_docker()
    scratch = job_tmp if job_tmp is not None else Path(os.environ["TMPDIR"])
    daprd_1193, dapr_cli, profile_1193 = _prepare_latest_dapr_1193(scratch)
    _pull_route_catalog_images(profile_1193)
    runtime_version = profile_1193["runtime"]["version"]

    sidecar_env = dict(
        os.environ,
        TMPDIR=str(scratch),
        TMP=str(scratch),
        TEMP=str(scratch),
        EVENTSTORE_DAPR_RUNTIME_PROFILE=runtime_version,
        EVENTSTORE_TEST_DAPRD_PATH=daprd_1193,
        EVENTSTORE_ROUTE_CATALOG_DAPRD=daprd_1193,
        EVENTSTORE_ROUTE_CATALOG_DAPR_CLI=dapr_cli,
        EVENTSTORE_PAYLOAD_DAPRD=daprd_1193,
        DAPR_RUNTIME_VERSION=runtime_version,
    )
    run_dotnet_test(
        "Hexalith.EventStore.Server.LiveSidecar.Tests",
        output / "live-scale",
        minimum,
        (*filters, "--explicit", "only"),
        environment=sidecar_env,
    )


def brokers(output: Path, job_tmp: Path | None = None) -> None:
    if os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted":
        raise ValueError("Broker qualification requires an exclusive disposable hosted worker")
    endpoint = "unix://" + str(Path("/var/run/docker.sock").resolve())
    daemon = subprocess.check_output(["docker", "--host", endpoint, "info", "--format", "{{.ID}}"], text=True).strip()
    scratch = job_tmp if job_tmp is not None else Path(os.environ["TMPDIR"])
    lease = scratch / "exclusive-worker.json"
    lease.write_text(
        json.dumps({
            "exclusive": True,
            "endpoint": endpoint,
            "daemonId": daemon,
            "workerId": "-".join(os.environ[key] for key in ("GITHUB_RUN_ID", "GITHUB_JOB", "GITHUB_RUN_ATTEMPT")),
        }),
        encoding="utf-8",
    )
    profile = "deploy/dapr/qualification/" + LATEST_BROKER_LOCK
    platform_config = ROOT / "references/Hexalith.Platform" / LATEST_BROKER_PLATFORM_CONFIG
    if not platform_config.is_file():
        raise ValueError(f"Expected pinned Platform broker configuration at {platform_config}")
    if _file_sha256(platform_config) != LATEST_BROKER_PLATFORM_CONFIG_SHA256:
        raise ValueError(f"Pinned Platform broker configuration checksum mismatch at {platform_config}")
    destination = scratch / LATEST_BROKER_LOCK.removesuffix(".json")
    subprocess.run(
        [sys.executable, "-B", "tools/dapr_qualification_installer.py", "--profile", profile, "--destination", str(destination)],
        cwd=ROOT,
        check=True,
    )
    broker_env = dict(
        os.environ,
        TMPDIR=str(scratch),
        TMP=str(scratch),
        TEMP=str(scratch),
        QUALIFICATION_DAPRD=str(destination / "runtime/daprd"),
        PATH=str(destination / "cli") + os.pathsep + os.environ["PATH"],
    )
    packet = output / LATEST_BROKER_LOCK.removesuffix(".json")
    subprocess.run(
        [
            sys.executable, "-B", "tools/qualify-dapr-brokers.py",
            "--profile", profile,
            "--exclusive-worker", str(lease),
            "--brokers", "kafka",
            "--platform-config", str(platform_config),
            "--output", str(packet),
        ],
        cwd=ROOT,
        env=broker_env,
        check=True,
    )
    subprocess.run(
        [
            sys.executable, "-B", "tools/validate-dapr-broker-qualification.py",
            str(packet),
            "--platform-config", str(platform_config),
        ],
        cwd=ROOT,
        env=broker_env,
        check=True,
    )
    # A technical pass never manufactures production authority.
    result = subprocess.run(
        [
            sys.executable, "-B", "tools/validate-dapr-broker-qualification.py",
            str(packet),
            "--platform-config", str(platform_config),
            "--require-production-authority",
        ],
        cwd=ROOT,
        env=broker_env,
        check=False,
    )
    if result.returncode != 1:
        raise ValueError("Broker packet must retain its non-authorizing production-ineligible posture")


def nightly(output: Path, job_tmp: Path | None = None) -> None:
    scratch = job_tmp if job_tmp is not None else Path(os.environ["TMPDIR"])
    shard = os.environ.get("HEXALITH_NIGHTLY_SHARD", "")
    count = os.environ.get("HEXALITH_NIGHTLY_SHARD_COUNT", "1")
    expected = {"brokers", *LIVE_SCALE_GROUPS}
    if shard:
        if shard not in expected or count != str(len(expected)):
            raise ValueError("Expected one of four nightly shards: " + ", ".join(sorted(expected)))
        stages = (shard,)
    else:
        # Older Builds releases invoke the complete hook.
        if count != "1":
            raise ValueError("Missing nightly shard name for a partitioned run")
        stages = ("brokers", "live-scale")

    for stage in stages:
        destination, work = output / stage, scratch / stage
        destination.mkdir(parents=True, exist_ok=True)
        work.mkdir(parents=True, exist_ok=True)
        if stage == "brokers":
            brokers(destination, work)
        elif stage == "live-scale":
            live_scale(destination, work)
        else:
            live_scale(destination, work, group=stage)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "stage",
        choices=("offline", "integration", "live-scale", "brokers", "nightly"),
    )
    args = parser.parse_args()
    output = ROOT / "TestResults" / args.stage
    output.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="hexalith-job.") as job_tmp:
        scratch = Path(job_tmp)
        if args.stage == "offline":
            offline(output)
        elif args.stage == "integration":
            integration(output, scratch)
        elif args.stage == "live-scale":
            live_scale(output, scratch)
        elif args.stage == "brokers":
            brokers(output, scratch)
        else:
            nightly(output, scratch)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
