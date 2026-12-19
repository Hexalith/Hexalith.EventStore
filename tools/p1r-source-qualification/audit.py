#!/usr/bin/env python3
"""Independently assess persisted source-only P1R evidence without accepting it."""

from __future__ import annotations

import argparse
from collections import Counter, defaultdict
from datetime import datetime
import hashlib
import json
import os
from pathlib import Path
import re
import sys
from urllib.parse import quote
import xml.etree.ElementTree as ET


HERE = Path(__file__).resolve().parent
MAP = HERE / "case-map.json"
NATIVE_ASSEMBLY = "Hexalith.EventStore.PublishedCompatibility.Tests.dll"
NATIVE_TYPE = "Hexalith.EventStore.PublishedCompatibility.Tests.PublishedScenarioTests"
NATIVE_METHOD = "ProjectsPinnedSourceOnlyAsync"
SDK_LIBRARIES = {"Client", "Contracts", "DomainService", "Server", "ServiceDefaults"}
HISTORICAL_RECEIPT_SHA256 = "50f69010b8d84bf52b7d7abd31350ba5b3380bc1cd10d6f752500f2271b379e3"
PROJECTS = "887e17f4e5f5f7250c9a469c6a713fec47d04c21"
EVENTSTORE = "23acd54c4203144349dd2f1420439092823d0eb9"
EVENTSTORE_PACKAGE_MODE = "dd6675c3b4fb612bd29273fde91205a95ca1d435"
BUILDS = "3dd0b2970434a6a6735e341c42f008a3eb5db688"
RUNTIME = "1.19.3"
DAPR_CLI = DAPR_PACKAGES = "1.19.1"
ROOT_GITLINKS = {
    "references/Hexalith.AI.Tools": "4e885f780c8d92f15704085239274930107736fd",
    "references/Hexalith.Builds": "3dd0b2970434a6a6735e341c42f008a3eb5db688",
    "references/Hexalith.CiCd": "81f60d66cf0cdda1a2608807a3ed5c4a2fe6c591",
    "references/Hexalith.Commons": "a9ed250c40d954ef4838f28ddd230fe18d95e3f9",
    "references/Hexalith.Conversations": "e9f72f13f93c3f99af68f2cf51136639aec1ceb3",
    "references/Hexalith.EventStore": "23acd54c4203144349dd2f1420439092823d0eb9",
    "references/Hexalith.EventStore.PackageMode": "dd6675c3b4fb612bd29273fde91205a95ca1d435",
    "references/Hexalith.Folders": "78c66f3f5ac1477f721505decad3fcc6621f6baa",
    "references/Hexalith.FrontComposer": "850f1419421b5519682ff8b71908c22297c27cf8",
    "references/Hexalith.McpCli": "29248dcc8aaa0999dd2aa237e56ae671d3a20c78",
    "references/Hexalith.Memories": "382b8dd12b8570301985ecdaf2bb403aeb6f9f83",
    "references/Hexalith.Parties": "b4e11826781fced8192387e23324c55199dd2e59",
    "references/Hexalith.Platform": "c65df3ffa1f4081c8135c20e871e4dd367913211",
    "references/Hexalith.Tenants": "4266eee52d581045ac11b4fa8208b0baad817d3d"
}
PROJECTS_CATALOG = {"revision": BUILDS, "sha256": "fb977418ba62553584656ad71fb842a6c8685ee3a8bc0865b2308edf37b72b25", "runtime": "1.19.3"}
PLATFORM_CATALOG = {"revision": "53b8ac80c4758a8df5f472be36ec87771a4a5cef", "sha256": "fb977418ba62553584656ad71fb842a6c8685ee3a8bc0865b2308edf37b72b25"}
NESTED_BUILDS = "53b8ac80c4758a8df5f472be36ec87771a4a5cef"
PREDECESSOR_PATCH = "94a8b6089d4bde5675edfbe87f1eb83620d2ad581151032e515c5a96d49defff"
DAPRD_SHA256 = "eecfb131d22f815492a2e485bc07a2e90031d24dc73c99072d78686618c9ca85"
RUNTIME_IDENTITIES = {
    'dapr': ('6e9a339d261e430e5914909cc4443572573c197c174c3e14504c34116831de3b',
        'b651f5fcfe0b261ca6b26058dde31927efc8e17b12267d6743bdbeddca09bafd'),
    'daprd': ('11b76f0f4795f49fab54fdab46c991169068541c610d7c7f9280e39a6dbe3b23',
        'eecfb131d22f815492a2e485bc07a2e90031d24dc73c99072d78686618c9ca85'),
    'placement': ('34f7d2d76d406b6d6729ba8db0ccde20d27ff0124eb1067ba8fc305ab186791a',
        'b9afea5d0bee785941693e8365d40301dd1abb2b3c4c19e18476f8a93ee2e05c'),
    'scheduler': ('8f0bbd0f0b95f6f215591d7f704dd07beac96f0491fb1247a7f0e0b7541e7ade',
        'e94f65d56f687d0a821652e4ec7b27f1a7ce0a287aad11353541286e41109a1c'),
    'sentry': ('469790916ef5a361443eb11056b16e8f5da8cd9b9a159ab34b5fa05ea24857c5',
        '767813709455d7de46a07b4cb08e00ec3b0cb8fa719e383390b044654304c141'),
}
SHA256 = re.compile(r"[0-9a-f]{64}")
ID = re.compile(r"[a-zA-Z0-9_.-]+")


class InvalidEvidence(ValueError):
    """The evidence is incomplete or inconsistent."""


def require(condition: bool, message: str) -> None:
    if not condition:
        raise InvalidEvidence(message)


def digest(path: Path) -> str:
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def require_hash(value: object, label: str) -> str:
    require(isinstance(value, str) and SHA256.fullmatch(value) is not None, f"Invalid {label} digest")
    return value


def unique_pairs(rows: list[tuple]) -> dict:
    result = dict(rows)
    require(len(result) == len(rows), "Duplicate JSON keys")
    return result


def load_json_bytes(data: str | bytes) -> dict:
    result = json.loads(data, object_pairs_hook=unique_pairs)
    require(isinstance(result, dict), "Expected a JSON object")
    return result


def read_json(path: Path) -> dict:
    return load_json_bytes(path.read_bytes())


def time(value: str) -> datetime:
    result = datetime.fromisoformat(value)
    require(result.utcoffset() is not None, "Missing timestamp offset")
    return result


def identifier(scenario: str, case: str) -> tuple[str, str]:
    require(isinstance(scenario, str) and isinstance(case, str) and bool(ID.fullmatch(scenario) and ID.fullmatch(case)),
            "Malformed or unsafe case ID")
    return scenario, case


