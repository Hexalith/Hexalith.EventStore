"""Materialize committed Projects inputs and measure Debug consumer graphs."""

import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import xml.etree.ElementTree as ET

PROJECTS = "887e17f4e5f5f7250c9a469c6a713fec47d04c21"
EVENTSTORE = "23acd54c4203144349dd2f1420439092823d0eb9"
EVENTSTORE_PACKAGE_MODE = "dd6675c3b4fb612bd29273fde91205a95ca1d435"
ROOT_GITLINKS = {
    "references/Hexalith.AI.Tools": "4e885f780c8d92f15704085239274930107736fd",
    "references/Hexalith.Builds": "3dd0b2970434a6a6735e341c42f008a3eb5db688",
    "references/Hexalith.CiCd": "81f60d66cf0cdda1a2608807a3ed5c4a2fe6c591",
    "references/Hexalith.Commons": "a9ed250c40d954ef4838f28ddd230fe18d95e3f9",
    "references/Hexalith.Conversations": "e9f72f13f93c3f99af68f2cf51136639aec1ceb3",
    "references/Hexalith.EventStore": EVENTSTORE,
    "references/Hexalith.EventStore.PackageMode": EVENTSTORE_PACKAGE_MODE,
    "references/Hexalith.Folders": "78c66f3f5ac1477f721505decad3fcc6621f6baa",
    "references/Hexalith.FrontComposer": "850f1419421b5519682ff8b71908c22297c27cf8",
    "references/Hexalith.McpCli": "29248dcc8aaa0999dd2aa237e56ae671d3a20c78",
    "references/Hexalith.Memories": "382b8dd12b8570301985ecdaf2bb403aeb6f9f83",
    "references/Hexalith.Parties": "b4e11826781fced8192387e23324c55199dd2e59",
    "references/Hexalith.Platform": "c65df3ffa1f4081c8135c20e871e4dd367913211",
    "references/Hexalith.Tenants": "4266eee52d581045ac11b4fa8208b0baad817d3d",
}
PROJECTS_CATALOG = "fb977418ba62553584656ad71fb842a6c8685ee3a8bc0865b2308edf37b72b25"
PROJECTS_RUNTIME = "1.19.3"
PLATFORM_CATALOG = "fb977418ba62553584656ad71fb842a6c8685ee3a8bc0865b2308edf37b72b25"
PLATFORM_BUILDS = "53b8ac80c4758a8df5f472be36ec87771a4a5cef"
NESTED_BUILDS = "53b8ac80c4758a8df5f472be36ec87771a4a5cef"
PREDECESSOR = "94a8b6089d4bde5675edfbe87f1eb83620d2ad581151032e515c5a96d49defff"
FIXTURE_PATH = Path("tests/Hexalith.EventStore.PublishedCompatibility.Tests")
ROLE_LIBRARIES = ("Client", "Contracts", "DomainService", "Server", "ServiceDefaults")
ROOTS = tuple("references/Hexalith." + item for item in ("EventStore", "Builds", "Commons", "Tenants"))
PROPERTIES = ("-p:UseHexalithProjectReferences=true", "-p:UseNuGetDeps=false")
COHORTS = ("source-primary", "source-independent")
ROLES = ("Host", "Domain", "Probe")


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def write(path, value):
    path.write_text(json.dumps(value, sort_keys=True, indent=2) + "\n", encoding="utf-8")


class BoundaryError(Exception):
    """Carries sanitized process metadata for an unaccepted packet."""

    def __init__(self, boundary, command, status, output=b"", message=None):
        super().__init__(message or boundary)
        self.receipt = {
            "boundary": boundary, "command": [str(item) for item in command], "exitCode": status,
            "diagnosticCodes": sorted({code.decode() for code in re.findall(rb"\b(?:MSB|NU|CS|NETSDK|IDE)[0-9]{4}\b", output)}),
        }
        if message:
            self.receipt["reason"] = message


