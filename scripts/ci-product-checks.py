#!/usr/bin/env python3
"""Retained product checks using the single shared package-mode Release build."""

from __future__ import annotations

import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

from legacy_sidecar_runtime import local_docker_environment


ROOT = Path(__file__).resolve().parents[1]
POSTGRES = "postgres@sha256:a02db8cac496f15b094798a38254f14d6e00741f709360e5e00bb6668ea31636"
REDIS = "redis@sha256:c35b83ce044bb6d148c484d36e059ad28e02d5714ba6731fb55b6421e2ed0ccf"
KIND_IMAGE = "kindest/node:v1.35.0@sha256:452d707d4862f52530247495d180205e029056831160e22870e37e3f6c1ac31f"
LATEST_DAPR_LOCK = "deploy/dapr/qualification/runtime-lock-1.19.3.json"
LATEST_BROKER_LOCK = "runtime-lock-1.19.2-kafka-only-v2.json"
LATEST_BROKER_PLATFORM_CONFIG = "docs/implementation/story-4-17-kafka-phase-a.json"
LATEST_BROKER_PLATFORM_CONFIG_SHA256 = "f715a06e23a79d43f6819bf65d11a68703a03ea0ca75befcb9b99573d32b7fca"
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


def run_dotnet_test(
    project: str,
    output: Path,
    minimum: int,
    extra_options: tuple[str, ...] = (),
    environment: dict[str, str] | None = None,
) -> None:
    subprocess.run(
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
        check=True,
    )


def _build_ext_protection_component_assembly(scratch: Path) -> dict[str, str]:
    in_ci = any(name.lower() == "ci" and value.strip().lower() == "true" for name, value in os.environ.items())
    configuration = os.environ.get("EXT_PROTECTION_INTEROP_CONFIGURATION", "Release" if in_ci else "Debug")
    project_references = os.environ.get("EXT_PROTECTION_INTEROP_PROJECT_REFERENCES", "false" if in_ci else "true")
    if configuration not in ("Debug", "Release") or project_references not in ("true", "false"):
        raise ValueError("Invalid offline interop build configuration")
    if in_ci and (configuration != "Release" or project_references != "false"):
        raise ValueError("Offline interop in CI requires Release assets and package references")

    platform = ROOT / "references/Hexalith.Platform"
    project = platform / "tests/Hexalith.Platform.Protection.Tests/Hexalith.Platform.Protection.Tests.csproj"
    if not project.is_file():
        platform = ROOT.parent / "platform"
        project = platform / "tests/Hexalith.Platform.Protection.Tests/Hexalith.Platform.Protection.Tests.csproj"

    output_dir = scratch / "ext-protection-component"
    argv = [
        "dotnet", "build", str(project),
        "-c", configuration,
        "-p:UseHexalithProjectReferences=" + project_references,
        "-p:HexalithEventStoreRoot=" + str(ROOT),
        "-p:OutputPath=" + str(output_dir) + "/",
        "-p:AppendTargetFrameworkToOutputPath=false",
        *(["-p:CustomAfterMicrosoftCommonProps=" + str(ROOT / "tools/tests/ext_protection_component_runtime.props")]
          if project_references == "false" else []),
        "-p:GeneratePackageOnBuild=false",
        "-p:RunAnalyzers=false",
        "-nodeReuse:false",
    ]
    subprocess.run(argv, cwd=platform, env=os.environ.copy(), check=True)
    assembly = (output_dir / "Hexalith.Platform.Protection.Tests.dll").resolve()
    digest = _file_sha256(assembly)
    if digest is None:
        raise ValueError(f"Expected prebuilt Platform protection test assembly at {assembly}")

    env = os.environ.copy()
    for prefix in ("LOOP7", "SNAPSHOT", "P13", "P34"):
        env[f"EXT_PROTECTION_{prefix}_COMPONENT_ASSEMBLY"] = str(assembly)
        env[f"EXT_PROTECTION_{prefix}_COMPONENT_SHA256"] = digest
    return env