def check_map(mapping: dict, predecessor: dict) -> dict[tuple[str, str], dict]:
    require(mapping.get("schema") == "hexalith.eventstore.p1r-source-only-case-map.v1"
            and mapping.get("predecessorReceiptSha256") == HISTORICAL_RECEIPT_SHA256,
            "Wrong case map or predecessor identity")
    inherited = unique_pairs([(identifier(row["scenario"], row["case"]), row["expectedBoundary"])
                              for row in predecessor["cases"]])
    dispositions = unique_pairs([(identifier(*row["prior"]), row) for row in mapping["cases"]])
    require(len(inherited) == 101 and len({key[0] for key in inherited}) == 19 and inherited.keys() == dispositions.keys(),
            "The reviewed map must account for all 101 cases in 19 families")
    expected: dict[tuple[str, str], dict] = {}
    for key, row in dispositions.items():
        boundary = inherited[key]
        if row["disposition"] == "package-tag-only":
            require(boundary == "supported" and "source" not in row and bool(row.get("reason")),
                    "Package-only exclusions cannot remove a refusal or containment case")
            continue
        require(row["disposition"] == boundary, "Case map changes an inherited boundary")
        successor = row["source"]
        source = identifier(successor["scenario"], successor["case"])
        require(type(successor["minAssertions"]) is int and successor["minAssertions"] > 0
                and type(successor["live"]) is bool, "Invalid source assertion contract")
        contract = dict(successor, boundary=boundary)
        require(source not in expected or expected[source] == contract, "Conflicting aliases for a source case")
        expected[source] = contract
    for row in mapping["additionalSourceCases"]:
        key = identifier(row["scenario"], row["case"])
        require(key not in expected and row["boundary"] == "supported"
                and type(row["minAssertions"]) is int and row["minAssertions"] > 0
                and type(row["live"]) is bool, "Invalid additional source case")
        expected[key] = row
    require({row['boundary'] for row in expected.values()} == {"supported", "refusal", "containment"},
            "The source campaign must retain supported, bounded-refusal and containment cases")
    return expected


def check_observations(expected: dict, rows: list[dict]) -> dict[tuple[str, str], dict]:
    observed = unique_pairs([(identifier(row["Scenario"], row["Case"]), row) for row in rows])
    missing = expected.keys() - observed.keys()
    extra = observed.keys() - expected.keys()
    require(not missing and not extra,
            "Case inventory differs. Missing: " + ", ".join("/".join(key) for key in sorted(missing))
            + " Unexpected: " + ", ".join("/".join(key) for key in sorted(extra)))
    for key, row in observed.items():
        rule = expected[key]
        compatibility = "compatible" if rule["boundary"] == "supported" else "incompatible"
        require(row["Execution"] == "passed" and row["Compatibility"] == compatibility
                and type(row["Assertions"]) is int and row["Assertions"] >= rule["minAssertions"]
                and row["Failures"] == [] and row["Error"] is None
                and time(row["Started"]) <= time(row["Ended"]), "Case failed or unavailable: " + "/".join(key))
    return observed


def check_native(path: Path) -> None:
    xml = ET.fromstring(path.read_bytes())
    tests = list(xml.iter("test"))
    assemblies = list(xml.iter("assembly"))
    require(len(tests) == 1 and len(assemblies) == 1 and assemblies[0].get("name") == NATIVE_ASSEMBLY
            and tests[0].get("type") == NATIVE_TYPE and tests[0].get("name") == f"{NATIVE_TYPE}.{NATIVE_METHOD}"
            and tests[0].get("method") == NATIVE_METHOD
            and tests[0].get("result") == "Pass", "Wrong or nonpassing native matrix method")
    counters = {field: assemblies[0].get(field)
                for field in ("total", "passed", "failed", "skipped", "errors", "not-run")}
    require(counters == {"total": "1", "passed": "1", "failed": "0", "skipped": "0", "errors": "0", "not-run": "0"},
            "Native report has missing, failed, errored or skipped tests")


def measurements(row: dict, stem: str) -> list[dict]:
    numbered = [(1 if key == stem else int(key.rsplit("#", 1)[1]), value)
                for key, value in (row.get("Measurements") or {}).items()
                if key == stem or re.fullmatch(re.escape(stem) + r"#(?:[2-9]|[1-9][0-9]+)", key)]
    ordered = sorted(numbered)
    require([index for index, _ in ordered] == list(range(1, len(ordered) + 1)), "Measurement sequence is incomplete")
    return [load_json_bytes(value) for _, value in ordered]


def actor_pair(primary: str) -> tuple[str, str]:
    require(re.fullmatch(r"tenant-a:counter:[0-9a-f]{32}", primary) is not None, "Primary fixture is not the expected synthetic tenant actor")
    return primary, "tenant-b:" + primary.split(":", 1)[1]


def inventory_tenants(row: dict, primary: str) -> tuple[str, str]:
    actors = actor_pair(primary)
    keys = {key.split("#", 1)[0] for key in row["Measurements"] if key.startswith("inventory:")}
    require(keys == {"inventory:" + actor for actor in actors}, "Missing or unexpected tenant actor inventory")
    return actors


def check_inventory(entry: dict, actor: str, max_sequence: int, profile: dict, reads: dict, used: set) -> tuple[dict, list[dict]]:
    keys = {actor + ":metadata", actor + ":snapshot"} | {f"{actor}:events:{i}" for i in range(1, max_sequence + 1)}
    hashes = entry["hashes"]
    ids = entry["readIds"]
    require(set(hashes) == keys and len(ids) == len(keys) and len(set(ids)) == len(keys) and not used.intersection(ids)
            and entry["fixture"] == actor and entry["appId"] == profile["appId"]
            and entry["profileId"] == profile["profileId"] and entry["database"] == profile["redisContainer"],
            "Inventory keys, distinct read IDs or native profile differ")
    used.update(ids)
    observations = [reads[item] for item in ids]
    require({item["Key"] for item in observations} == keys, "Inventory read IDs do not cover the expected keys")
    for item in observations:
        key = item["Key"]
        expected = hashes[key]
        require(item["Profile"] == profile["profileId"] and item["Backend"] == profile["redisContainer"]
                and item["HostPid"] == profile["hostProcessId"] and item["AppId"] == profile["appId"]
                and item["Owner"] == profile["owner"] and item["Actor"] == actor
                and item["Address"] == f'{profile["hostAddress"]}/read/{quote(actor, safe="")}/{quote(key, safe="")}'
                and time(item["Started"]) <= time(item["Ended"])
                and item["Status"] == (404 if expected is None else 200) and item["ValueSha256"] == expected
                and (expected is None or item["BodySha256"] == require_hash(expected, "inventory value") and item["Bytes"] > 0),
                "Inventory read is not bound to its key, profile, backend, status, and value hash")
    return hashes, observations


def require_range(hashes: dict, actor: str, first: int, head: int, last: int, snapshot: bool) -> None:
    require(hashes[actor + ":metadata"] is not None and (hashes[actor + ":snapshot"] is not None) == snapshot
            and all((hashes[f"{actor}:events:{i}"] is not None) == (first <= i <= head) for i in range(1, last + 1)),
            "Recovery inventory differs from exact retained event/snapshot range")