def run(boundary, *command, cwd=None, env=None, timeout=360):
    try:
        result = subprocess.run(command, cwd=cwd, env=env, stdout=subprocess.PIPE,
                                stderr=subprocess.STDOUT, check=False, timeout=timeout)
    except subprocess.TimeoutExpired as error:
        raise BoundaryError(boundary, command, 124, error.output or b"", "command timed out") from None
    if result.returncode:
        # Logs used for local diagnosis never leave scratch.
        if cwd is not None:
            (cwd / "source-build-diagnostics.log").write_bytes(result.stdout)
        raise BoundaryError(boundary, command, result.returncode, result.stdout)
    return result.stdout


def git(origin, *command):
    return run("git-object-or-clean-checkout", "git", "-c", "submodule.recurse=false",
               "-C", origin, *command)


def tree(origin, revision):
    entries = git(origin, "ls-tree", "-r", "-z", revision)
    return {path.decode(): sha.decode() for entry in entries.split(b"\0") if entry
            for header, path in [entry.split(b"\t")]
            for mode, _, sha in [header.split()] if mode == b"160000"}


def checkout(origin, revision, target):
    if git(origin, "rev-parse", "--show-toplevel").decode().strip() != str(origin):
        raise ValueError(f"{origin.name} is not a locally materialized repository")
    if git(origin, "rev-parse", revision + "^{commit}").decode().strip() != revision:
        raise ValueError(f"{origin.name} does not contain its exact committed object")
    git(origin, "clone", "--quiet", "--shared", "--no-checkout", "--no-tags", origin, target)
    git(target, "checkout", "--quiet", "--detach", revision)
    clean(target, revision)


def clean(target, revision):
    if git(target, "rev-parse", "HEAD").decode().strip() != revision:
        raise ValueError(f"{target.name} changed revision")
    if git(target, "status", "--porcelain=v1", "--untracked-files=all", "--ignore-submodules=all"):
        raise ValueError(f"{target.name} unexpectedly dirty")
    for path in tree(target, revision):
        nested = target / path
        if nested.is_dir() and any(nested.iterdir()):
            raise ValueError(f"Unexpected nested dependency in {target.name}: {path}")


def verify_patch(source, patch):
    delta = git(source, "apply", "--numstat", "-z", patch)
    for row in delta.split(b"\0"):
        if not row:
            continue
        path = row.split(b"\t", 2)[2].decode()
        if not path.startswith(str(FIXTURE_PATH) + "/") or ".." in Path(path).parts:
            raise ValueError("fixture tries to modify a non-fixture path")
    git(source, "apply", "--check", patch)


def frozen_projects_tree(projects):
    root_map = tree(projects, PROJECTS)
    if root_map != ROOT_GITLINKS:
        raise ValueError("frozen Projects root gitlinks differ from the approved successor map")
    return root_map


