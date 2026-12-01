#!/usr/bin/env python3
"""Offline verifier CLI for Story 3.21 Phase B staging/Kubernetes rehearsal receipts."""

from __future__ import annotations

import argparse
from pathlib import Path
import sys

_TOOLS_DIR = str(Path(__file__).resolve().parent)
if _TOOLS_DIR not in sys.path:
    sys.path.insert(0, _TOOLS_DIR)

from dapr_phase_b_rehearsal import canonical_json, validate_rehearsal_receipt


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("receipt", type=Path, help="path to Phase B rehearsal receipt JSON")
    parser.add_argument(
        "--profile",
        type=Path,
        default=None,
        help="optional path to Phase A v2 runtime lock JSON (defaults to deploy/dapr/qualification/runtime-lock-1.19.2-kafka-only-v2.json)",
    )
    parser.add_argument(
        "--allow-failures",
        action="store_true",
        help="return exit 0 for integrity-valid receipts even when K8s checks or Phase B vectors fail",
    )
    parser.add_argument(
        "--require-production-authority",
        action="store_true",
        help="require production promotion authority (always truthfully refuses with exit 1)",
    )
    args = parser.parse_args(argv)
    result, exit_code = validate_rehearsal_receipt(
        args.receipt,
        profile_path=args.profile,
        allow_failures=args.allow_failures,
        require_production_authority=args.require_production_authority,
    )
    sys.stdout.write(canonical_json(result))
    return exit_code


if __name__ == "__main__":
    raise SystemExit(main())