def execute_tail(row: dict, count: int) -> list[dict]:
    observations = measurements(row, "actual-execute-result")
    require(len(observations) >= count, "Missing mandatory recovery execute observations")
    return observations[-count:]


def check_recovery(row: dict, summary: dict) -> None:
    freeze, = measurements(row, "ad17-mutation-freeze")
    persisted, = measurements(row, "durable-restored-head")
    backup, = measurements(row, "provider-backup")
    original, restored, fresh = measurements(row, "runtime-profile")
    append, replay = execute_tail(row, 2)
    first, last = append["result"], replay["result"]
    require(first.get("ok") is True and append.get("append") is True and first.get("sequence") == 13
            and first.get("count") == 12 and last.get("ok") is True and replay.get("append") is False
            and last.get("sequence") == last.get("count") == 13
            and first["metadata"].get("retainedFloor") == last["metadata"].get("retainedFloor") == 5
            and append["actor"] == replay["actor"] == persisted["actor"]
            and append["profileId"] == restored["profileId"]
            and replay["profileId"] == fresh["profileId"] == persisted["profile"] and append["hostPid"] != replay["hostPid"]
            and restored["host"]["Version"] != fresh["host"]["Version"]
            and len({original["profileId"], restored["profileId"], fresh["profileId"]}) == 3
            and restored["redisContainer"] == fresh["redisContainer"] != original["redisContainer"]
            and original["host"]["Version"] == "source-primary"
            and {restored["host"]["Version"], fresh["host"]["Version"]} == {"source-primary", "source-independent"},
            "Missing real append and fresh-process replay through sequence 13 and floor 5")
    read, = [item for item in summary["stateReads"] if item["Id"] == persisted["readId"]]
    require(persisted["head"] == 13 and persisted["floor"] == 5
            and read["Status"] == 200 and read["HostPid"] == replay["hostPid"] and read["Profile"] == persisted["profile"]
            and read["Backend"] == persisted["backend"] == restored["redisContainer"]
            and read["Actor"] == persisted["actor"] and read["Key"] == persisted["metadataKey"]
            and read["ValueSha256"] == require_hash(persisted["metadataHash"], "durable metadata"),
            "Durable head 13 is not linked to an independent state read")
    pids = set(freeze["priorWriterPids"])
    require(freeze["allExited"] is True and freeze["noActiveWriters"] is True and len(pids) == 4,
            "Previous writer and both sidecars were not observed stopped")
    launches = [launch for launch in summary["managedLaunches"] + summary["daprLaunches"]
                if launch["Profile"] == original["profileId"] and launch["Pid"] in pids]
    saves = [row for row in summary["providerSaves"] if row["container"] == original["redisContainer"]]
    require(len(launches) == 4 and len(saves) == 1
            and all(time(launch["Ended"]) <= time(saves[0]["started"]) for launch in launches)
            and backup.get("sourceContainer") == original["redisContainer"],
            "Provider SAVE was not proven to happen after writer and sidecar shutdown")
    fingerprint = [item for item in summary["files"] if item["Path"] == backup["path"]]
    require([item["Purpose"] for item in fingerprint] ==
            ["provider-backup-copied", "provider-backup-before-restore", "provider-backup-destroyed"]
            and all(item["Exists"] is True and item["Sha256"] == backup["hash"] and item["Bytes"] == backup["bytes"]
                    for item in fingerprint[:2]) and fingerprint[2]["Exists"] is False
            and fingerprint[2]["Sha256"] is None, "Backup custody or destruction not proven")
    reads = unique_pairs([(item["Id"], item) for item in summary["stateReads"]])
    used: set = set()
    for actor in inventory_tenants(row, append["actor"]):
        entries = measurements(row, "inventory:" + actor)
        primary = actor == append["actor"]
        profiles = (original, restored, restored, fresh)
        require(len(entries) == len(profiles), "Recovery is missing an inventory phase")
        before, after, appended, replayed = (
            check_inventory(entry, actor, 14 if primary else 3, profile, reads, used)[0]
            for entry, profile in zip(entries, profiles, strict=True))
        require(before == after and appended == replayed, "Recovery modified preexisting or replayed inventory")
        if primary:
            require_range(before, actor, 5, 12, 14, True)
            require_range(appended, actor, 5, 13, 14, True)
            require(all(appended[k] == v for k, v in before.items() if not k.endswith((":metadata", ":events:13"))),
                    "Recovery changed prior event/snapshot bytes")
        else:
            require_range(before, actor, 1, 3, 3, False)
            require(before == replayed, "Recovery changed the independent tenant")


def check_runtime(runtime: dict) -> None:
    require(runtime.get("schema") == "hexalith.eventstore.p1r-source-runtime.v1"
            and (runtime.get("platform"), runtime.get("version"), runtime.get("cliVersion")) == ("linux/amd64", RUNTIME, DAPR_CLI),
            "Wrong runtime receipt or tuple")
    require(runtime["archiveProducer"] == {
        "revision": "66bafeb09d3c2871118887e5e2fae842335201c2", "path": "Props/dapr-toolchain-sha256.json",
        "sha256": "ad8f86ad6530b2eac937d14dba0764a9a31d06d2b4dad91054466b753b696095",
    } and runtime["executableLock"] == {
        "revision": "cd940f7da2ec8f4bb2f9c965ccb8e891ebd78508", "path": "deploy/dapr/qualification/runtime-lock-1.19.3.json",
        "sha256": "b84a92a4d1ce0655ddd7357c1923ff33d28e0f423856e18c6232f20f41037402",
    }, "Wrong archive producer or executable lock")
    require(set(runtime["binaries"]) == set(RUNTIME_IDENTITIES), "Missing or unexpected runtime binary")
    for binary, (archive, executable) in RUNTIME_IDENTITIES.items():
        entry = runtime["binaries"][binary]
        repo, version = ("dapr/cli", DAPR_CLI) if binary == "dapr" else ("dapr/dapr", RUNTIME)
        asset = f"{binary}_linux_amd64.tar.gz"
        require(entry.get("asset") == asset and entry.get("url") == f"https://github.com/{repo}/releases/download/v{version}/{asset}"
                and (entry.get("archiveSha256"), entry.get("executableSha256")) == (archive, executable)
                and entry.get("archiveAuthority") == ("upstream" if binary == "sentry" else "Builds"),
                f"Wrong {binary} archive or executable identity")
    require(runtime["binaries"]["sentry"]["upstreamChecksumSha256"] ==
            "6531c15338a67ec6c5902e1b395523b76bcd774dcf8940469f44a0e849b5778c", "Wrong upstream Sentry checksum file identity")
    require_hash(runtime["selectedRuntimeSha256"], "Selected runtime file")