def prepare(projects, evidence, work):
    root_map = frozen_projects_tree(projects)
    for key, expected_revision in (
        ("references/Hexalith.EventStore", EVENTSTORE),
        ("references/Hexalith.EventStore.PackageMode", EVENTSTORE_PACKAGE_MODE),
    ):
        if root_map[key] != expected_revision or git(projects / key, "rev-parse", expected_revision + "^{commit}").decode().strip() != expected_revision:
            raise ValueError(f"invalid pinned EventStore root: {key}")
    eventstore = projects / ROOTS[0]
    builds = projects / ROOTS[1]
    pinned_builds = root_map[ROOTS[1]]
    platform = "references/Hexalith.Platform"
    if tree(projects / platform, root_map[platform]).get(ROOTS[1]) != PLATFORM_BUILDS:
        raise ValueError("Platform-selected Builds source differs")
    if tree(eventstore, EVENTSTORE).get(ROOTS[1]) != NESTED_BUILDS:
        raise ValueError("EventStore nested provenance differs")
    for revision, expected, label in ((pinned_builds, PROJECTS_CATALOG, "projects-builds-catalog"),
                                       (PLATFORM_BUILDS, PLATFORM_CATALOG, "platform-builds-catalog")):
        raw = git(builds, "show", f"{revision}:Props/Directory.Packages.props")
        if hashlib.sha256(raw).hexdigest() != expected:
            raise ValueError(f"{label} bytes differ")
        (evidence / f"{label}.props").write_bytes(raw)
    catalog = ET.parse(evidence / "projects-builds-catalog.props")
    if [node.text for node in catalog.iter("HexalithDaprRuntimeVersion")] != [PROJECTS_RUNTIME]:
        raise ValueError("Projects Builds runtime catalog changed")
    if digest(evidence / "predecessor-fixture.patch") != PREDECESSOR:
        raise ValueError("predecessor fixture bytes differ")
    actual_roots = {path: root_map[path] for path in ROOTS}
    write(evidence / "source.json", {
        "projectsRevision": PROJECTS, "eventStoreRevision": EVENTSTORE, "rootGitlinks": root_map,
        "materializedRoots": actual_roots, "dependencyMode": "source",
        "projectsBuilds": {"revision": pinned_builds, "sha256": PROJECTS_CATALOG, "runtime": PROJECTS_RUNTIME},
        "platformBuilds": {"revision": PLATFORM_BUILDS, "sha256": PLATFORM_CATALOG},
        "eventStoreNestedBuilds": NESTED_BUILDS,
        "predecessorPatchSha256": PREDECESSOR, "fixturePatchSha256": digest(evidence / "fixture.patch"),
        "caseMapSha256": digest(evidence / "case-map.json"),
    })
    coordinator = work / "coordinator"
    checkout(projects, PROJECTS, coordinator)
    for path, revision in actual_roots.items():
        checkout(projects / path, revision, coordinator / path)
    source = coordinator / ROOTS[0]
    verify_patch(source, evidence / "predecessor-fixture.patch")
    verify_patch(source, evidence / "fixture.patch")
    git(source, "apply", evidence / "fixture.patch")
    return source, actual_roots


def build(project, cache):
    cache.mkdir(parents=True)
    env = dict(os.environ)
    for key in ("CI", "TF_BUILD", "GITHUB_ACTIONS", "ContinuousIntegrationBuild", "RestoreSources",
                "RestoreAdditionalProjectSources", "MSBuildSDKsPath"):
        env.pop(key, None)
    env.update(NUGET_PACKAGES=str(cache), NUGET_SCRATCH=str(cache.parent / "nuget-scratch"),
               NUGET_HTTP_CACHE_PATH=str(cache.parent / "nuget-http-cache"),
               DOTNET_CLI_HOME=str(cache.parent / "dotnet-home"),
               DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1", DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE="true",
               MSBUILDDISABLENODEREUSE="1")
    if run("dotnet-sdk", "dotnet", "--version", cwd=project.parent, env=env).strip() != b"11.0.100":
        raise ValueError("SDK 11.0.100 required")
    common = ("-m:1", "-nr:false", "--nologo", *PROPERTIES)
    cfg = next(parent / "nuget.config" for parent in project.parents if (parent / "nuget.config").is_file())
    run("debug-source-restore", "dotnet", "restore", project.name, "--configfile", cfg, "--packages", cache,
        "-p:Configuration=Debug", *common, cwd=project.parent, env=env)
    run("debug-source-build", "dotnet", "build", project.name, "--configuration", "Debug", "--no-restore",
        *common, cwd=project.parent, env=env, timeout=600)
    return project.parent / "bin/Debug/net11.0"


