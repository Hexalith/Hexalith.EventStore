#!/usr/bin/env python3
"""Runs the unchanged actor admission qualifier against an explicitly pinned Dapr runtime lock."""
from __future__ import annotations

import argparse
import datetime
import importlib.util
import json
import os
from pathlib import Path
import signal
import sys
import threading
import traceback

TOOLS_DIR = Path(__file__).resolve().parent
RUNNER_PATH = TOOLS_DIR / "qualify-internal-actor-admission.py"


def _load_runner():
    spec = importlib.util.spec_from_file_location("qualify_internal_actor_admission", RUNNER_PATH)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def load_runtime_lock(path: Path) -> dict:
    data = json.loads(path.read_text(encoding="utf-8"))
    runtime = data.get("runtime") or {}
    images = data.get("images") or {}
    version = runtime.get("version")
    binary_sha = runtime.get("binarySha256")
    placement = (images.get("placement") or {}).get("reference")
    scheduler = (images.get("scheduler") or {}).get("reference")
    if not isinstance(version, str) or not version:
        raise ValueError("Runtime lock is missing runtime.version")
    if not isinstance(binary_sha, str) or len(binary_sha) != 64:
        raise ValueError("Runtime lock is missing a 64-character runtime.binarySha256")
    for name, reference in (("placement", placement), ("scheduler", scheduler)):
        if not isinstance(reference, str) or "@sha256:" not in reference:
            raise ValueError(f"Runtime lock is missing an immutable {name} image reference")
    return data


def verify_daprd(daprd_path: Path, runtime_lock: dict, sha_fn) -> Path:
    resolved = daprd_path.resolve()
    if not resolved.is_file():
        raise FileNotFoundError(f"Selected daprd executable was not found: {resolved}")
    expected = runtime_lock["runtime"]["binarySha256"]
    actual = sha_fn(resolved)
    if actual != expected:
        raise ValueError(
            f"Selected internal-admission runtime checksum mismatch: expected {expected}, observed {actual}"
        )
    return resolved


def create_qualification(args, runner=None):
    runner = runner or _load_runner()
    runtime_lock = load_runtime_lock(Path(args.runtime_lock))
    daprd = verify_daprd(Path(args.daprd), runtime_lock, runner.sha)

    class SelectedRuntimeQualification(runner.Qualification):
        def __init__(self):
            base_args = argparse.Namespace(
                profile=None,
                exclusive_worker=None,
                evidence=args.evidence,
                configuration=args.configuration,
                runtime=args.runtime,
                owner_pid=args.owner_pid,
            )
            super().__init__(base_args)
            self.daprd = daprd
            self.runtime_lock = runtime_lock

        def launch_container(self, kind, image, internal_port, *command, host_port=None):
            selected_image = {
                "redis": runner.REDIS_IMAGE,
                "placement": self.runtime_lock["images"]["placement"]["reference"],
                "scheduler": self.runtime_lock["images"]["scheduler"]["reference"],
            }.get(kind, image)
            identity, published = super().launch_container(
                kind, selected_image, internal_port, *command, host_port=host_port
            )
            if kind in ("placement", "scheduler"):
                image_info = json.loads((self.out / (kind + "-image.json")).read_text(encoding="utf-8"))
                observed = json.loads(self.run("docker", "inspect", identity))[0]
                if (
                    observed["Id"] != identity
                    or observed["Config"]["Image"] != selected_image
                    or selected_image not in image_info[0].get("RepoDigests", [])
                ):
                    raise ValueError("Selected admission control image observation mismatch")
                self.control_observations[kind] = {
                    "containerId": identity,
                    "image": observed["Config"]["Image"],
                    "imageId": observed["Image"],
                }
                self.save(
                    "selected-identities.json",
                    {
                        "runtimeSha256": runner.sha(self.daprd),
                        "runtimeVersion": self.runtime_lock["runtime"]["version"],
                        "controlPlane": self.control_observations,
                    },
                )
            return identity, published

        def start_node(self, label):
            super().start_node(label)
            node = self.nodes[label]
            suffix = f"{label}-{node['generation']}"
            status, _, body = self.request(node["sidecar_url"] + "/v1.0/metadata")
            observed = json.loads(body)
            self.check(
                suffix + "_selected_runtime_observed",
                status == 200 and observed.get("runtimeVersion") == self.runtime_lock["runtime"]["version"],
            )
            self.runtime_observations.append(
                {
                    "node": label,
                    "generation": node["generation"],
                    "pid": node["sidecar"].pid,
                    "runtimeVersion": observed.get("runtimeVersion"),
                    "binarySha256": runner.sha(self.daprd),
                }
            )
            self.save("runtime-observations.json", self.runtime_observations)

    return SelectedRuntimeQualification(), runner


def parse_args(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--runtime-lock", required=True, help="Pinned Dapr runtime lock JSON path")
    parser.add_argument("--daprd", required=True, help="Absolute path to the selected daprd executable")
    parser.add_argument("--evidence", required=True, help="Destination evidence directory (must not exist)")
    parser.add_argument("--configuration", choices=("Debug", "Release"), default="Debug")
    parser.add_argument("--runtime", help="Optional frozen baseline runtime root containing eventstore/ and sample/")
    parser.add_argument("--owner-pid", type=int, help="Test runner PID; loss of this owner triggers graceful cleanup")
    return parser.parse_args(argv)


def main(argv=None) -> int:
    args = parse_args(argv)
    run, runner = create_qualification(args)
    qualification_passed = False
    cleanup_passed = False
    stop_monitor = threading.Event()
    terminating = False

    def terminate(signum, frame):
        nonlocal terminating
        if not terminating:
            terminating = True
            raise InterruptedError("Qualification interrupted; cleaning up owned resources")

    signal.signal(signal.SIGTERM, terminate)
    signal.signal(signal.SIGINT, terminate)

    def monitor_owner():
        while not stop_monitor.wait(0.5):
            if args.owner_pid:
                try:
                    os.kill(args.owner_pid, 0)
                except ProcessLookupError:
                    os.kill(os.getpid(), signal.SIGTERM)
                    return

    threading.Thread(target=monitor_owner, daemon=True).start()
    try:
        run.setup()
        run.qualify()
        qualification_passed = True
    except BaseException:
        (run.out / "failure.txt").write_text(traceback.format_exc(), encoding="utf-8")
    finally:
        terminating = True
        stop_monitor.set()
        try:
            cleanup_passed = run.cleanup()
        except BaseException:
            (run.out / "cleanup-failure.txt").write_text(traceback.format_exc(), encoding="utf-8")
        finally:
            run.save(
                "result.json",
                {
                    "passed": qualification_passed and cleanup_passed,
                    "qualification_passed": qualification_passed,
                    "cleanup_passed": cleanup_passed,
                    "started_utc": run.started,
                    "finished_utc": datetime.datetime.now(datetime.timezone.utc).isoformat(),
                    "argv": sys.argv,
                    "cwd": os.getcwd(),
                    "script_sha256": runner.sha(__file__),
                    "runner_sha256": runner.sha(RUNNER_PATH),
                },
            )
    return 0 if qualification_passed and cleanup_passed else 1


if __name__ == "__main__":
    raise SystemExit(main())