def check_source(source: dict, map_digest: str, fixture: Path) -> None:
    require((source["projectsRevision"], source["eventStoreRevision"], source["dependencyMode"]) == (PROJECTS, EVENTSTORE, "source"),
            "Wrong Projects checkout, EventStore checkout, or dependency mode")
    require(source["rootGitlinks"] == ROOT_GITLINKS, "Projects root gitlinks differ from the frozen successor map")
    materialized = source["materializedRoots"]
    required_roots = {"references/Hexalith." + entry for entry in ("EventStore", "Commons", "Tenants", "Builds")}
    require(required_roots == materialized.keys() and all(ROOT_GITLINKS.get(key) == value for key, value in materialized.items()),
            "Materialized source dependencies differ from the committed Projects root map")
    require(source["projectsBuilds"] == PROJECTS_CATALOG and source["platformBuilds"] == PLATFORM_CATALOG
            and source["eventStoreNestedBuilds"] == NESTED_BUILDS, "Catalog or nested provenance is misbound")
    require(source["caseMapSha256"] == map_digest
            and source["fixturePatchSha256"] == digest(fixture) == digest(HERE / "fixture.patch")
            and source["predecessorPatchSha256"] == PREDECESSOR_PATCH, "Case map or fixture patch digest differs")
    changes = [line.split()[2:] for line in fixture.read_text().splitlines() if line.startswith("diff --git ")]
    scope = "tests/Hexalith.EventStore.PublishedCompatibility.Tests/"
    require(bool(changes) and all(len(paths) == 2 and paths[0].removeprefix("a/") == paths[1].removeprefix("b/")
                                 and paths[0].startswith("a/" + scope) and paths[1].startswith("b/" + scope)
                                 and ".." not in Path(paths[0]).parts for paths in changes),
            "Fixture patch is not limited to the compatibility test harness")


def check_graphs(packets: list[dict]) -> dict[tuple[str, str], dict]:
    graphs = unique_pairs([((item["cohort"], item["role"]), item) for item in packets])
    require(graphs.keys() == {(cohort, role) for cohort in ("source-primary", "source-independent")
                              for role in ("Host", "Domain", "Probe")}, "Missing independent consumer graph")
    for (_, role), graph in graphs.items():
        require(graph["configuration"] == "Debug" and graph["sourceRevision"] == EVENTSTORE,
                "Consumer used wrong source or configuration")
        for field in ("projectAssetsSha256", "depsSha256"):
            require_hash(graph[field], field)
        edges = graph["projectEdges"]
        packages = graph["packageVersions"]
        controlled = ("hexalith.eventstore", "hexalith.commons", "hexalith.tenants")
        require(not any(name.lower().startswith(controlled) for name in packages), "Hexalith product restored from a package")
        dapr = [version for name, version in packages.items() if name.lower().startswith("dapr.")]
        require(bool(dapr) and set(dapr) == {DAPR_PACKAGES}, "Effective Dapr .NET package graph is wrong or missing")
        require(any(name.startswith("Hexalith.EventStore.") for name in edges), "EventStore source project graph is empty")
        for name, edge in edges.items():
            path = Path(edge)
            require(not path.is_absolute() and ".." not in path.parts and path.suffix == ".csproj", "Wrong project-edge path")
            prefix = next((key for key in controlled if name.lower().startswith(key)), None)
            if prefix:
                root = next(k for k in ROOT_GITLINKS if k.rsplit("/", 1)[-1].lower() == prefix)
                require(path.is_relative_to(Path(root) / "src"), "Source project edge lies outside its declared root")
                require(path.stem == name and (prefix != "hexalith.eventstore"
                        or path == Path(root) / "src" / name / f"{name}.csproj"),
                        "Source project edge does not name its actual SDK project")
        executable = graph["executableHashes"]
        require(set(executable) == {f"{role}.dll", f"{role}.deps.json", f"{role}.runtimeconfig.json"}
                and executable[f"{role}.deps.json"] == graph["depsSha256"], "Executable files do not bind the observed dependency graph")
        for key, value in executable.items():
            require_hash(value, key)
        built = graph["builtAssemblyHashes"]
        expected = {"Hexalith.EventStore." + name for name in SDK_LIBRARIES}
        if role == "Host":
            expected |= {"Hexalith.EventStore.Gateway", "Hexalith.EventStore.Admin.Abstractions"}
        require(set(built) == expected | {role} and expected <= edges.keys()
                and built[role] == executable[f"{role}.dll"], "Missing or wrong role SDK/entry assembly hashes")
        for key, value in built.items():
            require_hash(value, key)
    return graphs


def check_loaded(row: dict, graph: dict) -> None:
    loaded = unique_pairs([(value["name"], value) for value in row["identities"]])
    expect = graph["builtAssemblyHashes"]
    require(bool(loaded) and loaded.keys() == expect.keys()
            and all(value["sha256"] == expect[key] and value["configuration"] == "Debug"
                    and (not key.startswith("Hexalith.EventStore.")
                         or value["informationalVersion"].split("+")[-1] == EVENTSTORE)
                    for key, value in loaded.items()),
            "Loaded EventStore assemblies differ from exact-source graph")