def inspect_graph(project, root, output, role):
    assets_path = project.parent / "obj/project.assets.json"
    deps_path = output / f"{role}.deps.json"
    assets = json.loads(assets_path.read_bytes())
    deps = json.loads(deps_path.read_bytes())
    if {Path(folder).resolve() for folder in assets["packageFolders"]} != {root / "packages"}:
        raise ValueError("source restore did not use only its fresh private package directory: "
                         + ", ".join(sorted(assets["packageFolders"])))
    if set(assets["targets"]) != {"net11.0"} or len(deps["targets"]) != 1:
        raise ValueError("unsupported target graph")
    edges, packages, versions, types = {}, {}, {}, {}
    root_parts = {Path(dep).parts for dep in ROOTS}
    for key, library in assets["libraries"].items():
        name, version = key.split("/")
        if name in versions or library["type"] not in ("package", "project"):
            raise ValueError(f"unrecognized restore entry {name}")
        types[key], versions[name] = library["type"], version
        if library["type"] == "project":
            actual = (project.parent / library["msbuildProject"]).resolve()
            path = actual.relative_to(root)
            if path.parts[:2] not in root_parts or not actual.is_file():
                raise ValueError(f"project is outside the authorized source graph: {name}")
            edges[name] = str(path)
        else:
            if name.lower().startswith(("hexalith.eventstore.", "hexalith.commons.", "hexalith.tenants.")):
                raise ValueError(f"source dependency unexpectedly fell back to package: {name}")
            packages[name] = version
    dpkgs = {name: ver for name, ver in packages.items() if name.startswith("Dapr.")}
    if not dpkgs or set(dpkgs.values()) != {"1.19.1"}:
        raise ValueError(f"incorrect effective Dapr .NET graph: {dpkgs}")
    for key, library in deps["libraries"].items():
        if key.split("/")[0] == role:
            if library["type"] != "project":
                raise ValueError("consumer output is not project sourced")
            versions[role] = key.split("/")[1]
        elif types.get(key) != library["type"]:
            raise ValueError(f"deps.json differs from restored graph: {key}")
    dep_proof = {key.split("/")[0] for key, lib in deps["libraries"].items() if lib["type"] == "project"}
    expected = {"Hexalith.EventStore." + name for name in ROLE_LIBRARIES}
    if role == "Host":
        expected |= {"Hexalith.EventStore.Gateway", "Hexalith.EventStore.Admin.Abstractions"}
    if not expected <= edges.keys() or not expected <= dep_proof:
        raise ValueError("missing mandatory EventStore source projects from assets or deps")
    built = {}
    for name in sorted(expected | {role}):
        filename = f"{name}.dll"
        produced = output / filename
        source_dll = produced if name == role else (root / edges[name]).parent / "bin/Debug/net11.0" / filename
        if not source_dll.is_file() or digest(produced) != digest(source_dll):
            raise ValueError(f"output does not match independently built assembly: {name}")
        built[name] = digest(source_dll)
    return edges, packages, versions, built


