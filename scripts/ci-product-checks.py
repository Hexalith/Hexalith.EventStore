#!/usr/bin/env python3
"""Retained product checks using the single shared package-mode Release build."""

from __future__ import annotations

import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile

from legacy_sidecar_runtime import legacy_sidecar_runtime, local_docker_environment


ROOT = Path(__file__).resolve().parents[1]
POSTGRES = "postgres@sha256:a02db8cac496f15b094798a38254f14d6e00741f709360e5e00bb6668ea31636"
REDIS = "redis@sha256:c35b83ce044bb6d148c484d36e059ad28e02d5714ba6731fb55b6421e2ed0ccf"
KIND_IMAGE = "kindest/node:v1.35.0@sha256:452d707d4862f52530247495d180205e029056831160e22870e37e3f6c1ac31f"
UNIT_TEST_PATTERNS = (
    "test_release_package_contract.py",
    "test_package_consumer_environment.py",
    "test_public_surface_compatibility.py",
    "test_release_api_compatibility.py",
    "test_ext_protection_1*.py",
    "test_dapr*qualification.py",
    "test_dapr_phase_b_rehearsal.py",
    "test_dapr_qualification_locks.py",
    "test_route_catalog_ci_tools.py",
    "test_published_runtime_archives.py",
    "test_qualify_internal_actor_admission.py",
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
        tools = scratch / "api-tool"
        subprocess.run(
            ["dotnet", "tool", "install", "Microsoft.DotNet.ApiCompat.Tool", "--version", "11.0.100", "--tool-path", str(tools)],
            cwd=ROOT,
            check=True,
        )
        api_compat_dll = str(
            tools / ".store/microsoft.dotnet.apicompat.tool/11.0.100/microsoft.dotnet.apicompat.tool/11.0.100/tools/net10.0/any/Microsoft.DotNet.ApiCompat.Tool.dll"
        )
        for pattern in UNIT_TEST_PATTERNS:
            subprocess.run(
                [sys.executable, "-B", "-m", "unittest", "discover", "-s", "tools/tests", "-p", pattern],
                cwd=ROOT,
                env=dict(os.environ, RELEASE_API_COMPAT_TOOL_DLL=api_compat_dll),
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
        subprocess.run(
            [sys.executable, "-B", "tools/folded-snapshot-compatibility/run.py"],
            cwd=ROOT,
            env=dict(os.environ, FOLDED_SNAPSHOT_REUSE_OUTPUTS="true"),
            check=True,
        )


def integration(output: Path, job_tmp: Path | None = None) -> None:
    # This command is a dedicated stage process. Normalize its inherited Docker
    # selection once so every child, including fixture-owned tools, sees it.
    docker_env = local_docker_environment()
    os.environ.pop("DOCKER_CONTEXT", None)
    os.environ.pop("DOCKER_TLS_VERIFY", None)
    os.environ.pop("DOCKER_CERT_PATH", None)
    os.environ["DOCKER_HOST"] = docker_env["DOCKER_HOST"]
    subprocess.run(["docker", "pull", POSTGRES], cwd=ROOT, check=True)
    scratch = job_tmp if job_tmp is not None else Path(os.environ["TMPDIR"])
    subprocess.run(
        [sys.executable, "-B", "tools/prepare-route-catalog-tools.py"],
        cwd=ROOT,
        env=dict(os.environ, TMPDIR=str(scratch), TMP=str(scratch), TEMP=str(scratch)),
        check=True,
    )

    route_tools = scratch / "route-catalog-tools"
    route_daprd = str(route_tools / "daprd")
    route_cli = str(route_tools / "dapr")

    with legacy_sidecar_runtime(scratch / "legacy-live-sidecar") as selected:
        sidecar_env = dict(
            os.environ,
            TMPDIR=str(scratch),
            TMP=str(scratch),
            TEMP=str(scratch),
            EVENTSTORE_ROUTE_CATALOG_DAPRD=route_daprd,
            EVENTSTORE_ROUTE_CATALOG_DAPR_CLI=route_cli,
            EVENTSTORE_PAYLOAD_DAPRD=route_daprd,
        )
        sidecar_env.update(selected)
        run_dotnet_test("Hexalith.EventStore.Server.LiveSidecar.Tests", output / "live-sidecar", 1, environment=sidecar_env)
    run_dotnet_test(
        "Hexalith.EventStore.IntegrationTests",
        output / "integration-parallelization",
        1,
        ("--filter-class", "Hexalith.EventStore.IntegrationTests.AssemblyParallelizationTests"),
    )

    cache = scratch / "published-runtime"
    subprocess.run(
        [sys.executable, "-B", "tools/published_runtime_archives.py", "prepare", "--destination", str(cache)],
        cwd=ROOT,
        check=True,
    )
    subprocess.run(["docker", "pull", REDIS], cwd=ROOT, check=True)
    run_dotnet_test(
        "Hexalith.EventStore.PublishedCompatibility.Tests",
        output / "published",
        1,
        environment=dict(
            os.environ,
            TMPDIR=str(scratch),
            TMP=str(scratch),
            TEMP=str(scratch),
            EVENTSTORE_ROUTE_CATALOG_DAPRD=route_daprd,
            EVENTSTORE_ROUTE_CATALOG_DAPR_CLI=route_cli,
            EVENTSTORE_PAYLOAD_DAPRD=route_daprd,
            P1R_DAPR_RUNTIME_ARCHIVE_CACHE=str(cache),
            P1R_QUALIFICATION_OUTPUT_ROOT=str(output / "published"),
            P1R_QUALIFICATION_SCRATCH_ROOT=str(scratch / "published"),
        ),
    )

    retained_runtime = json.loads((ROOT / "deploy/dapr/qualification/runtime-lock.json").read_text(encoding="utf-8"))["runtime"]["version"]
    run_dotnet_test(
        "Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests",
        output / "payload-lifecycle",
        31,
        environment=dict(
            os.environ,
            TMPDIR=str(scratch),
            TMP=str(scratch),
            TEMP=str(scratch),
            EVENTSTORE_ROUTE_CATALOG_DAPRD=route_daprd,
            EVENTSTORE_ROUTE_CATALOG_DAPR_CLI=route_cli,
            EVENTSTORE_PAYLOAD_DAPRD=route_daprd,
            DAPR_RUNTIME_VERSION=retained_runtime,
        ),
    )

    profile = "deploy/dapr/qualification/runtime-lock-1.19.3.json"
    destination = scratch / "kubernetes-crypto-tools"
    subprocess.run(
        [sys.executable, "-B", "tools/dapr_1193_installer.py", "--profile", profile, "--destination", str(destination)],
        cwd=ROOT,
        check=True,
    )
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
        os.environ,
        TMPDIR=str(scratch),
        TMP=str(scratch),
        TEMP=str(scratch),
        EVENTSTORE_ROUTE_CATALOG_DAPRD=route_daprd,
        EVENTSTORE_ROUTE_CATALOG_DAPR_CLI=route_cli,
        EVENTSTORE_PAYLOAD_DAPRD=route_daprd,
        QUALIFICATION_DAPRD=str(destination / "runtime/daprd"),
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
    for name in ("runtime-lock.json", "runtime-lock-1.19.1.json"):
        profile = "deploy/dapr/qualification/" + name
        destination = scratch / name.removesuffix(".json")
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
        packet = output / name.removesuffix(".json")
        subprocess.run(
            [
                sys.executable, "-B", "tools/qualify-dapr-brokers.py",
                "--profile", profile,
                "--exclusive-worker", str(lease),
                "--brokers", "rabbitmq,kafka",
                "--output", str(packet),
            ],
            cwd=ROOT,
            env=broker_env,
            check=True,
        )
        subprocess.run(
            [sys.executable, "-B", "tools/validate-dapr-broker-qualification.py", str(packet)],
            cwd=ROOT,
            env=broker_env,
            check=True,
        )
        # A technical pass never manufactures production authority.
        result = subprocess.run(
            [sys.executable, "-B", "tools/validate-dapr-broker-qualification.py", str(packet), "--require-production-authority"],
            cwd=ROOT,
            env=broker_env,
            check=False,
        )
        if result.returncode != 1:
            raise ValueError("Broker packet must retain its non-authorizing production-ineligible posture")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stage", choices=("offline", "integration", "brokers"))
    args = parser.parse_args()
    output = ROOT / "TestResults" / args.stage
    output.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="hexalith-job.") as job_tmp:
        scratch = Path(job_tmp)
        if args.stage == "offline":
            offline(output)
        elif args.stage == "integration":
            integration(output, scratch)
        else:
            brokers(output, scratch)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