def check_catalogs(invocation: Path, summary: dict, expected: dict, observed: dict, graphs: dict) -> int:
    launches: dict[str, dict] = defaultdict(dict)
    for launch in summary["daprLaunches"]:
        profile = launch["Profile"]
        require(bool(ID.fullmatch(profile)) and launch["Role"] not in launches[profile], "Duplicate or unsafe Dapr launch profile")
        launches[profile][launch["Role"]] = launch
    require(bool(launches), "No live Dapr launch")
    for _, pair in launches.items():
        require(set(pair) == {"Host", "Domain"} and pair["Host"]["Pid"] != pair["Domain"]["Pid"], "No independent Host/Domain sidecars")
    strong_reads = {(row["address"], row["responseSha256"]) for row in summary["strongReadHashes"]}
    witnesses = {}
    for profile, pair in launches.items():
        folder = invocation / "catalog" / profile
        witness = read_json(folder / "persisted-readback.json")
        root = require_hash(witness["root"], "Serving catalog root")
        activation = witness["activation"]
        require(witness["profileId"] == witness["stateKey"] == profile and witness["runtime"] == RUNTIME
                and witness["hostSidecar"] != witness["domainSidecar"] and witness["epoch"] == 1 and witness["etag"]
                and activation["RootDigest"] == root and witness["host"] == witness["domain"]
                and witness["domainEtag"] == witness["etag"] and len({peer["ExecutableDigest"] for peer in activation["RequiredHosts"]}) == 2,
                "Both serving catalog peers do not agree on the committed root, epoch, ETag and state hash")
        registrations = {}
        admissions = []
        for role, launch in pair.items():
            app = launch["AppId"]
            require(bool(ID.fullmatch(app)), "Invalid app identity")
            endpoint = witness[role.lower() + "Sidecar"]
            facts, ready, committed = [read_json(folder / (app + suffix))
                                       for suffix in (".observation.json", ".ready.json", ".committed.json")]
            require(facts["HostId"] == facts["AppId"] == ready["Host"]["HostId"] == app
                    and ready["RootDigest"] == committed["RootDigest"] == root and committed["Serving"] is True
                    and ready["AttemptId"] == activation["AttemptId"] and facts["AuthorityCoordinates"]["StateKey"] == profile
                    and facts["AuthorityCoordinates"]["HttpEndpoint"].rstrip("/") == endpoint,
                    "Independent serving assertion does not bind to the live peer")
            for entry in facts["Targets"]:
                key = entry["RouteId"]
                require(key not in registrations, "Duplicate installed route owner")
                registrations[key] = (entry["AppId"], entry["Method"])
            admissions.extend(facts["AdmissionPolicies"])
            state_file = folder / (role.lower() + "-state.json")
            state = read_json(state_file)
            state_hash = digest(state_file)
            require(state_hash == witness[role.lower() + "StateHash"] == witness["hostStateHash"] == witness["domainStateHash"]
                    and state["committed"]["rootDigest"] == root and state["epoch"] == witness["epoch"]
                    and state["pending"] is None and not state["leases"]
                    and (endpoint + "/v1.0/state/route-catalog/" + profile + "?consistency=strong", state_hash) in strong_reads,
                    "Strong Dapr state read is absent, differs, or left pending activation or leases")
        host, domain = pair["Host"]["AppId"], pair["Domain"]["AppId"]
        require(registrations == {"p1r-increment": (domain, "process"), "p1r-actor-query": (host, "QueryAsync"),
                                  "p1r-domain-query": (domain, "query")}
                and len(admissions) == 1 and admissions[0]["RouteId"] == "p1r-increment"
                and admissions[0]["ConsumerAppId"] == host and admissions[0]["AdapterId"] == "p1r-counter",
                "Required stock actor, domain handler, or declared adapter was not observed")
        witnesses[profile] = witness
    case_profiles = set()
    for key, row in observed.items():
        profiles = measurements(row, "runtime-profile")
        if expected[key]["live"]:
            require(bool(profiles), f"Live case {key[0]}/{key[1]} recorded no profile")
        if not profiles:
            continue
        authorities = measurements(row, "catalog-readback")
        hosts = measurements(row, "loaded-Host")
        domains = measurements(row, "loaded-Domain")
        require(len(profiles) == len(authorities) == len(hosts) == len(domains), "Runtime and durable evidence counts differ")
        for profile, authority, host_loaded, domain_loaded in zip(profiles, authorities, hosts, domains, strict=True):
            name = profile["profileId"]
            witness = witnesses[name]
            pair = launches[name]
            require(name not in case_profiles and authority["profileId"] == name and profile["runtime"] == RUNTIME
                    and profile["daprdHash"] == DAPRD_SHA256
                    and profile["redisImage"] == "docker.io/library/redis:7.4-alpine@sha256:ff02b58f971e7d7d156a1267e283fcbbeee91773b6aa36c49dac28ecfe28eadf"
                    and authority["root"] == witness["root"]
                    and authority["epoch"] == witness["epoch"] and authority["etag"] == witness["etag"]
                    and profile["redisContainer"] == witness["backend"]
                    and profile["sidecarProcessId"] == pair["Host"]["Pid"] and profile["domainSidecarProcessId"] == pair["Domain"]["Pid"],
                    "Live case does not corroborate its exact runtime and authority profile")
            for role, record in (("Host", host_loaded), ("Domain", domain_loaded)):
                built = profile[role.lower()]
                graph = graphs[built["Version"], role]
                pids = profile[role.lower() + "ProcessId"]
                launched, = [item for item in summary["managedLaunches"]
                             if item["Profile"] == name and item["Pid"] == pids and item["Role"] == role]
                require(built["PreparedExecutableHashes"] == graph["executableHashes"] == launched["ExecutableHashes"]
                        and built["Assembly"] == launched["Assembly"]
                        and all(Path(item["path"]).parent == Path(launched["Assembly"]).parent for item in record["identities"]),
                        "Running consumer process is not bound to its independent Debug executable")
                check_loaded(record, graph)
            case_profiles.add(name)
    require(len(witnesses) - len(case_profiles) <= 1, "Unbound live catalog profiles")
    return len(witnesses)


def check_graph_artifacts(directory: Path, graphs: dict) -> None:
    for (cohort, role), graph in graphs.items():
        base = directory / f"{cohort}-{role}"
        restored: dict[str, str] = {}
        for suffix, key in ((".assets.json", "projectAssetsSha256"), (".deps.json", "depsSha256")):
            path = base.with_suffix(suffix)
            require(digest(path) == graph[key], f"{role} retained {key} digest differs")
            document = read_json(path)
            libraries = document["libraries"]
            packages = {}
            projects = set()
            for coordinate, library in libraries.items():
                name, version = coordinate.rsplit("/", 1)
                if library["type"] == "package":
                    require(name not in packages, "Duplicate package coordinates in observed graph")
                    packages[name] = version
                if library["type"] == "project":
                    require(name not in projects, "Duplicate project coordinates in observed graph")
                    projects.add(name)
            types = {coordinate: library["type"] for coordinate, library in libraries.items()}
            if key == "projectAssetsSha256":
                restored = types
                restore = document["project"]["restore"]
                checkout = Path(restore["projectPath"]).parent.parent
                require(checkout.is_absolute() and ".." not in checkout.parts and checkout.name == f"{cohort}-{role}"
                        and Path(restore["projectPath"]) == checkout / "consumer" / f"{role}.csproj"
                        and Path(restore["packagesPath"]) == checkout / "packages"
                        and len(document["packageFolders"]) == 1
                        and {Path(folder) for folder in document["packageFolders"]} == {checkout / "packages"},
                        "Consumer restore did not use only its labeled fresh package folder")
                actual_edges = {
                    coordinate.rsplit("/", 1)[0]: os.path.normpath(Path("consumer") / library["msbuildProject"])
                    for coordinate, library in libraries.items() if library["type"] == "project"
                }
                require(actual_edges == graph["projectEdges"] and projects == set(graph["projectEdges"])
                        and packages == graph["packageVersions"], "Retained restore graph disagrees with producer receipt")
            else:
                require(role in projects
                        and all(kind == "project" if coordinate.split("/", 1)[0] == role else restored.get(coordinate) == kind
                                for coordinate, kind in types.items())
                        and {name for name in graph["builtAssemblyHashes"] if name.startswith("Hexalith.EventStore.")} <= projects,
                        "Runtime graph differs from restored or built project graph")
            require(not any(name.lower().startswith(("hexalith.eventstore", "hexalith.commons", "hexalith.tenants"))
                            for name in packages), "Hexalith product resolved from a package in actual consumer graph")
            require(all(version == DAPR_PACKAGES for name, version in packages.items() if name.lower().startswith("dapr.")),
                    "Retained Dapr .NET graph differs from 1.19.1")


