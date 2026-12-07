"""Retain native result structure and allowlisted qualification metadata."""

import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil
import xml.etree.ElementTree as ET


SAFE_MEASUREMENTS = {
    "activation-refusal", "actual-execute-result", "ad17-mutation-freeze", "catalog-readback", "cleanup-runtime",
    "consumer-build", "dispatch-refusal", "durable-restored-head", "http-get-observation", "http-post-observation",
    "live-identity", "loaded-Domain", "loaded-Host", "probe-command", "provider-backup",
    "recovery-refusal", "runtime-profile",
}
CATALOG_SUFFIXES = (".observation.json", ".ready.json", ".committed.json")
CATALOG_FILES = {"activation.json", "persisted-readback.json", "host-state.json", "domain-state.json"}
DIAGNOSTIC_TYPE = re.compile(r"^[A-Za-z0-9._+]+")
NATIVE_ATTRIBUTES = {
    "assemblies": {"timestamp", "schema-version", "id"},
    "assembly": {"name", "test-framework", "run-date", "run-time", "time", "total", "passed", "failed", "skipped", "errors", "not-run", "id"},
    "collection": {"name", "time", "total", "passed", "failed", "skipped", "id"},
    "test": {"name", "type", "method", "time", "result", "id"},
    "failure": {"exception-type"},
    "error": {"name", "type"},
}
NATIVE_NODES = set(NATIVE_ATTRIBUTES) | {"errors"}


def safe_case(row):
    # The predecessor records raw payloads for some local comparisons. Only
    # these metadata observations may cross the disposable workspace boundary.
    measurements = row.get("Measurements") or {}
    row["Measurements"] = {key: value for key, value in measurements.items()
                           if key.split("#", 1)[0] in SAFE_MEASUREMENTS or key.startswith("inventory:")}
    for key, value in list(row["Measurements"].items()):
        if key.split("#", 1)[0] == "actual-execute-result":
            observed = json.loads(value)
            kept = {field: observed[field] for field in ("profileId", "actor", "address", "append", "hostPid", "responseHash")
                    if field in observed}
            result = observed.get("result") or {}
            kept["result"] = {field: result[field] for field in ("ok", "count", "sequence", "deadLetterBookkeeping")
                              if field in result}
            metadata = result.get("metadata")
            if isinstance(metadata, dict) and "retainedFloor" in metadata:
                kept["result"]["metadata"] = {"retainedFloor": metadata["retainedFloor"]}
            row["Measurements"][key] = json.dumps(kept, separators=(",", ":"), sort_keys=True)
    if error := row.get("Error"):
        detail = DIAGNOSTIC_TYPE.match(error)
        row["Error"] = (detail.group() if detail else "Error") + " [sha256:" + hashlib.sha256(error.encode()).hexdigest() + "]"
    return row


def write_json(path, value):
    path.write_text(json.dumps(value, separators=(",", ":"), sort_keys=True) + "\n", encoding="utf-8")


def retain(scratch, evidence):
    native = scratch / "native.xml"
    if native.is_file():
        report = ET.parse(native)
        for node in list(report.iter()):
            node.text = node.tail = None
            for key, value in list(node.attrib.items()):
                if key not in NATIVE_ATTRIBUTES.get(node.tag, set()):
                    del node.attrib[key]
                elif key == "name" and node.tag == "assembly":
                    node.attrib[key] = Path(value).name
            for child in list(node):
                if child.tag not in NATIVE_NODES:
                    node.remove(child)
        report.write(evidence / "native.xml", encoding="utf-8", xml_declaration=True)
    for source in sorted((scratch / "invocations").glob("p1r-*")):
        if not source.is_dir():
            continue
        target = evidence / "invocations" / source.name
        target.mkdir(parents=True, exist_ok=True)
        for name in ("source-invocation.json", "scenarios.ndjson"):
            path = source / name
            if not path.is_file():
                continue
            if name == "scenarios.ndjson":
                with path.open(encoding="utf-8") as incoming, (target / name).open("w", encoding="utf-8") as output:
                    for line in incoming:
                        output.write(json.dumps(safe_case(json.loads(line)), separators=(",", ":"), sort_keys=True) + "\n")
            else:
                summary = json.loads(path.read_bytes())
                summary["observations"] = [safe_case(row) for row in summary["observations"]]
                write_json(target / name, summary)
        for path in source.rglob("*.json"):
            if path.name in {"cleanup.json", "catalog-control-plane.json"} or (
                path.name in CATALOG_FILES or path.name.endswith(CATALOG_SUFFIXES)
            ) and "catalog" in path.relative_to(source).parts:
                if path.is_symlink() or not path.is_file():
                    raise ValueError(f"Unexpected evidence path {path.name}")
                copy = target / path.relative_to(source)
                copy.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(path, copy)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("scratch", type=Path)
    parser.add_argument("evidence", type=Path)
    args = parser.parse_args()
    retain(args.scratch, args.evidence)


if __name__ == "__main__":
    main()