def consumer(cohort, role, projects, roots, coordinator, work, evidence):
    root = work / f"{cohort}-{role}"
    root.mkdir()
    for path, revision in roots.items():
        checkout(projects / path, revision, root / path)
    source = root / ROOTS[0]
    # The committed product stays clean. Only the scratch consumer comes from the overlay.
    template = coordinator / FIXTURE_PATH / "Consumers"
    own = root / "consumer"
    shutil.copytree(template / role, own)
    for shared in (template / "Shared").glob("*.cs"):
        shutil.copyfile(shared, own / shared.name)
    project = own / f"{role}.csproj"
    xml = ET.parse(project)
    roles = list(ROLE_LIBRARIES)
    if role == "Host":
        roles.append("Gateway")
    references = xml.find("ItemGroup")
    properties = xml.find("PropertyGroup")
    if references is None or properties is None:
        raise ValueError(f"{role} template is missing its declared references or properties")
    for reference in list(references.findall("PackageReference")):
        references.remove(reference)
    for ref in roles:
        name = "Hexalith.EventStore." + ref
        ET.SubElement(references, "ProjectReference", Include=f"../{ROOTS[0]}/src/{name}/{name}.csproj")
    ET.SubElement(properties, "DefineConstants").text = "EXACT_SOURCE;SELECTED;FLOOR" + (";GATEWAY" if role == "Host" else "")
    ET.SubElement(properties, "NuGetAudit").text = "true"
    ET.SubElement(properties, "NuGetAuditMode").text = "all"
    ET.SubElement(properties, "NuGetAuditLevel").text = "low"
    ET.SubElement(properties, "TreatWarningsAsErrors").text = "true"
    xml.write(project, encoding="utf-8")
    for filename in ("global.json", "nuget.config", "Directory.Packages.props"):
        shutil.copyfile(source / filename, root / filename)
    cache = root / "packages"
    output = build(project, cache)
    for path, revision in roots.items():
        clean(root / path, revision)
    executable = {name: digest(output / name) for name in (f"{role}.dll", f"{role}.deps.json", f"{role}.runtimeconfig.json")}
    assets = project.parent / "obj/project.assets.json"
    graph_stem = evidence / "graphs" / f"{cohort}-{role}"
    shutil.copyfile(assets, graph_stem.with_suffix(".assets.json"))
    shutil.copyfile(output / f"{role}.deps.json", graph_stem.with_suffix(".deps.json"))
    edges, packages, versions, built = inspect_graph(project, root, output, role)
    write(graph_stem.with_suffix(".json"), {
        "cohort": cohort, "role": role, "configuration": "Debug", "sourceRevision": EVENTSTORE,
        "projectAssetsSha256": digest(assets), "depsSha256": executable[f"{role}.deps.json"],
        "projectEdges": edges, "packageVersions": packages, "builtAssemblyHashes": built, "executableHashes": executable,
    })
    return {
        "Role": role, "Version": cohort, "Configuration": "Debug", "Project": str(project),
        "Assembly": str(output / f"{role}.dll"), "Cache": str(cache),
        "AssetsHash": digest(assets), "LockHash": digest(own / "packages.lock.json"), "Source": EVENTSTORE,
        "ResolvedVersions": versions, "ProjectHash": digest(project), "SdkPolicyHash": digest(root / "global.json"),
        "SelectedSdk": "11.0.100", "SdkPolicyOrigin": str(root / "global.json"),
        "PreparedAssemblyHashes": built, "PreparedExecutableHashes": executable,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--projects", type=Path, required=True)
    parser.add_argument("--evidence", type=Path, required=True)
    parser.add_argument("--work", type=Path, required=True)
    args = parser.parse_args()
    args.projects = args.projects.resolve()
    args.evidence = args.evidence.resolve()
    args.work = args.work.resolve()
    args.work.mkdir()
    stage = "exact-source-checkout"
    try:
        source, roots = prepare(args.projects, args.evidence, args.work)
        stage = "coordinator-build"
        output = build(source / FIXTURE_PATH / (FIXTURE_PATH.name + ".csproj"), args.work / "coordinator-cache" / "packages")
        coordinator = output / (FIXTURE_PATH.name + ".dll")
        write(args.evidence / "coordinator.json", {"configuration": "Debug", "sdk": "11.0.100", "sha256": digest(coordinator)})
        (args.evidence / "graphs").mkdir()
        for cohort in COHORTS:
            for role in ROLES:
                print(f"Building {cohort}/{role}")
                stage = f"source-consumer-materialization/{cohort}/{role}"
                build_receipt = consumer(cohort, role, args.projects, roots, source, args.work, args.evidence)
                write(args.work / f"{cohort}-{role}.json", build_receipt)
        write(args.work / "materialized.json", [
            json.loads((args.work / f"{cohort}-{role}.json").read_bytes()) for cohort in COHORTS for role in ROLES
        ])
    except (BoundaryError, OSError, ValueError, KeyError) as error:
        command = ["python3", "source.py", "--projects", str(args.projects), "--evidence", str(args.evidence), "--work", str(args.work)]
        receipt = error.receipt if isinstance(error, BoundaryError) else BoundaryError(stage, command, 1, message=str(error)).receipt
        receipt["stage"] = stage
        write(args.evidence / "failure.json", receipt)
        print(f"Source fixture stopped at {stage}/{receipt['boundary']} (exit {receipt['exitCode']}).")
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