def check_outer(outer: dict, scratch: dict) -> None:
    require(scratch.get("workspaceAbsent") is True, "Outer observer did not prove scratch removal")
    require(outer.get("schema") == "hexalith.eventstore.p1r-source-private-engine.v1"
            and outer.get("sentinelUnchanged") is True and outer.get("sentinelBefore") is not None
            and outer.get("sentinelBefore") == outer.get("sentinelAfter") and outer.get("privateResourcesAbsent") is True
            and outer.get("ownedResourcesAbsent") is True and outer.get("cleanupVerified") is True
            and outer.get("commandExit") == outer.get("wrapperExit") == 0,
            "Private sentinel changed, resource residue remains, or outer cleanup did not pass")


def check_inner(invocation: Path, summary: dict, observed: dict) -> None:
    require(summary.get("disposed") is True, "Fixture did not dispose its main runtime")
    cases = ("matrix-cleanup-twice", "timeout-and-detached-descendant", "cancellation-and-startup-failure")
    owners = {}
    for case in cases:
        row = observed["failure-cleanup", case]
        measured, = measurements(row, "cleanup-runtime")
        owner, root = measured["owner"], Path(measured["root"])
        require(re.fullmatch(r"p1r-[0-9a-f]{32}", owner) is not None and owner not in owners
                and root.is_absolute() and root.name == owner and ".." not in root.parts,
                "Cleanup case is not bound to a distinct owned runtime")
        owners[owner] = root
        require(json.loads((invocation.parent / owner / "cleanup.json").read_bytes()) == [],
                "Fixture cleanup recorded failures")
        if case == "matrix-cleanup-twice":
            require(owner == invocation.name, "Wrong main cleanup invocation")
    require(len({root.parent for root in owners.values()}) == 1, "Cleanup roots do not share the owned workspace")
    passes = summary["cleanupPasses"]
    scans = unique_pairs([(row["Id"], row) for row in summary["processScans"]])
    scan_ids = [row["ProcessScanId"] for row in passes]
    require(len(scan_ids) == len(set(scan_ids)) and set(scan_ids) == scans.keys()
            and {row["Owner"] for row in passes} == owners.keys(), "Cleanup passes do not bind distinct owner process scans")
    for owner, root in owners.items():
        owned = sorted((row for row in passes if row["Owner"] == owner), key=lambda row: time(row["Started"]))
        require(len(owned) >= 3 and all(row["Final"] is (i == len(owned) - 1) for i, row in enumerate(owned)),
                "Missing distinct cleanup passes and final disposal for an owned runtime")
        for i, row in enumerate(owned):
            scan = scans[row["ProcessScanId"]]
            require(Path(row["Root"]) == root and row["Failures"] == row["RemainingProcesses"] == 0
                    and row["Baseline"] is not None and row["Baseline"] == row["After"]
                    and scan["Owner"] == owner and scan["Pids"] == []
                    and time(row["Started"]) <= time(scan["Started"]) <= time(scan["Ended"]) <= time(row["Ended"])
                    and (i == 0 or time(owned[i - 1]["Ended"]) <= time(row["Started"])),
                    "Cleanup finalization does not bind to its owned empty process scan")


def check_dispatch_refusals(row: dict, summary: dict) -> None:
    refusals = measurements(row, "dispatch-refusal")
    expected = {("declared-handler", "json", "undeclared"), ("declared-handler", "json", "missing"),
                ("declared-handler", "json", "foreign-tenant"), ("actor", "json", "forged"), ("actor", "xml", "foreign-tenant")}
    actual = unique_pairs([((item["route"], item["serializer"], item["mode"]), item) for item in refusals])
    require(actual.keys() == expected, "Missing real undeclared, denied, or cross-tenant dispatches")
    profile, = measurements(row, "runtime-profile")
    primary = refusals[0]["actor"]
    reads = unique_pairs([(item["Id"], item) for item in summary["stateReads"]])
    used: set = set()
    before = []
    after = []
    for actor in inventory_tenants(row, primary):
        first, final = measurements(row, "inventory:" + actor)
        prior, prior_reads = check_inventory(first, actor, 2, profile, reads, used)
        following, following_reads = check_inventory(final, actor, 2, profile, reads, used)
        require(prior == following, "Refused route changed synthetic tenant actor inventory")
        require_range(following, actor, 1, 1, 2, False)
        before.extend(time(item["Ended"]) for item in prior_reads)
        after.extend(time(item["Started"]) for item in following_reads)
    stats_gets = measurements(row, "http-get-observation")
    used_posts = set()
    for (route, serializer, mode), item in actual.items():
        reached_handler = route == "declared-handler" and mode != "undeclared"
        endpoint = profile["hostAddress"] + "/query-route/" + primary.rsplit(":", 1)[1]
        stats = profile["domainAddress"] + "/stats"
        request = hashlib.sha256(json.dumps({"serializer": serializer, "route": route, "mode": mode},
                                            separators=(",", ":")).encode()).hexdigest()
        post, = [exchange for exchange in summary["postResponses"]
                 if exchange["address"] == endpoint and exchange["requestSha256"] == request
                 and exchange["responseSha256"] == item["responseHash"] and exchange["status"] == 200
                 and max(before) <= time(exchange["started"]) <= time(exchange["ended"])
                 <= time(item["responseObservedAt"]) <= min(after)]
        require(post["started"] not in used_posts, "Refusals reused the same HTTP exchange")
        used_posts.add(post["started"])
        require(item["actor"] == primary and item["profile"] == profile["profileId"]
                and item["endpoint"] == endpoint and item["stats"] == stats and item["success"] is False
                and item["dispatched"] is reached_handler
                and item["refusal"] == ("undeclared-route-refused" if mode == "undeclared" else "protected-admission-refused")
                and item["afterRequests"] == item["beforeRequests"] + int(reached_handler)
                and item["afterReads"] == item["beforeReads"]
                and any(get["address"] == stats and get["status"] == 200 and get["bodyHash"] == item["priorHash"]
                        and max(before) <= time(get["began"]) <= time(get["ended"]) <= time(post["started"]) for get in stats_gets)
                and any(get["address"] == stats and get["status"] == 200 and get["bodyHash"] == item["afterHash"]
                        and time(item["responseObservedAt"]) <= time(get["began"]) <= time(get["ended"]) <= min(after)
                        for get in stats_gets),
                "Refused request has no real no-dispatch/business-read witness")