def offline(output: Path) -> None:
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

    with tempfile.TemporaryDirectory(prefix="eventstore-package-checks-") as temporary:
        scratch = Path(temporary)
        ext_protection_env: dict[str, str] | None = None
        for pattern in UNIT_TEST_PATTERNS:
            env = None
            if pattern == "test_ext_protection_1*.py":
                ext_protection_env = _build_ext_protection_component_assembly(scratch)
                env = ext_protection_env
            subprocess.run(
                [sys.executable, "-B", "-m", "unittest", "discover", "-s", "tools/tests", "-p", pattern],
                cwd=ROOT,
                env=env,
                check=True,
            )
        packages = scratch / "packages"
        subprocess.run(
            [sys.executable, "-B", "scripts/pack-release-packages.py", str(packages), "999.0.0-ci-test", "--no-build"],
            cwd=ROOT,
            check=True,
        )
        subprocess.run(
            [sys.executable, "-B", "scripts/validate-nuget-packages.py", str(packages)],
            cwd=ROOT,
            check=True,
        )
        # The DomainService consumer executes the hosted checkpointed-process proof.
        subprocess.run(
            [sys.executable, "-B", "scripts/validate-consumer-package-references.py", str(packages)],
            cwd=ROOT,
            check=True,
        )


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
    subprocess.run(
        [sys.executable, "-B", "tools/dapr_1193_installer.py", "--profile", LATEST_DAPR_LOCK, "--destination", str(destination)],
        cwd=ROOT,
        check=True,
    )
    return str(destination / "runtime/daprd"), str(destination / "cli/dapr"), profile


def _pull_route_catalog_images(profile: dict) -> None:
    for image in (*(profile["images"][name]["reference"] for name in ("sentry", "placement", "scheduler")), REDIS):
        subprocess.run(["docker", "pull", image], cwd=ROOT, check=True)


def integration(output: Path, job_tmp: Path | None = None) -> None:
    _normalize_local_docker()
    subprocess.run(["docker", "pull", POSTGRES], cwd=ROOT, check=True)
    scratch = job_tmp if job_tmp is not None else Path(os.environ["TMPDIR"])
    daprd_1193, dapr_cli, profile_1193 = _prepare_latest_dapr_1193(scratch)
    _pull_route_catalog_images(profile_1193)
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
    run_dotnet_test("Hexalith.EventStore.Server.LiveSidecar.Tests", output / "live-sidecar", 1, environment=base_env)
    run_dotnet_test(
        "Hexalith.EventStore.IntegrationTests",
        output / "integration-parallelization",
        1,
        ("--filter-class", "Hexalith.EventStore.IntegrationTests.AssemblyParallelizationTests"),
    )
    run_dotnet_test(
        "Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests",
        output / "payload-lifecycle",
        31,
        environment=base_env,
    )

    destination = scratch / "kubernetes-crypto-tools"
    destination.mkdir(parents=True, exist_ok=True)
    # Fetch the pinned kind executable only inside this owned fixture directory.
    kind_path = destination / "kind"
    subprocess.run(
        [
            "curl", "--fail", "--location", "--silent", "--show-error",
            "--output", str(kind_path),
            "https://github.com/kubernetes-sigs/kind/releases/download/v0.31.0/kind-linux-amd64",
        ],
        cwd=ROOT,
        check=True,
    )
    if hashlib.sha256(kind_path.read_bytes()).hexdigest() != "eb244cbafcc157dff60cf68693c14c9a75c4e6e6fedaf9cd71c58117cb93e3fa":
        raise ValueError("kind 0.31.0 checksum mismatch")
    kind_path.chmod(0o755)
    subprocess.run(["docker", "pull", KIND_IMAGE], cwd=ROOT, check=True)
    k8s_env = dict(
        base_env,
        QUALIFICATION_DAPRD=daprd_1193,
        HEXALITH_PP_KIND=str(kind_path),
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


def live_scale(output: Path, job_tmp: Path | None = None) -> None:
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
        11,
        ("--filter-trait", "Lane=LiveScale", "--explicit", "only"),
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
    brokers_output = output / "brokers"
    brokers_scratch = scratch / "brokers"
    brokers_output.mkdir(parents=True, exist_ok=True)
    brokers_scratch.mkdir(parents=True, exist_ok=True)
    brokers(brokers_output, brokers_scratch)

    scale_output = output / "live-scale"
    scale_scratch = scratch / "live-scale"
    scale_output.mkdir(parents=True, exist_ok=True)
    scale_scratch.mkdir(parents=True, exist_ok=True)
    live_scale(scale_output, scale_scratch)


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