def check_control_plane(invocation: Path) -> None:
    files = list(invocation.rglob("catalog-control-plane.json"))
    require(len(files) == 1, "Missing or ambiguous private control-plane witness")
    observed = read_json(files[0])
    require(observed["runtime"] == RUNTIME and isinstance(observed["scheduler"], int) and observed["scheduler"] > 0
            and isinstance(observed["placement"], int) and observed["placement"] > 0
            and observed["scheduler"] != observed["placement"]
            and re.fullmatch(r"127\.0\.0\.1:[1-9][0-9]{0,4}", observed["sentry"]),
            "Private Dapr Placement/Scheduler/Sentry witness differs")
    require_hash(observed["trustAnchorHash"], "Sentry trust root")
    require(observed.get("mutualTls") is True
            and observed.get("binaryHashes") == {name: RUNTIME_IDENTITIES[name][1]
                                                 for name in ("sentry", "placement", "scheduler")},
            "Control-plane executable evidence or mTLS differs from the verified runtime tuple")


def check_native_execution(summary: dict, coordinator_hash: str) -> None:
    require(summary.get("nativeExecution") == {
        "assembly": NATIVE_ASSEMBLY, "testType": NATIVE_TYPE, "method": NATIVE_METHOD, "sha256": coordinator_hash,
    }, "Executing native assembly identity differs from the built coordinator")


def check_invocation(bundle: Path, expected: dict, graphs: dict, coordinator_hash: str) -> dict:
    paths = list(bundle.glob("invocations/*/source-invocation.json"))
    require(len(paths) == 1, "Expected one complete native source invocation")
    summary_path, = paths
    invocation = summary_path.parent
    summary = read_json(summary_path)
    require(summary.get("schema") == "hexalith.eventstore.p1r-source-invocation.v1"
            and summary.get("sourceRevision") == EVENTSTORE and summary.get("completed") is True
            and "rollback" in summary and summary["rollback"] is None
            and summary.get("p1rUsable") is False, "Invocation incomplete or asserts prohibited authority")
    check_native_execution(summary, coordinator_hash)
    ndjson = invocation / "scenarios.ndjson"
    retained_rows = [load_json_bytes(line) for line in ndjson.read_bytes().splitlines()]
    require(retained_rows == summary["observations"], "Native case log differs from invocation result")
    observed = check_observations(expected, retained_rows)
    for (cohort, role), graph in graphs.items():
        identity, = measurements(observed["provenance", f"{cohort}-{role}"], "live-identity")
        check_loaded(identity, graph)
        built, = measurements(observed["provenance", f"{cohort}-{role}"], "consumer-build")
        require(built["AssetsHash"] == graph["projectAssetsSha256"] and built["PreparedExecutableHashes"] == graph["executableHashes"],
                "Observed native provenance does not bind to retained build outputs")
    check_control_plane(invocation)
    check_inner(invocation, summary, observed)
    profiles = check_catalogs(invocation, summary, expected, observed, graphs)
    initialization = observed["runtime-initialization", "Redis-Dapr-1.19.3"]
    refusal, = measurements(initialization, "activation-refusal")
    authority, = measurements(initialization, "catalog-readback")
    initial_profile, = measurements(initialization, "runtime-profile")
    require(refusal["refused"] is True and refusal["unchanged"] is True and refusal["pending"] is False
            and refusal["leases"] == 0 and refusal["beforeHash"] == refusal["afterHash"]
            and refusal["beforeEtag"] == refusal["afterEtag"] == authority["etag"]
            and all(refusal[key] == authority[key] for key in ("profileId", "root", "epoch")),
            "Failed activation did not preserve the committed authority and empty fence")
    for role in ("sidecarAddress", "domainSidecarAddress"):
        address = initial_profile[role] + "/v1.0/state/route-catalog/" + refusal["profileId"] + "?consistency=strong"
        require(sum(item["address"] == address and item["responseSha256"] == refusal["beforeHash"]
                    for item in summary["strongReadHashes"]) >= 3,
                "Failed activation lacks independent before and after strong reads")
    for cohort in ("source-primary", "source-independent"):
        check_dispatch_refusals(observed["query-wire", cohort + "-production-declared-handler-discovery-transport"], summary)
    for phase in ("before", "after"):
        row = observed["failure-cleanup", f"recovery-{phase}-restore"]
        refused, = measurements(row, "recovery-refusal")
        require(refused["boundary"] == f"{phase}-provider-restore"
                and refused["frozenAtAttempt"] is True and refused["backupRemoved"] is True
                and refused["freshProvider"] is (phase == "after") and refused["head"] == 12,
                "Injected restore failure did not preserve the single-writer boundary")
        backup_hash = require_hash(refused["backupHash"], "injected restore backup")
        copied, = [file for file in summary["files"]
                   if file["Purpose"] == "provider-backup-copied" and file["Sha256"] == backup_hash]
        lifetime = [file for file in summary["files"] if file["Path"] == copied["Path"]]
        expected_lifetime = ["provider-backup-copied"]
        if phase == "after":
            expected_lifetime.append("provider-backup-before-restore")
        expected_lifetime.append("provider-backup-destroyed")
        require([file["Purpose"] for file in lifetime] == expected_lifetime and lifetime[-1]["Exists"] is False
                and all(file["Exists"] is True and file["Bytes"] == copied["Bytes"] and file["Sha256"] == backup_hash
                        for file in lifetime[:-1]), "Injected restore did not prove exact backup custody and destruction")
        original, readback = measurements(row, "runtime-profile")
        last, = execute_tail(row, 1)
        actor = refused["actor"]
        pids = {original[field] for field in ("hostProcessId", "domainProcessId", "sidecarProcessId", "domainSidecarProcessId")}
        launches = summary["managedLaunches"] + summary["daprLaunches"]
        frozen = [launch for launch in launches if launch["Profile"] == original["profileId"] and launch["Pid"] in pids]
        restarted = [launch for launch in launches if launch["Profile"] == readback["profileId"]]
        start, end = time(refused["appendStarted"]), time(refused["appendEnded"])
        require(refused["frozenProfile"] == original["profileId"] and refused["frozenHostPid"] == original["hostProcessId"]
                and refused["readbackProfile"] == readback["profileId"]
                and pids == set(refused["frozenPids"]) and len(pids) == len(frozen) == len(restarted) == 4
                and refused["appendAddress"] == f'{original["hostAddress"]}/execute/{quote(actor, safe="")}'
                and refused["appendRefusal"] == "ConnectionRefused"
                and all(time(launch["Ended"]) <= time(copied["Started"]) for launch in frozen)
                and time(refused["faultAt"]) <= time(lifetime[-1]["Ended"]) <= start <= end
                and all(end < time(launch["Started"]) for launch in restarted),
                "Actual append refusal does not bind the stopped writer and pre-readback fault timeline")
        reads = unique_pairs([(item["Id"], item) for item in summary["stateReads"]])
        used: set = set()
        for address in inventory_tenants(row, actor):
            first, final = measurements(row, "inventory:" + address)
            primary = address == actor
            last_sequence = 14 if primary else 3
            prior, prior_reads = check_inventory(first, address, last_sequence, original, reads, used)
            following, following_reads = check_inventory(final, address, last_sequence, readback, reads, used)
            require(prior == following and all(time(item["Ended"]) <= start for item in prior_reads)
                    and all(end <= time(item["Started"]) for item in following_reads),
                    "Failed restore changed durable inventory or read it outside the refusal timeline")
            require_range(following, address, 5 if primary else 1, 12 if primary else 3, last_sequence, primary)
        require(original["host"]["Version"] == "source-primary" and readback["host"]["Version"] == "source-independent"
                and (original["redisContainer"] != readback["redisContainer"]) is (phase == "after")
                and last["profileId"] == readback["profileId"] and last["actor"] == actor and last["append"] is False
                and last["result"]["ok"] is True and last["result"]["sequence"] == 12
                and last["result"]["metadata"]["retainedFloor"] == 5,
                "Injected restore failure did not leave the original retained stream readable at its exact head")

    recoveries = [(case, row) for (family, case), row in observed.items() if family == "post-upgrade-restore"]
    require({case for case, _ in recoveries} == {"source-primary", "source-independent"}, "Missing either fenced forward recovery lane")
    for _, row in recoveries:
        check_recovery(row, summary)
    return {"counts": dict(Counter(case["boundary"] for case in expected.values())),
            "assertionCount": sum(row["Assertions"] for row in observed.values()),
            "catalogProfiles": profiles, "sourceInvocationSha256": digest(summary_path), "observationsSha256": digest(ndjson),
            "sourceCases": [{"scenario": key[0], "case": key[1], "boundary": expected[key]["boundary"],
                             "assertions": row["Assertions"]} for key, row in sorted(observed.items())]}


def assess(bundle: Path) -> dict:
    report = {
        "schema": "hexalith.eventstore.p1r-source-only-candidate.v1",
        "projectsRevision": PROJECTS, "eventStoreRevision": EVENTSTORE,
        "candidate": False, "resultAccepted": False, "p1rUsable": False, "writableRollback": None,
        "status": "blocked", "authorityEffect": "none",
        "ownerAcceptance": {owner: "pending" for owner in ("EventStore", "Builds", "Solution Architect", "Test Architect")},
    }
    failure_path = bundle / "failure.json"
    if failure_path.is_file():
        failure = read_json(failure_path)
        require(isinstance(failure["command"], (str, list)) and isinstance(failure["boundary"], str)
                and type(failure["exitCode"]) is int and failure["exitCode"] != 0,
                "Malformed failed-command receipt")
        report["blocker"] = {key: failure[key] for key in ("boundary", "command", "exitCode")}
        codes = failure.get("diagnosticCodes", [])
        require(isinstance(codes, list) and all(isinstance(code, str) and re.fullmatch(r"(?:MSB|NU|CS|NETSDK|IDE)[0-9]{4}", code)
                                                 for code in codes), "Malformed failure diagnostics")
        if codes:
            report["blocker"]["diagnosticCodes"] = codes
        if "diagnosticSha256" in failure:
            report["blocker"]["diagnosticSha256"] = require_hash(failure["diagnosticSha256"], "sanitized diagnostic")
        known = ("failure.json", "source.json", "runtime.json", "native.xml", "outer-cleanup.json",
                 "scratch-observation.json", "fixture.patch", "case-map.json")
        report["evidenceSha256"] = {name: digest(path) for name in known if (path := bundle / name).is_file()}
        return report
    mapping, prior = bundle / "case-map.json", bundle / "predecessor-case-disposition.json"
    require(digest(mapping) == digest(MAP) and digest(prior) == HISTORICAL_RECEIPT_SHA256,
            "Retained case map or frozen predecessor disposition differs")
    expected = check_map(read_json(mapping), read_json(prior))
    require(digest(bundle / "predecessor-fixture.patch") == PREDECESSOR_PATCH, "Historical fixture changed in the retained bundle")
    check_source(read_json(bundle / "source.json"), digest(mapping), bundle / "fixture.patch")
    require(digest(bundle / "projects-builds-catalog.props") == PROJECTS_CATALOG["sha256"]
            and digest(bundle / "platform-builds-catalog.props") == PLATFORM_CATALOG["sha256"], "Retained catalog bytes differ")
    coordinator = read_json(bundle / "coordinator.json")
    require((coordinator["configuration"], coordinator["sdk"]) == ("Debug", "11.0.100"), "Unexpected coordinator configuration or SDK")
    require_hash(coordinator["sha256"], "coordinator")
    check_runtime(read_json(bundle / "runtime.json"))
    graph_directory = bundle / "graphs"
    graphs = check_graphs([read_json(path) for path in graph_directory.glob("*.json")
                          if not path.name.endswith((".assets.json", ".deps.json"))])
    check_graph_artifacts(graph_directory, graphs)
    check_native(bundle / "native.xml")
    check_outer(read_json(bundle / "outer-cleanup.json"), read_json(bundle / "scratch-observation.json"))
    invocation = check_invocation(bundle, expected, graphs, coordinator["sha256"])
    artifact_names = ("source.json", "runtime.json", "native.xml", "outer-cleanup.json", "scratch-observation.json", "fixture.patch",
                      "case-map.json", "predecessor-case-disposition.json", "predecessor-fixture.patch", "coordinator.json",
                      "projects-builds-catalog.props", "platform-builds-catalog.props", *(
                          path.relative_to(bundle).as_posix() for path in sorted(graph_directory.glob("*.json"))))
    report.update(invocation, status="technical-pass-owner-acceptance-pending", candidate=True,
                  evidenceSha256={name: digest(bundle / name) for name in artifact_names})
    return report


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("bundle", type=Path)
    parser.add_argument("--output", type=Path, help="write a new JSON result file, or default to stdout")
    args = parser.parse_args(argv)
    try:
        report = assess(args.bundle)
    except (OSError, ValueError, TypeError, KeyError, ET.ParseError) as error:
        diagnostic = str(error) if isinstance(error, InvalidEvidence) else f"Missing or malformed evidence ({type(error).__name__})"
        command = [sys.executable, str(Path(__file__).resolve()), str(args.bundle)]
        if args.output is not None:
            command.extend(("--output", str(args.output)))
        report = {"schema": "hexalith.eventstore.p1r-source-only-candidate.v1",
                  "projectsRevision": PROJECTS, "eventStoreRevision": EVENTSTORE, "candidate": False, "resultAccepted": False,
                  "status": "blocked", "p1rUsable": False, "writableRollback": None, "authorityEffect": "none",
                  "blocker": {"boundary": "independent-evidence-audit", "command": command, "exitCode": 1},
                  "error": diagnostic}
    result = json.dumps(report, indent=2) + "\n"
    if args.output is None:
        sys.stdout.write(result)
    else:
        with args.output.open("x", encoding="utf-8") as target:
            target.write(result)
    return 0 if report["candidate"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
